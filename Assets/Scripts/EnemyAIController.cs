using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using Random = UnityEngine.Random;

public class EnemyAIController : MonoBehaviour
{
    private enum EnemyState
    {
        Patrol,
        Suspicious,
        Chase,
        Search,
        Return,
        Stunned
    }

    [Header("References")]
    [SerializeField] private GridMaker navigation;
    [SerializeField] private Transform playerTarget;
    [SerializeField] private EnemyVisualController visualController;

    [Header("Movement")]
    [SerializeField] private float baseSpeed = 1.4f;
    [SerializeField] private float speedMultiplier = 1f;
    [SerializeField] private float repathInterval = 0.25f;
    [SerializeField] private float patrolSpeedMultiplier = 0.65f;
    [SerializeField] private float suspiciousSpeedMultiplier = 0.8f;

    [Header("Awareness")]
    [SerializeField] private float visionRange = 7f;
    [SerializeField] private float visionHalfAngle = 55f;
    [SerializeField] private float sprintHearingRange = 6f;

    [Header("Player Gaze Counter")]
    [SerializeField] private bool freezeWhenLookedAt = true;
    [SerializeField] private float playerLookFreezeRange = 11f;
    [SerializeField] private float playerLookFreezeHalfAngle = 22f;

    [Header("Behavior Timing")]
    [SerializeField] private float chaseMemorySeconds = 1.4f;
    [SerializeField] private float searchDurationSeconds = 4f;
    [SerializeField] private int searchRadiusCells = 4;
    [SerializeField] private float huntRepositionInterval = 5f;
    [SerializeField] private int huntRepositionMinDistance = 6;
    [SerializeField] private int huntRepositionMaxDistance = 12;

    [Header("Wraith Tier")]
    [SerializeField] private int behaviorTier;
    [SerializeField] private bool teleportEnabled;
    [SerializeField] private int teleportUnlockKeyCount = 6;
    [SerializeField] private float teleportCooldownSeconds = 8f;
    [SerializeField] private float teleportWarningSeconds = 0.75f;
    [SerializeField] private int teleportMinDistanceFromPlayer = 4;
    [SerializeField] private int teleportMaxDistanceFromPlayer = 8;
    [SerializeField] private int teleportSearchRadiusCells = 8;
    [SerializeField] private float teleportBlinkSpeed = 14f;
    [SerializeField] private float teleportPulseScale = 1.14f;
    [SerializeField] private float teleportAfterimageDuration = 0.35f;
    [SerializeField] private string debugState;

    private readonly List<Vector3> waypoints = new List<Vector3>();
    private readonly List<Vector3Int> cachedWalkableCells = new List<Vector3Int>();
    private readonly List<SpriteRenderer> spriteRenderers = new List<SpriteRenderer>();
    private PlayerMovement playerMovement;
    private EnemyState currentState = EnemyState.Patrol;
    private EnemyState stateBeforeStun = EnemyState.Patrol;
    private Vector3 currentDestination;
    private Vector3 lastKnownPlayerPosition;
    private Vector2 lastMoveDirection = Vector2.right;
    private int waypointIndex;
    private float repathTimer;
    private float stunTimer;
    private float lostSightTimer;
    private float searchTimer;
    private float huntRepositionTimer;
    private float teleportCooldownTimer;
    private float teleportWarningTimer;
    private bool teleportPending;
    private Vector3 pendingTeleportPosition;
    private Color[] originalSpriteColors;
    private Vector3 originalLocalScale;
    private bool hasPathToDestination;
    private BehaviorNode behaviorTree;
    private string activeBehaviorBranch = "Boot";
    private readonly List<Vector3> playerPreviewPath = new List<Vector3>();
    private int playerPreviewExpandedNodes;
    private int playerPreviewPathLength;
    private float playerPreviewCalculationMs;
    private bool playerPreviewHasPath;

    public string DebugState => debugState;
    public string ActiveBehaviorBranch => activeBehaviorBranch;
    public Vector3 CurrentDestination => currentDestination;
    public bool HasPathToDestination => hasPathToDestination;
    public int CurrentWaypointIndex => waypointIndex;
    public int CurrentWaypointCount => waypoints.Count;
    public IReadOnlyList<Vector3> CurrentWaypoints => waypoints;
    public IReadOnlyList<Vector3> PlayerPreviewPath => playerPreviewPath;
    public bool PlayerPreviewHasPath => playerPreviewHasPath;
    public int PlayerPreviewPathLength => playerPreviewPathLength;
    public int PlayerPreviewExpandedNodes => playerPreviewExpandedNodes;
    public float PlayerPreviewCalculationMs => playerPreviewCalculationMs;
    public int BehaviorTier => behaviorTier;
    public string AlgorithmLabel
    {
        get
        {
            if (behaviorTier <= 0)
            {
                return "Wraith 1: A* chase";
            }

            if (behaviorTier == 1)
            {
                return "Wraith 2: Behavior Tree";
            }

            return "Wraith 3: A* + Behavior Tree + Teleport";
        }
    }
    public GridMaker Navigation => navigation;

