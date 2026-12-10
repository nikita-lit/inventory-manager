using System;
using IM.Client.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace IM.Client.Api;

public record LoginRequest( string Username, string Password );

public record LoginResponse( string Token, string Role );

public record Product( Guid Id, string Sku, string Name, decimal Price, int MinimumStock, Guid CategoryId,
    string CategoryName, Guid SupplierId, string SupplierName, long Stock, uint Version, bool IsBelowMinimum )
{
    public string Label => $"{Name} ({Sku}), stock: {Stock}";

    // Out of stock and low stock are shown differently, like in most inventory tools.
    public bool IsOutOfStock => Stock <= 0;
    public bool IsLowStock => IsBelowMinimum && !IsOutOfStock;
    public string Summary => $"{Sku} | {CategoryName} | {SupplierName}";
    public string PickerDetails => $"{Sku} | {StockLabel}";
    public string PickerLabel => $"{Name} | {Sku}";
    public string StockLabel => IsOutOfStock ? UiLanguage.Text( "Out of stock" ) : UiLanguage.Format( "{0} in stock", Stock );

    public Product WithStock( long stock )
    {
        return this with { Stock = stock, IsBelowMinimum = stock < MinimumStock };
    }
}

// The "All categories" filter option has no ID.
public record Category( Guid? Id, string Name )
{
    public string DisplayName => Id is null ? UiLanguage.Text( Name ) : Name;

    // Filled in by the categories page from the product list; the API does not send it.
    [JsonIgnore]
    public StockSummary? Stock { get; init; }
}

public record Supplier( Guid Id, string Name, string? Email, string? Phone )
{
    // Filled in by the suppliers page from the product list; the API does not send it.
    [JsonIgnore]
    public StockSummary? Stock { get; init; }
}

// What a list row says about the products of a category or supplier.
public record StockSummary( int Products, long Units, int BelowMinimum, decimal Value )
{
    public bool HasBelowMinimum => BelowMinimum > 0;
    public string BelowMinimumLabel => UiLanguage.Format( "{0} below minimum", BelowMinimum );

    public string Text
    {
        get
        {
            var products = UiLanguage.Format( "{0} products", Products );
            if ( Products == 1 )
                products = UiLanguage.Text( "1 product" );

            return $"{products} | {UiLanguage.Format( "{0} in stock", Units )}";
        }
    }

    public static StockSummary Of( IEnumerable<Product> products )
    {
        var list = products.ToList();
        return new StockSummary( list.Count, list.Sum( x => Math.Max( x.Stock, 0 ) ), list.Count( x => x.IsBelowMinimum ),
            list.Sum( x => x.Price * Math.Max( x.Stock, 0 ) ) );
    }
}

// Version is ignored by the API when creating a product.
public record ProductRequest( string Sku, string Name, decimal Price, int MinimumStock, Guid CategoryId,
    Guid SupplierId, uint Version );

public record CategoryRequest( string Name );

public record SupplierRequest( string Name, string? Email, string? Phone );

public record StockMovementRequest( Guid ProductId, string Direction, int Quantity, string? Reason );

public record StockMovementResponse( long Stock );

public record OrderRequest( List<OrderLineRequest> Lines );

public record OrderLineRequest( Guid ProductId, int Quantity );

public record OrderResponse( Guid Id, DateTimeOffset CreatedAt, decimal Total, List<OrderLineInfo> Lines )
{
    public int Quantity => Lines.Sum( x => x.Quantity );
    public string Number => Id.ToString( "N" )[..8].ToUpperInvariant();
    public string LinesSummary => string.Join( ", ", Lines.Select( line => $"{line.Quantity} × {line.ProductName}" ) );

    // "5 units | Hammer, Gloves +1", so a list row says what was sold.
    public string ItemsSummary
    {
        get
        {
            var names = string.Join( ", ", Lines.Take( 2 ).Select( x => x.ProductName ) );
            if ( Lines.Count > 2 )
                names += $" +{Lines.Count - 2}";

            return $"{UiLanguage.Format( "{0} units", Quantity )} | {names}";
        }
    }
}

public record OrderLineInfo( Guid ProductId, string ProductName, int Quantity, decimal UnitPrice )
{
    public decimal Total => Quantity * UnitPrice;
}

