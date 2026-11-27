namespace PROG7312_POE_PT1_ST10434031.Structures
{

    //code attribution
    //The AVL rotations (Left-Left, Left-Right, Right-Right, Right-Left) and height-based rebalancing were adapted from
    //Jamro, M. 2018. C# Data Structures and Algorithms. Birmingham: Packt Publishing. (Variants of trees - AVL trees)
    //and GeeksforGeeks - Insertion in an AVL Tree
    //https://www.geeksforgeeks.org/dsa/insertion-in-an-avl-tree/
    //GeeksforGeeks

    // After every insert the tree checks each node on the way back up and rotates if one side is more than 1 level taller than the other.
    // That keeps the height close to log2(n), so inserts, lookups and range queries stay O(log n)
    // even when keys arrive already sorted.
    public class AvlTree<TKey, TValue> where TKey : IComparable<TKey>
    {
        private class Node
        {
            public TKey Key;
            public TValue Value;
            public Node? Left;
            public Node? Right;
            public int Height = 1;   // a leaf has height 1

            public Node(TKey key, TValue value)
            {
                Key = key;
                Value = value;
            }
        }

        private Node? root;

        public int Count { get; private set; }

        public int Height
        {
            get { return HeightOf(root); }
        }

        // Insert
        // Adds a key, or replaces the value if the key already exists.
        public void Insert(TKey key, TValue value)
        {
            root = Insert(root, key, value);
        }

        private Node Insert(Node? node, TKey key, TValue value)
        {
            // Base case
            // found the empty spot where the new key belongs
            if (node == null)
            {
                Count++;
                return new Node(key, value);
            }

            int compare = key.CompareTo(node.Key);

            if (compare < 0)
            {
                node.Left = Insert(node.Left, key, value);
            }
            else if (compare > 0)
            {
                node.Right = Insert(node.Right, key, value);
            }
            else
            {
                node.Value = value;
                return node;
            }

            UpdateHeight(node);
            return Rebalance(node);
        }

        // Balancing 

        private static int HeightOf(Node? node)
        {
            return node == null ? 0 : node.Height;
        }

        private static void UpdateHeight(Node node)
        {
            node.Height = 1 + Math.Max(HeightOf(node.Left), HeightOf(node.Right));
        }

        // Positive = left side taller
        // Negative = right side taller
        private static int BalanceOf(Node node)
        {
            return HeightOf(node.Left) - HeightOf(node.Right);
        }

        private static Node Rebalance(Node node)
        {
            int balance = BalanceOf(node);

            // Left-heavy
            if (balance > 1)
            {
                // Left-Right case: straighten the left child first
                if (BalanceOf(node.Left!) < 0)
                {
                    node.Left = RotateLeft(node.Left!);
                }
                return RotateRight(node);   // Left-Left case
            }

            // Right-heavy
            if (balance < -1)
            {
                // Right-Left case: straighten the right child first
                if (BalanceOf(node.Right!) > 0)
                {
                    node.Right = RotateRight(node.Right!);
                }
                return RotateLeft(node);    // Right-Right case
            }

            return node;
        }

        //        node              pivot
        //        /                 /   \
        //     pivot      ->     left   node
        //     /   \                    /
        //  left   middle            middle
        private static Node RotateRight(Node node)
        {
            Node pivot = node.Left!;
            node.Left = pivot.Right;
            pivot.Right = node;

            UpdateHeight(node);    // node is now lower, so update it first
            UpdateHeight(pivot);
            return pivot;
        }

        // Mirror image of RotateRight
        private static Node RotateLeft(Node node)
        {
            Node pivot = node.Right!;
            node.Right = pivot.Left;
            pivot.Left = node;

            UpdateHeight(node);
            UpdateHeight(pivot);
            return pivot;
        }

        // Range query 

        // Collects every value with low <= key <= high, in key order.
        // Whole subtrees that are entirely outside the range are skipped,
        // so the cost is O(log n + k) where k is the number of matches, instead of O(n) for a full scan.
        // Returns how many nodes were visited (shown on the dashboard to prove the pruning).
        public int RangeQuery(TKey low, TKey high, List<TValue> results)
        {
            int visited = 0;
            RangeQuery(root, low, high, results, ref visited);
            return visited;
        }

        private static void RangeQuery(Node? node, TKey low, TKey high, List<TValue> results, ref int visited)
        {
            if (node == null)
            {
                return;
            }

            visited++;

            int vsLow = node.Key.CompareTo(low);
            int vsHigh = node.Key.CompareTo(high);

            // Smaller keys can only be in range if this key is above the lower bound
            if (vsLow > 0)
            {
                RangeQuery(node.Left, low, high, results, ref visited);
            }

            // In-order position: left subtree, this node, right subtree -> results come out sorted
            if (vsLow >= 0 && vsHigh <= 0)
            {
                results.Add(node.Value);
            }

            // Larger keys can only be in range if this key is below the upper bound
            if (vsHigh < 0)
            {
                RangeQuery(node.Right, low, high, results, ref visited);
            }
        }

        // Other reads

        public bool TryGetMin(out TValue value)
        {
            Node? node = root;
            if (node == null)
            {
                value = default!;
                return false;
            }

            while (node.Left != null)
            {
                node = node.Left;
            }

            value = node.Value;
            return true;
        }

        public bool TryGetMax(out TValue value)
        {
            Node? node = root;
            if (node == null)
            {
                value = default!;
                return false;
            }

            while (node.Right != null)
            {
                node = node.Right;
            }

            value = node.Value;
            return true;
        }

        // Validation (used by the startup self-test)

        // True if every node is in BST order, its stored height is correct,
        // and no node's two sides differ in height by more than 1.
        public bool IsValidAvl()
        {
            return Validate(root, default!, false, default!, false) >= 0;
        }

        // Returns the subtree height, or -1 if any rule is broken.
        private static int Validate(Node? node, TKey min, bool hasMin, TKey max, bool hasMax)
        {
            if (node == null)
            {
                return 0;
            }

            if (hasMin && node.Key.CompareTo(min) <= 0) return -1;
            if (hasMax && node.Key.CompareTo(max) >= 0) return -1;

            int left = Validate(node.Left, min, hasMin, node.Key, true);
            int right = Validate(node.Right, node.Key, true, max, hasMax);

            if (left < 0 || right < 0) return -1;
            if (Math.Abs(left - right) > 1) return -1;

            int height = 1 + Math.Max(left, right);
            return height == node.Height ? height : -1;
        }
    }
}