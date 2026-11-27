using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class EvidenceEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static void MapEvidenceEndpoints(this WebApplication app, InMemoryStore store)
    {
        app.MapPost("/api/sensors/{mac}/evidence", async (string mac, HttpRequest request) =>
        {
            Sensor? sensor = store.Sensors.FirstOrDefault(s => s.MacAddress.Equals(mac, StringComparison.OrdinalIgnoreCase));
            if (sensor is null)
                return Results.NotFound("Sensor not registered.");

            if (!request.HasFormContentType)
                return Results.BadRequest("Send as multipart/form-data.");

            IFormFile? file = (await request.ReadFormAsync()).Files.GetFile("file");
            if (file is null || file.Length == 0)
                return Results.BadRequest("File is empty.");

            string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!new[] { ".jpg", ".jpeg", ".png", ".pdf", ".log", ".txt" }.Contains(extension))
                return Results.BadRequest("Only JPG, PNG, PDF, LOG or TXT files are allowed.");

            string folder = Path.Combine(app.Environment.ContentRootPath, "Uploads");
            Directory.CreateDirectory(folder);
            string savedName = $"{Guid.NewGuid():N}{extension}";
            await using FileStream stream = File.Create(Path.Combine(folder, savedName));
            await file.CopyToAsync(stream);

            var record = new AttachmentRecord { OriginalName = file.FileName, SavedName = savedName, UploadedAt = DateTime.UtcNow };
            sensor.Attachments.Add(record);

            return Results.Ok(record);
        });

        //Download/view a specific attachment.
        app.MapGet("/api/sensors/{mac}/evidence/{savedName}", (string mac, string savedName) =>
        {
            Sensor? sensor = store.Sensors.FirstOrDefault(s => s.MacAddress.Equals(mac, StringComparison.OrdinalIgnoreCase));
            if (sensor is null)
                return Results.NotFound("Sensor not registered.");

            AttachmentRecord? record = sensor.Attachments.FirstOrDefault(a => a.SavedName == savedName);
            if (record is null)
                return Results.NotFound("Attachment not found.");

            string path = Path.Combine(app.Environment.ContentRootPath, "Uploads", savedName);
            if (!File.Exists(path))
                return Results.NotFound("File missing from disk.");

            string contentType = Path.GetExtension(savedName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                _ => "application/octet-stream"
            };

            return Results.File(path, contentType, record.OriginalName);
        });

        //Delete a specific attachment - removes both the file on disk and the AttachmentRecord tracking it.
        app.MapDelete("/api/sensors/{mac}/evidence/{savedName}", (string mac, string savedName) =>
        {
            Sensor? sensor = store.Sensors.FirstOrDefault(s => s.MacAddress.Equals(mac, StringComparison.OrdinalIgnoreCase));
            if (sensor is null)
                return Results.NotFound("Sensor not registered.");

            AttachmentRecord? record = sensor.Attachments.FirstOrDefault(a => a.SavedName == savedName);
            if (record is null)
                return Results.NotFound("Attachment not found.");

            string path = Path.Combine(app.Environment.ContentRootPath, "Uploads", savedName);
            if (File.Exists(path))
                File.Delete(path);

            sensor.Attachments.Remove(record);
            return Results.Ok();
        });
    }
}