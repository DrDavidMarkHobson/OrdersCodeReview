using Application.Addresses;
using Application.Customers;
using Application.Exceptions;
using Application.Orders.Mappers;
using Application.Orders.Validators;
using Application.Outbox;
using Client.Dtos;
using DataAccess;
using Domain;
using Microsoft.EntityFrameworkCore;

namespace Application.Orders;

public class OrderCreator(
    ICustomerProvider customerProvider,
    IAddressProvider addressProvider,
    ICreateOrderRequestValidator requestValidator,
    IRepository<Order> orderRepo,
    IRepository<Variant> variantRepo,
    IRepository<OutboxMessage> outboxRepo,
    IOutboxMessageCreator outboxMessageCreator,
    IOutboxMessageSender outboxMessageSender,
    IUnitOfWork unitOfWork)
    : IOrderCreator
{
    private readonly ICustomerProvider customerProvider = customerProvider; // change to _customerProvider to match other fields
    private readonly IAddressProvider addressProvider = addressProvider; // likewise change to _addressProvider
    private readonly IRepository<Order> _orderRepo = orderRepo;
    private readonly IRepository<OutboxMessage> _outboxRepo = outboxRepo;
    private readonly IOutboxMessageCreator _outboxMessageCreator = outboxMessageCreator;
    private readonly IOutboxMessageSender _outboxMessageSender = outboxMessageSender;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    public OrderDto CreateOrder(CreateOrderRequestDto request)
    {
        var customer = customerProvider.GetCustomer(request.Customer);
        // Why a tuple here? Would it be clearer to have a specific type for this?
        // I noticed there is a newer method GetAddress(AddressDto addressDto)
        // Instead of getting both addresses in one go, would it be clearer to get them one at a time?
        // put each in a clearly named variable?
        // for example:  var shippingAddress = addressProvider.GetAddress(request.Customer.ShippingAddress)
        var addresses = addressProvider.GetAddresses(request.Customer.BillingAddress,
                                                     request.Customer.ShippingAddress);

        // from the tuple above, item1 is the billing address, item2 is the shipping address
        // we're validating that here:
        if (!requestValidator.TryValidate(customer, addresses.Item1, addresses.Item2, out var errors))
            throw new ValidationException("Validation failed", errors);
        //I'd change the above to:
        // requestValidator.TryValidate(customer, billingAddress, shippingAddress, out var errors)

        // BUT in the order - we've used item1 as shipping and item2 as billing!
        // This is wrong, we'll get them the wrong way round in the order record.
        // Instead we should use GetAddress instead of GetAddresses as mentioned above.
        // Then we can be explicit about which is which.
        // In fact, we could just do:
        // var order = new Order(customer, shippingAddress, billingAddress) 
        var order = new Order(customer,
                              addresses.Item1,
                              addresses.Item2);
        
        _orderRepo.Insert(order); // otherwise good!
        // we're not saving yet, because we have more to do before the order is complete?
        // totally fine, just noting my understanding here.

        var products = GetProducts(request.OrderItems);
        order.UpdateItems(products);
        _unitOfWork.Save();
        // ah I see - here we save it after updating the items.
        // I just removed the spaces between those lines, they felt unnecessary.
        
        // Could we break this out?  Maybe we can have an OrderOutboxService that handles this pattern?
        var outboxMessage = outboxMessageCreator.Create<Order>(order); // fix this to use _outboxMessageCreator
        _outboxRepo.Insert(outboxMessage);
        _unitOfWork.Save(); //Worth doing this separately for the outbox message too?
        _outboxMessageSender.Send(outboxMessage);
        // I just removed the spaces between these lines as well.

        return new OrderDtoMapper().Map(order);
    }

    // This method is getting product variants by SKU from the request items.
    // SKUs are unique identifiers for products/variants from a user perspective.
    // In the table, they are not unique and you can have multiple products with the same SKU.
    // While the code here will get a single record, it could be safer to enforce SKU uniqueness at the database level?
    // If we don't, then users will get 500 errors in that case.
    private IDictionary<Variant, int> GetProducts(ICollection<CreateOrderItemDto> items)
    {
        // We could check items for null or empty and throw a validation exception if so.
        // This would prevent unnecessary database calls.
        // We should then return a meaningful error message to the user.
        
        // Here, I strongly recommend a check for duplicate SKUs in the request items.
        // If there are duplicates, we should throw a validation exception here.
        // Users should not be allowed to add items with the same SKU multiple times in one order.
        // If they want multiple of the same item, they should use quantity.
        // If we don't, the join operation to create the dictionary will throw an exception - 'An item with the same key has already been added.'
        // This would prevent ambiguity in order quantities and ensure data integrity.
        
        var variants = new HashSet<Variant>();
        foreach (var item in items)
        {
            var variant = variantRepo.Get(x => x.Sku == item.Sku)
                                     .Include(i => i.Product)
                                     .Single();  // Could catch exceptions related to this and validate?
                                     // Although we won't need to if SKU uniqueness is enforced.
                                     // Also, if the SKU does not exist, this will throw an exception.
                                     // We could catch that and throw a validation exception instead.
            variants.Add(variant);
        }

        var requestedSkus = items.Select(x => x.Sku);

        var missingSkus = requestedSkus.ExceptBy(variants.Select(x => x.Sku), sku => sku).ToList();

        if (missingSkus.Any()) //good validation!  Hopefully this message is meaningful to the user?
            throw new ValidationException("Request failed validation",
                                          new Dictionary<string, string>()
                                          {
                                              [nameof(missingSkus)] = string.Join(',', missingSkus)
                                          });

        // The join here is good, we're matching SKUs case-insensitively.  
        // However we should solve the problems above.
        return variants.Join(items,
                             x => x.Sku.ToUpperInvariant(),
                             x => x.Sku.ToUpperInvariant(),
                             (variant,
                              requestItem) => new
                              {
                                  variant,
                                  requestItem
                              })
                       .ToDictionary(x => x.variant, x => x.requestItem.Quantity);
    }
}