// 裂隙小队 · 场景：主题氛围（天空/光照/雾）+ 模块化地图（墙体、立柱、货箱、矮墙、平台、远景、浮尘）
// 碰撞仍然严格按 MapData 的障碍物尺寸，装饰件不加碰撞。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public class Mood
    {
        public Color skyTop, skyMid, skyHorizon, nebula, rift, ambSky, ambEq, ambGround, sunColor, fog, accent2;
        public float sunIntensity, fogStart, fogEnd, exposure = 1.15f, stars = 1; public Vector3 sunEuler, riftDir;
        public Color postTint = Color.white;
    }

    public static class World
    {
        static Material skyMat;
        public static Color Accent2;

        public static Mood MoodFor(int act)
        {
            var H = (System.Func<int, Color>)GameData.Hex;
            switch (act)
            {
                case 1: // 熔岩工厂：昏红暮色
                    return new Mood
                    {
                        skyTop = H(0x0c0405), skyMid = H(0x3a0f08), skyHorizon = H(0xff6a2a), nebula = H(0x8a2a10), rift = H(0xffa040),
                        ambSky = H(0x5a3428), ambEq = H(0x6a2c18), ambGround = H(0x2a0c06), sunColor = H(0xffb070), sunIntensity = 1.15f,
                        sunEuler = new Vector3(28, -40, 0), fog = H(0x3a1208), fogStart = 22, fogEnd = 130, accent2 = H(0xffc23d), riftDir = new Vector3(-0.4f, 0.35f, 0.85f),
                        postTint = new Color(1.04f, 0.98f, 0.92f)
                    };
                case 2: // 虚空之境：深紫星海
                    return new Mood
                    {
                        skyTop = H(0x020108), skyMid = H(0x140a30), skyHorizon = H(0x6a3ad0), nebula = H(0x2ad0c0), rift = H(0x3dffd8),
                        ambSky = H(0x3c3070), ambEq = H(0x3a2a60), ambGround = H(0x120a20), sunColor = H(0xc8b0ff), sunIntensity = 0.85f,
                        sunEuler = new Vector3(50, 120, 0), fog = H(0x120828), fogStart = 25, fogEnd = 150, accent2 = H(0xc46bff), riftDir = new Vector3(0.2f, 0.6f, -0.75f),
                        postTint = new Color(0.97f, 0.98f, 1.05f)
                    };
                default: // 霓虹废墟：夜色都市
                    return new Mood
                    {
                        skyTop = H(0x03040c), skyMid = H(0x16113a), skyHorizon = H(0xc23a8a), nebula = H(0x4a2a9a), rift = H(0xff4da6),
                        ambSky = H(0x3a4478), ambEq = H(0x4a3060), ambGround = H(0x141224), sunColor = H(0x9ab4ff), sunIntensity = 0.9f,
                        sunEuler = new Vector3(42, 35, 0), fog = H(0x1a1030), fogStart = 25, fogEnd = 140, accent2 = H(0x3dd8ff), riftDir = new Vector3(0.35f, 0.5f, 0.8f),
                        postTint = new Color(1f, 0.98f, 1.04f), exposure = 1.28f
                    };
            }
        }

        // 提亮颜色并保证最低亮度（保持色相）
        static Color Boost(Color c, float k, float minLum)
        {
            c *= k; float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            if (l < minLum) c += Color.Lerp(c / Mathf.Max(l, 0.01f), Color.white, 0.5f) * (minLum - l);
            c.a = 1; return c;
        }

        public static void ApplyMood(Mood m, Camera cam, Light sun, int seed)
        {
            if (skyMat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/RiftSky");
                if (sh != null) skyMat = new Material(sh);
            }
            if (skyMat != null)
            {
                skyMat.SetColor("_Top", m.skyTop); skyMat.SetColor("_Mid", m.skyMid); skyMat.SetColor("_Horizon", m.skyHorizon);
                skyMat.SetColor("_Neb", m.nebula); skyMat.SetColor("_Rift", m.rift);
                skyMat.SetVector("_RiftDir", m.riftDir); skyMat.SetFloat("_Seed", (seed % 1000) * 0.37f); skyMat.SetFloat("_Stars", m.stars);
                RenderSettings.skybox = skyMat;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = m.fog; }
            // 环境光：在主题色基础上整体提亮，并给地面方向留足底光（避免背光面、掩体背后一片死黑）
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Boost(m.ambSky, 1.9f, 0.16f); RenderSettings.ambientEquatorColor = Boost(m.ambEq, 1.8f, 0.14f);
            RenderSettings.ambientGroundColor = Boost(Color.Lerp(m.ambGround, m.ambEq, 0.45f), 1.7f, 0.1f);
            RenderSettings.ambientIntensity = 1.15f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = m.fog; RenderSettings.fogStartDistance = m.fogStart; RenderSettings.fogEndDistance = m.fogEnd;
            RenderSettings.reflectionIntensity = 0.8f;
            sun.color = m.sunColor; sun.intensity = m.sunIntensity * 1.3f; sun.transform.rotation = Quaternion.Euler(m.sunEuler);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.62f; sun.shadowBias = 0.04f; sun.shadowNormalBias = 0.3f;
            Accent2 = m.accent2;
            var pf = cam.GetComponent<PostFX>();
            if (pf != null) { pf.tint = m.postTint; pf.exposure = m.exposure * 1.18f; pf.vignette = 0.26f; pf.lift = new Color(0.014f, 0.014f, 0.018f, 0); }
        }

        // ---------------- 地图 ----------------
        public static GameObject Build(MapData map, Mood mood)
        {
            if (map.pvp >= 0) return WorldPvp.Build(map, mood);
            var th = map.theme;
            var root = new GameObject("Map");
            var R = new GameData.Rng(map.seed ^ 0x5bd1e995);
            var T = root.transform;
            Color acc = th.accent, acc2 = mood.accent2;

            Texture2D fa, fn, wa, wn, ma, mn, pa, pn;
            Tex.Floor(out fa, out fn); Tex.Wall(out wa, out wn); Tex.Metal(out ma, out mn); Tex.Plate(out pa, out pn);
            var floorM = Mats.Surf("floor" + map.act, Color.Lerp(th.ground * 2.2f, Color.white * 0.35f, 0.25f), fa, fn, 0.55f, 0.55f, Color.black, null, 1.2f);
            var wallM = Mats.Surf("wall" + map.act, th.wall * 2.4f, wa, wn, 0.35f, 0.42f, Color.black, null, 1.1f);
            var darkM = Mats.Surf("dark" + map.act, Color.Lerp(th.wall, Color.black, 0.45f) * 1.6f, ma, mn, 0.7f, 0.5f, Color.black);
            var trimM = Mats.Surf("trim" + map.act, new Color(0.22f, 0.23f, 0.27f), ma, mn, 0.85f, 0.62f, Color.black);
            var crateM = Mats.Surf("crate" + map.act, Color.Lerp(th.wall * 3.2f, acc, 0.12f), ma, mn, 0.45f, 0.45f, Color.black);
            var plateM = Mats.Surf("plate" + map.act, th.wall * 2.8f, pa, pn, 0.7f, 0.55f, Color.black);
            var hazM = Mats.Surf("haz" + map.act, Color.white, Tex.Hazard(Color.Lerp(acc2, new Color(1, 0.8f, 0.2f), map.act == 1 ? 0.6f : 0.15f)), null, 0.3f, 0.35f, Color.black);
            var glow = Mats.Glow(acc); var glow2 = Mats.Glow(acc2);
            var glowDim = Mats.Glow(acc, 1, true, 1.2f);

            // 地面
            bool abyss = map.floors != null;
            if (!abyss)
            {
                var ground = Piece(T, map.half * 2 + 8, 1, map.half * 2 + 8, 0, -0.5f, 0, floorM, 0.02f, 0.25f, true);
                ground.name = "Ground";
            }
            else BuildFloating(T, map, floorM, darkM, glow, glow2, R);
            // 远处的大地（墙外）；悬浮地图则是很深的深渊底
            Piece(T, 900, 1, 900, 0, abyss ? -60f : -0.6f, 0, Mats.Lit(Color.Lerp(th.ground, Color.black, abyss ? 0.8f : 0.4f), Color.black, 0, 0.2f, 0.2f), 0, 0.02f, false);
            // 出生点地面标识
            if (map.pvp < 0)
            {
                Models.Ring(T, 4.8f, 0.12f, new Vector3(0, 0.03f, 0), Mats.Glow(acc, 0.5f));
                Models.Ring(T, 5.3f, 0.04f, new Vector3(0, 0.03f, 0), Mats.Glow(acc2, 0.35f));
            }
            else
            {
                // PVP：两边出生 / 购买区（队伍色的地面框）
                for (int tm = 1; tm <= 2; tm++)
                {
                    var bz = Sim.BuyZone(map, tm); var tcol = GameData.TeamColors[tm];
                    var gm = Mats.Glow(tcol, 0.55f);
                    Models.Box(T, 18.6f, 0.02f, 0.14f, bz.x, 0.03f, bz.z - 5.2f, gm); Models.Box(T, 18.6f, 0.02f, 0.14f, bz.x, 0.03f, bz.z + 5.2f, gm);
                    Models.Box(T, 0.14f, 0.02f, 10.4f, bz.x - 9.3f, 0.03f, bz.z, gm); Models.Box(T, 0.14f, 0.02f, 10.4f, bz.x + 9.3f, 0.03f, bz.z, gm);
                    Models.Box(T, 18f, 0.01f, 10f, bz.x, 0.015f, bz.z, Mats.Glow(tcol * 0.25f, 0.25f));
                }
            }
            Flat(T, 2.2f, 0.02f, 2.2f, 0, 0.011f, 0, Mats.Glow(acc, 0.12f)).localRotation = Quaternion.Euler(0, 45, 0);

            // 地面装饰：发光地格栅 / 警示区
            for (int i = 0; i < 10; i++)
            {
                float x = (R.Next() * 2 - 1) * (map.half - 4), z = (R.Next() * 2 - 1) * (map.half - 4);
                if (Inside(map, x, z, 1.5f)) continue;
                if (R.Next() < 0.5f)
                {
                    var g = new GameObject("vent").transform; g.SetParent(T, false); g.localPosition = new Vector3(Mathf.Round(x / 2) * 2, 0, Mathf.Round(z / 2) * 2);
                    Piece(g, 1.8f, 0.04f, 1.8f, 0, 0.02f, 0, trimM, 0.01f, 1, false);
                    for (int k = -3; k <= 3; k++) Flat(g, 1.5f, 0.02f, 0.08f, 0, 0.045f, k * 0.2f, k % 2 == 0 ? glowDim : darkM);
                }
                else
                {
                    var g = new GameObject("hazard").transform; g.SetParent(T, false); g.localPosition = new Vector3(x, 0, z);
                    float s = 2 + R.Next() * 2;
                    Flat(g, s, 0.015f, 0.18f, 0, 0.01f, s / 2, hazM); Flat(g, s, 0.015f, 0.18f, 0, 0.01f, -s / 2, hazM);
                    Flat(g, 0.18f, 0.015f, s, s / 2, 0.01f, 0, hazM); Flat(g, 0.18f, 0.015f, s, -s / 2, 0.01f, 0, hazM);
                }
            }

            // 地面分区光缝（很淡）
            var seamM = Mats.Glow(acc, 0.1f, true, 0.6f);
            for (float g = -map.half + 12; g < map.half - 4; g += 12)
            {
                Flat(T, 0.05f, 0.01f, map.half * 2, g, 0.006f, 0, seamM);
                Flat(T, map.half * 2, 0.01f, 0.05f, 0, 0.007f, g, seamM);
            }            // 各大关地面特色：霓虹 → 积水倒影；熔岩 → 发光裂缝；虚空 → 紫色裂隙
            if (map.act == 0)
            {
                var wet = Mats.Lit(GameData.Hex(0x05060a), Color.black, 0, 0.2f, 0.97f);
                for (int i = 0; i < 9; i++)
                {
                    float x = (R.Next() * 2 - 1) * (map.half - 3), z = (R.Next() * 2 - 1) * (map.half - 3);
                    if (Inside(map, x, z, 1f)) continue;
                    for (int k = 0; k < 3; k++)
                        Flat(T, 1.2f + R.Next() * 2.2f, 0.004f, 0.8f + R.Next() * 1.6f, x + (R.Next() - 0.5f) * 1.6f, 0.003f + k * 0.0005f, z + (R.Next() - 0.5f) * 1.6f, wet).localRotation = Quaternion.Euler(0, R.Next() * 180, 0);
                }
            }
            else
            {
                var crackM = map.act == 1 ? Mats.Glow(GameData.Hex(0xff5a14), 1, true, 2.2f) : Mats.Glow(Color.Lerp(acc, GameData.Hex(0xb04dff), 0.5f), 1, true, 2f);
                var crackDark = Mats.Lit(GameData.Hex(0x050307), Color.black, 0, 0, 0.1f);
                for (int i = 0; i < 12; i++)
                {
                    float x = (R.Next() * 2 - 1) * (map.half - 3), z = (R.Next() * 2 - 1) * (map.half - 3);
                    float ang = R.Next() * 360;
                    for (int s = 0; s < 5; s++)
                    {
                        if (Inside(map, x, z, 0.5f)) break;
                        float len = 0.8f + R.Next() * 1.6f;
                        ang += (R.Next() - 0.5f) * 70;
                        var dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                        float cx = x + dir.x * len / 2, cz = z + dir.z * len / 2;
                        float wdt = 0.07f + R.Next() * 0.08f;
                        Flat(T, wdt * 3, 0.006f, len + 0.1f, cx, 0.004f, cz, crackDark).localRotation = Quaternion.Euler(0, ang, 0);
                        Flat(T, wdt, 0.008f, len, cx, 0.006f, cz, crackM).localRotation = Quaternion.Euler(0, ang, 0);
                        x += dir.x * len; z += dir.z * len;
                    }
                }
                if (map.act == 1)
                {
                    // 熔岩工厂：墙外高处的传送管道与吊钩
                    for (int i = 0; i < 6; i++)
                    {
                        float zz = (R.Next() * 2 - 1) * map.half;
                        var pipe = Models.CylZ(T, 0.35f, map.half * 2 + 20, 0, 11 + R.Next() * 4, zz, darkM, 12);
                        pipe.localRotation = Quaternion.Euler(0, 90, 90);
                    }
                }
                else
                {
                    // 虚空：场地上空漂浮的碎岩
                    var rock = Mats.Lit(GameData.Hex(0x1a1528), Color.black, 0, 0.2f, 0.4f);
                    for (int i = 0; i < 14; i++)
                    {
                        var rk = Piece(T, 0.6f + R.Next() * 1.4f, 0.4f + R.Next() * 0.8f, 0.6f + R.Next() * 1.2f, (R.Next() * 2 - 1) * map.half, 9 + R.Next() * 8, (R.Next() * 2 - 1) * map.half, rock, 0.15f, 1, false);
                        rk.localRotation = Quaternion.Euler(R.Next() * 360, R.Next() * 360, R.Next() * 360);
                        rk.gameObject.AddComponent<Spinner>().speed = new Vector3(R.Next() * 10, R.Next() * 14, 0);
                    }
                }
            }
            int lampN = 0;
            foreach (var o in map.obs)
            {
                switch (o.kind)
                {
                    case "wall": if (!map.hideWalls) BuildWall(T, map, o, wallM, darkM, trimM, glow, glow2, ref lampN, acc, acc2); break;
                    case "void": break;   // 深渊：什么都不画
                    case "edge": case "lava": case "step": case "deck": case "building": case "planter": case "rubble": case "conveyor": case "bigfurnace": case "crystal":
                        BuildLayoutPiece(T, map, o, R, wallM, darkM, trimM, plateM, crateM, hazM, glow, glow2, glowDim, ref lampN, acc, acc2); break;
                    case "pillar": BuildPillar(T, o, wallM, darkM, trimM, glow, glow2, R, acc); break;
                    case "crate": BuildCrate(T, o, crateM, darkM, hazM, glow, glow2, R); break;
                    case "lowwall": BuildLowWall(T, o, wallM, darkM, hazM, glow); break;
                    case "platform": BuildPlatform(T, o, plateM, darkM, hazM, trimM, glow, glow2); break;
                    case "wreck": case "sign": case "tank": case "furnace": case "monolith": case "shard":
                        BuildSignature(T, o, R, wallM, darkM, trimM, crateM, hazM, glow, glow2, acc, acc2); break;
                    default: Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, wallM, 0.05f, 0.25f, true).name = o.kind; break;
                }
            }

            BuildSkyline(T, map, mood, R);
            BuildAmbientParticles(T, map, mood);

            // 实时反射探针（建图后渲染一次）
            var pgo = new GameObject("Reflections"); pgo.transform.SetParent(T, false); pgo.transform.localPosition = new Vector3(0, 3, 0);
            var probe = pgo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(map.half * 2 + 10, 30, map.half * 2 + 10);
            probe.boxProjection = true; probe.resolution = 128; probe.hdr = true; probe.intensity = 1;
            probe.importance = 1;
            probe.RenderProbe();
            return root;
        }

        // 悬浮地图：只在可站立的格子上铺地面，下面是岩石底座；深渊边缘一圈发光描边
        static void BuildFloating(Transform T, MapData map, Material floorM, Material darkM, Material glow, Material glow2, GameData.Rng R)
        {
            var rock = Mats.Lit(Color.Lerp(map.theme.wall, Color.black, 0.5f), Color.black, 0, 0.15f, 0.3f);
            foreach (var r in map.floors)
            {
                var c = r.center;
                Piece(T, r.width, 1, r.height, c.x, -0.5f, c.y, floorM, 0, 0.25f, true).name = "Ground";
                float depth = 3 + R.Next() * 5;
                Piece(T, r.width * 0.96f, depth, r.height * 0.96f, c.x, -1 - depth / 2, c.y, rock, 0.2f, 0.3f, false, false);
            }
            int i = 0;
            foreach (var e in map.rims)
            {
                float len = Mathf.Abs(e.bx - e.ax) + Mathf.Abs(e.bz - e.az);
                float cx = (e.ax + e.bx) / 2 - e.nx * 0.12f, cz = (e.az + e.bz) / 2 - e.nz * 0.12f;
                bool alongX = Mathf.Abs(e.bx - e.ax) > 0.01f;
                Flat(T, alongX ? len : 0.1f, 0.03f, alongX ? 0.1f : len, cx, 0.02f, cz, (i++ % 3 == 0) ? glow2 : glow);
                Piece(T, alongX ? len : 0.3f, 0.6f, alongX ? 0.3f : len, cx + e.nx * 0.27f, -0.3f, cz + e.nz * 0.27f, darkM, 0.05f, 1, false, false);
            }
        }

        // 布局里的大型结构（碰撞就是障碍物方块本身）
        static void BuildLayoutPiece(Transform T, MapData map, Obstacle o, GameData.Rng R, Material wallM, Material darkM, Material trimM, Material plateM, Material crateM, Material hazM, Material glow, Material glow2, Material glowDim, ref int lampN, Color acc, Color acc2)
        {
            var g = new GameObject(o.kind).transform; g.SetParent(T, false); g.localPosition = new Vector3(o.x, 0, o.z);
            float w = o.w, d = o.d, h = o.h;
            int lamps = lampN;
            System.Action<Color, float> Lamp = (col, y) =>
            {
                if (lamps >= 18) return; lamps++;
                var l = new GameObject("lamp").AddComponent<Light>(); l.transform.SetParent(g, false); l.transform.localPosition = new Vector3(0, y, 0);
                l.type = LightType.Point; l.color = col; l.range = 14; l.intensity = 2.2f; l.shadows = LightShadows.None;
            };
            switch (o.kind)
            {
                case "edge":   // 削角用的围墙：墙体 + 顶檐 + 灯带
                    Piece(g, w, h, d, 0, h / 2, 0, wallM, 0.04f, 0.25f, true);
                    Piece(g, w + 0.12f, 0.22f, d + 0.12f, 0, h - 0.11f, 0, trimM, 0.03f, 1, false);
                    Piece(g, w + 0.04f, 0.1f, d + 0.04f, 0, 1.25f, 0, glow, 0, 1, false, false);
                    Piece(g, w + 0.06f, 0.5f, d + 0.06f, 0, 0.25f, 0, darkM, 0.02f, 1, false);
                    break;
                case "lava":   // 熔岩池：下沉的发光熔岩面 + 黑色结壳边
                    {
                        var lava = Mats.Glow(GameData.Hex(0xff5a14), 1, true, 2.6f);
                        Flat(g, w, 0.04f, d, 0, 0.01f, 0, lava);
                        Piece(g, w + 0.3f, 0.14f, 0.3f, 0, 0.07f, d / 2, darkM, 0.03f, 1, false);
                        Piece(g, w + 0.3f, 0.14f, 0.3f, 0, 0.07f, -d / 2, darkM, 0.03f, 1, false);
                        Piece(g, 0.3f, 0.14f, d, w / 2, 0.07f, 0, darkM, 0.03f, 1, false);
                        Piece(g, 0.3f, 0.14f, d, -w / 2, 0.07f, 0, darkM, 0.03f, 1, false);
                        int crusts = Mathf.Min(8, (int)(w * d / 12));
                        for (int k = 0; k < crusts; k++) Flat(g, 0.4f + R.Next() * 1.2f, 0.05f, 0.4f + R.Next() * 1.0f, (R.Next() - 0.5f) * (w - 1), 0.03f, (R.Next() - 0.5f) * (d - 1), darkM).localRotation = Quaternion.Euler(0, R.Next() * 90, 0);
                        if (w * d > 30 && R.Next() < 0.6f) Lamp(GameData.Hex(0xff6a20), 1.2f);
                        break;
                    }
                case "step":
                    Piece(g, w, h, d, 0, h / 2, 0, plateM, 0.03f, 0.5f, true);
                    Piece(g, w + 0.02f, 0.05f, d + 0.02f, 0, h - 0.025f, 0, hazM, 0, 4, false, false);
                    break;
                case "deck":   // 高架平台：实心底座 + 钢板面 + 边缘灯带 + 栏杆柱
                    {
                        Piece(g, w, h - 0.3f, d, 0, (h - 0.3f) / 2, 0, wallM, 0.05f, 0.25f, true);
                        Piece(g, w + 0.2f, 0.3f, d + 0.2f, 0, h - 0.15f, 0, plateM, 0.04f, 0.5f, false);
                        Piece(g, w + 0.24f, 0.06f, d + 0.24f, 0, h - 0.33f, 0, glow, 0, 1, false, false);
                        bool ax = w > d; float len = ax ? w : d;
                        for (float a = -len / 2 + 2; a <= len / 2 - 2; a += 4)
                            foreach (int s in new[] { -1, 1 })
                            {
                                float px = ax ? a : s * (w / 2 + 0.05f), pz = ax ? s * (d / 2 + 0.05f) : a;
                                Piece(g, 0.3f, h - 0.4f, 0.3f, px, (h - 0.4f) / 2, pz, trimM, 0.04f, 1, false);
                            }
                        break;
                    }
                case "building":   // 街区楼房：墙体 + 一排排发光窗户 + 楼顶檐 + 屋顶设备
                    {
                        Piece(g, w, h, d, 0, h / 2, 0, wallM, 0.06f, 0.25f, true);
                        Piece(g, w + 0.3f, 0.35f, d + 0.3f, 0, h - 0.17f, 0, trimM, 0.05f, 1, false);
                        Piece(g, w + 0.1f, 0.7f, d + 0.1f, 0, 0.35f, 0, darkM, 0.03f, 1, false);
                        var win = Mats.Glow(Color.Lerp(acc2, Color.white, 0.3f), 1, true, 1.4f);
                        var winOff = Mats.Lit(GameData.Hex(0x0a0d14), GameData.Hex(0x0a0d14), 0, 0.8f, 0.9f);
                        for (float y = 2.2f; y < h - 1; y += 2.1f)
                        {
                            foreach (int s in new[] { -1, 1 })
                            {
                                for (float a = -w / 2 + 1.2f; a < w / 2 - 0.8f; a += 1.6f)
                                    Piece(g, 0.9f, 1.1f, 0.04f, a, y, s * (d / 2 + 0.02f), R.Next() < 0.35f ? win : winOff, 0, 1, false, false);
                                for (float a = -d / 2 + 1.2f; a < d / 2 - 0.8f; a += 1.6f)
                                    Piece(g, 0.04f, 1.1f, 0.9f, s * (w / 2 + 0.02f), y, a, R.Next() < 0.35f ? win : winOff, 0, 1, false, false);
                            }
                        }
                        // 楼顶：空调箱 + 天线 + 一块竖招牌
                        Piece(g, 1.4f, 0.9f, 1.0f, (R.Next() - 0.5f) * (w - 2), h + 0.45f, (R.Next() - 0.5f) * (d - 2), darkM, 0.05f, 1, false);
                        Piece(g, 0.08f, 2.5f, 0.08f, (R.Next() - 0.5f) * (w - 1), h + 1.25f, (R.Next() - 0.5f) * (d - 1), trimM, 0, 1, false);
                        if (R.Next() < 0.7f)
                        {
                            bool sx = R.Next() < 0.5f; float sgn = R.Next() < 0.5f ? 1 : -1;
                            var sp = sx ? new Vector3(sgn * (w / 2 + 0.25f), h * 0.6f, 0) : new Vector3(0, h * 0.6f, sgn * (d / 2 + 0.25f));
                            Piece(g, sx ? 0.2f : 1.2f, 3.2f, sx ? 1.2f : 0.2f, sp.x, sp.y, sp.z, darkM, 0.03f, 1, false);
                            Piece(g, sx ? 0.24f : 1.0f, 2.9f, sx ? 1.0f : 0.24f, sp.x, sp.y, sp.z, R.Next() < 0.5f ? glow : glow2, 0, 1, false, false);
                        }
                        break;
                    }
                case "planter":
                    Piece(g, w, h, d, 0, h / 2, 0, crateM, 0.08f, 1, true);
                    Flat(g, w - 0.4f, 0.05f, d - 0.4f, 0, h + 0.02f, 0, Mats.Lit(GameData.Hex(0x1d3a22), Color.black, 0, 0.1f, 0.5f));
                    Piece(g, 0.15f, 2.4f, 0.15f, 0, h + 1.2f, 0, darkM, 0, 1, false);
                    Models.Mesh(g, MeshGen.Prism(8, 0.9f, 1.4f, 0.2f, true), new Vector3(0, h + 2.6f, 0), Mats.Lit(GameData.Hex(0x234a2c), GameData.Hex(0x0a1a0c), 0, 0.1f, 0.4f));
                    break;
                case "rubble":   // 高架断口掉下来的路面碎块
                    for (int k = 0; k < 3; k++)
                    {
                        var p = Piece(g, w * (0.7f - k * 0.15f), 0.6f, d * (0.6f - k * 0.1f), (R.Next() - 0.5f) * 0.6f, 0.3f + k * 0.45f, (R.Next() - 0.5f) * 0.6f, k == 1 ? plateM : wallM, 0.05f, 0.5f, k == 0);
                        p.localRotation = Quaternion.Euler((R.Next() - 0.5f) * 14, R.Next() * 40, (R.Next() - 0.5f) * 14);
                    }
                    Piece(g, 0.12f, 1.4f, 0.12f, w * 0.3f, 1.2f, 0, trimM, 0, 1, false).localRotation = Quaternion.Euler(0, 0, 35);
                    break;
                case "conveyor":   // 传送带：底座 + 皮带 + 滚轮条纹 + 两侧警示
                    {
                        bool ax = w > d; float len = ax ? w : d;
                        Piece(g, w, h - 0.2f, d, 0, (h - 0.2f) / 2, 0, darkM, 0.05f, 1, true);
                        Piece(g, ax ? w : d * 0.8f, 0.2f, ax ? d * 0.8f : d, 0, h - 0.1f, 0, Mats.Lit(GameData.Hex(0x15161a), Color.black, 0, 0.3f, 0.5f), 0.02f, 1, false);
                        for (float a = -len / 2 + 0.4f; a < len / 2; a += 0.8f)
                            Flat(g, ax ? 0.08f : d * 0.78f, 0.02f, ax ? d * 0.78f : 0.08f, ax ? a : 0, h + 0.005f, ax ? 0 : a, trimM);
                        foreach (int s in new[] { -1, 1 })
                            Piece(g, ax ? w : 0.06f, 0.2f, ax ? 0.06f : d, ax ? 0 : s * d / 2, h - 0.35f, ax ? s * d / 2 : 0, hazM, 0, 4, false, false);
                        break;
                    }
                case "bigfurnace":   // 中央大熔炉：炉体 + 发光炉口 + 两根烟囱
                    {
                        var mouth = Mats.Glow(GameData.Hex(0xff7a20), 1, true, 3.4f);
                        Piece(g, w, h, d, 0, h / 2, 0, crateM, 0.1f, 0.5f, true);
                        Piece(g, w + 0.3f, 0.5f, d + 0.3f, 0, h * 0.35f, 0, trimM, 0.05f, 1, false);
                        Piece(g, w * 0.5f, 1.6f, 0.06f, 0, 1.3f, d / 2 + 0.02f, mouth, 0, 1, false, false);
                        Piece(g, w * 0.5f, 1.6f, 0.06f, 0, 1.3f, -d / 2 - 0.02f, mouth, 0, 1, false, false);
                        for (int k = 0; k < 6; k++) Piece(g, 0.08f, 1.6f, 0.1f, -w * 0.22f + k * w * 0.088f, 1.3f, d / 2 + 0.06f, darkM, 0, 1, false);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Models.Mesh(g, MeshGen.Prism(12, 0.7f, 5f, 0.85f, true), new Vector3(s * w * 0.3f, h + 2.5f, 0), darkM);
                            Models.Mesh(g, MeshGen.Prism(12, 0.6f, 0.06f, 1, true), new Vector3(s * w * 0.3f, h + 5.03f, 0), mouth);
                        }
                        Lamp(GameData.Hex(0xff7a30), 2.2f);
                        break;
                    }
                case "crystal":   // 晶体墙：暗色晶石主体 + 发光晶簇
                    {
                        var obs = Mats.Lit(GameData.Hex(0x120e22), GameData.Hex(0x120e22), 0, 0.35f, 0.92f);
                        var cg = Mats.Glow(Color.Lerp(acc, acc2, R.Next()), 0.9f, true, 1.8f);
                        Piece(g, w, h, d, 0, h / 2, 0, obs, 0.12f, 1, true);
                        bool ax = w > d; float len = ax ? w : d;
                        for (float a = -len / 2 + 0.6f; a < len / 2 - 0.4f; a += 0.9f + R.Next() * 0.8f)
                        {
                            float ch = 0.8f + R.Next() * 2.2f;
                            var p = Models.Mesh(g, MeshGen.Prism(5, 0.18f + R.Next() * 0.2f, ch, 0.15f, true), new Vector3(ax ? a : (R.Next() - 0.5f) * w, h + ch * 0.35f, ax ? (R.Next() - 0.5f) * d : a), R.Next() < 0.5f ? cg : obs);
                            p.localRotation = Quaternion.Euler((R.Next() - 0.5f) * 40, R.Next() * 360, (R.Next() - 0.5f) * 40);
                        }
                        Piece(g, w + 0.05f, 0.06f, d + 0.05f, 0, 0.6f, 0, cg, 0, 1, false, false);
                        break;
                    }
            }
            lampN = lamps;
        }

        static bool Inside(MapData map, float x, float z, float pad)
        {
            foreach (var o in map.obs)
                if (Mathf.Abs(x - o.x) < o.w / 2 + pad && Mathf.Abs(z - o.z) < o.d / 2 + pad) return true;
            return x * x + z * z < 36;
        }

        // 一块倒角方块（可选碰撞），返回 Transform
        public static Transform Piece(Transform p, float w, float h, float d, float x, float y, float z, Material m, float bevel, float uvPerMeter, bool collider, bool shadows = true)
        {
            var g = new GameObject("piece");
            g.transform.SetParent(p, false); g.transform.localPosition = new Vector3(x, y, z);
            g.AddComponent<MeshFilter>().sharedMesh = MeshGen.BevelBox(w, h, d, bevel, uvPerMeter);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            bool fx = Mats.IsFx(m);
            r.shadowCastingMode = shadows && !fx ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = !fx;
            if (collider) { var c = g.AddComponent<BoxCollider>(); c.size = new Vector3(w, h, d); }
            return g.transform;
        }
        static Transform Flat(Transform p, float w, float h, float d, float x, float y, float z, Material m)
        {
            return Piece(p, w, h, d, x, y, z, m, 0, 1, false, false);
        }

        // 外墙：墙体 + 踢脚 + 灯带 + 扶壁柱（带灯）+ 顶檐
        static void BuildWall(Transform T, MapData map, Obstacle o, Material wallM, Material darkM, Material trimM, Material glow, Material glow2, ref int lampN, Color acc, Color acc2)
        {
            var b = Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, wallM, 0.05f, 0.25f, true); b.name = "wall";
            bool alongX = o.w > o.d;
            float len = alongX ? o.w : o.d;
            // 朝向场地内侧的法线
            Vector3 n = alongX ? new Vector3(0, 0, -Mathf.Sign(o.z)) : new Vector3(-Mathf.Sign(o.x), 0, 0);
            Vector3 c = new Vector3(o.x, 0, o.z) + n * ((alongX ? o.d : o.w) / 2);
            Vector3 t = alongX ? Vector3.right : Vector3.forward;
            System.Func<float, float, float, float, Vector3> L = (along, up, outw, dummy) => c + t * along + n * outw + Vector3.up * up;
            System.Action<float, float, float, float, float, Material> Strip = (along, up, outw, lenA, hgt, m) =>
            {
                var p = L(along, up, outw, 0);
                float sx = alongX ? lenA : outw * 2 + 0.02f, sz = alongX ? outw * 2 + 0.02f : lenA;
                Piece(T, alongX ? lenA : Mathf.Max(0.04f, outw * 2), hgt, alongX ? Mathf.Max(0.04f, outw * 2) : lenA, p.x, p.y, p.z, m, Mathf.Min(0.02f, hgt * 0.3f), 1, false, false);
            };
            // 踢脚线与灯带（贴着内侧面）
            Strip(0, 0.3f, 0.06f, len, 0.6f, darkM);
            Strip(0, 1.2f, 0.03f, len, 0.12f, glow);
            Strip(0, o.h - 0.35f, 0.03f, len, 0.1f, glow2);
            Strip(0, o.h - 0.1f, 0.12f, len, 0.25f, trimM);
            // 扶壁柱
            float step = 7.5f;
            int cnt = Mathf.FloorToInt((len - 6) / step);
            for (int i = 0; i <= cnt; i++)
            {
                float a = -cnt * step / 2 + i * step;
                var p = L(a, o.h / 2, 0.14f, 0);
                Piece(T, alongX ? 1.1f : 0.28f, o.h, alongX ? 0.28f : 1.1f, p.x, p.y, p.z, trimM, 0.05f, 1, false);
                var sl = L(a, o.h * 0.45f, 0.29f, 0);
                Piece(T, alongX ? 0.12f : 0.03f, o.h * 0.55f, alongX ? 0.03f : 0.12f, sl.x, sl.y, sl.z, i % 2 == 0 ? glow : glow2, 0.01f, 1, false, false);
                // 灯具 + 点光源（隔一个放一盏）
                var lp = L(a, o.h - 1.6f, 0.45f, 0);
                Piece(T, alongX ? 0.6f : 0.35f, 0.18f, alongX ? 0.35f : 0.6f, lp.x, lp.y, lp.z, darkM, 0.03f, 1, false);
                Piece(T, alongX ? 0.5f : 0.25f, 0.04f, alongX ? 0.25f : 0.5f, lp.x, lp.y - 0.1f, lp.z, Mats.Glow(Color.Lerp(i % 2 == 0 ? acc : acc2, Color.white, 0.5f)), 0.01f, 1, false, false);
                // 两根扶壁之间：全息屏 / 管线
                if (i < cnt)
                {
                    float mid = a + step / 2;
                    if (i % 2 == 0 && o.h > 3.4f)
                    {
                        var hp = L(mid, 2.55f, 0.05f, 0);
                        Piece(T, alongX ? 2.3f : 0.1f, 1.35f, alongX ? 0.1f : 2.3f, hp.x, hp.y, hp.z, darkM, 0.03f, 1, false);
                        var sp2 = L(mid, 2.55f, 0.11f, 0);
                        Piece(T, alongX ? 2.1f : 0.01f, 1.15f, alongX ? 0.01f : 2.1f, sp2.x, sp2.y, sp2.z, Mats.Glow(Color.Lerp(acc2, Color.black, 0.55f), 1, true, 1.2f), 0, 1, false, false);
                        for (int k = 0; k < 5; k++)
                        {
                            float bw = 0.4f + Mathf.Abs(Mathf.Sin((i + 1) * 12.9898f + k * 78.233f)) * 1.3f;
                            var bp = L(mid - 0.95f + bw / 2, 2.98f - k * 0.2f, 0.12f, 0);
                            Piece(T, alongX ? bw : 0.01f, k == 0 ? 0.09f : 0.045f, alongX ? 0.01f : bw, bp.x, bp.y, bp.z, k == 0 ? glow : glow2, 0, 1, false, false);
                        }
                    }
                    else
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            var pp = L(mid, 2.1f + k * 0.22f, 0.12f + k * 0.02f, 0);
                            var pipe = Models.CylZ(T, 0.07f - k * 0.02f, step - 1.2f, pp.x, pp.y, pp.z, k == 0 ? trimM : darkM, 10);
                            if (alongX) pipe.localRotation = Quaternion.Euler(0, 90, 0);
                        }
                        var vb = L(mid, 1.6f, 0.1f, 0);
                        Piece(T, alongX ? 0.5f : 0.16f, 0.7f, alongX ? 0.16f : 0.5f, vb.x, vb.y, vb.z, darkM, 0.03f, 1, false);
                        var vl = L(mid, 1.75f, 0.19f, 0);
                        Piece(T, alongX ? 0.08f : 0.01f, 0.08f, alongX ? 0.01f : 0.08f, vl.x, vl.y, vl.z, glow, 0, 1, false, false);
                    }
                }                if (i % 2 == 0 && lampN < 18)
                {
                    lampN++;
                    var l = new GameObject("lamp").AddComponent<Light>();
                    l.transform.SetParent(T, false); l.transform.position = lp + n * 0.6f - Vector3.up * 0.4f;
                    l.type = LightType.Point; l.color = Color.Lerp(i % 4 == 0 ? acc : acc2, Color.white, 0.25f); l.range = 18; l.intensity = 2.1f;
                    l.shadows = LightShadows.None;
                }
            }
        }

        // ===== 各大关专属掩体：外观都收在障碍物的方块范围内，碰撞体就是那个方块 =====
        static void BuildSignature(Transform T, Obstacle o, GameData.Rng R, Material wallM, Material darkM, Material trimM, Material crateM, Material hazM, Material glow, Material glow2, Color acc, Color acc2)
        {
            var g = new GameObject(o.kind).transform; g.SetParent(T, false); g.localPosition = new Vector3(o.x, 0, o.z);
            var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, o.h / 2, 0); col.size = new Vector3(o.w, o.h, o.d);
            bool alongX = o.w >= o.d;
            float L = alongX ? o.w : o.d, W = alongX ? o.d : o.w;
            var V = new GameObject("v").transform; V.SetParent(g, false); if (!alongX) V.localRotation = Quaternion.Euler(0, 90, 0);
            // V 坐标系里：x 为长边，z 为短边
            switch (o.kind)
            {
                case "wreck": // 报废悬浮车
                    {
                        Color paint = Color.HSVToRGB(R.Next(), 0.55f, 0.35f);
                        var body = Mats.Lit(paint, Color.black, 0, 0.6f, 0.7f);
                        var car = new GameObject("car").transform; car.SetParent(V, false); car.localRotation = Quaternion.Euler(0, 0, (R.Next() - 0.5f) * 5);
                        Piece(car, L - 0.1f, 0.7f, W - 0.1f, 0, 0.5f, 0, body, 0.12f, 1, false);
                        Piece(car, L * 0.45f, 0.5f, W * 0.82f, -L * 0.05f, 1.1f, 0, body, 0.1f, 1, false).localRotation = Quaternion.Euler(0, 0, -4);
                        Piece(car, L * 0.36f, 0.36f, W * 0.84f, -L * 0.05f, 1.12f, 0, Mats.Glow(Color.Lerp(acc, Color.black, 0.6f), 1, true, 1.1f), 0.05f, 1, false, false);
                        Piece(car, 0.06f, 0.12f, W * 0.7f, L / 2 - 0.06f, 0.6f, 0, Mats.Glow(GameData.Hex(0xfff0d0), 1, true, 2.2f), 0.02f, 1, false, false);
                        Piece(car, 0.06f, 0.1f, W * 0.7f, -L / 2 + 0.06f, 0.62f, 0, Mats.Glow(GameData.Hex(0xff2a3a), 1, true, 2.5f), 0.02f, 1, false, false);
                        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
                                Piece(car, 0.6f, 0.16f, 0.5f, sx * (L / 2 - 0.45f), 0.1f, sz * (W / 2 - 0.3f), darkM, 0.05f, 1, false);
                        Piece(car, L - 0.2f, 0.04f, 0.04f, 0, 0.82f, W / 2 - 0.04f, glow2, 0, 1, false, false);
                        Piece(car, L - 0.2f, 0.04f, 0.04f, 0, 0.82f, -W / 2 + 0.04f, glow2, 0, 1, false, false);
                        break;
                    }
                case "sign": // 倒下一半的全息广告牌
                    {
                        foreach (int s in new[] { -1, 1 }) Piece(V, 0.3f, o.h, 0.3f, s * (L / 2 - 0.25f), o.h / 2, 0, trimM, 0.04f, 1, false);
                        Piece(V, L - 0.3f, o.h * 0.62f, 0.32f, 0, o.h * 0.6f, 0, darkM, 0.05f, 1, false);
                        Piece(V, L - 0.3f, 0.35f, W, 0, 0.18f, 0, trimM, 0.05f, 1, false);
                        var scr = Mats.Glow(Color.Lerp(acc2, Color.black, 0.45f), 1, true, 1.3f);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Piece(V, L - 0.6f, o.h * 0.52f, 0.02f, 0, o.h * 0.6f, s * 0.17f, scr, 0, 1, false, false);
                            for (int k = 0; k < 4; k++)
                            {
                                float bw = 0.6f + R.Next() * (L - 1.8f);
                                Piece(V, bw, k == 0 ? 0.22f : 0.08f, 0.02f, -L / 2 + 0.5f + bw / 2, o.h * 0.78f - k * 0.3f, s * 0.185f, k == 0 ? glow : glow2, 0, 1, false, false);
                            }
                        }
                        Piece(V, L - 0.2f, 0.06f, 0.36f, 0, o.h * 0.91f + 0.04f, 0, glow, 0.01f, 1, false, false);
                        break;
                    }
                case "tank": // 熔炉储罐
                    {
                        float r = Mathf.Min(o.w, o.d) / 2;
                        var metal = Mats.Lit(GameData.Hex(0x3a2a22), Color.black, 0, 0.8f, 0.5f);
                        Piece(V, o.w, 0.45f, o.d, 0, 0.225f, 0, darkM, 0.06f, 1, false);
                        Models.Mesh(V, MeshGen.Prism(20, r * 0.97f, o.h - 1.1f, 1, true), new Vector3(0, 0.45f + (o.h - 1.1f) / 2, 0), metal);
                        Models.Mesh(V, MeshGen.Prism(20, r * 0.97f, 0.65f, 0.55f, true), new Vector3(0, o.h - 0.65f + 0.325f, 0), metal);
                        for (int k = 0; k < 3; k++) Models.Mesh(V, MeshGen.Prism(20, r, 0.12f, 1, true), new Vector3(0, 0.9f + k * (o.h - 2f) / 2, 0), trimM);
                        Models.Mesh(V, MeshGen.Prism(20, r * 0.985f, 0.3f, 1, false), new Vector3(0, o.h * 0.42f, 0), hazM);
                        var hot = Mats.Glow(GameData.Hex(0xff6a1a), 1, true, 2.6f);
                        Piece(V, 0.12f, (o.h - 1.6f) * 0.8f, 0.05f, 0, 0.45f + (o.h - 1.1f) / 2, r * 0.97f, hot, 0.01f, 1, false, false);
                        Piece(V, 0.12f, (o.h - 1.6f) * 0.8f, 0.05f, 0, 0.45f + (o.h - 1.1f) / 2, -r * 0.97f, hot, 0.01f, 1, false, false);
                        Models.Sph(V, 0.09f, r * 0.7f, o.h - 0.2f, 0, Mats.Glow(GameData.Hex(0xff3a1a), 1, true, 4f));
                        break;
                    }
                case "furnace": // 冶炼炉：发光炉口 + 烟囱
                    {
                        Piece(V, L, o.h - 0.3f, W, 0, (o.h - 0.3f) / 2, 0, crateM, 0.08f, 1, false);
                        Piece(V, L + 0.0f, 0.3f, W, 0, o.h - 0.15f, 0, trimM, 0.05f, 1, false);
                        var mouth = Mats.Glow(GameData.Hex(0xff7a20), 1, true, 3.2f);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Piece(V, L * 0.42f, 0.7f, 0.04f, 0, 0.9f, s * (W / 2 + 0.005f), mouth, 0.01f, 1, false, false);
                            for (int k = 0; k < 4; k++) Piece(V, 0.05f, 0.7f, 0.06f, -L * 0.16f + k * L * 0.105f, 0.9f, s * (W / 2 + 0.01f), darkM, 0, 1, false);
                            Piece(V, L * 0.9f, 0.18f, 0.05f, 0, o.h * 0.68f, s * (W / 2 + 0.01f), hazM, 0, 4, false, false);
                        }
                        Models.Mesh(V, MeshGen.Prism(10, 0.32f, 1.2f, 0.85f, true), new Vector3(L * 0.3f, o.h + 0.5f, 0), darkM);
                        Models.Mesh(V, MeshGen.Prism(10, 0.27f, 0.05f, 1, true), new Vector3(L * 0.3f, o.h + 1.12f, 0), mouth);
                        break;
                    }
                case "monolith": // 虚空方尖碑 + 漂浮晶体
                    {
                        var obs = Mats.Lit(GameData.Hex(0x0c0a16), GameData.Hex(0x0c0a16), 0, 0.3f, 0.92f);
                        Piece(V, o.w, o.h - 0.4f, o.d, 0, (o.h - 0.4f) / 2, 0, obs, 0.08f, 1, false);
                        Models.Mesh(V, MeshGen.Prism(4, Mathf.Min(o.w, o.d) * 0.7f, 0.4f, 0.05f, true), new Vector3(0, o.h - 0.2f, 0), obs).localRotation = Quaternion.Euler(0, 45, 0);
                        foreach (int s in new[] { -1, 1 })
                            for (int k = 0; k < 5; k++) Piece(V, k % 2 == 0 ? 0.5f : 0.25f, 0.06f, 0.02f, (R.Next() - 0.5f) * 0.6f, 0.8f + k * 0.9f, s * (W / 2 + 0.005f), k % 2 == 0 ? glow : glow2, 0, 1, false, false);
                        var cr = Models.Crystal(V, 0.3f, 1.1f, Mats.Glow(Color.Lerp(acc, Color.white, 0.3f), 1, true, 2.2f));
                        cr.localPosition = new Vector3(0, o.h + 0.8f, 0);
                        cr.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 40, 0);
                        break;
                    }
                case "shard": // 虚空碎岩 + 晶簇
                    {
                        var rock = Mats.Lit(GameData.Hex(0x1a1528), Color.black, 0, 0.2f, 0.4f);
                        Piece(V, L, 1.15f, W, 0, 0.575f, 0, rock, 0.25f, 1, false);
                        Piece(V, L * 0.6f, 0.4f, W * 0.7f, -L * 0.12f, 1.25f, 0.05f, rock, 0.15f, 1, false).localRotation = Quaternion.Euler(0, 12, 4);
                        var cm = Mats.Glow(Color.Lerp(acc, acc2, R.Next()), 1, true, 2f);
                        for (int k = 0; k < 4; k++)
                        {
                            var c = Models.Crystal(V, 0.12f + R.Next() * 0.1f, 0.6f + R.Next() * 0.7f, cm);
                            c.localPosition = new Vector3((R.Next() - 0.5f) * L * 0.6f, 1.1f, (R.Next() - 0.5f) * W * 0.5f);
                            c.localRotation = Quaternion.Euler((R.Next() - 0.5f) * 40, R.Next() * 360, (R.Next() - 0.5f) * 40);
                        }
                        break;
                    }
            }
        }
        static void Edges(Transform T, Obstacle o, float y, Material m, float e = 0.05f)
        {
            Piece(T, o.w + e, e, e, o.x, y, o.z - o.d / 2, m, 0, 1, false, false);
            Piece(T, o.w + e, e, e, o.x, y, o.z + o.d / 2, m, 0, 1, false, false);
            Piece(T, e, e, o.d + e, o.x - o.w / 2, y, o.z, m, 0, 1, false, false);
            Piece(T, e, e, o.d + e, o.x + o.w / 2, y, o.z, m, 0, 1, false, false);
        }

        // 立柱：底座 + 主体 + 发光竖槽 + 顶盖
        static void BuildPillar(Transform T, Obstacle o, Material wallM, Material darkM, Material trimM, Material glow, Material glow2, GameData.Rng R, Color acc)
        {
            var b = Piece(T, o.w, o.h, o.d, o.x, o.h / 2, o.z, wallM, 0.08f, 0.25f, true); b.name = "pillar";
            Piece(T, o.w + 0.24f, 0.45f, o.d + 0.24f, o.x, 0.225f, o.z, darkM, 0.06f, 1, false);
            Piece(T, o.w + 0.18f, 0.32f, o.d + 0.18f, o.x, o.h - 0.16f, o.z, trimM, 0.05f, 1, false);
            Edges(T, o, o.h + 0.01f, glow);
            var m = R.Next() < 0.5f ? glow : glow2;
            float sh = o.h * 0.55f, sy = 0.45f + 0.4f + sh / 2;
            for (int s = -1; s <= 1; s += 2)
            {
                Piece(T, 0.1f, sh, 0.03f, o.x + o.w * 0.25f * s, sy, o.z - o.d / 2 - 0.012f, m, 0.01f, 1, false, false);
                Piece(T, 0.1f, sh, 0.03f, o.x + o.w * 0.25f * s, sy, o.z + o.d / 2 + 0.012f, m, 0.01f, 1, false, false);
                Piece(T, 0.03f, sh, 0.1f, o.x - o.w / 2 - 0.012f, sy, o.z + o.d * 0.25f * s, m, 0.01f, 1, false, false);
                Piece(T, 0.03f, sh, 0.1f, o.x + o.w / 2 + 0.012f, sy, o.z + o.d * 0.25f * s, m, 0.01f, 1, false, false);
            }
            // 中段一圈金属箍
            Piece(T, o.w + 0.08f, 0.22f, o.d + 0.08f, o.x, o.h * 0.38f, o.z, darkM, 0.03f, 1, false);
        }

        // 货箱：箱体 + 金属框 + 警示条 + 状态灯
        static void BuildCrate(Transform T, Obstacle o, Material crateM, Material darkM, Material hazM, Material glow, Material glow2, GameData.Rng R)
        {
            var b = Piece(T, o.w - 0.06f, o.h - 0.04f, o.d - 0.06f, o.x, o.h / 2 - 0.02f, o.z, crateM, 0.06f, 1, false);
            b.name = "crate";
            var col = b.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(o.w, o.h, o.d); col.center = new Vector3(0, 0.02f, 0);
            float f = 0.09f, hw = o.w / 2 - f / 2, hd = o.d / 2 - f / 2;
            foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                    Piece(T, f, o.h, f, o.x + sx * hw, o.h / 2, o.z + sz * hd, darkM, 0.02f, 1, false);
            foreach (var y in new[] { f / 2, o.h - f / 2 })
            {
                Piece(T, o.w, f, f, o.x, y, o.z - hd, darkM, 0.02f, 1, false); Piece(T, o.w, f, f, o.x, y, o.z + hd, darkM, 0.02f, 1, false);
                Piece(T, f, f, o.d, o.x - hw, y, o.z, darkM, 0.02f, 1, false); Piece(T, f, f, o.d, o.x + hw, y, o.z, darkM, 0.02f, 1, false);
            }
            // 侧面警示条 + 竖肋
            if (R.Next() < 0.5f) Piece(T, o.w * 0.7f, 0.16f, 0.02f, o.x, o.h * 0.5f, o.z - o.d / 2 + 0.02f, hazM, 0, 4, false, false);
            else Piece(T, 0.02f, 0.16f, o.d * 0.7f, o.x - o.w / 2 + 0.02f, o.h * 0.5f, o.z, hazM, 0, 4, false, false);
            Piece(T, 0.14f, 0.05f, 0.14f, o.x + hw - 0.12f, o.h + 0.01f, o.z + hd - 0.12f, R.Next() < 0.5f ? glow : glow2, 0.01f, 1, false, false);
        }

        // 矮墙：底座 + 窄一点的上部 + 顶部灯带 + 警示带
        static void BuildLowWall(Transform T, Obstacle o, Material wallM, Material darkM, Material hazM, Material glow)
        {
            bool alongX = o.w > o.d;
            var b = Piece(T, o.w, o.h * 0.62f, o.d, o.x, o.h * 0.31f, o.z, wallM, 0.06f, 0.25f, false); b.name = "lowwall";
            var col = b.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(o.w, o.h, o.d); col.center = new Vector3(0, o.h * 0.19f, 0);
            float tw = alongX ? o.w : o.w * 0.78f, td = alongX ? o.d * 0.78f : o.d;
            Piece(T, tw, o.h * 0.38f, td, o.x, o.h * 0.81f, o.z, darkM, 0.05f, 1, false);
            if (alongX)
            {
                Piece(T, o.w - 0.1f, 0.06f, 0.03f, o.x, o.h - 0.12f, o.z - td / 2 - 0.01f, glow, 0, 1, false, false);
                Piece(T, o.w - 0.1f, 0.06f, 0.03f, o.x, o.h - 0.12f, o.z + td / 2 + 0.01f, glow, 0, 1, false, false);
                Piece(T, o.w - 0.3f, 0.2f, o.d + 0.02f, o.x, 0.25f, o.z, hazM, 0, 4, false, false);
            }
            else
            {
                Piece(T, 0.03f, 0.06f, o.d - 0.1f, o.x - tw / 2 - 0.01f, o.h - 0.12f, o.z, glow, 0, 1, false, false);
                Piece(T, 0.03f, 0.06f, o.d - 0.1f, o.x + tw / 2 + 0.01f, o.h - 0.12f, o.z, glow, 0, 1, false, false);
                Piece(T, o.w + 0.02f, 0.2f, o.d - 0.3f, o.x, 0.25f, o.z, hazM, 0, 4, false, false);
            }
        }

        // 平台：顶板（花纹钢板）+ 内收的下部 + 边缘灯带 + 警示边 + 角柱
        static void BuildPlatform(Transform T, Obstacle o, Material plateM, Material darkM, Material hazM, Material trimM, Material glow, Material glow2)
        {
            var top = Piece(T, o.w, 0.35f, o.d, o.x, o.h - 0.175f, o.z, plateM, 0.04f, 0.5f, false); top.name = "platform";
            var col = top.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(o.w, o.h, o.d); col.center = new Vector3(0, -(o.h - 0.35f) / 2, 0);
            Piece(T, o.w - 0.4f, o.h - 0.35f, o.d - 0.4f, o.x, (o.h - 0.35f) / 2, o.z, darkM, 0.04f, 1, false);
            foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                    Piece(T, 0.5f, o.h - 0.35f, 0.5f, o.x + sx * (o.w / 2 - 0.25f), (o.h - 0.35f) / 2, o.z + sz * (o.d / 2 - 0.25f), trimM, 0.05f, 1, false);
            Edges(T, o, o.h + 0.005f, glow, 0.06f);
            Piece(T, o.w + 0.02f, 0.12f, o.d + 0.02f, o.x, o.h - 0.25f, o.z, hazM, 0, 4, false, false);
            Piece(T, o.w - 0.5f, 0.05f, o.d - 0.5f, o.x, 0.6f, o.z, glow2, 0, 1, false, false);
        }

        // 远景：城市天际线 / 工业烟囱 / 虚空浮岛 + 漂浮晶体
        static void BuildSkyline(Transform T, MapData map, Mood mood, GameData.Rng R)
        {
            var winTex = Tex.Windows();
            var dark = Mats.Surf("sky" + map.act, Color.Lerp(map.theme.wall, Color.black, 0.6f), null, null, 0.3f, 0.3f,
                Color.Lerp(mood.accent2, Color.white, 0.5f) * (map.act == 2 ? 0.5f : 1.4f), winTex);
            dark.mainTextureScale = new Vector2(1, 1);
            var tipM = Mats.Glow(map.act == 1 ? GameData.Hex(0xff5a1a) : GameData.Hex(0xff3d5a));
            int n = map.act == 2 ? 26 : 56;
            for (int i = 0; i < n; i++)
            {
                float a = R.Next() * Mathf.PI * 2, d = map.half + 40 + R.Next() * 150;
                float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
                if (map.act == 2)
                {
                    // 浮岛
                    float s = 6 + R.Next() * 18; float y = 10 + R.Next() * 40;
                    var rock = Piece(T, s, s * 0.45f, s * 0.8f, x, y, z, Mats.Lit(GameData.Hex(0x1a1430), GameData.Hex(0x3a1a70), 0.3f, 0.1f, 0.2f), s * 0.15f, 0.1f, false, false);
                    rock.localRotation = Quaternion.Euler(R.Next() * 20 - 10, R.Next() * 360, R.Next() * 20 - 10);
                    var cr = Models.Crystal(T, s * 0.3f, s * 0.9f, Mats.Glow(R.Next() < 0.5f ? map.theme.accent : mood.accent2, 1, true, 3f));
                    cr.localPosition = new Vector3(x, y + s * 0.4f, z);
                    cr.localRotation = Quaternion.Euler(R.Next() * 30 - 15, R.Next() * 360, R.Next() * 30 - 15);
                    continue;
                }
                float w = 6 + R.Next() * 14, h = 25 + R.Next() * R.Next() * 110;
                var t = Piece(T, w, h, w * (0.6f + R.Next() * 0.8f), x, h / 2 - 1, z, dark, 0.2f, 0.06f, false, false);
                t.localRotation = Quaternion.Euler(0, R.Next() * 90, 0);
                if (map.act == 1 && R.Next() < 0.45f)
                {
                    // 烟囱
                    var ch = new GameObject("chimney").transform; ch.SetParent(T, false); ch.localPosition = new Vector3(x + w * 0.2f, h + 6, z);
                    var mf = ch.gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = MeshGen.Prism(10, 1.4f, 14, 0.8f);
                    var mr = ch.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = dark; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Piece(T, 2.4f, 0.4f, 2.4f, x + w * 0.2f, h + 13, z, tipM, 0.1f, 1, false, false);
                }
                else if (R.Next() < 0.6f) Piece(T, 0.6f, 0.6f, 0.6f, x, h - 0.4f, z, tipM, 0.1f, 1, false, false);
            }
            // 漂浮晶体
            for (int i = 0; i < 30; i++)
            {
                float a = R.Next() * Mathf.PI * 2, d = map.half + 15 + R.Next() * 45;
                var cr = Models.Crystal(T, 0.4f + R.Next() * 1.2f, 1.5f + R.Next() * 3.5f, Mats.Glow(R.Next() < 0.6f ? map.theme.accent : mood.accent2, 1, true, 2.2f));
                cr.localPosition = new Vector3(Mathf.Cos(a) * d, 12 + R.Next() * 30, Mathf.Sin(a) * d);
                cr.localRotation = Quaternion.Euler(R.Next() * 180, R.Next() * 180, R.Next() * 180);
                cr.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 6 + R.Next() * 14, 0);
            }
        }

        // 浮尘 / 余烬 / 星尘
        static void BuildAmbientParticles(Transform T, MapData map, Mood mood)
        {
            var go = new GameObject("Ambient"); go.transform.SetParent(T, false); go.transform.localPosition = new Vector3(0, 5, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 10;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8, 14);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, map.act == 2 ? 0.12f : 0.08f);
            main.maxParticles = 600; main.simulationSpace = ParticleSystemSimulationSpace.World;
            Color c = map.act == 1 ? GameData.Hex(0xff8a3d) : map.act == 2 ? mood.accent2 : Color.Lerp(mood.accent2, Color.white, 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(c * 1.2f, Color.Lerp(c, Color.white, 0.5f) * 0.8f);
            main.gravityModifier = map.act == 1 ? -0.02f : 0;
            var em = ps.emission; em.rateOverTime = 45;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(map.half * 2, 10, map.half * 2);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.Particle(Tex.Soft(), true, "ambient");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
        }
    }

    // 简单旋转
    public class Spinner : MonoBehaviour
    {
        public Vector3 speed;
        void Update() { transform.Rotate(speed * Time.deltaTime, Space.World); }
    }
}
