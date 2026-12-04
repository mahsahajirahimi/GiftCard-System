namespace GiftCard.Storefront.Application.Identity.Abstractions;

public interface IPasswordHashService
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}
