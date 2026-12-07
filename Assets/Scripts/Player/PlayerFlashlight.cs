using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Attaches a crisp tactical flashlight to the player's camera.
/// Automatically turns on at start so the player can see clearly in dark areas.
/// Can be toggled on/off by pressing the 'F' key.
/// </summary>
public class PlayerFlashlight : MonoBehaviour
{
    [Header("Flashlight Settings")]
    [SerializeField] private bool startsOn = true;
    [SerializeField] private float range = 45f;
    [SerializeField] private float spotAngle = 70f;
    [SerializeField] private float innerSpotAngle = 38f;
    [SerializeField] private float intensity = 2.2f;
    [SerializeField] private Color lightColor = new Color(0.96f, 0.98f, 1.0f);

    private Light flashlight;
    private float remainingCharge = 1f;
    private bool usesBatteries;
    private bool vehicleMode;
    private bool requestedOn;

    private void Awake()
    {
        SetupFlashlight();
    }

    private void SetupFlashlight()
    {
        // Find or create child light
        Transform existing = transform.Find("PlayerFlashlightSource");
        GameObject lightGO = existing != null ? existing.gameObject : new GameObject("PlayerFlashlightSource");
        lightGO.transform.SetParent(transform, false);
        lightGO.transform.localPosition = new Vector3(0.11f, -0.06f, 0.73f);
        lightGO.transform.localRotation = Quaternion.identity;

        flashlight = lightGO.GetComponent<Light>();
        if (flashlight == null)
        {
            flashlight = lightGO.AddComponent<Light>();
        }
        flashlight.type = LightType.Spot;
        flashlight.range = range;
        flashlight.spotAngle = spotAngle;
        flashlight.innerSpotAngle = innerSpotAngle;
        flashlight.intensity = intensity;
        flashlight.color = lightColor;
        flashlight.shadows = LightShadows.Soft;
        requestedOn = startsOn;
        flashlight.enabled = startsOn;
    }

    private void Update()
    {
        if (usesBatteries && flashlight.enabled)
        {
            remainingCharge = Mathf.Max(0f, remainingCharge - Time.deltaTime / 450f);
            if (remainingCharge <= 0f) UpdateLight();
        }
        if (vehicleMode || Time.timeScale == 0f) return;
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            ToggleFlashlight();
        }
    }

    public void ToggleFlashlight()
    {
        if (flashlight != null)
        {
            requestedOn = !requestedOn;
            UpdateLight();
        }
    }
    public void EnableBatteryUsage() => usesBatteries = true;

    public bool TryRecharge()
    {
        if (!usesBatteries || remainingCharge >= 0.98f) return false;
        remainingCharge = 1f;
        UpdateLight();
        return true;
    }

    public void SetVehicleMode(bool active)
    {
        vehicleMode = active;
        UpdateLight();
    }

    private void UpdateLight()
    {
        if (flashlight != null)
            flashlight.enabled = requestedOn && !vehicleMode && remainingCharge > 0f;
    }
}
