using UnityEngine;
using UnityEngine.AI;

/// <summary>A survivor who keeps a post, moves between nearby tasks, and can give local directions.</summary>
public sealed class DistrictSurvivor : MonoBehaviour
{
    private struct Bone
    {
        public Transform Joint;
        public Quaternion Rest;
        public Vector3 PitchAxis;
    }

    private NavMeshAgent agent;
    private Transform player;
    private Vector3 post, task;
    private string line;
    private Bone head, chest, thighL, thighR, kneeL, kneeR, armL, armR, elbowL, elbowR;
    private float waitUntil, talkingUntil, cycle;
    private bool atTask;
    private bool hasRoute;

    public Vector3 TalkPoint => transform.position + Vector3.up * 1.48f;
    public bool IsRigged => head.Joint != null && thighL.Joint != null && armR.Joint != null;

    public void Initialize(GameObject model, Vector3 taskPoint, string guidance)
    {
        post = transform.position;
        task = taskPoint;
        line = guidance;
        var animator = model.GetComponentInChildren<Animator>();
        head = ReadBone(animator, HumanBodyBones.Head, "Head");
        chest = ReadBone(animator, HumanBodyBones.Chest, "Spine_02");
        thighL = ReadBone(animator, HumanBodyBones.LeftUpperLeg, "UpperLeg_L");
        thighR = ReadBone(animator, HumanBodyBones.RightUpperLeg, "UpperLeg_R");
        kneeL = ReadBone(animator, HumanBodyBones.LeftLowerLeg, "LowerLeg_L");
        kneeR = ReadBone(animator, HumanBodyBones.RightLowerLeg, "LowerLeg_R");
        armL = ReadBone(animator, HumanBodyBones.LeftUpperArm, "Shoulder_L");
        armR = ReadBone(animator, HumanBodyBones.RightUpperArm, "Shoulder_R");
        elbowL = ReadBone(animator, HumanBodyBones.LeftLowerArm, "Elbow_L");
        elbowR = ReadBone(animator, HumanBodyBones.RightLowerArm, "Elbow_R");
        foreach (Collider shape in model.GetComponentsInChildren<Collider>()) shape.enabled = false;
    }

    private Bone ReadBone(Animator animator, HumanBodyBones bone, string fallback)
    {
        Transform joint = animator != null && animator.avatar != null && animator.avatar.isHuman
            ? animator.GetBoneTransform(bone) : null;
        if (joint == null)
            foreach (Transform candidate in GetComponentsInChildren<Transform>())
                if (candidate.name == fallback) { joint = candidate; break; }
        return joint == null ? default : new Bone
        {
            Joint = joint,
            Rest = joint.localRotation,
            PitchAxis = joint.InverseTransformDirection(transform.right)
        };
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>()?.transform;
        waitUntil = Time.time + 3.5f;
        if (!NavMesh.SamplePosition(post, out NavMeshHit start, 0.6f, NavMesh.AllAreas)
            || !NavMesh.SamplePosition(task, out NavMeshHit end, 0.7f, NavMesh.AllAreas)) return;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
            || path.status != NavMeshPathStatus.PathComplete) return;

        post = start.position;
        task = end.position;
        transform.position = post;
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.speed = 0.93f;
        agent.acceleration = 3.2f;
        agent.radius = 0.30f;
        agent.height = 1.69f;
        agent.updateRotation = false;
        agent.stoppingDistance = 0.22f;
        hasRoute = agent.isOnNavMesh;
    }

    public string Talk()
    {
        talkingUntil = Time.time + 3.2f;
        return line;
    }

    private void Update()
    {
        Vector3 attention = player == null ? Vector3.zero : player.position - transform.position;
        attention.y = 0f;
        bool nearby = player != null && attention.sqrMagnitude < 4.2f * 4.2f
            && (!Physics.Linecast(TalkPoint, player.position, out RaycastHit first,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || first.transform.IsChildOf(player));
        if (hasRoute && agent.isOnNavMesh)
        {
            agent.isStopped = nearby;
            if (!nearby && !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance)
                && Time.time >= waitUntil)
            {
                atTask = !atTask;
                agent.SetDestination(atTask ? task : post);
                waitUntil = Time.time + 5f;
            }
        }
        Vector3 facing = nearby ? attention : hasRoute ? agent.desiredVelocity : Vector3.zero;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.02f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), Time.deltaTime * 105f);
    }

    private void LateUpdate()
    {
        float gait = hasRoute ? Mathf.Clamp01(agent.velocity.magnitude / 0.85f) : 0f;
        cycle += Time.deltaTime * gait * 6.8f;
        float step = Mathf.Sin(cycle) * gait;
        float breath = Mathf.Sin(Time.time * 1.6f + transform.position.x);
        float gesture = Time.time < talkingUntil ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6.3f) : 0f;
        Pitch(thighL, step * 19f);
        Pitch(thighR, -step * 19f);
        Pitch(kneeL, Mathf.Max(0f, step) * 17f);
        Pitch(kneeR, Mathf.Max(0f, -step) * 17f);
        Pitch(chest, breath * 1.35f + gait * 3f);
        Pitch(head, -breath * 1.8f + gesture * 3f);
        Aim(armL, elbowL, new Vector3(-0.14f, -1f, -step * 0.19f));
        Aim(armR, elbowR, new Vector3(0.14f, -1f, step * 0.19f + gesture * 0.38f));
        Pitch(elbowL, -8f - Mathf.Abs(step) * 8f);
        Pitch(elbowR, -12f - gesture * 39f - Mathf.Abs(step) * 8f);
    }

    private static void Pitch(Bone bone, float degrees)
    {
        if (bone.Joint != null) bone.Joint.localRotation = bone.Rest * Quaternion.AngleAxis(degrees, bone.PitchAxis);
    }

    private void Aim(Bone bone, Bone child, Vector3 destination)
    {
        if (bone.Joint == null || child.Joint == null) return;
        bone.Joint.localRotation = bone.Rest;
        Vector3 current = child.Joint.position - bone.Joint.position;
        bone.Joint.rotation = Quaternion.FromToRotation(current, transform.TransformDirection(destination)) * bone.Joint.rotation;
    }
}
