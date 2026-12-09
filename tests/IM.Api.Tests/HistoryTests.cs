using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IM.Api.Orders;
using IM.Api.Products;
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
    public async Task Deleting_a_product_preserves_its_movement_history()
    {
        var used = await _api.AddProductAsync( "WITH-HISTORY", 5 );
        var unused = await _api.AddProductAsync( "WITHOUT-HISTORY", 0 );

        using var rejected = await _admin.DeleteAsync( $"/api/products/{used.Id}" );
        Assert.Equal( HttpStatusCode.Conflict, rejected.StatusCode );
        var problem = await rejected.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal( "This product has stock movements or orders and cannot be deleted.", problem?.Detail );
        Assert.Single( await GetAsync<List<StockMovementHistoryItem>>( $"/api/stock-movements?productId={used.Id}" ) );

        using var deleted = await _admin.DeleteAsync( $"/api/products/{unused.Id}" );
        Assert.Equal( HttpStatusCode.NoContent, deleted.StatusCode );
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
    public async Task History_can_be_limited_to_a_time_range()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        await PostAsync( "/api/orders", new OrderRequest( [new OrderLineRequest( hammer.Id, 2 )] ) );
        var hourAgo = Moment( DateTimeOffset.UtcNow.AddHours( -1 ) );
        var inAnHour = Moment( DateTimeOffset.UtcNow.AddHours( 1 ) );

        var now = await GetAsync<List<StockMovementHistoryItem>>( $"/api/stock-movements?from={hourAgo}&to={inAnHour}" );
        var later = await GetAsync<List<StockMovementHistoryItem>>( $"/api/stock-movements?from={inAnHour}" );
        var before = await GetAsync<List<OrderResponse>>( $"/api/orders?to={hourAgo}" );
        var ordersNow = await GetAsync<List<OrderResponse>>( $"/api/orders?from={hourAgo}" );

        Assert.Equal( 2, now.Count );
        Assert.Empty( later );
        Assert.Empty( before );
        Assert.Single( ordersNow );
    }

    [Fact]
    public async Task Manual_movement_can_be_reversed_once()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        var delivery = await ( await PostAsync( "/api/stock-movements",
            new { productId = hammer.Id, direction = "Incoming", quantity = 5 } ) ).Content.ReadFromJsonAsync<StockMovementResponse>( Json );

        var reversal = await ( await PostAsync( $"/api/stock-movements/{delivery!.Id}/reversal", new { } ) )
            .Content.ReadFromJsonAsync<StockMovementResponse>( Json );
        var history = await GetAsync<List<StockMovementHistoryItem>>( $"/api/stock-movements?productId={hammer.Id}" );
        var again = await _admin.PostAsync( $"/api/stock-movements/{delivery.Id}/reversal", null );
        var ofReversal = await _admin.PostAsync( $"/api/stock-movements/{reversal!.Id}/reversal", null );

        Assert.Equal( ( StockMovementDirection.Outgoing, 5, 10L ), ( reversal.Direction, reversal.Quantity, reversal.Stock ) );
        Assert.Equal( delivery.Id, history[0].ReversedMovementId );
        Assert.True( history[1].IsReversed );
        Assert.False( history[0].IsReversed );
        Assert.Equal( HttpStatusCode.Conflict, again.StatusCode );
        Assert.Equal( HttpStatusCode.Conflict, ofReversal.StatusCode );
    }

    [Fact]
    public async Task Reversal_is_refused_for_orders_missing_stock_and_unknown_movements()
    {
        var hammer = await _api.AddProductAsync( "HMR", 10 );
        await PostAsync( "/api/orders", new OrderRequest( [new OrderLineRequest( hammer.Id, 2 )] ) );
        var history = await GetAsync<List<StockMovementHistoryItem>>( $"/api/stock-movements?productId={hammer.Id}" );

        var sale = await _admin.PostAsync( $"/api/stock-movements/{history[0].Id}/reversal", null );
        var firstDelivery = await _admin.PostAsync( $"/api/stock-movements/{history[1].Id}/reversal", null );
        var unknown = await _admin.PostAsync( $"/api/stock-movements/{Guid.NewGuid()}/reversal", null );

        Assert.Equal( HttpStatusCode.Conflict, sale.StatusCode );
        Assert.Equal( HttpStatusCode.Conflict, firstDelivery.StatusCode );
        Assert.Equal( HttpStatusCode.NotFound, unknown.StatusCode );
        Assert.Equal( 8, ( await GetAsync<ProductResponse>( $"/api/products/{hammer.Id}" ) ).Stock );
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
    [InlineData( "/api/orders?from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z" )]
    [InlineData( "/api/stock-movements?from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z" )]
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

    private static string Moment( DateTimeOffset moment ) => Uri.EscapeDataString( moment.ToString( "O" ) );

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