    private enum BehaviorStatus
    {
        Success,
        Failure,
        Running
    }

    private abstract class BehaviorNode
    {
        public abstract BehaviorStatus Tick();
    }

    private class SelectorNode : BehaviorNode
    {
        private readonly List<BehaviorNode> children;

        public SelectorNode(params BehaviorNode[] children)
        {
            this.children = new List<BehaviorNode>(children);
        }

        public override BehaviorStatus Tick()
        {
            for (int i = 0; i < children.Count; i++)
            {
                BehaviorStatus status = children[i].Tick();
                if (status != BehaviorStatus.Failure)
                {
                    return status;
                }
            }

            return BehaviorStatus.Failure;
        }
    }

    private class SequenceNode : BehaviorNode
    {
        private readonly List<BehaviorNode> children;

        public SequenceNode(params BehaviorNode[] children)
        {
            this.children = new List<BehaviorNode>(children);
        }

        public override BehaviorStatus Tick()
        {
            for (int i = 0; i < children.Count; i++)
            {
                BehaviorStatus status = children[i].Tick();
                if (status != BehaviorStatus.Success)
                {
                    return status;
                }
            }

            return BehaviorStatus.Success;
        }
    }

    private class ConditionNode : BehaviorNode
    {
        private readonly Func<bool> condition;

        public ConditionNode(Func<bool> condition)
        {
            this.condition = condition;
        }

        public override BehaviorStatus Tick()
        {
            return condition() ? BehaviorStatus.Success : BehaviorStatus.Failure;
        }
    }

    private class ActionNode : BehaviorNode
    {
        private readonly Func<BehaviorStatus> action;

        public ActionNode(Func<BehaviorStatus> action)
        {
            this.action = action;
        }

        public override BehaviorStatus Tick()
        {
            return action();
        }
    }

    void Awake()
    {
        if (visualController == null)
        {
            visualController = GetComponent<EnemyVisualController>();
        }

        originalLocalScale = transform.localScale;
        CacheSpriteRenderers();
    }

    public void Initialize(GridMaker gridMaker, Transform playerTransform, EnemyVisualController visuals, float enemyBaseSpeed, float currentSpeedMultiplier)
    {
        navigation = gridMaker;
        playerTarget = playerTransform;
        playerMovement = playerTransform != null ? playerTransform.GetComponent<PlayerMovement>() : null;
        visualController = visuals;
        baseSpeed = enemyBaseSpeed;
        speedMultiplier = currentSpeedMultiplier;
        lastKnownPlayerPosition = playerTarget != null ? playerTarget.position : transform.position;
        repathTimer = 0f;
        stunTimer = 0f;
        lostSightTimer = 0f;
        searchTimer = 0f;
        huntRepositionTimer = Random.Range(1.5f, huntRepositionInterval);
        CacheWalkableCells();
        currentState = EnemyState.Return;
        ChangeState(EnemyState.Patrol);
        BuildBehaviorTree();
    }

    public void ConfigureBehaviorTier(int tier)
    {
        behaviorTier = Mathf.Clamp(tier, 0, 2);
        teleportEnabled = behaviorTier >= 2;

        if (behaviorTier == 1)
        {
            visionRange = Mathf.Max(visionRange, 8.5f);
            visionHalfAngle = Mathf.Max(visionHalfAngle, 65f);
            sprintHearingRange = Mathf.Max(sprintHearingRange, 8f);
            chaseMemorySeconds = Mathf.Max(chaseMemorySeconds, 1.8f);
            patrolSpeedMultiplier = Mathf.Max(patrolSpeedMultiplier, 0.78f);
        }
        else if (behaviorTier >= 2)
        {
            visionRange = Mathf.Max(visionRange, 9f);
            visionHalfAngle = Mathf.Max(visionHalfAngle, 75f);
            sprintHearingRange = Mathf.Max(sprintHearingRange, 9f);
            chaseMemorySeconds = Mathf.Max(chaseMemorySeconds, 2f);
            patrolSpeedMultiplier = Mathf.Max(patrolSpeedMultiplier, 0.85f);
        }

        if (navigation != null && playerTarget != null)
        {
            BuildBehaviorTree();
        }
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Max(0.1f, multiplier);
    }

