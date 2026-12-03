using System.Security.Claims;
using IM.Core.Entities;
using IM.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace IM.Api.Auth;

public class AuthService( InventoryDbContext db, IPasswordHasher<User> hasher, IConfiguration configuration,
    SigningCredentials credentials )
{
    public const string Issuer = "inventory-manager";
    public const string RoleClaim = "role";

    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours( 8 );

    public async Task<LoginResponse?> LoginAsync( LoginRequest request, CancellationToken cancellationToken )
    {
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync( x => x.Username == request.Username, cancellationToken );
        if ( user is null )
        {
            return null;
        }

        var verification = hasher.VerifyHashedPassword( user, user.PasswordHash, request.Password );
        if ( verification == PasswordVerificationResult.Failed )
        {
            return null;
        }

        var expiresAt = DateTime.UtcNow.Add( TokenLifetime );
        var token = new JsonWebTokenHandler().CreateToken( new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Issuer,
            Expires = expiresAt,
            SigningCredentials = credentials,
            Subject = new ClaimsIdentity(
            [
                new Claim( JwtRegisteredClaimNames.Sub, user.Id.ToString() ),
                new Claim( JwtRegisteredClaimNames.Name, user.Username ),
                new Claim( RoleClaim, user.Role.ToString() )
            ] )
        } );
        return new LoginResponse( token, expiresAt, user.Role.ToString() );
    }

    public Task<List<UserResponse>> GetUsersAsync( CancellationToken cancellationToken )
    {
        return db.Users
            .OrderBy( x => x.Username )
            .Select( x => new UserResponse( x.Id, x.Username, x.Role.ToString() ) )
            .ToListAsync( cancellationToken );
    }

    // Returns null when the username is already taken.
    public async Task<UserResponse?> CreateWorkerAsync( CreateUserRequest request,
        CancellationToken cancellationToken )
    {
        var user = AddUser( request.Username, request.Password, UserRole.WarehouseWorker );
        try
        {
            await db.SaveChangesAsync( cancellationToken );
        }
        catch ( DbUpdateException e ) when ( e.InnerException is PostgresException
                                            { SqlState: PostgresErrorCodes.UniqueViolation } )
        {
            return null;
        }

        return new UserResponse( user.Id, user.Username, user.Role.ToString() );
    }

    // Creates the admin and service accounts from SeedUsers; existing accounts are left untouched.
    public void SeedUsers()
    {
        foreach ( var role in new[] { UserRole.Admin, UserRole.Service } )
        {
            var username = role.ToString().ToLowerInvariant();
            var password = configuration[$"SeedUsers:{role}"];
            if ( string.IsNullOrEmpty( password ) || db.Users.Any( x => x.Username == username ) )
                continue;

            AddUser( username, password, role );
        }

        db.SaveChanges();
    }

    private User AddUser( string username, string password, UserRole role )
    {
        var user = new User { Username = username, Role = role };
        user.PasswordHash = hasher.HashPassword( user, password );
        db.Users.Add( user );
        return user;
    }
}
