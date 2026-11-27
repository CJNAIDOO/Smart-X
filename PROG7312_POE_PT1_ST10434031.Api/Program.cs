using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Endpoints;
using PROG7312_POE_PT1_ST10434031.Services;
using PROG7312_POE_PT1_ST10434031.Structures;

var builder = WebApplication.CreateBuilder(args);

//code attribution
//The CORS policy was adapted from
//Microsoft Learn - Enable Cross-Origin Requests (CORS) in ASP.NET Core
//https://learn.microsoft.com/en-us/aspnet/core/security/cors
//Microsoft
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

// Shared state is created before Build() so the background processor can receive it.
var store = new InMemoryStore();
var state = new StreamState(store);
builder.Services.AddSingleton(state);
// AVL-tree history, seeded with 7 days of readings per sensor at 1-minute intervals
var history = new TelemetryHistory();
history.Seed(store.Sensors, days: 7, interval: TimeSpan.FromMinutes(1));
builder.Services.AddSingleton(history);
// ESP32 mesh graph (gateway, relays and every registered sensor)
var mesh = new MeshNetwork(store, state);
builder.Services.AddSingleton(mesh);
builder.Services.AddHostedService<PacketProcessor>();
builder.Services.AddSingleton<ActivityLog>();

var app = builder.Build();
app.UseCors();

StructureSelfTest.Run();

app.MapGet("/", () => "Smart-X Ingestion API is running");

//code attribution
//The minimal API endpoint mapping was adapted from
//Microsoft Learn - Minimal APIs quick reference
//https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
//Microsoft

// Part 1 endpoints
app.MapTelemetryEndpoints(store);
app.MapSensorEndpoints(store);
app.MapPowerEndpoints();
app.MapEvidenceEndpoints(store);
app.MapEngagementEndpoints(store);

// Part 2 endpoints
app.MapIngestEndpoints(state);
app.MapStreamEndpoints(state);
app.MapCommandEndpoints(state);
app.MapActivityEndpoints();

// Part 3 endpoints
app.MapHistoryEndpoints(state, history);
app.MapTopologyEndpoints(mesh);

app.Run();