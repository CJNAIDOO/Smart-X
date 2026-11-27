using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class PowerEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static void MapPowerEndpoints(this WebApplication app)
    {
        app.MapGet("/api/power/aggregate", () =>
        {
            var meter1 = new PowerReading { Reading = Random.Shared.Next(200, 600) };
            var meter2 = new PowerReading { Reading = Random.Shared.Next(200, 600) };

            //OPERATOR OVERLOADING: +
            PowerReading meter3 = meter1 + meter2;
            //OPERATOR OVERLOADING: -
            PowerReading delta = meter1 - meter2;
            //OPERATOR OVERLOADING: logical comparison operator
            bool meter1IsHigher = meter1 > meter2;   

            return new
            {
                Meter1 = meter1.Reading,
                Meter2 = meter2.Reading,
                Meter3 = meter3.Reading,
                Delta = delta.Reading,
                Meter1DrawsMore = meter1IsHigher
            };
        });
    }
}