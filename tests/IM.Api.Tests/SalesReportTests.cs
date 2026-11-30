using IM.Api.Errors;
using IM.Api.Products;
using IM.Api.Reports;
using IM.Core.Entities;
using IM.Data;
using Xunit;

namespace IM.Api.Tests;

// Runs on a real PostgreSQL in Docker, because the period and the totals are calculated in SQL.
public class SalesReportTests( PostgresFixture postgres ) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateOnly Day = new( 2026, 11, 10 );

    private readonly Category _tools = new() { Name = "Tools" };
    private readonly Category _garden = new() { Name = "Garden" };
    private readonly Supplier _supplier = new() { Name = "Supplier" };
    private InventoryDbContext _db = null!;
    private Product _hammer = null!;
    private Product _shovel = null!;

    public async Task InitializeAsync()
    {
        _db = await postgres.CreateDbAsync();
        _hammer = new Product { Sku = "HMR", Name = "Hammer", Price = 10, Category = _tools, Supplier = _supplier };
        _shovel = new Product { Sku = "SHV", Name = "Shovel", Price = 20, Category = _garden, Supplier = _supplier };
        _db.AddRange( _hammer, _shovel );
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Sums_quantity_and_price_by_category_and_product()
    {
        await SellAsync( "2026-11-10T12:00Z", _hammer, 2, 10.50m );
        await SellAsync( "2026-11-10T13:00Z", _hammer, 3, 9.99m );
        await SellAsync( "2026-11-10T14:00Z", _shovel, 1, 20 );

        var report = await GetAsync( Day, Day );

        Assert.Equal( 6, report.Quantity );
        Assert.Equal( 70.97m, report.Total );
        Assert.Equal( ["Garden", "Tools"], report.Categories.Select( x => x.CategoryName ) );
        var hammer = Assert.Single( report.Categories[1].Products );
        Assert.Equal( ( 5L, 50.97m ), ( hammer.Quantity, hammer.Total ) );
    }

    // Tallinn is UTC+2 in winter and UTC+3 in summer. In Santiago (UTC-4) the clocks go forward at
    // midnight on 2026-09-06, so that day starts at 01:00.
    [Theory]
    [InlineData( "Europe/Tallinn", "2026-11-10", "2026-11-09T21:59:59Z", false )]
    [InlineData( "Europe/Tallinn", "2026-11-10", "2026-11-09T22:00:00Z", true )]
    [InlineData( "Europe/Tallinn", "2026-11-10", "2026-11-10T21:59:59Z", true )]
    [InlineData( "Europe/Tallinn", "2026-11-10", "2026-11-10T22:00:00Z", false )]
    [InlineData( "Europe/Tallinn", "2026-07-10", "2026-07-09T20:59:59Z", false )]
    [InlineData( "Europe/Tallinn", "2026-07-10", "2026-07-09T21:00:00Z", true )]
    [InlineData( "Europe/Tallinn", "2026-07-10", "2026-07-10T20:59:59Z", true )]
    [InlineData( "Europe/Tallinn", "2026-07-10", "2026-07-10T21:00:00Z", false )]
    [InlineData( "America/Santiago", "2026-09-06", "2026-09-06T03:59:59Z", false )]
    [InlineData( "America/Santiago", "2026-09-06", "2026-09-06T04:00:00Z", true )]
    [InlineData( "America/Santiago", "2026-09-05", "2026-09-06T03:59:59Z", true )]
    [InlineData( "America/Santiago", "2026-09-05", "2026-09-06T04:00:00Z", false )]
    public async Task Counts_whole_days_in_shop_time( string zone, string day, string soldAt, bool isIncluded )
    {
        await SellAsync( soldAt, _hammer, 1, 10 );

        var report = await GetAsync( DateOnly.Parse( day ), DateOnly.Parse( day ), zone: zone );

        Assert.Equal( isIncluded, report.Quantity == 1 );
    }

    [Fact]
    public async Task Keeps_category_and_price_of_the_sale()
    {
        await SellAsync( "2026-11-10T12:00Z", _hammer, 1, 10 );
        _hammer.Category = _garden;
        _hammer.Price = 99;
        await _db.SaveChangesAsync();

        var tools = await GetAsync( Day, Day, _tools.Id );
        var garden = await GetAsync( Day, Day, _garden.Id );

        Assert.Equal( 10, tools.Total );
        Assert.Empty( garden.Categories );
    }

    [Theory]
    [InlineData( "2026-11-11", "2026-11-10" )]
    [InlineData( "1999-12-31", "2026-11-10" )]
    [InlineData( "2026-11-10", "9999-12-31" )]
    public async Task Rejects_an_invalid_period( string from, string to )
    {
        var error = await Assert.ThrowsAsync<ApiException>(
            () => GetAsync( DateOnly.Parse( from ), DateOnly.Parse( to ) ) );

        Assert.Equal( 400, error.StatusCode );
    }

    private Task<SalesReportResponse> GetAsync( DateOnly from, DateOnly to, Guid? categoryId = null,
        string zone = "Europe/Tallinn" )
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById( zone );
        var reports = new ReportService( _db, new ProductService( _db ), timeZone );
        return reports.GetSalesAsync( from, to, categoryId, CancellationToken.None );
    }

    private async Task SellAsync( string soldAt, Product product, int quantity, decimal price )
    {
        var line = new OrderLine
        {
            Product = product,
            Category = product.Category,
            Quantity = quantity,
            UnitPrice = price
        };
        _db.Add( new Order { CreatedAt = DateTimeOffset.Parse( soldAt ), Lines = [line] } );
        await _db.SaveChangesAsync();
    }
}
