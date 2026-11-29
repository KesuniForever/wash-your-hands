using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WashYourHands.World;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Puts the Tripo NPC models into Greybox_Apotek (Claude, 26 Nov 2026; Khelda: "Ya, pasang").
    /// Each model becomes a child of the grey-box stand-in the directors already move, show and hide,
    /// so every scripted walk, turn and appearance keeps working; the stand-in's own mesh renderers are
    /// removed (its colliders and scripts stay). Every body loops a recorded clip through
    /// <see cref="NpcIdle"/>. The clips keep the position and facing the actor had in the recording room
    /// (<see cref="NpcMocapImport"/>), so the loop is sampled first and the model is turned and shifted
    /// until the body stands on the stand-in's spot, faces its forward and rests its feet on its floor.
    /// Run again at any time: it replaces the models it placed before.
    /// </summary>
    public static class NpcScenePlacement
    {
        private const string ScenePath = "Assets/Scenes/Greybox_Apotek.unity";
        private const string CharRoot = "Assets/Art/Characters";
        private const string ModelPrefix = "Model_";
        private const string WaitLoop = "Assets/Art/Characters/Hannah/Animations/Mocap/B03a_take2.fbx";
        private const string SweepLoop = "Assets/Art/Characters/TukangParkir/Animations/Mocap/G08_take1.fbx";
        /// <summary>The police's idle since Khelda's playtest #16/#17 (27 Nov 2026): upright, arms at the sides (Mixamo).</summary>
        private const string BreathingIdle = "Assets/MixamoRaw/Idles/Idle_BreathingStand.fbx";
        /// <summary>Gerald's own idle (a loop cut from his B11b take), which replaced Hannah's wait on him.</summary>
        private const string GeraldIdle = "Assets/Art/Characters/Gerald/Animations/Mocap/B11b_take1.fbx|Gerald_B11b_IdleLoop";
        private const int Samples = 24;

        /// <summary>One model on one stand-in.</summary>
        private readonly struct Slot
        {
            public readonly string StandIn;   // hierarchy path in the scene
            public readonly string Who;       // folder under Assets/Art/Characters
            public readonly string Loop;      // clip file (file|clip name when it holds several), or null for a body without a rig (Sosok)
            public readonly float Phase;      // where in the loop this body starts (0..1)
            public readonly Vector3 Offset;   // metres in the stand-in's frame (x right, z forward)
            public readonly float Yaw;        // extra turn in degrees
            public readonly string Suffix;    // tells two models on one stand-in apart

            public Slot(string standIn, string who, string loop, float phase,
                Vector3 offset = default, float yaw = 0f, string suffix = "")
            {
                StandIn = standIn; Who = who; Loop = loop; Phase = phase;
                Offset = offset; Yaw = yaw; Suffix = suffix;
            }

            public string ModelName => ModelPrefix + Who + Suffix;
        }

        /// <summary>
        /// Which model stands in for which stand-in. Customers wait at the counter, so they loop Hannah's
        /// wait (B03a); the attendant loops his sweep (G08); the police stand on a breathing idle (27 Nov);
        /// Gerald loops his own idle from B11b.
        /// Ibu, Hannah and the police each appear twice.
        /// The other family member (tier 3, never close to the camera) stands behind Kakak Mika.
        /// </summary>
        private static readonly Slot[] Slots =
        {
            // +25: this loop's root turn follows his body orientation (offset -90), and the editor's sample of
            // it faces 25 deg away from what the game plays (measured in Play, 29 Nov 2026).
            new Slot("Apotek/RuangBelakang/Owner_Malam1/Owner", "Gerald", GeraldIdle, 0.10f, default, 25f),
            new Slot("Pelanggan/Pelanggan1_Ibu_Racikan", "Ibu", WaitLoop, 0.30f),
            new Slot("Pelanggan/Siang2_Ibu_Komplain", "Ibu", WaitLoop, 0.55f),
            new Slot("Pelanggan/Pelanggan2b_PengemudiOjol_Resep", "Ojol", WaitLoop, 0.70f),
            new Slot("Pelanggan/Pelanggan2_Langganan1", "ReguleA", WaitLoop, 0.15f),
            new Slot("Pelanggan/Pelanggan3_Langganan2", "ReguleB", WaitLoop, 0.45f),
            new Slot("Pelanggan/Pelanggan4_PelangganPenggugur", "Hannah", WaitLoop, 0.00f),
            new Slot("Siang2_Prototype/Siang2_PelangganPenggugur", "Hannah", WaitLoop, 0.35f),
            new Slot("Pelanggan/MalamTerakhir_Keluarga", "KakakMika", WaitLoop, 0.60f),
            new Slot("Pelanggan/MalamTerakhir_Keluarga", "Keluarga", WaitLoop, 0.85f,
                new Vector3(0.55f, 0f, -1.0f)),
            new Slot("MalamTerakhir_Prototype/Pagi_Polisi", "Polisi", BreathingIdle, 0.25f),
            new Slot("MalamTerakhir_Prototype/Pagi_Polisi2", "Polisi", BreathingIdle, 0.75f),
            new Slot("Penanda/Penanda_Sosok_DepanRollingDoor", "Sosok", null, 0f),
            new Slot("Intro_Prototype/Cast/TukangParkir_Intro", "TukangParkir", SweepLoop, 0f),
        };

        /// <summary>Children whose renderers stay visible (the attendant's broom, moved by the intro).</summary>
        private static readonly string[] KeepVisible = { "Sapu_Pivot" };

        /// <summary>Places every model in <see cref="Slots"/> and reports what it did.</summary>
        [MenuItem("Tools/Wash Your Hands/Place NPC Models In Greybox")]
        public static void PlaceAll() => Debug.Log(Run());

        /// <summary>
        /// Does the work of <see cref="PlaceAll"/> on the open Greybox_Apotek scene and returns the
        /// report (one line per model: stand-in, measured turn and shift, floor height).
        /// </summary>
        public static string Run()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) return "Greybox_Apotek is not open.";
            var report = new StringBuilder();
            foreach (Slot slot in Slots) report.AppendLine(Place(scene, slot));
            EditorSceneManager.MarkSceneDirty(scene);
            return report.ToString();
        }

        private static string Place(Scene scene, Slot slot)
        {
            Transform standIn = Find(scene, slot.StandIn);
            if (standIn == null) return $"MISSING stand-in {slot.StandIn}";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharRoot}/{slot.Who}/Char_{slot.Who}.prefab");
            if (prefab == null) return $"MISSING prefab for {slot.Who}";
            AnimationClip clip = slot.Loop == null ? null : LoadClip(slot.Loop);
            if (slot.Loop != null && clip == null) return $"MISSING clip {slot.Loop}";

            // Reuse the holder: directors keep references to its MocapActor.
            Transform existing = standIn.Find(slot.ModelName);
            if (existing != null)
                for (int i = existing.childCount - 1; i >= 0; i--) Object.DestroyImmediate(existing.GetChild(i).gameObject);

            // Hide the stand-in's grey box: drop its renderers, keep colliders, scripts and transforms.
            foreach (MeshRenderer r in standIn.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (IsKept(r.transform, standIn)) continue;
                Object.DestroyImmediate(r);
            }

            // An unrotated holder cancels the stand-in's squashed scale (capsules are 0.5 x 0.85 x 0.5),
            // so the model under it can turn freely without being skewed.
            GameObject holder = existing != null ? existing.gameObject : new GameObject(slot.ModelName);
            holder.transform.SetParent(standIn, false);
            holder.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 s = standIn.lossyScale;
            holder.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            model.transform.SetParent(holder.transform, false);
            // Keep the prefab root's own turn (Sosok's mesh root is rotated by its FBX import).
            string pose = PoseOnStandIn(standIn, prefab, model.transform, clip, slot);

            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null && clip != null)
            {
                animator.applyRootMotion = false;
                var idle = model.AddComponent<NpcIdle>();
                var so = new SerializedObject(idle);
                so.FindProperty("_animator").objectReferenceValue = animator;
                so.FindProperty("_clip").objectReferenceValue = clip;
                so.FindProperty("_startFraction").floatValue = slot.Phase;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (animator != null)
            {
                // The holder plays the scene's recorded takes; directors point at this component.
                MocapActor actor = holder.GetComponent<MocapActor>();
                if (actor == null) actor = holder.AddComponent<MocapActor>();
                var so = new SerializedObject(actor);
                so.FindProperty("_animator").objectReferenceValue = animator;
                so.FindProperty("_returnHome").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return $"{slot.ModelName} -> {slot.StandIn} | clip {(clip != null ? clip.name : "none")} | {pose} | " +
                   $"stand-in scale {s.x:F2},{s.y:F2},{s.z:F2}";
        }

        /// <summary>
        /// Turns the models already placed on <paramref name="standInPaths"/> for the idle they loop now
        /// (their <see cref="NpcIdle"/> clip), without placing them again, so whatever was added to them
        /// since (a walk, a held prop) stays. Khelda's playtest no. 19 (29 Nov 2026): the police kept the
        /// turn made for Hannah's wait loop after their idle changed, and faced the wall.
        /// </summary>
        public static string Realign(params string[] standInPaths)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) return "Greybox_Apotek is not open.";
            var report = new StringBuilder();
            foreach (string path in standInPaths)
            {
                Slot slot = Slots.FirstOrDefault(s => s.StandIn == path);
                Transform standIn = slot.StandIn == null ? null : Find(scene, path);
                Transform holder = standIn != null ? standIn.Find(slot.ModelName) : null;
                if (holder == null || holder.childCount == 0) { report.AppendLine($"MISSING placed model on {path}"); continue; }
                Transform model = holder.GetChild(0);
                AnimationClip clip = model.TryGetComponent(out NpcIdle idle) ? idle.Clip : null;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharRoot}/{slot.Who}/Char_{slot.Who}.prefab");
                if (clip == null || prefab == null) { report.AppendLine($"MISSING idle or prefab on {path}"); continue; }
                Undo.RecordObject(model, "Realign NPC model");
                report.AppendLine($"{slot.ModelName} -> {path} | clip {clip.name} | {PoseOnStandIn(standIn, prefab, model, clip, slot)}");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return report.ToString();
        }

        /// <summary>
        /// Turns and shifts <paramref name="model"/> (an instance of <paramref name="prefab"/>) so its body,
        /// looping <paramref name="clip"/>, stands on the stand-in's spot, faces its forward and rests its
        /// feet on its floor. Returns the measured turn, shift and lift.
        /// </summary>
        private static string PoseOnStandIn(Transform standIn, GameObject prefab, Transform model, AnimationClip clip, Slot slot)
        {
            float floor = Floor(standIn);
            Measure(prefab, clip, out float bodyYaw, out Vector3 drift, out float lift);
            Quaternion face = Quaternion.Euler(0f, standIn.eulerAngles.y + slot.Yaw, 0f);
            Quaternion turn = face * Quaternion.Euler(0f, -bodyYaw, 0f);
            Vector3 spot = new Vector3(standIn.position.x, floor + lift, standIn.position.z) + face * slot.Offset;
            model.SetPositionAndRotation(spot - turn * drift, turn * prefab.transform.localRotation);
            return $"turn {-bodyYaw:F0} deg, shift {drift.x:F2},{drift.z:F2} m, lift {lift:F2} | floor {floor:F2}";
        }

        /// <summary>
        /// Samples the loop on a scratch copy of the model: the body's mean facing (degrees from the
        /// model's forward), the hips' mean horizontal offset, and how far the ankles sit below their
        /// rest height (so the feet are lifted back onto the floor).
        /// </summary>
        private static void Measure(GameObject prefab, AnimationClip clip, out float yaw, out Vector3 drift, out float lift)
        {
            yaw = 0f; drift = Vector3.zero; lift = 0f;
            if (clip == null) return;
            var probe = (GameObject)Object.Instantiate(prefab);
            probe.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                probe.transform.SetPositionAndRotation(Vector3.zero, prefab.transform.localRotation);
                var animator = probe.GetComponentInChildren<Animator>(true);
                if (animator == null || !animator.isHuman) return;
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Transform legL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform legR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                Transform footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                float restAnkle = Mathf.Min(footL.position.y, footR.position.y);

                Vector3 fwdSum = Vector3.zero, hipSum = Vector3.zero;
                float ankleSum = 0f;
                AnimationMode.StartAnimationMode();
                try
                {
                    for (int i = 0; i < Samples; i++)
                    {
                        float t = clip.length * i / Samples;
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(probe, clip, t);
                        AnimationMode.EndSampling();
                        Vector3 lr = legR.position - legL.position;
                        lr.y = 0f;
                        fwdSum += Vector3.Cross(lr.normalized, Vector3.up);
                        Vector3 h = hips.position;
                        hipSum += new Vector3(h.x, 0f, h.z);
                        ankleSum += Mathf.Min(footL.position.y, footR.position.y);
                    }
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                }
                yaw = Vector3.SignedAngle(Vector3.forward, fwdSum.normalized, Vector3.up);
                drift = hipSum / Samples;
                float d = restAnkle - ankleSum / Samples;
                lift = Mathf.Abs(d) > 0.01f ? d : 0f;
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        /// <summary>
        /// For wiring a recorded take into a director: samples <paramref name="clip"/> on
        /// <paramref name="who"/>'s model at <paramref name="seconds"/> and returns the
        /// <see cref="MocapTake.YawOffset"/> that turns the body to face the anchor's forward at that
        /// moment, plus where the hips are then (metres, in the anchor's frame after that turn, y = 0).
        /// Body position at that moment = anchor.position + anchor.rotation * hips.
        /// </summary>
        public static float TakeYaw(string who, AnimationClip clip, float seconds, out Vector3 hips)
        {
            hips = Vector3.zero;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharRoot}/{who}/Char_{who}.prefab");
            if (prefab == null || clip == null) return 0f;
            var probe = (GameObject)Object.Instantiate(prefab);
            probe.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                probe.transform.SetPositionAndRotation(Vector3.zero, prefab.transform.localRotation);
                var animator = probe.GetComponentInChildren<Animator>(true);
                if (animator == null || !animator.isHuman) return 0f;
                AnimationMode.StartAnimationMode();
                try
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(probe, clip, Mathf.Clamp(seconds, 0f, clip.length));
                    AnimationMode.EndSampling();
                    Vector3 lr = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg).position -
                                 animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                    lr.y = 0f;
                    float yaw = Vector3.SignedAngle(Vector3.forward, Vector3.Cross(lr.normalized, Vector3.up), Vector3.up);
                    Vector3 h = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                    hips = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(h.x, 0f, h.z);
                    return -yaw;
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                }
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        /// <summary>Lowest point of the stand-in's own meshes (its feet), from mesh bounds so it works while hidden.</summary>
        private static float Floor(Transform standIn)
        {
            float low = float.PositiveInfinity;
            foreach (MeshFilter f in standIn.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || IsKept(f.transform, standIn) || IsModel(f.transform, standIn)) continue;
                Bounds b = f.sharedMesh.bounds;
                Matrix4x4 m = f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    low = Mathf.Min(low, m.MultiplyPoint3x4(c).y);
                }
            }
            return float.IsPositiveInfinity(low) ? standIn.position.y : low;
        }

        private static bool IsKept(Transform t, Transform standIn)
        {
            for (Transform p = t; p != null && p != standIn.parent; p = p.parent)
                if (KeepVisible.Contains(p.name) || p.name.StartsWith(ModelPrefix)) return true;
            return false;
        }

        private static bool IsModel(Transform t, Transform standIn)
        {
            for (Transform p = t; p != null && p != standIn; p = p.parent)
                if (p.name.StartsWith(ModelPrefix)) return true;
            return false;
        }

        /// <summary>The clip in <paramref name="loop"/> ("file" or "file|clip name"); the file's first clip without a name.</summary>
        private static AnimationClip LoadClip(string loop)
        {
            int bar = loop.IndexOf('|');
            string path = bar < 0 ? loop : loop.Substring(0, bar);
            string name = bar < 0 ? null : loop.Substring(bar + 1);
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview") && (name == null || c.name == name));
        }

        private static Transform Find(Scene scene, string path)
        {
            int cut = path.IndexOf('/');
            string rootName = cut < 0 ? path : path.Substring(0, cut);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                Transform t = cut < 0 ? root.transform : root.transform.Find(path.Substring(cut + 1));
                if (t != null) return t;
            }
            return null;
        }
    }
}
