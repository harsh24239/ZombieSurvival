using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// <summary>Physics, seat controls, and presentation for the district's usable wagon.</summary>
public sealed class DistrictVehicle : MonoBehaviour
{
    private struct Wheel
    {
        public WheelCollider Collider;
        public Transform Visual;
        public Quaternion VisualOffset;
    }

    private readonly List<Wheel> wheels = new(4);
    private readonly List<Light> headlights = new(2);
    private readonly RaycastHit[] obstructionHits = new RaycastHit[12];
    private readonly Vector3 seat = new(-0.47f, 0.95f, 0.22f);
    private Rigidbody body;
    private DistrictExpedition expedition;
    private NavMeshObstacle obstacle;
    private CharacterController driverCapsule;
    private PlayerController walk;
    private PlayerHealth driver;
    private Camera camera;
    private CameraController look;
    private PlayerFlashlight flashlight;
    private GameHUDUI hud;
    private WeaponSwitcher weaponSwitcher;
    private AudioSource engine;
    private AudioClip engineClip, hornClip;
    private Vector3 cameraLocalPosition;
    private Quaternion cameraLocalRotation;
    private float originalFov;
    private float nextEngineNoise;
    private float fuel;
    private float condition = 1f;
    private const float FuelCapacity = 52f;
    private const float ExitSpeed = 1.5f;

    public bool HasDriver => driver != null;
    public float FuelFraction => fuel / FuelCapacity;
    public float Condition => condition;
    public float Speed => body == null ? 0f : body.linearVelocity.magnitude;
    public bool IsParked => Speed <= ExitSpeed;

