using IM.Api.Errors;
using IM.Api.Products;
using IM.Api.Realtime;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Stock;

public class StockService( InventoryDbContext db, ProductService products, StockNotifier notifier )
{
    public Task<List<StockMovementHistoryItem>> GetHistoryAsync( Guid? productId, int take,
        CancellationToken cancellationToken )
    {
        var movements = db.StockMovements.AsQueryable();
        if ( productId is not null )
            movements = movements.Where( x => x.ProductId == productId );

        return movements
            .OrderByDescending( x => x.OccurredAt )
            .Take( take )
            .Select( x => new StockMovementHistoryItem( x.Id, x.ProductId, x.Product.Sku, x.Product.Name, x.Direction,
                x.Quantity, x.OccurredAt, x.Reason, x.OrderLine == null ? null : x.OrderLine.OrderId ) )
            .ToListAsync( cancellationToken );
    }

    public async Task<StockMovementResponse> CreateMovementAsync( StockMovementRequest request,
        CancellationToken cancellationToken )
    {
        await using var transaction = await db.Database.BeginTransactionAsync( cancellationToken );

        await products.LockAsync( [request.ProductId], cancellationToken );
        var product = await products.GetAsync( request.ProductId, cancellationToken );
        if ( request.Direction == StockMovementDirection.Outgoing && product.Stock < request.Quantity )
            throw ApiException.Conflict( $"Not enough stock: {product.Stock} available." );

        var movement = new StockMovement
        {
            ProductId = request.ProductId,
            Direction = request.Direction,
            Quantity = request.Quantity,
            Reason = request.Reason
        };
        db.StockMovements.Add( movement );
        await db.SaveChangesAsync( cancellationToken );

        product = await products.GetAsync( request.ProductId, cancellationToken );
        await transaction.CommitAsync( cancellationToken );
        await notifier.NotifyAsync( [request.ProductId] );

        return new StockMovementResponse( movement.Id, movement.ProductId, movement.Direction, movement.Quantity,
            movement.OccurredAt, movement.Reason, product.Stock );
    }
}
