using System;
using System.IO;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IM.Client.Api;

// Keeps a WebSocket to the API open while the user is logged in.
public class StockUpdates( ApiClient api )
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds( 5 );

    private CancellationTokenSource? _stop;

    public event Action<StockChanged>? Changed;

    // Messages may have been missed while disconnected, so the data must be reloaded.
    public event Action? Reconnected;

    public void Start()
    {
        Stop();
        _stop = new CancellationTokenSource();
        _ = RunAsync( _stop.Token );
    }

    public void Stop()
    {
        _stop?.Cancel();
        _stop = null;
    }

    private async Task RunAsync( CancellationToken stop )
    {
        var isFirstAttempt = true;
        while ( !stop.IsCancellationRequested )
        {
            try
            {
                using var socket = new ClientWebSocket();
                await socket.ConnectAsync( api.GetStockSocketUri(), stop );
                if ( !isFirstAttempt )
                    Reconnected?.Invoke();

                isFirstAttempt = false;
                await ReceiveAsync( socket, stop );
            }
            catch ( Exception e ) when ( e is WebSocketException or OperationCanceledException )
            {
                // Reconnects below. An expired token keeps failing until the user logs in again.
                isFirstAttempt = false;
            }

            try
            {
                await Task.Delay( RetryDelay, stop );
            }
            catch ( OperationCanceledException )
            {
                return;
            }
        }
    }

    private async Task ReceiveAsync( WebSocket socket, CancellationToken stop )
    {
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        while ( true )
        {
            var result = await socket.ReceiveAsync( buffer, stop );
            if ( result.MessageType == WebSocketMessageType.Close )
                return;

            message.Write( buffer, 0, result.Count );
            if ( !result.EndOfMessage )
                continue;

            var change = Parse( message.ToArray() );
            message.SetLength( 0 );

            // A message may arrive after the user has logged out.
            if ( change is not null && !stop.IsCancellationRequested )
                Changed?.Invoke( change );
        }
    }

    private static StockChanged? Parse( byte[] message )
    {
        try
        {
            return JsonSerializer.Deserialize( message, ApiJsonContext.Default.StockChanged );
        }
        catch ( JsonException )
        {
            return null;
        }
    }
}
