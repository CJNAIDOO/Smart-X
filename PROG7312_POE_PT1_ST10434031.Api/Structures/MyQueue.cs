namespace PROG7312_POE_PT1_ST10434031.Structures
{
    //code attribution
    //The circular-array queue (head/tail indices wrapping around a fixed array) was adapted from
    //Microsoft Learn - Queue<T> Class
    //https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.queue-1
    //Microsoft
    public class MyQueue<T>
    {
        private T[] items;
        private int head;   // index of the oldest item
        private int count;  // number of items currently stored
        private readonly object sync = new object();
        private const int DefaultCapacity = 4;

        public MyQueue() : this(DefaultCapacity)
        {
        }

        public MyQueue(int size)
        {
            if (size < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(size), "Size cannot be negative");
            }

            items = new T[size == 0 ? DefaultCapacity : size];
            head = 0;
            count = 0;
        }

        public int Count
        {
            get
            {
                lock (sync)
                {
                    return count;
                }
            }
        }

        public bool IsEmpty
        {
            get
            {
                lock (sync)
                {
                    return count == 0;
                }
            }
        }

        public void Enqueue(T item)
        {
            lock (sync)
            {
                if (count == items.Length)
                {
                    Resize();
                }

                // The tail wraps around the end of the array using modulo.
                int tail = (head + count) % items.Length;
                items[tail] = item;
                count++;
            }
        }

        public T Dequeue()
        {
            lock (sync)
            {
                if (count == 0)
                {
                    throw new InvalidOperationException("Queue underflow: queue is empty");
                }

                T value = items[head];
                items[head] = default!;               // release the reference
                head = (head + 1) % items.Length;
                count--;
                return value;
            }
        }

        // Non-throwing version, used by the background processor.
        public bool TryDequeue(out T value)
        {
            lock (sync)
            {
                if (count == 0)
                {
                    value = default!;
                    return false;
                }

                value = Dequeue();
                return true;
            }
        }

        public T Peek()
        {
            lock (sync)
            {
                if (count == 0)
                {
                    throw new InvalidOperationException("Queue underflow: queue is empty");
                }

                return items[head];
            }
        }

        public void Clear()
        {
            lock (sync)
            {
                items = new T[items.Length];
                head = 0;
                count = 0;
            }
        }

        // Snapshot, oldest first. Safe to read while other threads keep enqueuing.
        public T[] ToArray()
        {
            lock (sync)
            {
                T[] copy = new T[count];
                for (int i = 0; i < count; i++)
                {
                    copy[i] = items[(head + i) % items.Length];
                }

                return copy;
            }
        }

        // Doubles the array and straightens the circular buffer so head becomes 0.
        private void Resize()
        {
            T[] temp = new T[items.Length * 2];

            for (int i = 0; i < count; i++)
            {
                temp[i] = items[(head + i) % items.Length];
            }

            items = temp;
            head = 0;
        }
    }
}