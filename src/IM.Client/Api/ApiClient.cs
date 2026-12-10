using System;
using System.Collections.Generic;
using System.Globalization;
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

    // The connection may break after the server has already saved the data.
    private const string MaybeSaved = $"{Unreachable} Check whether the change was saved before trying again.";

    private readonly HttpClient _http = new()
    {
        BaseAddress = GetBaseAddress(),
        Timeout = TimeSpan.FromSeconds( 15 )
    };

    public event Action? SessionExpired;

    public string? Username { get; private set; }
    public string? Role { get; private set; }

    public bool IsAdmin => Role == "Admin";
    public bool IsStaff => IsAdmin || Role == "WarehouseWorker";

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
        Role = login.Role;
        Username = username;
    }

    public Uri GetStockSocketUri()
    {
        var token = _http.DefaultRequestHeaders.Authorization?.Parameter
            ?? throw new InvalidOperationException( "Log in first." );
        var uri = new UriBuilder( _http.BaseAddress! )
        {
            Scheme = "ws",
            Path = "ws/stock",
            Query = $"access_token={Uri.EscapeDataString( token )}"
        };
        if ( _http.BaseAddress!.Scheme == Uri.UriSchemeHttps )
            uri.Scheme = "wss";

        return uri.Uri;
    }

    public void Logout()
    {
        _http.DefaultRequestHeaders.Authorization = null;
        Role = null;
        Username = null;
    }

    public Task<List<Product>> GetProductsAsync( Guid? categoryId = null, string search = "" )
    {
        var path = $"api/products?category={categoryId}&search={Uri.EscapeDataString( search )}";
        return GetAsync( path, ApiJsonContext.Default.ListProduct );
    }

    public Task<Product> GetProductAsync( Guid id )
    {
        return GetAsync( $"api/products/{id}", ApiJsonContext.Default.Product );
    }

    public Task<List<Category>> GetCategoriesAsync()
    {
        return GetAsync( "api/categories", ApiJsonContext.Default.ListCategory );
    }

    public Task<List<Supplier>> GetSuppliersAsync()
    {
        return GetAsync( "api/suppliers", ApiJsonContext.Default.ListSupplier );
    }

    public Task<List<StockMovementInfo>> GetMovementsAsync( Guid? productId = null, int take = 200,
        DateTime? from = null, DateTime? to = null )
    {
        // An empty productId would be rejected, so it is left out for the full history.
        var path = $"api/stock-movements?take={take}" + DateRange( from, to );
        if ( productId is not null )
            path += $"&productId={productId}";

        return GetAsync( path, ApiJsonContext.Default.ListStockMovementInfo );
    }

    public Task<List<OrderResponse>> GetOrdersAsync( int take = 200, DateTime? from = null, DateTime? to = null )
    {
        return GetAsync( $"api/orders?take={take}" + DateRange( from, to ), ApiJsonContext.Default.ListOrderResponse );
    }

    public Task<List<DailySales>> GetDailySalesAsync( int days = 30 )
    {
        return GetAsync( $"api/reports/sales/daily?days={days}", ApiJsonContext.Default.ListDailySales );
    }

    public Task<List<User>> GetUsersAsync()
    {
        return GetAsync( "api/users", ApiJsonContext.Default.ListUser );
    }

    // Accounts made here are always warehouse workers.
    public Task CreateUserAsync( CreateUserRequest user )
    {
        return SaveAsync( "api/users", null, JsonContent.Create( user, ApiJsonContext.Default.CreateUserRequest ) );
    }

    public Task ChangeUserRoleAsync( Guid id, string role )
    {
        return PutAsync( $"api/users/{id}/role", JsonContent.Create( new ChangeRoleRequest( role ),
            ApiJsonContext.Default.ChangeRoleRequest ) );
    }

    public Task ResetPasswordAsync( Guid id, string password )
    {
        return PutAsync( $"api/users/{id}/password", JsonContent.Create( new ResetPasswordRequest( password ),
            ApiJsonContext.Default.ResetPasswordRequest ) );
    }

    public Task DeleteUserAsync( Guid id )
    {
        return DeleteAsync( $"api/users/{id}" );
    }

    // The API ends every session of the account afterwards, this one included.
    public Task ChangeOwnPasswordAsync( string currentPassword, string newPassword )
    {
        return PutAsync( "api/users/me/password", JsonContent.Create(
            new ChangePasswordRequest( currentPassword, newPassword ), ApiJsonContext.Default.ChangePasswordRequest ) );
    }

    public Task<SalesReport> GetSalesReportAsync( DateOnly from, DateOnly to, Guid? categoryId )
    {
        var path = $"api/reports/sales?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&category={categoryId}";
        return GetAsync( path, ApiJsonContext.Default.SalesReport );
    }

    public Task<List<LowStockReportSummary>> GetLowStockReportsAsync()
    {
        return GetAsync( "api/reports/low-stock", ApiJsonContext.Default.ListLowStockReportSummary );
    }

    public Task<LowStockReport> GetLowStockReportAsync( Guid id )
    {
        return GetAsync( $"api/reports/low-stock/{id}", ApiJsonContext.Default.LowStockReport );
    }

    // A null ID creates a new record.
    public Task SaveProductAsync( Guid? id, ProductRequest product )
    {
        return SaveAsync( "api/products", id, JsonContent.Create( product, ApiJsonContext.Default.ProductRequest ) );
    }

    public Task SaveCategoryAsync( Guid? id, CategoryRequest category )
    {
        return SaveAsync( "api/categories", id,
            JsonContent.Create( category, ApiJsonContext.Default.CategoryRequest ) );
    }

    public Task SaveSupplierAsync( Guid? id, SupplierRequest supplier )
    {
        return SaveAsync( "api/suppliers", id,
            JsonContent.Create( supplier, ApiJsonContext.Default.SupplierRequest ) );
    }

    public Task DeleteProductAsync( Guid id )
    {
        return DeleteAsync( $"api/products/{id}" );
    }

    public Task DeleteCategoryAsync( Guid id )
    {
        return DeleteAsync( $"api/categories/{id}" );
    }

    public Task DeleteSupplierAsync( Guid id )
    {
        return DeleteAsync( $"api/suppliers/{id}" );
    }

    public Task<StockMovementResponse> CreateMovementAsync( StockMovementRequest movement )
    {
        var content = JsonContent.Create( movement, ApiJsonContext.Default.StockMovementRequest );
        return PostAsync( "api/stock-movements", content, ApiJsonContext.Default.StockMovementResponse );
    }

    public Task<StockMovementResponse> ReverseMovementAsync( Guid id )
    {
        return PostAsync( $"api/stock-movements/{id}/reversal", null, ApiJsonContext.Default.StockMovementResponse );
    }

    public Task<OrderResponse> CreateOrderAsync( OrderRequest order )
    {
        var content = JsonContent.Create( order, ApiJsonContext.Default.OrderRequest );
        return PostAsync( "api/orders", content, ApiJsonContext.Default.OrderResponse );
    }

    // Local calendar days as UTC moments; the API excludes "to", so it is the start of the next day.
    private static string DateRange( DateTime? from, DateTime? to )
    {
        var query = "";
        if ( from is not null )
            query += "&from=" + Utc( from.Value.Date );
        if ( to is not null )
            query += "&to=" + Utc( to.Value.Date.AddDays( 1 ) );

        return query;
    }

    private static string Utc( DateTime localTime )
    {
        return localTime.ToUniversalTime().ToString( "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture );
    }

    private async Task<T> GetAsync<T>( string path, JsonTypeInfo<T> type )
    {
        using var response = await SendAuthorizedAsync( HttpMethod.Get, path, null, Unreachable );
        return await ReadAsync( response, type );
    }

    private async Task<T> PostAsync<T>( string path, HttpContent? content, JsonTypeInfo<T> type )
    {
        using var response = await SendAuthorizedAsync( HttpMethod.Post, path, content, MaybeSaved );
        return await ReadAsync( response, type );
    }

    private async Task SaveAsync( string path, Guid? id, HttpContent content )
    {
        var method = HttpMethod.Post;
        if ( id is not null )
        {
            method = HttpMethod.Put;
            path = $"{path}/{id}";
        }

        using var response = await SendAuthorizedAsync( method, path, content, MaybeSaved );
    }

    private async Task PutAsync( string path, HttpContent content )
    {
        using var response = await SendAuthorizedAsync( HttpMethod.Put, path, content, MaybeSaved );
    }

    private async Task DeleteAsync( string path )
    {
        using var response = await SendAuthorizedAsync( HttpMethod.Delete, path, null, MaybeSaved );
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync( HttpMethod method, string path,
        HttpContent? content, string unreachableMessage )
    {
        var request = new HttpRequestMessage( method, path ) { Content = content };
        var response = await SendAsync( request, unreachableMessage );
        if ( response.IsSuccessStatusCode )
            return response;

        using ( response )
        {
            if ( response.StatusCode == HttpStatusCode.Unauthorized )
            {
                SessionExpired?.Invoke();
                throw new ApiException( "Your session has expired." );
            }

            if ( response.StatusCode == HttpStatusCode.Forbidden )
                throw new ApiException( "You do not have permission to do this." );

            throw new ApiException( await ReadErrorAsync( response ) );
        }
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
