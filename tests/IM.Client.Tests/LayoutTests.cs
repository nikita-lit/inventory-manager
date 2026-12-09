using System.Collections.ObjectModel;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using IM.Client;
using IM.Client.Api;
using IM.Client.Controls;
using IM.Client.Features.Accounts;
using IM.Client.Features.Categories;
using IM.Client.Features.Login;
using IM.Client.Features.Overview;
using IM.Client.Features.History;
using IM.Client.Features.Main;
using IM.Client.Features.Orders;
using IM.Client.Features.Products;
using IM.Client.Features.Reports;
using IM.Client.Features.Settings;
using IM.Client.Features.Stock;
using IM.Client.Features.Suppliers;
using IM.Client.Localization;
using IM.Client.ViewModels;
using Xunit;

namespace IM.Client.Tests;

public sealed class LayoutFixture : IDisposable
{
    public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew( typeof( LayoutFixture ), AvaloniaTestIsolationLevel.PerAssembly );
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().WithInterFont().UseHeadless( new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false } );
    public void Dispose() => Session.Dispose();
}

public class LayoutTests( LayoutFixture fixture ) : IClassFixture<LayoutFixture>
{
    private static readonly Product Sample = new( Guid.NewGuid(), "OFC-1042", "Wireless ergonomic keyboard",
        89.90m, 10, Guid.NewGuid(), "Office essentials", Guid.NewGuid(), "Nordic Supply Co.", 48, 1, false );

