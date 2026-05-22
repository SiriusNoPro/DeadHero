using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameDirector : MonoBehaviour
{
    public static GameDirector Instance { get; private set; }
    private const KeyCode TestModeToggleKey = KeyCode.N;
    private static int lastRunSeed;
    public int CollectedKeys => collectionHandler != null ? collectionHandler.numOfCollections : 0;

    [Header("Progression")]
    [SerializeField] private int totalKeys = 10;
    [SerializeField] private int requiredRedGems = 3;
    [SerializeField] private int requiredBlueGems = 3;
    [SerializeField] private int requiredStunGems = 3;
    [SerializeField] private bool spawnCollectiblesNearPlayerForTesting = false;

    [Header("Player Rewards")]
    [SerializeField] private float redGemSpeedMultiplier = 1.25f;
    [SerializeField] private float stunDurationSeconds = 5f;
    [SerializeField] private float keyScale = 0.65f;
    [SerializeField] private float collectibleScale = 1.35f;
    [SerializeField] private int collectibleSortingOrder = 20;

    [Header("Enemies")]
    [SerializeField] private float baseEnemySpeed = 1.1f;
    [SerializeField] private float enemySpeedPerKey = 0.07f;
    [SerializeField] private float maxEnemySpeedMultiplier = 1.7f;
    [SerializeField] private float sprintMultiplier = 2f;
    [SerializeField] private int initialEnemyMinDistanceFromPlayer = 12;
    [SerializeField] private int additionalEnemyMinDistanceFromPlayer = 10;

    private readonly List<EnemyAIController> activeEnemies = new List<EnemyAIController>();
    private readonly List<Vector3Int> usedEnemyCells = new List<Vector3Int>();
    private readonly List<SymmetricPair> pairCells = new List<SymmetricPair>();
    private readonly List<Vector3Int> axisCells = new List<Vector3Int>();
    private readonly List<Vector3Int> walkableCells = new List<Vector3Int>();
    private readonly Dictionary<GemType, GemQuestState> gemQuests = new Dictionary<GemType, GemQuestState>();
    private readonly List<Vector3Int> activeCollectibleCells = new List<Vector3Int>();

    private GridMaker navigation;
    private GameObject player;
    private PlayerMovement playerMovement;
    private PlayerTeleportAbility teleportAbility;
    private PlayerMechanics playerMechanics;
    private CollectionHandler collectionHandler;
    private GameObject enemyTemplate;
    private List<ItemHandler> sceneCollectibles;
    private ItemHandler keyItem;
    private DoorHandler[] doorHandlers;
    private LeverHandler[] leverHandlers;
    private EnemyVisualProfile[] enemyProfiles;
    private Sprite redGemSprite;
    private Sprite blueGemSprite;
    private Sprite stunGemSprite;
    private TextMeshProUGUI redGemCounterText;
    private TextMeshProUGUI blueGemCounterText;
    private TextMeshProUGUI gemCounterText;
    private TextMeshProUGUI teleportCooldownText;
    private TextMeshProUGUI stunTimerText;
    private TextMeshProUGUI testModeText;
    private float currentEnemySpeedMultiplier = 1f;
    private float stunRemainingTimer;
    private int currentProgressionStage;
    private bool playerSpawnedOnLeft;
    private Vector3Int lastPlayerCell = new Vector3Int(int.MinValue, int.MinValue, 0);
    private Vector3Int lastEnemyCell = new Vector3Int(int.MinValue, int.MinValue, 0);
    private Vector3Int lastKeyCell = new Vector3Int(int.MinValue, int.MinValue, 0);
    private bool suppressCollectionEvents;
    private GameDifficulty selectedDifficulty = GameDifficulty.Hard;
    private int activeLeverCount = int.MaxValue;
    private int[] enemySpawnStages = { 2, 3, 4, 5, 6, 7, 8, 9, 10 };
    private int[] enemySpawnTiers = { 0, 0, 0, 1, 0, 1, 2, 1, 2 };

    private struct SymmetricPair
    {
        public Vector3Int left;
        public Vector3Int right;
    }

    private class GemQuestState
    {
        public GemType type;
        public int required;
        public int collected;
        public bool completed;
        public ItemHandler item;
        public Vector3Int lastCell = new Vector3Int(int.MinValue, int.MinValue, 0);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetStaticState()
    {
        Instance = null;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureDirectorForLoadedScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.name == "MainGame" && Instance == null)
        {
            CreateDirector();
        }
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "MainGame" || Instance != null)
        {
            return;
        }

        CreateDirector();
    }

    private static void CreateDirector()
    {
        GameObject directorObject = new GameObject("GameDirector");
        Instance = directorObject.AddComponent<GameDirector>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    void OnDestroy()
    {
        if (collectionHandler != null)
        {
            collectionHandler.CollectionCountChanged -= HandleCollectionChanged;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    void Start()
    {
        if (!ResolveSceneReferences())
        {
            enabled = false;
            return;
        }

        InitializeRunSeed();
        LoadCollectibleSprites();
        ApplyDifficultyConfig();

        enemyProfiles = Resources.LoadAll<EnemyVisualProfile>("EnemyProfiles")
            .OrderBy(profile => profile.name)
            .ToArray();

        playerMovement.SetSprintMultiplier(sprintMultiplier);
        playerMovement.SetSprintUnlocked(false);
        playerMovement.SetSpeedMultiplier(1f);
        EnsureTeleportAbility();

        collectionHandler.CollectionCountChanged -= HandleCollectionChanged;
        collectionHandler.CollectionCountChanged += HandleCollectionChanged;
        collectionHandler.SetTotalKeys(totalKeys);

        suppressCollectionEvents = true;
        collectionHandler.ForceCollectionCount(0);
        suppressCollectionEvents = false;

        RandomizeRequiredKeys();
        ApplyDifficultyWorldRules();
        BuildSpawnPools();
        PositionInitialActors();
        PrepareCollectibles();
        EnsureGemCounterUi();
        RefreshGemCounterUi();
        RefreshTeleportCooldownUi();
        RefreshStunTimerUi();
        RefreshTestModeUi();
        SpawnInitialEnemy();
        SpawnCurrentKey();
        SpawnInitialGemQuests();

        Debug.Log("DeadHero progression initialized: "
            + GameDifficultySettings.GetDisplayName(selectedDifficulty)
            + " mode, "
            + totalKeys
            + " sequential keys, gem quests enabled.");
    }

    private void ApplyDifficultyConfig()
    {
        selectedDifficulty = GameDifficultySettings.Load();

        switch (selectedDifficulty)
        {
            case GameDifficulty.Easy:
                totalKeys = 5;
                requiredRedGems = 2;
                requiredBlueGems = 2;
                requiredStunGems = 1;
                baseEnemySpeed = 0.9f;
                enemySpeedPerKey = 0.045f;
                maxEnemySpeedMultiplier = 1.35f;
                initialEnemyMinDistanceFromPlayer = 10;
                additionalEnemyMinDistanceFromPlayer = 8;
                activeLeverCount = 0;
                enemySpawnStages = new[] { 2, 4 };
                enemySpawnTiers = new[] { 0, 0 };
                break;

            case GameDifficulty.Medium:
                totalKeys = 7;
                requiredRedGems = 2;
                requiredBlueGems = 2;
                requiredStunGems = 2;
                baseEnemySpeed = 1f;
                enemySpeedPerKey = 0.06f;
                maxEnemySpeedMultiplier = 1.55f;
                initialEnemyMinDistanceFromPlayer = 11;
                additionalEnemyMinDistanceFromPlayer = 9;
                activeLeverCount = 2;
                enemySpawnStages = new[] { 2, 4, 5, 7 };
                enemySpawnTiers = new[] { 0, 0, 1, 1 };
                break;

            case GameDifficulty.Hard:
            default:
                totalKeys = 10;
                requiredRedGems = 3;
                requiredBlueGems = 3;
                requiredStunGems = 3;
                baseEnemySpeed = 1.1f;
                enemySpeedPerKey = 0.07f;
                maxEnemySpeedMultiplier = 1.7f;
                initialEnemyMinDistanceFromPlayer = 12;
                additionalEnemyMinDistanceFromPlayer = 10;
                activeLeverCount = int.MaxValue;
                enemySpawnStages = new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10 };
                enemySpawnTiers = new[] { 0, 0, 0, 1, 0, 1, 2, 1, 2 };
                break;
        }
    }

    private void ApplyDifficultyWorldRules()
    {
        if (leverHandlers == null)
        {
            return;
        }

        LeverHandler[] orderedLevers = leverHandlers
            .Where(handler => handler != null)
            .OrderBy(handler => handler.name)
            .ToArray();

        for (int i = 0; i < orderedLevers.Length; i++)
        {
            if (i < activeLeverCount)
            {
                orderedLevers[i].EnableLever();
            }
            else
            {
                orderedLevers[i].OpenPathAndDisableLever();
            }
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(TestModeToggleKey))
        {
            ToggleTestMode();
        }

        if (stunRemainingTimer > 0f)
        {
            stunRemainingTimer = Mathf.Max(0f, stunRemainingTimer - Time.deltaTime);
        }

        RefreshTeleportCooldownUi();
        RefreshStunTimerUi();
        RefreshTestModeUi();
    }

    private void ToggleTestMode()
    {
        spawnCollectiblesNearPlayerForTesting = !spawnCollectiblesNearPlayerForTesting;
        RepositionActiveCollectibles();

        Debug.Log("DeadHero test mode "
            + (spawnCollectiblesNearPlayerForTesting ? "enabled" : "disabled")
            + " for "
            + GameDifficultySettings.GetDisplayName(selectedDifficulty)
            + " mode.");

        RefreshTestModeUi();
    }

    private void RepositionActiveCollectibles()
    {
        if (navigation == null || player == null || keyItem == null)
        {
            return;
        }

        SpawnCurrentKey();

        foreach (GemQuestState quest in gemQuests.Values)
        {
            SpawnNextGem(quest);
        }
    }

    private void InitializeRunSeed()
    {
        int seed = System.Environment.TickCount;
        if (seed == lastRunSeed)
        {
            seed += 7919;
        }

        lastRunSeed = seed;
        Random.InitState(seed);
    }

    private bool ResolveSceneReferences()
    {
        navigation = FindObjectOfType<GridMaker>();
        player = GameObject.FindGameObjectWithTag("Player");
        playerMovement = player != null ? player.GetComponent<PlayerMovement>() : null;
        playerMechanics = player != null ? player.GetComponent<PlayerMechanics>() : null;
        collectionHandler = player != null ? player.GetComponent<CollectionHandler>() : null;
        enemyTemplate = GameObject.Find("Enemy");
        sceneCollectibles = FindObjectsOfType<ItemHandler>(true)
            .OrderBy(item => item.name)
            .ToList();
        doorHandlers = FindObjectsOfType<DoorHandler>(true);
        leverHandlers = FindObjectsOfType<LeverHandler>(true);

        bool resolved = navigation != null
            && player != null
            && playerMovement != null
            && collectionHandler != null
            && enemyTemplate != null
            && sceneCollectibles.Count > 0;

        if (!resolved)
        {
            Debug.LogError("GameDirector setup failed. Required objects: GridMaker, Player with PlayerMovement/CollectionHandler, Enemy, and at least one ItemHandler.");
        }

        return resolved;
    }

    private void EnsureTeleportAbility()
    {
        teleportAbility = player.GetComponent<PlayerTeleportAbility>();
        if (teleportAbility == null)
        {
            teleportAbility = player.AddComponent<PlayerTeleportAbility>();
        }

        teleportAbility.Initialize(navigation, playerMovement);
        teleportAbility.SetUnlocked(false);
    }

    private void LoadCollectibleSprites()
    {
        redGemSprite = LoadSprite("GemIcons/RedGem");
        blueGemSprite = LoadSprite("GemIcons/BlueGem");
        stunGemSprite = LoadSprite("GemIcons/StunGem");
    }

    private Sprite LoadSprite(string resourcePath)
    {
        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite != null)
        {
            return sprite;
        }

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            return null;
        }

        return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 32f);
    }

    private void PrepareCollectibles()
    {
        foreach (GemQuestState existingQuest in gemQuests.Values)
        {
            if (existingQuest.item != null)
            {
                Destroy(existingQuest.item.gameObject);
            }
        }

        keyItem = sceneCollectibles[0];

        for (int i = 0; i < sceneCollectibles.Count; i++)
        {
            sceneCollectibles[i].gameObject.SetActive(false);
        }

        gemQuests.Clear();
        gemQuests.Add(GemType.RedSpeed, CreateGemQuest(GemType.RedSpeed, requiredRedGems, "RedGemQuest"));
        gemQuests.Add(GemType.BlueTeleport, CreateGemQuest(GemType.BlueTeleport, requiredBlueGems, "BlueGemQuest"));
        gemQuests.Add(GemType.Stun, CreateGemQuest(GemType.Stun, requiredStunGems, "StunGemQuest"));
    }

    private void EnsureGemCounterUi()
    {
        if (collectionHandler == null || collectionHandler.textMesh == null)
        {
            return;
        }

        Transform parent = collectionHandler.textMesh.transform.parent;
        DisableLegacyGemCounter(parent, "RedGemCounterText");
        DisableLegacyGemCounter(parent, "BlueGemCounterText");
        gemCounterText = EnsureUiText(parent, "GemCounterText", new Vector2(16f, -16f), new Color(1f, 1f, 1f, 1f), TextAlignmentOptions.Left);
        teleportCooldownText = EnsureUiText(parent, "TeleportCooldownText", new Vector2(-16f, -16f), new Color(0.35f, 0.65f, 1f, 1f), TextAlignmentOptions.Right);
        stunTimerText = EnsureUiText(parent, "StunTimerText", new Vector2(-16f, -44f), new Color(0.45f, 0.75f, 1f, 1f), TextAlignmentOptions.Right);
        testModeText = EnsureUiText(parent, "TestModeText", new Vector2(-16f, -72f), new Color(1f, 0.78f, 0.22f, 1f), TextAlignmentOptions.Right);
    }

    private void DisableLegacyGemCounter(Transform parent, string objectName)
    {
        Transform existing = parent.Find(objectName);
        if (existing != null)
        {
            existing.gameObject.SetActive(false);
        }
    }

    private TextMeshProUGUI EnsureUiText(Transform parent, string objectName, Vector2 anchoredPosition, Color color, TextAlignmentOptions alignment)
    {
        Transform existing = parent.Find(objectName);
        TextMeshProUGUI text = existing != null
            ? existing.GetComponent<TextMeshProUGUI>()
            : null;

        if (text == null)
        {
            GameObject textObject = new GameObject(objectName);
            textObject.transform.SetParent(parent, false);
            text = textObject.AddComponent<TextMeshProUGUI>();
        }

        text.font = collectionHandler.textMesh.font;
        text.fontSize = collectionHandler.textMesh.fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.enableWordWrapping = false;

        RectTransform rectTransform = text.GetComponent<RectTransform>();
        bool rightAligned = alignment == TextAlignmentOptions.Right;
        rectTransform.anchorMin = rightAligned ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        rectTransform.anchorMax = rightAligned ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        rectTransform.pivot = rightAligned ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        rectTransform.anchoredPosition = anchoredPosition;
        rectTransform.sizeDelta = objectName == "GemCounterText"
            ? new Vector2(320f, 48f)
            : new Vector2(260f, 28f);

        return text;
    }

    private void RefreshGemCounterUi()
    {
        if (gemCounterText == null)
        {
            EnsureGemCounterUi();
        }

        if (gemCounterText != null
            && gemQuests.TryGetValue(GemType.RedSpeed, out GemQuestState redQuest)
            && gemQuests.TryGetValue(GemType.BlueTeleport, out GemQuestState blueQuest))
        {
            gemCounterText.SetText("Red(Speed): "
                + redQuest.collected + "/" + redQuest.required
                + "\nBlue(Teleport): "
                + blueQuest.collected + "/" + blueQuest.required);
        }
    }

    private void RefreshTeleportCooldownUi()
    {
        if (teleportCooldownText == null)
        {
            EnsureGemCounterUi();
        }

        if (teleportCooldownText == null || teleportAbility == null)
        {
            return;
        }

        if (!teleportAbility.IsUnlocked)
        {
            teleportCooldownText.gameObject.SetActive(false);
            return;
        }

        teleportCooldownText.gameObject.SetActive(true);
        float remaining = teleportAbility.CooldownRemaining;
        teleportCooldownText.color = remaining > 0f
            ? new Color(0.45f, 0.75f, 1f, 0.85f)
            : new Color(0.35f, 1f, 0.55f, 1f);
        teleportCooldownText.SetText(remaining > 0f
            ? "Teleport(Q): " + remaining.ToString("0.0") + "s"
            : "Teleport(Q): Ready");
    }

    private void RefreshStunTimerUi()
    {
        if (stunTimerText == null)
        {
            EnsureGemCounterUi();
        }

        if (stunTimerText == null)
        {
            return;
        }

        if (stunRemainingTimer <= 0f)
        {
            stunTimerText.gameObject.SetActive(false);
            return;
        }

        stunTimerText.gameObject.SetActive(true);
        stunTimerText.color = new Color(0.45f, 0.75f, 1f, 1f);
        stunTimerText.SetText("Stun: " + stunRemainingTimer.ToString("0.0") + "s");
    }

    private void RefreshTestModeUi()
    {
        if (testModeText == null)
        {
            EnsureGemCounterUi();
        }

        if (testModeText == null)
        {
            return;
        }

        testModeText.gameObject.SetActive(spawnCollectiblesNearPlayerForTesting);
        if (spawnCollectiblesNearPlayerForTesting)
        {
            testModeText.SetText("TEST MODE ON (N)");
        }
    }

    private GemQuestState CreateGemQuest(GemType type, int required, string objectName)
    {
        ItemHandler item = Instantiate(keyItem, keyItem.transform.parent);
        item.name = objectName;
        item.ConfigureCollectible(CollectibleKind.Gem, type);
        item.gameObject.SetActive(false);

        return new GemQuestState
        {
            type = type,
            required = Mathf.Max(1, required),
            item = item
        };
    }

    private void BuildSpawnPools()
    {
        pairCells.Clear();
        axisCells.Clear();
        walkableCells.Clear();

        walkableCells.AddRange(navigation.GetWalkableCells());
        HashSet<Vector3Int> walkableLookup = new HashSet<Vector3Int>(walkableCells);
        int mirrorSum = navigation.Bounds.xMin + navigation.Bounds.xMax - 1;
        HashSet<string> seenPairs = new HashSet<string>();

        foreach (Vector3Int cell in walkableCells)
        {
            Vector3Int mirror = new Vector3Int(mirrorSum - cell.x, cell.y, 0);
            if (!walkableLookup.Contains(mirror))
            {
                continue;
            }

            if (cell == mirror)
            {
                axisCells.Add(cell);
                continue;
            }

            Vector3Int left = cell.x < mirror.x ? cell : mirror;
            Vector3Int right = cell.x < mirror.x ? mirror : cell;
            string key = left.x + ":" + left.y + "|" + right.x + ":" + right.y;
            if (seenPairs.Add(key))
            {
                pairCells.Add(new SymmetricPair { left = left, right = right });
            }
        }
    }

    private void RandomizeRequiredKeys()
    {
        DoorHandler[] orderedDoors = doorHandlers == null
            ? new DoorHandler[0]
            : doorHandlers
                .Where(handler => handler != null && !handler.AlwaysRequireAllKeys)
                .OrderBy(handler => handler.name)
                .ToArray();

        LeverHandler[] orderedLevers = leverHandlers == null
            ? new LeverHandler[0]
            : leverHandlers
                .Where(handler => handler != null)
                .OrderBy(handler => handler.name)
                .ToArray();

        int sharedCount = Mathf.Min(orderedDoors.Length, orderedLevers.Length);
        for (int i = 0; i < sharedCount; i++)
        {
            int requiredKeys = Random.Range(1, totalKeys + 1);
            orderedDoors[i].SetRequiredKeys(requiredKeys);
            orderedDoors[i].gameObject.SetActive(true);
            orderedLevers[i].SetRequiredKeys(requiredKeys);
        }

        for (int i = sharedCount; i < orderedDoors.Length; i++)
        {
            orderedDoors[i].SetRequiredKeys(Random.Range(1, totalKeys + 1));
            orderedDoors[i].gameObject.SetActive(true);
        }

        for (int i = sharedCount; i < orderedLevers.Length; i++)
        {
            orderedLevers[i].SetRequiredKeys(Random.Range(1, totalKeys + 1));
        }
    }

    private void PositionInitialActors()
    {
        usedEnemyCells.Clear();

        if (pairCells.Count == 0)
        {
            return;
        }

        Vector3Int playerCell = lastPlayerCell;
        Vector3Int enemyCell = lastEnemyCell;
        int safety = 0;
        bool foundSafePair = false;
        while (!foundSafePair && safety < 80)
        {
            int pairIndex = Random.Range(0, pairCells.Count);
            SymmetricPair pair = pairCells[pairIndex];
            playerSpawnedOnLeft = Random.value > 0.5f;

            playerCell = playerSpawnedOnLeft ? pair.left : pair.right;
            enemyCell = playerSpawnedOnLeft ? pair.right : pair.left;
            int distance = GetCellDistance(playerCell, enemyCell);
            foundSafePair = distance >= initialEnemyMinDistanceFromPlayer
                && (playerCell != lastPlayerCell || enemyCell != lastEnemyCell);
            safety++;
        }

        if (!foundSafePair)
        {
            SelectFarthestInitialPair(out playerCell, out enemyCell);
        }

        player.transform.position = navigation.CellToWorldCenter(playerCell);
        enemyTemplate.transform.position = navigation.CellToWorldCenter(enemyCell);
        usedEnemyCells.Add(enemyCell);
        lastPlayerCell = playerCell;
        lastEnemyCell = enemyCell;
    }

    private void SelectFarthestInitialPair(out Vector3Int playerCell, out Vector3Int enemyCell)
    {
        playerCell = walkableCells.Count > 0 ? walkableCells[0] : Vector3Int.zero;
        enemyCell = playerCell;
        int bestDistance = -1;

        for (int i = 0; i < pairCells.Count; i++)
        {
            SymmetricPair pair = pairCells[i];
            int distance = GetCellDistance(pair.left, pair.right);
            if (distance > bestDistance)
            {
                bestDistance = distance;
                playerSpawnedOnLeft = Random.value > 0.5f;
                playerCell = playerSpawnedOnLeft ? pair.left : pair.right;
                enemyCell = playerSpawnedOnLeft ? pair.right : pair.left;
            }
        }
    }

    private void SpawnInitialEnemy()
    {
        activeEnemies.Clear();
        SetupEnemy(enemyTemplate, GetProfile(0), 0);
    }

    private void SpawnCurrentKey()
    {
        if (collectionHandler.numOfCollections >= totalKeys)
        {
            keyItem.gameObject.SetActive(false);
            return;
        }

        activeCollectibleCells.Remove(lastKeyCell);
        Vector3Int keyCell = ChooseCollectibleCell(lastKeyCell);
        lastKeyCell = keyCell;
        SetupCollectibleItem(keyItem, keyCell, CollectibleKind.Key, GemType.RedSpeed, null);
    }

    private void SpawnInitialGemQuests()
    {
        foreach (GemQuestState quest in gemQuests.Values)
        {
            SpawnNextGem(quest);
        }
    }

    private void SpawnNextGem(GemQuestState quest)
    {
        if (quest.completed || quest.collected >= quest.required)
        {
            quest.item.gameObject.SetActive(false);
            return;
        }

        activeCollectibleCells.Remove(quest.lastCell);
        Vector3Int cell = ChooseCollectibleCell(quest.lastCell);
        quest.lastCell = cell;

        SetupCollectibleItem(quest.item, cell, CollectibleKind.Gem, quest.type, GetGemSprite(quest.type));
    }

    private Sprite GetGemSprite(GemType type)
    {
        switch (type)
        {
            case GemType.RedSpeed:
                return redGemSprite;
            case GemType.BlueTeleport:
                return blueGemSprite;
            case GemType.Stun:
                return stunGemSprite;
            default:
                return null;
        }
    }

    private void SetupCollectibleItem(ItemHandler itemHandler, Vector3Int cell, CollectibleKind kind, GemType gemType, Sprite sprite)
    {
        itemHandler.transform.position = navigation.CellToWorldCenter(cell);
        float scale = kind == CollectibleKind.Key ? keyScale : collectibleScale;
        itemHandler.transform.localScale = Vector3.one * scale;
        itemHandler.Initialize(player, collectionHandler);
        itemHandler.ConfigureCollectible(kind, gemType);

        SpriteRenderer spriteRenderer = itemHandler.GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            spriteRenderer = itemHandler.gameObject.AddComponent<SpriteRenderer>();
        }

        if (spriteRenderer != null && sprite != null)
        {
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = collectibleSortingOrder;
            spriteRenderer.color = Color.white;
        }

        CollectibleVisualPulse pulse = itemHandler.GetComponent<CollectibleVisualPulse>();
        if (pulse == null)
        {
            pulse = itemHandler.gameObject.AddComponent<CollectibleVisualPulse>();
        }
        pulse.enabled = true;

        itemHandler.SetCollectedState(false);
        activeCollectibleCells.Add(cell);
        HideGemProgressLabel(itemHandler);

        Debug.Log(kind == CollectibleKind.Key
            ? "Spawned key at cell " + cell
            : "Spawned " + gemType + " gem at cell " + cell);
    }

    private void HideGemProgressLabel(ItemHandler itemHandler)
    {
        Transform existing = itemHandler.transform.Find("GemProgressLabel");
        if (existing != null)
        {
            existing.gameObject.SetActive(false);
        }
    }

    private Vector3Int ChooseCollectibleCell(Vector3Int previousCell)
    {
        Vector3Int playerCell = navigation.WorldToCell(player.transform.position);
        HashSet<Vector3Int> blocked = new HashSet<Vector3Int>(activeCollectibleCells);
        blocked.Add(playerCell);

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if (activeEnemies[i] != null)
            {
                blocked.Add(navigation.WorldToCell(activeEnemies[i].transform.position));
            }
        }

        if (spawnCollectiblesNearPlayerForTesting)
        {
            return ChooseNearestCollectibleCell(playerCell, previousCell, blocked);
        }

        List<Vector3Int> candidates = new List<Vector3Int>();
        for (int i = 0; i < walkableCells.Count; i++)
        {
            if (!blocked.Contains(walkableCells[i]))
            {
                candidates.Add(walkableCells[i]);
            }
        }

        if (previousCell.x != int.MinValue && candidates.Count > 1)
        {
            candidates.Remove(previousCell);
        }

        if (candidates.Count == 0)
        {
            return playerCell;
        }

        return candidates[Random.Range(0, candidates.Count)];
    }

    private Vector3Int ChooseNearestCollectibleCell(Vector3Int playerCell, Vector3Int previousCell, HashSet<Vector3Int> blocked)
    {
        Vector3Int bestCell = playerCell;
        int bestDistance = int.MaxValue;

        for (int i = 0; i < walkableCells.Count; i++)
        {
            Vector3Int candidate = walkableCells[i];
            if (blocked.Contains(candidate))
            {
                continue;
            }

            if (previousCell.x != int.MinValue && candidate == previousCell && walkableCells.Count > 1)
            {
                continue;
            }

            int distance = GetCellDistance(candidate, playerCell);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestCell = candidate;
            }
        }

        return bestCell;
    }

    private float GetClosestEnemyCellDistance(Vector3Int cell)
    {
        float bestDistance = 999f;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if (activeEnemies[i] == null)
            {
                continue;
            }

            Vector3Int enemyCell = navigation.WorldToCell(activeEnemies[i].transform.position);
            float distance = Mathf.Abs(cell.x - enemyCell.x) + Mathf.Abs(cell.y - enemyCell.y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
            }
        }

        return bestDistance;
    }

    public void HandleCollectibleCollected(ItemHandler item)
    {
        if (item.CollectibleKind == CollectibleKind.Key)
        {
            item.SetCollectedState(true);
            collectionHandler.RegisterCollection();
            return;
        }

        HandleGemCollected(item);
    }

    private void HandleGemCollected(ItemHandler item)
    {
        if (!gemQuests.TryGetValue(item.GemType, out GemQuestState quest) || quest.completed)
        {
            item.SetCollectedState(true);
            return;
        }

        item.SetCollectedState(true);
        quest.collected += 1;
        RefreshGemCounterUi();

        if (quest.type == GemType.Stun)
        {
            StunAllEnemies(stunDurationSeconds);
            stunRemainingTimer = stunDurationSeconds;
            RefreshStunTimerUi();
        }

        if (quest.collected >= quest.required)
        {
            CompleteGemQuest(quest);
            return;
        }

        SpawnNextGem(quest);
    }

    private void CompleteGemQuest(GemQuestState quest)
    {
        quest.completed = true;
        quest.item.gameObject.SetActive(false);
        activeCollectibleCells.Remove(quest.lastCell);
        RefreshGemCounterUi();

        switch (quest.type)
        {
            case GemType.RedSpeed:
                playerMovement.SetSpeedMultiplier(redGemSpeedMultiplier);
                playerMovement.SetSprintUnlocked(true);
                break;
            case GemType.BlueTeleport:
                teleportAbility.SetUnlocked(true);
                break;
            case GemType.Stun:
                break;
        }
    }

    private void HandleCollectionChanged(int collectedKeys)
    {
        if (suppressCollectionEvents)
        {
            return;
        }

        if (collectedKeys > currentProgressionStage)
        {
            for (int stage = currentProgressionStage + 1; stage <= collectedKeys; stage++)
            {
                ApplyStage(stage);
            }

            currentProgressionStage = collectedKeys;
        }

        SpawnCurrentKey();
    }

    private void ApplyStage(int stage)
    {
        UpdateEnemySpeedForKeyProgress(stage);

        for (int i = 0; i < enemySpawnStages.Length && i < enemySpawnTiers.Length; i++)
        {
            if (enemySpawnStages[i] == stage)
            {
                int tier = enemySpawnTiers[i];
                SpawnAdditionalEnemy(GetProfile(tier), tier);
            }
        }
    }

    private void UpdateEnemySpeedForKeyProgress(int collectedKeys)
    {
        currentEnemySpeedMultiplier = Mathf.Min(
            maxEnemySpeedMultiplier,
            1f + collectedKeys * enemySpeedPerKey);
        ApplySpeedMultiplierToAll();
    }

    private void ApplySpeedMultiplierToAll()
    {
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if (activeEnemies[i] != null)
            {
                activeEnemies[i].SetSpeedMultiplier(currentEnemySpeedMultiplier);
            }
        }
    }

    private void StunAllEnemies(float duration)
    {
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if (activeEnemies[i] != null)
            {
                activeEnemies[i].Stun(duration);
            }
        }
    }

    private void SpawnAdditionalEnemy(EnemyVisualProfile profile, int behaviorTier)
    {
        Vector3Int spawnCell = GetNextEnemySpawnCell(behaviorTier);
        GameObject spawnedEnemy = Instantiate(enemyTemplate, navigation.CellToWorldCenter(spawnCell), Quaternion.identity);
        spawnedEnemy.name = "Enemy_" + activeEnemies.Count;
        usedEnemyCells.Add(spawnCell);
        SetupEnemy(spawnedEnemy, profile, behaviorTier);
    }

    private Vector3Int GetNextEnemySpawnCell(int behaviorTier)
    {
        Vector3Int playerCell = navigation.WorldToCell(player.transform.position);
        if (behaviorTier == 1 && TryGetNearEnemySpawnCell(playerCell, out Vector3Int nearCell))
        {
            return nearCell;
        }

        return GetDefaultEnemySpawnCell(playerCell);
    }

    private Vector3Int GetDefaultEnemySpawnCell(Vector3Int playerCell)
    {
        List<Vector3Int> candidates = walkableCells
            .Where(cell => playerSpawnedOnLeft ? cell.x > playerCell.x : cell.x < playerCell.x)
            .Where(cell => !usedEnemyCells.Contains(cell))
            .Where(cell => cell != playerCell)
            .Where(cell => GetCellDistance(cell, playerCell) >= additionalEnemyMinDistanceFromPlayer)
            .ToList();

        if (candidates.Count == 0)
        {
            return GetFarthestEnemySpawnCell(playerCell);
        }

        return candidates[Random.Range(0, candidates.Count)];
    }

    private bool TryGetNearEnemySpawnCell(Vector3Int playerCell, out Vector3Int spawnCell)
    {
        const int minNearDistance = 4;
        const int maxNearDistance = 8;
        List<Vector3Int> candidates = walkableCells
            .Where(cell => !usedEnemyCells.Contains(cell))
            .Where(cell => cell != playerCell)
            .Where(cell =>
            {
                int distance = GetCellDistance(cell, playerCell);
                return distance >= minNearDistance && distance <= maxNearDistance;
            })
            .ToList();

        if (candidates.Count == 0)
        {
            spawnCell = Vector3Int.zero;
            return false;
        }

        spawnCell = candidates[Random.Range(0, candidates.Count)];
        return true;
    }

    private Vector3Int GetFarthestEnemySpawnCell(Vector3Int playerCell)
    {
        Vector3Int bestCell = navigation.WorldToCell(enemyTemplate.transform.position);
        int bestDistance = -1;

        for (int i = 0; i < walkableCells.Count; i++)
        {
            Vector3Int candidate = walkableCells[i];
            if (candidate == playerCell || usedEnemyCells.Contains(candidate))
            {
                continue;
            }

            int distance = GetCellDistance(candidate, playerCell);
            if (distance > bestDistance)
            {
                bestDistance = distance;
                bestCell = candidate;
            }
        }

        return bestCell;
    }

    private int GetCellDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private void SetupEnemy(GameObject enemyObject, EnemyVisualProfile profile, int behaviorTier)
    {
        EnemyVisualController visualController = enemyObject.GetComponent<EnemyVisualController>();
        if (visualController == null)
        {
            visualController = enemyObject.AddComponent<EnemyVisualController>();
        }

        visualController.ApplyProfile(profile);
        visualController.SetMaxReferenceSpeed(baseEnemySpeed * 2f);

        EnemyAIController aiController = enemyObject.GetComponent<EnemyAIController>();
        if (aiController == null)
        {
            aiController = enemyObject.AddComponent<EnemyAIController>();
        }

        aiController.Initialize(navigation, player.transform, visualController, baseEnemySpeed, currentEnemySpeedMultiplier);
        aiController.ConfigureBehaviorTier(behaviorTier);
        aiController.SetFreezeWhenLookedAt(true);

        if (enemyObject.GetComponent<AIDebugPresenter>() == null)
        {
            enemyObject.AddComponent<AIDebugPresenter>();
        }

        activeEnemies.Add(aiController);
    }

    private EnemyVisualProfile GetProfile(int index)
    {
        if (enemyProfiles == null || enemyProfiles.Length == 0)
        {
            return null;
        }

        return enemyProfiles[Mathf.Clamp(index, 0, enemyProfiles.Length - 1)];
    }

    public bool TryGetClosestEnemyPosition(Vector3 origin, out Vector3 enemyPosition)
    {
        float bestDistance = float.MaxValue;
        enemyPosition = Vector3.zero;
        bool found = false;

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            if (activeEnemies[i] == null)
            {
                continue;
            }

            float distance = Vector3.Distance(origin, activeEnemies[i].transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                enemyPosition = activeEnemies[i].transform.position;
                found = true;
            }
        }

        return found;
    }

    public void TriggerEndGamePressure(Vector3 spawnPosition)
    {
        collectionHandler.ForceCollectionCount(totalKeys);

        if (activeEnemies.Count > 0)
        {
            activeEnemies[0].transform.position = spawnPosition;
        }
    }

    public void ResetRun()
    {
        InitializeRunSeed();
        ApplyDifficultyConfig();

        currentEnemySpeedMultiplier = 1f;
        stunRemainingTimer = 0f;
        currentProgressionStage = 0;
        usedEnemyCells.Clear();
        activeCollectibleCells.Clear();
        lastKeyCell = new Vector3Int(int.MinValue, int.MinValue, 0);

        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            if (activeEnemies[i] == null)
            {
                activeEnemies.RemoveAt(i);
                continue;
            }

            if (activeEnemies[i].gameObject != enemyTemplate)
            {
                Destroy(activeEnemies[i].gameObject);
            }
        }

        activeEnemies.Clear();

        if (playerMechanics != null)
        {
            playerMechanics.endTriggerActive = false;
            if (playerMechanics.gameOverScreen != null)
            {
                playerMechanics.gameOverScreen.SetActive(false);
            }
            if (playerMechanics.endScreen != null)
            {
                playerMechanics.endScreen.SetActive(false);
            }
        }

        if (doorHandlers != null)
        {
            for (int i = 0; i < doorHandlers.Length; i++)
            {
                if (doorHandlers[i] != null)
                {
                    doorHandlers[i].gameObject.SetActive(true);
                }
            }
        }

        if (leverHandlers != null)
        {
            for (int i = 0; i < leverHandlers.Length; i++)
            {
                if (leverHandlers[i] != null)
                {
                    leverHandlers[i].ResetLeverState();
                }
            }
        }

        playerMovement.SetSpeedMultiplier(1f);
        playerMovement.SetSprintUnlocked(false);
        teleportAbility.SetUnlocked(false);
        collectionHandler.SetTotalKeys(totalKeys);

        suppressCollectionEvents = true;
        collectionHandler.ForceCollectionCount(0);
        suppressCollectionEvents = false;

        RandomizeRequiredKeys();
        ApplyDifficultyWorldRules();
        BuildSpawnPools();
        PositionInitialActors();
        PrepareCollectibles();
        EnsureGemCounterUi();
        RefreshGemCounterUi();
        RefreshTeleportCooldownUi();
        RefreshStunTimerUi();
        RefreshTestModeUi();
        SpawnInitialEnemy();
        SpawnCurrentKey();
        SpawnInitialGemQuests();

        Rigidbody2D playerBody = player != null ? player.GetComponent<Rigidbody2D>() : null;
        if (playerBody != null)
        {
            playerBody.velocity = Vector2.zero;
            playerBody.angularVelocity = 0f;
        }
    }
}
