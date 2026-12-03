using System.ComponentModel.DataAnnotations;

namespace IM.Api.Auth;

public record LoginRequest( [Required] string Username, [Required] string Password );

public record LoginResponse( string Token, DateTime ExpiresAt, string Role );

// Lowercase only, so "Admin" cannot be registered next to "admin".
public record CreateUserRequest(
    [Required, MaxLength( 100 ), RegularExpression( "[a-z0-9._-]+" )] string Username,
    [Required, MinLength( 8 )] string Password );

public record UserResponse( Guid Id, string Username, string Role );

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
}
