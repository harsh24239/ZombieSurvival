using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine.Rendering;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a large post-apocalyptic city with:
///  - Hollow buildings with walkable interiors, doors you can enter/exit
///  - Flickering haunted window lights, blood smears, graffiti
///  - Abandoned cars, dead trees, burn barrels, debris
///  - Eerie fog atmosphere
/// </summary>
[DefaultExecutionOrder(-70)]
public partial class ProceduralMapGenerator : MonoBehaviour
{
    [Header("Map Size")]
    [SerializeField] private int gridWidth = 9;
    [SerializeField] private int gridDepth = 9;
    [SerializeField] private float cellSize = 16f;

    [SerializeField] private int citySeed = 2418;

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

    [Header("District Surface Textures")]
    [SerializeField] private Texture2D asphaltTexture;
    [SerializeField] private Texture2D concreteTexture;

    private const float SidewalkWidth = 2f;
    private const float CurbHeight = 0.14f;
    private Shader litShader, unlitShader;
    private Material roadMat, groundMat, concreteMat, metalMat, burnMat;
    private Material carBodyMat, carWindowMat, bloodMat, interiorFloorMat, interiorWallMat;
    private Material sidewalkMat, lanePaint, crossingPaint;
    private Material[] buildingVariants;
    private readonly Dictionary<Color, Material> litMaterials = new();
    private readonly Dictionary<Color, Material> unlitMaterials = new();
    private readonly List<Vector3> streetSpawns = new();
    private NavMeshSurface navigation;
    private Collider streetGround;

    public float Width => gridWidth * cellSize;
    public float Depth => gridDepth * cellSize;
    public float BlockSize => cellSize;
    public IReadOnlyList<Vector3> StreetSpawns => streetSpawns;
    public IReadOnlyDictionary<string, Vector3> Landmarks => landmarks;
    private readonly Dictionary<string, Vector3> landmarks = new();

    public bool IsStreetSupport(Collider support)
    {
        return support != null && (support == streetGround || support.name == "Road" || support.name == "Sidewalk")
            && support.transform.IsChildOf(transform);
    }

    public bool IsRoadColumn(int column) => (column - gridWidth / 2) % 3 == 0;
    public bool IsRoadRow(int row) => (row - gridDepth / 2) % 3 == 0;

    private void Start()
    {
        bool srp = GraphicsSettings.currentRenderPipeline != null;
        litShader = Shader.Find(srp ? "Universal Render Pipeline/Lit" : "Standard");
        unlitShader = Shader.Find(srp ? "Universal Render Pipeline/Unlit" : "Unlit/Color");

        CreateMaterials();
        if (HasStreetscape) PrepareStreetscape();
        if (enableExpedition && generateBuildings && generateRoads && generateGround
            && gridWidth >= 7 && gridDepth >= 7 && driveableWagon != null)
            expedition = gameObject.AddComponent<DistrictExpedition>();
        Random.State previousRandomState = Random.state;
        try
        {
            Random.InitState(citySeed);
            Generate();
        }
        finally
        {
            Random.state = previousRandomState;
        }

        navigation = gameObject.AddComponent<NavMeshSurface>();
        navigation.collectObjects = CollectObjects.Children;
        navigation.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms();
        navigation.BuildNavMesh();
        if (expedition != null) expedition.Begin();
        if (HasStreetscape) AddWindAudio();
    }

    private void OnDestroy()
    {
        if (navigation != null && navigation.navMeshData != null)
        {
            navigation.RemoveData();
            Destroy(navigation.navMeshData);
        }

        foreach (Material material in litMaterials.Values) Destroy(material);
        foreach (Material material in unlitMaterials.Values) Destroy(material);
        ReleaseStreetscape();
    }