    public void Initialize(GameObject modelAsset, DistrictExpedition owner)
    {
        expedition = owner;
        fuel = FuelCapacity * 0.40f;
        GameObject model = Instantiate(modelAsset, transform, false);
        Transform front = FindWheel(model, "Wheel_Front_Left");
        Transform rear = FindWheel(model, "Wheel_Rear_Left");
        if (transform.InverseTransformPoint(front.position).z < transform.InverseTransformPoint(rear.position).z)
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var chassis = gameObject.AddComponent<BoxCollider>();
        chassis.center = new Vector3(0f, 0.88f, 0f);
        chassis.size = new Vector3(1.76f, 1.15f, 4.42f);
        body = gameObject.AddComponent<Rigidbody>();
        body.mass = 1260f;
        body.centerOfMass = new Vector3(0f, 0.38f, 0f);
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.angularDamping = 1.8f;

        AddWheel(FindWheel(model, "Wheel_Front_Left"));
        AddWheel(FindWheel(model, "Wheel_Front_Right"));
        AddWheel(FindWheel(model, "Wheel_Rear_Left"));
        AddWheel(FindWheel(model, "Wheel_Rear_Right"));

        obstacle = gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = chassis.center;
        obstacle.size = new Vector3(2.10f, 1.8f, 4.6f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;
        obstacle.carvingTimeToStationary = 0.33f;

        engine = gameObject.AddComponent<AudioSource>();
        engine.spatialBlend = 1f;
        engine.loop = true;
        engine.volume = 0.12f;
        engine.minDistance = 3.2f;
        engine.maxDistance = 32f;
        engineClip = MakeTone("Wagon engine", 42f, 1f);
        hornClip = MakeTone("Wagon horn", 224f, 0.45f);
        engine.clip = engineClip;

        AddHeadlight(-0.67f);
        AddHeadlight(0.67f);
    }

    private static Transform FindWheel(GameObject model, string name)
    {
        foreach (Transform child in model.GetComponentsInChildren<Transform>())
            if (child.name == name) return child;
        throw new System.InvalidOperationException($"The wagon FBX is missing {name}.");
    }

    private void AddWheel(Transform visual)
    {
        Vector3 center = transform.InverseTransformPoint(visual.position);
        var anchor = new GameObject("Suspension " + visual.name).transform;
        anchor.SetParent(transform, false);
        anchor.localPosition = center + Vector3.up * 0.13f;
        var wheel = anchor.gameObject.AddComponent<WheelCollider>();
        wheel.radius = 0.368f;
        wheel.suspensionDistance = 0.25f;
        wheel.mass = 24f;
        wheel.wheelDampingRate = 0.6f;
        wheel.ConfigureVehicleSubsteps(5f, 8, 12);

        JointSpring suspension = wheel.suspensionSpring;
        suspension.spring = 33500f;
        suspension.damper = 4800f;
        suspension.targetPosition = 0.52f;
        wheel.suspensionSpring = suspension;

        WheelFrictionCurve lateral = wheel.sidewaysFriction;
        lateral.stiffness = 1.22f;
        wheel.sidewaysFriction = lateral;
        Quaternion offset = Quaternion.Inverse(transform.rotation) * visual.rotation;
        visual.SetParent(transform, true);
        wheels.Add(new Wheel { Collider = wheel, Visual = visual, VisualOffset = offset });
    }

    private void AddHeadlight(float x)
    {
        var light = new GameObject("Wagon headlight").AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.transform.localPosition = new Vector3(x, 0.9f, 2.2f);
        light.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
        light.type = LightType.Spot;
        light.range = 30f;
        light.spotAngle = 56f;
        light.innerSpotAngle = 22f;
        light.intensity = 12f;
        light.color = new Color(1f, 0.91f, 0.76f);
        light.enabled = false;
        headlights.Add(light);
    }

    public bool Refuel()
    {
        if (FuelFraction >= 0.95f) return false;
        fuel = Mathf.Min(FuelCapacity, fuel + 38f);
        return true;
    }

    public bool Repair()
    {
        if (condition >= 1f) return false;
        condition = Mathf.Min(1f, condition + 0.65f);
        return true;
    }

    public bool TryEnter(PlayerHealth player)
    {
        if (driver != null || player == null || player.IsDead || fuel <= 0f || condition <= 0f || !IsParked
            || !CanReach(player.transform))
            return false;

        driverCapsule = player.GetComponent<CharacterController>();
        walk = player.GetComponent<PlayerController>();
        camera = player.GetComponentInChildren<Camera>();
        if (driverCapsule == null || walk == null || camera == null) return false;

        look = camera.GetComponent<CameraController>();
        flashlight = camera.GetComponent<PlayerFlashlight>();
        hud = FindAnyObjectByType<GameHUDUI>();
        weaponSwitcher = FindAnyObjectByType<WeaponSwitcher>();
        cameraLocalPosition = camera.transform.localPosition;
        cameraLocalRotation = camera.transform.localRotation;
        originalFov = camera.fieldOfView;
        driver = player;
        driver.Death += OnDriverDied;
        walk.enabled = false;
        driverCapsule.enabled = false;
        if (look != null) { look.SetAiming(false); look.enabled = false; }
        if (flashlight != null) flashlight.SetVehicleMode(true);
        if (weaponSwitcher != null) weaponSwitcher.SetSuspended(true);
        if (hud != null) hud.SetVehicleDisplay(true);
        foreach (Light lamp in headlights) lamp.enabled = true;
        engine.Play();
        UpdateDriverPose(true);
        return true;
    }

    public bool CanReach(Transform player)
    {
        Vector3 local = transform.InverseTransformPoint(player.position);
        if (Mathf.Abs(local.x) > 2.45f || Mathf.Abs(local.z) > 3.25f || Mathf.Abs(local.y - 1f) > 1.3f)
            return false;

        Vector3 start = player.position + Vector3.up * 0.19f;
        Vector3 handle = transform.TransformPoint(new Vector3(0f, 1.05f, Mathf.Clamp(local.z, -1.7f, 1.7f)));
        return !Physics.Linecast(start, handle, out RaycastHit first, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || first.transform.IsChildOf(transform);
    }

    public bool TryExit()
    {
        if (driver == null || Speed > ExitSpeed) return false;

        foreach (Vector3 offset in new[] { new Vector3(-1.75f, 0, 0), new Vector3(1.75f, 0, 0),
                     new Vector3(0, 0, -2.9f), new Vector3(0, 0, 2.9f) })
        {
            Vector3 point = transform.TransformPoint(offset);
            if (!Physics.Raycast(point + Vector3.up, Vector3.down, out RaycastHit ground, 2.05f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.65f)
                continue;

            Vector3 center = ground.point + Vector3.up * (driverCapsule.height * 0.5f + 0.06f);
            float radius = driverCapsule.radius * 0.95f;
            float halfLine = Mathf.Max(0f, driverCapsule.height * 0.5f - radius);
            if (Physics.CheckCapsule(center - Vector3.up * halfLine, center + Vector3.up * halfLine,
                    radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            Vector3 exitOrigin = transform.position + Vector3.up * 0.95f;
            if (ObstructionDistance(exitOrigin, center - exitOrigin, 0.22f) < (center - exitOrigin).magnitude)
                continue;

            ReleaseDriver(center - driverCapsule.center);
            return true;
        }
        return false;
    }

    private void ReleaseDriver(Vector3 position)
    {
        driver.Death -= OnDriverDied;
        driver.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        camera.transform.SetLocalPositionAndRotation(cameraLocalPosition, cameraLocalRotation);
        camera.fieldOfView = originalFov;
        if (look != null) look.enabled = true;
        if (flashlight != null) flashlight.SetVehicleMode(false);
        driverCapsule.enabled = true;
        walk.enabled = true;
        if (weaponSwitcher != null) weaponSwitcher.SetSuspended(false);
        if (hud != null) hud.SetVehicleDisplay(false);
        foreach (Light lamp in headlights) lamp.enabled = false;
        engine.Stop();
        driver = null;
        Physics.SyncTransforms();
    }

    private void OnDriverDied()
    {
        foreach (Light lamp in headlights) lamp.enabled = false;
        engine.Stop();
    }

    private void Update()
    {
        if (driver == null || driver.IsDead || Time.timeScale == 0f) return;
        if (Keyboard.current?.hKey.wasPressedThisFrame == true)
        {
            engine.PlayOneShot(hornClip, 0.65f);
            expedition.ReportNoise(transform.position, 46f);
        }
        if (Speed > 2f && Time.time >= nextEngineNoise)
        {
            nextEngineNoise = Time.time + 1.1f;
            expedition.ReportNoise(transform.position, 18f);
        }
        engine.pitch = Mathf.Lerp(0.85f, 1.85f, Mathf.Clamp01(Speed / 19f));
    }

    private void FixedUpdate()
    {
        if (body == null) return;
        Keyboard key = Keyboard.current;
        bool controlling = driver != null && !driver.IsDead && key != null;
        float throttle = controlling ? (key.wKey.isPressed ? 1f : 0f) - (key.sKey.isPressed ? 1f : 0f) : 0f;
        float steer = controlling ? (key.dKey.isPressed ? 1f : 0f) - (key.aKey.isPressed ? 1f : 0f) : 0f;
        float signedSpeed = Vector3.Dot(body.linearVelocity, transform.forward);
        bool handbrake = controlling && key.spaceKey.isPressed;
        bool opposing = Mathf.Abs(signedSpeed) > 0.8f && throttle * signedSpeed < 0f;
        bool canDrive = fuel > 0f && condition > 0f;
        float motor = !opposing && !handbrake && canDrive && (throttle > 0 ? signedSpeed < 21f : signedSpeed > -7f)
            ? throttle * 430f * Mathf.Lerp(0.52f, 1f, condition) : 0f;
        float brake = handbrake || opposing ? 1300f : !controlling ? 780f : Mathf.Abs(throttle) < 0.01f ? 62f : 0f;

        for (int i = 0; i < wheels.Count; i++)
        {
            WheelCollider wheel = wheels[i].Collider;
            if (i < 2) wheel.steerAngle = Mathf.MoveTowards(wheel.steerAngle,
                steer * Mathf.Lerp(31f, 11f, Speed / 21f), Time.fixedDeltaTime * 95f);
            wheel.motorTorque = i >= 2 ? motor : 0f;
            wheel.brakeTorque = brake;
        }

        if (Mathf.Abs(motor) > 0.1f)
            fuel = Mathf.Max(0f, fuel - Time.fixedDeltaTime * (0.18f + Speed * 0.014f));

        if (body.linearVelocity.sqrMagnitude > 0.1f)
            body.AddForce(-transform.up * (Speed * 28f), ForceMode.Force);
    }

    private void LateUpdate()
    {
        if (body == null) return;
        foreach (Wheel wheel in wheels)
        {
            wheel.Collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
            wheel.Visual.SetPositionAndRotation(position, rotation * wheel.VisualOffset);
        }
        if (driver != null && !driver.IsDead) UpdateDriverPose(false);
    }

    private void UpdateDriverPose(bool immediate)
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        driver.transform.SetPositionAndRotation(transform.TransformPoint(seat), Quaternion.LookRotation(forward));
        Vector3 pivot = transform.position + Vector3.up * 1.58f;
        Vector3 offset = Vector3.up * 1.35f - forward * 5.2f;
        float distance = ObstructionDistance(pivot, offset, 0.23f);
        bool obstructed = distance < offset.magnitude;
        Vector3 desired = pivot + offset.normalized * (obstructed ? Mathf.Max(0.45f, distance - 0.09f) : distance);

        camera.transform.position = immediate || obstructed ? desired
            : Vector3.Lerp(camera.transform.position, desired, 1f - Mathf.Exp(-11f * Time.deltaTime));
        camera.transform.rotation = Quaternion.LookRotation(pivot + forward * 1.6f - camera.transform.position);
        camera.fieldOfView = Mathf.Lerp(camera.fieldOfView, 66f + Mathf.Clamp(Speed * 0.40f, 0f, 8f),
            Time.deltaTime * 7f);
    }

    private float ObstructionDistance(Vector3 from, Vector3 offset, float radius)
    {
        float distance = offset.magnitude;
        int count = Physics.SphereCastNonAlloc(from, radius, offset.normalized, obstructionHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = obstructionHits[i];
            if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(driver.transform))
                distance = Mathf.Min(distance, hit.distance);
        }
        return distance;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.relativeVelocity.magnitude < 4.5f) return;
        condition = Mathf.Max(0f, condition - collision.relativeVelocity.magnitude * 0.014f);
        expedition.ReportNoise(transform.position, 24f);
        if (driver != null && condition <= 0f) expedition.ShowFeedback("Wagon disabled • Repair at the hood");
    }

    private void OnDestroy()
    {
        if (driver != null) driver.Death -= OnDriverDied;
        if (engineClip != null) Destroy(engineClip);
        if (hornClip != null) Destroy(hornClip);
    }

    private static AudioClip MakeTone(string label, float frequency, float duration)
    {
        const int rate = 22050;
        var samples = new float[Mathf.RoundToInt(rate * duration)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = (float)i / rate;
            float phase = time * frequency * (Mathf.PI * 2f);
            float fade = Mathf.Clamp01(time * 34f) * Mathf.Clamp01((duration - time) * 28f);
            samples[i] = fade * (Mathf.Sin(phase) * 0.58f + Mathf.Sin(phase * 2f) * 0.25f);
        }
        AudioClip clip = AudioClip.Create(label, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
