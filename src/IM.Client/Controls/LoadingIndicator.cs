using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace IM.Client.Controls;

public sealed class LoadingIndicator : ProgressBar
{
    public static readonly StyledProperty<bool> IsBusyProperty =
        AvaloniaProperty.Register<LoadingIndicator, bool>( nameof( IsBusy ) );

    private readonly DispatcherTimer _delay = new() { Interval = TimeSpan.FromMilliseconds( 500 ) };

    public LoadingIndicator()
    {
        IsVisible = false;
        IsIndeterminate = true;
        IsHitTestVisible = false;
        _delay.Tick += (_, _) =>
        {
            _delay.Stop();
            IsVisible = IsBusy;
        };
    }

    protected override Type StyleKeyOverride => typeof( ProgressBar );

    public bool IsBusy
    {
        get => GetValue( IsBusyProperty );
        set => SetValue( IsBusyProperty, value );
    }

    protected override void OnPropertyChanged( AvaloniaPropertyChangedEventArgs change )
    {
        base.OnPropertyChanged( change );
        if ( change.Property == IsBusyProperty )
            Update();
    }

    protected override void OnAttachedToVisualTree( VisualTreeAttachmentEventArgs e )
    {
        base.OnAttachedToVisualTree( e );
        Update();
    }

    protected override void OnDetachedFromVisualTree( VisualTreeAttachmentEventArgs e )
    {
        _delay.Stop();
        IsVisible = false;
        base.OnDetachedFromVisualTree( e );
    }

    private void Update()
    {
        _delay.Stop();
        IsVisible = false;
        if ( IsBusy && this.IsAttachedToVisualTree() )
            _delay.Start();
    }
}
