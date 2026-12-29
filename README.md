# Event-Driven Saga Choreography — Azure Functions & Event Hubs (.NET 9)

![Azure Functions CI/CD](https://github.com)

An event-driven, distributed order-processing microservice architecture built with **.NET 9 (Isolated Worker)**, **Azure Functions**, **Azure Event Hubs**, **PostgreSQL (Database-per-Service)**, **Azure Container Apps**, and **GitHub Actions Docker CI/CD**.

---

## Architecture & Choreography Flow

Instead of a central orchestrator, independent microservices react to immutable domain events published over **Azure Event Hubs**:

1. **Happy Path (`Pending` -> `Confirmed`):**
   - `OrderFunctions` (`POST /api/orders`) persists a `Pending` order with a unique `CorrelationId`, publishes `OrderCreatedEvent`, and returns **`202 Accepted`**.
   - `PaymentFunctions` consumes `order-created`, validates `Amount <= 1000`, records a `Completed` payment, and publishes `PaymentProcessedEvent`.
   - `InventoryFunctions` consumes `payment-processed`, deducts available stock, and publishes `StockReservedEvent`.
   - `OrderFunctions` consumes `stock-reserved` and updates the order status to **`Confirmed`**.

2. **Compensating Rollback (`Pending` -> `Cancelled` + `Refunded`):**
   - If stock is insufficient *after* payment succeeds, `InventoryFunctions` emits parallel `StockFailedEvent` messages.
   - `PaymentFunctions` executes a compensating transaction (`Status = Refunded`) while `OrderFunctions` cancels the order (`Status = Cancelled`).

---

## Tech Stack & Cloud Mapping

| Layer | Technology |
| :--- | :--- |
| **Compute** | .NET 9 Isolated Worker Azure Functions on Azure Container Apps |
| **Messaging Backbone** | Azure Event Hubs (`order-created`, `payment-processed`, `payment-failed`, `stock-reserved`, `stock-failed-*`) |
| **Persistence** | PostgreSQL (`fn_order_db`, `fn_payment_db`, `fn_inventory_db`) via EF Core |
| **Observability** | Serilog structured logging with `CorrelationId`, `/api/metrics`, Prometheus, Grafana Loki |
| **CI/CD & Containers** | Multi-stage Dockerfiles (`https://microsoft.com`) + GitHub Actions matrix push to Docker Hub |

---

## API Verification (Postman)

- **Create Order (Happy Path):** `POST /api/orders` -> `{"productId":"LAPTOP","quantity":1,"amount":500}` (`202 Accepted` -> `"Confirmed"`)
- **Trigger Rollback:** `POST /api/orders` -> `{"productId":"LAPTOP","quantity":50,"amount":500}` (`202 Accepted` -> `"Cancelled"` + `"Refunded"`)
