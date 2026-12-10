// 裂隙小队 · 近战与武器槽：1 主武器 / 2 近战 / 3 预留，滚轮切换。
// 第一人称刀：前臂 + 装甲拳套 + 刀，用关键帧姿态驱动（每把刀的轻击 / 重击 / 拔出 / 检视都不同）。
// 命中判定在本地做（扇形 + 距离），把命中列表发给主机，主机校验冷却与距离后结算伤害。
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    // 一个姿态：rp/rr = 整体偏移/旋转，ar/hr = 右前臂/右手腕，al/hl = 左前臂/左手腕，lv = 左手可见度，x = 部件参数（蝴蝶刀柄 / 弹簧刀 / 刀身自转）
    public struct MP
    {
        public Vector3 rp, rr, ar, hr, al, hl; public float lv, x, y;
        public static MP Lerp(MP a, MP b, float t)
        {
            return new MP
            {
                rp = Vector3.LerpUnclamped(a.rp, b.rp, t), rr = Vector3.LerpUnclamped(a.rr, b.rr, t), ar = Vector3.LerpUnclamped(a.ar, b.ar, t), hr = Vector3.LerpUnclamped(a.hr, b.hr, t),
                al = Vector3.LerpUnclamped(a.al, b.al, t), hl = Vector3.LerpUnclamped(a.hl, b.hl, t), lv = Mathf.LerpUnclamped(a.lv, b.lv, t), x = Mathf.LerpUnclamped(a.x, b.x, t), y = Mathf.LerpUnclamped(a.y, b.y, t)
            };
        }
    }
    public class MKey { public float t; public MP p; public bool snap; public MKey(float t, MP p, bool snap = false) { this.t = t; this.p = p; this.snap = snap; } }

    public class MeleeRig : MonoBehaviour
    {
        public Transform armR, handR, armL, handL; public KnifeParts k1, k2; public TrailRenderer tr1, tr2; public int knife, skin;
    }

    public partial class Game
    {
        public int slot, wantSlot = -1; float drawT, drawDur = 0.35f;
        MeleeRig mrig; Transform meleeVM; float meleeCd, swingT, swingDur; int swingKind, swingVar; bool swingHit; float swingHitAt;
        float loadoutSent = -9; Phase lastPhMeta = Phase.Lobby; public int lastReward = -1;
        static readonly Vector3 MELEE_BASE = new Vector3(0.2f, -0.3f, 0.04f);
        public KnifeDef MyKnife { get { Save.Load(); return Knives.All[Save.D.knife]; } }
        public float MoveMulSlot { get { return slot == 1 ? MyKnife.moveMul : 1; } }

        // ---------------- 每帧（Update 里调用） ----------------
        void TickMeta(float dt)
        {
            Save.Load();
            // 装备同步给主机（变化后 / 每 3 秒兜底）
            if (me != null && (me.kn != Save.D.knife || me.ks != Save.Skin(Save.D.knife)) && Time.time - loadoutSent > 1f)
            { loadoutSent = Time.time; Send(new ClientMsg { t = Msg.Loadout, c = Save.D.knife, i = Save.Skin(Save.D.knife) }); }
            // 一局结束结算金币（每个玩家各自本地结算）
            if (latest != null)
            {
                var ph = latest.ph;
                if ((ph == Phase.GameOver || ph == Phase.Victory) && lastPhMeta != ph && me != null && lastPhMeta != Phase.Lobby)
                {
                    int r = Save.RunReward(latest.fl, me.k, ph == Phase.Victory);
                    if (!autoMode) { Save.D.coins += r; Save.D.runs++; Save.D.lastReward = r; Save.Write(); }   // 自动测试不写存档
                    lastReward = r;
                    Sfx.Play("coin", 0.8f);
                }
                if (ph == Phase.Playing) lastReward = -1;
                lastPhMeta = ph;
            }
        }

        // ---------------- 输入：切换武器 / 近战 / 检视 ----------------
        void HandleSlotInput()
        {
            bool choosing = me != null && me.offers != null;
            if (!choosing)
            {
                if (Binds.Down(Act.Slot1)) wantSlot = 0;
                if (Binds.Down(Act.Slot2)) wantSlot = 1;
                if (Binds.Down(Act.Slot3)) wantSlot = 2;
            }
            float wh = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wh) > 0.1f && locked) wantSlot = slot == 1 ? 0 : 1;   // 滚轮：枪 ↔ 刀
            if (Pvp && Mathf.Abs(wh) > 0.1f && locked) wantSlot = PvpScrollSlot(wh);
            if (wantSlot >= 0 && wantSlot != slot) SwitchSlot(wantSlot);
            wantSlot = -1;
            // 检视：轻按即可；正在拔枪/挥刀等短暂占用时先记下，空闲后自动开始（不会被吞）
            if (Binds.Down(Act.Inspect) && nearDowned == null && Alive) inspectReq = 0.6f;
            if (inspectReq > 0) { inspectReq -= Time.deltaTime; if (nearDowned != null || Binds.Held(Act.Fire) || Binds.Held(Act.Aim)) inspectReq = 0; else if (StartInspect()) inspectReq = 0; }
        }

        void SwitchSlot(int s)
        {
            if (!Alive && me != null) return;
            if (Pvp && s == 2 && (me == null || me.wS < 0)) return;
            if (Pvp && s == 0 && (me == null || me.wP < 0)) return;
            if (s == 2 && !Pvp) { Sfx.Play("empty", 0.5f); }          // 肉鸽模式第三槽为空：可以切过去（空手）
            slot = s; drawT = 0; swingT = 0; swingDur = 0; swingHit = true; inspectT = 0; inspectReq = 0;
            if (reloadT > 0) { reloadT = 0; }                  // 切枪打断换弹
            ads = false;
            if (Pvp && s != 1) { if (rig != null) SaveRigAmmo(); rigWid = -2; drawDur = 0.5f; }
            else if (s == 0) { drawDur = 0.4f; Sfx.Play("magIn", 0.5f); }
            else if (s == 1)
            {
                EnsureMeleeRig(); drawDur = MyKnife.id == 2 ? 0.55f : 0.45f;
                Sfx.Play(MyKnife.id == 3 ? "saberOn" : "knifeDraw", 0.7f);
            }
            else if (!Pvp) drawDur = 0.25f;
        }

        void EnsureMeleeRig()
        {
            Save.Load();
            int k = Save.D.knife, sk = Save.Skin(k);
            if (mrig != null && mrig.knife == k && mrig.skin == sk) return;
            if (mrig != null) Destroy(mrig.gameObject);
            mrig = BuildMeleeRig(k, sk, cid < 0 ? 0 : cid);
            meleeVM = mrig.transform; meleeVM.SetParent(cam.transform, false); meleeVM.localPosition = MELEE_BASE;
            meleeVM.gameObject.SetActive(false);
        }

        // 拳套（握刀）：手柄沿本地 z 轴，side = 1 右手 / -1 左手
        static Transform Fist(Transform parent, Vector3 at, int side, int cid)
        {
            Material glove, plate, sleeve, accent, glow; Models.HandMats(cid, out glove, out plate, out sleeve, out accent, out glow);
            var h = new GameObject(side > 0 ? "handR" : "handL").transform; h.SetParent(parent, false); h.localPosition = at;
            // 圆润的装甲手套：圆角手背 + 三节胶囊手指绕过刀柄 + 拇指压在上方 + 车削护腕
            var b = new KM.B(4); float s = side;
            KM.Extrude(b, 0, 0, KM.RoundRect(0.084f, 0.058f, 0.016f), 0.022f, 0.006f, new Vector3(0.03f * s, 0.002f, -0.006f), Quaternion.identity);
            KM.Extrude(b, 1, 1, KM.RoundRect(0.064f, 0.042f, 0.013f), 0.008f, 0.0026f, new Vector3(0.042f * s, 0.004f, -0.006f), Quaternion.identity);
            KM.Extrude(b, 3, 3, KM.RoundRect(0.03f, 0.0035f, 0.0017f), 0.003f, 0.0006f, new Vector3(0.0465f * s, 0.004f, 0.008f), Quaternion.Euler(0, 0, 90));
            for (int i = 0; i < 4; i++)
            {
                float z = 0.029f - i * 0.0195f, r = i == 3 ? 0.0078f : 0.0089f;
                var k0 = new Vector3(0.032f * s, -0.016f, z); var k1 = new Vector3(0.012f * s, -0.03f, z);
                var k2 = new Vector3(-0.013f * s, -0.026f, z); var k3 = new Vector3(-0.024f * s, -0.006f, z + 0.002f);
                KM.Capsule(b, 0, k0, k1, r); KM.Capsule(b, 0, k1, k2, r * 0.95f); KM.Capsule(b, 0, k2, k3, r * 0.88f);
                KM.Capsule(b, 1, k0 + new Vector3(0.006f * s, -0.004f, 0), (k0 + k1) / 2 + new Vector3(0.004f * s, -0.008f, 0), r * 0.62f, 8);   // 指节甲
            }
            KM.Capsule(b, 0, new Vector3(0.018f * s, 0.02f, -0.03f), new Vector3(-0.004f * s, 0.026f, 0.004f), 0.0098f);
            KM.Capsule(b, 0, new Vector3(-0.004f * s, 0.026f, 0.004f), new Vector3(-0.012f * s, 0.022f, 0.026f), 0.0088f);
            KM.Lathe(b, 1, KM.Prof(-0.094f, 0.031f, -0.088f, 0.0365f, -0.056f, 0.0375f, -0.048f, 0.033f), 18, new Vector3(0.01f * s, -0.004f, 0), Quaternion.identity, 0.92f, 1);
            KM.Lathe(b, 2, KM.Prof(-0.078f, 0.0378f, -0.075f, 0.0388f, -0.068f, 0.0388f, -0.065f, 0.0378f), 18, new Vector3(0.01f * s, -0.004f, 0), Quaternion.identity, 0.92f, 1, false);
            KM.Obj(h, "glove", b, new[] { glove, plate, accent, glow });
            return h;
        }

        static MeleeRig BuildMeleeRig(int k, int sk, int cid)
        {
            var def = Knives.All[k];
            var g = new GameObject("MeleeVM"); var r = g.AddComponent<MeleeRig>(); r.knife = k; r.skin = sk;
            Material glove, plate, sleeve, accent, glow; Models.HandMats(cid, out glove, out plate, out sleeve, out accent, out glow);
            System.Func<int, Transform> Arm = side =>
            {
                var a = new GameObject(side > 0 ? "armR" : "armL").transform; a.SetParent(g.transform, false);
                a.localPosition = side > 0 ? Vector3.zero : new Vector3(-0.44f, 0, 0);
                var w = new Vector3(-0.02f * side, 0.16f, 0.32f);
                var wr = w + new Vector3(0, 0, -0.09f);
                var fb = new KM.B(4); var a0 = new Vector3(0, -0.03f, -0.12f);
                KM.Tube(fb, 0, a0, wr, 0.036f, 0.029f, 0.92f);                                                                                   // 前臂（锥管）
                KM.Tube(fb, 1, a0 + new Vector3(0.014f * side, 0.022f, 0.03f), Vector3.Lerp(a0, wr, 0.82f) + new Vector3(0.012f * side, 0.02f, 0), 0.016f, 0.012f, 1.6f, 12);   // 外侧护甲
                KM.Capsule(fb, 2, a0 + new Vector3(0.03f * side, 0.0f, 0.05f), Vector3.Lerp(a0, wr, 0.72f) + new Vector3(0.027f * side, 0.0f, 0), 0.0035f, 8);
                KM.Capsule(fb, 3, a0 + new Vector3(0.033f * side, -0.006f, 0.06f), Vector3.Lerp(a0, wr, 0.6f) + new Vector3(0.03f * side, -0.006f, 0), 0.0016f, 6);
                KM.Obj(a, "forearm", fb, new[] { sleeve, plate, accent, glow });
                var h = Fist(a, w, side, cid);
                if (side > 0) { r.armR = a; r.handR = h; } else { r.armL = a; r.handL = h; }
                return h;
            };
            var hr = Arm(1); var hl = Arm(-1);
            r.k1 = Models.Knife(k, sk); r.k1.transform.SetParent(hr, false);
            if (def.reverse) r.k1.transform.localRotation = Quaternion.Euler(118, 0, 0);
            if (def.dual)
            {
                r.k2 = Models.Knife(k, sk); r.k2.transform.SetParent(hl, false);
                r.k2.transform.localRotation = Quaternion.Euler(118, 0, 0);   // 左手反握：刃从小指侧朝下
            }
            r.tr1 = AddTrail(r.k1, sk); if (r.k2 != null) r.tr2 = AddTrail(r.k2, sk);
            foreach (var rr in g.GetComponentsInChildren<Renderer>(true)) { rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.receiveShadows = false; }
            return r;
        }

        static TrailRenderer AddTrail(KnifeParts kp, int sk)
        {
            var tip = kp.trailTip != null ? kp.trailTip : kp.transform;
            var tr = tip.gameObject.AddComponent<TrailRenderer>();
            var col = sk == 0 ? new Color(0.85f, 0.92f, 1f) : Knives.Skins[sk].edge;
            if (kp.id == 3) col = sk == 0 ? GameData.Hex(0x5ab0ff) : Knives.Skins[sk].edge;
            tr.material = Mats.Particle(Tex.Flash(), true, null); Mats.SetFxColor(tr.material, col, 0.55f, kp.id == 3 ? 3f : 1.4f);
            tr.time = kp.id == 3 ? 0.14f : 0.09f; tr.minVertexDistance = 0.01f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0, kp.id == 3 || kp.id == 2 || kp.id == 4 ? 0.06f : 0.035f), new Keyframe(1, 0));
            tr.emitting = false; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tr;
        }

        // ---------------- 攻击 ----------------
        void TryMelee(float dt)
        {
            meleeCd -= dt;
            if (slot != 1 || !Alive || !CanAct || drawT < drawDur * 0.7f) { triggerPulled = false; return; }
            var k = MyKnife;
            bool light = triggerPulled || (mouseDown && meleeCd <= 0);
            bool heavy = Binds.Held(Act.Aim) || autoAds || (autoMode && autoFire && meleeHeavyBot);
            if (meleeCd > 0) return;
            if (!light && !heavy) return;
            triggerPulled = false; inspectT = 0;
            swingKind = heavy ? 1 : 0;
            var a = heavy ? k.heavy : k.light;
            swingDur = a.interval; meleeCd = a.interval; swingT = 0; swingHit = false; botSwings++;
            swingHitAt = heavy ? 0.45f : 0.32f;
            if (!heavy) swingVar = 1 - swingVar;
            Sfx.Play(k.id == 3 ? "saberSwing" : heavy ? "knifeHeavy" : "knifeSwing", 0.7f);
        }

        void MeleeHitCheck()
        {
            var k = MyKnife; var a = swingKind == 1 ? k.heavy : k.light;
            var eye = pos + Vector3.up * EYE; var fw = cam.transform.forward;
            var fh = new Vector3(fw.x, 0, fw.z).normalized;
            float cone = (k.id == 2 || k.id == 3 || k.id == 4) ? 70 : 55;
            var hits = new List<HitInfo>();
            if (Pvp) PvpMeleeTargets(a, eye, fh, fw, cone, hits);
            else if (latest != null)
            {
                var cands = new List<KeyValuePair<float, EnemyState>>();
                foreach (var e in latest.en)
                {
                    var d = GameData.Enemies[e.type];
                    var c = new Vector3(e.x, e.y + d.headY * 0.6f, e.z);
                    EnemyView ev; if (enemyObjs.TryGetValue(e.id, out ev)) c = ev.transform.position + Vector3.up * d.headY * 0.6f;
                    var to = c - eye; var th = new Vector3(to.x, 0, to.z);
                    float dist = th.magnitude - d.bodyR;
                    if (dist > a.reach) continue;
                    if (Mathf.Abs(to.y) > 2.2f + d.headY * 0.5f) continue;
                    if (th.magnitude > 0.6f && Vector3.Angle(fh, th) > cone) continue;
                    if (map != null && GameData.SegBlocked(eye.x, eye.z, c.x, c.z, map.obs)) continue;
                    cands.Add(new KeyValuePair<float, EnemyState>(dist, e));
                }
                foreach (var kv in cands.OrderBy(q => q.Key).Take(a.targets))
                {
                    var e = kv.Value; var d = GameData.Enemies[e.type];
                    var headP = new Vector3(e.x, e.y + d.headY, e.z);
                    bool head = Vector3.Angle(fw, headP - eye) < 14;
                    hits.Add(new HitInfo { e = e.id, h = head ? 1 : 0, b = head ? 0 : 1, d = kv.Key });
                    var hp = new Vector3(e.x, e.y + d.headY * (head ? 1 : 0.6f), e.z);
                    HitEnemyFx(e.id, hp, fh, head, swingKind == 1 ? GunKind.Sniper : GunKind.Shotgun);
                    if (a.hits > 1) HitEnemyFx(e.id, hp + Vector3.up * 0.15f, fh, head, GunKind.Shotgun);
                }
            }
            Send(new ClientMsg { t = Msg.Melee, i = swingKind, o = eye, hits = hits }); botMeleeHits += hits.Count;
            if (hits.Count > 0)
            {
                hitmarkerT = 0.25f; hitmarkerHead = hits.Any(h => h.h > 0);
                Sfx.Play(swingKind == 1 ? "knifeHitHeavy" : "knifeHit", 0.9f);
                shake = Mathf.Max(shake, swingKind == 1 ? 0.35f : 0.18f);
                camKickVel += swingKind == 1 ? 60 : 30;
                hitStop = swingKind == 1 ? 0.06f : 0.035f;
            }
        }
        float hitStop;

        // ---------------- 第一人称刀：关键帧 ----------------
        static MP P(Vector3 ar, Vector3 hr, Vector3 rp = default(Vector3), Vector3 rr = default(Vector3)) { return new MP { ar = ar, hr = hr, rp = rp, rr = rr, al = new Vector3(20, 0, 0), hl = Vector3.zero }; }
        static MP L(MP m, Vector3 al, Vector3 hl, float lv = 1) { m.al = al; m.hl = hl; m.lv = lv; return m; }
        static MP X(MP m, float x, float y = 0) { m.x = x; m.y = y; return m; }

        // 摄影棚试姿势用：叠加在所有刀的待机姿势上
        public static Vector3 labRp, labRr, labAr, labHr;
        public static Vector3 karaIdleRp = Vector3.zero, karaIdleHr = Vector3.zero;
        public static Vector3 karaBase1 = new Vector3(160, 180, 0), karaBase2 = Vector3.zero, karaRingAt = new Vector3(0, 0.0f, 0.035f);
        MP Idle(KnifeDef k)
        {
            var m = IdleBase(k);
            // 放松的持刀姿势：手收回到右下、靠近身体，刀身斜向左上（不再像一直往前捅）
            m.rp += new Vector3(0.06f, -0.04f, -0.08f); m.rr += new Vector3(0, -12, 10);
            m.hr += new Vector3(-25, -20, -35);   // 反手刀也一样：刀身沿前臂横在画面右下
            // 第二轮：刀尖不再朝前上方“举着”，改成压低、刀面朝镜头（参考 CS2 / 无畏契约的待机持刀）
            switch (k.id)
            {
                case 2: m.hr += new Vector3(25, -10, 0); break;
                case 3: case 4: m.hr += new Vector3(25, -20, 0); break;
                case 6: m.rp += new Vector3(-0.03f, 0.04f, 0); m.hr += new Vector3(10, -10, 0); break;
                case 8: m.rp += karaIdleRp; m.hr += karaIdleHr; break;
                default: m.hr += new Vector3(20, -35, 10); break;
            }
            m.rp += labRp; m.rr += labRr; m.ar += labAr; m.hr += labHr;
            return m;
        }
        MP IdleBase(KnifeDef k)
        {
            switch (k.id)
            {
                case 2: return P(new Vector3(-4, 4, 0), new Vector3(-28, -28, -12), new Vector3(0.01f, -0.02f, 0));         // 太刀：刀身斜指前上
                case 3: return P(new Vector3(-6, 6, 0), new Vector3(-35, -20, -8), new Vector3(0, -0.02f, 0));
                case 4: return P(new Vector3(-4, 8, 0), new Vector3(-30, -12, -6), new Vector3(0, -0.03f, 0));
                case 5: return L(P(new Vector3(-8, 8, 0), new Vector3(-18, -14, -14)), new Vector3(-8, -8, 0), new Vector3(-75, 10, 10), 1);
                case 6: return P(new Vector3(-6, 6, 0), new Vector3(-72, -10, 10));                                        // 反手：刀刃朝下
                case 8: return P(new Vector3(-6, 6, 0), new Vector3(-20, -14, -30));
                default: return P(new Vector3(-8, 8, 0), new Vector3(-18, -16, -16));
            }
        }

        // 轻击 A/B、重击：每把刀单独编排
        List<MKey> SwingKeys(KnifeDef k, int kind, int v)
        {
            var I = Idle(k); var K = new List<MKey>();
            System.Action<float, MP> A = (t, m) => K.Add(new MKey(t, m));
            Vector3 lA = I.al, lH = I.hl; float lv = I.lv;
            System.Func<MP, MP> Keep = m => { m.al = lA; m.hl = lH; m.lv = lv; return m; };
            switch (k.id)
            {
                case 1: // 蝴蝶刀：先甩花刀（刀柄开合 + 手腕翻转）再切
                    if (kind == 0)
                    {
                        A(0, I);
                        A(0.22f, X(P(new Vector3(-12, 18, 0), new Vector3(-20, 10, -200), new Vector3(0.02f, 0.03f, 0)), 180, 180));
                        A(0.36f, X(P(new Vector3(-6, 32, 0), new Vector3(-8, 38, -380), new Vector3(0.04f, 0.02f, 0)), 360, 360));
                        A(0.58f, X(P(new Vector3(-6, -46, 0), new Vector3(-8, -60, -440), new Vector3(-0.06f, 0, 0.05f), new Vector3(0, -8, 6)), 360, 360));
                        A(1, X(I, 360, 360));
                    }
                    else { A(0, I); A(0.2f, X(P(new Vector3(-20, 0, 0), new Vector3(-10, 0, -360), new Vector3(0, 0.02f, -0.09f)), 360, 360)); A(0.42f, X(P(new Vector3(-6, -8, 0), new Vector3(-6, -8, -360), new Vector3(-0.04f, 0.03f, 0.2f)), 360, 360)); A(1, X(I, 360, 360)); }
                    break;
                case 2: // 太刀：居合斜斩 / 回斩 / 双手过顶劈
                    if (kind == 0 && v == 0) { A(0, I); A(0.28f, P(new Vector3(18, -40, 0), new Vector3(10, -70, 80), new Vector3(-0.12f, -0.1f, 0.02f), new Vector3(0, 0, -10))); A(0.48f, P(new Vector3(-30, 44, 0), new Vector3(-20, 70, 60), new Vector3(0.1f, 0.12f, 0.08f), new Vector3(0, 6, 12))); A(1, I); }
                    else if (kind == 0) { A(0, I); A(0.28f, P(new Vector3(-36, 40, 0), new Vector3(-40, 50, -110), new Vector3(0.1f, 0.14f, 0.0f))); A(0.5f, P(new Vector3(20, -36, 0), new Vector3(30, -60, -120), new Vector3(-0.1f, -0.1f, 0.08f), new Vector3(0, -6, -10))); A(1, I); }
                    else { A(0, I); A(0.38f, P(new Vector3(-52, 6, 0), new Vector3(-50, -5, 0), new Vector3(0, 0.1f, -0.06f), new Vector3(-8, 0, 0))); A(0.56f, P(new Vector3(22, -4, 0), new Vector3(26, -4, 0), new Vector3(0, -0.05f, 0.12f), new Vector3(8, 0, 0))); A(1, I); }
                    break;
                case 3: // 激光剑：大幅横扫 / 回扫 / 腕花后突刺
                    if (kind == 0) { float s = v == 0 ? 1 : -1; A(0, I); A(0.26f, P(new Vector3(-12, 44 * s, 0), new Vector3(-10, 60 * s, -90 * s), new Vector3(0.06f * s, 0.04f, -0.02f))); A(0.5f, P(new Vector3(-10, -52 * s, 0), new Vector3(-6, -72 * s, -90 * s), new Vector3(-0.08f * s, 0.02f, 0.06f), new Vector3(0, -8 * s, 8 * s))); A(1, I); }
                    else { A(0, I); A(0.3f, P(new Vector3(-20, 10, 0), new Vector3(-40, 0, -360), new Vector3(0.02f, 0.06f, -0.06f))); A(0.5f, P(new Vector3(-10, -6, 0), new Vector3(-8, -6, -360), new Vector3(-0.04f, 0.04f, 0.24f), new Vector3(-4, 0, 0))); A(1, X(I, 0)); K[K.Count - 1].p.hr.z = -360; }
                    break;
                case 4: // 战斧：右上斜劈 / 左上斜劈 / 过顶重劈
                    if (kind == 0) { float s = v == 0 ? 1 : -1; A(0, I); A(0.32f, P(new Vector3(-60, 30 * s, 0), new Vector3(-60, 20 * s, -30 * s), new Vector3(0.06f * s, 0.16f, -0.06f))); A(0.52f, P(new Vector3(30, -36 * s, 0), new Vector3(30, -30 * s, -20 * s), new Vector3(-0.08f * s, -0.05f, 0.1f), new Vector3(6, -6 * s, -10 * s))); A(1, I); }
                    else { A(0, I); A(0.42f, P(new Vector3(-62, 0, 0), new Vector3(-58, 0, 0), new Vector3(0, 0.13f, -0.08f), new Vector3(-12, 0, 0))); A(0.58f, P(new Vector3(26, 0, 0), new Vector3(22, 0, 0), new Vector3(0, -0.06f, 0.14f), new Vector3(14, 0, 0))); A(1, I); }
                    break;
                case 5: // 双刀：右手正握横切 + 左手反握回切；重击两把一起转再交叉斩
                    if (kind == 0)
                    {
                        A(0, I);
                        A(0.18f, L(P(new Vector3(-8, 36, 0), new Vector3(-8, 40, -80)), new Vector3(-8, -8, 0), new Vector3(-75, 10, 10)));
                        A(0.36f, L(P(new Vector3(-8, -40, 0), new Vector3(-8, -50, -80), new Vector3(-0.04f, 0, 0.04f)), new Vector3(-8, -30, 0), new Vector3(-75, -30, 10)));
                        A(0.62f, L(P(new Vector3(-8, -10, 0), new Vector3(-18, -14, -14), new Vector3(0.04f, 0, 0.04f)), new Vector3(-8, 50, 0), new Vector3(-60, 60, 30)));
                        A(1, I);
                    }
                    else
                    {
                        A(0, I);
                        A(0.3f, L(P(new Vector3(-20, 30, 0), new Vector3(-20, 30, -360), new Vector3(0, 0.06f, -0.06f)), new Vector3(-20, -30, 0), new Vector3(-75, -30, 370)));
                        A(0.54f, L(P(new Vector3(-6, -46, 0), new Vector3(-8, -60, -440), new Vector3(0, 0, 0.08f)), new Vector3(-6, 46, 0), new Vector3(-60, 60, 450)));
                        A(1, L(I, I.al, I.hl + new Vector3(0, 0, 360))); K[K.Count - 1].p.hr.z = I.hr.z - 360;
                    }
                    break;
                case 6: // 反手刀：勾刺 / 上挑 / 下砸刺
                    if (kind == 0 && v == 0) { A(0, I); A(0.22f, P(new Vector3(-6, 36, 0), new Vector3(-70, 30, 30), new Vector3(0.05f, 0, 0))); A(0.44f, P(new Vector3(-6, -42, 0), new Vector3(-60, -50, 10), new Vector3(-0.06f, 0.02f, 0.06f), new Vector3(0, -8, 8))); A(1, I); }
                    else if (kind == 0) { A(0, I); A(0.22f, P(new Vector3(20, 10, 0), new Vector3(-60, 0, 10), new Vector3(0, -0.1f, 0))); A(0.44f, P(new Vector3(-40, -10, 0), new Vector3(-100, -10, 10), new Vector3(-0.02f, 0.12f, 0.08f), new Vector3(-6, 0, 0))); A(1, I); }
                    else { A(0, I); A(0.38f, P(new Vector3(-60, 0, 0), new Vector3(-90, 0, 0), new Vector3(0, 0.2f, -0.06f))); A(0.56f, P(new Vector3(30, -6, 0), new Vector3(-20, -6, 0), new Vector3(-0.02f, -0.08f, 0.16f), new Vector3(10, 0, 0))); A(1, I); }
                    break;
                case 7: // 弹簧刀：横切 / 回切 / 突进直刺
                    if (kind == 0) { float s = v == 0 ? 1 : -1; A(0, I); A(0.22f, P(new Vector3(-8, 34 * s, 0), new Vector3(-6, 40 * s, -80 * s), new Vector3(0.04f * s, 0.02f, 0))); A(0.44f, P(new Vector3(-6, -44 * s, 0), new Vector3(-6, -56 * s, -80 * s), new Vector3(-0.06f * s, 0, 0.05f), new Vector3(0, -8 * s, 6 * s))); A(1, I); }
                    else { A(0, I); A(0.32f, P(new Vector3(14, 6, 0), new Vector3(0, 6, 0), new Vector3(0.02f, -0.04f, -0.12f))); A(0.48f, P(new Vector3(-12, -10, 0), new Vector3(-4, -10, 0), new Vector3(-0.05f, 0.03f, 0.26f), new Vector3(-6, 0, 0))); A(1, I); }
                    break;
                case 8: // 爪子刀：指环转刀再勾切 / 反手勾 / 双圈转后上撩
                    if (kind == 0 && v == 0) { A(0, I); A(0.28f, X(P(new Vector3(-8, 26, 0), new Vector3(-20, 30, -40), new Vector3(0.03f, 0.02f, 0)), 0, 360)); A(0.5f, X(P(new Vector3(-6, -44, 0), new Vector3(-10, -60, -60), new Vector3(-0.06f, 0, 0.05f), new Vector3(0, -8, 8)), 0, 360)); A(1, X(I, 0, 360)); }
                    else if (kind == 0) { A(0, I); A(0.24f, P(new Vector3(-8, -34, 0), new Vector3(-20, -40, 40))); A(0.46f, P(new Vector3(-8, 40, 0), new Vector3(-20, 56, 60), new Vector3(0.06f, 0, 0.05f), new Vector3(0, 8, -8))); A(1, I); }
                    else { A(0, I); A(0.36f, X(P(new Vector3(16, 10, 0), new Vector3(10, 10, -30), new Vector3(0, -0.08f, -0.02f)), 0, 720)); A(0.56f, X(P(new Vector3(-18, -16, 0), new Vector3(-50, -20, -20), new Vector3(-0.02f, 0.03f, 0.12f), new Vector3(-8, 0, 0)), 0, 720)); A(1, X(I, 0, 720)); }
                    break;
                default: // 战术匕首：普通的横切 / 回切 / 直刺
                    if (kind == 0) { float s = v == 0 ? 1 : -1; A(0, I); A(0.24f, P(new Vector3(-8, 32 * s, 0), new Vector3(-8, 38 * s, -80 * s), new Vector3(0.04f * s, 0.02f, 0))); A(0.46f, P(new Vector3(-6, -42 * s, 0), new Vector3(-6, -54 * s, -80 * s), new Vector3(-0.06f * s, 0, 0.05f), new Vector3(0, -6 * s, 5 * s))); A(1, I); }
                    else { A(0, I); A(0.34f, P(new Vector3(14, 8, 0), new Vector3(4, 8, -10), new Vector3(0.02f, -0.03f, -0.1f))); A(0.5f, P(new Vector3(-10, -8, 0), new Vector3(-4, -8, -10), new Vector3(-0.04f, 0.03f, 0.22f), new Vector3(-4, 0, 0))); A(1, I); }
                    break;
            }
            for (int i = 0; i < K.Count; i++) if (k.id != 5) K[i].p = Keep(K[i].p);
            // 蓄力那一帧往待机位置拉回一点：不再从画面右上角外面甩进来
            if (K.Count >= 4 && (k.id == 0 || k.id == 4 || k.id == 7 || k.id == 8 || k.id == 6))
            {
                var w = K[1].p; var lw = MP.Lerp(w, I, 0.35f); lw.x = w.x; lw.y = w.y; K[1].p = lw;
            }
            return K;
        }

        // 中间关键帧是按“旧的待机位置”写的绝对值：整体平移到新的（收回、压低的）待机位置，挥砍不再从画面外右上方甩进来
        void RelativeToIdle(KnifeDef k, MP I, List<MKey> K)
        {
            var b = IdleBase(k); var dp = I.rp - b.rp; var dr = I.rr - b.rr;
            for (int i = 0; i < K.Count; i++)
            {
                var m = K[i].p;
                if ((m.rp - I.rp).sqrMagnitude < 1e-8f && (m.rr - I.rr).sqrMagnitude < 1e-6f) continue;
                m.rp += dp; m.rr += dr; K[i].p = m;
            }
        }

        // 拔出动作
        List<MKey> DrawKeys(KnifeDef k)
        {
            var I = Idle(k); var K = new List<MKey>();
            var low = I; low.rp += new Vector3(0.02f, -0.3f, -0.05f); low.ar += new Vector3(40, 0, 0);
            switch (k.id)
            {
                case 1: K.Add(new MKey(0, X(low, 0, 0))); K.Add(new MKey(0.5f, X(P(I.ar, I.hr + new Vector3(0, 0, -360), I.rp + new Vector3(0, 0.04f, 0)), 180, 180))); K.Add(new MKey(1, X(I, 360, 360))); break;
                case 2: { var sh = P(new Vector3(30, -50, 0), new Vector3(20, -80, 90), new Vector3(-0.2f, -0.2f, 0)); K.Add(new MKey(0, sh)); K.Add(new MKey(0.55f, P(new Vector3(-20, 30, 0), new Vector3(-20, 40, 40), new Vector3(0.06f, 0.08f, 0.06f)))); K.Add(new MKey(1, I)); break; }
                case 3: K.Add(new MKey(0, X(low, 0))); K.Add(new MKey(0.4f, X(I, 0))); K.Add(new MKey(1, X(I, 1))); break;
                case 4: { var sh = P(new Vector3(-60, 30, 0), new Vector3(-80, 20, 0), new Vector3(0.1f, 0.1f, -0.2f)); K.Add(new MKey(0, sh)); K.Add(new MKey(0.6f, P(I.ar + new Vector3(10, 0, 0), I.hr + new Vector3(15, 0, 0), I.rp + new Vector3(0, -0.04f, 0)))); K.Add(new MKey(1, I)); break; }
                case 5: { var lw = L(low, I.al + new Vector3(40, 0, 0), I.hl, 1); lw.rp = low.rp; K.Add(new MKey(0, lw)); var mid = L(P(I.ar + new Vector3(0, -20, 0), I.hr + new Vector3(0, 0, -360)), I.al + new Vector3(0, 20, 0), I.hl + new Vector3(0, 0, 360), 1); K.Add(new MKey(0.6f, mid)); var e = I; e.hr.z -= 360; e.hl.z += 360; K.Add(new MKey(1, e)); break; }
                case 6: K.Add(new MKey(0, low)); K.Add(new MKey(0.55f, P(I.ar, I.hr + new Vector3(360, 0, 0)))); { var e = I; e.hr.x += 360; K.Add(new MKey(1, e)); } break;
                case 7: K.Add(new MKey(0, X(low, 1))); K.Add(new MKey(0.45f, X(I, 1))); K.Add(new MKey(0.6f, X(P(I.ar, I.hr + new Vector3(-8, 0, 0), I.rp + new Vector3(0, 0.01f, 0)), 0))); K.Add(new MKey(1, X(I, 0))); break;
                case 8: K.Add(new MKey(0, X(low, 0, 0))); K.Add(new MKey(0.5f, X(I, 0, 360))); K.Add(new MKey(1, X(I, 0, 720))); break;
                default: K.Add(new MKey(0, low)); K.Add(new MKey(0.7f, P(I.ar, I.hr + new Vector3(0, 0, -20), I.rp + new Vector3(0, 0.01f, 0)))); K.Add(new MKey(1, I)); break;
            }
            for (int i = 0; i < K.Count; i++) if (k.id != 5) { var m = K[i].p; m.al = I.al; m.hl = I.hl; m.lv = I.lv; K[i].p = m; }
            return K;
        }

        // 检视（约 2.6 秒）
        List<MKey> InspectKeys(KnifeDef k)
        {
            var I = Idle(k); var K = new List<MKey>();
            System.Action<float, MP> A = (t, m) => { if (k.id != 5) { m.al = I.al; m.hl = I.hl; m.lv = I.lv; } K.Add(new MKey(t, m)); };
            var look = P(new Vector3(-6, -10, 0), new Vector3(-10, -70, -90), new Vector3(-0.04f, 0.035f, 0.05f));     // 横在眼前看刃
            var flip = look; flip.hr = new Vector3(-10, -70, 90);
            switch (k.id)
            {
                case 1: // 蝴蝶刀：连续花刀
                    A(0, I); A(0.15f, X(look, 0, 0)); A(0.35f, X(P(look.ar, look.hr + new Vector3(0, 0, 360), look.rp), 360, 0)); A(0.55f, X(P(look.ar + new Vector3(0, 20, 0), look.hr + new Vector3(360, 0, 360), look.rp + new Vector3(0.04f, 0.04f, 0)), 720, 360));
                    A(0.75f, X(P(look.ar, look.hr + new Vector3(360, 0, 720), look.rp), 1080, 720)); A(1, X(P(I.ar, I.hr + new Vector3(360, 0, 720), I.rp), 1080, 720)); break;
                case 2: // 太刀：横举看刃纹 → 翻面 → 甩刀（血振）收势
                    A(0, I); A(0.2f, P(new Vector3(-30, -20, 0), new Vector3(-5, -88, -90), new Vector3(-0.12f, 0.12f, 0.04f))); A(0.45f, P(new Vector3(-30, -20, 0), new Vector3(-5, -88, 90), new Vector3(-0.1f, 0.12f, 0.04f)));
                    A(0.62f, P(new Vector3(-50, 30, 0), new Vector3(-40, 30, 0), new Vector3(0.05f, 0.14f, -0.02f))); A(0.72f, P(new Vector3(20, 40, 0), new Vector3(30, 60, 0), new Vector3(0.12f, -0.06f, 0.04f))); A(1, I); break;
                case 3: // 激光剑：8 字舞花
                    A(0, I); A(0.2f, P(new Vector3(-20, 30, 0), new Vector3(-30, 40, -200), new Vector3(0.04f, 0.06f, 0))); A(0.45f, P(new Vector3(-20, -30, 0), new Vector3(-30, -40, -400), new Vector3(-0.06f, 0.06f, 0.02f)));
                    A(0.7f, P(new Vector3(-30, 20, 0), new Vector3(-50, 30, -560), new Vector3(0.02f, 0.1f, 0))); A(1, P(I.ar, I.hr + new Vector3(0, 0, -720), I.rp)); break;
                case 4: // 战斧：抛起翻转一圈接住，扛肩
                    A(0, I); A(0.18f, P(new Vector3(10, 0, 0), new Vector3(10, 0, 0), new Vector3(0, -0.06f, 0))); A(0.38f, P(new Vector3(-50, 10, 0), new Vector3(-50 - 360, 10, 0), new Vector3(0, 0.22f, 0.04f)));
                    A(0.55f, P(new Vector3(-20, 10, 0), new Vector3(-20 - 360, 10, 0), new Vector3(0, 0.02f, 0))); A(0.8f, P(new Vector3(-80, 30, 0), new Vector3(-100 - 360, 20, 0), new Vector3(0.1f, 0.14f, -0.12f))); A(1, P(I.ar, I.hr + new Vector3(-360, 0, 0), I.rp)); break;
                case 5: // 双刀：两把一起在手里转
                    A(0, I); A(0.3f, L(P(new Vector3(-20, 0, 0), new Vector3(-30, -20, -360), new Vector3(0, 0.06f, 0)), new Vector3(-20, 0, 0), new Vector3(-30, 20, 360)));
                    A(0.6f, L(P(new Vector3(-20, -10, 0), new Vector3(-10, -60, -720), new Vector3(-0.06f, 0.1f, 0)), new Vector3(-20, 10, 0), new Vector3(-10, 60, 720)));
                    { var e = I; e.hr.z -= 1080; e.hl.z += 1080; A(1, e); } break;
                case 6: // 反手刀：抛起换成正握 → 再翻回反握
                    A(0, I); A(0.25f, P(new Vector3(-30, 0, 0), new Vector3(110, -20, 0), new Vector3(0, 0.12f, 0))); A(0.5f, P(new Vector3(-20, -10, 0), new Vector3(-10 + 180, -60, -90), new Vector3(-0.06f, 0.1f, 0)));
                    A(0.75f, P(new Vector3(-30, 0, 0), new Vector3(-72 + 360, -10, 10), new Vector3(0, 0.1f, 0))); A(1, P(I.ar, I.hr + new Vector3(360, 0, 0), I.rp)); break;
                case 7: // 弹簧刀：收刀 → 弹出 → 再收再弹
                    A(0, X(I, 0)); A(0.15f, X(look, 0)); A(0.3f, X(look, 1)); A(0.42f, X(flip, 0)); A(0.58f, X(flip, 1)); A(0.68f, X(look, 0)); A(1, X(I, 0)); break;
                case 8: // 爪子刀：翻腕看刃 → 翻面 → 在食指指环上连转两圈 → 收回
                    {
                        var show = I; show.hr += new Vector3(-10, -30, 35); show.rp += new Vector3(-0.04f, 0.035f, 0); show.ar += new Vector3(-6, 0, 0);
                        var back = show; back.hr += new Vector3(0, 0, -150);
                        var spin = I; spin.rp += new Vector3(-0.02f, 0.02f, 0);
                        A(0, X(I, 0, 0)); A(0.16f, X(show, 0, 0)); A(0.32f, X(show, 0, 0)); A(0.46f, X(back, 0, 0)); A(0.58f, X(back, 0, 0));
                        A(0.66f, X(spin, 0, 0)); A(0.9f, X(spin, 0, 720)); A(1, X(I, 0, 720));
                    }
                    break;
                default: // 战术匕首：看两面，抛起转一圈接住
                    A(0, I); A(0.2f, look); A(0.4f, flip); A(0.55f, P(new Vector3(-30, 0, 0), new Vector3(-30, 0, 0), new Vector3(0, 0.04f, 0)));
                    A(0.72f, P(new Vector3(-40, 0, 0), new Vector3(-30 - 360, 0, 0), new Vector3(0, 0.14f, 0.02f))); A(1, P(I.ar, I.hr + new Vector3(-360, 0, 0), I.rp)); break;
            }
            // 检视时手臂别抬太高 / 贴太近（前臂会挡住半个屏幕）
            for (int i = 0; i < K.Count; i++) { var m = K[i].p; m.ar.x = Mathf.Max(m.ar.x, -14); m.rp.y = Mathf.Min(m.rp.y, 0.07f); K[i].p = m; }
            return K;
        }

        // swing = true：出刀节奏——蓄力段先快后慢（顿一下），挥砍段加速甩出去（有“劲”），收刀段平滑
        static MP Sample(List<MKey> K, float t, bool swing = false)
        {
            if (K.Count == 0) return default(MP);
            if (t <= K[0].t) return K[0].p;
            for (int i = 0; i < K.Count - 1; i++)
                if (t <= K[i + 1].t)
                {
                    float u = (t - K[i].t) / Mathf.Max(0.0001f, K[i + 1].t - K[i].t);
                    if (swing && K.Count >= 4 && i == 0) u = 1 - (1 - u) * (1 - u);
                    else if (swing && K.Count >= 4 && i == K.Count - 3) u = u * u * (1.35f - 0.35f * u);
                    else u = u * u * (3 - 2 * u);
                    return MP.Lerp(K[i].p, K[i + 1].p, u);
                }
            return K[K.Count - 1].p;
        }

        // 把姿态应用到刀模
        void ApplyMeleePose(MeleeRig r, MP m, KnifeDef k)
        {
            r.transform.localPosition = MELEE_BASE + m.rp;
            r.transform.localRotation = Quaternion.Euler(m.rr);
            r.armR.localRotation = Quaternion.Euler(m.ar);
            r.handR.localRotation = Quaternion.Euler(m.hr);
            bool showL = k.dual || m.lv > 0.01f;
            r.armL.gameObject.SetActive(showL);
            r.armL.localPosition = new Vector3(-0.44f, -0.35f * (1 - Mathf.Clamp01(m.lv)), 0);
            r.armL.localRotation = Quaternion.Euler(m.al);
            r.handL.localRotation = Quaternion.Euler(m.hl);
            // 部件
            var kp = r.k1;
            if (k.id == 1 && kp.partA != null) { kp.partA.localRotation = Quaternion.Euler(m.x, 0, 0); kp.partB.localRotation = Quaternion.Euler(-m.y, 0, 0); }
            if (k.id == 7 && kp.blade != null) kp.blade.localRotation = Quaternion.Euler(170 * Mathf.Clamp01(m.x), 0, 0);
            if (k.id == 3 && kp.beam != null) kp.beam.localScale = new Vector3(1, 1, Mathf.Max(0.001f, Mathf.Clamp01(m.x == 0 && drawT >= drawDur ? 1 : drawT >= drawDur ? 1 : m.x)));
            if (k.id == 8)
            {
                // 爪子刀：指环套在食指上（拳头前上方），刀柄穿过拳心，弯刃从小指一侧钩出；转刀 = 绕指环转
                var ring = new Vector3(0, -0.013f, -0.08f);
                var q = Quaternion.Euler(karaBase1) * Quaternion.Euler(karaBase2) * Quaternion.Euler(-m.y, 0, 0);
                kp.transform.localRotation = q; kp.transform.localPosition = karaRingAt - q * ring;
            }
        }

        // 每帧：刀模动画（slot == 1）
        void AnimateMelee(float dt, float bobAmt)
        {
            if (mrig == null) EnsureMeleeRig();
            var k = MyKnife;
            if (mrig.knife != k.id || mrig.skin != Save.Skin(k.id)) EnsureMeleeRig();
            meleeVM.gameObject.SetActive(Alive && slot == 1);
            if (hitStop > 0) { hitStop -= dt; dt *= 0.15f; }
            MP m;
            drawT += dt;
            bool trail = false;
            if (drawT < drawDur) m = Sample(DrawKeys(k), drawT / drawDur);
            else if (swingT < swingDur && swingDur > 0)
            {
                swingT += dt; float u = Mathf.Clamp01(swingT / swingDur);
                m = Sample(SwingKeys(k, swingKind, swingVar), u, true);
                if (!swingHit && u >= swingHitAt) { swingHit = true; MeleeHitCheck(); }
                trail = u > swingHitAt - 0.22f && u < swingHitAt + 0.18f;
            }
            else if (inspectT > 0)
            {
                inspectT -= dt; float u = 1 - Mathf.Clamp01(inspectT / inspectDur);
                m = Sample(InspectKeys(k), u);
                InspectSounds(u, k.id);
                trail = k.id == 3;
            }
            else m = Idle(k);
            if (k.id == 3 && drawT >= drawDur) m.x = 1;
            // 走路摆动 + 鼠标惯性
            var swayT = new Vector2(Mathf.Clamp(-mouseDelta.x * 0.006f, -0.03f, 0.03f), Mathf.Clamp(-mouseDelta.y * 0.006f, -0.03f, 0.03f));
            sway = Vector2.Lerp(sway, swayT, Mathf.Clamp01(dt * 10));
            m.rp += new Vector3(Mathf.Sin(bob) * 0.014f, -Mathf.Abs(Mathf.Cos(bob)) * 0.012f, 0) * bobAmt + new Vector3(sway.x, sway.y, 0);
            m.rr += new Vector3(sway.y * 50, -sway.x * 60, Mathf.Sin(bob) * 1.5f * bobAmt - dashTiltV * 1.5f);
            if (dashT > 0) m.rp += new Vector3(0, -0.03f, -0.04f);
            ApplyMeleePose(mrig, m, k);
            if (mrig.tr1 != null) mrig.tr1.emitting = trail;
            if (mrig.tr2 != null) mrig.tr2.emitting = trail && swingKind == 0 ? swingT / Mathf.Max(0.01f, swingDur) > 0.4f : trail;
        }

        int lastInspectStep;
        void InspectSounds(float u, int id)
        {
            int st = Mathf.FloorToInt(u * 5);
            if (st == lastInspectStep) return;
            lastInspectStep = st;
            if (st == 1) Sfx.Play(id == 3 ? "saberSwing" : "whoosh", 0.5f);
            else if (st == 2) Sfx.Play(id == 7 ? "flick" : id == 3 ? "saberSwing" : "metalRing", 0.45f);
            else if (st == 3) Sfx.Play(id == 7 ? "flick" : "whooshFast", 0.5f);
        }

        float inspectReq;
        bool StartInspect()
        {
            if (slot == 2 || !Alive) return false;
            if (drawT < drawDur) return false;
            if (slot == 1 && swingDur > 0 && swingT < swingDur) return false;
            if (slot == 0 && (reloadT > 0 || ads)) return false;
            if (inspectT > 0) return true;    // 已经在检视
            inspectDur = slot == 1 ? 2.6f : 3.0f; inspectT = inspectDur; lastInspectStep = 0; lastReloadStep = 0;
            return true;
        }

        // 队友的武器：切刀时隐藏枪、显示刀；挥刀时整个持械枢轴（双臂 + 刀）摆动
        void UpdateRemoteWeapon(PlayerView v, PlayerState pb, float dt)
        {
            if (v.aim == null) return;
            if (pb.slot == 1 && (v.melee == null || v.knife != pb.kn || v.skin != pb.ks))
            {
                if (v.melee != null) Destroy(v.melee.gameObject);
                var holder = new GameObject("meleeTP").transform; holder.SetParent(v.aim, false);
                holder.localPosition = new Vector3(-0.15f, -0.25f, 0.34f);
                var kp = Models.Knife(Mathf.Clamp(pb.kn, 0, Knives.All.Length - 1), Mathf.Clamp(pb.ks, 0, Knives.Skins.Length - 1));
                kp.transform.SetParent(holder, false); kp.transform.localScale = Vector3.one * 1.25f;
                kp.transform.localRotation = Knives.All[pb.kn].reverse ? Quaternion.Euler(80, 0, 0) : Quaternion.Euler(-35, -10, 0);
                if (Knives.All[pb.kn].dual)
                {
                    var k2 = Models.Knife(pb.kn, pb.ks); k2.transform.SetParent(holder, false); k2.transform.localScale = Vector3.one * 1.25f;
                    k2.transform.localPosition = new Vector3(0.34f, 0.02f, 0.0f); k2.transform.localRotation = Quaternion.Euler(80, 0, 0);
                }
                foreach (var r in holder.GetComponentsInChildren<Renderer>(true)) if (!Mats.IsFx(r.sharedMaterial)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                v.melee = holder; v.knife = pb.kn; v.skin = pb.ks;
            }
            if (v.gunModel != null) v.gunModel.gameObject.SetActive(pb.slot == 0);
            if (v.melee != null) v.melee.gameObject.SetActive(pb.slot == 1);
            if (v.swingT > 0 && pb.slot == 1)
            {
                v.swingT -= dt; float u = 1 - Mathf.Clamp01(v.swingT / Mathf.Max(0.05f, v.swingDur));
                float s = Mathf.Sin(u * Mathf.PI);
                if (v.swingK == 1) v.aim.localRotation *= Quaternion.Euler(Mathf.Lerp(-70, 50, Ease(0.2f, 0.55f, u)) * s, 0, 0);
                else v.aim.localRotation *= Quaternion.Euler(-10 * s, Mathf.Lerp(55, -60, Ease(0.15f, 0.5f, u)) * s, 0);
            }
        }

        // 主武器拔出：从下方抬起
        void GunDrawOffset(ref Vector3 pos, ref Vector3 rot)
        {
            if (slot != 0 || drawT >= drawDur) return;
            float u = Mathf.Clamp01(drawT / drawDur); u = 1 - (1 - u) * (1 - u);
            pos += new Vector3(0.02f, -0.25f, -0.04f) * (1 - u);
            rot += new Vector3(35, -10, 20) * (1 - u);
        }
    }
}
