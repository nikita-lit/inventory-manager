using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;

namespace IM.Api.Reports;

public record LowStockReportRequest( [Required] List<Guid> ProductIds );

public record LowStockReportSummary( Guid Id, DateTimeOffset CreatedAt, int ItemCount );

public record LowStockReportResponse( Guid Id, DateTimeOffset CreatedAt, List<LowStockReportItemResponse> Items );

public record LowStockReportItemResponse( string Sku, string ProductName, long Stock, int MinimumStock );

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