    public void SetFreezeWhenLookedAt(bool enabled)
    {
        freezeWhenLookedAt = enabled;
    }

    public float GetCurrentSpeed()
    {
        return baseSpeed * speedMultiplier;
    }

    private float GetMovementSpeed(float stateMultiplier)
    {
        return GetCurrentSpeed() * stateMultiplier;
    }

    void Update()
    {
        if (navigation == null || playerTarget == null)
        {
            return;
        }

        TickTeleportTimers();
        ComputeAStarPreviewToPlayer();

        if (behaviorTier <= 0)
        {
            TickAStarOnlyChase();
            return;
        }

        if (behaviorTree == null)
        {
            BuildBehaviorTree();
        }

        behaviorTree.Tick();
    }

    private void TickAStarOnlyChase()
    {
        if (IsStunned())
        {
            activeBehaviorBranch = "A* Only > Stunned";
            TickStunned();
            return;
        }

        if (ShouldFreezeWhenWatchedByPlayer())
        {
            activeBehaviorBranch = "A* Only > WatchedByPlayer > Freeze";
            DoFreezeWhenWatched();
            return;
        }

        activeBehaviorBranch = "A* Only > Chase Player";
        debugState = "A* Chase";
        RepathTo(playerTarget.position);
        MoveAlongPath(GetMovementSpeed(1f));
    }

    private void ComputeAStarPreviewToPlayer()
    {
        playerPreviewPath.Clear();
        playerPreviewHasPath = false;
        playerPreviewPathLength = 0;
        playerPreviewExpandedNodes = 0;
        playerPreviewCalculationMs = 0f;

        if (navigation == null || playerTarget == null)
        {
            return;
        }

        playerPreviewPath.AddRange(navigation.BuildPathToTarget(transform.position, playerTarget.position));
        playerPreviewHasPath = playerPreviewPath.Count > 0;
        playerPreviewPathLength = navigation.LastPathLength;
        playerPreviewExpandedNodes = navigation.LastExpandedNodes;
        playerPreviewCalculationMs = navigation.LastPathCalculationMs;
    }

    private void BuildBehaviorTree()
    {
        behaviorTree = new SelectorNode(
            new SequenceNode(
                new ConditionNode(IsStunned),
                new ActionNode(DoStunned)),
            new SequenceNode(
                new ConditionNode(ShouldFreezeWhenWatchedByPlayer),
                new ActionNode(DoFreezeWhenWatched)),
            new SequenceNode(
                new ConditionNode(() => teleportPending),
                new ActionNode(DoTeleportWarning)),
            new SequenceNode(
                new ConditionNode(CanSeePlayer),
                new ActionNode(DoChaseVisiblePlayer)),
            new SequenceNode(
                new ConditionNode(CanHearPlayer),
                new ActionNode(DoInvestigateHeardPlayer)),
            new SequenceNode(
                new ConditionNode(() => currentState == EnemyState.Chase),
                new ActionNode(DoChaseLastKnownPosition)),
            new SequenceNode(
                new ConditionNode(() => currentState == EnemyState.Suspicious),
                new ActionNode(DoSuspicious)),
            new SequenceNode(
                new ConditionNode(() => currentState == EnemyState.Search),
                new ActionNode(DoSearch)),
            new SequenceNode(
                new ConditionNode(() => currentState == EnemyState.Return),
                new ActionNode(DoReturn)),
            new ActionNode(DoPatrol));
    }

    private bool IsStunned()
    {
        return currentState == EnemyState.Stunned || stunTimer > 0f;
    }

