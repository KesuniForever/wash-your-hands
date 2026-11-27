using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Plants a body's feet on a floor (the scooter's floorboard) while a take plays: each ankle
    /// drops onto the floor's plane at its sole height, stays inside the floor's area, and the leg
    /// bends to reach it (two-bone, the same reach <see cref="HandReach"/> uses for arms). The foot
    /// keeps the take's angle. Runs after the directors have placed the body.
    /// Khelda's playtest, 27 Nov 2026: on the scooter her feet hung about 10 cm above the floorboard
    /// and her toes went through the leg shield (Lia rode a chair, not a scooter).
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class FootPlant : MonoBehaviour
    {
        [SerializeField, Tooltip("The body's Humanoid Animator.")]
        private Animator _animator;

        [SerializeField, Min(0f), Tooltip("Height of the ankle joint above the sole, m.")]
        private float _ankleHeight = 0.08f;

        [SerializeField, Min(0.01f), Tooltip("Seconds the feet take to settle on a floor or let it go.")]
        private float _easeSeconds = 0.2f;

        private Transform _floor;
        private Vector2 _halfSize;
        private float _weight;
        private bool _snap;
        private Leg _left;
        private Leg _right;

        /// <summary>The floor the feet stand on now, or null while they are the take's own.</summary>
        public Transform Floor => _floor;

        /// <summary>How far the feet are planted, 0 (the take's own) to 1 (on the floor).</summary>
        public float Weight => _weight;

        /// <summary>
        /// Plants the feet on <paramref name="floor"/>: its up is the floor's normal, its position the
        /// floor's centre, and each ankle stays within <paramref name="halfSize"/> of it along its right
        /// (x) and forward (y). Null lets the feet go back to the take.
        /// </summary>
        /// <param name="floor">The floor, or null.</param>
        /// <param name="halfSize">Half the floor's size along its right (x) and forward (y), m.</param>
        public void Plant(Transform floor, Vector2 halfSize)
        {
            _floor = floor;
            _halfSize = halfSize;
        }

        /// <summary>Lands (or lets go of) the floor this frame instead of easing: a cut.</summary>
        public void Snap() => _snap = true;

        private void LateUpdate()
        {
            if (_animator == null) return;
            if (_left == null)
            {
                _left = Leg.Build(_animator, true);
                _right = Leg.Build(_animator, false);
            }

            if (!_left.IsValid || !_right.IsValid) return;

            float want = _floor != null && _floor.gameObject.activeInHierarchy ? 1f : 0f;
            _weight = _snap ? want : Mathf.MoveTowards(_weight, want, Time.deltaTime / _easeSeconds);
            _snap = false;
            if (_weight <= 0.0001f || _floor == null) return;

            float w = Mathf.SmoothStep(0f, 1f, _weight);
            Step(_left, w);
            Step(_right, w);
        }

        private void Step(Leg leg, float w)
        {
            Quaternion takeTurn = leg.Foot.rotation;
            Vector3 offset = leg.Foot.position - _floor.position;
            float x = Mathf.Clamp(Vector3.Dot(offset, _floor.right), -_halfSize.x, _halfSize.x);
            float z = Mathf.Clamp(Vector3.Dot(offset, _floor.forward), -_halfSize.y, _halfSize.y);
            Vector3 ankle = _floor.position + _floor.right * x + _floor.forward * z + _floor.up * _ankleHeight;
            HandReach.Reach(leg.Upper, leg.Lower, leg.Foot, Vector3.Lerp(leg.Foot.position, ankle, w));
            leg.Foot.rotation = takeTurn;
        }

        private sealed class Leg
        {
            public Transform Upper;
            public Transform Lower;
            public Transform Foot;

            public bool IsValid => Upper != null && Lower != null && Foot != null;

            public static Leg Build(Animator animator, bool left) => new Leg
            {
                Upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                Lower = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg),
                Foot = animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot),
            };
        }
    }
}
