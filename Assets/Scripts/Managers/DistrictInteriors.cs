using UnityEngine;

public partial class ProceduralMapGenerator
{
    [Header("District Residents")]
    [SerializeField] private GameObject[] survivorModels;
    [SerializeField] private Texture2D laundryTile;

    private void FurnishDistrictBuilding(Transform room, string landmark, int gridX, int gridZ,
        float width, float depth, float floor, bool upperFloor)
    {
        Material upholstery = Lit(new Color(0.30f, 0.39f, 0.36f));
        Material linen = Lit(new Color(0.67f, 0.61f, 0.49f));
        float side = width * 0.5f - 1.05f;
        float back = -depth * 0.5f + 0.8f;
        bool featured = landmark != null;
        int use = landmark switch
        {
            "ASH STREET APARTMENTS" => 0,
            "MERCER LAUNDRY" => 1,
            "UTILITY OFFICE" => 2,
            _ => (gridX + 2 * gridZ) % 3
        };

        switch (use)
        {
            case 0:
                Sofa(room, side - 0.38f, floor, 0.42f, upholstery, linen);
                Box(room, "Coffee table", oldTimber, side - 0.88f, floor + 0.43f, 1.6f, 1.4f, 0.12f, 0.61f);
                Box(room, "Unfinished cup", linen, side - 0.64f, floor + 0.52f, 1.55f, 0.10f, 0.12f, 0.11f, false);
                Box(room, "Kitchen worktop", pavingStone, side - 0.43f, floor + 0.46f, back, 2.24f, 0.92f, 0.69f);
                Box(room, "Kitchen backsplash", upholstery, side - 0.43f, floor + 1.10f, back - 0.32f, 2.24f, 0.38f, 0.07f, false);
                Box(room, "Refrigerator", linen, side - 0.16f, floor + 0.92f, back + 1.13f, 0.70f, 1.84f, 0.75f);
                if (!upperFloor) AddBed(room, -side + 0.31f, floor, back + 1.05f, linen, upholstery);
                if (featured)
                {
                    PlaceSupply(room, SupplyKind.Food, new Vector3(side - 0.75f, floor + 1.06f, back + 0.17f), linen, true);
                    AddResident(room, 2, "Eli", "The laundry's rear door cuts through to the delivery court.",
                        new Vector3(-0.95f, floor, -0.65f), new Vector3(-0.95f, floor, 1.35f));
                }
                break;
            case 1:
                for (int i = 0; i < (featured ? 5 : 3); i++)
                {
                    float z = back + 0.43f + i * 1.08f;
                    Washer(room, -side + 0.22f, floor, z, linen, 90f);
                    if (featured) Washer(room, side - 0.22f, floor, z, linen, -90f);
                }
                Box(room, "Folding table", oldTimber, side - 0.25f, floor + 0.49f, depth * 0.28f, 1.56f, 0.98f, 0.78f);
                Box(room, "Linen basket", upholstery, side - 0.33f, floor + 1.12f, depth * 0.28f, 0.42f, 0.22f, 0.36f, false);
                if (featured)
                {
                    PlaceSupply(room, SupplyKind.Battery, new Vector3(side - 0.83f, floor + 1.12f, depth * 0.28f), linen, true);
                    FaceText(room, "DELIVERY COURT", new Vector3(0f, 2.59f, -depth * 0.5f + 0.24f), 0.027f, Color.white);
                }
                break;
            default:
                Desk(room, side - 0.38f, floor, back + 2.02f, upholstery);
                Desk(room, side - 0.38f, floor, 0.93f, upholstery);
                Box(room, "Filing shelves", upholstery, 0.87f, floor + 0.92f, back, 2.65f, 1.84f, 0.58f);
                for (int archive = 0; archive < 5; archive++)
                    Box(room, "Archive drawer", metalMat, -0.14f + archive * 0.50f, floor + 0.98f, back + 0.30f, 0.43f, 0.28f, 0.06f, false);
                if (featured)
                    PlaceSupply(room, SupplyKind.RepairKit, new Vector3(side - 0.55f, floor + 0.97f, 0.99f), linen, true);
                break;
        }

        if (featured)
        {
            Box(room, "Ceiling tube light", metalMat, 0f, 2.94f, 0.1f, 0.17f, 0.10f, 2.92f, false);
            Box(room, "Tube diffuser", coolFixture, 0f, 2.87f, 0.1f, 0.085f, 0.04f, 2.80f, false);
            Spot(room, "Occupied room lighting", new Vector3(0f, 2.81f, 0.1f), new Color(0.83f, 0.88f, 1f), 8f, 20f);
            if (landmark == "MERCER LAUNDRY") DressLaundry(room, width, depth, floor, linen, upholstery);
            else Lamp(room, "Room corner light", new Vector3(side - 1f, 2.42f, -1.48f),
                new Color(1f, 0.87f, 0.65f), 7.2f, 8.0f);
        }
        if (upperFloor)
        {
            AddBed(room, side - 0.2f, 3.2f, back + 1.38f, linen, upholstery);
            Box(room, "Upstairs wardrobe", oldTimber, side - 0.14f, 4.17f, 1.56f, 0.84f, 1.94f, 1.10f);
            Box(room, "Open suitcase", upholstery, side - 1.24f, 3.33f, 1.52f, 0.61f, 0.23f, 0.63f, false);
        }
    }

