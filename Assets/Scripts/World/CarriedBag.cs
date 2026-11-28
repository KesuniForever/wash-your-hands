using System;
using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// A bag a character carries on a strap (Khelda's playtest #1/#8, 27 Nov 2026: Kate's and Hannah's
    /// bags were missing). The bag hangs at a spot on the body (the hip) and its strap is drawn every
    /// frame from the bag's two rings over the body (the shoulder), so it stays on the shoulder while the
    /// mocap moves her. Spots are given in the body's own frame (right, up, forward), measured from a bone,
    /// so they read the same on every rig. Runs after the take and <see cref="HandReach"/> have posed her.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class CarriedBag : MonoBehaviour
    {
        /// <summary>Which part of the body a spot turns with.</summary>
        public enum Frame
        {
            /// <summary>The pelvis: right from hip to hip, up along the spine.</summary>
            Hips,
            /// <summary>The chest: right from shoulder to shoulder, up toward the neck.</summary>
            Chest,
        }

        /// <summary>One point the strap passes through: a bone, and where from it in the body's frame (m).</summary>
        [Serializable]
        public struct StrapPoint
        {
            public HumanBodyBones Bone;
            public Frame Frame;
            [Tooltip("Metres from the bone: x right, y up, z forward (the body's own directions).")]
            public Vector3 Offset;
        }

        [SerializeField, Tooltip("The wearer's Humanoid Animator.")]
        private Animator _wearer;

        [SerializeField, Tooltip("The bone the bag hangs from.")]
        private HumanBodyBones _hangFrom = HumanBodyBones.Hips;

        [SerializeField, Tooltip("Which body frame the bag turns with.")]
        private Frame _hangFrame = Frame.Hips;

        [SerializeField, Tooltip("Where the bag sits from that bone: x right, y up, z forward (m).")]
        private Vector3 _offset = new Vector3(-0.2f, -0.05f, 0f);

        [SerializeField, Tooltip("The bag's turn in the body's frame (degrees).")]
        private Vector3 _turn;

        [SerializeField, Tooltip("The bag model (a child of this object).")]
        private Transform _bag;

        [SerializeField, Tooltip("The strap's ring on the bag's front side (a child of the bag model).")]
        private Transform _frontRing;

        [SerializeField, Tooltip("The strap's ring on the bag's back side (a child of the bag model).")]
        private Transform _backRing;

        [SerializeField, Tooltip("Where the strap passes over the body, from the front ring to the back ring.")]
        private StrapPoint[] _strap = Array.Empty<StrapPoint>();

        [SerializeField, Tooltip("Draws the strap.")]
        private LineRenderer _line;

        [SerializeField, Range(1, 12), Tooltip("Line segments between two strap points (smoothness).")]
        private int _segments = 6;

        private Vector3[] _knots = Array.Empty<Vector3>();
        private Vector3[] _drawn = Array.Empty<Vector3>();

        private void LateUpdate()
        {
            if (_wearer == null || !_wearer.isHuman || _bag == null) return;
            Transform bone = _wearer.GetBoneTransform(_hangFrom);
            if (bone == null || !Basis(_hangFrame, out Vector3 right, out Vector3 up, out Vector3 forward)) return;

            Quaternion body = Quaternion.LookRotation(forward, up);
            _bag.SetPositionAndRotation(bone.position + right * _offset.x + up * _offset.y + forward * _offset.z,
                body * Quaternion.Euler(_turn));
            DrawStrap();
        }

        /// <summary>The body's right, up and forward at <paramref name="frame"/>, from the bones themselves.</summary>
        private bool Basis(Frame frame, out Vector3 right, out Vector3 up, out Vector3 forward)
        {
            right = up = forward = Vector3.zero;
            HumanBodyBones l, r, low, high;
            if (frame == Frame.Hips) { l = HumanBodyBones.LeftUpperLeg; r = HumanBodyBones.RightUpperLeg; low = HumanBodyBones.Hips; high = HumanBodyBones.Spine; }
            else { l = HumanBodyBones.LeftUpperArm; r = HumanBodyBones.RightUpperArm; low = HumanBodyBones.Spine; high = HumanBodyBones.Neck; }
            Transform lt = _wearer.GetBoneTransform(l), rt = _wearer.GetBoneTransform(r);
            Transform lo = _wearer.GetBoneTransform(low), hi = _wearer.GetBoneTransform(high);
            if (lt == null || rt == null || lo == null || hi == null) return false;
            right = (rt.position - lt.position).normalized;
            Vector3 along = hi.position - lo.position;
            forward = Vector3.Cross(right, along).normalized;
            if (forward.sqrMagnitude < 0.5f) return false;
            up = Vector3.Cross(forward, right);
            return true;
        }

        private void DrawStrap()
        {
            if (_line == null || _frontRing == null || _backRing == null) return;
            int count = _strap.Length + 2;
            if (_knots.Length != count) _knots = new Vector3[count];
            _knots[0] = _frontRing.position;
            for (int i = 0; i < _strap.Length; i++)
            {
                StrapPoint p = _strap[i];
                Transform bone = _wearer.GetBoneTransform(p.Bone);
                if (bone == null || !Basis(p.Frame, out Vector3 right, out Vector3 up, out Vector3 forward)) return;
                _knots[i + 1] = bone.position + right * p.Offset.x + up * p.Offset.y + forward * p.Offset.z;
            }
            _knots[count - 1] = _backRing.position;

            // Catmull-Rom through the knots: a smooth strap that still passes every point.
            int drawn = (count - 1) * _segments + 1;
            if (_drawn.Length != drawn) _drawn = new Vector3[drawn];
            int k = 0;
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 p0 = _knots[Mathf.Max(0, i - 1)], p1 = _knots[i], p2 = _knots[i + 1], p3 = _knots[Mathf.Min(count - 1, i + 2)];
                for (int s = 0; s < _segments; s++)
                {
                    float t = s / (float)_segments;
                    _drawn[k++] = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t));
                }
            }
            _drawn[k] = _knots[count - 1];
            _line.positionCount = drawn;
            _line.SetPositions(_drawn);
        }
    }
}
