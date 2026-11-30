using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace IM.Client.Api;

public record LoginRequest( string Username, string Password );

public record LoginResponse( string Token );

public record Product( Guid Id, string Sku, string Name, decimal Price, int MinimumStock, string CategoryName,
    string SupplierName, long Stock, bool IsBelowMinimum )
{
    public string Label => $"{Name} ({Sku}), stock: {Stock}";
}

// The "All categories" filter option has no ID.
public record Category( Guid? Id, string Name );

public record Supplier( Guid Id, string Name, string? Email, string? Phone );

public record StockMovementRequest( Guid ProductId, string Direction, int Quantity, string? Reason );

public record StockMovementResponse( long Stock );

public record OrderRequest( List<OrderLineRequest> Lines );

public record OrderLineRequest( Guid ProductId, int Quantity );

public record OrderResponse( decimal Total );

// Error body of the API: Detail for business errors, Errors for invalid fields.
public record ProblemResponse( string? Detail, Dictionary<string, string[]>? Errors );

// Source-generated, because trimmed Browser and Android builds cannot serialize by reflection.
[JsonSourceGenerationOptions( System.Text.Json.JsonSerializerDefaults.Web )]
[JsonSerializable( typeof( LoginRequest ) )]
[JsonSerializable( typeof( LoginResponse ) )]
[JsonSerializable( typeof( List<Product> ) )]
[JsonSerializable( typeof( List<Supplier> ) )]
[JsonSerializable( typeof( List<Category> ) )]
[JsonSerializable( typeof( StockMovementRequest ) )]
[JsonSerializable( typeof( StockMovementResponse ) )]
[JsonSerializable( typeof( OrderRequest ) )]
[JsonSerializable( typeof( OrderResponse ) )]
[JsonSerializable( typeof( ProblemResponse ) )]
public partial class ApiJsonContext : JsonSerializerContext { }
