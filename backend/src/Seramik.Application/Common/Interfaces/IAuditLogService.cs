namespace Seramik.Application.Common.Interfaces;

public interface IAuditLogService
{
    Task LogAsync(
        string action,
        string entityType,
        string entityId,
        object? oldValues,
        object? newValues,
        CancellationToken ct = default);
}
