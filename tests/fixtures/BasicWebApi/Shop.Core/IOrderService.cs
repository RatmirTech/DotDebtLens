namespace Shop.Core;

public interface IOrderService
{
    Order? Get(Guid id);
}
