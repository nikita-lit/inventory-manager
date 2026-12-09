using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Features.Accounts;
using IM.Client.Features.Categories;
using IM.Client.Features.History;
using IM.Client.Features.Login;
using IM.Client.Features.Main;
using IM.Client.Features.Orders;
using IM.Client.Features.Products;
using IM.Client.Features.Stock;
using IM.Client.Features.Suppliers;
using IM.Client.ViewModels;
using Xunit;

namespace IM.Client.Tests;

public class InventoryViewTests
{
    [Fact]
    public async Task Editor_keeps_delete_confirmation_open_after_a_failed_request()
    {
        var editor = new DeleteTestEditor();
        await editor.DeleteCommand.ExecuteAsync( null );
        Assert.Equal( 0, editor.DeleteCalls );

        editor.AskDeleteCommand.Execute( null );
        await editor.DeleteCommand.ExecuteAsync( null );
        Assert.True( editor.IsConfirmingDelete );
        Assert.Equal( "Delete failed.", editor.Error );

        editor.KeepItemCommand.Execute( null );
        Assert.False( editor.IsConfirmingDelete );
        Assert.Null( editor.Error );
    }

    private sealed class DeleteTestEditor() : EditorViewModel( "product", false )
    {
        public int DeleteCalls { get; private set; }
        protected override string? Validate() => null;
        protected override Task SaveItemAsync() => Task.CompletedTask;

        protected override Task DeleteItemAsync()
        {
            DeleteCalls++;
            return Task.FromException( new ApiException( "Delete failed." ) );
        }
    }

    [Fact]
    public void Login_preview_shows_a_complete_month_and_only_low_stock_items()
    {
        var preview = new LoginViewModel( new ApiClient(), () => { } ).Preview;

        Assert.Equal( 15, preview.BarHeights.Length );
        Assert.InRange( preview.SalesTotal, 450m, 16500m );
        Assert.InRange( preview.SalesGrowth, .04m, .20m );
        Assert.All( preview.BarHeights, height => Assert.InRange( height, 1, 96 ) );
        Assert.Equal( 3, preview.LowStock.Select( item => item.Name ).Distinct().Count() );
        Assert.Single( preview.LowStock, item => item.IsOutOfStock );
        Assert.All( preview.LowStock, item => Assert.InRange( item.Quantity, 0, item.Minimum - 1 ) );
    }

    private static readonly Product Hammer = new( Guid.NewGuid(), "HMR-1", "Hammer", 12.50m, 5, Guid.NewGuid(),
        "Tools", Guid.NewGuid(), "Supplier", 10, 1, false );

    [Theory]
    [InlineData( 10, false, false, "10 in stock" )]
    [InlineData( 3, true, false, "3 in stock" )]
    [InlineData( 0, false, true, "Out of stock" )]
    public void Stock_status_separates_low_and_out_of_stock( long stock, bool isLow, bool isOut, string label )
    {
        var product = Hammer.WithStock( stock );

        Assert.Equal( ( isLow, isOut, label ), ( product.IsLowStock, product.IsOutOfStock, product.StockLabel ) );
    }

    [Fact]
    public void Quick_filter_shows_part_of_the_loaded_products()
    {
        var model = new TestProductsViewModel();
        model.Load( [Hammer, ( Hammer with { Id = Guid.NewGuid() } ).WithStock( 3 ), ( Hammer with { Id = Guid.NewGuid() } ).WithStock( 0 )] );
        Assert.Equal( ( 3, 13, 162.50m ), ( model.VisibleProducts, model.UnitsInStock, model.InventoryValue ) );

        model.ShowStockCommand.Execute( "Low" );
        Assert.Equal( ( 2, true ), ( model.Items.Count, model.IsLowShown ) );

        model.ShowStockCommand.Execute( "In" );
        Assert.Equal( ( 2, true ), ( model.Items.Count, model.IsInShown ) );

        model.ShowStockCommand.Execute( "Out" );
        Assert.Single( model.Items );

        // The summary covers all loaded products, whatever the quick filter shows.
        Assert.Equal( 3, model.VisibleProducts );

        model.ShowStockCommand.Execute( "Low" );
        model.ApplyStock( new StockChanged( Hammer.Id, 1 ) );
        model.ShowStockCommand.Execute( "All" );
        Assert.Equal( ( 3, 4L ), ( model.Items.Count, model.UnitsInStock ) );
        Assert.False( model.IsEmpty );
    }

