using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a large post-apocalyptic city with:
///  - Hollow buildings with walkable interiors, doors you can enter/exit
///  - Flickering haunted window lights, blood smears, graffiti
///  - Abandoned cars, dead trees, burn barrels, debris
///  - Eerie fog atmosphere
/// </summary>
public class ProceduralMapGenerator : MonoBehaviour
{
    [Header("Map Size")]
    [SerializeField] private int   gridWidth = 20;
    [SerializeField] private int   gridDepth = 20;
    [SerializeField] private float cellSize  = 14f;

    [Header("Generation Toggles")]
    [SerializeField] private bool generateGround       = true;
    [SerializeField] private bool generateBuildings    = true;
    [SerializeField] private bool generateRoads        = true;
    [SerializeField] private bool generateBarricades   = true;
    [SerializeField] private bool generateStreetLights = true;
    [SerializeField] private bool generateDebris       = true;
    [SerializeField] private bool generateBurnBarrels  = true;

    [Header("Imported 3D Asset Prefabs (Optional)")]
    [Tooltip("Drag real 3D car prefabs here to spawn on roads")]
    [SerializeField] private GameObject[] carPrefabs;
    [Tooltip("Drag real 3D building/house prefabs here")]
    [SerializeField] private GameObject[] buildingPrefabs;
    [Tooltip("Drag real 3D prop/crate prefabs here")]
    [SerializeField] private GameObject[] propPrefabs;

    // ── Materials ─────────────────────────────────────────────────
    private Shader litShader, unlitShader;
    private Material roadMat, groundMat, concreteMat, metalMat, burnMat;
    private Material carBodyMat, carWindowMat, bloodMat, interiorFloorMat, interiorWallMat;
    private Material[] buildingVariants;

    // ─────────────────────────────────────────────────────────────

    private void Start()
    {
        litShader   = Shader.Find("Universal Render Pipeline/Lit")   ?? Shader.Find("Standard");
        unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        CreateMaterials();
        Generate();
        SetAtmosphere();
    }

    // ─────────────────────────────────────────────────────────────
    //  MATERIALS
    // ─────────────────────────────────────────────────────────────

    void CreateMaterials()
    {
        groundMat       = Lit(new Color(0.32f, 0.33f, 0.28f));
        roadMat         = Lit(new Color(0.26f, 0.26f, 0.27f));
        concreteMat     = Lit(new Color(0.55f, 0.53f, 0.48f));
        metalMat        = Lit(new Color(0.48f, 0.50f, 0.53f));
        burnMat         = Lit(new Color(0.24f, 0.18f, 0.13f));
        carBodyMat      = Lit(new Color(0.40f, 0.41f, 0.43f));
        carWindowMat    = Unlit(new Color(0.22f, 0.27f, 0.34f));
        bloodMat        = Unlit(new Color(0.45f, 0.04f, 0.04f));
        interiorFloorMat= Lit(new Color(0.42f, 0.38f, 0.31f));
        interiorWallMat = Lit(new Color(0.46f, 0.42f, 0.38f));

        buildingVariants = new Material[]
        {
            Lit(new Color(0.50f, 0.46f, 0.38f)),
            Lit(new Color(0.40f, 0.44f, 0.50f)),
            Lit(new Color(0.52f, 0.42f, 0.34f)),
            Lit(new Color(0.36f, 0.42f, 0.36f)),
            Lit(new Color(0.44f, 0.38f, 0.50f)),
            Lit(new Color(0.38f, 0.36f, 0.35f)),
        };
    }

    Material Lit(Color c)   => new Material(litShader)   { color = c };
    Material Unlit(Color c) => new Material(unlitShader) { color = c };

    // ─────────────────────────────────────────────────────────────
    //  ATMOSPHERE
    // ─────────────────────────────────────────────────────────────

