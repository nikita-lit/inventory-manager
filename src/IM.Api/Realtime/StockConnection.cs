using System.Net.WebSockets;
using System.Threading.Channels;

namespace IM.Api.Realtime;

public class StockConnection( WebSocket socket )
{
    // A WebSocket allows one send at a time, so messages are queued.
    private readonly Channel<byte[]> _messages = Channel.CreateBounded<byte[]>( 1000 );

    public void Send( byte[] message )
    {
        // Too slow to keep up: drop the client, it reconnects and reloads instead of missing changes.
        if ( !_messages.Writer.TryWrite( message ) )
            socket.Abort();
    }

    public async Task RunAsync( CancellationToken stop )
    {
        using var sendingStop = CancellationTokenSource.CreateLinkedTokenSource( stop );
        var sending = SendMessagesAsync( sendingStop.Token );
        var receiving = WaitForCloseAsync();

        await Task.WhenAny( sending, receiving );
        await sendingStop.CancelAsync();
        await sending;

        try
        {
            using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 5 ) );
            await socket.CloseOutputAsync( WebSocketCloseStatus.NormalClosure, null, timeout.Token );
            await receiving.WaitAsync( timeout.Token );
        }
        catch ( Exception e ) when ( e is WebSocketException or OperationCanceledException )
        {
            socket.Abort();
            await receiving;
        }
    }

    private async Task SendMessagesAsync( CancellationToken stop )
    {
        try
        {
            await foreach ( var message in _messages.Reader.ReadAllAsync( stop ) )
                await socket.SendAsync( message, WebSocketMessageType.Text, true, stop );
        }
        catch ( Exception e ) when ( e is WebSocketException or OperationCanceledException )
        {
            // The client is gone or the connection is being closed.
        }
    }

    // Clients send nothing, but a close is only noticed while receiving.
    private async Task WaitForCloseAsync()
    {
        var buffer = new byte[1024];
        try
        {
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync( buffer, CancellationToken.None );
            }
            while ( result.MessageType != WebSocketMessageType.Close );
        }
        catch ( Exception e ) when ( e is WebSocketException or OperationCanceledException )
        {
            // The client is gone.
        }
    }
}
