using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OrlaDesk.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddOrlaDeskPersistence(
        this IServiceCollection services, IConfiguration configuration)
    {
        return services.AddDbContext<OrlaDeskDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("OrlaDesk");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Configuration key 'ConnectionStrings:OrlaDesk' is required.");
            }

            options.UseSqlServer(connectionString);
        });
    }
}