    [Theory]
    [InlineData( "Incoming", 4, 14L, false, false )]
    [InlineData( "Outgoing", 4, 6L, false, false )]
    [InlineData( "Outgoing", 6, 4L, false, true )]
    [InlineData( "Outgoing", 11, -1L, true, false )]
    public void Stock_preview_shows_the_stock_after_the_movement( string direction, int quantity, long after,
        bool notEnough, bool belowMinimum )
    {
        var model = new StockViewModel( new ApiClient() )
        {
            Products = [Hammer], SelectedProduct = Hammer, Direction = direction, Quantity = quantity
        };

        Assert.Equal( ( after, notEnough, belowMinimum ),
            ( model.StockAfter, model.IsNotEnoughStock, model.IsBelowMinimumAfter ) );
    }

    [Fact]
    public void Stock_preview_is_empty_without_a_product_or_quantity()
    {
        var model = new StockViewModel( new ApiClient() ) { Quantity = 3 };
        Assert.False( model.HasPreview );

        model.SelectedProduct = Hammer;
        model.Quantity = null;
        Assert.False( model.HasPreview );
    }

    [Fact]
    public void Products_sort_by_column_and_page_by_25()
    {
        var model = new TestProductsViewModel();
        var products = Enumerable.Range( 1, 30 )
            .Select( i => Hammer with { Id = Guid.NewGuid(), Name = $"Item {i:00}", Price = i } )
            .ToList();
        model.Load( products );
        Assert.Equal( ( "Item 01", 25, "1–25 of 30", true ), ( model.Items[0].Name, model.Items.Count, model.PageText, model.HasPages ) );

        model.NextPageCommand.Execute( null );
        Assert.Equal( ( "Item 26", 5, "26–30 of 30" ), ( model.Items[0].Name, model.Items.Count, model.PageText ) );

        model.SortCommand.Execute( "Price" );
        model.SortCommand.Execute( "Price" );
        Assert.Equal( ( 30m, " ↓", "" ), ( model.Items[0].Price, model.PriceSortMark, model.NameSortMark ) );
    }

    [Fact]
    public void Directory_search_matches_names_contact_details_and_roles()
    {
        var categories = new SearchCategories();
        categories.Seed( [new( Guid.NewGuid(), "Office supplies" ), new( Guid.NewGuid(), "Tools" )] );
        categories.Search = " OFFICE ";
        Assert.Equal( "Office supplies", Assert.Single( categories.Items ).Name );
        categories.Search = "missing";
        Assert.True( categories.IsEmpty );
        categories.Search = "";
        Assert.Equal( 2, categories.Items.Count );

        var suppliers = new SearchSuppliers();
        suppliers.Seed( [new( Guid.NewGuid(), "Nordic Supply", "orders@nordic.example", "+372 5550 1234" ),
            new( Guid.NewGuid(), "Other Supplier", null, null )] );
        suppliers.Search = "@NORDIC";
        Assert.Equal( "Nordic Supply", Assert.Single( suppliers.Items ).Name );
        suppliers.Search = "5550";
        Assert.Equal( "Nordic Supply", Assert.Single( suppliers.Items ).Name );

        var accounts = new SearchAccounts();
        accounts.Seed( [new( Guid.NewGuid(), "WarehouseAlex", "WarehouseWorker" ), new( Guid.NewGuid(), "Admin", "Admin" )] );
        accounts.Search = "warehouse worker";
        Assert.Equal( "WarehouseAlex", Assert.Single( accounts.Items ).Username );
        accounts.Search = "alex";
        Assert.Equal( "WarehouseAlex", Assert.Single( accounts.Items ).Username );
        // The cards count every account, not only the search results.
        Assert.Equal( (2, 1, 1, 0), (accounts.AccountCount, accounts.AdminCount, accounts.WorkerCount, accounts.ServiceCount) );
    }

    [Theory]
    [InlineData( null, false, "Manual movement" )]
    [InlineData( "", false, "Manual movement" )]
    [InlineData( "Delivery", false, "Delivery" )]
    [InlineData( "Delivery", true, "Order" )]
    public void Movement_source_names_orders_and_reasons( string? reason, bool fromOrder, string source )
    {
        Guid? orderId = null;
        if ( fromOrder )
            orderId = Guid.NewGuid();
        var movement = new StockMovementInfo( Guid.NewGuid(), Hammer.Id, "HMR-1", "Hammer", "Incoming", 1,
            DateTimeOffset.Now, reason, orderId );

        Assert.Equal( source, movement.Source );
    }

    [Theory]
    [InlineData( "Admin", 7, true )]
    [InlineData( "WarehouseWorker", 4, true )]
    [InlineData( "Service", 2, false )]
    public void Account_profile_lists_what_the_role_may_do( string role, int allowed, bool canEdit )
    {
        var user = new User( Guid.NewGuid(), "someone", role ) { CanBeManaged = role != "Service" };
        var profile = new AccountDetailsViewModel( new ApiClient(), user, () => { }, _ => { } );

        Assert.Equal( (allowed, 8, canEdit), (profile.AllowedCount, profile.AreaCount, profile.CanEdit) );
        Assert.Equal( role == "Service", profile.LockedReason is not null );
    }

