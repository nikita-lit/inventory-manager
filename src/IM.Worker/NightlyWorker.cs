namespace IM.Worker;

public class NightlyWorker( LowStockReportJob job, NightlySchedule schedule, ILogger<NightlyWorker> logger )
    : BackgroundService
{
    private static readonly TimeSpan RetryPeriod = TimeSpan.FromHours( 1 );

    protected override async Task ExecuteAsync( CancellationToken stop )
    {
        var nextRun = schedule.GetNextRun( DateTimeOffset.UtcNow );
        logger.LogInformation( "Next report at {NextRun}.", nextRun );

        // Checking the clock every minute survives clock changes and a sleeping computer.
        using var timer = new PeriodicTimer( TimeSpan.FromMinutes( 1 ) );
        while ( await timer.WaitForNextTickAsync( stop ) )
        {
            if ( DateTimeOffset.UtcNow < nextRun )
                continue;

            if ( !await TryRunAsync( nextRun, stop ) )
                continue;

            nextRun = schedule.GetNextRun( DateTimeOffset.UtcNow );
            logger.LogInformation( "Next report at {NextRun}.", nextRun );
        }
    }

    // Returns false when the run must be repeated on the next tick.
    private async Task<bool> TryRunAsync( DateTimeOffset plannedAt, CancellationToken stop )
    {
        try
        {
            await job.RunAsync( stop );
            return true;
        }
        catch ( Exception e ) when ( !stop.IsCancellationRequested )
        {
            if ( DateTimeOffset.UtcNow - plannedAt < RetryPeriod )
            {
                logger.LogWarning( e, "The report failed, trying again in a minute." );
                return false;
            }

            logger.LogError( e, "The report failed for an hour, giving up until the next night." );
            return true;
        }
    }
}
