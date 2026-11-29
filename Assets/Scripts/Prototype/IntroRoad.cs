using System;
using System.Collections.Generic;
using UnityEngine;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// The town road the intro opens on (seq 3–5, design/narrative/storyboard/intro-shot-list.md,
    /// "In the game — shots 3–5 on the town road", 25 Nov 2026). A grey-box build of the approved
    /// v5 previs road (production/art/previs/previs_shot01_diag.py and previs_shot03_move.py): two
    /// carriageways round a planted median kerbed in black and white blocks, a street lamp with two
    /// arms every 12 m on the median, trees every 6 m along the far kerb (every 12 m, set back, on
    /// the near side so the low drone never looks through a crown), two houses far apart, power
    /// cables, light fog, oncoming traffic (2 cars and a motorbike at 40 km/h) and one lamp that
    /// flickers. The road is built from code the first time it is shown and stays hidden otherwise,
    /// far from the shop, so the shop never sees it.
    /// Local axes: +Z is the way Bauica rides, +X her right, X = 0 the middle of the median, Z = 0
    /// where she is when seq 3 cuts in.
    /// </summary>
    public sealed class IntroRoad : MonoBehaviour
    {
        /// <summary>One oncoming vehicle on the far carriageway.</summary>
        [Serializable]
        public sealed class Vehicle
        {
            [Tooltip("A car, or a motorbike with its rider.")]
            public bool Motorbike;

            [Tooltip("Lane centre across the road (m, + is the far carriageway).")]
            public float LaneX = 3f;

            [Tooltip("How far ahead of Bauica it is when seq 3 cuts in (m). It passes her at this ÷ (both speeds).")]
            public float AheadAtStart = 24f;

            [Tooltip("Body colour.")]
            public Color Paint = new Color(0.8f, 0.8f, 0.8f);
        }

        [Header("Material templates")]
        [SerializeField, Tooltip("A grey-box URP Lit material (GB_Road): every matte part is a copy with its own colour.")]
        private Material _litTemplate;
        [SerializeField, Tooltip("A glowing URP Lit material (GB_NeonTube, emission on): lamp heads, lights, windows.")]
        private Material _glowTemplate;

        [Header("Layout (m)")]
        [SerializeField, Min(10f)] private float _behind = 60f;
        [SerializeField, Min(50f)] private float _ahead = 230f;
        [SerializeField, Tooltip("Her lane: across the road from the median (negative = the near carriageway, on her left of it).")]
        private float _lane = -4f;
        [SerializeField, Min(1f)] private float _lampSpacing = 12f;
        [SerializeField, Tooltip("Along-road position of one lamp; the others are every spacing from it.")]
        private float _lampAt = 2f;
        [SerializeField, Min(1f)] private float _treeSpacing = 6f;
        [SerializeField, Min(1f), Tooltip("Near side: twice as sparse and set back (the v5 drone fix).")]
        private float _nearTreeSpacing = 12f;
        [SerializeField] private float _farTreeX = 7.2f;
        [SerializeField] private float _nearTreeX = -12.5f;
        [SerializeField, Min(0.5f)] private float _bushSpacing = 3f;
        [SerializeField, Tooltip("Houses: x across, z along (only two, far apart; the near one is seq 5's building on the right).")]
        private Vector2[] _houses = { new Vector2(-14f, 36f), new Vector2(14f, 118f) };
        [SerializeField, Tooltip("Power cables across the road, along-road positions.")]
        private float[] _cables = { -12f, 17f, 46f, 75f, 104f, 133f };

        [Header("Lamps")]
        [SerializeField] private Color _sodium = new Color(1f, 0.62f, 0.3f);
        [SerializeField, Min(0f)] private float _lampIntensity = 30f;
        [SerializeField, Min(1f)] private float _lampRange = 22f;
        [SerializeField, Range(1f, 179f)] private float _lampAngle = 120f;
        [SerializeField, Min(0f), Tooltip("Glow of a lamp head (emission, times the sodium colour).")]
        private float _lampGlow = 6f;
        [SerializeField, Tooltip("Along-road position of the broken lamp (the nearest lamp to it flickers).")]
        private float _brokenLampAt = 26f;
        [SerializeField, Tooltip("Flicker drops: start s, length s, level (0 = off) within each period (previs 03A).")]
        private Vector3[] _flicker =
        {
            new Vector3(0.208f, 0.083f, 0.05f), new Vector3(0.375f, 0.042f, 0.4f), new Vector3(0.875f, 0.125f, 0f),
            new Vector3(1.375f, 0.042f, 0.3f), new Vector3(1.667f, 0.083f, 0f), new Vector3(2.167f, 0.125f, 0f),
            new Vector3(2.333f, 0.042f, 0.5f), new Vector3(2.542f, 0.083f, 0f), new Vector3(2.667f, 0.042f, 0.35f),
            new Vector3(2.875f, 0.042f, 0f),
        };
        [SerializeField, Min(0.5f)] private float _flickerPeriod = 3f;
        [SerializeField, Tooltip("A lamp's head: across from the median (x) and above the road (y), m. The light hangs under it.")]
        private Vector2 _lampHead = new Vector2(2.5f, 8.8f);

        [Header("Painted (Khelda's playtest no. 2, 29 Nov 2026: the grey-box road was not aesthetic)")]
        [SerializeField, Tooltip("The painted set (road tiles, pavements, lamp posts, trees, poles, shophouses), a child shown with the road. Set: the grey-box surfaces, trees, lamp posts, houses and cables are not built.")]
        private GameObject _painted;
        [SerializeField, Tooltip("The painted set's lamp heads over the broken lamp: their glow drops with its light.")]
        private Renderer[] _brokenLampHeads = new Renderer[0];
        [SerializeField, Tooltip("Painted materials for the median the code still builds (empty: the grey-box colour).")]
        private Material _kerbWhitePaint;
        [SerializeField] private Material _kerbBlackPaint;
        [SerializeField] private Material _soilPaint;
        [SerializeField] private Material _bushPaint;
        [SerializeField, Tooltip("Painted models for the oncoming traffic (empty: the grey-box car and motorbike), tinted by each vehicle's paint.")]
        private GameObject _carModel;
        [SerializeField] private GameObject _motorModel;
        [SerializeField, Tooltip("Turn of the painted models so their front is +Z (the Tripo sedan and scooter face -Z).")]
        private float _modelYaw = 180f;

        [Header("Fog (light; the shop's own fog comes back afterwards)")]
        [SerializeField] private Color _fogColor = new Color(0.035f, 0.045f, 0.08f);
        [SerializeField, Min(0f)] private float _fogStart = 12f;
        [SerializeField, Min(1f)] private float _fogEnd = 140f;
        [SerializeField, Range(0f, 1f), Tooltip("Sky reflection while the road shows: low, or the asphalt reads as snow at grazing angles.")]
        private float _reflection = 0.12f;

        [Header("Traffic")]
        [SerializeField, Min(1f)] private float _trafficKmh = 40f;
        [SerializeField, Min(0f)] private float _beamIntensity = 6f;
        [SerializeField] private Vehicle[] _traffic =
        {
            new Vehicle { LaneX = 3f, AheadAtStart = 24f, Paint = new Color(0.8f, 0.8f, 0.8f) },
            new Vehicle { Motorbike = true, LaneX = 4.9f, AheadAtStart = 48f, Paint = new Color(0.35f, 0.38f, 0.5f) },
            new Vehicle { LaneX = 3f, AheadAtStart = 74f, Paint = new Color(0.5f, 0.52f, 0.53f) },
        };

        private const float Chunk = 50f;

        private readonly Dictionary<(Material, int), List<CombineInstance>> _batches = new Dictionary<(Material, int), List<CombineInstance>>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<Transform> _vehicles = new List<Transform>();
        private readonly List<Light> _brokenLights = new List<Light>();
        private Material _brokenHead;
        private Color _brokenGlow;
        private Transform _root;
        private Transform _trafficRoot;
        private Mesh _cube;
        private Mesh _cylinder;
        private Mesh _sphere;
        private bool _built;
        private bool _shown;
        private bool _flickering;
        private float _flickerSince;
        private Vector3 _brokenLampLocal;

        private bool _fogWas;
        private FogMode _fogModeWas;
        private Color _fogColorWas;
        private float _fogStartWas;
        private float _fogEndWas;
        private float _fogDensityWas;
        private float _reflectionWas;

        /// <summary>True when the road can be built (both material templates are set).</summary>
        public bool IsReady => _litTemplate != null && _glowTemplate != null;

        /// <summary>The road's turn: forward is the way she rides.</summary>
        public Quaternion Heading => transform.rotation;

        /// <summary>The broken lamp's head, in the world (seq 5's camera creeps toward it).</summary>
        public Vector3 BrokenLamp => transform.TransformPoint(_brokenLampLocal);

        /// <summary>A point on her lane, <paramref name="metres"/> along the road from where seq 3 starts.</summary>
        public Vector3 Lane(float metres) => transform.TransformPoint(new Vector3(_lane, 0f, metres));

        /// <summary>
        /// Shows the road (built the first time) and swaps in its fog, or hides it and puts the
        /// scene's fog back.
        /// </summary>
        public void Show(bool on)
        {
            if (on == _shown) return;
            if (on)
            {
                if (!IsReady) return;
                Build();
                _fogWas = RenderSettings.fog;
                _fogModeWas = RenderSettings.fogMode;
                _fogColorWas = RenderSettings.fogColor;
                _fogStartWas = RenderSettings.fogStartDistance;
                _fogEndWas = RenderSettings.fogEndDistance;
                _fogDensityWas = RenderSettings.fogDensity;
                _reflectionWas = RenderSettings.reflectionIntensity;
                RenderSettings.reflectionIntensity = _reflection;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = _fogColor;
                RenderSettings.fogStartDistance = _fogStart;
                RenderSettings.fogEndDistance = _fogEnd;
            }
            else
            {
                RenderSettings.fog = _fogWas;
                RenderSettings.fogMode = _fogModeWas;
                RenderSettings.fogColor = _fogColorWas;
                RenderSettings.fogStartDistance = _fogStartWas;
                RenderSettings.fogEndDistance = _fogEndWas;
                RenderSettings.fogDensity = _fogDensityWas;
                RenderSettings.reflectionIntensity = _reflectionWas;
                SetFlicker(false);
            }

            _shown = on;
            if (_root != null) _root.gameObject.SetActive(on);
            if (_painted != null) _painted.SetActive(on);
        }

        /// <summary>Puts the oncoming traffic where it is <paramref name="seconds"/> after seq 3 cuts in.</summary>
        public void SetTrafficTime(float seconds)
        {
            float speed = _trafficKmh / 3.6f;
            for (int i = 0; i < _vehicles.Count && i < _traffic.Length; i++)
            {
                Vehicle v = _traffic[i];
                _vehicles[i].localPosition = new Vector3(v.LaneX, 0f, v.AheadAtStart - speed * seconds);
            }
        }

        /// <summary>Shows or hides the oncoming traffic (seq 5's road is empty).</summary>
        public void ShowTraffic(bool on)
        {
            if (_trafficRoot != null) _trafficRoot.gameObject.SetActive(on);
        }

        /// <summary>Starts or stops the broken lamp's flicker (it starts at the top of its pattern).</summary>
        public void SetFlicker(bool on)
        {
            _flickering = on;
            _flickerSince = Time.time;
            ApplyFlicker(1f);
        }

        private void Update()
        {
            if (!_flickering) return;
            // Settings (front-end shell, 26 Nov): Reduce VHS and flashing holds the broken lamp steady
            // (its drops come about 3.3 times a second, over the 3 Hz flash limit).
            if (WashYourHands.Shell.GameSettings.ReduceFlashing) { ApplyFlicker(1f); return; }
            float t = Mathf.Repeat(Time.time - _flickerSince, _flickerPeriod);
            float level = 1f;
            foreach (Vector3 drop in _flicker)
                if (t >= drop.x && t < drop.x + drop.y) level = drop.z;
            ApplyFlicker(level);
        }

        private void ApplyFlicker(float level)
        {
            foreach (Light l in _brokenLights) l.intensity = _lampIntensity * level;
            if (_brokenHead != null) _brokenHead.SetColor("_EmissionColor", _brokenGlow * level);
        }

        private void OnDestroy()
        {
            if (_shown) Show(false);
            foreach (UnityEngine.Object o in _made)
                if (o != null) Destroy(o);
        }

        // ------------------------------------------------------------------ build

        private void Build()
        {
            if (_built) return;
            _built = true;
            _cube = Primitive(PrimitiveType.Cube);
            _cylinder = Primitive(PrimitiveType.Cylinder);
            _sphere = Primitive(PrimitiveType.Sphere);
            _root = new GameObject("JalanKota_Dibangun").transform;
            _root.SetParent(transform, false);

            // Low smoothness: the scene's sky reflection turned a glossy road white (25 Nov test).
            bool painted = _painted != null;
            Material asphalt = Lit(new Color(0.12f, 0.125f, 0.135f), 0.3f);
            Material sidewalk = Lit(new Color(0.32f, 0.32f, 0.31f), 0.12f);
            Material verge = Lit(new Color(0.16f, 0.19f, 0.15f), 0.05f);
            Material paint = Lit(new Color(0.66f, 0.66f, 0.64f), 0.35f);
            Material kerbWhite = _kerbWhitePaint != null ? _kerbWhitePaint : Lit(new Color(0.75f, 0.75f, 0.72f), 0.3f);
            Material kerbBlack = _kerbBlackPaint != null ? _kerbBlackPaint : Lit(new Color(0.1f, 0.1f, 0.1f), 0.3f);
            Material soil = _soilPaint != null ? _soilPaint : Lit(new Color(0.2f, 0.16f, 0.12f), 0.05f);
            Material bush = _bushPaint != null ? _bushPaint : Lit(new Color(0.17f, 0.28f, 0.18f), 0.1f);
            Material crown = Lit(new Color(0.14f, 0.23f, 0.16f), 0.1f);
            Material trunk = Lit(new Color(0.27f, 0.22f, 0.19f), 0.1f);
            Material pole = Lit(new Color(0.38f, 0.38f, 0.38f), 0.5f, 0.6f);
            Material head = Glow(new Color(0.6f, 0.5f, 0.4f), _sodium * _lampGlow);
            Material wall = Lit(new Color(0.53f, 0.52f, 0.5f), 0.1f);
            Material roof = Lit(new Color(0.38f, 0.26f, 0.2f), 0.2f);
            Material window = Glow(new Color(0.5f, 0.4f, 0.3f), new Color(1f, 0.7f, 0.4f) * 1.3f);
            Material door = Lit(new Color(0.3f, 0.25f, 0.22f), 0.3f);
            Material cable = Lit(new Color(0.05f, 0.05f, 0.05f), 0.2f);

            float z0 = -_behind, z1 = _ahead;
            // Long surfaces, cut into chunks so each piece is culled on its own.
            for (float a = z0; a < z1; a += Chunk)
            {
                float b = Mathf.Min(z1, a + Chunk), len = b - a, mid = (a + b) * 0.5f;
                // The painted set has its own road tiles and pavements.
                if (!painted) Box(asphalt, new Vector3(0f, -0.05f, mid), new Vector3(12.5f, 0.1f, len));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!painted) Box(sidewalk, new Vector3(side * 7.75f, 0.07f, mid), new Vector3(3f, 0.14f, len));
                    Box(verge, new Vector3(side * 29.25f, -0.06f, mid), new Vector3(40f, 0.1f, len));
                    Box(paint, new Vector3(side * 5.75f, 0.003f, mid), new Vector3(0.15f, 0.01f, len));
                    Box(paint, new Vector3(side * 0.95f, 0.003f, mid), new Vector3(0.12f, 0.01f, len));
                }

                Box(soil, new Vector3(0f, 0.205f, mid), new Vector3(1.2f, 0.02f, len));
            }

            // The median's kerb in 1 m black and white blocks (as on Indonesian town roads).
            int block = 0;
            for (float z = z0; z < z1; z += 1f, block++)
                Box(block % 2 == 0 ? kerbWhite : kerbBlack, new Vector3(0f, 0.1f, z + 0.5f), new Vector3(1.5f, 0.2f, 1f));

            // Seeded jitter: the same road every run.
            var random = new System.Random(7);
            float Jitter(float range) => (float)(random.NextDouble() * 2.0 - 1.0) * range;

            for (float z = z0 + 1.5f; z < z1; z += _bushSpacing)
                Shape(_sphere, bush, new Vector3(0f, 0.5f, z + Jitter(0.3f)), Quaternion.identity, new Vector3(1f, 0.75f, 1f));

            if (!painted)
            {
                Tree(_farTreeX, _treeSpacing);
                Tree(_nearTreeX, _nearTreeSpacing);
            }

            void Tree(float x, float spacing)
            {
                for (float z = z0 + 2f; z < z1; z += spacing)
                {
                    float zz = z + Jitter(1.2f);
                    float s = 0.85f + (float)random.NextDouble() * 0.3f;
                    Shape(_cylinder, trunk, new Vector3(x, 1.6f, zz), Quaternion.identity, new Vector3(0.3f, 1.6f, 0.3f));
                    Shape(_sphere, crown, new Vector3(x, 4.2f + Jitter(0.35f), zz), Quaternion.identity, new Vector3(4f * s, 3.2f, 4f * s));
                }
            }

            // Lamps on the median, two arms each, a sodium spot under each head. The painted set
            // puts its lamp posts at the same places (WashYourHands.World.RoadLamps).
            List<float> lamps = RoadLamps.Along(_lampAt, _lampSpacing, z0, z1);
            float broken = RoadLamps.Nearest(lamps, _brokenLampAt);
            _brokenGlow = _sodium * _lampGlow;
            if (painted) PaintBrokenHeads();
            foreach (float z in lamps)
            {
                bool isBroken = Mathf.Approximately(z, broken);
                if (!painted)
                {
                    float top = _lampHead.y + 0.2f;
                    Shape(_cylinder, pole, new Vector3(0f, top * 0.5f, z), Quaternion.identity, new Vector3(0.18f, top * 0.5f, 0.18f));
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = new Vector3(side * _lampHead.x, _lampHead.y, z);
                    if (isBroken) _brokenLampLocal = at;
                    if (!painted)
                    {
                        Box(pole, new Vector3(side * _lampHead.x * 0.52f, _lampHead.y + 0.1f, z), new Vector3(_lampHead.x * 1.04f, 0.08f, 0.1f));
                        if (isBroken)
                        {
                            // The broken lamp keeps its own head, so its glow can drop with its light.
                            if (_brokenHead == null) _brokenHead = Glow(new Color(0.6f, 0.5f, 0.4f), _brokenGlow);
                            Part(_root, "LampuRusak_Kepala", _cube, _brokenHead, at, Quaternion.identity, new Vector3(0.3f, 0.12f, 0.6f));
                        }
                        else
                        {
                            Box(head, at, new Vector3(0.3f, 0.12f, 0.6f));
                        }
                    }

                    Light l = Spot(_root, isBroken ? "LampuRusak" : "Lampu", at + Vector3.down * 0.1f,
                        Quaternion.Euler(90f, 0f, 0f), _sodium, _lampIntensity, _lampRange, _lampAngle);
                    if (isBroken) _brokenLights.Add(l);
                }
            }

            // The painted set has shophouses along both sides instead of the two houses, and its own cables.
            if (!painted) BuildHousesAndCables(wall, roof, window, door, trunk, crown, cable, z0, z1, random);

            Flush();
            BuildTraffic();
            _root.gameObject.SetActive(false);
        }

        private void BuildHousesAndCables(Material wall, Material roof, Material window, Material door, Material trunk,
            Material crown, Material cable, float z0, float z1, System.Random random)
        {
            // Two houses far apart; the near one has a tree above it (seq 5, the building on the right).
            foreach (Vector2 h in _houses)
            {
                float side = Mathf.Sign(h.x), face = h.x - side * 4.02f;
                Box(wall, new Vector3(h.x, 2f, h.y), new Vector3(8f, 4f, 7f));
                Box(roof, new Vector3(h.x, 4.4f, h.y), new Vector3(8.6f, 0.8f, 7.6f));
                Box(window, new Vector3(face, 1.8f, h.y + 1.5f), new Vector3(0.02f, 1f, 1.4f));
                Box(door, new Vector3(face, 1.05f, h.y - 1.5f), new Vector3(0.02f, 2.1f, 1f));
                Spot(_root, "LampuTeras", new Vector3(face - side * 0.6f, 3.2f, h.y - 1.5f), Quaternion.Euler(90f, 0f, 0f),
                    new Color(1f, 0.8f, 0.55f), 3f, 7f, 130f);
                Shape(_cylinder, trunk, new Vector3(h.x + side * 3f, 2.5f, h.y + 2f), Quaternion.identity, new Vector3(0.4f, 2.5f, 0.4f));
                Shape(_sphere, crown, new Vector3(h.x + side * 3f, 6.6f, h.y + 2f), Quaternion.identity, new Vector3(5.6f, 4.2f, 5.6f));
            }

            foreach (float z in _cables)
            {
                if (z < z0 || z > z1) continue;
                float jitter = (float)(random.NextDouble() * 2.0 - 1.0) * 12f;
                Quaternion turn = Quaternion.Euler(0f, jitter, 90f);
                Shape(_cylinder, cable, new Vector3(0f, 7.6f, z), turn, new Vector3(0.05f, 13f, 0.05f));
            }
        }

        /// <summary>
        /// Gives the painted set's lamp heads over the broken lamp one glow material of their own,
        /// so <see cref="ApplyFlicker"/> drops their glow with the light (the other lamps keep theirs).
        /// </summary>
        private void PaintBrokenHeads()
        {
            foreach (Renderer r in _brokenLampHeads)
            {
                if (r == null) continue;
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].IsKeywordEnabled("_EMISSION")) continue;
                    if (_brokenHead == null)
                    {
                        _brokenHead = new Material(slots[i]) { name = slots[i].name + "_Rusak" };
                        _brokenGlow = slots[i].GetColor("_EmissionColor");
                        _made.Add(_brokenHead);
                    }

                    slots[i] = _brokenHead;
                }

                r.sharedMaterials = slots;
            }
        }

        private void BuildTraffic()
        {
            _trafficRoot = new GameObject("LaluLintas").transform;
            _trafficRoot.SetParent(_root, false);
            Material glass = Lit(new Color(0.05f, 0.06f, 0.07f), 0.95f);
            Material tyre = Lit(new Color(0.08f, 0.08f, 0.08f), 0.2f);
            Material seat = Lit(new Color(0.06f, 0.06f, 0.06f), 0.4f);
            Material rider = Lit(new Color(0.3f, 0.27f, 0.25f), 0.1f);
            Material helmet = Lit(new Color(0.73f, 0.68f, 0.35f), 0.6f);
            Material headlight = Glow(Color.white, new Color(1f, 0.95f, 0.85f) * 4f);
            Material tail = Glow(new Color(0.5f, 0f, 0f), new Color(1f, 0.05f, 0.02f) * 3f);
            var beam = new Color(1f, 0.95f, 0.85f);
            for (int i = 0; i < _traffic.Length; i++)
            {
                Vehicle v = _traffic[i];
                var root = new GameObject(v.Motorbike ? "Motor_" + i : "Mobil_" + i).transform;
                root.SetParent(_trafficRoot, false);
                // Oncoming: they drive toward -Z, so their front (+Z of the body) turns round.
                var body = new GameObject("Badan").transform;
                body.SetParent(root, false);
                body.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Material paintMat = Lit(v.Paint, v.Motorbike ? 0.45f : 0.75f, v.Motorbike ? 0f : 0.3f);
                Quaternion wheelTurn = Quaternion.Euler(0f, 0f, 90f);
                if (v.Motorbike)
                {
                    if (_motorModel != null)
                    {
                        Model(body, _motorModel, v.Paint);
                    }
                    else
                    {
                        Part(body, "Bodi", _cube, paintMat, new Vector3(0f, 0.55f, 0f), Quaternion.identity, new Vector3(0.6f, 0.45f, 1.7f));
                        Part(body, "Depan", _cube, paintMat, new Vector3(0f, 0.85f, 0.75f), Quaternion.identity, new Vector3(0.55f, 0.8f, 0.25f));
                        Part(body, "Jok", _cube, seat, new Vector3(0f, 0.82f, -0.15f), Quaternion.identity, new Vector3(0.36f, 0.1f, 0.8f));
                        Part(body, "Setang", _cube, seat, new Vector3(0f, 1.25f, 0.78f), Quaternion.identity, new Vector3(0.72f, 0.05f, 0.08f));
                        Part(body, "RodaDepan", _cylinder, tyre, new Vector3(0f, 0.28f, 0.68f), wheelTurn, new Vector3(0.56f, 0.07f, 0.56f));
                        Part(body, "RodaBelakang", _cylinder, tyre, new Vector3(0f, 0.28f, -0.62f), wheelTurn, new Vector3(0.56f, 0.07f, 0.56f));
                    }

                    Part(body, "Lampu", _cube, headlight, new Vector3(0f, 1.05f, 0.88f), Quaternion.identity, new Vector3(0.22f, 0.12f, 0.06f));
                    Part(body, "LampuBelakang", _cube, tail, new Vector3(0f, 0.75f, -0.86f), Quaternion.identity, new Vector3(0.2f, 0.06f, 0.04f));
                    Part(body, "Badan", _cube, rider, new Vector3(0f, 1.25f, -0.05f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.44f, 0.62f, 0.32f));
                    Part(body, "Helm", _sphere, helmet, new Vector3(0f, 1.68f, 0.02f), Quaternion.identity, new Vector3(0.35f, 0.32f, 0.35f));
                    Spot(body, "Sorot", new Vector3(0f, 1.05f, 0.95f), Quaternion.Euler(14f, 0f, 0f), beam, _beamIntensity * 0.6f, 25f, 45f);
                }
                else
                {
                    if (_carModel != null)
                    {
                        Model(body, _carModel, v.Paint);
                    }
                    else
                    {
                        Part(body, "Bodi", _cube, paintMat, new Vector3(0f, 0.65f, 0f), Quaternion.identity, new Vector3(1.75f, 0.75f, 4.3f));
                        Part(body, "Kabin", _cube, paintMat, new Vector3(0f, 1.3f, -0.2f), Quaternion.identity, new Vector3(1.6f, 0.6f, 2.4f));
                        Part(body, "KacaDepan", _cube, glass, new Vector3(0f, 1.28f, 1.02f), Quaternion.Euler(-30f, 0f, 0f), new Vector3(1.5f, 0.5f, 0.12f));
                    }

                    for (int s = -1; s <= 1; s += 2)
                    {
                        if (_carModel == null)
                        {
                            Part(body, "Roda", _cylinder, tyre, new Vector3(s * 0.82f, 0.32f, 1.4f), wheelTurn, new Vector3(0.64f, 0.1f, 0.64f));
                            Part(body, "Roda", _cylinder, tyre, new Vector3(s * 0.82f, 0.32f, -1.4f), wheelTurn, new Vector3(0.64f, 0.1f, 0.64f));
                        }

                        Part(body, "Lampu", _cube, headlight, new Vector3(s * 0.65f, 0.75f, 2.16f), Quaternion.identity, new Vector3(0.3f, 0.12f, 0.04f));
                        Part(body, "LampuBelakang", _cube, tail, new Vector3(s * 0.68f, 0.8f, -2.16f), Quaternion.identity, new Vector3(0.25f, 0.1f, 0.04f));
                        Spot(body, "Sorot", new Vector3(s * 0.65f, 0.75f, 2.2f), Quaternion.Euler(10f, 0f, 0f), beam, _beamIntensity, 30f, 40f);
                    }
                }

                _vehicles.Add(root);
            }

            SetTrafficTime(0f);
        }

        // ------------------------------------------------------------------ helpers

        private Material Lit(Color color, float smoothness, float metallic = 0f)
        {
            var m = new Material(_litTemplate) { name = "Jalan_" + _made.Count };
            m.mainTexture = null;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            _made.Add(m);
            return m;
        }

        private Material Glow(Color color, Color emission)
        {
            var m = new Material(_glowTemplate) { name = "JalanGlow_" + _made.Count };
            m.mainTexture = null;
            m.SetColor("_BaseColor", color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            _made.Add(m);
            return m;
        }

        private void Box(Material m, Vector3 center, Vector3 size) => Shape(_cube, m, center, Quaternion.identity, size);

        /// <summary>Queues a static shape; <see cref="Flush"/> merges the queue into one mesh per material and chunk.</summary>
        private void Shape(Mesh mesh, Material m, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            int chunk = Mathf.FloorToInt((position.z + _behind) / Chunk);
            if (!_batches.TryGetValue((m, chunk), out List<CombineInstance> list))
            {
                list = new List<CombineInstance>();
                _batches.Add((m, chunk), list);
            }

            list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position, rotation, scale) });
        }

        private void Flush()
        {
            foreach (KeyValuePair<(Material, int), List<CombineInstance>> batch in _batches)
            {
                var mesh = new Mesh { name = "Jalan_" + batch.Key.Item1.name + "_" + batch.Key.Item2, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(batch.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                _made.Add(mesh);
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(_root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = batch.Key.Item1;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _batches.Clear();
        }

        /// <summary>
        /// A painted vehicle model under the body, turned so its front is +Z like the grey-box parts and
        /// tinted by the vehicle's paint (the oncoming scooter must not look like Bauica's own).
        /// </summary>
        private void Model(Transform body, GameObject model, Color paint)
        {
            GameObject go = Instantiate(model, body, false);
            go.name = "Model";
            go.transform.localRotation = Quaternion.Euler(0f, _modelYaw, 0f) * model.transform.localRotation;
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].HasProperty("_BaseColor")) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor("_BaseColor", slots[i].GetColor("_BaseColor") * paint);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        private static void Part(Transform parent, string name, Mesh mesh, Material m, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Light Spot(Transform parent, string name, Vector3 position, Quaternion rotation, Color color,
            float intensity, float range, float angle)
        {
            var go = new GameObject(name, typeof(Light));
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            var l = go.GetComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.5f;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Mesh Primitive(PrimitiveType type)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.SetActive(false);
            Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
            return mesh;
        }
    }
}