    [Fact]
    public void Status_bar_sums_up_today_in_words()
    {
        StockMovementInfo Move( string direction, int quantity ) =>
            new( Guid.NewGuid(), Hammer.Id, "HMR-1", "Hammer", direction, quantity, DateTimeOffset.Now, null, null );

        var day = new DateTime( 2026, 12, 9 );
        var today = DaySummary.From( day, [Move( "Incoming", 5 ), Move( "Incoming", 1200 ), Move( "Outgoing", 3 )] );
        Assert.Equal( new DaySummary( day, 3, 1205, 3 ), today );
        Assert.Equal( ("09.12.2026", "3 movements", "1,205 received", "3 removed"), (today.DateText, today.MovementsText, today.ReceivedText, today.RemovedText) );
        Assert.Equal( "1 movement", DaySummary.From( day, [Move( "Outgoing", 1 )] ).MovementsText );
    }

    [Fact]
    public void Product_history_shows_the_latest_movements_with_the_stock_they_left()
    {
        StockMovementInfo Move( string direction, int quantity ) =>
            new( Guid.NewGuid(), Hammer.Id, "HMR-1", "Hammer", direction, quantity, DateTimeOffset.Now, null, null );
        var product = Hammer.WithStock( 10 );
        var movements = new List<StockMovementInfo> { Move( "Outgoing", 3 ), Move( "Incoming", 5 ) };
        movements.AddRange( Enumerable.Range( 0, 10 ).Select( _ => Move( "Incoming", 1 ) ) );
        var model = new ProductDetailsViewModel( new ApiClient(), product, () => { }, null ) { Movements = movements };

        // Newest first: 10 now, 13 before the removal of 3, 8 before the delivery of 5.
        Assert.Equal( [10L, 13L, 8L], model.RecentMovements.Take( 3 ).Select( row => row.StockAfter ) );
        Assert.Equal( 8, model.RecentMovements.Count );
    }

    [Fact]
    public void History_search_and_direction_filter_the_loaded_movements()
    {
        var orderId = Guid.Parse( "abcdef12-0000-0000-0000-000000000000" );
        var movements = new SearchMovements();
        movements.Seed( [
            new StockMovementInfo( Guid.NewGuid(), Hammer.Id, "HMR-1", "Hammer", "Incoming", 5, DateTimeOffset.Now, "Delivery", null ),
            new StockMovementInfo( Guid.NewGuid(), Hammer.Id, "HMR-1", "Hammer", "Outgoing", 2, DateTimeOffset.Now, null, orderId ),
            new StockMovementInfo( Guid.NewGuid(), Guid.NewGuid(), "SAW-1", "Saw", "Outgoing", 1, DateTimeOffset.Now, null, null )
        ] );

        Assert.False( movements.IsFiltered );
        movements.ShowDirectionCommand.Execute( "Outgoing" );
        Assert.Equal( ["Hammer", "Saw"], movements.Items.Select( x => x.ProductName ) );
        movements.Search = "abcdef12";
        Assert.Equal( 2, Assert.Single( movements.Items ).Quantity );
        movements.ShowDirectionCommand.Execute( "Incoming" );
        Assert.True( movements.IsEmpty && movements.IsFiltered );
    }

    [Fact]
    public void Only_manual_movements_that_were_not_reversed_can_be_reversed()
    {
        var manual = new StockMovementInfo( Guid.NewGuid(), Hammer.Id, "HMR-1", "Hammer", "Incoming", 5, DateTimeOffset.Now, null, null );

        Assert.True( manual.CanReverse );
        Assert.False( ( manual with { OrderId = Guid.NewGuid() } ).CanReverse );
        Assert.False( ( manual with { IsReversed = true } ).CanReverse );
        Assert.False( ( manual with { ReversedMovementId = Guid.NewGuid() } ).CanReverse );
        Assert.Equal( "Undo", ( manual with { ReversedMovementId = Guid.NewGuid() } ).Source );
    }

    [Fact]
    public void Order_asks_before_sending_and_forgets_the_question_when_lines_change()
    {
        var order = new OrderViewModel( new ApiClient() );
        order.Lines.Add( new OrderLine( Hammer, 6 ) );

        order.SubmitCommand.Execute( null );
        Assert.True( order.IsConfirming );
        Assert.True( order.HasLowStockLines );

        order.Lines.Add( new OrderLine( Hammer with { Id = Guid.NewGuid() }, 1 ) );
        Assert.False( order.IsConfirming );
    }

