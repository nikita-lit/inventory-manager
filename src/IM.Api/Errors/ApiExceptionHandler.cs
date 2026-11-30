using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace IM.Api.Errors;

public class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync( HttpContext context, Exception exception,
        CancellationToken cancellationToken )
    {
        var error = ToApiException( exception );
        if ( error is null )
            return false;

        await Results.Problem( error.Message, statusCode: error.StatusCode ).ExecuteAsync( context );
        return true;
    }

    private static ApiException? ToApiException( Exception exception )
    {
        if ( exception is ApiException apiException )
            return apiException;

        if ( exception is BadHttpRequestException badRequest )
            return new ApiException( badRequest.StatusCode, "The request is malformed." );

        if ( exception is DbUpdateConcurrencyException )
            return ApiException.Conflict( "The record was changed or deleted by someone else." );

        // ExecuteDelete throws PostgresException directly, SaveChanges wraps it.
        var dbError = exception as PostgresException ?? exception.InnerException as PostgresException;
        switch ( dbError?.SqlState )
        {
            case PostgresErrorCodes.UniqueViolation:
                return ApiException.Conflict( "A record with the same unique value already exists." );
            case PostgresErrorCodes.ForeignKeyViolation:
            case PostgresErrorCodes.RestrictViolation:
                return ApiException.Conflict( "A related record does not exist or the record is still in use." );
            // PostgreSQL text cannot contain the zero character.
            case PostgresErrorCodes.CharacterNotInRepertoire:
                return ApiException.BadRequest( "The text contains an unsupported character." );
            default:
                return null;
        }
    }
}
