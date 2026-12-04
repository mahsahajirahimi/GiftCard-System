using GiftCard.Storefront.Application.Identity.Contracts;
using GiftCard.Storefront.Domain.Identity.Aggregates;

namespace GiftCard.Storefront.Application.Identity.Abstractions;

public interface IAccessTokenIssuer
{
    AccessToken Issue(UserAccount user);
}