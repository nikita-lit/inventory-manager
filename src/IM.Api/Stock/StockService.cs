using IM.Api.Errors;
using IM.Api.Products;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Stock;

public class StockService( InventoryDbContext db, ProductService products )
{
    public async Task<StockMovementResponse> CreateMovementAsync( StockMovementRequest request,
        CancellationToken cancellationToken )
    {
        await using var transaction = await db.Database.BeginTransactionAsync( cancellationToken );

        // Lock the product row so parallel outgoing movements cannot both spend the same stock.
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Products" WHERE "Id" = {request.ProductId} FOR UPDATE""", cancellationToken );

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

        return new StockMovementResponse( movement.Id, movement.ProductId, movement.Direction, movement.Quantity,
            movement.OccurredAt, movement.Reason, product.Stock );
    }
}
