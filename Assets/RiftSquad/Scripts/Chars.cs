// 裂隙小队 · 角色模型：五个角色各有独立轮廓（披风 / 机械翼 / 排气管 / 机械臂 / 长风衣），
// 布料、翅膀、机械臂、无人机都是程序动画，随移动和转身摆动。全部为原创设计。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static partial class Models
    {
        // 一条可摆动的布料链：n 段，每段一个枢轴，越往下摆幅越大
        static Transform Cloth(PlayerView v, Transform parent, Vector3 pos, Vector3 rest, float w, float len, int n, float thick, Material m, float amp, Material edge = null, float taper = 0.94f)
        {
            float seg = len / n; Transform root = null, cur = parent; Vector3 at = pos;
            for (int i = 0; i < n; i++)
            {
                var pv = new GameObject("cloth" + i).transform; pv.SetParent(cur, false); pv.localPosition = at;
                var r = i == 0 ? rest : Vector3.zero; pv.localRotation = Quaternion.Euler(r);
                Box(pv, w, seg * 1.04f, thick, 0, -seg / 2, 0, m);
                if (edge != null && i == n - 1) Box(pv, w * 1.01f, 0.018f, thick * 1.2f, 0, -seg + 0.012f, 0, edge);
                v.cloth.Add(pv); v.clothRest.Add(r); v.clothAmp.Add(amp * (0.6f + i * 0.45f));
                if (root == null) root = pv;
                cur = pv; at = new Vector3(0, -seg, 0); w *= taper;
            }
            return root;
        }

        static void Glove(Transform p, Vector3 at, Material glove, Material plate, float s = 1)
        {
            Box(p, 0.095f * s, 0.1f * s, 0.11f * s, at.x, at.y, at.z, glove);
            Box(p, 0.1f * s, 0.04f * s, 0.07f * s, at.x, at.y + 0.04f * s, at.z - 0.02f, plate);
        }

        public static PlayerView Player(int cid, string name)
        {
            if (HDAvailable(cid)) return PlayerHD(cid, name);
            var c = GameData.Chars[cid];
            var root = new GameObject("Player_" + name);
            var v = root.AddComponent<PlayerView>(); v.cid = cid; v.pname = name;
            var I = new GameObject("inner").transform; I.SetParent(root.transform, false); v.inner = I;
            var col = c.color;
            var suit = MetalSurf(GameData.Hex(0x1b1e27), 0.4f, 0.45f, Color.black, false);
            var armor = MetalSurf(Color.Lerp(col, GameData.Hex(0x2a2d3a), 0.4f), 0.55f, 0.62f, col * 0.08f, false);
            var white = MetalSurf(GameData.Hex(0xb9bec8), 0.6f, 0.62f, Color.black, false);  // 机甲白
            var dark = MetalSurf(GameData.Hex(0x0e0f14), 0.7f, 0.5f, Color.black);
            var plate = MetalSurf(GameData.Hex(0x343844), 0.8f, 0.66f, Color.black, false);
            var steel = MetalSurf(GameData.Hex(0x7d828e), 0.95f, 0.78f, Color.black);
            var glove = MetalSurf(GameData.Hex(0x16181e), 0.2f, 0.35f, Color.black);
            var fabric = Mats.Lit(Color.Lerp(col, GameData.Hex(0x15161c), 0.78f), Color.black, 0, 0.05f, 0.15f);
            var fabric2 = Mats.Lit(GameData.Hex(0x1a1b22), Color.black, 0, 0.05f, 0.12f);
            var glow = Mats.Glow(col, 1, true, 3f);
            var visor = Mats.Glow(Color.Lerp(col, Color.white, 0.55f), 1, true, 3.5f);
            v.mats.Add(suit); v.mats.Add(armor); v.mats.Add(white); v.mats.Add(plate);
            bool heavy = cid == C.Shotgun, slim = cid == C.Sniper;
            float bw = heavy ? 1.2f : slim ? 0.9f : 1f;
            // 主色调：C-23 / 罗恩偏机甲白，渡鸦 / 凯恩偏暗色，伏特为工装色
            var shell = cid == C.Assault || cid == C.Shotgun ? white : armor;
            var trim = cid == C.Assault || cid == C.Shotgun ? armor : plate;

            // ---------- 腿：锥管大腿 / 小腿 + 圆角护板 + 车削护膝 ----------
            System.Func<int, Transform> Leg = s => Pivot(I, new Vector3(0.125f * s * bw, 0.92f, 0), t =>
            {
                TubeObj(t, new Vector3(0, -0.03f, 0), new Vector3(0, -0.42f, 0.012f), 0.098f * bw, 0.07f * bw, suit, 1.05f);
                PlateObj(t, 0.17f * bw, 0.25f, 0.04f, 0.05f, new Vector3(0, -0.18f, 0.08f), new Vector3(-4, 0, 0), shell);   // 大腿前甲
                PlateObj(t, 0.2f, 0.2f, 0.03f, 0.04f, new Vector3(0.096f * s * bw, -0.19f, 0), Vector3.zero, trim, true);     // 大腿侧甲
                Box(t, 0.012f, 0.12f, 0.02f, 0.114f * s * bw, -0.2f, 0.05f, glow);
                var kn = LatheY(t, "knee", new Vector3(0, -0.45f, 0.06f), 1.1f * bw, 0.8f, trim, -0.06f, 0.0f, -0.05f, 0.06f, 0.0f, 0.07f, 0.04f, 0.055f, 0.06f, 0.0f);   // 护膝
                kn.localRotation = Quaternion.Euler(80, 0, 0);
                TubeObj(t, new Vector3(0, -0.47f, 0), new Vector3(0, -0.8f, -0.01f), 0.078f * bw, 0.056f * bw, suit, 1.05f);
                PlateObj(t, 0.15f * bw, 0.3f, 0.035f, 0.05f, new Vector3(0, -0.63f, 0.065f), new Vector3(4, 0, 0), shell);    // 护胫
                Box(t, 0.15f * bw, 0.17f, 0.1f, 0, -0.66f, -0.06f, plate);                    // 小腿后推进器
                Box(t, 0.08f, 0.03f, 0.02f, 0, -0.74f, -0.115f, glow);
                Box(t, 0.2f * bw, 0.13f, 0.33f, 0, -0.865f, 0.05f, dark);                     // 靴
                Box(t, 0.205f * bw, 0.035f, 0.34f, 0, -0.925f, 0.05f, plate);
                Box(t, 0.19f * bw, 0.06f, 0.1f, 0, -0.84f, 0.17f, trim).localRotation = Quaternion.Euler(-25, 0, 0);
                if (cid == C.Gunslinger && s < 0)                                             // 腿挂枪套
                { Box(t, 0.05f, 0.2f, 0.12f, 0.13f * s, -0.28f, 0, fabric2); Box(t, 0.055f, 0.06f, 0.06f, 0.13f * s, -0.16f, 0.02f, steel); }
            });
            v.legL = Leg(1); v.legR = Leg(-1);

            // ---------- 骨盆 / 腰：车削出收腰 ----------
            LatheY(I, "pelvis", Vector3.zero, 1.12f * bw, 0.68f, dark, 0.84f, 0.0f, 0.85f, 0.15f, 0.93f, 0.2f, 1.0f, 0.19f, 1.05f, 0.16f, 1.06f, 0.0f);
            LatheY(I, "belt", Vector3.zero, 1.15f * bw, 0.7f, plate, 1.015f, 0.195f, 1.025f, 0.205f, 1.055f, 0.205f, 1.065f, 0.19f);
            Box(I, 0.08f, 0.05f, 0.02f, 0, 1.04f, 0.15f, glow);
            foreach (int s in new[] { -1, 1 }) PlateObj(I, 0.2f, 0.17f, 0.03f, 0.04f, new Vector3(0.235f * s * bw, 0.92f, 0), new Vector3(0, 0, 8 * s), trim, true);   // 胯甲
            // ---------- 躯干：车削胸廓 + 三道分段腹甲环 + 胸甲板 ----------
            LatheY(I, "abdomen", Vector3.zero, 1.05f * bw, 0.66f, suit, 1.05f, 0.155f, 1.15f, 0.15f, 1.25f, 0.165f);
            for (int k = 0; k < 3; k++)
            {
                float y = 1.085f + k * 0.055f, r = 0.158f + k * 0.006f;
                LatheY(I, "abSeg", Vector3.zero, 1.05f * bw, 0.7f, plate, y - 0.022f, r, y - 0.016f, r + 0.013f, y + 0.016f, r + 0.013f, y + 0.022f, r);
            }
            LatheY(I, "chest", Vector3.zero, 1.0f * bw, 0.64f, suit, 1.22f, 0.17f, 1.3f, 0.205f, 1.42f, 0.222f, 1.52f, 0.215f, 1.59f, 0.18f, 1.63f, 0.11f, 1.635f, 0.0f);
            LatheY(I, "cuirass", new Vector3(0, 0, 0.012f), 1.0f * bw, 0.66f, shell, 1.27f, 0.19f, 1.32f, 0.212f, 1.42f, 0.228f, 1.5f, 0.222f, 1.55f, 0.2f);
            foreach (int s in new[] { -1, 1 })
            {
                var pec = PlateObj(I, 0.16f * bw, 0.13f, 0.04f, 0.045f, new Vector3(0.1f * s * bw, 1.42f, 0.135f), new Vector3(-10, 14 * s, 0), shell); // 胸甲板
                Box(I, 0.012f, 0.08f, 0.012f, 0.055f * s, 1.33f, 0.17f, glow);                 // 胸口灯条
            }
            PlateObj(I, 0.07f, 0.07f, 0.03f, 0.02f, new Vector3(0, 1.31f, 0.15f), Vector3.zero, plate); Sph(I, 0.022f, 0, 1.31f, 0.168f, glow);   // 核心
            LatheY(I, "collar", Vector3.zero, 1.05f * bw, 0.85f, plate, 1.56f, 0.17f, 1.6f, 0.18f, 1.64f, 0.15f, 1.66f, 0.09f);
            TubeObj(I, new Vector3(0, 1.62f, 0), new Vector3(0, 1.72f, 0), 0.06f, 0.055f, suit);   // 颈
            Box(I, 0.16f, 0.04f, 0.15f, 0, 1.7f, 0, plate);

            // ---------- 肩甲：顶壳 + 多片叠甲 ----------
            float padS = heavy ? 1.3f : slim ? 0.8f : 0.95f;
            foreach (int s in new[] { -1, 1 })
            {
                var sp = Pauldron(I, new Vector3(0.33f * s * bw, 1.62f, 0), s, padS, heavy ? 4 : slim ? 2 : 3, shell, trim, glow);
                if (heavy) { Box(sp, 0.06f, 0.12f, 0.06f, 0.0f, 0.1f, -0.06f, trim); }
            }

            // ---------- 头 ----------
            v.head = new GameObject("head").transform; v.head.SetParent(I, false); v.head.localPosition = new Vector3(0, 1.77f, 0);
            var H = v.head;

            // ---------- 瞄准枢轴：枪 + 双臂一起随俯仰转动，手不会和枪脱节 ----------
            var aim = new GameObject("aim").transform; aim.SetParent(I, false); aim.localPosition = new Vector3(0, 1.45f, 0);
            v.aim = aim; v.armL = aim; v.armR = aim; v.gun = aim;
            var gunPos = new Vector3(-0.15f, -0.22f, 0.38f);
            bool pistol = c.gun.kind == GunKind.Deagle;
            float gsc = pistol ? 1.0f : 0.82f;
            var vmOff = new Vector3(0, 0.02f, pistol ? 0.08f : -0.02f);
            Vector3 gR, gL;
            {
                var gm = new GameObject("gunModel").transform; gm.SetParent(aim, false); gm.localPosition = gunPos; v.gunModel = gm;
                var vm = ViewModel(cid, false);
                vm.transform.SetParent(gm, false); vm.transform.localPosition = vmOff; vm.transform.localScale = Vector3.one * gsc;
                gR = gunPos + vmOff + vm.gripR * gsc; gL = gunPos + vmOff + vm.gripL * gsc;
                foreach (var r in vm.GetComponentsInChildren<Renderer>(true)) { if (!Mats.IsFx(r.sharedMaterial)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; } }
                Object.Destroy(vm);
            }
            // 手臂：肩 → 肘 → 手（两段装甲 + 护肘 + 手套）
            System.Action<int, Vector3> Arm = (s, hand) =>
            {
                var sh = new Vector3(0.32f * s * bw, 0.08f, -0.02f);
                var elbow = Vector3.Lerp(sh, hand, 0.5f) + new Vector3(0.1f * s, -0.14f, -0.06f);
                float aw = heavy ? 1.25f : slim ? 0.9f : 1f;
                TubeObj(aim, sh, elbow, 0.062f * aw, 0.054f * aw, suit);
                Limb(aim, sh + new Vector3(0.02f * s, 0, 0), Vector3.Lerp(sh, elbow, 0.55f) + new Vector3(0.02f * s, 0, 0), 0.135f * aw, 0.12f * aw, trim);
                Sph(aim, 0.06f * aw, elbow.x, elbow.y, elbow.z, plate);
                TubeObj(aim, elbow, hand + (elbow - hand).normalized * 0.09f * aw, 0.052f * aw, 0.036f * aw, suit);
                Limb(aim, elbow + new Vector3(0, 0.05f * aw, 0), Vector3.Lerp(elbow, hand, 0.7f) + new Vector3(0, 0.05f * aw, 0), 0.1f * aw, 0.03f, shell);
                // 有关节的手（三节指骨 + 对掌拇指 + 腕关节 / 护腕），握把中心正好落在 hand 上
                BuildHand(aim, hand + new Vector3(0.029f * s, 0, -0.04f) * aw, Quaternion.identity, s, cid, HandPose.Fist, aw * 1.05f, fp: false);
            };
            Arm(-1, gR); Arm(1, gL);

            switch (cid)
            {
                // ===== C-23：重装突击兵 —— 棱角头盔 + T 形面罩 + 肩载导弹舱 + 战术披挂 =====
                case C.Assault:
                    {
                        // 头盔：侧面是一把往后掠的楔形（前额压低成眉檐，后脑拖出一条尾），不再是圆球
                        Profile(H, "helm", Vector3.zero, 0.27f, 0.035f, white, 0.17f, 0.07f, 0.12f, 0.15f, 0.0f, 0.18f, -0.13f, 0.15f, -0.26f, 0.06f, -0.22f, -0.02f, -0.12f, -0.06f, -0.04f, -0.12f, 0.1f, -0.12f, 0.15f, -0.02f);
                        foreach (int s in new[] { -1, 1 }) Profile(H, "cheek", new Vector3(0.14f * s, 0, 0), 0.03f, 0.01f, armor, 0.13f, 0.02f, 0.06f, 0.06f, -0.08f, 0.04f, -0.12f, -0.06f, 0.02f, -0.12f, 0.12f, -0.08f);   // 颊甲
                        var face = Mesh(H, MeshGen.Prism(4, 0.17f, 0.18f), new Vector3(0, 0.0f, 0.1f), white); face.localRotation = Quaternion.Euler(90, 45, 0); face.localScale = new Vector3(1, 0.6f, 1);
                        Box(H, 0.22f, 0.04f, 0.03f, 0, 0.04f, 0.155f, visor);                      // T 面罩横条
                        Box(H, 0.04f, 0.1f, 0.03f, 0, -0.01f, 0.158f, visor);                     // 竖条
                        Box(H, 0.2f, 0.05f, 0.2f, 0, -0.1f, 0.03f, plate);                        // 下颚
                        var fin = Box(H, 0.025f, 0.09f, 0.26f, 0, 0.17f, -0.02f, armor); fin.localRotation = Quaternion.Euler(10, 0, 0);
                        foreach (int s in new[] { -1, 1 }) { Box(H, 0.04f, 0.12f, 0.12f, 0.15f * s, 0.0f, -0.02f, armor); Box(H, 0.01f, 0.04f, 0.04f, 0.172f * s, 0.0f, -0.02f, glow); }
                        Cyl(H, 0.008f, 0.3f, -0.16f, 0.18f, -0.06f, dark); Sph(H, 0.016f, -0.16f, 0.33f, -0.06f, glow);
                        // 肩载导弹舱（右肩）
                        var pod = new GameObject("pod").transform; pod.SetParent(I, false); pod.localPosition = new Vector3(-0.36f, 1.8f, -0.08f); pod.localRotation = Quaternion.Euler(-8, 0, 0);
                        Box(pod, 0.18f, 0.15f, 0.3f, 0, 0, 0, armor); Box(pod, 0.19f, 0.03f, 0.31f, 0, 0.08f, 0, plate);
                        for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { CylZ(pod, 0.022f, 0.02f, -0.05f + j * 0.05f, -0.035f + i * 0.06f, 0.15f, dark, 8); Sph(pod, 0.012f, -0.05f + j * 0.05f, -0.035f + i * 0.06f, 0.16f, glow); }
                        Box(pod, 0.04f, 0.1f, 0.06f, 0.06f, -0.12f, -0.02f, plate);
                        // 背部：推进背包 + 短披风 + 腰前战术垂片
                        Box(I, 0.38f, 0.42f, 0.18f, 0, 1.36f, -0.25f, dark);
                        Box(I, 0.3f, 0.2f, 0.06f, 0, 1.3f, -0.36f, plate);
                        foreach (int s in new[] { -1, 1 }) { CylZ(I, 0.05f, 0.1f, 0.12f * s, 1.18f, -0.36f, steel, 10); Sph(I, 0.035f, 0.12f * s, 1.18f, -0.41f, glow); }
                        Cloth(v, I, new Vector3(0, 1.58f, -0.36f), new Vector3(6, 0, 0), 0.5f, 0.82f, 3, 0.025f, fabric, 1f, glow);
                        Cloth(v, I, new Vector3(0, 1.0f, 0.16f), new Vector3(-6, 0, 0), 0.17f, 0.32f, 2, 0.02f, fabric, 0.5f, glow);
                        Box(I, 0.12f, 0.12f, 0.02f, 0, 1.38f, 0.235f, armor);                      // 胸章
                        break;
                    }
                // ===== 罗恩-撕裂者：机甲重拳手 —— 巨型肩甲 + 背部排气管 + 臂盾 + 装甲裙 =====
                case C.Shotgun:
                    {
                        // 头盔：方肩梯形炮塔盔，宽而低，头埋进高领里
                        Profile(H, "helm", Vector3.zero, 0.36f, 0.04f, white, 0.17f, -0.08f, 0.18f, 0.08f, 0.1f, 0.15f, -0.12f, 0.15f, -0.19f, 0.06f, -0.17f, -0.12f, 0.06f, -0.14f);
                        foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) Box(H, 0.015f, 0.015f, 0.12f, 0.185f * s, -0.04f + k * 0.04f, -0.03f, dark);   // 侧面散热栅
                        Box(H, 0.34f, 0.1f, 0.26f, 0, -0.12f, 0.04f, armor);                      // 下颚护甲
                        Box(H, 0.28f, 0.035f, 0.03f, 0, 0.03f, 0.168f, visor);                    // 单条视缝
                        for (int i = 0; i < 4; i++) Box(H, 0.012f, 0.06f, 0.02f, -0.06f + i * 0.04f, -0.11f, 0.175f, dark);
                        Box(H, 0.08f, 0.06f, 0.34f, 0, 0.16f, -0.01f, armor);                     // 顶脊
                        foreach (int s in new[] { -1, 1 }) Box(H, 0.05f, 0.18f, 0.2f, 0.18f * s, 0.0f, -0.03f, plate);
                        Box(I, 0.5f, 0.18f, 0.34f, 0, 1.6f, 0.0f, plate);                          // 高领护颈
                        // 背部反应炉 + 排气管
                        Box(I, 0.5f, 0.5f, 0.22f, 0, 1.34f, -0.27f, dark);
                        Box(I, 0.4f, 0.3f, 0.06f, 0, 1.3f, -0.39f, white);
                        Sph(I, 0.06f, 0, 1.3f, -0.42f, glow);
                        foreach (int s in new[] { -1, 1 })
                        {
                            var ex = new GameObject("exhaust").transform; ex.SetParent(I, false); ex.localPosition = new Vector3(0.17f * s, 1.55f, -0.33f); ex.localRotation = Quaternion.Euler(-15, 0, -12 * s);
                            Cyl(ex, 0.05f, 0.5f, 0, 0.2f, 0, steel); Cyl(ex, 0.058f, 0.06f, 0, 0.42f, 0, dark); Cyl(ex, 0.04f, 0.02f, 0, 0.455f, 0, glow);
                            for (int k = 0; k < 3; k++) Cyl(ex, 0.056f, 0.012f, 0, 0.05f + k * 0.08f, 0, dark);
                        }
                        // 左臂臂盾
                        var sd = new GameObject("shield").transform; sd.SetParent(aim, false); sd.localPosition = gL + new Vector3(0.14f, 0.0f, -0.18f); sd.localRotation = Quaternion.Euler(0, 12, 0);
                        Box(sd, 0.04f, 0.36f, 0.44f, 0, 0, 0, white); Box(sd, 0.05f, 0.3f, 0.06f, 0, 0, 0.16f, armor); Box(sd, 0.05f, 0.03f, 0.36f, 0, 0.12f, 0, armor);
                        Box(sd, 0.055f, 0.02f, 0.2f, 0, -0.06f, 0, glow);
                        // 装甲裙（小幅摆动）
                        foreach (int s in new[] { -1, 1 }) Cloth(v, I, new Vector3(0.14f * s, 1.0f, 0.15f), new Vector3(-8, 0, 6 * s), 0.17f, 0.3f, 1, 0.04f, white, 0.25f);
                        Cloth(v, I, new Vector3(0, 1.0f, -0.16f), new Vector3(8, 0, 0), 0.36f, 0.3f, 1, 0.04f, armor, 0.25f);
                        break;
                    }
                // ===== 渡鸦：幽影狙击手 —— 兜帽斗篷 + 单眼面罩 + 刃羽机械翼 =====
                case C.Sniper:
                    {
                        var hm = LatheY(H, "skull", Vector3.zero, 0.92f, 1.05f, armor, -0.12f, 0.0f, -0.1f, 0.1f, 0.02f, 0.13f, 0.1f, 0.1f, 0.14f, 0.0f);
                        // 鸦喙面罩：从眼下往前下方伸出一截尖喙，侧影一眼认得出
                        Profile(H, "beak", Vector3.zero, 0.08f, 0.02f, dark, 0.08f, 0.02f, 0.3f, -0.1f, 0.06f, -0.12f, 0.04f, -0.04f);
                        Box(H, 0.2f, 0.1f, 0.06f, 0, -0.06f, 0.1f, dark);                         // 面罩
                        Box(H, 0.22f, 0.025f, 0.04f, 0, 0.03f, 0.135f, plate);
                        Sph(H, 0.026f, 0.04f, 0.03f, 0.155f, visor);                               // 单眼
                        v.eye = Sph(H, 0.012f, 0.04f, 0.03f, 0.172f, glow);
                        // 兜帽：前沿压到眉上，后面拖成一个往后上翘的尖角
                        Profile(H, "hood", Vector3.zero, 0.34f, 0.03f, fabric, 0.16f, 0.12f, 0.06f, 0.2f, -0.12f, 0.2f, -0.36f, 0.3f, -0.2f, 0.06f, -0.16f, -0.12f, -0.02f, -0.16f, 0.04f, -0.08f, -0.02f, 0.06f, 0.12f, 0.1f);
                        Box(I, 0.42f, 0.1f, 0.34f, 0, 1.6f, -0.02f, fabric);                       // 披肩
                        // 斗篷：主体 + 三条碎边
                        Cloth(v, I, new Vector3(0, 1.62f, -0.3f), new Vector3(5, 0, 0), 0.56f, 1.0f, 4, 0.02f, fabric, 1.1f);
                        foreach (int s in new[] { -1, 0, 1 }) Cloth(v, I, new Vector3(0.16f * s, 0.7f, -0.34f), new Vector3(10, 0, 4 * s), 0.12f, 0.32f, 2, 0.015f, fabric, 1.6f, glow);
                        foreach (int s in new[] { -1, 1 }) Cloth(v, I, new Vector3(0.18f * s, 1.58f, 0.12f), new Vector3(-4, 0, 3 * s), 0.12f, 0.5f, 2, 0.015f, fabric, 0.6f); // 前襟
                        // 机械翼
                        var wingGlow = Mats.Glow(col, 1, true, 1.4f);
                        Box(I, 0.3f, 0.3f, 0.12f, 0, 1.38f, -0.25f, dark);
                        Box(I, 0.06f, 0.24f, 0.02f, 0, 1.38f, -0.32f, glow);
                        foreach (int s in new[] { 1, -1 })
                        {
                            var wg = new GameObject("wing").transform; wg.SetParent(I, false); wg.localPosition = new Vector3(0.1f * s, 1.48f, -0.33f);
                            var rest = new Vector3(0, -25 * s, 18 * s); wg.localRotation = Quaternion.Euler(rest);
                            Limb(wg, Vector3.zero, new Vector3(0.38f * s, 0.24f, 0), 0.05f, 0.05f, plate);
                            Limb(wg, new Vector3(0.38f * s, 0.24f, 0), new Vector3(0.7f * s, 0.12f, 0), 0.035f, 0.035f, plate);
                            Sph(wg, 0.04f, 0.38f * s, 0.24f, 0, steel);
                            for (int f = 0; f < 5; f++)
                            {
                                float u = f / 4f; var a = Vector3.Lerp(new Vector3(0.12f * s, 0.1f, 0), new Vector3(0.68f * s, 0.12f, 0), u);
                                var fe = Mesh(wg, MeshGen.Prism(3, 0.05f, 0.62f - u * 0.18f), new Vector3(a.x, a.y - (0.3f - u * 0.08f), -0.01f), plate);
                                fe.localRotation = Quaternion.Euler(0, 0, (8 + u * 30) * s); fe.localScale = new Vector3(1, 1, 0.3f);
                                Box(fe, 0.004f, 0.46f - u * 0.14f, 0.02f, 0.02f * s, -0.02f, 0, wingGlow);
                            }
                            v.wings.Add(wg); v.wingRest.Add(rest);
                        }
                        break;
                    }
                // ===== 伏特：电弧工程师 —— 工具背包 + 两条机械臂 + 护目镜 + 伴飞无人机 =====
                case C.Engineer:
                    {
                        var hm = LatheY(H, "skull", Vector3.zero, 1.0f, 1.08f, armor, -0.13f, 0.0f, -0.1f, 0.12f, 0.03f, 0.15f, 0.11f, 0.12f, 0.16f, 0.0f);
                        foreach (int s in new[] { -1, 1 }) LatheY(H, "earmuff", new Vector3(0.155f * s, 0, 0), 1, 1, dark, -0.06f, 0.0f, -0.05f, 0.05f, 0.05f, 0.05f, 0.06f, 0.0f).localRotation = Quaternion.Euler(0, 0, 90);   // 工程师降噪耳罩
                        Profile(H, "resp", new Vector3(0, -0.02f, 0), 0.16f, 0.015f, plate, 0.1f, -0.03f, 0.17f, -0.06f, 0.16f, -0.12f, 0.08f, -0.13f);   // 扁平棱角呼吸面罩（不再是圆球）
                        foreach (int s in new[] { -1, 1 }) Box(H, 0.012f, 0.05f, 0.02f, 0.05f * s, -0.09f, 0.165f, dark);   // 两条进气栅   // 呼吸器
                        foreach (int s in new[] { -1, 1 }) { CylZ(H, 0.035f, 0.04f, 0.06f * s, 0.06f, 0.15f, dark, 12); CylZ(H, 0.028f, 0.01f, 0.06f * s, 0.06f, 0.172f, visor, 12); }
                        Box(H, 0.3f, 0.025f, 0.2f, 0, 0.06f, 0.05f, fabric2);                      // 护目镜带
                        foreach (int s in new[] { -1, 1 }) Cyl(H, 0.04f, 0.05f, 0.155f * s, 0.0f, 0, steel).localRotation = Quaternion.Euler(0, 0, 90);
                        Cyl(H, 0.007f, 0.26f, 0.16f, 0.15f, -0.04f, dark); Sph(H, 0.014f, 0.16f, 0.28f, -0.04f, glow);
                        Limb(H, new Vector3(-0.16f, -0.02f, 0), new Vector3(-0.08f, -0.09f, 0.14f), 0.012f, 0.012f, dark); // 麦克风
                        // 大工具背包
                        Box(I, 0.42f, 0.56f, 0.24f, 0, 1.33f, -0.28f, dark);
                        Box(I, 0.36f, 0.24f, 0.06f, 0, 1.24f, -0.42f, armor);
                        for (int k = 0; k < 3; k++) Box(I, 0.04f, 0.04f, 0.02f, -0.1f + k * 0.1f, 1.46f, -0.41f, k == 1 ? glow : steel);
                        Cyl(I, 0.06f, 0.3f, 0.24f, 1.32f, -0.28f, steel); Cyl(I, 0.062f, 0.03f, 0.24f, 1.4f, -0.28f, glow); // 侧罐
                        // 机械臂（背包两侧伸出，分三节，末端是夹爪 / 焊枪）
                        foreach (int s in new[] { 1, -1 })
                        {
                            var ma = new GameObject("mechArm").transform; ma.SetParent(I, false); ma.localPosition = new Vector3(0.2f * s, 1.55f, -0.32f);
                            var seg1 = Pivot(ma, Vector3.zero, t => { Limb(t, Vector3.zero, new Vector3(0.18f * s, 0.22f, 0.05f), 0.05f, 0.05f, plate); Sph(t, 0.045f, 0, 0, 0, steel); });
                            var seg2 = Pivot(seg1, new Vector3(0.18f * s, 0.22f, 0.05f), t => { Limb(t, Vector3.zero, new Vector3(0.1f * s, 0.05f, 0.26f), 0.04f, 0.04f, armor); Sph(t, 0.035f, 0, 0, 0, steel); });
                            Pivot(seg2, new Vector3(0.1f * s, 0.05f, 0.26f), t =>
                            {
                                Sph(t, 0.03f, 0, 0, 0, steel);
                                if (s > 0) { Limb(t, Vector3.zero, new Vector3(0, -0.03f, 0.1f), 0.015f, 0.04f, dark); Limb(t, Vector3.zero, new Vector3(0, 0.03f, 0.1f), 0.015f, 0.04f, dark); }
                                else { CylZ(t, 0.018f, 0.1f, 0, 0, 0.05f, dark, 8); Sph(t, 0.012f, 0, 0, 0.11f, glow); }
                            });
                            v.mechArms.Add(seg1); v.mechArms.Add(seg2);
                        }
                        // 工具腰带 + 线缆
                        for (int k = 0; k < 4; k++) Box(I, 0.07f, 0.09f, 0.06f, -0.18f + k * 0.12f, 0.98f, 0.15f, k % 2 == 0 ? fabric2 : armor);
                        Limb(I, new Vector3(0.15f, 1.2f, -0.2f), new Vector3(0.22f, 1.05f, 0.05f), 0.02f, 0.02f, glow);
                        // 伴飞无人机
                        var dr = new GameObject("drone").transform; dr.SetParent(I, false); dr.localPosition = new Vector3(-0.45f, 2.05f, -0.2f); v.drone = dr;
                        Sph(dr, 0.08f, 0, 0, 0, armor); Box(dr, 0.2f, 0.03f, 0.05f, 0, 0, 0, plate); Box(dr, 0.05f, 0.03f, 0.2f, 0, 0, 0, plate);
                        Sph(dr, 0.03f, 0, -0.01f, 0.07f, glow);
                        foreach (var q in new[] { new Vector3(0.1f, 0.02f, 0), new Vector3(-0.1f, 0.02f, 0), new Vector3(0, 0.02f, 0.1f), new Vector3(0, 0.02f, -0.1f) }) Ring(dr, 0.05f, 0.008f, q, glow, 10);
                        break;
                    }
                // ===== 凯恩-死线：赛博枪手 —— 帽檐盔冠 + 发光独眼 + 长风衣 + 飘动围巾 =====
                default:
                    {
                        var hm = LatheY(H, "skull", Vector3.zero, 0.92f, 1.05f, plate, -0.13f, 0.0f, -0.11f, 0.09f, 0.0f, 0.14f, 0.1f, 0.12f, 0.14f, 0.0f);   // 窄脸长颅
                        Profile(H, "jaw", Vector3.zero, 0.2f, 0.02f, dark, 0.15f, -0.02f, 0.14f, -0.1f, 0.06f, -0.15f, -0.06f, -0.12f, -0.04f, -0.02f);   // 棱角下颌口罩（不再是一颗圆球）
                        Box(H, 0.2f, 0.03f, 0.04f, 0, 0.03f, 0.13f, dark);
                        Sph(H, 0.022f, -0.05f, 0.03f, 0.15f, visor); v.eye = Sph(H, 0.013f, -0.05f, 0.03f, 0.165f, glow); // 独眼
                        Limb(H, new Vector3(-0.05f, 0.03f, 0.16f), new Vector3(-0.17f, 0.04f, 0.06f), 0.006f, 0.006f, glow);
                        // 宽檐帽：两侧上卷的帽檐 + 收腰的帽冠 + 顶部中间压出一道折痕
                        LatheY(H, "brim", new Vector3(0, 0.12f, 0), 1.0f, 1.15f, dark, -0.004f, 0.13f, 0.002f, 0.24f, 0.03f, 0.29f, 0.042f, 0.295f, 0.034f, 0.28f, 0.014f, 0.24f, 0.012f, 0.13f).localRotation = Quaternion.Euler(-6, 0, 0);   // 闭合截面：有厚度，从下面看也是实心的
                        LatheY(H, "crown", new Vector3(0, 0.12f, 0), 0.95f, 1.1f, dark, 0.0f, 0.145f, 0.06f, 0.14f, 0.13f, 0.13f, 0.16f, 0.09f, 0.15f, 0.0f);
                        LatheY(H, "band", new Vector3(0, 0.12f, 0), 0.95f, 1.1f, glow, 0.012f, 0.148f, 0.03f, 0.146f);
                        Box(H, 0.02f, 0.03f, 0.2f, 0, 0.27f, 0, plate);
                        var crest = Box(H, 0.02f, 0.06f, 0.24f, 0, 0.29f, -0.02f, armor); crest.localRotation = Quaternion.Euler(-8, 0, 0);
                        // 高领 + 围巾（飘在身后）
                        Box(I, 0.34f, 0.14f, 0.3f, 0, 1.62f, -0.01f, fabric);
                        Cloth(v, I, new Vector3(0.08f, 1.64f, -0.16f), new Vector3(30, 0, -10), 0.1f, 0.55f, 3, 0.015f, Mats.Lit(col * 0.8f, col * 0.15f, 0, 0.05f, 0.2f), 2.2f, null, 0.9f);
                        // 长风衣：背后两片开叉下摆 + 前襟两片
                        Box(I, 0.44f, 0.6f, 0.06f, 0, 1.33f, -0.17f, fabric);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Cloth(v, I, new Vector3(0.11f * s, 1.05f, -0.17f), new Vector3(4, 0, 3 * s), 0.21f, 0.8f, 3, 0.025f, fabric, 1.1f, glow, 1f);
                            Cloth(v, I, new Vector3(0.19f * s * bw, 1.05f, 0.1f), new Vector3(-3, 0, 6 * s), 0.15f, 0.75f, 3, 0.025f, fabric, 0.8f, glow, 1f);
                            Box(I, 0.06f, 0.6f, 0.03f, 0.18f * s, 1.35f, 0.18f, fabric);
                        }
                        for (int k = 0; k < 3; k++) Box(I, 0.03f, 0.03f, 0.02f, 0.05f, 1.45f - k * 0.1f, 0.235f, steel);
                        Box(I, 0.48f, 0.05f, 0.31f, 0, 1.06f, 0, fabric2);
                        Box(I, 0.08f, 0.06f, 0.02f, 0, 1.06f, 0.16f, steel);
                        break;
                    }
            }
            return v;
        }

        // 每帧：布料、翅膀、机械臂、无人机。spd = 水平速度（米/秒）
        public static void AnimatePlayer(PlayerView v, float spd, float dt, float time)
        {
            if (v == null) return;
            float yaw = v.inner.localEulerAngles.y;
            float dy = Mathf.DeltaAngle(v.lastYaw, yaw); v.lastYaw = yaw;
            v.turnVel = Mathf.Lerp(v.turnVel, Mathf.Clamp(dy / Mathf.Max(dt, 0.001f), -400, 400), Mathf.Clamp01(dt * 6));
            float run = Mathf.Clamp01(spd / 7f);
            float ph = v.GetInstanceID() * 0.37f;
            for (int i = 0; i < v.cloth.Count; i++)
            {
                float a = v.clothAmp[i];
                float flow = run * 6 * a;                                  // 跑动时往后飘
                float flutter = Mathf.Sin(time * (5 + run * 6) + i * 0.9f + ph) * (1.2f + run * 2.2f) * a;
                float side = -v.turnVel * 0.025f * a + Mathf.Sin(time * 3.3f + i + ph) * 1.2f * a;
                v.cloth[i].localRotation = Quaternion.Euler(v.clothRest[i] + new Vector3(flow + flutter, 0, side));
            }
            for (int i = 0; i < v.wings.Count; i++)
            {
                float s = i % 2 == 0 ? 1 : -1;
                float open = Mathf.Sin(time * 1.4f + ph) * 4 + run * 14;    // 跑动时张开
                v.wings[i].localRotation = Quaternion.Euler(v.wingRest[i] + new Vector3(Mathf.Sin(time * 2.1f + ph) * 2, -open * s, open * 0.6f * s));
            }
            for (int i = 0; i < v.mechArms.Count; i++)
            {
                float s = (i / 2) % 2 == 0 ? 1 : -1;
                v.mechArms[i].localRotation = Quaternion.Euler(Mathf.Sin(time * 1.7f + i * 1.3f + ph) * 12 + run * 10, Mathf.Sin(time * 1.1f + i) * 15 * s, Mathf.Sin(time * 2.3f + i) * 8);
            }
            if (v.drone != null)
            {
                float t = time * 0.9f + ph;
                v.drone.localPosition = new Vector3(Mathf.Cos(t) * 0.55f, 2.05f + Mathf.Sin(t * 2.3f) * 0.06f, Mathf.Sin(t) * 0.45f - 0.1f);
                v.drone.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.7f) * 10, -t * Mathf.Rad2Deg + 90, Mathf.Cos(t * 1.3f) * 10);
            }
            if (v.eye != null) v.eye.localScale = Vector3.one * 0.026f * (1 + 0.25f * Mathf.Sin(time * 6 + ph));
        }
    }
}
