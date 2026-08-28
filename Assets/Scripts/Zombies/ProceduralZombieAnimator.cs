using UnityEngine;

public class ProceduralZombieAnimator : MonoBehaviour
{
    private Transform headTransform;
    private Transform torsoTransform;
    private Transform leftArmTransform;
    private Transform rightArmTransform;
    private Transform leftLegTransform;
    private Transform rightLegTransform;

    private Transform playerTransform;
    private Vector3 lastPosition;
    private float moveSpeed;
    private float strideCycle;
    private float flinchTimer;
    private float attackTimer;

    private Quaternion origHeadRot = Quaternion.identity;
    private Quaternion origLeftArmRot = Quaternion.identity;
    private Quaternion origRightArmRot = Quaternion.identity;
    private Quaternion origLeftLegRot = Quaternion.identity;
    private Quaternion origRightLegRot = Quaternion.identity;

    private void Start()
    {
        lastPosition = transform.position;
        PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
        if (player != null)
        {
            playerTransform = player.transform;
        }

        LocateOrBuildLimbRig();
    }

    private void LocateOrBuildLimbRig()
    {
        // Try finding bones by name in hierarchy
        Transform[] allTransforms = GetComponentsInChildren<Transform>();
        foreach (Transform t in allTransforms)
        {
            string n = t.name.ToLower();
            if (headTransform == null && n.Contains("head")) headTransform = t;
            else if (leftArmTransform == null && (n.Contains("arm_l") || n.Contains("leftarm") || n.Contains("shoulder_l"))) leftArmTransform = t;
            else if (rightArmTransform == null && (n.Contains("arm_r") || n.Contains("rightarm") || n.Contains("shoulder_r"))) rightArmTransform = t;
            else if (leftLegTransform == null && (n.Contains("leg_l") || n.Contains("leftleg") || n.Contains("thigh_l"))) leftLegTransform = t;
            else if (rightLegTransform == null && (n.Contains("leg_r") || n.Contains("rightleg") || n.Contains("thigh_r"))) rightLegTransform = t;
            else if (torsoTransform == null && (n.Contains("spine") || n.Contains("chest") || n.Contains("torso"))) torsoTransform = t;
        }

        // If generic primitive capsule or mesh without bone names, construct procedural limb visual rig
        if (leftArmTransform == null || rightArmTransform == null || leftLegTransform == null || rightLegTransform == null)
        {
            ConstructProceduralVisualLimbs();
        }

        if (headTransform != null) origHeadRot = headTransform.localRotation;
        if (leftArmTransform != null) origLeftArmRot = leftArmTransform.localRotation;
        if (rightArmTransform != null) origRightArmRot = rightArmTransform.localRotation;
        if (leftLegTransform != null) origLeftLegRot = leftLegTransform.localRotation;
        if (rightLegTransform != null) origRightLegRot = rightLegTransform.localRotation;
    }

