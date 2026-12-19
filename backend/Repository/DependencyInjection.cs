using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the DbContext (SQLite) and the repositories.
    /// A relative "Data Source" (e.g. "app.db") is resolved against the web project's content root,
    /// so the app and the EF Core tools always use the same database file (Presentation/app.db).
    /// </summary>
    public static IServiceCollection AddRepository(this IServiceCollection services, string connectionString, string contentRootPath)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);

        if (!string.IsNullOrWhiteSpace(builder.DataSource) &&
            !builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase) &&
            !Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRootPath, builder.DataSource));
        }

        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(builder.ToString()));

        services.AddScoped<IAuthRepository, AuthRepository>();

        return services;
    }
}
