using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Bows a Humanoid body's head over whatever loop it plays (Khelda's playtest #20, 27 Nov 2026:
    /// in the Confessed morning Bauica sits in the back office, head down). After the Animator has
    /// posed the body, the chest, neck and head each tip forward a little about the body's own
    /// left-right axis, so the bow follows the loop's breathing.
    /// </summary>
    [DefaultExecutionOrder(130)]
    public sealed class HeadBow : MonoBehaviour
    {
        [SerializeField, Tooltip("The body's Humanoid Animator.")]
        private Animator _body;

        [SerializeField, Range(0f, 30f), Tooltip("Degrees the upper chest tips forward.")]
        private float _chest = 6f;

        [SerializeField, Range(0f, 45f), Tooltip("Degrees the neck tips forward.")]
        private float _neck = 20f;

        [SerializeField, Range(0f, 45f), Tooltip("Degrees the head tips forward.")]
        private float _head = 18f;

        private void LateUpdate()
        {
            if (_body == null || !_body.isHuman) return;
            Transform left = _body.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform right = _body.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (left == null || right == null) return;
            Vector3 axis = (right.position - left.position).normalized;
            Bend(_body.GetBoneTransform(HumanBodyBones.UpperChest) ?? _body.GetBoneTransform(HumanBodyBones.Chest), _chest, axis);
            Bend(_body.GetBoneTransform(HumanBodyBones.Neck), _neck, axis);
            Bend(_body.GetBoneTransform(HumanBodyBones.Head), _head, axis);
        }

        private static void Bend(Transform bone, float degrees, Vector3 axis)
        {
            if (bone != null && degrees > 0f) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
