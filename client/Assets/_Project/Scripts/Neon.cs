using System.Collections.Generic;
using NeonShift.Core;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>Palette/themes, colour-blind glyphs, shared materials and procedural meshes.</summary>
    public static class Neon
    {
        // ---------- themes ----------
        public static bool Ramadan => Settings.Theme == 1;
        static int T => Mathf.Clamp(Settings.Theme, 0, 3);
        //                                         Neon        Ramadan     Sunset      Emerald
        static readonly string[] BgHex      = { "#0b0620", "#06182b", "#1c0714", "#03140f" };
        static readonly string[] CyanHex    = { "#29f3ff", "#2ee6c5", "#ffb347", "#3dffb0" };
        static readonly string[] MagentaHex = { "#ff3df2", "#ffcc4d", "#ff4f7b", "#c6ff3d" };
        static readonly string[] VioletHex  = { "#7a5cff", "#3d7bd9", "#c2477a", "#1f9e74" };
        static readonly string[] FloorHex   = { "#160b3a", "#0b2540", "#2e0c1f", "#062a1f" };
        static readonly string[] StarsHex   = { "#b9a8ff", "#ffe9b0", "#ffc9a8", "#b0ffd9" };
        static readonly string[] AmbientHex = { "#3b2f7a", "#24425e", "#5e2a3b", "#1f4f3d" };
        public static readonly string[] ThemeKeys = { "themeNeon", "themeRamadan", "themeSunset", "themeEmerald" };
        public static Color Bg => Hex(BgHex[T]);
        public static Color Cyan => Hex(CyanHex[T]);
        public static Color Magenta => Hex(MagentaHex[T]);
        public static Color Yellow => Hex("#ffe23d");
        public static Color Violet => Hex(VioletHex[T]);
        public static Color Floor => Hex(FloorHex[T]);
        public static Color Stars => Hex(StarsHex[T]);
        public static Color Ambient => Hex(AmbientHex[T]);

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        public static Color Of(Chroma raw)
        {
            if (raw == Chroma.Mirror) return Hex("#e8f6ff");
            switch (ChromaRules.Base(raw))
            {
                case Chroma.Red: return Hex("#ff2d55");
                case Chroma.Green: return Hex("#39ff6a");
                case Chroma.Blue: return Hex("#2d7bff");
                case Chroma.Yellow: return Hex("#ffe23d");
                case Chroma.Magenta: return Hex("#ff3df2");
                case Chroma.Cyan: return Hex("#29f3ff");
                case Chroma.White: return Color.white;
                case Chroma.Static: return Hex("#5a5470");
                case Chroma.Prism: return Hex("#c9b8ff");
                default: return Color.black;
            }
        }

        // ---------- glyphs (colour-blind shapes + special block icons) ----------
        public enum Glyph { None, Triangle, Circle, Square, Diamond, Cross, Plus, Star, Ring, Bars, Bomb, Mirror }

        public static Glyph GlyphOf(Chroma raw, bool colorBlind)
        {
            if (raw == Chroma.Mirror) return Glyph.Mirror;
            if (ChromaRules.IsBomb(raw)) return Glyph.Bomb;
            var c = ChromaRules.Base(raw);
            if (c == Chroma.Static) return Glyph.Bars;
            if (c == Chroma.Prism) return Glyph.Ring;
            if (!colorBlind) return Glyph.None;
            switch (c)
            {
                case Chroma.Red: return Glyph.Triangle;
                case Chroma.Green: return Glyph.Circle;
                case Chroma.Blue: return Glyph.Square;
                case Chroma.Yellow: return Glyph.Diamond;
                case Chroma.Magenta: return Glyph.Cross;
                case Chroma.Cyan: return Glyph.Plus;
                case Chroma.White: return Glyph.Star;
                default: return Glyph.None;
            }
        }

        static readonly Dictionary<Glyph, Texture2D> GlyphTex = new Dictionary<Glyph, Texture2D>();

        /// <summary>64px white tile with a darker symbol; multiplied by the block colour (and used as emission map).</summary>
        public static Texture2D GlyphTexture(Glyph g)
        {
            if (GlyphTex.TryGetValue(g, out var t)) return t;
            const int S = 64;
            t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + .5f) / S * 2 - 1, v = (y + .5f) / S * 2 - 1;
                float d = Sdf(g, u, v);                       // < 0 inside the symbol
                float ink = Mathf.Clamp01(.5f - d * S * .5f);
                float edge = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                float rim = Mathf.SmoothStep(.86f, .98f, edge) * .35f; // subtle bevel
                float val = Mathf.Lerp(1f, .28f, ink) * (1 - rim);
                t.SetPixel(x, y, new Color(val, val, val, 1));
            }
            t.Apply(true);
            return GlyphTex[g] = t;
        }

        static readonly Dictionary<Glyph, Texture2D> IconTex = new Dictionary<Glyph, Texture2D>();

        /// <summary>White symbol on transparent background — for UI icons (stars, queue glyphs).</summary>
        public static Texture2D Icon(Glyph g)
        {
            if (IconTex.TryGetValue(g, out var t)) return t;
            const int S = 64;
            t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + .5f) / S * 2 - 1, v = (y + .5f) / S * 2 - 1;
                float a = Mathf.Clamp01(.5f - Sdf(g, u * .8f, v * .8f) * S * .4f);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            t.Apply();
            return IconTex[g] = t;
        }

        /// <summary>Soft paint splat for emotes.</summary>
        public static Texture2D Splat(int seed)
        {
            const int S = 128;
            var r = new System.Random(seed);
            var blobs = new Vector3[9];
            for (int i = 0; i < blobs.Length; i++)
                blobs[i] = i == 0 ? new Vector3(0, 0, .45f) : new Vector3((float)r.NextDouble() * 1.4f - .7f, (float)r.NextDouble() * 1.4f - .7f, .06f + (float)r.NextDouble() * .16f);
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + .5f) / S * 2 - 1, v = (y + .5f) / S * 2 - 1, field = 0;
                foreach (var b in blobs) { float dx = u - b.x, dy = v - b.y; field += b.z * b.z / (dx * dx + dy * dy + 1e-4f); }
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (field - .9f) * 3f)));
            }
            t.Apply();
            return t;
        }

        static float Sdf(Glyph g, float x, float y)
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            switch (g)
            {
                case Glyph.Triangle: return Mathf.Max(-y - .38f, (ax * .866f + y * .5f) - .26f);
                case Glyph.Circle: return Mathf.Sqrt(x * x + y * y) - .34f;
                case Glyph.Square: return Mathf.Max(ax, ay) - .3f;
                case Glyph.Diamond: return (ax + ay) - .42f;
                case Glyph.Cross: return Mathf.Min(Mathf.Max(Mathf.Abs(x - y) * .707f - .08f, (ax + ay) * .5f - .32f), Mathf.Max(Mathf.Abs(x + y) * .707f - .08f, (ax + ay) * .5f - .32f));
                case Glyph.Plus: return Mathf.Min(Mathf.Max(ax - .1f, ay - .38f), Mathf.Max(ay - .1f, ax - .38f));
                case Glyph.Star:
                {
                    float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                    float k = Mathf.Cos(5 * a) * .12f + .28f;
                    return r - k;
                }
                case Glyph.Ring: return Mathf.Abs(Mathf.Sqrt(x * x + y * y) - .3f) - .07f;
                case Glyph.Bars: return Mathf.Max(Mathf.Abs(Mathf.Repeat(x + y + .2f, .4f) - .2f) - .07f, Mathf.Max(ax, ay) - .5f);
                case Glyph.Bomb:
                {
                    float body = Mathf.Sqrt(x * x + (y + .08f) * (y + .08f)) - .3f;
                    float fuse = Mathf.Max(Mathf.Abs(x - .18f - (y - .3f) * .6f) - .05f, Mathf.Abs(y - .36f) - .12f);
                    return Mathf.Min(body, fuse);
                }
                case Glyph.Mirror: return Mathf.Min(Mathf.Max(ax - .04f, ay - .4f), Mathf.Max(Mathf.Abs(x + .2f) + ay * .5f - .2f, -x - .4f));
                default: return 1f;
            }
        }

        // ---------- materials ----------
        static Material _lit, _unlit, _ghost;
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        public static Color StaticTint = Color.gray;

        static Material Base(ref Material m, string name)
        {
            if (m == null) m = Resources.Load<Material>("Materials/" + name);
            return m;
        }

        public static void ClearCache() { Mats.Clear(); }

        public static Material Block(Chroma raw)
        {
            bool cb = Settings.ColorBlind;
            var glyph = GlyphOf(raw, cb);
            var col = Of(raw);
            var baseC = ChromaRules.Base(raw);
            string key = $"{(int)raw}|{glyph}|{(baseC == Chroma.Static ? ColorUtility.ToHtmlStringRGB(StaticTint) : "")}";
            if (Mats.TryGetValue(key, out var m)) return m;
            m = new Material(Base(ref _lit, "NeonLit"));
            if (ChromaRules.IsIce(raw)) col = Color.Lerp(col, Color.white, .45f);
            m.SetColor("_BaseColor", col * 0.85f);
            float glow = baseC == Chroma.Static ? 0.35f : baseC == Chroma.White || baseC == Chroma.Prism ? 2.4f : 2.2f;
            var emis = baseC == Chroma.Static ? StaticTint * glow : col * glow;
            m.SetColor("_EmissionColor", emis);
            m.EnableKeyword("_EMISSION");
            if (glyph != Glyph.None)
            {
                var tex = GlyphTexture(glyph);
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_EmissionMap", tex);
            }
            return Mats[key] = m;
        }

        public static Material Unlit(Color c)
        {
            string key = "u" + c;
            if (Mats.TryGetValue(key, out var m)) return m;
            m = new Material(Base(ref _unlit, "NeonUnlit"));
            m.SetColor("_BaseColor", c);
            return Mats[key] = m;
        }

        public static Material Ghost() => new Material(Base(ref _ghost, "NeonGhost"));

        // ---------- meshes ----------
        public static Mesh EdgeCube(float s)
        {
            float h = s / 2;
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) == 0 ? -h : h, (i & 2) == 0 ? -h : h, (i & 4) == 0 ? -h : h);
            int[] e = { 0,1, 2,3, 4,5, 6,7, 0,2, 1,3, 4,6, 5,7, 0,4, 1,5, 2,6, 3,7 };
            var m = new Mesh { vertices = v };
            m.SetIndices(e, MeshTopology.Lines, 0);
            return m;
        }

        public static Mesh Grid(int n, float cell)
        {
            var v = new List<Vector3>();
            float half = n * cell / 2;
            for (int i = 0; i <= n; i++)
            {
                float p = -half + i * cell;
                v.Add(new Vector3(p, 0, -half)); v.Add(new Vector3(p, 0, half));
                v.Add(new Vector3(-half, 0, p)); v.Add(new Vector3(half, 0, p));
            }
            var m = new Mesh(); m.SetVertices(v);
            var idx = new int[v.Count]; for (int i = 0; i < idx.Length; i++) idx[i] = i;
            m.SetIndices(idx, MeshTopology.Lines, 0);
            return m;
        }

        public static Mesh Ring(float r, int seg, float y = 0)
        {
            var v = new Vector3[seg]; var idx = new int[seg * 2];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                idx[i * 2] = i; idx[i * 2 + 1] = (i + 1) % seg;
            }
            var m = new Mesh { vertices = v }; m.SetIndices(idx, MeshTopology.Lines, 0);
            return m;
        }

        public static Mesh StarField(int count, float radius, int seed)
        {
            // Each star is a tiny tetrahedron. (Point topology has no defined size on Metal:
            // iOS drew every star as a huge white square.)
            var r = new System.Random(seed);
            var v = new Vector3[count * 4]; var idx = new int[count * 12];
            Vector3[] corner = { new Vector3(1, 1, 1), new Vector3(1, -1, -1), new Vector3(-1, 1, -1), new Vector3(-1, -1, 1) };
            int[] faces = { 0, 1, 2, 0, 3, 1, 0, 2, 3, 1, 3, 2 };
            for (int i = 0; i < count; i++)
            {
                var c = new Vector3((float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f) * radius * 2;
                float s = .04f + .05f * (float)r.NextDouble();
                for (int k = 0; k < 4; k++) v[i * 4 + k] = c + corner[k] * s;
                for (int k = 0; k < 12; k++) idx[i * 12 + k] = i * 4 + faces[k];
            }
            var m = new Mesh { vertices = v };
            m.SetIndices(idx, MeshTopology.Triangles, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2);
            return m;
        }

        public static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Mesh _cube, _edge; static Material _ice;
        public static Mesh CubeMesh => _cube != null ? _cube : (_cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        public static Mesh EdgeMesh => _edge != null ? _edge : (_edge = EdgeCube(0.94f));

        /// <summary>A glowing block with outline (+ frosted shell for ice). Collider optional (for tapping).</summary>
        public static GameObject Block(Chroma c, Transform parent, float size = 0.9f, bool collider = false)
        {
            var go = MeshObject("Block", CubeMesh, Block(c), parent);
            go.transform.localScale = Vector3.one * size;
            if (collider) go.AddComponent<BoxCollider>();
            var edgeCol = ChromaRules.Base(c) == Chroma.Static ? StaticTint : Of(c);
            var edge = MeshObject("Edge", EdgeMesh, Unlit(Color.Lerp(edgeCol, Color.white, 0.25f) * 2.6f), go.transform);
            edge.transform.localScale = Vector3.one * (1f / 0.9f) * 0.98f;
            if (ChromaRules.IsIce(c))
            {
                if (_ice == null) { _ice = Ghost(); _ice.SetColor("_BaseColor", new Color(.75f, .95f, 1f, .35f)); }
                var shell = MeshObject("Ice", CubeMesh, _ice, go.transform);
                shell.transform.localScale = Vector3.one * 1.12f;
            }
            return go;
        }
    }
}