    private void ConstructProceduralVisualLimbs()
    {
        // Create Left Arm
        GameObject lArm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lArm.name = "Proc_LeftArm";
        lArm.transform.SetParent(transform, false);
        lArm.transform.localPosition = new Vector3(-0.45f, 1.2f, 0.1f);
        lArm.transform.localScale = new Vector3(0.18f, 0.65f, 0.18f);
        if (lArm.GetComponent<Collider>() != null) Destroy(lArm.GetComponent<Collider>());
        leftArmTransform = lArm.transform;

        // Create Right Arm
        GameObject rArm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rArm.name = "Proc_RightArm";
        rArm.transform.SetParent(transform, false);
        rArm.transform.localPosition = new Vector3(0.45f, 1.2f, 0.1f);
        rArm.transform.localScale = new Vector3(0.18f, 0.65f, 0.18f);
        if (rArm.GetComponent<Collider>() != null) Destroy(rArm.GetComponent<Collider>());
        rightArmTransform = rArm.transform;

        // Create Left Leg
        GameObject lLeg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lLeg.name = "Proc_LeftLeg";
        lLeg.transform.SetParent(transform, false);
        lLeg.transform.localPosition = new Vector3(-0.2f, 0.45f, 0f);
        lLeg.transform.localScale = new Vector3(0.2f, 0.75f, 0.2f);
        if (lLeg.GetComponent<Collider>() != null) Destroy(lLeg.GetComponent<Collider>());
        leftLegTransform = lLeg.transform;

        // Create Right Leg
        GameObject rLeg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rLeg.name = "Proc_RightLeg";
        rLeg.transform.SetParent(transform, false);
        rLeg.transform.localPosition = new Vector3(0.2f, 0.45f, 0f);
        rLeg.transform.localScale = new Vector3(0.2f, 0.75f, 0.2f);
        if (rLeg.GetComponent<Collider>() != null) Destroy(rLeg.GetComponent<Collider>());
        rightLegTransform = rLeg.transform;

        // Create Head if missing
        if (headTransform == null)
        {
            GameObject headObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            headObj.name = "Proc_Head";
            headObj.transform.SetParent(transform, false);
            headObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            headObj.transform.localScale = Vector3.one * 0.45f;
            if (headObj.GetComponent<Collider>() != null) Destroy(headObj.GetComponent<Collider>());
            headTransform = headObj.transform;
        }

        // Color limbs matching zombie skin
        Renderer r = GetComponentInChildren<Renderer>();
        Color skinColor = r != null && r.material != null && r.material.HasProperty("_Color") ? r.material.color : new Color(0.3f, 0.4f, 0.3f);
        foreach (Renderer ren in GetComponentsInChildren<Renderer>())
        {
            if (ren != null && ren.material != null && ren.material.HasProperty("_Color"))
            {
                ren.material.color = skinColor;
            }
        }
    }

    private void Update()
    {
        Vector3 vel = (transform.position - lastPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        vel.y = 0f;
        moveSpeed = vel.magnitude;
        lastPosition = transform.position;

        bool isMoving = moveSpeed > 0.1f;
        if (isMoving)
        {
            strideCycle += Time.deltaTime * moveSpeed * 5.5f;
        }

        float legAngle = isMoving ? Mathf.Sin(strideCycle) * 35f : 0f;
        float armAngle = isMoving ? Mathf.Cos(strideCycle) * 25f : 0f;

        // Animate Legs (Stride Swing)
        if (leftLegTransform != null)
        {
            leftLegTransform.localRotation = origLeftLegRot * Quaternion.Euler(legAngle, 0f, 0f);
        }
        if (rightLegTransform != null)
        {
            rightLegTransform.localRotation = origRightLegRot * Quaternion.Euler(-legAngle, 0f, 0f);
        }

        // Animate Arms (Reaching / Clawing Forward)
        float reachOffset = 45f + (isMoving ? Mathf.Sin(strideCycle * 0.5f) * 15f : 0f);
        if (attackTimer > 0f)
        {
            reachOffset += 40f; // Lunge forward during attack
            attackTimer -= Time.deltaTime;
        }

        if (leftArmTransform != null)
        {
            leftArmTransform.localRotation = origLeftArmRot * Quaternion.Euler(-reachOffset + armAngle, 10f, 0f);
        }
        if (rightArmTransform != null)
        {
            rightArmTransform.localRotation = origRightArmRot * Quaternion.Euler(-reachOffset - armAngle, -10f, 0f);
        }

        // Head Tracking towards Player
        if (headTransform != null && playerTransform != null)
        {
            Vector3 lookDir = playerTransform.position + Vector3.up * 1.5f - headTransform.position;
            if (lookDir.sqrMagnitude > 0.1f)
            {
                Quaternion targetHeadRot = Quaternion.LookRotation(lookDir, Vector3.up);
                float flinchOffset = 0f;
                if (flinchTimer > 0f)
                {
                    flinchOffset = -25f; // Head recoil on hit
                    flinchTimer -= Time.deltaTime;
                }
                headTransform.rotation = Quaternion.Slerp(headTransform.rotation, targetHeadRot * Quaternion.Euler(flinchOffset, 0f, 0f), Time.deltaTime * 8f);
            }
        }
    }

    public void TriggerAttack()
    {
        attackTimer = 0.4f;
    }

    public void TriggerHitFlinch()
    {
        flinchTimer = 0.25f;
    }
}
