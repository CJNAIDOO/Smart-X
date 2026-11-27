namespace PROG7312_POE_PT1_ST10434031.Structures
{
    // Part 1 feedback
    // Sequential telemetry batches stored in a true jagged array (float[][]) not List<float[]>.
    // Outer array - one slot per batch, in the order the batches arrived
    // Inner arrays - each batch keeps its own length (a sensor may send 3 readings, then 7)
    // The outer array doubles in size when full,
    // and a rectangular float[,] summary gives one fixed-width row of statistics per batch.
    public class SensorBatchHistory
    {
        public const int MinColumn = 0;
        public const int AverageColumn = 1;
        public const int MaxColumn = 2;

        private float[][] batches = new float[4][];
        private int count;

        public int BatchCount
        {
            get { return count; }
        }

        // Total readings across every batch (inner arrays have different lengths)
        public int ReadingCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < count; i++)
                {
                    total += batches[i].Length;
                }
                return total;
            }
        }

        public void Add(float[] batch)
        {
            if (batch == null || batch.Length == 0)
            {
                throw new ArgumentException("A batch must contain at least one reading.", nameof(batch));
            }

            if (count == batches.Length)
            {
                //code attribution
                //Growing an array in place with Array.Resize was adapted from
                //Microsoft Learn - Array.Resize<T> Method
                //https://learn.microsoft.com/en-us/dotnet/api/system.array.resize
                //Microsoft
                Array.Resize(ref batches, batches.Length * 2);
            }

            // Copy so the caller cannot change stored history afterwards
            float[] copy = new float[batch.Length];
            Array.Copy(batch, copy, batch.Length);

            batches[count] = copy;
            count++;
        }

        // The batches as an exactly-sized jagged array (oldest first)
        public float[][] ToJaggedArray()
        {
            float[][] result = new float[count][];
            for (int i = 0; i < count; i++)
            {
                result[i] = (float[])batches[i].Clone();
            }
            return result;
        }

        // Rectangular 2-D array: row = batch, columns = min, average, max.
        // Every row has the same width, which is what float[,] guarantees and float[][] does not.
        public float[,] Summary()
        {
            float[,] summary = new float[count, 3];

            for (int row = 0; row < count; row++)
            {
                float[] batch = batches[row];
                float min = batch[0];
                float max = batch[0];
                float sum = 0;

                foreach (float value in batch)
                {
                    if (value < min) min = value;
                    if (value > max) max = value;
                    sum += value;
                }

                summary[row, MinColumn] = min;
                summary[row, AverageColumn] = MathF.Round(sum / batch.Length, 2);
                summary[row, MaxColumn] = max;
            }

            return summary;
        }
    }
}