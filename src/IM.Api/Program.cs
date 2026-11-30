using IM.Api.Auth;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api;

public class Program
{
    public static void Main( string[] args )
    {
        var builder = WebApplication.CreateBuilder( args );

        var connectionString = builder.Configuration.GetConnectionString( "Inventory" )
            ?? throw new InvalidOperationException( "ConnectionStrings:Inventory is required." );
        builder.Services.AddDbContext<InventoryDbContext>( options => options.UseNpgsql( connectionString ) );

        builder.Services.AddAuth( builder.Configuration );
        builder.Services.AddValidation();

        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();

        var app = builder.Build();

        if ( builder.Configuration.GetValue<bool>( "Database:ApplyMigrations" ) )
        {
            using var scope = app.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.Migrate();
            scope.ServiceProvider.GetRequiredService<AuthService>().SeedUsers();
        }

        // Configure the HTTP request pipeline.
        if ( app.Environment.IsDevelopment() )
        {
            app.MapOpenApi().AllowAnonymous();
        }

        app.UseHttpsRedirection();

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapAuthEndpoints();

        app.Run();
    }
}
