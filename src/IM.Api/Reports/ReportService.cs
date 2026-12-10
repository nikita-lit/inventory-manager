using IM.Api.Errors;
using IM.Api.Products;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Reports;

public class ReportService( InventoryDbContext db, ProductService products, TimeZoneInfo shopTimeZone )
{
    // Saves current values; products restocked or deleted since the caller listed them are left out.
    public async Task<LowStockReportResponse> CreateLowStockAsync( LowStockReportRequest request,
        CancellationToken cancellationToken )
    {
        var lowStock = await products.GetLowStockAsync( cancellationToken );
        var requestedIds = request.ProductIds.ToHashSet();

        var report = new LowStockReport();
        foreach ( var product in lowStock.Where( x => requestedIds.Contains( x.Id ) ) )
        {
            report.Items.Add( new LowStockReportItem
            {
                Sku = product.Sku,
                ProductName = product.Name,
                Stock = product.Stock,
                MinimumStock = product.MinimumStock
            } );
        }

        db.LowStockReports.Add( report );
        await db.SaveChangesAsync( cancellationToken );
        return await GetLowStockAsync( report.Id, cancellationToken );
    }

    public Task<List<LowStockReportSummary>> GetAllLowStockAsync( CancellationToken cancellationToken )
    {
        return db.LowStockReports
            .OrderByDescending( x => x.CreatedAt )
            .Select( x => new LowStockReportSummary( x.Id, x.CreatedAt, x.Items.Count ) )
            .ToListAsync( cancellationToken );
    }

    public async Task<LowStockReportResponse> GetLowStockAsync( Guid id, CancellationToken cancellationToken )
    {
        var report = await db.LowStockReports
            .Where( x => x.Id == id )
            .Select( x => new LowStockReportResponse(
                x.Id,
                x.CreatedAt,
                x.Items
                    .OrderBy( i => i.ProductName )
                    .Select( i => new LowStockReportItemResponse( i.Sku, i.ProductName, i.Stock, i.MinimumStock ) )
                    .ToList() ) )
            .SingleOrDefaultAsync( cancellationToken );
        if ( report is null )
            throw ApiException.NotFound( "Report not found." );

        return report;
    }

    public async Task<SalesReportResponse> GetSalesAsync( DateOnly from, DateOnly to, Guid? categoryId,
        CancellationToken cancellationToken )
    {
        if ( from > to )
            throw ApiException.BadRequest( "The start date must not be after the end date." );

        if ( from.Year < 2000 || to.Year > 2100 )
            throw ApiException.BadRequest( "The dates must be between the years 2000 and 2100." );

        var start = StartOfDay( from );
        var end = StartOfDay( to.AddDays( 1 ) );
        var lines = db.OrderLines.Where( x => x.Order.CreatedAt >= start && x.Order.CreatedAt < end );

        // The category at the time of sale, the product may have been moved since.
        if ( categoryId is not null )
            lines = lines.Where( x => x.CategoryId == categoryId );

        var sales = await lines
            .GroupBy( x => new
            {
                x.CategoryId,
                CategoryName = x.Category.Name,
                x.ProductId,
                x.Product.Sku,
                ProductName = x.Product.Name
            } )
            .Select( g => new
            {
                g.Key,
                Quantity = g.Sum( x => (long)x.Quantity ),
                Total = g.Sum( x => x.Quantity * x.UnitPrice )
            } )
            .OrderBy( x => x.Key.CategoryName )
            .ThenBy( x => x.Key.ProductName )
            .ToListAsync( cancellationToken );

        var categories = new List<SalesCategoryResponse>();
        foreach ( var category in sales.GroupBy( x => new { x.Key.CategoryId, x.Key.CategoryName } ) )
        {
            var soldProducts = category
                .Select( x => new SalesProductResponse( x.Key.ProductId, x.Key.Sku, x.Key.ProductName, x.Quantity,
                    x.Total ) )
                .ToList();
            categories.Add( new SalesCategoryResponse( category.Key.CategoryId, category.Key.CategoryName,
                category.Sum( x => x.Quantity ), category.Sum( x => x.Total ), soldProducts ) );
        }

        return new SalesReportResponse( from, to, sales.Sum( x => x.Quantity ), sales.Sum( x => x.Total ),
            categories );
    }

    // The last days up to today, in the shop's time zone.
    public async Task<List<DailySalesResponse>> GetDailySalesAsync( int days, CancellationToken cancellationToken )
    {
        if ( days < 1 || days > 366 )
            throw ApiException.BadRequest( "days must be between 1 and 366." );

        var today = DateOnly.FromDateTime( TimeZoneInfo.ConvertTime( DateTimeOffset.UtcNow, shopTimeZone ).DateTime );
        var first = today.AddDays( 1 - days );
        var start = StartOfDay( first );
        var end = StartOfDay( today.AddDays( 1 ) );

        var lines = await db.OrderLines
            .Where( x => x.Order.CreatedAt >= start && x.Order.CreatedAt < end )
            .Select( x => new { x.Order.CreatedAt, x.Quantity, x.UnitPrice } )
            .ToListAsync( cancellationToken );

        var result = new List<DailySalesResponse>();
        for ( var date = first; date <= today; date = date.AddDays( 1 ) )
        {
            var sold = lines.Where( x => ToShopDate( x.CreatedAt ) == date ).ToList();
            result.Add( new DailySalesResponse( date, sold.Sum( x => (long)x.Quantity ),
                sold.Sum( x => x.Quantity * x.UnitPrice ) ) );
        }

        return result;
    }

    private DateOnly ToShopDate( DateTimeOffset moment )
    {
        return DateOnly.FromDateTime( TimeZoneInfo.ConvertTime( moment, shopTimeZone ).DateTime );
    }

    // The shop's calendar day: orders are stored in UTC, which would put sales after midnight on the previous day.
    private DateTimeOffset StartOfDay( DateOnly date )
    {
        var midnight = date.ToDateTime( TimeOnly.MinValue );

        // Not ConvertTimeToUtc, it throws in zones where clocks go forward at midnight.
        return new DateTimeOffset( midnight, shopTimeZone.GetUtcOffset( midnight ) ).ToUniversalTime();
    }
}
