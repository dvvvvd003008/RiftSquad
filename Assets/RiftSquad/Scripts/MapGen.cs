// 裂隙小队 · 地图布局生成：每一大关有 2~3 种完全不同的布局 + 首领层专属场地。
// 所有东西仍然是轴对齐方块（主机模拟的碰撞 / 视线 / 落脚逻辑不变）：
//   wall / edge  —— 高墙（edge 用来把方形场地切成圆形、八边形、长方形等）
//   void / lava  —— 深渊 / 熔岩：挡住移动，但不挡子弹与视线（见 Obstacle.Hole）
//   step         —— 台阶（每级 0.4 米，玩家可以走上去）；deck / platform —— 高台 / 高架路面
//   building / conveyor / bigfurnace / crystal —— 各关专属的大型结构
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public class Rim { public float ax, az, bx, bz, nx, nz; }   // 深渊边缘线段，n = 指向深渊的方向

    public static partial class GameData
    {
        public static readonly string[][] LayoutNames =
        {
            new[] { "霓虹街区", "断裂高架" },
            new[] { "传送带厂房", "熔岩沟渠" },
            new[] { "浮空群岛", "环形竞技场", "晶体迷宫" },
        };

        public static int forceLayout = -1;   // 测试用：强制某种布局

        class LGen
        {
            public MapData m; public Rng R; public float half;
            public void Add(float x, float z, float w, float d, float h, string kind) { m.obs.Add(new Obstacle { x = x, z = z, w = w, d = d, h = h, kind = kind }); }
            // 能否在这里放一个随机掩体（离出生点、首领空地、边界、其它物体都有距离）
            public bool Free(float x, float z, float w, float d, float gap = 2.2f)
            {
                if (Mathf.Sqrt(x * x + z * z) < 9 + Mathf.Max(w, d) / 2) return false;
                if (m.boss && Mathf.Sqrt(x * x + (z - 18) * (z - 18)) < 8 + Mathf.Max(w, d) / 2) return false;
                if (Mathf.Abs(x) + w / 2 > half - 2 || Mathf.Abs(z) + d / 2 > half - 2) return false;
                foreach (var o in m.obs)
                {
                    if (o.kind == "wall") continue;
                    float g = o.Hole || o.kind == "edge" ? 1.2f : gap;
                    if (Mathf.Abs(o.x - x) < (o.w + w) / 2 + g && Mathf.Abs(o.z - z) < (o.d + d) / 2 + g) return false;
                }
                return true;
            }
            // 用一张「是否为可站立地面」的遮罩生成深渊 / 边墙（按行合并成长条，减少障碍物数量）
            public void Mask(float cell, Func<float, float, bool> solid, string kind, float h, bool floors)
            {
                int n = Mathf.CeilToInt(half * 2 / cell); float x0 = -n * cell / 2;
                var s = new bool[n, n];
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) s[i, j] = solid(x0 + (i + 0.5f) * cell, x0 + (j + 0.5f) * cell);
                for (int j = 0; j < n; j++)
                {
                    float z = x0 + (j + 0.5f) * cell;
                    for (int i = 0; i < n;)
                    {
                        bool v = s[i, j]; int st = i; while (i < n && s[i, j] == v) i++;
                        float xa = x0 + st * cell, xb = x0 + i * cell;
                        if (!v) Add((xa + xb) / 2, z, xb - xa, cell, h, kind);
                        else if (floors) m.floors.Add(new Rect(xa, z - cell / 2, xb - xa, cell));
                    }
                }
                if (!floors) return;
                // 深渊边缘：可站立格子与深渊格子之间的边，合并成连续线段
                Func<int, int, bool> S = (i, j) => i >= 0 && j >= 0 && i < n && j < n && s[i, j];
                for (int j = 0; j < n; j++)
                    foreach (int dj in new[] { -1, 1 })
                        for (int i = 0; i < n;)
                        {
                            if (!(S(i, j) && !S(i, j + dj))) { i++; continue; }
                            int st = i; while (i < n && S(i, j) && !S(i, j + dj)) i++;
                            float ez = x0 + (j + (dj > 0 ? 1 : 0)) * cell;
                            m.rims.Add(new Rim { ax = x0 + st * cell, az = ez, bx = x0 + i * cell, bz = ez, nx = 0, nz = dj });
                        }
                for (int i = 0; i < n; i++)
                    foreach (int di in new[] { -1, 1 })
                        for (int j = 0; j < n;)
                        {
                            if (!(S(i, j) && !S(i + di, j))) { j++; continue; }
                            int st = j; while (j < n && S(i, j) && !S(i + di, j)) j++;
                            float ex = x0 + (i + (di > 0 ? 1 : 0)) * cell;
                            m.rims.Add(new Rim { ax = ex, az = x0 + st * cell, bx = ex, bz = x0 + j * cell, nx = di, nz = 0 });
                        }
            }
            // 楼梯：(x,z) 是高台边缘，dir 指向高台外侧；紧挨高台的一级最高，往外每级降 0.4 米
            public void Stairs(float x, float z, Vector2 dir, float width, float topH, float run = 0.9f)
            {
                bool ax = Mathf.Abs(dir.x) > 0.5f;
                for (int k = 1; topH - 0.4f * k > 0.2f; k++)
                {
                    var p = new Vector2(x, z) + dir * ((k - 0.5f) * run);
                    Add(p.x, p.y, ax ? run : width, ax ? width : run, topH - 0.4f * k, "step");
                }
            }
            // 原来的随机掩体（每关的专属掩体比例更高），数量由布局决定
            public void Fill(int count, float sigChance = 0.35f, bool crates = true)
            {
                int tries = 0, added = 0;
                while (added < count && tries++ < 500)
                {
                    float k = R.Next(); float w, d, h; string kind;
                    if (k < 0.3f) { w = 2 + R.Next() * 2; d = w; h = 4 + R.Next() * 4; kind = "pillar"; }
                    else if (k < 0.65f) { if (!crates) continue; w = 1.6f; d = 1.6f; h = 1.2f; kind = "crate"; }
                    else { bool hz = R.Next() < 0.5f; w = hz ? 5 + R.Next() * 5 : 1.2f; d = hz ? 1.2f : 5 + R.Next() * 5; h = 1.5f; kind = "lowwall"; }
                    if (R.Next() < sigChance)
                    {
                        bool alt = R.Next() < 0.5f;
                        switch (m.act)
                        {
                            case 0: if (alt) { w = 2.2f; d = 4.4f; h = 1.4f; kind = "wreck"; } else { w = 4.6f; d = 0.7f; h = 3.6f; kind = "sign"; } break;
                            case 1: if (alt) { w = 3f; d = 3f; h = 4.2f; kind = "tank"; } else { w = 3.2f; d = 2.6f; h = 2.8f; kind = "furnace"; } break;
                            default: if (alt) { w = 1.6f; d = 1.6f; h = 6.5f; kind = "monolith"; } else { w = 3.2f; d = 2.4f; h = 1.5f; kind = "shard"; } break;
                        }
                        if (R.Next() < 0.5f) { float tmp = w; w = d; d = tmp; }
                    }
                    float x = (R.Next() * 2 - 1) * (half - 4), z = (R.Next() * 2 - 1) * (half - 4);
                    if (!Free(x, z, w, d)) continue;
                    Add(x, z, w, d, h, kind); added++;
                }
            }
            public float Rnd(float a, float b) { return a + (b - a) * R.Next(); }
        }

        static void Layout(MapData m, Rng R)
        {
            var g = new LGen { m = m, R = R, half = m.half };
            if (m.boss) { m.layout = m.act == 0 ? "霓虹广场（首领）" : m.act == 1 ? "熔炉核心（首领）" : "裂隙圆盘（首领）"; BossArena(g); return; }
            int n = LayoutNames[m.act].Length;
            R.Next();
            // 相邻两层一定不重复：按层号轮换
            int pick = (m.floor - 1) % n;
            if (forceLayout >= 0) pick = forceLayout % n;
            m.layoutId = pick; m.layout = LayoutNames[m.act][pick];
            switch (m.act * 10 + pick)
            {
                case 0: CityGrid(g); break;
                case 1: Overpass(g); break;
                case 10: ConveyorHall(g); break;
                case 11: LavaChannels(g); break;
                case 20: Islands(g); break;
                case 21: RingArena(g); break;
                default: CrystalMaze(g); break;
            }
        }

        // ---------- 霓虹废墟 · 街区：楼块 + 小巷 + 中央广场 ----------
        static void CityGrid(LGen g)
        {
            float H = g.half;
            foreach (int bx in new[] { -1, 0, 1 })
                foreach (int bz in new[] { -1, 0, 1 })
                {
                    if (bx == 0 && bz == 0) continue;
                    float off = H * 0.62f, big = H * 0.36f;
                    float cx = bx * off, cz = bz * off, sx = bx == 0 ? 10 : big, sz = bz == 0 ? 10 : big;
                    cx += g.Rnd(-1.5f, 1.5f); cz += g.Rnd(-1.5f, 1.5f);
                    float h = g.Rnd(6.5f, 11f);
                    int style = (int)(g.R.Next() * 4);
                    if (style == 0) g.Add(cx, cz, sx, sz, h, "building");
                    else if (style == 1)   // 中间一条小巷（沿 x）
                    { float a = (sz - 3.6f) / 2; g.Add(cx, cz - (a + 3.6f) / 2, sx, a, h, "building"); g.Add(cx, cz + (a + 3.6f) / 2, sx, a, h * g.Rnd(0.7f, 1.1f), "building"); }
                    else if (style == 2)   // 中间一条小巷（沿 z）
                    { float a = (sx - 3.6f) / 2; g.Add(cx - (a + 3.6f) / 2, cz, a, sz, h, "building"); g.Add(cx + (a + 3.6f) / 2, cz, a, sz, h * g.Rnd(0.7f, 1.1f), "building"); }
                    else                   // L 形：缺一个角，缺口放矮楼
                    {
                        g.Add(cx - sx / 4, cz, sx / 2, sz, h, "building"); g.Add(cx + sx / 4, cz - sz / 4, sx / 2, sz / 2, h * 0.8f, "building");
                        g.Add(cx + sx / 4, cz + sz / 4, sx / 2 - 1.5f, sz / 2 - 1.5f, 2.2f, "platform");
                    }
                }
            // 广场四角的花坛矮墙
            foreach (var p in new[] { new Vector2(-10, -10), new Vector2(10, -10), new Vector2(-10, 10), new Vector2(10, 10) })
                g.Add(p.x, p.y, 3.2f, 3.2f, 1.1f, "planter");
            g.Fill(10, 0.6f);
        }

        // ---------- 霓虹废墟 · 断裂高架：两段抬高的路面（带台阶）+ 削角的场地 ----------
        static void Overpass(LGen g)
        {
            float H = g.half;
            g.Mask(2, (x, z) => Mathf.Abs(x) + Mathf.Abs(z) < H * 1.55f, "edge", 7, false);   // 八边形场地
            float zA = g.Rnd(12, 15), zB = -g.Rnd(12, 15);
            // 北段：x ∈ [-24, 6]，东端下台阶
            g.Add(-9, zA, 30, 6, 2.4f, "deck"); g.Stairs(6, zA, Vector2.right, 6, 2.4f);
            // 南段：x ∈ [-4, 24]，西端下台阶
            g.Add(10, zB, 28, 6, 2.4f, "deck"); g.Stairs(-4, zB, Vector2.left, 6, 2.4f);
            // 断口掉下来的残块 / 报废车
            g.Add(-9 + g.Rnd(-8, 8), zA - 6.6f, 3, 4, 1.6f, "rubble"); g.Add(10 + g.Rnd(-8, 8), zB + 6.6f, 3, 4, 1.6f, "rubble");
            g.Fill(14, 0.55f);
        }

        // ---------- 熔岩工厂 · 传送带厂房：长条传送带 + 侧面高架走道（两端台阶）+ 大熔炉 ----------
        static void ConveyorHall(LGen g)
        {
            float H = g.half;
            g.Mask(2, (x, z) => Mathf.Abs(z) < H * 0.74f, "edge", 8, false);   // 长方形厂房
            float zl = H * 0.74f;
            foreach (float z in new[] { -9.5f, 9.5f })
            {
                float gap = g.Rnd(-3, 3);
                g.Add(-(H + 6 + gap) / 2 - 1, z, H - 6 - gap - 2, 2.4f, 1.1f, "conveyor");
                g.Add((H + 6 - gap) / 2 + 1, z, H - 6 + gap - 2, 2.4f, 1.1f, "conveyor");
            }
            // 北侧高架走道
            float cz = zl - 1.6f;
            g.Add(0, cz, 34, 4.4f, 2.4f, "deck"); g.Stairs(17, cz - 0.4f, Vector2.right, 3.6f, 2.4f); g.Stairs(-17, cz - 0.4f, Vector2.left, 3.6f, 2.4f);
            // 南侧大熔炉（贴着厂房南墙）
            g.Add(g.Rnd(-8, 8), -zl + 2.2f, 8, 5.4f, 6.5f, "bigfurnace");
            g.Fill(9, 0.6f);
        }

        // ---------- 熔岩工厂 · 熔岩沟渠：两条熔岩河 + 几座桥 + 零散熔岩池 ----------
        static void LavaChannels(LGen g)
        {
            float H = g.half;
            g.Mask(2, (x, z) => Mathf.Abs(x) + Mathf.Abs(z) < H * 1.6f, "edge", 8, false);
            foreach (float zc in new[] { -16f, 16f })
            {
                float z = zc + g.Rnd(-1.5f, 1.5f);
                // 2~3 座桥（宽 4 米）
                var bridges = new List<float> { g.Rnd(-H + 8, -8), g.Rnd(4, H - 8) };
                if (g.R.Next() < 0.6f) bridges.Add(g.Rnd(-3, 3));
                bridges.Sort();
                float x = -H;
                foreach (float b in bridges) { if (b - 2 - x > 1) g.Add((x + b - 2) / 2, z, b - 2 - x, 4.5f, 0.25f, "lava"); x = b + 2; }
                if (H - x > 1) g.Add((x + H) / 2, z, H - x, 4.5f, 0.25f, "lava");
            }
            for (int i = 0; i < 3; i++)
            {
                float w = g.Rnd(3, 5), d = g.Rnd(3, 5), x = g.Rnd(-H + 6, H - 6), z = g.Rnd(-8, 8);
                if (g.Free(x, z, w, d, 3)) g.Add(x, z, w, d, 0.25f, "lava");
            }
            g.Fill(13, 0.55f);
        }

        // ---------- 虚空之境 · 浮空群岛：中央大岛 + 外围小岛 + 桥 ----------
        static void Islands(LGen g)
        {
            g.m.floors = new List<Rect>(); g.m.hideWalls = true;
            float H = g.half;
            var isl = new List<Vector3> { new Vector3(0, 0, 12.5f) };
            int k = 5 + (int)(g.R.Next() * 2); float a0 = g.R.Next() * 6.28f;
            for (int i = 0; i < k; i++)
            {
                float a = a0 + i * 6.283f / k + g.Rnd(-0.2f, 0.2f), dist = g.Rnd(22, 25);
                isl.Add(new Vector3(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist, g.Rnd(6.5f, 8.5f)));
            }
            var br = new List<Vector4>();
            for (int i = 1; i < isl.Count; i++)
            {
                br.Add(new Vector4(0, 0, isl[i].x, isl[i].y));
                int j = i % (isl.Count - 1) + 1;
                if (g.R.Next() < 0.5f) br.Add(new Vector4(isl[i].x, isl[i].y, isl[j].x, isl[j].y));
            }
            g.Mask(2, (x, z) =>
            {
                foreach (var c in isl) if ((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y) < c.z * c.z) return true;
                foreach (var b in br) if (SegDist(x, z, b) < 2.4f) return true;
                return false;
            }, "void", 0.25f, true);
            g.Fill(12, 0.6f);
        }

        // ---------- 虚空之境 · 环形竞技场：圆形场地 + 内圈方尖碑 + 外圈几个深渊缺口 ----------
        static void RingArena(LGen g)
        {
            g.m.floors = new List<Rect>(); g.m.hideWalls = true;
            float H = g.half, R0 = H - 3;
            var pits = new List<Vector3>();
            for (int i = 0; i < 4; i++) { float a = i * 1.5708f + 0.785f + g.Rnd(-0.3f, 0.3f); pits.Add(new Vector3(Mathf.Cos(a) * 22, Mathf.Sin(a) * 22, g.Rnd(3, 4.2f))); }
            g.Mask(2, (x, z) =>
            {
                if (x * x + z * z > R0 * R0) return false;
                foreach (var p in pits) if ((x - p.x) * (x - p.x) + (z - p.y) * (z - p.y) < p.z * p.z) return false;
                return true;
            }, "void", 0.25f, true);
            int n = 8; float off = g.R.Next() * 0.8f;
            for (int i = 0; i < n; i++) { float a = off + i * 6.283f / n; g.Add(Mathf.Cos(a) * 15, Mathf.Sin(a) * 15, 2, 2, 7, "monolith"); }
            g.Fill(10, 0.5f);
        }

        // ---------- 虚空之境 · 晶体迷宫：两圈带缺口的晶体墙 + 削角场地 ----------
        static void CrystalMaze(LGen g)
        {
            g.m.floors = new List<Rect>(); g.m.hideWalls = true;
            float H = g.half;
            g.Mask(2, (x, z) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < H - 2 && Mathf.Abs(x) + Mathf.Abs(z) < H * 1.5f, "void", 0.25f, true);
            foreach (float r in new[] { 14f, 24f })
            {
                int doors = r < 20 ? 4 : 6;
                // 方环四条边，每条边切成若干段，随机留出 5.5 米宽的门
                for (int side = 0; side < 4; side++)
                {
                    float seg = r < 20 ? 7 : 8; int cnt = Mathf.RoundToInt(r * 2 / seg);
                    int door = (int)(g.R.Next() * cnt), door2 = doors > 4 ? (door + cnt / 2) % cnt : -1;
                    for (int i = 0; i < cnt; i++)
                    {
                        if (i == door || i == door2) continue;
                        float t = -r + (i + 0.5f) * (r * 2 / cnt), L = r * 2 / cnt - 0.4f;
                        float x = side < 2 ? t : (side == 2 ? -r : r), z = side < 2 ? (side == 0 ? -r : r) : t;
                        if (g.m.boss && Mathf.Abs(x) < 8 && Mathf.Abs(z - 18) < 8) continue;
                        g.Add(x, z, side < 2 ? L : 1.3f, side < 2 ? 1.3f : L, 3.4f, "crystal");
                    }
                }
            }
            g.Fill(8, 0.6f);
        }

        // ---------- 首领层专属场地 ----------
        static void BossArena(LGen g)
        {
            float H = g.half;
            if (g.m.act == 0)
            {   // 霓虹广场：圆形场地 + 四根巨柱 + 一圈矮掩体
                g.Mask(2, (x, z) => x * x + z * z < (H - 1) * (H - 1), "edge", 9, false);
                foreach (var p in new[] { new Vector2(-15, -13), new Vector2(15, -13), new Vector2(-17, 9), new Vector2(17, 9) }) g.Add(p.x, p.y, 4, 4, 9, "pillar");
                for (int i = 0; i < 6; i++) { float a = i * 1.047f + 0.52f; var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 24; if (p.y > 10 && Mathf.Abs(p.x) < 9) continue; g.Add(p.x, p.y, Mathf.Abs(p.x) > Mathf.Abs(p.y) ? 1.2f : 5, Mathf.Abs(p.x) > Mathf.Abs(p.y) ? 5 : 1.2f, 1.5f, "lowwall"); }
            }
            else if (g.m.act == 1)
            {   // 熔炉核心：八边形 + 四角熔岩池 + 两侧高台（带台阶）
                g.Mask(2, (x, z) => Mathf.Abs(x) + Mathf.Abs(z) < H * 1.45f, "edge", 9, false);
                foreach (var p in new[] { new Vector2(-19, -19), new Vector2(19, -19), new Vector2(-21, 19), new Vector2(21, 19) }) g.Add(p.x, p.y, 7, 7, 0.25f, "lava");
                foreach (int s in new[] { -1, 1 }) { g.Add(s * 25, -3, 5, 10, 2.4f, "deck"); g.Stairs(s * 25, 2, Vector2.up, 5, 2.4f); }
                g.Add(0, -24, 6, 4, 6, "bigfurnace");
            }
            else
            {   // 裂隙圆盘：中央大圆盘 + 四个卫星平台 + 桥
                g.m.floors = new List<Rect>(); g.m.hideWalls = true;
                var sat = new List<Vector2>(); for (int i = 0; i < 4; i++) { float a = i * 1.5708f + 0.785f; sat.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 31); }
                g.Mask(2, (x, z) =>
                {
                    if (x * x + z * z < 26 * 26) return true;
                    foreach (var s in sat) { if ((x - s.x) * (x - s.x) + (z - s.y) * (z - s.y) < 5.5f * 5.5f) return true; if (SegDist(x, z, new Vector4(0, 0, s.x, s.y)) < 2.2f) return true; }
                    return false;
                }, "void", 0.25f, true);
                foreach (var p in new[] { new Vector2(-12, -10), new Vector2(12, -10), new Vector2(0, -18) }) g.Add(p.x, p.y, 1.8f, 1.8f, 6.5f, "monolith");
            }
            g.Fill(4, 0.4f);
        }

        static float SegDist(float x, float z, Vector4 s)
        {
            var a = new Vector2(s.x, s.y); var b = new Vector2(s.z, s.w); var p = new Vector2(x, z);
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