    private BehaviorStatus DoStunned()
    {
        activeBehaviorBranch = "Selector > Stunned > DoStunned";
        TickStunned();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoFreezeWhenWatched()
    {
        activeBehaviorBranch = "Selector > WatchedByPlayer > Freeze";
        debugState = currentState + " (Watched)";
        StopVisualMovement();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoTeleportWarning()
    {
        activeBehaviorBranch = "Selector > TeleportPending > Warning";
        TickTeleportWarning();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoChaseVisiblePlayer()
    {
        activeBehaviorBranch = "Selector > CanSeePlayer > Chase";
        lastKnownPlayerPosition = playerTarget.position;
        lostSightTimer = 0f;
        if (currentState != EnemyState.Chase)
        {
            ChangeState(EnemyState.Chase);
        }

        TryStartTeleport();
        TickChase(true);
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoInvestigateHeardPlayer()
    {
        activeBehaviorBranch = "Selector > CanHearPlayer > Investigate";
        lastKnownPlayerPosition = playerTarget.position;
        if (currentState != EnemyState.Chase)
        {
            ChangeState(EnemyState.Suspicious);
        }

        TickSuspicious();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoChaseLastKnownPosition()
    {
        activeBehaviorBranch = "Selector > StateChase > LastKnown";
        TryStartTeleport();
        TickChase(false);
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoSuspicious()
    {
        activeBehaviorBranch = "Selector > StateSuspicious > MoveToSound";
        TickSuspicious();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoSearch()
    {
        activeBehaviorBranch = "Selector > StateSearch > SearchArea";
        TryStartTeleport();
        TickSearch();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoReturn()
    {
        activeBehaviorBranch = "Selector > StateReturn > PatrolRoute";
        TickReturn();
        return BehaviorStatus.Running;
    }

    private BehaviorStatus DoPatrol()
    {
        activeBehaviorBranch = "Selector > Default > Patrol";
        if (currentState != EnemyState.Patrol)
        {
            ChangeState(EnemyState.Patrol);
        }

        TickPatrol();
        return BehaviorStatus.Running;
    }

    private void TickPatrol()
    {
        if (TryHuntRepositionWhilePatrolling())
        {
            MoveAlongPath(GetMovementSpeed(patrolSpeedMultiplier));
            return;
        }

        if (HasReachedDestination())
        {
            PickAndSetReachablePatrolDestination();
        }

        MoveAlongPath(GetMovementSpeed(patrolSpeedMultiplier));
    }

    private void PickAndSetReachablePatrolDestination()
    {
        for (int i = 0; i < 12; i++)
        {
            Vector3 patrolTarget = PickRandomWalkableFarFrom(transform.position, Mathf.Max(8, searchRadiusCells * 2));
            if (SetDestination(patrolTarget, true))
            {
                return;
            }
        }

        for (int i = 0; i < 8; i++)
        {
            Vector3 patrolTarget = PickRandomWalkableAnywhere();
            if (SetDestination(patrolTarget, true))
            {
                return;
            }
        }

        for (int i = 0; i < 8; i++)
        {
            Vector3 nearbyTarget = PickRandomWalkableNear(transform.position, Mathf.Max(4, searchRadiusCells + 2));
            if (SetDestination(nearbyTarget, true))
            {
                return;
            }
        }

        CacheWalkableCells();
        for (int i = 0; i < 6; i++)
        {
            Vector3 fallbackTarget = PickRandomWalkableNear(transform.position, Mathf.Max(3, searchRadiusCells));
            if (SetDestination(fallbackTarget, true))
            {
                return;
            }
        }

        TrySetAdjacentPatrolDestination();
    }

    private bool TrySetAdjacentPatrolDestination()
    {
        if (navigation == null)
        {
            return false;
        }

        Vector3Int currentCell = navigation.WorldToCell(transform.position);
        Vector3Int[] directions =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down
        };

        for (int i = 0; i < directions.Length; i++)
        {
            int swapIndex = Random.Range(i, directions.Length);
            Vector3Int temp = directions[i];
            directions[i] = directions[swapIndex];
            directions[swapIndex] = temp;
        }

        for (int i = 0; i < directions.Length; i++)
        {
            Vector3Int candidate = currentCell + directions[i];
            if (!navigation.ContainsCell(candidate) || !navigation.IsWalkable(candidate))
            {
                continue;
            }

            Vector3 destination = navigation.CellToWorldCenter(candidate);
            if (SetDestination(destination, true))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryHuntRepositionWhilePatrolling()
    {
        if (behaviorTier <= 0 || playerTarget == null)
        {
            return false;
        }

        huntRepositionTimer -= Time.deltaTime;
        if (huntRepositionTimer > 0f || !HasReachedDestination())
        {
            return false;
        }

        if (TryPickHuntPosition(out Vector3 huntTarget))
        {
            SetDestination(huntTarget, true);
            huntRepositionTimer = huntRepositionInterval;
            return true;
        }

        huntRepositionTimer = huntRepositionInterval;
        return false;
    }

    private bool TryPickHuntPosition(out Vector3 huntTarget)
    {
        huntTarget = transform.position;
        if (cachedWalkableCells.Count == 0)
        {
            CacheWalkableCells();
        }

        Vector3Int playerCell = navigation.WorldToCell(playerTarget.position);
        List<Vector3Int> candidates = new List<Vector3Int>();
        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            Vector3Int candidate = cachedWalkableCells[i];
            int distance = GetCellDistance(candidate, playerCell);
            if (distance >= huntRepositionMinDistance && distance <= huntRepositionMaxDistance)
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        huntTarget = navigation.CellToWorldCenter(candidates[Random.Range(0, candidates.Count)]);
        return true;
    }

    private void TickSuspicious()
    {
        RepathTo(lastKnownPlayerPosition);
        MoveAlongPath(GetMovementSpeed(suspiciousSpeedMultiplier));

        if (HasReachedDestination())
        {
            ChangeState(EnemyState.Search);
        }
    }

    private void TickChase(bool canSeePlayer)
    {
        if (canSeePlayer)
        {
            lastKnownPlayerPosition = playerTarget.position;
            RepathTo(playerTarget.position);
        }
        else
        {
            lostSightTimer += Time.deltaTime;
            RepathTo(lastKnownPlayerPosition);
            if (lostSightTimer >= chaseMemorySeconds || HasReachedDestination())
            {
                ChangeState(EnemyState.Search);
            }
        }

        MoveAlongPath(GetMovementSpeed(1f));
    }

    private void TickSearch()
    {
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f)
        {
            ChangeState(EnemyState.Return);
            return;
        }

        if (HasReachedDestination())
        {
            Vector3 searchTarget = PickRandomWalkableNear(lastKnownPlayerPosition, searchRadiusCells);
            SetDestination(searchTarget, true);
        }

        MoveAlongPath(GetMovementSpeed(suspiciousSpeedMultiplier));
    }

    private void TickReturn()
    {
        if (HasReachedDestination())
        {
            ChangeState(EnemyState.Patrol);
            return;
        }

        MoveAlongPath(GetMovementSpeed(patrolSpeedMultiplier));
    }

    private void TickStunned()
    {
        stunTimer -= Time.deltaTime;
        StopVisualMovement();
        ApplyStunVisual(true);

        if (stunTimer <= 0f)
        {
            ApplyStunVisual(false);
            ChangeState(stateBeforeStun == EnemyState.Stunned ? EnemyState.Search : stateBeforeStun);
        }
    }

    private void TickTeleportTimers()
    {
        if (teleportCooldownTimer > 0f)
        {
            teleportCooldownTimer -= Time.deltaTime;
        }
    }

    private void TryStartTeleport()
    {
        if (!teleportEnabled || teleportPending || teleportCooldownTimer > 0f)
        {
            return;
        }

        if (GameDirector.Instance == null || GameDirector.Instance.CollectedKeys < teleportUnlockKeyCount)
        {
            return;
        }

        if (!TryFindTeleportPosition(out Vector3 teleportPosition))
        {
            return;
        }

        pendingTeleportPosition = teleportPosition;
        teleportWarningTimer = teleportWarningSeconds;
        teleportPending = true;
        waypoints.Clear();
        waypointIndex = 0;
        hasPathToDestination = false;
        ApplyTeleportWarningVisual(true);
    }

    private void TickTeleportWarning()
    {
        StopVisualMovement();
        ApplyTeleportWarningVisual(true);
        teleportWarningTimer -= Time.deltaTime;
        if (teleportWarningTimer > 0f)
        {
            return;
        }

        Vector3 oldPosition = transform.position;
        SpawnTeleportAfterimage(oldPosition, new Color(0.7f, 0.25f, 1f, 0.7f));
        transform.position = pendingTeleportPosition;
        SpawnTeleportAfterimage(transform.position, new Color(0.25f, 0.85f, 1f, 0.75f));
        lastKnownPlayerPosition = playerTarget.position;
        teleportCooldownTimer = teleportCooldownSeconds;
        teleportPending = false;
        ApplyTeleportWarningVisual(false);
        ChangeState(EnemyState.Chase);
    }

    private bool TryFindTeleportPosition(out Vector3 teleportPosition)
    {
        teleportPosition = transform.position;
        if (cachedWalkableCells.Count == 0)
        {
            CacheWalkableCells();
        }

        Vector3Int playerCell = navigation.WorldToCell(playerTarget.position);
        Vector3Int centerCell = navigation.WorldToCell(lastKnownPlayerPosition);
        List<Vector3Int> candidates = new List<Vector3Int>();

        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            Vector3Int candidate = cachedWalkableCells[i];
            int distanceFromCenter = GetCellDistance(candidate, centerCell);
            int distanceFromPlayer = GetCellDistance(candidate, playerCell);
            if (distanceFromCenter > teleportSearchRadiusCells)
            {
                continue;
            }

            if (distanceFromPlayer < teleportMinDistanceFromPlayer || distanceFromPlayer > teleportMaxDistanceFromPlayer)
            {
                continue;
            }

            if (!navigation.ContainsCell(candidate) || !navigation.IsWalkable(candidate))
            {
                continue;
            }

            candidates.Add(candidate);
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        Vector3Int chosenCell = candidates[Random.Range(0, candidates.Count)];
        teleportPosition = navigation.CellToWorldCenter(chosenCell);
        return true;
    }

    private void ApplyTeleportWarningVisual(bool active)
    {
        if (spriteRenderers.Count == 0)
        {
            CacheSpriteRenderers();
        }

        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] == null)
            {
                continue;
            }

            if (active)
            {
                float blink = 0.55f + Mathf.Sin(Time.time * teleportBlinkSpeed) * 0.35f;
                spriteRenderers[i].color = Color.Lerp(new Color(0.4f, 0.1f, 0.85f, 0.75f), Color.white, blink);
            }
            else
            {
                spriteRenderers[i].color = originalSpriteColors != null && i < originalSpriteColors.Length
                    ? originalSpriteColors[i]
                    : Color.white;
            }
        }

        if (active)
        {
            float pulse = 1f + Mathf.Abs(Mathf.Sin(Time.time * teleportBlinkSpeed * 0.5f)) * (teleportPulseScale - 1f);
            transform.localScale = originalLocalScale * pulse;
        }
        else
        {
            transform.localScale = originalLocalScale;
        }
    }

    private void SpawnTeleportAfterimage(Vector3 centerPosition, Color color)
    {
        if (spriteRenderers.Count == 0)
        {
            CacheSpriteRenderers();
        }

        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            SpriteRenderer source = spriteRenderers[i];
            if (source == null || source.sprite == null)
            {
                continue;
            }

            GameObject afterimage = new GameObject("WraithTeleportAfterimage");
            afterimage.transform.position = centerPosition + (source.transform.position - transform.position);
            afterimage.transform.rotation = source.transform.rotation;
            afterimage.transform.localScale = source.transform.lossyScale * 1.08f;

            SpriteRenderer renderer = afterimage.AddComponent<SpriteRenderer>();
            renderer.sprite = source.sprite;
            renderer.flipX = source.flipX;
            renderer.flipY = source.flipY;
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder - 1;
            renderer.color = color;

            StartCoroutine(FadeAndDestroy(afterimage, renderer, color, teleportAfterimageDuration));
        }
    }

    private IEnumerator FadeAndDestroy(GameObject target, SpriteRenderer renderer, Color startColor, float duration)
    {
        float timer = 0f;
        while (target != null && timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            if (renderer != null)
            {
                Color color = startColor;
                color.a = Mathf.Lerp(startColor.a, 0f, t);
                renderer.color = color;
            }

            target.transform.localScale *= 1f + Time.deltaTime * 1.2f;
            yield return null;
        }

        if (target != null)
        {
            Destroy(target);
        }
    }

    private void ApplyStunVisual(bool active)
    {
        if (spriteRenderers.Count == 0)
        {
            CacheSpriteRenderers();
        }

        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] == null)
            {
                continue;
            }

            spriteRenderers[i].color = active
                ? new Color(0.45f, 0.75f, 1f, 0.65f)
                : originalSpriteColors != null && i < originalSpriteColors.Length
                    ? originalSpriteColors[i]
                    : Color.white;
        }
    }

    private void ChangeState(EnemyState nextState)
    {
        if (currentState == nextState)
        {
            return;
        }

        currentState = nextState;
        debugState = currentState.ToString();
        repathTimer = 0f;
        waypoints.Clear();
        waypointIndex = 0;
        hasPathToDestination = false;

        switch (currentState)
        {
            case EnemyState.Patrol:
                currentDestination = transform.position;
                break;
            case EnemyState.Suspicious:
                SetDestination(lastKnownPlayerPosition, true);
                break;
            case EnemyState.Chase:
                SetDestination(playerTarget.position, true);
                break;
            case EnemyState.Search:
                searchTimer = searchDurationSeconds;
                SetDestination(PickRandomWalkableNear(lastKnownPlayerPosition, searchRadiusCells), true);
                break;
            case EnemyState.Return:
                PickAndSetReachablePatrolDestination();
                break;
        }
    }

    private void SensePlayer(out bool canSeePlayer, out bool canHearPlayer)
    {
        canSeePlayer = CanSeePlayer();
        canHearPlayer = playerMovement != null
            && playerMovement.IsSprinting()
            && Vector3.Distance(transform.position, playerTarget.position) <= sprintHearingRange;
    }

    private bool ShouldFreezeWhenWatchedByPlayer()
    {
        if (!freezeWhenLookedAt || playerMovement == null || playerTarget == null)
        {
            return false;
        }

        Vector2 fromPlayerToEnemy = transform.position - playerTarget.position;
        float distance = fromPlayerToEnemy.magnitude;
        if (distance > playerLookFreezeRange || distance <= 0.001f)
        {
            return false;
        }

        float lookAngle = Vector2.Angle(playerMovement.GetLookDirection(), fromPlayerToEnemy.normalized);
        if (lookAngle > playerLookFreezeHalfAngle)
        {
            return false;
        }

        return HasGridLineOfSight(playerTarget.position, transform.position);
    }

    private bool CanSeePlayer()
    {
        Vector2 toPlayer = playerTarget.position - transform.position;
        float distance = toPlayer.magnitude;
        if (distance > visionRange || distance <= 0.001f)
        {
            return false;
        }

        float angle = Vector2.Angle(lastMoveDirection, toPlayer.normalized);
        if (angle > visionHalfAngle)
        {
            return false;
        }

        return HasGridLineOfSight(transform.position, playerTarget.position);
    }

    private bool CanHearPlayer()
    {
        return playerMovement != null
            && playerMovement.IsSprinting()
            && Vector3.Distance(transform.position, playerTarget.position) <= sprintHearingRange;
    }

    private bool HasGridLineOfSight(Vector3 fromWorld, Vector3 toWorld)
    {
        Vector3Int startCell = navigation.WorldToCell(fromWorld);
        Vector3Int endCell = navigation.WorldToCell(toWorld);
        float distance = Vector3.Distance(fromWorld, toWorld);
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance * 4f));

