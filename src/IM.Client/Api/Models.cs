using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace IM.Client.Api;

public record LoginRequest( string Username, string Password );

public record LoginResponse( string Token );

public record Product( Guid Id, string Sku, string Name, decimal Price, string CategoryName, string SupplierName,
    long Stock );

public record Supplier( Guid Id, string Name, string? Email, string? Phone );

// Source-generated, because trimmed Browser and Android builds cannot serialize by reflection.
[JsonSourceGenerationOptions( System.Text.Json.JsonSerializerDefaults.Web )]
[JsonSerializable( typeof( LoginRequest ) )]
[JsonSerializable( typeof( LoginResponse ) )]
[JsonSerializable( typeof( List<Product> ) )]
[JsonSerializable( typeof( List<Supplier> ) )]
public partial class ApiJsonContext : JsonSerializerContext { }
