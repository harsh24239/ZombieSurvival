using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// One-click builders for monster prefabs.
/// Menu: Tools > Build Realistic Zombie Prefab   (Pxltiger zombie)
///       Tools > Build Demon Monster Prefab      (Demon Horror Creature)
///       Tools > Build Creep Monster Prefab      (Creep Horror Creature)
/// Each builds an Animator Controller wired to AnimatedZombieController's
/// parameters (IsWalking, IsRunning, Attack, Hit, Die) and saves a
/// ready-to-spawn prefab into Assets/Prefabs/.
/// </summary>
public static class ZombiePrefabBuilder
{
    private const string ZombieFbx  = "Assets/Zombie/FBXs/Zombie1.FBX";
    private const string ZombieAnims= "Assets/Zombie/Animations";
    private const string DemonFbx   = "Assets/Demon Horror Creature with Weapon/Meshes/Demon.fbx";
    private const string CreepFbx   = "Assets/Creep Horror Creature/Meshes/Creep_mesh.fbx";

    // ─────────────────────────────────────────────────────────────
    //  MENU ITEMS
    // ─────────────────────────────────────────────────────────────

    [MenuItem("Tools/Build Realistic Zombie Prefab")]
    public static void BuildZombie()
    {
        BuildMonster(
            fbxPath:    null, // uses .anim files instead
            animFolder: ZombieAnims,
            clips: new ClipMap
            {
                idle = ("Z_Idle", true),
                walk = ("Z_Walk_InPlace", true),
                run  = ("Z_Run_InPlace", true),
                attack = ("Z_Attack", false),
                die  = ("Z_FallingBack", false)
            },
            fbxForClips: null,
            height: 2.0f,
            outPrefab: "Assets/Prefabs/Zombie_Realistic.prefab",
            ctrlPath:  "Assets/Prefabs/Zombie_Realistic.controller");
    }

    [MenuItem("Tools/Build Demon Monster Prefab")]
    public static void BuildDemon()
    {
        LoopFbxClips(DemonFbx, new[] { "Demon|Idle1", "Demon|Walk1", "Demon|Run1" });
        BuildMonster(
            fbxPath:    DemonFbx,
            animFolder: null,
            clips: new ClipMap
            {
                idle   = ("Demon|Idle1", true),
                walk   = ("Demon|Walk1", true),
                run    = ("Demon|Run1", true),
                attack = ("Demon|Punch1", false),
                hit    = ("Demon|Get-damage", false),
                die    = ("Demon|Death", false)
            },
            fbxForClips: DemonFbx,
            height: 2.6f,
            outPrefab: "Assets/Prefabs/Monster_Demon.prefab",
            ctrlPath:  "Assets/Prefabs/Monster_Demon.controller",
            materialPaths: new[] { "Assets/Demon Horror Creature with Weapon/Materials/Demon_default_mat.mat" });
    }

    [MenuItem("Tools/Build Creep Monster Prefab")]
    public static void BuildCreep()
    {
        LoopFbxClips(CreepFbx, new[] { "Creep|Idle1_Action", "Creep|Walk1_Action", "Creep|Walk2_Action" });
        BuildMonster(
            fbxPath:    CreepFbx,
            animFolder: null,
            clips: new ClipMap
            {
                idle   = ("Creep|Idle1_Action", true),
                walk   = ("Creep|Walk1_Action", true),
                run    = ("Creep|Walk2_Action", true),   // no run clip — fast walk
                attack = ("Creep|Bite_Action", false),
                die    = ("Creep|Death_Action", false)
            },
            fbxForClips: CreepFbx,
            height: 1.9f,
            outPrefab: "Assets/Prefabs/Monster_Creep.prefab",
            ctrlPath:  "Assets/Prefabs/Monster_Creep.controller",
            materialPaths: new[] { "Assets/Creep Horror Creature/Materials/Creep1_mat.mat" });
    }

    // ─────────────────────────────────────────────────────────────
    //  SHARED BUILDER
    // ─────────────────────────────────────────────────────────────

    private class ClipMap
    {
        public (string name, bool loop) idle, walk, run, attack, hit, die;
    }

