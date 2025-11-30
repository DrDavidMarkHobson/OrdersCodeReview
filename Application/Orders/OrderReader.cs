using Application.Orders.Mappers;
using Client.Dtos;
using DataAccess;
using Domain;
using Microsoft.EntityFrameworkCore;
//using Application.Exceptions; // bring in the validationException

namespace Application.Orders;

public class OrderReader(
    IRepository<Order> orderRepo,
    IUnitOfWork unitOfWork)
    : IOrderReader
{
    private readonly IRepository<Order> _orderRepo = orderRepo;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    public OrderDto ReadOrder(string orderNumber)
    {
        // We could validate that the orderNumber looks valid before proceeding.
        // For example, if our order numbers are always alphanumeric and 10 characters long,
        // we could do a simple check here.
        // if (string.IsNullOrWhiteSpace(orderNumber) || orderNumber.Length != 10
        // {
        //     throw new ValidationException("Invalid order number format.", new Dictionary<string, string>
        //     {
        //         { "orderNumber", "Order number must be 10 characters long." }
        //     });
        // }
        // This could help catch bad requests early before reaching the database.
        
        var order = _orderRepo.Get(x => x.OrderNumber == orderNumber)
                              .Include(x => x.OrderItems)
                              .ThenInclude(x => x.Variant)
                              .ThenInclude(x => x.Product)
                              .Include(x => x.Customer)
                              .Include(x => x.ShippingAddress)
                              .Include(x => x.BillingAddress)
                              .SingleOrDefault();

        _unitOfWork.Save(); // We don't need this here as we're just reading data.
        // Should remove this.
        
        // I strongly recommend adding this as well to handle the case where the order is not found:
        // if(order is null)
        //     throw new ValidationException($"Order not found.", new Dictionary<string, string>
        //     {
        //         { "orderNumber", $"{orderNumber}" }
        //     });
        // the validation exception handling in the get in the controller is a good way to return a 400 bad request.
        // this is because from a client perspective, asking for an order that does not exist is a bad request.
        // I like the format as the dictionary is good for extensibility if we want to add more details later on.
        // Also its a good json response.

        return new OrderDtoMapper().Map(order);
    }
}