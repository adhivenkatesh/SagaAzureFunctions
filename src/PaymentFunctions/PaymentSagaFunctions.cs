using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Saga.Contracts;

namespace PaymentFunctions;

public class PaymentOutputEvents
{
    [EventHubOutput("payment-processed", Connection = "EventHubConnection")]
    public string? ProcessedEvent { get; set; }

    [EventHubOutput("payment-failed", Connection = "EventHubConnection")]
    public string? FailedEvent { get; set; }
}

public class PaymentSagaFunctions(PaymentDbContext db, ILogger<PaymentSagaFunctions> logger)
{
    [Function("ProcessPayment")]
    public async Task<PaymentOutputEvents> ProcessPayment(
        [EventHubTrigger("order-created", ConsumerGroup = "$Default", Connection = "EventHubConnection")] string[] messages)
    {
        var output = new PaymentOutputEvents();

        foreach (var msg in messages)
        {
            var evt = JsonSerializer.Deserialize<OrderCreatedEvent>(msg)!;

            if (evt.Amount > 1000m)
            {
                output.FailedEvent = JsonSerializer.Serialize(new PaymentFailedEvent(evt.CorrelationId, evt.OrderId, "Insufficient funds (> 1000)"));
                logger.LogWarning("Payment FAILED for Order {OrderId} (CorrelationId: {CorrelationId})", evt.OrderId, evt.CorrelationId);
                continue;
            }

            db.Payments.Add(new PaymentRecord { Id = Guid.NewGuid(), OrderId = evt.OrderId, Amount = evt.Amount, Status = "Completed" });
            await db.SaveChangesAsync();

            output.ProcessedEvent = JsonSerializer.Serialize(new PaymentProcessedEvent(evt.CorrelationId, evt.OrderId, evt.ProductId, evt.Quantity));
            logger.LogInformation("Payment PROCESSED for Order {OrderId} (CorrelationId: {CorrelationId})", evt.OrderId, evt.CorrelationId);
        }

        return output;
    }

    [Function("RefundPayment")]
    public async Task RefundPayment(
        [EventHubTrigger("stock-failed-payment", ConsumerGroup = "$Default", Connection = "EventHubConnection")] string[] messages)
    {
        foreach (var msg in messages)
        {
            var evt = JsonSerializer.Deserialize<StockFailedEvent>(msg)!;
            var payment = await db.Payments.FirstOrDefaultAsync(p => p.OrderId == evt.OrderId);
            if (payment is not null && payment.Status == "Completed")
            {
                payment.Status = "Refunded";
                await db.SaveChangesAsync();
                logger.LogWarning("Payment REFUNDED for Order {OrderId} (CorrelationId: {CorrelationId})", evt.OrderId, evt.CorrelationId);
            }
        }
    }
}
