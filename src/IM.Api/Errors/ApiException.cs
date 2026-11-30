namespace IM.Api.Errors;

public class ApiException( int statusCode, string message ) : Exception( message )
{
    public int StatusCode { get; } = statusCode;

    public static ApiException BadRequest( string message ) => new( StatusCodes.Status400BadRequest, message );

    public static ApiException NotFound( string message ) => new( StatusCodes.Status404NotFound, message );

    public static ApiException Conflict( string message ) => new( StatusCodes.Status409Conflict, message );
}
