using System.Collections;
using UnityEngine;

/// <summary>
/// Movie-style humanoid zombie skeleton built entirely at runtime.
/// 
/// Pose: hunched torso, arms outstretched FORWARD (classic zombie arms),
/// dragging asymmetric gait, heavy head loll, pulsing red eyes.
///
/// Variants:
///   Standard  – pale-green rot, medium speed
///   Runner    – orange-red, slim, fast walk with rapid arm swing
///   Tank      – dark purple, massive, bolts in skull, slow stomp
///   Crawler   – cyan-tinted, crouched low, slithers forward
/// </summary>
[DisallowMultipleComponent]
public class HumanoidZombieBuilder : MonoBehaviour
{
    // ── Skeleton transforms ──────────────────────────────────────
    private Transform hipRoot;
    private Transform torso, neck, head;
    private Transform armUpL, armLoL, handL;
    private Transform armUpR, armLoR, handR;
    private Transform legUpL, legLoL, footL;
    private Transform legUpR, legLoR, footR;

    // ── Rest (base) rotations set in BuildSkeleton ───────────────
    private Quaternion rTorso, rNeck, rHead;
    private Quaternion rArmUpL, rArmUpR;
    private Quaternion rArmLoL, rArmLoR;
    private Quaternion rLegUpL, rLegUpR;
    private Quaternion rLegLoL, rLegLoR;

    // ── Per-zombie personality (randomised at Build) ─────────────
    private float headSwayAmp;      // degrees, 15-35
    private bool  dragLeft;         // which leg drags
    private float raisedArmBonus;   // extra upward rotation on one arm
    private float staggerFreq;      // personal shamble frequency
    private float eyePulseOffset;   // replaces obsolete GetInstanceID()

    // ── Animation state ─────────────────────────────────────────
    private float  clock;
    private bool   attacking, flinching;
    private float  attackT, flinchT;

    // ── Materials ────────────────────────────────────────────────
    private Material skinMat, clothMat, eyeMat;
    private Light eyeLightL, eyeLightR;

    ZombieType myType;

    // ── Palette ──────────────────────────────────────────────────
    static readonly Color[] Skins = {
        new Color(0.50f,0.42f,0.33f),
        new Color(0.44f,0.36f,0.28f),
        new Color(0.58f,0.50f,0.40f),
        new Color(0.35f,0.28f,0.22f),
    };
    static readonly Color[] Clothes = {
        new Color(0.10f,0.09f,0.08f),
        new Color(0.16f,0.12f,0.10f),
        new Color(0.12f,0.14f,0.12f),
        new Color(0.18f,0.10f,0.10f),
    };

    // ─────────────────────────────────────────────────────────────
    //  PUBLIC API
    // ─────────────────────────────────────────────────────────────

    public void Build(ZombieType type)
    {
        myType = type;
        eyePulseOffset = Random.Range(0f, Mathf.PI * 2f); // unique phase per zombie
        MakeMaterials(type);
        BuildSkeleton(type);   // sets all rest rotations automatically
        AddEyes();
        EnsureCollider(type);
    }

    public void TriggerAttack()  { attacking = true;  attackT = 0f; }
    public void TriggerHitFlinch(){ flinching = true; flinchT = 0f; }

    // ─────────────────────────────────────────────────────────────
    //  MATERIALS
    // ─────────────────────────────────────────────────────────────

    void MakeMaterials(ZombieType type)
    {
        Shader lit   = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        Color skin = Color.Lerp(Skins[Random.Range(0, Skins.Length)],
                                new Color(0.22f,0.10f,0.10f), Random.Range(0.20f,0.45f));
        Color cloth = Clothes[Random.Range(0, Clothes.Length)];

        switch (type)
        {
            case ZombieType.Runner:  skin = Color.Lerp(skin, new Color(0.70f,0.18f,0.05f), 0.40f); break;
            case ZombieType.Tank:    skin = Color.Lerp(skin, new Color(0.20f,0.08f,0.28f), 0.45f); break;
            case ZombieType.Crawler: skin = Color.Lerp(skin, new Color(0.06f,0.26f,0.26f), 0.40f); break;
        }

        skinMat  = new Material(lit)   { color = skin  };
        clothMat = new Material(lit)   { color = cloth };
        eyeMat   = new Material(unlit) { color = new Color(1f,0.08f,0.02f) };
    }

