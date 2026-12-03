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
}
