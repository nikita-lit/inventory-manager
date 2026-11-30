using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace IM.Client.Api;

public record LoginRequest( string Username, string Password );

public record LoginResponse( string Token );

public record Product( Guid Id, string Sku, string Name, decimal Price, int MinimumStock, string CategoryName,
    string SupplierName, long Stock, bool IsBelowMinimum );

// The "All categories" filter option has no ID.
public record Category( Guid? Id, string Name );

public record Supplier( Guid Id, string Name, string? Email, string? Phone );

// Source-generated, because trimmed Browser and Android builds cannot serialize by reflection.
[JsonSourceGenerationOptions( System.Text.Json.JsonSerializerDefaults.Web )]
[JsonSerializable( typeof( LoginRequest ) )]
[JsonSerializable( typeof( LoginResponse ) )]
[JsonSerializable( typeof( List<Product> ) )]
[JsonSerializable( typeof( List<Supplier> ) )]
[JsonSerializable( typeof( List<Category> ) )]
public partial class ApiJsonContext : JsonSerializerContext { }
