using IM.Api.Errors;
using IM.Api.Products;
using IM.Api.Realtime;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Stock;

public class StockService( InventoryDbContext db, ProductService products, StockNotifier notifier )
{
    public Task<List<StockMovementHistoryItem>> GetHistoryAsync( Guid? productId, DateTimeOffset? from,
        DateTimeOffset? to, int take, CancellationToken cancellationToken )
    {
        var movements = db.StockMovements.AsQueryable();
        if ( productId is not null )
            movements = movements.Where( x => x.ProductId == productId );

        // PostgreSQL accepts only UTC values for timestamptz.
        if ( from is not null )
            movements = movements.Where( x => x.OccurredAt >= from.Value.ToUniversalTime() );
        if ( to is not null )
            movements = movements.Where( x => x.OccurredAt < to.Value.ToUniversalTime() );

        return movements
            .OrderByDescending( x => x.OccurredAt )
            .Take( take )
            .Select( x => new StockMovementHistoryItem( x.Id, x.ProductId, x.Product.Sku, x.Product.Name, x.Direction,
                x.Quantity, x.OccurredAt, x.Reason, x.OrderLine == null ? null : x.OrderLine.OrderId,
                x.ReversedMovementId, x.Reversal != null ) )
            .ToListAsync( cancellationToken );
    }

    public Task<StockMovementResponse> CreateMovementAsync( StockMovementRequest request,
        CancellationToken cancellationToken )
    {
        var movement = new StockMovement
        {
            ProductId = request.ProductId,
            Direction = request.Direction,
            Quantity = request.Quantity,
            Reason = request.Reason
        };
        return SaveAsync( movement, cancellationToken );
    }

    // Adds the opposite movement, so a mistake is corrected and both stay in the history.
    public async Task<StockMovementResponse> ReverseAsync( Guid id, CancellationToken cancellationToken )
    {
        var original = await db.StockMovements.AsNoTracking().FirstOrDefaultAsync( x => x.Id == id, cancellationToken );
        if ( original is null )
            throw ApiException.NotFound( "Stock movement not found." );
        if ( original.OrderLineId is not null )
            throw ApiException.Conflict( "Movements from orders cannot be reversed." );
        if ( original.ReversedMovementId is not null )
            throw ApiException.Conflict( "A reversal cannot be reversed." );

        var direction = StockMovementDirection.Incoming;
        if ( original.Direction == StockMovementDirection.Incoming )
            direction = StockMovementDirection.Outgoing;

        var reversal = new StockMovement
        {
            ProductId = original.ProductId,
            Direction = direction,
            Quantity = original.Quantity,
            ReversedMovementId = original.Id
        };
        return await SaveAsync( reversal, cancellationToken );
    }

    private async Task<StockMovementResponse> SaveAsync( StockMovement movement, CancellationToken cancellationToken )
    {
        await using var transaction = await db.Database.BeginTransactionAsync( cancellationToken );

        await products.LockAsync( [movement.ProductId], cancellationToken );
        var product = await products.GetAsync( movement.ProductId, cancellationToken );
        if ( movement.Direction == StockMovementDirection.Outgoing && product.Stock < movement.Quantity )
            throw ApiException.Conflict( $"Not enough stock: {product.Stock} available." );

        // Checked under the product lock, so a double click cannot reverse the same movement twice.
        if ( movement.ReversedMovementId is not null &&
             await db.StockMovements.AnyAsync( x => x.ReversedMovementId == movement.ReversedMovementId, cancellationToken ) )
            throw ApiException.Conflict( "This movement is already reversed." );

        db.StockMovements.Add( movement );
        await db.SaveChangesAsync( cancellationToken );

        product = await products.GetAsync( movement.ProductId, cancellationToken );
        await transaction.CommitAsync( cancellationToken );
        await notifier.NotifyAsync( [movement.ProductId] );

        return new StockMovementResponse( movement.Id, movement.ProductId, movement.Direction, movement.Quantity,
            movement.OccurredAt, movement.Reason, product.Stock );
    }
}