    // ─────────────────────────────────────────────────────────────
    //  SKELETON
    // ─────────────────────────────────────────────────────────────

    void BuildSkeleton(ZombieType type)
    {
        // Per-zombie randomness
        headSwayAmp    = Random.Range(18f, 34f);
        dragLeft       = Random.value > 0.5f;
        raisedArmBonus = Random.Range(10f, 30f);  // one arm is higher
        staggerFreq    = Random.Range(1.7f, 2.5f);

        bool isTank    = type == ZombieType.Tank;
        bool isCrawler = type == ZombieType.Crawler;

        float torsoW = isTank ? 0.60f : 0.38f;
        float torsoH = isTank ? 0.68f : 0.54f;
        float scale  = isTank ? 1.45f : 1.00f;

        // Hip root (pivot near waist)
        hipRoot = new GameObject("HipRoot").transform;
        hipRoot.SetParent(transform, false);
        hipRoot.localPosition = Vector3.zero;

        // ── TORSO (hunched forward) ──────────────────────────────
        torso = Box("Torso", hipRoot, clothMat,
            new Vector3(0f, isCrawler ? 0.60f : 1.00f, 0f),
            new Vector3(torsoW, torsoH, 0.22f));
        torso.localRotation = Quaternion.Euler(isCrawler ? 55f : 28f, 0f, 0f);

        // ── NECK ─────────────────────────────────────────────────
        neck = Box("Neck", torso, skinMat,
            new Vector3(0f, 0.44f, 0f),
            new Vector3(0.11f, 0.16f, 0.11f));

        // ── HEAD (drooped forward) ───────────────────────────────
        float headS = isTank ? 1.30f : 1.00f;
        head = Box("Head", neck, skinMat,
            new Vector3(0f, 0.26f, 0f),
            new Vector3(0.26f * headS, 0.28f * headS, 0.26f * headS));
        head.localRotation = Quaternion.Euler(22f, Random.Range(-15f,15f), 0f);

        // Face detail
        AddFaceDetail(head, type);

        // Wounds, rot, exposed ribs, torn clothing
        AddWoundsAndDetails(torso, type);

        // ── ARMS — outstretched forward (zombie classic pose) ─────
        // Right arm raised slightly more (random)
        float baseArmFwd = -70f;

        armUpL = Box("ArmUp_L", torso, clothMat,
            new Vector3(-0.32f * scale, 0.30f, 0f),
            new Vector3(0.11f, 0.32f, 0.11f));
        armUpL.localRotation = Quaternion.Euler(baseArmFwd - raisedArmBonus, 0f, -12f);

        armLoL = Box("ArmLo_L", armUpL, skinMat,
            new Vector3(0f, -0.40f, 0f),
            new Vector3(0.09f, 0.28f, 0.09f));
        armLoL.localRotation = Quaternion.Euler(-14f, 0f, 0f);

        handL = Box("Hand_L", armLoL, skinMat,
            new Vector3(0f, -0.32f, 0f),
            new Vector3(0.11f, 0.13f, 0.07f));
        AddFingers(handL, true);

        armUpR = Box("ArmUp_R", torso, clothMat,
            new Vector3(0.32f * scale, 0.30f, 0f),
            new Vector3(0.11f, 0.32f, 0.11f));
        armUpR.localRotation = Quaternion.Euler(baseArmFwd, 0f, 12f);

        armLoR = Box("ArmLo_R", armUpR, skinMat,
            new Vector3(0f, -0.40f, 0f),
            new Vector3(0.09f, 0.28f, 0.09f));
        armLoR.localRotation = Quaternion.Euler(-14f, 0f, 0f);

        handR = Box("Hand_R", armLoR, skinMat,
            new Vector3(0f, -0.32f, 0f),
            new Vector3(0.11f, 0.13f, 0.07f));
        AddFingers(handR, false);

        // ── LEGS ─────────────────────────────────────────────────
        float legY   = isCrawler ? 0.28f : 0.70f;
        float legScl = isTank    ? 1.22f : 1.00f;

        legUpL = Box("LegUp_L", hipRoot, clothMat,
            new Vector3(-0.14f, legY, 0f),
            new Vector3(0.14f * legScl, 0.38f, 0.14f * legScl));

        legLoL = Box("LegLo_L", legUpL, clothMat,
            new Vector3(0f, -0.43f, 0f),
            new Vector3(0.11f * legScl, 0.36f, 0.11f * legScl));

        footL = Box("Foot_L", legLoL, clothMat,
            new Vector3(0f, -0.36f, 0.07f),
            new Vector3(0.12f * legScl, 0.08f, 0.24f));

        legUpR = Box("LegUp_R", hipRoot, clothMat,
            new Vector3(0.14f, legY, 0f),
            new Vector3(0.14f * legScl, 0.38f, 0.14f * legScl));

        legLoR = Box("LegLo_R", legUpR, clothMat,
            new Vector3(0f, -0.43f, 0f),
            new Vector3(0.11f * legScl, 0.36f, 0.11f * legScl));

        footR = Box("Foot_R", legLoR, clothMat,
            new Vector3(0f, -0.36f, 0.07f),
            new Vector3(0.12f * legScl, 0.08f, 0.24f));

        // Tank: bolts implanted in skull
        if (isTank)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material boltMat = new Material(unlit) { color = new Color(0.65f,0.65f,0.65f) };
            Sphere("BoltL", head, boltMat, new Vector3(-0.44f, 0.15f, 0f), 0.12f);
            Sphere("BoltR", head, boltMat, new Vector3( 0.44f, 0.15f, 0f), 0.12f);
        }