    void CreateMaterials()
    {
        groundMat       = Lit(new Color(0.32f, 0.33f, 0.28f));
        roadMat         = Lit(new Color(0.17f, 0.185f, 0.20f));
        roadMat.SetFloat("_Smoothness", 0.12f);
        SetSurfaceTexture(roadMat, asphaltTexture, new Vector2(3f, 3f));
        sidewalkMat     = Lit(new Color(0.37f, 0.39f, 0.39f));
        sidewalkMat.SetFloat("_Smoothness", 0.1f);
        SetSurfaceTexture(sidewalkMat, concreteTexture, new Vector2(2f, 5f));
        lanePaint       = Lit(new Color(0.73f, 0.56f, 0.23f));
        crossingPaint   = Lit(new Color(0.63f, 0.64f, 0.59f));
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
            Lit(new Color(0.43f, 0.44f, 0.42f)),
            Lit(new Color(0.38f, 0.36f, 0.35f)),
        };
        foreach (Material facade in buildingVariants)
            SetSurfaceTexture(facade, concreteTexture, new Vector2(2f, 2f));
    }

    private static void SetSurfaceTexture(Material material, Texture2D texture, Vector2 tiling)
    {
        if (texture == null) return;
        material.mainTexture = texture;
        material.mainTextureScale = tiling;
    }

    Material Lit(Color color) => GetMaterial(litMaterials, litShader, color);
    Material Unlit(Color color) => GetMaterial(unlitMaterials, unlitShader, color);

    private static Material GetMaterial(Dictionary<Color, Material> materials, Shader shader, Color color)
    {
        if (!materials.TryGetValue(color, out Material material))
        {
            material = new Material(shader) { color = color, enableInstancing = true };
            materials.Add(color, material);
        }
        return material;
    }

    private void Generate()
    {
        if (generateGround)
        {
            var ground = Cube("District Ground", transform);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(Width, 1f, Depth);
            Apply(ground, groundMat);
            streetGround = ground.GetComponent<Collider>();
        }

        int middleX = gridWidth / 2;
        int middleZ = gridDepth / 2;
        for (int x = 0; x < gridWidth; x++)
        for (int z = 0; z < gridDepth; z++)
        {
            Vector3 center = transform.position + new Vector3(
                (x + 0.5f) * cellSize - Width * 0.5f, 0f,
                (z + 0.5f) * cellSize - Depth * 0.5f);
            bool northSouth = IsRoadColumn(x);
            bool eastWest = IsRoadRow(z);
            bool intersection = northSouth && eastWest;

            if (generateRoads && (northSouth || eastWest))
            {
                SpawnRoad(center, northSouth, eastWest);
                if (intersection) continue;

                bool nearSpawn = Mathf.Abs(x - middleX) + Mathf.Abs(z - middleZ) == 1;
                bool useEastWestAxis = eastWest;
                float curb = cellSize * 0.5f - 0.65f;
                if (generateStreetLights && (nearSpawn || (x + z) % 2 == 0))
                {
                    Vector3 lamp = center + (useEastWestAxis
                        ? new Vector3(2f, CurbHeight, -curb)
                        : new Vector3(-curb, CurbHeight, 2f));
                    SpawnStreetLight(lamp, useEastWestAxis ? -90f : 0f);
                }
                if (nearSpawn || Random.value < 0.52f)
                    SpawnParkedCar(center, useEastWestAxis, HasStreetscape && x == middleX + 1 && z == middleZ);
                if (generateBarricades && !nearSpawn && Random.value < 0.26f)
                    SpawnBarricades(center, useEastWestAxis);

                Vector3 axis = useEastWestAxis ? Vector3.right : Vector3.forward;
                streetSpawns.Add(center + axis * 3f);
                streetSpawns.Add(center - axis * 3f);
                continue;
            }

            if (!generateBuildings) continue;

            int dx = x - middleX;
            int dz = z - middleZ;
            string landmark = (dx, dz) switch
            {
                (1, 1) => "CORNER MART",
                (-1, 1) => "NORTH CLINIC",
                (1, -1) => "SERVICE GARAGE",
                (2, 2) => "PARKVIEW SCHOOL",
                (2, -2) => "MUNICIPAL POOL",
                (-2, 2) => "NORTH HOSPITAL",
                _ => null
            };

            float lot = Random.value;
            if (landmark != null) BuildLandmark(landmark, center, x, z);
            else if (HasStreetscape && BuildDistrictLot(center, dx, dz)) continue;
            else if (lot > 0.23f) SpawnBuilding(center, x, z, null);
            else if (lot > 0.10f) SpawnRubbleLot(center);
            else SpawnPark(center);

            if (landmark == null && generateBurnBarrels && Random.value < 0.14f)
                SpawnBurnBarrel(center + new Vector3(6f, 0f, -6f));
            if (landmark == null && generateDebris && Random.value < 0.33f)
                SpawnDebrisCluster(center + new Vector3(-5f, 0f, 4f), 3);
        }

        SpawnBoundaryWalls(Width, Depth);
        if (HasStreetscape && generateBuildings && generateRoads && gridWidth >= 7 && gridDepth >= 7)
            BuildLaundryCutThrough();
    }

    private void SpawnRoad(Vector3 center, bool northSouth, bool eastWest)
    {
        var tile = new GameObject("Street Segment").transform;
        tile.SetParent(transform, false);
        tile.position = center;
        if (!northSouth) tile.localRotation = Quaternion.Euler(0f, 90f, 0f);

        var road = Cube("Road", tile);
        road.transform.localPosition = new Vector3(0f, -0.018f, 0f);
        road.transform.localScale = new Vector3(cellSize, 0.08f, cellSize);
        Apply(road, roadMat);
        if (HasStreetscape) DressStreet(tile, northSouth && eastWest);

        if (northSouth && eastWest)
        {
            for (int side = 0; side < 4; side++)
            {
                var crossing = new GameObject("Pedestrian Crossing").transform;
                crossing.SetParent(tile, false);
                crossing.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (int stripe = -4; stripe <= 4; stripe++)
                    MakeNoColCube("Crosswalk Stripe", crossing, crossingPaint,
                        new Vector3(stripe * 0.86f, 0.026f, cellSize * 0.5f - 1.55f),
                        new Vector3(0.46f, 0.008f, 1.5f));
            }
            return;
        }

        float sideCenter = (cellSize - SidewalkWidth) * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            bool garageDriveway = HasStreetscape && !northSouth && side > 0f
                && Mathf.Abs(tile.localPosition.x - cellSize) < 0.05f && Mathf.Abs(tile.localPosition.z) < 0.05f;
            if (garageDriveway)
            {
                const float apron = 5.9f;
                float segment = (cellSize - apron) * 0.5f;
                foreach (float end in new[] { -1f, 1f })
                    SlabAt(tile, "Sidewalk", sidewalkMat, new Vector3(sideCenter, 0.045f, end * (apron + segment) * 0.5f),
                        new Vector3(SidewalkWidth, 0.19f, segment));
                MakeNoColCube("Garage driveway apron", tile, sidewalkMat,
                    new Vector3(sideCenter, 0.025f, 0f), new Vector3(SidewalkWidth, 0.004f, apron));
            }
            else SlabAt(tile, "Sidewalk", sidewalkMat, new Vector3(side * sideCenter, 0.045f, 0f),
                new Vector3(SidewalkWidth, 0.19f, cellSize));
            for (int dash = -1; dash <= 1; dash++)
                MakeNoColCube("Lane Stripe", tile, lanePaint, new Vector3(side * 0.115f, 0.026f, dash * 4.8f),
                    new Vector3(0.10f, 0.008f, 2.5f));

            MakeNoColCube("Edge Line", tile, crossingPaint,
                new Vector3(side * (cellSize * 0.5f - SidewalkWidth - 0.26f), 0.026f, 0f),
                new Vector3(0.08f, 0.008f, cellSize));
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  BUILDING — hollow shell with walkable interior + door
    // ─────────────────────────────────────────────────────────────

    void SpawnBuilding(Vector3 center, int gx, int gz, string landmark)
    {
        int   floors = landmark == null ? Random.Range(2, 6) : 2;
        float bw      = landmark == null ? Random.Range(7.5f, 11.5f) : 11.8f;   // building width  (X)
        float bd      = landmark == null ? Random.Range(8.5f, 11.5f) : 11.8f;   // building depth  (Z)
        float fh      = 3.2f;                     // floor height
        float wallT   = 0.22f;                    // wall thickness
        bool  haunted = Random.value > 0.40f;
        bool  walkable = landmark == "ASH STREET APARTMENTS" || (landmark == null && Random.value > 0.85f);
        int   openFloors = walkable ? 2 : 1;      // floors the player can walk in

        Material extMat = buildingVariants[Random.Range(0, buildingVariants.Length)];
        if (HasStreetscape && (gx * 3 + gz) % 4 == 0) extMat = streetBrick;
        Material intMat = interiorWallMat;

        GameObject bRoot = new GameObject(landmark ?? $"Building_{gx}_{gz}");
        bRoot.transform.SetParent(transform);
        bRoot.transform.position = center;
        if (IsRoadRow(gz - 1))
            bRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        else if (!IsRoadRow(gz + 1))
            bRoot.transform.localRotation = Quaternion.Euler(0f, IsRoadColumn(gx - 1) ? -90f : 90f, 0f);

        // ── Ground floor — hollow shell ───────────────────────────
        float gfH  = fh;
        float doorW = Mathf.Min(HasStreetscape ? 2.24f : 2f, bw * 0.30f);
        float doorH = HasStreetscape ? 2.56f : 2.3f;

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

        if (landmark == "MERCER LAUNDRY") BuildLaundryExit(bRoot.transform, bw, bd, gfH, wallT, extMat);
        else WallSlab("WallBack", bRoot.transform, extMat,
            new Vector3(0f, gfH * 0.5f, -bd * 0.5f + wallT * 0.5f), new Vector3(bw, gfH, wallT));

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

        if (landmark == null)
        {
            SpawnGate(bRoot, doorW, doorH, bd);
        }
        else
        {
            AddLandmarkSign(bRoot.transform, landmark, bd);
            landmarks.Add(landmark, center);
        }

        // Interior details
        if (landmark == null) SpawnInteriorDetails(bRoot.transform, bw, bd, gfH, wallT, haunted);
        if (HasStreetscape) FurnishDistrictBuilding(bRoot.transform, landmark, gx, gz, bw, bd, wallT, walkable);

        AddFacadeWindows(bRoot.transform, bw, bd, 0f, fh, 1, haunted, true);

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
            AddFacadeWindows(bRoot.transform, bw, bd, baseY, fh, floors - openFloors, haunted);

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
            SpawnBloodPool(bRoot.transform.TransformPoint(new Vector3(Random.Range(-2f, 2f), 0f, bd * 0.5f + 1f)));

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

    private void AddLandmarkSign(Transform parent, string label, float depth, float height = 2.75f)
    {
        MakeNoColCube("Sign Backplate", parent, Lit(new Color(0.08f, 0.18f, 0.22f)),
            new Vector3(0f, height, depth * 0.5f + 0.06f), new Vector3(4f, 0.57f, 0.12f));
        var sign = new GameObject("Entrance Sign");
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = new Vector3(0f, height, depth * 0.5f + 0.126f);
        sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMesh text = sign.AddComponent<TextMesh>();
        text.text = label;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        sign.GetComponent<MeshRenderer>().sharedMaterial = WorldSignMaterial(text.font);
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 72;
        text.characterSize = 0.036f;
        text.color = new Color(0.84f, 0.94f, 0.90f);
    }

    private const float StairWidth = 1.65f;
    private const float StairRun = 4.5f;

    private void BuildSlabWithStairHole(Transform parent, float bw, float bd, float y, float wallT, Material mat)
    {
        float leftEdge = -bw * 0.5f;
        float backEdge = -bd * 0.5f;
        float x = leftEdge + 1.34f;
        float left = x - StairWidth * 0.5f;
        float right = x + StairWidth * 0.5f;
        float top = backEdge + 1.75f;
        float bottom = top + StairRun;
        float slabY = y - wallT * 0.5f;
        float stairMid = (top + bottom) * 0.5f;

        SlabAt(parent, "Upper Landing", mat, new Vector3(0f, slabY, (backEdge + top) * 0.5f),
            new Vector3(bw, wallT, top - backEdge));
        SlabAt(parent, "Front Deck", mat, new Vector3(0f, slabY, (bottom + bd * 0.5f) * 0.5f),
            new Vector3(bw, wallT, bd * 0.5f - bottom));
        SlabAt(parent, "Left Deck", mat, new Vector3((leftEdge + left) * 0.5f, slabY, stairMid),
            new Vector3(left - leftEdge, wallT, StairRun));
        SlabAt(parent, "Right Deck", mat, new Vector3((right + bw * 0.5f) * 0.5f, slabY, stairMid),
            new Vector3(bw * 0.5f - right, wallT, StairRun));

        const int steps = 15;
        float rise = (y - wallT) / steps;
        float run = StairRun / steps;
        for (int i = 0; i < steps; i++)
            MakeNoColCube($"Stair Tread {i + 1}", parent, interiorFloorMat,
                new Vector3(x, wallT + rise * (i + 0.5f), bottom - run * (i + 0.5f)),
                new Vector3(StairWidth, rise, run));

        // The top face of the collision ramp meets both finished floors.
        Vector3 foot = new Vector3(x, wallT, bottom);
        Vector3 head = new Vector3(x, y, top);
        Vector3 axis = foot - head;
        var ramp = new GameObject("Stair Ramp").transform;
        ramp.SetParent(parent, false);
        ramp.localRotation = Quaternion.LookRotation(axis, Vector3.up);
        ramp.localPosition = (foot + head) * 0.5f - ramp.localRotation * Vector3.up * 0.06f;
        var collider = ramp.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(StairWidth, 0.12f, axis.magnitude + 0.04f);

        foreach (float edge in new[] { left, right })
            SlabAt(parent, "Stair Railing", metalMat, new Vector3(edge, y + 0.5f, stairMid),
                new Vector3(0.055f, 1f, StairRun));
        SlabAt(parent, "Stair Railing", metalMat, new Vector3(x, y + 0.5f, bottom),
            new Vector3(StairWidth, 1f, 0.055f));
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
            RemoveCollider(s);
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

    private void AddFacadeWindows(Transform building, float width, float depth, float baseHeight,
        float floorHeight, int floors, bool haunted, bool groundFloor = false)
    {
        Material darkGlass = Lit(new Color(0.09f, 0.125f, 0.15f));
        Material trim = Lit(new Color(0.31f, 0.32f, 0.32f));
        Material warm = Unlit(new Color(0.59f, 0.40f, 0.19f));

        for (int side = 0; side < 4; side++)
        {
            bool sideWall = side % 2 != 0;
            float length = sideWall ? depth : width;
            float distance = (sideWall ? width : depth) * 0.5f;
            var facade = new GameObject("Window Row").transform;
            facade.SetParent(building, false);
            facade.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
            int windows = length > 9f ? 3 : 2;

            for (int floor = 0; floor < floors; floor++)
            for (int column = 0; column < windows; column++)
            {
                float x = ((column + 0.5f) / windows - 0.5f) * length;
                if (groundFloor && side == 0 && Mathf.Abs(x) < 1.55f) continue;

                float y = baseHeight + (floor + 0.55f) * floorHeight;
                Material glass = haunted && (side + floor + column) % 7 == 0 ? warm : darkGlass;
                MakeNoColCube("Window Glass", facade, glass,
                    new Vector3(x, y, distance + 0.018f), new Vector3(1.18f, 1.08f, 0.05f));
                MakeNoColCube("Window Sill", facade, trim,
                    new Vector3(x, y - 0.56f, distance + 0.065f), new Vector3(1.36f, 0.13f, 0.17f));
                if (!HasStreetscape || building.localPosition.sqrMagnitude > 53f * 53f) continue;
                MakeNoColCube("Window frame", facade, trim,
                    new Vector3(x, y, distance + 0.051f), new Vector3(0.052f, 1.08f, 0.078f));
                if ((floor + column + side) % 3 == 0)
                {
                    MakeNoColCube("Vent housing", facade, metalMat,
                        new Vector3(x + 0.65f, y - 0.73f, distance + 0.14f), new Vector3(0.6f, 0.35f, 0.30f));
                    MakeNoColCube("Vent grille", facade, drainMetal,
                        new Vector3(x + 0.65f, y - 0.73f, distance + 0.295f), new Vector3(0.46f, 0.24f, 0.01f));
                }
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  STREET LIGHT
    // ─────────────────────────────────────────────────────────────

    void SpawnStreetLight(Vector3 pos, float yaw)
    {
        var root = new GameObject("StreetLight");
        root.transform.SetParent(transform);
        root.transform.position = pos;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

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
        lGO.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        l.type      = LightType.Spot;
        l.range     = 18f;
        l.spotAngle = 113f;
        l.innerSpotAngle = 70f;
        l.intensity = HasStreetscape ? 52f : 15f;
        l.color     = new Color(1f, 0.77f, 0.42f);
        l.shadows   = LightShadows.None;
        if (Random.value < 0.22f) lGO.AddComponent<FlickerLight>();
    }

    // ─────────────────────────────────────────────────────────────
    //  ABANDONED CAR
    // ─────────────────────────────────────────────────────────────

    /// Car parked at the road edge, facing along the road (not random).
    void SpawnParkedCar(Vector3 center, bool alongX, bool clearStorefront)
    {
        float lane = (Random.value > 0.5f ? 1f : -1f) * (cellSize * 0.5f - SidewalkWidth - 1.12f);
        float along = Random.Range(-cellSize * 0.22f, cellSize * 0.22f);
        if (clearStorefront) along = cellSize * 0.33f;
        Vector3 pos = center + (alongX
            ? new Vector3(along, 0f, lane)
            : new Vector3(lane, 0f, along));
        float yaw = alongX
            ? (lane > 0 ? 90f : 270f)
            : (lane > 0 ? 0f : 180f);
        SpawnAbandonedCar(pos + Vector3.up * 0.025f, yaw);
    }

    void SpawnAbandonedCar(Vector3 pos, float yaw)
    {
        bool burnt = Random.value < 0.15f;

        if (carPrefabs != null && carPrefabs.Length > 0)
        {
            GameObject selectedPrefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
            if (selectedPrefab != null)
            {
                GameObject carInstance = Instantiate(selectedPrefab, pos, Quaternion.Euler(0f, yaw, 0f), transform);
                carInstance.name = "AbandonedCar_Real";
                if (HasStreetscape && selectedPrefab.name.Contains("Car_Small"))
                {
                    float shade = burnt ? 0.56f : 0.82f;
                    var weathered = new MaterialPropertyBlock();
                    weathered.SetColor("_BaseColor", new Color(shade, shade * 0.94f, shade * 0.60f));
                    foreach (Renderer surface in carInstance.GetComponentsInChildren<Renderer>())
                        surface.SetPropertyBlock(weathered);
                }

                // Runtime navigation can collect primitive colliders without a readable source mesh.
                foreach (MeshCollider meshCollider in carInstance.GetComponentsInChildren<MeshCollider>())
                    meshCollider.enabled = false;
                if (carInstance.GetComponentInChildren<BoxCollider>() == null)
                {
                    BoxCollider bc = carInstance.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.72f, 0f);
                    bc.size = new Vector3(1.9f, 1.44f, 4.48f);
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
            new Vector3(-0.82f,0.34f, 1.2f), new Vector3(0.82f,0.34f, 1.2f),
            new Vector3(-0.82f,0.34f,-1.2f), new Vector3(0.82f,0.34f,-1.2f)})
        {
            var wh = Cylinder("Wheel", car.transform);
            wh.transform.localPosition = wp;
            wh.transform.localRotation = Quaternion.Euler(0f,0f,90f);
            wh.transform.localScale    = new Vector3(0.68f,0.13f,0.68f);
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
            RemoveCollider(s);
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
        RemoveCollider(patch);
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
        float wH = 3.4f, wT = 0.65f;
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
        RemoveCollider(go); return go;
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
        RemoveCollider(go); Apply(go, mat);
    }
    private void RemoveCollider(GameObject go)
    {
        Collider collider = go.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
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
