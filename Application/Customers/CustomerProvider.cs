using Client.Dtos;
using DataAccess;
using Domain;

namespace Application.Customers;

public class CustomerProvider(IRepository<Customer> customerRepo,
                              IUnitOfWork unitOfWork) : ICustomerProvider
{
    private readonly IRepository<Customer> _customerRepo = customerRepo;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    // The get method is creating a new customer if one does not exist.
    // That naming seems misleading.
    // Consider renaming to GetOrCreateCustomer to better reflect its behavior.
    // Or seperate into two methods: GetCustomer and CreateCustomer.
    public Customer GetCustomer(CustomerDto request)
    {
        // A slightly better call could be done here:
        // _customerRepo.Get(x => x.Email.Equals(request.EmailAddress, StringComparison.OrdinalIgnoreCase))
        var customer = _customerRepo.Get(x => x.Email == request.EmailAddress.ToLowerInvariant())
                                    .SingleOrDefault();

        if (customer is not null)
            return customer;

        //Possibly move this to a new method CreateCustomer to match the GetCustomer suggestion above.
        customer = new Customer(request.EmailAddress,
                                request.CustomerName,
                                request.PhoneNumber);

        customerRepo.Insert(customer); // change this here to use _customerRepo?

        _unitOfWork.Save();

        return customer;
    }
}