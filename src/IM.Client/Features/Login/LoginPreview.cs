using System;
using System.Linq;
using IM.Client.Localization;

namespace IM.Client.Features.Login;

public sealed class LoginPreview
{
    public decimal SalesTotal { get; }
    public decimal SalesGrowth { get; }
    public double[] BarHeights { get; }
    public LoginPreviewStock[] LowStock { get; }

    internal LoginPreview()
    {
        var random = Random.Shared;
        // Each bar represents two days of the same 30-day total shown above the chart.
        var sales = Enumerable.Range( 0, 30 )
            .Select( _ => random.Next( 1500, 55001 ) / 100m )
            .Chunk( 2 )
            .Select( days => days.Sum() )
            .ToArray();
        SalesTotal = sales.Sum();
        var previousTotal = Math.Round( SalesTotal * random.Next( 84, 97 ) / 100m, 2 );
        SalesGrowth = (SalesTotal - previousTotal) / previousTotal;
        var highestBar = sales.Max();
        BarHeights = sales.Select( amount => (double)(amount / highestBar) * 96 ).ToArray();

        string[] products =
        [
            "Felt desk mat", "Birch file tray", "Magnetic label set",
            "Cork coaster set", "Cable sleeve 2 m", "A5 dot-grid pad"
        ];
        random.Shuffle( products.AsSpan() );
        LowStock = products.Take( 3 ).Select( (name, index) =>
        {
            var minimum = random.Next( 8, 25 );
            var quantity = index == 0 ? 0 : random.Next( 1, minimum );
            return new LoginPreviewStock( UiLanguage.Text( name ), quantity, minimum );
        } ).ToArray();
    }
}

public sealed record LoginPreviewStock( string Name, int Quantity, int Minimum )
{
    public bool IsOutOfStock => Quantity == 0;
    public string Caption => $"{Quantity} / {Minimum}";
}
