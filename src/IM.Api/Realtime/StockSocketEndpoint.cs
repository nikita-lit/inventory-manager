using System.Security.Claims;
using IM.Api.Errors;

namespace IM.Api.Realtime;

public static class StockSocketEndpoint
{
    public const string Path = "/ws/stock";

    public static void MapStockSocket( this IEndpointRouteBuilder app )
    {
        app.Map( Path, Connect ).RequireAuthorization().ExcludeFromDescription();
    }

    private static async Task Connect( HttpContext context, StockConnections connections,
        IHostApplicationLifetime lifetime )
    {
        if ( !context.WebSockets.IsWebSocketRequest )
            throw ApiException.BadRequest( "A WebSocket connection is required." );

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( lifetime.ApplicationStopping );
        stop.CancelAfter( GetTimeLeft( context.User ) );

        var connection = new StockConnection( socket );
        connections.Add( connection );
        try
        {
            await connection.RunAsync( stop.Token );
        }
        finally
        {
            connections.Remove( connection );
        }
    }

    // The token is checked only when connecting, so the connection must not outlive it.
    private static TimeSpan GetTimeLeft( ClaimsPrincipal user )
    {
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds( long.Parse( user.FindFirstValue( "exp" )! ) );
        var timeLeft = expiresAt - DateTimeOffset.UtcNow;
        if ( timeLeft < TimeSpan.Zero )
            return TimeSpan.Zero;

        return timeLeft;
    }
}
