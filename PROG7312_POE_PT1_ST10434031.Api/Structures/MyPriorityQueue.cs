namespace PROG7312_POE_PT1_ST10434031.Structures
{
    // Array-backed binary heap.
    // Highest priority number comes out first
    // Items with the same priority come out in the order they went in (via a sequence number).
    public class MyPriorityQueue<T>
    {
        private sealed class HeapNode
        {
            public T Item;
            public int Priority;
            public long Sequence;

            public HeapNode(T item, int priority, long sequence)
            {
                Item = item;
                Priority = priority;
                Sequence = sequence;
            }
        }

        //code attribution
        //Equal-priority items could otherwise dequeue in any order. This was identified from
        //Microsoft Learn - PriorityQueue<TElement,TPriority> Class
        //https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.priorityqueue-2
        //Microsoft
        //The sequence-number tie-break below is my own solution to that problem.git 
        private HeapNode[] heap;
        private int count;
        private long nextSequence;
        private readonly object sync = new object();
        private const int DefaultCapacity = 8;

        public MyPriorityQueue()
        {
            heap = new HeapNode[DefaultCapacity];
            count = 0;
            nextSequence = 0;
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

        public void Enqueue(T item, int priority)
        {
            lock (sync)
            {
                if (count == heap.Length)
                {
                    Array.Resize(ref heap, heap.Length * 2);
                }

                heap[count] = new HeapNode(item, priority, nextSequence++);
                SiftUp(count);
                count++;
            }
        }

        public T Dequeue()
        {
            lock (sync)
            {
                if (count == 0)
                {
                    throw new InvalidOperationException("Priority queue underflow: queue is empty");
                }

                T result = heap[0].Item;

                // Move the last node to the root, then push it down to its place.
                count--;
                heap[0] = heap[count];
                heap[count] = null!;

                if (count > 0)
                {
                    SiftDown(0);
                }

                return result;
            }
        }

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
                    throw new InvalidOperationException("Priority queue underflow: queue is empty");
                }

                return heap[0].Item;
            }
        }

        public void Clear()
        {
            lock (sync)
            {
                heap = new HeapNode[DefaultCapacity];
                count = 0;
            }
        }

        // Snapshot in the order the items would be dequeued (highest priority first).
        public T[] ToArray()
        {
            lock (sync)
            {
                HeapNode[] copy = new HeapNode[count];
                Array.Copy(heap, copy, count);

                Array.Sort(copy, (a, b) =>
                {
                    if (IsHigher(a, b))
                    {
                        return -1;
                    }

                    if (IsHigher(b, a))
                    {
                        return 1;
                    }

                    return 0;
                });

                T[] result = new T[count];
                for (int i = 0; i < count; i++)
                {
                    result[i] = copy[i].Item;
                }

                return result;
            }
        }

        // a beats b if it has a higher priority, or the same priority but arrived earlier.
        private static bool IsHigher(HeapNode a, HeapNode b)
        {
            if (a.Priority != b.Priority)
            {
                return a.Priority > b.Priority;
            }

            return a.Sequence < b.Sequence;
        }

        //code attribution
        //The binary max-heap (sift-up and sift-down) was adapted from
        //Algorithms, 4th Edition - 2.4 Priority Queues
        //https://algs4.cs.princeton.edu/24pq/
        //Robert Sedgewick and Kevin Wayne
        private void SiftUp(int index)
        {
            while (index > 0)
            {
                int parent = (index - 1) / 2;

                if (!IsHigher(heap[index], heap[parent]))
                {
                    break;
                }

                Swap(index, parent);
                index = parent;
            }
        }

        private void SiftDown(int index)
        {
            while (true)
            {
                int left = 2 * index + 1;
                int right = 2 * index + 2;
                int best = index;

                if (left < count && IsHigher(heap[left], heap[best]))
                {
                    best = left;
                }

                if (right < count && IsHigher(heap[right], heap[best]))
                {
                    best = right;
                }

                if (best == index)
                {
                    break;
                }

                Swap(index, best);
                index = best;
            }
        }

        private void Swap(int a, int b)
        {
            HeapNode temp = heap[a];
            heap[a] = heap[b];
            heap[b] = temp;
        }
    }
}