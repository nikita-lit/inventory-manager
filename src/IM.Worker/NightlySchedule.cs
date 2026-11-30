namespace IM.Worker;

public class NightlySchedule( TimeOnly runAt, TimeZoneInfo timeZone )
{
    public DateTimeOffset GetNextRun( DateTimeOffset now )
    {
        var today = DateOnly.FromDateTime( TimeZoneInfo.ConvertTime( now, timeZone ).DateTime );
        var run = GetRunOn( today );
        if ( run <= now )
            run = GetRunOn( today.AddDays( 1 ) );

        return run;
    }

    private DateTimeOffset GetRunOn( DateOnly date )
    {
        var local = date.ToDateTime( runAt );
        return new DateTimeOffset( local, timeZone.GetUtcOffset( local ) );
    }
}