    private void DressLaundry(Transform room, float width, float depth, float floor, Material enamel, Material upholstery)
    {
        Material ceramic = Lit(new Color(0.72f, 0.70f, 0.62f));
        SetSurfaceTexture(ceramic, laundryTile, new Vector2(7f, 7f));
        ceramic.SetFloat("_Smoothness", 0.37f);
        Apply(room.Find("Floor").gameObject, ceramic);

        float edge = width * 0.5f - 0.235f;
        foreach (float side in new[] { -1f, 1f })
        {
            Box(room, "Painted wall band", upholstery, edge * side, 1.21f, 0f, 0.047f, 0.84f, depth - 0.50f, false);
            Box(room, "Laundry wall conduit", metalMat, edge * side, 1.68f, 0f, 0.075f, 0.075f, depth - 0.55f, false);
            Box(room, "Side fluorescent diffuser", coolFixture, 3.25f * side, 2.87f, -2.01f, 0.10f, 0.055f, 2.6f, false);
            Spot(room, "Machine aisle light", new Vector3(3.25f * side, 2.80f, -2.01f),
                new Color(0.70f, 0.86f, 0.96f), 7.7f, 12f);
        }

        Box(room, "Central folding table top", enamel, 2.02f, floor + 0.92f, 0.20f, 2.54f, 0.12f, 0.82f);
        for (int corner = -1; corner <= 1; corner += 2)
            Box(room, "Folding table bracket", metalMat, 2.02f + corner * 0.98f, floor + 0.43f, 0.20f,
                0.09f, 0.86f, 0.66f, false);
        Box(room, "Folded blue towel", upholstery, 2.68f, floor + 1.01f, 0.18f, 0.40f, 0.08f, 0.29f, false,
            Quaternion.Euler(0f, -11f, 0f));
        Box(room, "Folded cream towel", enamel, 2.67f, floor + 1.08f, 0.15f, 0.34f, 0.06f, 0.23f, false);
        Box(room, "Lost property basket", oldTimber, 1.29f, floor + 1.05f, 0.21f, 0.50f, 0.19f, 0.45f, false);
        Sofa(room, -2.93f, floor, 3.18f, upholstery, enamel);

        float noticeWall = -depth * 0.5f + 0.27f;
        Box(room, "Wash instructions board", upholstery, -2.80f, 2.13f, noticeWall, 1.79f, 0.75f, 0.07f, false);
        FaceText(room, "WASH  /  DRY", new Vector3(-2.8f, 2.29f, noticeWall + 0.053f), 0.021f, Color.white);
        FaceText(room, "HOT WATER OUT", new Vector3(-2.8f, 2.05f, noticeWall + 0.053f), 0.013f,
            new Color(0.98f, 0.77f, 0.52f));
    }

