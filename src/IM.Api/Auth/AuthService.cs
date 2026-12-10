using System.Security.Claims;
using IM.Api.Errors;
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
    public const string VersionClaim = "ver";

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
                new Claim( RoleClaim, user.Role.ToString() ),
                new Claim( VersionClaim, user.TokenVersion.ToString() )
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

    // A token stays valid only while its account exists with the same role and password.
    public Task<bool> IsTokenCurrentAsync( Guid userId, int version, CancellationToken cancellationToken )
    {
        return db.Users.AnyAsync( x => x.Id == userId && x.TokenVersion == version, cancellationToken );
    }

    public async Task ChangeRoleAsync( Guid id, UserRole role, Guid currentUserId,
        CancellationToken cancellationToken )
    {
        if ( role != UserRole.Admin && role != UserRole.WarehouseWorker )
            throw ApiException.BadRequest( "The role must be Admin or WarehouseWorker." );

        var user = await GetManagedAsync( id, currentUserId, cancellationToken );
        if ( user.Role == role )
            return;

        user.Role = role;
        user.TokenVersion++;
        await db.SaveChangesAsync( cancellationToken );
    }

    public async Task ResetPasswordAsync( Guid id, string password, Guid currentUserId,
        CancellationToken cancellationToken )
    {
        var user = await GetManagedAsync( id, currentUserId, cancellationToken );
        user.PasswordHash = hasher.HashPassword( user, password );
        user.TokenVersion++;
        await db.SaveChangesAsync( cancellationToken );
    }

    public async Task DeleteAsync( Guid id, Guid currentUserId, CancellationToken cancellationToken )
    {
        var user = await GetManagedAsync( id, currentUserId, cancellationToken );
        db.Users.Remove( user );
        await db.SaveChangesAsync( cancellationToken );
    }

    // Returns false when the current password is wrong.
    public async Task<bool> ChangeOwnPasswordAsync( Guid currentUserId, ChangePasswordRequest request,
        CancellationToken cancellationToken )
    {
        var user = await db.Users.SingleOrDefaultAsync( x => x.Id == currentUserId, cancellationToken );
        if ( user is null )
            throw ApiException.NotFound( "Account not found." );

        var verification = hasher.VerifyHashedPassword( user, user.PasswordHash, request.CurrentPassword );
        if ( verification == PasswordVerificationResult.Failed )
            return false;

        user.PasswordHash = hasher.HashPassword( user, request.NewPassword );
        user.TokenVersion++;
        await db.SaveChangesAsync( cancellationToken );
        return true;
    }

    // An admin cannot lock themselves out, and the service account belongs to the server configuration.
    private async Task<User> GetManagedAsync( Guid id, Guid currentUserId, CancellationToken cancellationToken )
    {
        if ( id == currentUserId )
            throw ApiException.Conflict( "You cannot change your own account here." );

        var user = await db.Users.SingleOrDefaultAsync( x => x.Id == id, cancellationToken );
        if ( user is null )
            throw ApiException.NotFound( "Account not found." );
        if ( user.Role == UserRole.Service )
            throw ApiException.Conflict( "The service account is managed by the server configuration." );

        return user;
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
