// 裂隙小队 · PVP 武器动画：11 把枪各自独立的换弹与检视编排。
// p / u ∈ [0,1]；pos / rot 叠加到整个枪模；零件（弹匣 / 套筒 / 弹巢 / 翻盖…）单独动。
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        void PvpResetExtras()
        {
            var r = rig;
            if (r.crane != null) r.crane.localRotation = Quaternion.identity;
            if (r.cyl != null) r.cyl.localRotation = Quaternion.identity;
            if (r.cover != null) r.cover.localRotation = Quaternion.identity;
            if (r.belt != null) { r.belt.localPosition = r.beltHome; r.belt.gameObject.SetActive(true); }
            if (r.hammer != null) r.hammer.localRotation = Quaternion.identity;
            if (r.loose != null) { r.loose.localPosition = r.looseHome; r.loose.localRotation = Quaternion.identity; r.loose.gameObject.SetActive(false); }
            if (r.slide != null) r.slide.localPosition = r.slideHome;
            if (r.pump != null) r.pump.localPosition = r.pumpHome;
            if (r.bolt != null) { r.bolt.localPosition = r.boltHome; r.bolt.localRotation = Quaternion.identity; }
        }
        void ShowLoose(Vector3 off, Quaternion rot)
        {
            if (rig.loose == null) return;
            rig.loose.gameObject.SetActive(true); AttachToHandL(rig.loose, off, rot);
        }
        // 从枪上掉一个空弹匣（复制一份丢出去，真弹匣留在原处给动画用）
        void DropMagCopy(Vector3 vel)
        {
            if (rig.mag == null || cam == null) return;
            var c = Instantiate(rig.mag.gameObject, rig.mag.position, rig.mag.rotation);
            c.transform.localScale = rig.mag.lossyScale;
            var f = c.AddComponent<FallingProp>(); f.v = cam.transform.TransformDirection(vel); f.spin = new Vector3(Random.Range(-200, 200), 0, Random.Range(-300, 300)); f.life = 1.2f;
        }

        // ================= 换弹 =================
        void PvpReloadAnim(float p, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig; PvpResetExtras();
            switch (r.style)
            {
                case WStyle.Starter:
                    {
                        // 按弹匣键 → 空匣自由落下 → 左手从腰间送新匣 → 拇指压空仓挂机，套筒「啪」地复位
                        float tilt = Bell(0, 0.1f, 0.85f, 1, p);
                        rot += new Vector3(-10, 8, -18) * tilt; pos += new Vector3(-0.02f, 0.02f, 0) * tilt;
                        if (p > 0.08f) { Step(1, "magOut"); if (lastReloadStep == 1) DropMagCopy(new Vector3(0, -1.5f, 0)); }
                        float bring = Ease(0.18f, 0.45f, p), seat = Ease(0.45f, 0.55f, p);
                        var under = r.magHome + new Vector3(0, -0.2f, 0.02f);
                        if (p < 0.12f) r.mag.gameObject.SetActive(true);
                        else if (p < 0.2f) r.mag.gameObject.SetActive(false);
                        else
                        {
                            r.mag.gameObject.SetActive(true);
                            r.mag.localPosition = Vector3.Lerp(under + new Vector3(-0.15f, -0.15f, 0), Vector3.Lerp(under, r.magHome, seat), bring);
                        }
                        MoveHandL(Vector3.Lerp(r.handLHome + new Vector3(-0.12f, -0.2f, 0), r.mag.localPosition + new Vector3(-0.01f, -0.05f, 0.01f), bring), r.handLRot, Bell(0.1f, 0.2f, 0.6f, 0.75f, p));
                        if (p > 0.52f) Step(2, "magIn", 0.9f);
                        float rel = Ease(0.7f, 0.72f, p);
                        if (r.slide != null) r.slide.localPosition = r.slideHome + new Vector3(0, 0, -0.06f * (1 - rel) * Lin(0.05f, 0.1f, p));
                        rot += new Vector3(-6, 0, 3) * Bell(0.7f, 0.72f, 0.74f, 0.82f, p);
                        if (p > 0.71f) Step(3, "slideRel", 0.8f);
                        break;
                    }
                case WStyle.Deagle:
                    {
                        // 枪往右歪 → 重弹匣滑出掉落 → 左手狠狠拍进新匣 → 反手抓套筒用力后拉
                        float tilt = Bell(0, 0.1f, 0.88f, 1, p);
                        rot += new Vector3(-8, 15, -35) * tilt; pos += new Vector3(-0.03f, 0.03f, 0) * tilt;
                        if (p > 0.1f) { Step(1, "magOut"); if (lastReloadStep == 1) DropMagCopy(new Vector3(0.3f, -1.8f, 0)); }
                        r.mag.gameObject.SetActive(p < 0.12f || p > 0.24f);
                        if (p > 0.24f)
                        {
                            float up = Ease(0.24f, 0.46f, p);
                            r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(-0.08f, -0.3f, 0.02f), r.magHome, up);
                            MoveHandL(r.mag.localPosition + new Vector3(-0.01f, -0.06f, 0.01f), r.handLRot, 1 - Ease(0.5f, 0.58f, p));
                        }
                        float slam = Bell(0.45f, 0.47f, 0.47f, 0.55f, p);
                        pos += new Vector3(0, 0.025f, 0) * slam; rot += new Vector3(-8, 0, 0) * slam;
                        if (p > 0.46f) Step(2, "magIn", 1f);
                        // 反手抓套筒
                        float reach = Bell(0.58f, 0.66f, 0.82f, 0.9f, p), pull = Bell(0.68f, 0.73f, 0.73f, 0.76f, p);
                        MoveHandL(r.slideHome + new Vector3(-0.02f, 0.09f, -0.02f - 0.08f * pull), Quaternion.Euler(0, 0, -90), reach);
                        if (r.slide != null) r.slide.localPosition = r.slideHome + new Vector3(0, 0, -0.07f * pull);
                        rot += new Vector3(4, 0, -10) * reach;
                        if (p > 0.7f) Step(3, "bolt", 0.8f);
                        break;
                    }
                case WStyle.Revolver:
                    {
                        // 弹巢向左摆出 → 枪口朝天、推退壳杆，六个空壳落下 → 速装器塞入 → 甩腕合上弹巢 → 扳下击锤
                        float open = Ease(0.06f, 0.16f, p) * (1 - Ease(0.78f, 0.84f, p));
                        if (r.crane != null) r.crane.localRotation = Quaternion.Euler(0, 0, 82 * open);
                        float up = Bell(0.16f, 0.26f, 0.36f, 0.46f, p);
                        rot += new Vector3(-60, 10, -20) * up + new Vector3(-6, 20, -40) * Bell(0.06f, 0.14f, 0.8f, 0.9f, p) * (1 - up);
                        pos += new Vector3(-0.04f, 0.06f, -0.04f) * up;
                        MoveHandL(r.handLHome + new Vector3(0.0f, 0.03f, 0.1f), Quaternion.Euler(-70, 0, 0), Bell(0.2f, 0.25f, 0.33f, 0.38f, p));   // 拇指推退壳杆
                        if (p > 0.08f) Step(1, "breakOpen", 0.7f);
                        if (p > 0.28f && lastReloadStep < 2)
                        {
                            Step(2, "shell", 0.5f);
                            // 只倒出打空的弹壳（打了几发掉几枚），顺着重力往下掉，不往四周喷
                            if (r.cyl != null) for (int i = 0; i < Mathf.Min(6, spentShells); i++) { var ct = cam.transform; Effects.Shell(r.cyl.position + ct.forward * 0.02f + Random.insideUnitSphere * 0.012f, Vector3.down * Random.Range(0.6f, 1.2f) + Random.insideUnitSphere * 0.15f + new Vector3(vel.x, 0, vel.z), ct.rotation, pos.y, false); }
                        }
                        // 速装器
                        float load = Ease(0.46f, 0.62f, p);
                        if (p > 0.42f && p < 0.7f)
                        {
                            var tgt = new Vector3(-0.08f, 0.06f, 0.0f);
                            MoveHandL(Vector3.Lerp(r.handLHome + new Vector3(-0.15f, -0.2f, 0), tgt + new Vector3(-0.02f, -0.02f, -0.07f), load), Quaternion.Euler(0, 20, 0), 1 - Ease(0.66f, 0.72f, p));
                            ShowLoose(new Vector3(0.0f, 0.02f, 0.07f), Quaternion.identity);
                            if (r.loose != null && p > 0.62f) r.loose.gameObject.SetActive(false);
                        }
                        if (p > 0.6f) Step(3, "magIn", 0.7f);
                        if (r.cyl != null) r.cyl.localRotation = Quaternion.Euler(0, 0, 360 * Ease(0.72f, 0.86f, p));
                        float flick = Bell(0.78f, 0.81f, 0.81f, 0.88f, p);
                        rot += new Vector3(0, -10, 30) * flick;
                        if (p > 0.8f) Step(4, "breakShut", 0.9f);
                        if (r.hammer != null) r.hammer.localRotation = Quaternion.Euler(-35 * Bell(0.88f, 0.92f, 0.95f, 0.98f, p), 0, 0);
                        if (p > 0.92f) Step(5, "bolt", 0.4f);
                        break;
                    }
                case WStyle.Smg:
                    {
                        // 枪顺时针一拧 → 左手拔出弹匣丢掉 → 插新匣 → 左手向前拍下前置拉机柄
                        float tilt = Bell(0, 0.1f, 0.84f, 0.96f, p);
                        rot += new Vector3(-4, 10, 32) * tilt; pos += new Vector3(-0.02f, 0.02f, 0) * tilt;
                        var grab = r.magHome + new Vector3(-0.005f, -0.14f, 0.0f);
                        if (p < 0.3f)
                        {
                            float g = Ease(0.05f, 0.15f, p), pull = Ease(0.17f, 0.27f, p);
                            MoveHandL(grab + new Vector3(0, -0.1f * pull, 0), Quaternion.Euler(0, 0, -15), g);
                            r.mag.localPosition = r.magHome + new Vector3(0, -0.1f * pull, 0);
                            if (p > 0.18f) Step(1, "magOut");
                            if (p > 0.27f && lastReloadStep < 2) { DropMagCopy(new Vector3(-0.5f, -1.2f, 0)); Step(2, null); }
                        }
                        else if (p < 0.6f)
                        {
                            float b = Ease(0.32f, 0.5f, p), ins = Ease(0.5f, 0.58f, p);
                            var from = r.handLHome + new Vector3(-0.15f, -0.25f, -0.05f);
                            MoveHandL(Vector3.Lerp(Vector3.Lerp(from, grab + new Vector3(0, -0.06f, 0), b), grab, ins), Quaternion.Euler(0, 0, -15), 1);
                            r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(-0.1f, -0.2f, 0), Vector3.Lerp(r.magHome + new Vector3(0, -0.06f, 0), r.magHome, ins), b);
                            if (p > 0.56f) Step(3, "magIn", 0.9f);
                        }
                        else
                        {
                            float to = Ease(0.6f, 0.68f, p), slap = Bell(0.72f, 0.74f, 0.74f, 0.8f, p), back = Ease(0.82f, 0.95f, p);
                            var ch = r.boltHome + new Vector3(-0.04f, 0.03f, -0.04f);
                            MoveHandL(Vector3.Lerp(Vector3.Lerp(grab, ch, to), r.handLHome, back) + new Vector3(0, -0.02f * slap, 0.06f * slap), Quaternion.Euler(0, 0, -50), 1 - back);
                            if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.05f * Bell(0.66f, 0.7f, 0.72f, 0.74f, p));
                            rot += new Vector3(-5, 0, 6) * slap;
                            if (p > 0.73f) Step(4, "bolt", 0.9f);
                        }
                        break;
                    }
                case WStyle.Pump:
                    {
                        // 每装一发一个循环：枪口微抬、翻到侧面露出装弹口 → 左手捏一发弹从下方推进去
                        float tilt = Mathf.Max(pumpFirst ? Ease(0, 0.25f, p) : 1, 0);
                        rot += new Vector3(-12, 0, -40) * tilt; pos += new Vector3(-0.01f, 0.04f, 0.02f) * tilt;
                        var port = new Vector3(0, -0.04f, 0.02f);
                        float fetch = Lin(0, 0.45f, p), push = Ease(0.5f, 0.8f, p);
                        var from = r.handLHome + new Vector3(-0.08f, -0.18f, -0.15f);
                        var hp = Vector3.Lerp(Vector3.Lerp(from, port + new Vector3(-0.01f, -0.06f, -0.04f), Ease(0, 0.45f, fetch)), port + new Vector3(0, -0.035f, 0.04f), push);
                        MoveHandL(hp, Quaternion.Euler(-30, 0, -40), 1);
                        ShowLoose(new Vector3(0.0f, 0.04f, 0.04f), Quaternion.Euler(0, 0, 0));
                        if (r.loose != null && p > 0.82f) r.loose.gameObject.SetActive(false);
                        if (p > 0.78f) Step(1, "shellIn", 0.85f);
                        break;
                    }
                case WStyle.AK:
                    {
                        // 用新匣磕掉旧匣（摇入式）→ 前钩挂上、往后一摇锁定 → 右手从上方绕过去拉右侧机柄
                        float tilt = Bell(0, 0.1f, 0.86f, 1, p);
                        rot += new Vector3(-5, 18, -30) * tilt; pos += new Vector3(-0.03f, 0.025f, -0.02f) * tilt;
                        var grab = r.magHome + new Vector3(-0.01f, -0.13f, 0.03f);
                        if (p < 0.24f)
                        {
                            MoveHandL(grab, Quaternion.Euler(0, 0, -20), Ease(0.04f, 0.14f, p));
                            float knock = Ease(0.14f, 0.2f, p);
                            r.mag.localRotation = r.magRot * Quaternion.Euler(-28 * knock, 0, 0);
                            r.mag.localPosition = r.magHome + new Vector3(0, -0.03f * knock, 0.02f * knock);
                            if (p > 0.16f) Step(1, "magOut");
                            if (p > 0.22f && lastReloadStep < 2) { DropMagCopy(new Vector3(-0.3f, -1.4f, 0.4f)); Step(2, null); }
                        }
                        else if (p < 0.6f)
                        {
                            float b = Ease(0.26f, 0.44f, p), hook = Ease(0.44f, 0.5f, p), rock = Ease(0.5f, 0.57f, p);
                            var off = Quaternion.Euler(-25 * (1 - rock), 0, 0);
                            r.mag.localRotation = r.magRot * off;
                            r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(-0.1f, -0.22f, 0.05f), r.magHome + new Vector3(0, -0.012f * (1 - rock), 0.012f * (1 - rock)), Mathf.Max(b * 0.8f, hook));
                            MoveHandL(r.mag.localPosition + new Vector3(-0.01f, -0.11f, 0.03f), Quaternion.Euler(0, 0, -20), 1);
                            if (p > 0.55f) Step(3, "magIn", 1f);
                        }
                        else
                        {
                            MoveHandL(grab, Quaternion.Euler(0, 0, -20), 1 - Ease(0.6f, 0.7f, p));
                            float over = Bell(0.6f, 0.68f, 0.84f, 0.92f, p), pull = Bell(0.72f, 0.77f, 0.77f, 0.8f, p);
                            MoveHandR(r.boltHome + new Vector3(0.04f, 0.06f, -0.06f * pull), Quaternion.Euler(0, -30, 70), over);
                            if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.09f * pull);
                            rot += new Vector3(-4, -15, 25) * over;
                            if (p > 0.76f) Step(4, "bolt", 1f);
                        }
                        break;
                    }
                case WStyle.M4:
                    {
                        // 拇指按释放钮 → 旧匣直接落下 → 新匣插入并在底部拍一掌 → 左手掌拍空仓挂机键
                        float tilt = Bell(0, 0.1f, 0.86f, 1, p);
                        rot += new Vector3(-8, 12, -22) * tilt; pos += new Vector3(-0.02f, 0.02f, 0) * tilt;
                        if (p > 0.08f) { Step(1, "magOut"); if (lastReloadStep == 1) DropMagCopy(new Vector3(0, -1.6f, 0)); }
                        r.mag.gameObject.SetActive(p < 0.1f || p > 0.2f);
                        if (p > 0.2f && p < 0.66f)
                        {
                            float b = Ease(0.2f, 0.44f, p), ins = Ease(0.44f, 0.52f, p);
                            r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(-0.14f, -0.24f, -0.05f), Vector3.Lerp(r.magHome + new Vector3(0, -0.07f, 0), r.magHome, ins), b);
                            MoveHandL(r.mag.localPosition + new Vector3(-0.005f, -0.15f, 0.01f), Quaternion.Euler(0, 0, -15), Bell(0.14f, 0.2f, 0.58f, 0.66f, p));
                            if (p > 0.5f) Step(2, "magIn", 0.9f);
                        }
                        float tap = Bell(0.54f, 0.56f, 0.56f, 0.6f, p);
                        pos += new Vector3(0, 0.02f, 0) * tap;
                        // 拍空仓挂机键（左侧）
                        float reach = Bell(0.64f, 0.72f, 0.8f, 0.9f, p), slap = Bell(0.72f, 0.74f, 0.74f, 0.78f, p);
                        MoveHandL(new Vector3(-0.07f, 0.01f + 0.01f * slap, 0.03f), Quaternion.Euler(0, 0, -70), reach);
                        rot += new Vector3(-4, 0, -8) * slap;
                        if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.03f * (1 - Ease(0.73f, 0.75f, p)) * Lin(0.1f, 0.15f, p));
                        if (p > 0.73f) Step(3, "slideRel", 1f);
                        break;
                    }
                case WStyle.Burst:
                    {
                        // 无托：枪身斜抬到左肩前，左手绕到握把后面换匣 → 回到提把下拉机柄
                        float tilt = Bell(0, 0.12f, 0.86f, 1, p);
                        rot += new Vector3(-22, -18, 30) * tilt; pos += new Vector3(0.02f, 0.06f, 0.06f) * tilt;
                        var grab = r.magHome + new Vector3(-0.01f, -0.12f, 0);
                        if (p < 0.28f)
                        {
                            MoveHandL(grab, Quaternion.Euler(0, 0, -20), Ease(0.05f, 0.16f, p));
                            float pull = Ease(0.17f, 0.26f, p);
                            r.mag.localPosition = r.magHome + new Vector3(0, -0.1f * pull, 0);
                            MoveHandL(grab + new Vector3(0, -0.1f * pull, 0), Quaternion.Euler(0, 0, -20), Ease(0.05f, 0.16f, p));
                            if (p > 0.18f) Step(1, "magOut");
                            if (p > 0.26f && lastReloadStep < 2) { DropMagCopy(new Vector3(-0.4f, -1.2f, -0.2f)); Step(2, null); }
                        }
                        else if (p < 0.62f)
                        {
                            float b = Ease(0.3f, 0.5f, p), ins = Ease(0.5f, 0.58f, p);
                            r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(-0.12f, -0.22f, 0.05f), Vector3.Lerp(r.magHome + new Vector3(0, -0.06f, 0), r.magHome, ins), b);
                            MoveHandL(r.mag.localPosition + new Vector3(-0.01f, -0.12f, 0), Quaternion.Euler(0, 0, -20), 1);
                            if (p > 0.56f) Step(3, "magIn", 0.9f);
                        }
                        else
                        {
                            float to = Ease(0.62f, 0.7f, p), pull = Bell(0.72f, 0.76f, 0.78f, 0.82f, p), back = Ease(0.84f, 0.96f, p);
                            var ch = r.boltHome + new Vector3(-0.03f, -0.01f, 0);
                            MoveHandL(Vector3.Lerp(Vector3.Lerp(grab, ch, to), r.handLHome, back) + new Vector3(0, 0, -0.1f * pull), Quaternion.Euler(0, 0, -80), 1 - back);
                            if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.1f * pull);
                            if (p > 0.75f) Step(4, "bolt", 0.9f);
                        }
                        break;
                    }
                case WStyle.Scout:
                    {
                        // 拉开枪栓 → 换掉小弹匣 → 推栓上膛、压下栓柄
                        float tilt = Bell(0, 0.1f, 0.88f, 1, p);
                        rot += new Vector3(-6, 10, -18) * tilt;
                        float lift = Bell(0.06f, 0.12f, 0.82f, 0.88f, p), back = Bell(0.12f, 0.18f, 0.74f, 0.8f, p);
                        if (r.bolt != null) { r.bolt.localRotation = Quaternion.Euler(0, 0, 70 * lift); r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.08f * back); }
                        MoveHandR(r.boltHome + new Vector3(0.06f, 0.0f, -0.08f * back), Quaternion.Euler(-20, 0, 30), Bell(0.02f, 0.08f, 0.84f, 0.92f, p));
                        if (p > 0.1f) Step(1, "bolt", 0.8f);
                        var grab = r.magHome + new Vector3(-0.01f, -0.09f, 0);
                        float g = Ease(0.2f, 0.28f, p), pull = Ease(0.28f, 0.34f, p) * (1 - Ease(0.56f, 0.64f, p));
                        MoveHandL(grab + new Vector3(0, -0.07f * pull, 0), Quaternion.Euler(0, 0, -15), g * (1 - Ease(0.66f, 0.74f, p)));
                        r.mag.localPosition = r.magHome + new Vector3(0, -0.07f * pull - (p > 0.36f && p < 0.5f ? 0.2f : 0), 0);
                        if (p > 0.3f) Step(2, "magOut");
                        if (p > 0.36f && lastReloadStep < 3) { DropMagCopy(new Vector3(-0.2f, -1.2f, 0)); Step(3, null); }
                        if (p > 0.6f) Step(4, "magIn", 0.9f);
                        if (p > 0.8f) Step(5, "bolt", 0.9f);
                        break;
                    }
                case WStyle.Awp:
                    {
                        // 枪身沉重地往下一沉 → 弹匣卸下 → 新匣塞入后左手托底拍两下 → 大幅拉栓上膛（整枪随之晃动）
                        float tilt = Bell(0, 0.14f, 0.86f, 1, p);
                        rot += new Vector3(8, 14, -20) * tilt; pos += new Vector3(-0.02f, -0.04f, -0.03f) * tilt;
                        var grab = r.magHome + new Vector3(-0.01f, -0.1f, 0);
                        if (p < 0.55f)
                        {
                            float g = Ease(0.06f, 0.16f, p), pull = Ease(0.18f, 0.26f, p) * (1 - Ease(0.4f, 0.48f, p));
                            MoveHandL(grab + new Vector3(0, -0.12f * pull, 0), Quaternion.Euler(0, 0, -15), g);
                            r.mag.localPosition = r.magHome + new Vector3(0, -0.12f * pull - (p > 0.27f && p < 0.36f ? 0.3f : 0), 0);
                            if (p > 0.2f) Step(1, "magOut");
                            if (p > 0.27f && lastReloadStep < 2) { DropMagCopy(new Vector3(0, -1.4f, 0)); Step(2, null); }
                            if (p > 0.46f) Step(3, "magIn", 1f);
                            float pat = Bell(0.48f, 0.49f, 0.49f, 0.51f, p) + Bell(0.51f, 0.52f, 0.52f, 0.54f, p);
                            pos += new Vector3(0, 0.012f, 0) * pat;
                        }
                        else MoveHandL(grab, Quaternion.Euler(0, 0, -15), 1 - Ease(0.55f, 0.65f, p));
                        float lift = Bell(0.6f, 0.66f, 0.86f, 0.92f, p), back = Bell(0.66f, 0.72f, 0.78f, 0.84f, p);
                        if (r.bolt != null) { r.bolt.localRotation = Quaternion.Euler(0, 0, 80 * lift); r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.12f * back); }
                        MoveHandR(r.boltHome + new Vector3(0.08f, 0.0f, -0.12f * back), Quaternion.Euler(-20, 0, 35), Bell(0.56f, 0.62f, 0.9f, 0.96f, p));
                        rot += new Vector3(3, 0, -8) * lift + new Vector3(-4, 0, 0) * back;
                        if (p > 0.66f) Step(4, "bolt", 1f);
                        if (p > 0.84f) Step(5, "bolt", 1f);
                        break;
                    }
                default:
                    {
                        // 轻机枪：拉机柄 → 掀开供弹盖 → 卸下空弹箱 → 挂上新弹箱 → 把弹链摆进供弹槽 → 一巴掌拍下盖子
                        float tilt = Bell(0, 0.08f, 0.9f, 1, p);
                        rot += new Vector3(-10, 12, -15) * tilt; pos += new Vector3(-0.02f, 0.0f, -0.03f) * tilt;
                        float rack = Bell(0.03f, 0.07f, 0.07f, 0.1f, p);
                        if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.12f * rack);
                        if (p > 0.06f) Step(1, "bolt", 0.8f);
                        float cover = Ease(0.12f, 0.2f, p) * (1 - Ease(0.84f, 0.87f, p));
                        if (r.cover != null) r.cover.localRotation = Quaternion.Euler(-52 * cover, 0, 0);
                        MoveHandL(r.handLHome + new Vector3(0.0f, 0.15f, -0.18f), Quaternion.Euler(0, 0, -60), Bell(0.08f, 0.13f, 0.17f, 0.22f, p));
                        if (p > 0.15f) Step(2, "breakOpen", 0.8f);
                        var box = r.magHome + new Vector3(-0.05f, -0.1f, 0);
                        if (p > 0.22f && p < 0.4f)
                        {
                            float g = Ease(0.22f, 0.28f, p), off = Ease(0.3f, 0.38f, p);
                            MoveHandL(box + new Vector3(0, -0.12f * off, 0), Quaternion.Euler(0, 0, -20), g);
                            r.mag.localPosition = r.magHome + new Vector3(-0.03f * off, -0.12f * off, 0);
                            if (r.belt != null) r.belt.gameObject.SetActive(off < 0.2f);
                            if (p > 0.3f) Step(3, "magOut");
                        }
                        else if (p >= 0.4f && p < 0.62f)
                        {
                            if (lastReloadStep < 4) { DropMagCopy(new Vector3(-0.3f, -1.0f, 0)); Step(4, null); }
                            float b = Ease(0.42f, 0.56f, p), seat = Ease(0.56f, 0.6f, p);
                            r.mag.localPosition = Vector3.Lerp(r.magHome + new Vector3(-0.2f, -0.3f, 0), Vector3.Lerp(r.magHome + new Vector3(0, -0.05f, 0), r.magHome, seat), b);
                            MoveHandL(r.mag.localPosition + new Vector3(-0.05f, -0.1f, 0), Quaternion.Euler(0, 0, -20), 1);
                            if (r.belt != null) r.belt.gameObject.SetActive(false);
                            if (p > 0.58f) Step(5, "magIn", 1f);
                        }
                        else if (p >= 0.62f)
                        {
                            // 拎起弹链放进供弹槽
                            float lay = Ease(0.62f, 0.76f, p);
                            if (r.belt != null) { r.belt.gameObject.SetActive(true); r.belt.localPosition = r.beltHome + new Vector3(0.02f, -0.06f * (1 - lay), 0); }
                            float slap = Bell(0.84f, 0.86f, 0.86f, 0.9f, p);
                            MoveHandL(Vector3.Lerp(r.beltHome + new Vector3(-0.02f, -0.04f, 0), new Vector3(0, 0.16f, 0.05f), Ease(0.76f, 0.84f, p)) + new Vector3(0, -0.04f * slap, 0), Quaternion.Euler(0, 0, -40), 1 - Ease(0.9f, 0.98f, p));
                            pos += new Vector3(0, -0.015f, 0) * slap; rot += new Vector3(4, 0, 0) * slap;
                            if (p > 0.85f) Step(6, "breakShut", 1f);
                        }
                        break;
                    }
            }
        }

        // ================= 检视 =================
        void PvpInspect(float u, ref Vector3 pos, ref Vector3 rot)
        {
            var r = rig; PvpResetExtras();
            float inK = Ease(0, 0.12f, u) * (1 - Ease(0.88f, 1, u));
            switch (r.style)
            {
                case WStyle.Starter:
                    {
                        // 手指勾住扳机护圈转两圈 → 侧过来看套筒 → 半拉套筒验膛
                        float spin = Ease(0.08f, 0.34f, u);
                        GunAround(r.gripR + new Vector3(0, 0.06f, 0.06f), Quaternion.Euler(720 * spin, 0, 0));
                        MoveHandL(r.handLHome + new Vector3(-0.12f, -0.25f, -0.05f), r.handLRot, Bell(0.04f, 0.1f, 0.88f, 0.96f, u));
                        rot += new Vector3(-8, 25, 55) * Bell(0.38f, 0.46f, 0.72f, 0.8f, u) + new Vector3(-6, 0, 0) * inK;
                        pos += new Vector3(-0.05f, 0.06f, 0) * inK;
                        if (r.slide != null) r.slide.localPosition = r.slideHome + new Vector3(0, 0, -0.035f * Bell(0.55f, 0.6f, 0.64f, 0.68f, u));
                        if (u > 0.09f) Step(1, "whooshFast", 0.5f); if (u > 0.22f) Step(2, "whooshFast", 0.5f); if (u > 0.57f) Step(3, "slideRel", 0.4f);
                        break;
                    }
                case WStyle.Deagle:
                    {
                        // 抬到眼前慢慢翻面：右侧 → 顶部泄气孔 → 左侧金色饰条，最后单手往下甩一下
                        rot += Vector3.Lerp(Vector3.Lerp(new Vector3(-10, 30, 60), new Vector3(-60, 0, 0), Ease(0.3f, 0.45f, u)), new Vector3(-8, -30, -60), Ease(0.55f, 0.7f, u)) * inK;
                        pos += new Vector3(-0.07f, 0.08f, 0.02f) * inK;
                        MoveHandL(r.handLHome + new Vector3(-0.12f, -0.25f, -0.05f), r.handLRot, Bell(0.04f, 0.1f, 0.9f, 0.98f, u));
                        rot += new Vector3(25, 0, 0) * Bell(0.8f, 0.84f, 0.84f, 0.9f, u);
                        if (u > 0.12f) Step(1, "whoosh", 0.4f); if (u > 0.32f) Step(2, "whoosh", 0.3f); if (u > 0.56f) Step(3, "whoosh", 0.4f); if (u > 0.81f) Step(4, "metalRing", 0.25f);
                        break;
                    }
                case WStyle.Revolver:
                    {
                        // 枪手转枪：往前转两圈、往回一圈 → 弹巢甩出拨一下让它飞转 → 甩腕合上
                        float s1 = Ease(0.05f, 0.28f, u), s2 = Ease(0.3f, 0.4f, u);
                        GunAround(r.gripR + new Vector3(0, 0.07f, 0.09f), Quaternion.Euler(720 * s1 - 360 * s2, 0, 0));
                        MoveHandL(r.handLHome + new Vector3(-0.12f, -0.25f, -0.05f), r.handLRot, Bell(0.02f, 0.06f, 0.44f, 0.5f, u));
                        float open = Ease(0.48f, 0.54f, u) * (1 - Ease(0.8f, 0.84f, u));
                        if (r.crane != null) r.crane.localRotation = Quaternion.Euler(0, 0, 80 * open);
                        if (r.cyl != null) r.cyl.localRotation = Quaternion.Euler(0, 0, 1080 * Ease(0.58f, 0.8f, u));
                        rot += new Vector3(-10, 25, -35) * Bell(0.44f, 0.52f, 0.82f, 0.88f, u) + new Vector3(0, -10, 30) * Bell(0.8f, 0.82f, 0.82f, 0.88f, u);
                        MoveHandL(new Vector3(-0.08f, 0.05f, 0.02f), Quaternion.Euler(0, 0, -60), Bell(0.54f, 0.58f, 0.6f, 0.66f, u));
                        pos += new Vector3(-0.05f, 0.06f, 0.02f) * inK;
                        if (u > 0.06f) Step(1, "whooshFast", 0.5f); if (u > 0.16f) Step(2, "whooshFast", 0.5f); if (u > 0.31f) Step(3, "whoosh", 0.5f);
                        if (u > 0.5f) Step(4, "breakOpen", 0.5f); if (u > 0.6f) Step(5, "flick", 0.5f); if (u > 0.82f) Step(6, "breakShut", 0.7f);
                        break;
                    }
                case WStyle.Smg:
                    {
                        // 横过来看侧面 → 左手弹一下弹匣 → 翻到顶部看瞄具 → 收
                        rot += Vector3.Lerp(new Vector3(-8, 40, 70), new Vector3(-45, -10, 0), Ease(0.5f, 0.62f, u)) * inK;
                        pos += new Vector3(-0.06f, 0.07f, 0.02f) * inK;
                        float flick = Bell(0.32f, 0.35f, 0.35f, 0.4f, u);
                        MoveHandL(r.magHome + new Vector3(-0.01f, -0.16f, 0), Quaternion.Euler(0, 0, -15), Bell(0.24f, 0.3f, 0.42f, 0.48f, u));
                        if (r.mag != null) r.mag.localPosition = r.magHome + new Vector3(0, 0.006f * flick, 0);
                        if (u > 0.1f) Step(1, "whoosh", 0.4f); if (u > 0.34f) Step(2, "magIn", 0.4f); if (u > 0.52f) Step(3, "whoosh", 0.4f);
                        break;
                    }
                case WStyle.Pump:
                    {
                        // 慢拉一次泵 → 甩上肩头扛着 → 放下
                        float pull = Bell(0.1f, 0.2f, 0.24f, 0.32f, u);
                        if (r.pump != null) r.pump.localPosition = r.pumpHome + new Vector3(0, 0, -0.1f * pull);
                        rot += new Vector3(-5, 10, 15) * Bell(0.05f, 0.12f, 0.3f, 0.38f, u);
                        float sh = Bell(0.38f, 0.5f, 0.78f, 0.9f, u);
                        rot += new Vector3(-65, -25, -25) * sh; pos += new Vector3(-0.05f, 0.12f, -0.12f) * sh;
                        MoveHandL(r.handLHome + new Vector3(-0.1f, -0.25f, -0.1f), r.handLRot, sh);
                        if (u > 0.18f) Step(1, "pump", 0.6f); if (u > 0.4f) Step(2, "whoosh", 0.5f); if (u > 0.8f) Step(3, "whoosh", 0.4f);
                        break;
                    }
                case WStyle.AK:
                    {
                        // 往右翻看机匣 → 回正时左手从下面磕一下弹匣 → 往左翻看木托
                        rot += Vector3.Lerp(new Vector3(-12, 30, 50), new Vector3(-6, -40, -55), Ease(0.5f, 0.64f, u)) * inK;
                        pos += new Vector3(-0.08f, 0.06f, 0.02f) * inK;
                        float tap = Bell(0.4f, 0.44f, 0.44f, 0.48f, u);
                        MoveHandL(r.magHome + new Vector3(-0.01f, -0.16f, 0.03f), Quaternion.Euler(0, 0, -20), Bell(0.34f, 0.4f, 0.5f, 0.56f, u));
                        if (r.mag != null) r.mag.localPosition = r.magHome + new Vector3(0, 0.008f * tap, 0);
                        if (u > 0.12f) Step(1, "whoosh", 0.4f); if (u > 0.43f) Step(2, "magIn", 0.6f); if (u > 0.52f) Step(3, "whoosh", 0.4f);
                        break;
                    }
                case WStyle.M4:
                    {
                        // 抬到眼前看全息镜 → 往左翻展示左侧 → 拉一下拉机柄验膛
                        rot += Vector3.Lerp(new Vector3(-20, 20, 10), new Vector3(-8, -35, -60), Ease(0.35f, 0.5f, u)) * inK;
                        pos += new Vector3(-0.08f, 0.08f, 0.04f) * inK;
                        float pull = Bell(0.62f, 0.67f, 0.72f, 0.76f, u);
                        if (r.bolt != null) r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.04f * pull);
                        MoveHandR(r.boltHome + new Vector3(0.0f, 0.02f, -0.06f - 0.04f * pull), Quaternion.Euler(0, 0, 60), Bell(0.56f, 0.62f, 0.78f, 0.84f, u));
                        if (u > 0.12f) Step(1, "whoosh", 0.4f); if (u > 0.38f) Step(2, "whoosh", 0.4f); if (u > 0.65f) Step(3, "bolt", 0.6f);
                        break;
                    }
                case WStyle.Burst:
                    {
                        // 举高从提把里看出去 → 绕枪管轴转 90° 展示侧面 → 拍一下提把
                        float lift = Bell(0.05f, 0.18f, 0.4f, 0.5f, u);
                        rot += new Vector3(-15, 0, 0) * lift; pos += new Vector3(-0.12f, 0.02f, 0.03f) * lift;
                        float roll = Bell(0.45f, 0.55f, 0.75f, 0.85f, u);
                        rot += new Vector3(-5, 20, 85) * roll; pos += new Vector3(-0.05f, 0.06f, 0) * roll;
                        MoveHandL(new Vector3(0, 0.16f, 0.08f), Quaternion.Euler(0, 0, -70), Bell(0.6f, 0.65f, 0.7f, 0.75f, u));
                        if (u > 0.06f) Step(1, "whoosh", 0.4f); if (u > 0.46f) Step(2, "whoosh", 0.4f); if (u > 0.66f) Step(3, "magIn", 0.4f);
                        break;
                    }
                case WStyle.Scout:
                    {
                        // 枪栓「甩」开再甩回（单手花活）→ 立起来端详瞄准镜
                        float lift = Bell(0.1f, 0.14f, 0.2f, 0.24f, u), back = Bell(0.13f, 0.16f, 0.18f, 0.21f, u);
                        if (r.bolt != null) { r.bolt.localRotation = Quaternion.Euler(0, 0, 75 * lift); r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.06f * back); }
                        rot += new Vector3(-4, 0, -12) * lift;
                        rot += Vector3.Lerp(new Vector3(-10, -50, 15), new Vector3(-50, 15, 30), Ease(0.45f, 0.6f, u)) * Bell(0.3f, 0.4f, 0.86f, 0.94f, u);
                        pos += new Vector3(-0.1f, 0.07f, 0.06f) * Bell(0.3f, 0.4f, 0.86f, 0.94f, u);
                        if (u > 0.11f) Step(1, "bolt", 0.6f); if (u > 0.2f) Step(2, "bolt", 0.6f); if (u > 0.34f) Step(3, "whoosh", 0.4f);
                        break;
                    }
                case WStyle.Awp:
                    {
                        // 重狙：缓慢横过来展示瞄准镜那一侧的星芒刻痕 → 左手沿枪管滑过去 → 提栓看一眼弹膛
                        rot += new Vector3(-8, -65, 12) * Bell(0.06f, 0.2f, 0.5f, 0.6f, u);
                        pos += new Vector3(-0.12f, 0.06f, 0.08f) * Bell(0.06f, 0.2f, 0.5f, 0.6f, u);
                        MoveHandL(r.handLHome + new Vector3(0, 0.02f, 0.25f * Ease(0.22f, 0.45f, u)), r.handLRot, Bell(0.2f, 0.24f, 0.45f, 0.5f, u));
                        float lift = Bell(0.62f, 0.68f, 0.8f, 0.86f, u);
                        if (r.bolt != null) { r.bolt.localRotation = Quaternion.Euler(0, 0, 80 * lift); r.bolt.localPosition = r.boltHome + new Vector3(0, 0, -0.05f * Bell(0.68f, 0.72f, 0.76f, 0.8f, u)); }
                        rot += new Vector3(-6, 20, 40) * Bell(0.58f, 0.64f, 0.84f, 0.9f, u);
                        if (u > 0.08f) Step(1, "whoosh", 0.4f); if (u > 0.66f) Step(2, "bolt", 0.6f); if (u > 0.8f) Step(3, "bolt", 0.6f);
                        break;
                    }
                default:
                    {
                        // 轻机枪：往上一抬扛在胸前 → 掀开盖子看一眼弹链 → 拍回盖子
                        float heave = Bell(0.05f, 0.18f, 0.82f, 0.94f, u);
                        rot += new Vector3(-15, 30, 25) * heave; pos += new Vector3(-0.1f, 0.06f, -0.02f) * heave;
                        float cover = Bell(0.32f, 0.4f, 0.6f, 0.66f, u);
                        if (r.cover != null) r.cover.localRotation = Quaternion.Euler(-60 * cover, 0, 0);
                        MoveHandL(r.handLHome + new Vector3(0, 0.15f, -0.18f), Quaternion.Euler(0, 0, -60), Bell(0.26f, 0.32f, 0.68f, 0.74f, u));
                        float slap = Bell(0.64f, 0.66f, 0.66f, 0.7f, u);
                        pos += new Vector3(0, -0.012f, 0) * slap;
                        if (u > 0.08f) Step(1, "whoosh", 0.5f); if (u > 0.34f) Step(2, "breakOpen", 0.6f); if (u > 0.65f) Step(3, "breakShut", 0.8f);
                        break;
                    }
            }
        }
    }

    // 掉落的弹匣：简单抛物线 + 旋转，到地面停住，过一会儿消失
    public class FallingProp : MonoBehaviour
    {
        public Vector3 v, spin; public float life = 1.2f;
        void Update()
        {
            float dt = Time.deltaTime; life -= dt;
            v += Vector3.down * 12 * dt;
            transform.position += v * dt;
            transform.Rotate(spin * dt, Space.Self);
            if (life <= 0) Destroy(gameObject);
        }
    }
}
