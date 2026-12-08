namespace GiftCard.Rewards.Application.Loyalty.Models;

public sealed record LoyaltyBalance(
    int AvailablePoints,
    int ReservedPoints,
    int LifetimeEarnedPoints,
    int LifetimeRedeemedPoints);

public sealed record LoyaltyHistoryEntry(
    Guid EntryId,
    Guid OrderId,
    string Type,
    string Status,
    int Points,
    decimal? PaidAmountUsd,
    DateTimeOffset? CreatedAtUtc = null);

public sealed record LoyaltyHistoryPage(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<LoyaltyHistoryEntry> Items);