using IM.Api.Errors;
using IM.Api.Products;
using IM.Api.Realtime;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Orders;

public class OrderService( InventoryDbContext db, ProductService products, StockNotifier notifier )
{
    public async Task<List<OrderResponse>> GetRecentAsync( DateTimeOffset? from, DateTimeOffset? to, int take,
        CancellationToken cancellationToken )
    {
        var query = db.Orders.AsQueryable();

        // PostgreSQL accepts only UTC values for timestamptz.
        if ( from is not null )
            query = query.Where( x => x.CreatedAt >= from.Value.ToUniversalTime() );
        if ( to is not null )
            query = query.Where( x => x.CreatedAt < to.Value.ToUniversalTime() );

        var orders = await query
            .OrderByDescending( x => x.CreatedAt )
            .Take( take )
            .Select( x => new
            {
                x.Id,
                x.CreatedAt,
                Lines = x.Lines
                    .Select( l => new OrderLineResponse( l.ProductId, l.Product.Name, l.Quantity, l.UnitPrice ) )
                    .ToList()
            } )
            .ToListAsync( cancellationToken );

        var result = new List<OrderResponse>();
        foreach ( var order in orders )
        {
            var total = order.Lines.Sum( x => x.Quantity * x.UnitPrice );
            result.Add( new OrderResponse( order.Id, order.CreatedAt, total, order.Lines ) );
        }

        return result;
    }

    public async Task<OrderResponse> CreateAsync( OrderRequest request, CancellationToken cancellationToken )
    {
        // JSON may contain null elements despite the non-nullable type.
        if ( request.Lines.Any( x => x is null ) )
            throw ApiException.BadRequest( "An order line cannot be empty." );

        var productIds = request.Lines.Select( x => x.ProductId ).ToArray();
        if ( productIds.Distinct().Count() != productIds.Length )
            throw ApiException.BadRequest( "Each product can appear in the order only once." );

        await using var transaction = await db.Database.BeginTransactionAsync( cancellationToken );
        await products.LockAsync( productIds, cancellationToken );

        var order = new Order();
        var lines = new List<OrderLineResponse>();
        var shortages = new List<string>();

        foreach ( var line in request.Lines )
        {
            var product = await products.GetAsync( line.ProductId, cancellationToken );
            if ( product.Stock < line.Quantity )
                shortages.Add( $"{product.Name} (requested {line.Quantity}, available {product.Stock})" );

            order.Lines.Add( CreateLine( order, product, line.Quantity ) );
            lines.Add( new OrderLineResponse( product.Id, product.Name, line.Quantity, product.Price ) );
        }

        // Leaving without a commit rolls the transaction back.
        if ( shortages.Count > 0 )
            throw ApiException.Conflict( $"Not enough stock: {string.Join( ", ", shortages )}." );

        db.Orders.Add( order );
        await db.SaveChangesAsync( cancellationToken );
        await transaction.CommitAsync( cancellationToken );
        await notifier.NotifyAsync( productIds );

        var total = lines.Sum( x => x.Quantity * x.UnitPrice );
        return new OrderResponse( order.Id, order.CreatedAt, total, lines );
    }

    private static OrderLine CreateLine( Order order, ProductResponse product, int quantity )
    {
        return new OrderLine
        {
            ProductId = product.Id,
            CategoryId = product.CategoryId,
            Quantity = quantity,
            UnitPrice = product.Price,
            StockMovement = new StockMovement
            {
                ProductId = product.Id,
                Direction = StockMovementDirection.Outgoing,
                Quantity = quantity,
                OccurredAt = order.CreatedAt
            }
        };
    }
}
