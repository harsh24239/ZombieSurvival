using UnityEngine;
using UnityEngine.Rendering;

public partial class ProceduralMapGenerator
{
    [Header("District Expedition")]
    [SerializeField] private bool enableExpedition;
    [SerializeField] private GameObject driveableWagon;
    private DistrictExpedition expedition;

    private Material paint, darkTrim, shelfMetal, tile, teal, safety, timber, storefrontGlass;

    private void BuildLandmark(string label, Vector3 center, int x, int z)
    {
        if (paint == null)
        {
            paint = Lit(new Color(0.61f, 0.60f, 0.53f));
            darkTrim = Lit(new Color(0.17f, 0.20f, 0.22f));
            shelfMetal = Lit(new Color(0.34f, 0.37f, 0.39f));
            tile = Lit(new Color(0.51f, 0.58f, 0.59f));
            teal = Lit(new Color(0.14f, 0.38f, 0.38f));
            safety = Lit(new Color(0.82f, 0.53f, 0.20f));
            timber = Lit(new Color(0.41f, 0.27f, 0.15f));
            SetSurfaceTexture(paint, concreteTexture, new Vector2(2f, 1f));
            SetSurfaceTexture(tile, concreteTexture, new Vector2(3f, 3f));
            storefrontGlass = Lit(new Color(0.41f, 0.55f, 0.59f, 0.25f));
            if (storefrontGlass.HasProperty("_Surface")) storefrontGlass.SetFloat("_Surface", 1f);
            if (storefrontGlass.HasProperty("_Mode")) storefrontGlass.SetFloat("_Mode", 3f);
            storefrontGlass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            storefrontGlass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            storefrontGlass.SetFloat("_ZWrite", 0f);
            storefrontGlass.SetFloat("_Smoothness", 0.68f);
            storefrontGlass.SetOverrideTag("RenderType", "Transparent");
            storefrontGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            storefrontGlass.EnableKeyword("_ALPHABLEND_ON");
            storefrontGlass.SetShaderPassEnabled("ShadowCaster", false);
            storefrontGlass.renderQueue = (int)RenderQueue.Transparent;
        }

        Transform site = new GameObject(label).transform;
        site.SetParent(transform, false);
        site.position = center;
        float yaw = IsRoadRow(z - 1) ? 180f : IsRoadRow(z + 1) ? 0f : IsRoadColumn(x - 1) ? -90f : 90f;
        site.localRotation = Quaternion.Euler(0f, yaw, 0f);
        landmarks.Add(label, center);

        if (label == "MUNICIPAL POOL")
        {
            BuildPool(site);
            return;
        }

        bool garage = label == "SERVICE GARAGE";
        bool hospital = label == "NORTH HOSPITAL";
        bool featuredStore = HasStreetscape && label == "CORNER MART";
        float width = Mathf.Min(cellSize - 2f, hospital ? 14f : 12f);
        float depth = Mathf.Min(cellSize - 2f, hospital ? 13.5f : 12f);
        float height = garage ? 4f : 3.2f;
        const float wall = 0.20f;
        Material facade = featuredStore ? streetBrick : label == "PARKVIEW SCHOOL" ? timber : garage ? shelfMetal : paint;
        float span = width * 0.5f;
        float reach = depth * 0.5f;

        Box(site, "Floor", tile, 0, 0.045f, 0, width, 0.13f, depth);
        Box(site, "Left wall", facade, -span, height / 2f, 0, wall, height, depth);
        Box(site, "Right wall", facade, span, height / 2f, 0, wall, height, depth);
        if (label == "CORNER MART") BuildStorefront(site, reach, span, height);
        else DoorWall(site, "Main entrance", facade, span, reach, garage ? 5.7f : 2.4f, height, garage ? 3.15f : 2.35f);
        DoorWall(site, "Service exit", facade, span, -reach, 1.85f, height, 2.3f, 1.5f);
        if (!featuredStore) AddLandmarkSign(site, label, depth, garage ? 3.55f : 2.75f);

        if (hospital)
        {
            BuildSlabWithStairHole(site, width, depth, height, wall, tile);
            BuildSecondFloor(site, width, depth, height, wall, facade, paint);
            Lamp(site, "Upper ward light", new Vector3(2.5f, 5.95f, 0.5f), new Color(0.81f, 0.91f, 1f), 7f, 4.5f);
        }
        Box(site, "Roof", darkTrim, 0, hospital ? height * 2f : height, 0, width + 0.37f, 0.23f, depth + 0.4f);
        if (!featuredStore)
            Lamp(site, "Entrance light", new Vector3(0f, 2.55f, reach + 0.66f), new Color(1f, 0.81f, 0.54f), 7f, 4f);
        Lamp(site, "Interior light", new Vector3(0f, height - 0.35f, 0f), new Color(0.80f, 0.89f, 1f), 10f, 6f);

        switch (label)
        {
            case "CORNER MART":
                BuildStore(site, reach);
                if (featuredStore) DressCornerMart(site, reach);
                break;
            case "SERVICE GARAGE":
                BuildGarage(site, reach);
                break;
            case "PARKVIEW SCHOOL":
                BuildSchool(site, reach);
                break;
            default:
                BuildMedical(site, reach, hospital);
                break;
        }
    }