        for (int i = 1; i < steps; i++)
        {
            float t = i / (float)steps;
            Vector3 sample = Vector3.Lerp(fromWorld, toWorld, t);
            Vector3Int sampleCell = navigation.WorldToCell(sample);
            if (sampleCell == startCell || sampleCell == endCell)
            {
                continue;
            }

            if (!navigation.ContainsCell(sampleCell) || !navigation.IsWalkable(sampleCell))
            {
                return false;
            }
        }

        return true;
    }

    private void RepathTo(Vector3 destination)
    {
        repathTimer -= Time.deltaTime;
        if (repathTimer > 0f && (destination - currentDestination).sqrMagnitude < 0.25f)
        {
            return;
        }

        SetDestination(destination, true);
        repathTimer = repathInterval;
    }

    private bool SetDestination(Vector3 destination, bool rebuildPath)
    {
        currentDestination = destination;
        if (!rebuildPath)
        {
            return true;
        }

        waypoints.Clear();
        waypoints.AddRange(navigation.BuildPathToTarget(transform.position, destination));
        waypointIndex = 0;
        hasPathToDestination = waypoints.Count > 0;
        if (!hasPathToDestination)
        {
            if (!TryBuildDirectAdjacentStep(destination))
            {
                currentDestination = transform.position;
            }
        }

        return hasPathToDestination;
    }

    private bool TryBuildDirectAdjacentStep(Vector3 destination)
    {
        if (navigation == null)
        {
            return false;
        }

        Vector3Int fromCell = navigation.WorldToCell(transform.position);
        Vector3Int targetCell = navigation.WorldToCell(destination);
        int distance = GetCellDistance(fromCell, targetCell);
        if (distance != 1 || !navigation.ContainsCell(targetCell) || !navigation.IsWalkable(targetCell))
        {
            return false;
        }

        waypoints.Clear();
        waypoints.Add(navigation.CellToWorldCenter(targetCell));
        waypointIndex = 0;
        currentDestination = waypoints[0];
        hasPathToDestination = true;
        return true;
    }

    private bool HasReachedDestination()
    {
        if (!hasPathToDestination)
        {
            return true;
        }

        if (waypoints.Count == 0 || waypointIndex >= waypoints.Count)
        {
            return Vector3.Distance(transform.position, currentDestination) <= 0.25f;
        }

        return false;
    }

    private void MoveAlongPath(float currentSpeed)
    {
        if (waypointIndex >= waypoints.Count)
        {
            hasPathToDestination = false;
            StopVisualMovement();
            return;
        }

        Vector3 targetPosition = waypoints[waypointIndex];
        Vector3 delta = targetPosition - transform.position;
        Vector2 direction = delta.normalized;
        if (direction.sqrMagnitude > 0.0001f)
        {
            lastMoveDirection = direction;
        }

        if (visualController != null)
        {
            visualController.SetMoveSpeed(currentSpeed);
            visualController.SetMaxReferenceSpeed(baseSpeed * 2f);
            if (direction != Vector2.zero)
            {
                visualController.ApplyLookDirection(direction);
            }
        }

        transform.position = Vector3.MoveTowards(transform.position, targetPosition, currentSpeed * Time.deltaTime);
        if ((transform.position - targetPosition).sqrMagnitude <= 0.0001f)
        {
            waypointIndex += 1;
            if (waypointIndex >= waypoints.Count)
            {
                hasPathToDestination = false;
            }
        }
    }

    private void StopVisualMovement()
    {
        if (visualController != null)
        {
            visualController.SetMoveSpeed(0f);
            visualController.SetMaxReferenceSpeed(baseSpeed * 2f);
        }
    }

    private void CacheWalkableCells()
    {
        cachedWalkableCells.Clear();
        if (navigation != null)
        {
            cachedWalkableCells.AddRange(navigation.GetWalkableCells());
        }
    }

    private void CacheSpriteRenderers()
    {
        spriteRenderers.Clear();
        spriteRenderers.AddRange(GetComponentsInChildren<SpriteRenderer>());
        originalSpriteColors = new Color[spriteRenderers.Count];
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            originalSpriteColors[i] = spriteRenderers[i] != null ? spriteRenderers[i].color : Color.white;
        }
    }

    private Vector3 PickRandomWalkableNear(Vector3 centerWorld, int radiusCells)
    {
        if (cachedWalkableCells.Count == 0)
        {
            CacheWalkableCells();
        }

        Vector3Int centerCell = navigation.WorldToCell(centerWorld);
        List<Vector3Int> candidates = new List<Vector3Int>();
        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            Vector3Int candidate = cachedWalkableCells[i];
            int distance = Mathf.Abs(candidate.x - centerCell.x) + Mathf.Abs(candidate.y - centerCell.y);
            if (distance > 1 && distance <= radiusCells)
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0)
        {
            return centerWorld;
        }

        return navigation.CellToWorldCenter(candidates[Random.Range(0, candidates.Count)]);
    }

    private Vector3 PickRandomWalkableAnywhere()
    {
        if (cachedWalkableCells.Count == 0)
        {
            CacheWalkableCells();
        }

        if (cachedWalkableCells.Count == 0)
        {
            return transform.position;
        }

        Vector3Int currentCell = navigation.WorldToCell(transform.position);
        for (int i = 0; i < 12; i++)
        {
            Vector3Int candidate = cachedWalkableCells[Random.Range(0, cachedWalkableCells.Count)];
            if (GetCellDistance(candidate, currentCell) > 2)
            {
                return navigation.CellToWorldCenter(candidate);
            }
        }

        return navigation.CellToWorldCenter(cachedWalkableCells[Random.Range(0, cachedWalkableCells.Count)]);
    }

    private Vector3 PickRandomWalkableFarFrom(Vector3 originWorld, int minDistanceCells)
    {
        if (cachedWalkableCells.Count == 0)
        {
            CacheWalkableCells();
        }

        if (cachedWalkableCells.Count == 0)
        {
            return originWorld;
        }

        Vector3Int originCell = navigation.WorldToCell(originWorld);
        List<Vector3Int> candidates = new List<Vector3Int>();
        for (int i = 0; i < cachedWalkableCells.Count; i++)
        {
            Vector3Int candidate = cachedWalkableCells[i];
            if (GetCellDistance(candidate, originCell) >= minDistanceCells)
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0)
        {
            return PickRandomWalkableAnywhere();
        }

        return navigation.CellToWorldCenter(candidates[Random.Range(0, candidates.Count)]);
    }

    public void Stun(float duration)
    {
        if (currentState != EnemyState.Stunned)
        {
            stateBeforeStun = currentState;
        }

        teleportPending = false;
        ApplyTeleportWarningVisual(false);
        ApplyStunVisual(true);
        stunTimer = Mathf.Max(stunTimer, duration);
        currentState = EnemyState.Stunned;
        debugState = currentState.ToString();
        waypoints.Clear();
        waypointIndex = 0;
        hasPathToDestination = false;
    }

    private int GetCellDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }
}
