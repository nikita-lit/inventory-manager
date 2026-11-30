using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace IM.Worker;

public class LowStockReportJob( HttpClient http, string password, ILogger<LowStockReportJob> logger )
{
    // Throws when the report was certainly not saved, so it is safe to run again.
    public async Task RunAsync( CancellationToken stop )
    {
        // Logs in every time, the token does not live until the next night.
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue( "Bearer", await LoginAsync( stop ) );

        var products = await http.GetFromJsonAsync<List<LowStockProduct>>( "api/products/low-stock", stop ) ?? [];
        var report = new LowStockReportRequest( products.Select( x => x.Id ).ToList() );

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync( "api/reports/low-stock", report, stop );
        }
        catch ( Exception e ) when ( e is HttpRequestException or TaskCanceledException
                                     && !stop.IsCancellationRequested )
        {
            // Not repeated: the API may have saved the report before the connection broke.
            logger.LogError( e, "No answer from the API, the report may or may not have been saved." );
            return;
        }

        using ( response )
        {
            response.EnsureSuccessStatusCode();
        }

        logger.LogInformation( "Report saved, {Count} products below the minimum.", products.Count );
    }

    private async Task<string> LoginAsync( CancellationToken stop )
    {
        using var response = await http.PostAsJsonAsync( "api/auth/login", new LoginRequest( "service", password ),
            stop );
        response.EnsureSuccessStatusCode();

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>( stop );
        return login!.Token;
    }
}
