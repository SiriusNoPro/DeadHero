using System.Collections.Generic;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
public class AIDebugPresenter : MonoBehaviour
{
    private static readonly List<AIDebugPresenter> Presenters = new List<AIDebugPresenter>();
    private static bool statsVisible;
    private static int lastToggleFrame = -1;

    [SerializeField] private EnemyAIController enemy;
    [SerializeField] private Color pathColor = new Color(0f, 1f, 1f, 0.9f);
    [SerializeField] private int debugFontSize = 16;
    [SerializeField] private float bottomMargin = 14f;
    [SerializeField] private Vector2 statsPanelSize = new Vector2(560f, 230f);
    [SerializeField] private Vector2 mapPanelSize = new Vector2(520f, 258f);

    private LineRenderer pathRenderer;
    private Texture2D panelTexture;
    private Texture2D pixelTexture;
    private GUIStyle panelStyle;
    private GUIStyle titleStyle;
    private GUIStyle textStyle;
    private GUIStyle smallTextStyle;
    private readonly StringBuilder textBuilder = new StringBuilder(256);
    private readonly List<Vector3Int> cachedWalkableCells = new List<Vector3Int>();
    private readonly List<ItemHandler> cachedItems = new List<ItemHandler>();
    private float cacheTimer;

    void Awake()
    {
        enemy = enemy != null ? enemy : GetComponent<EnemyAIController>();
        EnsureLineRenderer();
    }

    void OnEnable()
    {
        if (!Presenters.Contains(this))
        {
            Presenters.Add(this);
        }
    }

    void OnDisable()
    {
        Presenters.Remove(this);
    }

    void Update()
    {
        HandleDebugToggle();

        UpdatePathRenderer();
        cacheTimer -= Time.deltaTime;
        if (cacheTimer <= 0f)
        {
            RefreshMapCache();
            cacheTimer = 0.5f;
        }
    }

    private void HandleDebugToggle()
    {
        if (!Input.GetKeyDown(KeyCode.F1) || lastToggleFrame == Time.frameCount)
        {
            return;
        }

        statsVisible = !statsVisible;
        lastToggleFrame = Time.frameCount;
    }

    private void EnsureLineRenderer()
    {
        pathRenderer = GetComponent<LineRenderer>();
        if (pathRenderer == null)
        {
            pathRenderer = gameObject.AddComponent<LineRenderer>();
        }

        pathRenderer.positionCount = 0;
        pathRenderer.enabled = false;
    }

    private void UpdatePathRenderer()
    {
        if (pathRenderer == null || enemy == null)
        {
            return;
        }

        pathRenderer.enabled = false;
        pathRenderer.positionCount = 0;
    }

    void OnGUI()
    {
        if (enemy == null || !IsPrimaryPresenter())
        {
            return;
        }

        EnsureStyles();

        if (statsVisible)
        {
            float statsHeight = statsPanelSize.y;
            Rect statsRect = new Rect(
                14f,
                Screen.height - bottomMargin - statsHeight,
                statsPanelSize.x,
                statsHeight);
            DrawStatsPanel(statsRect);
        }

        Rect mapRect = new Rect(
            Screen.width - mapPanelSize.x - 14f,
            Screen.height - bottomMargin - mapPanelSize.y,
            mapPanelSize.x,
            mapPanelSize.y);
        DrawMapAndTreePanel(mapRect);
    }

    private bool IsPrimaryPresenter()
    {
        Presenters.RemoveAll(presenter => presenter == null || presenter.enemy == null);
        return Presenters.Count > 0 && Presenters[0] == this;
    }

