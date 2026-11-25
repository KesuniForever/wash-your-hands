using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Import setup for the scripted Blender props (Claude, 25 Nov 2026). Sources and scripts:
    /// Claude-Code-Game-Studios/production/art/props/ and production/art/tripo-queue.md.
    /// Models: no imported materials, axis conversion baked (front = -Z in Unity after conversion),
    /// normals from the file (flat). Albedo: sRGB, bilinear, mipmaps, capped at 1024 (art bible §8).
    /// Materials: URP Lit per model, base map = the set's atlas, no normal maps. Glass faces use the
    /// second slot "_Glass": transparent, alpha 0.25, smooth. One prefab per model in the set folder,
    /// plus "Full" prefabs that put each shelf/cabinet fill on its host at the shared pivot.
    /// </summary>
    public static class PropsImport
    {
        private const string Root = "Assets/Art/Props";

        /// <summary>Smoothness per model (1 - Blender roughness). Gloss only on glass, ceramic, metal.</summary>
        private static readonly Dictionary<string, float> Smooth = new Dictionary<string, float>
        {
            { "Prop_Phone_Bauica", 0.45f }, { "Prop_Phone_Gerald", 0.35f }, { "Prop_Handcuffs", 0.6f },
            { "Prop_ServiceBell", 0.7f }, { "Prop_ShelfAlu_90", 0.4f }, { "Prop_ShelfAlu_45", 0.4f },
            { "Prop_CabinetBackCounter", 0.4f }, { "Prop_RackSteel_90", 0.45f },
        };

        /// <summary>Host prefab + fill prefab = full prefab (same pivot, so the fill sits at zero).</summary>
        private static readonly (string Full, string Host, string Fill)[] Fulls =
        {
            ("Prop_ShelfFull_90_A", "ShelfCabinet/Prop_ShelfAlu_90", "ShelfFill/Prop_ShelfFill_90_A"),
            ("Prop_ShelfFull_90_B", "ShelfCabinet/Prop_ShelfAlu_90", "ShelfFill/Prop_ShelfFill_90_B"),
            ("Prop_ShelfFull_90_C", "ShelfCabinet/Prop_ShelfAlu_90", "ShelfFill/Prop_ShelfFill_90_C"),
            ("Prop_ShelfFull_45", "ShelfCabinet/Prop_ShelfAlu_45", "ShelfFill/Prop_ShelfFill_45"),
            ("Prop_CabinetFull", "ShelfCabinet/Prop_CabinetBackCounter", "ShelfFill/Prop_CabinetFill"),
            ("Prop_GudangFull_90_A", "RackSteel/Prop_RackSteel_90", "GudangFill/Prop_GudangFill_90_A"),
            ("Prop_GudangFull_90_OpenA", "RackSteel/Prop_RackSteel_90", "GudangFill/Prop_GudangFill_90_OpenA"),
            ("Prop_GudangFull_90_OpenB", "RackSteel/Prop_RackSteel_90", "GudangFill/Prop_GudangFill_90_OpenB"),
            ("Prop_GudangFull_90_OpenC", "RackSteel/Prop_RackSteel_90", "GudangFill/Prop_GudangFill_90_OpenC"),
            ("Prop_ArsipFull_90_A", "RackSteel/Prop_RackSteel_90", "GudangFill/Prop_ArsipFill_90_A"),
            ("Prop_ArsipFull_90_B", "RackSteel/Prop_RackSteel_90", "GudangFill/Prop_ArsipFill_90_B"),
        };

        /// <summary>Runs the whole setup; safe to run again (overwrites materials and prefabs it made).</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Setup Scripted Props")]
        public static void Run()
        {
            var report = new List<string>();
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var folder = dir.Replace('\\', '/');
                var albedoPath = Directory.GetFiles(folder, "*_Albedo.png").Select(p => p.Replace('\\', '/')).ToArray();
                foreach (var a in albedoPath) SetupTexture(a);
                foreach (var fbx in Directory.GetFiles(folder, "*_LOD0.fbx").Select(p => p.Replace('\\', '/')))
                {
                    SetupModel(fbx);
                    var name = Path.GetFileNameWithoutExtension(fbx).Replace("_LOD0", "");
                    // phones have one atlas each; other sets share one atlas per folder
                    var albedo = albedoPath.FirstOrDefault(p => Path.GetFileName(p).StartsWith(name + "_")) ?? albedoPath.First();
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    go.name = name;
                    var opaque = MakeMaterial($"{folder}/{name}.mat", tex, Smooth.TryGetValue(name, out var s) ? s : 0.2f, false);
                    Material glass = null;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        var n = r.GetComponent<MeshFilter>().sharedMesh.subMeshCount;
                        var mats = new Material[n];
                        for (int i = 0; i < n; i++)
                        {
                            // slot 1 = glass on the shelves/cabinet, the screen on the phones (opaque, glossy)
                            var isGlass = folder.EndsWith("ShelfCabinet");
                            if (i == 1) glass = glass ?? MakeMaterial($"{folder}/{name}{(isGlass ? "_Glass" : "_Screen")}.mat",
                                                                     tex, isGlass ? 0.9f : 0.8f, isGlass);
                            mats[i] = i == 1 ? glass : opaque;
                        }
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = ShadowCastingMode.On;
                    }
                    var b = Bounds(go);
                    report.Add($"{name}: size {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3} m, min {b.min.x:F3},{b.min.y:F3},{b.min.z:F3}, " +
                               $"submeshes {go.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.subMeshCount)}");
                    PrefabUtility.SaveAsPrefabAsset(go, $"{folder}/{name}.prefab");
                    Object.DestroyImmediate(go);
                }
            }
            foreach (var (full, host, fill) in Fulls)
            {
                var root = new GameObject(full);
                foreach (var part in new[] { host, fill })
                {
                    var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{part}.prefab");
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, root.transform);
                    inst.transform.localPosition = Vector3.zero;
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/ShelfFill/{full}.prefab");
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[PropsImport]\n" + string.Join("\n", report));
        }

        /// <summary>
        /// Render check: the full shelves in a row with the cabinet and counter props, seen from eye
        /// height on their front side (found from the shelf bounds: the pivot is at the back).
        /// Writes PNGs to the path in the WYH_EVIDENCE environment variable (folder).
        /// </summary>
        public static void RenderCheck()
        {
            var outDir = System.Environment.GetEnvironmentVariable("WYH_EVIDENCE") ?? "Temp";
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects);
            GameObject Place(string prefab, Vector3 pos)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{prefab}.prefab");
                var g = (GameObject)PrefabUtility.InstantiatePrefab(p);
                g.transform.position = pos;
                return g;
            }
            var first = Place("ShelfFill/Prop_ShelfFull_90_A", Vector3.zero);
            Place("ShelfFill/Prop_ShelfFull_90_B", new Vector3(0.9f, 0, 0));
            Place("ShelfFill/Prop_ShelfFull_90_C", new Vector3(1.8f, 0, 0));
            Place("ShelfFill/Prop_ShelfFull_45", new Vector3(2.7f, 0, 0));
            var fb = Bounds(first);
            var front = Mathf.Sign(fb.center.z); // pivot is at the back, so the bulk lies toward the front
            var xr = Mathf.Sign(fb.center.x);    // modules extend along +x or -x from the pivot
            Debug.Log($"[PropsImport] shelf bounds {fb.min} {fb.max}, front {front}, along x {xr}");
            Place("ShelfFill/Prop_CabinetFull", new Vector3(xr * 4.15f, 0, front * 0.195f)); // back on the wall
            var small = new[] { "Phone/Prop_Phone_Bauica", "Phone/Prop_Phone_Gerald", "Handcuffs/Prop_Handcuffs",
                "CounterBooks/Prop_HandoverBook", "CounterBooks/Prop_SalesBook", "CounterBooks/Prop_AttendanceBook",
                "CounterItems/Prop_ServiceBell", "CounterItems/Prop_Calculator", "CounterItems/Prop_PenCup",
                "CounterItems/Prop_CounterBasket" };
            var sx = 3.3f;
            foreach (var path in small)
            {
                var g = Place(path, Vector3.zero);
                if (path.Contains("Phone")) g.transform.rotation = Quaternion.Euler(90, 0, 0); // lay flat
                var w = Bounds(g).size.x;
                g.transform.position = new Vector3(xr * (sx + w / 2), 0.9f + (path.Contains("Phone") ? 0.01f : 0f), front * 0.2f);
                sx += w + 0.03f;
            }
            var camGo = new GameObject("CheckCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 2f * Mathf.Atan(12f / 35f) * Mathf.Rad2Deg; // 35 mm lens, 24 mm sensor height
            var light = Object.FindFirstObjectByType<Light>();
            light.transform.rotation = Quaternion.Euler(50, front > 0 ? 200 : 20, 0);
            RenderSettings.ambientIntensity = 1.0f;
            void Shot(string tag, Vector3 pos, Vector3 target)
            {
                camGo.transform.position = pos;
                camGo.transform.LookAt(target);
                var rt = new RenderTexture(1600, 1000, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(outDir);
                File.WriteAllBytes(Path.Combine(outDir, $"2026-11-25-props-unity-{tag}.png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                cam.targetTexture = null;
            }
            Shot("shelves", new Vector3(xr * 1.6f, 1.6f, front * 2.4f), new Vector3(xr * 1.6f, 1.0f, 0));
            Shot("counter", new Vector3(xr * 4.15f, 1.85f, front * 1.9f), new Vector3(xr * 4.15f, 0.85f, front * 0.2f));
        }

        /// <summary>
        /// Puts the real shelves and cabinet into Greybox_Apotek on top of their greybox boxes (Claude,
        /// 25 Nov 2026). The greybox objects stay (colliders, names) with their MeshRenderer turned off,
        /// so the swap is reversible by deleting "Art_Props" and re-enabling the renderers. Shelf
        /// modules: back on the wall, front toward the room centre (the counter's x), runs centred on
        /// the greybox length. Backup of the scene before this: ../WashYourHands_backups/.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Props In Greybox")]
        public static void PlaceInGreybox()
        {
            const string scenePath = "Assets/Scenes/Greybox_Apotek.unity";
            // never drop unsaved work in an open editor: asks to save first, cancel aborts
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath);
            var old = GameObject.Find("Art_Props");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Art_Props");
            var log = new List<string>();
            var counter = Find("KonterEtalase");
            var roomX = Bounds(counter).center.x;
            var kiri = Bounds(Find("RakResmi_Tercatat_Kiri"));   // before the renderers are hidden
            var kanan = Bounds(Find("RakResmi_Tercatat_Kanan"));

            void Run(string greybox, params string[] prefabs)
            {
                var g = Find(greybox);
                var b = Bounds(g);
                var widths = prefabs.Select(p => p.Contains("_45") ? 0.45f : 0.9f).ToArray();
                var total = widths.Sum();
                bool alongZ = b.size.z > b.size.x;
                float len = alongZ ? b.size.z : b.size.x, pad = Mathf.Max(0, (len - total) / 2);
                float s = 0;
                for (int i = 0; i < prefabs.Length; i++)
                {
                    Vector3 pos; float rotY;
                    if (alongZ && b.center.x < roomX) { rotY = -90; pos = new Vector3(b.min.x, b.min.y, b.min.z + pad + s); }
                    else if (alongZ) { rotY = 90; pos = new Vector3(b.max.x, b.min.y, b.max.z - pad - s); }
                    else if (b.center.z > Bounds(counter).center.z) { rotY = 0; pos = new Vector3(b.min.x + pad + s, b.min.y, b.max.z); }
                    else { rotY = 180; pos = new Vector3(b.max.x - pad - s, b.min.y, b.min.z); }
                    var inst = Spawn(prefabs[i], root, $"Art_{greybox}_{i}", pos, rotY);
                    log.Add($"{inst.name}: {prefabs[i]} at {pos} rotY {rotY} (greybox {b.min} {b.max})");
                    s += widths[i];
                }
                Hide(g);
            }

            Run("RakResmi_Tercatat_Kiri", "Prop_ShelfFull_90_A", "Prop_ShelfFull_90_B");
            Run("RakResmi_Tercatat_Kanan", "Prop_ShelfFull_90_C", "Prop_ShelfFull_45");
            var cab = Find("LemariBelakangKonter");
            var cb = Bounds(cab);
            var cabRot = Bounds(counter).center.z < cb.center.z ? 0f : 180f; // front faces the counter
            var c = Spawn("Prop_CabinetFull", root, "Art_LemariBelakangKonter", new Vector3(cb.center.x, cb.min.y, cb.center.z), cabRot);
            log.Add($"{c.name} at {c.transform.position} rotY {cabRot} (greybox {cb.min} {cb.max})");
            Hide(cab);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log("[PropsImport] placed\n" + string.Join("\n", log));

            // render check from standing height inside the room
            var outDir = System.Environment.GetEnvironmentVariable("WYH_EVIDENCE");
            if (string.IsNullOrEmpty(outDir)) outDir = "../Claude-Code-Game-Studios/production/qa/evidence"; // sibling repo
            if (!Directory.Exists(outDir)) return;
            var camGo = new GameObject("CheckCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 2f * Mathf.Atan(12f / 35f) * Mathf.Rad2Deg;
            void Shot(string tag, Vector3 pos, Vector3 target)
            {
                camGo.transform.position = pos;
                camGo.transform.LookAt(target);
                var rt = new RenderTexture(1600, 1000, 24);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"2026-11-25-props-greybox-{tag}.png"), tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
            }
            Shot("left", new Vector3(roomX, 1.6f, kiri.center.z), new Vector3(kiri.max.x, 1.0f, kiri.center.z));
            Shot("right", new Vector3(roomX, 1.6f, kanan.center.z), new Vector3(kanan.min.x, 1.0f, kanan.center.z));
            Shot("cabinet", new Vector3(cb.center.x, 1.6f, Bounds(counter).center.z + 0.5f), new Vector3(cb.center.x, 0.6f, cb.center.z));
            Object.DestroyImmediate(camGo);
        }

        /// <summary>
        /// Gudang obat keras: steel racks on RakObatKeras (left, faces +X) and RakArsipResep (right,
        /// faces -X), 4 x 90 cm each, centred on the 375 cm greybox. The counted stock group
        /// StokObatKeras is moved as a whole onto the rack's 116 cm shelf (its children and their
        /// order are untouched) and its greybox board PapanRak is hidden. Works on the scene that is
        /// already open (no reload, other sessions may have work in it); saves only if the scene had
        /// no unsaved changes before this ran. Undo: delete "Art_Props/Gudang", move StokObatKeras
        /// back by +0.41 m in x, re-enable the renderers.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Gudang Racks")]
        public static void PlaceGudang()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first: changes made in Play are lost"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var oldG = art.transform.Find("Gudang");
            if (oldG != null) Object.DestroyImmediate(oldG.gameObject);
            var root = new GameObject("Gudang");
            root.transform.SetParent(art.transform, false);
            var log = new List<string>();
            const float Mod = 0.9f;

            void Rack(string greybox, bool faceX, string[] prefabs)
            {
                var g = Find(greybox);
                var b = Bounds(g);
                var pad = (b.size.z - prefabs.Length * Mod) / 2;
                for (int i = 0; i < prefabs.Length; i++)
                {
                    var pos = faceX ? new Vector3(b.min.x, b.min.y, b.min.z + pad + i * Mod)
                                    : new Vector3(b.max.x, b.min.y, b.max.z - pad - i * Mod);
                    var inst = Spawn(prefabs[i], root, $"Art_{greybox}_{i}", pos, faceX ? -90f : 90f);
                    log.Add($"{inst.name}: {prefabs[i]} at {pos}");
                }
                Hide(g);
            }

            // modules along +z from z 3.175: the counted boxes (z 3.77-5.44) sit in modules 0-2
            Rack("RakObatKeras", true, new[] { "Prop_GudangFull_90_OpenA", "Prop_GudangFull_90_OpenB",
                                               "Prop_GudangFull_90_OpenC", "Prop_GudangFull_90_A" });
            Rack("RakArsipResep", false, new[] { "Prop_ArsipFull_90_A", "Prop_ArsipFull_90_B",
                                                 "Prop_ArsipFull_90_A", "Prop_ArsipFull_90_B" });
            var stok = Find("StokObatKeras");
            if (!log.Any(l => l.StartsWith("moved")) && stok.transform.position.x > -0.2f)
            {
                stok.transform.position += new Vector3(-0.41f, 0, 0);
                log.Add($"moved StokObatKeras to {stok.transform.position}");
            }
            var papan = stok.transform.Find("PapanRak");
            if (papan != null) Hide(papan.gameObject);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] gudang placed (saved: {!wasDirty})\n" + string.Join("\n", log));

            var outDir = "../Claude-Code-Game-Studios/production/qa/evidence";
            if (!Directory.Exists(outDir)) return;
            var camGo = new GameObject("CheckCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 2f * Mathf.Atan(12f / 35f) * Mathf.Rad2Deg;
            void Shot(string tag, Vector3 pos, Vector3 target)
            {
                camGo.transform.position = pos;
                camGo.transform.LookAt(target);
                var rt = new RenderTexture(1600, 1000, 24);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"2026-11-25-props-gudang-{tag}.png"), tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
            }
            Shot("obatkeras", new Vector3(1.6f, 1.6f, 4.6f), new Vector3(0.2f, 1.1f, 4.6f));
            Shot("counted", new Vector3(1.0f, 1.55f, 4.6f), new Vector3(0.2f, 1.16f, 4.6f));
            Shot("arsip", new Vector3(0.7f, 1.6f, 5.0f), new Vector3(2.4f, 1.1f, 5.0f));
            Object.DestroyImmediate(camGo);
        }

        private static GameObject Find(string name)
        {
            var g = Resources.FindObjectsOfTypeAll<GameObject>()
                .FirstOrDefault(o => o.name == name && o.scene.IsValid());
            if (g == null) throw new System.Exception($"[PropsImport] greybox object not found: {name}");
            return g;
        }

        private static GameObject Spawn(string prefab, GameObject parent, string name, Vector3 pos, float rotY)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/ShelfFill/{prefab}.prefab");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent.transform);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
            return inst;
        }

        private static void Hide(GameObject g)
        {
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
        }

        private static void SetupTexture(string path)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.mipmapEnabled = true;
            t.filterMode = FilterMode.Bilinear; // art bible: no point filter
            t.maxTextureSize = 1024;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SaveAndReimport();
        }

        private static void SetupModel(string path)
        {
            var m = (ModelImporter)AssetImporter.GetAtPath(path);
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.bakeAxisConversion = true;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None; // no normal maps
            m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importCameras = false;
            m.importLights = false;
            m.isReadable = false;
            m.SaveAndReimport();
        }

        private static Material MakeMaterial(string path, Texture2D albedo, float smoothness, bool glass)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", albedo);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            if (glass)
            {
                mat.SetFloat("_Surface", 1f); // transparent
                mat.SetFloat("_Blend", 0f);   // alpha
                mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.25f));
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
