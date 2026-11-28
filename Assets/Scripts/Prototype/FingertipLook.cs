using System.Collections;
using UnityEngine;
using WashYourHands.Player;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// The fingertip beat of the last night: while the narration says "Your fingertip is wet. There's a
    /// dark red stain on it.", Bauica lifts her right hand in front of her eyes and looks at it (Khelda's
    /// playtest #9, 27 Nov 2026: "harusnya ada animasi liatin fingertipnya ke kamera ... kyk pov kepala
    /// bauica liat ke tangannya"). Her mocap body stands where the player stands, its head hidden (the
    /// camera is her eyes); <see cref="HandReach"/> brings the right hand onto a goal below the camera,
    /// a wet dark-red drop sits on the pad of the index fingertip, and the view tilts down to it.
    /// <see cref="Lower"/> puts it all back. The body is shared with the caught and led-away takes,
    /// so everything this beat changes on it is undone before it ends.
    /// </summary>
    [DefaultExecutionOrder(110)]   // after HandReach (100) has put the hand on its goal
    public sealed class FingertipLook : MonoBehaviour
    {
        [SerializeField, Tooltip("Bauica's mocap body (MalamTerakhir_Prototype/Bauica_Badan_Mocap).")]
        private MocapActor _body;

        [SerializeField, Tooltip("HandReach on that body; only its right hand is used here.")]
        private HandReach _hands;

        [SerializeField, Tooltip("The goal the right hand rises onto; placed in front of the camera when the beat starts.")]
        private HandGoal _goal;

        [SerializeField, Tooltip("A standing take, held still, to pose the rest of the body (B01 at 2.2 s: upright, arms down).")]
        private MocapTake _standTake = new MocapTake();

        [SerializeField, Min(0f), Tooltip("Seconds into the standing take to hold.")]
        private float _standAt = 2.2f;

        [SerializeField, Tooltip("Fallback only (no wound mesh): the wet drop's material (dark red, glossy).")]
        private Material _stainMaterial;
        [SerializeField, Tooltip("Her body with the pad of the right index tip as its own patch (Char_Bauica_Body_Wound): the wound is painted on the skin (Khelda #11, 27 Nov 2026).")]
        private Mesh _woundMesh;
        [SerializeField, Tooltip("The patch's material: her skin with a small cut and dried blood (M_FingertipWound).")]
        private Material _woundMaterial;

        [SerializeField, Tooltip("Where the palm comes to rest from the eye: right (x), up (y), forward (z), in metres.")]
        private Vector3 _palmFromEye = new Vector3(0.01f, -0.27f, 0.27f);

        [SerializeField, Tooltip("Extra bend (degrees per joint: knuckle, middle, tip) on the middle, ring and little fingers, so the index stands alone.")]
        private Vector3 _foldOthers = new Vector3(60f, 85f, 50f);

        [SerializeField, Tooltip("Extra bend (degrees per joint) on the thumb, toward the palm.")]
        private Vector3 _foldThumb = new Vector3(15f, 25f, 20f);

        [SerializeField, Tooltip("How far behind the eye the body stands (m), so her chest stays out of the view.")]
        private float _bodyBack = 0.06f;

        [SerializeField, Tooltip("How far below the camera her head bone sits (m).")]
        private float _headBelowEye = 0.1f;

        [SerializeField, Min(0.1f), Tooltip("Seconds the view takes to tilt down to the hand (the hand rises with it).")]
        private float _lookDownSeconds = 1.1f;

        [SerializeField, Min(0.1f), Tooltip("Seconds the view takes to come back up (the hand lowers with it).")]
        private float _lookUpSeconds = 0.8f;

        [SerializeField, Min(0.001f), Tooltip("Diameter of the drop on the fingertip (m).")]
        private float _stainSize = 0.018f;

        private Transform _head;
        private Vector3 _headScale = Vector3.one;
        private Transform _stain;
        private SkinnedMeshRenderer _skin;
        private Mesh _plainMesh;
        private Material[] _plainMaterials;
        private Vector3 _lookBackAt;
        private bool _raised;

        /// <summary>True between <see cref="Raise"/> and the end of <see cref="Lower"/>.</summary>
        public bool Raised => _raised;

        /// <summary>
        /// Shows her body under the camera, raises the right hand with the stained fingertip in front of
        /// her eyes and tilts the view down to it. The caller holds the player still around the beat.
        /// </summary>
        public IEnumerator Raise(FirstPersonController player)
        {
            Camera eye = Camera.main;
            if (_body == null || _hands == null || _goal == null || !_standTake.IsSet || player == null || eye == null) yield break;

            Vector3 eyePos = eye.transform.position;
            Vector3 forward = eye.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : player.transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            _lookBackAt = eyePos + eye.transform.forward * 2f;

            // Pose the body, then (a frame later, once the take has posed it) square it under the eye.
            _body.Play(_standTake, null, _standAt);
            _body.FreezeAt(_standAt);
            _hands.SetGoal(false, null);
            yield return null;
            PlaceUnderEye(eyePos, forward);
            HideHead(true);
            AttachStain();

            // The hand rises onto the goal while the view tilts down to the fingertip. The fingers lean
            // away from her and the palm turns up to her eyes, so the pad of the index tip faces the view.
            Vector3 fingers = (forward * 0.5f + Vector3.up * 0.87f - right * 0.15f).normalized;
            Vector3 back = (forward * 0.87f - Vector3.up * 0.5f + right * 0.1f).normalized;
            Vector3 palm = eyePos + right * _palmFromEye.x + Vector3.up * _palmFromEye.y + forward * _palmFromEye.z;
            _goal.transform.SetPositionAndRotation(palm, Quaternion.LookRotation(fingers, back));
            _hands.SetGoal(false, _goal);
            _raised = true;
            // Aim the eyes at the index tip itself (about 11 cm from the middle of the palm along the fingers).
            yield return player.GlanceAt(palm + fingers * 0.11f, _lookDownSeconds, 0.15f);
        }

        /// <summary>Lowers the hand, brings the view back to where it was and hides the body again.</summary>
        public IEnumerator Lower(FirstPersonController player)
        {
            if (!_raised) yield break;
            if (_hands != null) _hands.SetGoal(false, null);
            if (player != null) yield return player.GlanceAt(_lookBackAt, _lookUpSeconds, 0f);
            Hide();
        }

        /// <summary>
        /// Puts the wound on her skin: her body mesh becomes the copy whose fingertip pad has its own
        /// texture. It stays for the rest of the night (the narration says the red stain does not fade),
        /// until <see cref="Heal"/>. False when the wound assets are not set.
        /// </summary>
        private bool ShowWound()
        {
            if (_woundMesh == null || _woundMaterial == null || _body == null) return false;
            if (_skin == null) _skin = _body.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (_skin == null) return false;
            if (_skin.sharedMesh == _woundMesh) return true;
            _plainMesh = _skin.sharedMesh;
            _plainMaterials = _skin.sharedMaterials;
            _skin.sharedMesh = _woundMesh;
            _skin.sharedMaterials = new[] { _plainMaterials[0], _woundMaterial };
            return true;
        }

        /// <summary>Takes the wound off again (a new night or a replay).</summary>
        public void Heal()
        {
            if (_skin == null || _plainMesh == null) return;
            _skin.sharedMesh = _plainMesh;
            _skin.sharedMaterials = _plainMaterials;
            _plainMesh = null;
        }

        /// <summary>Ends the beat at once (a part restarts or is skipped mid-beat).</summary>
        public void Hide()
        {
            if (_hands != null) _hands.SetGoal(false, null);
            if (_stain != null) _stain.gameObject.SetActive(false);
            HideHead(false);
            if (_raised && _body != null)
            {
                _body.Stop();
                _body.gameObject.SetActive(false);
            }
            _raised = false;
        }

        private void OnDisable() => Hide();

        /// <summary>
        /// HandReach bends all four fingers alike; here the middle, ring and little fingers fold into the
        /// palm and the thumb tucks in, as the hand eases onto the goal, so only the stained index points up.
        /// </summary>
        private void LateUpdate()
        {
            if (!_raised || _hands == null || _body == null) return;
            float w = Mathf.SmoothStep(0f, 1f, _hands.Settled.y);
            if (w <= 0.001f || !_hands.Pose(false, out _, out _, out Vector3 back)) return;
            Vector3 palmSide = -back;
            Fold(HumanBodyBones.RightMiddleProximal, _foldOthers * w, palmSide);
            Fold(HumanBodyBones.RightRingProximal, _foldOthers * w, palmSide);
            Fold(HumanBodyBones.RightLittleProximal, _foldOthers * w, palmSide);
            Fold(HumanBodyBones.RightThumbProximal, _foldThumb * w, palmSide);
        }

        /// <summary>Bends one finger's three joints toward <paramref name="palmSide"/> by <paramref name="degrees"/> each.</summary>
        private void Fold(HumanBodyBones proximal, Vector3 degrees, Vector3 palmSide)
        {
            Transform joint = _body.Bone(proximal);
            for (int j = 0; j < 3 && joint != null && joint.childCount > 0; j++)
            {
                Transform next = joint.GetChild(0);
                Vector3 along = next.position - joint.position;
                Vector3 axis = Vector3.Cross(along, palmSide);
                if (axis.sqrMagnitude < 1e-10f) break;
                float angle = j == 0 ? degrees.x : j == 1 ? degrees.y : degrees.z;
                joint.rotation = Quaternion.AngleAxis(angle, axis.normalized) * joint.rotation;
                joint = next;
            }
        }

        /// <summary>Turns and moves the body so it faces the view and its head sits just under and behind the eye.</summary>
        private void PlaceUnderEye(Vector3 eyePos, Vector3 forward)
        {
            Transform root = _body.transform;
            Vector3 facing = _body.BodyForward;
            if (facing.sqrMagnitude > 0.0001f)
            {
                float turn = Vector3.SignedAngle(facing, forward, Vector3.up);
                root.rotation = Quaternion.AngleAxis(turn, Vector3.up) * root.rotation;
            }

            Transform head = _body.Bone(HumanBodyBones.Head);
            if (head == null) return;
            Vector3 want = eyePos - forward * _bodyBack - Vector3.up * _headBelowEye;
            root.position += want - head.position;
        }

        /// <summary>The camera is her eyes: her head (and the hair on it) must not show in front of it.</summary>
        private void HideHead(bool hide)
        {
            if (_head == null)
            {
                _head = _body != null ? _body.Bone(HumanBodyBones.Head) : null;
                if (_head == null) return;
                _headScale = _head.localScale;
            }
            _head.localScale = hide ? _headScale * 0.0001f : _headScale;
        }

        /// <summary>A small wet drop on the pad of the right index fingertip (the side the palm faces).</summary>
        private void AttachStain()
        {
            if (ShowWound()) return;
            Transform distal = _body.Bone(HumanBodyBones.RightIndexDistal);
            if (distal == null || _stainMaterial == null) return;
            if (_stain == null)
            {
                GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                drop.name = "FingertipStain";
                Destroy(drop.GetComponent<Collider>());
                Renderer r = drop.GetComponent<Renderer>();
                r.sharedMaterial = _stainMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _stain = drop.transform;
            }

            // The tip runs from the distal joint to its end bone; the drop sits two thirds along, on the pad.
            Vector3 tipEnd = distal.childCount > 0
                ? distal.GetChild(0).position
                : distal.position + (distal.position - distal.parent.position) * 0.8f;
            Vector3 pad = _hands.Pose(false, out _, out _, out Vector3 back) ? -back : -distal.up;
            Vector3 at = Vector3.Lerp(distal.position, tipEnd, 0.6f) + pad * (_stainSize * 0.25f);

            _stain.SetParent(distal, false);
            _stain.position = at;
            _stain.rotation = Quaternion.LookRotation(pad, tipEnd - distal.position);
            Vector3 lossy = distal.lossyScale;
            float s = _stainSize / Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
            _stain.localScale = new Vector3(s, s * 1.4f, s * 0.35f);   // a smear along the pad, thin off it
            _stain.gameObject.SetActive(true);
        }
    }
}