    private void DrawStatsPanel(Rect rect)
    {
        GUI.Box(rect, GUIContent.none, panelStyle);

        textBuilder.Length = 0;
        textBuilder.AppendLine("F1: an/hien debug | Minimap: P=Player, K=Key, G=Gem");
        textBuilder.AppendLine("E1 do=A*, E2 vang=Behavior Tree, E3 tim=Behavior Tree + Teleport");

        for (int i = 0; i < Presenters.Count; i++)
        {
            EnemyAIController activeEnemy = Presenters[i] != null ? Presenters[i].enemy : null;
            if (activeEnemy == null)
            {
                continue;
            }

            textBuilder.Append(activeEnemy.gameObject.name);
            textBuilder.Append(" | ");
            textBuilder.Append(activeEnemy.AlgorithmLabel);
            textBuilder.Append(" | State=");
            textBuilder.Append(activeEnemy.DebugState);
            textBuilder.Append(" | Path=");
            textBuilder.Append(activeEnemy.CurrentWaypointIndex);
            textBuilder.Append("/");
            textBuilder.Append(activeEnemy.CurrentWaypointCount);
            textBuilder.Append(" | A*=");
            textBuilder.Append(activeEnemy.PlayerPreviewHasPath ? "yes" : "no");
            textBuilder.Append(" len=");
            textBuilder.Append(activeEnemy.PlayerPreviewPathLength);
            textBuilder.Append(" exp=");
            textBuilder.Append(activeEnemy.PlayerPreviewExpandedNodes);
            textBuilder.Append(" | ");
            textBuilder.AppendLine(activeEnemy.ActiveBehaviorBranch);
        }

        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 30f), "Thong so A* va AI", titleStyle);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 40f, rect.width - 24f, rect.height - 48f), textBuilder.ToString(), textStyle);
    }

    private void DrawMapAndTreePanel(Rect rect)
    {
        GUI.Box(rect, GUIContent.none, panelStyle);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 30f), "Minimap A* / Behavior Tree", titleStyle);

        Rect mapRect = new Rect(rect.x + 12f, rect.y + 42f, rect.width - 24f, rect.height - 54f);
        DrawMinimap(mapRect);
    }

    private void DrawMinimap(Rect rect)
    {
        GridMaker navigation = enemy.Navigation;
        if (navigation == null)
        {
            GUI.Label(rect, "No GridMaker", textStyle);
            return;
        }

        DrawRect(rect, new Color(0.03f, 0.04f, 0.05f, 0.92f));

        BoundsInt mapBounds = GetFixedMapBounds(navigation.Bounds);
        if (mapBounds.size.x <= 0 || mapBounds.size.y <= 0)
        {
            GUI.Label(rect, "Grid chua san sang", textStyle);
            return;
        }

        float scale = Mathf.Min(rect.width / mapBounds.size.x, rect.height / mapBounds.size.y);
        Vector2 offset = new Vector2(
            rect.x + (rect.width - mapBounds.size.x * scale) * 0.5f,
            rect.y + (rect.height - mapBounds.size.y * scale) * 0.5f);

        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            if (ContainsMapCell(mapBounds, cachedWalkableCells[i]))
            {
                DrawCell(cachedWalkableCells[i], mapBounds, offset, scale, new Color(0.18f, 0.2f, 0.22f, 0.95f));
            }
        }

        DrawMapBorder(mapBounds, offset, scale);
        DrawRemainingPath(mapBounds, offset, scale);
        DrawItems(mapBounds, offset, scale);
        DrawWorldMarker(GameObject.FindGameObjectWithTag("Player"), mapBounds, offset, scale, new Color(0.25f, 0.7f, 1f, 1f), "P");
        DrawEnemies(mapBounds, offset, scale);
        DrawLegend(rect);
    }

    private void RefreshMapCache()
    {
        cachedWalkableCells.Clear();
        if (enemy != null && enemy.Navigation != null)
        {
            cachedWalkableCells.AddRange(enemy.Navigation.GetWalkableCells());
        }

        cachedItems.Clear();
        cachedItems.AddRange(FindObjectsOfType<ItemHandler>());
    }

    private BoundsInt GetFixedMapBounds(BoundsInt fullBounds)
    {
        if (fullBounds.size.x <= 0 || fullBounds.size.y <= 0)
        {
            return fullBounds;
        }

        int minX = int.MaxValue;
        int minY = int.MaxValue;
        int maxX = int.MinValue;
        int maxY = int.MinValue;

        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            IncludeCell(cachedWalkableCells[i], ref minX, ref minY, ref maxX, ref maxY);
        }

        if (minX == int.MaxValue)
        {
            return fullBounds;
        }

        int mainWidth = Mathf.Max(1, maxX - minX + 1);
        int sparseTopLimit = Mathf.Max(2, Mathf.CeilToInt(mainWidth * 0.16f));
        while (maxY > minY && CountWalkableCellsInRow(maxY, minX, maxX) <= sparseTopLimit)
        {
            maxY--;
        }

        minX = Mathf.Max(fullBounds.xMin, minX);
        minY = Mathf.Max(fullBounds.yMin, minY);
        maxX = Mathf.Min(fullBounds.xMax - 1, maxX);
        maxY = Mathf.Min(fullBounds.yMax - 1, maxY);

        return new BoundsInt(
            minX,
            minY,
            0,
            Mathf.Max(1, maxX - minX + 1),
            Mathf.Max(1, maxY - minY + 1),
            1);
    }

    private int CountWalkableCellsInRow(int y, int minX, int maxX)
    {
        int count = 0;
        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            Vector3Int cell = cachedWalkableCells[i];
            if (cell.y == y && cell.x >= minX && cell.x <= maxX)
            {
                count++;
            }
        }

        return count;
    }

    private void IncludeCell(Vector3Int cell, ref int minX, ref int minY, ref int maxX, ref int maxY)
    {
        minX = Mathf.Min(minX, cell.x);
        minY = Mathf.Min(minY, cell.y);
        maxX = Mathf.Max(maxX, cell.x);
        maxY = Mathf.Max(maxY, cell.y);
    }

    private void IncludeWorldCell(Vector3 worldPosition, ref int minX, ref int minY, ref int maxX, ref int maxY)
    {
        Vector3Int cell = enemy.Navigation.WorldToCell(worldPosition);
        IncludeCell(cell, ref minX, ref minY, ref maxX, ref maxY);
    }

    private int GetCellDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private bool ContainsMapCell(BoundsInt bounds, Vector3Int cell)
    {
        return cell.x >= bounds.xMin
            && cell.x < bounds.xMax
            && cell.y >= bounds.yMin
            && cell.y < bounds.yMax;
    }

    private void DrawRemainingPath(BoundsInt bounds, Vector2 offset, float scale)
    {
        IReadOnlyList<Vector3> previewPath = enemy.PlayerPreviewPath;
        if (enemy.BehaviorTier != 1 && previewPath != null && previewPath.Count > 0)
        {
            Vector3 previewWorldPrevious = transform.position;
            Vector2 previewPrevious = WorldToMinimap(previewWorldPrevious, bounds, offset, scale);
            for (int i = 0; i < previewPath.Count; i++)
            {
                Vector2 previewNext = WorldToMinimap(previewPath[i], bounds, offset, scale);
                if (IsWorldInsideBounds(previewWorldPrevious, bounds) && IsWorldInsideBounds(previewPath[i], bounds))
                {
                    DrawLine(previewPrevious, previewNext, pathColor, 3f);
                }

                previewWorldPrevious = previewPath[i];
                previewPrevious = previewNext;
            }
        }

        if (enemy.BehaviorTier <= 0 || !enemy.HasPathToDestination || enemy.CurrentWaypoints == null)
        {
            return;
        }

        Vector3 worldPrevious = transform.position;
        Vector2 previous = WorldToMinimap(worldPrevious, bounds, offset, scale);
        for (int i = enemy.CurrentWaypointIndex; i < enemy.CurrentWaypointCount; i++)
        {
            Vector2 next = WorldToMinimap(enemy.CurrentWaypoints[i], bounds, offset, scale);
            if (IsWorldInsideBounds(worldPrevious, bounds) && IsWorldInsideBounds(enemy.CurrentWaypoints[i], bounds))
            {
                DrawLine(previous, next, new Color(1f, 0.9f, 0.1f, 0.95f), 2f);
            }

            worldPrevious = enemy.CurrentWaypoints[i];
            previous = next;
        }
    }

    private void DrawItems(BoundsInt bounds, Vector2 offset, float scale)
    {
        for (int i = 0; i < cachedItems.Count; i++)
        {
            ItemHandler item = cachedItems[i];
            if (item == null || !item.gameObject.activeInHierarchy)
            {
                continue;
            }

            Color color = item.CollectibleKind == CollectibleKind.Key
                ? new Color(1f, 0.86f, 0.22f, 1f)
                : new Color(0.65f, 0.35f, 1f, 1f);
            if (IsWorldInsideBounds(item.transform.position, bounds))
            {
                DrawWorldPoint(item.transform.position, bounds, offset, scale, color, item.CollectibleKind == CollectibleKind.Key ? "K" : "G", 6f);
            }
        }
    }

    private void DrawEnemies(BoundsInt bounds, Vector2 offset, float scale)
    {
        for (int i = 0; i < Presenters.Count; i++)
        {
            EnemyAIController activeEnemy = Presenters[i] != null ? Presenters[i].enemy : null;
            if (activeEnemy == null || !activeEnemy.gameObject.activeInHierarchy)
            {
                continue;
            }

            int tier = activeEnemy.BehaviorTier;
            DrawWorldPoint(
                activeEnemy.transform.position,
                bounds,
                offset,
                scale,
                GetEnemyTierColor(tier),
                "E" + (tier + 1),
                tier >= 2 ? 8f : 7f);
        }
    }

    private Color GetEnemyTierColor(int tier)
    {
        if (tier <= 0)
        {
            return new Color(1f, 0.25f, 0.25f, 1f);
        }

        if (tier == 1)
        {
            return new Color(1f, 0.82f, 0.18f, 1f);
        }

        return new Color(0.85f, 0.25f, 1f, 1f);
    }

    private void DrawLegend(Rect rect)
    {
        float y = rect.y + rect.height - 24f;
        DrawRect(new Rect(rect.x + 12f, y + 5f, 10f, 10f), GetEnemyTierColor(0));
        GUI.Label(new Rect(rect.x + 26f, y, 58f, 20f), "E1 A*", smallTextStyle);
        DrawRect(new Rect(rect.x + 92f, y + 5f, 10f, 10f), GetEnemyTierColor(1));
        GUI.Label(new Rect(rect.x + 106f, y, 76f, 20f), "E2 BT", smallTextStyle);
        DrawRect(new Rect(rect.x + 190f, y + 5f, 10f, 10f), GetEnemyTierColor(2));
        GUI.Label(new Rect(rect.x + 204f, y, 110f, 20f), "E3 Tele", smallTextStyle);
    }

    private void DrawWorldMarker(GameObject target, BoundsInt bounds, Vector2 offset, float scale, Color color, string label)
    {
        if (target != null)
        {
            DrawWorldPoint(target.transform.position, bounds, offset, scale, color, label, 7f);
        }
    }

    private void DrawWorldPoint(Vector3 world, BoundsInt bounds, Vector2 offset, float scale, Color color, string label, float size)
    {
        if (!IsWorldInsideBounds(world, bounds))
        {
            return;
        }

        Vector2 point = WorldToMinimap(world, bounds, offset, scale);
        DrawRect(new Rect(point.x - size, point.y - size, size * 2f, size * 2f), color);
        smallTextStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(point.x + size + 1f, point.y - size - 2f, 28f, 22f), label, smallTextStyle);
    }

    private bool IsWorldInsideBounds(Vector3 world, BoundsInt bounds)
    {
        return ContainsMapCell(bounds, enemy.Navigation.WorldToCell(world));
    }

    private void DrawCell(Vector3Int cell, BoundsInt bounds, Vector2 offset, float scale, Color color)
    {
        float x = offset.x + (cell.x - bounds.xMin) * scale;
        float y = offset.y + (bounds.yMax - cell.y - 1) * scale;
        DrawRect(new Rect(x, y, Mathf.Max(1f, scale - 1f), Mathf.Max(1f, scale - 1f)), color);
    }

    private void DrawMapBorder(BoundsInt bounds, Vector2 offset, float scale)
    {
        float width = bounds.size.x * scale;
        float height = bounds.size.y * scale;
        Vector2 topLeft = offset;
        Vector2 topRight = offset + new Vector2(width, 0f);
        Vector2 bottomLeft = offset + new Vector2(0f, height);
        Vector2 bottomRight = offset + new Vector2(width, height);
        Color borderColor = new Color(0.8f, 0.88f, 0.95f, 0.95f);

        DrawLine(topLeft, topRight, borderColor, 2f);
        DrawLine(topRight, bottomRight, borderColor, 2f);
        DrawLine(bottomRight, bottomLeft, borderColor, 2f);
        DrawLine(bottomLeft, topLeft, borderColor, 2f);
    }

    private Vector2 WorldToMinimap(Vector3 world, BoundsInt bounds, Vector2 offset, float scale)
    {
        Vector3Int cell = enemy.Navigation.WorldToCell(world);
        return new Vector2(
            offset.x + (cell.x - bounds.xMin + 0.5f) * scale,
            offset.y + (bounds.yMax - cell.y - 0.5f) * scale);
    }

    private void DrawRect(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, pixelTexture);
        GUI.color = previous;
    }

    private void DrawLine(Vector2 start, Vector2 end, Color color, float width)
    {
        Matrix4x4 matrix = GUI.matrix;
        Color previous = GUI.color;
        float angle = Vector3.Angle(end - start, Vector2.right);
        if (start.y > end.y)
        {
            angle = -angle;
        }

        GUI.color = color;
        GUIUtility.RotateAroundPivot(angle, start);
        GUI.DrawTexture(new Rect(start.x, start.y - width * 0.5f, (end - start).magnitude, width), pixelTexture);
        GUI.matrix = matrix;
        GUI.color = previous;
    }

    private void EnsureStyles()
    {
        if (panelStyle != null)
        {
            return;
        }

        panelTexture = new Texture2D(1, 1);
        panelTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.72f));
        panelTexture.Apply();

        pixelTexture = new Texture2D(1, 1);
        pixelTexture.SetPixel(0, 0, Color.white);
        pixelTexture.Apply();

        panelStyle = new GUIStyle(GUI.skin.box);
        panelStyle.normal.background = panelTexture;
        panelStyle.normal.textColor = Color.white;

        titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.fontSize = debugFontSize;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.normal.textColor = Color.cyan;

        textStyle = new GUIStyle(GUI.skin.label);
        textStyle.fontSize = debugFontSize;
        textStyle.normal.textColor = Color.white;
        textStyle.wordWrap = true;

        smallTextStyle = new GUIStyle(GUI.skin.label);
        smallTextStyle.fontSize = Mathf.Max(16, debugFontSize - 5);
        smallTextStyle.normal.textColor = Color.white;
        smallTextStyle.wordWrap = false;
    }
}
