using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;
using IM.Api.Categories;

namespace IM.Api.Reports;

public record LowStockReportRequest( [Required] List<Guid> ProductIds );

public record LowStockReportSummary( Guid Id, DateTimeOffset CreatedAt, int ItemCount );

public record LowStockReportResponse( Guid Id, DateTimeOffset CreatedAt, List<LowStockReportItemResponse> Items );

public record LowStockReportItemResponse( string Sku, string ProductName, long Stock, int MinimumStock );

// From and To are whole days, both included.
public record SalesReportResponse( DateOnly From, DateOnly To, long Quantity, decimal Total,
    List<SalesCategoryResponse> Categories );

public record SalesCategoryResponse( Guid CategoryId, string CategoryName, long Quantity, decimal Total,
    List<SalesProductResponse> Products );

public record SalesProductResponse( Guid ProductId, string Sku, string ProductName, long Quantity, decimal Total );

// One entry for every day of the period, also for days without sales.
public record DailySalesResponse( DateOnly Date, long Quantity, decimal Total );

public static class ReportEndpoints
{
    public static void MapReportEndpoints( this IEndpointRouteBuilder app )
    {
        var group = app.MapGroup( "/api/reports/low-stock" );

        group.MapPost( "", CreateLowStock )
            .Produces<LowStockReportResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .RequireAuthorization( Policies.Service );

        group.MapGet( "", GetAllLowStock )
            .Produces<List<LowStockReportSummary>>()
            .RequireAuthorization( Policies.Admin );

        group.MapGet( "/{id:guid}", GetLowStock )
            .Produces<LowStockReportResponse>()
            .ProducesProblem( StatusCodes.Status404NotFound )
            .RequireAuthorization( Policies.Admin );

        app.MapGet( "/api/reports/sales/daily", GetDailySales )
            .Produces<List<DailySalesResponse>>()
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .RequireAuthorization( Policies.Admin );

        app.MapGet( "/api/reports/sales", GetSales )
            .Produces<SalesReportResponse>()
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .RequireAuthorization( Policies.Admin );
    }

    private static async Task<IResult> GetDailySales( int? days, ReportService service,
        CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetDailySalesAsync( days ?? 30, cancellationToken ) );
    }

    private static async Task<IResult> GetSales( DateOnly from, DateOnly to, string? category,
        ReportService service, CancellationToken cancellationToken )
    {
        var categoryId = CategoryFilter.Parse( category );
        return Results.Ok( await service.GetSalesAsync( from, to, categoryId, cancellationToken ) );
    }

    private static async Task<IResult> CreateLowStock( LowStockReportRequest request, ReportService service,
        CancellationToken cancellationToken )
    {
        var report = await service.CreateLowStockAsync( request, cancellationToken );
        return Results.Json( report, statusCode: StatusCodes.Status201Created );
    }

    private static async Task<IResult> GetAllLowStock( ReportService service, CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetAllLowStockAsync( cancellationToken ) );
    }

    private static async Task<IResult> GetLowStock( Guid id, ReportService service,
        CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetLowStockAsync( id, cancellationToken ) );
    }
}
