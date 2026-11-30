using System.Collections.Concurrent;
using System.Text.Json;

namespace IM.Api.Realtime;

// shortcut: connections of this process only, use a shared message bus when the API runs in several instances.
public class StockConnections
{
    private readonly ConcurrentDictionary<StockConnection, bool> _connections = new();

    // Held while reading and sending the stock, so a newer value is never followed by an older one.
    public SemaphoreSlim SendLock { get; } = new( 1 );

    public void Add( StockConnection connection )
    {
        _connections.TryAdd( connection, true );
    }

    public void Remove( StockConnection connection )
    {
        _connections.TryRemove( connection, out _ );
    }

    public void Send( StockChanged change )
    {
        var message = JsonSerializer.SerializeToUtf8Bytes( change, JsonSerializerOptions.Web );
        foreach ( var connection in _connections.Keys )
            connection.Send( message );
    }
}
