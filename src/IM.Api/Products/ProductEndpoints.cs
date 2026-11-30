using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;
using IM.Api.Errors;

namespace IM.Api.Products;

public record ProductRequest(
    [Required, MaxLength( 50 )] string Sku,
    [Required, MaxLength( 200 )] string Name,
    [Range( 0.0, 1_000_000_000.0 )] decimal Price,
    [Range( 0, int.MaxValue )] int MinimumStock,
    Guid CategoryId,
    Guid SupplierId );

// Version is the concurrency token the client received with the product.
public record UpdateProductRequest( string Sku, string Name, decimal Price, int MinimumStock, Guid CategoryId,
    Guid SupplierId, uint Version )
    : ProductRequest( Sku, Name, Price, MinimumStock, CategoryId, SupplierId );

public record ProductResponse(
    Guid Id,
    string Sku,
    string Name,
    decimal Price,
    int MinimumStock,
    Guid CategoryId,
    string CategoryName,
    Guid SupplierId,
    string SupplierName,
    long Stock,
    uint Version )
{
    public bool IsBelowMinimum => Stock < MinimumStock;
}

public static class ProductEndpoints
{
    public static void MapProductEndpoints( this IEndpointRouteBuilder app )
    {
        var group = app.MapGroup( "/api/products" );

        group.MapGet( "", GetAll )
            .Produces<List<ProductResponse>>()
            .ProducesProblem( StatusCodes.Status400BadRequest );

        group.MapGet( "/low-stock", GetLowStock )
            .Produces<List<ProductResponse>>();

        group.MapGet( "/{id:guid}", Get )
            .Produces<ProductResponse>()
            .ProducesProblem( StatusCodes.Status404NotFound );

        group.MapPost( "", Create )
            .Produces<ProductResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        group.MapPut( "/{id:guid}", Update )
            .Produces<ProductResponse>()
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        group.MapDelete( "/{id:guid}", Delete )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );
    }

    private static async Task<IResult> GetAll( string? category, string? search, ProductService service,
        CancellationToken cancellationToken )
    {
        var categoryId = ParseCategory( category );
        return Results.Ok( await service.GetAllAsync( categoryId, search, cancellationToken ) );
    }

    // Not bound as Guid, because "?category=" must mean no filter.
    private static Guid? ParseCategory( string? category )
    {
        if ( string.IsNullOrEmpty( category ) )
            return null;

        if ( !Guid.TryParse( category, out var id ) )
            throw ApiException.BadRequest( "Category must be a valid ID." );

        return id;
    }

    private static async Task<IResult> GetLowStock( ProductService service, CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetLowStockAsync( cancellationToken ) );
    }

    private static async Task<IResult> Get( Guid id, ProductService service, CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetAsync( id, cancellationToken ) );
    }

    private static async Task<IResult> Create( ProductRequest request, ProductService service,
        CancellationToken cancellationToken )
    {
        var product = await service.CreateAsync( request, cancellationToken );
        return Results.Json( product, statusCode: StatusCodes.Status201Created );
    }

    private static async Task<IResult> Update( Guid id, UpdateProductRequest request, ProductService service,
        CancellationToken cancellationToken )
    {
        return Results.Ok( await service.UpdateAsync( id, request, cancellationToken ) );
    }

    private static async Task<IResult> Delete( Guid id, ProductService service, CancellationToken cancellationToken )
    {
        await service.DeleteAsync( id, cancellationToken );
        return Results.NoContent();
    }
}
