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
    /// Mocap clips for the other characters (Claude, 26 Nov 2026): Pak Gerald, Kakak Mika, Hannah, the police
    /// officer and the parking attendant, recorded on Lia 25 Nov and retargeted in RGB MoCap to each
    /// character's own body (batch v2/v3, take-log "Ringkasan take Pak Gerald"). Same import rules as
    /// <see cref="BauicaMocapImport"/>: Humanoid, avatar from each file, root baked into the pose, original
    /// orientation and position kept, no loop except <see cref="Loops"/>. Each clip file is scaled so its leg
    /// bones match the body it plays on (Gerald 1.70 m; the Tripo bodies are already real size).
    /// Also sets up Pak Gerald's own model (Mixamo rig, kept in the git-ignored MixamoRaw folder).
    /// Source files: Mocap/3 Hasil FBX/&lt;stem&gt;_npcfix.fbx (shoulders, palms, fingers fixed), else the cut
    /// (_clean), the arm fix (_rk_armfix) or the plain retarget (_rk).
    /// </summary>
    public static class NpcMocapImport
    {
        const string MocapDir = "C:/Users/OksanaWindy/Documents/Double Y Interactive/Mocap/3 Hasil FBX";
        const string CharRoot = "Assets/Art/Characters";
        // v2 = the palm-fixed copy the clips were retargeted to (palmfix.py, 26 Nov 2026), real metres. The original
        // Mixamo file imports with a Humanoid scale of ~95 (centimetre skeleton) and blew the body up on these clips.
        const string GeraldModel = "Assets/MixamoRaw/Gerald/Char_Gerald_Body_LOD0_v2.fbx";

        /// <summary>Character, file stem, clip name, and the second the render check shows.</summary>
        public static readonly (string Who, string Stem, string Name, float Check)[] Clips =
        {
            ("Gerald", "B10_take1", "Gerald_B10_ArriveAskShutter", 27f),
            ("Gerald", "B11a_take1", "Gerald_B11a_LeaveCalm", 13f),
            ("Gerald", "B11b_take1", "Gerald_B11b_LeaveCold", 13f),
            ("Gerald", "B11c_take1", "Gerald_B11c_CatchBauica", 24f),
            ("Gerald", "A14_take1-lolos", "Gerald_A14_Lolos_CallKate", 8f),
            ("Gerald", "A14_take1-mengaku", "Gerald_A14_Mengaku_CallKateBook", 14f),
            ("Gerald", "A13_take2", "Gerald_A13_ThisIsHer", 12f),
            ("Gerald", "A15_take1", "Gerald_A15_PoliceAreHere", 11f),
            ("Gerald", "B02_take2", "Gerald_B02_UsuallyCan", 15f),
            ("Gerald", "B07_take2", "Gerald_B07_WhoWasThat", 19f),
            ("KakakMika", "B08_take2", "KakakMika_B08_ThisMedicine", 30f),
            ("KakakMika", "B09a_take1", "KakakMika_B09a_FindOutMyself", 18f),
            ("KakakMika", "B09b_take1", "KakakMika_B09b_Threat", 15f),
            ("Hannah", "B03a_take2", "Hannah_B03a_WaitLoop", 15f),
            ("Hannah", "B03b_take1", "Hannah_B03b_TakeParcel", 13f),
            ("Hannah", "B05_take1", "Hannah_B05_AskNightShift", 17f),
            ("Polisi", "A18_take1", "Polisi_A18_ReadHandover", 9f),
            ("Polisi", "A17_take1", "Polisi_A17_ComeWithUs", 8f),
            ("TukangParkir", "A08_take2", "TukangParkir_A08_StopStare", 13f),
            ("TukangParkir", "G08_take1", "TukangParkir_G08_SweepLoop", 4f),
            ("TukangParkir", "A09_take1", "TukangParkir_A09_Greet", 7f),
            ("TukangParkir", "A10_take1", "TukangParkir_A10_SayGoodbyeLeave", 14f),
        };

        /// <summary>
        /// Looping clips and their frames (30 fps, from the clip's first frame). G08: five seconds of the sweeps,
        /// feet still (A08 take 1 ±120–129 s); the whole take jumped 11 cm at the seam. On the npcfix file
        /// (shoulders, palms, fingers) frames 56–206 jump 4.5 cm and 61–211 jump 1.9 cm (loopsearch, 26 Nov).
        /// B03a: Hannah's loop points ±68 and ±95.5 s, clip from 61 s, seam 4.1 cm on npcfix. Both blend the
        /// last pose into the first (Loop Pose).
        /// </summary>
        public static readonly (string Stem, int First, int Last)[] Loops =
        {
            ("G08_take1", 61, 211),
            ("B03a_take2", 210, 1035),
        };

        /// <summary>
        /// Entry point for a headless run (Unity -batchmode -executeMethod ...BatchAll -quit): character import
        /// (texture caps), Gerald, every finished clip, then the render check. Writes the report next to the
        /// render, under the docs repo's QA evidence folder, and never overwrites an earlier render.
        /// </summary>
        public static void BatchAll()
        {
            const string evidence = "C:/Users/OksanaWindy/Documents/Double Y Interactive/Claude-Code-Game-Studios/production/qa/evidence/";
            var report = new StringBuilder();
            report.AppendLine(TripoCharacterImport.ImportAll());
            report.AppendLine(Run());
            string png = evidence + "2026-11-26-npc-mocap-check.png"; // the first run (03:43) showed Gerald too large
            for (int i = 2; File.Exists(png); i++) png = evidence + $"2026-11-26-npc-mocap-check-{i}.png";
            report.AppendLine(RenderCheck(png));
            report.AppendLine(RenderCloseUp(png.Replace("npc-mocap-check", "npc-mocap-closeup"), false));
            report.AppendLine(RenderCloseUp(png.Replace("npc-mocap-check", "npc-mocap-closeup-back"), true));
            foreach (var who in Clips.Select(c => c.Who).Distinct())
            {
                string body = who == "Gerald" ? GeraldModel : $"{CharRoot}/{who}/Char_{who}_Body_LOD0.fbx";
                report.AppendLine($"{who} body fingers={FingerBones(AssetDatabase.LoadAllAssetsAtPath(body).OfType<Avatar>().FirstOrDefault())}");
            }
            File.WriteAllText(Path.ChangeExtension(png, ".txt"), report.ToString());
            Debug.Log("[NpcMocapImport.BatchAll]\n" + report);
            try { Diag(); } catch (System.Exception e) { Debug.LogWarning("Diag skipped: " + e.Message); }
        }

        /// <summary>
        /// Diagnostic for a headless run: samples one clip per character on its prefab and writes, per body, the
        /// bounds, the hips position and every transform whose scale is not 1 after sampling, to scratch/diag.txt.
        /// </summary>
        public static void Diag()
        {
            var sb = new StringBuilder();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var (who, stem, name, check) in Clips.GroupBy(c => c.Who).Select(g => g.First()))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharRoot}/{who}/Char_{who}.prefab");
                    string path = $"{CharRoot}/{who}/Animations/Mocap/{stem}.fbx";
                    var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(x => x.name == name);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var anim = go.GetComponent<Animator>(); anim.Rebind();
                    Bounds Measure() { var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
                    var b0 = Measure();
                    clip.SampleAnimation(go, check);
                    var b1 = Measure();
                    sb.AppendLine($"{who} {stem}: before {b0.size} after {b1.size} hips {anim.GetBoneTransform(HumanBodyBones.Hips).position} humanScale {anim.humanScale:F3}");
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                        if ((t.lossyScale - Vector3.one).magnitude > 0.05f) sb.AppendLine($"   scaled {t.name} {t.lossyScale}");
                    var bindings = AnimationUtility.GetCurveBindings(clip).Where(x => !x.propertyName.StartsWith("Animator") && !x.propertyName.Contains("Muscle") && !x.propertyName.Contains(" Q") && !x.propertyName.Contains(" T"))
                        .Select(x => x.path + ":" + x.propertyName).Take(12);
                    sb.AppendLine("   generic curves: " + string.Join(", ", bindings));
                    var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().First();
                    sb.AppendLine($"   clip avatar humanScale? valid={av.isValid}");
                }
            }
            catch (System.Exception e) { sb.AppendLine("EXC " + e); }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            File.WriteAllText("C:/Users/OKSANA~1/AppData/Local/Temp/claude/36ebed5bacd11d6d/c7fde48e-5f78-4027-8a45-c616808b1fe5/scratchpad/diag.txt", sb.ToString());
        }

        /// <summary>Sets up Gerald's model, copies and imports every finished clip, and returns a report.</summary>
        [MenuItem("Tools/WYH/Import NPC Mocap Clips")]
        public static string Run()
        {
            var report = new StringBuilder();
            report.AppendLine(SetupGerald());
            foreach (var (who, stem, name, _) in Clips)
            {
                // Best version first: the NPC fix (shoulders lowered, palms turned to the thighs, relaxed wrists and
                // fingers; npcfix.py, 26 Nov, built on the cut and arm-fixed takes), then a cut take, then the arm fix
                // (hands kept out of the wider body, QA 26 Nov), then the plain retarget.
                string src = new[] { "_npcfix", "_clean", "_rk_armfix", "_rk" }.Select(s => $"{MocapDir}/{stem}{s}.fbx").FirstOrDefault(File.Exists);
                if (src == null) { report.AppendLine($"{stem}: no file yet"); continue; }
                string folder = EnsureFolder(CharRoot, who, "Animations", "Mocap");
                string path = $"{folder}/{stem}.fbx";
                // The project copy is derived: refresh it whenever the chosen source is newer or a different version.
                // (The stamp lives in Library/, outside Assets and git; if Library is wiped the copy is just refreshed.)
                Directory.CreateDirectory("Library/NpcMocapImport");
                string stamp = $"Library/NpcMocapImport/{stem}.txt";
                string want = $"{Path.GetFileName(src)} {File.GetLastWriteTimeUtc(src):o}";
                if (!File.Exists(path) || !File.Exists(stamp) || File.ReadAllText(stamp) != want)
                {
                    File.Copy(src, path, true);
                    File.WriteAllText(stamp, want);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }

                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                Common(imp);
                imp.importAnimation = true;
                imp.resampleCurves = true;
                imp.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
                imp.animationRotationError = imp.animationPositionError = imp.animationScaleError = 0.5f;
                imp.globalScale = 1f;
                Reimport(imp);
                // Leg length, not mesh height: a take can start seated or bent, the bones are the same length.
                string body = who == "Gerald" ? GeraldModel : $"{CharRoot}/{who}/Char_{who}_Body_LOD0.fbx";
                float k = LegLength(body) / Mathf.Max(1e-4f, LegLength(path));
                if (Mathf.Abs(k - 1f) > 0.01f) { imp.globalScale = k; Reimport(imp); }

                var clip = imp.defaultClipAnimations[0];
                clip.name = name;
                clip.loopTime = clip.loopPose = false;
                foreach (var (loopStem, first, last) in Loops)
                {
                    if (loopStem != stem) continue;
                    clip.loopTime = clip.loopPose = true; clip.firstFrame = first; clip.lastFrame = last;
                }
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                clip.heightFromFeet = false;
                imp.clipAnimations = new[] { clip };
                Reimport(imp);
                var c = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => x.name == name);
                var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                report.AppendLine($"{stem}: {(c ? $"{c.name} {c.length:F2}s human={c.humanMotion}" : "NO CLIP")} " +
                                  $"scale={imp.globalScale:F3} avatar={(av ? av.isValid && av.isHuman : false)} fingers={FingerBones(av)} from {Path.GetFileName(src)}");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[NpcMocapImport]\n" + report);
            return report.ToString();
        }

        /// <summary>
        /// Gerald's model: Humanoid, scaled to 1.70 m, embedded texture extracted to his folder and capped at
        /// 512² (art bible §8, tier 2), URP Lit material and a prefab like the other characters.
        /// </summary>
        public static string SetupGerald()
        {
            string dir = $"{CharRoot}/Gerald";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(CharRoot, "Gerald");
            var model = (ModelImporter)AssetImporter.GetAtPath(GeraldModel);
            Common(model);
            model.importAnimation = false;
            model.globalScale = 1f;
            Reimport(model);
            FitScale(model, GeraldModel, 1.70f);

            string texDir = $"{dir}/Textures";
            if (!AssetDatabase.IsValidFolder(texDir))
            {
                AssetDatabase.CreateFolder(dir, "Textures");
                model.ExtractTextures(texDir);
                AssetDatabase.Refresh();
            }
            var albedo = AssetDatabase.FindAssets("t:Texture2D", new[] { texDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderByDescending(p => new FileInfo(p).Length).FirstOrDefault();
            if (albedo != null)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(albedo);
                ti.sRGBTexture = true; ti.maxTextureSize = 512; ti.SaveAndReimport();
            }

            string matPath = $"{dir}/Char_Gerald_Body.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Char_Gerald_Body" };
                if (albedo != null) mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
                mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            string prefabPath = $"{dir}/Char_Gerald.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                var preview = EditorSceneManager.NewPreviewScene();
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GeraldModel), preview);
                inst.name = "Char_Gerald";
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            var av = AssetDatabase.LoadAllAssetsAtPath(GeraldModel).OfType<Avatar>().FirstOrDefault();
            return $"Gerald model: scale={model.globalScale:F3} avatar={(av ? av.isValid && av.isHuman : false)} albedo={albedo ?? "none"}";
        }

        /// <summary>
        /// Renders every imported clip on its character's prefab at the check second, in rows by character,
        /// from a preview scene (no open scene changes). Bodies are turned so the hips face the camera.
        /// </summary>
        public static string RenderCheck(string pngPath) => RenderCheck(pngPath, -0.1f, 2.0f, 2.1f, 300f / 2.1f, false);

        /// <summary>
        /// The same poses from hands to head (0.55–1.75 m above the floor, 400 px per metre), to judge the
        /// shoulders, palms and fingers that the full-body render shows only a few pixels wide; fromBehind turns
        /// the bodies round (the police forearm holes were on the back of the arm).
        /// </summary>
        public static string RenderCloseUp(string pngPath, bool fromBehind) => RenderCheck(pngPath, 0.55f, 1.75f, 0.9f, 400f, fromBehind);

        /// <summary>
        /// Renders each character row separately: the band lo–hi metres above that row's floor, colMetres of
        /// image width per clip, at pxPerMetre, stacked top to bottom in one PNG.
        /// </summary>
        static string RenderCheck(string pngPath, float lo, float hi, float colMetres, float pxPerMetre, bool fromBehind)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                string[] order = { "Gerald", "KakakMika", "Hannah", "Polisi", "TukangParkir" };
                int maxCol = 0;
                for (int row = 0; row < order.Length; row++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharRoot}/{order[row]}/Char_{order[row]}.prefab");
                    int col = 0;
                    foreach (var (who, stem, name, check) in Clips.Where(c => c.Who == order[row]))
                    {
                        var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharRoot}/{who}/Animations/Mocap/{stem}.fbx")
                            .OfType<AnimationClip>().FirstOrDefault(x => x.name == name);
                        if (clip == null || prefab == null) continue;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                        var anim = go.GetComponent<Animator>();
                        anim.Rebind();
                        clip.SampleAnimation(go, Mathf.Min(check, clip.length));
                        var l = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                        var r = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg).position;
                        var side = l - r; side.y = 0f;
                        var forward = Vector3.Cross(Vector3.up, side.normalized);
                        go.transform.rotation = Quaternion.FromToRotation(forward, fromBehind ? Vector3.forward : Vector3.back) * go.transform.rotation;
                        var hips = anim.GetBoneTransform(HumanBodyBones.Hips).position;
                        go.transform.position += new Vector3(col * 0.9f - hips.x, -row * 2.1f, -hips.z);
                        col++;
                    }
                    maxCol = Mathf.Max(maxCol, col);
                }
                var light = new GameObject("CheckLight", typeof(Light));
                SceneManager.MoveGameObjectToScene(light, scene);
                light.GetComponent<Light>().type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(30f, 20f, 0f);
                var camGo = new GameObject("CheckCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.GetComponent<Camera>();
                cam.scene = scene; cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.32f, 0.32f, 0.32f);
                float band = hi - lo;
                int w = Mathf.RoundToInt(pxPerMetre * colMetres * Mathf.Max(1, maxCol)), th = Mathf.RoundToInt(pxPerMetre * band);
                cam.aspect = (float)w / th; cam.orthographicSize = band * 0.5f;
                var rt = new RenderTexture(w, th, 24) { antiAliasing = 4 };
                cam.targetTexture = rt;
                var img = new Texture2D(w, th * order.Length, TextureFormat.RGB24, false);
                for (int row = 0; row < order.Length; row++)
                {
                    // Rows stand 2.1 m apart, so a band never shows the row above or below it.
                    cam.transform.position = new Vector3((maxCol - 1) * 0.45f, -row * 2.1f + (lo + hi) * 0.5f, -5f);
                    cam.Render();
                    RenderTexture.active = rt;
                    img.ReadPixels(new Rect(0, 0, w, th), 0, (order.Length - 1 - row) * th);
                }
                img.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null; rt.Release();
                File.WriteAllBytes(pngPath, img.EncodeToPNG());
                return "saved " + pngPath;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>Creates each missing folder under root through the AssetDatabase; returns the full path.</summary>
        static string EnsureFolder(string root, params string[] parts)
        {
            string path = root;
            foreach (var p in parts)
            {
                if (!AssetDatabase.IsValidFolder($"{path}/{p}")) AssetDatabase.CreateFolder(path, p);
                path = $"{path}/{p}";
            }
            return path;
        }

        /// <summary>
        /// How many finger bones an avatar maps (0–30). A Humanoid clip only moves the fingers when both the clip's
        /// avatar and the body's avatar map them; the npcfix clips carry a relaxed finger curl.
        /// </summary>
        static int FingerBones(Avatar av) =>
            av == null ? 0 : av.humanDescription.human.Count(b => b.humanName.EndsWith("Proximal") || b.humanName.EndsWith("Intermediate") || b.humanName.EndsWith("Distal"));

        static void Common(ModelImporter imp)
        {
            imp.useFileScale = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            ResetAvatar(imp);
            imp.optimizeGameObjects = false;
        }

        /// <summary>
        /// Empties the stored avatar description so the next import rebuilds the bone map and T-pose from the file.
        /// Kept between imports, the stored T-pose of Gerald's clips (0.01-scaled armature) grew 100x per import
        /// (hips at ~1e21 m after the 26 Nov runs, squared lengths overflow) and every Gerald pose broke in render
        /// check 6. Bone names are Mixamo-style, so auto mapping gives the same map every time.
        /// </summary>
        static void ResetAvatar(ModelImporter imp)
        {
            var hd = imp.humanDescription;
            hd.human = new HumanBone[0];
            hd.skeleton = new SkeletonBone[0];
            imp.humanDescription = hd;
            imp.autoGenerateAvatarMappingIfUnspecified = true;
        }

        /// <summary>Reimport with a fresh avatar description (see <see cref="ResetAvatar"/>).</summary>
        static void Reimport(ModelImporter imp)
        {
            ResetAvatar(imp);
            imp.SaveAndReimport();
        }

        /// <summary>Left thigh plus shin length (UpLeg → Leg → Foot bones) of a model file as imported, in metres.</summary>
        static float LegLength(string path)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), preview);
                var all = go.GetComponentsInChildren<Transform>(true);
                Transform Find(string end) => all.FirstOrDefault(t => t.name.EndsWith(end));
                Transform up = Find("LeftUpLeg"), knee = Find("LeftLeg"), foot = Find("LeftFoot");
                if (up == null || knee == null || foot == null) return 0f;
                return Vector3.Distance(up.position, knee.position) + Vector3.Distance(knee.position, foot.position);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        /// <summary>Measures the bind-pose mesh height at the current scale and rescales the file to the target.</summary>
        static void FitScale(ModelImporter imp, string path, float target)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), preview);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var m = new Mesh(); smr.BakeMesh(m, true);
                    var M = smr.transform.localToWorldMatrix;
                    foreach (var v in m.vertices) { float y = M.MultiplyPoint3x4(v).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    Object.DestroyImmediate(m);
                }
                if (hi <= lo) return;
                float k = target / (hi - lo);
                if (Mathf.Abs(k - 1f) < 0.01f) return;
                imp.globalScale *= k;
                Reimport(imp);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
