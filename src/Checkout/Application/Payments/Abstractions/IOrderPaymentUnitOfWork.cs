using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Application.Payments.Abstractions;

public interface IOrderPaymentUnitOfWork
{
    Task CommitAsync(
        PaymentEvaluation evaluation,
        CancellationToken cancellationToken = default);
}