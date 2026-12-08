using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IM.Api.Orders;
using IM.Api.Reports;
using IM.Api.Stock;
using IM.Core.Entities;
using IM.Data;
using Xunit;

namespace IM.Api.Tests;

public class HistoryTests( PostgresFixture postgres ) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    // The API sends enums as text.
    private static readonly JsonSerializerOptions Json = new( JsonSerializerOptions.Web )
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private InventoryDbContext _db = null!;
    private ApiFactory _api = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _db = await postgres.CreateDbAsync();
        _api = new ApiFactory( _db );
        _admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
    }

    public async Task DisposeAsync()
    {
        await _api.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Movement_history_is_newest_first_and_links_orders()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        var shovel = await _api.AddProductAsync( "SHV", 10 );
        await PostAsync( "/api/stock-movements", new { productId = hammer.Id, direction = "Incoming", quantity = 5, reason = "Delivery" } );
        var order = await ( await PostAsync( "/api/orders",
            new OrderRequest( [new OrderLineRequest( hammer.Id, 2 )] ) ) ).Content.ReadFromJsonAsync<OrderResponse>();

        var all = await GetAsync<List<StockMovementHistoryItem>>( "/api/stock-movements" );
        var forHammer = await GetAsync<List<StockMovementHistoryItem>>( $"/api/stock-movements?productId={hammer.Id}" );
        var latest = await GetAsync<List<StockMovementHistoryItem>>( "/api/stock-movements?take=1" );

        // Two initial deliveries, one manual delivery and one sale.
        Assert.Equal( 4, all.Count );
        Assert.Equal( all.OrderByDescending( x => x.OccurredAt ), all );
        Assert.Equal( [2, 5, 10], forHammer.Select( x => x.Quantity ) );
        Assert.Equal( ( StockMovementDirection.Outgoing, order!.Id, "HMR" ),
            ( latest.Single().Direction, latest.Single().OrderId, latest.Single().Sku ) );
        Assert.Equal( "Delivery", forHammer[1].Reason );
        Assert.Null( forHammer[1].OrderId );
        Assert.Contains( all, x => x.ProductId == shovel.Id );
    }

    [Fact]
    public async Task Order_list_has_lines_and_totals()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        var shovel = await _api.AddProductAsync( "SHV", 10 );
        await PostAsync( "/api/orders", new OrderRequest( [new OrderLineRequest( hammer.Id, 2 ), new OrderLineRequest( shovel.Id, 3 )] ) );
        await PostAsync( "/api/orders", new OrderRequest( [new OrderLineRequest( hammer.Id, 1 )] ) );

        var orders = await GetAsync<List<OrderResponse>>( "/api/orders" );

        Assert.Equal( [1m, 5m], orders.Select( x => x.Total ) );
        Assert.Equal( ["HMR", "SHV"], orders[1].Lines.Select( x => x.ProductName ).Order() );
    }

    [Fact]
    public async Task Daily_sales_cover_every_day_including_today()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        await PostAsync( "/api/orders", new OrderRequest( [new OrderLineRequest( hammer.Id, 3 )] ) );

        var days = await GetAsync<List<DailySalesResponse>>( "/api/reports/sales/daily?days=7" );

        Assert.Equal( 7, days.Count );
        Assert.Equal( days.OrderBy( x => x.Date ), days );
        Assert.Equal( ( 3L, 3m ), ( days[^1].Quantity, days[^1].Total ) );
        Assert.All( days.SkipLast( 1 ), x => Assert.Equal( 0, x.Quantity ) );
    }

    [Theory]
    [InlineData( "/api/stock-movements?take=0" )]
    [InlineData( "/api/stock-movements?take=501" )]
    [InlineData( "/api/orders?take=-1" )]
    [InlineData( "/api/reports/sales/daily?days=0" )]
    [InlineData( "/api/reports/sales/daily?days=367" )]
    public async Task Rejects_invalid_limits( string path )
    {
        Assert.Equal( HttpStatusCode.BadRequest, ( await _admin.GetAsync( path ) ).StatusCode );
    }

    [Theory]
    [InlineData( "/api/stock-movements" )]
    [InlineData( "/api/orders" )]
    [InlineData( "/api/reports/sales/daily" )]
    public async Task Service_account_cannot_read_history( string path )
    {
        using var service = _api.CreateClient( await _api.LoginAsync( "service" ) );

        Assert.Equal( HttpStatusCode.Forbidden, ( await service.GetAsync( path ) ).StatusCode );
    }

    private async Task<HttpResponseMessage> PostAsync( string path, object body )
    {
        var response = await _admin.PostAsJsonAsync( path, body );
        response.EnsureSuccessStatusCode();
        return response;
    }

    private async Task<T> GetAsync<T>( string path )
    {
        return ( await _admin.GetFromJsonAsync<T>( path, Json ) )!;
    }
}
