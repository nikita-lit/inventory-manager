namespace IM.Api.Realtime;

// Quantity is the product stock after the change.
public record StockChanged( Guid ProductId, long Quantity )
{
    public string Type => nameof( StockChanged );
}
