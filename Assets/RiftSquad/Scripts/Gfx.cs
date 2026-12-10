// 裂隙小队 · 图形基础：材质库、程序贴图（含法线贴图）、倒角方块网格
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    // ================= 材质 =================
    public static class Mats
    {
        static Material litBase, litBaseN; static Shader fxShader;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Material LitBase(bool normal)
        {
            if (normal && litBaseN != null) return litBaseN;
            if (!normal && litBase != null) return litBase;
            var m = Resources.Load<Material>(normal ? "RiftLitN" : "RiftLit");
            if (m == null) m = Resources.Load<Material>("RiftLit");
            if (m == null)
            {
                var sh = Shader.Find("Standard");
                if (sh == null) sh = Shader.Find("Diffuse");
                m = new Material(sh);
            }
            if (normal) litBaseN = m; else litBase = m;
            return m;
        }
        public static Shader FxShader
        {
            get
            {
                if (fxShader == null) fxShader = Resources.Load<Shader>("Shaders/RiftFx");
                if (fxShader == null) fxShader = Shader.Find("Sprites/Default");
                return fxShader;
            }
        }
        public static bool IsFx(Material m) { return m != null && m.shader == FxShader; }

        public static Material Lit(Color c, Color emission, float ei = 0.6f, float metal = 0.2f, float smooth = 0.4f, bool shared = true)
        {
            string key = "L" + c + emission + ei + metal + smooth;
            Material m;
            if (shared && cache.TryGetValue(key, out m)) return m;
            m = new Material(LitBase(false));
            Setup(m, c, metal, smooth);
            SetEmission(m, emission * ei);
            if (shared) cache[key] = m;
            return m;
        }

        // 带贴图（反照率 + 法线）的表面材质
        public static Material Surf(string key, Color c, Texture2D albedo, Texture2D normal, float metal, float smooth, Color emission, Texture2D emisTex = null, float bump = 1)
        {
            Material m;
            if (key != null && cache.TryGetValue(key, out m)) return m;
            m = new Material(LitBase(normal != null));
            Setup(m, c, metal, smooth);
            if (albedo != null) m.mainTexture = albedo;
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            if (emisTex != null) m.SetTexture("_EmissionMap", emisTex);
            SetEmission(m, emission);
            if (key != null) cache[key] = m;
            return m;
        }

        static void Setup(Material m, Color c, float metal, float smooth)
        {
            m.color = c;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        }

        public static void SetEmission(Material m, Color e)
        {
            if (!m.HasProperty("_EmissionColor")) return;
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", e);
        }

        // 不受光照的发光材质。alpha = 1 → 不透明霓虹；alpha < 1 → 叠加发光（颜色很暗时用半透明）
        public static Material Glow(Color c, float alpha = 1, bool shared = true, float hdr = -1)
        {
            if (hdr < 0) hdr = alpha >= 1 ? 2.2f : 1.0f;
            c.a = alpha;
            string key = "G" + c + hdr;
            Material m;
            if (shared && cache.TryGetValue(key, out m)) return m;
            m = new Material(FxShader);
            float lum = c.r * 0.3f + c.g * 0.5f + c.b * 0.2f;
            if (alpha >= 1)
            {
                m.SetFloat("_Src", 1); m.SetFloat("_Dst", 0); m.SetFloat("_ZW", 1); m.SetFloat("_FogCol", 1); m.SetFloat("_Cull", 2);
                m.renderQueue = 2000;
            }
            else if (lum < 0.12f)
            {
                m.SetFloat("_Src", 5); m.SetFloat("_Dst", 10); hdr = 1; m.SetFloat("_FogCol", 1);
            }
            else c.a = alpha * 0.65f; // 叠加发光在暗场景里很亮，压低一些
            m.color = new Color(c.r * hdr, c.g * hdr, c.b * hdr, c.a);
            if (shared) cache[key] = m;
            return m;
        }

        // 粒子/特效材质：additive=true 为叠加发光，否则为半透明（烟雾）
        public static Material Particle(Texture2D tex, bool additive, string key)
        {
            Material m;
            if (key != null && cache.TryGetValue(key, out m)) return m;
            m = new Material(FxShader) { mainTexture = tex };
            m.SetFloat("_Src", 5); m.SetFloat("_Dst", additive ? 1 : 10);
            m.SetFloat("_FogCol", additive ? 0 : 1);
            m.color = Color.white;
            if (key != null) cache[key] = m;
            return m;
        }

        // 设置 Fx 材质颜色（保留 HDR 亮度）
        public static void SetFxColor(Material m, Color c, float alpha, float hdr = 1.6f)
        {
            m.color = new Color(c.r * hdr, c.g * hdr, c.b * hdr, alpha);
        }
    }

    // ================= 程序贴图 =================
    public static class Tex
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967295f;
            }
        }
        static float VNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int ax = ((x0 % period) + period) % period, ay = ((y0 % period) + period) % period;
            int bx = (ax + 1) % period, by = (ay + 1) % period;
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        // 可平铺的分形噪声：u, v ∈ [0,1)
        public static float Fbm(float u, float v, int basePeriod, int seed, int oct = 4)
        {
            float s = 0, a = 0.5f, norm = 0; int p = basePeriod;
            for (int i = 0; i < oct; i++) { s += a * VNoise(u * p, v * p, p, seed + i * 31); norm += a; a *= 0.5f; p *= 2; }
            return s / norm;
        }

        static Texture2D Make(int n, Color32[] px, bool linear, bool mips = true, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, mips, linear) { wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px); t.Apply(mips, true);
            return t;
        }
        static Texture2D NormalFromHeight(float[] h, int n, float strength)
        {
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float l = h[y * n + (x - 1 + n) % n], r = h[y * n + (x + 1) % n];
                    float d = h[((y - 1 + n) % n) * n + x], u = h[((y + 1) % n) * n + x];
                    var nv = new Vector3((l - r) * strength, (d - u) * strength, 1).normalized;
                    px[y * n + x] = new Color32((byte)((nv.x * 0.5f + 0.5f) * 255), (byte)((nv.y * 0.5f + 0.5f) * 255), (byte)((nv.z * 0.5f + 0.5f) * 255), 255);
                }
            return Make(n, px, true);
        }
        static Texture2D Gray(float[] v, int n)
        {
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) { byte b = (byte)(Mathf.Clamp01(v[i]) * 255); px[i] = new Color32(b, b, b, 255); }
            return Make(n, px, false);
        }
        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

        // 地板：2×2 块金属地砖（贴图覆盖 4m×4m）
        public static void Floor(out Texture2D albedo, out Texture2D normal)
        {
            Texture2D a, nm;
            if (cache.TryGetValue("floorA", out a) && cache.TryGetValue("floorN", out nm)) { albedo = a; normal = nm; return; }
            const int N = 512, T = 256;
            var col = new float[N * N]; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int tx = x / T, ty = y / T; float lx = x % T, ly = y % T;
                    float u = x / (float)N, v = y / (float)N;
                    float edge = Mathf.Min(Mathf.Min(lx, T - 1 - lx), Mathf.Min(ly, T - 1 - ly));
                    float tileVar = (Hash(tx, ty, 9) - 0.5f) * 0.08f;
                    float nse = Fbm(u, v, 8, 3) - 0.5f;
                    float fine = Fbm(u, v, 64, 5, 2) - 0.5f;
                    float c = 0.62f + tileVar + nse * 0.16f + fine * 0.06f;
                    float hh = 0.6f + fine * 0.03f;
                    int pat = (int)(Hash(tx, ty, 4) * 3);
                    if (pat == 1)
                    {
                        // 防滑凸纹
                        float gx = (lx + ly * 0.0f) % 16, gy = ly % 16;
                        bool bump = (Mathf.Abs(gx - 8) < 5 && Mathf.Abs(gy - 8) < 1.6f && ((int)(lx / 16) + (int)(ly / 16)) % 2 == 0) ||
                                    (Mathf.Abs(gx - 8) < 1.6f && Mathf.Abs(gy - 8) < 5 && ((int)(lx / 16) + (int)(ly / 16)) % 2 == 1);
                        if (bump && edge > 14) { hh += 0.12f; c += 0.06f; }
                    }
                    else if (pat == 2)
                    {
                        // 中间一道细分缝
                        if (Mathf.Abs(lx - T / 2) < 1.5f && edge > 10) { hh -= 0.2f; c -= 0.2f; }
                        if (edge > 10 && edge < 13) c += 0.04f;
                    }
                    // 边缘倒角 + 缝
                    if (edge < 3) { hh = 0.1f; c = 0.12f; }
                    else if (edge < 9) { float k = (edge - 3) / 6f; hh = Mathf.Lerp(0.25f, hh, k); c *= Mathf.Lerp(0.7f, 1.08f, k); }
                    // 角落螺栓
                    float bx = Mathf.Min(lx, T - 1 - lx) - 16, by2 = Mathf.Min(ly, T - 1 - ly) - 16;
                    float bd = Mathf.Sqrt(bx * bx + by2 * by2);
                    if (bd < 5) { hh = 0.8f + (5 - bd) * 0.03f; c = 0.75f; }
                    else if (bd < 6.5f) { hh = 0.4f; c *= 0.6f; }
                    // 划痕
                    float sc = Fbm(u * 3 + v * 0.2f, v * 0.3f, 32, 11, 2);
                    if (sc > 0.72f) c += 0.08f;
                    // 污渍（缝隙附近更脏）
                    float dirt = Fbm(u, v, 4, 21, 3);
                    c *= Mathf.Lerp(0.75f, 1, Smooth(0, 40, edge) * 0.5f + dirt * 0.5f);
                    col[y * N + x] = c; h[y * N + x] = hh;
                }
            albedo = Gray(col, N); normal = NormalFromHeight(h, N, 6);
            cache["floorA"] = albedo; cache["floorN"] = normal;
        }

        // 墙面：竖向面板 + 横缝 + 铆钉 + 通风格栅（贴图覆盖 4m×4m）
        public static void Wall(out Texture2D albedo, out Texture2D normal)
        {
            Texture2D a, nm;
            if (cache.TryGetValue("wallA", out a) && cache.TryGetValue("wallN", out nm)) { albedo = a; normal = nm; return; }
            const int N = 512, PW = 128, PH = 256;
            var col = new float[N * N]; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int px = x / PW, py = y / PH; float lx = x % PW, ly = y % PH;
                    float u = x / (float)N, v = y / (float)N;
                    float edge = Mathf.Min(Mathf.Min(lx, PW - 1 - lx), Mathf.Min(ly, PH - 1 - ly));
                    float c = 0.6f + (Hash(px, py, 2) - 0.5f) * 0.1f + (Fbm(u, v, 8, 7) - 0.5f) * 0.18f;
                    float hh = 0.6f;
                    int pat = (int)(Hash(px, py, 6) * 4);
                    if (pat == 0 && edge > 12)
                    {
                        // 通风格栅
                        if (ly > 40 && ly < 120 && lx > 18 && lx < PW - 18) { float s = (ly % 8); hh = s < 4 ? 0.3f : 0.65f; c *= s < 4 ? 0.35f : 1.0f; }
                    }
                    else if (pat == 1 && edge > 12)
                    {
                        // 凸起内板
                        if (edge > 20) { hh = 0.72f; c += 0.05f; } else if (edge > 16) { hh = Mathf.Lerp(0.6f, 0.72f, (edge - 16) / 4); }
                    }
                    else if (pat == 2 && edge > 12)
                    {
                        // 横向加强筋
                        if ((ly % 32) < 4) { hh = 0.7f; c += 0.04f; }
                    }
                    if (edge < 2.5f) { hh = 0.05f; c = 0.1f; }
                    else if (edge < 7) { hh = Mathf.Lerp(0.3f, hh, (edge - 2.5f) / 4.5f); }
                    // 铆钉
                    if (edge > 5 && edge < 12)
                    {
                        float along = (lx < 12 || lx > PW - 13) ? ly : lx;
                        float m = along % 24 - 12, cross = edge - 8.5f;
                        float rd = Mathf.Sqrt(m * m + cross * cross);
                        if (rd < 2.6f) { hh = 0.85f; c = 0.8f; }
                    }
                    // 竖向流痕
                    float streak = Fbm(u * 1, v * 0.15f, 16, 13, 3);
                    c *= Mathf.Lerp(0.82f, 1.05f, streak);
                    col[y * N + x] = c; h[y * N + x] = hh;
                }
            albedo = Gray(col, N); normal = NormalFromHeight(h, N, 5);
            cache["wallA"] = albedo; cache["wallN"] = normal;
        }

        // 细金属（武器/角色/敌人）：拉丝 + 微细划痕 + 少量面板线（覆盖 1m）
        // 刀身拉丝钢：沿刀身长度方向（u）的细密拉丝 + 轻微斑驳
        public static void KnifeSteel(out Texture2D albedo, out Texture2D normal)
        {
            Texture2D a, nm;
            if (cache.TryGetValue("ksA", out a) && cache.TryGetValue("ksN", out nm)) { albedo = a; normal = nm; return; }
            const int N = 256;
            var col = new float[N * N]; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float br = Fbm(0.37f, v, 256, 31, 3), br2 = Fbm(0.71f + u * 0.0f, v, 64, 37, 2) * (0.6f + 0.8f * Fbm(u, v, 2, 39, 2));   // 只随 v 变化 → 沿 u 的拉丝，且可无缝平铺
                    float mot = Fbm(u, v, 4, 33, 3);
                    col[y * N + x] = 0.92f + (br - 0.5f) * 0.07f + (br2 - 0.5f) * 0.04f + (mot - 0.5f) * 0.05f;
                    h[y * N + x] = 0.5f + (br - 0.5f) * 0.05f + (br2 - 0.5f) * 0.02f;
                }
            albedo = Gray(col, N); normal = NormalFromHeight(h, N, 1.2f);
            cache["ksA"] = albedo; cache["ksN"] = normal;
        }

        // G10 / 橡胶防滑手柄：层叠波纹 + 细颗粒
        public static void G10(out Texture2D albedo, out Texture2D normal)
        {
            Texture2D a, nm;
            if (cache.TryGetValue("g10A", out a) && cache.TryGetValue("g10N", out nm)) { albedo = a; normal = nm; return; }
            const int N = 256;
            var col = new float[N * N]; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float warp = Fbm(u, v, 4, 41, 3);
                    float layer = Mathf.Sin((v * 9 + warp * 2.2f) * Mathf.PI * 2) * 0.5f + 0.5f;
                    float grain = Fbm(u, v, 64, 43, 2);
                    float peel = Fbm(u * 2, v * 2, 32, 47, 2);
                    col[y * N + x] = 0.72f + layer * 0.22f + (grain - 0.5f) * 0.12f;
                    h[y * N + x] = 0.5f + (peel - 0.5f) * 0.6f + (grain - 0.5f) * 0.35f + layer * 0.08f;
                }
            albedo = Gray(col, N); normal = NormalFromHeight(h, N, 3f);
            cache["g10A"] = albedo; cache["g10N"] = normal;
        }

        public static void Metal(out Texture2D albedo, out Texture2D normal)
        {
            Texture2D a, nm;
            if (cache.TryGetValue("metA", out a) && cache.TryGetValue("metN", out nm)) { albedo = a; normal = nm; return; }
            const int N = 256;
            var col = new float[N * N]; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float brushed = Fbm(u * 0.05f, v, 128, 17, 3);
                    float n = Fbm(u, v, 8, 19, 4);
                    float c = 0.78f + (brushed - 0.5f) * 0.12f + (n - 0.5f) * 0.15f;
                    float hh = 0.5f + (brushed - 0.5f) * 0.05f;
                    if (Fbm(u, v, 16, 23, 2) > 0.7f) c -= 0.06f;
                    if (Mathf.Abs((x % 128) - 64) > 62.5f) { hh = 0.3f; c *= 0.6f; }
                    col[y * N + x] = c; h[y * N + x] = hh;
                }
            albedo = Gray(col, N); normal = NormalFromHeight(h, N, 3);
            cache["metA"] = albedo; cache["metN"] = normal;
        }

        // 平台顶面：菱形花纹钢板
        public static void Plate(out Texture2D albedo, out Texture2D normal)
        {
            Texture2D a, nm;
            if (cache.TryGetValue("plA", out a) && cache.TryGetValue("plN", out nm)) { albedo = a; normal = nm; return; }
            const int N = 256;
            var col = new float[N * N]; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    int cx = x / 16, cy = y / 16; float lx = x % 16 - 8, ly = y % 16 - 8;
                    bool diag = (cx + cy) % 2 == 0;
                    float a1 = diag ? (lx + ly) : (lx - ly), a2 = diag ? (lx - ly) : (lx + ly);
                    bool ridge = Mathf.Abs(a1) < 1.6f && Mathf.Abs(a2) < 9;
                    float c = 0.7f + (Fbm(u, v, 4, 29) - 0.5f) * 0.25f;
                    float hh = ridge ? 0.75f : 0.5f;
                    if (ridge) c += 0.08f;
                    col[y * N + x] = c; h[y * N + x] = hh;
                }
            albedo = Gray(col, N); normal = NormalFromHeight(h, N, 4);
            cache["plA"] = albedo; cache["plN"] = normal;
        }

        // 警示条纹（彩色）
        public static Texture2D Hazard(Color c1)
        {
            string key = "hz" + c1;
            Texture2D t;
            if (cache.TryGetValue(key, out t)) return t;
            const int N = 128;
            var px = new Color32[N * N];
            var dark = new Color(0.08f, 0.08f, 0.09f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool s = ((x + y) / 32) % 2 == 0;
                    float n = Fbm(x / (float)N, y / (float)N, 8, 31) * 0.3f + 0.7f;
                    px[y * N + x] = (s ? c1 : dark) * n;
                    px[y * N + x].a = 255;
                }
            t = Make(N, px, false); cache[key] = t; return t;
        }

        // 远景大楼窗户（发光贴图）
        public static Texture2D Windows()
        {
            Texture2D t;
            if (cache.TryGetValue("win", out t)) return t;
            const int N = 256;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int wx = x / 8, wy = y / 12; float lx = x % 8, ly = y % 12;
                    bool win = lx > 1 && lx < 7 && ly > 2 && ly < 10;
                    float on = Hash(wx, wy, 41);
                    float b = win && on > 0.72f ? 0.4f + Hash(wx, wy, 43) * 0.6f : 0;
                    if (wy % 9 == 0) b = Mathf.Max(b, ly > 4 && ly < 7 ? 0.5f : 0); // 横向灯带
                    byte bb = (byte)(b * 255);
                    px[y * N + x] = new Color32(bb, bb, bb, 255);
                }
            t = Make(N, px, false); cache["win"] = t; return t;
        }

        // ---------- 特效贴图 ----------
        public static Texture2D Soft()
        {
            return Radial("soft", 64, d => Mathf.Pow(Mathf.Clamp01(1 - d), 2.2f));
        }
        public static Texture2D Dot()
        {
            return Radial("dot", 32, d => Smooth(1, 0.6f, d));
        }
        public static Texture2D Ring()
        {
            return Radial("ring", 128, d => Mathf.Exp(-Mathf.Pow((d - 0.82f) * 9, 2)) + Mathf.Exp(-Mathf.Pow((d - 0.82f) * 3, 2)) * 0.25f);
        }
        static Texture2D Radial(string key, int n, System.Func<float, float> f)
        {
            Texture2D t;
            if (cache.TryGetValue(key, out t)) return t;
            var px = new Color32[n * n];
            float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    byte a = (byte)(Mathf.Clamp01(f(d)) * 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            t = Make(n, px, false, true, TextureWrapMode.Clamp); cache[key] = t; return t;
        }
        // 枪口火焰：四角星 + 核心
        public static Texture2D Flash()
        {
            Texture2D t;
            if (cache.TryGetValue("flash", out t)) return t;
            const int n = 128; var px = new Color32[n * n]; float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 3)), 18) * Mathf.Clamp01(1 - d) * 1.2f;
                    float core = Mathf.Exp(-d * d * 18);
                    float glow = Mathf.Exp(-d * 4) * 0.4f;
                    float noise = 0.75f + Fbm(ang / (2 * Mathf.PI) + 0.5f, d * 0.5f, 8, 51, 2) * 0.5f;
                    float a = Mathf.Clamp01((rays * noise + core + glow));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t = Make(n, px, false, true, TextureWrapMode.Clamp); cache["flash"] = t; return t;
        }
        public static Texture2D Smoke()
        {
            Texture2D t;
            if (cache.TryGetValue("smoke", out t)) return t;
            const int n = 128; var px = new Color32[n * n]; float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float nz = Fbm(x / (float)n, y / (float)n, 4, 61, 4);
                    float a = Mathf.Clamp01((1 - d) * 1.6f) * Mathf.Clamp01(nz * 1.6f - 0.25f);
                    a *= a * (3 - 2 * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t = Make(n, px, false, true, TextureWrapMode.Clamp); cache["smoke"] = t; return t;
        }
        // 弹孔贴花
        public static Texture2D Hole()
        {
            Texture2D t;
            if (cache.TryGetValue("hole", out t)) return t;
            const int n = 64; var px = new Color32[n * n]; float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float crack = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 5 + Fbm(ang / 6.283f + 0.5f, 0, 8, 71, 2) * 4)), 30) * Mathf.Clamp01(1 - d * 1.1f);
                    float a = Mathf.Max(Smooth(0.42f, 0.18f, d), Smooth(0.85f, 0.2f, d) * 0.45f);
                    a = Mathf.Max(a, crack * 0.8f);
                    float v = d < 0.25f ? 0.0f : 0.1f;
                    byte b = (byte)(v * 255);
                    px[y * n + x] = new Color32(b, b, b, (byte)(Mathf.Clamp01(a) * 255));
                }
            t = Make(n, px, false, true, TextureWrapMode.Clamp); cache["hole"] = t; return t;
        }
    }

    // ================= 网格 =================
    public static class MeshGen
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        // 倒角方块：尺寸为实际米数，UV 按米平铺（uvPerMeter）
        public static Mesh BevelBox(float w, float h, float d, float b, float uvPerMeter = 1)
        {
            float mn = Mathf.Min(w, Mathf.Min(h, d));
            b = Mathf.Clamp(b, 0, mn * 0.45f);
            string key = w.ToString("0.###") + "," + h.ToString("0.###") + "," + d.ToString("0.###") + "," + b.ToString("0.###") + "," + uvPerMeter.ToString("0.##");
            Mesh m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var H = new Vector3(w / 2, h / 2, d / 2);
            System.Action<Vector3[]> poly = pts =>
            {
                var nrm = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
                var cen = Vector3.zero; foreach (var p in pts) cen += p; cen /= pts.Length;
                if (Vector3.Dot(nrm, cen) < 0) System.Array.Reverse(pts);
                nrm = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]).normalized;
                if (nrm.sqrMagnitude < 0.5f) return;
                int ax = Mathf.Abs(nrm.x) > Mathf.Abs(nrm.y) ? (Mathf.Abs(nrm.x) > Mathf.Abs(nrm.z) ? 0 : 2) : (Mathf.Abs(nrm.y) > Mathf.Abs(nrm.z) ? 1 : 2);
                int i0 = v.Count;
                foreach (var p in pts)
                {
                    v.Add(p); n.Add(nrm);
                    Vector2 q = ax == 0 ? new Vector2(p.z * Mathf.Sign(nrm.x), p.y) : ax == 1 ? new Vector2(p.x, p.z * Mathf.Sign(nrm.y)) : new Vector2(-p.x * Mathf.Sign(nrm.z), p.y);
                    uv.Add((q + new Vector2(50, 50)) * uvPerMeter);
                }
                for (int k = 1; k < pts.Length - 1; k++) { tri.Add(i0); tri.Add(i0 + k); tri.Add(i0 + k + 1); }
            };
            // 6 个面
            for (int ax = 0; ax < 3; ax++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                    var pts = new Vector3[4];
                    for (int k = 0; k < 4; k++)
                    {
                        var p = Vector3.zero;
                        p[ax] = s * H[ax];
                        p[a1] = (k == 0 || k == 3 ? -1 : 1) * (H[a1] - b);
                        p[a2] = (k < 2 ? -1 : 1) * (H[a2] - b);
                        pts[k] = p;
                    }
                    poly(pts);
                }
            if (b > 0.0001f)
            {
                // 12 条倒角边
                for (int k = 0; k < 3; k++)
                {
                    int i = (k + 1) % 3, j = (k + 2) % 3;
                    for (int si = -1; si <= 1; si += 2)
                        for (int sj = -1; sj <= 1; sj += 2)
                        {
                            var pts = new Vector3[4];
                            for (int e = 0; e < 4; e++)
                            {
                                var p = Vector3.zero;
                                bool first = e < 2;
                                p[i] = si * (first ? H[i] : H[i] - b);
                                p[j] = sj * (first ? H[j] - b : H[j]);
                                p[k] = ((e == 0 || e == 3) ? -1 : 1) * (H[k] - b);
                                pts[e] = p;
                            }
                            poly(pts);
                        }
                }
                // 8 个角
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            poly(new[] {
                                new Vector3(sx * H.x, sy * (H.y - b), sz * (H.z - b)),
                                new Vector3(sx * (H.x - b), sy * H.y, sz * (H.z - b)),
                                new Vector3(sx * (H.x - b), sy * (H.y - b), sz * H.z) });
            }
            m = new Mesh { name = "bevel" + key };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            cache[key] = m;
            return m;
        }

        // 一个面朝 +Z 的四边形（贴花/广告牌用）
        static Mesh quad;
        public static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "riftQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateBounds();
            return quad;
        }

        public static void FixWinding(List<Vector3> v, List<Vector3> n, List<int> tri)
        {
            for (int i = 0; i < tri.Count; i += 3)
            {
                var a = v[tri[i]]; var b = v[tri[i + 1]]; var c = v[tri[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n[tri[i]]) < 0) { int s = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = s; }
            }
        }

        // 圆柱/棱柱（sides 边，可做六棱柱、圆管），中心在原点，高度沿 Y
        public static Mesh Prism(int sides, float r, float h, float topScale = 1, bool caps = true)
        {
            string key = "pr" + sides + "," + r.ToString("0.###") + "," + h.ToString("0.###") + "," + topScale.ToString("0.##") + caps;
            Mesh m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var b0 = new Vector3(Mathf.Cos(a0) * r, -h / 2, Mathf.Sin(a0) * r);
                var b1 = new Vector3(Mathf.Cos(a1) * r, -h / 2, Mathf.Sin(a1) * r);
                var t0 = new Vector3(Mathf.Cos(a0) * r * topScale, h / 2, Mathf.Sin(a0) * r * topScale);
                var t1 = new Vector3(Mathf.Cos(a1) * r * topScale, h / 2, Mathf.Sin(a1) * r * topScale);
                var nr = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                if (Vector3.Dot(nr, b0 + b1) < 0) nr = -nr;
                int k = v.Count;
                v.Add(b0); v.Add(b1); v.Add(t1); v.Add(t0);
                for (int q = 0; q < 4; q++) n.Add(nr);
                float u0 = i / (float)sides * r * 6.28f, u1 = (i + 1) / (float)sides * r * 6.28f;
                uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u1, h)); uv.Add(new Vector2(u0, h));
                tri.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                if (caps)
                {
                    int c = v.Count;
                    v.Add(new Vector3(0, h / 2, 0)); v.Add(t1); v.Add(t0);
                    n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up);
                    uv.Add(Vector2.zero); uv.Add(new Vector2(t1.x, t1.z)); uv.Add(new Vector2(t0.x, t0.z));
                    tri.AddRange(new[] { c, c + 1, c + 2 });
                    c = v.Count;
                    v.Add(new Vector3(0, -h / 2, 0)); v.Add(b0); v.Add(b1);
                    n.Add(Vector3.down); n.Add(Vector3.down); n.Add(Vector3.down);
                    uv.Add(Vector2.zero); uv.Add(new Vector2(b0.x, b0.z)); uv.Add(new Vector2(b1.x, b1.z));
                    tri.AddRange(new[] { c, c + 1, c + 2 });
                }
            }
            FixWinding(v, n, tri);
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            cache[key] = m; return m;
        }
    }
}
