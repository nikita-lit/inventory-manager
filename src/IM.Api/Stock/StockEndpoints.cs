using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;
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

public static class StockEndpoints
{
    public static void MapStockEndpoints( this IEndpointRouteBuilder app )
    {
        app.MapPost( "/api/stock-movements", Create )
            .Produces<StockMovementResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Staff );
    }

    private static async Task<IResult> Create( StockMovementRequest request, StockService service,
        CancellationToken cancellationToken )
    {
        var movement = await service.CreateMovementAsync( request, cancellationToken );
        return Results.Json( movement, statusCode: StatusCodes.Status201Created );
    }
}
