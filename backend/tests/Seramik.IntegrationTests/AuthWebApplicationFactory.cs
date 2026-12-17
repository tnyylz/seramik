using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Seramik.IntegrationTests;

public sealed class AuthWebApplicationFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot;
    private readonly int _rateLimitPermitCount;

    public AuthWebApplicationFactory(int rateLimitPermitCount = 100)
    {
        _rateLimitPermitCount = rateLimitPermitCount;
        _tempRoot = Path.Combine(Path.GetTempPath(), "seramik_auth_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);

        var dbName = new NpgsqlConnectionStringBuilder(TestDatabaseFixture.TestConnectionString).Database ?? string.Empty;
        if (!dbName.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Test factory yalnızca '_test' DB ile çalışabilir. Mevcut: '{dbName}'");
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = TestDatabaseFixture.TestConnectionString,
                ["Storage:RootPath"] = Path.Combine(_tempRoot, "uploads"),
                ["Email:FileOutputPath"] = Path.Combine(_tempRoot, "mail"),
                ["Auth:RequireAdminTwoFactor"] = "true",
                ["Auth:RateLimitPermitCount"] = _rateLimitPermitCount.ToString(),
                ["Cors:AllowedOrigins:0"] = "http://localhost:3000"
            });
        });
    }

    public new void Dispose()
    {
        base.Dispose();
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); } catch { }
        }
    }
}
