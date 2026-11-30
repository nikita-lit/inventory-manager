using System.Net;
using System.Net.Http.Json;
using IM.Api.Reports;
using IM.Data;
using IM.Worker;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace IM.Api.Tests;

// The Worker's job against the real API.
public class LowStockReportJobTests( PostgresFixture postgres ) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string ReportPath = "/api/reports/low-stock";

    private InventoryDbContext _db = null!;
    private ApiFactory _api = null!;

    public async Task InitializeAsync()
    {
        _db = await postgres.CreateDbAsync();
        _api = new ApiFactory( _db );
    }

    public async Task DisposeAsync()
    {
        await _api.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Saves_a_report_of_products_below_the_minimum()
    {
        await _api.AddProductAsync( "LOW", stock: 4, minimumStock: 5 );
        await _api.AddProductAsync( "ENOUGH", stock: 5, minimumStock: 5 );

        await CreateJob( ApiFactory.Password ).RunAsync( CancellationToken.None );

        var summary = Assert.Single( await GetReportsAsync() );
        using var admin = await CreateAdminAsync();
        var report = await admin.GetFromJsonAsync<LowStockReportResponse>( $"{ReportPath}/{summary.Id}" );
        Assert.Equal( [new LowStockReportItemResponse( "LOW", "LOW", 4, 5 )], report!.Items );
    }

    [Fact]
    public async Task Saves_an_empty_report_when_nothing_is_low()
    {
        await CreateJob( ApiFactory.Password ).RunAsync( CancellationToken.None );

        Assert.Equal( 0, Assert.Single( await GetReportsAsync() ).ItemCount );
    }

    [Fact]
    public async Task Wrong_password_fails_and_saves_nothing()
    {
        await Assert.ThrowsAsync<HttpRequestException>(
            () => CreateJob( "wrong" ).RunAsync( CancellationToken.None ) );

        Assert.Empty( await GetReportsAsync() );
    }

    [Fact]
    public async Task Failing_to_read_products_can_be_repeated()
    {
        var job = CreateJob( ApiFactory.Password, HttpMethod.Get, () => throw new HttpRequestException() );

        await Assert.ThrowsAsync<HttpRequestException>( () => job.RunAsync( CancellationToken.None ) );
    }

    [Fact]
    public async Task Rejected_report_can_be_repeated()
    {
        var job = CreateJob( ApiFactory.Password, HttpMethod.Post,
            () => new HttpResponseMessage( HttpStatusCode.InternalServerError ) );

        await Assert.ThrowsAsync<HttpRequestException>( () => job.RunAsync( CancellationToken.None ) );
    }

    [Fact]
    public async Task Report_without_an_answer_is_not_repeated()
    {
        var brokenConnection = CreateJob( ApiFactory.Password, HttpMethod.Post,
            () => throw new HttpRequestException() );
        var timeout = CreateJob( ApiFactory.Password, HttpMethod.Post, () => throw new TaskCanceledException() );

        // Neither throws, so the Worker waits for the next night.
        await brokenConnection.RunAsync( CancellationToken.None );
        await timeout.RunAsync( CancellationToken.None );
    }

    private LowStockReportJob CreateJob( string password )
    {
        return new LowStockReportJob( _api.CreateClient(), password, NullLogger<LowStockReportJob>.Instance );
    }

    // A job whose requests with the given method, apart from the login, get the given answer.
    private LowStockReportJob CreateJob( string password, HttpMethod method, Func<HttpResponseMessage> answer )
    {
        var client = _api.CreateDefaultClient( new AnswerHandler( method, answer ) );
        return new LowStockReportJob( client, password, NullLogger<LowStockReportJob>.Instance );
    }

    private async Task<HttpClient> CreateAdminAsync()
    {
        return _api.CreateClient( await _api.LoginAsync( "admin" ) );
    }

    private async Task<List<LowStockReportSummary>> GetReportsAsync()
    {
        using var admin = await CreateAdminAsync();
        return ( await admin.GetFromJsonAsync<List<LowStockReportSummary>>( ReportPath ) )!;
    }

    private class AnswerHandler( HttpMethod method, Func<HttpResponseMessage> answer ) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync( HttpRequestMessage request,
            CancellationToken cancellationToken )
        {
            var isLogin = request.RequestUri!.AbsolutePath.EndsWith( "/login" );
            if ( request.Method == method && !isLogin )
                return answer();

            return await base.SendAsync( request, cancellationToken );
        }
    }
}
