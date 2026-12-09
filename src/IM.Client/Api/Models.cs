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
    public string Summary => $"{Sku} · {CategoryName} · {SupplierName}";
    public string PickerDetails => $"{Sku} · {StockLabel}";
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
}

public record Supplier( Guid Id, string Name, string? Email, string? Phone );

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
    public string Details => $"{When} · {Sku} · {Source}";
    public string WhenAndSource => $"{When} · {Source}";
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
    [JsonIgnore]
    public string RoleLabel => Role switch
    {
        "Admin" => UiLanguage.Text( "Administrator" ),
        "WarehouseWorker" => UiLanguage.Text( "Warehouse worker" ),
        _ => Role
    };
}

public record CreateUserRequest( string Username, string Password );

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
[JsonSerializable( typeof( SalesReport ) )]
[JsonSerializable( typeof( List<LowStockReportSummary> ) )]
[JsonSerializable( typeof( LowStockReport ) )]
public partial class ApiJsonContext : JsonSerializerContext { }
