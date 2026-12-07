using UnityEngine;
using UnityEngine.Rendering;

public partial class ProceduralMapGenerator
{
    [Header("District Streetscape")]
    [SerializeField] private Shader districtDusk;
    [SerializeField] private Shader districtSignText;
    [SerializeField] private Texture2D brickTexture;
    [SerializeField] private GameObject transitShelter;
    [SerializeField] private GameObject streetTree;

    private Material districtSky, previousSky;
    private Material signText;
    private Font signFont;
    private Material oldAsphalt, drainMetal, streetBrick, pavingStone, planterSoil, grassMat, oldTimber, tarp;
    private Material amberFixture, coolFixture;
    private Mesh roadPatch;
    private AudioClip windLoop, fixtureLoop;

    private bool HasStreetscape => districtDusk != null;

    public bool ApplyDistrictAtmosphere(Camera camera, Light eveningLight)
    {
        if (!HasStreetscape || camera == null) return false;
        previousSky = RenderSettings.skybox;
        districtSky = new Material(districtDusk);
        RenderSettings.skybox = districtSky;
        RenderSettings.fogColor = new Color(0.34f, 0.34f, 0.37f);
        RenderSettings.fogDensity = 0.014f;
        RenderSettings.ambientSkyColor = new Color(0.54f, 0.57f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.39f, 0.40f, 0.44f);
        RenderSettings.ambientGroundColor = new Color(0.29f, 0.27f, 0.26f);
        if (eveningLight != null)
        {
            eveningLight.transform.rotation = Quaternion.Euler(23f, -52f, 0f);
            eveningLight.color = new Color(1f, 0.80f, 0.65f);
            eveningLight.intensity = 1.34f;
        }
        camera.clearFlags = CameraClearFlags.Skybox;
        return true;
    }

    private void PrepareStreetscape()
    {
        roadMat.color = new Color(0.38f, 0.40f, 0.42f);
        roadMat.SetFloat("_Smoothness", 0.23f);
        sidewalkMat.color = new Color(0.52f, 0.51f, 0.47f);
        oldAsphalt = Lit(new Color(0.285f, 0.30f, 0.31f));
        SetSurfaceTexture(oldAsphalt, asphaltTexture, new Vector2(2.3f, 2.3f));
        oldAsphalt.SetFloat("_Smoothness", 0.34f);
        drainMetal = Lit(new Color(0.16f, 0.145f, 0.13f));
        streetBrick = Lit(new Color(0.83f, 0.69f, 0.55f));
        SetSurfaceTexture(streetBrick, brickTexture, new Vector2(2f, 1.1f));
        pavingStone = Lit(new Color(0.64f, 0.59f, 0.52f));
        SetSurfaceTexture(pavingStone, concreteTexture, new Vector2(3f, 3f));
        planterSoil = Lit(new Color(0.24f, 0.18f, 0.13f));
        grassMat = Lit(new Color(0.31f, 0.38f, 0.19f));
        oldTimber = Lit(new Color(0.38f, 0.26f, 0.17f));
        tarp = Lit(new Color(0.48f, 0.44f, 0.28f));
        amberFixture = LightSurface(new Color(1f, 0.57f, 0.23f));
        coolFixture = LightSurface(new Color(0.54f, 0.83f, 0.92f));
        roadPatch = CreateRoadPatch();
    }

    private Material LightSurface(Color tint)
    {
        Material material = Lit(tint);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", tint * 2.7f);
        return material;
    }

    private void ReleaseStreetscape()
    {
        if (districtSky != null)
        {
            if (RenderSettings.skybox == districtSky) RenderSettings.skybox = previousSky;
            Destroy(districtSky);
        }
        if (roadPatch != null) Destroy(roadPatch);
        if (signText != null)
        {
            Font.textureRebuilt -= RefreshSignAtlas;
            Destroy(signText);
        }
        if (windLoop != null) Destroy(windLoop);
        if (fixtureLoop != null) Destroy(fixtureLoop);
    }

