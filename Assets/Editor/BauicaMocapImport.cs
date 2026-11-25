using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Import setup for Bauica's model and mocap clips, mirroring Kate's (Claude, 25 Nov 2026).
    /// Model and clips: Humanoid, avatar created from each file, scale 1.67 (one file unit is
    /// Bauica's height, 167 cm; Kate uses 1.57). Clips: no loop (except those in <see cref="Loops"/>), root baked into the pose, original
    /// orientation and position kept (same as Kate's clips). Albedo capped at 1024² (art bible §8).
    /// Source of the clips: production/art/mocap/take-log.md, Bauica section.
    /// </summary>
    public static class BauicaMocapImport
    {
        private const string Model = "Assets/MixamoRaw/Bauica/Char_Bauica_Body_LOD0_v2.fbx";
        private const string Folder = "Assets/Art/Characters/Bauica";
        private const string ClipFolder = Folder + "/Animations/Mocap";
        private const string Albedo = Folder + "/Char_Bauica_Body_Albedo.png";
        private const string KateMaterial = "Assets/Art/Characters/Kate/Char_Kate_Body.mat";
        private const string Material = Folder + "/Char_Bauica_Body.mat";
        private const string Prefab = Folder + "/Char_Bauica.prefab";
        private const float Scale = 1.67f;

        /// <summary>Clip files, the clip names they import as, and the second the render check shows.</summary>
        public static readonly (string File, string Name, float CheckSeconds)[] Clips =
        {
            ("A07_take2_clean.fbx", "Bauica_A07_WatchAttendantLeave", 14f),
            ("A05_take1_clean.fbx", "Bauica_A05_LookKateBookStreet", 10f),
            ("A04-bauica_take2_clean.fbx", "Bauica_A04B_TakePenSign", 12.5f),
            ("A11_take2_clean.fbx", "Bauica_A11_HeadDownCounter", 16.6f),
            ("B01_take1_clean.fbx", "Bauica_B01_WashHands", 10f),
            ("A12_take1_clean.fbx", "Bauica_A12_LedAway", 7f),
            ("A02_take1_clean.fbx", "Bauica_A02_RideInStop", 20f),
            ("A01_take1_clean.fbx", "Bauica_A01_WatchVisorGo", 14f),
            ("A03_take1_clean.fbx", "Bauica_A03_HelmetOffYeah", 7f),
            ("G01_take1_clean.fbx", "Bauica_G01_RideLoop", 2f),
        };

        /// <summary>
        /// Clips that loop, with the frames (30 fps, from the take's first frame) the loop runs
        /// between; the rest of the file is cut off. G01: video 12.70–24.67 s, chosen 25 Nov 2026
        /// because start and end poses match to 0.7 cm (hips 0.5 cm) and the cycle holds the calm
        /// opening of the ride (take-log G01 row).
        /// </summary>
        public static readonly (string File, int FirstFrame, int LastFrame)[] Loops =
        {
            ("G01_take1_clean.fbx", 36, 395),
        };

        /// <summary>Applies the import settings, builds the material and prefab, and logs a report.</summary>
        [MenuItem("Tools/Wash Your Hands/Bauica/Setup Mocap Import")]
        public static string Run()
        {
            var report = new StringBuilder();

            var model = (ModelImporter)AssetImporter.GetAtPath(Model);
            SetCommon(model);
            model.importAnimation = false;
            model.SaveAndReimport();
            report.AppendLine("model " + AvatarState(Model));

            var tex = (TextureImporter)AssetImporter.GetAtPath(Albedo);
            tex.sRGBTexture = true;
            tex.maxTextureSize = 1024;
            tex.SaveAndReimport();

            if (!File.Exists(Material))
            {
                AssetDatabase.CopyAsset(KateMaterial, Material);
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Material);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Albedo);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            EditorUtility.SetDirty(mat);

            if (!File.Exists(Prefab))
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                PrefabUtility.SaveAsPrefabAsset(instance, Prefab);
                Object.DestroyImmediate(instance);
            }

            foreach (var (file, name, _) in Clips)
            {
                string path = ClipFolder + "/" + file;
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                SetCommon(imp);
                imp.importAnimation = true;
                imp.resampleCurves = true;
                imp.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
                imp.animationRotationError = imp.animationPositionError = imp.animationScaleError = 0.5f;
                var clip = imp.defaultClipAnimations[0];
                clip.name = name;
                clip.loopTime = false;
                foreach (var (loopFile, first, last) in Loops)
                {
                    if (loopFile != file) continue;
                    clip.loopTime = true;
                    clip.firstFrame = first;
                    clip.lastFrame = last;
                }
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                clip.heightFromFeet = false;
                imp.clipAnimations = new[] { clip };
                imp.SaveAndReimport();
                var c = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => x.name == name);
                report.AppendLine($"{file}: {(c ? $"{c.name} {c.length:F2}s human={c.humanMotion}" : "NO CLIP")} {AvatarState(path)}");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[BauicaMocapImport]\n" + report);
            return report.ToString();
        }

        /// <summary>
        /// Renders every clip on the Bauica prefab at its check time, side by side, to a PNG.
        /// Poses are sampled from the clips in a preview scene that is closed afterwards, so no
        /// open scene changes.
        /// </summary>
        public static string RenderCheck(string pngPath)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            try
            {
                for (int i = 0; i < Clips.Length; i++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var clip = AssetDatabase.LoadAllAssetsAtPath(ClipFolder + "/" + Clips[i].File)
                        .OfType<AnimationClip>().First(x => x.name == Clips[i].Name);
                    var anim = go.GetComponent<Animator>();
                    // A PlayableGraph does not evaluate in a preview scene; sampling the clip does.
                    anim.Rebind();
                    clip.SampleAnimation(go, Mathf.Min(Clips[i].CheckSeconds, clip.length));
                    // Each take keeps Lia's angle to the phone: turn the body so its hips face the camera.
                    var l = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                    var r = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg).position;
                    var side = l - r; side.y = 0f;
                    var forward = Vector3.Cross(Vector3.up, side.normalized);
                    go.transform.rotation = Quaternion.FromToRotation(forward, Vector3.back) * go.transform.rotation;
                    var hips = anim.GetBoneTransform(HumanBodyBones.Hips).position;
                    go.transform.position += new Vector3(i * 0.9f - hips.x, 0f, -hips.z);
                }
                var light = new GameObject("CheckLight", typeof(Light));
                SceneManager.MoveGameObjectToScene(light, scene);
                light.GetComponent<Light>().type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(30f, 20f, 0f);
                var camGo = new GameObject("CheckCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 1.0f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.32f, 0.32f, 0.32f);
                cam.transform.position = new Vector3((Clips.Length - 1) * 0.45f, 0.9f, -5f);
                cam.scene = scene;
                // 0.9 m per body and an orthographic height of 2 m: 320 px per body keeps them all in frame.
                var rt = new RenderTexture(320 * Clips.Length, 700, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                img.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(pngPath, img.EncodeToPNG());
                return "saved " + pngPath;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void SetCommon(ModelImporter imp)
        {
            imp.globalScale = Scale;
            imp.useFileScale = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.optimizeGameObjects = false;
        }

        private static string AvatarState(string path)
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            return avatar == null ? "avatar=none" : $"avatar valid={avatar.isValid} human={avatar.isHuman}";
        }
    }
}