    private void DoorWall(Transform site, string name, Material facade, float span, float z,
        float doorWidth, float height, float doorHeight, float doorCenter = 0f)
    {
        float left = doorCenter - doorWidth * 0.5f;
        float right = doorCenter + doorWidth * 0.5f;
        Box(site, name + " left", facade, (left - span) / 2f, height / 2f, z, left + span, height, 0.20f);
        Box(site, name + " right", facade, (right + span) / 2f, height / 2f, z, span - right, height, 0.20f);
        Box(site, name + " header", darkTrim, doorCenter, (height + doorHeight) / 2f, z,
            doorWidth, height - doorHeight, 0.23f);
    }

    private void BuildStorefront(Transform site, float front, float span, float height)
    {
        const float doorHalfWidth = 1.2f;
        const float windowBottom = 0.67f;
        const float windowTop = 2.35f;
        float panelWidth = span - doorHalfWidth;
        Box(site, "Front header", paint, 0, (height + windowTop) * 0.5f, front, span * 2f, height - windowTop, 0.20f);
        for (int i = 0; i < 3; i++)
            Box(site, "Storefront trim", i == 1 ? teal : safety, 0, 2.46f + i * 0.11f, front + 0.14f, 11.7f, 0.08f, 0.10f, false);
        foreach (float side in new[] { -1f, 1f })
        {
            float center = side * (span + doorHalfWidth) * 0.5f;
            float midHeight = (windowBottom + windowTop) * 0.5f;
            Box(site, "Window base", darkTrim, center, windowBottom * 0.5f, front, panelWidth, windowBottom, 0.20f);
            Box(site, "Display glass", storefrontGlass, center, midHeight, front, panelWidth, windowTop - windowBottom, 0.05f);
            Box(site, "Window mullion", shelfMetal, center, midHeight, front + 0.035f, 0.08f, windowTop - windowBottom, 0.12f, false);
            Box(site, "Door jamb", darkTrim, side * doorHalfWidth, windowTop * 0.5f, front, 0.12f, windowTop, 0.22f);
            Box(site, "Window sill", shelfMetal, center, windowBottom, front, panelWidth, 0.08f, 0.28f, false);
        }
    }

    private void BuildStore(Transform site, float front)
    {
        Box(site, "Checkout", timber, -4, 0.62f, 2.7f, 2.75f, 1.02f, 0.85f);
        Box(site, "Register", darkTrim, -4.7f, 1.22f, 2.85f, 0.48f, 0.22f, 0.34f, false);
        Shelves(site, -2.35f, -1.0f, 3.1f);
        Shelves(site, 0.05f, -1.05f, 3.2f);
        Shelves(site, 2.4f, -1.1f, 3.0f);
        Box(site, "Stockroom partition", paint, -2.55f, 1.32f, -3.85f, 6.9f, 2.45f, 0.17f);
        Box(site, "Stockroom cartons", timber, -4.2f, 0.57f, -4.85f, 1.85f, 0.92f, 1.1f);
        Box(site, "Fuel display", darkTrim, 4.25f, 0.43f, -3.35f, 1.65f, 0.65f, 1.35f);
        PlaceSupply(site, SupplyKind.Fuel, new Vector3(4.25f, 0.96f, -3.05f), safety);
        PlaceSupply(site, SupplyKind.Food, new Vector3(-3.55f, 1.22f, 2.85f), teal);
        PlaceSupply(site, SupplyKind.Battery, new Vector3(1.65f, 0.55f, -0.15f), safety, true);
    }

    private void Shelves(Transform site, float x, float z, float length)
    {
        Box(site, "Aisle back", shelfMetal, x, 0.8f, z, 0.22f, 1.4f, length);
        for (int i = 0; i < 3; i++)
        {
            float y = 0.35f + 0.42f * i;
            Box(site, "Shelf", darkTrim, x, y, z, 0.82f, 0.06f, length, false);
            for (int j = 0; j < 5; j++)
                if ((i + j) % 3 != 0)
                    Box(site, "Packaged goods", j % 2 == 0 ? teal : timber,
                        x - 0.25f, y + 0.115f, z + (j - 2) * 0.46f, 0.25f, 0.17f, 0.31f, false);
        }
    }

