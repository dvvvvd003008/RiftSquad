// 裂隙小队 · PVP 武器枪模：11 把枪各自独立的造型（全部原创，程序生成）。
// 坐标约定与 Guns.cs 一致：+Z 枪口方向，+Y 向上；rig.gun 下挂枪体零件，手臂挂在根节点。
using UnityEngine;

namespace RiftSquad
{
    public static partial class Models
    {
        static Transform Bx(Transform p, float w, float h, float d, float x, float y, float z, Material m, float ex = 0, float ey = 0, float ez = 0)
        {
            var t = Box(p, w, h, d, x, y, z, m);
            if (ex != 0 || ey != 0 || ez != 0) t.localRotation = Quaternion.Euler(ex, ey, ez);
            return t;
        }

        public static Color WeaponAccent(int wid)
        {
            switch (wid)
            {
                case 0: return GameData.Hex(0x5ad8ff);
                case 1: return GameData.Hex(0xffc24a);
                case 2: return GameData.Hex(0xff8a3a);
                case 3: return GameData.Hex(0xffd21a);
                case 4: return GameData.Hex(0xff4a3a);
                case 5: return GameData.Hex(0xff6a2a);
                case 6: return GameData.Hex(0x7aff9a);
                case 7: return GameData.Hex(0xd36aff);
                case 8: return GameData.Hex(0x6ae0ff);
                case 9: return GameData.Hex(0x9a8aff);
                case 11: return GameData.Hex(0x4affd2);
                case 12: return GameData.Hex(0xff5ad8);
                default: return GameData.Hex(0xff7a1a);
            }
        }

