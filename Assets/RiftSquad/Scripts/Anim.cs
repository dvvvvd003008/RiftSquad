// 裂隙小队 · 第一人称武器动画：每把枪独立的换弹编排（时长随换弹属性缩放）。
// 约定：rig 根节点 = 双手所在空间；rig.gun = 枪体（换弹 / 检视时可以在手里转）；
//       偏移通过 pos / rot 叠加到整个枪模上。
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        public static float labShotPitch;   // 摄影棚试角度用
        public float inspectT, inspectDur; bool rigDirty; int spentShells = 2;
        static float Bell(float a, float b, float c, float d, float p) { return Ease(a, b, p) * (1 - Ease(c, d, p)); }
        static float Lin(float a, float b, float p) { return Mathf.Clamp01((p - a) / (b - a)); }

        void Step(int st, string snd, float vol = 0.8f)
        {
            if (st <= lastReloadStep) return;
            if (snd != null) Sfx.Play(snd, vol);
            lastReloadStep = st;
        }

        // 左手移动到 target（根空间），k = 0..1
        void MoveHandL(Vector3 target, Quaternion rot, float k)
        {
            if (rig.handL == null) return;
            rig.handL.localPosition = Vector3.Lerp(rig.handLHome, target, k);
            rig.handL.localRotation = Quaternion.Slerp(rig.handLRot, rot, k);
        }
        void MoveHandR(Vector3 target, Quaternion rot, float k)
        {
            if (rig.handR == null) return;
            rig.handR.localPosition = Vector3.Lerp(rig.handRHome, target, k);
            rig.handR.localRotation = Quaternion.Slerp(rig.handRRot, rot, k);
        }
        // 把物体贴到左手上（世界空间换算，枪体旋转时也正确）
        void AttachToHandL(Transform t, Vector3 off, Quaternion rot)
        {
            if (rig.handL == null || t == null) return;
            t.position = rig.handL.TransformPoint(off);
            t.rotation = rig.handL.rotation * rot;
        }
        void MagHome()
        {
            if (rig.mag == null) return;
            rig.mag.localPosition = rig.magHome; rig.mag.localRotation = rig.magRot; rig.mag.gameObject.SetActive(true);
        }
        // 枪体绕枪模本地某点旋转
        void GunAround(Vector3 pivot, Quaternion q)
        {
            if (rig.gun == null) return;
            rig.gun.localRotation = q;
            rig.gun.localPosition = pivot - q * pivot;
        }

        void ResetRigPose()
        {
            var r = rig;
            MagHome();
            if (r.handL != null) { r.handL.localPosition = r.handLHome; r.handL.localRotation = r.handLRot; }
            if (r.handR != null) { r.handR.localPosition = r.handRHome; r.handR.localRotation = r.handRRot; }
            if (r.gun != null) { r.gun.localPosition = Vector3.zero; r.gun.localRotation = Quaternion.identity; }
            if (r.barrels != null) r.barrels.localRotation = Quaternion.identity;
            if (r.shells != null) for (int i = 0; i < r.shells.Length; i++) { r.shells[i].localPosition = r.shellHome[i]; r.shells[i].localRotation = Quaternion.identity; r.shells[i].gameObject.SetActive(true); }
            if (r.bolt != null && r.kind != GunKind.Sniper) r.bolt.localPosition = r.boltHome;
            if (r.wid >= 0) PvpResetExtras();
        }

        // ===== 枪械检视：每把枪单独编排（u ∈ [0,1]，约 3 秒） =====
        void InspectGun(float u, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig; ResetRigPose(); rigDirty = true;
            if (r.wid >= 0) { PvpInspect(u, ref pos, ref rot); return; }
            float inK = Ease(0, 0.12f, u) * (1 - Ease(0.88f, 1, u));
            switch (r.kind)
            {
                case GunKind.Rifle:
                    {
                        // 举起 → 翻到右侧看抛壳窗 → 翻到左侧 → 左手拍一下弹匣 → 收
                        float a = Ease(0.1f, 0.3f, u), b = Ease(0.42f, 0.6f, u);
                        rot += Vector3.Lerp(new Vector3(-12, 30, 45), new Vector3(-8, -35, -55), b) * inK;
                        pos += new Vector3(-0.08f, 0.06f, 0.02f) * inK;
                        float tap = Bell(0.7f, 0.74f, 0.76f, 0.82f, u);
                        MoveHandL(r.magHome + new Vector3(-0.02f, -0.1f, 0), Quaternion.identity, Bell(0.64f, 0.7f, 0.82f, 0.88f, u));
                        if (r.mag != null) r.mag.localPosition = r.magHome + new Vector3(0, 0.01f * tap - 0.012f * Bell(0.7f, 0.72f, 0.72f, 0.75f, u), 0);
                        if (u > 0.12f) Step(1, "whoosh", 0.4f); if (u > 0.45f) Step(2, "whoosh", 0.4f); if (u > 0.73f) Step(3, "magIn", 0.6f);
                        _ = a; break;
                    }
                case GunKind.Shotgun:
                    {
                        // 举高 → 折开往枪膛里看 → 甩手合上 → 枪身绕握把转一圈扛回
                        float open = Ease(0.22f, 0.3f, u) * (1 - Ease(0.6f, 0.64f, u));
                        if (r.barrels != null) r.barrels.localRotation = Quaternion.Euler(60 * open, 0, 0);
                        rot += new Vector3(-10 + 40 * open, 20, 30) * inK + new Vector3(18, 0, 0) * Bell(0.6f, 0.63f, 0.63f, 0.72f, u);
                        pos += new Vector3(-0.06f, 0.08f, 0.0f) * inK;
                        float spin = Ease(0.7f, 0.86f, u);
                        GunAround(r.gripR, Quaternion.Euler(-360 * spin, 0, 0));
                        MoveHandL(r.handLHome + new Vector3(-0.1f, -0.25f, -0.1f), r.handLRot, Bell(0.66f, 0.7f, 0.86f, 0.92f, u));
                        if (u > 0.22f) Step(1, "breakOpen", 0.7f); if (u > 0.6f) Step(2, "breakShut", 0.9f); if (u > 0.72f) Step(3, "whoosh", 0.6f);
                        break;
                    }
                case GunKind.Sniper:
                    {
                        // 横在眼前看枪管 → 侧翻展示枪栓 → 拉一下栓 → 收
                        rot += Vector3.Lerp(new Vector3(-6, -60, 10), new Vector3(-10, 25, 55), Ease(0.4f, 0.55f, u)) * inK;
                        pos += new Vector3(-0.12f, 0.06f, 0.06f) * inK;
                        float lift = Bell(0.6f, 0.64f, 0.76f, 0.8f, u), pull = Bell(0.64f, 0.68f, 0.72f, 0.76f, u);
                        if (r.bolt != null) { r.bolt.localRotation = Quaternion.Euler(0, 0, 70 * lift); r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.08f * pull); }
                        MoveHandR(r.boltHome + new Vector3(0.07f, 0, -0.08f * pull), Quaternion.Euler(-20, 0, 30), Bell(0.55f, 0.6f, 0.8f, 0.86f, u));
                        if (u > 0.12f) Step(1, "whoosh", 0.4f); if (u > 0.62f) Step(2, "bolt", 0.7f); if (u > 0.78f) Step(3, "bolt", 0.7f);
                        break;
                    }
                case GunKind.Deagle:
                    {
                        // 往前转一圈 → 侧翻看套筒 → 半拉套筒验膛 → 往后转两圈收枪
                        float s1 = Ease(0.08f, 0.26f, u), s2 = Ease(0.7f, 0.92f, u);
                        GunAround(new Vector3(0, -0.055f, 0.04f), Quaternion.Euler(360 * s1 - 720 * s2, 0, 0));
                        rot += new Vector3(-6, 30, 60) * Bell(0.28f, 0.36f, 0.62f, 0.7f, u) + new Vector3(-10, 0, 0) * inK;
                        pos += new Vector3(-0.05f, 0.06f, 0) * inK;
                        float press = Bell(0.44f, 0.5f, 0.54f, 0.58f, u);
                        if (r.slide != null) r.slide.localPosition = r.slideHome + new Vector3(0, 0, -0.04f * press);
                        MoveHandL(r.handLHome + new Vector3(-0.1f, -0.25f, -0.05f), r.handLRot, Bell(0.04f, 0.1f, 0.9f, 0.98f, u));
                        if (u > 0.09f) Step(1, "whoosh", 0.6f); if (u > 0.46f) Step(2, "slideRel", 0.5f); if (u > 0.71f) Step(3, "whoosh", 0.6f); if (u > 0.82f) Step(4, "whooshFast", 0.6f);
                        break;
                    }
                default:
                    {
                        // 伏特：枪身沿枪管轴连转两圈 → 立起来看能量线圈 → 收
                        float sp = Ease(0.1f, 0.42f, u);
                        GunAround(new Vector3(0, 0.0f, 0.15f), Quaternion.Euler(0, 0, -720 * sp));
                        MoveHandL(r.handLHome + new Vector3(-0.1f, -0.22f, -0.05f), r.handLRot, Bell(0.06f, 0.1f, 0.42f, 0.48f, u));
                        rot += Vector3.Lerp(new Vector3(-10, 10, 0), new Vector3(-55, -20, -30), Ease(0.5f, 0.62f, u)) * inK;
                        pos += new Vector3(-0.06f, 0.08f, 0) * inK;
                        if (u > 0.1f) Step(1, "whoosh", 0.5f); if (u > 0.26f) Step(2, "whooshFast", 0.5f); if (u > 0.52f) Step(3, "zap", 0.25f);
                        break;
                    }
            }
        }

        // 换弹动画：p ∈ [0,1]；p < 0 表示没在换弹
        void ReloadAnim(float p, ref Vector3 pos, ref Vector3 rot)
        {
            if (p < 0)
            {
                if (rigDirty && inspectT <= 0) { ResetRigPose(); rigDirty = false; lastReloadStep = 0; }
                rig.fxSpawned = false;
                return;
            }
            if (!rigDirty) lastReloadStep = 0;
            rigDirty = true;
            ResetRigPose();
            if (rig.wid >= 0) { PvpReloadAnim(p, ref pos, ref rot); return; }
            switch (rig.kind)
            {
                case GunKind.Rifle: ReloadRifle(p, ref pos, ref rot); break;
                case GunKind.Shotgun: ReloadShotgun(p, ref pos, ref rot); break;
                case GunKind.Sniper: ReloadSniper(p, ref pos, ref rot); break;
                case GunKind.Deagle: ReloadDeagle(p, ref pos, ref rot); break;
                default: ReloadSmg(p, ref pos, ref rot); break;
            }
        }

        // ===== 突击步枪：拔下弹匣 → 抛起在空中转一圈接住 → 拍回去 → 拉机柄 =====
        void ReloadRifle(float p, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig;
            float tilt = Bell(0, 0.12f, 0.86f, 1, p);
            rot += new Vector3(-6, 12, -26) * tilt; pos += new Vector3(-0.03f, 0.02f, -0.02f) * tilt;
            var grab = r.magHome + new Vector3(0, -0.12f, 0.01f);
            var show = new Vector3(-0.2f, 0.02f, 0.18f);
            var handRot = Quaternion.Euler(0, 0, -20);
            if (p < 0.2f) MoveHandL(grab, handRot, Ease(0.06f, 0.18f, p));
            else if (p < 0.66f)
            {
                // 手拿着弹匣：拔出 → 展示位 → 回到弹匣井
                float outK = Ease(0.2f, 0.32f, p), backK = Ease(0.54f, 0.64f, p);
                var hp = Vector3.Lerp(Vector3.Lerp(grab, show, outK), grab, backK);
                hp.y -= Mathf.Sin(Lin(0.2f, 0.32f, p) * Mathf.PI) * 0.06f;
                // 抛起 → 空中转一圈 → 接住（手在接住瞬间往下一沉）
                float toss = Lin(0.33f, 0.52f, p);
                float catchDip = Bell(0.5f, 0.53f, 0.53f, 0.58f, p) * 0.03f;
                MoveHandL(hp + new Vector3(0, -catchDip, 0), handRot, 1);
                float up = Mathf.Sin(toss * Mathf.PI) * 0.1f;
                AttachToHandL(r.mag, new Vector3(0.02f, 0.13f + up, 0.0f), Quaternion.Euler(0, 0, 360 * Ease(0.33f, 0.52f, p)) * Quaternion.Euler(0, 0, 20));
                if (toss > 0 && toss < 1) Step(2, "magFlip", 0.7f);
            }
            else if (p < 0.72f)
            {
                float ins = Ease(0.66f, 0.7f, p);
                MoveHandL(Vector3.Lerp(grab, r.magHome + new Vector3(0, -0.07f, 0.01f), ins), handRot, 1);
                r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(0, -0.05f, 0), r.magHome, ins);
            }
            else
            {
                // 拉机柄
                var ch = new Vector3(-0.07f, 0.03f, 0.06f);
                float toCh = Ease(0.72f, 0.78f, p), pull = Bell(0.78f, 0.82f, 0.84f, 0.88f, p), back = Ease(0.88f, 0.98f, p);
                var hp = Vector3.Lerp(Vector3.Lerp(r.magHome + new Vector3(0, -0.07f, 0.01f), ch, toCh), r.handLHome, back) + new Vector3(0, 0, -0.06f * pull);
                MoveHandL(hp, Quaternion.Euler(0, 0, -40), 1 - back);
                if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.06f * pull);
                rot += new Vector3(-3, 0, 5) * pull;
            }
            if (p >= 0.2f && p < 0.66f) Step(1, "magOut");
            float slap = Bell(0.68f, 0.7f, 0.7f, 0.76f, p);
            pos += new Vector3(0, 0.015f, 0) * slap; rot += new Vector3(-5, 0, 0) * slap;
            if (p >= 0.68f) Step(3, "magIn", 0.9f);
            if (p >= 0.82f) Step(4, "bolt", 0.8f);
        }

        // ===== 双管霰弹枪：甩枪折开 90° → 弹壳弹飞 → 左手塞两发 → 甩枪合上 =====
        void ReloadShotgun(float p, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig;
            float open = Ease(0.05f, 0.14f, p);
            float bounce = Mathf.Sin(Lin(0.14f, 0.24f, p) * Mathf.PI * 2) * (1 - Lin(0.14f, 0.24f, p)) * 8;
            float shut = Ease(0.66f, 0.7f, p);
            float ang = (58 * open + bounce * 0.6f) * (1 - shut) + Mathf.Sin(Lin(0.7f, 0.76f, p) * Mathf.PI) * -3;   // 掰开约 58°，枪管一直留在画面里
            if (r.barrels != null) r.barrels.localRotation = Quaternion.Euler(ang, 0, 0);
            // 甩枪：开的时候枪托上挑，合的时候整把枪往上一甩
            float flickO = Bell(0.02f, 0.06f, 0.06f, 0.14f, p), flickC = Bell(0.64f, 0.68f, 0.68f, 0.8f, p);
            float tilt = Bell(0.04f, 0.14f, 0.7f, 0.86f, p);
            // 掰开时整把枪抬高并向左侧倾约 48°：垂下的枪管横到画面左边，全程看得见
            rot += new Vector3(-16 * flickO + 22 * flickC, 10 * tilt, 14 * tilt) + new Vector3(0, 0, -48 + labShotPitch) * tilt;   // 向左侧倾：掰开的枪管横在画面里
            pos += new Vector3(-0.08f, 0.13f, 0.05f) * tilt;
            // 弹壳弹出（往后上方翻飞）
            if (r.shells != null)
            {
                for (int i = 0; i < r.shells.Length; i++)
                {
                    var sh = r.shells[i];
                    float ej = Lin(0.13f, 0.28f, p);
                    if (p < 0.13f) continue;
                    if (p < 0.28f)
                    {
                        sh.localPosition = r.shellHome[i] + new Vector3((i == 0 ? -1 : 1) * 0.04f * ej, 0.25f * ej - 0.3f * ej * ej, -0.35f * ej);
                        sh.localRotation = Quaternion.Euler(-500 * ej, 0, (i == 0 ? -1 : 1) * 120 * ej);
                        sh.gameObject.SetActive(true);
                    }
                    else if (p < 0.34f) sh.gameObject.SetActive(false);
                    else
                    {
                        // 新弹壳在左手里 → 依次推进弹膛
                        float t0 = 0.44f + i * 0.09f;
                        float ins = Ease(t0, t0 + 0.06f, p);
                        sh.gameObject.SetActive(true);
                        if (ins < 1)
                        {
                            var handOff = new Vector3(0.02f + i * 0.035f, 0.05f, 0.06f);
                            var hw = r.handL.TransformPoint(handOff);
                            var chamber = r.barrels.TransformPoint(r.shellHome[i]);
                            var mouth = r.barrels.TransformPoint(r.shellHome[i] + new Vector3(0, 0, -0.07f));
                            sh.position = ins <= 0 ? hw : Vector3.Lerp(Vector3.Lerp(hw, mouth, Mathf.Min(1, ins * 2)), chamber, Mathf.Max(0, ins * 2 - 1));
                            sh.rotation = r.barrels.rotation;
                        }
                        else { sh.localPosition = r.shellHome[i]; sh.localRotation = Quaternion.identity; }
                    }
                }
                if (p >= 0.13f && !r.fxSpawned) { r.fxSpawned = true; for (int s = 0; s < spentShells; s++) EjectShell(); }
            }
            // 左手：离开护木 → 下去摸弹 → 拿着两发回到弹膛口 → 合枪后回护木
            var breech = r.barrels != null ? r.barrels.localPosition + Quaternion.Euler(58, 0, 0) * new Vector3(0, 0.05f, -0.1f) : r.handLHome;
            var low = r.handLHome + new Vector3(-0.12f, -0.3f, -0.12f);
            float away = Ease(0.04f, 0.14f, p), up = Ease(0.28f, 0.42f, p), push = Bell(0.44f, 0.5f, 0.56f, 0.62f, p), home = Ease(0.72f, 0.88f, p);
            var hpos = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(r.handLHome, low, away), breech + new Vector3(-0.04f, 0.06f, -0.1f), up), r.handLHome, home);
            hpos += new Vector3(0, -0.02f, 0.03f) * push;
            MoveHandL(hpos, Quaternion.Euler(-50, 0, -30), Mathf.Clamp01(away + up) * (1 - home));
            if (p >= 0.05f) Step(1, "breakOpen", 0.9f);
            if (p >= 0.47f) Step(2, "shellIn", 0.8f);
            if (p >= 0.56f) Step(3, "shellIn", 0.8f);
            if (p >= 0.67f) Step(4, "breakShut", 1f);
        }

        // ===== 狙击：开栓 → 侧翻展示弹匣井 → 新弹匣在指间翻面后插入 → 推栓上膛 =====
        void ReloadSniper(float p, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig;
            float roll = Mathf.Lerp(18, -32, Ease(0.26f, 0.42f, p)) * Bell(0, 0.1f, 0.88f, 1, p);
            roll = Mathf.Lerp(roll, 18 * Bell(0, 0.1f, 0.88f, 1, p), Ease(0.58f, 0.68f, p));
            rot += new Vector3(-8 * Bell(0, 0.1f, 0.88f, 1, p), 6 * Bell(0, 0.1f, 0.88f, 1, p), roll);
            pos += new Vector3(-0.03f, 0.03f, -0.03f) * Bell(0, 0.1f, 0.88f, 1, p);
            // 右手开栓 / 推栓
            var boltPos = r.boltHome + new Vector3(0.07f, 0.0f, 0.0f);
            float toBolt = Bell(0.06f, 0.14f, 0.26f, 0.34f, p) + Bell(0.64f, 0.7f, 0.86f, 0.94f, p);
            float lift = Bell(0.12f, 0.16f, 0.74f, 0.8f, p), pull = Bell(0.16f, 0.22f, 0.7f, 0.74f, p);
            if (p > 0.34f && p < 0.64f) { lift = 1; pull = 1; }
            if (r.bolt != null) { r.bolt.localRotation = Quaternion.Euler(0, 0, 70 * lift); r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.08f * pull); }
            MoveHandR(boltPos + new Vector3(0, 0.0f, -0.08f * pull), Quaternion.Euler(-20, 0, 70 * lift - 40), toBolt);
            // 弹匣：0.26 掉落 → 0.38 左手拿新弹匣 → 翻面 → 0.56 插入
            if (r.mag != null)
            {
                if (p > 0.24f && p < 0.34f)
                {
                    float f = Lin(0.24f, 0.34f, p);
                    r.mag.localPosition = r.magHome + new Vector3(0, -0.5f * f * f, 0.02f * f);
                    r.mag.localRotation = r.magRot * Quaternion.Euler(60 * f, 0, 30 * f);
                }
                else if (p >= 0.34f && p < 0.38f) r.mag.gameObject.SetActive(false);
                else if (p >= 0.38f && p < 0.58f)
                {
                    float flip = Ease(0.4f, 0.5f, p);
                    float ins = Ease(0.52f, 0.57f, p);
                    var off = Vector3.Lerp(new Vector3(0.03f, 0.08f, 0.0f), new Vector3(0.03f, 0.08f, 0.0f), ins);
                    AttachToHandL(r.mag, off, Quaternion.Euler(0, 180 * flip + 180, 0));
                    if (ins > 0) r.mag.localPosition = Vector3.Lerp(r.mag.localPosition, r.magHome, ins);
                    if (ins > 0.99f) MagHome();
                }
            }
            var under = r.magHome + new Vector3(-0.02f, -0.16f, 0.0f);
            float awayL = Ease(0.24f, 0.32f, p), upL = Ease(0.34f, 0.42f, p), insL = Ease(0.5f, 0.57f, p), homeL = Ease(0.6f, 0.7f, p);
            var low = r.handLHome + new Vector3(-0.1f, -0.3f, -0.15f);
            var hp = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(r.handLHome, low, awayL), under + new Vector3(-0.04f, -0.06f, 0), upL), under + new Vector3(-0.0f, 0.03f, 0), insL), r.handLHome, homeL);
            MoveHandL(hp, Quaternion.Euler(0, 0, -15), Mathf.Clamp01(awayL + upL) * (1 - homeL));
            float slap = Bell(0.55f, 0.57f, 0.57f, 0.63f, p);
            pos += new Vector3(0, 0.012f, 0) * slap;
            if (p >= 0.14f) Step(1, "bolt", 0.7f);
            if (p >= 0.26f) Step(2, "magOut", 0.8f);
            if (p >= 0.42f) Step(3, "magFlip", 0.6f);
            if (p >= 0.56f) Step(4, "magIn", 0.9f);
            if (p >= 0.75f) Step(5, "bolt", 0.9f);
        }

        // ===== 冲锋枪（伏特）：磁吸退匣（弹匣旋转弹出）→ 侧拍插匣 → 手腕甩枪 360° 横滚 → 拉栓 =====
        void ReloadSmg(float p, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig;
            float tilt = Bell(0, 0.1f, 0.88f, 1, p);
            rot += new Vector3(-6, -8, 34) * tilt; pos += new Vector3(-0.02f, 0.03f, -0.02f) * tilt;
            if (r.mag != null)
            {
                if (p > 0.1f && p < 0.24f)
                {
                    float f = Lin(0.1f, 0.24f, p);
                    r.mag.localPosition = r.magHome + new Vector3(0.05f * f, -0.55f * f * f - 0.05f * f, 0.05f * f);
                    r.mag.localRotation = r.magRot * Quaternion.Euler(0, 540 * f, 40 * f);
                }
                else if (p >= 0.24f && p < 0.3f) r.mag.gameObject.SetActive(false);
                else if (p >= 0.3f && p < 0.5f)
                {
                    float ins = Ease(0.44f, 0.49f, p);
                    AttachToHandL(r.mag, new Vector3(0.03f, 0.1f, 0), Quaternion.Euler(0, 0, 10));
                    if (ins > 0) r.mag.localPosition = Vector3.Lerp(r.mag.localPosition, r.magHome, ins);
                    if (ins > 0) r.mag.localRotation = Quaternion.Slerp(r.mag.localRotation, r.magRot, ins);
                }
            }
            var under = r.magHome + new Vector3(-0.03f, -0.18f, 0);
            float away = Ease(0.1f, 0.2f, p), up = Ease(0.3f, 0.4f, p), ins2 = Ease(0.44f, 0.49f, p), slapK = Bell(0.49f, 0.51f, 0.51f, 0.56f, p), home = Ease(0.54f, 0.62f, p);
            var low = r.handLHome + new Vector3(-0.1f, -0.3f, -0.1f);
            var hp = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(r.handLHome, low, away), under, up), under + new Vector3(0, 0.07f, 0), ins2), r.handLHome, home);
            hp += new Vector3(0.03f, 0.02f, 0) * slapK;   // 侧拍
            MoveHandL(hp, Quaternion.Euler(0, 0, -25), Mathf.Clamp01(away + up) * (1 - home));
            pos += new Vector3(0.012f, 0.008f, 0) * slapK; rot += new Vector3(0, 0, -8) * slapK;
            // 枪身在手里沿枪管轴甩一圈（手稍微松开让开位置）
            float spin = Ease(0.6f, 0.82f, p);
            GunAround(new Vector3(0, 0.0f, 0.15f), Quaternion.Euler(0, 0, -360 * spin));
            float open = Mathf.Sin(spin * Mathf.PI);
            pos += new Vector3(0, 0.03f, 0) * open; rot += new Vector3(-6, 0, 10) * open;
            if (r.handR != null) r.handR.localPosition = r.handRHome + new Vector3(0.03f, -0.04f, 0) * open;
            if (home >= 1 && r.handL != null) r.handL.localPosition = r.handLHome + new Vector3(-0.03f, -0.05f, 0) * open;
            float pull = Bell(0.82f, 0.86f, 0.86f, 0.92f, p);
            if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.05f * pull);
            if (p >= 0.11f) Step(1, "magOut", 0.8f);
            if (p >= 0.47f) Step(2, "magIn", 0.9f);
            if (p >= 0.62f) Step(3, "whoosh", 0.6f);
            if (p >= 0.84f) Step(4, "bolt", 0.8f);
        }

        // ===== 沙漠之鹰：退匣 → 绕食指转枪两圈 → 左手拍入新弹匣 → 套筒复位 =====
        void ReloadDeagle(float p, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig;
            float tilt = Bell(0, 0.1f, 0.86f, 1, p);
            rot += new Vector3(-10, 4, 18) * tilt; pos += new Vector3(0.0f, 0.03f, -0.02f) * tilt;
            // 套筒：换弹期间挂机，0.68 释放
            if (r.slide != null) r.slide.localPosition = r.slideHome + new Vector3(0, 0, -0.06f * (1 - Ease(0.68f, 0.71f, p)));
            if (r.mag != null)
            {
                if (p > 0.08f && p < 0.2f)
                {
                    float f = Lin(0.08f, 0.2f, p);
                    r.mag.localPosition = r.magHome + new Vector3(0, -0.5f * f * f - 0.03f * f, 0);
                    r.mag.localRotation = r.magRot * Quaternion.Euler(80 * f, 0, 0);
                }
                else if (p >= 0.2f && p < 0.42f) r.mag.gameObject.SetActive(false);
                else if (p >= 0.42f && p < 0.66f)
                {
                    float ins = Ease(0.6f, 0.65f, p);
                    AttachToHandL(r.mag, new Vector3(0.03f, 0.07f, 0.02f), Quaternion.identity);
                    if (ins > 0) { r.mag.localPosition = Vector3.Lerp(r.mag.localPosition, r.magHome, ins); r.mag.localRotation = Quaternion.Slerp(r.mag.localRotation, r.magRot, ins); }
                }
            }
            // 绕扳机护圈转两圈（往后翻）
            float spin = Ease(0.18f, 0.58f, p);
            GunAround(new Vector3(0, -0.055f, 0.04f), Quaternion.Euler(-720 * spin, 0, 0));
            pos += new Vector3(0, 0.05f, 0.02f) * Mathf.Sin(spin * Mathf.PI); rot += new Vector3(0, 0, -10) * Mathf.Sin(spin * Mathf.PI);
            // 左手：离开 → 拿弹匣从下方上来 → 拍入 → 回位
            var under = r.magHome + new Vector3(-0.02f, -0.14f, 0.0f);
            float away = Ease(0.02f, 0.1f, p), up = Ease(0.42f, 0.54f, p), ins2 = Ease(0.6f, 0.65f, p), home = Ease(0.74f, 0.9f, p);
            var low = r.handLHome + new Vector3(-0.12f, -0.28f, -0.08f);
            var hp = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(r.handLHome, low, away), under, up), under + new Vector3(0, 0.06f, 0), ins2), r.handLHome, home);
            MoveHandL(hp, Quaternion.Euler(0, 0, -10), Mathf.Clamp01(away + up) * (1 - home));
            float slap = Bell(0.64f, 0.66f, 0.66f, 0.72f, p);
            pos += new Vector3(0, 0.014f, 0) * slap;
            float kick = Bell(0.69f, 0.71f, 0.71f, 0.78f, p);
            rot += new Vector3(-6, 0, 0) * kick;
            if (p >= 0.09f) Step(1, "magOut", 0.8f);
            if (p >= 0.2f) Step(2, "whoosh", 0.7f);
            if (p >= 0.4f) Step(3, "whoosh", 0.6f);
            if (p >= 0.63f) Step(4, "magIn", 0.9f);
            if (p >= 0.69f) Step(5, "slideRel", 0.9f);
        }
    }
}
