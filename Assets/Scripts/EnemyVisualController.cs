using UnityEngine;

public class EnemyVisualController : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visionPivot;
    [SerializeField] private float maxReferenceSpeed = 1f;

    private const float VisionHalfArc = 90f;

    void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (visionPivot == null)
        {
            Transform lightPivot = transform.Find("Point Light 2D (1)");
            if (lightPivot != null)
            {
                visionPivot = lightPivot;
            }
        }
    }

    public void ApplyProfile(EnemyVisualProfile profile)
    {
        if (profile == null)
        {
            return;
        }

        if (animator == null)
        {
            animator = GetComponent<Animator>();
            if (animator == null)
            {
                animator = gameObject.AddComponent<Animator>();
            }
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (visionPivot == null)
        {
            Transform lightPivot = transform.Find("Point Light 2D (1)");
            if (lightPivot != null)
            {
                visionPivot = lightPivot;
            }
        }

        if (animator != null)
        {
            animator.runtimeAnimatorController = profile.controller;
            animator.applyRootMotion = false;
        }

        if (spriteRenderer != null && profile.defaultSprite != null)
        {
            spriteRenderer.sprite = profile.defaultSprite;
        }

        transform.localScale = profile.scale;

        CircleCollider2D circleCollider = GetComponent<CircleCollider2D>();
        if (circleCollider != null)
        {
            circleCollider.offset = profile.colliderOffset;
            circleCollider.radius = profile.colliderRadius;
        }
    }

    public void ApplyLookDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        bool facingRight = direction.x >= 0f;
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = !facingRight;
        }

        float targetAimAngle = -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        float clampedAimAngle = facingRight
            ? Mathf.Clamp(targetAimAngle, -180f, 0f)
            : Mathf.Clamp(targetAimAngle, 0f, 180f);

        if (visionPivot != null)
        {
            visionPivot.rotation = Quaternion.Euler(0f, 0f, clampedAimAngle);
        }

        float forwardAngle = facingRight ? -90f : 90f;
        float lookAngle180 = Mathf.Clamp(Mathf.DeltaAngle(forwardAngle, clampedAimAngle), -VisionHalfArc, VisionHalfArc);
        if (animator != null)
        {
            animator.SetFloat("LookAngle180", lookAngle180 / VisionHalfArc, 0.1f, Time.deltaTime);
        }
    }

    public void SetMoveSpeed(float currentSpeed)
    {
        if (animator == null)
        {
            return;
        }

        float normalized = maxReferenceSpeed <= 0f ? 0f : Mathf.Clamp01(currentSpeed / maxReferenceSpeed);
        animator.SetFloat("Speed", normalized, 0.1f, Time.deltaTime);
    }

    public void SetMaxReferenceSpeed(float speed)
    {
        maxReferenceSpeed = Mathf.Max(0.1f, speed);
    }
}
