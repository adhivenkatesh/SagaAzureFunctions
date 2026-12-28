namespace Saga.Contracts;

public record OrderCreatedEvent(Guid CorrelationId, Guid OrderId, string ProductId, int Quantity, decimal Amount);
public record PaymentProcessedEvent(Guid CorrelationId, Guid OrderId, string ProductId, int Quantity);
public record PaymentFailedEvent(Guid CorrelationId, Guid OrderId, string Reason);
public record StockReservedEvent(Guid CorrelationId, Guid OrderId);
public record StockFailedEvent(Guid CorrelationId, Guid OrderId, string Reason);
