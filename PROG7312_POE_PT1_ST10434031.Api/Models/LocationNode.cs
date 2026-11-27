//Needed for the [JsonIgnore] attribute below
using System.Text.Json.Serialization; 

namespace PROG7312_POE_PT1_ST10434031.Models;

/*
    Generic, reusable hierarchical tree node representing one
    level of the Smart-X facility hierarchy (Facility -> Zone -> Sub-Zone -> Node).
    Parent is tracked so a node can recursively report its own full
    path upward.
*/
public class LocationNode
{
    //Node Name
    public string Code { get; set; } = "";
    //Nodes directly beneath this one in the tree
    public List<LocationNode> Children { get; set; } = new();

    //Stops System.Text.Json from trying to serialize Parent, which would create an infinite loop (Parent -> Children -> Parent -> ...)
    [JsonIgnore]
    //Reference back up to this node's own parent which is set to null if this is the root
    public LocationNode? Parent { get; set; }

    //Helper so Parent can be configured for new Children
    public void AddChild(LocationNode child) 
    {
        //Point the new child back at this node
        child.Parent = this;
        //Add it to this node's own children list
        Children.Add(child);   
    }

    //This method climbs Parent references to build the full chain, e.g. "Facility A -> Zone 1 -> Sub-Zone B".
    public string GetFullPath()
    {
        //If node has no parent, thus it must be the root - just return its own code
        if (Parent == null)
        {
            return Code;
        }
        else
        {
            //Get the parents full path, and add the node's code to the end of the parents path
            string parentPath = Parent.GetFullPath();
            return parentPath + " -> " + Code;
        }
    }

    //Checks whether this node has a given ancestor anywhere above it
    public bool IsDescendantOf(string ancestorCode)
    {
        //This node has no parent, so this node is not a descendant
        if (Parent == null)
        {
            return false;
        }

        //Checks the immediate parent first
        if (Parent.Code.Equals(ancestorCode, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        //immediate parent is not a match: ask parent to check its ancestors up the tree
        return Parent.IsDescendantOf(ancestorCode);
    }


    // ===== Recursive validation (Part 1 feedback: invalid and deep hierarchies) =====

    //Deepest level allowed below the root. Facility -> Zone -> Sub-Zone uses 2; this leaves room for
    //rooms, racks and trays, while stopping a corrupted or malicious config from recursing without limit.
    public const int MaxDepth = 8;

    //Walks the whole tree below this node and returns every problem found (empty list = valid).
    public List<string> Validate(int maxDepth = MaxDepth)
    {
        var problems = new List<string>();
        var visited = new HashSet<LocationNode>();                                    //every node object seen so far
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);           //every code seen so far
        ValidateNode(this, null, 0, maxDepth, visited, codes, problems);
        return problems;
    }

    private static void ValidateNode(LocationNode node, LocationNode? expectedParent, int depth, int maxDepth,HashSet<LocationNode> visited, HashSet<string> codes, List<string> problems)
    {
        //Base case 1: this exact node was already visited, so the "tree" loops back on itself (a cycle).
        //Stopping here is what guarantees the recursion ends even on a corrupted structure.
        if (!visited.Add(node))
        {
            problems.Add("Cycle detected: '" + node.Code + "' is reached more than once.");
            return;
        }

        //Base case 2: deeper than allowed. Report it once and do not go further down this branch.
        if (depth > maxDepth)
        {
            problems.Add("'" + node.Code + "' is " + depth + " levels deep (maximum is " + maxDepth + ").");
            return;
        }

        if (string.IsNullOrWhiteSpace(node.Code))
        {
            problems.Add("A node at depth " + depth + " has no code.");
        }
        else if (!codes.Add(node.Code))
        {
            problems.Add("Duplicate code '" + node.Code + "': codes must be unique so sensors resolve to one place.");
        }

        //Every child must point back at the parent that holds it, or GetFullPath would report the wrong location
        if (expectedParent != null && node.Parent != expectedParent)
        {
            problems.Add("'" + node.Code + "' has a broken parent link.");
        }

        //Recursive step: validate each child one level deeper
        foreach (LocationNode child in node.Children)
        {
            ValidateNode(child, node, depth + 1, maxDepth, visited, codes, problems);
        }
    }

    //Number of nodes in this subtree (recursive)
    public int CountNodes()
    {
        int total = 1;
        foreach (LocationNode child in Children)
        {
            total += child.CountNodes();
        }
        return total;
    }

    //Levels below this node: a leaf is 0 (recursive)
    public int Depth()
    {
        int deepest = 0;
        foreach (LocationNode child in Children)
        {
            deepest = Math.Max(deepest, 1 + child.Depth());
        }
        return deepest;
    }

}