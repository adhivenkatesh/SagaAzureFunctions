using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Prometheus;
using Saga.Contracts;

namespace InventoryFunctions;

public class InventoryOutputEvents
{
    [EventHubOutput("stock-reserved", Connection = "EventHubConnection")]
    public string? ReservedEvent { get; set; }

    [EventHubOutput("stock-failed-order", Connection = "EventHubConnection")]
    public string? FailedOrderEvent { get; set; }

    [EventHubOutput("stock-failed-payment", Connection = "EventHubConnection")]
    public string? FailedPaymentEvent { get; set; }
}

public class InventorySagaFunctions(InventoryDbContext db, ILogger<InventorySagaFunctions> logger)
{
    public static readonly Gauge StockGauge = Metrics.CreateGauge(
        "inventory_stock_available", "Current available stock per product", new GaugeConfiguration { LabelNames = ["product_id"] });

    [Function("GetInventory")]
    public async Task<IActionResult> GetInventory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "inventory")] HttpRequest req) =>
        new OkObjectResult(await db.Products.ToListAsync());

    [Function("ReserveInventory")]
    public async Task<InventoryOutputEvents> ReserveInventory(
        [EventHubTrigger("payment-processed", ConsumerGroup = "$Default", Connection = "EventHubConnection")] string[] messages)
    {
        var output = new InventoryOutputEvents();

        foreach (var msg in messages)
        {
            var evt = JsonSerializer.Deserialize<PaymentProcessedEvent>(msg)!;
            var item = await db.Products.FindAsync(evt.ProductId);

            if (item is null || item.AvailableQuantity < evt.Quantity)
            {
                if (item is not null) StockGauge.WithLabels(item.ProductId).Set(item.AvailableQuantity);
                var payload = JsonSerializer.Serialize(new StockFailedEvent(evt.CorrelationId, evt.OrderId, $"Insufficient stock for {evt.ProductId}"));
                output.FailedOrderEvent = payload;
                output.FailedPaymentEvent = payload;
                logger.LogWarning("Stock FAILED for Order {OrderId}. Available: {Stock} (CorrelationId: {CorrelationId})", evt.OrderId, item?.AvailableQuantity ?? 0, evt.CorrelationId);
                continue;
            }

            item.AvailableQuantity -= evt.Quantity;
            await db.SaveChangesAsync();
            StockGauge.WithLabels(item.ProductId).Set(item.AvailableQuantity);

            output.ReservedEvent = JsonSerializer.Serialize(new StockReservedEvent(evt.CorrelationId, evt.OrderId));
            logger.LogInformation("Stock RESERVED for Order {OrderId}. Remaining: {Stock} (CorrelationId: {CorrelationId})", evt.OrderId, item.AvailableQuantity, evt.CorrelationId);
        }

        return output;
    }
}
