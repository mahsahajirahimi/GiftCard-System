using System.Collections.Concurrent;
using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Domain.Identity.Aggregates;

namespace GiftCard.Storefront.Infrastructure.Identity;

public sealed class InMemoryUserAccountRepository
    : IUserAccountRepository
{
    private readonly ConcurrentDictionary<string, UserAccount>
        _users = new(StringComparer.OrdinalIgnoreCase);

    public Task<UserAccount?> GetByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _users.TryGetValue(normalizedEmail, out var user);

        return Task.FromResult(user);
    }

    public Task AddAsync(
        UserAccount user,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(user);

        if (!_users.TryAdd(user.Email, user))
        {
            throw new InvalidOperationException(
                "Email already registered.");
        }

        return Task.CompletedTask;
    }
}