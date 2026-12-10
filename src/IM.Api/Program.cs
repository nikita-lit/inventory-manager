using System.Text.Json.Serialization;
using IM.Api.Auth;
using IM.Api.Categories;
using IM.Api.Errors;
using IM.Api.Orders;
using IM.Api.Products;
using IM.Api.Realtime;
using IM.Api.Reports;
using IM.Api.Stock;
using IM.Api.Suppliers;
using IM.Data;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace IM.Api;

public class Program
{
    public static void Main( string[] args )
    {
        var builder = WebApplication.CreateBuilder( args );

        var connectionString = builder.Configuration.GetConnectionString( "Inventory" )
            ?? throw new InvalidOperationException( "ConnectionStrings:Inventory is required." );
        builder.Services.AddDbContext<InventoryDbContext>( options => options.UseNpgsql( connectionString ) );

        var timeZoneId = builder.Configuration["Shop:TimeZone"]
            ?? throw new InvalidOperationException( "Shop:TimeZone is required." );
        builder.Services.AddSingleton( TimeZoneInfo.FindSystemTimeZoneById( timeZoneId ) );

        builder.Services.AddAuth( builder.Configuration );
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();

        // The Browser client runs on another origin.
        var corsOrigins = builder.Configuration.GetSection( "Cors:Origins" ).Get<string[]>() ?? [];
        builder.Services.AddCors( options => options.AddDefaultPolicy( policy =>
            policy.WithOrigins( corsOrigins ).AllowAnyHeader().AllowAnyMethod() ) );

        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.ConfigureHttpJsonOptions( options =>
        {
            // A missing price or category must be an error, not a silent zero.
            options.SerializerOptions.RespectRequiredConstructorParameters = true;
            options.SerializerOptions.Converters.Add(
                new JsonStringEnumConverter( namingPolicy: null, allowIntegerValues: false ) );
        } );

        builder.Services.AddScoped<CategoryService>();
        builder.Services.AddScoped<SupplierService>();
        builder.Services.AddScoped<ProductService>();
        builder.Services.AddScoped<StockService>();
        builder.Services.AddScoped<OrderService>();
        builder.Services.AddScoped<ReportService>();
        builder.Services.AddSingleton<StockConnections>();
        builder.Services.AddScoped<StockNotifier>();

        // The document Swagger UI shows; the transformer adds the Authorize button for the JWT.
        builder.Services.AddOpenApi( AddBearerSecurity );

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
            // Before authorization: the page itself is static and needs no token.
            app.UseSwaggerUI( ShowOpenApiDocument );
        }

        app.UseExceptionHandler();
        app.UseCors();

        // HTTP clients drop the token on a redirect, so development stays on plain HTTP.
        if ( !app.Environment.IsDevelopment() )
            app.UseHttpsRedirection();

        // Pings find clients that disappeared without closing the connection.
        app.UseWebSockets( new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds( 30 ),
            KeepAliveTimeout = TimeSpan.FromSeconds( 15 )
        } );

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapAuthEndpoints();
        app.MapCategoryEndpoints();
        app.MapSupplierEndpoints();
        app.MapProductEndpoints();
        app.MapStockEndpoints();
        app.MapOrderEndpoints();
        app.MapReportEndpoints();
        app.MapStockSocket();

        app.Run();
    }

    private static void AddBearerSecurity( OpenApiOptions options )
    {
        options.AddDocumentTransformer<BearerSecurityTransformer>();
    }

    private static void ShowOpenApiDocument( SwaggerUIOptions options )
    {
        options.SwaggerEndpoint( "/openapi/v1.json", "Inventory Manager API" );
        options.DocumentTitle = "Inventory Manager API";
    }
}
