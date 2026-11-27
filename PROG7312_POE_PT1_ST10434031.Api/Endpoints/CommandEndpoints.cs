using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public record CommandRequest(CommandType Type);

public static class CommandEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static void MapCommandEndpoints(this WebApplication app, StreamState state)
    {
        // Send a command to a device: body {"type":"Reboot"} (or TurnOn / TurnOff).
        app.MapPost("/api/devices/{mac}/command", (string mac, CommandRequest request) =>
        {
            CommandResult result = state.ExecuteCommand(mac, request.Type);

            if (result.NotFound)
            {
                return Results.NotFound(new { error = result.Message });
            }

            if (!result.Success)
            {
                return Results.Conflict(new { error = result.Message });
            }

            return Results.Ok(result.Command);
        });

        // Undo the most recent command (LIFO, popped from the stack).
        app.MapPost("/api/commands/undo", () =>
        {
            CommandResult result = state.UndoLast();

            if (!result.Success)
            {
                return Results.Conflict(new { error = result.Message });
            }

            return Results.Ok(result.Command);
        });

        // Full command log, newest first.
        app.MapGet("/api/commands", (int? take) =>
        {
            int count = Math.Clamp(take ?? 20, 1, 100);
            return Results.Ok(state.GetCommandLog(count));
        });

        // What Undo would reverse next: the stack contents, most recent on top.
        app.MapGet("/api/commands/undo-stack", () =>
        {
            return Results.Ok(state.UndoStack.ToArray());
        });
    }
}