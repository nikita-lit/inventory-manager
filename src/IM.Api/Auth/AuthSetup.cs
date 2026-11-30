using System.Text;
using IM.Core.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace IM.Api.Auth;

public static class AuthSetup
{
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
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = AuthService.Issuer,
                ValidAudience = AuthService.Issuer,
                IssuerSigningKey = key,
                NameClaimType = "name",
                RoleClaimType = AuthService.RoleClaim
            };
        } );

        // Endpoints without an explicit policy still require a valid token.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy( new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build() )
            .AddPolicy( Policies.Admin, p => p.RequireRole( nameof( UserRole.Admin ) ) )
            .AddPolicy( Policies.Staff,
                p => p.RequireRole( nameof( UserRole.Admin ), nameof( UserRole.WarehouseWorker ) ) )
            .AddPolicy( Policies.Service, p => p.RequireRole( nameof( UserRole.Service ) ) );
    }
}
