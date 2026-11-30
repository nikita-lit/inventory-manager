using System.ComponentModel.DataAnnotations;
using IM.Api.Auth;

namespace IM.Api.Categories;

public record CategoryRequest( [Required, MaxLength( 100 )] string Name );

public record CategoryResponse( Guid Id, string Name );

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints( this IEndpointRouteBuilder app )
    {
        var group = app.MapGroup( "/api/categories" );

        group.MapGet( "", GetAll )
            .Produces<List<CategoryResponse>>();

        group.MapPost( "", Create )
            .Produces<CategoryResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        group.MapPut( "/{id:guid}", Update )
            .Produces<CategoryResponse>()
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        group.MapDelete( "/{id:guid}", Delete )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );
    }

    private static async Task<IResult> GetAll( CategoryService service, CancellationToken cancellationToken )
    {
        return Results.Ok( await service.GetAllAsync( cancellationToken ) );
    }

    private static async Task<IResult> Create( CategoryRequest request, CategoryService service,
        CancellationToken cancellationToken )
    {
        var category = await service.CreateAsync( request, cancellationToken );
        return Results.Json( category, statusCode: StatusCodes.Status201Created );
    }

    private static async Task<IResult> Update( Guid id, CategoryRequest request, CategoryService service,
        CancellationToken cancellationToken )
    {
        return Results.Ok( await service.UpdateAsync( id, request, cancellationToken ) );
    }

    private static async Task<IResult> Delete( Guid id, CategoryService service, CancellationToken cancellationToken )
    {
        await service.DeleteAsync( id, cancellationToken );
        return Results.NoContent();
    }
}
