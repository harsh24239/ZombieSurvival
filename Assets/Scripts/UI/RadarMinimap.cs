using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Shows the district layout, landmarks, and nearby threats on a north-up map.</summary>
public class RadarMinimap : MonoBehaviour
{
    private const float CompactSize = 184f;
    private const float ExpandedScale = 2.15f;
    private const float ThreatRange = 55f;

    private readonly List<Image> blips = new();
    private readonly List<Text> landmarkLabels = new();
    private RectTransform panel, map, playerMarker;
    private Image objectiveMarker, wagonMarker;
    private Transform player;
    private ProceduralMapGenerator district;
    private DistrictExpedition expedition;
    private float nextBlipUpdate;
    private bool expanded;
    private bool landmarksPlaced;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>()?.transform;
        district = FindAnyObjectByType<ProceduralMapGenerator>();
        expedition = district != null ? district.GetComponent<DistrictExpedition>() : null;
        Canvas canvas = FindAnyObjectByType<GameHUDUI>()?.HudCanvas;
        if (player == null || district == null || canvas == null) return;

        panel = new GameObject("District Map").AddComponent<RectTransform>();
        panel.SetParent(canvas.transform, false);
        panel.sizeDelta = new Vector2(CompactSize + 18f, CompactSize + 47f);
        panel.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.06f, 0.075f, 0.94f);
        SetExpanded(false);

        map = MakeImage("Street Grid", panel, new Color(0.12f, 0.17f, 0.19f),
            Vector2.one * CompactSize, new Vector2(0f, -3f)).rectTransform;
        MakeLabel("DISTRICT MAP", panel, new Vector2(-35f, CompactSize * 0.5f + 11f), 12);
        MakeLabel("N", panel, new Vector2(78f, CompactSize * 0.5f + 11f), 12);
        MakeLabel("M  Expand / close", panel, new Vector2(0f, -CompactSize * 0.5f - 14f), 10);

        int columns = Mathf.RoundToInt(district.Width / district.BlockSize);
        int rows = Mathf.RoundToInt(district.Depth / district.BlockSize);
        Color street = new Color(0.27f, 0.33f, 0.34f);
        for (int x = 0; x < columns; x++)
        {
            if (district.IsRoadColumn(x))
                MakeImage("North–South Street", map, street, new Vector2(CompactSize / columns * 0.7f, CompactSize),
                    new Vector2(((x + 0.5f) / columns - 0.5f) * CompactSize, 0f));
        }
        for (int z = 0; z < rows; z++)
        {
            if (district.IsRoadRow(z))
                MakeImage("East–West Street", map, street, new Vector2(CompactSize, CompactSize / rows * 0.7f),
                    new Vector2(0f, ((z + 0.5f) / rows - 0.5f) * CompactSize));
        }

        playerMarker = MakeLabel("▲", map, Vector2.zero, 17).rectTransform;
        if (expedition != null)
        {
            objectiveMarker = MakeImage("Current objective", map, new Color(1f, 0.76f, 0.30f), Vector2.one * 10f, Vector2.zero);
            objectiveMarker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            wagonMarker = MakeImage("Driveable wagon", map, new Color(0.42f, 0.81f, 1f), new Vector2(5f, 8f), Vector2.zero);
        }
    }

    private void AddLandmarks()
    {
        if (landmarksPlaced || district.Landmarks.Count == 0) return;

        foreach (KeyValuePair<string, Vector3> landmark in district.Landmarks)
        {
            Vector2 location = MapPosition(landmark.Value);
            MakeImage(landmark.Key, map, new Color(0.98f, 0.73f, 0.36f), Vector2.one * 5f, location);
            float labelHeight = landmark.Key is "TRANSIT PLAZA" or "DELIVERY COURT" ? 17f : 7f;
            Text label = MakeLabel(landmark.Key, map, location + Vector2.up * labelHeight, 7);
            label.gameObject.SetActive(expanded);
            landmarkLabels.Add(label);
        }
        playerMarker.SetAsLastSibling();
        landmarksPlaced = true;
    }

    private void LateUpdate()
    {
        if (map == null || player == null) return;
        AddLandmarks();
        if (Time.timeScale > 0f && Keyboard.current?.mKey.wasPressedThisFrame == true)
            SetExpanded(!expanded);

        playerMarker.anchoredPosition = MapPosition(player.position);
        playerMarker.localRotation = Quaternion.Euler(0f, 0f, -player.eulerAngles.y);
        if (objectiveMarker != null)
        {
            bool hasGoal = expedition.TryGetObjectiveLocation(out Vector3 goal);
            objectiveMarker.enabled = hasGoal;
            if (hasGoal) objectiveMarker.rectTransform.anchoredPosition = MapPosition(goal);
            DistrictVehicle wagon = expedition.Wagon;
            wagonMarker.enabled = wagon != null && !wagon.HasDriver;
            if (wagonMarker.enabled) wagonMarker.rectTransform.anchoredPosition = MapPosition(wagon.transform.position);
        }

        if (Time.unscaledTime >= nextBlipUpdate)
        {
            nextBlipUpdate = Time.unscaledTime + 0.12f;
            RefreshThreats();
        }
    }

    private void SetExpanded(bool value)
    {
        expanded = value;
        panel.anchorMin = panel.anchorMax = value ? new Vector2(0.5f, 0.5f) : Vector2.one;
        panel.pivot = panel.anchorMin;
        panel.anchoredPosition = value ? Vector2.zero : new Vector2(-24f, -22f);
        panel.localScale = Vector3.one * (value ? ExpandedScale : 1f);
        foreach (Text label in landmarkLabels)
            label.gameObject.SetActive(value);
    }

    private Vector2 MapPosition(Vector3 world)
    {
        Vector3 offset = world - district.transform.position;
        return new Vector2(offset.x / district.Width, offset.z / district.Depth) * CompactSize;
    }

    private void RefreshThreats()
    {
        int visible = 0;
        foreach (ZombieHealth enemy in FindObjectsByType<ZombieHealth>(FindObjectsInactive.Exclude))
        {
            if (enemy.IsDead || (enemy.transform.position - player.position).sqrMagnitude > ThreatRange * ThreatRange)
                continue;

            if (visible == blips.Count)
            {
                blips.Add(MakeImage("Enemy Blip", map, Color.white, Vector2.one * 5f, Vector2.zero));
                playerMarker.SetAsLastSibling();
            }

            Image marker = blips[visible++];
            AnimatedZombieController zombie = enemy.GetComponent<AnimatedZombieController>();
            marker.color = zombie != null && zombie.IsMonster
                ? new Color(1f, 0.59f, 0.32f)
                : new Color(1f, 0.30f, 0.29f);
            marker.rectTransform.anchoredPosition = MapPosition(enemy.transform.position);
            marker.gameObject.SetActive(true);
        }
        for (int i = visible; i < blips.Count; i++)
            blips[i].gameObject.SetActive(false);
    }

    private static Image MakeImage(string name, RectTransform parent, Color color, Vector2 size, Vector2 position)
    {
        Image image = new GameObject(name).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        image.color = color;
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        return image;
    }

    private static Text MakeLabel(string value, RectTransform parent, Vector2 position, int size)
    {
        Text label = new GameObject(value).AddComponent<Text>();
        label.transform.SetParent(parent, false);
        label.text = value;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(140f, size + 6f);
        label.rectTransform.anchoredPosition = position;
        return label;
    }
}
