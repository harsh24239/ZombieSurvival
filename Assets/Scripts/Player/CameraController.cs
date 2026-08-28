using UnityEngine;
using UnityEngine.InputSystem;

/// Controls first-person mouse look, gameplay cursor state, and dynamic scope FOV zoom.
public sealed class CameraController : MonoBehaviour
{
    [SerializeField] private Transform playerBody;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.16f;
    [SerializeField, Range(0.1f, 1f)] private float aimSensitivityMultiplier = 0.5f;
    [SerializeField] private float minimumPitch = -85f;
    [SerializeField] private float maximumPitch = 85f;
    [SerializeField] private bool invertVerticalLook;

    [Header("Scope / FOV Settings")]
    [SerializeField, Min(10f)] private float defaultFOV = 60f;
    [SerializeField, Min(10f)] private float scopedFOV = 35f;
    [SerializeField, Min(1f)] private float fovLerpSpeed = 12f;

    private float cameraPitch;
    private Camera playerCamera;
    private bool isAiming;

    public bool IsAiming => isAiming;

    private void Awake()
    {
        playerCamera = GetComponent<Camera>();
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (playerBody == null)
        {
            playerBody = transform.root;
        }

        if (playerCamera != null)
        {
            defaultFOV = playerCamera.fieldOfView;
        }
    }

    private void OnEnable()
    {
        LockCursor();
    }

    public void SetAiming(bool aiming)
    {
        isAiming = aiming;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
        {
            return;
        }

        // Smooth FOV zooming
        if (playerCamera != null)
        {
            float targetFOV = isAiming ? scopedFOV : defaultFOV;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * fovLerpSpeed);
        }

        if (Mouse.current == null || playerBody == null)
        {
            return;
        }

        LockCursor();

        float currentSensitivity = mouseSensitivity * (isAiming ? aimSensitivityMultiplier : 1f);
        Vector2 mouseDelta = Mouse.current.delta.ReadValue() * currentSensitivity;

        float verticalInput = invertVerticalLook ? mouseDelta.y : -mouseDelta.y;

        cameraPitch = Mathf.Clamp(
            cameraPitch + verticalInput,
            minimumPitch,
            maximumPitch
        );

        transform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
        playerBody.Rotate(Vector3.up * mouseDelta.x);
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}