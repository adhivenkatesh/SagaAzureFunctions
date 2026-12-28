using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Prometheus;

namespace InventoryFunctions;

public class MetricsFunction
{
    [Function("Metrics")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "metrics")] HttpRequest req)
    {
        using var ms = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(ms);
        ms.Position = 0;
        using var reader = new StreamReader(ms);
        return new ContentResult
        {
            Content = await reader.ReadToEndAsync(),
            ContentType = "text/plain; version=0.0.4; charset=utf-8",
            StatusCode = 200
        };
    }
}
