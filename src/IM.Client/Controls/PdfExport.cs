using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using IM.Client.Api;
using IM.Client.Localization;

namespace IM.Client.Controls;

public static class PdfExport
{
    private static Action<string, byte[]>? _browserDownload;

    public static void UseBrowserDownload( Action<string, byte[]> download ) => _browserDownload = download;

    public static async Task SaveAsync( Control control, string fileName, PdfTable table )
    {
        try
        {
            if ( OperatingSystem.IsBrowser() && _browserDownload is { } download )
            {
                using var buffer = new MemoryStream();
                table.Write( buffer );
                download( fileName, buffer.ToArray() );
                return;
            }

            var storage = TopLevel.GetTopLevel( control )?.StorageProvider;
            if ( storage is null || !storage.CanSave )
            {
                Toasts.ShowError( UiLanguage.Text( "Saving files is not supported here." ) );
                return;
            }

            using var file = await storage.SaveFilePickerAsync( new FilePickerSaveOptions
            {
                SuggestedFileName = fileName,
                DefaultExtension = "pdf",
                FileTypeChoices = [new FilePickerFileType( "PDF document" ) { Patterns = ["*.pdf"], MimeTypes = ["application/pdf"] }]
            } );
            if ( file is null )
                return;

            using var pdf = new MemoryStream();
            table.Write( pdf );
            pdf.Position = 0;

            await using ( var stream = await file.OpenWriteAsync() )
            {
                if ( stream.CanSeek )
                    stream.SetLength( 0 );
                await pdf.CopyToAsync( stream );
            }
            Toasts.Show( UiLanguage.Format( "Exported {0}", file.Name ) );
        }
        catch ( Exception e ) when ( e is IOException or UnauthorizedAccessException or NotSupportedException )
        {
            Toasts.ShowError( UiLanguage.Format( "The PDF could not be saved: {0}", e.Message ) );
        }
    }
}
