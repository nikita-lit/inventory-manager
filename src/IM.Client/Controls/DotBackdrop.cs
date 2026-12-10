using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;

namespace IM.Client.Controls;

// A dot grid behind content. With Edges it covers only the outer margins and fades out towards the middle.
// The dots are drawn once into a bitmap and the bitmap is reused on every frame: a tiled DrawingBrush with an
// opacity mask was redrawn each frame, and the browser version redraws the whole window for every hover or scroll.
public sealed class DotBackdrop : Control
{
    public static readonly StyledProperty<IBrush?> DotBrushProperty =
        AvaloniaProperty.Register<DotBackdrop, IBrush?>( nameof( DotBrush ) );

    public static readonly StyledProperty<bool> EdgesProperty =
        AvaloniaProperty.Register<DotBackdrop, bool>( nameof( Edges ) );

    private const double Step = 22;
    private const double Radius = 1.1;

    // Share of the width each edge strip covers; at 1920 the page starts at about 17 %.
    private const double EdgeShare = 0.17;

    private RenderTargetBitmap? _bitmap;

    public IBrush? DotBrush
    {
        get => GetValue( DotBrushProperty );
        set => SetValue( DotBrushProperty, value );
    }

    public bool Edges
    {
        get => GetValue( EdgesProperty );
        set => SetValue( EdgesProperty, value );
    }

    static DotBackdrop()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<DotBackdrop>( false );
    }

    protected override void OnPropertyChanged( AvaloniaPropertyChangedEventArgs change )
    {
        base.OnPropertyChanged( change );
        if ( change.Property == DotBrushProperty || change.Property == EdgesProperty || change.Property == BoundsProperty )
            Discard();
    }

    protected override void OnDetachedFromVisualTree( VisualTreeAttachmentEventArgs e )
    {
        base.OnDetachedFromVisualTree( e );
        Discard();
    }

    public override void Render( DrawingContext context )
    {
        var size = Bounds.Size;
        if ( size.Width < 1 || size.Height < 1 || DotBrush is not ISolidColorBrush brush )
            return;

        var width = size.Width;
        if ( Edges )
            width = Math.Ceiling( size.Width * EdgeShare );

        _bitmap ??= Draw( width, size.Height, brush.Color );
        context.DrawImage( _bitmap, new Rect( 0, 0, width, size.Height ) );
        if ( !Edges )
            return;

        // The right strip is the left one mirrored.
        using ( context.PushTransform( Matrix.CreateScale( -1, 1 ) * Matrix.CreateTranslation( size.Width, 0 ) ) )
            context.DrawImage( _bitmap, new Rect( 0, 0, width, size.Height ) );
    }

    private RenderTargetBitmap Draw( double width, double height, Color color )
    {
        var scale = TopLevel.GetTopLevel( this )?.RenderScaling ?? 1;
        var bitmap = new RenderTargetBitmap( new PixelSize( (int)Math.Ceiling( width * scale ), (int)Math.Ceiling( height * scale ) ),
            new Vector( 96 * scale, 96 * scale ) );
        using var context = bitmap.CreateDrawingContext();
        for ( var x = Step / 2; x < width; x += Step )
        {
            var opacity = Opacity( x );
            if ( opacity <= 0 )
                continue;

            var dot = new ImmutableSolidColorBrush( color, opacity );
            for ( var y = Step / 2; y < height; y += Step )
                context.DrawEllipse( dot, null, new Point( x, y ), Radius, Radius );
        }

        return bitmap;
    }

    // Full strength at the window edge, 60 % at a tenth of the width, gone where the page begins.
    private double Opacity( double x )
    {
        if ( !Edges )
            return 1;

        var share = x / Bounds.Width;
        if ( share < 0.1 )
            return 1 - 0.4 * share / 0.1;
        return Math.Max( 0, 0.6 * ( 1 - ( share - 0.1 ) / ( EdgeShare - 0.1 ) ) );
    }

    private void Discard()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        InvalidateVisual();
    }
}
