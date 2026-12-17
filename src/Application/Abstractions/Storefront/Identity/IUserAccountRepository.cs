using GiftCard.Storefront.Domain.Identity.Aggregates;

namespace GiftCard.Storefront.Application.Identity.Abstractions;

public interface IUserAccountRepository
{
    Task<UserAccount?> GetByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        UserAccount user,
        CancellationToken cancellationToken = default);
}