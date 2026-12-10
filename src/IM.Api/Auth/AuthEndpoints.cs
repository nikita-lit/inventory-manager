using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using IM.Core.Entities;
using Microsoft.IdentityModel.JsonWebTokens;

namespace IM.Api.Auth;

public record LoginRequest( [Required] string Username, [Required] string Password );

public record LoginResponse( string Token, DateTime ExpiresAt, string Role );

// Lowercase only, so "Admin" cannot be registered next to "admin".
public record CreateUserRequest(
    [Required, MaxLength( 100 ), RegularExpression( "[a-z0-9._-]+", ErrorMessage = "Use lowercase letters, digits, dots, dashes or underscores." )] string Username,
    [Required, MinLength( 8 )] string Password );

public record UserResponse( Guid Id, string Username, string Role );

public record ChangeRoleRequest( UserRole Role );

public record ResetPasswordRequest( [Required, MinLength( 8 )] string Password );

public record ChangePasswordRequest( [Required] string CurrentPassword, [Required, MinLength( 8 )] string NewPassword );

public static class AuthEndpoints
{
    public static void MapAuthEndpoints( this IEndpointRouteBuilder app )
    {
        app.MapPost( "/api/auth/login", Login )
            .Produces<LoginResponse>()
            .Produces( StatusCodes.Status401Unauthorized )
            .Produces( StatusCodes.Status429TooManyRequests )
            .RequireRateLimiting( AuthSetup.LoginRateLimit )
            .AllowAnonymous();

        app.MapGet( "/api/users", GetUsers )
            .Produces<List<UserResponse>>()
            .RequireAuthorization( Policies.Admin );

        app.MapPost( "/api/users", CreateUser )
            .Produces<UserResponse>( StatusCodes.Status201Created )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        // The service account cannot change its password here, or the worker would lose access.
        app.MapPut( "/api/users/me/password", ChangeOwnPassword )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status400BadRequest )
            .RequireRateLimiting( AuthSetup.LoginRateLimit )
            .RequireAuthorization( Policies.Staff );

        app.MapPut( "/api/users/{id:guid}/role", ChangeRole )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        app.MapPut( "/api/users/{id:guid}/password", ResetPassword )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );

        app.MapDelete( "/api/users/{id:guid}", DeleteUser )
            .Produces( StatusCodes.Status204NoContent )
            .ProducesProblem( StatusCodes.Status404NotFound )
            .ProducesProblem( StatusCodes.Status409Conflict )
            .RequireAuthorization( Policies.Admin );
    }

    private static async Task<IResult> Login( LoginRequest request, AuthService auth,
        CancellationToken cancellationToken )
    {
        var response = await auth.LoginAsync( request, cancellationToken );
        if ( response is null )
            return Results.Unauthorized();

        return Results.Ok( response );
    }

    private static async Task<IResult> GetUsers( AuthService auth, CancellationToken cancellationToken )
    {
        return Results.Ok( await auth.GetUsersAsync( cancellationToken ) );
    }

    private static async Task<IResult> CreateUser( CreateUserRequest request, AuthService auth,
        CancellationToken cancellationToken )
    {
        var user = await auth.CreateWorkerAsync( request, cancellationToken );
        if ( user is null )
            return Results.Problem( "Username is already taken.", statusCode: StatusCodes.Status409Conflict );

        return Results.Json( user, statusCode: StatusCodes.Status201Created );
    }

    private static async Task<IResult> ChangeRole( Guid id, ChangeRoleRequest request, ClaimsPrincipal user,
        AuthService auth, CancellationToken cancellationToken )
    {
        await auth.ChangeRoleAsync( id, request.Role, CurrentUserId( user ), cancellationToken );
        return Results.NoContent();
    }

    private static async Task<IResult> ResetPassword( Guid id, ResetPasswordRequest request, ClaimsPrincipal user,
        AuthService auth, CancellationToken cancellationToken )
    {
        await auth.ResetPasswordAsync( id, request.Password, CurrentUserId( user ), cancellationToken );
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteUser( Guid id, ClaimsPrincipal user, AuthService auth,
        CancellationToken cancellationToken )
    {
        await auth.DeleteAsync( id, CurrentUserId( user ), cancellationToken );
        return Results.NoContent();
    }

    private static async Task<IResult> ChangeOwnPassword( ChangePasswordRequest request, ClaimsPrincipal user,
        AuthService auth, CancellationToken cancellationToken )
    {
        var changed = await auth.ChangeOwnPasswordAsync( CurrentUserId( user ), request, cancellationToken );
        if ( !changed )
            return Results.Problem( "The current password is wrong.", statusCode: StatusCodes.Status400BadRequest );

        return Results.NoContent();
    }

    // Every token carries the account id; AuthSetup rejects tokens of accounts that no longer exist.
    private static Guid CurrentUserId( ClaimsPrincipal user )
    {
        return Guid.Parse( user.FindFirstValue( JwtRegisteredClaimNames.Sub )! );
    }
}
