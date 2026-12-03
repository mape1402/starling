using System.Text.Json;
using Starling;
using Starling.DependencyInjection;
using Starling.Samples.Dashboard.Infrastructure;
using Starling.Strategies;
using Zoorce.Web.UI;
using Zoorce.Web.UI.Abstractions.Navigation;
using Zoorce.Web.UI.Theming;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

builder.Services
    .AddRazorPages()
    .AddZoorceWebUI(options =>
    {
        options.ApplicationName = "Starling";
        options.BrandMark = "S";
        options.DefaultTheme = ZoorceThemeMode.Dark;
        options.UseThemePreset(ZoorceThemePreset.Azure);
    });

builder.Services.AddSingleton<INavigationProvider, DashboardNavigationProvider>();
builder.Services.AddSingleton<BalanceMapStore>();
builder.Services.AddHostedService<BalanceMapPublisher>();
builder.Services.AddHostedService<DemoTrafficWorker>();

var starling = builder.Services.AddStarling();

starling.AddProfile<DispatchDemoTicket, DemoTicket, DemoWorker>()
    .UseCandidateResolver<DemoCandidateResolver<DispatchDemoTicket>>()
    .AddEligibilityResolver<DemoCandidateEligibility<DispatchDemoTicket>>()
    .UseMetricsResolver<DemoCandidateMetricsResolver<DispatchDemoTicket>>()
    .UseSelectionKeyResolver<DemoSelectionKeyResolver<DispatchDemoTicket>>()
    .AddTelemetrySink<DashboardTelemetrySink<DispatchDemoTicket>>()
    .UseStrategy<AdaptiveLeastLoadStrategy<DemoTicket, DemoWorker>>();

starling.AddProfile<EscalateDemoTicket, DemoTicket, DemoWorker>()
    .UseCandidateResolver<DemoCandidateResolver<EscalateDemoTicket>>()
    .AddEligibilityResolver<DemoCandidateEligibility<EscalateDemoTicket>>()
    .UseMetricsResolver<DemoCandidateMetricsResolver<EscalateDemoTicket>>()
    .UseSelectionKeyResolver<DemoSelectionKeyResolver<EscalateDemoTicket>>()
    .AddTelemetrySink<DashboardTelemetrySink<EscalateDemoTicket>>()
    .UseStrategy<SmoothWeightedRoundRobinStrategy<DemoTicket, DemoWorker>>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.MapGet("/api/balance-map", (BalanceMapStore store) => Results.Ok(store.CreateSnapshot()));
app.MapGet("/api/balance-map/stream", async (HttpResponse response, BalanceMapStore store, CancellationToken cancellationToken) =>
{
    response.Headers.CacheControl = "no-cache";
    response.Headers.Connection = "keep-alive";
    response.ContentType = "text/event-stream";

    using var subscription = store.Subscribe();
    await foreach (var snapshot in subscription.Reader.ReadAllAsync(cancellationToken))
    {
        var payload = JsonSerializer.Serialize(snapshot, jsonOptions);
        await response.WriteAsync($"event: balance-map\ndata: {payload}\n\n", cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
});

app.Run();

public partial class Program;