    private static void BuildMonster(string fbxPath, string animFolder, ClipMap clips,
        string fbxForClips, float height, string outPrefab, string ctrlPath,
        string[] materialPaths = null)
    {
        GameObject baseGo;
        if (fbxPath != null)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) { Debug.LogError($"ZombiePrefabBuilder: Missing FBX {fbxPath}"); return; }
            baseGo = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        }
        else
        {
            baseGo = new GameObject("Zombie_Realistic");
            // Zombie uses its own configured prefab for materials
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Zombie/Prefabs/Zombie1.prefab");
            if (src != null)
            {
                Object.DestroyImmediate(baseGo);
                baseGo = (GameObject)PrefabUtility.InstantiatePrefab(src);
            }
        }
        baseGo.name = System.IO.Path.GetFileNameWithoutExtension(outPrefab);

        var controller = BuildController(clips, animFolder, fbxForClips, ctrlPath);

        var animator = baseGo.GetComponent<Animator>();
        if (animator == null) animator = baseGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;

        // Assign the pack's own textured materials before URP conversion
        if (materialPaths != null && materialPaths.Length > 0)
        {
            var packMats = materialPaths
                .Select(p => AssetDatabase.LoadAssetAtPath<Material>(p))
                .Where(m => m != null).ToArray();
            if (packMats.Length > 0)
                foreach (var r in baseGo.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = packMats;
        }

        if (fbxPath != null) FixMaterials(baseGo);

        NormalizeScale(baseGo, height);
        ApplyHorrorTint(baseGo, fbxPath);
        AddGlowingEyes(baseGo);
        OptimizeForPerformance(baseGo);

        var cap = baseGo.GetComponent<CapsuleCollider>();
        if (cap == null) cap = baseGo.AddComponent<CapsuleCollider>();
        cap.center = new Vector3(0f, height * 0.5f, 0f);
        cap.height = height;
        cap.radius = height * 0.2f;

        var rb = baseGo.GetComponent<Rigidbody>();
        if (rb == null) rb = baseGo.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity  = false;

        if (baseGo.GetComponent<ZombieHealth>() == null)
            baseGo.AddComponent<ZombieHealth>();

        if (baseGo.GetComponent<AnimatedZombieController>() == null)
            baseGo.AddComponent<AnimatedZombieController>();
        baseGo.GetComponent<AnimatedZombieController>().Configure(ZombieType.Standard, 1f, 1f);

        AssetDatabase.DeleteAsset(outPrefab);
        PrefabUtility.SaveAsPrefabAsset(baseGo, outPrefab);
        Object.DestroyImmediate(baseGo);

        Debug.Log($"ZombiePrefabBuilder: Created {outPrefab} — add it to ZombieSpawner!");
    }

    // ─────────────────────────────────────────────────────────────
    //  ANIMATOR CONTROLLER
    // ─────────────────────────────────────────────────────────────

    private static AnimatorController BuildController(ClipMap clips, string animFolder, string fbxForClips, string ctrlPath)
    {
        AnimationClip Load((string name, bool loop) c)
        {
            if (c.name == null) return null;
            string path = animFolder != null ? $"{animFolder}/{c.name}.anim" : fbxForClips;
            var clip = animFolder != null
                ? AssetDatabase.LoadAssetAtPath<AnimationClip>(path)
                : AssetDatabase.LoadAllAssetsAtPath(path)
                    .OfType<AnimationClip>()
                    .FirstOrDefault(x => !x.name.StartsWith("__preview") && x.name == c.name);
            if (clip == null)
            {
                Debug.LogWarning($"ZombiePrefabBuilder: Clip '{c.name}' not found in {path}");
                return null;
            }
            if (animFolder != null)
            {
                var s = AnimationUtility.GetAnimationClipSettings(clip);
                if (s.loopTime != c.loop)
                {
                    s.loopTime = c.loop;
                    AnimationUtility.SetAnimationClipSettings(clip, s);
                    EditorUtility.SetDirty(clip);
                }
            }
            return clip;
        }

        var idle   = Load(clips.idle);
        var walk   = Load(clips.walk);
        var run    = Load(clips.run);
        var attack = Load(clips.attack);
        var hit    = Load(clips.hit);
        var die    = Load(clips.die);

        if (walk == null) { Debug.LogError("ZombiePrefabBuilder: No walk clip — controller aborted"); return null; }

        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

        var root = ctrl.layers[0].stateMachine;
        root.states = new ChildAnimatorState[0];
        root.anyStateTransitions = new AnimatorStateTransition[0];
        root.entryTransitions = new AnimatorTransition[0];

        foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
        ctrl.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Attack",    AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Hit",       AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Die",       AnimatorControllerParameterType.Trigger);

        var idleS   = idle   != null ? AddState(root, "Idle",   idle,   new Vector2(0, 0))     : null;
        var walkS   = AddState(root, "Walk", walk, new Vector2(220, 0));
        var runS    = run    != null ? AddState(root, "Run",    run,    new Vector2(440, 0))   : null;
        var attackS = attack != null ? AddState(root, "Attack", attack, new Vector2(0, -140))  : null;
        var hitS    = hit    != null ? AddState(root, "Hit",    hit,    new Vector2(220, -140)) : null;
        var dieS    = die    != null ? AddState(root, "Die",    die,    new Vector2(440, -140)) : null;

        root.defaultState = idleS ?? walkS;

        if (idleS != null)
        {
            T(idleS, walkS, cond: c => c.AddCondition(AnimatorConditionMode.If, 0, "IsWalking"));
            T(walkS, idleS, cond: c => c.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking"));
        }
        if (runS != null)
        {
            T(walkS, runS, cond: c => c.AddCondition(AnimatorConditionMode.If, 0, "IsRunning"));
            T(runS, walkS, cond: c => c.AddCondition(AnimatorConditionMode.IfNot, 0, "IsRunning"));
        }
        if (attackS != null)
        {
            T(root, attackS, "Attack");
            T(attackS, walkS, exitTime: true);
        }
        if (hitS != null)
        {
            T(root, hitS, "Hit");
            T(hitS, walkS, exitTime: true);
        }
        if (dieS != null) T(root, dieS, "Die");

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    // Force loopTime on imported FBX clips via the model importer
    private static void LoopFbxClips(string fbxPath, string[] names)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        if (importer == null) return;

        var clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
        bool changed = false;
        foreach (var c in clips)
        {
            if (names.Contains(c.name) && !c.loopTime) { c.loopTime = true; changed = true; }
        }
        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  MATERIAL FIX (Built-in → URP, fixes pink)
    // ─────────────────────────────────────────────────────────────

    private static void FixMaterials(GameObject go)
    {
        var urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return;

        var converted = new Dictionary<Material, Material>();

        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m.shader.name.StartsWith("Universal Render Pipeline")) continue;

                if (!converted.TryGetValue(m, out var urpMat))
                {
                    urpMat = new Material(urpLit) { name = m.name + "_URP" };
                    urpMat.color = m.HasProperty("_Color") ? m.color : Color.white;
                    if (m.HasProperty("_MainTex"))
                    {
                        urpMat.mainTexture       = m.GetTexture("_MainTex");
                        urpMat.mainTextureOffset = m.GetTextureOffset("_MainTex");
                        urpMat.mainTextureScale  = m.GetTextureScale("_MainTex");
                    }
                    if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)
                    {
                        urpMat.SetTexture("_BumpMap", m.GetTexture("_BumpMap"));
                        urpMat.EnableKeyword("_NORMALMAP");
                    }
                    if (m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor") != Color.black)
                    {
                        urpMat.EnableKeyword("_EMISSION");
                        urpMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        urpMat.SetColor("_EmissionColor", m.GetColor("_EmissionColor"));
                        if (m.HasProperty("_EmissionMap"))
                            urpMat.SetTexture("_EmissionMap", m.GetTexture("_EmissionMap"));
                    }

                    converted[m] = urpMat;
                    string assetPath = $"Assets/Prefabs/{go.name}_{m.name}_URP.mat";
                    AssetDatabase.DeleteAsset(assetPath);
                    AssetDatabase.CreateAsset(urpMat, assetPath);
                }

                mats[i] = urpMat;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GLOWING EYES + SCALE
    // ─────────────────────────────────────────────────────────────

    private static void AddGlowingEyes(GameObject go)
    {
        var animator = go.GetComponent<Animator>();
        Transform head = animator != null && animator.isHuman
            ? animator.GetBoneTransform(HumanBodyBones.Head)
            : null;
        if (head == null)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name.ToLowerInvariant().Contains("head")) { head = t; break; }
            }
        }
        if (head == null) return;

        var eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
        {
            name = "Zombie_Eye_Glow"
        };
        eyeMat.color = new Color(1f, 0.08f, 0.05f);
        AssetDatabase.DeleteAsset("Assets/Prefabs/Zombie_Eye_Glow.mat");
        AssetDatabase.CreateAsset(eyeMat, "Assets/Prefabs/Zombie_Eye_Glow.mat");

        // Bones often carry their own scale (e.g. 100x on FBX imports) —
        // compensate per-axis using the head's world scale so eyes stay small.
        Vector3 ls = head.lossyScale;
        ls = new Vector3(
            Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
            Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
            Mathf.Max(0.0001f, Mathf.Abs(ls.z)));

        foreach (float side in new[] { -1f, 1f })
        {
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            eye.name = side < 0f ? "Eye_L" : "Eye_R";
            eye.transform.SetParent(head, false);
            eye.transform.localPosition = new Vector3(0.05f * side / ls.x, 0.02f / ls.y, 0.08f / ls.z);
            eye.transform.localScale    = new Vector3(0.04f / ls.x, 0.04f / ls.y, 0.04f / ls.z);
            eye.GetComponent<Renderer>().sharedMaterial = eyeMat;

            // Keep eye as emissive mesh only — point lights are expensive
            // (enable only if you want a faint glow, cull by distance in game)
        }
        // remove duplicate light code path — eyes stay emissive via Unlit material
    }

    private static void ApplyHorrorTint(GameObject go, string fbxPath)
    {
        if (fbxPath == null) return;
        bool isDemon = fbxPath.Contains("Demon");
        bool isCreep = fbxPath.Contains("Creep");
        if (!isDemon && !isCreep) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                m.SetFloat("_Smoothness", isDemon ? 0.28f : 0.22f);
                Color horror = isDemon ? new Color(0.60f, 0.14f, 0.10f) : new Color(0.38f, 0.30f, 0.30f);
                m.color = Color.Lerp(m.color, horror, 0.14f);
            }
        }
    }

    private static void OptimizeForPerformance(GameObject go)
    {
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            smr.updateWhenOffscreen = false;
            smr.skinnedMotionVectors = false;
        }
        var anim = go.GetComponent<Animator>();
        if (anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    private static void NormalizeScale(GameObject go, float targetHeight)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);

        float h = bounds.size.y;
        if (h <= 0.001f) return;

        float scale = targetHeight / h;
        go.transform.localScale = go.transform.localScale * scale;
    }

    // ─────────────────────────────────────────────────────────────
    //  STATE HELPERS
    // ─────────────────────────────────────────────────────────────

    private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector2 pos)
    {
        var s = sm.AddState(name, pos);
        s.motion = clip;
        s.writeDefaultValues = true;
        return s;
    }

    private static void T(AnimatorState from, AnimatorState to, System.Action<AnimatorStateTransition> cond = null, bool exitTime = false)
    {
        var t = new AnimatorStateTransition
        {
            destinationState   = to,
            hasExitTime        = exitTime,
            exitTime           = exitTime ? 0.95f : 0f,
            duration           = 0.1f,
            interruptionSource = TransitionInterruptionSource.None
        };
        cond?.Invoke(t);
        from.AddTransition(t);
    }

    private static void T(AnimatorStateMachine anyState, AnimatorState to, string trigger)
    {
        AnimatorStateTransition t = anyState.AddAnyStateTransition(to);
        t.hasExitTime        = false;
        t.duration           = 0.1f;
        t.interruptionSource = TransitionInterruptionSource.None;
        t.AddCondition(AnimatorConditionMode.If, 0, trigger);
    }
}
