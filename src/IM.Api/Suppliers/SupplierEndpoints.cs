using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;

namespace IM.Api.Suppliers;

public record SupplierRequest(
    [Required, MaxLength( 200 )] string Name,
    [EmailAddress, MaxLength( 254 )] string? Email = null,
    [MaxLength( 50 )] string? Phone = null );

public record SupplierResponse( Guid Id, string Name, string? Email, string? Phone );

public static class SupplierEndpoints
{
    public static void MapSupplierEndpoints( this IEndpointRouteBuilder app )
    {
        var group = app.MapGroup( "/api/suppliers" );

        group.MapGet( "", GetAll )
            .Produces<List<SupplierResponse>>();

        group.MapPost( "", Create )
            .Produces<SupplierResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        group.MapPut( "/{id:guid}", Update )
            .Produces<SupplierResponse>()
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        group.MapDelete( "/{id:guid}", Delete )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );
    }

    private static async Task<IResult> GetAll( SupplierService service, CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetAllAsync( cancellationToken ) );
    }

    private static async Task<IResult> Create( SupplierRequest request, SupplierService service,
        CancellationToken cancellationToken )
    {
        var supplier = await service.CreateAsync( request, cancellationToken );
        return Results.Json( supplier, statusCode: StatusCodes.Status201Created );
    }

    private static async Task<IResult> Update( Guid id, SupplierRequest request, SupplierService service,
        CancellationToken cancellationToken )
    {
        return Results.Ok( await service.UpdateAsync( id, request, cancellationToken ) );
    }

    private static async Task<IResult> Delete( Guid id, SupplierService service, CancellationToken cancellationToken )
    {
        await service.DeleteAsync( id, cancellationToken );
        return Results.NoContent();
    }
}
