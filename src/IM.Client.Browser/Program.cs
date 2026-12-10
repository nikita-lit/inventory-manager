using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Browser;
using IM.Client.Controls;
using IM.Client.Features.Settings;

namespace IM.Client.Browser;

internal sealed partial class Program
{
    private static Task Main( string[] args )
    {
        AppearancePreferences.UseBrowserStorage( ReadPreference, SavePreference );
        PdfExport.UseBrowserDownload( DownloadPdf );
        return BuildAvaloniaApp()
            .WithInterFont()
            .StartBrowserAppAsync( "out" );
    }

    public static AppBuilder BuildAvaloniaApp() { return AppBuilder.Configure<App>(); }

    [JSImport( "globalThis.inventoryPreferences.readPreference" )]
    private static partial string? ReadPreference( string key );

    [JSImport( "globalThis.inventoryPreferences.savePreference" )]
    private static partial bool SavePreference( string key, string value );

    [JSImport( "globalThis.downloadInventoryPdf" )]
    private static partial void DownloadPdf( string fileName, byte[] pdf );
}
