// 裂隙小队 · 9 把刀的模型（全部用 KnifeMesh 的放样 / 车削 / 圆润贴片 / 倒角挤出生成）。
// 比例按真实刀具：刀背厚 4~5 mm、刃宽 2.5~3.5 cm、全龙骨手柄（钢芯外露 + 两侧 G10 贴片）、刀根平段 + 开刃线 + 假刃。
// 约定：握持点在原点，刀尖朝 +z，刃口朝 -y（反握在动画里翻转）。外形均为原创设计。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static partial class Models
    {
        // 材质槽位
        const int MB = 0, MV = 1, ML = 2, MF = 3, MH = 4, MA = 5, MS = 6, MD = 7, MW = 8;   // 刀身 / 刃面 / 刃线 / 暗面 / 手柄 / 点缀 / 钢 / 暗钢 / 刃文

        static KM.BS Sta(Vector3 S, Vector3 E, float h, float hb, float bev, float tb = 0, float hs = -1) { return new KM.BS { S = S, E = E, h = h, hb = hb, bev = bev, tb = tb, hs = hs }; }
        static Quaternion RX = Quaternion.Euler(0, 90, 0), RXn = Quaternion.Euler(0, -90, 0), RUp = Quaternion.Euler(-90, 0, 0);
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static Vector2[] V2(params float[] zy) { var a = new Vector2[zy.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new Vector2(zy[i * 2], zy[i * 2 + 1]); return a; }

        // 两侧铆钉 / 螺丝（沿 ±x 的小圆顶 + 中间的暗色内六角）
        static void Rivets(KM.B b, int mat, float x, float y, float z, float r = 0.003f)
        {
            var p = KM.Prof(0, r, r * 0.4f, r * 0.85f, r * 0.75f, 0);
            KM.Lathe(b, mat, p, 12, new Vector3(x, y, z), RX);
            KM.Lathe(b, mat, p, 12, new Vector3(-x, y, z), RXn);
        }
        static void Screws(KM.B b, float x, float y, float z, float r = 0.0034f)
        {
            var p = KM.Prof(-0.001f, r, 0.0004f, r, 0.0009f, r * 0.8f, 0.0009f, 0);
            var q = KM.Prof(0.0006f, r * 0.42f, 0.00115f, r * 0.42f, 0.00115f, 0);
            foreach (int s in new[] { -1, 1 })
            {
                KM.Lathe(b, MS, p, 16, new Vector3(x * s, y, z), s > 0 ? RX : RXn);
                KM.Lathe(b, MD, q, 6, new Vector3(x * s, y, z), s > 0 ? RX : RXn);
            }
        }
        // 穿透的孔（挂绳孔 / 枢轴孔）：两侧暗色圆片
        static void Hole(KM.B b, float t, float y, float z, float r)
        {
            KM.Lathe(b, MD, KM.Prof(-t / 2 - 0.0002f, r, t / 2 + 0.0002f, r), 16, new Vector3(0, y, z), RX);
        }
        static void Band(KM.B b, int mat, float z, float r, float w, float sx, float sy = 1, float tilt = 0, float bump = 0.0012f)
        {
            KM.Lathe(b, mat, KM.Prof(-w / 2, r, 0, r + bump, w / 2, r), 16, new Vector3(0, 0, z), Quaternion.Euler(tilt, 0, 0), sx, sy, false);
        }
        static Transform Tip(Transform p, Vector3 at) { var t = new GameObject("tip").transform; t.SetParent(p, false); t.localPosition = at; return t; }

        // 全龙骨手柄：钢芯（与刀身同厚）外露一圈，两侧贴片做成圆润的整体
        static Vector2[] FullTang(KM.B b, Vector2[] ctrl, float tang, float slabT, float round, float inset = 0.0011f)
        {
            var o = KM.Smooth(ctrl, 6);
            KM.Extrude(b, MS, MS, o, tang, 0.0003f, Vector3.zero, Quaternion.identity);
            KM.Slab(b, MH, KM.Offset(o, inset), slabT, round, Vector3.zero, Quaternion.identity);
            return o;
        }

        static Material knifeSteel(string key, Color c, float metal, float smooth, Color emis)
        {
            Texture2D a, n; Tex.KnifeSteel(out a, out n);
            var m = Mats.Surf(key, c, a, n, metal, smooth, emis, null, 0.35f);
            m.mainTextureScale = new Vector2(1, 5);
            return m;
        }

        public static KnifeParts Knife(int id, int skin)
        {
            var sk = Knives.Skins[Mathf.Clamp(skin, 0, Knives.Skins.Length - 1)];
            var g = new GameObject("Knife" + id); var T = g.transform;
            var kp = g.AddComponent<KnifeParts>(); kp.id = id; kp.skin = skin;
            bool gl = sk.glow > 0;
            var M = new Material[9];
            M[MB] = knifeSteel("kB" + skin, sk.blade, sk.metal, Mathf.Min(0.8f, sk.smooth), gl ? sk.edge * 0.05f : Color.black);
            M[MV] = knifeSteel("kV" + skin, Color.Lerp(sk.blade, Color.white, 0.38f), Mathf.Min(1, sk.metal + 0.05f), Mathf.Min(0.84f, sk.smooth + 0.05f), Color.black);
            M[ML] = gl ? Mats.Glow(sk.edge, 1, true, sk.glow) : Mats.Lit(Color.Lerp(sk.blade, Color.white, 0.5f), Color.black, 0, 0.9f, 0.8f);   // 刃口：亮但不再是镜面（之前对着天空会整片发白）
            M[MF] = Mats.Lit(Color.Lerp(sk.blade, Color.black, 0.5f), gl ? sk.edge : Color.black, gl ? 0.1f : 0, sk.metal, sk.smooth * 0.85f);
            {
                Texture2D a, n; Tex.G10(out a, out n);
                M[MH] = Mats.Surf("kH" + skin, sk.handle * 0.6f, a, n, 0.05f, 0.3f, Color.black, null, 0.7f);
                M[MH].mainTextureScale = new Vector2(6, 6);
            }
            M[MA] = Mats.Lit(sk.accent, gl ? sk.accent : Color.black, gl ? 0.18f : 0, 0.85f, 0.72f);
            M[MS] = Mats.Lit(GameData.Hex(0x8a9099), Color.black, 0, 0.95f, 0.86f);
            M[MD] = Mats.Lit(GameData.Hex(0x0e0f12), Color.black, 0, 0.6f, 0.45f);
            M[MW] = gl ? Mats.Glow(sk.edge, 1, true, sk.glow * 0.7f) : Mats.Lit(Color.Lerp(sk.blade, Color.white, 0.6f), Color.black, 0, 0.55f, 0.5f);
            kp.glowMat = M[ML];
            switch (id)
            {
                case 1: Butterfly(T, kp, M); break;
                case 2: Katana(T, kp, M); break;
                case 3: Saber(T, kp, M, sk, skin); break;
                case 4: Axe(T, kp, M); break;
                case 5: Dagger(T, kp, M); break;
                case 6: Tanto(T, kp, M); break;
                case 7: Switchblade(T, kp, M); break;
                case 8: Karambit(T, kp, M); break;
                default: Tactical(T, kp, M); break;
            }
            KM.ApplyEnv(g);
            return kp;
        }

        // ---------------- 0 战术匕首：剪切尖（带假刃）+ 刀根平段 + 刀背防滑齿 + 全龙骨 G10 手柄 + 一体护手 + 破窗柄头 ----------------
        static void Tactical(Transform T, KnifeParts kp, Material[] M)
        {
            var bl = new GameObject("blade").transform; bl.SetParent(T, false); kp.blade = bl;
            float z0 = 0.06f, L = 0.175f;
            var st = KM.Stations(64, u =>
            {
                float s = Mathf.Max(0, (u - 0.6f) / 0.4f);
                float top = u < 0.6f ? 0.0115f - 0.0015f * u / 0.6f : 0.01f - 0.0075f * (1 - (1 - s) * (1 - s));
                float bot = -0.0215f + 0.024f * Mathf.Pow(Mathf.Max(0, (u - 0.42f) / 0.58f), 2.1f);
                float h = 0.0024f * (1 - 0.3f * u) * Mathf.Min(1, (1 - u) * 7 + 0.05f);
                float bev = Mathf.Lerp(0.97f, 0.46f, SS(0.03f, 0.1f, u));
                return Sta(new Vector3(0, top, z0 + L * u), new Vector3(0, bot, z0 + L * u), h, h * 0.93f, bev, 0.24f * SS(0.58f, 0.7f, u), h * 0.3f);
            });
            var b = new KM.B(9);
            KM.Blade(b, MB, MV, st);
            KM.SurfaceStrip(b, ML, st, u => 0.95f, u => 0.988f, 0.1f, 1);
            // 刀背防滑齿
            var o = new List<Vector2>(); o.Add(new Vector2(z0 + 0.002f, 0.0105f));
            for (int i = 0; i < 7; i++) { float z = z0 + 0.004f + i * 0.0042f; o.Add(new Vector2(z, 0.0129f)); o.Add(new Vector2(z + 0.0021f, 0.0129f)); o.Add(new Vector2(z + 0.0042f, 0.0112f)); }
            o.Add(new Vector2(z0 + 0.034f, 0.0105f));
            KM.Extrude(b, MB, MB, o.ToArray(), 0.0046f, 0.0002f, Vector3.zero, Quaternion.identity);
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, new Vector3(0, 0.0025f, z0 + L));

            var h2 = new KM.B(9);
            FullTang(h2, V2(0.054f, 0.0118f, 0.035f, 0.0128f, 0.012f, 0.0122f, -0.015f, 0.0128f, -0.045f, 0.0138f, -0.068f, 0.0134f, -0.082f, 0.0102f,
                            -0.087f, 0.002f, -0.085f, -0.0105f, -0.075f, -0.0168f, -0.058f, -0.0158f, -0.042f, -0.0182f, -0.026f, -0.0158f, -0.01f, -0.0182f,
                            0.006f, -0.0158f, 0.022f, -0.0172f, 0.036f, -0.0205f, 0.046f, -0.026f, 0.054f, -0.016f), 0.0048f, 0.022f, 0.0068f);
            // 一体式钢护手（下方指护）
            KM.Slab(h2, MS, KM.Smooth(V2(0.051f, 0.0128f, 0.064f, 0.0124f, 0.0645f, -0.02f, 0.061f, -0.0335f, 0.053f, -0.036f, 0.049f, -0.028f, 0.05f, -0.012f), 4), 0.011f, 0.003f, Vector3.zero, Quaternion.identity);
            // 破窗柄头 + 挂绳孔
            KM.Slab(h2, MS, KM.Smooth(V2(-0.083f, 0.011f, -0.093f, 0.0085f, -0.1f, 0.001f, -0.097f, -0.009f, -0.088f, -0.014f, -0.082f, -0.006f), 4), 0.0165f, 0.0045f, Vector3.zero, Quaternion.identity);
            KM.Lathe(h2, MS, KM.Prof(0, 0.0032f, 0.003f, 0.0018f, 0.0045f, 0), 10, new Vector3(0, 0.0005f, -0.1f), Quaternion.Euler(0, 180, 0));
            Hole(h2, 0.0168f, -0.0035f, -0.091f, 0.0024f);
            Screws(h2, 0.0111f, -0.0012f, -0.06f); Screws(h2, 0.0111f, -0.0012f, 0.02f);
            KM.Obj(T, "hilt", h2, M);
        }

        // ---------------- 5 双刀（单把）：双刃矛尖短剑 + 中脊 + 钢十字护手 + 缠绳柄 + 挂环 ----------------
        static void Dagger(Transform T, KnifeParts kp, Material[] M)
        {
            var bl = new GameObject("blade").transform; bl.SetParent(T, false); kp.blade = bl;
            float z0 = 0.058f, L = 0.135f;
            var b = new KM.B(9);
            foreach (int sgn in new[] { 1, -1 })
            {
                var st = KM.Stations(48, u =>
                {
                    float w = 0.0128f * (1 - Mathf.Pow(u, 1.9f)) + 0.0005f * (1 - u);
                    float h = 0.0028f * (1 - 0.45f * u) * Mathf.Min(1, (1 - u) * 8 + 0.05f);
                    float bev = Mathf.Lerp(0.97f, 0.62f, SS(0.02f, 0.08f, u));
                    return Sta(new Vector3(0, 0, z0 + L * u), new Vector3(0, sgn * w, z0 + L * u), h, h * 0.5f, bev);
                });
                KM.Blade(b, MB, MV, st);
                KM.SurfaceStrip(b, ML, st, u => 0.95f, u => 0.988f, 0.08f, 1);
            }
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, new Vector3(0, 0, z0 + L));

            var h = new KM.B(9);
            // 缠绳手柄（一圈圈绳纹，椭圆截面）
            KM.Lathe(h, MH, CordProfile(-0.068f, 0.046f, 0.0138f, 0.0011f, 0.0062f), 20, Vector3.zero, Quaternion.identity, 0.76f);
            Band(h, MA, -0.066f, 0.0146f, 0.005f, 0.78f); Band(h, MA, 0.044f, 0.0144f, 0.005f, 0.78f);
            // 十字护手：两端微微前弯
            KM.Slab(h, MS, KM.Smooth(V2(0.047f, 0.012f, 0.05f, 0.026f, 0.056f, 0.03f, 0.06f, 0.026f, 0.058f, 0.012f, 0.058f, -0.012f, 0.06f, -0.026f, 0.056f, -0.03f, 0.05f, -0.026f, 0.047f, -0.012f), 4), 0.012f, 0.0035f, Vector3.zero, Quaternion.identity);
            // 柄头 + 挂环
            KM.Lathe(h, MS, KM.Prof(-0.066f, 0.0136f, -0.072f, 0.0148f, -0.079f, 0.0128f, -0.085f, 0.0075f, -0.087f, 0f), 20, Vector3.zero, Quaternion.identity, 0.78f);
            KM.Torus(h, MS, 0.0085f, 0.002f, 22, 8, new Vector3(0, 0, -0.094f), RX);
            KM.Obj(T, "hilt", h, M);
        }
        // 缠绳手柄（一圈圈的绳纹）
        static Vector2[] CordProfile(float z0, float z1, float r, float amp, float step)
        {
            int n = Mathf.CeilToInt((z1 - z0) / step * 4);
            var a = new Vector2[n + 1];
            for (int i = 0; i <= n; i++) { float z = Mathf.Lerp(z0, z1, i / (float)n); a[i] = new Vector2(z, r + amp * Mathf.Abs(Mathf.Sin(i * Mathf.PI / 4))); }
            return a;
        }

        // ---------------- 6 反手刀：美式 tanto（折角刀尖、两段开刃线）+ 平直全龙骨手柄 ----------------
        static void Tanto(Transform T, KnifeParts kp, Material[] M)
        {
            var bl = new GameObject("blade").transform; bl.SetParent(T, false); kp.blade = bl;
            float z0 = 0.06f, L = 0.16f, k = 0.82f;
            var st = KM.Stations(60, u =>
            {
                float s = Mathf.Max(0, (u - k) / (1 - k));
                float top = u < k ? 0.0118f - 0.0012f * u : Mathf.Lerp(0.0108f, 0.0072f, s);
                float bot = u < k ? -0.0192f + 0.0012f * u : Mathf.Lerp(-0.0182f, 0.0072f, s);
                float h = 0.0027f * Mathf.Min(1, (1 - u) * 9 + 0.05f);
                float bev = Mathf.Lerp(0.97f, 0.55f, SS(0.03f, 0.1f, u));
                return Sta(new Vector3(0, top, z0 + L * u), new Vector3(0, bot, z0 + L * u), h, h * 0.9f, bev, 0.16f * SS(0.8f, 0.86f, u), h * 0.4f);
            });
            var b = new KM.B(9);
            KM.Blade(b, MB, MV, st);
            KM.SurfaceStrip(b, ML, st, u => 0.95f, u => 0.988f, 0.1f, 1);
            KM.SurfaceStrip(b, MF, st, u => 0.04f, u => 0.12f, 0.12f, 0.7f);   // 刀背侧的暗色涂层条
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, new Vector3(0, 0.0072f, z0 + L));

            var h2 = new KM.B(9);
            FullTang(h2, V2(0.054f, 0.0122f, 0.03f, 0.0126f, 0f, 0.0128f, -0.04f, 0.0132f, -0.07f, 0.0128f, -0.084f, 0.011f, -0.09f, 0.004f,
                            -0.09f, -0.008f, -0.084f, -0.0148f, -0.06f, -0.0158f, -0.02f, -0.0152f, 0.02f, -0.0158f, 0.04f, -0.0172f, 0.054f, -0.017f), 0.0054f, 0.0215f, 0.0068f);
            KM.Slab(h2, MS, KM.Smooth(V2(0.05f, 0.0132f, 0.0635f, 0.0128f, 0.0635f, -0.0225f, 0.058f, -0.0262f, 0.05f, -0.022f), 4), 0.0105f, 0.003f, Vector3.zero, Quaternion.identity);
            KM.Lathe(h2, MS, KM.Prof(-0.0111f, 0.005f, 0.0111f, 0.005f), 18, new Vector3(0, -0.0015f, -0.079f), RX);   // 挂绳孔钢套
            Hole(h2, 0.0224f, -0.0015f, -0.079f, 0.0033f);
            Screws(h2, 0.0108f, -0.001f, -0.062f); Screws(h2, 0.0108f, -0.001f, -0.012f); Screws(h2, 0.0108f, -0.001f, 0.032f);
            KM.Obj(T, "hilt", h2, M);
        }

        // ---------------- 1 蝴蝶刀：剪切尖短刃 + 刀根 kicker + 两片圆润手柄（镂空槽）+ 枢轴螺丝 + 尾锁 ----------------
        static void Butterfly(Transform T, KnifeParts kp, Material[] M)
        {
            var bl = new GameObject("blade").transform; bl.SetParent(T, false); kp.blade = bl;
            float z0 = 0.06f, L = 0.105f;
            var st = KM.Stations(48, u =>
            {
                float s = Mathf.Max(0, (u - 0.55f) / 0.45f);
                float top = u < 0.55f ? 0.0105f : 0.0105f - 0.0085f * (1 - (1 - s) * (1 - s));
                float bot = -0.0125f + 0.0145f * Mathf.Pow(Mathf.Max(0, (u - 0.4f) / 0.6f), 2f);
                float h = 0.0019f * Mathf.Min(1, (1 - u) * 7 + 0.05f);
                float bev = Mathf.Lerp(0.97f, 0.5f, SS(0.03f, 0.1f, u));
                return Sta(new Vector3(0, top, z0 + L * u), new Vector3(0, bot, z0 + L * u), h, h * 0.92f, bev, 0.22f * SS(0.52f, 0.62f, u), h * 0.3f);
            });
            var b = new KM.B(9);
            KM.Blade(b, MB, MV, st);
            KM.SurfaceStrip(b, ML, st, u => 0.95f, u => 0.988f, 0.1f, 1);
            // 刀根（枢轴区）+ 下方 kicker + 小孔
            KM.Slab(b, MB, KM.Smooth(V2(0.04f, 0.0104f, 0.0615f, 0.0106f, 0.0615f, -0.0124f, 0.055f, -0.0165f, 0.047f, -0.0168f, 0.04f, -0.011f, 0.037f, 0f), 4), 0.0038f, 0.0008f, Vector3.zero, Quaternion.identity);
            KM.Lathe(b, MS, KM.Prof(-0.0125f, 0.0034f, -0.012f, 0.004f, 0.012f, 0.004f, 0.0125f, 0.0034f), 16, new Vector3(0, 0, 0.05f), RX);   // 枢轴销
            Hole(b, 0.0039f, -0.004f, 0.0565f, 0.0015f);
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, new Vector3(0, 0.002f, z0 + L));
            foreach (int s in new[] { -1, 1 })
            {
                var hp = new GameObject(s < 0 ? "handleA" : "handleB").transform; hp.SetParent(T, false); hp.localPosition = new Vector3(0.0068f * s, 0, 0.05f);
                var hb = new KM.B(9); float t = 0.0062f;
                var outl = KM.Smooth(V2(0.011f, 0.0062f, 0.006f, 0.0108f, -0.02f, 0.0112f, -0.07f, 0.0104f, -0.118f, 0.0112f, -0.136f, 0.0105f, -0.145f, 0.0f,
                                        -0.136f, -0.0105f, -0.118f, -0.0112f, -0.07f, -0.0104f, -0.02f, -0.0112f, 0.006f, -0.0108f, 0.011f, -0.0062f, 0.0125f, 0f), 6);
                KM.Slab(hb, MH, outl, t, 0.0024f, Vector3.zero, Quaternion.identity);
                // 外侧镂空槽（暗色凹槽，略高出表面）
                foreach (float z in new[] { -0.032f, -0.062f, -0.092f })
                    KM.Slab(hb, MD, KM.RoundRect(0.022f, 0.0072f, 0.0035f), 0.0008f, 0.0003f, new Vector3(s * (t / 2 - 0.0002f), 0, z), Quaternion.identity);
                KM.Slab(hb, MA, KM.RoundRect(0.0085f, 0.0185f, 0.003f), t + 0.0006f, 0.0012f, new Vector3(0, 0, -0.112f), Quaternion.identity);   // 点缀衬条
                // 枢轴螺丝与尾端螺丝（外侧）
                foreach (float z in new[] { 0f, -0.136f })
                {
                    KM.Lathe(hb, MS, KM.Prof(0, 0.0042f, 0.0009f, 0.0042f, 0.0013f, 0.003f, 0.0013f, 0), 16, new Vector3(s * t / 2, 0, z), s > 0 ? RX : RXn);
                    KM.Lathe(hb, MD, KM.Prof(0.001f, 0.0016f, 0.0015f, 0.0016f, 0.0015f, 0), 6, new Vector3(s * t / 2, 0, z), s > 0 ? RX : RXn);
                }
                if (s < 0) KM.Slab(hb, MS, KM.Smooth(V2(-0.128f, 0.0098f, -0.113f, 0.0102f, -0.111f, 0.0145f, -0.118f, 0.0172f, -0.13f, 0.0148f), 4), 0.0036f, 0.0008f, new Vector3(-0.0018f, 0, 0), Quaternion.identity);   // 尾锁
                KM.Obj(hp, "handle", hb, M);
                if (s < 0) kp.partA = hp; else kp.partB = hp;
            }
        }

        // ---------------- 2 太刀：适度弧度（腰反）+ 镐筋 + 刃文 + 切先 + 刀镡 + 交叉缠柄 ----------------
        static void Katana(Transform T, KnifeParts kp, Material[] M)
        {
            var h = new KM.B(9);
            KM.Lathe(h, MH, KM.Prof(-0.2f, 0.0142f, -0.19f, 0.0152f, -0.1f, 0.0144f, 0f, 0.015f, 0.055f, 0.0156f), 20, Vector3.zero, Quaternion.identity, 0.78f);
            for (int i = 0; i < 13; i++) Band(h, MA, -0.186f + i * 0.0198f, 0.0153f, 0.0062f, 0.8f, 1, i % 2 == 0 ? 28 : -28, 0.0017f);
            KM.Lathe(h, MD, KM.Prof(-0.214f, 0f, -0.214f, 0.0118f, -0.21f, 0.0156f, -0.199f, 0.0158f), 20, Vector3.zero, Quaternion.identity, 0.8f);   // 柄头
            KM.Lathe(h, MA, KM.Prof(-0.004f, 0.0035f, 0f, 0.0048f, 0.004f, 0.0035f), 12, new Vector3(0.0112f, 0, -0.09f), RX, 1.6f, 1);             // 目贯
            KM.Lathe(h, MA, KM.Prof(-0.004f, 0.0035f, 0f, 0.0048f, 0.004f, 0.0035f), 12, new Vector3(-0.0112f, 0, -0.09f), RXn, 1.6f, 1);
            KM.Lathe(h, MD, KM.Prof(0.055f, 0.016f, 0.055f, 0.042f, 0.058f, 0.045f, 0.061f, 0.042f, 0.061f, 0.016f), 32, Vector3.zero, Quaternion.identity, 0.84f);   // 刀镡
            KM.Torus(h, MA, 0.0385f, 0.0016f, 32, 6, new Vector3(0, 0, 0.0582f), Quaternion.identity);
            KM.Lathe(h, MS, KM.Prof(0.061f, 0.02f, 0.064f, 0.02f), 20, Vector3.zero, Quaternion.identity, 0.6f);
            KM.Lathe(h, MA, KM.Prof(0.064f, 0.0185f, 0.068f, 0.0195f, 0.088f, 0.0178f, 0.09f, 0.0165f), 16, new Vector3(0, -0.002f, 0), Quaternion.identity, 0.32f, 1);   // 鎺
            KM.Obj(T, "hilt", h, M);

            var bl = new GameObject("blade").transform; bl.SetParent(T, false); bl.localPosition = new Vector3(0, 0, 0.07f); kp.blade = bl;
            float len = 0.72f;
            var st = KM.Stations(80, u =>
            {
                var S = new Vector3(0, 0.014f + 0.04f * Mathf.Pow(u, 1.6f), len * u);
                var tg = new Vector3(0, 0.064f * Mathf.Pow(Mathf.Max(u, 0.001f), 0.6f), len).normalized; var nd = new Vector3(0, -tg.z, tg.y);
                float hg = 0.032f * Mathf.Lerp(1, 0.74f, u);
                if (u > 0.9f) hg *= Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((u - 0.9f) / 0.1f, 2)));
                float th = 0.0033f * Mathf.Lerp(1, 0.62f, u) * Mathf.Min(1, (1 - u) * 14 + 0.05f);
                return Sta(S, S + nd * hg, th * 0.85f, th * 1.15f, 0.3f);
            });
            var b = new KM.B(9);
            KM.Blade(b, MB, MV, st);
            KM.SurfaceStrip(b, MW, st, u => 0.64f + 0.035f * Mathf.Sin(u * 47) + 0.02f * Mathf.Sin(u * 13), u => 0.7f + 0.035f * Mathf.Sin(u * 47) + 0.02f * Mathf.Sin(u * 13), 0.02f, 0.9f);
            KM.SurfaceStrip(b, ML, st, u => 0.95f, u => 0.99f, 0, 1);
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, st[st.Length - 1].S);
        }

        // ---------------- 3 激光剑：车削剑柄 + 内核 / 光晕双层能量刃 ----------------
        static void Saber(Transform T, KnifeParts kp, Material[] M, SkinDef sk, int skin)
        {
            var h = new KM.B(9);
            KM.Lathe(h, MS, KM.Prof(-0.168f, 0f, -0.168f, 0.016f, -0.164f, 0.0235f, -0.152f, 0.026f, -0.138f, 0.0245f, -0.128f, 0.021f, -0.12f, 0.021f), 24, Vector3.zero, Quaternion.identity);
            var gp = new List<float>();
            for (int i = 0; i <= 30; i++) { gp.Add(-0.12f + i * 0.006f); gp.Add(i % 2 == 0 ? 0.0198f : 0.0214f); }
            KM.Lathe(h, MH, KM.Prof(gp.ToArray()), 24, Vector3.zero, Quaternion.identity);
            KM.Lathe(h, MA, KM.Prof(0.06f, 0.021f, 0.064f, 0.0225f, 0.082f, 0.0225f, 0.086f, 0.021f), 24, Vector3.zero, Quaternion.identity);
            KM.Lathe(h, MS, KM.Prof(0.086f, 0.022f, 0.1f, 0.0255f, 0.112f, 0.0262f, 0.118f, 0.031f, 0.136f, 0.0335f, 0.141f, 0.03f, 0.141f, 0.013f, 0.136f, 0.011f), 28, Vector3.zero, Quaternion.identity, 1, 1, false);
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0, 0, 90 + i * 120);
                KM.Extrude(h, MD, MD, KM.RoundRect(0.04f, 0.012f, 0.004f), 0.0045f, 0.0008f, q * new Vector3(0, 0.03f, 0) + new Vector3(0, 0, 0.112f), q);
            }
            KM.Extrude(h, MA, MA, KM.RoundRect(0.032f, 0.009f, 0.0035f), 0.012f, 0.0015f, new Vector3(0, 0.0215f, 0.0f), Quaternion.Euler(0, 0, 90));   // 开关
            KM.Obj(T, "hilt", h, M);
            var col = skin == 0 ? GameData.Hex(0x5ab0ff) : sk.edge;
            var gb = new KM.B(1); KM.Lathe(gb, 0, KM.Prof(0.11f, 0f, 0.11f, 0.007f, 0.117f, 0.007f, 0.118f, 0f), 12, Vector3.zero, Quaternion.identity);
            KM.Obj(T, "stud", gb, new[] { Mats.Glow(col, 1, true, 3f) }).localPosition = new Vector3(0, 0.022f, -0.11f);
            var bm = new GameObject("beam").transform; bm.SetParent(T, false); bm.localPosition = new Vector3(0, 0, 0.14f); kp.beam = bm; kp.blade = bm;
            var core = Mats.Glow(Color.Lerp(col, Color.white, 0.55f), 1, true, 3.6f);
            var halo = Mats.Glow(col, 0.6f, true, 2.4f);
            var halo2 = Mats.Glow(col, 0.16f, true, 1.6f);
            var c = new KM.B(1); KM.Lathe(c, 0, KM.Prof(0, 0f, 0f, 0.0085f, 0.02f, 0.0095f, 0.76f, 0.0095f, 0.78f, 0.0068f, 0.79f, 0f), 16, Vector3.zero, Quaternion.identity);
            KM.Obj(bm, "core", c, new[] { core });
            var hl = new KM.B(1); KM.Lathe(hl, 0, KM.Prof(0, 0f, 0f, 0.015f, 0.02f, 0.02f, 0.77f, 0.02f, 0.8f, 0.012f, 0.81f, 0f), 18, Vector3.zero, Quaternion.identity);
            KM.Obj(bm, "halo", hl, new[] { halo });
            var h2 = new KM.B(1); KM.Lathe(h2, 0, KM.Prof(0, 0f, 0f, 0.022f, 0.03f, 0.032f, 0.77f, 0.032f, 0.81f, 0.018f, 0.825f, 0f), 18, Vector3.zero, Quaternion.identity);
            KM.Obj(bm, "halo2", h2, new[] { halo2 });
            kp.glowMat = halo;
            kp.trailTip = Tip(bm, new Vector3(0, 0, 0.78f));
        }

        // ---------------- 4 战斧：战术战斧比例（小斧头 + 下垂胡须 + 背刺）+ 缠柄 ----------------
        static void Axe(Transform T, KnifeParts kp, Material[] M)
        {
            var h = new KM.B(9);
            KM.Lathe(h, MH, KM.Prof(-0.088f, 0.0162f, -0.075f, 0.0172f, -0.06f, 0.0154f, 0f, 0.0148f, 0.2f, 0.0136f, 0.36f, 0.0142f, 0.44f, 0.0146f, 0.44f, 0f), 18, Vector3.zero, Quaternion.identity, 0.72f);
            KM.Lathe(h, MA, CordProfile(-0.066f, 0.07f, 0.0161f, 0.0011f, 0.0062f), 18, Vector3.zero, Quaternion.identity, 0.75f, 1, false);
            KM.Lathe(h, MS, KM.Prof(-0.104f, 0f, -0.104f, 0.0125f, -0.1f, 0.0172f, -0.088f, 0.018f, -0.084f, 0.0165f), 18, Vector3.zero, Quaternion.identity, 0.76f);
            KM.Lathe(h, MS, KM.Prof(0.355f, 0.0146f, 0.36f, 0.0158f, 0.372f, 0.0158f, 0.375f, 0.0148f), 18, Vector3.zero, Quaternion.identity, 0.76f);
            KM.Obj(T, "haft", h, M);
            var hd = new GameObject("head").transform; hd.SetParent(T, false); hd.localPosition = new Vector3(0, 0, 0.405f); kp.blade = hd;
            var b = new KM.B(9); const float k = 0.62f;
            System.Func<float, float, Vector2> P = (z, y) => new Vector2(z * k, y * k);
            KM.Slab(b, MD, KM.RoundRect(0.05f, 0.04f, 0.014f, 6), 0.028f, 0.008f, Vector3.zero, Quaternion.identity);   // 斧眼
            var eye = P(0, -0.03f);
            var edgeC = KM.Bez(P(0.11f, -0.122f), P(0.075f, -0.2f), P(-0.085f, -0.21f), P(-0.142f, -0.088f), 40);
            var inner = new Vector2[edgeC.Count];
            for (int i = 0; i < edgeC.Count; i++) inner[i] = edgeC[i] + (eye - edgeC[i]).normalized * 0.021f;
            var st = new KM.BS[edgeC.Count];
            for (int i = 0; i < edgeC.Count; i++) st[i] = Sta(new Vector3(0, inner[i].y, inner[i].x), new Vector3(0, edgeC[i].y, edgeC[i].x), 0.0052f, 0.0034f, 0.4f);
            var body = new List<Vector2>();
            body.AddRange(KM.Bez(P(0.034f, -0.022f), P(0.03f, -0.07f), P(0.06f, -0.1f), inner[0], 12));
            for (int i = 1; i < inner.Length; i++) body.Add(inner[i]);
            body.AddRange(KM.Bez(inner[inner.Length - 1], P(-0.07f, -0.1f), P(-0.035f, -0.065f), P(-0.034f, -0.024f), 12, true));
            KM.Extrude(b, MB, MB, body.ToArray(), 0.0104f, 0.0012f, Vector3.zero, Quaternion.identity);
            KM.Blade(b, MB, MV, st, true, true);
            KM.SurfaceStrip(b, ML, st, v => 0.93f, v => 0.985f, 0, 1);
            KM.Slab(b, MS, KM.Smooth(V2(0.018f, 0.014f, 0.008f, 0.036f, -0.002f, 0.064f, -0.01f, 0.036f, -0.018f, 0.014f), 4), 0.008f, 0.002f, Vector3.zero, Quaternion.identity);   // 背刺
            Screws(b, 0.015f, 0.008f, 0.014f, 0.0028f); Screws(b, 0.015f, 0.008f, -0.014f, 0.0028f);
            KM.Obj(hd, "headMesh", b, M);
            kp.trailTip = Tip(hd, new Vector3(0, -0.12f, 0));
        }

        // ---------------- 7 弹簧刀：刺刀式细长刃（长假刃）+ 前后钢枕 + 小护手 + 弧形贴片手柄 ----------------
        static void Switchblade(Transform T, KnifeParts kp, Material[] M)
        {
            var h = new KM.B(9);
            var outl = KM.Smooth(V2(0.05f, 0.0118f, 0.03f, 0.0132f, -0.02f, 0.0128f, -0.058f, 0.0122f, -0.07f, 0.0096f, -0.075f, 0.0f, -0.07f, -0.0098f,
                                   -0.058f, -0.0128f, -0.02f, -0.0138f, 0.03f, -0.0132f, 0.05f, -0.0118f, 0.054f, 0f), 6);
            KM.Slab(h, MH, outl, 0.0172f, 0.0055f, Vector3.zero, Quaternion.identity);
            KM.Slab(h, MS, KM.Smooth(V2(0.056f, 0.0118f, 0.04f, 0.0136f, 0.04f, -0.0138f, 0.056f, -0.0118f, 0.059f, 0f), 4), 0.0186f, 0.005f, Vector3.zero, Quaternion.identity);   // 前钢枕
            KM.Slab(h, MS, KM.Smooth(V2(-0.06f, 0.0128f, -0.072f, 0.0098f, -0.077f, 0f, -0.072f, -0.0098f, -0.06f, -0.013f), 4), 0.0186f, 0.005f, Vector3.zero, Quaternion.identity);   // 后钢枕
            KM.Capsule(h, MS, new Vector3(0, 0.012f, 0.052f), new Vector3(0, 0.02f, 0.057f), 0.0022f);
            KM.Capsule(h, MS, new Vector3(0, -0.012f, 0.052f), new Vector3(0, -0.02f, 0.057f), 0.0022f);
            KM.Lathe(h, MA, KM.Prof(0f, 0.0042f, 0.0026f, 0.0038f, 0.0034f, 0f), 16, new Vector3(0.0072f, 0.002f, 0.024f), RX);   // 侧面弹出按钮
            KM.Slab(h, MS, KM.RoundRect(0.012f, 0.0034f, 0.0016f), 0.004f, 0.001f, new Vector3(0, 0.0134f, 0.012f), Quaternion.identity);   // 保险滑块
            Rivets(h, MS, 0.0087f, 0, -0.035f, 0.0022f); Rivets(h, MS, 0.0087f, 0, 0.006f, 0.0022f);
            KM.Obj(T, "handle", h, M);
            var bl = new GameObject("blade").transform; bl.SetParent(T, false); bl.localPosition = new Vector3(0, -0.008f, 0.05f); kp.blade = bl;
            float L = 0.13f, c = 0.008f;
            var st = KM.Stations(52, u =>
            {
                float w = 0.0086f * (1 - Mathf.Pow(u, 2.4f)) + 0.0003f;
                float hh = 0.0021f * (1 - 0.3f * u) * Mathf.Min(1, (1 - u) * 8 + 0.05f);
                float bev = Mathf.Lerp(0.97f, 0.5f, SS(0.03f, 0.1f, u));
                return Sta(new Vector3(0, c + w, 0.006f + L * u), new Vector3(0, c - w, 0.006f + L * u), hh, hh * 0.92f, bev, 0.32f * SS(0.3f, 0.42f, u), hh * 0.25f);
            });
            var b = new KM.B(9);
            KM.Blade(b, MB, MV, st);
            KM.SurfaceStrip(b, ML, st, u => 0.95f, u => 0.988f, 0.1f, 1);
            KM.Lathe(b, MS, KM.Prof(-0.003f, 0.0098f, 0.003f, 0.0098f), 20, new Vector3(0, 0.008f, 0.004f), RX);   // 刀根枢轴
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, new Vector3(0, c, 0.006f + L));
        }

        // ---------------- 8 爪子刀：短弯钩刃（内弧开刃）+ 香蕉形全龙骨手柄 + 带防滑纹指环 ----------------
        static void Karambit(Transform T, KnifeParts kp, Material[] M)
        {
            var h = new KM.B(9);
            FullTang(h, V2(0.042f, 0.011f, 0.02f, 0.0132f, -0.008f, 0.0122f, -0.035f, 0.0082f, -0.054f, 0.002f, -0.062f, -0.004f,
                           -0.066f, -0.016f, -0.052f, -0.0205f, -0.034f, -0.0182f, -0.016f, -0.0215f, 0.004f, -0.019f, 0.024f, -0.0205f, 0.042f, -0.0142f), 0.0048f, 0.0205f, 0.0066f);
            KM.Torus(h, MS, 0.0185f, 0.0056f, 32, 12, new Vector3(0, -0.013f, -0.08f), RX);
            Screws(h, 0.0103f, -0.004f, -0.04f, 0.003f); Screws(h, 0.0103f, -0.004f, 0.012f, 0.003f);
            KM.Obj(T, "handle", h, M);
            var bl = new GameObject("blade").transform; bl.SetParent(T, false); bl.localPosition = new Vector3(0, 0, 0.04f); kp.blade = bl;
            var C = new Vector3(0, -0.05f, -0.004f); float R = 0.063f;
            var st = KM.Stations(52, u =>
            {
                float a = u * 102 * Mathf.Deg2Rad; var d = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                float hg = 0.029f * Mathf.Pow(1 - u, 0.85f) + 0.0004f;
                float th = 0.0024f * (1 - u * 0.45f) * Mathf.Min(1, (1 - u) * 8 + 0.05f);
                float bev = Mathf.Lerp(0.97f, 0.48f, SS(0.02f, 0.09f, u));
                return Sta(C + d * R, C + d * (R - hg), th, th * 0.92f, bev);
            });
            var b = new KM.B(9);
            KM.Blade(b, MB, MV, st);
            KM.SurfaceStrip(b, ML, st, u => 0.94f, u => 0.986f, 0.09f, 1);
            // 刀背拇指防滑齿
            System.Func<float, float> yS = z => C.y + Mathf.Sqrt(Mathf.Max(0, R * R - (z - C.z) * (z - C.z)));
            var o = new List<Vector2>(); o.Add(new Vector2(-0.003f, yS(-0.003f) - 0.003f));
            for (int i = 0; i < 6; i++) { float z = -0.002f + i * 0.0036f; o.Add(new Vector2(z, yS(z) + 0.0002f)); o.Add(new Vector2(z + 0.0012f, yS(z + 0.0012f) + 0.0018f)); o.Add(new Vector2(z + 0.0024f, yS(z + 0.0024f) + 0.0018f)); }
            o.Add(new Vector2(0.0196f, yS(0.0196f) + 0.0002f)); o.Add(new Vector2(0.0196f, yS(0.0196f) - 0.003f));
            KM.Extrude(b, MB, MB, o.ToArray(), 0.0046f, 0.0002f, Vector3.zero, Quaternion.identity);
            KM.Obj(bl, "bladeMesh", b, M);
            kp.trailTip = Tip(bl, st[st.Length - 1].S);
        }
    }
}
