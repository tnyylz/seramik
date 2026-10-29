using Microsoft.EntityFrameworkCore;
using Seramik.Infrastructure.Persistence;

namespace Seramik.IntegrationTests;

public class TestDatabaseFixture
{
    public const string TestConnectionString =
        "Host=localhost;Port=5432;Database=seramik_test;Username=seramik_app;Password=seyma";

    public static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(TestConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new AppDbContext(options);
    }
}