    private void DressStreet(Transform tile, bool intersection)
    {
        Vector3 local = tile.localPosition;
        if (Mathf.Abs(local.x) > 35f || Mathf.Abs(local.z) > 52f) return;
        int variation = Mathf.Abs(Mathf.RoundToInt(local.x / cellSize * 11f + local.z / cellSize * 7f));
        for (int i = 0; i < 3; i++)
        {
            float side = (variation + i) % 2 == 0 ? 1f : -1f;
            var patch = new GameObject("Asphalt repair");
            patch.transform.SetParent(tile, false);
            patch.transform.localPosition = new Vector3(side * (2.2f + i), 0.0235f, -4.6f + i * 2.5f);
            patch.transform.localRotation = Quaternion.Euler(0f, variation * 31 + i * 49, 0f);
            patch.transform.localScale = new Vector3(0.74f + i * 0.38f, 1f, 1.25f + i * 0.73f);
            patch.AddComponent<MeshFilter>().sharedMesh = roadPatch;
            var surface = patch.AddComponent<MeshRenderer>();
            surface.sharedMaterial = oldAsphalt;
            surface.shadowCastingMode = ShadowCastingMode.Off;
        }

        if (intersection)
        {
            if (local.sqrMagnitude < 0.5f)
            {
                BuildSignal(tile, -6.45f, 6.25f, 90f);
                BuildSignal(tile, 6.45f, -6.25f, 270f);
                Spot(tile, "Junction street lamp", new Vector3(-6.05f, 5.3f, 5.94f), new Color(1f, 0.74f, 0.52f), 16f, 43f);
            }
            return;
        }

        float curb = cellSize * 0.5f - SidewalkWidth - 0.19f;
        Box(tile, "Storm drain frame", drainMetal, curb, 0.024f, -3.9f, 0.46f, 0.004f, 0.68f, false);
        for (int slot = 0; slot < 5; slot++)
            Box(tile, "Storm drain rib", metalMat, curb, 0.027f, -4.13f + slot * 0.115f, 0.37f, 0.004f, 0.025f, false);
    }

    private static Mesh CreateRoadPatch()
    {
        const int rim = 11;
        var vertices = new Vector3[rim + 1];
        var uv = new Vector2[vertices.Length];
        var indices = new int[rim * 3];
        uv[0] = Vector2.one * 0.5f;
        for (int i = 0; i < rim; i++)
        {
            float angle = i * 2f * Mathf.PI / rim;
            float radius = 0.81f + 0.16f * Mathf.Cos(i * 2.84f);
            Vector2 edge = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
            vertices[i + 1] = new Vector3(edge.x, 0f, edge.y);
            uv[i + 1] = edge * 0.5f + uv[0];
            indices[i * 3] = 0;
            indices[i * 3 + 1] = i + 1;
            indices[i * 3 + 2] = (i + 1) % rim + 1;
        }
        var mesh = new Mesh { name = "Irregular asphalt patch", vertices = vertices, uv = uv, triangles = indices };
        mesh.RecalculateNormals();
        return mesh;
    }

    private void BuildSignal(Transform parent, float x, float z, float yaw)
    {
        var signal = new GameObject("Outage signal").transform;
        signal.SetParent(parent, false);
        signal.SetLocalPositionAndRotation(new Vector3(x, 0.025f, z), Quaternion.Euler(0f, yaw, 0f));
        Box(signal, "Pole foot", concreteMat, 0f, 0.12f, 0f, 0.46f, 0.24f, 0.46f);
        RoundProp(signal, "Signal pole", metalMat, new Vector3(0f, 2.38f, 0f), 0.075f, 4.7f);
        Box(signal, "Mast arm", metalMat, 1.25f, 4.5f, 0f, 2.7f, 0.13f, 0.13f, false);
        Box(signal, "Signal housing", drainMetal, 2.37f, 4.13f, 0f, 0.33f, 0.88f, 0.27f, false);
        for (int i = 0; i < 3; i++)
        {
            Vector3 front = new Vector3(2.37f, 3.88f + i * 0.255f, 0.15f);
            RoundProp(signal, "Recessed signal lens", i == 1 ? amberFixture : drainMetal, front, 0.09f, 0.04f,
                Quaternion.Euler(90f, 0f, 0f));
            Box(signal, "Rain hood", drainMetal, front.x, front.y + 0.09f, 0.21f, 0.23f, 0.055f, 0.16f, false);
        }
        FaceText(signal, "ASH ST", new Vector3(0.49f, 3.48f, 0.12f), 0.012f, new Color(0.88f, 0.94f, 0.88f));
        Box(signal, "Street blade", grassMat, 0.49f, 3.48f, 0.08f, 0.92f, 0.25f, 0.063f, false);
    }