        // Store rest rotations AFTER we've set the initial poses
        CaptureRest();
    }

    void AddFaceDetail(Transform h, ZombieType type)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        Material darkSkin = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
            { color = Color.Lerp(skinMat.color, Color.black, 0.35f) };
        Material bloodMat = new Material(unlit) { color = new Color(0.45f, 0.03f, 0.03f) };
        Material boneMat  = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
            { color = new Color(0.75f, 0.72f, 0.60f) };

        // Brow ridge
        Sphere("Brow",  h, darkSkin, new Vector3(0f,    0.10f, 0.48f), 0.22f);
        Sphere("BrowL", h, darkSkin, new Vector3(-0.09f, 0.08f, 0.46f), 0.14f);
        Sphere("BrowR", h, darkSkin, new Vector3( 0.09f, 0.08f, 0.46f), 0.14f);

        // Cheekbones
        Sphere("CheekL", h, skinMat, new Vector3(-0.14f, -0.05f, 0.42f), 0.10f);
        Sphere("CheekR", h, skinMat, new Vector3( 0.14f, -0.05f, 0.42f), 0.10f);

        // Ears
        Sphere("EarL", h, darkSkin, new Vector3(-0.52f, 0.0f, 0.0f), 0.12f);
        Sphere("EarR", h, darkSkin, new Vector3( 0.52f, 0.0f, 0.0f), 0.12f);

        // Nose
        Sphere("Nose",    h, skinMat,  new Vector3(0f, -0.04f, 0.52f), 0.11f);
        Sphere("NoseTip", h, darkSkin, new Vector3(0f, -0.10f, 0.53f), 0.08f);

        // Jaw / mouth dropped open
        Box("Jaw", h, darkSkin, new Vector3(0f, -0.30f, 0.36f), new Vector3(0.56f, 0.16f, 0.20f));

        // Exposed teeth
        for (int t = 0; t < 5; t++)
        {
            float tx = -0.10f + t * 0.05f;
            Sphere($"Tooth{t}", h, boneMat, new Vector3(tx, -0.30f, 0.50f), 0.055f);
        }

        // Random face wound gash
        if (Random.value > 0.70f)
        {
            Box("FaceGash", h, bloodMat,
                new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.08f, 0.08f), 0.52f),
                new Vector3(0.28f, 0.04f, 0.02f));
        }

        // Missing / empty eye socket
        if (Random.value > 0.80f)
        {
            Sphere("EmptySocket", h,
                new Material(unlit) { color = Color.black },
                new Vector3(Random.value > 0.5f ? -0.10f : 0.10f, 0.06f, 0.50f), 0.07f);
        }
    }

    void AddEyes(Transform eyeParent = null)
    {
        if (head == null) return;
        Transform eyeL = EyeSphere("EyeL", head, new Vector3(-0.10f, 0.06f, 0.52f));
        Transform eyeR = EyeSphere("EyeR", head, new Vector3( 0.10f, 0.06f, 0.52f));

        eyeLightL = AddEyeLight(eyeL);
        eyeLightR = AddEyeLight(eyeR);
    }

    Transform EyeSphere(string n, Transform parent, Vector3 lp)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = n;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale = Vector3.one * 0.10f;
        go.GetComponent<Renderer>().sharedMaterial = eyeMat;

        // Dark pupil
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        GameObject pupil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pupil.name = n + "_Pupil";
        Destroy(pupil.GetComponent<Collider>());
        pupil.transform.SetParent(go.transform, false);
        pupil.transform.localPosition = new Vector3(0f, 0f, 0.55f);
        pupil.transform.localScale = Vector3.one * 0.38f;
        pupil.GetComponent<Renderer>().sharedMaterial =
            new Material(unlit) { color = Color.black };

        return go.transform;
    }

    Light AddEyeLight(Transform parent)
    {
        GameObject lg = new GameObject("EyeGlow");
        lg.transform.SetParent(parent, false);
        Light l = lg.AddComponent<Light>();
        l.type       = LightType.Point;
        l.color      = new Color(1f, 0.05f, 0.02f);
        l.intensity  = 0.9f;
        l.range      = 4.5f;
        return l;
    }

    void AddFingers(Transform hand, bool isLeft)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material darkSkin = new Material(lit) { color = Color.Lerp(skinMat.color, Color.black, 0.28f) };

        // 4 fingers
        for (int i = 0; i < 4; i++)
        {
            float xS = isLeft ? -1f : 1f;
            float x  = (i - 1.5f) * 0.028f * xS;
            float curl = Random.Range(-25f, 45f);

            GameObject f1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            f1.name = $"FingerUp_{i}";
            Destroy(f1.GetComponent<Collider>());
            f1.transform.SetParent(hand, false);
            f1.transform.localPosition    = new Vector3(x, -0.58f, 0f);
            f1.transform.localScale       = new Vector3(0.09f, 0.18f, 0.09f);
            f1.transform.localEulerAngles = new Vector3(curl, 0f, 0f);
            f1.GetComponent<Renderer>().sharedMaterial = skinMat;

            GameObject f2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            f2.name = $"FingerLo_{i}";
            Destroy(f2.GetComponent<Collider>());
            f2.transform.SetParent(f1.transform, false);
            f2.transform.localPosition    = new Vector3(0f, -0.95f, 0f);
            f2.transform.localScale       = new Vector3(0.85f, 0.85f, 0.85f);
            f2.transform.localEulerAngles = new Vector3(Random.Range(0f, 35f), 0f, 0f);
            f2.GetComponent<Renderer>().sharedMaterial = darkSkin;
        }

        // Thumb
        float tx = isLeft ? -0.48f : 0.48f;
        GameObject thumb = GameObject.CreatePrimitive(PrimitiveType.Cube);
        thumb.name = "Thumb";
        Destroy(thumb.GetComponent<Collider>());
        thumb.transform.SetParent(hand, false);
        thumb.transform.localPosition    = new Vector3(tx, -0.52f, 0.1f);
        thumb.transform.localScale       = new Vector3(0.12f, 0.16f, 0.10f);
        thumb.transform.localEulerAngles = new Vector3(-20f, isLeft ? -35f : 35f, isLeft ? 35f : -35f);
        thumb.GetComponent<Renderer>().sharedMaterial = skinMat;
    }

    /// <summary>Wound marks, rot patches, exposed ribs, torn clothing.</summary>
    void AddWoundsAndDetails(Transform torsoT, ZombieType type)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        Material bloodMat = new Material(unlit) { color = new Color(0.42f, 0.03f, 0.03f) };
        Material rotMat   = new Material(unlit) { color = new Color(0.17f, 0.14f, 0.07f) };
        Material boneMat  = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
            { color = new Color(0.72f, 0.70f, 0.58f) };

        // Bullet/bite wounds
        int wounds = Random.Range(0, 4);
        for (int i = 0; i < wounds; i++)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            w.name = $"Wound_{i}";
            Destroy(w.GetComponent<Collider>());
            w.transform.SetParent(torsoT, false);
            w.transform.localPosition = new Vector3(
                Random.Range(-0.42f, 0.42f), Random.Range(-0.35f, 0.35f),
                Random.value > 0.5f ? 0.52f : -0.52f);
            w.transform.localScale = Vector3.one * Random.Range(0.08f, 0.18f);
            w.GetComponent<Renderer>().sharedMaterial = bloodMat;
        }

        // Rot patches
        int rots = Random.Range(1, 4);
        for (int i = 0; i < rots; i++)
        {
            var r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            r.name = $"Rot_{i}";
            Destroy(r.GetComponent<Collider>());
            r.transform.SetParent(torsoT, false);
            r.transform.localPosition = new Vector3(
                Random.Range(-0.45f, 0.45f), Random.Range(-0.40f, 0.40f), 0.52f);
            r.transform.localScale = Vector3.one * Random.Range(0.10f, 0.22f);
            r.GetComponent<Renderer>().sharedMaterial = rotMat;
        }

        // Exposed ribs (20% chance)
        if (Random.value > 0.80f)
        {
            int ribs = Random.Range(2, 5);
            float side = Random.value > 0.5f ? -0.48f : 0.48f;
            for (int i = 0; i < ribs; i++)
            {
                var rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rib.name = $"Rib_{i}";
                Destroy(rib.GetComponent<Collider>());
                rib.transform.SetParent(torsoT, false);
                rib.transform.localPosition    = new Vector3(side, -0.15f + i * 0.12f, 0.1f);
                rib.transform.localScale       = new Vector3(0.30f, 0.04f, 0.06f);
                rib.transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(-15f, 15f));
                rib.GetComponent<Renderer>().sharedMaterial = boneMat;
            }
        }

        // Torn cloth strip
        var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        strip.name = "TornCloth";
        Destroy(strip.GetComponent<Collider>());
        strip.transform.SetParent(torsoT, false);
        strip.transform.localPosition    = new Vector3(Random.Range(-0.30f, 0.30f), -0.52f, 0.48f);
        strip.transform.localScale       = new Vector3(0.10f, 0.32f, 0.02f);
        strip.transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(-25f, 25f));
        strip.GetComponent<Renderer>().sharedMaterial = clothMat;
    }

    void EnsureCollider(ZombieType type)
    {
        CapsuleCollider cap = GetComponent<CapsuleCollider>() ?? gameObject.AddComponent<CapsuleCollider>();
        cap.center  = new Vector3(0f, type == ZombieType.Crawler ? 0.55f : 1.0f, 0f);
        cap.height  = type == ZombieType.Crawler ? 1.1f  : 2.0f;
        cap.radius  = type == ZombieType.Tank    ? 0.55f : 0.42f;
        cap.isTrigger = false;
    }

    // ─────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────

    Transform Box(string name, Transform parent, Material mat, Vector3 lp, Vector3 ls)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale    = ls;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    void Sphere(string name, Transform parent, Material mat, Vector3 lp, float size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale    = Vector3.one * size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    void CaptureRest()
    {
        rTorso  = torso  != null ? torso.localRotation  : Quaternion.identity;
        rNeck   = neck   != null ? neck.localRotation   : Quaternion.identity;
        rHead   = head   != null ? head.localRotation   : Quaternion.identity;
        rArmUpL = armUpL != null ? armUpL.localRotation : Quaternion.identity;
        rArmUpR = armUpR != null ? armUpR.localRotation : Quaternion.identity;
        rArmLoL = armLoL != null ? armLoL.localRotation : Quaternion.identity;
        rArmLoR = armLoR != null ? armLoR.localRotation : Quaternion.identity;
        rLegUpL = legUpL != null ? legUpL.localRotation : Quaternion.identity;
        rLegUpR = legUpR != null ? legUpR.localRotation : Quaternion.identity;
        rLegLoL = legLoL != null ? legLoL.localRotation : Quaternion.identity;
        rLegLoR = legLoR != null ? legLoR.localRotation : Quaternion.identity;
    }

    // ─────────────────────────────────────────────────────────────
    //  ANIMATION
    // ─────────────────────────────────────────────────────────────

    void Update()
    {
        if (hipRoot == null) return;

        ZombieController ctrl = GetComponent<ZombieController>();
        float spd = ctrl != null ? ctrl.MoveSpeed : 2.5f;

        clock += Time.deltaTime * (spd / 2.5f) * staggerFreq;

        // ── Flinch overrides ────────────────────────────────────
        if (flinching)
        {
            flinchT += Time.deltaTime;
            float ft = Mathf.Clamp01(flinchT / 0.30f);
            float fA = Mathf.Sin(ft * Mathf.PI) * -28f;
            if (torso != null) torso.localRotation = rTorso * Quaternion.Euler(fA, 0f, 0f);
            if (ft >= 1f) flinching = false;
            AnimateEyes();
            return;
        }

        // ── Attack lunge overrides ──────────────────────────────
        if (attacking)
        {
            attackT += Time.deltaTime;
            float at  = Mathf.Clamp01(attackT / 0.55f);
            float lunge = Mathf.Sin(at * Mathf.PI);

            if (armUpL != null) armUpL.localRotation = rArmUpL * Quaternion.Euler(-lunge * 40f, 0f, 0f);
            if (armUpR != null) armUpR.localRotation = rArmUpR * Quaternion.Euler(-lunge * 40f, 0f, 0f);
            if (armLoL != null) armLoL.localRotation = rArmLoL * Quaternion.Euler(-lunge * 20f, 0f, 0f);
            if (armLoR != null) armLoR.localRotation = rArmLoR * Quaternion.Euler(-lunge * 20f, 0f, 0f);
            if (torso  != null) torso.localRotation  = rTorso  * Quaternion.Euler(-lunge * 14f, 0f, 0f);
            if (at >= 1f) attacking = false;
            AnimateEyes();
            return;
        }

        // ── Normal shamble ──────────────────────────────────────
        float s = Mathf.Sin(clock);
        float c = Mathf.Cos(clock);

        // ── Torso: bob + side sway around its hunched rest ───────
        if (torso != null)
            torso.localRotation = rTorso * Quaternion.Euler(c * 2.5f, s * 3.5f, s * 1.8f);

        // ── Head: heavy loll side to side + droop ───────────────
        if (head != null)
            head.localRotation = rHead * Quaternion.Euler(s * 12f, s * headSwayAmp, c * 8f);

        // ── Arms: swing AROUND the forward-outstretched rest pose ─
        // Runner: faster arm pump; Tank: slow swing; others: loose hang
        float armSwing = myType == ZombieType.Runner ? 20f :
                         myType == ZombieType.Tank   ? 8f  : 14f;

        if (armUpL != null)
            armUpL.localRotation = rArmUpL * Quaternion.Euler(s * armSwing,  0f, c * 4f);
        if (armUpR != null)
            armUpR.localRotation = rArmUpR * Quaternion.Euler(-s * armSwing, 0f, c * 4f);

        // Elbow droops with arm swing
        float elbowDroop = 10f + Mathf.Abs(s) * 8f;
        if (armLoL != null) armLoL.localRotation = rArmLoL * Quaternion.Euler(elbowDroop, 0f, 0f);
        if (armLoR != null) armLoR.localRotation = rArmLoR * Quaternion.Euler(elbowDroop, 0f, 0f);

        // ── Legs: asymmetric drag gait ───────────────────────────
        // Normal leg has full swing; drag leg has 30% swing and no knee lift
        float legSwing = myType == ZombieType.Runner ? 38f :
                         myType == ZombieType.Tank   ? 22f : 30f;

        float swingL = dragLeft  ? s * legSwing * 0.28f : s * legSwing;
        float swingR = !dragLeft ? -s * legSwing * 0.28f : -s * legSwing;

        if (legUpL != null) legUpL.localRotation = rLegUpL * Quaternion.Euler(swingL, 0f, 0f);
        if (legUpR != null) legUpR.localRotation = rLegUpR * Quaternion.Euler(swingR, 0f, 0f);

        // Knee curl on the forward swing
        float curlL = dragLeft  ? 0f : Mathf.Max(0f, -s) * legSwing * 0.55f;
        float curlR = !dragLeft ? 0f : Mathf.Max(0f,  s) * legSwing * 0.55f;
        if (legLoL != null) legLoL.localRotation = rLegLoL * Quaternion.Euler(-curlL, 0f, 0f);
        if (legLoR != null) legLoR.localRotation = rLegLoR * Quaternion.Euler(-curlR, 0f, 0f);

        AnimateEyes();
    }

    void AnimateEyes()
    {
        float pulse = 0.7f + Mathf.Sin(Time.time * 4.0f + eyePulseOffset) * 0.3f;
        if (eyeLightL != null) eyeLightL.intensity = pulse;
        if (eyeLightR != null) eyeLightR.intensity = pulse;
    }
}