    private void BuildGarage(Transform site, float front)
    {
        Box(site, "Rolled bay door", shelfMetal, 0, 3.2f, front + 0.15f, 5.8f, 0.20f, 0.28f, false);
        Box(site, "Service bench", darkTrim, 4.2f, 0.65f, -3.9f, 2.9f, 1.08f, 1.1f);
        PlaceSupply(site, SupplyKind.RepairKit, new Vector3(4.2f, 1.33f, -3.7f), safety);
        Box(site, "Storage cabinet", teal, -5.05f, 0.95f, -2.6f, 1.05f, 1.65f, 1.5f);
        foreach (float side in new[] { -1f, 1f })
            Box(site, "Bay guide", safety, 2.65f * side, 0.115f, 1.05f, 0.115f, 0.012f, 7.5f, false);

        if (expedition != null)
        {
            var wagon = new GameObject("Driveable Utility Wagon").AddComponent<DistrictVehicle>();
            wagon.transform.SetPositionAndRotation(site.TransformPoint(new Vector3(0f, 0.18f, -0.4f)), site.rotation);
            wagon.Initialize(driveableWagon, expedition);
            expedition.RegisterGarage(wagon, site.TransformPoint(new Vector3(-1.85f, 0.79f, -4.5f)));
            Box(site, "Drop-off counter", timber, -1.85f, 0.36f, -4.55f, 1.6f, 0.49f, 0.75f);
            AddResident(site, 0, "Ravi", "The wagon has fuel. Corner Mart keeps spare cans by the stockroom.",
                new Vector3(-4.02f, 0.11f, -1.2f), new Vector3(-4.04f, 0.11f, 1.65f));
        }
    }

    private void BuildSchool(Transform site, float front)
    {
        Box(site, "Classroom divider", paint, 0, 1.42f, -0.85f, 0.18f, 2.63f, 7.45f);
        Box(site, "Blackboard", teal, -3.1f, 1.55f, -5.64f, 3.65f, 1.3f, 0.08f, false);
        for (int row = 0; row < 2; row++)
        for (int seat = 0; seat < 2; seat++)
        {
            float x = -4.3f + seat * 1.8f;
            float z = -2.65f + row * 1.72f;
            Box(site, "School desk", timber, x, 0.51f, z, 0.83f, 0.8f, 0.66f);
            Box(site, "Desk top", darkTrim, x, 0.935f, z, 0.97f, 0.07f, 0.75f, false);
        }
        Box(site, "Gym floor", timber, 2.9f, 0.119f, -1.15f, 5.35f, 0.014f, 8.1f, false);
        Box(site, "Gym boundary", crossingPaint, 2.9f, 0.132f, -1.15f, 4.9f, 0.007f, 0.07f, false);
        Box(site, "Bleachers", darkTrim, 5.25f, 0.39f, -1.0f, 0.9f, 0.57f, 4.5f);
        Box(site, "Lockers", teal, -4.2f, 1.05f, front - 0.65f, 2.25f, 1.9f, 0.66f);
        PlaceSupply(site, SupplyKind.Food, new Vector3(2.9f, 0.38f, -3.5f), safety);
        PlaceSupply(site, SupplyKind.Fuel, new Vector3(-1.4f, 0.35f, -4.3f), safety);
    }

    private void BuildMedical(Transform site, float front, bool hospital)
    {
        Box(site, "Reception", teal, -3.6f, 0.67f, 2.7f, 2.65f, 1.12f, 0.98f);
        Box(site, "Reception worktop", darkTrim, -3.6f, 1.26f, 2.7f, 2.85f, 0.07f, 1.11f, false);
        Box(site, "Exam room divider", paint, 3.5f, 1.39f, 0.65f, 4.8f, 2.56f, 0.15f);
        foreach (float x in new[] { 2.2f, 4.4f })
        {
            Box(site, "Bed frame", shelfMetal, x, 0.46f, -2.1f, 0.91f, 0.64f, 2.1f);
            Box(site, "Bed mattress", tile, x, 0.85f, -2.1f, 0.90f, 0.13f, 1.94f, false);
            Box(site, "Pillow", paint, x, 0.96f, -2.72f, 0.71f, 0.10f, 0.46f, false);
        }
        Box(site, "Pharmacy counter", darkTrim, 4.45f, 0.57f, -4.45f, 2.05f, 0.91f, 0.82f);
        if (hospital)
        {
            Box(site, "Upper ward bed", shelfMetal, 3.8f, 3.65f, -2.5f, 0.92f, 0.80f, 2.0f);
            Box(site, "Upper ward mattress", tile, 3.8f, 4.11f, -2.5f, 0.91f, 0.14f, 1.94f, false);
            PlaceSupply(site, SupplyKind.Food, new Vector3(3.8f, 4.38f, -2.65f), teal);
        }
        else
        {
            PlaceSupply(site, SupplyKind.Medicine, new Vector3(4.45f, 1.25f, -4.30f), teal);
            AddResident(site, 1, "Nadia", "The medicine is in the back exam room, beyond the reception desk.",
                new Vector3(-3.45f, 0.11f, 1.42f), new Vector3(-1.62f, 0.11f, 1.42f));
        }

        float signDepth = front + 0.13f;
        Box(site, "Medical emblem horizontal", crossingPaint, 3.7f, 2.16f, signDepth, 0.78f, 0.16f, 0.05f, false);
        Box(site, "Medical emblem vertical", crossingPaint, 3.7f, 2.16f, signDepth, 0.16f, 0.78f, 0.05f, false);
    }

