using IM.Client.Api;

namespace IM.Client.Features.Orders;

public record OrderLine( Product Product, int Quantity )
{
    public decimal Total => Product.Price * Quantity;

    // Shown before sending, the API still makes the final check.
    public bool IsOverStock => Quantity > Product.Stock;
    public bool IsBelowMinimumAfter => !IsOverStock && Product.Stock - Quantity < Product.MinimumStock;
}
