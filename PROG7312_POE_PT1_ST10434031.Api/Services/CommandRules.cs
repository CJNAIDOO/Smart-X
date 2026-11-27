using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Services
{
    // Decides whether a command makes sense for a device right now.
    // The command API uses it to reject a command
    // The PredictiveEngine uses it to hide a learned suggestion before it is shown
    // So the two can never disagree (Part 2 feedback: a powered-off device was still being offered TurnOff).
    public static class CommandRules
    {
        // Returns null if the command can run, otherwise the reason it would be rejected.
        public static string? WhyRejected(Device device, CommandType type)
        {
            switch (type)
            {
                case CommandType.Reboot:
                    return device.IsPoweredOn ? null : "Cannot reboot a powered-off device.";

                case CommandType.TurnOn:
                    return device.IsPoweredOn ? "Device is already on." : null;

                case CommandType.TurnOff:
                    return device.IsPoweredOn ? null : "Device is already off.";

                default:
                    return "Unknown command.";
            }
        }

        // Stricter check used only for suggestions
        // The command must be accepted by the API AND be useful given the device's status.
        // Rebooting a healthy Online device is allowed, but suggesting it is noise,
        // so a Reboot is only suggested for an Error or Disconnected device.
        public static string? WhyNotSuggested(Device? device, string commandType)
        {
            if (device == null)
            {
                return "Device is no longer registered.";
            }

            if (!Enum.TryParse(commandType, out CommandType type))
            {
                return "Unknown command.";
            }

            string? rejected = WhyRejected(device, type);
            if (rejected != null)
            {
                return rejected;
            }

            if (type == CommandType.Reboot && device.Status == DeviceStatus.Online)
            {
                return "Device is already healthy.";
            }

            return null;
        }
    }
}