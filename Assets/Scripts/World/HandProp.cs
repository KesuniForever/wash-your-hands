using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// A small prop held in one hand of a Humanoid body (Khelda's playtest #15, 27 Nov 2026: Gerald
    /// says "I'm calling the police" with an empty hand). Each frame, after the take has posed the
    /// body, the prop is laid in the palm: its long side along the fingers, its face turned the way
    /// the palm faces, so it reads as held whatever the take does with the hand. Hidden until
    /// <see cref="Show"/>.
    /// </summary>
    [DefaultExecutionOrder(125)]
    public sealed class HandProp : MonoBehaviour
    {
        [SerializeField, Tooltip("The body's Humanoid Animator.")]
        private Animator _body;

        [SerializeField, Tooltip("The prop (a child of this object); shown only while held.")]
        private Transform _prop;

        [SerializeField, Tooltip("Held in the right hand (else the left).")]
        private bool _rightHand = true;

        [SerializeField, Tooltip("From the wrist: along the fingers (x), out of the palm (y), toward the thumb (z), in metres.")]
        private Vector3 _offset = new Vector3(0.07f, 0.025f, 0.01f);

        [SerializeField, Tooltip("Extra turn of the prop in the hand frame (degrees): set once so the model's face lies on the palm side.")]
        private Vector3 _turn;

        [SerializeField, Tooltip("While the prop is held, the four fingers close round it: the bend of each joint (knuckle, middle, tip) toward the palm, in degrees from straight. Zero leaves the take's fingers alone.")]
        private Vector3 _grip = new Vector3(22f, 28f, 16f);

        [SerializeField, Range(0f, 150f), Tooltip("While the prop is held, the forearm and wrist turn the palm up toward the face by up to this many degrees (half each, about the forearm), so the phone is seen being read instead of hidden against the chest. Zero leaves the take's wrist alone.")]
        private float _palmUp = 110f;

        private static readonly HumanBodyBones[] RightFingers =
            { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal };
        private static readonly HumanBodyBones[] LeftFingers =
            { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal };

        /// <summary>True while the prop is in the hand.</summary>
        public bool Shown => _prop != null && _prop.gameObject.activeSelf;

        /// <summary>Puts the prop in the hand, or away.</summary>
        public void Show(bool show)
        {
            if (_prop == null) return;
            _prop.gameObject.SetActive(show);
            if (show) LateUpdate();
        }

        private void LateUpdate()
        {
            if (_prop == null || !_prop.gameObject.activeSelf || _body == null || !_body.isHuman) return;
            if (!Frame(out Vector3 wrist, out Vector3 along, out Vector3 palm, out Vector3 thumb)) return;
            // Khelda #15 follow-up: in B11c and A14 the takes press the hand flat on his chest, which hid the
            // phone in the palm. Held, the palm turns up toward his face and the fingers close round it.
            if (_palmUp > 0f && TurnPalmUp(palm)) Frame(out wrist, out along, out palm, out thumb);
            if (_grip != Vector3.zero)
            {
                foreach (HumanBodyBones finger in _rightHand ? RightFingers : LeftFingers) Grip(finger, along, palm);
            }
            _prop.position = wrist + along * _offset.x + palm * _offset.y + thumb * _offset.z;
            _prop.rotation = Quaternion.LookRotation(palm, along) * Quaternion.Euler(_turn);
        }

        /// <summary>
        /// Twists the forearm and the wrist (half each) about the forearm so the palm faces up and toward
        /// the head, by at most <see cref="_palmUp"/> degrees. The hand stays where the take put it.
        /// </summary>
        private bool TurnPalmUp(Vector3 palm)
        {
            Transform hand = _body.GetBoneTransform(_rightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform forearm = _body.GetBoneTransform(_rightHand ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform head = _body.GetBoneTransform(HumanBodyBones.Head);
            if (hand == null || forearm == null || head == null) return false;
            Vector3 axis = hand.position - forearm.position;
            if (axis.sqrMagnitude < 1e-8f) return false;
            axis.Normalize();
            Vector3 want = Vector3.up + (head.position - hand.position).normalized;
            Vector3 from = Vector3.ProjectOnPlane(palm, axis);
            Vector3 to = Vector3.ProjectOnPlane(want, axis);
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return false;
            float angle = Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -_palmUp, _palmUp);
            Quaternion half = Quaternion.AngleAxis(angle * 0.5f, axis);
            forearm.rotation = half * forearm.rotation;
            hand.rotation = half * hand.rotation;
            return true;
        }

        /// <summary>
        /// Sets one finger's three segments to the grip: each bent toward the palm by <see cref="_grip"/>
        /// from the segment before it (the knuckle from the hand's own length), with no sideways spread.
        /// </summary>
        private void Grip(HumanBodyBones proximal, Vector3 along, Vector3 palm)
        {
            Transform joint = _body.GetBoneTransform(proximal);
            Vector3 before = along;
            for (int j = 0; j < 3 && joint != null && joint.childCount > 0; j++)
            {
                Transform next = joint.GetChild(0);
                Vector3 now = next.position - joint.position;
                Vector3 axis = Vector3.Cross(before, palm);
                if (now.sqrMagnitude < 1e-10f || axis.sqrMagnitude < 1e-10f) return;
                float angle = j == 0 ? _grip.x : j == 1 ? _grip.y : _grip.z;
                Vector3 want = Quaternion.AngleAxis(angle, axis.normalized) * before;
                joint.rotation = Quaternion.FromToRotation(now, want) * joint.rotation;
                before = want.normalized;
                joint = next;
            }
        }

        /// <summary>The hand's own frame, from its bones: along the fingers, out of the palm, toward the thumb.</summary>
        private bool Frame(out Vector3 wrist, out Vector3 along, out Vector3 palm, out Vector3 thumb)
        {
            wrist = along = palm = thumb = Vector3.zero;
            Transform hand = _body.GetBoneTransform(_rightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform middle = _body.GetBoneTransform(_rightHand ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            Transform index = _body.GetBoneTransform(_rightHand ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            Transform little = _body.GetBoneTransform(_rightHand ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
            if (hand == null || middle == null || index == null || little == null) return false;
            wrist = hand.position;
            along = (middle.position - hand.position).normalized;
            Vector3 across = index.position - little.position;
            thumb = Vector3.ProjectOnPlane(across, along).normalized;
            palm = Vector3.Cross(along, thumb).normalized;
            if (!_rightHand) palm = -palm;
            return along.sqrMagnitude > 0.5f && thumb.sqrMagnitude > 0.5f;
        }
    }
}
