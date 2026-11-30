namespace IM.Worker;

public record LoginRequest( string Username, string Password );

public record LoginResponse( string Token );

public record LowStockProduct( Guid Id );

public record LowStockReportRequest( List<Guid> ProductIds );