    [Theory]
    [InlineData( 320, 640, false )]
    [InlineData( 320, 700, false )]
    [InlineData( 320, 760, false )]
    [InlineData( 390, 844, false )]
    [InlineData( 800, 1024, false )]
    [InlineData( 1280, 820, false )]
    [InlineData( 390, 844, true )]
    [InlineData( 1280, 820, true )]
    [InlineData( 1440, 900, true )]
    [InlineData( 844, 390, false )]
    [InlineData( 1920, 1080, true )]
    public Task All_pages_fit_the_viewport( int width, int height, bool dark ) => fixture.Session.Dispatch( () =>
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        foreach ( var (name, page) in Pages() )
        {
            var model = CreateShellModel();
            model.CurrentPage = page;
            var shell = new MainView { DataContext = model };
            var window = new Window { Width = width, Height = height, Content = shell };
            try
            {
                window.Show();
                Pump();
                var pageView = shell.GetVisualDescendants().OfType<UserControl>()
                    .First( view => ReferenceEquals( view.DataContext, page ) && view is not MainView );
                Assert.True( pageView.Bounds.Width > 0, name );
                if ( name.EndsWith( "-editor", StringComparison.Ordinal ) )
                {
                    var card = pageView.GetVisualDescendants().OfType<Border>().Single( border => border.Classes.Contains( "card" ) );
                    var title = pageView.GetVisualDescendants().OfType<TextBlock>().Single( text => text.Classes.Contains( "title" ) );
                    // Editors use the page column like the other pages, at most 1280 px wide.
                    Assert.True( card.Bounds.Width <= 1280, $"{name}: the card is {card.Bounds.Width} px wide." );
                    Assert.Equal( title.TranslatePoint( default, window )!.Value.X, card.TranslatePoint( default, window )!.Value.X, 1 );
                }
                if ( name == "products" )
                {
                    var list = pageView.GetVisualDescendants().OfType<ListBox>().Single();
                    Assert.True( list.Bounds.Height >= 80, $"The product list must remain usable at {width}×{height}. Height: {list.Bounds.Height}" );
                    var summary = pageView.GetVisualDescendants().OfType<ResponsiveGrid>()
                        .Single( grid => grid.Classes.Contains( "productSummary" ) );
                    Assert.Equal( height >= (width < 600 ? 760 : 700), summary.IsVisible );
                    if ( summary.IsEffectivelyVisible && width < 600 )
                        Assert.Equal( 2, summary.ColumnDefinitions.Count );
                    var search = pageView.GetVisualDescendants().OfType<TextBox>().Single( box => box.PlaceholderText == "Name or SKU" );
                    var categories = pageView.GetVisualDescendants().OfType<ComboBox>().Single();
                    AssertCaptionCentered( search, "Name or SKU" );
                    AssertCaptionCentered( categories, "All categories" );
                }
                if ( pageView is OrderView orderView )
                {
                    var panels = orderView.FindControl<ResponsiveGrid>( "OrderPanels" )!;
                    var (left, right) = (panels.Children[0], panels.Children[1]);
                    if ( panels.ColumnDefinitions.Count == 2 )
                        Assert.Equal( left.Bounds.Height, right.Bounds.Height, 1 );
                    else
                        Assert.True( right.Bounds.Top >= left.Bounds.Bottom );
                }
                foreach ( var control in pageView.GetVisualDescendants().OfType<Control>()
                    .Where( c => c.IsEffectivelyVisible && c is Button or TextBox or ComboBox or NumericUpDown or CalendarDatePicker ) )
                {
                    var origin = control.TranslatePoint( default, window );
                    if ( origin is null || control.Bounds.Width == 0 )
                        continue;
                    Assert.True( origin.Value.X >= -1 && origin.Value.X + control.Bounds.Width <= width + 1,
                        $"{name} at {width}×{height}: {control.GetType().Name} '{control.Name}' exceeds viewport: {origin.Value.X} + {control.Bounds.Width}" );
                    if ( control is Button { Content: string caption } )
                        AssertCaptionCentered( control, caption );
                }
                SaveSnapshot( window, $"{name}-{width}x{height}-{(dark ? "dark" : "light")}" );
            }
            finally { window.Close(); }
        }
    }, CancellationToken.None );

    [Theory]
    [InlineData( 390, 0 )]
    [InlineData( 800, 1 )]
    [InlineData( 1280, 2 )]
    public Task Navigation_adapts_and_keeps_mobile_drawer_open_when_keyboard_resizes( int width, int layout ) => fixture.Session.Dispatch( () =>
    {
        var model = CreateShellModel();
        model.CurrentPage = new ProductsViewModel( new ApiClient(), null );
        var view = new MainView { DataContext = model };
        var window = new Window { Width = width, Height = 820, Content = view };
        try
        {
            window.Show();
            Pump();
            var split = view.FindControl<SplitView>( "Shell" )!;
            var menu = view.FindControl<Button>( "MenuButton" )!;
            // Tablets and wider: the menu is a header; phones: a drawer behind the menu button.
            var header = view.FindControl<Border>( "Header" )!;
            Assert.False( split.IsPaneOpen );
            Assert.Equal( layout == 0, menu.IsVisible );
            Assert.Equal( layout > 0, header.IsVisible );
            Assert.Equal( layout == 1, view.Classes.Contains( "compact" ) );
            if ( layout > 0 )
            {
                // Products belongs to the catalog group, so the catalog's tabs show under the groups.
                Assert.True( model.IsCatalog );
                Assert.True( header.GetVisualDescendants().OfType<Button>().Single( b => b.Classes.Contains( "subTab" ) && b.Classes.Contains( "active" ) ).IsEffectivelyVisible );
            }
            if ( layout == 0 )
            {
                menu.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
                Assert.True( split.IsPaneOpen );
                window.Height = 500;
                Pump();
                Assert.True( split.IsPaneOpen );
                Assert.True( view.FindControl<Border>( "TopBar" )!.IsVisible );
                Assert.True( split.IsPaneOpen );
                var nav = view.GetVisualDescendants().OfType<Button>().First( button => button.Classes.Contains( "nav" ) );
                nav.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
                Assert.False( split.IsPaneOpen );
            }
            model.ShowSettingsCommand.Execute( null );
            Pump();
            Assert.IsType<SettingsView>( view.GetVisualDescendants().OfType<SettingsView>().Single() );
            model.ShowMyAccountCommand.Execute( null );
            Pump();
            var account = Assert.IsType<MyAccountViewModel>( model.CurrentPage );
            Assert.Equal( "Alex Morgan", account.Username );
            Assert.Equal( "Administrator", account.Role );
            Assert.Same( model.LogoutCommand, account.LogoutCommand );
            account.LogoutCommand.Execute( null );
            Pump();
            Assert.IsType<LoginViewModel>( model.CurrentPage );
            Assert.False( split.IsPaneOpen );
            Assert.False( view.FindControl<Border>( "TopBar" )!.IsVisible );
            Assert.False( header.IsVisible );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public Task Responsive_grid_reflows_when_the_second_card_is_hidden() => fixture.Session.Dispatch( () =>
    {
        var first = new Border { Height = 40 };
        var second = new Border { Height = 40 };
        var grid = new ResponsiveGrid { Children = { first, second } };
        var window = new Window { Width = 800, Height = 600, Content = grid };
        try
        {
            window.Show();
            Pump();
            Assert.Equal( 2, grid.ColumnDefinitions.Count );

            second.IsVisible = false;
            Pump();
            Assert.Single( grid.ColumnDefinitions );
            Assert.Equal( grid.Bounds.Width, first.Bounds.Width, 1 );

            second.IsVisible = true;
            Pump();
            Assert.Equal( 2, grid.ColumnDefinitions.Count );
            Assert.True( Grid.GetColumn( second ) > Grid.GetColumn( first ) );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public Task Sales_chart_selects_a_day_and_keeps_it_after_refresh() => fixture.Session.Dispatch( () =>
    {
        var model = (OverviewViewModel)Pages().Single( page => page.Item1 == "overview" ).Item2;
        var window = new Window { Width = 1024, Height = 820, Content = new OverviewView { DataContext = model } };
        try
        {
            window.Show();
            Pump();
            var chart = window.GetVisualDescendants().OfType<ListBox>().Single( list => list.Classes.Contains( "salesChart" ) );
            var day = chart.GetVisualDescendants().OfType<ListBoxItem>().ElementAt( 7 );
            Click( window, day );
            Assert.Equal( model.Sales[7], model.SelectedSale );
            Assert.Equal( model.SelectedSale?.Tip, ToolTip.GetTip( day.GetVisualDescendants().OfType<Grid>()
                .First( grid => ToolTip.GetTip( grid ) is string ) ) );
            model.Sales = model.Sales.Select( sale => sale with { Total = sale.Total + 1 } ).ToList();
            Pump();
            Assert.Same( model.Sales[7], model.SelectedSale );
            Assert.Same( model.SelectedSale, chart.SelectedItem );
            SaveSnapshot( window, "sales-chart-selected" );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public Task Dark_dropdown_uses_the_app_palette() => fixture.Session.Dispatch( () =>
    {
        var view = new StockView { DataContext = new StockViewModel( new ApiClient() ) };
        var window = new Window { Width = 560, Height = 670, Content = view, RequestedThemeVariant = ThemeVariant.Dark };
        try
        {
            window.Show();
            Pump();
            var combo = view.FindControl<ComboBox>( "DirectionBox" )!;
            var popup = combo.GetTemplateDescendants().OfType<Popup>().Single();
            popup.ShouldUseOverlayLayer = true;
            combo.IsDropDownOpen = true;
            Pump();
            var border = Assert.IsType<Border>( popup.Child );
            var background = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>( border.Background );
            Assert.Equal( Avalonia.Media.Color.Parse( "#18181B" ), background.Color );
            var selected = border.GetVisualDescendants().OfType<ComboBoxItem>().Single( item => item.IsSelected );
            var surface = selected.GetTemplateDescendants().OfType<ContentPresenter>().Single();
            var highlight = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>( surface.Background );
            Assert.Equal( Avalonia.Media.Color.Parse( "#1E2A44" ), highlight.Color );
            SaveSnapshot( window, "dropdown-dark" );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public Task Locale_changes_existing_labels_and_keeps_data_values() => fixture.Session.Dispatch( () =>
    {
        var view = new SettingsView { DataContext = new SettingsViewModel() };
        var window = new Window { Width = 480, Height = 520, Content = view };
        try
        {
            window.Show();
            Pump();
            var title = view.GetVisualDescendants().OfType<TextBlock>().Single( text => text.Classes.Contains( "title" ) );
            Assert.Equal( "Settings", title.Text );
            UiLanguage.Apply( "et" );
            Pump();
            Assert.Equal( "Seaded", title.Text );
            Assert.Equal( "Laos: 48", Sample.StockLabel );
            Assert.Equal( "Wireless ergonomic keyboard", Sample.Name );
            view.DataContext = new SettingsViewModel();
            Pump();
            SaveSnapshot( window, "settings-et" );
        }
        finally
        {
            UiLanguage.Apply( "en" );
            window.Close();
        }
    }, CancellationToken.None );

    [Fact]
    public Task Catalog_row_hover_keeps_the_rounded_frame() => fixture.Session.Dispatch( () =>
    {
        var catalog = new CatalogModel( _ => { }, _ => { } );
        catalog.Load( [Sample] );
        var window = new Window
        {
            Width = 1024, Height = 480, RequestedThemeVariant = ThemeVariant.Dark,
            Content = new ProductsView { DataContext = catalog }
        };
        try
        {
            window.Show();
            Pump();
            var frame = window.GetVisualDescendants().OfType<Border>().Single( border => border.Classes.Contains( "listFrame" ) );
            var row = frame.GetVisualDescendants().OfType<ListBoxItem>().Single();
            var presenter = row.GetTemplateDescendants().OfType<ContentPresenter>().Single();
            var borderBefore = presenter.BorderBrush;
            var backgroundBefore = presenter.Background;
            window.MouseMove( row.TranslatePoint( new Point( row.Bounds.Width / 2, row.Bounds.Height / 2 ), window )!.Value, RawInputModifiers.None );
            Pump();

            Assert.True( row.IsPointerOver );
            Assert.NotEqual( backgroundBefore, presenter.Background );
            Assert.Equal( borderBefore, presenter.BorderBrush );
            Assert.True( frame.ClipToBounds );
            Assert.True( frame.CornerRadius.BottomLeft > 0 );
            SaveSnapshot( window, "catalog-hover-dark" );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Theory]
    [InlineData( 320, 820, false )]
    [InlineData( 1280, 820, true )]
    [InlineData( 1440, 900, true )]
    [InlineData( 844, 390, true )]
    public Task Report_tabs_and_calendar_keep_their_interactions( int width, int height, bool dark ) => fixture.Session.Dispatch( () =>
    {
        var api = new ApiClient();
        var reports = new ReportsViewModel( api );
        reports.Sales.From = new DateTime( 2026, 12, 1 );
        reports.Sales.To = new DateTime( 2027, 1, 20 );
        var window = new Window
        {
            Width = width, Height = height, RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new ReportsView { DataContext = reports }
        };
        try
        {
            window.Show();
            Pump();
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            Click( window, (TabItem)tabs.Items[1]! );
            Assert.Same( reports.LowStock, tabs.SelectedContent );
            Click( window, (TabItem)tabs.Items[0]! );
            Assert.Same( reports.Sales, tabs.SelectedContent );
            var picker = tabs.GetVisualDescendants().OfType<CalendarDatePicker>().First();
            var popup = picker.GetTemplateDescendants().OfType<Popup>().Single();
            Click( window, picker.GetTemplateDescendants().OfType<Button>().Single( button => button.Name == "PART_Button" ) );

            Assert.True( picker.IsDropDownOpen );
            var calendar = (Calendar)popup.Child!;
            var origin = calendar.TranslatePoint( default, window )!.Value;
            Assert.True( origin.X >= -1 && origin.X + calendar.Bounds.Width <= width + 1 );
            Assert.True( origin.Y >= -1 && origin.Y + calendar.Bounds.Height <= height + 1 );
            SaveSnapshot( window, $"calendar-open-{width}x{height}-{(dark ? "dark" : "light")}" );

            var next = calendar.GetVisualDescendants().OfType<Button>().Single( button => button.Name == "PART_NextButton" );
            Click( window, next );
            Assert.Equal( 1, calendar.DisplayDate.Month );
            Assert.True( calendar.BlackoutDates.Contains( new DateTime( 2027, 1, 21 ) ) );
            var day = calendar.GetVisualDescendants().OfType<CalendarDayButton>()
                .Single( button => button.IsEffectivelyVisible && button.Content?.ToString() == "15" );
            Click( window, day );

            Assert.Equal( new DateTime( 2027, 1, 15 ), reports.Sales.From );
            Assert.False( picker.IsDropDownOpen );

            var input = picker.GetTemplateDescendants().OfType<TextBox>().Single();
            input.Focus();
            input.Text = "21.01.2027";
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            Pump();
            Assert.Equal( new DateTime( 2027, 1, 15 ), reports.Sales.From );
            Assert.Contains( "20.01.2027", reports.Sales.DateInputError );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    private static void Click( Window window, Control target )
    {
        var center = target.TranslatePoint( new Point( target.Bounds.Width / 2, target.Bounds.Height / 2 ), window )!.Value;
        window.MouseMove( center, RawInputModifiers.None );
        window.MouseDown( center, MouseButton.Left, RawInputModifiers.None );
        window.MouseUp( center, MouseButton.Left, RawInputModifiers.None );
        Pump();
    }

    [Fact]
    public Task Catalog_loading_waits_without_moving_the_list() => fixture.Session.Dispatch<bool>( async () =>
    {
        var catalog = new CatalogModel();
        catalog.Load( [Sample] );
        var view = new ProductsView { DataContext = catalog };
        var window = new Window { Width = 1024, Height = 720, Content = view };
        try
        {
            window.Show();
            Pump();
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();
            var indicator = view.GetVisualDescendants().OfType<LoadingIndicator>().Single();
            var initial = list.TranslatePoint( default, view );

            var quick = new TaskCompletionSource<List<Product>>();
            catalog.PendingFetch = quick.Task;
            var loading = catalog.LoadCommand.ExecuteAsync( null );
            Pump();
            Assert.False( indicator.IsVisible );
            quick.SetResult( [Sample] );
            await loading;
            Pump();
            Assert.False( indicator.IsVisible );

            var slow = new TaskCompletionSource<List<Product>>();
            catalog.PendingFetch = slow.Task;
            loading = catalog.LoadCommand.ExecuteAsync( null );
            await Task.Delay( 650 );
            Pump();
            Assert.True( indicator.IsVisible );
            Assert.Equal( initial, list.TranslatePoint( default, view ) );

            slow.SetResult( [Sample] );
            await loading;
            Pump();
            Assert.False( indicator.IsVisible );
            Assert.Equal( initial, list.TranslatePoint( default, view ) );
            return true;
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public void Refresh_keeps_the_existing_list_and_unchanged_rows()
    {
        var catalog = new CatalogModel();
        catalog.Load( [Sample, Sample with { Id = Guid.NewGuid(), Name = "Zebra label printer" }] );
        var list = catalog.Items;
        var unchanged = list[1];
        var changed = Sample with { Stock = 12 };

        catalog.Load( [changed, unchanged with { }], toFirstPage: false );

        Assert.Same( list, catalog.Items );
        Assert.Same( unchanged, catalog.Items[1] );
        Assert.Equal( changed, catalog.Items[0] );
    }

    [Fact]
    public async Task Sales_report_rejects_an_inverted_range_before_loading()
    {
        var model = new SalesReportViewModel( new ApiClient() )
        {
            From = new DateTime( 2026, 12, 11 ),
            To = new DateTime( 2026, 12, 7 )
        };
        await model.LoadCommand.ExecuteAsync( null );
        Assert.Equal( "The start date must be on or before the end date.", model.Error );
        Assert.Null( model.Report );
    }

    [Fact]
    public Task Product_pdf_includes_all_filtered_rows_and_wraps_long_names() => fixture.Session.Dispatch( () =>
    {
        var catalog = new CatalogModel();
        catalog.Load( [
            ..Enumerable.Range( 1, 52 ).Select( index => Sample with
            {
                Id = Guid.NewGuid(), Sku = $"P-{index:000}", Name = $"Молоток для мастерской {index:000} с длинным названием",
                SupplierName = "Põhjala varustus", Stock = 2, IsBelowMinimum = true
            } ),
            Sample
        ] );
        catalog.ShowStockCommand.Execute( "Low" );
        Assert.Equal( 25, catalog.Items.Count );
        var report = catalog.CreateReport();
        Assert.Equal( 52, report.Rows.Count );
        using var pdf = new MemoryStream();
        report.Write( pdf );
        var bytes = pdf.ToArray();
        Assert.StartsWith( "%PDF-", System.Text.Encoding.ASCII.GetString( bytes, 0, 5 ) );

        if ( Environment.GetEnvironmentVariable( "IM_UI_PDF_SAMPLES" ) is { Length: > 0 } directory )
        {
            Directory.CreateDirectory( directory );
            File.WriteAllBytes( Path.Combine( directory, "products.pdf" ), bytes );
            var movements = new ExportMovements();
            movements.Seed( [new StockMovementInfo( Guid.NewGuid(), Sample.Id, Sample.Sku, Sample.Name, "Incoming", 8,
                DateTimeOffset.Now, "Поставка от Põhjala varustus", null )] );
            using ( var file = File.Create( Path.Combine( directory, "movements.pdf" ) ) )
                movements.CreateReport().Write( file );
            var orders = new ExportOrders();
            orders.Seed( [new OrderResponse( Guid.NewGuid(), DateTimeOffset.Now, 179.80m,
                [new OrderLineInfo( Sample.Id, "Комплект для склада", 2, 89.90m )] )] );
            using ( var file = File.Create( Path.Combine( directory, "orders.pdf" ) ) )
                orders.CreateReport().Write( file );
        }
    }, CancellationToken.None );

    private sealed class ExportMovements() : MovementsViewModel( new ApiClient() )
    {
        public void Seed( List<StockMovementInfo> rows ) => Show( rows );
    }

    private sealed class ExportOrders() : OrdersViewModel( new ApiClient() )
    {
        public void Seed( List<OrderResponse> rows ) => Show( rows );
    }

    [Fact]
    public void Catalog_summary_tracks_search_results_and_live_stock_changes()
    {
        var model = new CatalogModel();
        model.Load( [Sample] );
        Assert.Equal( 1, model.VisibleProducts );
        Assert.Equal( 48, model.UnitsInStock );
        Assert.Equal( 0, model.LowStockCount );
        model.ApplyStock( new StockChanged( Sample.Id, 3 ) );
        Assert.Equal( 3, model.UnitsInStock );
        Assert.Equal( 1, model.LowStockCount );
        model.Load( [] );
        Assert.Equal( 0, model.VisibleProducts );
        Assert.Equal( 0, model.UnitsInStock );
    }

    private class CatalogModel( Action<Product?>? edit = null, Action<Product>? open = null )
        : ProductsViewModel( new ApiClient(), edit, open )
    {
        public Task<List<Product>>? PendingFetch { get; set; }

        protected override Task<List<Product>> FetchAsync() => PendingFetch ?? base.FetchAsync();

        public void Load( List<Product> products, bool toFirstPage = true )
        {
            Show( products, toFirstPage );
        }
    }

    private static MainViewModel CreateShellModel()
    {
        var model = new MainViewModel();
        // Presentation fixtures never authenticate or contact a server.
        var api = (ApiClient)typeof( MainViewModel ).GetField( "_api", BindingFlags.NonPublic | BindingFlags.Instance )!.GetValue( model )!;
        typeof( ApiClient ).GetProperty( nameof( ApiClient.Role ) )!.SetValue( api, "Admin" );
        typeof( ApiClient ).GetProperty( nameof( ApiClient.Username ) )!.SetValue( api, "Alex Morgan" );
        return model;
    }

    private static IEnumerable<(string, ViewModelBase)> Pages()
    {
        var api = new ApiClient();
        typeof( ApiClient ).GetProperty( nameof( ApiClient.Role ) )!.SetValue( api, "Admin" );
        yield return ("login", new LoginViewModel( api, () => { } ));
        var catalog = new CatalogModel( _ => { } );
        catalog.Load( [
            Sample,
            Sample with { Id = Guid.NewGuid(), Name = "Adjustable desk lamp", Sku = "OFC-1086", Stock = 4, Price = 45.50m, IsBelowMinimum = true },
            Sample with { Id = Guid.NewGuid(), Name = "A4 recycled paper · 500 sheets", Sku = "OFC-2031", Stock = 126, Price = 6.80m },
            Sample with { Id = Guid.NewGuid(), Name = "Extra long product name to check wrapping on small phone screens", Sku = "OFC-2040", Stock = 12 },
            ..Enumerable.Range( 1, 25 ).Select( i => Sample with { Id = Guid.NewGuid(), Name = $"Workshop item {i}", Sku = $"W-{i}" } )
        ] );
        yield return ("products", catalog);
        yield return ("empty-products", new ProductsViewModel( api, _ => { } ) { IsEmpty = true });
        yield return ("categories", new CategoriesViewModel( api, _ => { } ) { Items = [new Category( Guid.NewGuid(), "Office essentials" ) { Stock = new StockSummary( 29, 1390, 1, 114312.80m ) },
            new Category( Guid.NewGuid(), "Packaging" ) { Stock = new StockSummary( 4, 807, 1, 1985.50m ) }] });
        yield return ("suppliers", new SuppliersViewModel( api, _ => { } ) { Items = [new Supplier( Guid.NewGuid(), "Nordic Supply Co.", "orders@nordic-supply.example", "+372 5550 1234" ) { Stock = new StockSummary( 1, 48, 0, 4315.20m ) }] });
        yield return ("accounts", new AccountsViewModel( api, _ => { } )
        {
            Items = [new User( Guid.NewGuid(), "alex.morgan", "WarehouseWorker" ) { CanBeManaged = true },
                new User( Guid.NewGuid(), "mari.tamm", "WarehouseWorker" ), new User( Guid.NewGuid(), "admin", "Admin" ) { IsCurrentUser = true }]
        });
        var movement = new StockMovementInfo( Guid.NewGuid(), Sample.Id, Sample.Sku, Sample.Name, "Incoming", 20,
            DateTimeOffset.Now, "Supplier delivery with a long note to check wrapping", null );
        var sale = movement with { Id = Guid.NewGuid(), Direction = "Outgoing", Quantity = 2, OrderId = Guid.NewGuid() };
        var placed = new OrderResponse( Guid.NewGuid(), DateTimeOffset.Now, 179.80m, [new OrderLineInfo( Sample.Id, Sample.Name, 2, 89.90m )] );
        var low = Sample with { Id = Guid.NewGuid(), Name = "Adjustable desk lamp", Stock = 0, IsBelowMinimum = true };
        var short_ = Sample with { Id = Guid.NewGuid(), Name = "Stretch film 500 mm", Stock = 3, MinimumStock = 10, IsBelowMinimum = true };
        yield return ("overview", new OverviewViewModel( api, _ => { }, _ => { }, _ => { }, () => { }, () => { } )
        {
            Products = [Sample, low, short_], RecentOrders = [placed],
            TopProducts = [new TopProduct( Sample.Id, Sample.Name, 24, 2157.60m, 1 ), new TopProduct( low.Id, "Adjustable desk lamp with a long name", 9, 409.50m, 0.19 )],
            Sales = Enumerable.Range( 0, 30 ).Select( i => new SalesBar( DateOnly.FromDateTime( DateTime.Today ).AddDays( i - 29 ), i * 10,
                i * 6.8, i, i % 4, ( 29 - i ) % 7 == 0 ? DateTime.Today.AddDays( i - 29 ).ToString( "dd MMM" ) : "" ) ).ToList()
        });
        var history = new HistoryViewModel( api );
        // A manual movement with its undo button, one already undone and an order sale, so every row kind is drawn.
        var undone = movement with { Id = Guid.NewGuid(), Quantity = 3, IsReversed = true };
        history.Movements.Items = [movement, undone, sale];
        history.Orders.Items = [placed];
        yield return ("history", history);
        yield return ("order-history", history.Orders);
        yield return ("product-details", new ProductDetailsViewModel( api, Sample, () => { }, _ => { } ) { Movements = [movement, sale] });
        yield return ("product-editor", new ProductEditorViewModel( api, Sample ));
        yield return ("product-editor-delete", new ProductEditorViewModel( api, Sample ) { IsConfirmingDelete = true });
        yield return ("category-editor", new CategoryEditorViewModel( api, null ));
        yield return ("supplier-editor", new SupplierEditorViewModel( api,
            new Supplier( Guid.NewGuid(), "Nordic Supply Co.", "orders@nordic-supply.example", "+372 5550 1234" ) ));
        yield return ("account-editor", new AccountEditorViewModel( api ));
        yield return ("settings", new SettingsViewModel());
        yield return ("account-editor-existing", new AccountEditorViewModel( api, new User( Guid.NewGuid(), "alex.morgan", "WarehouseWorker" ) ));
        yield return ("my-account", new MyAccountViewModel( api, "Alex Morgan", "Administrator",
            new CommunityToolkit.Mvvm.Input.RelayCommand( () => { } ), _ => { } ));
        yield return ("my-account-password", new MyAccountViewModel( api, "Alex Morgan", "Administrator",
            new CommunityToolkit.Mvvm.Input.RelayCommand( () => { } ), _ => { } ) { IsChangingPassword = true });
        yield return ("order-details", new OrderDetailsViewModel( api, new OrderResponse( Guid.NewGuid(), DateTimeOffset.Now, 179.80m,
            [new OrderLineInfo( Sample.Id, "Комплект для склада с очень длинным названием", 2, 89.90m )] ), () => { }, _ => { } ));
        yield return ("supplier-details", new SupplierDetailsViewModel( api,
            new Supplier( Guid.NewGuid(), "Nordic Supply Co.", "orders@nordic-supply.example", "+372 5550 1234" ), () => { }, _ => { }, _ => { } )
        {
            Products = [Sample], HasLoaded = true
        });
        var stock = new StockViewModel( api );
        stock.Products.Add( Sample );
        stock.SelectedProduct = Sample;
        yield return ("stock", stock);
        var order = new OrderViewModel( api );
        order.Products.Add( Sample );
        order.Lines.Add( new OrderLine( Sample, 2 ) );
        yield return ("order", order);
        yield return ("empty-order", new OrderViewModel( api ));
        var reports = new ReportsViewModel( api );
        reports.Sales.Report = new SalesReport( new DateOnly( 2026, 12, 1 ), new DateOnly( 2026, 12, 3 ), 12, 1078.80m,
            [new SalesCategory( Sample.CategoryId, Sample.CategoryName, 12, 1078.80m,
                [new SalesProduct( Sample.Id, Sample.Sku, Sample.Name, 12, 1078.80m )] )] );
        yield return ("reports", reports);
        yield return ("low-stock", new LowStockReportsViewModel( api )
        {
            Reports = [new LowStockReportSummary( Guid.NewGuid(), new DateTimeOffset( 2026, 12, 3, 2, 0, 0, TimeSpan.Zero ), 2 )],
            Report = new LowStockReport( Guid.NewGuid(), DateTimeOffset.UtcNow, [new LowStockReportItem( Sample.Sku, Sample.Name, 4, 10 )] )
        });
    }

    private static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertCaptionCentered( Control control, string caption )
    {
        var label = control.GetVisualDescendants().OfType<TextBlock>()
            .First( text => text.IsEffectivelyVisible && text.Text == caption );
        var top = label.TranslatePoint( default, control )!.Value.Y + label.Padding.Top;
        var offset = top + label.TextLayout.Height / 2 - control.Bounds.Height / 2;
        Assert.True( Math.Abs( offset ) <= 1, $"Caption '{caption}' is {offset:F1} px from the vertical centre of its {control.GetType().Name}." );
    }

    private static void SaveSnapshot( Window window, string name )
    {
        var directory = Environment.GetEnvironmentVariable( "IM_UI_SNAPSHOTS" );
        if ( string.IsNullOrEmpty( directory ) )
            return;
        Directory.CreateDirectory( directory );
        using var bitmap = window.CaptureRenderedFrame();
        Assert.NotNull( bitmap );
        bitmap.Save( Path.Combine( directory, name + ".png" ), new Avalonia.Media.Imaging.PngBitmapEncoderOptions() );
    }
}
