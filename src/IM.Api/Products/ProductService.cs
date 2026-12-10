using System.Linq.Expressions;
using IM.Api.Errors;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace IM.Api.Products;

public class ProductService( InventoryDbContext db )
{
    // Stock is never stored: it is always incoming minus outgoing movements.
    private static readonly Expression<Func<Product, ProductResponse>> ToResponse = x => new ProductResponse(
        x.Id,
        x.Sku,
        x.Name,
        x.Price,
        x.MinimumStock,
        x.CategoryId,
        x.Category.Name,
        x.SupplierId,
        x.Supplier.Name,
        x.StockMovements.Where( m => m.Direction == StockMovementDirection.Incoming ).Sum( m => (long)m.Quantity )
        - x.StockMovements.Where( m => m.Direction == StockMovementDirection.Outgoing ).Sum( m => (long)m.Quantity ),
        x.Version );

    public Task<List<ProductResponse>> GetAllAsync( Guid? category, string? search,
        CancellationToken cancellationToken )
    {
        var products = db.Products.AsQueryable();

        if ( category is not null )
            products = products.Where( x => x.CategoryId == category );

        if ( !string.IsNullOrWhiteSpace( search ) )
        {
            var term = search.Trim().ToLowerInvariant();
            products = products.Where( x => x.Name.ToLower().Contains( term ) || x.Sku.ToLower().Contains( term ) );
        }

        return products.OrderBy( x => x.Name ).Select( ToResponse ).ToListAsync( cancellationToken );
    }

    // shortcut: filters in memory to keep one stock formula, move to SQL when the catalog gets large.
    public async Task<List<ProductResponse>> GetLowStockAsync( CancellationToken cancellationToken )
    {
        var products = await GetAllAsync( null, null, cancellationToken );
        return products.Where( x => x.IsBelowMinimum ).ToList();
    }

    // Locks the products until the transaction ends, so parallel requests cannot spend the same stock.
    // The fixed order prevents deadlocks between orders that share products.
    public Task LockAsync( Guid[] ids, CancellationToken cancellationToken )
    {
        return db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Products" WHERE "Id" = ANY ({ids}) ORDER BY "Id" FOR UPDATE""", cancellationToken );
    }

    public async Task<ProductResponse> GetAsync( Guid id, CancellationToken cancellationToken )
    {
        var product = await db.Products.Where( x => x.Id == id ).Select( ToResponse )
            .SingleOrDefaultAsync( cancellationToken );
        if ( product is null )
            throw ApiException.NotFound( "Product not found." );

        return product;
    }

    public async Task<ProductResponse> CreateAsync( ProductRequest request, CancellationToken cancellationToken )
    {
        var product = new Product();
        Apply( product, request );
        db.Products.Add( product );
        await db.SaveChangesAsync( cancellationToken );
        return await GetAsync( product.Id, cancellationToken );
    }

    public async Task<ProductResponse> UpdateAsync( Guid id, UpdateProductRequest request,
        CancellationToken cancellationToken )
    {
        var product = await db.Products.FindAsync( [id], cancellationToken );
        if ( product is null )
            throw ApiException.NotFound( "Product not found." );

        // Checked here too, because EF skips the UPDATE and its token check when no field differs.
        if ( product.Version != request.Version )
            throw ApiException.Conflict( "The product was changed by someone else." );

        Apply( product, request );
        await db.SaveChangesAsync( cancellationToken );
        return await GetAsync( id, cancellationToken );
    }

    public async Task DeleteAsync( Guid id, CancellationToken cancellationToken )
    {
        try
        {
            var deleted = await db.Products.Where( x => x.Id == id ).ExecuteDeleteAsync( cancellationToken );
            if ( deleted == 0 )
                throw ApiException.NotFound( "Product not found." );
        }
        catch ( PostgresException e ) when ( e.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation )
        {
            throw ApiException.Conflict( "This product has stock movements or orders and cannot be deleted." );
        }
    }

    private static void Apply( Product product, ProductRequest request )
    {
        product.Sku = request.Sku;
        product.Name = request.Name;
        product.Price = request.Price;
        product.MinimumStock = request.MinimumStock;
        product.CategoryId = request.CategoryId;
        product.SupplierId = request.SupplierId;
    }
}
