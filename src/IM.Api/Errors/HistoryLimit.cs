namespace IM.Api.Errors;

public static class HistoryLimit
{
    public const int Default = 100;
    public const int Maximum = 500;

    public static int Parse( int? take )
    {
        if ( take is null )
            return Default;

        if ( take < 1 || take > Maximum )
            throw ApiException.BadRequest( $"take must be between 1 and {Maximum}." );

        return take.Value;
    }
}
