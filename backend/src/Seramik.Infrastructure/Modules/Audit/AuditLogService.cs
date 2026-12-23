using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Seramik.Application.Common.Interfaces;
using Seramik.Domain.Modules.Audit;

namespace Seramik.Infrastructure.Modules.Audit;

public sealed class AuditLogService : IAuditLogService
{
    private static readonly string[] SensitiveKeys =
    [
        "password", "secret", "token", "card", "cvv", "pan",
        "email", "phone", "telefon", "address", "adres", "tckimlik", "identitynumber"
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly IAppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditLogService(IAppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task LogAsync(
        string action,
        string entityType,
        string entityId,
        object? oldValues,
        object? newValues,
        CancellationToken ct = default)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var user = httpContext?.User;

        Guid? actorId = null;
        if (Guid.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedId))
        {
            actorId = parsedId;
        }

        var rawEmail = user?.FindFirstValue(ClaimTypes.Email);
        var maskedEmail = MaskEmail(rawEmail);

        var entry = new AuditLog
        {
            ActorId = actorId,
            ActorEmail = maskedEmail,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValues = SerializeAndMask(oldValues),
            NewValues = SerializeAndMask(newValues),
            IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Truncate(httpContext?.Request.Headers.UserAgent.ToString(), 500)
        };

        _db.AuditLogs.Add(entry);
        await _db.SaveChangesAsync(ct);
    }

    private static string? SerializeAndMask(object? value)
    {
        if (value is null) return null;

        var node = JsonSerializer.SerializeToNode(value, JsonOptions);
        if (node is null) return null;

        MaskNode(node);
        return node.ToJsonString(JsonOptions);
    }

    private static void MaskNode(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            foreach (var prop in obj.ToList())
            {
                if (prop.Value is null) continue;

                var keyLower = prop.Key.ToLowerInvariant();
                if (SensitiveKeys.Any(k => keyLower.Contains(k, StringComparison.Ordinal)))
                {
                    if (keyLower.Contains("email"))
                    {
                        obj[prop.Key] = MaskEmail(prop.Value.ToString());
                    }
                    else
                    {
                        obj[prop.Key] = "***";
                    }
                }
                else
                {
                    MaskNode(prop.Value);
                }
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item is not null) MaskNode(item);
            }
        }
    }

    private static string? MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return email;
        var atIndex = email.IndexOf('@');
        if (atIndex <= 1) return "***";
        return $"{email[0]}***{email[atIndex..]}";
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
