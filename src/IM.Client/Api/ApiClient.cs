using System;
using System.Collections.Generic;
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

        using var response = await SendAsync( request );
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

    private async Task<T> GetAsync<T>( string path, JsonTypeInfo<T> type )
    {
        using var response = await SendAsync( new HttpRequestMessage( HttpMethod.Get, path ) );
        if ( response.StatusCode == HttpStatusCode.Unauthorized )
        {
            SessionExpired?.Invoke();
            throw new ApiException( "Your session has expired." );
        }

        return await ReadAsync( response, type );
    }

    private async Task<HttpResponseMessage> SendAsync( HttpRequestMessage request )
    {
        try
        {
            return await _http.SendAsync( request );
        }
        catch ( Exception e ) when ( e is HttpRequestException or TaskCanceledException )
        {
            throw new ApiException( "Cannot reach the server." );
        }
    }

    private static async Task<T> ReadAsync<T>( HttpResponseMessage response, JsonTypeInfo<T> type )
    {
        if ( !response.IsSuccessStatusCode )
            throw new ApiException( $"The server returned an error ({(int)response.StatusCode})." );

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

    // shortcut: development addresses only, make configurable when the API is deployed.
    private static Uri GetBaseAddress()
    {
        // The Android emulator reaches the host machine through this address.
        if ( OperatingSystem.IsAndroid() )
            return new Uri( "http://10.0.2.2:5156" );

        return new Uri( "http://localhost:5156" );
    }
}
