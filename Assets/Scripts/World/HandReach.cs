using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Puts a cutscene body's hands where the scene needs them after its take has posed it. Mocap
    /// was recorded on stand-in furniture of other sizes (Lia's table is lower than the counter, the
    /// stand-in handlebar narrower and higher than the scooter's), so the take's hands float off the
    /// grips or sink into the glass (Khelda's playtest, 26 Nov 2026). Each hand eases onto a
    /// <see cref="HandGoal"/>: the arm reaches it with the elbow keeping the take's bend, the palm
    /// turns to the goal and the fingers bend to its curl. A hand the take moves far from its goal
    /// (she lifts it to read the watch) is the take's own again. Runs after the directors'
    /// LateUpdate has placed the body for the frame.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class HandReach : MonoBehaviour
    {
        [SerializeField, Tooltip("The body's Humanoid Animator.")]
        private Animator _animator;

        [SerializeField, Min(0.01f), Tooltip("Seconds a hand takes to settle on a goal or let it go.")]
        private float _easeSeconds = 0.3f;

        [SerializeField, Tooltip("Degrees each finger joint bends at Curl 1: knuckle (x), middle (y), tip (z).")]
        private Vector3 _fullCurl = new Vector3(55f, 80f, 45f);

        [Header("Rest hands (takes without hand capture)")]
        [SerializeField, Range(0f, 1f), Tooltip("Curl the four fingers keep while no goal holds the hand; 0 leaves the take's own " +
                                                "fingers. Takes recorded without hand capture hold the fingers bent backwards " +
                                                "(Gerald's hands, Khelda 27 Nov, #4).")]
        private float _restCurl;

        [SerializeField, Tooltip("Puts both thumbs in the rig's rest pose every frame; those same takes twist them into the palm.")]
        private bool _restThumbs;

        private Hand _left;
        private Hand _right;
        private bool _snap;
        private Transform[] _thumbBones;
        private Quaternion[] _thumbRest;

        /// <summary>The goal the left hand holds now (null: the take's own hand).</summary>
        public HandGoal LeftGoal => _left != null ? _left.Goal : null;

        /// <summary>The goal the right hand holds now (null: the take's own hand).</summary>
        public HandGoal RightGoal => _right != null ? _right.Goal : null;

        /// <summary>Debug and tuning: how far the take's left / right wrist was from its goal last frame (m).</summary>
        public Vector2 TakeDistance => _left != null ? new Vector2(_left.Distance, _right.Distance) : Vector2.zero;

        /// <summary>Debug and tuning: how far each hand has settled on its goal (0 = the take's hand, 1 = on the goal).</summary>
        public Vector2 Settled => _left != null ? new Vector2(_left.Weight, _right.Weight) : Vector2.zero;

        /// <summary>Sets both hands' goals (null lets that hand go).</summary>
        public void Hold(HandGoal left, HandGoal right)
        {
            SetGoal(true, left);
            SetGoal(false, right);
        }

        /// <summary>Sets one hand's goal (null lets it go, easing back to the take).</summary>
        public void SetGoal(bool left, HandGoal goal)
        {
            if (!Ready()) return;
            (left ? _left : _right).Goal = goal;
        }

        /// <summary>
        /// The next frame jumps straight to the goals instead of easing (a cut: the new shot should
        /// not show the hands travelling).
        /// </summary>
        public void Snap() => _snap = true;

        /// <summary>
        /// Where one hand is now, as a goal would describe it: the middle of the palm, the way the
        /// fingers point, the back of the hand. Called before this component's LateUpdate it reads
        /// the take's own hand (a director placing a goal where the take grabs something).
        /// </summary>
        public bool Pose(bool left, out Vector3 palm, out Vector3 fingers, out Vector3 back)
        {
            palm = fingers = back = Vector3.zero;
            if (!Ready()) return false;
            Hand hand = left ? _left : _right;
            fingers = hand.FingerDirection;
            back = hand.BackDirection;
            palm = hand.Wrist.position + fingers * (hand.PalmLength * 0.5f);
            return fingers.sqrMagnitude > 0.0001f && back.sqrMagnitude > 0.0001f;
        }

        private void OnDisable()
        {
            if (_left != null) _left.Clear();
            if (_right != null) _right.Clear();
        }

        private bool Ready()
        {
            if (_left != null) return true;
            if (_animator == null || !_animator.isHuman) return false;
            _left = Hand.Build(_animator, true);
            _right = Hand.Build(_animator, false);
            if (_left == null || _right == null)
            {
                _left = _right = null;
                return false;
            }

            return true;
        }

        private void LateUpdate()
        {
            if (!Ready()) return;
            bool snap = _snap;
            _snap = false;

            // The rest hand first; a goal then eases from it as it would from the take's hand.
            if (_restThumbs) RestThumbs();
            if (_restCurl > 0f)
            {
                Bend(_left, _restCurl, 1f);
                Bend(_right, _restCurl, 1f);
            }

            Step(_left, snap);
            Step(_right, snap);
        }

        /// <summary>Sets each thumb joint to its local rotation in the rig's own rest pose (the Avatar's skeleton).</summary>
        private void RestThumbs()
        {
            if (_thumbBones == null)
            {
                var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
                foreach (SkeletonBone bone in _animator.avatar.humanDescription.skeleton) rest[bone.name] = bone.rotation;
                HumanBodyBones[] ids =
                {
                    HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
                    HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
                };
                _thumbBones = new Transform[ids.Length];
                _thumbRest = new Quaternion[ids.Length];
                for (int i = 0; i < ids.Length; i++)
                {
                    Transform t = _animator.GetBoneTransform(ids[i]);
                    if (t != null && rest.TryGetValue(t.name, out Quaternion r)) { _thumbBones[i] = t; _thumbRest[i] = r; }
                }
            }

            for (int i = 0; i < _thumbBones.Length; i++)
            {
                if (_thumbBones[i] != null) _thumbBones[i].localRotation = _thumbRest[i];
            }
        }

        private void Step(Hand hand, bool snap)
        {
            HandGoal goal = hand.Goal != null && hand.Goal.isActiveAndEnabled ? hand.Goal : null;
            float want = 0f;
            if (goal != null)
            {
                hand.Last = goal;
                Frame(hand, goal, out Vector3 at, out Vector3 fingers, out Vector3 back);
                float d = Vector3.Distance(hand.Wrist.position, WristFor(hand, goal, at, fingers, back));
                hand.Distance = d;
                float far = Mathf.Max(goal.HoldWithin + 0.001f, goal.LetGoBeyond);
                want = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(goal.HoldWithin, far, d));
            }

            hand.Weight = snap ? want : Mathf.MoveTowards(hand.Weight, want, Time.deltaTime / _easeSeconds);
            HandGoal use = goal != null ? goal : hand.Last;
            if (hand.Weight <= 0.0001f || use == null) return;

            float w = Mathf.SmoothStep(0f, 1f, hand.Weight);
            Frame(hand, use, out Vector3 palmAt, out Vector3 dir, out Vector3 up);
            Reach(hand.Upper, hand.Lower, hand.Wrist, Vector3.Lerp(hand.Wrist.position, WristFor(hand, use, palmAt, dir, up), w));
            Turn(hand, dir, up, w);
            Bend(hand, use.Curl, w);
        }

        /// <summary>Where the palm goes, the way its fingers point and the back of the hand, for this goal now.</summary>
        private static void Frame(Hand hand, HandGoal goal, out Vector3 palm, out Vector3 fingers, out Vector3 back)
        {
            Transform g = goal.transform;
            if (goal.Shape == HandGoal.Kind.Point)
            {
                palm = g.position;
                fingers = g.forward;
                back = g.up;
                return;
            }

            // A surface: the palm lands where the take's palm is, straight down (or up) onto the plane.
            back = g.up;
            Vector3 along = Vector3.ProjectOnPlane(hand.FingerDirection, back);
            fingers = along.sqrMagnitude > 0.0001f ? along.normalized : g.forward;
            Vector3 now = hand.Wrist.position + hand.FingerDirection * (hand.PalmLength * 0.5f);
            Vector3 offset = now - g.position;
            float x = Mathf.Clamp(Vector3.Dot(offset, g.right), -goal.HalfSize.x, goal.HalfSize.x);
            float z = Mathf.Clamp(Vector3.Dot(offset, g.forward), -goal.HalfSize.y, goal.HalfSize.y);
            palm = g.position + g.right * x + g.forward * z;
        }

        private static Vector3 WristFor(Hand hand, HandGoal goal, Vector3 palm, Vector3 fingers, Vector3 back) =>
            palm - fingers * (hand.PalmLength * 0.5f) + back * goal.Lift;

        /// <summary>
        /// Two-bone reach: bends the elbow (in the plane the take already bends it) until shoulder to
        /// wrist is the right length, then swings the arm at the shoulder onto the target. Legs use it
        /// too (<see cref="FootPlant"/>: hip, knee, ankle).
        /// </summary>
        internal static void Reach(Transform upper, Transform lower, Transform wrist, Vector3 target)
        {
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = wrist.position;
            float ab = (b - a).magnitude;
            float bc = (c - b).magnitude;
            if (ab < 0.001f || bc < 0.001f) return;
            float at = Mathf.Clamp((target - a).magnitude, Mathf.Abs(ab - bc) + 0.001f, (ab + bc) * 0.999f);
            Vector3 axis = Vector3.Cross(a - b, c - b);
            if (axis.sqrMagnitude < 0.000001f) axis = Vector3.Cross(target - a, Vector3.down);
            if (axis.sqrMagnitude < 0.000001f) return;
            axis.Normalize();
            float now = Vector3.Angle(a - b, c - b);
            float need = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(need - now, axis) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(wrist.position - a, target - a) * upper.rotation;
        }

        /// <summary>Turns the hand so its fingers point along <paramref name="fingers"/> and its back faces <paramref name="back"/>.</summary>
        private static void Turn(Hand hand, Vector3 fingers, Vector3 back, float w)
        {
            Vector3 f = hand.FingerDirection;
            Vector3 b = hand.BackDirection;
            if (f.sqrMagnitude < 0.0001f || b.sqrMagnitude < 0.0001f || fingers.sqrMagnitude < 0.0001f) return;
            Quaternion now = Quaternion.LookRotation(f, b);
            Quaternion want = Quaternion.LookRotation(fingers, back);
            hand.Wrist.rotation = Quaternion.Slerp(Quaternion.identity, want * Quaternion.Inverse(now), w) * hand.Wrist.rotation;
        }

        /// <summary>Bends the four fingers (not the thumb) toward the palm, joint by joint, to the curl's angles.</summary>
        private void Bend(Hand hand, float curl, float w)
        {
            Vector3 palmSide = -hand.BackDirection;
            Vector3 angles = _fullCurl * Mathf.Clamp01(curl);
            foreach (Transform[] finger in hand.Fingers)
            {
                if (finger[0] == null) continue;
                Vector3 parent = finger[0].position - hand.Wrist.position;
                for (int j = 0; j < 3; j++)
                {
                    Transform joint = finger[j];
                    Transform next = j < 2 ? finger[j + 1] : finger[3];
                    if (joint == null || next == null || parent.sqrMagnitude < 0.000001f) break;
                    Vector3 now = next.position - joint.position;
                    Vector3 axis = Vector3.Cross(parent, palmSide);
                    if (axis.sqrMagnitude < 0.000001f || now.sqrMagnitude < 0.000001f) break;
                    float angle = j == 0 ? angles.x : j == 1 ? angles.y : angles.z;
                    Vector3 want = Quaternion.AngleAxis(angle, axis.normalized) * parent.normalized;
                    joint.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), w) * joint.rotation;
                    parent = next.position - joint.position;
                }
            }
        }

        /// <summary>One arm: its bones, the goal it holds and how far it has settled on it.</summary>
        private sealed class Hand
        {
            public bool IsLeft;
            public Transform Upper;
            public Transform Lower;
            public Transform Wrist;
            public Transform Index;
            public Transform Middle;
            public Transform Little;
            public Transform[][] Fingers;
            public HandGoal Goal;
            public HandGoal Last;
            public float Weight;
            public float Distance;
            public float PalmLength;

            /// <summary>From the wrist to the middle finger's knuckle, now.</summary>
            public Vector3 FingerDirection => (Middle.position - Wrist.position).normalized;

            /// <summary>The back of the hand, now (square to the fingers and to the knuckle line).</summary>
            public Vector3 BackDirection
            {
                get
                {
                    Vector3 across = Index.position - Little.position;
                    Vector3 c = Vector3.Cross(FingerDirection, across).normalized;
                    return IsLeft ? c : -c;
                }
            }

            public void Clear()
            {
                Goal = null;
                Last = null;
                Weight = 0f;
            }

            public static Hand Build(Animator animator, bool left)
            {
                HumanBodyBones B(HumanBodyBones l, HumanBodyBones r) => left ? l : r;
                Transform T(HumanBodyBones l, HumanBodyBones r) => animator.GetBoneTransform(B(l, r));
                var hand = new Hand
                {
                    IsLeft = left,
                    Upper = T(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
                    Lower = T(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm),
                    Wrist = T(HumanBodyBones.LeftHand, HumanBodyBones.RightHand),
                    Index = T(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal),
                    Middle = T(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal),
                    Little = T(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal),
                };
                if (hand.Upper == null || hand.Lower == null || hand.Wrist == null ||
                    hand.Index == null || hand.Middle == null || hand.Little == null) return null;

                hand.PalmLength = Vector3.Distance(hand.Wrist.position, hand.Middle.position);
                hand.Fingers = new[]
                {
                    Chain(T(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal),
                          T(HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.RightIndexIntermediate),
                          T(HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal)),
                    Chain(T(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal),
                          T(HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate),
                          T(HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal)),
                    Chain(T(HumanBodyBones.LeftRingProximal, HumanBodyBones.RightRingProximal),
                          T(HumanBodyBones.LeftRingIntermediate, HumanBodyBones.RightRingIntermediate),
                          T(HumanBodyBones.LeftRingDistal, HumanBodyBones.RightRingDistal)),
                    Chain(T(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal),
                          T(HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.RightLittleIntermediate),
                          T(HumanBodyBones.LeftLittleDistal, HumanBodyBones.RightLittleDistal)),
                };
                return hand;
            }

            /// <summary>Knuckle, middle, tip joint, and the tip's end (the distal bone's child, when the rig has one).</summary>
            private static Transform[] Chain(Transform proximal, Transform intermediate, Transform distal) =>
                new[] { proximal, intermediate, distal, distal != null && distal.childCount > 0 ? distal.GetChild(0) : null };
        }
    }
}
