using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia.Platform;
using SkiaSharp;

namespace IM.Client.Api;

public sealed record PdfColumn( string Heading, float Weight, bool RightAligned = false );

public sealed record PdfTable( string Title, PdfColumn[] Columns, IReadOnlyList<string[]> Rows )
{
    private const float PageWidth = 842;
    private const float PageHeight = 595;
    private const float Margin = 36;
    private const float BodyTop = 117;
    private const float BodyBottom = 548;
    private const float CellPadding = 7;
    private const float LineHeight = 13;

    public void Write( Stream output )
    {
        using var regular = OpenTypeface( "Regular" );
        using var bold = OpenTypeface( "SemiBold" );
        using var body = new SKFont( regular, 10 );
        using var heading = new SKFont( bold, 10 );
        using var title = new SKFont( bold, 25 );
        using var paint = new SKPaint { IsAntialias = true };
        using var document = SKDocument.CreatePdf( output, new SKDocumentPdfMetadata { Title = Title, Creator = "Inventory Manager" } )
            ?? throw new NotSupportedException( "PDF export is unavailable on this device." );

        var weight = Columns.Sum( column => column.Weight );
        var widths = Columns.Select( column => (PageWidth - 2 * Margin) * column.Weight / weight ).ToArray();
        var pageNumber = 0;
        SKCanvas page = null!;
        StartPage();
        var y = BodyTop;

        if ( Rows.Count == 0 )
            DrawText( "No records to export.", Margin + CellPadding, y + 23, body, "#526174" );

        for ( var rowIndex = 0; rowIndex < Rows.Count; rowIndex++ )
        {
            var row = Rows[rowIndex];
            var cells = row.Select( (text, index) => Wrap( text, body, widths[index] - 2 * CellPadding ) ).ToArray();
            var heightInLines = cells.Max( cell => cell.Count );

            var capacity = (int)((BodyBottom - y - 2 * CellPadding) / LineHeight);
            if ( heightInLines > capacity && y > BodyTop )
                NextPage();

            for ( var firstLine = 0; firstLine < heightInLines; )
            {
                var linesOnPage = Math.Min( heightInLines - firstLine, (int)((BodyBottom - y - 2 * CellPadding) / LineHeight) );
                var height = linesOnPage * LineHeight + 2 * CellPadding;
                if ( rowIndex % 2 == 0 )
                    Fill( Margin, y, PageWidth - 2 * Margin, height, "#F3F7F9" );

                var x = Margin;
                for ( var column = 0; column < Columns.Length; column++ )
                {
                    for ( var line = 0; line < linesOnPage && firstLine + line < cells[column].Count; line++ )
                    {
                        var text = cells[column][firstLine + line];
                        var left = Columns[column].RightAligned
                            ? x + widths[column] - CellPadding - body.MeasureText( text )
                            : x + CellPadding;
                        DrawText( text, left, y + CellPadding + 9 + line * LineHeight, body, "#1D2B36" );
                    }
                    x += widths[column];
                }

                firstLine += linesOnPage;
                y += height;
                if ( firstLine < heightInLines )
                    NextPage();
            }
        }

        document.EndPage();
        document.Close();
        return;

        void NextPage()
        {
            document.EndPage();
            StartPage();
            y = BodyTop;
        }

        void StartPage()
        {
            // Assign before drawing so the helpers use this page's canvas.
            page = document.BeginPage( PageWidth, PageHeight );
            pageNumber++;
            DrawText( "Inventory Manager", Margin, 41, heading, "#16755B" );
            DrawText( Title, Margin, 76, title, "#142A32" );
            Fill( Margin, 91, PageWidth - 2 * Margin, 26, "#142A32" );
            var x = Margin;
            for ( var i = 0; i < Columns.Length; i++ )
            {
                var column = Columns[i];
                var left = column.RightAligned
                    ? x + widths[i] - CellPadding - heading.MeasureText( column.Heading )
                    : x + CellPadding;
                DrawText( column.Heading, left, 107, heading, "#FFFFFF" );
                x += widths[i];
            }
            Fill( Margin, 562, PageWidth - 2 * Margin, 1, "#DCE6EB" );
            var footer = $"Page {pageNumber}";
            DrawText( footer, PageWidth - Margin - body.MeasureText( footer ), 578, body, "#526174" );
        }

        void Fill( float x, float top, float width, float height, string color )
        {
            paint.Color = SKColor.Parse( color );
            page.DrawRect( x, top, width, height, paint );
        }

        void DrawText( string text, float x, float baseline, SKFont font, string color )
        {
            paint.Color = SKColor.Parse( color );
            page.DrawText( text, x, baseline, SKTextAlign.Left, font, paint );
        }
    }

    private static SKTypeface OpenTypeface( string weight )
    {
        using var source = AssetLoader.Open( new Uri( $"avares://Avalonia.Fonts.Inter/Assets/Inter-{weight}.ttf" ) );
        using var buffer = new MemoryStream();
        source.CopyTo( buffer );
        using var data = SKData.CreateCopy( buffer.ToArray() );
        return SKTypeface.FromData( data ) ?? throw new NotSupportedException( "The report font could not be loaded." );
    }

    private static IReadOnlyList<string> Wrap( string text, SKFont font, float width )
    {
        var lines = new List<string>();
        foreach ( var paragraph in text.Replace( "\r\n", "\n" ).Replace( '\r', '\n' ).Split( '\n' ) )
        {
            var line = "";
            foreach ( var word in paragraph.Split( [' ', '\t'], StringSplitOptions.RemoveEmptyEntries ) )
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if ( font.MeasureText( candidate ) <= width )
                {
                    line = candidate;
                    continue;
                }

                if ( line.Length > 0 )
                    lines.Add( line );
                line = "";
                var elements = StringInfo.GetTextElementEnumerator( word );
                while ( elements.MoveNext() )
                {
                    var element = elements.GetTextElement();
                    if ( line.Length > 0 && font.MeasureText( line + element ) > width )
                    {
                        lines.Add( line );
                        line = "";
                    }
                    line += element;
                }
            }
            lines.Add( line );
        }
        return lines;
    }
}
