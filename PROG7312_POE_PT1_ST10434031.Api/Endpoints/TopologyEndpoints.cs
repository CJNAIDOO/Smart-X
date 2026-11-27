using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Services;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

//code attribution
//The minimal API endpoint mapping was adapted from
//Microsoft Learn - Minimal APIs quick reference
//https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
//Microsoft
public static class TopologyEndpoints
{
    public static void MapTopologyEndpoints(this WebApplication app, MeshNetwork mesh)
    {
        // Whole mesh: nodes (with up/down, hops from BFS, MST parent) and links (with MST flag)
        app.MapGet("/api/topology", () => Results.Ok(mesh.GetTopology()));

        // Route for one node by MAC: power-efficient MST path, fewest-hops BFS path, and whether it self-healed
        app.MapGet("/api/topology/route/{mac}", (string mac) =>
        {
            RouteResult route = mesh.GetRoute(mac);
            return route.Found ? Results.Ok(route) : Results.NotFound(new { error = route.Message });
        });

        // Fail or repair a node's radio to watch the mesh heal
        app.MapPost("/api/topology/nodes/{mac}/toggle", (string mac) =>
        {
            (bool ok, string message, bool isFailed) = mesh.ToggleRadio(mac);
            return ok
                ? Results.Ok(new { mac, failed = isFailed, message })
                : Results.BadRequest(new { error = message });
        });

        // Repair every failed radio
        app.MapPost("/api/topology/restore", () =>
        {
            int restored = mesh.RestoreAll();
            return Results.Ok(new { restored });
        });
    }
}