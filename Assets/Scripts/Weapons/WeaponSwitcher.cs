using System.Collections.Generic;
using UnityEngine.Rendering;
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
    private int currentIndex;
    private bool suspended;
    private Transform[] models;
    private float recoil;
    private readonly List<Material> modelMaterials = new();

    // ── Weapon names shown in HUD ─────────────────────────────────
    private static readonly string[] WeaponNames = { "PISTOL", "SHOTGUN", "ASSAULT RIFLE" };

    // ── Visual dimensions for each gun body ───────────────────────
    // (width, height, length in metres)
    private static readonly Vector3[] GunShapes =
    {
        new Vector3(0.058f, 0.066f, 0.19f),   // Pistol
        new Vector3(0.08f, 0.10f, 0.38f),   // Shotgun
        new Vector3(0.05f, 0.08f, 0.48f),   // AR
    };
    private static readonly Color[] GunColors =
    {
        new Color(0.32f, 0.34f, 0.36f),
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
        GameObject holder = new GameObject("Long Gun Holder");
        holder.transform.SetParent(cam.transform, false);
        holder.transform.localPosition = new Vector3(0.26f, -0.28f, 0.40f);

        models = new Transform[3];
        weaponObjects = new GameObject[3];
        controllers   = new MonoBehaviour[3];

        // ── Slot 0: Pistol ────────────────────────────────────────
        // Re-use any existing PistolController in scene, or create new
        PistolController existing = FindAnyObjectByType<PistolController>();
        if (existing != null)
        {
            weaponObjects[0] = existing.gameObject;
            controllers[0] = existing;
            foreach (Renderer renderer in existing.GetComponentsInChildren<Renderer>())
                renderer.enabled = false;
            foreach (Collider collider in existing.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            models[0] = BuildWeaponObject("Pistol", existing.transform, 0).transform;
            existing.SetViewModelMuzzle(models[0].Find("Muzzle"));
        }
        else
        {
            weaponObjects[0] = BuildWeaponObject("Pistol", holder.transform, 0);
            var pistol = weaponObjects[0].AddComponent<PistolController>();
            controllers[0] = pistol;
            models[0] = weaponObjects[0].transform;
            pistol.SetViewModelMuzzle(models[0].Find("Muzzle"));
        }

        // ── Slot 1: Shotgun ───────────────────────────────────────
        weaponObjects[1] = BuildWeaponObject("Shotgun", holder.transform, 1);
        weaponObjects[1].SetActive(false);
        controllers[1] = weaponObjects[1].AddComponent<ShotgunController>();

        // ── Slot 2: Assault Rifle ─────────────────────────────────
        weaponObjects[2] = BuildWeaponObject("AssaultRifle", holder.transform, 2);
        weaponObjects[2].SetActive(false);
        controllers[2] = weaponObjects[2].AddComponent<AssaultRifleController>();

        models[1] = weaponObjects[1].transform;
        models[2] = weaponObjects[2].transform;
        WeaponEvents.OnShotFired += AddRecoil;

        // Activate first weapon only
        for (int i = 0; i < 3; i++)
            SetWeaponActive(i, i == 0);

        ((PistolController)controllers[0]).PublishState();
        WeaponEvents.InvokeWeaponSwitched(WeaponNames[0]);
    }

    private void OnDestroy()
    {
        WeaponEvents.OnShotFired -= AddRecoil;
        foreach (Material material in modelMaterials) Destroy(material);
    }

    public void SetSuspended(bool active)
    {
        suspended = active;
        if (weaponObjects != null) SetWeaponActive(currentIndex, !active);
    }

    private void Update()
    {
        if (suspended || Time.timeScale == 0f) return;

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

    private void LateUpdate()
    {
        if (suspended || models == null || Time.timeScale == 0f) return;

        recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 6.5f);
        Transform model = models[currentIndex];
        model.localPosition = new Vector3(0f, 0.011f * recoil, -0.038f * recoil);
        model.localRotation = Quaternion.Euler(-3.5f * recoil, 0f, 0f);
    }

    private void AddRecoil()
    {
        float kick = currentIndex == 1 ? 1.45f : currentIndex == 2 ? 0.64f : 1f;
        recoil = Mathf.Min(1.6f, recoil + kick);
    }

    // ─────────────────────────────────────────────────────────────
    //  SWITCH
    // ─────────────────────────────────────────────────────────────

    private void SwitchTo(int index)
    {
        if (index == currentIndex || weaponObjects == null) return;
        models[currentIndex].SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        recoil = 0f;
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
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material body = MakeMaterial(shader, GunColors[slot], 0.28f);
        Material dark = MakeMaterial(shader, new Color(0.11f, 0.12f, 0.13f), 0.16f);
        Material hardware = MakeMaterial(shader, new Color(0.30f, 0.30f, 0.29f), 0.40f);

        GameObject root = new GameObject(weaponName + "_Model");
        root.transform.SetParent(parent, false);
        Transform model = root.transform;
        Vector3 shape = GunShapes[slot];
        MakePart("Receiver", PrimitiveType.Cube, model, new Vector3(0f, 0.026f, 0.09f), shape, body);
        MakePart("Barrel", PrimitiveType.Cylinder, model, new Vector3(0f, 0.050f, shape.z * 0.73f),
            new Vector3(0.030f, shape.z * 0.33f, 0.030f), hardware, new Vector3(90f, 0f, 0f));
        MakePart("Muzzle", PrimitiveType.Cylinder, model, new Vector3(0f, 0.050f, shape.z * 1.04f),
            new Vector3(0.042f, 0.020f, 0.042f), dark, new Vector3(90f, 0f, 0f));
        MakePart("Grip", PrimitiveType.Cube, model, new Vector3(0f, -0.045f, -0.035f),
            new Vector3(0.044f, 0.102f, 0.052f), dark, new Vector3(-16f, 0f, 0f));

        if (slot == 0)
        {
            MakePart("Slide", PrimitiveType.Cube, model, new Vector3(0f, 0.069f, 0.09f),
                new Vector3(0.059f, 0.037f, 0.22f), hardware);
            return root;
        }

        MakePart("Stock", PrimitiveType.Cube, model, new Vector3(0f, 0.003f, -0.19f),
            new Vector3(0.042f, 0.070f, 0.18f), dark);
        MakePart("Stock Pad", PrimitiveType.Cube, model, new Vector3(0f, -0.012f, -0.281f),
            new Vector3(0.053f, 0.107f, 0.028f), hardware);
        MakePart("Sight Base", PrimitiveType.Cube, model, new Vector3(0f, 0.079f, 0.041f),
            new Vector3(0.051f, 0.018f, 0.15f), hardware);

        if (slot == 1)
        {
            MakePart("Fore-end", PrimitiveType.Cube, model, new Vector3(0f, 0.013f, 0.28f),
                new Vector3(0.086f, 0.066f, 0.15f), body);
            for (int i = 0; i < 6; i++)
                MakePart("Grip Rib", PrimitiveType.Cube, model, new Vector3(0f, 0.008f, 0.22f + i * 0.022f),
                    new Vector3(0.091f, 0.071f, 0.009f), dark);
        }
        else
        {
            MakePart("Magazine", PrimitiveType.Cube, model, new Vector3(0f, -0.061f, 0.09f),
                new Vector3(0.043f, 0.12f, 0.072f), dark, new Vector3(12f, 0f, 0f));
            MakePart("Sight Housing", PrimitiveType.Cube, model, new Vector3(0f, 0.109f, 0.056f),
                new Vector3(0.049f, 0.047f, 0.078f), dark);
            MakePart("Sight Lens", PrimitiveType.Cube, model, new Vector3(0f, 0.109f, 0.016f),
                new Vector3(0.032f, 0.029f, 0.004f), hardware);
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 5; i++)
                    MakePart("Handguard Detail", PrimitiveType.Cube, model,
                        new Vector3(side * 0.028f, 0.035f, 0.17f + i * 0.026f),
                        new Vector3(0.008f, 0.029f, 0.014f), dark);
            }
        }
        return root;
    }

    private Material MakeMaterial(Shader shader, Color color, float smoothness)
    {
        Material material = new Material(shader) { color = color };
        material.SetFloat("_Smoothness", smoothness);
        modelMaterials.Add(material);
        return material;
    }

    private void MakePart(string name, PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale,
        Material material, Vector3 rotation = default)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = name;
        Collider collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.transform.localRotation = Quaternion.Euler(rotation);

        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
