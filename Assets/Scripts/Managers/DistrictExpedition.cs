using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum SupplyKind { Fuel, Medicine, Food, Battery, RepairKit }

/// <summary>Runs the district supply trip and prepares a defense at the garage.</summary>
public sealed class DistrictExpedition : MonoBehaviour
{
    private enum Stage { GetWagon, FindMedicine, ReturnMedicine, Defend, Complete }

    private readonly List<(SupplyKind kind, GameObject item)> supplies = new();
    private readonly Dictionary<Vector3, int> patrols = new();
    private readonly List<Vector3> patrolSites = new();
    private readonly List<DistrictSurvivor> survivors = new();
    private DistrictVehicle wagon;
    private Vector3 dropOff;
    private PlayerHealth player;
    private Camera playerCamera;
    private Text objectiveText, interactionText, inventoryText;
    private Stage stage;
    private float nextPatrolCheck;
    private float messageUntil;
    private string feedback;
    private int fuelCans, food, batteries, repairKits;
    private int trunkFuel, trunkFood, trunkRepairs;
    private const int TrunkCapacity = 5;

    public DistrictVehicle Wagon => wagon;
    public string Objective => stage switch
    {
        Stage.GetWagon => "Take the wagon from Service Garage",
        Stage.FindMedicine => "Collect medicine at North Clinic",
        Stage.ReturnMedicine => "Deliver medicine to the garage",
        Stage.Defend => "Defend the garage until the area is clear",
        Stage.Complete => "Supplies delivered • District secured",
        _ => string.Empty
    };

    public void RegisterSupply(SupplyKind kind, GameObject item) => supplies.Add((kind, item));
    public void RegisterSurvivor(DistrictSurvivor survivor) => survivors.Add(survivor);

    public bool TryGetObjectiveLocation(out Vector3 location)
    {
        location = stage == Stage.GetWagon && wagon != null ? wagon.transform.position : dropOff;
        if (stage == Stage.FindMedicine)
            return GetComponent<ProceduralMapGenerator>().Landmarks.TryGetValue("NORTH CLINIC", out location);
        return stage != Stage.Complete;
    }

    public void RegisterGarage(DistrictVehicle vehicle, Vector3 counter)
    {
        wagon = vehicle;
        dropOff = counter;
    }

    public void Begin()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        if (player == null || wagon == null)
        {
            enabled = false;
            return;
        }

        playerCamera = player.GetComponentInChildren<Camera>();
        if (playerCamera.TryGetComponent(out PlayerFlashlight flashlight)) flashlight.EnableBatteryUsage();
        foreach (Vector3 position in GetComponent<ProceduralMapGenerator>().Landmarks.Values)
        {
            patrolSites.Add(position);
            patrols.Add(position, 0);
        }

