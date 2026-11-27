namespace PROG7312_POE_PT1_ST10434031.Structures
{
    public class MyStack<T>
    {
        private T[] items;
        private int top;
        private readonly object sync = new object();
        private const int DefaultCapacity = 4;

        public MyStack() : this(DefaultCapacity)
        {
        }

        public MyStack(int size)
        {
            if (size < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(size), "Size cannot be negative");
            }

            items = new T[size == 0 ? DefaultCapacity : size];
            top = -1;
        }

        public int Count
        {
            get
            {
                lock (sync)
                {
                    return top + 1;
                }
            }
        }

        public bool IsEmpty
        {
            get
            {
                lock (sync)
                {
                    return top == -1;
                }
            }
        }

        public void Push(T value)
        {
            lock (sync)
            {
                if (top == items.Length - 1)
                {
                    Resize();
                }

                top++;
                items[top] = value;
            }
        }

        public T Pop()
        {
            lock (sync)
            {
                if (top == -1)
                {
                    throw new InvalidOperationException("Stack underflow: stack is empty");
                }

                T value = items[top];
                items[top] = default!;
                top--;
                return value;
            }
        }

        public bool TryPop(out T value)
        {
            lock (sync)
            {
                if (top == -1)
                {
                    value = default!;
                    return false;
                }

                value = Pop();
                return true;
            }
        }

        public T Peek()
        {
            lock (sync)
            {
                if (top == -1)
                {
                    throw new InvalidOperationException("Stack underflow: stack is empty");
                }

                return items[top];
            }
        }

        public void Clear()
        {
            lock (sync)
            {
                items = new T[items.Length];
                top = -1;
            }
        }

        // Snapshot, most recent item first.
        public T[] ToArray()
        {
            lock (sync)
            {
                T[] copy = new T[top + 1];
                for (int i = 0; i <= top; i++)
                {
                    copy[i] = items[top - i];
                }

                return copy;
            }
        }

        private void Resize()
        {
            T[] temp = new T[items.Length * 2];

            for (int i = 0; i <= top; i++)
            {
                temp[i] = items[i];
            }

            items = temp;
        }
    }
}