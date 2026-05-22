using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{

    public Rigidbody2D rb;
    public float moveSpeed;
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visionPivot;
    [SerializeField] private float sprintMultiplier = 2f;
    [SerializeField] private bool sprintUnlocked;
    private Vector2 moveDirection;
    private Vector2 lookDirection = Vector2.right;
    private float speedMultiplier = 1f;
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
    }

    // Update is called once per frame
    void Update()
    {
        getInput();
        FaceMouse();
    }

    void FixedUpdate()
    {
        Move();
        UpdateAnimation();
    }

    //For moving the player
    void getInput()
    {
        float moveX = Input.GetAxisRaw("Horizontal");
        float moveY = Input.GetAxisRaw("Vertical");

        moveDirection = new Vector2(moveX, moveY).normalized;
    }

    //Moves the player
    void Move()
    {
        float currentSpeed = GetCurrentMoveSpeed();
        rb.velocity = new Vector2(moveDirection.x * currentSpeed, moveDirection.y * currentSpeed);
    }

    void UpdateAnimation()
    {
        if (animator == null || moveSpeed <= 0f)
        {
            return;
        }

        float normalizedSpeed = Mathf.Clamp01(rb.velocity.magnitude / moveSpeed);
        animator.SetFloat("Speed", normalizedSpeed, 0.1f, Time.fixedDeltaTime);
    }

    //Makes the player face where the mouse is pointed
    void FaceMouse()
    {
        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePosition.z = transform.position.z;
        Vector2 dir = mousePosition - transform.position;
        if (dir.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        lookDirection = dir.normalized;
        bool facingRight = dir.x >= 0f;
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = !facingRight;
        }

        float targetAimAngle = -Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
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

    public void SetSprintMultiplier(float multiplier)
    {
        sprintMultiplier = Mathf.Max(1f, multiplier);
    }

    public void SetSprintUnlocked(bool unlocked)
    {
        sprintUnlocked = unlocked;
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Max(0.1f, multiplier);
    }

    public Vector3Int GetFacingCellDirection()
    {
        if (Mathf.Abs(lookDirection.x) >= Mathf.Abs(lookDirection.y))
        {
            return lookDirection.x >= 0f ? Vector3Int.right : Vector3Int.left;
        }

        return lookDirection.y >= 0f ? Vector3Int.up : Vector3Int.down;
    }

    public bool IsSprinting()
    {
        return sprintUnlocked && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    public Vector2 GetLookDirection()
    {
        if (visionPivot != null)
        {
            return visionPivot.up.normalized;
        }

        return lookDirection;
    }

    public float GetWalkingMoveSpeed()
    {
        return moveSpeed * speedMultiplier;
    }

    private float GetCurrentMoveSpeed()
    {
        return moveSpeed * speedMultiplier * (IsSprinting() ? sprintMultiplier : 1f);
    }
}
