using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Sinks.Grafana.Loki;

var builder = FunctionsApplication.CreateBuilder(args);
builder.ConfigureFunctionsWebApplication();

var lokiUrl = Environment.GetEnvironmentVariable("LokiUrl") ?? "http://localhost:3100";
Log.Logger = new LoggerConfiguration()
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.GrafanaLoki(lokiUrl, labels: [new LokiLabel { Key = "service", Value = "OrderFunctions" }])
    .CreateLogger();

builder.Services.AddLogging(lb => lb.AddSerilog(dispose: true));

var pgConn = Environment.GetEnvironmentVariable("PostgresConnection")!;
builder.Services.AddDbContext<OrderDbContext>(opt => opt.UseNpgsql(pgConn));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.EnsureCreated();

app.Run();

public class Order
{
    public Guid Id { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Pending";
}

public class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
}

