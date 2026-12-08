using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;
using IM.Api.Errors;
using IM.Core.Entities;

namespace IM.Api.Stock;

public record StockMovementRequest(
    Guid ProductId,
    StockMovementDirection Direction,
    [Range( 1, int.MaxValue )] int Quantity,
    [MaxLength( 500 )] string? Reason = null );

// Stock is the product stock after the movement.
public record StockMovementResponse(
    Guid Id,
    Guid ProductId,
    StockMovementDirection Direction,
    int Quantity,
    DateTimeOffset OccurredAt,
    string? Reason,
    long Stock );

// OrderId is set when the movement comes from an order.
public record StockMovementHistoryItem(
    Guid Id,
    Guid ProductId,
    string Sku,
    string ProductName,
    StockMovementDirection Direction,
    int Quantity,
    DateTimeOffset OccurredAt,
    string? Reason,
    Guid? OrderId );

public static class StockEndpoints
{
    public static void MapStockEndpoints( this IEndpointRouteBuilder app )
    {
        app.MapPost( "/api/stock-movements", Create )
            .Produces<StockMovementResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Staff );

        app.MapGet( "/api/stock-movements", GetHistory )
            .Produces<List<StockMovementHistoryItem>>()
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .RequireAuthorization( Policies.Staff );
    }

    // Newest first; take limits the answer, so the history can grow without slowing the page.
    private static async Task<IResult> GetHistory( Guid? productId, int? take, StockService service,
        CancellationToken cancellationToken )
    {
        var limit = HistoryLimit.Parse( take );
        return Results.Ok( await service.GetHistoryAsync( productId, limit, cancellationToken ) );
    }

    private static async Task<IResult> Create( StockMovementRequest request, StockService service,
        CancellationToken cancellationToken )
    {
        var movement = await service.CreateMovementAsync( request, cancellationToken );
        return Results.Json( movement, statusCode: StatusCodes.Status201Created );
    }
}