        public static GunRig PvpViewModel(int wid, int cid, bool hands = true)
        {
            var w = GameData.Weapon(wid);
            var c = GameData.Chars[Mathf.Clamp(cid, 0, GameData.Chars.Length - 1)];
            var g = new GameObject("ViewModelPvp");
            var rig = g.AddComponent<GunRig>(); rig.kind = w.kind; rig.wid = wid; rig.style = w.style;
            var T = g.transform;
            var G = new GameObject("gun").transform; G.SetParent(T, false); rig.gun = G;
            var acc = WeaponAccent(wid);
            var dark = MetalSurf(GameData.Hex(0x16181e), 0.8f, 0.7f, Color.black);
            var mid = MetalSurf(GameData.Hex(0x3a3e4a), 0.85f, 0.62f, Color.black);
            var steel = MetalSurf(GameData.Hex(0x9298a4), 0.95f, 0.82f, Color.black);
            var chrome = MetalSurf(GameData.Hex(0xc8ccd4), 1f, 0.92f, Color.black);
            var poly = MetalSurf(GameData.Hex(0x23262e), 0.1f, 0.3f, Color.black);
            var wood = MetalSurf(GameData.Hex(0x6a3c1e), 0.05f, 0.42f, Color.black);
            var woodD = MetalSurf(GameData.Hex(0x4a2812), 0.05f, 0.38f, Color.black);
            var paint = Paint(acc, 0.55f);
            var glow = Mats.Glow(acc, 1, true, 1.7f);
            var glowHot = Mats.Glow(Color.Lerp(acc, Color.white, 0.5f), 1, true, 4f);
            var lens = Mats.Glow(Color.Lerp(acc, GameData.Hex(0x40c0ff), 0.6f), 0.2f);
            var brass = Mats.Lit(GameData.Hex(0xc9a24a), Color.black, 0, 0.9f, 0.7f);
            var red = Mats.Glow(GameData.Hex(0xff2a2a), 1, true, 5f);
            float mz = 0.6f, gripAng = 14; bool pistol = w.pistol;
            switch (w.style)
            {
                // ---------- P9「信标」：紧凑聚合物手枪 ----------
                case WStyle.Starter:
                    {
                        rig.slide = Pivot(G, Vector3.zero, s =>
                        {
                            Box(s, 0.05f, 0.055f, 0.27f, 0, 0.045f, 0.1f, mid);
                            Box(s, 0.052f, 0.012f, 0.2f, 0, 0.068f, 0.12f, dark);
                            for (int i = 0; i < 5; i++) Box(s, 0.053f, 0.04f, 0.005f, 0, 0.045f, -0.02f + i * 0.012f, dark);
                            Box(s, 0.053f, 0.004f, 0.12f, 0, 0.03f, 0.16f, glow);
                            Box(s, 0.01f, 0.012f, 0.01f, 0.013f, 0.078f, -0.018f, dark); Box(s, 0.01f, 0.012f, 0.01f, -0.013f, 0.078f, -0.018f, dark);
                            Sph(s, 0.003f, 0.013f, 0.085f, -0.018f, glowHot); Sph(s, 0.003f, -0.013f, 0.085f, -0.018f, glowHot);
                            Box(s, 0.007f, 0.014f, 0.01f, 0, 0.079f, 0.225f, dark); Sph(s, 0.0035f, 0, 0.087f, 0.225f, glowHot);
                            Box(s, 0.004f, 0.018f, 0.04f, 0.026f, 0.05f, 0.07f, steel);   // 抛壳窗
                        });
                        CylZ(G, 0.012f, 0.02f, 0, 0.048f, 0.24f, steel);
                        Box(G, 0.046f, 0.034f, 0.24f, 0, 0.0f, 0.09f, poly);
                        Box(G, 0.03f, 0.008f, 0.08f, 0, -0.019f, 0.17f, dark);                // 下导轨
                        Box(G, 0.008f, 0.008f, 0.07f, 0, -0.04f, 0.06f, poly);
                        Box(G, 0.008f, 0.03f, 0.008f, 0, -0.028f, 0.095f, poly);
                        Box(G, 0.004f, 0.022f, 0.004f, 0, -0.025f, 0.06f, steel);            // 扳机
                        Bx(G, 0.046f, 0.17f, 0.068f, 0, -0.1f, -0.02f, poly, 14);
                        foreach (int sd in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Bx(G, 0.003f, 0.016f, 0.05f, sd * 0.024f, -0.06f - i * 0.03f, -0.012f - i * 0.008f, dark, 14);
                        Bx(G, 0.048f, 0.006f, 0.05f, 0, -0.06f, -0.01f, glow, 14);
                        rig.mag = Pivot(G, new Vector3(0, -0.19f, -0.042f), t => { Box(t, 0.036f, 0.13f, 0.052f, 0, 0.065f, 0.0f, dark); Box(t, 0.044f, 0.02f, 0.064f, 0, 0, 0, poly); Box(t, 0.045f, 0.004f, 0.06f, 0, -0.006f, 0, glow); });
                        rig.mag.localRotation = Quaternion.Euler(14, 0, 0);
                        rig.sightY = 0.088f;
                        rig.eject = Pivot(G, new Vector3(0.03f, 0.05f, 0.07f), t => { });
                        rig.gripR = new Vector3(0, -0.095f, -0.02f); rig.gripL = new Vector3(-0.012f, -0.13f, 0.005f); gripAng = 12; rig.hipAdj = new Vector3(-0.045f, 0.055f, 0.05f);
                        mz = 0.255f; break;
                    }
                // ---------- R50「雷鸣」：大口径重手枪（棱角套筒 + 顶部泄气孔） ----------
                case WStyle.Deagle:
                    {
                        rig.slide = Pivot(G, Vector3.zero, s =>
                        {
                            Box(s, 0.066f, 0.075f, 0.34f, 0, 0.052f, 0.13f, dark);
                            Bx(s, 0.03f, 0.03f, 0.34f, 0.024f, 0.082f, 0.13f, dark, 0, 0, 45);   // 斜切顶边
                            Bx(s, 0.03f, 0.03f, 0.34f, -0.024f, 0.082f, 0.13f, dark, 0, 0, 45);
                            Box(s, 0.044f, 0.02f, 0.3f, 0, 0.094f, 0.14f, mid);
                            for (int i = 0; i < 4; i++) Box(s, 0.024f, 0.006f, 0.02f, 0, 0.105f, 0.15f + i * 0.035f, glow);
                            for (int i = 0; i < 6; i++) Box(s, 0.068f, 0.05f, 0.006f, 0, 0.05f, -0.025f + i * 0.013f, mid);
                            Box(s, 0.069f, 0.006f, 0.2f, 0, 0.03f, 0.17f, MetalSurf(acc * 0.8f, 0.9f, 0.8f, acc * 0.2f));   // 金色饰条
                            Box(s, 0.012f, 0.016f, 0.012f, 0.016f, 0.108f, -0.022f, dark); Box(s, 0.012f, 0.016f, 0.012f, -0.016f, 0.108f, -0.022f, dark);
                            Box(s, 0.008f, 0.02f, 0.012f, 0, 0.11f, 0.285f, dark); Sph(s, 0.004f, 0, 0.121f, 0.285f, glowHot);
                        });
                        Box(G, 0.04f, 0.04f, 0.02f, 0, 0.055f, 0.305f, steel);   // 多边形枪管口
                        CylZ(G, 0.011f, 0.022f, 0, 0.055f, 0.31f, dark, 6);
                        Box(G, 0.058f, 0.045f, 0.29f, 0, 0.0f, 0.12f, mid);
                        Box(G, 0.06f, 0.012f, 0.1f, 0, -0.02f, 0.2f, dark);
                        Box(G, 0.01f, 0.01f, 0.08f, 0, -0.045f, 0.09f, mid); Box(G, 0.01f, 0.035f, 0.01f, 0, -0.03f, 0.128f, mid);
                        Box(G, 0.018f, 0.024f, 0.02f, 0, 0.05f, -0.048f, steel);   // 击锤
                        Bx(G, 0.06f, 0.2f, 0.085f, 0, -0.11f, -0.01f, poly, 12);
                        foreach (int sd in new[] { -1, 1 }) Bx(G, 0.005f, 0.14f, 0.062f, sd * 0.032f, -0.105f, -0.014f, MetalSurf(acc * 0.75f, 0.9f, 0.8f, Color.black), 12);
                        rig.mag = Pivot(G, new Vector3(0, -0.205f, -0.032f), t => { Box(t, 0.046f, 0.15f, 0.07f, 0, 0.075f, 0, dark); Box(t, 0.054f, 0.026f, 0.082f, 0, 0, 0, dark); Box(t, 0.056f, 0.005f, 0.084f, 0, -0.01f, 0, glow); });
                        rig.mag.localRotation = Quaternion.Euler(12, 0, 0);
                        rig.sightY = 0.12f;
                        rig.eject = Pivot(G, new Vector3(0.036f, 0.065f, 0.08f), t => { });
                        rig.gripR = new Vector3(0, -0.1f, -0.015f); rig.gripL = new Vector3(-0.012f, -0.14f, 0.005f); gripAng = 12; rig.hipAdj = new Vector3(-0.045f, 0.045f, 0.03f);
                        mz = 0.33f; break;
                    }
                // ---------- M6「荒原」：西部单动左轮（侧摆弹巢 + 胡桃木握把） ----------
                case WStyle.Revolver:
                    {
                        Box(G, 0.042f, 0.075f, 0.13f, 0, 0.03f, -0.005f, chrome);
                        Box(G, 0.044f, 0.02f, 0.13f, 0, 0.075f, -0.005f, steel);
                        Box(G, 0.032f, 0.036f, 0.26f, 0, 0.055f, 0.19f, chrome);                       // 长枪管
                        Box(G, 0.012f, 0.012f, 0.26f, 0, 0.078f, 0.19f, steel);                         // 枪管顶筋
                        for (int i = 0; i < 3; i++) Box(G, 0.034f, 0.004f, 0.02f, 0, 0.07f, 0.12f + i * 0.08f, MetalSurf(acc * 0.8f, 0.9f, 0.8f, Color.black));
                        Box(G, 0.022f, 0.022f, 0.12f, 0, 0.022f, 0.125f, steel);                         // 退壳杆护套
                        Box(G, 0.006f, 0.022f, 0.016f, 0, 0.094f, 0.31f, dark); Sph(G, 0.003f, 0, 0.106f, 0.31f, glowHot);
                        CylZ(G, 0.01f, 0.01f, 0, 0.055f, 0.322f, dark);
                        // 弹巢：挂在摆臂（crane）上，换弹时向左下方摆出
                        rig.crane = Pivot(G, new Vector3(-0.012f, 0.0f, 0.03f), cr =>
                        {
                            Box(cr, 0.01f, 0.012f, 0.06f, 0.006f, 0.012f, 0.02f, steel);
                            rig.cyl = Pivot(cr, new Vector3(0.012f, 0.038f, 0.0f), cy =>
                            {
                                CylZ(cy, 0.038f, 0.075f, 0, 0, 0, chrome, 12);
                                for (int i = 0; i < 6; i++)
                                {
                                    float a = i * Mathf.PI / 3;
                                    Bx(cy, 0.01f, 0.012f, 0.06f, Mathf.Cos(a) * 0.036f, Mathf.Sin(a) * 0.036f, 0, dark, 0, 0, a * Mathf.Rad2Deg);
                                    CylZ(cy, 0.008f, 0.004f, Mathf.Cos(a + 0.52f) * 0.022f, Mathf.Sin(a + 0.52f) * 0.022f, -0.038f, brass, 8);
                                }
                                CylZ(cy, 0.012f, 0.078f, 0, 0, 0, steel, 8);
                            });
                        });
                        rig.hammer = Pivot(G, new Vector3(0, 0.06f, -0.065f), t => { Bx(t, 0.012f, 0.035f, 0.016f, 0, 0.012f, -0.008f, steel, -25); Box(t, 0.016f, 0.008f, 0.02f, 0, 0.03f, -0.018f, dark); });
                        Box(G, 0.008f, 0.008f, 0.06f, 0, -0.03f, 0.025f, chrome); Bx(G, 0.008f, 0.03f, 0.008f, 0, -0.018f, 0.055f, chrome);
                        Box(G, 0.004f, 0.02f, 0.004f, 0, -0.015f, 0.02f, steel);
                        Bx(G, 0.04f, 0.13f, 0.058f, 0, -0.065f, -0.075f, wood, 24);
                        Bx(G, 0.042f, 0.045f, 0.055f, 0, -0.135f, -0.11f, wood, 42);
                        foreach (int sd in new[] { -1, 1 }) { Bx(G, 0.003f, 0.1f, 0.04f, sd * 0.021f, -0.07f, -0.08f, woodD, 24); Sph(G, 0.006f, sd * 0.022f, -0.06f, -0.075f, brass); }
                        rig.sightY = 0.1f;
                        rig.eject = Pivot(G, new Vector3(0, 0.038f, -0.04f), t => { });
                        rig.gripR = new Vector3(0, -0.08f, -0.065f); rig.gripL = new Vector3(-0.012f, -0.12f, -0.045f); gripAng = 20; rig.hipAdj = new Vector3(-0.045f, 0.05f, 0.06f);
                        // 速装器（左手拿着，平时藏起来）
                        rig.loose = Pivot(T, new Vector3(-0.1f, -0.25f, 0.0f), t =>
                        {
                            CylZ(t, 0.03f, 0.02f, 0, 0, 0, dark, 10); Box(t, 0.014f, 0.014f, 0.03f, 0, 0, -0.022f, poly);
                            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; CylZ(t, 0.0075f, 0.045f, Mathf.Cos(a) * 0.022f, Mathf.Sin(a) * 0.022f, 0.03f, brass, 8); }
                        });
                        mz = 0.33f; break;
                    }
                // ---------- K9「蜂刺」：黑黄冲锋枪（前置拉机柄 + 垂直握把） ----------
                case WStyle.Smg:
                    {
                        Box(G, 0.056f, 0.075f, 0.3f, 0, 0.022f, 0.04f, dark);
                        Box(G, 0.058f, 0.03f, 0.22f, 0, 0.05f, 0.06f, paint);
                        for (int i = 0; i < 4; i++) Bx(G, 0.06f, 0.012f, 0.03f, 0, 0.03f, -0.07f + i * 0.06f, MetalSurf(GameData.Hex(0xffd21a), 0.3f, 0.5f, Color.black), 0, 0, 0);
                        Box(G, 0.05f, 0.052f, 0.13f, 0, 0.03f, 0.25f, poly);
                        foreach (int sd in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Box(G, 0.004f, 0.016f, 0.016f, sd * 0.026f, 0.035f, 0.2f + i * 0.03f, dark);
                        CylZ(G, 0.011f, 0.07f, 0, 0.03f, 0.35f, steel); CylZ(G, 0.016f, 0.03f, 0, 0.03f, 0.385f, dark, 8);
                        Box(G, 0.03f, 0.008f, 0.26f, 0, 0.064f, 0.08f, mid);
                        // 小型反射瞄具
                        Box(G, 0.036f, 0.016f, 0.05f, 0, 0.077f, 0.04f, dark);
                        foreach (int sd in new[] { -1, 1 }) Box(G, 0.005f, 0.035f, 0.01f, sd * 0.016f, 0.1f, 0.05f, dark);
                        Box(G, 0.036f, 0.005f, 0.012f, 0, 0.118f, 0.05f, dark);
                        Box(G, 0.028f, 0.03f, 0.002f, 0, 0.1f, 0.05f, lens); Sph(G, 0.0025f, 0, 0.1f, 0.05f, red);
                        rig.bolt = Pivot(G, new Vector3(-0.03f, 0.055f, 0.22f), t => { Box(t, 0.014f, 0.012f, 0.03f, -0.006f, 0, 0, dark); Box(t, 0.02f, 0.006f, 0.006f, -0.014f, 0, 0.012f, MetalSurf(GameData.Hex(0xffd21a), 0.3f, 0.5f, Color.black)); });
                        Bx(G, 0.04f, 0.11f, 0.05f, 0, -0.075f, -0.045f, poly, 15);
                        Box(G, 0.008f, 0.008f, 0.06f, 0, -0.03f, 0.0f, poly);
                        Bx(G, 0.03f, 0.085f, 0.032f, 0, -0.04f, 0.23f, poly, 5);                          // 垂直握把
                        for (int i = 0; i < 3; i++) Box(G, 0.032f, 0.004f, 0.034f, 0, -0.02f - i * 0.022f, 0.232f, MetalSurf(GameData.Hex(0xffd21a), 0.3f, 0.5f, Color.black));
                        Box(G, 0.01f, 0.05f, 0.21f, 0.035f, 0.0f, -0.03f, dark);                          // 折叠枪托（贴右侧）
                        Box(G, 0.012f, 0.07f, 0.02f, 0.035f, -0.01f, 0.08f, dark);
                        rig.mag = Pivot(G, new Vector3(0, -0.015f, 0.12f), t => { Bx(t, 0.03f, 0.17f, 0.042f, 0, -0.085f, 0.004f, dark, -4); Box(t, 0.032f, 0.01f, 0.044f, 0, -0.165f, 0.01f, MetalSurf(GameData.Hex(0xffd21a), 0.3f, 0.5f, Color.black)); Box(t, 0.032f, 0.004f, 0.03f, 0, -0.05f, 0.0f, glow); });
                        rig.sightY = 0.1f;
                        rig.eject = Pivot(G, new Vector3(0.035f, 0.035f, 0.08f), t => { });
                        rig.gripR = new Vector3(0, -0.075f, -0.045f); rig.gripL = new Vector3(0, -0.04f, 0.23f); gripAng = 15; rig.hipAdj = new Vector3(-0.012f, 0.018f, 0.03f);
                        mz = 0.4f; break;
                    }
                // ---------- S12「破门者」：泵动霰弹枪（管状弹仓 + 木质护木 + 侧边弹托） ----------
                case WStyle.Pump:
                    {
                        Box(G, 0.06f, 0.085f, 0.26f, 0, 0.022f, 0.02f, dark);
                        Box(G, 0.062f, 0.02f, 0.24f, 0, 0.07f, 0.02f, mid);
                        Box(G, 0.004f, 0.03f, 0.08f, 0.031f, 0.03f, 0.04f, steel);
                        CylZ(G, 0.016f, 0.5f, 0, 0.05f, 0.38f, steel);
                        CylZ(G, 0.017f, 0.44f, 0, 0.008f, 0.34f, dark);
                        Box(G, 0.022f, 0.05f, 0.02f, 0, 0.03f, 0.56f, dark);   // 弹仓箍
                        Sph(G, 0.006f, 0, 0.073f, 0.62f, glowHot);
                        Box(G, 0.01f, 0.006f, 0.4f, 0, 0.069f, 0.38f, glow);
                        rig.pump = Pivot(G, new Vector3(0, 0.008f, 0.36f), t =>
                        {
                            Box(t, 0.062f, 0.058f, 0.18f, 0, 0, 0, wood);
                            for (int i = 0; i < 7; i++) Box(t, 0.064f, 0.006f, 0.008f, 0, -0.01f, -0.07f + i * 0.023f, woodD);
                            foreach (int sd in new[] { -1, 1 }) Box(t, 0.008f, 0.008f, 0.22f, sd * 0.024f, 0.03f, -0.12f, steel);
                        });
                        // 侧边弹托（左侧，镜头能看见）
                        Box(G, 0.008f, 0.05f, 0.11f, -0.034f, 0.025f, 0.02f, poly);
                        for (int i = 0; i < 4; i++) { var sh = CylZ(G, 0.01f, 0.055f, -0.044f, 0.025f, -0.025f + i * 0.03f, i < 3 ? brass : MetalSurf(GameData.Hex(0xd23a2a), 0.2f, 0.5f, Color.black), 8); sh.localRotation = Quaternion.Euler(0, 0, 0); }
                        Bx(G, 0.052f, 0.09f, 0.32f, 0, -0.025f, -0.27f, wood, -7);
                        Bx(G, 0.046f, 0.1f, 0.06f, 0, -0.07f, -0.08f, wood, 26);
                        Box(G, 0.056f, 0.13f, 0.025f, 0, -0.045f, -0.43f, poly);
                        Box(G, 0.008f, 0.008f, 0.07f, 0, -0.03f, -0.0f, steel); Bx(G, 0.008f, 0.03f, 0.008f, 0, -0.018f, 0.032f, steel);
                        rig.loose = Pivot(T, new Vector3(-0.1f, -0.25f, 0.1f), t => { CylZ(t, 0.011f, 0.06f, 0, 0, 0, MetalSurf(GameData.Hex(0xd23a2a), 0.2f, 0.5f, Color.black), 8); CylZ(t, 0.0115f, 0.016f, 0, 0, -0.03f, brass, 8); });
                        rig.sightY = 0.075f;
                        rig.eject = Pivot(G, new Vector3(0.04f, 0.035f, 0.04f), t => { });
                        rig.gripR = new Vector3(0, -0.08f, -0.075f); rig.gripL = new Vector3(0, -0.005f, 0.36f); gripAng = 22; rig.hipAdj = new Vector3(-0.012f, 0.025f, 0);
                        mz = 0.64f; break;
                    }
                // ---------- AK-7「动能」：木质护木 + 弯弹匣 + 导气管 + 斜切制退器 ----------
                case WStyle.AK:
                    {
                        Box(G, 0.064f, 0.075f, 0.34f, 0, 0.022f, 0.04f, dark);
                        Box(G, 0.058f, 0.032f, 0.3f, 0, 0.072f, 0.02f, mid);
                        for (int i = 0; i < 6; i++) Box(G, 0.06f, 0.004f, 0.006f, 0, 0.089f, -0.09f + i * 0.045f, dark);
                        Box(G, 0.004f, 0.025f, 0.09f, 0.033f, 0.04f, 0.09f, steel);
                        Box(G, 0.03f, 0.022f, 0.05f, 0, 0.098f, 0.2f, dark);                                // 表尺
                        Box(G, 0.07f, 0.058f, 0.21f, 0, 0.006f, 0.32f, wood);                               // 下护木
                        for (int i = 0; i < 3; i++) Box(G, 0.072f, 0.012f, 0.012f, 0, -0.005f, 0.26f + i * 0.05f, woodD);
                        Box(G, 0.072f, 0.005f, 0.17f, 0, -0.018f, 0.32f, glow);
                        Box(G, 0.05f, 0.035f, 0.16f, 0, 0.072f, 0.31f, wood);                               // 上护木
                        CylZ(G, 0.012f, 0.1f, 0, 0.07f, 0.44f, steel);                                      // 导气管
                        CylZ(G, 0.012f, 0.22f, 0, 0.025f, 0.52f, steel);
                        Box(G, 0.03f, 0.075f, 0.028f, 0, 0.06f, 0.56f, dark);                               // 准星座
                        Box(G, 0.006f, 0.02f, 0.006f, 0, 0.105f, 0.56f, dark); Sph(G, 0.0035f, 0, 0.116f, 0.56f, glowHot);
                        Box(G, 0.034f, 0.034f, 0.07f, 0, 0.026f, 0.65f, dark);
                        Bx(G, 0.036f, 0.02f, 0.03f, 0, 0.046f, 0.67f, dark, -30);                           // 斜切
                        Bx(G, 0.05f, 0.085f, 0.3f, 0, -0.012f, -0.27f, wood, -6);                           // 木托
                        Bx(G, 0.052f, 0.02f, 0.28f, 0, 0.026f, -0.26f, woodD, -6);
                        Box(G, 0.054f, 0.12f, 0.02f, 0, -0.03f, -0.42f, dark);
                        Bx(G, 0.044f, 0.13f, 0.058f, 0, -0.075f, -0.05f, woodD, 16);
                        Box(G, 0.01f, 0.01f, 0.085f, 0, -0.03f, 0.03f, dark); Bx(G, 0.01f, 0.028f, 0.01f, 0, -0.02f, 0.074f, dark);
                        rig.mag = Pivot(G, new Vector3(0, -0.018f, 0.1f), t =>
                        {
                            var mm = MetalSurf(GameData.Hex(0x7a3a1c), 0.3f, 0.5f, Color.black);
                            Bx(t, 0.038f, 0.07f, 0.074f, 0, -0.035f, 0.0f, mm, -8);
                            Bx(t, 0.038f, 0.07f, 0.074f, 0, -0.095f, 0.016f, mm, -20);
                            Bx(t, 0.038f, 0.07f, 0.074f, 0, -0.152f, 0.046f, mm, -33);
                            for (int i = 0; i < 3; i++) Bx(t, 0.04f, 0.006f, 0.078f, 0, -0.03f - i * 0.06f, 0.0f + i * 0.02f, dark, -8 - i * 12);
                            Bx(t, 0.04f, 0.004f, 0.05f, 0, -0.12f, 0.03f, glow, -26);
                        });
                        rig.bolt = Pivot(G, new Vector3(0.042f, 0.038f, 0.12f), t => { Box(t, 0.022f, 0.012f, 0.014f, 0.006f, 0, 0, steel); Sph(t, 0.009f, 0.02f, 0, 0, steel); });
                        rig.sightY = 0.112f;
                        rig.eject = Pivot(G, new Vector3(0.05f, 0.04f, 0.09f), t => { });
                        rig.gripR = new Vector3(0, -0.08f, -0.05f); rig.gripL = new Vector3(0, -0.0f, 0.33f); gripAng = 15; rig.hipAdj = new Vector3(-0.015f, 0.02f, 0);
                        mz = 0.69f; break;
                    }
                // ---------- R4「游侠」：平顶导轨 + 全息瞄具 + 伸缩托 ----------
                case WStyle.M4:
                    {
                        var tan = MetalSurf(GameData.Hex(0x8a7a5a), 0.25f, 0.45f, Color.black);
                        Box(G, 0.06f, 0.06f, 0.3f, 0, 0.042f, 0.04f, dark);
                        Box(G, 0.056f, 0.052f, 0.2f, 0, -0.008f, 0.0f, tan);
                        Box(G, 0.03f, 0.012f, 0.64f, 0, 0.078f, 0.2f, mid);
                        for (int i = 0; i < 20; i++) Box(G, 0.034f, 0.007f, 0.01f, 0, 0.086f, -0.08f + i * 0.03f, dark);
                        Box(G, 0.064f, 0.064f, 0.3f, 0, 0.032f, 0.37f, poly);
                        foreach (int sd in new[] { -1, 1 }) { Box(G, 0.006f, 0.012f, 0.28f, sd * 0.034f, 0.032f, 0.37f, mid); Box(G, 0.004f, 0.005f, 0.2f, sd * 0.036f, 0.014f, 0.38f, glow); }
                        CylZ(G, 0.011f, 0.18f, 0, 0.032f, 0.6f, steel);
                        CylZ(G, 0.016f, 0.05f, 0, 0.032f, 0.7f, dark, 8);
                        for (int i = 0; i < 3; i++) { float a = i * 120; var sl = Box(G, 0.004f, 0.034f, 0.03f, 0, 0.032f, 0.705f, poly); sl.localRotation = Quaternion.Euler(0, 0, a); }
                        // 全息瞄具
                        Box(G, 0.05f, 0.022f, 0.08f, 0, 0.096f, 0.05f, dark);
                        foreach (int sd in new[] { -1, 1 }) Box(G, 0.006f, 0.05f, 0.05f, sd * 0.025f, 0.13f, 0.065f, dark);
                        Box(G, 0.056f, 0.008f, 0.055f, 0, 0.158f, 0.065f, dark);
                        Box(G, 0.042f, 0.042f, 0.003f, 0, 0.128f, 0.07f, lens);
                        Ring(G, 0.008f, 0.0015f, new Vector3(0, 0.128f, 0.07f), red, 12).localRotation = Quaternion.Euler(90, 0, 0);
                        Sph(G, 0.0018f, 0, 0.128f, 0.07f, red);
                        CylZ(G, 0.016f, 0.18f, 0, 0.022f, -0.19f, mid);
                        Box(G, 0.05f, 0.09f, 0.13f, 0, 0.0f, -0.3f, poly); Box(G, 0.046f, 0.03f, 0.11f, 0, 0.048f, -0.29f, tan);
                        Box(G, 0.052f, 0.11f, 0.02f, 0, -0.005f, -0.37f, dark);
                        Bx(G, 0.04f, 0.12f, 0.055f, 0, -0.08f, -0.05f, poly, 18);
                        Box(G, 0.01f, 0.01f, 0.08f, 0, -0.035f, 0.03f, dark); Bx(G, 0.01f, 0.03f, 0.01f, 0, -0.022f, 0.07f, dark);
                        Box(G, 0.004f, 0.02f, 0.03f, -0.031f, 0.01f, 0.04f, steel);   // 空仓挂机键（左侧）
                        rig.mag = Pivot(G, new Vector3(0, -0.034f, 0.085f), t => { Bx(t, 0.034f, 0.15f, 0.068f, 0, -0.075f, 0.006f, tan, -6); Bx(t, 0.036f, 0.012f, 0.072f, 0, -0.15f, 0.014f, dark, -6); Bx(t, 0.036f, 0.004f, 0.05f, 0, -0.06f, 0.004f, glow, -6); });
                        rig.bolt = Pivot(G, new Vector3(0, 0.068f, -0.1f), t => { Box(t, 0.012f, 0.008f, 0.04f, 0, 0, 0, dark); Box(t, 0.06f, 0.01f, 0.014f, 0, 0, -0.02f, dark); });
                        rig.sightY = 0.128f;
                        rig.eject = Pivot(G, new Vector3(0.04f, 0.045f, 0.06f), t => { });
                        rig.gripR = new Vector3(0, -0.08f, -0.05f); rig.gripL = new Vector3(0, 0.005f, 0.36f); gripAng = 16; rig.hipAdj = new Vector3(-0.015f, 0.016f, 0);
                        mz = 0.73f; break;
                    }
                // ---------- F3「死神」：无托点射步枪（长提把 + 弹匣在握把后） ----------
                case WStyle.Burst:
                    {
                        var ivory = MetalSurf(GameData.Hex(0x8a8a90), 0.2f, 0.5f, Color.black);
                        Box(G, 0.07f, 0.1f, 0.56f, 0, 0.005f, -0.02f, ivory);
                        Box(G, 0.072f, 0.04f, 0.3f, 0, -0.03f, -0.12f, dark);
                        Box(G, 0.074f, 0.006f, 0.4f, 0, 0.035f, 0.0f, glow);
                        Box(G, 0.034f, 0.014f, 0.44f, 0, 0.125f, 0.0f, dark);                                // 长提把
                        Box(G, 0.03f, 0.06f, 0.03f, 0, 0.088f, 0.2f, dark); Box(G, 0.03f, 0.06f, 0.03f, 0, 0.088f, -0.2f, dark);
                        Box(G, 0.032f, 0.026f, 0.02f, 0, 0.145f, -0.17f, dark); Box(G, 0.006f, 0.02f, 0.006f, 0, 0.144f, 0.2f, dark);
                        Sph(G, 0.0035f, 0, 0.156f, 0.2f, glowHot);
                        for (int i = 0; i < 5; i++) Box(G, 0.036f, 0.004f, 0.02f, 0, 0.134f, -0.12f + i * 0.06f, mid);
                        CylZ(G, 0.022f, 0.1f, 0, 0.02f, 0.3f, dark);
                        CylZ(G, 0.011f, 0.12f, 0, 0.02f, 0.4f, steel);
                        CylZ(G, 0.016f, 0.045f, 0, 0.02f, 0.475f, dark, 8);
                        foreach (int sd in new[] { -1, 1 }) Bx(G, 0.008f, 0.008f, 0.16f, sd * 0.016f, -0.02f, 0.3f, mid, -10);   // 折叠两脚架
                        Bx(G, 0.04f, 0.11f, 0.05f, 0, -0.1f, 0.1f, poly, 12);
                        Box(G, 0.01f, 0.01f, 0.16f, 0, -0.16f, 0.13f, dark); Box(G, 0.01f, 0.07f, 0.01f, 0, -0.12f, 0.21f, dark);   // 全掌护圈
                        Box(G, 0.004f, 0.022f, 0.004f, 0, -0.065f, 0.13f, steel);
                        rig.mag = Pivot(G, new Vector3(0, -0.04f, -0.13f), t => { Bx(t, 0.034f, 0.12f, 0.064f, 0, -0.06f, 0, dark, -5); Box(t, 0.036f, 0.004f, 0.04f, 0, -0.05f, 0, glow); });
                        Box(G, 0.072f, 0.13f, 0.03f, 0, -0.01f, -0.31f, dark);
                        Box(G, 0.074f, 0.02f, 0.06f, 0, 0.06f, -0.26f, poly);   // 贴腮
                        rig.bolt = Pivot(G, new Vector3(0, 0.09f, 0.05f), t => { Box(t, 0.014f, 0.028f, 0.02f, 0, 0, 0, dark); Box(t, 0.03f, 0.006f, 0.02f, 0, -0.012f, 0, MetalSurf(acc, 0.4f, 0.5f, Color.black)); });
                        rig.sightY = 0.152f;
                        rig.eject = Pivot(G, new Vector3(0.04f, 0.02f, -0.14f), t => { });
                        rig.gripR = new Vector3(0, -0.095f, 0.09f); rig.gripL = new Vector3(0, -0.015f, 0.3f); gripAng = 12; rig.hipAdj = new Vector3(-0.015f, 0.01f, -0.07f);
                        mz = 0.5f; break;
                    }
                // ---------- SR-2「飞鸟」：轻量栓动狙（镂空枪托 + 细长枪管） ----------
                case WStyle.Scout:
                    {
                        var green = MetalSurf(GameData.Hex(0x3a5a48), 0.25f, 0.5f, Color.black);
                        CylZ(G, 0.024f, 0.24f, 0, 0.03f, 0.0f, mid);
                        CylZ(G, 0.012f, 0.62f, 0, 0.03f, 0.43f, dark, 10);
                        CylZ(G, 0.017f, 0.05f, 0, 0.03f, 0.75f, dark, 8);
                        Box(G, 0.05f, 0.045f, 0.3f, 0, 0.0f, 0.24f, green);
                        Box(G, 0.052f, 0.004f, 0.22f, 0, -0.01f, 0.26f, glow);
                        // 瞄准镜
                        CylZ(G, 0.021f, 0.26f, 0, 0.1f, 0.02f, dark);
                        CylZ(G, 0.031f, 0.06f, 0, 0.1f, 0.17f, dark); CylZ(G, 0.027f, 0.05f, 0, 0.1f, -0.12f, dark);
                        CylZ(G, 0.026f, 0.003f, 0, 0.1f, 0.2f, lens); CylZ(G, 0.022f, 0.003f, 0, 0.1f, -0.145f, lens);
                        Box(G, 0.018f, 0.04f, 0.02f, 0, 0.065f, -0.05f, mid); Box(G, 0.018f, 0.04f, 0.02f, 0, 0.065f, 0.09f, mid);
                        Cyl(G, 0.012f, 0.02f, 0, 0.13f, 0.03f, mid); Box(G, 0.03f, 0.016f, 0.016f, 0.026f, 0.1f, 0.03f, mid);
                        Ring(G, 0.03f, 0.004f, new Vector3(0, 0.1f, 0.15f), glow, 16).localRotation = Quaternion.Euler(90, 0, 0);
                        Box(G, 0.03f, 0.024f, 0.3f, 0, 0.02f, -0.27f, green);
                        Bx(G, 0.028f, 0.02f, 0.27f, 0, -0.07f, -0.29f, green, 8);
                        Box(G, 0.036f, 0.13f, 0.03f, 0, -0.035f, -0.43f, poly);
                        Box(G, 0.022f, 0.08f, 0.02f, 0, -0.03f, -0.2f, green);
                        Bx(G, 0.04f, 0.11f, 0.05f, 0, -0.07f, -0.085f, poly, 20);
                        Box(G, 0.008f, 0.008f, 0.06f, 0, -0.03f, -0.02f, dark);
                        rig.mag = Pivot(G, new Vector3(0, -0.025f, 0.05f), t => { Box(t, 0.034f, 0.05f, 0.07f, 0, -0.02f, 0, dark); Box(t, 0.036f, 0.004f, 0.05f, 0, -0.03f, 0, glow); });
                        rig.bolt = Pivot(G, new Vector3(0.02f, 0.035f, -0.07f), t => { Box(t, 0.05f, 0.01f, 0.012f, 0.025f, 0, 0, steel); Sph(t, 0.011f, 0.052f, 0, 0, poly); });
                        rig.sightY = 0.1f;
                        rig.eject = Pivot(G, new Vector3(0.03f, 0.04f, 0.0f), t => { });
                        rig.gripR = new Vector3(0, -0.075f, -0.085f); rig.gripL = new Vector3(0, -0.02f, 0.27f); gripAng = 18; rig.hipAdj = new Vector3(-0.012f, 0.012f, -0.03f);
                        mz = 0.78f; break;
                    }
                // ---------- HX-50「天星重炮」：重型栓动狙（拇指孔枪托 + 大口径制退器 + 大镜） ----------
                case WStyle.Awp:
                    {
                        var body = MetalSurf(GameData.Hex(0x2a3440), 0.35f, 0.5f, Color.black);
                        Box(G, 0.075f, 0.1f, 0.5f, 0, 0.005f, 0.02f, body);
                        Box(G, 0.077f, 0.006f, 0.42f, 0, 0.03f, 0.05f, glow);
                        Box(G, 0.065f, 0.15f, 0.3f, 0, -0.025f, -0.38f, body);
                        Box(G, 0.067f, 0.06f, 0.12f, 0, -0.04f, -0.3f, dark);   // 拇指孔
                        Box(G, 0.06f, 0.04f, 0.16f, 0, 0.068f, -0.36f, poly);
                        Box(G, 0.07f, 0.17f, 0.03f, 0, -0.03f, -0.545f, poly);
                        CylZ(G, 0.021f, 0.62f, 0, 0.04f, 0.56f, dark, 10);
                        for (int i = 0; i < 6; i++) { float a = i * 60; var flt = Box(G, 0.004f, 0.005f, 0.4f, 0, 0.04f, 0.52f, mid); flt.localPosition += Quaternion.Euler(0, 0, a) * new Vector3(0.021f, 0, 0); flt.localRotation = Quaternion.Euler(0, 0, a); }
                        Box(G, 0.064f, 0.042f, 0.1f, 0, 0.04f, 0.92f, dark);
                        foreach (int sd in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Box(G, 0.004f, 0.026f, 0.014f, sd * 0.033f, 0.04f, 0.89f + i * 0.026f, poly);
                        // 大号瞄准镜
                        CylZ(G, 0.03f, 0.32f, 0, 0.135f, 0.04f, dark);
                        CylZ(G, 0.046f, 0.08f, 0, 0.135f, 0.23f, dark); CylZ(G, 0.036f, 0.06f, 0, 0.135f, -0.15f, dark);
                        CylZ(G, 0.04f, 0.003f, 0, 0.135f, 0.272f, lens); CylZ(G, 0.03f, 0.003f, 0, 0.135f, -0.181f, lens);
                        Cyl(G, 0.016f, 0.026f, 0, 0.175f, 0.05f, mid); Box(G, 0.04f, 0.02f, 0.02f, 0.036f, 0.135f, 0.05f, mid);
                        Box(G, 0.024f, 0.06f, 0.026f, 0, 0.085f, -0.06f, mid); Box(G, 0.024f, 0.06f, 0.026f, 0, 0.085f, 0.14f, mid);
                        Ring(G, 0.047f, 0.005f, new Vector3(0, 0.135f, 0.2f), glow, 18).localRotation = Quaternion.Euler(90, 0, 0);
                        for (int i = 0; i < 4; i++) { var st = Box(G, 0.002f, 0.022f, 0.002f, -0.031f, 0.135f, -0.02f + i * 0.04f, glowHot); st.localRotation = Quaternion.Euler(0, 0, 45 * i); }   // 星芒刻痕
                        foreach (int sd in new[] { -1, 1 }) Bx(G, 0.01f, 0.01f, 0.22f, sd * 0.02f, -0.06f, 0.36f, mid, -6);
                        Bx(G, 0.044f, 0.12f, 0.055f, 0, -0.09f, -0.14f, poly, 18);
                        Box(G, 0.01f, 0.01f, 0.08f, 0, -0.06f, -0.07f, dark);
                        rig.mag = Pivot(G, new Vector3(0, -0.05f, 0.03f), t => { Box(t, 0.05f, 0.07f, 0.1f, 0, -0.03f, 0, dark); Box(t, 0.052f, 0.006f, 0.07f, 0, -0.05f, 0, glow); });
                        rig.bolt = Pivot(G, new Vector3(0.04f, 0.055f, -0.12f), t => { Box(t, 0.07f, 0.014f, 0.016f, 0.035f, 0, 0, steel); Sph(t, 0.017f, 0.07f, 0, 0, poly); });
                        rig.sightY = 0.135f;
                        rig.eject = Pivot(G, new Vector3(0.04f, 0.05f, -0.03f), t => { });
                        rig.gripR = new Vector3(0, -0.09f, -0.14f); rig.gripL = new Vector3(0, -0.03f, 0.3f); gripAng = 18; rig.hipAdj = new Vector3(-0.008f, 0.012f, -0.06f);
                        mz = 0.98f; break;
                    }
                // ---------- M240「熔炉」：轻机枪（翻盖供弹 + 弹链 + 侧挂弹箱） ----------
                default:
                    {
                        var orange = MetalSurf(GameData.Hex(0xa8501a), 0.4f, 0.5f, acc * 0.05f);
                        Box(G, 0.08f, 0.1f, 0.42f, 0, 0.015f, 0.0f, dark);
                        Box(G, 0.082f, 0.006f, 0.36f, 0, -0.01f, 0.0f, glow);
                        rig.cover = Pivot(G, new Vector3(0, 0.068f, -0.1f), t =>
                        {
                            Box(t, 0.08f, 0.026f, 0.3f, 0, 0.012f, 0.15f, mid);
                            Box(t, 0.03f, 0.01f, 0.26f, 0, 0.03f, 0.15f, dark);
                            for (int i = 0; i < 8; i++) Box(t, 0.034f, 0.006f, 0.01f, 0, 0.037f, 0.04f + i * 0.03f, dark);
                            Box(t, 0.03f, 0.03f, 0.03f, 0, 0.04f, 0.02f, dark);   // 照门
                        });
                        Box(G, 0.05f, 0.045f, 0.32f, 0, 0.065f, 0.4f, MetalSurf(GameData.Hex(0x2a2c32), 0.6f, 0.5f, Color.black));   // 散热罩
                        for (int i = 0; i < 7; i++) foreach (int sd in new[] { -1, 1 }) Box(G, 0.004f, 0.016f, 0.02f, sd * 0.026f, 0.065f, 0.27f + i * 0.042f, dark);
                        CylZ(G, 0.018f, 0.52f, 0, 0.03f, 0.5f, steel);
                        CylZ(G, 0.012f, 0.4f, 0, -0.015f, 0.4f, dark);
                        CylZ(G, 0.022f, 0.06f, 0, 0.03f, 0.79f, dark, 6);
                        Box(G, 0.006f, 0.04f, 0.006f, 0, 0.09f, 0.7f, dark); Sph(G, 0.004f, 0, 0.112f, 0.7f, glowHot);
                        Box(G, 0.02f, 0.03f, 0.13f, 0.05f, 0.1f, 0.33f, poly); Box(G, 0.01f, 0.05f, 0.012f, 0.045f, 0.08f, 0.28f, dark); Box(G, 0.01f, 0.05f, 0.012f, 0.045f, 0.08f, 0.38f, dark);   // 提把
                        foreach (int sd in new[] { -1, 1 }) Bx(G, 0.012f, 0.012f, 0.26f, sd * 0.02f, -0.03f, 0.5f, mid, -4);   // 两脚架
                        Box(G, 0.06f, 0.11f, 0.3f, 0, -0.01f, -0.36f, poly);
                        Box(G, 0.064f, 0.13f, 0.03f, 0, -0.02f, -0.52f, dark);
                        Bx(G, 0.045f, 0.12f, 0.06f, 0, -0.09f, -0.12f, poly, 15);
                        Box(G, 0.01f, 0.01f, 0.08f, 0, -0.045f, -0.05f, dark);
                        rig.mag = Pivot(G, new Vector3(-0.03f, -0.07f, 0.06f), t =>
                        {
                            Box(t, 0.1f, 0.11f, 0.14f, -0.025f, -0.04f, 0, orange);
                            Box(t, 0.102f, 0.012f, 0.142f, -0.025f, 0.01f, 0, dark);
                            Box(t, 0.004f, 0.008f, 0.11f, -0.077f, -0.02f, 0, glow); Box(t, 0.004f, 0.03f, 0.05f, -0.077f, -0.06f, 0.0f, dark);
                            Box(t, 0.03f, 0.012f, 0.05f, -0.025f, 0.02f, 0, dark);
                        });
                        rig.belt = Pivot(G, new Vector3(-0.045f, 0.0f, 0.06f), t =>
                        {
                            for (int i = 0; i < 6; i++)
                            {
                                float k = i / 5f;
                                var p = new Vector3(Mathf.Lerp(-0.02f, 0.03f, k), Mathf.Lerp(-0.03f, 0.07f, k) + Mathf.Sin(k * 3.1f) * 0.012f, 0);
                                var b = CylZ(t, 0.007f, 0.05f, p.x, p.y, p.z, brass, 8); b.localRotation = Quaternion.Euler(0, 90, 0);
                                Box(t, 0.012f, 0.004f, 0.03f, p.x, p.y - 0.006f, 0, dark).localRotation = Quaternion.Euler(0, 90, 0);
                            }
                        });
                        rig.bolt = Pivot(G, new Vector3(0.045f, 0.02f, 0.1f), t => { Box(t, 0.02f, 0.016f, 0.03f, 0.008f, 0, 0, steel); });
                        rig.sightY = 0.13f;
                        rig.eject = Pivot(G, new Vector3(0.0f, -0.04f, 0.05f), t => { });
                        rig.gripR = new Vector3(0, -0.09f, -0.12f); rig.gripL = new Vector3(0, -0.035f, 0.3f); gripAng = 15; rig.hipAdj = new Vector3(-0.01f, 0.02f, -0.04f);
                        mz = 0.82f; break;
                    }
            }
            // 光学瞄具：开镜时隐藏枪模、画干净的镜内画面，这里只是第三人称 / 腰射时看到的外形
            if (w.optic == 2)
            {
                float y = rig.sightY + 0.04f;
                Box(G, 0.026f, 0.034f, 0.05f, 0, rig.sightY + 0.012f, 0.02f, dark); Box(G, 0.026f, 0.034f, 0.05f, 0, rig.sightY + 0.012f, 0.14f, dark);
                CylZ(G, 0.024f, 0.2f, 0, y, 0.08f, dark, 16);
                CylZ(G, 0.031f, 0.05f, 0, y, 0.2f, dark, 16); CylZ(G, 0.028f, 0.04f, 0, y, -0.04f, dark, 16);
                CylZ(G, 0.0255f, 0.012f, 0, y, 0.13f, paint, 16);
                Box(G, 0.012f, 0.016f, 0.02f, 0, y + 0.028f, 0.08f, mid); Box(G, 0.016f, 0.012f, 0.02f, 0.028f, y, 0.08f, mid);
                Mesh(G, MeshGen.Quad(), new Vector3(0, y, 0.226f), lens).localScale = new Vector3(0.05f, 0.05f, 1);
                var back = Mesh(G, MeshGen.Quad(), new Vector3(0, y, -0.062f), lens); back.localScale = new Vector3(0.046f, 0.046f, 1); back.localRotation = Quaternion.Euler(0, 180, 0);
                rig.sightY = y;
            }
            else if (w.optic == 1)
            {
                float y0 = rig.sightY + 0.006f;
                Box(G, 0.04f, 0.012f, 0.07f, 0, y0, 0.04f, dark);
                Box(G, 0.006f, 0.05f, 0.05f, 0.022f, y0 + 0.03f, 0.05f, dark); Box(G, 0.006f, 0.05f, 0.05f, -0.022f, y0 + 0.03f, 0.05f, dark);
                Box(G, 0.05f, 0.008f, 0.05f, 0, y0 + 0.058f, 0.05f, dark);
                Box(G, 0.05f, 0.003f, 0.04f, 0, y0 + 0.06f, 0.05f, glow);
                Mesh(G, MeshGen.Quad(), new Vector3(0, y0 + 0.03f, 0.074f), lens).localScale = new Vector3(0.038f, 0.044f, 1);
                Sph(G, 0.0025f, 0, y0 + 0.03f, 0.07f, red);
                rig.sightY = y0 + 0.03f;
            }
            if (hands)
            {
                rig.handR = HandGrip(rig.transform, rig.gripR, gripAng, c.id);
                rig.handL = HandSupport(rig.transform, rig.gripL, c.id, pistol);
                rig.handRHome = rig.handR.localPosition; rig.handRRot = rig.handR.localRotation;
                rig.handLHome = rig.handL.localPosition; rig.handLRot = rig.handL.localRotation;
            }
            if (rig.mag != null) { rig.magHome = rig.mag.localPosition; rig.magRot = rig.mag.localRotation; }
            if (rig.slide != null) rig.slideHome = rig.slide.localPosition;
            if (rig.pump != null) rig.pumpHome = rig.pump.localPosition;
            if (rig.bolt != null) rig.boltHome = rig.bolt.localPosition;
            if (rig.belt != null) rig.beltHome = rig.belt.localPosition;
            if (rig.hammer != null) rig.hammerHome = rig.hammer.localPosition;
            if (rig.loose != null) { rig.looseHome = rig.loose.localPosition; rig.loose.gameObject.SetActive(false); }
            rig.muzzle = new GameObject("muzzle").transform; rig.muzzle.SetParent(G, false);
            rig.muzzle.localPosition = new Vector3(0, w.style == WStyle.Pump ? 0.05f : w.style == WStyle.Revolver ? 0.055f : pistol ? 0.05f : w.style == WStyle.Awp || w.style == WStyle.Lmg ? 0.04f : 0.025f, mz);
            var fl = new GameObject("flash").transform; fl.SetParent(rig.muzzle, false);
            var fm = Mats.Particle(Tex.Flash(), true, null); Mats.SetFxColor(fm, Color.Lerp(GameData.Hex(0xffc070), acc, 0.15f), 1, 4f);
            float fs = w.style == WStyle.Awp ? 1.5f : w.style == WStyle.Smg ? 0.7f : w.style == WStyle.Pump ? 1.3f : 1;
            var f1 = Mesh(fl, MeshGen.Quad(), new Vector3(0, 0, 0.06f), fm); f1.localScale = new Vector3(0.12f, 0.36f, 1) * fs; f1.localRotation = Quaternion.Euler(0, 90, 0);
            var f2 = Mesh(fl, MeshGen.Quad(), new Vector3(0, 0, 0.06f), fm); f2.localScale = new Vector3(0.36f, 0.12f, 1) * fs; f2.localRotation = Quaternion.Euler(90, 0, 0);
            var f3 = Mesh(fl, MeshGen.Quad(), new Vector3(0, 0, 0.01f), fm); f3.localScale = new Vector3(0.22f, 0.22f, 1) * fs; f3.localRotation = Quaternion.Euler(0, 180, 0);
            fl.gameObject.SetActive(false); rig.flash = fl;
            if (!hands) return rig;
            var lgo = new GameObject("flashLight"); lgo.transform.SetParent(rig.muzzle, false); lgo.transform.localPosition = new Vector3(0, 0.05f, 0.55f);
            rig.flashLight = lgo.AddComponent<Light>(); rig.flashLight.type = LightType.Point; rig.flashLight.range = 9;
            rig.flashLight.color = GameData.Hex(0xffb060); rig.flashLight.intensity = 0; rig.flashLight.shadows = LightShadows.None;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return rig;
        }

        // 投掷物外形（飞行中）
        public static Transform Nade(int kind)
        {
            var k = (UtilKind)kind;
            var t = new GameObject("nade").transform;
            var dark = MetalSurf(GameData.Hex(0x22252c), 0.6f, 0.5f, Color.black);
            switch (k)
            {
                case UtilKind.Frag: Sph(t, 0.07f, 0, 0, 0, MetalSurf(GameData.Hex(0x3a4a2a), 0.4f, 0.5f, Color.black)); Box(t, 0.03f, 0.04f, 0.03f, 0, 0.07f, 0, dark); Sph(t, 0.015f, 0, 0.09f, 0, Mats.Glow(GameData.Hex(0xff5a2a), 1, true, 3)); break;
                case UtilKind.Flash: CylZ(t, 0.04f, 0.13f, 0, 0, 0, MetalSurf(GameData.Hex(0x9aa0aa), 0.8f, 0.7f, Color.black)); Box(t, 0.05f, 0.012f, 0.05f, 0, 0, 0.07f, Mats.Glow(Color.white, 1, true, 3)); break;
                case UtilKind.Smoke: CylZ(t, 0.045f, 0.14f, 0, 0, 0, MetalSurf(GameData.Hex(0x5a6a7a), 0.4f, 0.5f, Color.black)); Box(t, 0.096f, 0.02f, 0.02f, 0, 0, 0.02f, Mats.Glow(GameData.Hex(0x9ad0ff), 1, true, 2)); break;
                case UtilKind.Molotov: CylZ(t, 0.04f, 0.15f, 0, 0, 0, Mats.Glow(GameData.Hex(0x6a3a10), 0.6f)); CylZ(t, 0.015f, 0.06f, 0, 0, 0.1f, dark); Sph(t, 0.03f, 0, 0, 0.14f, Mats.Glow(GameData.Hex(0xff8a2a), 1, true, 4)); break;
                case UtilKind.Dart: CylZ(t, 0.012f, 0.4f, 0, 0, 0, dark); Box(t, 0.04f, 0.04f, 0.06f, 0, 0, 0.2f, Mats.Glow(GameData.Hex(0x5ad8ff), 1, true, 3)); break;
                default: Sph(t, 0.06f, 0, 0, 0, dark); break;
            }
            return t;
        }
    }
}
