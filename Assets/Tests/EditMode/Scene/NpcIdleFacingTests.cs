using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WashYourHands.Scene.Tests
{
    /// <summary>
    /// The NPC bodies placed in Greybox_Apotek (Khelda's playtest no. 19, 29 Nov 2026): each body's idle
    /// loop, played on its model as placed, faces the forward of the stand-in its director moves. The two
    /// police officers kept the turn made for Hannah's wait loop after their idle became a Mixamo breathing
    /// idle, and stood facing the wall instead of Bauica.
    /// </summary>
    public class NpcIdleFacingTests
    {
        private const string ScenePath = "Assets/Scenes/Greybox_Apotek.unity";
        private const string ModelPrefix = "Model_";
        private const float MaxDegrees = 20f;
        private const int Samples = 12;

        [Test, Category("Scene")]
        public void EveryIdleBody_FacesItsStandInsForward()
        {
            UnityEngine.SceneManagement.Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                var wrong = new List<string>();
                int bodies = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour idle in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (idle == null || idle.GetType().Name != "NpcIdle") continue;
                    var so = new SerializedObject(idle);
                    var clip = so.FindProperty("_clip").objectReferenceValue as AnimationClip;
                    var animator = so.FindProperty("_animator").objectReferenceValue as Animator;
                    Transform model = idle.transform;
                    Transform holder = model.parent;
                    if (clip == null || animator == null || !animator.isHuman || holder == null || !holder.name.StartsWith(ModelPrefix)) continue;
                    Transform standIn = holder.parent;
                    // A loop whose root turn follows the body's orientation (Gerald's B11b) is sampled here
                    // 25 deg away from what the game plays: those are checked in Play, not here.
                    if (!AnimationUtility.GetAnimationClipSettings(clip).keepOriginalOrientation) continue;

                    float off = Mathf.DeltaAngle(standIn.eulerAngles.y, IdleYaw(model.gameObject, clip));
                    bodies++;
                    if (Mathf.Abs(off) > MaxDegrees) wrong.Add($"{standIn.name}/{holder.name} on {clip.name}: {off:F0} deg");
                }

                Assert.That(bodies, Is.GreaterThan(0), "no placed NPC bodies with an idle loop");
                Assert.That(wrong, Is.Empty, "bodies whose idle does not face their stand-in's forward");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// The world yaw the body faces over its loop, square to the line between its hips (the measure
        /// NpcScenePlacement uses), sampled on a hidden copy of the placed model so the scene is untouched.
        /// </summary>
        private static float IdleYaw(GameObject model, AnimationClip clip)
        {
            GameObject probe = Object.Instantiate(model, model.transform.position, model.transform.rotation);
            probe.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Animator animator = probe.GetComponentInChildren<Animator>(true);
                Transform legL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform legR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                Vector3 sum = Vector3.zero;
                AnimationMode.StartAnimationMode();
                try
                {
                    for (int i = 0; i < Samples; i++)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * i / Samples);
                        AnimationMode.EndSampling();
                        Vector3 across = legR.position - legL.position;
                        across.y = 0f;
                        sum += Vector3.Cross(across.normalized, Vector3.up);
                    }
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                }

                return Vector3.SignedAngle(Vector3.forward, sum.normalized, Vector3.up);
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }
    }
}
