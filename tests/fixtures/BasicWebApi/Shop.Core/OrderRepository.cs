using System.Collections.Concurrent;

namespace Shop.Core;

public sealed class OrderRepository : IOrderRepository
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public Order? Get(Guid id) => _orders.TryGetValue(id, out var order) ? order : null;
}
