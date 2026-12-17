using GiftCard.Checkout.Domain.Payments.Aggregates;

namespace GiftCard.Checkout.Application.Payments.Abstractions;

public interface IPaymentRepository
{
    Task<Payment?> GetLatestByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        Payment payment,
        CancellationToken cancellationToken = default);
}