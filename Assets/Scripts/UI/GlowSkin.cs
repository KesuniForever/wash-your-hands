using UnityEngine;

namespace WashYourHands.UI
{
    /// <summary>
    /// The soft white glow of the dialogue choices and the phone ("dreamy but thriller", Khelda, 28 Nov 2026;
    /// design/ux/ui-theme-refresh.md §5.2, §5.3). IMGUI has no effects, so the look is built from a few textures
    /// made once at runtime and never saved: a soft-edged box drawn 9-sliced, a ring, a soft disc and a
    /// water drop (the hand-washing motif).
    /// </summary>
    public static class GlowSkin
    {
        private const int GlowSize = 64;
        private const int GlowBorder = 24;
        private const int IconSize = 128;

        private static Texture2D s_glow;
        private static Texture2D s_ring;
        private static Texture2D s_disc;
        private static Texture2D s_drop;
        private static Texture2D s_crosshairRing;
        private static GUIStyle s_glowStyle;

        /// <summary>A white ring outline, anti-aliased (128 px).</summary>
        public static Texture2D Ring => s_ring != null ? s_ring : s_ring = Make(IconSize, (x, y) => RingAlpha(x, y));

        /// <summary>
        /// The crosshair's ring over something usable (Khelda's playtest no. 9): thicker than <see cref="Ring"/>, so it
        /// still reads about 2 px wide when drawn 22 px across (128 px).
        /// </summary>
        public static Texture2D CrosshairRing => s_crosshairRing != null ? s_crosshairRing : s_crosshairRing = Make(IconSize, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * IconSize;
            const float outer = IconSize * 0.47f, inner = IconSize * 0.36f;
            return Mathf.Clamp01(Mathf.Min(outer - d, d - inner) + 0.5f);
        });

