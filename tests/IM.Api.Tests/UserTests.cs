using System.Net;
using System.Net.Http.Json;
using IM.Api.Auth;
using IM.Data;
using Xunit;

namespace IM.Api.Tests;

public class UserTests( PostgresFixture postgres ) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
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
    public async Task Swagger_opens_without_a_token_and_offers_the_bearer_scheme()
    {
        using var anonymous = _api.CreateClient();

        using var page = await anonymous.GetAsync( "/swagger/index.html" );
        var document = await anonymous.GetStringAsync( "/openapi/v1.json" );

        Assert.Equal( HttpStatusCode.OK, page.StatusCode );
        Assert.Contains( "\"bearer\"", document );
        Assert.Contains( "/api/auth/login", document );
    }

    [Fact]
    public async Task Admin_lists_accounts_without_passwords()
    {
        using var admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
        await admin.PostAsJsonAsync( "/api/users", new CreateUserRequest( "mari", "long-password" ) );

        var json = await admin.GetStringAsync( "/api/users" );
        var users = await admin.GetFromJsonAsync<List<UserResponse>>( "/api/users" );

        Assert.Equal( [("admin", "Admin"), ("mari", "WarehouseWorker"), ("service", "Service")],
            users!.Select( x => ( x.Username, x.Role ) ) );
        Assert.DoesNotContain( "password", json, StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public async Task Only_admin_lists_accounts()
    {
        using var service = _api.CreateClient( await _api.LoginAsync( "service" ) );
        using var anonymous = _api.CreateClient();

        Assert.Equal( HttpStatusCode.Forbidden, ( await service.GetAsync( "/api/users" ) ).StatusCode );
        Assert.Equal( HttpStatusCode.Unauthorized, ( await anonymous.GetAsync( "/api/users" ) ).StatusCode );
    }

    [Fact]
    public async Task Role_change_takes_effect_at_the_next_login_and_ends_old_sessions()
    {
        using var admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
        var mari = await AddWorkerAsync( admin, "mari" );
        using var oldSession = _api.CreateClient( await _api.LoginAsync( "mari" ) );

        var change = await admin.PutAsJsonAsync( $"/api/users/{mari.Id}/role", new { role = "Admin" } );
        using var newSession = _api.CreateClient( await _api.LoginAsync( "mari" ) );

        Assert.Equal( HttpStatusCode.NoContent, change.StatusCode );
        Assert.Equal( HttpStatusCode.Unauthorized, ( await oldSession.GetAsync( "/api/products" ) ).StatusCode );
        Assert.Equal( HttpStatusCode.OK, ( await newSession.GetAsync( "/api/users" ) ).StatusCode );
    }

    [Fact]
    public async Task Reset_password_replaces_the_old_one()
    {
        using var admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
        var mari = await AddWorkerAsync( admin, "mari" );
        using var oldSession = _api.CreateClient( await _api.LoginAsync( "mari" ) );

        await admin.PutAsJsonAsync( $"/api/users/{mari.Id}/password", new ResetPasswordRequest( "new-password" ) );

        Assert.Equal( HttpStatusCode.Unauthorized, ( await oldSession.GetAsync( "/api/products" ) ).StatusCode );
        Assert.Equal( HttpStatusCode.Unauthorized, await LoginStatusAsync( "mari", ApiFactory.Password ) );
        Assert.Equal( HttpStatusCode.OK, await LoginStatusAsync( "mari", "new-password" ) );
    }

    [Fact]
    public async Task Deleted_account_cannot_log_in_or_use_its_token()
    {
        using var admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
        var mari = await AddWorkerAsync( admin, "mari" );
        using var oldSession = _api.CreateClient( await _api.LoginAsync( "mari" ) );

        var delete = await admin.DeleteAsync( $"/api/users/{mari.Id}" );

        Assert.Equal( HttpStatusCode.NoContent, delete.StatusCode );
        Assert.Equal( HttpStatusCode.Unauthorized, ( await oldSession.GetAsync( "/api/products" ) ).StatusCode );
        Assert.Equal( HttpStatusCode.Unauthorized, await LoginStatusAsync( "mari", ApiFactory.Password ) );
    }

    [Fact]
    public async Task Admin_cannot_change_their_own_or_the_service_account()
    {
        using var admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
        var users = await admin.GetFromJsonAsync<List<UserResponse>>( "/api/users" );
        var self = users!.Single( x => x.Username == "admin" );
        var service = users!.Single( x => x.Username == "service" );
        var mari = await AddWorkerAsync( admin, "mari" );

        Assert.Equal( HttpStatusCode.Conflict, ( await admin.DeleteAsync( $"/api/users/{self.Id}" ) ).StatusCode );
        Assert.Equal( HttpStatusCode.Conflict,
            ( await admin.PutAsJsonAsync( $"/api/users/{self.Id}/role", new { role = "WarehouseWorker" } ) ).StatusCode );
        Assert.Equal( HttpStatusCode.Conflict,
            ( await admin.PutAsJsonAsync( $"/api/users/{service.Id}/password", new ResetPasswordRequest( "new-password" ) ) ).StatusCode );
        Assert.Equal( HttpStatusCode.BadRequest,
            ( await admin.PutAsJsonAsync( $"/api/users/{mari.Id}/role", new { role = "Service" } ) ).StatusCode );
        Assert.Equal( HttpStatusCode.NotFound, ( await admin.DeleteAsync( $"/api/users/{Guid.NewGuid()}" ) ).StatusCode );
    }

    [Fact]
    public async Task Worker_changes_own_password_with_the_current_one_but_cannot_manage_accounts()
    {
        using var admin = _api.CreateClient( await _api.LoginAsync( "admin" ) );
        var mari = await AddWorkerAsync( admin, "mari" );
        using var worker = _api.CreateClient( await _api.LoginAsync( "mari" ) );

        var wrong = await worker.PutAsJsonAsync( "/api/users/me/password", new ChangePasswordRequest( "not-it", "new-password" ) );
        var forbidden = await worker.DeleteAsync( $"/api/users/{mari.Id}" );
        var changed = await worker.PutAsJsonAsync( "/api/users/me/password",
            new ChangePasswordRequest( ApiFactory.Password, "new-password" ) );

        Assert.Equal( HttpStatusCode.BadRequest, wrong.StatusCode );
        Assert.Equal( HttpStatusCode.Forbidden, forbidden.StatusCode );
        Assert.Equal( HttpStatusCode.NoContent, changed.StatusCode );
        Assert.Equal( HttpStatusCode.Unauthorized, ( await worker.GetAsync( "/api/products" ) ).StatusCode );
        Assert.Equal( HttpStatusCode.OK, await LoginStatusAsync( "mari", "new-password" ) );
    }

    [Fact]
    public async Task Service_account_cannot_change_its_password()
    {
        using var service = _api.CreateClient( await _api.LoginAsync( "service" ) );

        var response = await service.PutAsJsonAsync( "/api/users/me/password",
            new ChangePasswordRequest( ApiFactory.Password, "new-password" ) );

        Assert.Equal( HttpStatusCode.Forbidden, response.StatusCode );
    }

    private static async Task<UserResponse> AddWorkerAsync( HttpClient admin, string username )
    {
        var response = await admin.PostAsJsonAsync( "/api/users", new CreateUserRequest( username, ApiFactory.Password ) );
        response.EnsureSuccessStatusCode();
        return ( await response.Content.ReadFromJsonAsync<UserResponse>() )!;
    }

    private async Task<HttpStatusCode> LoginStatusAsync( string username, string password )
    {
        using var client = _api.CreateClient();
        using var response = await client.PostAsJsonAsync( "/api/auth/login", new LoginRequest( username, password ) );
        return response.StatusCode;
    }
}
