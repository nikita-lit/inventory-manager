using System.Net.Http.Headers;
using System.Net.Http.Json;
using IM.Api.Auth;
using IM.Core.Entities;
using IM.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IM.Api.Tests;

// The whole API in memory, with a database created by PostgresFixture and the accounts admin and service.
public class ApiFactory( InventoryDbContext db ) : WebApplicationFactory<Program>
{
    public const string Password = "test-password";
    public const string JwtKey = "a key for tests only, at least 32 bytes";

    protected override void ConfigureWebHost( IWebHostBuilder builder )
    {
        builder.UseSetting( "ConnectionStrings:Inventory", db.Database.GetConnectionString() );
        builder.UseSetting( "Database:ApplyMigrations", "true" );
        builder.UseSetting( "Jwt:Key", JwtKey );
        builder.UseSetting( "SeedUsers:Admin", Password );
        builder.UseSetting( "SeedUsers:Service", Password );
    }

    public async Task<string> LoginAsync( string username )
    {
        using var client = CreateClient();
        using var response = await client.PostAsJsonAsync( "/api/auth/login",
            new LoginRequest( username, Password ) );
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return login!.Token;
    }

    public HttpClient CreateClient( string token )
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue( "Bearer", token );
        return client;
    }

    public async Task<Product> AddProductAsync( string sku, int stock, int minimumStock = 0 )
    {
        var product = new Product
        {
            Sku = sku,
            Name = sku,
            Price = 1,
            MinimumStock = minimumStock,
            Category = new Category { Name = sku },
            Supplier = new Supplier { Name = sku }
        };
        if ( stock > 0 )
        {
            product.StockMovements.Add( new StockMovement
            {
                Direction = StockMovementDirection.Incoming,
                Quantity = stock
            } );
        }

        using var scope = Services.CreateScope();
        var scopedDb = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        scopedDb.Add( product );
        await scopedDb.SaveChangesAsync();
        return product;
    }
}
