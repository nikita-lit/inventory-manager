using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;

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
    }

    private static async Task<IResult> Create( OrderRequest request, OrderService service,
        CancellationToken cancellationToken )
    {
        var order = await service.CreateAsync( request, cancellationToken );
        return Results.Json( order, statusCode: StatusCodes.Status201Created );
    }
}
