using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

public class AStar
{
    public Node[,] nodes;
    public int LastExpandedNodes { get; private set; }
    public int LastPathLength { get; private set; }
    public float LastCalculationMs { get; private set; }

    private readonly Dictionary<Vector2Int, Node> nodeLookup = new Dictionary<Vector2Int, Node>();

    public AStar(Vector3Int[,] tiles, int columns, int rows)
    {
        BuildNodes(tiles, columns, rows);
    }

    public void BuildNodes(Vector3Int[,] grid, int columns, int rows)
    {
        nodes = new Node[columns, rows];
        nodeLookup.Clear();

        for (int i = 0; i < columns; i++)
        {
            for (int j = 0; j < rows; j++)
            {
                Node node = new Node(grid[i, j].x, grid[i, j].y, grid[i, j].z);
                nodes[i, j] = node;
                nodeLookup[new Vector2Int(node.x, node.y)] = node;
            }
        }

        for (int i = 0; i < columns; i++)
        {
            for (int j = 0; j < rows; j++)
            {
                nodes[i, j].FindNeighbors(nodes, i, j);
            }
        }
    }

    public List<Node> FindPath(Vector3Int[,] grid, Vector3Int start, Vector3Int end)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        LastExpandedNodes = 0;
        LastPathLength = 0;

        if (!nodeLookup.TryGetValue(new Vector2Int(start.x, start.y), out Node startNode)
            || !nodeLookup.TryGetValue(new Vector2Int(end.x, end.y), out Node endNode)
            || startNode.z >= 1
            || endNode.z >= 1)
        {
            LastCalculationMs = GetElapsedMilliseconds(stopwatch);
            return null;
        }

        ResetNodeCosts();

        List<Node> openList = new List<Node>();
        HashSet<Node> openSet = new HashSet<Node>();
        HashSet<Node> closedSet = new HashSet<Node>();

        startNode.gCost = 0;
        startNode.CalculateHCost(endNode);
        startNode.CalculateFCost();
        openList.Add(startNode);
        openSet.Add(startNode);

        while (openList.Count > 0)
        {
            Node current = PopBestNode(openList, openSet);
            closedSet.Add(current);
            LastExpandedNodes += 1;

            if (current == endNode)
            {
                List<Node> path = RetracePath(current);
                LastPathLength = path.Count;
                LastCalculationMs = GetElapsedMilliseconds(stopwatch);
                return path;
            }

            for (int i = 0; i < current.Neighbors.Count; i++)
            {
                Node neighbor = current.Neighbors[i];
                if (neighbor.z >= 1 || closedSet.Contains(neighbor))
                {
                    continue;
                }

                int newMovementCost = current.gCost + 1;
                if (!openSet.Contains(neighbor) || newMovementCost < neighbor.gCost)
                {
                    neighbor.gCost = newMovementCost;
                    neighbor.CalculateHCost(endNode);
                    neighbor.CalculateFCost();
                    neighbor.parent = current;

                    if (!openSet.Contains(neighbor))
                    {
                        openList.Add(neighbor);
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        LastCalculationMs = GetElapsedMilliseconds(stopwatch);
        return null;
    }

    private void ResetNodeCosts()
    {
        for (int i = 0; i < nodes.GetLength(0); i++)
        {
            for (int j = 0; j < nodes.GetLength(1); j++)
            {
                Node node = nodes[i, j];
                node.gCost = int.MaxValue;
                node.hCost = 0;
                node.fCost = int.MaxValue;
                node.parent = null;
            }
        }
    }

    private Node PopBestNode(List<Node> openList, HashSet<Node> openSet)
    {
        int bestIndex = 0;
        for (int i = 1; i < openList.Count; i++)
        {
            Node candidate = openList[i];
            Node best = openList[bestIndex];
            if (candidate.fCost < best.fCost || candidate.fCost == best.fCost && candidate.hCost < best.hCost)
            {
                bestIndex = i;
            }
        }

        Node result = openList[bestIndex];
        openList.RemoveAt(bestIndex);
        openSet.Remove(result);
        return result;
    }

    private List<Node> RetracePath(Node current)
    {
        List<Node> path = new List<Node>();
        Node temp = current;
        path.Add(temp);
        while (temp.parent != null)
        {
            path.Add(temp.parent);
            temp = temp.parent;
        }

        path.Reverse();
        return path;
    }

    private float GetElapsedMilliseconds(Stopwatch stopwatch)
    {
        stopwatch.Stop();
        return (float)stopwatch.Elapsed.TotalMilliseconds;
    }
}

public class Node
{
    public int x;
    public int y;
    public int z;
    public int gCost;
    public int hCost;
    public int fCost;
    public Node parent;
    public List<Node> Neighbors;

    public Node(int x, int y, int z)
    {
        fCost = int.MaxValue;
        gCost = int.MaxValue;
        hCost = 0;
        this.x = x;
        this.y = y;
        this.z = z;
        Neighbors = new List<Node>();
    }

    public void CalculateFCost()
    {
        fCost = gCost + hCost;
    }

    public void CalculateHCost(Node endNode)
    {
        hCost = Mathf.Abs(endNode.x - x) + Mathf.Abs(endNode.y - y);
    }

    public void FindNeighbors(Node[,] grid, int x, int y)
    {
        Neighbors.Clear();
        if (x < grid.GetUpperBound(0))
            Neighbors.Add(grid[x + 1, y]);
        if (x > 0)
            Neighbors.Add(grid[x - 1, y]);
        if (y < grid.GetUpperBound(1))
            Neighbors.Add(grid[x, y + 1]);
        if (y > 0)
            Neighbors.Add(grid[x, y - 1]);
    }
}
