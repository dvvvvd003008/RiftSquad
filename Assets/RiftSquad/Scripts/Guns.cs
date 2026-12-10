// 裂隙小队 · 第一人称枪模（含手臂）。枪的零件全部挂在 rig.gun 下，手臂单独挂在根节点，
// 这样换弹 / 检视时枪可以在手里旋转、翻转，而手保持握持姿态。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static partial class Models
    {
        // 两点之间放一段方块（用于前臂、连杆等）
        public static Transform Limb(Transform p, Vector3 a, Vector3 b, float w, float h, Material m)
        {
            var d = b - a;
            var t = Box(p, w, h, Mathf.Max(0.01f, d.magnitude), (a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2, m);
            if (d.sqrMagnitude > 1e-6f) t.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            return t;
        }

        static Material Paint(Color c, float k = 0.45f) { return MetalSurf(Color.Lerp(c, GameData.Hex(0x30323c), k), 0.35f, 0.55f, c * 0.05f); }

        public static GunRig ViewModel(int cid, bool hands = true)
        {
            var c = GameData.Chars[cid];
            var g = new GameObject("ViewModel");
            var rig = g.AddComponent<GunRig>(); rig.kind = c.gun.kind;
            var T = g.transform;
            var G = new GameObject("gun").transform; G.SetParent(T, false); rig.gun = G;
            var dark = MetalSurf(GameData.Hex(0x17191f), 0.8f, 0.7f, Color.black);
            var mid = MetalSurf(GameData.Hex(0x3a3e4a), 0.85f, 0.62f, Color.black);
            var steel = MetalSurf(GameData.Hex(0x8a8f9a), 0.95f, 0.8f, Color.black);
            var poly = MetalSurf(GameData.Hex(0x22252d), 0.1f, 0.32f, Color.black);
            var paint = Paint(c.color);
            var glow = Mats.Glow(c.color, 1, true, 1.6f);
            var glowHot = Mats.Glow(Color.Lerp(c.color, Color.white, 0.5f), 1, true, 4f);
            var lens = Mats.Glow(Color.Lerp(c.color, GameData.Hex(0x40c0ff), 0.6f), 0.18f);
            var brass = Mats.Lit(GameData.Hex(0xc9a24a), Color.black, 0, 0.9f, 0.7f);
            float mz = 0.6f; float gripAng = 16;
            switch (c.gun.kind)
            {
                case GunKind.Rifle:
                    {
                        // 机匣
                        Box(G, 0.07f, 0.075f, 0.36f, 0, 0.035f, 0.08f, dark);
                        Box(G, 0.064f, 0.06f, 0.22f, 0, -0.025f, 0.05f, mid);
                        Box(G, 0.072f, 0.03f, 0.16f, 0, 0.045f, 0.02f, paint);
                        Box(G, 0.074f, 0.006f, 0.12f, 0, 0.022f, 0.03f, glow);
                        Box(G, 0.004f, 0.028f, 0.07f, 0.037f, 0.03f, 0.12f, steel); // 抛壳窗盖
                        Box(G, 0.016f, 0.02f, 0.025f, 0.04f, 0.04f, -0.02f, mid);
                        // 顶部导轨
                        Box(G, 0.032f, 0.01f, 0.52f, 0, 0.077f, 0.22f, mid);
                        for (int i = 0; i < 16; i++) Box(G, 0.036f, 0.008f, 0.012f, 0, 0.085f, -0.02f + i * 0.032f, dark);
                        // 护木（八角 + 散热孔 + 灯带）
                        Mesh(G, MeshGen.Prism(8, 0.05f, 0.34f), new Vector3(0, 0.022f, 0.43f), poly).localRotation = Quaternion.Euler(90, 0, 22.5f);
                        foreach (int s in new[] { -1, 1 })
                        {
                            for (int i = 0; i < 5; i++) Box(G, 0.006f, 0.018f, 0.04f, s * 0.047f, 0.022f, 0.32f + i * 0.055f, dark);
                            Box(G, 0.004f, 0.006f, 0.22f, s * 0.049f, -0.002f, 0.44f, glow);
                        }
                        // 枪管 / 导气 / 制退器
                        CylZ(G, 0.013f, 0.2f, 0, 0.022f, 0.68f, steel);
                        Box(G, 0.028f, 0.03f, 0.03f, 0, 0.03f, 0.62f, dark);
                        var brake = Box(G, 0.04f, 0.04f, 0.085f, 0, 0.022f, 0.81f, dark);
                        for (int i = 0; i < 3; i++) Box(G, 0.042f, 0.01f, 0.012f, 0, 0.042f, 0.785f + i * 0.022f, mid);
                        _ = brake;
                        // 弹匣（弯曲，两段）
                        rig.mag = Pivot(G, new Vector3(0, -0.055f, 0.12f), t =>
                        {
                            Box(t, 0.048f, 0.1f, 0.082f, 0, -0.05f, 0, poly).localRotation = Quaternion.Euler(-6, 0, 0);
                            Box(t, 0.048f, 0.1f, 0.082f, 0, -0.14f, 0.022f, poly).localRotation = Quaternion.Euler(-18, 0, 0);
                            for (int i = 0; i < 4; i++) Box(t, 0.05f, 0.006f, 0.084f, 0, -0.03f - i * 0.045f, 0.004f * i, dark);
                            Box(t, 0.054f, 0.018f, 0.09f, 0, -0.195f, 0.04f, glow).localRotation = Quaternion.Euler(-18, 0, 0);
                        });
                        // 握把 / 扳机
                        Box(G, 0.05f, 0.13f, 0.062f, 0, -0.1f, -0.045f, poly).localRotation = Quaternion.Euler(18, 0, 0);
                        Box(G, 0.052f, 0.07f, 0.008f, 0, -0.1f, -0.012f, paint).localRotation = Quaternion.Euler(18, 0, 0);
                        Box(G, 0.01f, 0.008f, 0.07f, 0, -0.072f, 0.04f, mid);
                        Box(G, 0.006f, 0.025f, 0.008f, 0, -0.06f, 0.035f, steel);
                        // 枪托
                        CylZ(G, 0.021f, 0.18f, 0, 0.02f, -0.2f, mid);
                        Box(G, 0.058f, 0.1f, 0.2f, 0, -0.005f, -0.33f, poly);
                        Box(G, 0.06f, 0.03f, 0.14f, 0, 0.055f, -0.31f, paint);
                        Box(G, 0.062f, 0.12f, 0.03f, 0, -0.01f, -0.44f, dark);
                        Box(G, 0.064f, 0.006f, 0.12f, 0, 0.0f, -0.33f, glow);
                        // 全息瞄具
                        Box(G, 0.05f, 0.02f, 0.09f, 0, 0.094f, 0.06f, dark);
                        Box(G, 0.008f, 0.062f, 0.014f, 0.027f, 0.13f, 0.09f, dark); Box(G, 0.008f, 0.062f, 0.014f, -0.027f, 0.13f, 0.09f, dark);
                        Box(G, 0.062f, 0.01f, 0.07f, 0, 0.162f, 0.07f, dark);
                        Box(G, 0.03f, 0.03f, 0.04f, 0.035f, 0.105f, 0.03f, mid);
                        Mesh(G, MeshGen.Quad(), new Vector3(0, 0.13f, 0.09f), lens).localScale = new Vector3(0.046f, 0.05f, 1);
                        Sph(G, 0.004f, 0, 0.13f, 0.095f, glowHot);
                        rig.sightY = 0.13f;
                        rig.bolt = Box(G, 0.05f, 0.014f, 0.03f, 0, 0.074f, -0.1f, steel);
                        rig.eject = new GameObject("eject").transform; rig.eject.SetParent(G, false); rig.eject.localPosition = new Vector3(0.05f, 0.03f, 0.12f);
                        rig.gripR = new Vector3(0, -0.075f, -0.04f); rig.gripL = new Vector3(0, 0.02f, 0.35f); gripAng = 18; rig.hipAdj = new Vector3(-0.01f, 0.018f, 0);
                        mz = 0.86f; break;
                    }
                case GunKind.Shotgun:
                    {
                        // 折开式双管霰弹枪：机匣 + 铰链 + 枪管组
                        Box(G, 0.09f, 0.085f, 0.2f, 0, 0, 0.02f, mid);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Box(G, 0.004f, 0.06f, 0.15f, s * 0.046f, 0, 0.02f, paint);
                            Box(G, 0.004f, 0.006f, 0.12f, s * 0.048f, 0.022f, 0.02f, glow);
                            Box(G, 0.004f, 0.006f, 0.08f, s * 0.048f, -0.018f, 0.0f, glow);
                        }
                        Box(G, 0.03f, 0.012f, 0.05f, 0, 0.048f, -0.06f, steel); // 开膛杆
                        Box(G, 0.05f, 0.075f, 0.13f, 0, -0.035f, -0.13f, poly).localRotation = Quaternion.Euler(12, 0, 0);
                        Box(G, 0.062f, 0.12f, 0.26f, 0, -0.07f, -0.32f, poly).localRotation = Quaternion.Euler(6, 0, 0);
                        Box(G, 0.064f, 0.04f, 0.2f, 0, -0.025f, -0.3f, paint).localRotation = Quaternion.Euler(6, 0, 0);
                        Box(G, 0.066f, 0.14f, 0.03f, 0, -0.09f, -0.45f, dark).localRotation = Quaternion.Euler(6, 0, 0);
                        Box(G, 0.01f, 0.008f, 0.08f, 0, -0.055f, -0.02f, steel);
                        Box(G, 0.006f, 0.022f, 0.006f, 0.008f, -0.045f, -0.01f, steel); Box(G, 0.006f, 0.022f, 0.006f, -0.008f, -0.045f, -0.03f, steel);
                        rig.barrels = Pivot(G, new Vector3(0, -0.03f, 0.12f), t =>
                        {
                            foreach (int s in new[] { -1, 1 })
                            {
                                CylZ(t, 0.021f, 0.6f, s * 0.022f, 0.035f, 0.3f, dark, 14);
                                CylZ(t, 0.024f, 0.04f, s * 0.022f, 0.035f, 0.58f, steel, 14);
                                CylZ(t, 0.024f, 0.03f, s * 0.022f, 0.035f, 0.01f, steel, 14);
                            }
                            Box(t, 0.02f, 0.008f, 0.58f, 0, 0.06f, 0.3f, mid);
                            Box(t, 0.008f, 0.004f, 0.5f, 0, 0.066f, 0.3f, glow);
                            Sph(t, 0.006f, 0, 0.068f, 0.58f, glowHot);
                            Box(t, 0.075f, 0.04f, 0.24f, 0, -0.0f, 0.2f, poly);
                            for (int i = 0; i < 5; i++) Box(t, 0.078f, 0.004f, 0.012f, 0, 0.0f, 0.12f + i * 0.04f, dark);
                            Box(t, 0.06f, 0.012f, 0.06f, 0, 0.02f, 0.5f, mid);
                        });
                        rig.shells = new Transform[2];
                        for (int i = 0; i < 2; i++)
                        {
                            var sh = new GameObject("shell" + i).transform; sh.SetParent(rig.barrels, false); sh.localPosition = new Vector3((i == 0 ? -1 : 1) * 0.022f, 0.035f, 0.03f);
                            CylZ(sh, 0.017f, 0.06f, 0, 0, 0.0f, Mats.Lit(GameData.Hex(0xc8323a), Color.black, 0, 0.2f, 0.5f), 10);
                            CylZ(sh, 0.0185f, 0.02f, 0, 0, -0.035f, brass, 10);
                            rig.shells[i] = sh;
                        }
                        rig.sightY = 0.07f;
                        rig.eject = new GameObject("eject").transform; rig.eject.SetParent(G, false); rig.eject.localPosition = new Vector3(0, 0.02f, 0.1f);
                        rig.gripR = new Vector3(0, -0.06f, -0.1f); rig.gripL = new Vector3(0, -0.03f, 0.28f); gripAng = 12; rig.hipAdj = new Vector3(-0.005f, 0.012f, 0);
                        mz = 0.72f; break;
                    }
                case GunKind.Sniper:
                    {
                        Box(G, 0.07f, 0.08f, 0.38f, 0, 0.0f, 0.1f, dark);
                        Box(G, 0.074f, 0.05f, 0.5f, 0, -0.05f, 0.2f, poly);
                        for (int i = 0; i < 5; i++) Box(G, 0.076f, 0.02f, 0.04f, 0, -0.05f, 0.02f + i * 0.08f, dark); // 镂空
                        Box(G, 0.076f, 0.006f, 0.46f, 0, -0.024f, 0.2f, glow);
                        Box(G, 0.074f, 0.02f, 0.2f, 0, 0.04f, 0.05f, paint);
                        // 带凹槽枪管 + 大制退器
                        CylZ(G, 0.018f, 0.72f, 0, 0.012f, 0.8f, mid);
                        for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad; Box(G, 0.004f, 0.004f, 0.5f, Mathf.Cos(a) * 0.018f, 0.012f + Mathf.Sin(a) * 0.018f, 0.75f, dark); }
                        Box(G, 0.05f, 0.04f, 0.12f, 0, 0.012f, 1.18f, dark);
                        for (int i = 0; i < 3; i++) Box(G, 0.056f, 0.012f, 0.016f, 0, 0.012f, 1.14f + i * 0.035f, mid);
                        // 瞄准镜
                        CylZ(G, 0.032f, 0.36f, 0, 0.125f, 0.12f, dark, 16);
                        CylZ(G, 0.048f, 0.1f, 0, 0.125f, 0.34f, dark, 16);
                        CylZ(G, 0.042f, 0.07f, 0, 0.125f, -0.09f, dark, 16);
                        CylZ(G, 0.05f, 0.01f, 0, 0.125f, 0.26f, glow, 16);
                        Box(G, 0.03f, 0.03f, 0.03f, 0, 0.165f, 0.12f, mid); Box(G, 0.03f, 0.03f, 0.03f, 0.042f, 0.125f, 0.12f, mid);
                        Mesh(G, MeshGen.Quad(), new Vector3(0, 0.125f, 0.391f), lens).localScale = new Vector3(0.09f, 0.09f, 1);
                        Box(G, 0.028f, 0.05f, 0.03f, 0, 0.07f, 0.02f, mid); Box(G, 0.028f, 0.05f, 0.03f, 0, 0.07f, 0.24f, mid);
                        // 两脚架（收起）
                        foreach (int s in new[] { -1, 1 }) Box(G, 0.012f, 0.012f, 0.22f, s * 0.018f, -0.085f, 0.5f, mid);
                        // 枪栓
                        rig.bolt = Pivot(G, new Vector3(0.04f, 0.03f, -0.05f), t => { Box(t, 0.06f, 0.012f, 0.012f, 0.03f, 0, 0, steel); Sph(t, 0.017f, 0.065f, -0.005f, 0, dark); });
                        rig.mag = Pivot(G, new Vector3(0, -0.07f, 0.12f), t => { Box(t, 0.05f, 0.09f, 0.1f, 0, -0.035f, 0, poly); Box(t, 0.052f, 0.012f, 0.1f, 0, -0.075f, 0, glow); });
                        // 握把 / 骨架枪托
                        Box(G, 0.05f, 0.14f, 0.065f, 0, -0.11f, -0.04f, poly).localRotation = Quaternion.Euler(14, 0, 0);
                        Box(G, 0.056f, 0.028f, 0.32f, 0, 0.0f, -0.3f, poly);
                        Box(G, 0.056f, 0.028f, 0.28f, 0, -0.11f, -0.3f, poly);
                        Box(G, 0.056f, 0.12f, 0.03f, 0, -0.055f, -0.18f, poly);
                        Box(G, 0.064f, 0.17f, 0.04f, 0, -0.05f, -0.46f, dark);
                        Box(G, 0.06f, 0.035f, 0.14f, 0, 0.035f, -0.29f, paint);
                        Box(G, 0.012f, 0.06f, 0.012f, 0, -0.15f, -0.4f, mid);
                        rig.sightY = 0.125f;
                        rig.eject = new GameObject("eject").transform; rig.eject.SetParent(G, false); rig.eject.localPosition = new Vector3(0.045f, 0.03f, 0.06f);
                        rig.gripR = new Vector3(0, -0.08f, -0.04f); rig.gripL = new Vector3(0, -0.05f, 0.36f); gripAng = 14; rig.hipAdj = new Vector3(-0.005f, 0.012f, -0.02f);
                        mz = 1.25f; break;
                    }
                case GunKind.Deagle:
                    {
                        rig.slide = new GameObject("slide").transform; rig.slide.SetParent(G, false);
                        Box(rig.slide, 0.062f, 0.072f, 0.36f, 0, 0.05f, 0.14f, mid);
                        Box(rig.slide, 0.064f, 0.03f, 0.22f, 0, 0.07f, 0.2f, paint);
                        Box(rig.slide, 0.066f, 0.005f, 0.2f, 0, 0.055f, 0.18f, glow);
                        for (int i = 0; i < 6; i++) Box(rig.slide, 0.066f, 0.05f, 0.006f, 0, 0.05f, -0.025f + i * 0.014f, dark);
                        for (int i = 0; i < 3; i++) Box(rig.slide, 0.02f, 0.004f, 0.02f, 0, 0.087f, 0.22f + i * 0.035f, dark); // 顶部泄气孔
                        Box(rig.slide, 0.01f, 0.018f, 0.012f, 0.016f, 0.095f, -0.025f, dark); Box(rig.slide, 0.01f, 0.018f, 0.012f, -0.016f, 0.095f, -0.025f, dark);
                        Box(rig.slide, 0.008f, 0.02f, 0.012f, 0, 0.096f, 0.3f, dark);
                        Sph(rig.slide, 0.004f, 0, 0.105f, 0.3f, glowHot);
                        CylZ(G, 0.016f, 0.03f, 0, 0.055f, 0.33f, steel);
                        Box(G, 0.056f, 0.045f, 0.3f, 0, 0.0f, 0.13f, dark);
                        for (int i = 0; i < 3; i++) Box(G, 0.058f, 0.006f, 0.012f, 0, -0.018f, 0.2f + i * 0.03f, mid);
                        Box(G, 0.01f, 0.01f, 0.08f, 0, -0.045f, 0.1f, mid);
                        Box(G, 0.016f, 0.02f, 0.016f, 0, 0.045f, -0.045f, steel); // 击锤
                        Box(G, 0.056f, 0.2f, 0.082f, 0, -0.11f, -0.01f, poly).localRotation = Quaternion.Euler(12, 0, 0);
                        foreach (int s in new[] { -1, 1 }) Box(G, 0.004f, 0.13f, 0.06f, s * 0.03f, -0.105f, -0.015f, paint).localRotation = Quaternion.Euler(12, 0, 0);
                        rig.mag = Pivot(G, new Vector3(0, -0.2f, -0.03f), t => { Box(t, 0.05f, 0.03f, 0.08f, 0, 0, 0, dark); Box(t, 0.052f, 0.006f, 0.082f, 0, -0.012f, 0, glow); });
                        rig.sightY = 0.105f;
                        rig.eject = new GameObject("eject").transform; rig.eject.SetParent(G, false); rig.eject.localPosition = new Vector3(0.035f, 0.06f, 0.08f);
                        rig.gripR = new Vector3(0, -0.1f, -0.015f); rig.gripL = new Vector3(-0.012f, -0.14f, 0.005f); gripAng = 12; rig.hipAdj = new Vector3(-0.045f, 0.05f, 0.02f);
                        mz = 0.37f; break;
                    }
                default: // 冲锋枪
                    {
                        Box(G, 0.09f, 0.12f, 0.34f, 0, 0, 0.1f, dark);
                        Box(G, 0.094f, 0.045f, 0.24f, 0, 0.045f, 0.12f, paint);
                        // 能量线圈窗口
                        Box(G, 0.096f, 0.04f, 0.12f, 0, -0.012f, 0.14f, mid);
                        foreach (int s in new[] { -1, 1 }) CylZ(G, 0.016f, 0.1f, s * 0.04f, -0.012f, 0.14f, glow, 8);
                        for (int i = 0; i < 4; i++) Box(G, 0.098f, 0.044f, 0.006f, 0, -0.012f, 0.095f + i * 0.03f, dark);
                        // 枪管护套（多孔）
                        CylZ(G, 0.032f, 0.18f, 0, 0.01f, 0.36f, poly, 12);
                        for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 }) Sph(G, 0.008f, s * 0.031f, 0.01f, 0.31f + i * 0.045f, glowHot);
                        CylZ(G, 0.017f, 0.1f, 0, 0.012f, 0.49f, steel);
                        Box(G, 0.03f, 0.03f, 0.04f, 0, 0.012f, 0.55f, dark);
                        rig.mag = Pivot(G, new Vector3(0, -0.06f, 0.12f), t => { Box(t, 0.046f, 0.2f, 0.056f, 0, -0.1f, 0, poly); Box(t, 0.048f, 0.17f, 0.01f, 0, -0.1f, 0.026f, glow); Box(t, 0.05f, 0.016f, 0.06f, 0, -0.205f, 0, dark); });
                        Box(G, 0.054f, 0.14f, 0.062f, 0, -0.11f, -0.04f, poly).localRotation = Quaternion.Euler(14, 0, 0);
                        Box(G, 0.01f, 0.008f, 0.07f, 0, -0.065f, 0.04f, mid);
                        foreach (int s in new[] { -1, 1 }) Box(G, 0.012f, 0.012f, 0.22f, s * 0.03f, 0.0f, -0.18f, mid);
                        Box(G, 0.075f, 0.07f, 0.022f, 0, -0.01f, -0.29f, dark);
                        Box(G, 0.04f, 0.02f, 0.05f, 0, 0.074f, 0.06f, dark);
                        Box(G, 0.036f, 0.03f, 0.006f, 0, 0.098f, 0.075f, dark);
                        Sph(G, 0.004f, 0, 0.098f, 0.072f, glowHot);
                        rig.bolt = Box(G, 0.02f, 0.016f, 0.03f, -0.05f, 0.03f, 0.04f, steel);
                        rig.sightY = 0.098f;
                        rig.eject = new GameObject("eject").transform; rig.eject.SetParent(G, false); rig.eject.localPosition = new Vector3(0.05f, 0.03f, 0.12f);
                        rig.gripR = new Vector3(0, -0.08f, -0.04f); rig.gripL = new Vector3(0, 0.012f, 0.31f); gripAng = 14; rig.hipAdj = new Vector3(-0.015f, 0.022f, 0);
                        mz = 0.57f; break;
                    }
            }
            if (hands) BuildHands(rig, c, gripAng);
            if (rig.mag != null) { rig.magHome = rig.mag.localPosition; rig.magRot = rig.mag.localRotation; }
            if (rig.slide != null) rig.slideHome = rig.slide.localPosition;
            if (rig.pump != null) rig.pumpHome = rig.pump.localPosition;
            if (rig.bolt != null) rig.boltHome = rig.bolt.localPosition;
            if (rig.shells != null) { rig.shellHome = new Vector3[rig.shells.Length]; for (int i = 0; i < rig.shells.Length; i++) rig.shellHome[i] = rig.shells[i].localPosition; }
            bool pistol = c.gun.kind == GunKind.Deagle;
            // 枪口：火焰（交叉面片）+ 光源
            rig.muzzle = new GameObject("muzzle").transform; rig.muzzle.SetParent(G, false); rig.muzzle.localPosition = new Vector3(0, pistol ? 0.055f : c.gun.kind == GunKind.Shotgun ? 0.005f : 0.015f, mz);
            var fl = new GameObject("flash").transform; fl.SetParent(rig.muzzle, false);
            var fm = Mats.Particle(Tex.Flash(), true, null); Mats.SetFxColor(fm, Color.Lerp(GameData.Hex(0xffc070), c.color, 0.25f), 1, 4f);
            var f1 = Mesh(fl, MeshGen.Quad(), new Vector3(0, 0, 0.06f), fm); f1.localScale = new Vector3(0.12f, 0.36f, 1); f1.localRotation = Quaternion.Euler(0, 90, 0);
            var f2 = Mesh(fl, MeshGen.Quad(), new Vector3(0, 0, 0.06f), fm); f2.localScale = new Vector3(0.36f, 0.12f, 1); f2.localRotation = Quaternion.Euler(90, 0, 0);
            var f3 = Mesh(fl, MeshGen.Quad(), new Vector3(0, 0, 0.01f), fm); f3.localScale = new Vector3(0.22f, 0.22f, 1); f3.localRotation = Quaternion.Euler(0, 180, 0);
            fl.name = "flash"; fl.gameObject.SetActive(false); rig.flash = fl;
            if (!hands) return rig;
            var lgo = new GameObject("flashLight"); lgo.transform.SetParent(rig.muzzle, false); lgo.transform.localPosition = new Vector3(0, 0.05f, 0.55f);
            rig.flashLight = lgo.AddComponent<Light>(); rig.flashLight.type = LightType.Point; rig.flashLight.range = 9;
            rig.flashLight.color = Color.Lerp(GameData.Hex(0xffb060), c.color, 0.3f); rig.flashLight.intensity = 0; rig.flashLight.shadows = LightShadows.None;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return rig;
        }

        // ---------------- 手臂：装甲手套 + 护腕 + 前臂（往镜头外延伸，不会被看成握把） ----------------
        public static void HandMats(int cid, out Material glove, out Material plate, out Material sleeve, out Material accent, out Material glow)
        {
            var c = GameData.Chars[cid];
            glove = MetalSurf(GameData.Hex(0x3a3e48), 0.3f, 0.45f, Color.black);
            plate = MetalSurf(GameData.Hex(0x8e939e), 0.85f, 0.68f, Color.black);
            sleeve = MetalSurf(GameData.Hex(0x2a2d36), 0.3f, 0.45f, Color.black);
            accent = Paint(c.color, 0.55f);
            glow = Mats.Glow(c.color, 1, true, 2f);
        }

        // 一根手指：两节，fwd 方向延伸、curl 弯曲
        static void Finger(Transform h, Vector3 at, Vector3 dir1, Vector3 dir2, float l1, float l2, float th, Material m)
        {
            var b = at + dir1.normalized * l1;
            Limb(h, at, b, th, th, m);
            Limb(h, b, b + dir2.normalized * l2, th * 0.92f, th * 0.92f, m);
        }

        // 右手：握住握把。手背朝右（+x），四指从握把前方绕到左侧，拇指搭在左侧上方，食指伸向扳机
        public static Transform HandGrip(Transform parent, Vector3 at, float ang, int cid, bool withArm = true)
        {
            Material glove, plate, sleeve, accent, glow; HandMats(cid, out glove, out plate, out sleeve, out accent, out glow);
            var h = new GameObject("handR").transform; h.SetParent(parent, false); h.localPosition = at; h.localRotation = Quaternion.Euler(ang, 0, 0);
            Box(h, 0.03f, 0.1f, 0.085f, 0.043f, -0.005f, -0.005f, glove);                // 手背
            Box(h, 0.012f, 0.07f, 0.06f, 0.062f, 0.0f, 0.0f, plate);                     // 手背装甲
            Box(h, 0.006f, 0.045f, 0.01f, 0.069f, 0.0f, 0.015f, glow);
            for (int i = 0; i < 3; i++)
            {
                float y = -0.014f - i * 0.026f;
                Finger(h, new Vector3(0.03f, y, 0.03f), new Vector3(-0.2f, 0, 1), new Vector3(-1, 0, -0.35f), 0.03f, 0.055f, 0.022f, glove);
                Box(h, 0.014f, 0.016f, 0.016f, 0.042f, y, 0.036f, plate);               // 指节护甲
            }
            Finger(h, new Vector3(0.025f, 0.03f, 0.03f), new Vector3(-0.15f, -0.1f, 1), new Vector3(-0.4f, -0.5f, 1), 0.03f, 0.03f, 0.02f, glove); // 食指
            Finger(h, new Vector3(-0.02f, 0.03f, -0.02f), new Vector3(-0.6f, 0.4f, 1), new Vector3(0, 0.1f, 1), 0.03f, 0.035f, 0.024f, glove); // 拇指
            Box(h, 0.08f, 0.085f, 0.05f, 0.022f, -0.03f, -0.065f, plate);                // 护腕
            Box(h, 0.006f, 0.05f, 0.036f, 0.064f, -0.03f, -0.065f, accent);
            if (withArm)
            {
                var wrist = new Vector3(0.025f, -0.035f, -0.08f);
                var elbow = new Vector3(0.12f, -0.27f, -0.6f);
                Limb(h, wrist, elbow, 0.095f, 0.09f, sleeve);
                Limb(h, wrist + new Vector3(0.012f, 0.032f, -0.05f), Vector3.Lerp(wrist, elbow, 0.62f) + new Vector3(0.012f, 0.037f, 0), 0.035f, 0.02f, accent);
                Limb(h, wrist + new Vector3(0.052f, 0.0f, -0.04f), Vector3.Lerp(wrist, elbow, 0.5f) + new Vector3(0.052f, 0, 0), 0.012f, 0.05f, plate);
                Limb(h, wrist + new Vector3(0.058f, 0.0f, -0.06f), Vector3.Lerp(wrist, elbow, 0.4f) + new Vector3(0.058f, 0, 0), 0.006f, 0.012f, glow);
            }
            return h;
        }

        // 左手：贴在护木左侧（镜头这一侧），手背和护腕朝向镜头，拇指压在护木上方，四指从下方绕到右侧
        public static Transform HandSupport(Transform parent, Vector3 at, int cid, bool pistol, bool withArm = true)
        {
            Material glove, plate, sleeve, accent, glow; HandMats(cid, out glove, out plate, out sleeve, out accent, out glow);
            var h = new GameObject("handL").transform; h.SetParent(parent, false); h.localPosition = at;
            Vector3 wrist, elbow;
            if (pistol)
            {
                // 双手持枪：左手包住右手，手背在左侧
                h.localRotation = Quaternion.Euler(12, 0, 0);
                Box(h, 0.032f, 0.085f, 0.085f, -0.052f, -0.01f, 0.0f, glove);
                Box(h, 0.012f, 0.06f, 0.06f, -0.07f, -0.01f, 0.0f, plate);
                for (int i = 0; i < 3; i++) Finger(h, new Vector3(-0.04f, -0.03f - i * 0.022f, 0.035f), new Vector3(0.3f, 0, 1), new Vector3(1, 0, -0.2f), 0.025f, 0.06f, 0.02f, glove);
                Finger(h, new Vector3(-0.035f, 0.03f, 0.0f), new Vector3(0.2f, 0.3f, 1), new Vector3(0, 0, 1), 0.03f, 0.03f, 0.022f, glove);
                Box(h, 0.075f, 0.08f, 0.05f, -0.045f, -0.03f, -0.065f, plate);
                Box(h, 0.006f, 0.05f, 0.036f, -0.085f, -0.03f, -0.065f, accent);
                wrist = new Vector3(-0.045f, -0.035f, -0.09f); elbow = new Vector3(-0.22f, -0.28f, -0.5f);
            }
            else
            {
                Box(h, 0.032f, 0.075f, 0.1f, -0.06f, -0.005f, 0, glove);                 // 手掌贴左侧
                Box(h, 0.014f, 0.06f, 0.075f, -0.078f, -0.005f, 0, plate);               // 手背装甲
                Box(h, 0.006f, 0.012f, 0.06f, -0.086f, 0.012f, 0, glow);
                for (int i = 0; i < 4; i++)
                {
                    float z = -0.034f + i * 0.023f;
                    Finger(h, new Vector3(-0.05f, -0.04f, z), new Vector3(1, -0.4f, 0), new Vector3(0.5f, 1, 0), 0.06f, 0.035f, 0.02f, glove); // 从下面绕到右侧
                }
                Finger(h, new Vector3(-0.055f, 0.03f, -0.03f), new Vector3(0.6f, 0.6f, 0.5f), new Vector3(0.2f, 0, 1), 0.035f, 0.04f, 0.022f, glove); // 拇指压在上方
                Box(h, 0.08f, 0.082f, 0.055f, -0.05f, -0.03f, -0.075f, plate);           // 护腕
                Box(h, 0.006f, 0.05f, 0.04f, -0.092f, -0.03f, -0.075f, accent);
                wrist = new Vector3(-0.055f, -0.035f, -0.095f); elbow = new Vector3(-0.28f, -0.3f, -0.42f);
            }
            if (withArm)
            {
                Limb(h, wrist, elbow, 0.092f, 0.088f, sleeve);
                Limb(h, wrist + new Vector3(-0.01f, 0.032f, -0.05f), Vector3.Lerp(wrist, elbow, 0.6f) + new Vector3(-0.01f, 0.037f, 0), 0.035f, 0.02f, accent);
                Limb(h, wrist + new Vector3(-0.05f, 0.0f, -0.04f), Vector3.Lerp(wrist, elbow, 0.5f) + new Vector3(-0.05f, 0, 0), 0.012f, 0.05f, plate);
                Limb(h, wrist + new Vector3(-0.056f, 0.0f, -0.06f), Vector3.Lerp(wrist, elbow, 0.4f) + new Vector3(-0.056f, 0, 0), 0.006f, 0.012f, glow);
            }
            return h;
        }
        static void BuildHands(GunRig rig, CharDef c, float gripAng)
        {
            bool pistol = c.gun.kind == GunKind.Deagle;
            rig.handR = HandGrip(rig.transform, rig.gripR, gripAng, c.id);
            rig.handL = HandSupport(rig.transform, rig.gripL, c.id, pistol);
            rig.handRHome = rig.handR.localPosition; rig.handRRot = rig.handR.localRotation;
            rig.handLHome = rig.handL.localPosition; rig.handLRot = rig.handL.localRotation;
        }
    }
}
