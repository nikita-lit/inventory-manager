using System.Globalization;

namespace IM.Worker;

public class Program
{
    public static void Main( string[] args )
    {
        var builder = Host.CreateApplicationBuilder( args );

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById( GetRequired( builder.Configuration, "Shop:TimeZone" ) );
        var runAt = TimeOnly.Parse( GetRequired( builder.Configuration, "Worker:RunAt" ),
            CultureInfo.InvariantCulture );
        var baseUrl = new Uri( GetRequired( builder.Configuration, "Api:BaseUrl" ) );
        var password = GetRequired( builder.Configuration, "Api:Password" );

        builder.Services.AddSingleton( new NightlySchedule( runAt, timeZone ) );
        builder.Services.AddSingleton( new HttpClient { BaseAddress = baseUrl } );
        builder.Services.AddSingleton( services => new LowStockReportJob(
            services.GetRequiredService<HttpClient>(), password,
            services.GetRequiredService<ILogger<LowStockReportJob>>() ) );
        builder.Services.AddHostedService<NightlyWorker>();

        builder.Build().Run();
    }

    private static string GetRequired( IConfiguration configuration, string key )
    {
        var value = configuration[key];
        if ( string.IsNullOrEmpty( value ) )
            throw new InvalidOperationException( $"{key} is required." );

        return value;
    }
}
