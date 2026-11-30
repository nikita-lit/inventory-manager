using IM.Worker;
using Xunit;

namespace IM.Api.Tests;

public class NightlyScheduleTests
{
    [Theory]
    // Winter, UTC+2
    [InlineData( "Europe/Tallinn", "2026-11-30T23:59:59Z", "2026-12-01T00:00:00Z" )]
    [InlineData( "Europe/Tallinn", "2026-12-01T00:00:00Z", "2026-12-02T00:00:00Z" )]
    [InlineData( "Europe/Tallinn", "2026-12-01T12:00:00Z", "2026-12-02T00:00:00Z" )]
    // Summer, UTC+3
    [InlineData( "Europe/Tallinn", "2026-07-01T12:00:00Z", "2026-07-01T23:00:00Z" )]
    // Clocks change at 03:00, after the run of that night
    [InlineData( "Europe/Tallinn", "2026-03-28T12:00:00Z", "2026-03-29T00:00:00Z" )]
    [InlineData( "Europe/Tallinn", "2026-03-29T00:00:00Z", "2026-03-29T23:00:00Z" )]
    [InlineData( "Europe/Tallinn", "2026-10-24T23:00:00Z", "2026-10-26T00:00:00Z" )]
    // 02:00 does not exist on this night, the clocks go from 02:00 to 03:00
    [InlineData( "America/New_York", "2026-03-07T12:00:00Z", "2026-03-08T07:00:00Z" )]
    public void Next_run_is_at_2_00_shop_time( string zone, string now, string expected )
    {
        var schedule = new NightlySchedule( new TimeOnly( 2, 0 ), TimeZoneInfo.FindSystemTimeZoneById( zone ) );

        var next = schedule.GetNextRun( DateTimeOffset.Parse( now ) );

        Assert.Equal( DateTimeOffset.Parse( expected ), next );
    }
}
