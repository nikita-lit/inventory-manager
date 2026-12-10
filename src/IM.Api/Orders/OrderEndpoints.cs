using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;
using IM.Api.Errors;

namespace IM.Api.Orders;

public record OrderRequest( [Required, MinLength( 1 ), MaxLength( 100 )] List<OrderLineRequest> Lines );

public record OrderLineRequest( Guid ProductId, [Range( 1, int.MaxValue )] int Quantity );

public record OrderResponse( Guid Id, DateTimeOffset CreatedAt, decimal Total, List<OrderLineResponse> Lines );

public record OrderLineResponse( Guid ProductId, string ProductName, int Quantity, decimal UnitPrice );

public static class OrderEndpoints
{
    public static void MapOrderEndpoints( this IEndpointRouteBuilder app )
    {
        app.MapPost( "/api/orders", Create )
            .Produces<OrderResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Staff );

        app.MapGet( "/api/orders", GetAll )
            .Produces<List<OrderResponse>>()
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .RequireAuthorization( Policies.Staff );
    }

    // Newest first, with their lines; from is inclusive and to exclusive.
    private static async Task<IResult> GetAll( DateTimeOffset? from, DateTimeOffset? to, int? take,
        OrderService service, CancellationToken cancellationToken )
    {
        var limit = HistoryLimit.Parse( take );
        HistoryLimit.CheckRange( from, to );
        return Results.Ok( await service.GetRecentAsync( from, to, limit, cancellationToken ) );
    }

    private static async Task<IResult> Create( OrderRequest request, OrderService service,
        CancellationToken cancellationToken )
    {
        var order = await service.CreateAsync( request, cancellationToken );
        return Results.Json( order, statusCode: StatusCodes.Status201Created );
    }
}
