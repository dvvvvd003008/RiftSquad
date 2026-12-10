// 裂隙小队 · PVP 地图外观：白天的写实工业风（混凝土、集装箱、木箱、钢平台），和肉鸽模式的霓虹风格分开。
// 每个障碍物的外形严格贴合它的碰撞盒（不会出现「空气墙」），装饰件都在盒子表面以内或者没有碰撞。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static class WorldPvp
    {
        // 白天天空 / 光照（每张图略有不同的时间和天气）
        public static Mood MoodFor(int id)
        {
            var H = (System.Func<int, Color>)GameData.Hex;
            switch (id)
            {
                case 1: // 沙漠中转站：午后烈日
                    return new Mood
                    {
                        skyTop = H(0x2f6fc0), skyMid = H(0x78aee0), skyHorizon = H(0xe8dcc4), nebula = H(0x3a3a3a), rift = Color.black,
                        ambSky = H(0x6a86a8), ambEq = H(0x8a7a62), ambGround = H(0x5a4a36), sunColor = H(0xffe6c0), sunIntensity = 1.35f,
                        sunEuler = new Vector3(55, 140, 0), fog = H(0xd8ccb4), fogStart = 70, fogEnd = 320, accent2 = H(0xffb84a), riftDir = Vector3.up,
                        postTint = new Color(1.03f, 1f, 0.95f), exposure = 0.78f, stars = 0
                    };
                case 2: // 采石场：阴天
                    return new Mood
                    {
                        skyTop = H(0x56677a), skyMid = H(0x8a98a8), skyHorizon = H(0xbcc4cc), nebula = H(0x505860), rift = Color.black,
                        ambSky = H(0x6a7686), ambEq = H(0x6a6a68), ambGround = H(0x4a4640), sunColor = H(0xe8ecf2), sunIntensity = 0.95f,
                        sunEuler = new Vector3(62, -60, 0), fog = H(0xa8b0b8), fogStart = 50, fogEnd = 240, accent2 = H(0xffd060), riftDir = Vector3.up,
                        postTint = new Color(0.99f, 1f, 1.02f), exposure = 0.85f, stars = 0
                    };
                default: // 货运码头：清晨海风
                    return new Mood
                    {
                        skyTop = H(0x3a78c4), skyMid = H(0x86b8e4), skyHorizon = H(0xdce6ee), nebula = H(0x44484e), rift = Color.black,
                        ambSky = H(0x6a88ac), ambEq = H(0x7a7a78), ambGround = H(0x4a4844), sunColor = H(0xfff0d8), sunIntensity = 1.25f,
                        sunEuler = new Vector3(42, -35, 0), fog = H(0xc4d2de), fogStart = 60, fogEnd = 300, accent2 = H(0xffc24a), riftDir = Vector3.up,
                        postTint = new Color(1f, 1f, 1.01f), exposure = 0.8f, stars = 0
                    };
            }
        }

        // ---------------- 程序贴图 ----------------
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static Texture2D NoiseTex(string key, Color a, Color b, float scale, float seams, int seed)
        {
            Texture2D t; if (texCache.TryGetValue(key, out t)) return t;
            int n = 256; t = new Texture2D(n, n, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Repeat;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float f = 0, amp = 0.5f, fr = scale;
                    for (int o = 0; o < 4; o++) { f += amp * Mathf.PerlinNoise(seed + u * fr, seed * 0.7f + v * fr); amp *= 0.5f; fr *= 2.1f; }
                    float speck = Mathf.PerlinNoise(seed + u * 90, v * 90) > 0.78f ? 0.08f : 0;
                    var c = Color.Lerp(a, b, f) * (1 - speck);
                    if (seams > 0 && (x % (int)(n / seams) < 2 || y % (int)(n / seams) < 2)) c *= 0.78f;
                    c.a = 1; px[y * n + x] = c;
                }
            t.SetPixels(px); t.Apply(true); texCache[key] = t; return t;
        }
        static Texture2D StripeTex(string key, Color a, Color b, int stripes, bool horizontal)
        {
            Texture2D t; if (texCache.TryGetValue(key, out t)) return t;
            int n = 128; t = new Texture2D(n, n, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Repeat;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float k = (horizontal ? y : x) / (float)n * stripes;
                    float s = 0.5f + 0.5f * Mathf.Sin(k * Mathf.PI * 2);
                    float grime = Mathf.PerlinNoise(x * 0.05f + 3, y * 0.03f) * 0.25f;
                    var c = Color.Lerp(a, b, s * 0.6f) * (1 - grime); c.a = 1; px[y * n + x] = c;
                }
            t.SetPixels(px); t.Apply(true); texCache[key] = t; return t;
        }

        // ---------------- 建图 ----------------
        public static GameObject Build(MapData map, Mood mood)
        {
            var root = new GameObject("MapPvp"); var T = root.transform;
            var R = new GameData.Rng(map.seed ^ 0x2c1b3c6d);
            int id = Mathf.Max(0, map.pvp);
            var H = (System.Func<int, Color>)GameData.Hex;
            Color groundA = id == 1 ? H(0x9a8058) : id == 2 ? H(0x6e6a60) : H(0x6a6864), groundB = id == 1 ? H(0x7a6244) : id == 2 ? H(0x4e4a44) : H(0x4c4a48);
            var groundM = Mats.Surf("pvpGround" + id, Color.white, NoiseTex("pg" + id, groundA, groundB, 6, id == 1 ? 0 : 4, 11 + id), null, 0, 0.18f, Color.black);
            var concM = Mats.Surf("pvpConc" + id, Color.white, NoiseTex("pc" + id, H(0x8a867e), H(0x66625c), 9, 0, 3), null, 0, 0.12f, Color.black);
            var concDark = Mats.Surf("pvpConcD", Color.white, NoiseTex("pcd", H(0x56524e), H(0x3e3a36), 9, 0, 5), null, 0, 0.1f, Color.black);
            var steel = Mats.Lit(H(0x5a6068), Color.black, 0, 0.75f, 0.45f);
            var steelDark = Mats.Lit(H(0x2c3036), Color.black, 0, 0.7f, 0.4f);
            var wood = Mats.Surf("pvpWood", Color.white, StripeTex("pw", H(0x9a7448), H(0x6e4e2c), 6, true), null, 0, 0.2f, Color.black);
            var woodDark = Mats.Lit(H(0x4a3420), Color.black, 0, 0, 0.2f);
            var stone = Mats.Surf("pvpStone", Color.white, NoiseTex("ps", H(0x9a948a), H(0x5e5a54), 5, 0, 7), null, 0, 0.15f, Color.black);
            var paintY = Mats.Lit(H(0xe0b020), Color.black, 0, 0.1f, 0.35f);
            var glass = Mats.Lit(H(0x1c242c), Color.black, 0, 0.6f, 0.85f);
            Color[] contCols = { H(0xa83a2a), H(0x2a5a9a), H(0x3a7a4a), H(0xd07a2a), H(0x6a6e74), H(0x8a2a3a), H(0x2a7a7a) };

            // 地面（有碰撞）+ 墙外远处的地面
            Piece(T, map.half * 2 + 8, 1, map.half * 2 + 8, 0, -0.5f, 0, groundM, 0.02f, 0.12f, true).name = "Ground";
            Piece(T, 900, 1, 900, 0, -0.62f, 0, Mats.Lit(Color.Lerp(groundB, Color.black, 0.25f), Color.black, 0, 0, 0.1f), 0, 0.02f, false);
            // 地面标线：黄色车道线（只是贴地的装饰）
            for (float z = -map.half + 6; z < map.half - 6; z += 5) { Flat(T, 0.14f, 0.01f, 2.4f, -map.half + 4.5f, 0.006f, z, paintY); Flat(T, 0.14f, 0.01f, 2.4f, map.half - 4.5f, 0.006f, z, paintY); }
            // 购买区：队伍色的地面框（很淡）
            for (int tm = 1; tm <= 2; tm++)
            {
                var bz = Sim.BuyZone(map, tm); var gm = Mats.Lit(GameData.TeamColors[tm] * 0.8f, GameData.TeamColors[tm] * 0.4f, 0.5f, 0, 0.3f);
                Flat(T, 18.6f, 0.012f, 0.16f, bz.x, 0.008f, bz.z - 5.2f, gm); Flat(T, 18.6f, 0.012f, 0.16f, bz.x, 0.008f, bz.z + 5.2f, gm);
                Flat(T, 0.16f, 0.012f, 10.4f, bz.x - 9.3f, 0.008f, bz.z, gm); Flat(T, 0.16f, 0.012f, 10.4f, bz.x + 9.3f, 0.008f, bz.z, gm);
            }

            foreach (var o in map.obs)
            {
                switch (o.kind)
                {
                    case "wall": BoundaryWall(T, o, concM, concDark, steel, R); break;
                    case "concrete": ConcreteWall(T, o, concM, concDark); break;
                    case "container": Container(T, o, contCols, steelDark, R); break;
                    case "crate": Crate(T, o, wood, woodDark); break;
                    case "lowwall": Barrier(T, o, concM, paintY); break;
                    case "deck": Deck(T, o, steel, steelDark, paintY); break;
                    case "step": Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, concM, 0.03f, 0.5f, true).name = "step"; Flat(T, o.w, 0.01f, 0.12f, o.x, o.h + 0.005f, o.z - o.d / 2 + 0.06f, paintY); break;
                    case "building": Warehouse(T, o, concM, concDark, steel, glass, R); break;
                    case "rock": Rock(T, o, stone, R); break;
                    case "pillar": Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, concM, 0.04f, 0.5f, true).name = "pillar"; Piece(T, o.w + 0.1f, 0.2f, o.d + 0.1f, o.x, 0.1f, o.z, concDark, 0.02f, 0.5f, false); break;
                    default: Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, concM, 0.04f, 0.5f, true).name = o.kind; break;
                }
            }
            Scenery(T, map, id, steel, steelDark, concDark, contCols, R);

            var pgo = new GameObject("Reflections"); pgo.transform.SetParent(T, false); pgo.transform.localPosition = new Vector3(0, 3, 0);
            var probe = pgo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(map.half * 2 + 10, 30, map.half * 2 + 10); probe.boxProjection = true; probe.resolution = 128; probe.hdr = true;
            probe.RenderProbe();
            return root;
        }

        static Transform Piece(Transform p, float w, float h, float d, float x, float y, float z, Material m, float bevel, float uv, bool col) { return World.Piece(p, w, h, d, x, y, z, m, bevel, uv, col); }
        static Transform Flat(Transform p, float w, float h, float d, float x, float y, float z, Material m) { return World.Piece(p, w, h, d, x, y, z, m, 0, 1, false, false); }

        static void BoundaryWall(Transform T, Obstacle o, Material conc, Material dark, Material steel, GameData.Rng R)
        {
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, conc, 0.02f, 0.3f, true).name = "wall";
            bool alongX = o.w > o.d; float len = alongX ? o.w : o.d;
            // 预制板接缝 + 顶部压顶 + 底部踢脚（都贴在盒子表面以内 1cm）
            for (float s = -len / 2 + 4; s < len / 2; s += 4)
            {
                if (alongX) { Flat(T, 0.06f, o.h - 0.4f, o.d + 0.02f, o.x + s, o.h / 2, o.z, dark); }
                else { Flat(T, o.w + 0.02f, o.h - 0.4f, 0.06f, o.x, o.h / 2, o.z + s, dark); }
            }
            Flat(T, o.w + 0.02f, 0.25f, o.d + 0.02f, o.x, o.h - 0.125f, o.z, dark);
            Flat(T, o.w + 0.02f, 0.3f, o.d + 0.02f, o.x, 0.15f, o.z, dark);
        }
        static void ConcreteWall(Transform T, Obstacle o, Material conc, Material dark)
        {
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, conc, 0.03f, 0.35f, true).name = "concrete";
            Flat(T, o.w + 0.02f, 0.18f, o.d + 0.02f, o.x, o.h - 0.09f, o.z, dark);
            bool alongX = o.w > o.d; float len = alongX ? o.w : o.d;
            for (float s = -len / 2 + 3; s < len / 2 - 0.5f; s += 3)
            {
                if (alongX) Flat(T, 0.05f, o.h - 0.3f, o.d + 0.02f, o.x + s, o.h / 2 - 0.05f, o.z, dark);
                else Flat(T, o.w + 0.02f, o.h - 0.3f, 0.05f, o.x, o.h / 2 - 0.05f, o.z + s, dark);
            }
        }
        // 集装箱：箱体 = 碰撞盒；瓦楞（竖条）是贴在表面的薄片；两端有门杆。高 5.2 的是两层叠放。
        static void Container(Transform T, Obstacle o, Color[] cols, Material dark, GameData.Rng R)
        {
            int layers = o.h > 4 ? 2 : 1; float lh = o.h / layers;
            var col = new GameObject("container").AddComponent<BoxCollider>(); col.transform.SetParent(T, false);
            col.transform.localPosition = new Vector3(o.x, o.h / 2, o.z); col.size = new Vector3(o.w, o.h, o.d);
            bool alongX = o.w > o.d; float len = alongX ? o.w : o.d, wid = alongX ? o.d : o.w;
            for (int L = 0; L < layers; L++)
            {
                var c = cols[(int)(R.Next() * cols.Length) % cols.Length];
                var body = Mats.Lit(c, Color.black, 0, 0.35f, 0.3f);
                var rib = Mats.Lit(Color.Lerp(c, Color.black, 0.25f), Color.black, 0, 0.35f, 0.3f);
                float y0 = L * lh;
                Piece(T, o.w - 0.04f, lh - 0.04f, o.d - 0.04f, o.x, y0 + lh / 2, o.z, body, 0.02f, 0.5f, false);
                // 角柱 + 顶 / 底梁（深色钢）
                foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
                        Piece(T, 0.14f, lh, 0.14f, o.x + sx * (o.w / 2 - 0.07f), y0 + lh / 2, o.z + sz * (o.d / 2 - 0.07f), dark, 0, 1, false);
                Flat(T, o.w, 0.06f, o.d, o.x, y0 + lh - 0.03f, o.z, rib);
                Flat(T, o.w, 0.12f, o.d, o.x, y0 + 0.06f, o.z, dark);
                // 长边瓦楞
                for (float s = -len / 2 + 0.35f; s < len / 2 - 0.3f; s += 0.3f)
                {
                    if (alongX) Flat(T, 0.12f, lh - 0.3f, o.d, o.x + s, y0 + lh / 2, o.z, rib);
                    else Flat(T, o.w, lh - 0.3f, 0.12f, o.x, y0 + lh / 2, o.z + s, rib);
                }
                // 门端：两根竖向门杆
                float end = len / 2 - 0.005f;
                foreach (float k in new[] { -0.25f, 0.25f })
                {
                    if (alongX) Flat(T, 0.02f, lh - 0.4f, 0.05f, o.x + end, y0 + lh / 2, o.z + k * wid, dark);
                    else Flat(T, 0.05f, lh - 0.4f, 0.02f, o.x + k * wid, y0 + lh / 2, o.z + end, dark);
                }
            }
        }
        static void Crate(Transform T, Obstacle o, Material wood, Material dark)
        {
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, wood, 0.02f, 1.2f, true).name = "crate";
            // 外框（深色木条，贴在表面）
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
                    Flat(T, 0.1f, o.h + 0.01f, 0.1f, o.x + sx * (o.w / 2 - 0.045f), o.h / 2, o.z + sz * (o.d / 2 - 0.045f), dark);
            Flat(T, o.w + 0.01f, 0.1f, o.d + 0.01f, o.x, o.h - 0.05f, o.z, dark);
            Flat(T, o.w + 0.01f, 0.1f, o.d + 0.01f, o.x, 0.05f, o.z, dark);
        }
        static void Barrier(Transform T, Obstacle o, Material conc, Material paint)
        {
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, conc, 0.06f, 0.6f, true).name = "barrier";
            bool alongX = o.w > o.d;
            if (alongX) Flat(T, o.w + 0.01f, 0.08f, o.d + 0.01f, o.x, o.h * 0.7f, o.z, paint);
            else Flat(T, o.w + 0.01f, 0.08f, o.d + 0.01f, o.x, o.h * 0.7f, o.z, paint);
        }
        static void Deck(Transform T, Obstacle o, Material steel, Material dark, Material paint)
        {
            // 钢平台：整体就是碰撞盒（实心台子），顶面钢板 + 黄色边线 + 栏杆（没有碰撞，可以开枪穿过）
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, dark, 0.02f, 0.5f, true).name = "deck";
            Flat(T, o.w + 0.01f, 0.06f, o.d + 0.01f, o.x, o.h - 0.03f, o.z, steel);
            Flat(T, o.w + 0.02f, 0.012f, 0.1f, o.x, o.h + 0.004f, o.z - o.d / 2 + 0.05f, paint);
            Flat(T, o.w + 0.02f, 0.012f, 0.1f, o.x, o.h + 0.004f, o.z + o.d / 2 - 0.05f, paint);
            foreach (int s in new[] { -1, 1 })
            {
                float rx = o.x + s * (o.w / 2 - 0.05f);
                Flat(T, 0.05f, 0.05f, o.d, rx, o.h + 1.0f, o.z, steel);
                for (float z = -o.d / 2 + 0.1f; z <= o.d / 2; z += 1.5f) Flat(T, 0.05f, 1.0f, 0.05f, rx, o.h + 0.5f, o.z + z, steel);
            }
        }
        static void Warehouse(Transform T, Obstacle o, Material conc, Material dark, Material steel, Material glass, GameData.Rng R)
        {
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, conc, 0.03f, 0.3f, true).name = "building";
            Flat(T, o.w + 0.3f, 0.3f, o.d + 0.3f, o.x, o.h + 0.15f, o.z, steel);           // 屋檐（在顶上，不影响通行）
            Flat(T, o.w + 0.02f, 0.4f, o.d + 0.02f, o.x, 0.2f, o.z, dark);
            // 窗户：贴在四面的深色玻璃
            for (int f = 0; f < 4; f++)
            {
                bool alongX = f < 2; float len = alongX ? o.w : o.d; float sgn = f % 2 == 0 ? -1 : 1;
                for (float s = -len / 2 + 1.6f; s < len / 2 - 1.2f; s += 2.4f)
                {
                    if (o.h > 4.5f)
                    {
                        if (alongX) Flat(T, 1.2f, 0.9f, 0.02f, o.x + s, o.h - 1.4f, o.z + sgn * (o.d / 2 + 0.005f), glass);
                        else Flat(T, 0.02f, 0.9f, 1.2f, o.x + sgn * (o.w / 2 + 0.005f), o.h - 1.4f, o.z + s, glass);
                    }
                }
            }
            // 卷帘门（只是一面上的装饰）
            Flat(T, Mathf.Min(3, o.w * 0.5f), 2.6f, 0.02f, o.x, 1.3f, o.z - o.d / 2 - 0.005f, steel);
        }
        static void Rock(Transform T, Obstacle o, Material stone, GameData.Rng R)
        {
            // 岩块：碰撞盒就是外形；表面叠几块略小的倒角块让轮廓不那么方
            Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, stone, 0.12f, 0.4f, true).name = "rock";
            for (int i = 0; i < 3; i++)
            {
                float sw = o.w * (0.5f + R.Next() * 0.3f), sd = o.d * (0.5f + R.Next() * 0.3f), sh = 0.25f + R.Next() * 0.3f;
                var t = Piece(T, sw, sh, sd, o.x + (R.Next() - 0.5f) * (o.w - sw), o.h - sh / 2 + 0.01f, o.z + (R.Next() - 0.5f) * (o.d - sd), stone, 0.1f, 0.4f, false);
                t.localRotation = Quaternion.Euler(0, (R.Next() - 0.5f) * 10, 0);
            }
        }
        // 墙外远景：吊车、堆场、山丘 —— 没有碰撞，只用来让场景不空
        static void Scenery(Transform T, MapData map, int id, Material steel, Material dark, Material conc, Color[] cols, GameData.Rng R)
        {
            float far = map.half + 14;
            if (id == 0)
            {
                for (int i = 0; i < 40; i++)
                {
                    float a = R.Next() * Mathf.PI * 2, r = far + 6 + R.Next() * 30;
                    var col = Mats.Lit(cols[i % cols.Length], Color.black, 0, 0.35f, 0.3f);
                    int stack = 1 + (int)(R.Next() * 3);
                    for (int s = 0; s < stack; s++) Piece(T, 6.1f, 2.6f, 2.5f, Mathf.Cos(a) * r, 1.3f + s * 2.6f - 0.6f, Mathf.Sin(a) * r, col, 0.02f, 1, false).localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                }
            }
            else
            {
                var hill = Mats.Lit(id == 1 ? GameData.Hex(0xb08e64) : GameData.Hex(0x6a665e), Color.black, 0, 0, 0.1f);
                for (int i = 0; i < 18; i++)
                {
                    float a = i / 18f * Mathf.PI * 2, r = far + 30 + R.Next() * 40;
                    var h = Piece(T, 30 + R.Next() * 30, 8 + R.Next() * (id == 2 ? 26 : 12), 20 + R.Next() * 20, Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r, hill, 2, 0.1f, false);
                    h.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg + 90, 0);
                }
                for (int i = 0; i < 6; i++)
                {
                    float a = R.Next() * Mathf.PI * 2, r = far + 4 + R.Next() * 10;
                    Piece(T, 0.3f, 9, 0.3f, Mathf.Cos(a) * r, 4.5f, Mathf.Sin(a) * r, steel, 0, 1, false);   // 电线杆
                    Piece(T, 2.4f, 0.15f, 0.15f, Mathf.Cos(a) * r, 8.6f, Mathf.Sin(a) * r, steel, 0, 1, false);
                }
            }
        }
    }
}
