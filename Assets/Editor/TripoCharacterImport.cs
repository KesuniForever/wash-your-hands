using System.IO;
using UnityEditor;
using UnityEngine;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Brings the Tripo-made, auto-rigged characters (26 Nov 2026) into Assets/Art/Characters/&lt;Name&gt;/
    /// the same way Kate and Bauica are set up: the FBX, an albedo texture, a URP Lit body material and a
    /// prefab variant that puts that material on the body. Rigged characters import as Humanoid with an avatar
    /// created from the model (Mixamo-style bone names, T-pose bind), so the RGB MoCap clips retargeted later
    /// play on them through MocapActor. Sosok has no rig and imports as a static mesh.
    /// Source files: the docs repo, production/art/tripo-kit/&lt;kit&gt;/clean/ (real height in metres,
    /// feet at 0, facing +Z in Unity). Existing files are never overwritten.
    /// </summary>
    public static class TripoCharacterImport
    {
        const string KitRoot = "C:/Users/OksanaWindy/Documents/Double Y Interactive/Claude-Code-Game-Studios/production/art/tripo-kit";
        const string CharRoot = "Assets/Art/Characters";
        const string UrpLit = "Universal Render Pipeline/Lit";

        /// <summary>
        /// Kit folder, character name, whether the model has a rig, and the albedo cap from art bible §8:
        /// tier 2 (NPCs with lines) 512², tier 3 (background and CCTV NPCs) 256². The kit textures are
        /// 2048–4096; the importer only caps what ships, the source stays full size.
        /// </summary>
        static readonly (string kit, string name, bool rigged, int maxTexture)[] Characters =
        {
            ("01_TukangParkir", "TukangParkir", true, 512),
            ("02_Hannah", "Hannah", true, 512),
            ("05_Ibu", "Ibu", true, 512),
            ("06_Ojol", "Ojol", true, 256),
            ("07_ReguleA", "ReguleA", true, 256),
            ("08_ReguleB", "ReguleB", true, 256),
            ("10_KakakMika", "KakakMika", true, 512),
            ("15_Keluarga", "Keluarga", true, 256),
            ("16_Polisi", "Polisi", true, 512),
            ("11_Sosok", "Sosok", false, 256),
        };

        /// <summary>Copies, imports and sets up every character in the list; returns one report line each.</summary>
        [MenuItem("Tools/WYH/Import Tripo Characters")]
        public static string ImportAll()
        {
            var report = new System.Text.StringBuilder();
            foreach (var c in Characters)
                report.AppendLine(Import(c.kit, c.name, c.rigged, c.maxTexture));
            AssetDatabase.SaveAssets();
            Debug.Log("[TripoCharacterImport]\n" + report);
            return report.ToString();
        }

        /// <summary>Sets up one character; safe to run again (it skips what already exists).</summary>
        public static string Import(string kit, string name, bool rigged, int maxTexture)
        {
            string dir = $"{CharRoot}/{name}";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(CharRoot, name);

            string fbx = $"{dir}/Char_{name}_Body_LOD0.fbx";
            string albedo = $"{dir}/Char_{name}_Body_Albedo.jpg";
            // The newest fixed body (_vN, highest N) wins over the first clean export: the police forearm holes
            // closed by holefix.py, 26 Nov (v2 was written in centimetres and came in 100x too big; v3 keeps metres).
            // The project copy is refreshed when the chosen source changes (stamp in Library/).
            string body = $"{KitRoot}/{kit}/clean/Char_{name}_Body_LOD0.fbx";
            for (int v = 9; v >= 2; v--)
            {
                string candidate = $"{KitRoot}/{kit}/clean/Char_{name}_Body_LOD0_v{v}.fbx";
                if (File.Exists(candidate)) { body = candidate; break; }
            }
            CopyWhenChanged(body, fbx, name);
            CopyIfMissing($"{KitRoot}/{kit}/clean/Char_{name}_BaseColor.jpg", albedo);

            var model = (ModelImporter)AssetImporter.GetAtPath(fbx);
            model.globalScale = 1f;
            model.useFileScale = true;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importAnimation = false;
            model.animationType = rigged ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            if (rigged)
            {
                model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                // Rebuild the bone map and T-pose from the file on every run, so a replaced body (police v3) never
                // keeps the T-pose stored from an earlier file (see NpcMocapImport: a kept T-pose grew 100x per import).
                var hd = model.humanDescription;
                hd.human = new HumanBone[0];
                hd.skeleton = new SkeletonBone[0];
                model.humanDescription = hd;
                model.autoGenerateAvatarMappingIfUnspecified = true;
            }
            model.SaveAndReimport();

            var tex = (TextureImporter)AssetImporter.GetAtPath(albedo);
            tex.sRGBTexture = true;
            tex.maxTextureSize = maxTexture;
            tex.SaveAndReimport();

            string matPath = $"{dir}/Char_{name}_Body.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find(UrpLit)) { name = $"Char_{name}_Body" };
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", 0.15f); // roughness ~0.85, as Kate and Bauica
                AssetDatabase.CreateAsset(mat, matPath);
            }

            string prefabPath = $"{dir}/Char_{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                // A preview scene, so the open scene (shared with the props work) never turns dirty.
                var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
                inst.name = $"Char_{name}";
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
                PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
            }

            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(fbx);
            string av = rigged
                ? (avatar == null ? "NO AVATAR" : $"avatar human={avatar.isHuman} valid={avatar.isValid}")
                : "static";
            return $"{name}: {av}";
        }

        /// <summary>
        /// Copies the source over the project copy when the source file or its date differs from the last copy
        /// (stamp in Library/TripoCharacterImport, outside Assets and git). The .meta stays, so references hold.
        /// A project copy made before the stamp existed counts as the first clean export.
        /// </summary>
        static void CopyWhenChanged(string from, string to, string name)
        {
            Directory.CreateDirectory("Library/TripoCharacterImport");
            string stamp = $"Library/TripoCharacterImport/{name}.txt";
            string want = $"{Path.GetFileName(from)} {File.GetLastWriteTimeUtc(from):o}";
            if (!File.Exists(stamp) && File.Exists(to) && !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(from), @"_v\d$"))
                File.WriteAllText(stamp, want);
            if (File.Exists(to) && File.Exists(stamp) && File.ReadAllText(stamp) == want) return;
            File.Copy(from, to, true);
            File.WriteAllText(stamp, want);
            AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceUpdate);
        }

        static void CopyIfMissing(string from, string to)
        {
            if (File.Exists(to)) return;
            File.Copy(from, to);
            AssetDatabase.ImportAsset(to);
        }
    }
}
