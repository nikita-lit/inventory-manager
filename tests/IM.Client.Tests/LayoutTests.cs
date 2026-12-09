using System.Collections.ObjectModel;
using System.Reflection;
using Avalonia;
using Avalonia.Automation;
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
                if ( pageView is SupplierDetailsView or ProductDetailsView or OrderDetailsView )
                {
                    var header = pageView.GetVisualDescendants().OfType<ResponsiveGrid>().Single( grid => grid.Classes.Contains( "pageHeader" ) );
                    var actions = header.Children.OfType<WrapPanel>().Single();
                    var back = pageView.FindControl<Button>( "BackButton" )!;
                    Assert.Contains( back, actions.Children );
                    Assert.Equal( new Thickness( 1 ), back.BorderThickness );
                    if ( header.ColumnDefinitions.Count == 2 )
                    {
                        var backRight = back.TranslatePoint( new Point( back.Bounds.Width, 0 ), header )!.Value.X;
                        Assert.Equal( header.Bounds.Width, backRight, 1 );
                    }
                }
                if ( page is EditorViewModel or SettingsViewModel or MyAccountViewModel )
                {
                    var column = pageView.GetVisualDescendants().OfType<StackPanel>().Single( panel => panel.Classes.Contains( "editorPage" ) );
                    Assert.InRange( column.Bounds.Width, 1, 480 );
                    Assert.DoesNotContain( column.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains( "card" ) );
                    if ( page is not MyAccountViewModel )
                    {
                        var fields = column.GetVisualDescendants().OfType<StackPanel>().Single( panel => panel.Classes.Contains( "formFields" ) );
                        var title = column.GetVisualDescendants().OfType<TextBlock>().Single( text => text.Classes.Contains( "title" ) );
                        Assert.Equal( title.TranslatePoint( default, column )!.Value.X, fields.TranslatePoint( default, column )!.Value.X, 1 );
                        if ( page is EditorViewModel editor )
                        {
                            var header = Assert.IsType<Grid>( title.GetVisualParent() );
                            var back = header.Children.OfType<Button>().Single();
                            Assert.Same( editor.CancelCommand, back.Command );
                            Assert.True( title.Bounds.Right <= back.Bounds.Left );
                            Assert.InRange( Math.Abs( title.Bounds.Center.Y - back.Bounds.Center.Y ), 0, 1 );
                            Assert.Equal( fields.Bounds.Width, back.Bounds.Right, 1 );
                            var delete = column.GetVisualDescendants().OfType<Button>().SingleOrDefault( button =>
                                button.IsEffectivelyVisible && (button.Command == editor.AskDeleteCommand || button.Command == editor.DeleteCommand) );
                            if ( editor.IsNew )
                                Assert.Null( delete );
                            else
                                Assert.Equal( "Delete", delete?.Content );
                        }

                        double previousBottom = 0;
                        foreach ( var group in fields.Children.OfType<StackPanel>().Where( field => field.IsEffectivelyVisible ) )
                        {
                            var input = group.Children.Single( control => control is TextBox or ComboBox or NumericUpDown );
                            var origin = input.TranslatePoint( default, fields )!.Value;
                            Assert.Equal( 0, origin.X, 1 );
                            Assert.Equal( fields.Bounds.Width, input.Bounds.Width, 1 );
                            Assert.True( origin.Y >= previousBottom, $"{name}: '{input.Name}' overlaps the preceding field." );
                            previousBottom = origin.Y + input.Bounds.Height;
                        }
                    }
                }
                if ( name == "products" )
                {
                    var list = pageView.GetVisualDescendants().OfType<ListBox>().Single();
                    Assert.True( list.Bounds.Height >= 80, $"The product list must remain usable at {width}×{height}. Height: {list.Bounds.Height}" );
                    var summary = pageView.GetVisualDescendants().OfType<ResponsiveGrid>()
                        .Single( grid => grid.Classes.Contains( "productSummary" ) );
                    Assert.Equal( height >= (width < 600 ? 800 : 700), summary.IsVisible );
                    if ( summary.IsEffectivelyVisible && width < 600 )
                        Assert.Equal( 2, summary.ColumnDefinitions.Count );
                    var search = pageView.GetVisualDescendants().OfType<TextBox>().Single( box => box.PlaceholderText == "Name or SKU" );
                    var categories = pageView.GetVisualDescendants().OfType<ComboBox>().Single();
                    var filterPanel = search.GetVisualAncestors().OfType<Border>().First( border => border.Classes.Contains( "summaryCard" ) );
                    var stockSwitch = filterPanel.GetVisualDescendants().OfType<Border>().Single( border => border.Classes.Contains( "stockFilters" ) );
                    Assert.Single( stockSwitch.GetVisualDescendants().OfType<Button>(), segment => segment.Classes.Contains( "active" ) );
                    if ( filterPanel.Bounds.Width > 480 )
                        Assert.Equal( 216, categories.Bounds.Width, 1 );
                    else if ( width <= 390 )
                        Assert.Equal( search.Bounds.Width, categories.Bounds.Width, 1 );
                    AssertCaptionCentered( search, "Name or SKU" );
                    AssertCaptionCentered( categories, "All categories" );
                }
                if ( pageView is CategoriesView or SuppliersView )
                {
                    var search = pageView.GetVisualDescendants().OfType<TextBox>().Single();
                    Assert.Contains( search.GetVisualAncestors().OfType<Border>(),
                        border => border.Classes.Contains( "card" ) && border.Classes.Contains( "summaryCard" ) );
                }
                if ( pageView is OrderView orderView )
                {
                    var panels = orderView.FindControl<Grid>( "OrderPanels" )!;
                    var cart = orderView.FindControl<Border>( "OrderCart" )!;
                    var openCart = orderView.FindControl<Button>( "OpenCartButton" )!;
                    Assert.Equal( width >= 900, cart.IsEffectivelyVisible );
                    Assert.Equal( width < 900, openCart.IsEffectivelyVisible );
                    Assert.Single( orderView.GetVisualDescendants().OfType<ProductFormFilters>() );
                    if ( page is OrderViewModel { HasMatches: true } )
                    {
                        var table = orderView.GetVisualDescendants().OfType<Border>().Single( border => border.Classes.Contains( "listFrame" ) );
                        var tableHeader = table.GetVisualDescendants().OfType<Grid>()
                            .Single( grid => grid.Classes.Contains( "tableHeader" ) );
                        Assert.Equal( table.Bounds.Width > 760, tableHeader.IsEffectivelyVisible );
                    }
                    if ( cart.IsEffectivelyVisible )
                    {
                        Assert.True( cart.Bounds.Width < panels.Children[0].Bounds.Width );
                        Assert.Equal( panels.Children[0].Bounds.Top, cart.Bounds.Top, 1 );
                    }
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
    [InlineData( 390 )]
    [InlineData( 1280 )]
    public Task History_tabs_stay_above_the_shared_filters( int width ) => fixture.Session.Dispatch( () =>
    {
        var model = new HistoryViewModel( new ApiClient() ) { Search = "Hammer" };
        var window = new Window { Width = width, Height = 820, Content = new HistoryView { DataContext = model } };
        try
        {
            window.Show();
            Pump();
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            var search = tabs.GetVisualDescendants().OfType<TextBox>().Single( box => box.Name == "HistorySearch" );
            var movements = (TabItem)tabs.Items[0]!;
            var orders = (TabItem)tabs.Items[1]!;
            var direction = tabs.GetVisualDescendants().OfType<Border>()
                .Single( panel => panel.Classes.Contains( "historyChips" ) );
            // The same segmented control as the stock filter of the product lists.
            Assert.True( direction.Classes.Contains( "segmented" ) );
            Assert.True( movements.TranslatePoint( new Point( 0, movements.Bounds.Height ), window )!.Value.Y <
                search.TranslatePoint( default, window )!.Value.Y );
            Assert.Equal( "Hammer", search.Text );
            Assert.True( direction.IsEffectivelyVisible );

            Click( window, orders );
            Assert.Equal( 1, model.SelectedTab );
            Assert.Same( model.Orders, tabs.SelectedContent );
            Assert.False( direction.IsEffectivelyVisible );
            Assert.Same( search, tabs.GetVisualDescendants().OfType<TextBox>().Single( box => box.Name == "HistorySearch" ) );
            Assert.Equal( "Hammer", search.Text );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Theory]
    [InlineData( 390, false )]
    [InlineData( 1280, true )]
    public Task Toast_tells_what_changed_and_closes( int width, bool dark ) => fixture.Session.Dispatch( () =>
    {
        var model = CreateShellModel( "Alex Morgan" );
        model.CurrentPage = new ProductsViewModel( new ApiClient(), null );
        var view = new MainView { DataContext = model };
        var window = new Window { Width = width, Height = 720, Content = view, RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
        try
        {
            window.Show();
            Pump();
            var toast = view.FindControl<Border>( "Toast" )!;
            Assert.False( toast.IsEffectivelyVisible );

            Toasts.ShowMovement( "HMR-500", "Hammer", "Incoming", 1, 30 );
            Pump();
            Assert.True( toast.IsEffectivelyVisible );
            Assert.Contains( toast.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "+1 Hammer received" );
            Assert.Contains( toast.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Stock 29 → 30" && text.IsEffectivelyVisible );
            var link = toast.GetVisualDescendants().OfType<Button>().Single( button => button.Classes.Contains( "link" ) );
            Assert.True( link.IsEffectivelyVisible );
            Assert.Equal( "HMR-500", model.CurrentToast!.HistorySearch );
            Assert.True( toast.Bounds.Right <= window.Bounds.Width );
            SaveSnapshot( window, $"toast-{width}-{(dark ? "dark" : "light")}" );

            Toasts.ShowMovement( "HMR-500", "Hammer", "Outgoing", 5, 25 );
            Pump();
            Assert.Equal( ("−5 Hammer removed", "Stock 30 → 25"), (model.CurrentToast!.Text, model.CurrentToast.Detail) );
            // A long name wraps the title, while the stock change stays on one line.
            Toasts.ShowMovement( "HT-103", "Adjustable wrench 250 mm with a very long name", "Incoming", 1, 6 );
            Pump();
            var detail = toast.GetVisualDescendants().OfType<TextBlock>().Single( text => text.Text == "Stock 5 → 6" );
            Assert.True( detail.Bounds.Height < 24 );
            SaveSnapshot( window, $"toast-long-{width}-{(dark ? "dark" : "light")}" );

            Click( window, toast.GetVisualDescendants().OfType<Button>().Single( button => button.Classes.Contains( "toastClose" ) ) );
            Assert.False( toast.IsEffectivelyVisible );

            Toasts.Show( "Product saved." );
            Pump();
            Assert.False( link.IsEffectivelyVisible );
            Toasts.ShowError( "The PDF could not be saved." );
            Pump();
            Assert.True( toast.Classes.Contains( "error" ) );
            SaveSnapshot( window, $"toast-error-{width}-{(dark ? "dark" : "light")}" );
            model.CloseToastCommand.Execute( null );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Theory]
    [InlineData( 390, 0 )]
    [InlineData( 760, 1 )]
    [InlineData( 800, 1 )]
    [InlineData( 1100, 2 )]
    [InlineData( 1280, 2 )]
    public Task Navigation_adapts_and_keeps_mobile_drawer_open_when_keyboard_resizes( int width, int layout ) => fixture.Session.Dispatch( () =>
    {
        var username = width == 1100 ? "alexandra.morgan.warehouse" : "Alex Morgan";
        var model = CreateShellModel( username );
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
                var tabs = header.GetVisualDescendants().OfType<Button>()
                    .Where( button => button.IsEffectivelyVisible && button.Classes.Contains( "subTab" ) ).ToArray();
                Assert.Single( tabs, tab => tab.Classes.Contains( "active" ) );
                Assert.Equal( 3, tabs.Length );
                var groups = header.GetVisualDescendants().OfType<StackPanel>().Single( panel => panel.Classes.Contains( "headerLinks" ) );
                var links = groups.Children.OfType<Button>().ToArray();
                Assert.Equal( 5, links.Length );
                Assert.All( links.Concat( tabs ), button =>
                {
                    Assert.Single( button.GetVisualDescendants().OfType<AppIcon>() );
                    Assert.False( string.IsNullOrEmpty( AutomationProperties.GetName( button ) ) );
                } );
                Assert.Equal( 3, groups.Children.OfType<Border>().Count( border => border.IsEffectivelyVisible ) );
                var row = Assert.IsType<Grid>( groups.GetVisualParent() );
                var profile = row.Children.Single( control => Grid.GetColumn( control ) == 2 );
                var lastLink = links[^1];
                var linksEnd = lastLink.TranslatePoint( new Point( lastLink.Bounds.Width, 0 ), row )!.Value.X;
                Assert.True( linksEnd <= profile.Bounds.Left,
                    $"Navigation ends at {linksEnd}, but the profile controls start at {profile.Bounds.Left}." );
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
            Assert.Equal( username, account.Username );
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

    [Theory]
    [InlineData( 390, 670 )]
    [InlineData( 1040, 800 )]
    public Task Stock_picker_filters_products_in_an_overlay( int width, int height ) => fixture.Session.Dispatch( () =>
    {
        var outOfStock = Sample with { Id = Guid.NewGuid(), Sku = "OTHER-01", Name = "Desk lamp", Stock = 0 };
        var otherCategory = Sample with { Id = Guid.NewGuid(), Sku = "OTHER-02", Name = "Packing tape", CategoryId = Guid.NewGuid(), CategoryName = "Packing", Stock = 0 };
        var model = new StockViewModel( new ApiClient() )
        {
            Products = [
                Sample, outOfStock, otherCategory,
                Sample with { Id = Guid.NewGuid(), Sku = "OTHER-03", Name = "USB-C hub", Stock = 4, IsBelowMinimum = true }
            ]
        };
        var view = new StockView { DataContext = model };
        var window = new Window { Width = width, Height = height, Content = view, RequestedThemeVariant = ThemeVariant.Dark };
        try
        {
            window.Show();
            Pump();
            var impact = view.FindControl<StackPanel>( "StockImpact" )!;
            var trigger = view.FindControl<Button>( "ProductButton" )!;
            var picker = view.FindControl<ProductPicker>( "ProductSearch" )!;
            var input = picker.FindControl<ProductFormFilters>( "Filters" )!.FindControl<TextBox>( "SearchBox" )!;
            Assert.False( impact.IsEffectivelyVisible );
            Assert.False( picker.IsEffectivelyVisible );

            Click( window, trigger );
            Assert.True( picker.IsEffectivelyVisible );
            Assert.False( trigger.IsEffectivelyEnabled );
            var dialog = picker.FindControl<Border>( "PickerDialog" )!;
            var close = picker.FindControl<Button>( "CloseButton" )!;
            var category = picker.GetVisualDescendants().OfType<ComboBox>().Single();
            Assert.Equal( "Close", AutomationProperties.GetName( close ) );
            Assert.Equal( AppIconKind.Close, Assert.IsType<AppIcon>( close.Content ).Kind );
            if ( width >= 1000 )
            {
                Assert.True( dialog.Bounds.Width > 680 && dialog.Bounds.Height > 480 );
                Assert.Equal( 216, category.Bounds.Width, 1 );
                Assert.True( picker.GetVisualDescendants().OfType<Grid>()
                    .Single( grid => grid.Classes.Contains( "tableHeader" ) ).IsEffectivelyVisible );
            }
            else
            {
                Assert.True( dialog.Bounds.Width <= width );
                Assert.Equal( input.Bounds.Width, category.Bounds.Width, 1 );
            }
            SaveSnapshot( window, $"product-picker-catalog-{width}" );
            category.SelectedItem = model.Categories.Single( item => item.Id == Sample.CategoryId );
            var outOfStockFilter = picker.GetVisualDescendants().OfType<Button>().Single( button => Equals( button.Content, "Out of stock" ) );
            Click( window, outOfStockFilter );
            Assert.Equal( outOfStock, Assert.Single( model.Matches ) );

            var all = picker.GetVisualDescendants().OfType<Button>().Single( button => Equals( button.Content, "All" ) );
            Click( window, all );
            Click( window, input );
            window.KeyTextInput( "OFC-1042" );
            Pump();
            SaveSnapshot( window, $"product-picker-{width}" );
            var choice = picker.GetVisualDescendants().OfType<Button>()
                .Single( button => button.IsEffectivelyVisible && button.DataContext is Product );
            Click( window, choice );
            Assert.False( picker.IsEffectivelyVisible );
            Assert.Equal( Sample, model.SelectedProduct );
            Assert.True( impact.IsEffectivelyVisible );

            Click( window, view.FindControl<Button>( "OutgoingButton" )! );
            Assert.Equal( 47, model.StockAfter );
            model.ApplyStock( new StockChanged( Sample.Id, 20 ) );
            Pump();
            Assert.Equal( 19, model.StockAfter );

            Click( window, trigger );
            Click( window, close );
            Assert.False( picker.IsEffectivelyVisible );
            Assert.Equal( Sample.Id, model.SelectedProduct?.Id );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public Task Operation_feedback_overlays_the_page_and_can_be_closed( bool order ) => fixture.Session.Dispatch( () =>
    {
        var api = new ApiClient();
        ProductFormViewModel model = order ? new OrderViewModel( api ) : new StockViewModel( api );
        UserControl view = order ? new OrderView() : new StockView();
        view.DataContext = model;
        var window = new Window { Width = 480, Height = 670, Content = view, RequestedThemeVariant = ThemeVariant.Dark };
        try
        {
            window.Show();
            Pump();
            var notice = view.GetVisualDescendants().OfType<OperationNotice>().Single();
            var title = view.GetVisualDescendants().OfType<TextBlock>().Single( text => text.Classes.Contains( "title" ) );
            var origin = title.TranslatePoint( default, window );
            Assert.False( notice.IsEffectivelyVisible );

            model.Error = "Test error message.";
            Pump();
            Assert.True( notice.IsEffectivelyVisible );
            Assert.Equal( origin, title.TranslatePoint( default, window ) );
            SaveSnapshot( window, $"operation-notice-{(order ? "order" : "stock")}" );
            Assert.Contains( notice.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == model.Error && text.IsEffectivelyVisible );
            Click( window, notice.GetVisualDescendants().OfType<Button>().Single() );
            Assert.False( notice.IsEffectivelyVisible );
            Assert.Null( model.Error );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public Task Long_order_keeps_one_compact_row_per_product() => fixture.Session.Dispatch( () =>
    {
        var model = new OrderViewModel( new ApiClient() );
        var products = Enumerable.Range( 1, 12 )
            .Select( i => Sample with { Id = Guid.NewGuid(), Sku = $"S-{i:00}", Name = $"Product {i:00}", Stock = i == 2 ? 6 : 48 } ).ToList();
        model.Products = products;
        foreach ( var product in products )
            model.AddProductCommand.Execute( product );
        model.IncreaseCommand.Execute( model.Lines[1] );
        var view = new OrderView { DataContext = model };
        var window = new Window { Width = 1280, Height = 820, Content = view, RequestedThemeVariant = ThemeVariant.Dark };
        try
        {
            window.Show();
            Pump();
            var cart = view.FindControl<Border>( "OrderCart" )!;
            var rows = cart.GetVisualDescendants().OfType<Border>().Where( border => border.Classes.Contains( "cartLine" ) && border.IsEffectivelyVisible ).ToArray();
            Assert.True( rows.Length >= 8, $"Only {rows.Length} rows fit." );
            Assert.All( rows.Take( 1 ).Concat( rows.Skip( 2 ) ), row => Assert.True( row.Bounds.Height <= 56, $"Row height {row.Bounds.Height}" ) );
            Assert.Contains( cart.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "12 products · 13 units" );

            // The scroll bar sits beside the totals, not over them.
            var scroll = cart.GetVisualDescendants().OfType<ScrollViewer>().Single();
            var total = rows[0].GetVisualDescendants().OfType<TextBlock>().Single( text => text.Text == "89.90 €" );
            Assert.True( total.TranslatePoint( new Point( total.Bounds.Width, 0 ), scroll )!.Value.X <= scroll.Bounds.Width - 10 );
            SaveSnapshot( window, "order-long-1280" );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

    [Fact]
    public Task Mobile_order_keeps_the_catalog_and_cart_in_sync() => fixture.Session.Dispatch( () =>
    {
        var otherProduct = Sample with { Id = Guid.NewGuid(), Sku = "OTHER-01", Name = "Packing tape", CategoryId = Guid.NewGuid(), CategoryName = "Packing" };
        var soldOut = Sample with { Id = Guid.NewGuid(), Sku = "OFC-1043", Name = "Mouse", Stock = 0 };
        var model = new OrderViewModel( new ApiClient() ) { Products = [Sample, otherProduct, soldOut] };
        var view = new OrderView { DataContext = model };
        var window = new Window { Width = 390, Height = 760, Content = view };
        try
        {
            window.Show();
            Pump();
            var open = view.FindControl<Button>( "OpenCartButton" )!;
            var cart = view.FindControl<Border>( "OrderCart" )!;
            var search = view.GetVisualDescendants().OfType<TextBox>().Single( box => box.Name == "SearchBox" );
            var category = view.GetVisualDescendants().OfType<ComboBox>().Single();
            category.SelectedItem = model.Categories.Single( item => item.Id == Sample.CategoryId );
            var stockSwitch = view.GetVisualDescendants().OfType<Border>().Single( border => border.Classes.Contains( "stockFilters" ) );
            var available = stockSwitch.GetVisualDescendants().OfType<Button>().Single( button => Equals( button.Content, "In stock" ) );
            Click( window, available );
            Assert.Same( available, stockSwitch.GetVisualDescendants().OfType<Button>().Single( segment => segment.Classes.Contains( "active" ) ) );
            Assert.Equal( Sample, Assert.Single( model.Matches ) );
            Click( window, search );
            window.KeyTextInput( Sample.Sku );
            Pump();
            var add = view.GetVisualDescendants().OfType<Button>()
                .Single( button => button.IsEffectivelyVisible && button.Command == model.AddProductCommand );
            Assert.False( cart.IsEffectivelyVisible );
            Assert.True( open.IsEffectivelyVisible );
            Assert.True( open.TranslatePoint( new Point( 0, open.Bounds.Height ), window )!.Value.Y <= window.Bounds.Height );

            Click( window, add );
            Assert.Single( model.Lines );
            Click( window, open );
            Assert.True( cart.IsEffectivelyVisible );
            Assert.False( search.IsEffectivelyVisible );
            Assert.Contains( cart.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Sample.Name );
            var increase = cart.GetVisualDescendants().OfType<Button>().Single( button => button.Command == model.IncreaseCommand );
            Click( window, increase );
            Assert.Equal( 2 * Sample.Price, model.Total );
            SaveSnapshot( window, "order-mobile-cart" );

            Click( window, view.FindControl<Button>( "CloseCartButton" )! );
            Assert.True( search.IsEffectivelyVisible );
            Assert.Equal( Sample.Sku, search.Text );
            Assert.Equal( Sample.CategoryId, model.SelectedCategory?.Id );
            Assert.True( model.ShowsAvailableStock );
            Assert.Equal( 2, Assert.Single( model.Lines ).Quantity );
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
    public Task Catalog_rows_scroll_under_the_header_not_over_it() => fixture.Session.Dispatch( () =>
    {
        var catalog = new CatalogModel( _ => { }, _ => { } );
        catalog.Load( Enumerable.Range( 1, 20 ).Select( i => Sample with { Id = Guid.NewGuid(), Sku = $"S-{i:00}", Name = $"Product {i:00}" } ).ToList() );
        var view = new ProductsView { DataContext = catalog };
        var window = new Window { Width = 1280, Height = 720, RequestedThemeVariant = ThemeVariant.Dark, Content = view };
        try
        {
            window.Show();
            Pump();
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();
            Assert.Equal( 0, Assert.IsType<ListBoxItem>( list.ContainerFromIndex( 0 ) ).BorderThickness.Top );
            var scroll = list.GetTemplateDescendants().OfType<ScrollViewer>().Single();
            scroll.Offset = new Vector( 0, 90 );
            Pump();
            SaveSnapshot( window, "catalog-scrolled-dark" );

            var header = view.GetVisualDescendants().OfType<Grid>().First( grid => grid.Classes.Contains( "tableHeader" ) );
            var headerBottom = header.TranslatePoint( new Point( 0, header.Bounds.Height ), window )!.Value.Y;
            var listTop = list.TranslatePoint( default, window )!.Value.Y;
            Assert.True( listTop >= headerBottom - 0.5, $"list top {listTop}, header bottom {headerBottom}" );
            // The rule under the header belongs to the list, so scrolling cannot take it away.
            Assert.Equal( new Thickness( 0, 1, 0, 0 ), list.BorderThickness );
            Assert.Contains( view.GetVisualDescendants().OfType<Button>(), button => Equals( button.Content, "In stock" ) );
            Assert.True( scroll.GetTemplateDescendants().OfType<ScrollContentPresenter>().Single().ClipToBounds );
        }
        finally { window.Close(); }
    }, CancellationToken.None );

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
    public Task Directory_pdfs_include_all_search_results() => fixture.Session.Dispatch( () =>
    {
        var stock = new StockSummary( 5, 1200, 2, 1345.60m );
        var categories = new ExportCategories();
        categories.Seed( [
            ..Enumerable.Range( 1, 28 ).Select( index => new Category( Guid.NewGuid(), $"Tööriistad {index:00}" ) { Stock = stock } ),
            new Category( Guid.NewGuid(), "Office supplies" )
        ] );
        categories.Search = "Tööriistad";
        var suppliers = new ExportSuppliers();
        suppliers.Seed( [
            ..Enumerable.Range( 1, 28 ).Select( index => new Supplier( Guid.NewGuid(), $"Põhjala varustus {index:00}",
                "warehouse-operations@northsupply.example", "+372 5550 0100" ) { Stock = stock } ),
            new Supplier( Guid.NewGuid(), "Office supplies", null, null )
        ] );
        suppliers.Search = "@northsupply.example";

        Assert.Equal( 25, categories.Items.Count );
        Assert.Equal( 25, suppliers.Items.Count );
        var categoryReport = categories.CreateReport();
        var supplierReport = suppliers.CreateReport();
        Assert.Equal( 28, categoryReport.Rows.Count );
        Assert.Equal( 28, supplierReport.Rows.Count );
        Assert.Equal( "Tööriistad 28", categoryReport.Rows[^1][0] );
        Assert.Equal( "Põhjala varustus 28", supplierReport.Rows[^1][0] );

        if ( Environment.GetEnvironmentVariable( "IM_UI_PDF_SAMPLES" ) is { Length: > 0 } directory )
        {
            Directory.CreateDirectory( directory );
            using var categoryPdf = File.Create( Path.Combine( directory, "categories.pdf" ) );
            categoryReport.Write( categoryPdf );
            using var supplierPdf = File.Create( Path.Combine( directory, "suppliers.pdf" ) );
            supplierReport.Write( supplierPdf );
        }
    }, CancellationToken.None );

    private sealed class ExportCategories() : CategoriesViewModel( new ApiClient(), null )
    {
        public void Seed( List<Category> rows ) => Show( rows );
    }

    private sealed class ExportSuppliers() : SuppliersViewModel( new ApiClient(), null )
    {
        public void Seed( List<Supplier> rows ) => Show( rows );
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

    private static MainViewModel CreateShellModel( string username = "Alex Morgan" )
    {
        var model = new MainViewModel();
        // Presentation fixtures never authenticate or contact a server.
        var api = (ApiClient)typeof( MainViewModel ).GetField( "_api", BindingFlags.NonPublic | BindingFlags.Instance )!.GetValue( model )!;
        typeof( ApiClient ).GetProperty( nameof( ApiClient.Role ) )!.SetValue( api, "Admin" );
        typeof( ApiClient ).GetProperty( nameof( ApiClient.Username ) )!.SetValue( api, username );
        model.Today = new DaySummary( new DateTime( 2026, 12, 9 ), 18, 36, 39 );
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
        yield return ("account-details", new AccountDetailsViewModel( api, new User( Guid.NewGuid(), "alex.morgan", "WarehouseWorker" ) { CanBeManaged = true },
            () => { }, _ => { } ));
        yield return ("accounts", new SeededAccounts( [new User( Guid.NewGuid(), "alex.morgan", "WarehouseWorker" ) { CanBeManaged = true },
            new User( Guid.NewGuid(), "mari.tamm", "WarehouseWorker" ), new User( Guid.NewGuid(), "admin", "Admin" ) { IsCurrentUser = true },
            new User( Guid.NewGuid(), "worker", "Service" )] ));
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
        var editorCategory = new Category( Sample.CategoryId, Sample.CategoryName );
        var editorSupplier = new Supplier( Sample.SupplierId, Sample.SupplierName, null, null );
        yield return ("product-editor", new ProductEditorViewModel( api, Sample )
        {
            Categories = [editorCategory],
            Suppliers = [editorSupplier],
            SelectedCategory = editorCategory,
            SelectedSupplier = editorSupplier
        });
        yield return ("product-editor-new", new ProductEditorViewModel( api, null ));
        yield return ("product-editor-delete", new ProductEditorViewModel( api, Sample ) { IsConfirmingDelete = true });
        yield return ("category-editor", new CategoryEditorViewModel( api, null ));
        yield return ("category-editor-existing", new CategoryEditorViewModel( api, editorCategory ));
        yield return ("supplier-editor-new", new SupplierEditorViewModel( api, null ));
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
        var mouse = Sample with { Id = Guid.NewGuid(), Sku = "OFC-1043", Name = "Wireless mouse", Price = 25.50m, Stock = 4, IsBelowMinimum = true };
        var order = new OrderViewModel( api )
        {
            Products = [
                Sample,
                Sample with { Id = Guid.NewGuid(), Sku = "OFC-1031", Name = "Adjustable desk lamp", Price = 44.90m },
                Sample with { Id = Guid.NewGuid(), Sku = "OFC-1035", Name = "Label printer", Price = 129m, Stock = 0 },
                Sample with { Id = Guid.NewGuid(), Sku = "PK-501", Name = "Packing tape 50 mm", Price = 4.60m, Stock = 120 },
                mouse
            ]
        };
        order.Lines.Add( new OrderLine( Sample, 2 ) );
        order.Lines.Add( new OrderLine( mouse, 1 ) );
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

    // An accounts page with a loaded list, so its cards count real accounts.
    private sealed class SeededAccounts : AccountsViewModel
    {
        public SeededAccounts( List<User> users ) : base( new ApiClient(), _ => { } )
        {
            Show( users );
        }
    }
}
