using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Saga.Contracts;

namespace OrderFunctions;

public record CreateOrderRequest(string ProductId, int Quantity, decimal Amount);

public class OrderResponseWithEvent
{
    [EventHubOutput("order-created", Connection = "EventHubConnection")]
    public string? EventPayload { get; set; }

    [HttpResult]
    public IActionResult HttpResponse { get; set; } = new OkResult();
}

public class OrderSagaFunctions(OrderDbContext db, ILogger<OrderSagaFunctions> logger)
{
    [Function("CreateOrder")]
    public async Task<OrderResponseWithEvent> CreateOrder(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "orders")] HttpRequest req)
    {
        var body = await req.ReadFromJsonAsync<CreateOrderRequest>();
        var correlationId = Guid.NewGuid();
        var order = new Order
        {
            Id = Guid.NewGuid(),
            ProductId = body!.ProductId,
            Quantity = body.Quantity,
            Amount = body.Amount,
            Status = "Pending"
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        var evt = new OrderCreatedEvent(correlationId, order.Id, order.ProductId, order.Quantity, order.Amount);
        logger.LogInformation("Order {OrderId} created -> Pending (CorrelationId: {CorrelationId})", order.Id, correlationId);

        return new OrderResponseWithEvent
        {
            EventPayload = JsonSerializer.Serialize(evt),
            HttpResponse = new AcceptedResult($"/api/orders/{order.Id}", new { order.Id, correlationId, order.Status })
        };
    }

    [Function("GetOrders")]
    public async Task<IActionResult> GetOrders(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "orders")] HttpRequest req) =>
        new OkObjectResult(await db.Orders.ToListAsync());

    [Function("GetOrderById")]
    public async Task<IActionResult> GetOrderById(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "orders/{id:guid}")] HttpRequest req, Guid id) =>
        await db.Orders.FindAsync(id) is Order o ? new OkObjectResult(o) : new NotFoundResult();

    [Function("OnStockReserved")]
    public async Task OnStockReserved(
        [EventHubTrigger("stock-reserved", ConsumerGroup = "$Default", Connection = "EventHubConnection")] string[] messages)
    {
        foreach (var msg in messages)
        {
            var evt = JsonSerializer.Deserialize<StockReservedEvent>(msg)!;
            var order = await db.Orders.FindAsync(evt.OrderId);
            if (order is not null)
            {
                order.Status = "Confirmed";
                await db.SaveChangesAsync();
                logger.LogInformation("Order {OrderId} CONFIRMED (CorrelationId: {CorrelationId})", order.Id, evt.CorrelationId);
            }
        }
    }

    [Function("OnPaymentFailed")]
    public async Task OnPaymentFailed(
        [EventHubTrigger("payment-failed", ConsumerGroup = "$Default", Connection = "EventHubConnection")] string[] messages)
    {
        foreach (var msg in messages)
        {
            var evt = JsonSerializer.Deserialize<PaymentFailedEvent>(msg)!;
            await CancelOrder(evt.OrderId, evt.CorrelationId, evt.Reason);
        }
    }

    [Function("OnStockFailed")]
    public async Task OnStockFailed(
        [EventHubTrigger("stock-failed-order", ConsumerGroup = "$Default", Connection = "EventHubConnection")] string[] messages)
    {
        foreach (var msg in messages)
        {
            var evt = JsonSerializer.Deserialize<StockFailedEvent>(msg)!;
            await CancelOrder(evt.OrderId, evt.CorrelationId, evt.Reason);
        }
    }

    private async Task CancelOrder(Guid orderId, Guid correlationId, string reason)
    {
        var order = await db.Orders.FindAsync(orderId);
        if (order is not null && order.Status != "Cancelled")
        {
            order.Status = "Cancelled";
            await db.SaveChangesAsync();
            logger.LogWarning("Order {OrderId} CANCELLED ({Reason}) (CorrelationId: {CorrelationId})", orderId, reason, correlationId);
        }
    }
}
