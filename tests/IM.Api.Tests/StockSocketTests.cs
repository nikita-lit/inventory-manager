using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using IM.Api.Auth;
using IM.Api.Orders;
using IM.Api.Realtime;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace IM.Api.Tests;

public class StockSocketTests( PostgresFixture postgres ) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private InventoryDbContext _db = null!;
    private ApiFactory _api = null!;
    private string _token = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _db = await postgres.CreateDbAsync();
        _api = new ApiFactory( _db );
        _token = await _api.LoginAsync( "admin" );
        _client = _api.CreateClient( _token );
    }

    public async Task DisposeAsync()
    {
        await _api.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Order_sends_the_new_stock_of_every_product_to_every_client()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        var shovel = await _api.AddProductAsync( "SHV", 5 );
        using var first = await ConnectAsync( _token );
        using var second = await ConnectAsync( _token );

        var response = await OrderAsync( ( hammer.Id, 3 ), ( shovel.Id, 5 ) );

        Assert.Equal( HttpStatusCode.Created, response.StatusCode );
        foreach ( var socket in new[] { first, second } )
        {
            Assert.Equal( new StockChanged( hammer.Id, 7 ), await ReceiveAsync( socket ) );
            Assert.Equal( new StockChanged( shovel.Id, 0 ), await ReceiveAsync( socket ) );
        }
    }

    [Fact]
    public async Task Message_has_the_documented_json()
    {
        var hammer = await _api.AddProductAsync( "HMR", 0 );
        using var socket = await ConnectAsync( _token );

        await MoveAsync( hammer.Id, StockMovementDirection.Incoming, 4 );

        Assert.Equal( $$"""{"productId":"{{hammer.Id}}","quantity":4,"type":"StockChanged"}""",
            await ReceiveTextAsync( socket ) );
    }

    [Fact]
    public async Task Rejected_changes_send_nothing()
    {
        var hammer = await _api.AddProductAsync( "HMR", 2 );
        using var socket = await ConnectAsync( _token );

        Assert.Equal( HttpStatusCode.Conflict, ( await OrderAsync( ( hammer.Id, 3 ) ) ).StatusCode );
        Assert.Equal( HttpStatusCode.Conflict,
            ( await MoveAsync( hammer.Id, StockMovementDirection.Outgoing, 3 ) ).StatusCode );
        await MoveAsync( hammer.Id, StockMovementDirection.Outgoing, 1 );

        Assert.Equal( new StockChanged( hammer.Id, 1 ), await ReceiveAsync( socket ) );
    }

    [Fact]
    public async Task Parallel_changes_arrive_in_order()
    {
        var hammer = await _api.AddProductAsync( "HMR", 40 );
        using var socket = await ConnectAsync( _token );

        await Task.WhenAll( Enumerable.Range( 0, 40 ).Select( _ => OrderAsync( ( hammer.Id, 1 ) ) ) );

        var quantities = new List<long>();
        for ( var i = 0; i < 40; i++ )
            quantities.Add( ( await ReceiveAsync( socket ) ).Quantity );

        // Several changes may be saved before the first is sent, so values can repeat but never go back up.
        Assert.Equal( quantities.OrderDescending(), quantities );
        Assert.Equal( 0, quantities[^1] );
    }

    [Fact]
    public async Task Stock_is_read_under_the_lock_right_before_sending()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        using var socket = await ConnectAsync( _token );
        var sendLock = _api.Services.GetRequiredService<StockConnections>().SendLock;

        // Both orders are saved while nothing can be sent.
        await sendLock.WaitAsync();
        var orders = Task.WhenAll( OrderAsync( ( hammer.Id, 1 ) ), OrderAsync( ( hammer.Id, 1 ) ) );
        while ( await _db.StockMovements.CountAsync( x => x.OrderLineId != null ) < 2 )
            await Task.Delay( 20, Timeout( 10 ) );
        sendLock.Release();
        await orders;

        // Reading the stock before getting the lock would send 9 here.
        Assert.Equal( new StockChanged( hammer.Id, 8 ), await ReceiveAsync( socket ) );
        Assert.Equal( new StockChanged( hammer.Id, 8 ), await ReceiveAsync( socket ) );
    }

    [Fact]
    public async Task Failed_commit_sends_nothing()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        using var socket = await ConnectAsync( _token );
        await _db.Database.ExecuteSqlRawAsync( """
            CREATE FUNCTION fail() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION ''fail''; END';
            CREATE CONSTRAINT TRIGGER fail_on_commit AFTER INSERT ON "StockMovements"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION fail();
            """ );

        Assert.Equal( HttpStatusCode.InternalServerError, ( await OrderAsync( ( hammer.Id, 1 ) ) ).StatusCode );
        Assert.Equal( HttpStatusCode.InternalServerError,
            ( await MoveAsync( hammer.Id, StockMovementDirection.Incoming, 1 ) ).StatusCode );
        await _db.Database.ExecuteSqlRawAsync( """DROP TRIGGER fail_on_commit ON "StockMovements";""" );
        await MoveAsync( hammer.Id, StockMovementDirection.Incoming, 5 );

        Assert.Equal( new StockChanged( hammer.Id, 15 ), await ReceiveAsync( socket ) );
    }

    [Fact]
    public async Task Order_succeeds_after_a_client_disappeared()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        using var gone = await ConnectAsync( _token );
        using var alive = await ConnectAsync( _token );
        gone.Abort();

        var response = await OrderAsync( ( hammer.Id, 1 ) );

        Assert.Equal( HttpStatusCode.Created, response.StatusCode );
        Assert.Equal( new StockChanged( hammer.Id, 9 ), await ReceiveAsync( alive ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "not-a-token" )]
    public async Task Connection_requires_a_valid_token( string token )
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>( () => ConnectAsync( token ) );

        Assert.Contains( "401", error.Message );
    }

    [Fact]
    public async Task Token_in_the_url_is_accepted_only_by_the_socket()
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync( $"/api/products?access_token={_token}" );

        Assert.Equal( HttpStatusCode.Unauthorized, response.StatusCode );
    }

    [Fact]
    public async Task Plain_request_is_rejected()
    {
        var response = await _client.GetAsync( StockSocketEndpoint.Path );

        Assert.Equal( HttpStatusCode.BadRequest, response.StatusCode );
    }

    [Fact]
    public async Task Connection_ends_when_the_token_expires()
    {
        var admin = await _db.Users.AsNoTracking().SingleAsync( x => x.Username == "admin" );
        using var socket = await ConnectAsync( CreateToken( admin, DateTime.UtcNow.AddSeconds( 2 ) ) );

        var result = await socket.ReceiveAsync( new byte[1024], Timeout( 10 ) );

        Assert.Equal( WebSocketMessageType.Close, result.MessageType );
    }

    private Task<WebSocket> ConnectAsync( string token )
    {
        var uri = new Uri( $"ws://localhost{StockSocketEndpoint.Path}?access_token={token}" );
        return _api.Server.CreateWebSocketClient().ConnectAsync( uri, Timeout( 10 ) );
    }

    private Task<HttpResponseMessage> OrderAsync( params (Guid ProductId, int Quantity)[] lines )
    {
        var request = new OrderRequest(
            lines.Select( x => new OrderLineRequest( x.ProductId, x.Quantity ) ).ToList() );
        return _client.PostAsJsonAsync( "/api/orders", request );
    }

    private Task<HttpResponseMessage> MoveAsync( Guid productId, StockMovementDirection direction, int quantity )
    {
        return _client.PostAsJsonAsync( "/api/stock-movements",
            new { productId, direction = direction.ToString(), quantity } );
    }

    private static async Task<StockChanged> ReceiveAsync( WebSocket socket )
    {
        var text = await ReceiveTextAsync( socket );
        return JsonSerializer.Deserialize<StockChanged>( text, JsonSerializerOptions.Web )!;
    }

    private static async Task<string> ReceiveTextAsync( WebSocket socket )
    {
        var buffer = new byte[1024];
        var result = await socket.ReceiveAsync( buffer, Timeout( 10 ) );
        return Encoding.UTF8.GetString( buffer, 0, result.Count );
    }

    private static CancellationToken Timeout( int seconds )
    {
        return new CancellationTokenSource( TimeSpan.FromSeconds( seconds ) ).Token;
    }

    // Like a login token of this account, but with a chosen expiry.
    private static string CreateToken( User user, DateTime expiresAt )
    {
        var key = new SymmetricSecurityKey( Encoding.UTF8.GetBytes( ApiFactory.JwtKey ) );
        return new JsonWebTokenHandler().CreateToken( new SecurityTokenDescriptor
        {
            Issuer = AuthService.Issuer,
            Audience = AuthService.Issuer,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials( key, SecurityAlgorithms.HmacSha256 ),
            Subject = new ClaimsIdentity(
            [
                new Claim( JwtRegisteredClaimNames.Sub, user.Id.ToString() ),
                new Claim( AuthService.RoleClaim, user.Role.ToString() ),
                new Claim( AuthService.VersionClaim, user.TokenVersion.ToString() )
            ] )
        } );
    }
}
