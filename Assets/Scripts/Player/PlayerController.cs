using UnityEngine;
using UnityEngine.InputSystem;

/// Provides camera-relative first-person movement, sprinting, gravity, and jumping.
[RequireComponent(typeof(CharacterController))]
public sealed class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkingSpeed = 4f;
    [SerializeField, Min(0f)] private float sprintSpeed = 7f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
    [SerializeField, Min(0f)] private float gravity = -20f;

    [Header("Ground Detection")]
    [SerializeField] private Transform groundCheck;
    [SerializeField, Min(0.01f)] private float groundCheckRadius = 0.25f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Stamina")]
    [SerializeField, Min(1f)] private float maxStamina = 100f;
    [SerializeField, Min(1f)] private float staminaDrainRate = 25f;
    [SerializeField, Min(1f)] private float staminaRegenRate = 18f;

    private CharacterController characterController;
    private Camera playerCamera;
    private PlayerHealth playerHealth;

    private float verticalVelocity;
    private float currentStamina;
    private bool gameOver;
    private bool isExhausted;

    public float MaxStamina => maxStamina;
    public float CurrentStamina => currentStamina;
    public bool IsSprinting { get; private set; }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        // stair-friendly settings for the new building stairs
        characterController.stepOffset = 0.45f;
        characterController.slopeLimit = 50f;
        characterController.skinWidth = 0.08f;
        characterController.minMoveDistance = 0f;
        playerCamera = GetComponentInChildren<Camera>();
        playerHealth = GetComponent<PlayerHealth>();
        currentStamina = maxStamina;

        if (playerHealth == null)
        {
            Debug.LogError(
                "PlayerController: PlayerHealth component not found on Player."
            );
        }
    }

    private void Start()
    {
        if (playerHealth != null)
        {
            playerHealth.Death += HandlePlayerDeath;
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.Death -= HandlePlayerDeath;
        }
    }

    private void Update()
    {
        // Stop all player movement after death.
        if (gameOver || (playerHealth != null && playerHealth.IsDead))
        {
            return;
        }

        bool isGrounded = IsGrounded();

        if (isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        Vector2 input = ReadMovementInput();
        Vector3 moveDirection = GetCameraRelativeDirection(input);

        // Stamina and sprint logic
        bool wantSprint = IsSprintHeld() && input.sqrMagnitude > 0.01f;

        if (isExhausted && currentStamina >= maxStamina * 0.25f)
        {
            isExhausted = false;
        }

        if (wantSprint && !isExhausted && currentStamina > 0f)
        {
            IsSprinting = true;
            currentStamina = Mathf.Max(0f, currentStamina - staminaDrainRate * Time.deltaTime);

            if (currentStamina <= 0f)
            {
                isExhausted = true;
                IsSprinting = false;
            }
        }
        else
        {
            IsSprinting = false;
            currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * Time.deltaTime);
        }

        float currentSpeed = IsSprinting ? sprintSpeed : walkingSpeed;

        characterController.Move(
            moveDirection *
            currentSpeed *
            Time.deltaTime
        );

        if (isGrounded && ReadJumpPressed())
        {
            verticalVelocity =
                Mathf.Sqrt(
                    jumpHeight *
                    -2f *
                    gravity
                );
        }

        verticalVelocity +=
            gravity * Time.deltaTime;

        characterController.Move(
            Vector3.up *
            verticalVelocity *
            Time.deltaTime
        );
    }

    // =========================================================
    // PLAYER DEATH
    // =========================================================

    private void HandlePlayerDeath()
    {
        gameOver = true;

        Debug.Log(
            "PlayerController: Player died."
        );
    }

    // =========================================================
    // INPUT
    // =========================================================

    private Vector2 ReadMovementInput()
    {
        if (Keyboard.current == null)
        {
            return Vector2.zero;
        }

        Vector2 input = Vector2.zero;

        if (Keyboard.current.wKey.isPressed)
        {
            input.y += 1f;
        }

        if (Keyboard.current.sKey.isPressed)
        {
            input.y -= 1f;
        }

        if (Keyboard.current.dKey.isPressed)
        {
            input.x += 1f;
        }

        if (Keyboard.current.aKey.isPressed)
        {
            input.x -= 1f;
        }

        return Vector2.ClampMagnitude(input, 1f);
    }

    private bool IsSprintHeld()
    {
        return Keyboard.current != null &&
               Keyboard.current.leftShiftKey.isPressed;
    }

    private bool ReadJumpPressed()
    {
        return Keyboard.current != null &&
               Keyboard.current.spaceKey.wasPressedThisFrame;
    }

    // =========================================================
    // MOVEMENT
    // =========================================================

    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        if (input == Vector2.zero)
        {
            return Vector3.zero;
        }

        Transform reference =
            playerCamera != null
                ? playerCamera.transform
                : transform;

        Vector3 forward =
            Vector3.ProjectOnPlane(
                reference.forward,
                Vector3.up
            ).normalized;

        Vector3 right =
            Vector3.ProjectOnPlane(
                reference.right,
                Vector3.up
            ).normalized;

        return (
            forward * input.y +
            right * input.x
        ).normalized;
    }

    private bool IsGrounded()
    {
        if (characterController != null && characterController.isGrounded)
        {
            return true;
        }

        Vector3 checkPosition =
            groundCheck != null
                ? groundCheck.position
                : transform.position +
                  Vector3.down *
                  (characterController != null ? characterController.height * 0.5f : 1f);

        return Physics.CheckSphere(
            checkPosition,
            groundCheckRadius,
            groundMask,
            QueryTriggerInteraction.Ignore
        );
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Vector3 checkPosition =
            groundCheck != null
                ? groundCheck.position
                : transform.position + Vector3.down;

        Gizmos.DrawWireSphere(
            checkPosition,
            groundCheckRadius
        );
    }
}