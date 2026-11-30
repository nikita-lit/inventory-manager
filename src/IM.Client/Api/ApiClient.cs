using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;

namespace IM.Client.Api;

public class ApiClient
{
    private const string Unreachable = "Cannot reach the server.";

    private readonly HttpClient _http = new()
    {
        BaseAddress = GetBaseAddress(),
        Timeout = TimeSpan.FromSeconds( 15 )
    };

    public event Action? SessionExpired;

    public async Task LoginAsync( string username, string password )
    {
        var content = JsonContent.Create( new LoginRequest( username, password ),
            ApiJsonContext.Default.LoginRequest );
        var request = new HttpRequestMessage( HttpMethod.Post, "api/auth/login" ) { Content = content };

        using var response = await SendAsync( request, Unreachable );
        if ( response.StatusCode == HttpStatusCode.Unauthorized )
            throw new ApiException( "Wrong username or password." );
        if ( response.StatusCode == HttpStatusCode.TooManyRequests )
            throw new ApiException( "Too many login attempts. Try again in a minute." );

        var login = await ReadAsync( response, ApiJsonContext.Default.LoginResponse );
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue( "Bearer", login.Token );
    }

    public void Logout()
    {
        _http.DefaultRequestHeaders.Authorization = null;
    }

    public Task<List<Product>> GetProductsAsync( Guid? categoryId = null, string search = "" )
    {
        var path = $"api/products?category={categoryId}&search={Uri.EscapeDataString( search )}";
        return GetAsync( path, ApiJsonContext.Default.ListProduct );
    }

    public Task<List<Category>> GetCategoriesAsync()
    {
        return GetAsync( "api/categories", ApiJsonContext.Default.ListCategory );
    }

    public Task<List<Supplier>> GetSuppliersAsync()
    {
        return GetAsync( "api/suppliers", ApiJsonContext.Default.ListSupplier );
    }

    public Task<StockMovementResponse> CreateMovementAsync( StockMovementRequest movement )
    {
        var content = JsonContent.Create( movement, ApiJsonContext.Default.StockMovementRequest );
        return PostAsync( "api/stock-movements", content, ApiJsonContext.Default.StockMovementResponse );
    }

    public Task<OrderResponse> CreateOrderAsync( OrderRequest order )
    {
        var content = JsonContent.Create( order, ApiJsonContext.Default.OrderRequest );
        return PostAsync( "api/orders", content, ApiJsonContext.Default.OrderResponse );
    }

    private Task<T> GetAsync<T>( string path, JsonTypeInfo<T> type )
    {
        return SendAuthorizedAsync( new HttpRequestMessage( HttpMethod.Get, path ), type, Unreachable );
    }

    private Task<T> PostAsync<T>( string path, HttpContent content, JsonTypeInfo<T> type )
    {
        // The connection may break after the server has already saved the data.
        return SendAuthorizedAsync( new HttpRequestMessage( HttpMethod.Post, path ) { Content = content }, type,
            $"{Unreachable} Check whether the change was saved before trying again." );
    }

    private async Task<T> SendAuthorizedAsync<T>( HttpRequestMessage request, JsonTypeInfo<T> type,
        string unreachableMessage )
    {
        using var response = await SendAsync( request, unreachableMessage );
        if ( response.StatusCode == HttpStatusCode.Unauthorized )
        {
            SessionExpired?.Invoke();
            throw new ApiException( "Your session has expired." );
        }

        if ( response.StatusCode == HttpStatusCode.Forbidden )
            throw new ApiException( "You do not have permission to do this." );

        return await ReadAsync( response, type );
    }

    private async Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, string unreachableMessage )
    {
        try
        {
            return await _http.SendAsync( request );
        }
        catch ( Exception e ) when ( e is HttpRequestException or TaskCanceledException )
        {
            throw new ApiException( unreachableMessage );
        }
    }

    private static async Task<T> ReadAsync<T>( HttpResponseMessage response, JsonTypeInfo<T> type )
    {
        if ( !response.IsSuccessStatusCode )
            throw new ApiException( await ReadErrorAsync( response ) );

        try
        {
            var result = await response.Content.ReadFromJsonAsync( type );
            if ( result is not null )
                return result;
        }
        catch ( JsonException )
        {
        }

        throw new ApiException( "The server returned an unexpected response." );
    }

    private static async Task<string> ReadErrorAsync( HttpResponseMessage response )
    {
        var message = $"The server returned an error ({(int)response.StatusCode}).";
        try
        {
            var problem = await response.Content.ReadFromJsonAsync( ApiJsonContext.Default.ProblemResponse );
            return problem?.Detail ?? problem?.Errors?.Values.FirstOrDefault()?.FirstOrDefault() ?? message;
        }
        catch ( JsonException )
        {
            return message;
        }
    }

    // shortcut: development addresses only, make configurable when the API is deployed.
    private static Uri GetBaseAddress()
    {
        // The Android emulator reaches the host machine through this address.
        if ( OperatingSystem.IsAndroid() )
            return new Uri( "http://10.0.2.2:5156" );

        return new Uri( "http://localhost:5156" );
    }
}
