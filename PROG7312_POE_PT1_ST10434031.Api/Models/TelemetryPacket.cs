namespace PROG7312_POE_PT1_ST10434031.Models
{
    //Reusable TelemetryPacket class for float, int and bool telemetry
    public class TelemetryPacket<T> where T: IComparable<T>
    {
        //Sensor/Device this reading came from
        public string DeviceId { get; set; } = "";
        //What is being measured
        public string Metric { get; set; } = "";
        //The actual reading - typed as T
        public T? Value { get; set; }
        //Unit of measurement
        public string Unit { get; set; } = "";
        //Flag for abnormal Telemetry measurements
        public bool IsAnomaly { get; set; }

        public static bool operator >(TelemetryPacket<T> a, TelemetryPacket<T> b)
        {
            //CompareTo returns > 0 when a's Value is bigger than b's Value.
            return a.Value!.CompareTo(b.Value!) > 0;
        }

        public static bool operator <(TelemetryPacket<T> a, TelemetryPacket<T> b)
        {

            //CompareTo returns < 0 when a's Value is smaller than b's Value.
            return a.Value!.CompareTo(b.Value!) < 0;
        }

        public static bool operator >=(TelemetryPacket<T> a, TelemetryPacket<T> b)
        {
            //CompareTo returns > 0 when a's Value is bigger than or equal to b's Value.
            return a.Value!.CompareTo(b.Value!) >= 0;
        }

        public static bool operator <=(TelemetryPacket<T> a, TelemetryPacket<T> b)
        {

            //CompareTo returns < 0 when a's Value is smaller than or equal to b's Value.
            return a.Value!.CompareTo(b.Value!) <= 0;
        }
    }
}