        var hud = FindAnyObjectByType<GameHUDUI>();
        if (hud != null && hud.HudCanvas != null)
        {
            hud.SetExplorationDisplay();
            Canvas canvas = hud.HudCanvas;
            objectiveText = AddLabel(canvas, "Current objective", new Vector2(0.5f, 1f), new Vector2(0, -58),
                new Vector2(640, 35), 19, TextAnchor.MiddleCenter);
            interactionText = AddLabel(canvas, "Interaction prompt", new Vector2(0.5f, 0.5f), new Vector2(0, -73),
                new Vector2(690, 45), 20, TextAnchor.MiddleCenter);
            inventoryText = AddLabel(canvas, "Survival supplies", new Vector2(0.5f, 0f), new Vector2(0, 30),
                new Vector2(570, 30), 14, TextAnchor.MiddleCenter);
        }
        ZombieSpawner.OnWaveCompleted += OnDefenseCompleted;
        WeaponEvents.OnShotFired += OnWeaponFired;
    }

    private void OnDestroy()
    {
        ZombieSpawner.OnWaveCompleted -= OnDefenseCompleted;
        WeaponEvents.OnShotFired -= OnWeaponFired;
    }

    private void Update()
    {
        if (Time.timeScale == 0f || player == null || player.IsDead) return;

        Keyboard keyboard = Keyboard.current;
        bool interact = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        bool wasDriving = wagon.HasDriver;
        string prompt = wasDriving ? "" : OnFoot(interact, keyboard);
        if (wasDriving && interact && !wagon.TryExit())
            ShowFeedback(wagon.Speed > 1.5f ? "Stop the wagon before exiting" : "Move the wagon to clear an exit");

        if (keyboard != null && keyboard.qKey.wasPressedThisFrame && food > 0
            && player.CurrentHealth < player.MaxHealth)
        {
            food--;
            player.Heal(25f);
            ShowFeedback("Ate a snack");
        }
        if (keyboard != null && keyboard.bKey.wasPressedThisFrame && batteries > 0
            && playerCamera.TryGetComponent(out PlayerFlashlight light) && light.TryRecharge())
        {
            batteries--;
            ShowFeedback("Replaced flashlight battery");
        }

        if (Time.time >= nextPatrolCheck) CheckPatrols();
        if (objectiveText != null)
        {
            objectiveText.text = TryGetObjectiveLocation(out Vector3 goal)
                ? $"{Objective}   •   {Mathf.RoundToInt(Vector3.Distance(player.transform.position, goal))} m" : Objective;
            interactionText.text = Time.time < messageUntil ? feedback : prompt;
            inventoryText.text = wagon.HasDriver
                ? $"{wagon.Speed * 3.6f:0} km/h    •    Fuel {wagon.FuelFraction:P0}    •    Wagon {wagon.Condition:P0}"
                : $"Fuel cans {fuelCans}   •   Snacks {food} [Q]   •   Batteries {batteries} [B]   •   Toolkits {repairKits}";
        }
    }

    private string OnFoot(bool interact, Keyboard keyboard)
    {
        Vector3 playerPosition = player.transform.position;
        if (stage == Stage.ReturnMedicine && Reachable(dropOff, 2.5f))
        {
            if (interact && ZombieSpawner.Instance != null && ZombieSpawner.Instance.BeginDefense())
                stage = Stage.Defend;
            return "E  Deliver the medicine";
        }

        if (stage == Stage.Complete && Reachable(dropOff, 2.5f))
        {
            if (interact && ZombieSpawner.Instance != null && ZombieSpawner.Instance.BeginDefense())
                stage = Stage.Defend;
            return "E  Start another defense";
        }

        int closest = -1;
        float best = 2.4f;
        for (int i = 0; i < supplies.Count; i++)
        {
            var (_, item) = supplies[i];
            if (!item.activeSelf) continue;
            float distance = Vector3.Distance(playerPosition, item.transform.position);
            if (distance >= best || !Reachable(item.transform.position, 2.7f)) continue;
            best = distance;
            closest = i;
        }
        if (closest >= 0)
        {
            var (kind, item) = supplies[closest];
            if (interact)
            {
                Collect(kind);
                item.SetActive(false);
            }
            return "E  Pick up " + SupplyName(kind);
        }

        if (!wagon.CanReach(player.transform)) return TalkToNearbySurvivor(interact);
        Vector3 local = wagon.transform.InverseTransformPoint(playerPosition);
        if (local.z < -1.55f && Mathf.Abs(local.x) < 1.4f)
        {
            if (keyboard != null && keyboard.tKey.wasPressedThisFrame) StoreSupply();
            if (keyboard != null && keyboard.gKey.wasPressedThisFrame) RetrieveSupply();
            if (fuelCans > 0 && wagon.FuelFraction < 0.95f)
            {
                if (interact && wagon.Refuel())
                {
                    fuelCans--;
                    ShowFeedback("Wagon refueled");
                }
                return $"E  Refuel   •   T/G  Trunk {trunkFuel + trunkFood + trunkRepairs}/{TrunkCapacity}";
            }
        }
        if (local.z > 1.45f && repairKits > 0 && wagon.Condition < 1f)
        {
            if (interact && wagon.Repair())
            {
                repairKits--;
                ShowFeedback("Wagon repaired");
            }
            return "E  Repair wagon";
        }

        if (wagon.FuelFraction <= 0f) return "Out of fuel   •   Use a fuel can at the rear";
        if (wagon.Condition <= 0f) return "Wagon damaged   •   Use a toolkit at the hood";
        if (!wagon.IsParked) return "Wait for the wagon to stop";
        if (interact && wagon.TryEnter(player) && stage == Stage.GetWagon) stage = Stage.FindMedicine;
        return local.z < -1.55f ? "E  Drive wagon   •   T  Store   G  Withdraw" : "E  Drive wagon";
    }

    private string TalkToNearbySurvivor(bool interact)
    {
        DistrictSurvivor nearest = null;
        float bestDistance = 3f;
        foreach (DistrictSurvivor survivor in survivors)
        {
            if (survivor == null) continue;
            float distance = Vector3.Distance(player.transform.position, survivor.transform.position);
            if (distance >= bestDistance || !Reachable(survivor.TalkPoint, 3.2f)) continue;
            nearest = survivor;
            bestDistance = distance;
        }
        if (nearest == null) return "";
        if (interact) ShowFeedback($"{nearest.name} · {nearest.Talk()}", 4.5f);
        return $"E  Talk to {nearest.name}";
    }

    private bool Reachable(Vector3 target, float maxDistance)
    {
        Vector3 camera = playerCamera.transform.position;
        if (Vector3.Distance(camera, target) > maxDistance) return false;
        return !Physics.Linecast(camera, Vector3.Lerp(camera, target, 0.95f),
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void Collect(SupplyKind kind)
    {
        switch (kind)
        {
            case SupplyKind.Fuel:
                fuelCans++;
                break;
            case SupplyKind.Medicine:
                if (stage is Stage.GetWagon or Stage.FindMedicine) stage = Stage.ReturnMedicine;
                break;
            case SupplyKind.Food: food++; break;
            case SupplyKind.Battery: batteries++; break;
            case SupplyKind.RepairKit: repairKits++; break;
        }
        ShowFeedback("Picked up " + SupplyName(kind));
    }

    private void StoreSupply()
    {
        if (trunkFuel + trunkFood + trunkRepairs >= TrunkCapacity)
        {
            ShowFeedback("Trunk is full");
            return;
        }

        if (food > 0) { food--; trunkFood++; }
        else if (repairKits > 0) { repairKits--; trunkRepairs++; }
        else if (fuelCans > 0) { fuelCans--; trunkFuel++; }
        else { ShowFeedback("Carry a snack, toolkit, or fuel can to store it"); return; }
        ShowFeedback("Stored one supply");
    }

    private void RetrieveSupply()
    {
        if (trunkFuel > 0) { trunkFuel--; fuelCans++; }
        else if (trunkRepairs > 0) { trunkRepairs--; repairKits++; }
        else if (trunkFood > 0) { trunkFood--; food++; }
        else { ShowFeedback("Trunk is empty"); return; }
        ShowFeedback("Withdrew one supply");
    }

    private void CheckPatrols()
    {
        nextPatrolCheck = Time.time + 1.5f;
        if (ZombieSpawner.Instance == null || stage == Stage.Defend || stage == Stage.Complete) return;
        foreach (Vector3 site in patrolSites)
        {
            if (patrols[site] >= 2 || (site - player.transform.position).sqrMagnitude > 20f * 20f) continue;
            if (ZombieSpawner.Instance.TrySpawnPatrol(site)) patrols[site]++;
        }
    }

    public void ReportNoise(Vector3 position, float range)
    {
        foreach (AnimatedZombieController enemy in FindObjectsByType<AnimatedZombieController>(FindObjectsInactive.Exclude))
            enemy.HearNoise(position, range);
    }

    private void OnWeaponFired() => ReportNoise(player.transform.position, 36f);

    private void OnDefenseCompleted(int wave)
    {
        if (stage == Stage.Defend) stage = Stage.Complete;
    }

    public void ShowFeedback(string message, float seconds = 2f)
    {
        feedback = message;
        messageUntil = Time.time + seconds;
    }

    private static string SupplyName(SupplyKind kind) => kind switch
    {
        SupplyKind.Fuel => "a fuel can",
        SupplyKind.Medicine => "the medicine",
        SupplyKind.Food => "a snack",
        SupplyKind.Battery => "a flashlight battery",
        _ => "a repair toolkit"
    };

    private static Text AddLabel(Canvas canvas, string name, Vector2 anchor, Vector2 offset,
        Vector2 size, int pointSize, TextAnchor alignment)
    {
        Text label = new GameObject(name).AddComponent<Text>();
        label.transform.SetParent(canvas.transform, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
        label.rectTransform.anchoredPosition = offset;
        label.rectTransform.sizeDelta = size;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = pointSize;
        label.fontStyle = FontStyle.Bold;
        label.color = new Color(0.95f, 0.89f, 0.72f);
        label.alignment = alignment;
        label.raycastTarget = false;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.03f, 0.04f, 0.05f, 0.95f);
        shadow.effectDistance = new Vector2(1.2f, -1.2f);
        return label;
    }
}
