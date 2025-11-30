using Application.Exceptions;
using Application.Orders.Mappers;
using Application.Outbox;
using Client.Dtos;
using DataAccess;
using Domain;
using Microsoft.EntityFrameworkCore;

namespace Application.Orders;

public class OrderUpdater(
    IRepository<Order> orderRepo,
    IRepository<Variant> variantRepo,
    IRepository<OutboxMessage> outboxRepo,
    IOutboxMessageCreator outboxMessageCreator,
    IOutboxMessageSender outboxMessageSender,
    IUnitOfWork unitOfWork)
    : IOrderUpdater
{
    private readonly IRepository<Order> _orderRepo = orderRepo;
    private readonly IRepository<Variant> _variantRepo = variantRepo;
    private readonly IRepository<OutboxMessage> _outboxRepo = outboxRepo;
    private readonly IOutboxMessageCreator _outboxMessageCreator = outboxMessageCreator;
    private readonly IOutboxMessageSender _outboxMessageSender = outboxMessageSender;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    public OrderDto UpdateOrder(UpdateOrderRequestDto request)
    {
        // We could validate that the order number looks valid before proceeding.
        // Similar to the OrderReader, we could do a simple check here.
        
        var order = _orderRepo.Get(x => x.OrderNumber == request.OrderNumber)
                              .Include(x => x.OrderItems)
                                .ThenInclude(x => x.Variant)
                                .ThenInclude(x => x.Product)
                              .Include(x => x.Customer)
                              .Include(x => x.ShippingAddress)
                              .Include(x => x.BillingAddress)
                              .SingleOrDefault()
            ;
        
        // I strongly recommend validating that the order exists before proceeding.
        // if it does not, we should throw a validation exception indicating the order was not found like this:
        // if (order == null)
        // {
        //     throw new ValidationException($"Order not found.", new Dictionary<string, string>
        //     {
        //         { "orderNumber", $"{request.OrderNumber}" }
        //     });
        // }
        // !OR! maybe make that specifically a 404 instead of a bad request too:
        //  if (order == null)
        // {
        //     throw new NotFoundException($"Order with order number {request.OrderNumber} was not found.");
        // }  and extend the exception handling in the controller to handle NotFoundException and return a 404.

        var skus = request.OrderItems.Select(x => x.Sku).ToList();
        var variants = _variantRepo.Get(x => skus.Contains(x.Sku))
                                   .Include(i => i.Product)
                                   .ToList();

        var orderItems = variants.Join(request.OrderItems,
                                       var => var.Sku,
                                       item => item.Sku,
                                       (variant, item) => new
                                       {
                                           variant,
                                           item
                                       })
                                 .ToDictionary(x => x.variant, x => x.item.Quantity);

        // this will throw a regular exception - unless we have validated first.
        order!.UpdateItems(orderItems);
        order.UpdateShippingAddress(request.ShippingAddress.AddressLineOne,
                                    request.ShippingAddress.AddressLineTwo!,
                                    request.ShippingAddress.AddressLineThree!,
                                    request.ShippingAddress.PostCode); // good to see right address and nullables handled

        _unitOfWork.Save(); //seems to be ok to save both the items and the address together.    

        // Could we break this out?  Maybe we can have an OutboxService that handles this pattern?
        var outboxMessage = outboxMessageCreator.Create<Order>(order); // I also would fix this to use _outboxMessageCreator
        _outboxRepo.Insert(outboxMessage);
        _unitOfWork.Save();
        _outboxMessageSender.Send(outboxMessage);
        // I just removed the spaces between these lines as well to denote what to break out together.

        return new OrderDtoMapper().Map(order);
    } 
}