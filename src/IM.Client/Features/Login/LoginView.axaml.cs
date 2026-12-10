using Avalonia.Controls;

namespace IM.Client.Features.Login;

public partial class LoginView : UserControl
{
    public LoginView() => InitializeComponent();

    protected override void OnSizeChanged( SizeChangedEventArgs e )
    {
        base.OnSizeChanged( e );
        var showStory = e.NewSize.Width >= 960 && e.NewSize.Height >= 620;
        Story.IsVisible = showStory;
        LoginLayout.ColumnDefinitions[0].Width = showStory ? GridLength.Star : new GridLength( 0 );
        MobileBrand.IsVisible = !showStory;
    }
}
