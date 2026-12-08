using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Focal.Tests.TestHelpers;

public sealed class SqliteTestDbFactory : IDbContextFactory<FocalDbContext>, IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<FocalDbContext> _options;

    private SqliteTestDbFactory(SqliteConnection connection, DbContextOptions<FocalDbContext> options)
    {
        _connection = connection;
        _options = options;
    }

    public static async Task<SqliteTestDbFactory> CreateAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<FocalDbContext>()
            .UseSqlite(connection)
            .Options;

        var factory = new SqliteTestDbFactory(connection, options);
        await using var db = factory.CreateDbContext();
        await db.Database.MigrateAsync();
        return factory;
    }

    public FocalDbContext CreateDbContext() => new(_options);

    public async Task<ApplicationUser> SeedUserAsync(string email = "student@focal.test")
    {
        await using var db = CreateDbContext();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            DisplayName = "Test Student"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }
}
