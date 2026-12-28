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
    .WriteTo.GrafanaLoki(lokiUrl, labels: [new LokiLabel { Key = "service", Value = "InventoryFunctions" }])
    .CreateLogger();

builder.Services.AddLogging(lb => lb.AddSerilog(dispose: true));

var pgConn = Environment.GetEnvironmentVariable("PostgresConnection")!;
builder.Services.AddDbContext<InventoryDbContext>(opt => opt.UseNpgsql(pgConn));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
    db.Database.EnsureCreated();
    if (!db.Products.Any())
    {
        db.Products.Add(new ProductStock { ProductId = "LAPTOP", AvailableQuantity = 10 });
        db.SaveChanges();
    }
}

app.Run();

public class ProductStock
{
    [System.ComponentModel.DataAnnotations.Key]
    public string ProductId { get; set; } = string.Empty;
    public int AvailableQuantity { get; set; }
}

public class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<ProductStock> Products => Set<ProductStock>();
}

