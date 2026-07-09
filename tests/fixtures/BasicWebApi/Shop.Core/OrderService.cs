namespace Shop.Core;

public sealed class OrderService(IOrderRepository repository) : IOrderService
{
    public Order? Get(Guid id) => repository.Get(id);
}
