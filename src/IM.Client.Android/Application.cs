using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace IM.Client.Android;

// Android blocks plain HTTP by default, but the development API has no HTTPS certificate it trusts.
#if DEBUG
[Application( UsesCleartextTraffic = true )]
#else
[Application]
#endif
public class Application : AvaloniaAndroidApplication<App>
{
    protected Application( nint javaReference, JniHandleOwnership transfer ) : base( javaReference, transfer ) { }

    protected override AppBuilder CustomizeAppBuilder( AppBuilder builder )
    {
        return base.CustomizeAppBuilder( builder )
            .WithInterFont();
    }
}