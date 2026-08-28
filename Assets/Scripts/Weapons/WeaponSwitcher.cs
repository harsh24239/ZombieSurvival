using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Manages three weapons (Pistol / Shotgun / Assault Rifle).
/// 
/// Spawns weapon view-models and attaches controllers at runtime.
/// Keys 1 / 2 / 3  or  Mouse Scroll Wheel  to switch.
/// The active weapon controller fires WeaponEvents; all others are disabled.
///
/// Auto-bootstraps itself from GameHUDUI if not present.
/// </summary>
public class WeaponSwitcher : MonoBehaviour
{
    // ── Weapon slots ──────────────────────────────────────────────
    private GameObject[] weaponObjects;   // 0=Pistol 1=Shotgun 2=AR
    private MonoBehaviour[] controllers;  // matching controllers
    private int currentIndex = 0;

    // ── Weapon names shown in HUD ─────────────────────────────────
    private static readonly string[] WeaponNames = { "PISTOL", "SHOTGUN", "ASSAULT RIFLE" };

    // ── Visual dimensions for each gun body ───────────────────────
    // (width, height, length in metres)
    private static readonly Vector3[] GunShapes =
    {
        new Vector3(0.06f, 0.10f, 0.22f),   // Pistol
        new Vector3(0.08f, 0.10f, 0.38f),   // Shotgun
        new Vector3(0.05f, 0.08f, 0.48f),   // AR
    };
    private static readonly Color[] GunColors =
    {
        new Color(0.22f, 0.22f, 0.24f),
        new Color(0.28f, 0.22f, 0.18f),
        new Color(0.18f, 0.20f, 0.22f),
    };

    // ─────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────

