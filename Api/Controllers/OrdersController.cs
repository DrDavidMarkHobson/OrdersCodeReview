using Api.SwaggerExamples;
using Application.Exceptions;
using Application.Orders;
using Client.Dtos;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Filters;

namespace Api.Controllers;

// Consider adding [ApiVersion("1.0")]
[ApiController]
// Consider changing to [Route("api/v{version:apiVersion}/[controller]")]
[Route("[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderReader _orderReader;
    private readonly IOrderCreator _orderCreator;
    private readonly IOrderUpdater _orderUpdater;

    public OrdersController(IOrderReader orderReader,
                            IOrderCreator orderCreator,
                            IOrderUpdater orderUpdater)
    {
        _orderReader = orderReader;
        _orderCreator = orderCreator;
        _orderUpdater = orderUpdater;
    }

    [HttpGet("[action]")]
    public Task<IActionResult> Get([FromQuery]string orderNumber) // consider making this async?
    {
        try // the try-catch pattern is repeated three times in different controller methods
            // consider using a middleware for exception handling?
        {
            var response = _orderReader.ReadOrder(orderNumber);

            return Task.FromResult<IActionResult>(Ok(response));
        }
        catch (ValidationException ex) // this is good, we should use it!
        {
            return Task.FromResult<IActionResult>(BadRequest(ex.Errors)); 
        }
        catch (Exception ex) // this is good too, but I would want it logged.
        {
            throw new Exception(ex.Message);
        }
    }

    // good to see swagger examples being used here to illustrate expected request payloads
    [HttpPost("[action]")]
    [SwaggerRequestExample(typeof(CreateOrderRequestDto), typeof(CreateOrderExample))]
    public Task<IActionResult> Create([FromBody]CreateOrderRequestDto request) // consider making this async?
    {
        try
        {
            var response = _orderCreator.CreateOrder(request);

            return Task.FromResult<IActionResult>(Ok(response));
        }
        catch (ValidationException ex)
        {
            return Task.FromResult<IActionResult>(BadRequest(ex.Errors));
        }
        catch (Exception ex)
        {
            throw new Exception(ex.Message);
        }
    }

    [HttpPut("[action]")]
    [SwaggerRequestExample(typeof(UpdateOrderRequestDto), typeof(UpdateOrderExample))]
    public Task<IActionResult> Update([FromBody] UpdateOrderRequestDto request) // consider making this async?
    {
        try
        {
            var response = _orderUpdater.UpdateOrder(request);

            return Task.FromResult<IActionResult>(Ok(response));
        }
        catch (ValidationException ex)
        {
            return Task.FromResult<IActionResult>(BadRequest(ex.Errors));
        }
        catch (Exception ex)
        {
            throw new Exception(ex.Message);
        }
    }
}
