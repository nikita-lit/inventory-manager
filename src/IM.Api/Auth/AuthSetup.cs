using System.Text;
using System.Threading.RateLimiting;
using IM.Api.Realtime;
using IM.Core.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace IM.Api.Auth;

public static class AuthSetup
{
    public const string LoginRateLimit = nameof( LoginRateLimit );

    public static void AddAuth( this IServiceCollection services, IConfiguration configuration )
    {
        var keyBytes = Encoding.UTF8.GetBytes( configuration["Jwt:Key"] ?? "" );
        if ( keyBytes.Length < 32 )
            throw new InvalidOperationException( "Jwt:Key is required and must be at least 32 bytes." );
        var key = new SymmetricSecurityKey( keyBytes );

        services.AddSingleton( new SigningCredentials( key, SecurityAlgorithms.HmacSha256 ) );
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AuthService>();

        services.AddAuthentication( JwtBearerDefaults.AuthenticationScheme ).AddJwtBearer( options =>
        {
            options.MapInboundClaims = false;
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = ReadSocketToken,
                OnTokenValidated = RejectOutdatedToken
            };
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = AuthService.Issuer,
                ValidAudience = AuthService.Issuer,
                IssuerSigningKey = key,
                NameClaimType = "name",
                RoleClaimType = AuthService.RoleClaim
            };
        } );

        services.AddRateLimiter( options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy( LoginRateLimit, LimitLoginByIp );
        } );

        // Endpoints without an explicit policy still require a valid token.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy( new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build() )
            .AddPolicy( Policies.Admin, p => p.RequireRole( nameof( UserRole.Admin ) ) )
            .AddPolicy( Policies.Staff,
                p => p.RequireRole( nameof( UserRole.Admin ), nameof( UserRole.WarehouseWorker ) ) )
            .AddPolicy( Policies.Service, p => p.RequireRole( nameof( UserRole.Service ) ) );
    }

    // Browsers cannot send headers with a WebSocket. Other requests must not carry the token in the URL.
    private static Task ReadSocketToken( MessageReceivedContext context )
    {
        if ( context.Request.Path == StockSocketEndpoint.Path )
            context.Token = context.Request.Query["access_token"];

        return Task.CompletedTask;
    }

    // A deleted account, or one whose role or password changed, must not keep working until its token expires.
    private static async Task RejectOutdatedToken( TokenValidatedContext context )
    {
        var id = context.Principal?.FindFirst( JwtRegisteredClaimNames.Sub )?.Value;
        var version = context.Principal?.FindFirst( AuthService.VersionClaim )?.Value;
        if ( !Guid.TryParse( id, out var userId ) || !int.TryParse( version, out var number ) )
        {
            context.Fail( "The token is outdated." );
            return;
        }

        var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
        if ( !await auth.IsTokenCurrentAsync( userId, number, context.HttpContext.RequestAborted ) )
            context.Fail( "The account has changed. Log in again." );
    }

    // shortcut: counts per IP in memory, configure forwarded headers when the API runs behind a proxy.
    private static RateLimitPartition<string> LimitLoginByIp( HttpContext context )
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter( ip, CreateLoginLimit );
    }

    private static FixedWindowRateLimiterOptions CreateLoginLimit( string ip )
    {
        return new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes( 1 )
        };
    }
}
