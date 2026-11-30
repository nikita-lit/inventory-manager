using IM.Api.Errors;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Categories;

public class CategoryService( InventoryDbContext db )
{
    public Task<List<CategoryResponse>> GetAllAsync( CancellationToken cancellationToken )
    {
        return db.Categories
            .OrderBy( x => x.Name )
            .Select( x => new CategoryResponse( x.Id, x.Name ) )
            .ToListAsync( cancellationToken );
    }

    public async Task<CategoryResponse> CreateAsync( CategoryRequest request, CancellationToken cancellationToken )
    {
        var category = new Category();
        Apply( category, request );
        db.Categories.Add( category );
        await db.SaveChangesAsync( cancellationToken );
        return ToResponse( category );
    }

    public async Task<CategoryResponse> UpdateAsync( Guid id, CategoryRequest request,
        CancellationToken cancellationToken )
    {
        var category = await db.Categories.FindAsync( [id], cancellationToken );
        if ( category is null )
            throw ApiException.NotFound( "Category not found." );

        Apply( category, request );
        await db.SaveChangesAsync( cancellationToken );
        return ToResponse( category );
    }

    public async Task DeleteAsync( Guid id, CancellationToken cancellationToken )
    {
        var deleted = await db.Categories.Where( x => x.Id == id ).ExecuteDeleteAsync( cancellationToken );
        if ( deleted == 0 )
            throw ApiException.NotFound( "Category not found." );
    }

    private static void Apply( Category category, CategoryRequest request )
    {
        category.Name = request.Name;
    }

    private static CategoryResponse ToResponse( Category category )
    {
        return new CategoryResponse( category.Id, category.Name );
    }
}
