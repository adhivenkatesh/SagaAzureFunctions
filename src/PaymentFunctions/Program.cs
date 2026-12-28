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
    .WriteTo.GrafanaLoki(lokiUrl, labels: [new LokiLabel { Key = "service", Value = "PaymentFunctions" }])
    .CreateLogger();

builder.Services.AddLogging(lb => lb.AddSerilog(dispose: true));

var pgConn = Environment.GetEnvironmentVariable("PostgresConnection")!;
builder.Services.AddDbContext<PaymentDbContext>(opt => opt.UseNpgsql(pgConn));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.EnsureCreated();

app.Run();

public class PaymentRecord
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Completed";
}

public class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();
}

