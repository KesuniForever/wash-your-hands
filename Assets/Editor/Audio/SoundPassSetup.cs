using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using WashYourHands.Audio;
using WashYourHands.Shell;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Sound pass setup (production/audio/sound-pass/sfx-spec.md §1, §2, §6 T2). Builds
    /// Assets/Resources/AudioCatalog.asset with the P0 events and voice table at the spec's default
    /// levels, and sets import settings for every clip under Assets/Audio. Re-runnable: entries
    /// already in the asset keep their tuning; only missing ids, empty clip lists and missing
    /// speakers are filled.
    /// </summary>
    public static class SoundPassSetup
    {
        private const string CatalogPath = "Assets/Resources/AudioCatalog.asset";
        private const AudioRolloffMode Log = AudioRolloffMode.Logarithmic;
        private const AudioRolloffMode Lin = AudioRolloffMode.Linear;

        private sealed class Def
        {
            public AudioCatalog.Entry Entry;
            public string[] Clips;
        }

        /// <summary>Import settings, then the catalog. Returns a one-line summary.</summary>
        [MenuItem("Tools/Audio/Sound Pass Setup (import + catalog)")]
        public static string RunAll()
        {
            int imported = ApplyImportSettings();
            string catalog = BuildCatalog();
            string summary = $"[SoundPassSetup] import settings changed on {imported} clips; {catalog}";
            Debug.Log(summary);
            return summary;
        }

        /// <summary>
        /// §1: one-shots under 2 s Decompress On Load (ADPCM); loops, beds and longer one-shots
        /// Compressed In Memory (Vorbis 70); music over 30 s Streaming (Vorbis 70). Sample rate kept.
        /// </summary>
        public static int ApplyImportSettings()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) continue;
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                string name = Path.GetFileNameWithoutExtension(path);
                float length = clip != null ? clip.length : 0f;
                bool loop = name.EndsWith("_loop") || name == "mus_cutscene_bed";
                bool music = path.Replace('\\', '/').Contains("/Music/");

                AudioImporterSampleSettings s = importer.defaultSampleSettings;
                AudioClipLoadType load;
                AudioCompressionFormat format;
                if (music && length > 30f)
                {
                    load = AudioClipLoadType.Streaming;
                    format = AudioCompressionFormat.Vorbis;
                }
                else if (loop || length >= 2f)
                {
                    load = AudioClipLoadType.CompressedInMemory;
                    format = AudioCompressionFormat.Vorbis;
                }
                else
                {
                    load = AudioClipLoadType.DecompressOnLoad;
                    format = AudioCompressionFormat.ADPCM;
                }

                if (s.loadType == load && s.compressionFormat == format && Mathf.Approximately(s.quality, 0.7f) &&
                    s.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate) continue;
                s.loadType = load;
                s.compressionFormat = format;
                s.quality = 0.7f;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
                changed++;
            }

            return changed;
        }

        /// <summary>Creates or fills the catalog asset.</summary>
        public static string BuildCatalog()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AudioCatalog catalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>(CatalogPath);
            bool created = catalog == null;
            if (created)
            {
                catalog = ScriptableObject.CreateInstance<AudioCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            int added = 0, filled = 0;
            var missing = new List<string>();
            foreach (Def d in Defaults())
            {
                AudioCatalog.Entry e = catalog.Entries.Find(x => x != null && x.Id == d.Entry.Id);
                if (e == null)
                {
                    e = d.Entry;
                    catalog.Entries.Add(e);
                    added++;
                }

                if (e.Clips != null && e.Clips.Length > 0 && System.Array.TrueForAll(e.Clips, c => c != null)) continue;
                var clips = new List<AudioClip>();
                foreach (string n in d.Clips)
                {
                    AudioClip c = FindClip(n);
                    if (c != null) clips.Add(c);
                    else missing.Add(n);
                }

                e.Clips = clips.ToArray();
                filled++;
            }

            int voices = 0;
            foreach (AudioCatalog.VoiceProfile v in DefaultVoices())
            {
                if (catalog.Voices.Exists(x => x != null && x.SpeakerKey == v.SpeakerKey)) continue;
                catalog.Voices.Add(v);
                voices++;
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return $"catalog {(created ? "created" : "updated")}: {added} entries added, {filled} clip lists filled, " +
                   $"{voices} voices added, {catalog.Entries.Count} entries total; missing clips: " +
                   (missing.Count == 0 ? "none" : string.Join(", ", missing));
        }

        private static AudioClip FindClip(string fileName)
        {
            foreach (string guid in AssetDatabase.FindAssets(fileName + " t:AudioClip", new[] { "Assets/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == fileName) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }

            return null;
        }

        private static Def E(string id, AudioBus bus, float db, string[] clips = null, float jitter = 0f, bool loop = false,
            float blend = 0f, float min = 1f, float max = 10f, AudioRolloffMode rolloff = Log, bool ignorePause = false,
            float lowPass = 0f, float pitch = 1f, float fade = 0f)
        {
            return new Def
            {
                Clips = clips ?? new[] { id },
                Entry = new AudioCatalog.Entry
                {
                    Id = id, Bus = bus, VolumeDb = db, PitchJitter = jitter, Loop = loop, SpatialBlend = blend,
                    MinDistance = min, MaxDistance = max, Rolloff = rolloff, IgnoreListenerPause = ignorePause,
                    LowPassHz = lowPass, Pitch = pitch, FadeSeconds = fade,
                },
            };
        }

        // sfx-spec §2, P0 rows (Vol dB, Pitch ±, Space). The existing seven files are listed so scene
        // sources that play them are routed to the right bus.
        private static IEnumerable<Def> Defaults()
        {
            AudioBus ui = AudioBus.Ui, vo = AudioBus.Voice, sfx = AudioBus.Sfx, amb = AudioBus.Ambience, mus = AudioBus.Music;
            yield return E("ui_move", ui, -18f, new[] { "ui_move_01", "ui_move_02", "ui_move_03" }, 0.03f, ignorePause: true);
            yield return E("ui_confirm", ui, -14f, ignorePause: true);
            yield return E("ui_back", ui, -16f, ignorePause: true);
            yield return E("ui_slider_tick", ui, -16f, ignorePause: true);
            yield return E("ui_slider_tick_voice", vo, -16f, new[] { "vo_tick" }, ignorePause: true);

            yield return E("vo_breath", vo, -10f, new[] { "vo_breath_01", "vo_breath_02", "vo_breath_03" });
            yield return E("vo_hm", vo, -6f, new[] { "vo_hm_01", "vo_hm_02", "vo_hm_03" });
            yield return E("vo_tick", vo, -16f);
            yield return E("vo_tick_thought", vo, -22f, new[] { "vo_tick" }, lowPass: 800f);

            yield return E("plr_footstep", sfx, -26f,
                new[] { "plr_footstep_01", "plr_footstep_02", "plr_footstep_03", "plr_footstep_04", "plr_footstep_05", "plr_footstep_06" }, 0.04f);

            yield return E("wld_counter_bell", sfx, -1f, new[] { "counter_bell" }, 0.03f, blend: 0.8f, min: 1.5f, max: 20f, rolloff: Lin);
            yield return E("wld_phone_buzz", sfx, -6f, new[] { "phone_buzz" }, 0.02f);
            yield return E("wld_heartbeat", sfx, -6f, new[] { "heartbeat" });
            yield return E("wld_trace_hum", sfx, -4f, new[] { "trace_sting" });
            yield return E("wld_fan_hum", amb, -12f, new[] { "fan_hum_loop" }, loop: true, blend: 1f, min: 0.8f, max: 7f);
            yield return E("wld_car_idle", amb, -18f, new[] { "car_idle_loop" }, loop: true, blend: 1f, min: 5f, max: 40f);
            yield return E("wld_board_creak", sfx, -6f, new[] { "board_creak" });

            yield return E("int_sink_water", sfx, -12f, new[] { "int_sink_water_loop" }, loop: true, blend: 1f, min: 1f, max: 8f, fade: 0.15f);
            yield return E("int_mortar_grind", sfx, -12f, new[] { "int_mortar_grind_loop" }, loop: true, blend: 1f, min: 0.5f, max: 6f);
            yield return E("int_pen_write", sfx, -16f, new[] { "int_pen_write_loop" }, loop: true);
            yield return E("int_pen_initial", sfx, -12f, new[] { "int_pen_initial_01", "int_pen_initial_02" }, 0.03f);
            yield return E("int_pickup_pills", sfx, -14f,
                new[] { "int_pickup_pills_01", "int_pickup_pills_02", "int_pickup_pills_03", "int_pickup_pills_04" }, 0.05f, blend: 1f, min: 0.5f, max: 5f);
            yield return E("int_locker_open", sfx, -10f, null, 0.04f, blend: 1f, min: 1f, max: 10f);
            yield return E("int_locker_close", sfx, -10f, null, 0.04f, blend: 1f, min: 1f, max: 10f);
            yield return E("int_cabinet_open", sfx, -10f, new[] { "int_locker_open" }, 0.04f, blend: 1f, min: 1f, max: 10f, pitch: 0.85f);
            yield return E("int_cabinet_close", sfx, -10f, new[] { "int_locker_close" }, 0.04f, blend: 1f, min: 1f, max: 10f, pitch: 0.85f);

            yield return E("wld_shutter_move", sfx, -10f, new[] { "wld_shutter_move_loop" }, 0.03f, loop: true, blend: 1f, min: 2f, max: 25f);
            yield return E("wld_shutter_stop_half", sfx, -8f, null, 0.02f, blend: 1f, min: 2f, max: 25f);
            yield return E("wld_shutter_stop_floor", sfx, -8f, null, 0.02f, blend: 1f, min: 2f, max: 25f);
            yield return E("wld_backdoor_unlock", sfx, -8f, null, blend: 1f, min: 2f, max: 20f);

            yield return E("amb_street_night", amb, -14f, new[] { "amb_street_night_loop" }, loop: true);
            yield return E("amb_shop_tone", amb, -20f, new[] { "amb_shop_tone_loop" }, loop: true);
            yield return E("amb_trace_layer", amb, -24f, new[] { "amb_trace_layer_loop" }, loop: true);
            yield return E("amb_ride_wind", amb, -12f, new[] { "amb_ride_wind_loop" }, loop: true);
            yield return E("cin_motorbike_onboard", amb, -18f, new[] { "cin_motorbike_onboard_loop" }, loop: true);
            yield return E("amb_cctv_hiss", amb, -18f, new[] { "amb_cctv_hiss_loop" }, loop: true);

            yield return E("mus_menu_loop", mus, -10f, clips: new[] { "mus_menu_loop_v2" }, loop: true, ignorePause: true); // v2 (R-M1b): Khelda 27 Nov, R-M1 read as the fan
            yield return E("mus_cutscene_bed", mus, -8f, loop: true);
            yield return E("mus_title_dung_1", mus, 0f);
            yield return E("mus_title_dung_2", mus, 0f);
            yield return E("mus_card_deng", mus, 0f); // R-M3b: the shift card's deng (Khelda, 27 Nov 2026)
            yield return E("stg_delete_cut", mus, 0f);
        }

        // direction.md §8. Customer-key mapping is a best guess (see wiring-notes.md).
        private static IEnumerable<AudioCatalog.VoiceProfile> DefaultVoices()
        {
            AudioCatalog.VoiceProfile V(string key, float f0, bool breath = true, bool jitter = true) =>
                new AudioCatalog.VoiceProfile { SpeakerKey = key, F0 = f0, Breath = breath, Jitter = jitter };
            yield return V("speaker.bauica", 200f);
            yield return V("speaker.bauica_thought", 200f, false);
            yield return V("speaker.kate", 230f);
            yield return V("speaker.kate_thought", 230f, false);
            yield return V("speaker.owner", 115f);
            yield return V("speaker.customer", 262f);
            yield return V("speaker.family", 175f);
            yield return V("speaker.remedy_customer", 175f);
            yield return V("speaker.driver", 130f);
            yield return V("speaker.regular", 150f);
            yield return V("speaker.pickup_customer", 225f);
            yield return V("speaker.pickup_customer_d2", 225f);
            yield return V("speaker.parking_attendant", 135f);
            yield return V("speaker.police", 105f, false, false);
            yield return V("speaker.supplier", 92f);
            yield return V("speaker.supplier_call", 92f);
            yield return V("speaker.unknown_number", 92f);
        }
    }
}