    private void Start()
    {
        Camera cam = Camera.main;
        if (cam == null) { Debug.LogWarning("WeaponSwitcher: no main camera."); return; }

        // Create a holder parented to camera (first-person view)
        GameObject holder = new GameObject("WeaponHolder");
        holder.transform.SetParent(cam.transform, false);
        holder.transform.localPosition = new Vector3(0.28f, -0.22f, 0.45f);

        weaponObjects = new GameObject[3];
        controllers   = new MonoBehaviour[3];

        // ── Slot 0: Pistol ────────────────────────────────────────
        // Re-use any existing PistolController in scene, or create new
        PistolController existing = FindAnyObjectByType<PistolController>();
        if (existing != null)
        {
            weaponObjects[0] = existing.gameObject;
            controllers[0]   = existing;
        }
        else
        {
            weaponObjects[0] = BuildWeaponObject("Pistol", holder.transform, 0);
            controllers[0]   = weaponObjects[0].AddComponent<PistolController>();
        }

        // ── Slot 1: Shotgun ───────────────────────────────────────
        weaponObjects[1] = BuildWeaponObject("Shotgun", holder.transform, 1);
        controllers[1]   = weaponObjects[1].AddComponent<ShotgunController>();

        // ── Slot 2: Assault Rifle ─────────────────────────────────
        weaponObjects[2] = BuildWeaponObject("AssaultRifle", holder.transform, 2);
        controllers[2]   = weaponObjects[2].AddComponent<AssaultRifleController>();

        // Activate first weapon only
        for (int i = 0; i < 3; i++)
            SetWeaponActive(i, i == 0);

        WeaponEvents.InvokeWeaponSwitched(WeaponNames[0]);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;

        // Number keys
        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) SwitchTo(0);
            if (Keyboard.current.digit2Key.wasPressedThisFrame) SwitchTo(1);
            if (Keyboard.current.digit3Key.wasPressedThisFrame) SwitchTo(2);
        }

        // Scroll wheel
        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (scroll > 0f) SwitchTo((currentIndex + 1) % 3);
            if (scroll < 0f) SwitchTo((currentIndex + 2) % 3);   // wrap back
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  SWITCH
    // ─────────────────────────────────────────────────────────────

    private void SwitchTo(int index)
    {
        if (index == currentIndex || weaponObjects == null) return;
        SetWeaponActive(currentIndex, false);
        currentIndex = index;
        SetWeaponActive(currentIndex, true);
        WeaponEvents.InvokeWeaponSwitched(WeaponNames[currentIndex]);
    }

    private void SetWeaponActive(int i, bool active)
    {
        if (weaponObjects == null || i >= weaponObjects.Length) return;
        if (weaponObjects[i] != null) weaponObjects[i].SetActive(active);
        if (controllers[i]   != null) controllers[i].enabled = active;
    }

    // ─────────────────────────────────────────────────────────────
    //  BUILD WEAPON VISUAL
    // ─────────────────────────────────────────────────────────────

    private GameObject BuildWeaponObject(string weaponName, Transform parent, int slot)
    {
        Shader lit   = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        Material bodyMat    = new Material(lit)   { color = GunColors[slot] };
        Material detailMat  = new Material(lit)   { color = new Color(0.35f, 0.32f, 0.30f) };
        Material muzzleMat  = new Material(unlit) { color = new Color(0.08f, 0.08f, 0.08f) };

        // Root pivot at grip (bottom of gun)
        GameObject root = new GameObject(weaponName + "_Model");
        root.transform.SetParent(parent, false);

        Vector3 shape = GunShapes[slot];

        // Gun body
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "GunBody";
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, shape.y * 0.3f, shape.z * 0.1f);
        body.transform.localScale    = shape;
        body.GetComponent<Renderer>().sharedMaterial = bodyMat;

        // Barrel extension
        GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        barrel.name = "Barrel";
        Destroy(barrel.GetComponent<Collider>());
        barrel.transform.SetParent(root.transform, false);
        barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        barrel.transform.localPosition = new Vector3(0f, shape.y * 0.35f, shape.z * 0.62f);
        barrel.transform.localScale    = new Vector3(0.025f, shape.z * 0.25f, 0.025f);
        barrel.GetComponent<Renderer>().sharedMaterial = detailMat;

        // Magazine
        GameObject mag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mag.name = "Magazine";
        Destroy(mag.GetComponent<Collider>());
        mag.transform.SetParent(root.transform, false);
        mag.transform.localPosition = new Vector3(0f, -shape.y * 0.25f, shape.z * 0.05f);
        mag.transform.localScale    = new Vector3(shape.x * 0.7f, shape.y * 0.55f, shape.z * 0.22f);
        mag.GetComponent<Renderer>().sharedMaterial = detailMat;

        // Muzzle dot
        GameObject muz = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        muz.name = "Muzzle";
        Destroy(muz.GetComponent<Collider>());
        muz.transform.SetParent(root.transform, false);
        muz.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        muz.transform.localPosition = new Vector3(0f, shape.y * 0.35f, shape.z * 0.76f);
        muz.transform.localScale    = new Vector3(0.028f, 0.018f, 0.028f);
        muz.GetComponent<Renderer>().sharedMaterial = muzzleMat;

        // Sight rail (AR only)
        if (slot == 2)
        {
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "SightRail";
            Destroy(rail.GetComponent<Collider>());
            rail.transform.SetParent(root.transform, false);
            rail.transform.localPosition = new Vector3(0f, shape.y * 0.54f, shape.z * 0.08f);
            rail.transform.localScale    = new Vector3(0.012f, 0.012f, shape.z * 0.68f);
            rail.GetComponent<Renderer>().sharedMaterial = detailMat;

            // Red-dot sight
            Material rdMat = new Material(unlit) { color = new Color(1f, 0.05f, 0.05f) };
            GameObject rd = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rd.name = "RedDot";
            Destroy(rd.GetComponent<Collider>());
            rd.transform.SetParent(rail.transform, false);
            rd.transform.localPosition = new Vector3(0f, 0.8f, 0.2f);
            rd.transform.localScale    = Vector3.one * 0.25f;
            rd.GetComponent<Renderer>().sharedMaterial = rdMat;
        }

        return root;
    }
}
