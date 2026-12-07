using System;
using System.Collections.Generic;
using UnityEngine;

public partial class AnimatedZombieController
{
    private enum Expression { Blink, Tension, Mouth }

    private struct FootContact
    {
        public Vector3 Anchor;
        public Vector3 PreviousLocal;
        public float Weight;
        public bool Planted;
    }

    private readonly List<(SkinnedMeshRenderer renderer, int index, Expression expression)> expressions = new();
    private FootContact leftContact, rightContact;
    private Transform jaw, chest;
    private Quaternion relaxedJaw;
    private Vector3 jawAxis;
    private Vector3 lookTarget, impact;
    private float lookWeight, impactAmount, bodyPhase, jawAngle, blinkAt, previousYaw, lean, facialTension;
    private bool hasMouthShape;

    public bool HasGroundedGaze => jaw != null && animator != null && animator.isHuman;

    private void SetupPerformance()
    {
        if (animator == null || !animator.isHuman || !hasMoveSpeed) return;
        jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
        chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        if (jaw == null)
            foreach (Transform bone in animator.GetComponentsInChildren<Transform>())
                if (bone.name.Equals("unrealJaw_M", StringComparison.OrdinalIgnoreCase)) { jaw = bone; break; }
        if (jaw != null)
        {
            relaxedJaw = jaw.localRotation;
            jawAxis = jaw.InverseTransformDirection(transform.right);
        }

        foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Mesh mesh = skin.sharedMesh;
            if (mesh == null) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                if (name.Contains("blink", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("eyeclose", StringComparison.OrdinalIgnoreCase))
                    expressions.Add((skin, i, Expression.Blink));
                else if (name.Contains("angry", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("snarl", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("sneer", StringComparison.OrdinalIgnoreCase))
                    expressions.Add((skin, i, Expression.Tension));
                else if (name.Contains("openmouth", StringComparison.OrdinalIgnoreCase))
                {
                    expressions.Add((skin, i, Expression.Mouth));
                    hasMouthShape = true;
                }
            }
        }

        bodyPhase = UnityEngine.Random.Range(0f, 6.28f);
        blinkAt = Time.time + UnityEngine.Random.Range(1.6f, 5.2f);
        previousYaw = transform.eulerAngles.y;
        lookTarget = transform.position + transform.forward * 2f;
    }

    private void UpdatePerformanceTarget(Vector3 target, bool interested)
    {
        if (!hasMoveSpeed) return;
        lookWeight = Mathf.MoveTowards(lookWeight, interested ? 0.72f : 0.27f, Time.deltaTime * 2.35f);
        lookTarget = Vector3.Lerp(lookTarget, target + Vector3.up * 0.43f, 1f - Mathf.Exp(-12f * Time.deltaTime));
    }

    private void SetImpactPose(Vector3 worldDirection)
    {
        impact = worldDirection.sqrMagnitude < 0.01f ? Vector3.forward
            : transform.InverseTransformDirection(worldDirection.normalized);
        impactAmount = 1f;
    }

    private void LateUpdate()
    {
        if (!hasMoveSpeed || animator == null || isDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float time = Time.time;
        float yaw = transform.eulerAngles.y;
        float turnRate = Mathf.DeltaAngle(previousYaw, yaw) / dt;
        previousYaw = yaw;
        lean = Mathf.Lerp(lean, Mathf.Clamp(-turnRate * 0.031f, -6.5f, 6.5f), dt * 10f);
        impactAmount = Mathf.MoveTowards(impactAmount, 0f, dt * 4.2f);

        float gait = animator.GetFloat(MoveSpeed);
        if (chest != null)
        {
            float step = animator.GetCurrentAnimatorStateInfo(0).normalizedTime * Mathf.PI * 4f;
            float shoulderDrop = Mathf.Sin(step + bodyPhase) * Mathf.Min(gait * 1.2f, 3.5f);
            float breath = Mathf.Sin(time * 1.9f + bodyPhase) * 0.85f;
            Vector3 worldOffset = transform.right * (breath + impact.z * impactAmount * 11f)
                + transform.forward * (lean + shoulderDrop + impact.x * impactAmount * 14f);
            Vector3 localOffset = chest.InverseTransformDirection(worldOffset);
            chest.localRotation *= Quaternion.Euler(localOffset);
        }

        bool striking = time < attackEnds;
        float breathJaw = 3f + Mathf.Sin(time * 2.45f + bodyPhase) * 1.8f;
        float jawTarget = breathJaw + lookWeight * 5f + (striking ? 16f : 0f) + impactAmount * 7f;
        jawAngle = Mathf.MoveTowards(jawAngle, jawTarget, dt * (striking ? 125f : 42f));
        if (jaw != null)
            jaw.localRotation = relaxedJaw * Quaternion.AngleAxis(jawAngle * (hasMouthShape ? 0.42f : 1f), jawAxis);
        facialTension = Mathf.MoveTowards(facialTension, striking ? 74f : 5f + lookWeight * 31f + impactAmount * 22f,
            dt * (striking ? 195f : 90f));

        float blink = time >= blinkAt && time < blinkAt + 0.18f
            ? Mathf.Sin((time - blinkAt) * Mathf.PI / 0.18f) * 100f : 0f;
        if (time > blinkAt + 0.18f) blinkAt = time + UnityEngine.Random.Range(2.0f, 7.0f);
        foreach (var (renderer, index, expression) in expressions)
        {
            float weight = expression switch
            {
                Expression.Blink => blink,
                Expression.Tension => facialTension,
                _ => jawAngle * 1.9f
            };
            renderer.SetBlendShapeWeight(index, weight);
        }
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!hasMoveSpeed || animator == null || !animator.isHuman || isDead) return;
        Vector3 toTarget = lookTarget - transform.position;
        bool ahead = Vector3.Dot(transform.forward, toTarget.normalized) > -0.15f;
        animator.SetLookAtWeight(ahead ? lookWeight : 0f, 0.12f, 0.84f, 0.66f, 0.61f);
        animator.SetLookAtPosition(lookTarget + transform.right * (Mathf.Sin(Time.time * 0.83f + bodyPhase) * 0.07f));
        GroundFoot(AvatarIKGoal.LeftFoot, ref leftContact);
        GroundFoot(AvatarIKGoal.RightFoot, ref rightContact);
    }

    private void GroundFoot(AvatarIKGoal goal, ref FootContact contact)
    {
        Vector3 ankle = animator.GetIKPosition(goal);
        Vector3 local = transform.InverseTransformPoint(ankle);
        bool reverting = Time.time < attackEnds || Time.time < staggerUntil;
        RaycastHit ground = default;
        bool grounded = !reverting && Physics.Raycast(ankle + Vector3.up * 0.37f, Vector3.down,
            out ground, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && ground.normal.y >= 0.66f && !ground.transform.IsChildOf(transform);

        if (!grounded)
        {
            contact.Planted = false;
            contact.PreviousLocal = local;
            contact.Weight = 0f;
            animator.SetIKPositionWeight(goal, 0);
            animator.SetIKRotationWeight(goal, 0);
            return;
        }

        const float soleOffset = 0.086f;
        Vector3 surface = ground.point + Vector3.up * soleOffset;
        bool stance = ankle.y - surface.y < 0.105f && local.z <= contact.PreviousLocal.z + 0.009f;
        if (!stance || (surface - contact.Anchor).sqrMagnitude > 0.23f * 0.23f) contact.Planted = false;
        if (stance && !contact.Planted)
        {
            contact.Planted = true;
            contact.Anchor = surface;
        }

        contact.PreviousLocal = local;
        contact.Weight = Mathf.MoveTowards(contact.Weight,
            Mathf.Abs(ankle.y - surface.y) <= 0.24f && stance ? 0.76f : 0f, Time.deltaTime * 9f);
        animator.SetIKPositionWeight(goal, contact.Weight);
        animator.SetIKRotationWeight(goal, contact.Weight);
        animator.SetIKPosition(goal, contact.Planted ? contact.Anchor : surface);
        animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, ground.normal) * animator.GetIKRotation(goal));
    }
}