    private bool BuildDistrictLot(Vector3 center, int x, int z)
    {
        string building = (x, z) switch
        {
            (-1, -1) => "ASH STREET APARTMENTS",
            (2, 1) => "MERCER LAUNDRY",
            (1, -2) => "UTILITY OFFICE",
            _ => null
        };
        if (building != null)
        {
            SpawnBuilding(center, x + gridWidth / 2, z + gridDepth / 2, building);
            return true;
        }
        bool plaza = (x, z) == (-1, 2);
        if (!plaza && (x, z) != (1, 2)) return false;
        string label = plaza ? "TRANSIT PLAZA" : "DELIVERY COURT";
        var lot = new GameObject(label).transform;
        lot.SetParent(transform, false);
        lot.position = center;
        landmarks.Add(label, center);
        Box(lot, "Paved public space", pavingStone, 0f, 0.014f, 0f, 14.5f, 0.024f, 14.5f, false);
        Material pavingJoint = Lit(new Color(0.40f, 0.37f, 0.33f));
        for (int line = -6; line <= 6; line += 2)
        {
            Box(lot, "Paving joint", pavingJoint, line, 0.031f, 0f, 0.027f, 0.004f, 14.45f, false);
            Box(lot, "Paving joint", pavingJoint, 0f, 0.034f, line, 14.45f, 0.004f, 0.027f, false);
        }
        if (plaza) BuildTransitPlaza(lot);
        else BuildDeliveryCourt(lot);
        return true;
    }

    private void BuildTransitPlaza(Transform lot)
    {
        var shelter = new GameObject("Ash Street bus shelter").transform;
        shelter.SetParent(lot, false);
        shelter.SetLocalPositionAndRotation(new Vector3(2.7f, 0.042f, 0.4f), Quaternion.Euler(0f, 90f, 0f));
        if (transitShelter != null) Instantiate(transitShelter, shelter, false);
        Box(shelter, "Shelter bench collision", oldTimber, 0f, 0.26f, -0.41f, 3.9f, 0.54f, 0.42f).GetComponent<Renderer>().enabled = false;
        Box(shelter, "Shelter rear collision", drainMetal, 0f, 1f, -0.70f, 4.82f, 2f, 0.15f).GetComponent<Renderer>().enabled = false;
        FaceText(shelter, "ASH STREET  /  TRANSIT", new Vector3(0f, 2.46f, 0.831f), 0.023f,
            new Color(0.92f, 0.91f, 0.78f));
        Box(shelter, "Cabinet light strip", coolFixture, 0f, 2.33f, 0.34f, 2.5f, 0.035f, 0.08f, false);
        Spot(shelter, "Shelter light", new Vector3(0f, 2.30f, 0.43f), new Color(0.58f, 0.80f, 1f), 7f, 14f);
        AddFixtureSound(shelter, new Vector3(0f, 2.35f, 0.34f));
        PlaceSupply(shelter, SupplyKind.Battery, new Vector3(1.72f, 0.69f, -0.42f), coolFixture, true);

        BuildPlanter(lot, new Vector3(-4.3f, 0f, -4.6f), 2.7f, true);
        BuildPlanter(lot, new Vector3(-4.1f, 0f, 3.8f), 3.3f, true);
        BuildPlanter(lot, new Vector3(4.25f, 0f, 5.3f), 2.3f, false);
        Box(lot, "Relief supply table", oldTimber, -0.75f, 0.42f, 4.55f, 1.96f, 0.78f, 0.69f);
        Box(lot, "Folded relief blanket", tarp, -1.19f, 0.85f, 4.52f, 0.57f, 0.10f, 0.33f, false);
        PlaceSupply(lot, SupplyKind.Food, new Vector3(-0.40f, 0.97f, 4.51f), tarp);
        BuildPlacard(lot, new Vector3(-0.63f, 0f, -5.14f), 180f, "TRANSIT PLAZA", "SHUTTLE SERVICE SUSPENDED");
    }

