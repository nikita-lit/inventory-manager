using IM.Api.Errors;
using IM.Api.Products;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Reports;

public class ReportService( InventoryDbContext db, ProductService products )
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
}
