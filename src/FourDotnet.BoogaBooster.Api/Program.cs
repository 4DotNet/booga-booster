using FourDotnet.BoogaBooster.DigitalTwin;
using FourDotnet.BoogaBooster.DigitalTwin.Endpoints;
using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.Queue;
using FourDotnet.BoogaBooster.Queue.Endpoints;
using FourDotnet.BoogaBooster.Weather;
using FourDotnet.BoogaBooster.Weather.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Integration messaging: registers the Dapr client and the integration-event publisher.
builder.AddBoogaBoosterIntegrationMessages();

// Compose modules (repo convention: module-owned endpoints, see CLAUDE.md).
builder.AddWeatherModule();
builder.AddQueueModule();
builder.AddDigitalTwinModule();

var app = builder.Build();

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Unwrap Dapr CloudEvents envelopes and expose the Dapr subscription endpoint so that
// endpoints annotated with WithTopic(...) are discovered by the sidecar.
app.UseCloudEvents();
app.MapSubscribeHandler();

app.UseHttpsRedirection();

// Map module endpoints (repo convention: module-owned endpoints, see CLAUDE.md).
app.MapWeatherEndpoints();
app.MapQueueEndpoints();
app.MapDigitalTwinEndpoints();

app.Run();
