using IM.Api.Errors;

namespace IM.Api.Categories;

public static class CategoryFilter
{
    // Not bound as Guid, because "?category=" must mean no filter.
    public static Guid? Parse( string? category )
    {
        if ( string.IsNullOrEmpty( category ) )
            return null;

        if ( !Guid.TryParse( category, out var id ) )
            throw ApiException.BadRequest( "Category must be a valid ID." );

        return id;
    }
}
