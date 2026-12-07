namespace GiftCard.Rewards.Domain.Exceptions;

public sealed class RewardsDomainException : Exception
{
    public RewardsDomainException(string message)
        : base(message)
    {
    }
}