// OrderId is set when the movement comes from an order, ReversedMovementId when it undoes another movement.
public record StockMovementInfo( Guid Id, Guid ProductId, string Sku, string ProductName, string Direction, int Quantity,
    DateTimeOffset OccurredAt, string? Reason, Guid? OrderId, Guid? ReversedMovementId = null, bool IsReversed = false )
{
    // The API refuses the rest: orders, reversals and movements already reversed.
    public bool CanReverse => OrderId is null && ReversedMovementId is null && !IsReversed;

    public bool IsIncoming => Direction == "Incoming";
    public string Change => IsIncoming ? $"+{Quantity}" : $"−{Quantity}";
    public string When => OccurredAt.LocalDateTime.ToString( "dd.MM.yyyy HH:mm" );
    public string Details => $"{When} | {Sku} | {Source}";
    public string WhenAndSource => $"{When} | {Source}";
    public string? OrderNumber => OrderId?.ToString( "N" )[..8].ToUpperInvariant();
    public string Source
    {
        get
        {
            if ( OrderId is not null )
                return UiLanguage.Text( "Order" );
            if ( ReversedMovementId is not null )
                return UiLanguage.Text( "Undo" );
            if ( string.IsNullOrWhiteSpace( Reason ) )
                return UiLanguage.Text( "Manual movement" );

            return Reason;
        }
    }
}

public record DailySales( DateOnly Date, long Quantity, decimal Total );

public record SalesReport( DateOnly From, DateOnly To, long Quantity, decimal Total,
    List<SalesCategory> Categories );

public record SalesCategory( Guid CategoryId, string CategoryName, long Quantity, decimal Total,
    List<SalesProduct> Products );

public record SalesProduct( Guid ProductId, string Sku, string ProductName, long Quantity, decimal Total );

public record LowStockReportSummary( Guid Id, DateTimeOffset CreatedAt, int ItemCount );

public record LowStockReport( Guid Id, DateTimeOffset CreatedAt, List<LowStockReportItem> Items );

public record LowStockReportItem( string Sku, string ProductName, long Stock, int MinimumStock );

public record User( Guid Id, string Username, string Role )
{
    // False for the signed-in admin and the service account, which the API does not let anyone change here.
    [JsonIgnore]
    public bool CanBeManaged { get; init; }

    [JsonIgnore]
    public bool IsCurrentUser { get; init; }

    // What the role may do, so the accounts table explains the roles.
    [JsonIgnore]
    public string AccessLabel => Role switch
    {
        "Admin" => UiLanguage.Text( "Everything, including accounts and reports" ),
        "WarehouseWorker" => UiLanguage.Text( "Products, stock movements and orders" ),
        _ => UiLanguage.Text( "Nightly low stock reports" )
    };

    [JsonIgnore]
    public string RoleLabel => Role switch
    {
        "Admin" => UiLanguage.Text( "Administrator" ),
        "WarehouseWorker" => UiLanguage.Text( "Warehouse worker" ),
        _ => Role
    };
}

public record CreateUserRequest( string Username, string Password );

public record ChangeRoleRequest( string Role );

public record ResetPasswordRequest( string Password );

public record ChangePasswordRequest( string CurrentPassword, string NewPassword );

public record StockChanged( Guid ProductId, long Quantity );

// Error body of the API: Detail for business errors, Errors for invalid fields.
public record ProblemResponse( string? Detail, Dictionary<string, string[]>? Errors );

// Source-generated, because trimmed Browser and Android builds cannot serialize by reflection.
[JsonSourceGenerationOptions( System.Text.Json.JsonSerializerDefaults.Web )]
[JsonSerializable( typeof( LoginRequest ) )]
[JsonSerializable( typeof( LoginResponse ) )]
[JsonSerializable( typeof( List<Product> ) )]
[JsonSerializable( typeof( List<Supplier> ) )]
[JsonSerializable( typeof( List<Category> ) )]
[JsonSerializable( typeof( ProductRequest ) )]
[JsonSerializable( typeof( CategoryRequest ) )]
[JsonSerializable( typeof( SupplierRequest ) )]
[JsonSerializable( typeof( StockMovementRequest ) )]
[JsonSerializable( typeof( StockMovementResponse ) )]
[JsonSerializable( typeof( OrderRequest ) )]
[JsonSerializable( typeof( OrderResponse ) )]
[JsonSerializable( typeof( List<OrderResponse> ) )]
[JsonSerializable( typeof( List<StockMovementInfo> ) )]
[JsonSerializable( typeof( List<DailySales> ) )]
[JsonSerializable( typeof( ProblemResponse ) )]
[JsonSerializable( typeof( StockChanged ) )]
[JsonSerializable( typeof( List<User> ) )]
[JsonSerializable( typeof( CreateUserRequest ) )]
[JsonSerializable( typeof( ChangeRoleRequest ) )]
[JsonSerializable( typeof( ResetPasswordRequest ) )]
[JsonSerializable( typeof( ChangePasswordRequest ) )]
[JsonSerializable( typeof( SalesReport ) )]
[JsonSerializable( typeof( List<LowStockReportSummary> ) )]
[JsonSerializable( typeof( LowStockReport ) )]
public partial class ApiJsonContext : JsonSerializerContext { }