    private void BuildPool(Transform site)
    {
        const float deckY = 0.74f;
        Box(site, "Basin floor", teal, 0, 0.055f, 0, 6.4f, 0.14f, 10.8f);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(site, "Pool deck", tile, 4.7f * side, 0.35f, 0, 2.9f, 0.78f, 12.9f);
            Box(site, "Pool coping", crossingPaint, 3.32f * side, deckY, 0, 0.15f, 0.035f, 10.6f, false);
            Box(site, "End platform left", tile, -3.61f, 0.35f, 5.8f * side, 5.0f, 0.78f, 1.33f);
            Box(site, "End platform right", tile, 3.61f, 0.35f, 5.8f * side, 5.0f, 0.78f, 1.33f);
            Box(site, "Basin ramp", tile, 0f, 0.345f, 4.78f * side, 2.22f, 0.19f, 2.02f, true,
                Quaternion.Euler(-18f * side, 0f, 0f));
            Box(site, "Entry ramp", tile, 0f, 0.345f, 6.43f * side, 2.22f, 0.19f, 1.55f, true,
                Quaternion.Euler(24f * side, 0f, 0f));
            Box(site, "Ramp threshold", tile, 0f, 0.35f, 5.72f * side, 2.22f, 0.78f, 0.48f);
        }
        for (int lane = -2; lane <= 2; lane++)
            Box(site, "Swim lane marking", darkTrim, lane * 1.1f, 0.13f, 0f, 0.07f, 0.011f, 6.3f, false);
        Box(site, "Pool sign post", darkTrim, 3.6f, 1.72f, 5.95f, 0.16f, 2.2f, 0.16f);
        AddLandmarkSign(site, "MUNICIPAL POOL", 12f);
        Lamp(site, "Pool deck light", new Vector3(-4.4f, 3.4f, 3.7f), new Color(0.61f, 0.83f, 1f), 12f, 9f);
        PlaceSupply(site, SupplyKind.Battery, new Vector3(-4.5f, 1.01f, -3.6f), safety, true);
        PlaceSupply(site, SupplyKind.Fuel, new Vector3(4.55f, 1.02f, -3.65f), safety);
    }

    private void PlaceSupply(Transform site, SupplyKind kind, Vector3 position, Material color, bool small = false)
    {
        if (expedition == null) return;
        float size = small ? 0.24f : 0.37f;
        GameObject item = Box(site, kind.ToString(), color, position.x, position.y,
            position.z, size, size * 0.68f, size * 0.9f, false);
        Box(item.transform.parent, kind + " label", crossingPaint, position.x, position.y + 0.021f,
            position.z + size * 0.465f, size * 0.57f, size * 0.2f, 0.009f, false).transform.SetParent(item.transform, true);
        expedition.RegisterSupply(kind, item);
    }

    private GameObject Box(Transform parent, string name, Material material, float x, float y, float z,
        float sx, float sy, float sz, bool solid = true, Quaternion? rotation = null)
    {
        GameObject box = Cube(name, parent);
        box.transform.localPosition = new Vector3(x, y, z);
        box.transform.localScale = new Vector3(sx, sy, sz);
        if (rotation.HasValue) box.transform.localRotation = rotation.Value;
        if (!solid) RemoveCollider(box);
        Apply(box, material);
        return box;
    }

    private static void Lamp(Transform parent, string name, Vector3 location, Color color, float range, float intensity)
    {
        var lamp = new GameObject(name).AddComponent<Light>();
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = location;
        lamp.type = LightType.Point;
        lamp.color = color;
        lamp.range = range;
        lamp.intensity = intensity;
        lamp.shadows = LightShadows.None;
    }
}
