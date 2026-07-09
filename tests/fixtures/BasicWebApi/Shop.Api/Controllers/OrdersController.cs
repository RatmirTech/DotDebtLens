using Microsoft.AspNetCore.Mvc;
using Shop.Core;

namespace Shop.Api.Controllers;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IOrderService orderService) : ControllerBase
{
    [HttpGet("{id}")]
    public ActionResult<Order> GetById(Guid id)
    {
        if (id != Guid.Empty)
        {
            var order = orderService.Get(id);
            return order is null ? NotFound() : Ok(order);
        }

        return BadRequest();
    }
}
