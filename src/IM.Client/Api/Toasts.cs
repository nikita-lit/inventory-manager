using System;

namespace IM.Client.Api;

// Short confirmations such as "Product saved", shown by the shell for a few seconds.
public static class Toasts
{
    public static event Action<string>? Shown;

    public static void Show( string message )
    {
        Shown?.Invoke( message );
    }
}
