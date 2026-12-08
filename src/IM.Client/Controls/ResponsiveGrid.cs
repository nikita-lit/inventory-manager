using System;
using Avalonia;
using Avalonia.Controls;

namespace IM.Client.Controls;

// Reflows its children by the space available to this panel, including inside the navigation shell.
public class ResponsiveGrid : Grid
{
    public static readonly StyledProperty<double> MinimumColumnWidthProperty =
        AvaloniaProperty.Register<ResponsiveGrid, double>( nameof( MinimumColumnWidth ), 280 );
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<ResponsiveGrid, int>( nameof( Columns ), 2 );

    private int _columnCount;
    private int _rowCount = -1;

    static ResponsiveGrid()
    {
        AffectsMeasure<ResponsiveGrid>( MinimumColumnWidthProperty, ColumnsProperty );
    }

    public double MinimumColumnWidth
    {
        get => GetValue( MinimumColumnWidthProperty );
        set => SetValue( MinimumColumnWidthProperty, value );
    }

    public int Columns
    {
        get => GetValue( ColumnsProperty );
        set => SetValue( ColumnsProperty, value );
    }

    protected override Size MeasureOverride( Size availableSize )
    {
        var visibleCount = 0;
        foreach ( var child in Children )
        {
            if ( child.IsVisible )
                visibleCount++;
        }

        var count = double.IsInfinity( availableSize.Width ) ? Math.Max( 1, Columns ) :
            Math.Clamp( (int)((availableSize.Width + ColumnSpacing) /
                (Math.Max( 1, MinimumColumnWidth ) + ColumnSpacing)), 1, Math.Max( 1, Columns ) );

        count = Math.Min( count, Math.Max( 1, visibleCount ) );
        var rows = Math.Max( 1, (visibleCount + count - 1) / count );
        // Use the fewest columns that fit the same number of rows.
        count = Math.Max( 1, (visibleCount + rows - 1) / rows );

        var index = 0;
        foreach ( var child in Children )
        {
            SetColumn( child, child.IsVisible ? index % count : 0 );
            SetRow( child, child.IsVisible ? index / count : 0 );
            if ( child.IsVisible )
                index++;
        }

        if ( count != _columnCount || rows != _rowCount )
        {
            _columnCount = count;
            _rowCount = rows;
            ColumnDefinitions.Clear();
            RowDefinitions.Clear();
            for ( var i = 0; i < count; i++ )
                ColumnDefinitions.Add( new ColumnDefinition( GridLength.Star ) );
            for ( var i = 0; i < rows; i++ )
                RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
            Classes.Set( "narrow", count == 1 );
        }

        return base.MeasureOverride( availableSize );
    }
}