    [Fact]
    public void Removal_below_the_minimum_asks_first()
    {
        var model = new StockViewModel( new ApiClient() )
        {
            Products = [Hammer], SelectedProduct = Hammer, Direction = "Outgoing", Quantity = 6
        };

        model.SaveCommand.Execute( null );
        Assert.True( model.IsConfirmingLowStock );

        model.Quantity = 2;
        Assert.False( model.IsConfirmingLowStock );
    }

    [Fact]
    public async Task Account_editor_keeps_the_password_when_empty_and_checks_a_new_one()
    {
        var admin = new User( Guid.NewGuid(), "mari", "Admin" );
        var editor = new AccountEditorViewModel( new ApiClient(), admin ) { Password = "short" };

        Assert.Equal( 1, editor.RoleIndex );
        await editor.SaveCommand.ExecuteAsync( null );
        Assert.Equal( "The password must be at least 8 characters long.", editor.Error );

        var newAccount = new AccountEditorViewModel( new ApiClient() ) { Password = "long-password" };
        await newAccount.SaveCommand.ExecuteAsync( null );
        Assert.Equal( "Enter a username.", newAccount.Error );

        // Capitals are fine (they become lowercase); a space is not, and the hint says why.
        newAccount.Username = "Alex Morgan";
        await newAccount.SaveCommand.ExecuteAsync( null );
        Assert.Equal( "Use lowercase letters, digits, dots, dashes or underscores.", newAccount.Error );
    }

    [Fact]
    public async Task Own_password_change_needs_matching_new_passwords()
    {
        var account = new MyAccountViewModel( new ApiClient(), "mari", "Warehouse worker", new RelayCommand( () => { } ), _ => { } )
        {
            CurrentPassword = "old-password", NewPassword = "new-password", RepeatPassword = "new-passw0rd"
        };

        await account.ChangePasswordCommand.ExecuteAsync( null );

        Assert.Equal( "The new passwords do not match.", account.Error );
    }

    [Fact]
    public void Order_list_adds_products_and_the_steppers_change_the_quantity()
    {
        var saw = Hammer with { Id = Guid.NewGuid(), Sku = "SAW-1", Name = "Saw" };
        var order = new OrderViewModel( new ApiClient() ) { Products = [Hammer, saw] };

        order.Search = "saw";
        Assert.Equal( saw, Assert.Single( order.Matches ) );
        order.AddProductCommand.Execute( saw );
        order.AddProductCommand.Execute( saw );
        Assert.Equal( 2, Assert.Single( order.Lines ).Quantity );

        order.DecreaseCommand.Execute( order.Lines[0] );
        Assert.Equal( 1, order.Lines[0].Quantity );
        order.DecreaseCommand.Execute( order.Lines[0] );
        Assert.Empty( order.Lines );
    }

    [Fact]
    public void Order_line_warns_when_quantity_exceeds_stock()
    {
        Assert.False( new OrderLine( Hammer, 10 ).IsOverStock );
        Assert.True( new OrderLine( Hammer, 11 ).IsOverStock );
    }

    [Fact]
    public void Order_updates_availability_and_rechecks_confirmation_when_stock_changes()
    {
        var order = new OrderViewModel( new ApiClient() ) { Products = [Hammer] };
        order.Lines.Add( new OrderLine( Hammer, 2 ) );
        order.SubmitCommand.Execute( null );
        Assert.True( order.IsConfirming );

        order.ApplyStock( new StockChanged( Hammer.Id, 1 ) );

        Assert.False( order.IsConfirming );
        Assert.False( order.CanSubmit );
        Assert.True( Assert.Single( order.Lines ).IsOverStock );
        order.DecreaseCommand.Execute( order.Lines[0] );
        Assert.True( order.CanSubmit );
    }

    // Exposes the step that normally runs after the products are loaded from the API.
    private class TestProductsViewModel() : ProductsViewModel( new ApiClient(), null )
    {
        public void Load( List<Product> products )
        {
            Show( products );
        }
    }

    private sealed class SearchCategories() : CategoriesViewModel( new ApiClient(), null )
    {
        public void Seed( List<Category> items ) => Show( items );
    }

    private sealed class SearchSuppliers() : SuppliersViewModel( new ApiClient(), null )
    {
        public void Seed( List<Supplier> items ) => Show( items );
    }

    private sealed class SearchMovements() : MovementsViewModel( new ApiClient() )
    {
        public void Seed( List<StockMovementInfo> items ) => Show( items );
    }

    private sealed class SearchAccounts() : AccountsViewModel( new ApiClient(), null )
    {
        public void Seed( List<User> items ) => Show( items );
    }
}
