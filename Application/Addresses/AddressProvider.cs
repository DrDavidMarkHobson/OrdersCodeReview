using Client.Dtos;
using DataAccess;
using Domain;

namespace Application.Addresses;

public class AddressProvider(IRepository<Address> addressRepo,
                             IUnitOfWork unitOfWork) : IAddressProvider
{
    private readonly IRepository<Address> _addressRepo = addressRepo;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    // I recommend deprecating this method in favour of the new GetAddress method below.
    public Tuple<Address, Address> GetAddresses(AddressDto billingAddressDto,
                                                AddressDto shippingAddressDto)
    {
        var billingAddressHash = Address.GenerateAddressHash(billingAddressDto.AddressLineOne,
                                                             billingAddressDto.AddressLineTwo!,
                                                             billingAddressDto.AddressLineThree!,
                                                             billingAddressDto.PostCode);

        var shippingAddressHash = Address.GenerateAddressHash(shippingAddressDto.AddressLineOne,
                                                              shippingAddressDto.AddressLineTwo!,
                                                              shippingAddressDto.AddressLineThree!,
                                                              shippingAddressDto.PostCode);

        var lookupHashes = new Guid[] { billingAddressHash, shippingAddressHash };

        var addresses = addressRepo.Get(x => lookupHashes.Contains(x.Hash));

        var billingAddress = addresses.SingleOrDefault(x => x.Hash == billingAddressHash)
                             ?? CreateAddress(billingAddressDto.AddressLineOne,
                                              billingAddressDto.AddressLineTwo!,
                                              billingAddressDto.AddressLineThree!,
                                              billingAddressDto.PostCode);

        var shippingAddress = addresses.SingleOrDefault(x => x.Hash == shippingAddressHash)
                              ?? CreateAddress(shippingAddressDto.AddressLineOne,
                                               shippingAddressDto.AddressLineTwo!,
                                               shippingAddressDto.AddressLineThree!,
                                               shippingAddressDto.PostCode);

        return new Tuple<Address, Address>(billingAddress, shippingAddress);
    }

    // This method is misleading - it doesn't just get an address, it creates one if it doesn't exist.
    // It could be renamed to GetOrCreateAddress to better reflect its behavior.
    // Or could seperate out the get and create into two methods.
    // They would then need to be used in the OrderCreator when getting each address separately.
    // I recommend using this new method instead of where we were getting both addresses together
    // The other method GetAddresses should be deprecated in favour of this one.
    public Address GetAddress(AddressDto addressDto) 
    {
        var addressHash = Address.GenerateAddressHash(addressDto.AddressLineOne,
                                                      addressDto.AddressLineTwo!,
                                                      addressDto.AddressLineThree!,
                                                      addressDto.PostCode);

        // This address lookup could be optimised away if we used a unique constraint on the Hash column in the database.
        // That way we could just try to insert the address every time, and if it fails due to a duplicate key error,
        // we know the address already exists and we can then retrieve it.
        var address = addressRepo.Get(x => x.Hash == addressHash).SingleOrDefault();

        if (address is not null)
            return address;

        return CreateAddress(addressDto.AddressLineOne,
                             addressDto.AddressLineTwo!,
                             addressDto.AddressLineThree!,
                             addressDto.PostCode);
    }

    private Address CreateAddress(string lineOne,
                                  string lineTwo,
                                  string lineThree,
                                  string postCode)
    {
        // we could validate our addresses here.
        // if for example, an invalid postcode came back from a postcode lookup service, we could throw a relevant validation exception.
        // that would prevent inserting bad addresses into the database.
        // logging bad postcodes might be handy as well for the business in general, as well as indicate attacks on the site.
        // OR we could do this earlier, when we validate the address in the OrderCreator before we even get to this point.
    
        var address = new Address(lineOne,
                                  lineTwo,
                                  lineThree,
                                  postCode);

        _addressRepo.Insert(address);

        _unitOfWork.Save();

        return address;
    }
}