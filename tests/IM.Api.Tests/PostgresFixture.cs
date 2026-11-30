using IM.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace IM.Api.Tests;

// One PostgreSQL container for all tests of a class, with a new database for each test.
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder( "postgres:18" ).Build();

    public Task InitializeAsync()
    {
        return _postgres.StartAsync();
    }

    public Task DisposeAsync()
    {
        return _postgres.DisposeAsync().AsTask();
    }

    public async Task<InventoryDbContext> CreateDbAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder( _postgres.GetConnectionString() )
        {
            Database = Guid.NewGuid().ToString( "N" )
        };
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseNpgsql( connection.ConnectionString )
            .Options;
        var db = new InventoryDbContext( options );
        await db.Database.MigrateAsync();
        return db;
    }
}
