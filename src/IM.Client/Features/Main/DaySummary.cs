using System;
using System.Collections.Generic;
using IM.Client.Api;
using IM.Client.Localization;

namespace IM.Client.Features.Main;

// One day's stock movements of every product, for the status bar along the bottom of the window.
// Short texts beside icons: the icons say "stock" and "units", the tooltips spell it out.
public record DaySummary( DateTime Date, int Movements, long Received, long Removed )
{
    public string DateText => Date.ToString( "dd.MM.yyyy" );
    public string MovementsText
    {
        get
        {
            if ( Movements == 1 )
                return UiLanguage.Text( "1 movement" );
            return UiLanguage.Format( "{0} movements", Movements );
        }
    }

    public string ReceivedText => UiLanguage.Format( "{0:N0} received", Received );
    public string RemovedText => UiLanguage.Format( "{0:N0} removed", Removed );

    public static DaySummary From( DateTime date, IEnumerable<StockMovementInfo> movements )
    {
        var count = 0;
        long received = 0;
        long removed = 0;
        foreach ( var movement in movements )
        {
            count++;
            if ( movement.IsIncoming )
                received += movement.Quantity;
            else
                removed += movement.Quantity;
        }

        return new DaySummary( date, count, received, removed );
    }
}
