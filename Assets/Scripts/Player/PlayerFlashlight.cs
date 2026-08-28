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
    private AudioSource audioSource;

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
        lightGO.transform.localPosition = new Vector3(0.25f, -0.15f, 0.35f);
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
        flashlight.enabled = startsOn;
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            ToggleFlashlight();
        }
    }

    public void ToggleFlashlight()
    {
        if (flashlight != null)
        {
            flashlight.enabled = !flashlight.enabled;
        }
    }
}
