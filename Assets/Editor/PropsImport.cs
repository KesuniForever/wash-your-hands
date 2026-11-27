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
            { "Prop_TerraceFloor", 0.8f }, { "Prop_TerraceRoof", 0.4f }, { "Prop_FacadeCladding", 0.35f }, { "Prop_NbTerrace", 0.75f }, { "Prop_NbRoof", 0.4f },
            { "Prop_RoadA", 0.72f }, { "Prop_RoadB", 0.72f }, { "Prop_Kerb", 0.25f }, { "Prop_Sidewalk", 0.45f },
        };

        /// <summary>Host prefab + fill prefab = full prefab (same pivot, so the fill sits at zero).</summary>
        private static readonly (string Full, string Host, string Fill)[] Fulls =
        {
            ("Prop_ShelfFull_90_A", "ShelfCabinet/Prop_ShelfAlu_90", "ShelfFill/Prop_ShelfFill_90_A"),
            ("Prop_ShelfFull_90_B", "ShelfCabinet/Prop_ShelfAlu_90", "ShelfFill/Prop_ShelfFill_90_B"),
            ("Prop_ShelfFull_90_C", "ShelfCabinet/Prop_ShelfAlu_90", "ShelfFill/Prop_ShelfFill_90_C"),
            ("Prop_ShelfFull_45", "ShelfCabinet/Prop_ShelfAlu_45", "ShelfFill/Prop_ShelfFill_45"),
            ("Prop_CabinetFull", "ShelfCabinet/Prop_CabinetBackCounter", "ShelfFill/Prop_CabinetFill"),
            ("Prop_CounterDisplayFull_A", "CounterDisplay/Prop_CounterDisplay_130", "CounterDisplayFill/Prop_CounterDisplayFill_A"),
            ("Prop_CounterDisplayFull_B", "CounterDisplay/Prop_CounterDisplay_130", "CounterDisplayFill/Prop_CounterDisplayFill_B"),
            ("Prop_CounterDisplayFull_C", "CounterDisplay/Prop_CounterDisplay_130", "CounterDisplayFill/Prop_CounterDisplayFill_C"),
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
                    // art bible §6/§4: the counter display contents under the hands are muted ~40 %
                    if (folder.EndsWith("CounterDisplayFill")) { opaque.SetColor("_BaseColor", new Color(0.6f, 0.6f, 0.6f, 1f)); EditorUtility.SetDirty(opaque); }
                    Material glass = null;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        var n = r.GetComponent<MeshFilter>().sharedMesh.subMeshCount;
                        var mats = new Material[n];
                        for (int i = 0; i < n; i++)
                        {
                            // slot 1 = glass on the shelves/cabinet, the screen on the phones (opaque, glossy)
                            var isGlass = folder.EndsWith("ShelfCabinet") || folder.EndsWith("CounterDisplay");
                            // fixtures: slot 1 = the lamp tube / bulb glass, emissive (lit by the albedo itself)
                            var isGlow = folder.EndsWith("Fixtures") || folder.EndsWith("Facade") || folder.EndsWith("Minimarket") || folder.EndsWith("Street");
                            // facade lightbox: the glow is its printed face (<name>_Print.png), lit by itself
                            var glowPrint = $"{folder}/{name}_Print.png";
                            if (i == 1 && isGlow && File.Exists(glowPrint))
                            {
                                SetupTexture(glowPrint);
                                glass = glass ?? MakeGlow($"{folder}/{name}_Glow.mat", AssetDatabase.LoadAssetAtPath<Texture2D>(glowPrint));
                            }
                            if (i == 1 && isGlow) glass = glass ?? MakeGlow($"{folder}/{name}_Glow.mat", tex);
                            // izin: slot 1 = the licence paper, its own 0-1 texture (Prop_Izin_Paper.png)
                            // wall prints (calendar, poster, sign): slot 1 = <name>_Print.png, same treatment
                            // A print with words has an English twin (<name>_Print_en.png): the material shows that
                            // one, since the game ships in English; LocalizedPrint swaps in the Indonesian one on F12.
                            var printPath = $"{folder}/{name}_Print.png";
                            var printPathEn = $"{folder}/{name}_Print_en.png";
                            if (i == 1 && glass == null && File.Exists(printPath))
                            {
                                SetupTexture(printPath);
                                var shown = printPath;
                                if (File.Exists(printPathEn))
                                {
                                    SetupTexture(printPathEn);
                                    shown = printPathEn;
                                }
                                glass = MakeMaterial($"{folder}/{name}_Print.mat",
                                                     AssetDatabase.LoadAssetAtPath<Texture2D>(shown), 0.15f, false);
                            }
                            if (i == 1 && folder.EndsWith("Izin") && glass == null)
                            {
                                var paperPath = $"{folder}/{name}_Paper.png";
                                SetupTexture(paperPath);
                                glass = MakeMaterial($"{folder}/{name}_Paper.mat",
                                                     AssetDatabase.LoadAssetAtPath<Texture2D>(paperPath), 0.6f, false);
                            }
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

        /// <summary>
        /// Counter display (#26): five 130 cm modules over the 650 cm KonterEtalase greybox, front (-Z)
        /// to the street, fills A B C A B. Works on the open scene (no reload) and saves only if it
        /// was clean; refuses in Play mode. The greybox box keeps its collider, renderer off.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Counter Display")]
        public static void PlaceCounter()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Konter");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Konter");
            root.transform.SetParent(art.transform, false);
            var g = Find("KonterEtalase");
            var b = Bounds(g);
            var fills = new[] { "A", "B", "C", "A", "B" };
            var n = Mathf.RoundToInt(b.size.x / 1.3f);
            var pad = (b.size.x - n * 1.3f) / 2;
            for (int i = 0; i < n; i++)
                Spawn($"Prop_CounterDisplayFull_{fills[i % fills.Length]}", root, $"Art_KonterEtalase_{i}",
                      new Vector3(b.min.x + pad + 0.65f + i * 1.3f, b.min.y, b.center.z), 0f);
            Hide(g);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] counter placed: {n} modules over {b.min}..{b.max} (saved: {!wasDirty})");
        }

        /// <summary>
        /// Entity #30/#48 fixtures: TL lamps on the Neon_* boxes, the bare bulb on Bohlam_GudangObatKeras (the
        /// FlickeringLight now drives the new bulb), the wall fan meshes inside each KipasTempel_* (mount on the
        /// root, head on Kepala, blades on BalingBaling so WallFan.cs still yaws and spins them), plus the water
        /// dispenser and round stool behind the counter. Greybox renderers off, colliders kept. Lamps cast no
        /// shadow (their point lights sit inside them). Safe to run again; saves only if the scene was clean.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Fixtures")]
        public static void PlaceFixtures()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Perabot");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Perabot");
            root.transform.SetParent(art.transform, false);
            const float ceiling = 3.0f;
            GameObject Put(string prefab, Transform parent, string name, Vector3 pos, Quaternion rot)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Fixtures/{prefab}.prefab");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
                inst.name = name;
                inst.transform.SetPositionAndRotation(pos, rot * p.transform.localRotation); // keep the FBX root's own rotation
                var s = parent.lossyScale;
                inst.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                return inst;
            }
            void NoShadow(GameObject g) { foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }

            foreach (var n in new[] { "Neon_Depan_Kiri", "Neon_Depan_Kanan", "Neon_RuangBelakang" })
            {
                var g = Find(n);
                var b = Bounds(g);
                NoShadow(Put("Prop_LampTL_120", root.transform, "Art_" + n, new Vector3(b.center.x, ceiling, b.center.z), Quaternion.identity));
                Hide(g);
            }
            var bulbBox = Find("Bohlam_GudangObatKeras");
            var bb = Bounds(bulbBox);
            var bulb = Put("Prop_Bulb", root.transform, "Art_Bohlam_GudangObatKeras", new Vector3(bb.center.x, ceiling, bb.center.z), Quaternion.identity);
            NoShadow(bulb);
            Hide(bulbBox);
            // FlickeringLight reads the base emission from the renderer's first material (the socket), then sets
            // _EmissionColor on the whole renderer: give the socket material the glow value (no _EMISSION keyword,
            // so the socket itself stays dark) and point the flicker at the new bulb.
            var bulbRenderer = bulb.GetComponentInChildren<MeshRenderer>();
            var socketMat = bulbRenderer.sharedMaterials[0];
            socketMat.SetColor("_EmissionColor", bulbRenderer.sharedMaterials[1].GetColor("_EmissionColor"));
            EditorUtility.SetDirty(socketMat);
            foreach (var fl in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == "FlickeringLight"))
            {
                var so = new SerializedObject(fl);
                var e = so.FindProperty("_emitter");
                if (e != null && e.objectReferenceValue != null && ((Component)e.objectReferenceValue).gameObject == bulbBox)
                {
                    e.objectReferenceValue = bulbRenderer;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            foreach (var n in new[] { "KipasTempel_Office", "KipasTempel_GudangObatKeras" })
            {
                var fan = Find(n).transform;
                foreach (var t in fan.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Art_")).ToArray())
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                Hide(fan.gameObject);
                var head = fan.Find("Kepala");
                var blades = head.Find("BalingBaling");
                Put("Prop_WallFan_Mount", fan, "Art_KipasDudukan", fan.position, fan.rotation);
                Put("Prop_WallFan_Head", head, "Art_KipasKepala", head.position, head.rotation);
                Put("Prop_WallFan_Blades", blades, "Art_KipasBaling", blades.position, blades.rotation);
            }

            // behind the counter: dispenser against the middle wall left of the back cabinet, stool at the left end
            Put("Prop_WaterDispenser", root.transform, "Art_Dispenser", new Vector3(2.48f, 0f, 2.76f), Quaternion.identity);
            Put("Prop_StoolRound", root.transform, "Art_KursiBulat", new Vector3(1.25f, 0f, 1.25f), Quaternion.Euler(0, 20, 0));

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] fixtures placed (saved: {!wasDirty})");
        }

        /// <summary>
        /// Entity #36-38 + #41: the back room furniture. Sink on Wastafel, frame around the live mirror glass,
        /// compounding table + mortar, CCTV desk with a monitor shell around each screen box (the boxes stay:
        /// CctvMonitor / StockComputer and the screen text draw on them), PC tower, keyboard, office chair.
        /// Greybox renderers off, colliders and gameplay scripts untouched. Safe to run again; saves only if
        /// the scene was clean; refuses in Play mode.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Back Room")]
        public static void PlaceBackRoom()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("RuangBelakang");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("RuangBelakang").transform;
            root.SetParent(art.transform, false);
            var faceX = Quaternion.Euler(0, -90, 0); // model front (-Z) toward +X, away from the x = 2.71 wall

            var sink = Find("Wastafel"); var sb = Bounds(sink);
            PutProp("BackRoom", "Prop_Sink", root, "Art_Wastafel", new Vector3(sb.min.x - 0.01f, 0f, sb.center.z), faceX);
            Hide(sink);
            var frame = Find("Bingkai"); var mirror = Find("Cermin_Wastafel");
            PutProp("BackRoom", "Prop_MirrorFrame", root, "Art_CerminBingkai", Bounds(frame).center,
                    mirror.transform.rotation * Quaternion.Euler(0, 180, 0));
            Hide(frame);
            var table = Find("MejaRacik_DekatWastafel"); var tb = Bounds(table);
            PutProp("BackRoom", "Prop_CompoundTable", root, "Art_MejaRacik", new Vector3(tb.center.x, 0f, tb.center.z), faceX);
            Hide(table);
            var mortar = Find("Lumpang_Racik"); var mb = Bounds(mortar);
            PutProp("BackRoom", "Prop_MortarPestle", root, "Art_Lumpang", new Vector3(mb.center.x, tb.max.y, mb.center.z), Quaternion.identity);
            Hide(mortar);

            var desk = Find("Meja_KomputerStok_CCTV"); var db = Bounds(desk);
            PutProp("BackRoom", "Prop_DeskCCTV", root, "Art_MejaCCTV", new Vector3(db.center.x, 0f, db.center.z), Quaternion.identity);
            Hide(desk);
            foreach (var n in new[] { "Monitor", "MonitorStok" })
                PutProp("BackRoom", "Prop_MonitorShell", root, "Art_" + n, Bounds(Find(n)).center, Quaternion.identity);
            PutProp("BackRoom", "Prop_PCTower", root, "Art_PC", new Vector3(db.max.x - 0.28f, 0f, db.center.z - 0.02f), Quaternion.identity);
            var kb = Find("Keyboard_CCTV"); var kbb = Bounds(kb);
            PutProp("BackRoom", "Prop_Keyboard", root, "Art_Keyboard", new Vector3(kbb.center.x, kbb.min.y, kbb.center.z), Quaternion.identity);
            Hide(kb);
            var seat = Find("Kursi_MembelakangiRuangDepan"); var cb = Bounds(seat);
            PutProp("BackRoom", "Prop_OfficeChair", root, "Art_Kursi", new Vector3(cb.center.x, 0f, cb.center.z), Quaternion.Euler(0, 180, 0));
            Hide(seat); Hide(Find("Kursi_Sandaran"));

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] back room placed (saved: {!wasDirty})");
        }

        /// <summary>
        /// Lockers (#39) and the narcotics cabinet (#45). Bodies go under Art_Props/Loker; each door goes
        /// under the greybox Engsel so StorageDoor still swings it, and Kate's padlock rides on her door.
        /// Only the greybox panel renderers are disabled: colliders, labels, contents and scripts stay.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Lockers")]
        public static void PlaceLockers()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Loker");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Loker").transform;
            root.SetParent(art.transform, false);
            var faceZ = Quaternion.Euler(0, 180, 0); // model front (-Z) toward +Z, into the back room

            void HideParts(Transform parent, params string[] names)
            {
                foreach (var n in names)
                {
                    var t = parent.Find(n);
                    if (t == null) throw new System.Exception($"[PropsImport] greybox part not found: {parent.name}/{n}");
                    t.GetComponent<MeshRenderer>().enabled = false;
                }
            }
            // door under the hinge; its 2 cm leaf keeps the greybox leaf's front face (labels sit on it)
            void Door(Transform hinge, string prefab, bool frontPlusZ)
            {
                var daun = hinge.Find("Daun");
                var prev = hinge.Find("Art_" + prefab);
                if (prev != null) Object.DestroyImmediate(prev.gameObject); // re-run safe
                var p =AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Lockers/{prefab}.prefab");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, hinge);
                inst.name = "Art_" + prefab;
                var dz = daun.localPosition.z + (frontPlusZ ? 1f : -1f) * (daun.localScale.z / 2f - 0.01f);
                inst.transform.localPosition = new Vector3(0f, 0f, dz);
                inst.transform.localRotation = (frontPlusZ ? faceZ : Quaternion.identity) * p.transform.localRotation;
                inst.transform.localScale = Vector3.one;
                daun.GetComponent<MeshRenderer>().enabled = false;
            }

            var bauica = Find("LokerBauica").transform;
            PutProp("Lockers", "Prop_LockerBody_45", root, "Art_LokerBauica", new Vector3(bauica.position.x, 0f, 3.325f), faceZ);
            HideParts(bauica, "Belakang", "SisiKiri", "SisiKanan", "Atas", "Bawah", "Rak");
            Door(bauica.Find("Engsel"), "Prop_LockerDoor_Bauica", true);

            var kate = Find("LokerKate").transform;
            var comp = kate.Find("KompartemenKate");
            PutProp("Lockers", "Prop_LockerBody_70", root, "Art_LokerKate", new Vector3(7.13f, 0f, 3.35f), faceZ);
            HideParts(comp, "Belakang", "Atas", "Bawah", "RakAtas", "RakBawah");
            var kHinge = kate.Find("PintuLokerKate_Engsel");
            Door(kHinge, "Prop_LockerDoor_Kate", true);
            var gembok = kHinge.Find("Gembok");
            var prevLock = kHinge.Find("Art_Gembok");
            if (prevLock != null) Object.DestroyImmediate(prevLock.gameObject);
            var pl =AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Lockers/Prop_Padlock.prefab");
            var lockInst = (GameObject)PrefabUtility.InstantiatePrefab(pl, kHinge);
            lockInst.name = "Art_Gembok";
            lockInst.transform.localPosition = gembok.localPosition;
            lockInst.transform.localRotation = faceZ * pl.transform.localRotation;
            HideParts(kHinge, "Gembok");

            // the two day-shift colleagues' lockers: closed, never opened
            foreach (var n in new[] { "LokerRekanShiftSiang_Kiri", "LokerRekanShiftSiang_Kanan" })
            {
                var g = kate.Find(n); var b = Bounds(g.gameObject);
                PutProp("Lockers", "Prop_LockerBody_38", root, "Art_" + n, new Vector3(b.center.x, 0f, 3.35f), faceZ);
                PutProp("Lockers", "Prop_LockerDoor_38", root, "Art_" + n + "_Pintu", new Vector3(b.min.x + 0.001f, 0f, 3.63f), faceZ);
                g.GetComponent<MeshRenderer>().enabled = false;
            }

            var cab = Find("LemariNarkotika").transform;
            PutProp("Lockers", "Prop_NarcoticsBody", root, "Art_LemariNarkotika", new Vector3(cab.position.x, 0f, 6.76f), Quaternion.identity);
            HideParts(cab, "Belakang", "SisiKiri", "SisiKanan", "Atas", "Bawah", "Rak");
            Door(cab.Find("Engsel"), "Prop_NarcoticsDoor", false);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] lockers placed (saved: {!wasDirty})");
        }

        /// <summary>
        /// CCTV cameras (#35), the family's zip bag and Bauica's kresek (#33), Kate's framed licence (#34).
        /// CCTV art follows the live KameraCCTV child (housing a few cm behind it, bracket to the wall
        /// behind); CAM 01's REC LED mesh becomes RecLight._lamp. The bag and the kresek go under the
        /// objects LastNightDirector toggles (PlastikKlip_Keluarga, TitipanBauica) so they appear with them.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place CCTV Bags Izin")]
        public static void PlaceSmall()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Kecil");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Kecil").transform;
            root.SetParent(art.transform, false);
            var flip = Quaternion.Euler(0, 180, 0); // model front (-Z) to the Camera's +Z
            var log = new List<string>();

            // CCTV: (greybox root, housing offset behind the Camera point, bracket prefab)
            foreach (var (cam, k, bracket) in new[] { ("CAM01_RuangBelakang", 0.03f, "Prop_CCTV_Bracket01"),
                                                     ("CAM02_Teras_MenghadapJalan", 0.01f, "Prop_CCTV_Bracket02") })
            {
                var box = Find(cam); var lens = box.transform.Find("KameraCCTV");
                var h = lens.position - lens.forward * k;
                var rot = lens.rotation * flip;
                PutProp("Small", "Prop_CCTV_Housing", root, "Art_" + cam, h, rot);
                var joint = h - lens.up * 0.065f;
                var from = new Vector3(joint.x, joint.y - 0.04f, joint.z);
                var hits = Physics.RaycastAll(from, Vector3.forward, 1f).Where(x => !x.collider.transform.IsChildOf(box.transform))
                                  .OrderBy(x => x.distance).ToArray();
                if (hits.Length == 0) throw new System.Exception($"[PropsImport] no wall behind {cam}");
                PutProp("Small", bracket, root, "Art_" + cam + "_Braket", hits[0].point, Quaternion.identity);
                log.Add($"{cam}: housing {h:F3}, bracket on {hits[0].collider.name} at {hits[0].point:F3} (arm {hits[0].distance:F3})");
                var rec = box.GetComponent("RecLight");
                if (rec != null)
                {
                    var led = PutProp("Small", "Prop_CCTV_Led", root, "Art_" + cam + "_LampuREC", h, rot);
                    var ledR = led.GetComponentInChildren<MeshRenderer>();
                    var so = new SerializedObject(rec);
                    var lampProp = so.FindProperty("_lamp");
                    var greyLamp = box.transform.Find("LampuREC")?.GetComponent<MeshRenderer>();
                    if (greyLamp != null)
                    {
                        ledR.sharedMaterial = greyLamp.sharedMaterial; // the red REC material
                        greyLamp.enabled = false;
                    }
                    ledR.shadowCastingMode = ShadowCastingMode.Off;
                    ledR.enabled = false; // RecLight starts it off and blinks it while recording
                    lampProp.objectReferenceValue = ledR;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (var r in box.GetComponents<MeshRenderer>()) r.enabled = false;
            }

            // zip bag: child of the pouch LastNightDirector shows and hides
            var pouch = Find("PlastikKlip_Keluarga"); var pb = Bounds(pouch);
            var prevBag = pouch.transform.Find("Art_PlastikKlip");
            if (prevBag != null) Object.DestroyImmediate(prevBag.gameObject); // re-run safe
            var bag = PutProp("Small", "Prop_ZipBag", root, "Art_PlastikKlip", new Vector3(pouch.transform.position.x, pb.min.y, pouch.transform.position.z),
                              pouch.transform.rotation);
            bag.transform.SetParent(pouch.transform, true);
            pouch.GetComponent<MeshRenderer>().enabled = false;
            log.Add($"zip bag lossy scale {bag.transform.lossyScale:F3}");

            // kresek: inside TitipanBauica (toggled as one stash)
            var kresek = Find("Kresek"); var kb = Bounds(kresek);
            var prevK = kresek.transform.parent.Find("Art_Kresek");
            if (prevK != null) Object.DestroyImmediate(prevK.gameObject);
            var kr = PutProp("Small", "Prop_Kresek", kresek.transform.parent, "Art_Kresek", new Vector3(kb.center.x, kb.min.y, kb.center.z), Quaternion.Euler(0, 180, 0));
            kresek.GetComponent<MeshRenderer>().enabled = false;

            // Kate's licence on the middle partition above the cabinet behind the counter
            var wall = Find("Sekat_Tengah"); var wb = Bounds(wall);
            PutProp("Izin", "Prop_Izin", root, "Art_IzinKate", new Vector3(3.30f, 1.62f, wb.min.z), Quaternion.identity);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] CCTV, bags, izin placed (saved: {!wasDirty})\n" + string.Join("\n", log));
        }

        /// <summary>
        /// Back room walls (#42 calendar + poster, #36 WASH YOUR HANDS sign), the fridge (greybox Kulkas)
        /// and Kate's bottle. The calendar and poster keep their localized TextMesh words; the calendar
        /// label is pulled to 3 mm in front of the new print (it floated 3 cm off the wall before).
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Back Wall")]
        public static void PlaceBackWall()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("DindingBelakang");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("DindingBelakang").transform;
            root.SetParent(art.transform, false);

            var cal = Find("Kalender_Maret"); var calB = Bounds(cal);
            var wallX = calB.max.x; // the right wall face
            PutProp("BackWall", "Prop_Calendar", root, "Art_Kalender", new Vector3(wallX, cal.transform.position.y, cal.transform.position.z),
                    Quaternion.Euler(0, 90, 0)); // front (-Z) toward -X, into the room
            cal.GetComponent<MeshRenderer>().enabled = false;
            var label = Find("Tulisan_Kalender").transform;
            label.position = new Vector3(wallX - 0.0085f, label.position.y, label.position.z);

            var poster = Find("Poster_Kantor"); var pb = Bounds(poster);
            PutProp("BackWall", "Prop_PosterOffice", root, "Art_PosterKantor", new Vector3(pb.center.x, pb.center.y, pb.max.z), Quaternion.identity);
            poster.GetComponent<MeshRenderer>().enabled = false;
            Find("Poster_Matahari").GetComponent<MeshRenderer>().enabled = false;

            var sinkWall = Find("Sekat_LorongArsip_RuangBelakang"); var sw = Bounds(sinkWall);
            var frame = Bounds(Find("Art_CerminBingkai")); // the live mirror's new frame
            PutProp("BackWall", "Prop_SignWashHands", root, "Art_TulisanWashYourHands",
                    new Vector3(sw.max.x, frame.max.y + 0.175f, frame.center.z), Quaternion.Euler(0, -90, 0));

            var fridge = Find("Kulkas"); var fb = Bounds(fridge);
            PutProp("BackWall", "Prop_Fridge", root, "Art_Kulkas", new Vector3(fb.center.x, 0f, fb.center.z), Quaternion.identity);
            fridge.GetComponent<MeshRenderer>().enabled = false;

            var bottle = Find("BotolMinum"); var bb = Bounds(bottle);
            var prevB = bottle.transform.parent.Find("Art_BotolMinum");
            if (prevB != null) Object.DestroyImmediate(prevB.gameObject);
            PutProp("BackWall", "Prop_WaterBottle", bottle.transform.parent, "Art_BotolMinum", new Vector3(bb.center.x, bb.min.y, bb.center.z), Quaternion.identity);
            bottle.GetComponent<MeshRenderer>().enabled = false;

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] back wall placed (saved: {!wasDirty})");
        }

        /// <summary>
        /// Rolling shutters (#17) on the pharmacy and the closed neighbours (#20), plus the hook pole.
        /// The sheet goes under the greybox box RollingDoor scales (Lembaran), with ShutterArt keeping
        /// the slat texture at size and the bottom bar on the edge; drum, rails and bar are static art.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Shutters")]
        public static void PlaceShutters()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("PintuGulung");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("PintuGulung").transform;
            root.SetParent(art.transform, false);
            var artType = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("WashYourHands.World.ShutterArt")).FirstOrDefault(t => t != null);
            if (artType == null) throw new System.Exception("[PropsImport] ShutterArt not compiled yet");
            var flip = Quaternion.Euler(0, 180, 0);
            var log = new List<string>();

            // one shutter: sheet under `box` (scaled greybox), drum above, rails, bottom bar
            void Shutter(GameObject box, string name, float uOffset, Bounds? drumBox)
            {
                var b = Bounds(box);
                var prev = box.transform.Find("Art_Lembaran");
                if (prev != null) Object.DestroyImmediate(prev.gameObject);
                var sp = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/ShutterSheet/Prop_ShutterSheet.prefab");
                var sheet = (GameObject)PrefabUtility.InstantiatePrefab(sp, box.transform);
                sheet.name = "Art_Lembaran";
                sheet.transform.localPosition = Vector3.zero;
                sheet.transform.localRotation = sp.transform.localRotation;
                sheet.transform.localScale = Vector3.one;
                box.GetComponent<MeshRenderer>().enabled = false;

                var width = b.size.x;
                var bar = PutProp("Shutter", "Prop_ShutterBottomBar", root, name + "_Bawah", new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.identity);
                bar.transform.localScale = new Vector3(width / 3.85f, 1f, 1f);
                var sa = sheet.GetComponentInChildren<MeshRenderer>().gameObject.AddComponent(artType);
                var so = new SerializedObject(sa);
                so.FindProperty("_uOffset").floatValue = uOffset;
                so.FindProperty("_bottomBar").objectReferenceValue = bar.transform;
                so.ApplyModifiedPropertiesWithoutUndo();

                var top = drumBox?.min.y ?? b.max.y;
                var dc = drumBox?.center ?? new Vector3(b.center.x, top + 0.15f, b.max.z - 0.2f);
                var drum = PutProp("Shutter", "Prop_ShutterDrum", root, name + "_Gulungan", dc, Quaternion.identity);
                drum.transform.localScale = new Vector3(width / 3.85f, 1f, 1f);
                PutProp("Shutter", "Prop_ShutterRail", root, name + "_RelKiri", new Vector3(b.min.x + 0.035f, 0f, b.center.z), flip);
                PutProp("Shutter", "Prop_ShutterRail", root, name + "_RelKanan", new Vector3(b.max.x - 0.035f, 0f, b.center.z), Quaternion.identity);
                log.Add($"{name}: width {width:F2}, sheet z {b.center.z:F3}, bottom {b.min.y:F2}");
            }

            foreach (var side in new[] { "RollingDoor_Kiri", "RollingDoor_Kanan" })
            {
                var door = Find(side).transform;
                var drumG = door.Find("KotakGulungan").gameObject;
                var db = Bounds(drumG);
                drumG.GetComponent<MeshRenderer>().enabled = false;
                Shutter(door.Find("Lembaran").gameObject, "Art_" + side, side.EndsWith("Kiri") ? 0f : 0.37f, db);
            }
            var i = 0;
            foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>().Where(o => o.name == "RollingDoor_Tertutup" && o.scene.IsValid())
                                                                          .OrderBy(o => o.transform.position.x))
                Shutter(g, "Art_" + g.transform.parent.name, 0.13f + 0.29f * i++, null);

            var hook = Find("StikPengait_RollingDoor");
            PutProp("Shutter", "Prop_HookStick", root, "Art_StikPengait", hook.transform.position, hook.transform.rotation);
            hook.GetComponent<MeshRenderer>().enabled = false;

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] shutters placed (saved: {!wasDirty})\n" + string.Join("\n", log));
        }

        /// <summary>
        /// Pharmacy facade (#16) and terrace (#18): lit SAHAJA lightbox, neon strip, two downlight cans,
        /// concrete pillar skin, upper-floor tiles and window frame, AC unit, wet terrace tiles, zinc roof
        /// with gutter. Greybox renderers are disabled; colliders, the sign's point light and CAM 02 stay.
        /// </summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Facade")]
        public static void PlaceFacade()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Fasad");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Fasad").transform;
            root.SetParent(art.transform, false);

            var sign = Find("PapanNama_Apotek24Jam");
            PutProp("Facade", "Prop_SignBox", root, "Art_PapanNama", Bounds(sign).center, Quaternion.identity);
            sign.GetComponent<MeshRenderer>().enabled = false;

            var roof = Find("Atap_Seng_Teras"); var rb = Bounds(roof);
            var edge = new Vector3(4.0f, rb.min.y, rb.min.z); // roof front edge, underside
            PutProp("FacadeTiles", "Prop_TerraceRoof", root, "Art_AtapSeng", edge, Quaternion.identity);
            PutProp("Facade", "Prop_RoofEdge", root, "Art_Talang", edge, Quaternion.identity);
            PutProp("Facade", "Prop_NeonStrip", root, "Art_StripNeon", new Vector3(4.0f, rb.min.y - 0.035f, rb.min.z + 0.10f), Quaternion.identity);
            foreach (var x in new[] { 2.0f, 6.0f })
                PutProp("Facade", "Prop_Downlight", root, $"Art_Downlight_{x:F0}", new Vector3(x, rb.min.y, rb.min.z + 0.6f), Quaternion.identity);
            roof.GetComponent<MeshRenderer>().enabled = false;

            // two objects are named Teras; the pharmacy's is the one under Luar
            var tr = Resources.FindObjectsOfTypeAll<GameObject>().First(o => o.name == "Teras" && o.scene.IsValid() && o.transform.parent != null && o.transform.parent.name == "Luar");
            var tb = Bounds(tr);
            PutProp("FacadeTiles", "Prop_TerraceFloor", root, "Art_LantaiTeras", new Vector3(tb.center.x, tb.max.y, tb.center.z), Quaternion.identity);
            tr.GetComponent<MeshRenderer>().enabled = false;

            var pillar = GameObject.Find("Apotek/Bangunan/Depan/PilarTengah"); var pb = Bounds(pillar);
            PutProp("Facade", "Prop_PillarSkin", root, "Art_PilarTengah", new Vector3(pb.center.x, 0f, pb.center.z), Quaternion.identity);
            pillar.GetComponent<MeshRenderer>().enabled = false;

            var win = GameObject.Find("Apotek/Bangunan/JendelaLantai2"); var wb = Bounds(win); // neighbours have windows with this name too
            PutProp("Facade", "Prop_WindowFrame2F", root, "Art_KusenJendela", new Vector3(wb.center.x, wb.center.y, wb.max.z), Quaternion.identity);
            PutProp("FacadeTiles", "Prop_FacadeCladding", root, "Art_KeramikFasad", new Vector3(4.0f, 0f, -0.012f), Quaternion.identity);
            PutProp("Facade", "Prop_ACOutdoor", root, "Art_ACLuar", new Vector3(7.66f, 4.35f, -0.012f), Quaternion.identity);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] facade placed (saved: {!wasDirty})");
        }

        /// <summary>Entity #20: the four closed neighbour shops (RukoTetangga), one module with four looks.
        /// Wall front, unlit signboard, window frame, zinc roof + gutter, terrace floor; the shutters were
        /// already dressed by Place Shutters. Greybox renderers it replaces are disabled, colliders stay.</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Neighbours")]
        public static void PlaceNeighbours()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("RukoTetangga");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("RukoTetangga").transform;
            root.SetParent(art.transform, false);

            // wall look per shop follows the greybox wall material (GB_RukoWallA..D)
            var shops = new[] { ("Ruko_Kiri1_Tutup", "A"), ("Ruko_Kiri2_Tutup", "B"), ("Ruko_Kanan1_Tutup", "C"), ("Ruko_Kanan2_Tutup", "D") };
            foreach (var (shop, wall) in shops)
            {
                var ruko = GameObject.Find("RukoTetangga/" + shop).transform;
                var tag = shop.Replace("Ruko_", "").Replace("_Tutup", "");
                var bb = Bounds(ruko.Find("Badan").gameObject);
                // the greybox leaves 2.5-5 cm slits between the buildings: widen each front 3 cm per side to close them,
                // alternating 4 mm in depth so neighbouring fronts (and the pharmacy cladding) never share a plane
                var front = PutProp("NeighbourTiles", "Prop_NbWall" + wall, root, $"Art_{tag}_Dinding", new Vector3(bb.center.x, 0f, bb.min.z - (wall == "A" || wall == "C" ? 0.016f : 0.012f)), Quaternion.identity);
                front.transform.localScale = Vector3.Scale(front.transform.localScale, new Vector3((bb.size.x + 0.06f) / 4.05f, 1f, 1f));

                var sign = ruko.Find("PapanNama").GetComponent<MeshRenderer>();
                var colour = sign.sharedMaterial.name.Replace("GB_Sign", "");
                PutProp("Neighbour", "Prop_NbSign_" + colour, root, $"Art_{tag}_PapanNama", Bounds(sign.gameObject).center, Quaternion.identity);
                sign.enabled = false;

                var wb = Bounds(ruko.Find("JendelaLantai2").gameObject);
                PutProp("Neighbour", "Prop_NbWindowFrame", root, $"Art_{tag}_Kusen", new Vector3(wb.center.x, wb.center.y, wb.max.z), Quaternion.identity);

                var roof = ruko.Find("AtapSeng").GetComponent<MeshRenderer>(); var rb = Bounds(roof.gameObject);
                var edge = new Vector3(rb.center.x, rb.min.y, rb.min.z);
                PutProp("NeighbourTiles", "Prop_NbRoof", root, $"Art_{tag}_AtapSeng", edge, Quaternion.identity);
                PutProp("Neighbour", "Prop_NbRoofEdge", root, $"Art_{tag}_Talang", edge, Quaternion.identity);
                roof.enabled = false;

                var ter = ruko.Find("Teras").GetComponent<MeshRenderer>(); var tb = Bounds(ter.gameObject);
                PutProp("NeighbourTiles", "Prop_NbTerrace", root, $"Art_{tag}_Teras", new Vector3(tb.center.x, tb.max.y, tb.center.z), Quaternion.identity);
                ter.enabled = false;

                // two of the four keep an AC unit on the top band, clear of the window frame
                if (wall == "B" || wall == "C")
                    PutProp("Facade", "Prop_ACOutdoor", root, $"Art_{tag}_AC", new Vector3(bb.center.x + (wall == "B" ? -1.1f : 1.1f), 6.15f, bb.min.z - 0.012f), Quaternion.identity);
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] neighbours placed (saved: {!wasDirty})");
        }

        /// <summary>Entity #21: across the road. Minimarket shopfront (lit interior card + red-yellow lightbox) on the
        /// Minimarket24Jam box, and the two rows Seberang_Bangunan1/2: front wall, two closed shutters, two glazed
        /// windows, an unlit signboard. The greybox boxes stay as the buildings' bodies; everything faces +Z.</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Across The Road")]
        public static void PlaceAcross()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Seberang");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Seberang").transform;
            root.SetParent(art.transform, false);
            var artType = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("WashYourHands.World.ShutterArt")).FirstOrDefault(t => t != null);
            if (artType == null) throw new System.Exception("[PropsImport] ShutterArt not compiled yet");
            var flip = Quaternion.Euler(0, 180, 0);

            var mb = Bounds(Find("Minimarket24Jam"));
            PutProp("Minimarket", "Prop_MiniFront", root, "Art_Minimarket_Depan", new Vector3(mb.center.x, 0f, mb.max.z), flip);
            // lightbox back 2 mm into the fascia front (fascia = 9.4 cm proud of the wall, 2.62-3.50 m)
            PutProp("Minimarket", "Prop_MiniSign", root, "Art_Minimarket_Papan", new Vector3(mb.center.x, 3.06f, mb.max.z + 0.092f), flip);

            var sp = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/ShutterSheet/Prop_ShutterSheet.prefab");
            var uOff = 0.55f;
            void Building(string name, string wall, string sign, float oc, float ow, float wy)
            {
                var b = Bounds(Find(name)); var cx = b.center.x; var z = b.max.z;
                var tag = name.Replace("Seberang_", "");
                PutProp("NeighbourTiles", "Prop_NbWall" + wall, root, $"Art_{tag}_Dinding", new Vector3(cx, 0f, z + 0.012f), flip);
                PutProp("Neighbour", "Prop_NbSign_" + sign, root, $"Art_{tag}_PapanNama", new Vector3(cx, (3.0f + wy) / 2f, z + 0.20f), flip);
                for (var s = -1; s <= 1; s += 2)
                {
                    var bx = cx + s * oc; var side = s < 0 ? "Kiri" : "Kanan";
                    PutProp("Neighbour", "Prop_NbWindowGlazed", root, $"Art_{tag}_Jendela{side}", new Vector3(bx, wy + 0.8f, z), flip);
                    // closed shutter: an empty sized like the opening holds the unit-cube sheet, ShutterArt tiles it
                    var holder = new GameObject($"Art_{tag}_Pintu{side}").transform;
                    holder.SetParent(root, false);
                    holder.SetPositionAndRotation(new Vector3(bx, 1.35f, z + 0.04f), flip);
                    holder.localScale = new Vector3(ow, 2.7f, 0.08f);
                    var sheet = (GameObject)PrefabUtility.InstantiatePrefab(sp, holder);
                    sheet.name = "Art_Lembaran";
                    sheet.transform.localPosition = Vector3.zero;
                    sheet.transform.localRotation = sp.transform.localRotation;
                    sheet.transform.localScale = Vector3.one;
                    var bar = PutProp("Shutter", "Prop_ShutterBottomBar", root, $"Art_{tag}_Pintu{side}_Bawah", new Vector3(bx, 0f, z + 0.04f), flip);
                    bar.transform.localScale = new Vector3(ow / 3.85f, 1f, 1f);
                    var sa = sheet.GetComponentInChildren<MeshRenderer>().gameObject.AddComponent(artType);
                    var so = new SerializedObject(sa);
                    so.FindProperty("_uOffset").floatValue = uOff;
                    so.FindProperty("_bottomBar").objectReferenceValue = bar.transform;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    uOff += 0.26f;
                    var drum = PutProp("Shutter", "Prop_ShutterDrum", root, $"Art_{tag}_Pintu{side}_Gulungan", new Vector3(bx, 2.85f, z + 0.20f), flip);
                    drum.transform.localScale = new Vector3(ow / 3.85f, 1f, 1f);
                    PutProp("Shutter", "Prop_ShutterRail", root, $"Art_{tag}_Pintu{side}_RelKiri", new Vector3(bx - ow / 2f + 0.035f, 0f, z + 0.04f), flip);
                    PutProp("Shutter", "Prop_ShutterRail", root, $"Art_{tag}_Pintu{side}_RelKanan", new Vector3(bx + ow / 2f - 0.035f, 0f, z + 0.04f), Quaternion.identity);
                }
            }
            // layouts match make_prop_neighbour.py two_bay(): E = 7.0 x 5.5, F = 7.5 x 6.0
            Building("Seberang_Bangunan1", "E", "Orange", 1.8f, 3.0f, 3.75f);
            Building("Seberang_Bangunan2", "F", "Purple", 1.9f, 3.2f, 4.0f);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] across the road placed (saved: {!wasDirty})");
        }

        /// <summary>Entity #22: the wet street. Five 8 m road segments over Luar/Jalan_Basah (the one at x 0..8
        /// carries the empty roadside with parking marks and the oil stain), a kerb on both sides, the sidewalk
        /// across (z -9.5 to the far kerb), drain grates and a manhole. The greybox road keeps its collider.</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Road")]
        public static void PlaceRoad()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Jalan");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Jalan").transform;
            root.SetParent(art.transform, false);
            var flip = Quaternion.Euler(0f, 180f, 0f);

            var road = GameObject.Find("Luar/Jalan_Basah");
            if (road == null) throw new System.Exception("[PropsImport] Luar/Jalan_Basah not found");
            var rb = Bounds(road);
            var top = rb.max.y;
            var acrossFront = -9.5f; // the buildings across stand here (Minimarket24Jam, Seberang_Bangunan1/2)
            for (var i = 0; i < 5; i++)
            {
                var cx = rb.min.x + 4f + 8f * i;
                var seg = cx > 0f && cx < 8f ? "Prop_RoadB" : "Prop_RoadA";
                PutProp("RoadTiles", seg, root, $"Art_Jalan_{i}", new Vector3(cx, top, rb.center.z), Quaternion.identity);
                PutProp("RoadTiles", "Prop_Kerb", root, $"Art_KerbApotek_{i}", new Vector3(cx, 0.004f, rb.max.z - 0.065f), Quaternion.identity);
                PutProp("RoadTiles", "Prop_Kerb", root, $"Art_KerbSeberang_{i}", new Vector3(cx, 0.004f, rb.min.z - 0.065f), flip);
                PutProp("RoadTiles", "Prop_Sidewalk", root, $"Art_Trotoar_{i}", new Vector3(cx, 0f, (rb.min.z - 0.13f + acrossFront) / 2f), Quaternion.identity);
            }
            road.GetComponent<MeshRenderer>().enabled = false;

            // drains in both gutters, clear of the street lamp (x 9.5) and the dark car's spot (x 4..8.2)
            foreach (var x in new[] { -10f, 2.5f, 14f })
                PutProp("Road", "Prop_DrainGrate", root, $"Art_GrateApotek_{x:F0}", new Vector3(x, top, rb.max.z - 0.33f), Quaternion.identity);
            foreach (var x in new[] { -6f, 12.5f })
                PutProp("Road", "Prop_DrainGrate", root, $"Art_GrateSeberang_{x:F0}", new Vector3(x, top, rb.min.z + 0.33f), flip);
            PutProp("Road", "Prop_Manhole", root, "Art_Manhole", new Vector3(-6f, top, rb.center.z + 1.3f), Quaternion.identity);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] road placed (saved: {!wasDirty})");
        }

        /// <summary>Entities #23 + #25: sodium street lamp over the greybox pole, five concrete power poles, the
        /// cable mesh (world space, built for exactly these pole positions in make_prop_street.py), a covered
        /// food cart and plastic stools on the sidewalk across. The empty roadside (x 2..8) stays empty.</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Street")]
        public static void PlaceStreet()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("JalanProps");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("JalanProps").transform;
            root.SetParent(art.transform, false);
            var flip = Quaternion.Euler(0f, 180f, 0f);

            // the lamp's arm reaches toward the road (+Z); the greybox light LampuJalan_Cahaya stays as it is
            var tiang = GameObject.Find("Luar/LampuJalan_Tiang");
            if (tiang != null)
            {
                var lb = Bounds(tiang);
                PutProp("Street", "Prop_StreetLamp", root, "Art_LampuJalan", new Vector3(lb.center.x, 0f, lb.center.z), flip);
                tiang.GetComponent<MeshRenderer>().enabled = false;
                var bola = GameObject.Find("Luar/LampuJalan_Bola");
                if (bola != null) bola.GetComponent<MeshRenderer>().enabled = false;
            }

            // same positions as ACROSS / NEAR in make_prop_street.py (x, z, ground y)
            var poles = new[] { new Vector3(-14f, 0f, -8.75f), new Vector3(3.25f, 0f, -8.75f), new Vector3(16f, 0f, -8.75f),
                                new Vector3(-8.25f, -0.10f, -1.5f), new Vector3(16.3f, -0.10f, -1.5f) };
            for (var i = 0; i < poles.Length; i++)
                PutProp("Street", "Prop_PowerPole", root, $"Art_TiangListrik_{i}", poles[i], Quaternion.identity);
            PutProp("StreetCables", "Prop_Cables", root, "Art_Kabel", Vector3.zero, Quaternion.identity);

            PutProp("Street", "Prop_Cart", root, "Art_Gerobak", new Vector3(-9.0f, 0f, -8.95f), Quaternion.identity);
            PutProp("Street", "Prop_StoolRed", root, "Art_Bangku_Gerobak1", new Vector3(-7.6f, 0f, -8.8f), Quaternion.Euler(0f, 17f, 0f));
            PutProp("Street", "Prop_StoolBlue", root, "Art_Bangku_Gerobak2", new Vector3(-7.15f, 0f, -8.95f), Quaternion.Euler(0f, -8f, 0f));
            PutProp("Street", "Prop_StoolRed", root, "Art_Bangku_Minimarket1", new Vector3(2.55f, 0f, -8.75f), Quaternion.Euler(0f, 31f, 0f));
            PutProp("Street", "Prop_StoolBlue", root, "Art_Bangku_Minimarket2", new Vector3(2.15f, 0f, -8.9f), Quaternion.Euler(0f, 4f, 0f));

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] street props placed (saved: {!wasDirty})");
        }

        /// <summary>Instantiates {Root}/{folder}/{prefab}.prefab under parent, keeping the FBX root's own rotation.</summary>
        /// <summary>Entities #19 + #24: tiled wall, floor and ceiling surfaces laid over the greybox boxes (the boxes
        /// keep their colliders, only their renderers are hidden), the back, gudang and counter-gate leaves as
        /// children of the greybox hinges (so the existing door scripts swing them), and the two door frames.
        /// Texture scale comes from each box's size; the 1 x 3 m wall textures map 0..3 m above the floor.</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Interior")]
        public static void PlaceInterior()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("Interior");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Interior").transform;
            root.SetParent(art.transform, false);

            var surfaces = new (string Go, string Tex, float Tile, float Smooth)[]
            {
                ("Lantai", "Prop_FloorTile", 0.8f, 0.6f), ("Plafon", "Prop_Ceiling", 1.2f, 0.1f),
                ("Dinding_Kiri", "Prop_WallFront", 1f, 0.15f), ("Dinding_Kanan", "Prop_WallFront", 1f, 0.15f),
                ("Sekat_Kiri", "Prop_WallFront", 1f, 0.15f), ("Sekat_Tengah", "Prop_WallFront", 1f, 0.15f),
                ("Sekat_Kanan", "Prop_WallFront", 1f, 0.15f), ("Sekat_GudangKiri", "Prop_WallFront", 1f, 0.15f),
                ("Sekat_GudangKanan", "Prop_WallFront", 1f, 0.15f), ("Sekat_AtasPintuGudang", "Prop_WallFront", 1f, 0.15f),
                ("Dinding_Belakang_Kiri", "Prop_WallBack", 1f, 0.15f), ("Dinding_Belakang_Kanan", "Prop_WallBack", 1f, 0.15f),
                ("Dinding_Belakang_AtasPintu", "Prop_WallBack", 1f, 0.15f),
                ("Sekat_LorongArsip_RuangBelakang", "Prop_WallBack", 1f, 0.15f),
                ("Gang_Lantai", "Prop_GangFloor", 1f, 0.55f), ("Gang_Atap", "Prop_GangRoof", 1f, 0.15f),
                ("Gang_DindingKiri", "Prop_GangWall", 1f, 0.1f), ("Gang_DindingKanan", "Prop_GangWall", 1f, 0.1f),
                ("Gang_DindingUjung", "Prop_GangWall", 1f, 0.1f),
            };
            foreach (var s in surfaces)
            {
                var g = Find(s.Go);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/InteriorSurfaces/{s.Tex}_Albedo.png");
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.GetComponent<MeshFilter>().sharedMesh = SurfaceBox();
                c.name = "Art_" + s.Go;
                c.transform.SetParent(root, false);
                c.transform.SetPositionAndRotation(g.transform.position, g.transform.rotation);
                var sc = g.transform.lossyScale;
                c.transform.localScale = sc;
                var mat = MakeMaterial($"{Root}/InteriorSurfaces/Mat_{s.Go}.mat", tex, s.Smooth, false);
                Vector2 tiling, offset = Vector2.zero;
                if (sc.y < sc.x && sc.y < sc.z) tiling = new Vector2(sc.x / s.Tile, sc.z / s.Tile); // floor, ceiling, roof
                else
                {
                    var bottom = g.transform.position.y - sc.y / 2f;
                    tiling = new Vector2(Mathf.Max(sc.x, sc.z) / s.Tile, sc.y / 3f);
                    offset = new Vector2(0f, bottom / 3f);
                }
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetTextureOffset("_BaseMap", offset);
                EditorUtility.SetDirty(mat);
                c.GetComponent<MeshRenderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(c, GameObjectUtility.GetStaticEditorFlags(g));
                g.GetComponent<MeshRenderer>().enabled = false;
            }

            // leaves under the hinges: pivot = hinge axis at the floor, leaf reaching +X like the greybox leaf
            void Leaf(string hinge, string leaf, string prefab, string name)
            {
                var h = Find(hinge).transform;
                var prev = h.Find(name);
                if (prev != null) Object.DestroyImmediate(prev.gameObject);
                PutProp("Interior", prefab, h, name, new Vector3(h.position.x, 0f, h.position.z), h.rotation);
                Hide(h.Find(leaf).gameObject);
            }
            Leaf("PintuBelakang_Engsel", "PintuBelakang_OwnerPunyaKunci", "Prop_DoorBack", "Art_PintuBelakang");
            Leaf("PintuGudangObatKeras_Engsel", "PintuGudang_Daun", "Prop_DoorGudang", "Art_PintuGudang");
            Hide(Find("PintuGudangObatKeras_Engsel").transform.Find("Gagang").gameObject);
            Leaf("PintuAyunKonter_Engsel", "PintuAyunKonter_Daun", "Prop_CounterGate", "Art_PintuAyunKonter");

            // frames on the wall centre plane, hinge side of each opening
            var eb = Find("PintuBelakang_Engsel").transform.position;
            PutProp("Interior", "Prop_DoorFrameBack", root, "Art_KusenBelakang",
                    new Vector3(eb.x, 0f, Find("Dinding_Belakang_AtasPintu").transform.position.z), Quaternion.identity);
            var eg = Find("PintuGudangObatKeras_Engsel").transform.position;
            PutProp("Interior", "Prop_DoorFrameGudang", root, "Art_KusenGudang",
                    new Vector3(eg.x, 0f, Find("Sekat_AtasPintuGudang").transform.position.z), Quaternion.identity);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] interior placed (saved: {!wasDirty})");
        }

        /// <summary>Tripo Studio props (Khelda, 26 Nov): each one is a child of the greybox object the scripts drive,
        /// so it moves and toggles with it (IntroDirector drives Motor_Intro, LastNightDirector toggles
        /// MobilGelap_MesinNyala); the greybox keeps its name, transform, collider and scripts, only its renderers
        /// are hidden. Children of scaled boxes get the inverse scale so the model keeps its own size. The roadside
        /// tree has no greybox: it stands on the far sidewalk, clear of the poles and the empty roadside.</summary>
        [MenuItem("Tools/Wash Your Hands/Props/Place Tripo Props")]
        public static void PlaceTripo()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[PropsImport] stop Play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Greybox_Apotek") { Debug.LogError("[PropsImport] open Greybox_Apotek first"); return; }
            var wasDirty = scene.isDirty;
            var art = GameObject.Find("Art_Props") ?? new GameObject("Art_Props");
            var old = art.transform.Find("TripoProps");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("TripoProps").transform;
            root.SetParent(art.transform, false);
            var turn = Quaternion.Euler(0f, 180f, 0f); // models face -Z; the greybox fronts face +Z

            GameObject Under(Transform host, string prefab, string name, Vector3 pos, Quaternion rot)
            {
                var prev = host.Find(name);
                if (prev != null) Object.DestroyImmediate(prev.gameObject);
                foreach (var r in host.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
                var inst = PutProp("TripoProps", prefab, host, name, pos, rot);
                // undo the host's scale per local axis (the FBX root carries its own -90 deg X turn);
                // exact while every local axis lands on a host axis (turns in steps of 90 deg)
                var local = inst.transform.localRotation;
                var hs = host.lossyScale;
                inst.transform.localScale = new Vector3(1f / Vector3.Scale(hs, local * Vector3.right).magnitude,
                                                        1f / Vector3.Scale(hs, local * Vector3.up).magnitude,
                                                        1f / Vector3.Scale(hs, local * Vector3.forward).magnitude);
                return inst;
            }

            var bike = Find("Motor_Intro").transform;
            Under(bike, "Prop_Motor", "Art_Motor", bike.position, bike.rotation * turn);

            var car = Find("MobilGelap_MesinNyala").transform;
            // parked on the far kerb, nose to -X (left-hand traffic, its left side on the kerb)
            Under(car, "Prop_SedanTua", "Art_SedanTua",
                  new Vector3(car.position.x, car.position.y - car.lossyScale.y / 2f, car.position.z), Quaternion.Euler(0f, 90f, 0f));

            PutProp("TripoProps", "Prop_Pohon", root, "Art_Pohon", new Vector3(-12.5f, 0f, -8.9f), Quaternion.Euler(0f, 25f, 0f));

            // locker contents rest on the locker shelves built in make_prop_lockers.py: Kate's lower shelf top is
            // 56 cm (her greybox box hangs at 72-132 cm), Bauica's shelf top 101 cm (the box bottom)
            void InLocker(string box, string prefab, string name, float shelfTop)
            {
                var b = Find(box).transform;
                Under(b, prefab, name, new Vector3(b.position.x, shelfTop + 0.002f, b.position.z), b.rotation * turn);
            }
            InLocker("Kardigan", "Prop_KardiganKate", "Art_KardiganKate", 0.56f);
            InLocker("Tas", "Prop_TasBauica", "Art_TasBauica", 1.01f);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropsImport] Tripo props placed (saved: {!wasDirty})");
        }

        /// <summary>Unity's built-in cube maps its -Z face upside down (v = 1 at the bottom), which put the wall
        /// skirting at the ceiling. This copy flips that face so v runs up on every side face.</summary>
        private static Mesh SurfaceBox()
        {
            const string path = Root + "/InteriorSurfaces/Mesh_SurfaceBox.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tmp);
            var uv = mesh.uv; var n = mesh.normals;
            for (int i = 0; i < uv.Length; i++)
                if (n[i].z < -0.5f) uv[i] = new Vector2(uv[i].x, 1f - uv[i].y);
            mesh.uv = uv;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject PutProp(string folder, string prefab, Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{folder}/{prefab}.prefab");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, rot * p.transform.localRotation);
            return inst;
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

        /// <summary>Emissive lamp glass: the albedo doubles as the emission map, so the tube reads cool and the bulb warm.</summary>
        private static Material MakeGlow(string path, Texture2D albedo)
        {
            var mat = MakeMaterial(path, albedo, 0.7f, false);
            mat.SetTexture("_EmissionMap", albedo);
            mat.SetColor("_EmissionColor", new Color(1.6f, 1.6f, 1.6f, 1f));
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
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
