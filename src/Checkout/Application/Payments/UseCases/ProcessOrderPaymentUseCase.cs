using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Application.Payments.UseCases;

public sealed class ProcessOrderPaymentUseCase
{
    private readonly IOrderRepository _orders;
    private readonly EvaluatePaymentUseCase _evaluate;
    private readonly IOrderPaymentUnitOfWork _unitOfWork;

    public ProcessOrderPaymentUseCase(
        IOrderRepository orders,
        EvaluatePaymentUseCase evaluate,
        IOrderPaymentUnitOfWork unitOfWork)
    {
        _orders = orders
            ?? throw new ArgumentNullException(nameof(orders));

        _evaluate = evaluate
            ?? throw new ArgumentNullException(nameof(evaluate));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public async Task<PaymentEvaluation> ExecuteAsync(
        Guid orderId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty ||
            customerId == Guid.Empty)
        {
            throw new KeyNotFoundException(
                "Order not found.");
        }

        var order = await _orders.GetByIdAsync(
            orderId,
            cancellationToken);

        if (order is null ||
            order.CustomerId != customerId)
        {
            throw new KeyNotFoundException(
                "Order not found.");
        }

        var evaluation = await _evaluate.ExecuteAsync(
            order,
            customerId,
            cancellationToken);

        await _unitOfWork.CommitAsync(
            evaluation,
            cancellationToken);

        return evaluation;
    }
}