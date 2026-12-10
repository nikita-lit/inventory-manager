using System;
using IM.Client.Localization;

namespace IM.Client.Api;

// A short message at the bottom of the window: what happened, an optional detail line such as "Stock 5 → 6",
// and with HistorySearch a link to the history on HistoryTab (0 for stock movements, 1 for orders), filtered by that text.
public sealed record Toast( string Text, bool IsError = false, string? HistorySearch = null, int HistoryTab = 0, string? Detail = null );

public static class Toasts
{
    public static event Action<Toast>? Shown;

    public static void Show( string text )
    {
        Show( new Toast( text ) );
    }

    public static void ShowError( string text )
    {
        Show( new Toast( text, IsError: true ) );
    }

    public static void Show( Toast toast )
    {
        Shown?.Invoke( toast );
    }

    // "+5 Hammer received" over "Stock 25 → 30": what happened and the stock before and after.
    public static void ShowMovement( string sku, string name, string direction, int quantity, long stockAfter )
    {
        var text = UiLanguage.Format( "−{0} {1} removed", quantity, name );
        var before = stockAfter + quantity;
        if ( direction == "Incoming" )
        {
            text = UiLanguage.Format( "+{0} {1} received", quantity, name );
            before = stockAfter - quantity;
        }

        Show( new Toast( text, HistorySearch: sku, Detail: StockChange( before, stockAfter ) ) );
    }

    public static string StockChange( long before, long after )
    {
        return UiLanguage.Format( "Stock {0} → {1}", before, after );
    }
}
