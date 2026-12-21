using UnityEngine;

namespace NightOwl
{
    // Hair, skirts, sleeves and the bust of an operative sway behind the body's motion: the avatar's own VRM spring
    // bones (chains, stiffness, drag and the body spheres they slide off), filled in by NightOwlAnimeBodies from the
    // file's data. Each joint's tip lags as a point on a string of fixed length that is pulled back to its modelled
    // direction, the scheme VRM defines for them.
    [DefaultExecutionOrder(-30)]   // after NOBodyRig has posed the body for the frame
    public class NOSpringBones : MonoBehaviour
    {
        [System.Serializable]
        public struct Joint
        {
            public Transform bone;
            public Vector3 tail;        // the tip, in the bone's space
            public float stiffness, gravity, drag, radius;
            public int firstSphere, sphereCount;   // into `hits`
        }

        [System.Serializable]
        public struct Sphere
        {
            public Transform bone;
            public Vector3 offset;      // in the bone's space
            public float radius;
        }

        public Joint[] joints;      // parents before children
        public Sphere[] spheres;
        public int[] hits;          // each joint's spheres, by index into `spheres`
        // How much of the body's own travel the tips are carried along. Left in the world they would trail flat
        // behind an operative sprinting at 8 m/s; fully carried they would never feel a dash.
        public float follow = 0.88f;

        Quaternion[] rest;
        Vector3[] tip, last;
        Vector3[] centre;
        Vector3 lastRoot;
        Animator anim;

        void Awake()
        {
            anim = GetComponent<Animator>();
            rest = new Quaternion[joints.Length];
            tip = new Vector3[joints.Length];
            last = new Vector3[joints.Length];
            centre = new Vector3[spheres.Length];
            for (int i = 0; i < joints.Length; i++) rest[i] = joints[i].bone.localRotation;
            Settle();
        }

        void OnEnable() { if (tip != null) Settle(); }

        // every tip back on its modelled line (spawn, teleport)
        public void Settle()
        {
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i].bone.localRotation = rest[i];
                tip[i] = last[i] = joints[i].bone.TransformPoint(joints[i].tail);
            }
            lastRoot = transform.position;
        }

        void LateUpdate()
        {
            float dt = anim != null && anim.updateMode == AnimatorUpdateMode.UnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 1f / 30f);
            Vector3 moved = transform.position - lastRoot;
            lastRoot = transform.position;
            if (moved.sqrMagnitude > 4f) { Settle(); return; }   // a jump of 2 m in one frame is a teleport
            Vector3 carry = moved * follow;
            float scale = transform.lossyScale.y;
            for (int i = 0; i < spheres.Length; i++) centre[i] = spheres[i].bone.TransformPoint(spheres[i].offset);
            for (int i = 0; i < joints.Length; i++)
            {
                var j = joints[i];
                Transform t = j.bone;
                Quaternion straight = t.parent.rotation * rest[i];
                Vector3 head = t.position;
                Vector3 axis = straight * j.tail.normalized;
                float length = j.tail.magnitude * scale;
                Vector3 now = tip[i] + carry, before = last[i] + carry;
                Vector3 next = now + (now - before) * (1f - j.drag) + axis * (j.stiffness * dt * scale) + Vector3.down * (j.gravity * dt * scale);
                next = head + (next - head).normalized * length;
                for (int k = 0; k < j.sphereCount; k++)
                {
                    int s = hits[j.firstSphere + k];
                    float reach = (j.radius + spheres[s].radius) * scale;
                    Vector3 off = next - centre[s];
                    if (off.sqrMagnitude >= reach * reach) continue;
                    next = centre[s] + off.normalized * reach;
                    next = head + (next - head).normalized * length;
                }
                last[i] = now;
                tip[i] = next;
                t.rotation = Quaternion.FromToRotation(axis, next - head) * straight;
            }
        }
    }
}
