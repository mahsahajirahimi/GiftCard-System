using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Payments.Aggregates;

namespace GiftCard.Checkout.Application.Payments.Models;

public sealed record PaymentEvaluation(
    Order Order,
    Payment Payment);