    void SetAtmosphere()
    {
                RenderSettings.fog        = true;
        RenderSettings.fogMode    = FogMode.Exponential;
        RenderSettings.fogColor   = new Color(0.09f, 0.12f, 0.19f);
        RenderSettings.fogDensity = 0.0024f;
        RenderSettings.ambientLight = new Color(0.40f, 0.46f, 0.58f);
        RenderSettings.ambientIntensity = 1.45f;

        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (l.type == LightType.Directional)
            {
                l.color     = new Color(0.58f, 0.68f, 0.95f);
                l.intensity = 0.75f;
                l.shadows   = LightShadows.Soft;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  MAIN GENERATION
    // ─────────────────────────────────────────────────────────────

    void Generate()
    {
        float tw = gridWidth * cellSize;
        float td = gridDepth * cellSize;
        Vector3 off = new Vector3(-tw * 0.5f, 0f, -td * 0.5f);

        if (generateGround)
        {
            var g = Cube("Ground", transform);
            g.transform.position   = new Vector3(0f, -0.5f, 0f);
            g.transform.localScale = new Vector3(tw + 50f, 1f, td + 50f);
            Apply(g, groundMat);
        }

        for (int x = 0; x < gridWidth; x++)
        for (int z = 0; z < gridDepth; z++)
        {
            Vector3 orig   = off + new Vector3(x * cellSize, 0f, z * cellSize);
            Vector3 center = orig + new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);

            bool rx = (x % 3 == 0);
            bool rz = (z % 3 == 0);

            if (generateRoads && (rx || rz))
            {
                SpawnRoad(center, cellSize, rx, rz);
                if (generateStreetLights && Random.value > 0.25f)
                    SpawnStreetLight(center + RandXZ(4.2f));
                // Cars parked along the road edges, aligned with traffic
                if (!rx || !rz)
                {
                    if (Random.value > 0.45f) SpawnParkedCar(center, rx);
                    if (Random.value > 0.78f) SpawnParkedCar(center, rx);
                    if (Random.value > 0.45f) SpawnBloodPool(center + RandXZ(3f));
                }
                if (generateBarricades && !(rx && rz) && Random.value > 0.62f)
                    SpawnBarricades(center, rx);
            }
            else if (generateBuildings)
            {
                float r = Random.value;
                if (r > 0.12f)      SpawnBuilding(center, x, z);
                else if (r > 0.04f) SpawnRubbleLot(center);
                else                SpawnPark(center);

                if (generateBurnBarrels && Random.value > 0.74f)
                    SpawnBurnBarrel(center + RandXZ(3.5f));
                if (generateDebris && Random.value > 0.58f)
                    SpawnDebrisCluster(center + RandXZ(4f), Random.Range(2, 5));
                if (Random.value > 0.84f) SpawnDeadTree(center + RandXZ(4f));
            }
        }

        SpawnBoundaryWalls(tw, td);
    }

    // ─────────────────────────────────────────────────────────────
    //  ROAD
    // ─────────────────────────────────────────────────────────────

    void SpawnRoad(Vector3 center, float size, bool rx, bool rz)
    {
        var road = Cube("Road", transform);
        road.transform.position   = center + new Vector3(0f, -0.01f, 0f);
        road.transform.localScale = new Vector3(size, 0.05f, size);
        Apply(road, roadMat);

        // Centre lane stripe
        var line = Cube("RoadLine", road.transform);
        line.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        line.transform.localScale    = rx
            ? new Vector3(0.04f, 0.4f, 0.65f)
            : new Vector3(0.65f, 0.4f, 0.04f);
        Destroy(line.GetComponent<Collider>());
        Apply(line, Unlit(new Color(0.50f, 0.48f, 0.18f)));
    }

    // ─────────────────────────────────────────────────────────────
    //  BUILDING — hollow shell with walkable interior + door
    // ─────────────────────────────────────────────────────────────

    void SpawnBuilding(Vector3 center, int gx, int gz)
    {
        int   floors  = Random.Range(2, 8);
        float bw      = Random.Range(6f, 11f);   // building width  (X)
        float bd      = Random.Range(6f, 11f);   // building depth  (Z)
        float fh      = 3.2f;                     // floor height
        float wallT   = 0.35f;                    // wall thickness
        bool  haunted = Random.value > 0.40f;
        bool  walkable= Random.value > 0.75f;     // 25% enterable — stairs are heavy
        int   openFloors = walkable ? 2 : 1;      // floors the player can walk in

        Material extMat = buildingVariants[Random.Range(0, buildingVariants.Length)];
        Material intMat = interiorWallMat;

        GameObject bRoot = new GameObject($"Building_{gx}_{gz}");
        bRoot.transform.SetParent(transform);
        bRoot.transform.position = center;

        // ── Ground floor — hollow shell ───────────────────────────
        float gfH  = fh;
        float doorW = Mathf.Min(1.4f, bw * 0.25f);  // door opening width
        float doorH = 2.3f;                           // door opening height

        // Floor slab
        var floor = Cube("Floor", bRoot.transform);
        floor.transform.localPosition = new Vector3(0f, wallT * 0.5f, 0f);
        floor.transform.localScale    = new Vector3(bw, wallT, bd);
        Apply(floor, interiorFloorMat);

        // Ceiling slab — with stair hole when the 2nd floor is walkable
        if (walkable)
            BuildSlabWithStairHole(bRoot.transform, bw, bd, gfH, wallT, intMat);
        else
        {
            var ceil = Cube("Ceiling", bRoot.transform);
            ceil.transform.localPosition = new Vector3(0f, gfH - wallT * 0.5f, 0f);
            ceil.transform.localScale    = new Vector3(bw, wallT, bd);
            Apply(ceil, intMat);
        }

        // Back wall (full)
        WallSlab("WallBack",  bRoot.transform, extMat,
            new Vector3(0f,        gfH * 0.5f, -bd * 0.5f + wallT * 0.5f),
            new Vector3(bw, gfH, wallT));

        // Left wall (full)
        WallSlab("WallLeft",  bRoot.transform, extMat,
            new Vector3(-bw * 0.5f + wallT * 0.5f, gfH * 0.5f, 0f),
            new Vector3(wallT, gfH, bd));

        // Right wall (full)
        WallSlab("WallRight", bRoot.transform, extMat,
            new Vector3( bw * 0.5f - wallT * 0.5f, gfH * 0.5f, 0f),
            new Vector3(wallT, gfH, bd));

        // Front wall — split into left piece, right piece, lintel (creates door gap)
        float sideW    = (bw - doorW) * 0.5f;
        float lintelH  = gfH - doorH;

        if (sideW > 0.01f)
        {
            WallSlab("FrontLeft",  bRoot.transform, extMat,
                new Vector3(-doorW * 0.5f - sideW * 0.5f,  gfH * 0.5f,        bd * 0.5f - wallT * 0.5f),
                new Vector3(sideW, gfH, wallT));
            WallSlab("FrontRight", bRoot.transform, extMat,
                new Vector3( doorW * 0.5f + sideW * 0.5f,  gfH * 0.5f,        bd * 0.5f - wallT * 0.5f),
                new Vector3(sideW, gfH, wallT));
        }
        if (lintelH > 0.01f)
        {
            WallSlab("Lintel",     bRoot.transform, extMat,
                new Vector3(0f,  doorH + lintelH * 0.5f,  bd * 0.5f - wallT * 0.5f),
                new Vector3(doorW, lintelH, wallT));
        }

        // Door frame (dark trim)
        MakeNoColCube("DoorFrameL", bRoot.transform, Lit(new Color(0.09f,0.07f,0.05f)),
            new Vector3(-doorW * 0.5f - 0.07f, doorH * 0.5f, bd * 0.5f + 0.01f),
            new Vector3(0.10f, doorH, 0.12f));
        MakeNoColCube("DoorFrameR", bRoot.transform, Lit(new Color(0.09f,0.07f,0.05f)),
            new Vector3( doorW * 0.5f + 0.07f, doorH * 0.5f, bd * 0.5f + 0.01f),
            new Vector3(0.10f, doorH, 0.12f));
        MakeNoColCube("DoorFrameTop", bRoot.transform, Lit(new Color(0.09f,0.07f,0.05f)),
            new Vector3(0f, doorH + 0.07f, bd * 0.5f + 0.01f),
            new Vector3(doorW + 0.24f, 0.10f, 0.12f));

        // Iron gate — swung open beside the entrance
        SpawnGate(bRoot, doorW, doorH, bd);

        // Interior details
        SpawnInteriorDetails(bRoot.transform, bw, bd, gfH, wallT, haunted);

        // Extra blood inside walkable buildings
        if (walkable && Random.value > 0.35f)
            SpawnBloodPoolLocal(bRoot.transform, bw, bd, wallT + 0.02f);

        // ── Second floor — walkable, reached by stairs ────────────
        if (walkable)
            BuildSecondFloor(bRoot.transform, bw, bd, fh, wallT, extMat, intMat);

        // ── Floors above — solid exterior blocks ──────────────────
        if (floors > openFloors)
        {
            float baseY  = openFloors * fh;
            float upperH = (floors - openFloors) * fh;
            var upper = Cube("UpperFloors", bRoot.transform);
            upper.transform.localPosition = new Vector3(0f, baseY + upperH * 0.5f, 0f);
            upper.transform.localScale    = new Vector3(bw, upperH, bd);
            Apply(upper, extMat);

            // Upper floor windows
            AddUpperWindows(upper.transform, bw, upperH, bd, floors - openFloors, haunted);

            // Rooftop structures
            if (floors > 3)
            {
                MakeNoColCube("WaterTank", bRoot.transform,
                    concreteMat,
                    new Vector3(bw * 0.22f, baseY + upperH + 0.30f, bd * 0.22f),
                    new Vector3(bw * 0.22f, 0.60f, bd * 0.22f));
                MakeNoColCube("Antenna", bRoot.transform,
                    metalMat,
                    new Vector3(-bw * 0.22f, baseY + upperH + 0.90f, -bd * 0.22f),
                    new Vector3(0.05f, 1.80f, 0.05f));
            }
        }
        else
        {
            // Flat roof on top of the walkable 2nd floor
            var roof = Cube("Roof", bRoot.transform);
            roof.transform.localPosition = new Vector3(0f, openFloors * fh - wallT * 0.5f, 0f);
            roof.transform.localScale    = new Vector3(bw, wallT, bd);
            Apply(roof, intMat);
        }

        // Blood outside the entrance + wall smears
        if (Random.value > 0.35f)
            SpawnBloodPool(center + new Vector3(Random.Range(-2f, 2f), 0f, bd * 0.5f + Random.Range(0.5f, 2f)));

        int smears = haunted ? Random.Range(1, 3) : (Random.value > 0.5f ? 1 : 0);
        for (int i = 0; i < smears; i++)
            MakeNoColCube($"BloodSmear{i}", bRoot.transform,
                Unlit(new Color(0.38f, 0.02f, 0.02f)),
                new Vector3(Random.Range(-bw*0.35f, bw*0.35f), Random.Range(0.3f, gfH*0.6f), bd*0.5f + 0.05f),
                new Vector3(0.08f, Random.Range(0.2f,0.9f), 0.02f));
    }

    // ─────────────────────────────────────────────────────────────
    //  INTERIOR — stair hole, stairs, second floor, gate
    // ─────────────────────────────────────────────────────────────

    /// Builds the floor slab between floors with a rectangular hole where the stairs arrive.
    void BuildSlabWithStairHole(Transform parent, float bw, float bd, float y, float wallT, Material mat)
    {
        // Hole: 2.4 wide (X) x 1.4 deep (Z), left-of-center, centered on z=0
        float hx0 = -bw * 0.5f + 0.6f;
        float hx1 = hx0 + 2.4f;
        float hz0 = -0.7f;
        float hz1 =  0.7f;
        float slabY = y - wallT * 0.5f;

        // Front strip (z: -bd/2 → hz0)
        SlabAt(parent, "SlabFront", mat,
            new Vector3(0f, slabY, (-bd * 0.5f + hz0) * 0.5f),
            new Vector3(bw, wallT, hz0 + bd * 0.5f));
        // Back strip (z: hz1 → bd/2)
        SlabAt(parent, "SlabBack", mat,
            new Vector3(0f, slabY, (hz1 + bd * 0.5f) * 0.5f),
            new Vector3(bw, wallT, bd * 0.5f - hz1));
        // Left of hole (x: -bw/2 → hx0)
        SlabAt(parent, "SlabLeft", mat,
            new Vector3((-bw * 0.5f + hx0) * 0.5f, slabY, 0f),
            new Vector3(hx0 + bw * 0.5f, wallT, hz1 - hz0));
        // Right of hole (x: hx1 → bw/2)
        SlabAt(parent, "SlabRight", mat,
            new Vector3((hx1 + bw * 0.5f) * 0.5f, slabY, 0f),
            new Vector3(bw * 0.5f - hx1, wallT, hz1 - hz0));

        // Staircase rising through the hole (along -X): bottom at the hole's
        // right edge on the ground floor, top emerges at the left edge onto
        // the 2nd-floor slab.
        // Visual steps (no collider — performance) + single sloped ramp collider
        int   nSteps = 12;
        float rise   = y / nSteps;
        float run    = (hx1 - hx0) / nSteps;
        for (int i = 0; i < nSteps; i++)
        {
            var step = Cube($"Stair{i}", parent);
            Destroy(step.GetComponent<Collider>()); // visual only
            step.transform.localPosition = new Vector3(
                hx1 - run * (i + 0.5f), rise * (i + 0.5f), 0f);
            step.transform.localScale = new Vector3(run, rise, 1.3f);
            Apply(step, interiorFloorMat);
        }
        // Single ramp collider for walking
        float dx = hx1 - hx0;
        float len = Mathf.Sqrt(dx*dx + y*y);
        float ang = Mathf.Atan2(y, dx) * Mathf.Rad2Deg;
        var ramp = new GameObject("StairRamp");
        ramp.transform.SetParent(parent, false);
        ramp.transform.localPosition = new Vector3((hx0+hx1)*0.5f, y*0.5f, 0f);
        ramp.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
        var bc = ramp.AddComponent<BoxCollider>();
        bc.center = Vector3.zero;
        bc.size = new Vector3(len, 0.12f, 1.2f);
    }

    void SlabAt(Transform parent, string n, Material mat, Vector3 lp, Vector3 ls)
    {
        var s = Cube(n, parent);
        s.transform.localPosition = lp;
        s.transform.localScale    = ls;
        Apply(s, mat);
    }

    /// Second walkable floor: walls, interior light, railing around the stair hole.
    void BuildSecondFloor(Transform parent, float bw, float bd, float fh, float wallT, Material extMat, Material intMat)
    {
        float y0 = fh;                    // 2nd floor level
        float yC = y0 + fh * 0.5f;        // wall center height

        // Perimeter walls (full — windows are decorative quads outside)
        WallSlab("F2WallBack",  parent, extMat, new Vector3(0f, yC, -bd * 0.5f + wallT * 0.5f), new Vector3(bw, fh, wallT));
        WallSlab("F2WallLeft",  parent, extMat, new Vector3(-bw * 0.5f + wallT * 0.5f, yC, 0f), new Vector3(wallT, fh, bd));
        WallSlab("F2WallRight", parent, extMat, new Vector3( bw * 0.5f - wallT * 0.5f, yC, 0f), new Vector3(wallT, fh, bd));

        // Front wall with a big window opening so you can look down at the street
        float winW = bw * 0.5f;
        float winH = 1.4f;
        float sill = 0.9f;
        float sideFW = (bw - winW) * 0.5f;
        WallSlab("F2FrontL", parent, extMat, new Vector3(-winW * 0.5f - sideFW * 0.5f, yC, bd * 0.5f - wallT * 0.5f), new Vector3(sideFW, fh, wallT));
        WallSlab("F2FrontR", parent, extMat, new Vector3( winW * 0.5f + sideFW * 0.5f, yC, bd * 0.5f - wallT * 0.5f), new Vector3(sideFW, fh, wallT));
        WallSlab("F2Sill",   parent, extMat, new Vector3(0f, y0 + sill * 0.5f, bd * 0.5f - wallT * 0.5f), new Vector3(winW, sill, wallT));
        WallSlab("F2Header", parent, extMat, new Vector3(0f, y0 + sill + winH + (fh - sill - winH) * 0.5f, bd * 0.5f - wallT * 0.5f), new Vector3(winW, fh - sill - winH, wallT));

        // Railing around the stair hole (hole: hx -bw/2+0.6 .. +2.4, z ±0.7)
        float hx0 = -bw * 0.5f + 0.6f;
        float hx1 = hx0 + 2.4f;
        Material railMat = metalMat;
        WallSlab("RailFront", parent, railMat, new Vector3((hx0 + hx1) * 0.5f, y0 + 0.5f,  0.7f), new Vector3(2.4f, 1.0f, 0.06f));
        WallSlab("RailBack",  parent, railMat, new Vector3((hx0 + hx1) * 0.5f, y0 + 0.5f, -0.7f), new Vector3(2.4f, 1.0f, 0.06f));
        WallSlab("RailRight", parent, railMat, new Vector3(hx1, y0 + 0.5f, 0f), new Vector3(0.06f, 1.0f, 1.4f));

        // Interior light + blood + debris
        GameObject ilGO = new GameObject("F2Light");
        ilGO.transform.SetParent(parent, false);
        ilGO.transform.localPosition = new Vector3(0f, y0 + fh - 0.5f, 0f);
        Light il = ilGO.AddComponent<Light>();
        il.type = LightType.Point;
        il.range = Mathf.Max(bw, bd) * 1.2f;
        il.shadows = LightShadows.None;
        il.color = new Color(0.95f, 0.85f, 0.60f);
        il.intensity = 0.8f;

        if (Random.value > 0.4f)
            SpawnBloodPoolLocal(parent, bw, bd, y0 + wallT + 0.02f);
    }

    /// Iron gate hinged beside the door, swung open against the wall.
    void SpawnGate(GameObject bRoot, float doorW, float doorH, float bd)
    {
        var hinge = new GameObject("Gate");
        hinge.transform.SetParent(bRoot.transform, false);
        hinge.transform.localPosition = new Vector3(-doorW * 0.5f, doorH * 0.5f, bd * 0.5f + 0.18f);
        hinge.transform.localRotation = Quaternion.Euler(0f, 118f, 0f); // swung open

        int bars = Mathf.Max(4, Mathf.RoundToInt(doorW / 0.25f));
        for (int i = 0; i < bars; i++)
        {
            var bar = Cube("GateBar", hinge.transform);
            bar.transform.localPosition = new Vector3((i + 0.5f) / bars * doorW, 0f, 0f);
            bar.transform.localScale    = new Vector3(0.05f, doorH * 0.96f, 0.05f);
            Apply(bar, metalMat);
        }
        foreach (float hy in new[] { 0.28f, -0.28f })
        {
            var cross = Cube("GateCross", hinge.transform);
            cross.transform.localPosition = new Vector3(doorW * 0.5f, doorH * hy, 0f);
            cross.transform.localScale    = new Vector3(doorW, 0.06f, 0.05f);
            Apply(cross, metalMat);
        }
    }

    /// Blood pool on a building floor (local space inside a building root).
    void SpawnBloodPoolLocal(Transform parent, float bw, float bd, float y)
    {
        for (int i = 0; i < Random.Range(1, 4); i++)
        {
            var s = Cube("InteriorBlood", parent);
            s.transform.localPosition = new Vector3(
                Random.Range(-bw * 0.3f, bw * 0.3f), y, Random.Range(-bd * 0.3f, bd * 0.3f));
            s.transform.localEulerAngles = new Vector3(0f, Random.Range(0f, 360f), 0f);
            s.transform.localScale = new Vector3(Random.Range(0.4f, 1.4f), 0.02f, Random.Range(0.3f, 1.1f));
            Destroy(s.GetComponent<Collider>());
            Apply(s, bloodMat);
        }
    }

    void SpawnInteriorDetails(Transform bRoot, float bw, float bd, float gfH, float wallT, bool haunted)
    {
        // Interior floor light
        GameObject ilGO = new GameObject("InteriorLight");
        ilGO.transform.SetParent(bRoot, false);
        ilGO.transform.localPosition = new Vector3(0f, gfH - 0.5f, 0f);
        Light il = ilGO.AddComponent<Light>();
        il.type      = LightType.Point;
        il.range     = Mathf.Max(bw, bd) * 1.2f;
        il.shadows   = LightShadows.None;

        if (haunted)
        {
            il.color     = new Color(0.85f, 0.30f, 0.25f);
            il.intensity = 1.1f;
            // Only light a fraction of interiors as real flicker lights
            if (Random.value > 0.3f) ilGO.AddComponent<FlickerLight>();

            // Blood pool on interior floor
            MakeNoColCube("InteriorBlood", bRoot,
                Unlit(new Color(0.35f, 0.02f, 0.02f)),
                new Vector3(Random.Range(-bw*0.25f, bw*0.25f), wallT+0.02f, Random.Range(-bd*0.25f, bd*0.25f)),
                new Vector3(Random.Range(0.4f,1.2f), 0.02f, Random.Range(0.3f,1.0f)));

            // A few debris pieces inside
            for (int i = 0; i < Random.Range(2,5); i++)
                MakeNoColCube($"Debris{i}", bRoot,
                    Lit(new Color(0.15f,0.12f,0.10f)),
                    new Vector3(Random.Range(-bw*0.3f,bw*0.3f), wallT+0.15f, Random.Range(-bd*0.3f,bd*0.3f)),
                    new Vector3(Random.Range(0.2f,0.8f), Random.Range(0.1f,0.5f), Random.Range(0.2f,0.8f)));
        }
        else
        {
            il.color     = new Color(0.95f, 0.88f, 0.65f);
            il.intensity = 0.9f;

            // Even normal buildings show signs of violence
            if (Random.value > 0.4f)
                MakeNoColCube("InteriorBlood", bRoot,
                    Unlit(new Color(0.35f, 0.02f, 0.02f)),
                    new Vector3(Random.Range(-bw*0.25f, bw*0.25f), wallT+0.02f, Random.Range(-bd*0.25f, bd*0.25f)),
                    new Vector3(Random.Range(0.4f,1.2f), 0.02f, Random.Range(0.3f,1.0f)));
        }
    }

    void WallSlab(string name, Transform parent, Material mat, Vector3 lp, Vector3 ls)
    {
        var w = Cube(name, parent);
        w.transform.localPosition = lp;
        w.transform.localScale    = ls;
        Apply(w, mat);
    }

    void AddUpperWindows(Transform bt, float bw, float h, float bd, int floors, bool haunted)
    {
        for (int f = 0; f < floors; f++)
        {
            float yL = -0.5f + (f + 0.55f) / floors;
            int wc   = Mathf.Clamp(Mathf.RoundToInt(bw / 2.2f), 1, 4);

            for (int w = 0; w < wc; w++)
            {
                float xL     = -0.5f + (w + 0.5f) / wc;
                bool  broken = Random.value > 0.5f;

                if (haunted && !broken)
                {
                    bool red = Random.value > 0.4f;
                    MakeNoColCube($"WinGlow_{f}_{w}", bt,
                        Unlit(red ? new Color(0.65f,0.04f,0.04f) : new Color(0.55f,0.38f,0.10f)),
                        new Vector3(xL, yL, 0.502f),
                        new Vector3(0.08f, 0.07f, 0.008f));

                    if (Random.value > 0.65f)
                    {
                        GameObject wlGO = new GameObject($"WinLight_{f}_{w}");
                        wlGO.transform.SetParent(bt, false);
                        wlGO.transform.localPosition = new Vector3(xL * bw, yL * h, bd * 0.55f);
                        Light wl = wlGO.AddComponent<Light>();
                        wl.type = LightType.Point; wl.range = 5f;
                        wl.intensity = 0.50f;
                        wl.color = red ? new Color(1f,0.05f,0.05f) : new Color(0.9f,0.55f,0.15f);
                        wl.shadows = LightShadows.None;
                        if (Random.value > 0.5f) wlGO.AddComponent<FlickerLight>();
                    }
                }
                else
                {
                    bool lit = !broken && Random.value > 0.5f;
                    MakeNoColCube($"Window_{f}_{w}", bt,
                        Unlit(lit ? new Color(0.75f,0.68f,0.32f) : new Color(0.05f,0.05f,0.06f)),
                        new Vector3(xL, yL, 0.502f),
                        new Vector3(0.09f, 0.08f, 0.008f));
                }
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  STREET LIGHT
    // ─────────────────────────────────────────────────────────────

    void SpawnStreetLight(Vector3 pos)
    {
        var root = new GameObject("StreetLight");
        root.transform.SetParent(transform);
        root.transform.position = pos;

        var pole = Cube("Pole", root.transform);
        pole.transform.localPosition = new Vector3(0f, 3.5f, 0f);
        pole.transform.localScale    = new Vector3(0.09f, 7f, 0.09f);
        Apply(pole, metalMat);

        var arm = Cube("Arm", root.transform);
        arm.transform.localPosition  = new Vector3(0.7f, 6.9f, 0f);
        arm.transform.localScale     = new Vector3(1.4f, 0.08f, 0.08f);
        Apply(arm, metalMat);

        var lamp = Cube("Lamp", root.transform);
        lamp.transform.localPosition = new Vector3(1.35f, 6.72f, 0f);
        lamp.transform.localScale    = new Vector3(0.25f, 0.16f, 0.25f);
        Apply(lamp, Lit(new Color(0.14f,0.13f,0.10f)));

        var glow = Sphere("LampGlow", root.transform);
        glow.transform.localPosition = new Vector3(1.35f, 6.62f, 0f);
        glow.transform.localScale    = Vector3.one * 0.22f;
        Apply(glow, Unlit(new Color(0.92f,0.68f,0.12f)));

        var lGO = new GameObject("Light");
        lGO.transform.SetParent(root.transform);
        lGO.transform.localPosition = new Vector3(1.35f, 6.5f, 0f);
        var l = lGO.AddComponent<Light>();
        l.type      = LightType.Point;
        l.range     = 18f;
        l.intensity = Random.value > 0.25f ? 3.0f : 1.2f;
        l.color     = new Color(0.98f, 0.82f, 0.45f);
        l.shadows   = LightShadows.None;
        // Only ~35% become real dynamic lights; rest are emissive-only (perf)
        if (Random.value > 0.65f) l.enabled = false;
        if (l.enabled && Random.value > 0.58f) lGO.AddComponent<FlickerLight>();
    }

    // ─────────────────────────────────────────────────────────────
    //  ABANDONED CAR
    // ─────────────────────────────────────────────────────────────

    /// Car parked at the road edge, facing along the road (not random).
    void SpawnParkedCar(Vector3 center, bool alongX)
    {
        float lane  = (Random.value > 0.5f ? 1f : -1f) * cellSize * 0.31f;
        float along = Random.Range(-cellSize * 0.22f, cellSize * 0.22f);
        Vector3 pos = center + (alongX
            ? new Vector3(along, 0f, lane)
            : new Vector3(lane, 0f, along));
        float yaw = alongX
            ? (Random.value > 0.5f ? 0f : 180f)
            : (Random.value > 0.5f ? 90f : 270f);
        SpawnAbandonedCar(pos, yaw);
    }

    void SpawnAbandonedCar(Vector3 pos, float yaw)
    {
        bool burnt = Random.value > 0.55f;

        if (carPrefabs != null && carPrefabs.Length > 0)
        {
            GameObject selectedPrefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
            if (selectedPrefab != null)
            {
                GameObject carInstance = Instantiate(selectedPrefab, pos, Quaternion.Euler(0f, yaw, 0f), transform);
                carInstance.name = "AbandonedCar_Real";

                if (carInstance.GetComponent<Collider>() == null)
                {
                    BoxCollider bc = carInstance.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.6f, 0f);
                    bc.size = new Vector3(2f, 1.3f, 4.2f);
                }

                if (burnt)
                {
                    var fGO = new GameObject("FireGlow");
                    fGO.transform.SetParent(carInstance.transform, false);
                    fGO.transform.localPosition = new Vector3(0f, 1.0f, 0.8f);
                    var fl = fGO.AddComponent<Light>();
                    fl.type = LightType.Point; fl.range = 7f; fl.intensity = 0.60f;
                    fl.color = new Color(1f, 0.32f, 0.05f); fl.shadows = LightShadows.None;
                    fGO.AddComponent<FlickerLight>();
                }
                return;
            }
        }

        // Fallback procedural car
        var car = new GameObject("AbandonedCar");
        car.transform.SetParent(transform);
        car.transform.position    = pos;
        car.transform.eulerAngles = new Vector3(0f, yaw, 0f);

        Material bodyM = burnt ? Lit(new Color(0.13f,0.10f,0.08f)) : carBodyMat;

        var body = Cube("Body", car.transform);
        body.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        body.transform.localScale    = new Vector3(1.8f, 0.60f, 3.8f);
        Apply(body, bodyM);

        var cabin = Cube("Cabin", car.transform);
        cabin.transform.localPosition = new Vector3(0f, 0.92f, -0.12f);
        cabin.transform.localScale    = new Vector3(1.6f, 0.55f, 1.9f);
        Apply(cabin, bodyM);

        MakeNoColCube("Windshield", body.transform, carWindowMat,
            new Vector3(0f, 0.72f, 0.52f), new Vector3(0.82f, 0.52f, 0.04f));

        foreach (var wp in new[]{
            new Vector3(-1.0f,-0.26f, 1.2f), new Vector3(1.0f,-0.26f, 1.2f),
            new Vector3(-1.0f,-0.26f,-1.2f), new Vector3(1.0f,-0.26f,-1.2f)})
        {
            var wh = Cylinder("Wheel", car.transform);
            wh.transform.localPosition = wp;
            wh.transform.localRotation = Quaternion.Euler(0f,0f,90f);
            wh.transform.localScale    = new Vector3(0.33f,0.14f,0.33f);
            Apply(wh, Lit(new Color(0.09f,0.09f,0.09f)));
        }

        if (burnt)
        {
            var fGO = new GameObject("FireGlow");
            fGO.transform.SetParent(car.transform);
            fGO.transform.localPosition = new Vector3(0f, 1.1f, 1.5f);
            var fl = fGO.AddComponent<Light>();
            fl.type = LightType.Point; fl.range = 7f; fl.intensity = 0.55f;
            fl.color = new Color(1f, 0.30f, 0.05f); fl.shadows = LightShadows.None;
            fGO.AddComponent<FlickerLight>();
        }

        var col = car.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.55f, 0f);
        col.size   = new Vector3(1.9f, 1.2f, 3.9f);
    }

    // ─────────────────────────────────────────────────────────────
    //  BLOOD / TREES / PROPS
    // ─────────────────────────────────────────────────────────────

    void SpawnBloodPool(Vector3 pos)
    {
        for (int i = 0; i < Random.Range(1, 5); i++)
        {
            var s = Cube("Blood", transform);
            s.transform.position   = pos + new Vector3(Random.Range(-0.9f,0.9f), 0.01f, Random.Range(-0.9f,0.9f));
            s.transform.eulerAngles= new Vector3(0f, Random.Range(0f,360f), 0f);
            s.transform.localScale = new Vector3(Random.Range(0.3f,1.3f), 0.02f, Random.Range(0.3f,1.1f));
            Destroy(s.GetComponent<Collider>());
            Apply(s, bloodMat);
        }
    }

    void SpawnDeadTree(Vector3 pos)
    {
        var darkWood = Lit(new Color(0.28f, 0.21f, 0.15f));
        var t = new GameObject("DeadTree");
        t.transform.SetParent(transform);
        t.transform.position = pos;

        var trunk = Cylinder("Trunk", t.transform);
        trunk.transform.localPosition = new Vector3(0f, 2f, 0f);
        trunk.transform.localScale    = new Vector3(0.18f, 2f, 0.18f);
        Apply(trunk, darkWood);

        int branches = Random.Range(2, 5);
        for (int i = 0; i < branches; i++)
        {
            float angle = 360f / branches * i + Random.Range(-25f, 25f);
            var b = Cylinder($"Branch{i}", t.transform);
            b.transform.localPosition    = new Vector3(0f, 3.5f + Random.Range(0f,1.2f), 0f);
            b.transform.localEulerAngles = new Vector3(Random.Range(20f,55f), angle, 0f);
            b.transform.localScale       = new Vector3(0.06f, 0.75f, 0.06f);
            Apply(b, darkWood);
        }
    }

    void SpawnPark(Vector3 center)
    {
        var patch = Cube("DarkGrass", transform);
        patch.transform.position   = center + new Vector3(0f, 0.01f, 0f);
        patch.transform.localScale = new Vector3(cellSize - 1f, 0.04f, cellSize - 1f);
        Apply(patch, Lit(new Color(0.18f, 0.28f, 0.15f)));
        Destroy(patch.GetComponent<Collider>());
        SpawnDeadTree(center + RandXZ(3.5f));
        if (Random.value > 0.5f) SpawnDeadTree(center + RandXZ(4.5f));
        SpawnDebrisCluster(center + RandXZ(2f), 3);
    }

    void SpawnRubbleLot(Vector3 center)
    {
        SpawnDebrisCluster(center, Random.Range(5, 12));
        if (Random.value > 0.5f) SpawnBurnBarrel(center + RandXZ(2f));
    }

    void SpawnBarricades(Vector3 center, bool alongX)
    {
        for (int i = 0; i < Random.Range(1, 4); i++)
        {
            float off = Random.Range(-cellSize * 0.3f, cellSize * 0.3f);
            Vector3 p = center + (alongX
                ? new Vector3(off, 0f, cellSize * 0.35f)
                : new Vector3(cellSize * 0.35f, 0f, off));
            var bar = Cube("Barricade", transform);
            bar.transform.position    = p + new Vector3(0f, 0.5f, 0f);
            bar.transform.eulerAngles = new Vector3(0f, Random.Range(-25f,25f) + (alongX?0f:90f), 0f);
            bar.transform.localScale  = new Vector3(0.14f, 1.0f, 1.8f);
            Apply(bar, concreteMat);
        }
    }

    void SpawnDebrisCluster(Vector3 center, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = center + new Vector3(Random.Range(-2.5f,2.5f), 0f, Random.Range(-2.5f,2.5f));
            float s = Random.Range(0.15f, 0.65f);
            var d = Cube("Debris", transform);
            d.transform.position    = p + new Vector3(0f, s * 0.5f, 0f);
            d.transform.eulerAngles = new Vector3(0f, Random.Range(0f,360f), Random.Range(-15f,15f));
            d.transform.localScale  = new Vector3(s * Random.Range(0.6f,1.4f), s, s * Random.Range(0.6f,1.4f));
            Apply(d, concreteMat);
        }
    }

    void SpawnBurnBarrel(Vector3 pos)
    {
        var barrel = Cylinder("BurnBarrel", transform);
        barrel.transform.position   = pos + new Vector3(0f, 0.45f, 0f);
        barrel.transform.localScale = new Vector3(0.36f, 0.45f, 0.36f);
        Apply(barrel, burnMat);

        var lg = new GameObject("FireLight");
        lg.transform.SetParent(barrel.transform);
        lg.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var fl = lg.AddComponent<Light>();
        fl.type = LightType.Point; fl.range = 12f; fl.intensity = 2.2f;
        fl.color = new Color(1f, 0.36f, 0.06f); fl.shadows = LightShadows.None;
        lg.AddComponent<FlickerLight>();
    }

    // ─────────────────────────────────────────────────────────────
    //  BOUNDARY WALLS
    // ─────────────────────────────────────────────────────────────

    void SpawnBoundaryWalls(float tw, float td)
    {
        float wH = 8f, wT = 1.5f;
        Material wm = Lit(new Color(0.20f, 0.18f, 0.16f));
        void W(Vector3 p, Vector3 s) {
            var w = Cube("BoundaryWall", transform);
            w.transform.position = p; w.transform.localScale = s; Apply(w, wm);
        }
        float hw = tw * 0.5f, hd = td * 0.5f;
        W(new Vector3(0, wH*0.5f,  hd+wT*0.5f), new Vector3(tw+wT*2, wH, wT));
        W(new Vector3(0, wH*0.5f, -hd-wT*0.5f), new Vector3(tw+wT*2, wH, wT));
        W(new Vector3( hw+wT*0.5f, wH*0.5f, 0), new Vector3(wT, wH, td+wT*2));
        W(new Vector3(-hw-wT*0.5f, wH*0.5f, 0), new Vector3(wT, wH, td+wT*2));
    }

    // ─────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────

    GameObject Cube(string n, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        go.transform.SetParent(parent, false);
        go.isStatic = true; // enable static batching → big draw-call win
        return go;
    }
    GameObject Sphere(string n, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = n; go.transform.SetParent(parent, false);
        Destroy(go.GetComponent<Collider>()); return go;
    }
    GameObject Cylinder(string n, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = n; go.transform.SetParent(parent, false); return go;
    }
    void MakeNoColCube(string n, Transform parent, Material mat, Vector3 lp, Vector3 ls)
    {
        var go = Cube(n, parent);
        go.transform.localPosition = lp; go.transform.localScale = ls;
        Destroy(go.GetComponent<Collider>()); Apply(go, mat);
    }
    void Apply(GameObject go, Material mat)
    {
        var r = go.GetComponent<Renderer>(); if (r) r.sharedMaterial = mat;
    }
    Vector3 RandXZ(float r) =>
        new Vector3(Random.Range(-r, r), 0f, Random.Range(-r, r));
}

// ── Flicker light (fire, broken lamps, haunted windows) ──────────────────────
public class FlickerLight : MonoBehaviour
{
    private Light  lt;
    private float  baseI, targetI, timer, rate;

    private void Awake()
    {
        lt = GetComponent<Light>();
        if (!lt) { enabled = false; return; }
        baseI   = lt.intensity;
        targetI = baseI;
        rate    = Random.Range(0.03f, 0.16f);
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer   = rate + Random.Range(-0.01f, 0.01f);
            targetI = baseI * Random.Range(0.10f, 1.05f);
        }
        lt.intensity = Mathf.Lerp(lt.intensity, targetI, Time.deltaTime * 30f);
    }
}
