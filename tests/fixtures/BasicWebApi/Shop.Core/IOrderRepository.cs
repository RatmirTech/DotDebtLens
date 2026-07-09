namespace Shop.Core;

public interface IOrderRepository
{
    Order? Get(Guid id);
}
