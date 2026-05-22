using UnityEngine;
using System.Collections;

public class PlayerTeleportAbility : MonoBehaviour
{
    [SerializeField] private GridMaker navigation;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private float cooldownSeconds = 4f;
    [SerializeField] private float destinationBlockRadius = 0.22f;
    [SerializeField] private LayerMask blockingLayers = ~0;
    [SerializeField] private float teleportFlashSeconds = 0.18f;
    [SerializeField] private bool unlocked;

    private float cooldownTimer;
    private SpriteRenderer[] spriteRenderers;
    private Color[] originalColors;
    private Coroutine flashRoutine;

    public bool IsUnlocked => unlocked;
    public float CooldownRemaining => Mathf.Max(0f, cooldownTimer);

    void Awake()
    {
        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerMovement>();
        }

        CacheSpriteRenderers();
    }

    void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (!unlocked || cooldownTimer > 0f || !Input.GetKeyDown(KeyCode.Q))
        {
            return;
        }

        TryTeleportThroughWall();
    }

    public void Initialize(GridMaker gridMaker, PlayerMovement movement)
    {
        navigation = gridMaker;
        playerMovement = movement;
    }

    public void SetUnlocked(bool value)
    {
        unlocked = value;
    }

    private void TryTeleportThroughWall()
    {
        if (navigation == null || playerMovement == null)
        {
            return;
        }

        Vector3Int direction = playerMovement.GetFacingCellDirection();
        if (direction == Vector3Int.zero)
        {
            return;
        }

        Vector3Int currentCell = navigation.WorldToCell(transform.position);
        Vector3Int wallCell = currentCell + direction;
        Vector3Int destinationCell = currentCell + direction + direction;

        if (!navigation.ContainsCell(wallCell) || !navigation.ContainsCell(destinationCell))
        {
            return;
        }

        if (navigation.IsWalkable(wallCell) || !navigation.IsWalkable(destinationCell))
        {
            return;
        }

        Vector3 destination = navigation.CellToWorldCenter(destinationCell);
        if (Physics2D.OverlapCircle(destination, destinationBlockRadius, blockingLayers) != null)
        {
            return;
        }

        transform.position = destination;
        cooldownTimer = cooldownSeconds;
        PlayTeleportFlash();
    }

    private void CacheSpriteRenderers()
    {
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>();
        originalColors = new Color[spriteRenderers.Length];
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            originalColors[i] = spriteRenderers[i] != null ? spriteRenderers[i].color : Color.white;
        }
    }

    private void PlayTeleportFlash()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0)
        {
            CacheSpriteRenderers();
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }

        flashRoutine = StartCoroutine(TeleportFlashRoutine());
    }

    private IEnumerator TeleportFlashRoutine()
    {
        SetSpriteColor(new Color(0.45f, 0.9f, 1f, 0.75f));
        yield return new WaitForSeconds(teleportFlashSeconds);
        RestoreSpriteColors();
        flashRoutine = null;
    }

    private void SetSpriteColor(Color color)
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
            {
                spriteRenderers[i].color = color;
            }
        }
    }

    private void RestoreSpriteColors()
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
            {
                spriteRenderers[i].color = originalColors != null && i < originalColors.Length
                    ? originalColors[i]
                    : Color.white;
            }
        }
    }
}