        /// <summary>A filled white disc with a soft edge (128 px).</summary>
        public static Texture2D Disc => s_disc != null ? s_disc : s_disc = Make(IconSize, (x, y) => Mathf.Clamp01((0.47f - Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f))) * IconSize * 0.7f));

        /// <summary>The outline of a white water drop, tip up (128 px).</summary>
        public static Texture2D Drop => s_drop != null ? s_drop : s_drop = Make(IconSize, (x, y) =>
        {
            // Inside the drop but not inside a smaller copy of it (scaled about the belly centre): a thin outline.
            const float inner = 1.22f, cx = 0.5f, cy = 0.5f;
            return DropAlpha(x, y) > 0f && DropAlpha(cx + (x - cx) * inner, cy + (y - cy) * inner) <= 0f ? 1f : 0f;
        });

        /// <summary>
        /// Draws a soft glow around <paramref name="rect"/>: full <paramref name="color"/> inside, fading out over
        /// 24 px past its edges. Tinted by <paramref name="color"/>; restores GUI.color to white. Repaint only.
        /// </summary>
        public static void DrawGlow(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            s_glowStyle ??= new GUIStyle { normal = { background = Glow }, border = new RectOffset(GlowBorder, GlowBorder, GlowBorder, GlowBorder) };
            GUI.color = UiColor.Fix(color);
            s_glowStyle.Draw(new Rect(rect.x - GlowBorder, rect.y - GlowBorder, rect.width + GlowBorder * 2, rect.height + GlowBorder * 2), false, false, false, false);
            GUI.color = Color.white;
        }

        /// <summary>
        /// Draws the part of a circle (centre <paramref name="cx"/>, <paramref name="cy"/>, radius <paramref name="r"/>)
        /// still left of a timer: <paramref name="left"/> of the full turn, ending at the top, so it empties clockwise.
        /// Made of small discs <paramref name="dot"/> px wide. Restores GUI.color to white.
        /// </summary>
        public static void DrawArc(float cx, float cy, float r, float left, Color color, float dot)
        {
            const int steps = 120;
            int count = Mathf.RoundToInt(Mathf.Clamp01(left) * steps);
            float spent = 1f - Mathf.Clamp01(left);
            GUI.color = UiColor.Fix(color);
            for (int j = 0; j < count; j++)
            {
                float angle = (-90f + 360f * (spent + j / (float)steps)) * Mathf.Deg2Rad;
                float x = cx + Mathf.Cos(angle) * r;
                float y = cy + Mathf.Sin(angle) * r;
                GUI.DrawTexture(new Rect(x - dot * 0.5f, y - dot * 0.5f, dot, dot), Disc);
            }

            GUI.color = Color.white;
        }

        /// <summary>Draws a 1-line outline of <paramref name="rect"/>, <paramref name="t"/> px thick, in GUI.color.</summary>
        public static void DrawOutline(Rect rect, float t)
        {
            Texture2D px = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, t), px);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - t, rect.width, t), px);
            GUI.DrawTexture(new Rect(rect.x, rect.y, t, rect.height), px);
            GUI.DrawTexture(new Rect(rect.xMax - t, rect.y, t, rect.height), px);
        }

        /// <summary>Draws a small bracket at each corner of <paramref name="rect"/>: arms <paramref name="len"/> px long, <paramref name="t"/> px thick, in GUI.color.</summary>
        public static void DrawCorners(Rect rect, float len, float t)
        {
            float o = t * 0.5f;
            DrawCorner(rect.x - o, rect.y - o, rect.center, len, t);
            DrawCorner(rect.xMax + o, rect.y - o, rect.center, len, t);
            DrawCorner(rect.x - o, rect.yMax + o, rect.center, len, t);
            DrawCorner(rect.xMax + o, rect.yMax + o, rect.center, len, t);
        }

        /// <summary>One bracket of <see cref="DrawCorners"/>: two arms from the corner point (<paramref name="x"/>, <paramref name="y"/>) towards <paramref name="centre"/>.</summary>
        private static void DrawCorner(float x, float y, Vector2 centre, float len, float t)
        {
            Texture2D px = Texture2D.whiteTexture;
            bool left = x < centre.x, top = y < centre.y;
            GUI.DrawTexture(new Rect(left ? x : x - len, top ? y : y - t, len, t), px);
            GUI.DrawTexture(new Rect(left ? x : x - t, top ? y : y - len, t, len), px);
        }

        /// <summary>
        /// Draws a rounded rectangle in <paramref name="color"/>: filled, or only its edge when
        /// <paramref name="outline"/> is above 0 (that many pixels thick). The corner radius is in screen pixels,
        /// snapped down to a small shared set (<see cref="TextureBuckets.Radius"/>) so screen sizes reuse the same
        /// textures; each is made once and drawn 9-sliced. Repaint only; restores GUI.color to white.
        /// </summary>
        public static void DrawRounded(Rect rect, float radius, Color color, float outline = 0f)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f) return;
            int r = TextureBuckets.Radius(Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f - 1f));
            int t = outline > 0f ? Mathf.Max(1, Mathf.RoundToInt(outline)) : 0;
            GUI.color = UiColor.Fix(color);
            if (r < 1 && t == 0)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            else
            {
                r = Mathf.Max(r, 1);
                int id = r * 1000 + t;
                if (!s_rounded.TryGetValue(id, out GUIStyle style))
                {
                    int size = r * 2 + 3;
                    Texture2D tex = Make(size, (x, y) => RoundedAlpha(x * size, y * size, size, r, t));
                    style = new GUIStyle { normal = { background = tex }, border = new RectOffset(r + 1, r + 1, r + 1, r + 1) };
                    s_rounded[id] = style;
                }

                style.Draw(rect, false, false, false, false);
            }

            GUI.color = Color.white;
        }

        /// <summary>A white "back" chevron pointing left, thin strokes (64 px).</summary>
        public static Texture2D Chevron => s_chevron != null ? s_chevron : s_chevron = Make(64, (x, y) =>
        {
            var p = new Vector2(x, y);
            float d = Mathf.Min(SegmentDistance(p, new Vector2(0.66f, 0.12f), new Vector2(0.3f, 0.5f)), SegmentDistance(p, new Vector2(0.3f, 0.5f), new Vector2(0.66f, 0.88f)));
            return Mathf.Clamp01((0.075f - d) * 64f + 0.5f);
        });

        /// <summary>A white "send" arrow pointing right (64 px).</summary>
        public static Texture2D SendArrow => s_send != null ? s_send : s_send = Make(64, (x, y) =>
        {
            // A triangle with a notch at the back, like a paper plane seen from above.
            var a = new Vector2(0.2f, 0.18f);
            var b = new Vector2(0.86f, 0.5f);
            var c = new Vector2(0.2f, 0.82f);
            var notch = new Vector2(0.34f, 0.5f);
            var p = new Vector2(x, y);
            // Both triangles wind counter-clockwise (texture y up), so a point inside is left of every edge.
            bool inTriangle = Cross(a, b, p) >= 0f && Cross(b, c, p) >= 0f && Cross(c, a, p) >= 0f;
            bool inNotch = Cross(a, notch, p) >= 0f && Cross(notch, c, p) >= 0f && Cross(c, a, p) >= 0f;
            return inTriangle && !inNotch ? 1f : 0f;
        });

        private static readonly System.Collections.Generic.Dictionary<int, GUIStyle> s_rounded = new System.Collections.Generic.Dictionary<int, GUIStyle>();
        private static Texture2D s_chevron;
        private static Texture2D s_send;

        private static float Cross(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Coverage of a rounded square <paramref name="size"/> px wide with corner radius <paramref name="r"/>; with <paramref name="t"/> above 0, only a band that thick along the edge.</summary>
        private static float RoundedAlpha(float px, float py, int size, int r, int t)
        {
            float c = size * 0.5f;
            float qx = Mathf.Abs(px - c) - (c - r);
            float qy = Mathf.Abs(py - c) - (c - r);
            float distance = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
            float fill = Mathf.Clamp01(0.5f - distance);
            return t <= 0 ? fill : fill * Mathf.Clamp01(distance + t + 0.5f);
        }

        private static Texture2D Glow => s_glow != null ? s_glow : s_glow = Make(GlowSize, (x, y) =>
        {
            // Distance outside the inner box (the 9-slice centre), in texture pixels, through a gaussian falloff.
            float px = x * GlowSize, py = y * GlowSize;
            float dx = Mathf.Max(GlowBorder - px, 0f, px - (GlowSize - GlowBorder));
            float dy = Mathf.Max(GlowBorder - py, 0f, py - (GlowSize - GlowBorder));
            float d = Mathf.Sqrt(dx * dx + dy * dy) / GlowBorder;
            return Mathf.Exp(-d * d * 4.5f);
        });

        private static float RingAlpha(float x, float y)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * IconSize;
            float half = 1.6f;
            float mid = IconSize * 0.5f - 3f;
            return Mathf.Clamp01(half + 0.5f - Mathf.Abs(d - mid));
        }

        private static float DropAlpha(float x, float y)
        {
            // Image coordinates, y down: a round belly low in the square, a pointed tip at the top.
            var p = new Vector2(x, 1f - y);
            var c = new Vector2(0.5f, 0.62f);
            const float r = 0.26f;
            var tip = new Vector2(0.5f, 0.1f);
            if (Vector2.Distance(p, c) <= r) return 1f;
            Vector2 axis = c - tip;
            float half = Mathf.Asin(r / axis.magnitude);
            Vector2 toP = p - tip;
            if (toP.sqrMagnitude < 1e-8f || p.y > c.y) return 0f;
            return Vector2.Angle(axis, toP) * Mathf.Deg2Rad <= half ? 1f : 0f;
        }

        /// <summary>
        /// Makes the fixed textures (ring, disc, drop, glow, chevron, send arrow) now, at scene start, so the first
        /// ring or phone does not stall while they are baked (a timed ring's clock is already running then).
        /// </summary>
        public static void Warm()
        {
            _ = Ring;
            _ = CrosshairRing;
            _ = Disc;
            _ = Drop;
            _ = Glow;
            _ = Chevron;
            _ = SendArrow;
        }

        /// <summary>
        /// Destroys every texture made here and forgets them. Runs when the app quits, which in the Editor is when
        /// Play stops: the textures are DontSave, so nothing else frees them and each Play would leave a set behind.
        /// </summary>
        private static void DestroyAll()
        {
            Application.quitting -= DestroyAll;
            s_hooked = false;
            foreach (Texture2D tex in new[] { s_glow, s_ring, s_disc, s_drop, s_chevron, s_send }) Discard(tex);
            foreach (GUIStyle style in s_rounded.Values) Discard(style.normal.background);
            s_rounded.Clear();
            s_glow = s_ring = s_disc = s_drop = s_chevron = s_send = null;
            s_glowStyle = null;
        }

        private static void Discard(Texture2D tex)
        {
            if (tex != null) Object.DestroyImmediate(tex);
        }

        private static bool s_hooked;

        private static Texture2D Make(int size, System.Func<float, float, float> alpha)
        {
            if (!s_hooked)
            {
                Application.quitting += DestroyAll;
                s_hooked = true;
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[size * size];
            const int ss = 3; // supersampling per axis for clean edges
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    float sum = 0f;
                    for (int sj = 0; sj < ss; sj++)
                    {
                        for (int si = 0; si < ss; si++)
                            sum += alpha((i + (si + 0.5f) / ss) / size, (j + (sj + 0.5f) / ss) / size);
                    }

                    pixels[j * size + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(sum / (ss * ss)) * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
