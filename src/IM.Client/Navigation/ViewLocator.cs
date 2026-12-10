using Avalonia.Controls;
using Avalonia.Controls.Templates;
using IM.Client.Features.Accounts;
using IM.Client.Features.Categories;
using IM.Client.Features.History;
using IM.Client.Features.Login;
using IM.Client.Features.Main;
using IM.Client.Features.Orders;
using IM.Client.Features.Overview;
using IM.Client.Features.Products;
using IM.Client.Features.Reports;
using IM.Client.Features.Settings;
using IM.Client.Features.Stock;
using IM.Client.Features.Suppliers;
using IM.Client.ViewModels;

namespace IM.Client.Navigation;

public class ViewLocator : IDataTemplate
{
    public Control? Build( object? data )
    {
        return data switch
        {
            null => null,
            MainViewModel => new MainView(),
            LoginViewModel => new LoginView(),
            ProductsViewModel => new ProductsView(),
            SuppliersViewModel => new SuppliersView(),
            CategoriesViewModel => new CategoriesView(),
            ProductEditorViewModel => new ProductEditorView(),
            CategoryEditorViewModel => new CategoryEditorView(),
            SupplierEditorViewModel => new SupplierEditorView(),
            ReportsViewModel => new ReportsView(),
            OverviewViewModel => new OverviewView(),
            HistoryViewModel => new HistoryView(),
            MovementsViewModel => new MovementsView(),
            OrdersViewModel => new OrdersView(),
            ProductDetailsViewModel => new ProductDetailsView(),
            SalesReportViewModel => new SalesReportView(),
            LowStockReportsViewModel => new LowStockReportsView(),
            AccountsViewModel => new AccountsView(),
            MyAccountViewModel => new MyAccountView(),
            SettingsViewModel => new SettingsView(),
            AccountEditorViewModel => new AccountEditorView(),
            StockViewModel => new StockView(),
            OrderViewModel => new OrderView(),
            OrderDetailsViewModel => new OrderDetailsView(),
            SupplierDetailsViewModel => new SupplierDetailsView(),
            AccountDetailsViewModel => new AccountDetailsView(),
            _ => new TextBlock { Text = "View not found: " + data.GetType().Name }
        };
    }

    public bool Match( object? data ) { return data is ViewModelBase; }
}