    private void Sofa(Transform room, float x, float floor, float z, Material cloth, Material cushion)
    {
        Box(room, "Sofa base", cloth, x, floor + 0.24f, z, 2.12f, 0.46f, 0.88f);
        Box(room, "Sofa back", cloth, x, floor + 0.63f, z - 0.29f, 2.12f, 0.66f, 0.29f);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(room, "Sofa arm", cloth, x + side * 0.95f, floor + 0.47f, z, 0.18f, 0.47f, 0.88f, false);
            Box(room, "Seat cushion", cushion, x + side * 0.43f, floor + 0.50f, z + 0.05f, 0.80f, 0.12f, 0.55f, false);
        }
    }

    private void AddBed(Transform room, float x, float floor, float z, Material sheet, Material blanket)
    {
        Box(room, "Bed frame", oldTimber, x, floor + 0.23f, z, 1.24f, 0.46f, 2.18f);
        Box(room, "Mattress", sheet, x, floor + 0.50f, z, 1.18f, 0.18f, 2.12f, false);
        Box(room, "Folded blanket", blanket, x, floor + 0.61f, z + 0.44f, 1.19f, 0.05f, 1.06f, false);
        Box(room, "Pillow", sheet, x + 0.06f, floor + 0.66f, z - 0.75f, 0.72f, 0.12f, 0.44f, false);
    }

    private void Washer(Transform room, float x, float floor, float z, Material enamel, float yaw)
    {
        var machine = new GameObject("Front-load washer").transform;
        machine.SetParent(room, false);
        machine.SetLocalPositionAndRotation(new Vector3(x, floor, z), Quaternion.Euler(0f, yaw, 0f));
        Box(machine, "Washer body", enamel, 0f, 0.46f, 0f, 0.81f, 0.92f, 0.74f);
        Quaternion facing = Quaternion.Euler(90f, 0f, 0f);
        RoundProp(machine, "Door bezel", metalMat, new Vector3(0f, 0.43f, 0.389f), 0.275f, 0.066f, facing);
        RoundProp(machine, "Door window", carWindowMat, new Vector3(0f, 0.43f, 0.431f), 0.217f, 0.031f, facing);
        Box(machine, "Control panel", drainMetal, -0.04f, 0.79f, 0.385f, 0.54f, 0.10f, 0.043f, false);
        RoundProp(machine, "Control dial", enamel, new Vector3(0.25f, 0.79f, 0.415f), 0.035f, 0.046f, facing);
    }

    private void Desk(Transform room, float x, float floor, float z, Material sides)
    {
        Box(room, "Desk top", oldTimber, x, floor + 0.75f, z, 1.62f, 0.10f, 0.79f);
        Box(room, "Drawer pedestal", sides, x + 0.51f, floor + 0.31f, z, 0.47f, 0.62f, 0.68f);
        Box(room, "Desk leg", metalMat, x - 0.68f, floor + 0.35f, z, 0.09f, 0.70f, 0.53f, false);
        Box(room, "Monitor pedestal", drainMetal, x + 0.18f, floor + 0.89f, z - 0.18f, 0.15f, 0.14f, 0.16f, false);
        Box(room, "Dark monitor", drainMetal, x + 0.18f, floor + 1.13f, z - 0.22f, 0.62f, 0.36f, 0.085f, false);
        Box(room, "Keyboard", sides, x + 0.13f, floor + 0.82f, z + 0.20f, 0.46f, 0.036f, 0.20f, false);
    }

    private void BuildLaundryExit(Transform room, float width, float depth, float height, float wall, Material material)
    {
        const float doorway = 2.1f;
        const float header = 2.4f;
        float flank = (width - doorway) * 0.5f;
        float back = -depth * 0.5f + wall * 0.5f;
        foreach (float side in new[] { -1f, 1f })
            WallSlab("Service wall", room, material, new Vector3(side * (doorway + flank) * 0.5f, height * 0.5f, back),
                new Vector3(flank, height, wall));
        WallSlab("Service exit header", room, material, new Vector3(0f, (height + header) * 0.5f, back),
            new Vector3(doorway, height - header, wall));
    }

    private void BuildLaundryCutThrough()
    {
        if (!landmarks.TryGetValue("MERCER LAUNDRY", out Vector3 laundry) ||
            !landmarks.TryGetValue("DELIVERY COURT", out Vector3 court)) return;
        var path = new GameObject("Laundry service alley").transform;
        path.SetParent(transform, false);
        path.position = laundry;
        float start = cellSize * 0.35f;
        float cross = cellSize * 0.51f;
        float west = (court.x - laundry.x) * 0.83f;
        Box(path, "Alley apron", pavingStone, 0f, 0.021f, (start + cross) * 0.5f, 2.9f, 0.039f, cross - start + 1.65f, false);
        Box(path, "Paved service cut-through", pavingStone, west * 0.5f, 0.02f, cross, -west + 1.4f, 0.039f, 2.31f, false);
        BuildPlacard(path, new Vector3(-8.3f, 0f, cross - 1.3f), 180f, "SERVICE ALLEY", "LAUNDRY   /   DELIVERY COURT");
    }

    private void AddResident(Transform room, int index, string person, string line, Vector3 post, Vector3 patrolEnd)
    {
        if (expedition == null || survivorModels == null || index >= survivorModels.Length || survivorModels[index] == null) return;
        var resident = new GameObject(person).AddComponent<DistrictSurvivor>();
        resident.transform.SetParent(room, false);
        resident.transform.SetLocalPositionAndRotation(post, Quaternion.identity);
        GameObject model = Instantiate(survivorModels[index], resident.transform, false);
        resident.Initialize(model, room.TransformPoint(patrolEnd), line);
        expedition.RegisterSurvivor(resident);
    }
}
