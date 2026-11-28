using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Infrastructure.Persistence;

namespace OrlaDesk.IntegrationTests.Persistence;

public sealed class PersistenceRegistrationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(" \t")]
    public void MissingConnectionReportsConfigurationErrorOnlyOnResolution(string? connectionString)
    {
        using var services = BuildServices(connectionString);
        using var scope = services.CreateScope();

        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>());

        Assert.Contains("ConnectionStrings:OrlaDesk", exception.Message);
    }

    [Fact]
    public void ConfiguredContextUsesSqlServerWithScopedLifetimeAndClosedConnection()
    {
        const string connectionString = "Server=orladesk-tests.invalid;Database=OrlaDeskExample;Integrated Security=true";
        using var services = BuildServices(connectionString);
        using var firstScope = services.CreateScope();
        using var secondScope = services.CreateScope();

        var db = firstScope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
        var connection = db.Database.GetDbConnection();

        Assert.True(db.Database.IsSqlServer());
        Assert.Equal("orladesk-tests.invalid", connection.DataSource);
        Assert.Equal("OrlaDeskExample", connection.Database);
        Assert.Equal(ConnectionState.Closed, connection.State);
        Assert.Same(db, firstScope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>());
        Assert.NotSame(db, secondScope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>());
    }

    private static ServiceProvider BuildServices(string? connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:OrlaDesk"] = connectionString })
            .Build();

        return new ServiceCollection().AddOrlaDeskPersistence(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
