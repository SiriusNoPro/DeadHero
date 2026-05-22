using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class GridMaker : MonoBehaviour
{
    public Tilemap walkableTilemap;
    public Vector3Int[,] tiles;
    public GameObject player;
    public GameObject enemy;
    public AStar astar;
    public float maxSpeed;

    [Header("A* Debug")]
    [SerializeField] private bool drawLastPath = true;
    [SerializeField] private Color debugPathColor = Color.cyan;
    [SerializeField] private int lastPathLength;
    [SerializeField] private int lastExpandedNodes;
    [SerializeField] private float lastPathCalculationMs;

    private readonly List<Vector3> lastDebugPath = new List<Vector3>();
    private BoundsInt bounds;
    private bool gridDirty = true;

    public BoundsInt Bounds => bounds;
    public int LastPathLength => lastPathLength;
    public int LastExpandedNodes => lastExpandedNodes;
    public float LastPathCalculationMs => lastPathCalculationMs;

    public void Start()
    {
        RebuildGridIfNeeded();
    }

    public void CreateGrid()
    {
        RebuildGrid();
    }

    public void MarkGridDirty()
    {
        gridDirty = true;
    }

    private void RebuildGridIfNeeded()
    {
        if (gridDirty || tiles == null || astar == null)
        {
            RebuildGrid();
        }
    }

    private void RebuildGrid()
    {
        walkableTilemap.CompressBounds();
        bounds = walkableTilemap.cellBounds;

        int width = bounds.size.x;
        int height = bounds.size.y;
        tiles = new Vector3Int[width, height];

        for (int i = 0; i < width; i++)
        {
            for (int j = 0; j < height; j++)
            {
                int x = bounds.xMin + i;
                int y = bounds.yMin + j;
                tiles[i, j] = walkableTilemap.HasTile(new Vector3Int(x, y, 0))
                    ? new Vector3Int(x, y, 0)
                    : new Vector3Int(x, y, 1);
            }
        }

        if (astar == null)
        {
            astar = new AStar(tiles, width, height);
        }
        else
        {
            astar.BuildNodes(tiles, width, height);
        }

        gridDirty = false;
    }

    public List<Vector3Int> GetWalkableCells()
    {
        RebuildGridIfNeeded();
        var cells = new List<Vector3Int>();

        for (int i = 0; i < tiles.GetLength(0); i++)
        {
            for (int j = 0; j < tiles.GetLength(1); j++)
            {
                if (tiles[i, j].z == 0)
                {
                    cells.Add(new Vector3Int(tiles[i, j].x, tiles[i, j].y, 0));
                }
            }
        }

        return cells;
    }

    public bool IsWalkable(Vector3Int cell)
    {
        RebuildGridIfNeeded();
        return walkableTilemap.HasTile(new Vector3Int(cell.x, cell.y, 0));
    }

    public bool ContainsCell(Vector3Int cell)
    {
        RebuildGridIfNeeded();
        return cell.x >= bounds.xMin
            && cell.x < bounds.xMax
            && cell.y >= bounds.yMin
            && cell.y < bounds.yMax;
    }

    public Vector3Int WorldToCell(Vector3 worldPosition)
    {
        return walkableTilemap.WorldToCell(worldPosition);
    }

    public Vector3 CellToWorldCenter(Vector3Int cell)
    {
        Vector3 worldPos = walkableTilemap.CellToWorld(cell);
        worldPos.x += 0.5f;
        worldPos.y += 0.5f;
        worldPos.z = 0f;
        return worldPos;
    }

    public List<Vector3> BuildPathToTarget(Vector3 fromWorld, Vector3 targetWorld)
    {
        RebuildGridIfNeeded();

        Vector3Int fromCell = walkableTilemap.WorldToCell(fromWorld);
        Vector3Int targetCell = walkableTilemap.WorldToCell(targetWorld);
        List<Node> path = astar.FindPath(tiles, fromCell, targetCell);
        lastPathLength = astar.LastPathLength;
        lastExpandedNodes = astar.LastExpandedNodes;
        lastPathCalculationMs = astar.LastCalculationMs;

        if (path == null || path.Count <= 1)
        {
            lastDebugPath.Clear();
            return new List<Vector3>();
        }

        path.RemoveAt(0);
        var positions = new List<Vector3>(path.Count);
        for (int i = 0; i < path.Count; i++)
        {
            positions.Add(CellToWorldCenter(new Vector3Int(path[i].x, path[i].y, 0)));
        }

        lastDebugPath.Clear();
        lastDebugPath.AddRange(positions);
        return positions;
    }

    void OnDrawGizmos()
    {
        if (!drawLastPath || lastDebugPath == null || lastDebugPath.Count == 0)
        {
            return;
        }

        Gizmos.color = debugPathColor;
        for (int i = 0; i < lastDebugPath.Count; i++)
        {
            Gizmos.DrawSphere(lastDebugPath[i], 0.08f);
            if (i > 0)
            {
                Gizmos.DrawLine(lastDebugPath[i - 1], lastDebugPath[i]);
            }
        }
    }
}