    private void BuildDeliveryCourt(Transform lot)
    {
        Box(lot, "Brick retaining wall", streetBrick, -6.64f, 0.8f, 1.33f, 0.39f, 1.55f, 9.2f);
        Box(lot, "Retaining wall coping", pavingStone, -6.64f, 1.61f, 1.33f, 0.56f, 0.11f, 9.4f, false);
        for (int i = 0; i < 3; i++)
        {
            float z = -1.25f + i * 2.27f;
            Box(lot, "Loaded pallet", oldTimber, -4.68f, 0.105f, z, 1.18f, 0.15f, 1.08f);
            for (int crate = 0; crate < 3; crate++)
            {
                float x = -4.94f + crate % 2 * 0.54f;
                float height = crate == 2 ? 0.90f : 0.48f;
                Box(lot, "Weathered delivery crate", crate == 2 ? tarp : oldTimber, x, height, z, 0.48f, 0.38f, 0.81f);
                Box(lot, "Packing strap", drainMetal, x, height, z - 0.415f, 0.052f, 0.38f, 0.013f, false);
            }
        }
        Box(lot, "Maintenance counter", pavingStone, 4.72f, 0.49f, 3.4f, 1.60f, 0.89f, 1.0f);
        PlaceSupply(lot, SupplyKind.RepairKit, new Vector3(4.59f, 1.12f, 3.14f), tarp);
        BuildPlanter(lot, new Vector3(4.45f, 0f, -3.28f), 2.1f, true);
        BuildPlacard(lot, new Vector3(-5.3f, 0f, -4.55f), 180f, "DELIVERY COURT", "CORNER MART SERVICE ENTRY");
        RoundProp(lot, "Service yard light pole", metalMat, new Vector3(-6.0f, 2.1f, 3.94f), 0.06f, 4.2f);
        Box(lot, "Yard light arm", metalMat, -5.41f, 4.07f, 3.94f, 1.2f, 0.07f, 0.09f, false);
        Box(lot, "Yard lamp", amberFixture, -4.80f, 4f, 3.94f, 0.28f, 0.08f, 0.26f, false);
        Spot(lot, "Amber loading-area light", new Vector3(-4.8f, 3.93f, 3.94f), new Color(1f, 0.65f, 0.37f), 11f, 31f);
    }

    private void DressCornerMart(Transform site, float front)
    {
        Box(site, "Canopy", darkTrim, 0f, 2.94f, front + 0.69f, 11.7f, 0.18f, 1.49f, false);
        Box(site, "Canopy fascia", teal, 0f, 2.97f, front + 1.45f, 11.8f, 0.48f, 0.12f, false);
        Box(site, "Canopy copper trim", safety, 0f, 2.74f, front + 1.525f, 11.8f, 0.046f, 0.026f, false);
        FaceText(site, "CORNER MART", new Vector3(0f, 2.97f, front + 1.536f), 0.056f,
            new Color(0.98f, 0.91f, 0.70f));
        FaceText(site, "24 HOURS", new Vector3(-4.2f, 2.95f, front + 1.536f), 0.020f,
            new Color(0.85f, 0.90f, 0.83f));
        var sideSign = new GameObject("Side wall shop sign").transform;
        sideSign.SetParent(site, false);
        sideSign.SetLocalPositionAndRotation(new Vector3(6.15f, 2.07f, 1.46f), Quaternion.Euler(0f, 90f, 0f));
        Box(sideSign, "Side sign plate", teal, 0f, 0f, 0f, 4.1f, 1.03f, 0.05f, false);
        FaceText(sideSign, "CORNER MART", new Vector3(0f, 0.15f, 0.043f), 0.044f, new Color(0.93f, 0.84f, 0.65f));
        FaceText(sideSign, "FOOD   /   ICE   /   SUPPLIES", new Vector3(0f, -0.22f, 0.043f), 0.020f,
            new Color(0.78f, 0.77f, 0.68f));
        Box(site, "Side wall power cabinet", shelfMetal, 6.11f, 1.35f, -3.6f, 0.27f, 0.91f, 0.71f, false);
        Box(site, "Side wall conduit", metalMat, 6.13f, 2.14f, -3.60f, 0.079f, 0.77f, 0.079f, false);
        Box(site, "Side wall vent", darkTrim, 6.12f, 2.48f, 4.45f, 0.14f, 0.39f, 0.67f, false);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(site, "Canopy light diffuser", amberFixture, side * 2.15f, 2.82f, front + 0.83f,
                1.2f, 0.035f, 0.11f, false);
            Spot(site, "Storefront wash", new Vector3(side * 2.15f, 2.76f, front + 0.83f),
                new Color(1f, 0.75f, 0.45f), 8f, 19f);
            Box(site, "Protective bollard", safety, side * 3.33f, 0.42f, front + 1.32f, 0.12f, 0.82f, 0.12f);
        }
        Box(site, "Ice freezer", pavingStone, -4.65f, 0.55f, front + 0.53f, 1.74f, 1.04f, 0.79f);
        Box(site, "Ice freezer vent", drainMetal, -4.65f, 0.27f, front + 0.936f, 1.43f, 0.23f, 0.04f, false);
        FaceText(site, "ICE", new Vector3(-4.65f, 0.74f, front + 0.94f), 0.021f, new Color(0.38f, 0.57f, 0.70f));
        Box(site, "Evacuation notice", pavingStone, 4.67f, 1.47f, front + 0.046f, 0.64f, 0.85f, 0.02f, false,
            Quaternion.Euler(0f, 0f, 4f));
        FaceText(site, "OUTAGE", new Vector3(4.65f, 1.69f, front + 0.062f), 0.009f, new Color(0.58f, 0.18f, 0.11f));
        FaceText(site, "NO DELIVERIES", new Vector3(4.65f, 1.46f, front + 0.062f), 0.006f, Color.black);

