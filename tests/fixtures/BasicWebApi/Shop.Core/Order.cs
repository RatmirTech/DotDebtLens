namespace Shop.Core;

public sealed class Order
{
    public Guid Id { get; set; }

    public string CustomerName { get; set; } = string.Empty;
}
