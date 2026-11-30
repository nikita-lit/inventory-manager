using IM.Client.Api;

namespace IM.Client.Features.Orders;

public record OrderLine( Product Product, int Quantity )
{
    public decimal Total => Product.Price * Quantity;
}
