using IM.Api.Products;

namespace IM.Api.Realtime;

public class StockNotifier( StockConnections connections, ProductService products, ILogger<StockNotifier> logger )
{
    // Call after the commit. Never throws: the change is already saved and must not be reported as failed.
    public async Task NotifyAsync( IEnumerable<Guid> productIds )
    {
        await connections.SendLock.WaitAsync();
        try
        {
            foreach ( var id in productIds )
            {
                // Not the request's token: the others must hear about the change even if its author is gone.
                var product = await products.GetAsync( id, CancellationToken.None );
                connections.Send( new StockChanged( id, product.Stock ) );
            }
        }
        catch ( Exception e )
        {
            logger.LogError( e, "The stock change was saved, but the clients were not notified." );
        }
        finally
        {
            connections.SendLock.Release();
        }
    }
}