        for (int i = -1; i <= 1; i++)
        {
            float x = i * 3.35f;
            Box(site, "Aisle light housing", shelfMetal, x, 2.95f, -0.83f, 0.24f, 0.10f, 3.56f, false);
            Box(site, "Fluorescent tube", i == 1 ? shelfMetal : coolFixture, x, 2.88f, -0.83f,
                0.078f, 0.04f, 3.27f, false);
        }
        Spot(site, "Fluorescent pool", new Vector3(-2.9f, 2.86f, -0.3f), new Color(0.69f, 0.84f, 0.88f), 8f, 18f);
        AddFixtureSound(site, new Vector3(-2.9f, 2.88f, -0.55f));
    }

    private void BuildPlanter(Transform parent, Vector3 center, float size, bool tree)
    {
        Box(parent, "Concrete planter", pavingStone, center.x, 0.19f, center.z, size, 0.36f, size * 0.81f);
        Box(parent, "Planter soil", planterSoil, center.x, 0.381f, center.z, size - 0.22f, 0.035f, size * 0.81f - 0.22f, false);
        if (tree && streetTree != null)
        {
            var instance = Instantiate(streetTree, parent, false);
            instance.name = "Street tree";
            instance.transform.SetLocalPositionAndRotation(center + Vector3.up * 0.4f,
                Quaternion.Euler(0f, center.x * 20f, 0f));
            instance.transform.localScale = Vector3.one * (size > 2.3f ? 1.04f : 0.76f);
            foreach (Collider part in instance.GetComponentsInChildren<Collider>()) part.enabled = false;
        }
        for (int i = 0; i < 10; i++)
        {
            Vector2 spread = new Vector2(Mathf.Sin(i * 2.4f), Mathf.Cos(i * 2.4f)) * size * 0.32f;
            Box(parent, "Planter tuft", grassMat, center.x + spread.x, 0.47f, center.z + spread.y,
                0.065f, 0.20f + (i % 3) * 0.06f, 0.10f, false, Quaternion.Euler(-12f + i * 3f, i * 52f, 18f));
        }
    }

    private void BuildPlacard(Transform parent, Vector3 location, float yaw, string title, string detail)
    {
        var sign = new GameObject(title + " wayfinding").transform;
        sign.SetParent(parent, false);
        sign.SetLocalPositionAndRotation(location, Quaternion.Euler(0f, yaw, 0f));
        Box(sign, "Wayfinding post", metalMat, 0f, 0.83f, 0f, 0.075f, 1.66f, 0.075f, false);
        Box(sign, "Wayfinding plate", drainMetal, 0f, 1.52f, 0.04f, 2.3f, 0.53f, 0.07f, false);
        FaceText(sign, title, new Vector3(0f, 1.62f, 0.10f), 0.023f, new Color(0.94f, 0.86f, 0.68f));
        FaceText(sign, detail, new Vector3(0f, 1.41f, 0.10f), 0.011f, new Color(0.86f, 0.81f, 0.69f));
    }

    private void FaceText(Transform parent, string label, Vector3 position, float size, Color color)
    {
        var face = new GameObject(label).AddComponent<TextMesh>();
        face.transform.SetParent(parent, false);
        face.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));
        face.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        face.GetComponent<MeshRenderer>().sharedMaterial = WorldSignMaterial(face.font);
        face.text = label;
        face.anchor = TextAnchor.MiddleCenter;
        face.fontSize = 64;
        face.characterSize = size;
        face.color = color;
    }

    private Material WorldSignMaterial(Font font)
    {
        if (districtSignText == null) return font.material;
        if (signText == null)
        {
            signFont = font;
            signText = new Material(districtSignText) { mainTexture = font.material.mainTexture };
            Font.textureRebuilt += RefreshSignAtlas;
        }
        return signText;
    }

    private void RefreshSignAtlas(Font font)
    {
        if (font == signFont && signText != null) signText.mainTexture = font.material.mainTexture;
    }

    private GameObject RoundProp(Transform parent, string label, Material material, Vector3 position,
        float radius, float height, Quaternion? rotation = null)
    {
        GameObject shape = Cylinder(label, parent);
        shape.transform.localPosition = position;
        shape.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        if (rotation.HasValue) shape.transform.localRotation = rotation.Value;
        RemoveCollider(shape);
        Apply(shape, material);
        return shape;
    }

    private static void Spot(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
    {
        var spot = new GameObject(name).AddComponent<Light>();
        spot.transform.SetParent(parent, false);
        spot.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f));
        spot.type = LightType.Spot;
        spot.spotAngle = 116f;
        spot.innerSpotAngle = 35f;
        spot.color = color;
        spot.range = range;
        spot.intensity = intensity;
    }

    private void AddWindAudio()
    {
        const int sampleRate = 16000;
        var samples = new float[sampleRate * 12];
        var noise = new System.Random(291);
        float low = 0f, middle = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)samples.Length;
            float sample = (float)noise.NextDouble() * 2f - 1f;
            low = Mathf.Lerp(low, sample, 0.028f);
            middle = Mathf.Lerp(middle, sample, 0.12f);
            float swell = 0.71f + 0.21f * Mathf.Sin(t * 2f * Mathf.PI) + 0.09f * Mathf.Sin(t * 6f * Mathf.PI);
            float join = Mathf.Clamp01(Mathf.Min(t, 1f - t) / 0.024f);
            samples[i] = (low * 0.46f + middle * 0.23f) * swell * join;
        }
        windLoop = AudioClip.Create("Evening street wind", samples.Length, 1, sampleRate, false);
        windLoop.SetData(samples, 0);
        var source = new GameObject("District wind").AddComponent<AudioSource>();
        source.transform.SetParent(transform, false);
        source.clip = windLoop;
        source.loop = true;
        source.volume = 0.42f;
        source.Play();
    }

    private void AddFixtureSound(Transform parent, Vector3 position)
    {
        const int sampleRate = 12000;
        if (fixtureLoop == null)
        {
            var samples = new float[sampleRate * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float phase = i * 2f * Mathf.PI / sampleRate;
                samples[i] = 0.10f * Mathf.Sin(phase * 120f) + 0.06f * Mathf.Sin(phase * 240f)
                    + 0.022f * Mathf.Sin(phase * 360f) * (0.6f + 0.4f * Mathf.Sin(phase * 1.5f));
            }
            fixtureLoop = AudioClip.Create("Fluorescent ballast", samples.Length, 1, sampleRate, false);
            fixtureLoop.SetData(samples, 0);
        }
        var source = new GameObject("Fluorescent hum").AddComponent<AudioSource>();
        source.transform.SetParent(parent, false);
        source.transform.localPosition = position;
        source.clip = fixtureLoop;
        source.loop = true;
        source.spatialBlend = 1f;
        source.minDistance = 0.8f;
        source.maxDistance = 9f;
        source.volume = 0.20f;
        source.Play();
    }
}
