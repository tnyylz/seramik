using Microsoft.EntityFrameworkCore;
using Seramik.Infrastructure.Persistence;

namespace Seramik.IntegrationTests;

public class TestDatabaseFixture
{
    public const string TestConnectionString =
        "Host=localhost;Port=5432;Database=seramik_test;Username=seramik_app;Password=seyma";

    public static AppDbContext CreateContext()
    {
        var cs = TestConnectionString;
        var dbName = new Npgsql.NpgsqlConnectionStringBuilder(cs).Database ?? string.Empty;
        if (!dbName.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Integration tests must only run against a database whose name ends with '_test'. Current DB: '{dbName}'");
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(TestConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new AppDbContext(options);
    }
}
