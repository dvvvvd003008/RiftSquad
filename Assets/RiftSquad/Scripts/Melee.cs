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
        public Vector3 rp, rr, ar, hr, al, hl, lp; public float lv, x, y;
        public static MP Lerp(MP a, MP b, float t)
        {
            return new MP
            {
                rp = Vector3.LerpUnclamped(a.rp, b.rp, t), rr = Vector3.LerpUnclamped(a.rr, b.rr, t), ar = Vector3.LerpUnclamped(a.ar, b.ar, t), hr = Vector3.LerpUnclamped(a.hr, b.hr, t),
                al = Vector3.LerpUnclamped(a.al, b.al, t), hl = Vector3.LerpUnclamped(a.hl, b.hl, t), lp = Vector3.LerpUnclamped(a.lp, b.lp, t), lv = Mathf.LerpUnclamped(a.lv, b.lv, t), x = Mathf.LerpUnclamped(a.x, b.x, t), y = Mathf.LerpUnclamped(a.y, b.y, t)
            };
        }
    }
    public class MKey { public float t; public MP p; public bool snap; public MKey(float t, MP p, bool snap = false) { this.t = t; this.p = p; this.snap = snap; } }

    public class MeleeRig : MonoBehaviour
    {
        public Transform armR, handR, armL, handL, foreR, foreL; public KnifeParts k1, k2; public TrailRenderer tr1, tr2; public int knife, skin;
        public Vector3 k1Pos, k2Pos; public Quaternion k1Rot = Quaternion.identity, k2Rot = Quaternion.identity;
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
            // 有关节的手（三节指骨 + 对掌拇指 + 独立腕关节，见 Hands.cs）：手指朝 -y 伸出、绕过沿 z 的刀柄，掌根 / 手腕朝 +y
            Models.BuildHand(h, new Vector3(0.029f * side, 0.04f, -0.002f), Quaternion.Euler(90, 0, 0), side, cid, HandPose.Fist);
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
                // 前臂：单独的物体，每帧从手腕（掌根）连到画面外的肘部（见 UpdateForearm），长度沿 +z 0→ForeLen
                var fo = new GameObject(side > 0 ? "foreR" : "foreL").transform; fo.SetParent(g.transform, false);
                var fb = new KM.B(4); float L0 = ForeLen; var e0 = new Vector3(0, 0, L0); var w0 = Vector3.zero;
                KM.Tube(fb, 0, e0, w0, 0.037f, 0.028f, 0.92f);                                                                                     // 前臂（锥管，肘粗腕细）
                KM.Tube(fb, 1, e0 + new Vector3(0.016f * side, 0.012f, -0.05f), Vector3.Lerp(e0, w0, 0.8f) + new Vector3(0.013f * side, 0.01f, 0), 0.016f, 0.012f, 1.6f, 12);   // 外侧护甲
                KM.Capsule(fb, 2, e0 + new Vector3(0.032f * side, 0, -0.07f), Vector3.Lerp(e0, w0, 0.72f) + new Vector3(0.028f * side, 0, 0), 0.0035f, 8);
                KM.Capsule(fb, 3, e0 + new Vector3(0.035f * side, -0.006f, -0.08f), Vector3.Lerp(e0, w0, 0.6f) + new Vector3(0.031f * side, -0.006f, 0), 0.0016f, 6);
                KM.Obj(fo, "forearm", fb, new[] { sleeve, plate, accent, glow });
                var h = Fist(a, w, side, cid);
                if (side > 0) { r.armR = a; r.handR = h; r.foreR = fo; } else { r.armL = a; r.handL = h; r.foreL = fo; }
                return h;
            };
            var hr = Arm(1); var hl = Arm(-1);
            r.k1 = Models.Knife(k, sk); r.k1.transform.SetParent(hr, false);
            float tilt = def.id == 8 ? 0 : GripTilt(def.id); if (tilt != 0 && !def.reverse) r.k1.transform.localRotation = Quaternion.Euler(tilt, 0, 0);
            if (def.reverse) r.k1.transform.localRotation = Quaternion.Euler(165 + tilt, 0, 0);   // 正的 tilt：刀身贴着前臂外侧往回收   // 反手：刀从小指一侧朝下伸出（118° 时刀身还偏向虎口，像横握）
            if (def.dual)
            {
                r.k2 = Models.Knife(k, sk); r.k2.transform.SetParent(hl, false); if (tilt != 0) r.k2.transform.localRotation = Quaternion.Euler(tilt, 0, 0);   // 双刀：两只手都正握（参考视频：两把刀在画面下方交叉成 X）
            }
            r.k1Pos = r.k1.transform.localPosition; r.k1Rot = r.k1.transform.localRotation;
            if (r.k2 != null) { r.k2Pos = r.k2.transform.localPosition; r.k2Rot = r.k2.transform.localRotation; }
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
            if (slot != 1 || !Alive || !CanAct || drawT < drawDur * 0.7f || utilHold >= 0) { triggerPulled = false; return; }
            var k = MyKnife;
            bool light = triggerPulled || (mouseDown && meleeCd <= 0);
            bool heavy = (Binds.Held(Act.Aim) && locked) || autoAds || (autoMode && autoFire && meleeHeavyBot);
            if (meleeCd > 0) return;
            if (!light && !heavy) return;
            triggerPulled = false; inspectT = 0;
            swingKind = heavy ? 1 : 0;
            var a = heavy ? k.heavy : k.light;
            swingDur = a.interval; meleeCd = a.interval; swingT = 0; swingHit = false; botSwings++;
            swingHitAt = heavy ? 0.45f : k.id == 5 ? 0.32f : k.id == 4 ? 0.4f : 0.36f;   // 弧线挥砍：刀身扫过画面中间时判定命中
            if (!heavy) swingVar = (swingVar + 1) % (k.id == 5 || k.id == 4 ? 2 : 3);   // 轻击三连轮换（双刀左右手交替）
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
        public static Vector3 karaBase1 = new Vector3(0, 180, 0), karaBase2 = Vector3.zero, karaRingAt = new Vector3(0.008f, -0.02f, 0.045f);
        // ---------- 解剖约束的待机姿势 ----------
        // 每把刀只指定「握持轴（食指→小指方向的反向，即手的 z 轴）在镜头空间里朝哪」，
        // 手的滚转由「掌根朝向画面外的肘部」自动决定：手指真正横着握住刀柄，前臂从掌根接出去。
        public const float ForeLen = 0.4f;
        public static Vector3 ElbowC(int side) { return new Vector3(0.36f * side, -0.6f, -0.06f); }
        // 每把刀的肘部偏移（右手；左手 x 镜像）：长刀 / 斧头要竖着拿，前臂得更平地伸进画面，手腕才不用折
        public static Vector3 labElbowOfs = Vector3.zero;
        static Vector3 ElbowOfs(int id)
        {
            if (labElbowOfs != Vector3.zero) return labElbowOfs;
            if (!oldHold) return id == 8 ? new Vector3(0.12f, 0.42f, 0.18f) : new Vector3(0.1f, 0.3f, 0.1f);   // v1.3.1：肘在画面右下更靠外，前臂朝前伸进画面（以前前臂几乎竖直）
            switch (id)
            {
                case 2: case 3: case 4: return new Vector3(-0.08f, 0.2f, -0.2f);
                case 5: return new Vector3(0.05f, 0.15f, -0.12f);
                default: return Vector3.zero;
            }
        }
        Vector3 curElbowOfs; bool curDual;
        public static Vector3 labGrip = Vector3.zero, labElbow = Vector3.zero, labBack = Vector3.zero;
        static Vector3 GripDir(int id, int side)
        {
            Vector3 d;
            switch (id)
            {
                // v1.3：刀身方向按「手腕不折」求出来（GripSearch，MeleeAudit.cs）：锤握时刀柄横穿掌心、和前臂大致垂直，
                // 所以前臂从右下伸进画面时，刀尖朝左上并略微朝向镜头——以前刀尖朝左前上、几乎和前臂同向，手腕得折 90° 以上
                case 1: d = new Vector3(-0.56f, 0.62f, -0.56f); break;    // 蝴蝶刀（合拢，锤握）
                case 2: d = new Vector3(-0.15f, 0.98f, -0.09f); break;   // 太刀：竖在画面右侧，前臂更平地伸进来（手腕不折）
                case 3: d = new Vector3(-0.12f, 0.98f, -0.12f); break;   // 激光剑：同太刀
                case 4: d = new Vector3(-0.44f, 0.79f, -0.44f); break;    // 战斧：斧柄竖着、略向左倾（手腕不折）
                case 5: d = new Vector3(-0.65f, 0.41f, -0.65f); break;   // 双刀：两把刀刀尖向内上方
                case 6: d = new Vector3(-0.47f, 0.34f, -0.81f); break;    // 反手刀：刀刃从小指一侧朝下伸出
                case 8: d = new Vector3(-0.47f, 0.34f, -0.81f); break;    // 爪子刀：刀弯从小指一侧钩出
                default: d = new Vector3(-0.68f, 0.62f, -0.39f); break;   // 匕首
            }
            d += labGrip; if (labGripAbs != Vector3.zero) d = labGripAbs;
            d.x *= side; return d.normalized;
        }
        public static Vector3 labPn = Vector3.zero, labGripAbs = Vector3.zero;
        static Vector3 GripBack(int id)
        {
            switch (id)
            {
                case 1: return new Vector3(0.5f, 0.9f, -0.7f);
                case 2: return new Vector3(0.5f, 0.2f, -0.1f);
                case 3: return new Vector3(0.5f, 0f, -0.1f);
                case 4: return new Vector3(1.1f, 0.6f, -0.1f);
                case 5: return new Vector3(0.8f, 0.3f, 0.2f);
                case 6: return new Vector3(0.8f, 0f, 0.5f);
                case 8: return new Vector3(1.1f, 0.6f, -0.1f);
                default: return new Vector3(0.8f, -0.3f, 0.2f);   // 手背朝右，侧对镜头（GripSearch：backDot ≈ -0.1，手腕弯 < 45°）
            }
        }
        static Vector3 IdleRp(int id)
        {
            if (labFingers != Vector3.zero) return OldIdleRp(id);
            if (!oldHold)
                switch (id)
                {
                    case 2: case 3: return new Vector3(0.05f, -0.03f, 0.12f);
                    case 4: return new Vector3(0.08f, -0.03f, 0.12f);
                    case 5: return new Vector3(-0.07f, 0.05f, 0.17f);
                    case 6: return new Vector3(-0.04f, 0, 0.13f);
                    case 8: return new Vector3(-0.11f, 0.05f, 0.12f);
                    default: return new Vector3(-0.02f, -0.03f, 0.12f);
                }
            return OldIdleRp(id);
        }
        static Vector3 OldIdleRp(int id)
        {
            switch (id)
            {
                case 4: return new Vector3(0.08f, -0.09f, 0);
                case 5: return new Vector3(-0.05f, 0.08f, 0.05f);
                case 8: return new Vector3(-0.08f, 0.05f, 0);
                default: return Vector3.zero;
            }
        }
        public static float ArmLX(KnifeDef k) { return k.dual ? -0.26f : -0.44f; }
        static Quaternion WristParent(MP m, int side) { return Quaternion.Euler(m.rr) * Quaternion.Euler(side > 0 ? m.ar : m.al); }
        static Vector3 WristPosC(MP m, int side, float armLX = -0.44f)
        {
            var arm = side > 0 ? Vector3.zero : new Vector3(armLX, 0, 0) + m.lp;
            return MELEE_BASE + m.rp + Quaternion.Euler(m.rr) * (arm + Quaternion.Euler(side > 0 ? m.ar : m.al) * new Vector3(-0.02f * side, 0.16f, 0.32f));
        }
        // v1.3.1 握法：直接给「指节方向」（掌骨，从手腕指向指根）和「手背朝向」，刀柄在掌心里斜放 tilt 度（真人握刀时刀柄斜穿掌心，
        // 刀身朝前上方伸出，和前臂大致同向）。以前刀柄和前臂垂直，刀要朝前只能把整只手竖起来，镜头看到的是指背（像反握）。
        public static Vector3 labFingers = Vector3.zero; public static float labTilt = float.NaN; public static bool oldHold;
        public struct Hold { public Vector3 fingers, back; public float tilt; public bool on; }
        public static Hold HoldSpec(int id)
        {
            var h = new Hold();
            if (labFingers != Vector3.zero) { h.on = true; h.fingers = labFingers; h.back = labPn; h.tilt = float.IsNaN(labTilt) ? 0 : labTilt; return h; }
            if (oldHold) return h;
            h.on = true;
            // 数值来自 gripview 实验（和 VAL / CS2 待机画面逐张对比）：前臂从画面右下朝前伸，手背朝右上，刀身朝画面中间
            switch (id)
            {
                case 2: case 3: h.fingers = new Vector3(-0.35f, 0.25f, 0.9f); h.back = new Vector3(0.95f, 0.25f, 0.15f); h.tilt = 15; break;   // 长刀：竖在画面右侧
                case 4: h.fingers = new Vector3(-0.45f, 0.25f, 0.86f); h.back = new Vector3(0.9f, 0.4f, 0.1f); h.tilt = 30; break;            // 斧：斧柄竖着
                case 6: h.fingers = new Vector3(-0.6f, 0.3f, 0.74f); h.back = new Vector3(0.75f, 0.6f, 0.2f); h.tilt = 25; break;             // 反手：拇指朝上，刀从小指一侧朝下、略往回收
                case 8: h.fingers = new Vector3(-0.8f, 0.25f, 0.55f); h.back = new Vector3(0.1f, 0.9f, -0.3f); h.tilt = 90; break;            // 爪子刀：参考 CS2，手掌朝下、指环在食指，弯刃朝上翘（tilt = 绕刀柄滚转）
                default: h.fingers = new Vector3(-0.6f, 0.3f, 0.74f); h.back = new Vector3(0.65f, 0.75f, 0.1f); h.tilt = 50; break;           // 正握短刀 / 双刀：刀柄斜穿掌心，刀身朝前上
            }
            return h;
        }
        public static float GripTilt(int id) { if (!float.IsNaN(labTilt)) return labTilt; var h = HoldSpec(id); return h.on ? h.tilt : 0; }
        static Vector3 AnatomicHr(KnifeDef k, MP m, int side)
        {
            var hs = HoldSpec(k.id);
            if (hs.on)
            {
                // 手的本地：-y = 指节方向，+x = 手背（右手；左手 +x 是掌心），z = 拇指一侧（刀柄方向）
                var g = new Vector3(hs.fingers.x * side, hs.fingers.y, hs.fingers.z).normalized;
                var bk = new Vector3(hs.back.x * side, hs.back.y, hs.back.z);
                var x = (bk - g * Vector3.Dot(bk, g)).normalized * side;
                var y = -g; var z = Vector3.Cross(x, y);
                return (Quaternion.Inverse(WristParent(m, side)) * Quaternion.LookRotation(z, y)).eulerAngles;
            }
            var dir = GripDir(k.id, side);
            var up = (ElbowC(side) + labElbow - WristPosC(m, side, ArmLX(k))).normalized;
            {
                // 手背法线（相机空间）。以前手背朝着镜头（GripAudit backDot 0.6~0.98），看起来像反握 / 反关节；
                // 现在手背朝右（画面外侧）、掌心朝里，镜头看到的是拇指 / 食指一侧和包住刀柄的手指（数值检查见 MeleeAudit.cs）。
                var b = labPn != Vector3.zero ? labPn : GripBack(k.id);
                var pn = new Vector3(b.x * side, b.y, b.z).normalized * side;   // 左手：本地 +x 是掌心，所以手背镜像后还要取反（以前左手整只翻了 180°）
                up = Vector3.Cross(dir, pn).normalized;
            }
            var qd = Quaternion.LookRotation(dir, up);
            return (Quaternion.Inverse(WristParent(m, side)) * qd).eulerAngles;
        }
        // 整条前臂绕视线方向转（手腕本身转不了这么多）：以手腕为轴，转完再把手挪到 move 的位置
        static MP RollAboutHand(MP m, float roll, Vector3 move)
        {
            var before = WristPosC(m, 1); m.rr.z += roll;
            var after = WristPosC(m, 1); m.rp += before - after + move; return m;
        }
        bool idleOld;
        MP Idle(KnifeDef k)
        {
            var m = IdleOld(k);
            if (idleOld) return m;
            m.rp += IdleRp(k.id);
            m.hr = AnatomicHr(k, m, 1);
            if (k.dual) m.hl = AnatomicHr(k, m, -1);
            m.hr += labHr;
            return m;
        }
        // 关键帧原本是按旧待机手型写的绝对角度：整体平移到新的待机手型（只平移手腕角度，路径不变）
        void ShiftKeys(KnifeDef k, List<MKey> K)
        {
            idleOld = true; var O = Idle(k); idleOld = false; var I = Idle(k);
            var dr = I.hr - O.hr; var dl = I.hl - O.hl; var dp = I.rp - O.rp;
            for (int i = 0; i < K.Count; i++) { var m = K[i].p; m.hr += dr; m.rp += dp; if (k.dual) m.hl += dl; K[i].p = m; }
        }
        MP IdleOld(KnifeDef k)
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
            m.rp += labRp; m.rr += labRr; m.ar += labAr;
            return m;
        }
        MP IdleBase(KnifeDef k)
        {
            switch (k.id)
            {
                case 2: return P(new Vector3(-4, 4, 0), new Vector3(5, -28, 35), new Vector3(0.10f, -0.03f, 0));             // 太刀：压低、刀身往右上角斜出画面，不挡准星
                case 3: return P(new Vector3(-6, 6, 0), new Vector3(0, -20, 35), new Vector3(0.10f, -0.03f, 0));           // 激光剑：同上
                case 4: return P(new Vector3(-4, 8, 0), new Vector3(-30, -12, -6), new Vector3(0, -0.03f, 0));
                case 5: return L(P(new Vector3(-8, 8, 0), new Vector3(-18, -14, -14)), new Vector3(-8, -8, 0), new Vector3(-75, 10, 10), 1);
                case 6: return P(new Vector3(-6, 6, 0), new Vector3(-72, -10, 10));                                        // 反手：刀刃朝下
                case 8: return P(new Vector3(-6, 6, 0), new Vector3(-20, -14, -30));
                default: return P(new Vector3(-8, 8, 0), new Vector3(-18, -16, -16));
            }
        }

        // 轻击 A/B、重击：每把刀单独编排
        // ---------- 挥砍：全部相对待机姿势来写 ----------
        // dp = 手在镜头空间里的位移（米）；rot = 手在镜头空间里的转动（度）：x 正 = 刀尖往下压，y 正 = 往右甩，z 正 = 逆时针滚
        // 手腕的转动按镜头空间换算回本地角度，超出手腕活动范围的部分才会变成刀在手里转
        static Vector3 Unwrap(Vector3 e, Vector3 r)
        {
            var a = new Vector3(r.x + Mathf.DeltaAngle(r.x, e.x), r.y + Mathf.DeltaAngle(r.y, e.y), r.z + Mathf.DeltaAngle(r.z, e.z));
            var e2 = new Vector3(180 - e.x, e.y + 180, e.z + 180);
            var b = new Vector3(r.x + Mathf.DeltaAngle(r.x, e2.x), r.y + Mathf.DeltaAngle(r.y, e2.y), r.z + Mathf.DeltaAngle(r.z, e2.z));
            float da = Mathf.Abs(a.x - r.x) + Mathf.Abs(a.y - r.y) + Mathf.Abs(a.z - r.z), db = Mathf.Abs(b.x - r.x) + Mathf.Abs(b.y - r.y) + Mathf.Abs(b.z - r.z);
            return da <= db ? a : b;
        }
        static Vector3 CamTurn(MP I, MP m, int side, Vector3 camRot)
        {
            var idleHr = side > 0 ? I.hr : I.hl;
            var q = Quaternion.Inverse(WristParent(m, side)) * Quaternion.Euler(camRot) * WristParent(I, side) * Quaternion.Euler(idleHr);
            return Unwrap(q.eulerAngles, idleHr);
        }
        static MP Pose(KnifeDef k, MP I, Vector3 dp, Vector3 rot, float x = 0, float y = 0, Vector3 lp = default(Vector3), Vector3 rotL = default(Vector3))
        {
            var m = I; m.rp += dp; m.lp = I.lp + lp; m.x = x; m.y = y;
            m.hr = CamTurn(I, m, 1, rot);
            if (k.dual) m.hl = CamTurn(I, m, -1, rotL);
            return m;
        }
        // 弧线挥砍关键帧：p0 = 蓄力位置，p1 = 挥完位置，bulge = 弧线中段向前 / 侧面鼓出的量；r0 / r1 = 刀身朝向（镜头空间）
        List<MKey> ArcKeys(KnifeDef k, MP I, float ix, float iy, Vector3 p0, Vector3 p1, Vector3 bulge, Vector3 r0, Vector3 r1)
        {
            var K = new List<MKey>();
            // 肩膀带动：整条手臂（rr）先转一部分，剩下的才由手腕完成，所以前臂跟着弧线摆，不是一只手在平移
            // v1.2：挥砍主要靠肩膀带整条手臂扫（rr 分到 30% 的偏航），手腕只补剩下的；以前肩膀只分 15%，刀尖方向大半被手腕限位吃掉
            System.Func<Vector3, Vector3, MP> S = (dp, rot) => { var m = Pose(k, I, dp, rot, ix, iy); m.rr = I.rr + new Vector3(rot.x * 0.2f, rot.y * 0.3f, rot.z * 0.12f); m.hr = CamTurn(I, m, 1, rot); return m; };
            K.Add(new MKey(0, I));
            // 时间轴按 CS2 / VAL 实机逐帧对照（docs/ref/melee2）：蓄力很短，真正切过画面只占 1/5，
            // 随势把手甩出画面边缘，然后从画面下方抬回来，而不是原路退回
            K.Add(new MKey(0.14f, S(p0, r0)));                                         // 蓄力：拉到反方向，刀尖后仰
            var mid = (p0 + p1) * 0.5f + bulge;
            for (int i = 1; i <= 5; i++)
            {
                float s = i / 5f;
                var p = (1 - s) * (1 - s) * p0 + 2 * s * (1 - s) * mid + s * s * p1;   // 二次贝塞尔弧线
                var r = Vector3.Lerp(r0, r1, s * s * (3 - 2 * s));
                K.Add(new MKey(0.14f + 0.084f * i, S(p, r)));                         // 0.224 … 0.56：手横着扫过画面要看得见（CS2 约 6 帧 / 24fps），以前只有 0.1 秒像一下子推出去：真正切过画面的那 1/4
            }
            K.Add(new MKey(0.7f, S(p1 + (p1 - mid) * 0.35f, r1 * 1.12f)));          // 随势过冲：甩到画面边缘外
            K.Add(new MKey(0.86f, S(new Vector3(0.04f, -0.24f, -0.06f), new Vector3(25, 0, 0))));   // 沉到画面下方
            K.Add(new MKey(1, I));                                                     // 从下方抬回待机
            return K;
        }
        List<MKey> SwingKeys(KnifeDef k, int kind, int v)
        {
            var I = Idle(k); var K = new List<MKey>();
            System.Action<float, MP> A = (t, m) => K.Add(new MKey(t, m));
            float ix = I.x, iy = I.y;
            System.Func<Vector3, Vector3, MP> S = (dp, rot) => Pose(k, I, dp, rot, ix, iy);
            bool longB = k.id == 2 || k.id == 3 || k.id == 4;
            if (kind == 1)   // 重击
            {
                if (longB)   // 双手过顶劈（战斧更沉：蓄力更高、停顿更久）
                {
                    float w = k.id == 4 ? 1.15f : 1;
                    A(0, I); A(0.36f, S(new Vector3(-0.04f, 0.15f * w, -0.03f), new Vector3(-32 * w, -5, 0))); A(0.52f, S(new Vector3(-0.08f, -0.16f, 0.1f), new Vector3(55, 0, 0)));
                    A(0.68f, S(new Vector3(-0.08f, -0.18f, 0.08f), new Vector3(58, 0, 0))); A(1, I);
                }
                else if (k.id == 5)   // 双刀：两手向外上方蓄力 → 交叉斩成 X
                {
                    A(0, I);
                    A(0.36f, Pose(k, I, new Vector3(0.06f, 0.1f, -0.04f), new Vector3(-30, 25, 0), 0, 0, new Vector3(-0.12f, 0, 0), new Vector3(-30, -25, 0)));
                    A(0.52f, Pose(k, I, new Vector3(-0.2f, -0.12f, 0.08f), new Vector3(40, -40, 0), 0, 0, new Vector3(0.4f, 0, 0), new Vector3(40, 40, 0)));
                    A(0.68f, Pose(k, I, new Vector3(-0.22f, -0.15f, 0.06f), new Vector3(45, -45, 0), 0, 0, new Vector3(0.44f, 0, 0), new Vector3(45, 45, 0)));
                    A(1, I);
                }
                else if (k.id == 6)   // 反手刀：举高往下砸刺
                { A(0, I); A(0.36f, S(new Vector3(0, 0.12f, -0.06f), new Vector3(-30, 0, 0))); A(0.52f, S(new Vector3(-0.06f, -0.1f, 0.15f), new Vector3(35, 0, 0))); A(0.68f, S(new Vector3(-0.06f, -0.11f, 0.13f), new Vector3(37, 0, 0))); A(1, I); }
                else if (k.id == 8)   // 爪子刀：绕指环连转两圈 → 往上撩
                { A(0, I); A(0.36f, Pose(k, I, new Vector3(0.03f, -0.08f, -0.03f), new Vector3(20, 0, 0), 0, 720)); A(0.52f, Pose(k, I, new Vector3(-0.12f, 0.1f, 0.12f), new Vector3(-30, -20, 0), 0, 720)); A(0.68f, Pose(k, I, new Vector3(-0.13f, 0.11f, 0.1f), new Vector3(-32, -22, 0), 0, 720)); A(1, Pose(k, I, Vector3.zero, Vector3.zero, 0, 720)); }
                else if (k.id == 1)   // 蝴蝶刀：甩开再合上 → 直刺
                { A(0, I); A(0.2f, Pose(k, I, new Vector3(0.02f, 0, -0.04f), new Vector3(-10, 10, 30), 180, 180)); A(0.36f, Pose(k, I, new Vector3(0.04f, -0.04f, -0.09f), new Vector3(-10, 8, 0), 360, 360)); A(0.52f, Pose(k, I, new Vector3(-0.1f, 0.05f, 0.2f), new Vector3(5, -10, 0), 360, 360)); A(0.68f, Pose(k, I, new Vector3(-0.1f, 0.05f, 0.18f), new Vector3(6, -10, 0), 360, 360)); A(1, Pose(k, I, Vector3.zero, Vector3.zero, 360, 360)); }
                else   // 匕首 / 弹簧刀：收回蓄力 → 突刺
                { A(0, I); A(0.36f, S(new Vector3(0.04f, -0.04f, -0.09f), new Vector3(-10, 8, 0))); A(0.52f, S(new Vector3(-0.1f, 0.05f, 0.2f), new Vector3(5, -10, 0))); A(0.68f, S(new Vector3(-0.1f, 0.05f, 0.18f), new Vector3(6, -10, 0))); A(1, I); }
                return K;
            }
            if (k.id != 5 && k.id != 4)   // 双刀（左右手交替）和战斧（按参考视频单独做的抡砍）保留原来的
            {
                // 轻击三连：斜劈（右上→左下）/ 反手横扫（左→右）/ 上撩（左下→右上）。
                // 每一刀都是一条弧线：蓄力（往反方向拉开）→ 加速沿弧线切过画面（中段往前顶出，像肩-肘带着手甩出去）→
                // 命中 → 随势过冲 → 收回。刀身朝向跟着弧线的切线转，刀尖领先。
                float L = k.id == 2 || k.id == 3 ? 1.2f : k.id == 4 ? 1.1f : 1f;
                int vv = v % 3;
                float R = k.id == 2 || k.id == 3 ? 0.82f : 1f;   // 长刀竖着拿以后，同样的刀尖转角落到手腕上更快，收一点（WristAudit ≤40°/帧）
                // v1.2：按 CS2 / VAL 24 帧逐帧对照重做 —— 挥砍时手臂伸直、手横着扫过画面（横向走 0.5 米以上），刀尖领先指向运动方向，
                // 只往前送一点点（以前弧线中段往前顶 0.1 米，看起来像往前推）
                if (vv == 0) return ArcKeys(k, I, ix, iy, new Vector3(0.06f, 0.15f, 0.05f) * L, new Vector3(-0.40f, 0.08f, 0.08f) * L, new Vector3(0, 0.05f, 0.02f), new Vector3(-5, -40, -15) * R, new Vector3(20, -80, 10) * R);   // 正手横劈：右 → 左（略往下）
                if (vv == 1) return ArcKeys(k, I, ix, iy, new Vector3(-0.36f, 0.11f, 0.04f) * L, new Vector3(0.14f, 0.09f, 0.08f) * L, new Vector3(0, 0.04f, 0.02f), new Vector3(0, -45, 40) * R, new Vector3(10, -20, 30) * R);   // 反手横扫：左 → 右（手背领先，刀尖一直朝左后拖，参考 VAL）
                return ArcKeys(k, I, ix, iy, new Vector3(-0.24f, -0.02f, 0.04f) * L, new Vector3(0.08f, 0.27f, 0.08f) * L, new Vector3(-0.03f, 0.02f, 0.02f), new Vector3(40, -10, 50) * R * R, new Vector3(-35, 35, 20) * R * R);   // 上撩：左下 → 右上
            }            if (k.id == 1)   // 蝴蝶刀三段：平切 右→左 / 反手上撩 左下→右上（停一下）/ 大幅横扫 左→右
            {
                if (v == 0) { A(0, I); A(0.22f, S(new Vector3(0.06f, 0.04f, -0.03f), new Vector3(0, 25, -15))); A(0.42f, S(new Vector3(-0.3f, 0.02f, 0.06f), new Vector3(8, -45, 15))); A(0.6f, S(new Vector3(-0.34f, -0.02f, 0.04f), new Vector3(10, -50, 18))); A(1, I); }
                else if (v == 1) { A(0, I); A(0.24f, S(new Vector3(-0.34f, -0.06f, 0.02f), new Vector3(20, -30, 50))); A(0.42f, S(new Vector3(-0.1f, 0.15f, 0.06f), new Vector3(-30, 20, 55))); A(0.66f, S(new Vector3(-0.09f, 0.16f, 0.06f), new Vector3(-32, 22, 55))); A(1, I); }
                else { A(0, I); A(0.26f, S(new Vector3(-0.32f, 0.04f, -0.01f), new Vector3(0, -40, 70))); A(0.46f, S(new Vector3(0.06f, -0.02f, 0.06f), new Vector3(10, 45, 70))); A(0.64f, S(new Vector3(0.12f, -0.06f, 0.03f), new Vector3(14, 50, 65))); A(1, I); }
                return K;
            }
            if (k.id == 5)   // 双刀：左右手交替，另一只手留在原位
            {
                if (v == 0) { A(0, I); A(0.22f, Pose(k, I, new Vector3(0.07f, 0.04f, -0.03f), new Vector3(0, 25, -15), 0, 0, new Vector3(-0.07f, -0.04f, 0.03f))); A(0.42f, Pose(k, I, new Vector3(-0.28f, -0.03f, 0.06f), new Vector3(10, -45, 20), 0, 0, new Vector3(0.28f, 0.03f, -0.06f))); A(0.6f, Pose(k, I, new Vector3(-0.32f, -0.08f, 0.03f), new Vector3(15, -50, 25), 0, 0, new Vector3(0.32f, 0.08f, -0.03f))); A(1, I); }
                else { A(0, I); A(0.22f, Pose(k, I, Vector3.zero, Vector3.zero, 0, 0, new Vector3(-0.07f, 0.04f, -0.03f), new Vector3(0, -25, 15))); A(0.42f, Pose(k, I, Vector3.zero, Vector3.zero, 0, 0, new Vector3(0.28f, -0.03f, 0.06f), new Vector3(10, 45, -20))); A(0.6f, Pose(k, I, Vector3.zero, Vector3.zero, 0, 0, new Vector3(0.32f, -0.08f, 0.03f), new Vector3(15, 50, -25))); A(1, I); }
                return K;
            }
            if (longB)
            {
                float w = k.id == 4 ? 1.1f : 1;
                if (v == 0) { A(0, I); A(0.26f, S(new Vector3(0.06f, 0.14f * w, -0.05f), new Vector3(-35 * w, 25, 0))); A(0.46f, S(new Vector3(-0.3f, -0.16f, 0.08f), new Vector3(45, -45, 0))); A(0.64f, S(new Vector3(-0.34f, -0.2f, 0.05f), new Vector3(50, -50, 0))); A(1, I); }
                else if (k.id == 4) { A(0, I); A(0.26f, S(new Vector3(-0.22f, 0.06f, -0.02f), new Vector3(-10, -40, 30))); A(0.46f, S(new Vector3(0.08f, -0.06f, 0.06f), new Vector3(20, 35, 30))); A(0.64f, S(new Vector3(0.12f, -0.1f, 0.04f), new Vector3(25, 40, 30))); A(1, I); }
                else { A(0, I); A(0.26f, S(new Vector3(-0.24f, -0.1f, 0), new Vector3(30, -40, 0))); A(0.46f, S(new Vector3(0.08f, 0.1f, 0.07f), new Vector3(-30, 35, 0))); A(0.64f, S(new Vector3(0.12f, 0.12f, 0.05f), new Vector3(-35, 40, 0))); A(1, I); }
                return K;
            }
            if (k.id == 6)   // 反手刀：斜下勾 / 横向回勾
            {
                if (v == 0) { A(0, I); A(0.22f, S(new Vector3(0.06f, 0.08f, -0.03f), new Vector3(-15, 20, 0))); A(0.42f, S(new Vector3(-0.22f, -0.03f, 0.06f), new Vector3(20, -35, 0))); A(0.6f, S(new Vector3(-0.25f, -0.05f, 0.03f), new Vector3(22, -38, 0))); A(1, I); }
                else { A(0, I); A(0.22f, S(new Vector3(-0.16f, 0.04f, -0.02f), new Vector3(0, -30, 0))); A(0.42f, S(new Vector3(0.1f, -0.04f, 0.06f), new Vector3(10, 35, 0))); A(0.6f, S(new Vector3(0.13f, -0.07f, 0.03f), new Vector3(14, 40, 0))); A(1, I); }
                return K;
            }
            // 匕首 / 弹簧刀 / 爪子刀：右→左横切、左→右回切；爪子刀先在指环上转一圈
            float sy = k.id == 8 && v == 0 ? 360 : 0;
            System.Func<Vector3, Vector3, MP> T = (dp, rot) => Pose(k, I, dp, rot, ix, sy);
            if (v == 0) { A(0, I); A(0.22f, T(new Vector3(0.07f, 0.04f, -0.03f), new Vector3(0, 25, -15))); A(0.42f, T(new Vector3(-0.28f, -0.02f, 0.06f), new Vector3(10, -45, 20))); A(0.6f, T(new Vector3(-0.33f, -0.06f, 0.03f), new Vector3(15, -50, 25))); A(1, T(Vector3.zero, Vector3.zero)); }
            else { A(0, I); A(0.22f, T(new Vector3(-0.16f, 0.05f, -0.02f), new Vector3(0, -30, 30))); A(0.42f, T(new Vector3(0.1f, -0.05f, 0.06f), new Vector3(10, 35, -20))); A(0.6f, T(new Vector3(0.14f, -0.08f, 0.03f), new Vector3(15, 40, -25))); A(1, T(Vector3.zero, Vector3.zero)); }
            return K;
        }
        List<MKey> DrawKeys(KnifeDef k) { var N = DrawKeysNew(k); if (N != null) return N; idleOld = true; var K = DrawKeysRaw(k); idleOld = false; ShiftKeys(k, K); return K; }
        List<MKey> InspectKeys(KnifeDef k) { var N = InspectKeysNew(k); if (N != null) return N; idleOld = true; var K = InspectKeysRaw(k); idleOld = false; ShiftKeys(k, K); return K; }
        static MP Spin(MP m, float rx, float lx = 0) { return m; }   // 以前：让刀绕拳头翻一整圈；玩家反馈像手腕转了 360°，现在不翻
        List<MKey> DrawKeysNew(KnifeDef k)
        {
            if (k.id != 5) return null;
            var I = Idle(k); var K = new List<MKey>();
            // 双刀拔出（0.87 秒的参考）：两手从下方抬起，同时把刀绕拳头翻一圈
            K.Add(new MKey(0, Pose(k, I, new Vector3(0.02f, -0.3f, -0.05f), new Vector3(40, 0, 0), 0, 0, Vector3.zero, new Vector3(40, 0, 0))));
            K.Add(new MKey(0.6f, Spin(Pose(k, I, new Vector3(0, 0.03f, 0), Vector3.zero), -300, -300)));
            K.Add(new MKey(1, Spin(I, -360, -360)));
            return K;
        }
        List<MKey> InspectKeysNew(KnifeDef k)
        {
            var I = Idle(k); var K = new List<MKey>();
            System.Action<float, MP> A = (t, m) => K.Add(new MKey(t, m));
            switch (k.id)
            {
                case 0: // 匕首：翻腕看刃面 → 翻到另一面 → 抛起转一圈接住
                    {
                        var look = Pose(k, I, new Vector3(-0.1f, 0.06f, 0.02f), new Vector3(0, -20, 70));
                        var look2 = look; look2.rp += new Vector3(0.004f, -0.003f, 0);
                        var flip = Pose(k, I, new Vector3(-0.1f, 0.06f, 0.02f), new Vector3(0, -20, -75));
                        var toss = Spin(Pose(k, I, new Vector3(-0.05f, 0.13f, 0.01f), new Vector3(-10, 0, 0)), -200);
                        A(0, I); A(0.15f, look); A(0.36f, look2); A(0.46f, flip); A(0.62f, flip); A(0.7f, Pose(k, I, new Vector3(-0.05f, 0.02f, 0), Vector3.zero));
                        A(0.8f, toss); A(0.88f, Spin(Pose(k, I, new Vector3(-0.03f, 0.03f, 0), Vector3.zero), -366)); A(1, Spin(I, -360));
                    }
                    break;
                case 5: // 双刀：举起看两把刀 → 同时绕拳头翻一圈 → 在面前交叉 → 收回
                    {
                        var pres = Pose(k, I, new Vector3(0.02f, 0.05f, 0), new Vector3(0, -10, 60), 0, 0, new Vector3(-0.04f, 0, 0), new Vector3(0, 10, -60));
                        var pres2 = pres; pres2.rp += new Vector3(0.003f, -0.003f, 0);
                        var cross = Spin(Pose(k, I, new Vector3(-0.08f, 0.03f, 0.04f), new Vector3(0, -25, 0), 0, 0, new Vector3(0.16f, 0, 0), new Vector3(0, 25, 0)), -360, -360);
                        A(0, I); A(0.15f, pres); A(0.36f, pres2); A(0.5f, Spin(Pose(k, I, new Vector3(0, 0.07f, 0), Vector3.zero), -360, -360)); A(0.54f, Spin(Pose(k, I, new Vector3(0, 0.065f, 0), Vector3.zero), -368, -368));
                        A(0.66f, cross); A(0.88f, cross); A(1, Spin(I, -360, -360));
                    }
                    break;
                case 6: // 反手刀：举起 → 翻成正握看刃 → 再翻回反握
                    {
                        var pres = Pose(k, I, new Vector3(-0.06f, 0.05f, 0), new Vector3(0, 0, 40));
                        var fwd = Spin(Pose(k, I, new Vector3(-0.08f, 0.06f, 0.01f), new Vector3(0, -20, 40)), -180);
                        A(0, I); A(0.15f, pres); A(0.32f, fwd); A(0.55f, Spin(Pose(k, I, new Vector3(-0.075f, 0.058f, 0.01f), new Vector3(0, -24, 44)), -180));
                        A(0.72f, Spin(pres, -360)); A(0.86f, Spin(pres, -360)); A(1, Spin(I, -360));
                    }
                    break;
                case 7: // 弹簧刀：看刃 → 收刀 → 翻面 → 弹出
                    {
                        var look = Pose(k, I, new Vector3(-0.08f, 0.05f, 0.02f), new Vector3(0, -20, 70));
                        var flip = Pose(k, I, new Vector3(-0.08f, 0.05f, 0.02f), new Vector3(0, -20, -70));
                        A(0, I); A(0.15f, look); A(0.3f, X(look, 1)); A(0.42f, X(flip, 1)); A(0.58f, X(flip, 0)); A(0.68f, X(look, 0)); A(1, I);
                    }
                    break;
                default: return null;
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
        List<MKey> DrawKeysRaw(KnifeDef k)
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
        List<MKey> InspectKeysRaw(KnifeDef k)
        {
            var I = Idle(k); var K = new List<MKey>();
            System.Action<float, MP> A = (t, m) => { if (k.id != 5) { m.al = I.al; m.hl = I.hl; m.lv = I.lv; } K.Add(new MKey(t, m)); };
            var look = P(new Vector3(-6, -10, 0), new Vector3(-10, -70, -90), new Vector3(-0.04f, 0.035f, 0.05f));     // 横在眼前看刃
            var flip = look; flip.hr = new Vector3(-10, -70, 90);
            switch (k.id)
            {
                case 1: // 蝴蝶刀（5 秒）：几段快速的翻转（每半圈约 0.13 秒，手只摆 ±30°）+ 中间的停顿 + 最后举着看 0.67 秒
                    {
                        var sh = I; sh.rp += new Vector3(-0.04f, 0.04f, 0.02f); sh.hr += new Vector3(0, 0, -30); sh.ar += new Vector3(-4, -6, 0);
                        System.Func<float, float, float, MP> W = (x, y, roll) => { var m = X(sh, x, y); m.hr += new Vector3(roll * 0.3f, 0, roll); return m; };
                        A(0, X(I, 0, 0)); A(0.06f, W(0, 0, 0));
                        A(0.11f, W(180, 0, 25)); A(0.16f, W(180, 180, -20));
                        A(0.22f, W(180, 180, -18));
                        A(0.255f, W(360, 180, 28)); A(0.29f, W(360, 360, -28)); A(0.325f, W(540, 360, 28)); A(0.36f, W(540, 540, -25));
                        A(0.44f, W(540, 540, -22));
                        A(0.48f, W(720, 540, 30)); A(0.52f, W(720, 720, -30)); A(0.56f, W(900, 720, 30)); A(0.6f, W(900, 900, -30));
                        A(0.62f, W(900, 900, -10)); A(0.68f, W(900, 900, -8));
                        A(0.73f, W(1080, 900, 25)); A(0.78f, W(1080, 1080, -5)); A(0.795f, W(1080, 1080, 3));
                        { var hold = W(1080, 1080, 0); hold.hr += new Vector3(22, 0, -12); hold.rp += new Vector3(-0.02f, 0.03f, 0); /* 举起看刃：不把护腕端面对着镜头 */ A(0.83f, hold); A(0.93f, hold); }
                        A(1, X(I, 1080, 1080));
                    }
                    break;
                case 2: // 太刀：横举看刃纹 → 翻面 → 甩刀（血振）收势
                    A(0, I); A(0.2f, P(new Vector3(-30, -20, 0), new Vector3(-5, -88, -90), new Vector3(-0.12f, 0.12f, 0.04f))); A(0.45f, P(new Vector3(-30, -20, 0), new Vector3(-5, -88, 90), new Vector3(-0.1f, 0.12f, 0.04f)));
                    A(0.62f, P(new Vector3(-50, 30, 0), new Vector3(-40, 30, 0), new Vector3(0.05f, 0.14f, -0.02f))); A(0.72f, P(new Vector3(20, 40, 0), new Vector3(30, 60, 0), new Vector3(0.12f, -0.06f, 0.04f))); A(1, I); break;
                case 3: // 激光剑：8 字舞花
                    A(0, I); A(0.2f, P(new Vector3(-20, 30, 0), new Vector3(-30, 40, -200), new Vector3(0.04f, 0.06f, 0))); A(0.45f, P(new Vector3(-20, -30, 0), new Vector3(-30, -40, -400), new Vector3(-0.06f, 0.06f, 0.02f)));
                    A(0.7f, P(new Vector3(-30, 20, 0), new Vector3(-50, 30, -560), new Vector3(0.02f, 0.1f, 0))); A(1, P(I.ar, I.hr + new Vector3(0, 0, -720), I.rp)); break;
                case 4: // 战斧（2.8 秒）：斧头往左歪着看 0.9 秒 → 横放在摊开的手掌上 1.15 秒 → 0.25 秒翻 190° 回到手里
                    {
                        var tip = RollAboutHand(I, 16, new Vector3(-0.1f, -0.03f, 0)); tip.hr += new Vector3(-10, 0, -20);
                        var lay = RollAboutHand(I, 50, new Vector3(-0.14f, 0.12f, 0.02f)); lay.hr += new Vector3(0, 70, 0);   // 绕手柄转过来，让斧面朝镜头
                        var lay2 = lay; lay2.rp += new Vector3(0.005f, -0.006f, 0); lay2.hr += new Vector3(3, 0, -3);
                        var up = I; up.hr += new Vector3(-190, 0, 0); up.rp += new Vector3(0, 0.07f, 0);
                        A(0, I); A(0.1f, tip); A(0.42f, tip);
                        A(0.48f, lay); A(0.8f, lay2);
                        A(0.92f, up); { var e = I; e.hr += new Vector3(-366, 0, 0); A(0.965f, e); } { var e = I; e.hr += new Vector3(-360, 0, 0); A(1, e); }
                    }
                    break;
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
                        // 参考视频（4.4 秒）：抬起看刃 → 小幅翻腕看背面 → 下沉蓄力 → 绕指环顺时针转一整圈（手腕只旋后 ~30°，转速峰值 ~1350°/s，7 帧接住）
                        //   → 拳头竖起、刀垂在左下静止 2 秒多 → 一甩，逆时针半圈 → 回位（多转 1 帧再回）
                        var show = I; show.hr += new Vector3(-10, -20, 25); show.rp += new Vector3(-0.04f, 0.04f, 0); show.ar += new Vector3(-6, 0, 0);
                        var back = show; back.hr += new Vector3(0, 0, -40);
                        var dip = I; dip.rp += new Vector3(-0.02f, 0.0f, 0); dip.hr += new Vector3(15, 0, 0);
                        var sp = I; sp.rp += new Vector3(-0.02f, 0.03f, 0); sp.hr += new Vector3(0, 0, -30);
                        var upr = I; upr.rp += new Vector3(-0.02f, 0.06f, 0); upr.hr += new Vector3(-30, 0, 0); upr.ar += new Vector3(-8, 0, 0);
                        var upr2 = upr; upr2.rp += new Vector3(0.004f, -0.004f, 0); upr2.hr += new Vector3(3, 0, -4);
                        A(0, X(I, 0, 0)); A(0.1f, X(show, 0, 0)); A(0.22f, X(show, 0, 0)); A(0.3f, X(back, 0, 0)); A(0.4f, X(back, 0, 0));
                        A(0.45f, X(dip, 0, 0)); A(0.5f, X(sp, 0, 0)); A(0.6f, X(sp, 0, -350)); A(0.615f, X(sp, 0, -372)); A(0.66f, X(upr, 0, -235));
                        A(0.9f, X(upr2, 0, -228)); A(0.95f, X(upr, 0, -60)); A(0.985f, X(I, 0, 6)); A(1, X(I, 0, 0));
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
                    bool arc = K.Count == 10 && Mathf.Abs(K[1].t - 0.14f) < 1e-4f;
                    if (arc && i >= 2 && i < 6) { }                                                     // 弧线挥砍：匀速切过
                    else if (arc && i == 1) u = u * u;
                    else if (arc && i == 6) u = 1 - (1 - u) * (1 - u);                                 // 随势减速
                    else if (swing && K.Count >= 8 && !arc && i >= 2 && i < K.Count - 3) { }                  // 弧线中段：匀速切过（不在每个关键帧上停顿）
                    else if (swing && K.Count >= 8 && !arc && i == 1) u = u * u;                              // 蓄力 → 起刀：加速
                    else if (swing && K.Count >= 4 && i == 0) u = 1 - (1 - u) * (1 - u);
                    else if (swing && K.Count >= 4 && i == K.Count - 3 && K.Count < 8) u = u * u * (1.35f - 0.35f * u);
                    else if (swing && K.Count >= 8 && !arc && i == K.Count - 3) u = 1 - (1 - u) * (1 - u);   // 随势：减速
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
            // 手腕有活动范围（屈伸 / 侧偏 / 旋前旋后）：超出的旋转不再让整只手跟着转，而是让刀在手里转（花刀、抛接）
            var I = Idle(k); wristQuat = (k.id == 2 || k.id == 3) && inspectT <= 0;   // 检视动作有整圈翻转，保留原来的按分量限位
            Quaternion spinR, spinL;
            // v1.3.1：前臂改成朝前伸以后，检视时手腕按原来的幅度转，手会对着前臂折过去（镜头看到腕口的截面）；检视时手腕幅度收到 55%
            var wr0 = WristRange; if (inspectT > 0) WristRange = wr0 * (k.id == 2 || k.id == 3 ? 0.3f : 0.55f);
            r.handR.localRotation = WristLimit(I.hr, m.hr, out spinR);
            r.handL.localRotation = WristLimit(I.hl, m.hl, out spinL, -1);
            WristRange = wr0;
            // 超出手腕范围的部分直接丢掉（刀固定在拳头里，不再绕拳头翻整圈）；只有爪子刀保留绕指环转（它的招牌动作，手腕不动）
            if (k.id != 8) { spinR = Quaternion.identity; spinL = Quaternion.identity; }
            ApplyKnifeSpin(r.k1, r.k1Pos, r.k1Rot, spinR, k.id == 8);
            if (r.k2 != null) ApplyKnifeSpin(r.k2, r.k2Pos, r.k2Rot, spinL, false);
            bool showL = k.dual || m.lv > 0.01f;
            r.armL.gameObject.SetActive(showL);
            r.armL.localPosition = new Vector3(ArmLX(k), -0.35f * (1 - Mathf.Clamp01(m.lv)), 0) + m.lp;
            r.armL.localRotation = Quaternion.Euler(m.al);
            // 部件
            var kp = r.k1;
            if (k.id == 1 && kp.partA != null) { kp.partA.localRotation = Quaternion.Euler(m.x, 0, 0); kp.partB.localRotation = Quaternion.Euler(-m.y, 0, 0); }
            if (k.id == 7 && kp.blade != null) kp.blade.localRotation = Quaternion.Euler(170 * Mathf.Clamp01(m.x), 0, 0);
            if (k.id == 3 && kp.beam != null) kp.beam.localScale = new Vector3(1, 1, Mathf.Max(0.001f, Mathf.Clamp01(m.x == 0 && drawT >= drawDur ? 1 : drawT >= drawDur ? 1 : m.x)));
            if (k.id == 8)
            {
                // 爪子刀：指环套在食指上（拳头前上方），刀柄穿过拳心，弯刃从小指一侧钩出；转刀 = 绕指环转
                var ring = new Vector3(0, -0.013f, -0.08f);
                var q = spinR * Quaternion.Euler(0, 0, GripTilt(8)) * Quaternion.Euler(karaBase1) * Quaternion.Euler(karaBase2) * Quaternion.Euler(-m.y, 0, 0);   // 爪子刀的 tilt = 绕刀柄滚转，让弯刃朝上翘（v1.3.1）
                kp.transform.localRotation = q; kp.transform.localPosition = karaRingAt - q * ring;
            }
            curElbowOfs = ElbowOfs(k.id); curDual = k.dual;
            UpdateForearm(r.foreR, r.handR, 1, m);
            if (r.foreL != null) { r.foreL.gameObject.SetActive(showL); if (showL) UpdateForearm(r.foreL, r.handL, -1, m); }
        }
        // 前臂：从掌根（手的 +y 方向）连到画面外的肘部；肘部跟着整体姿态稍微移动
        void UpdateForearm(Transform fo, Transform hand, int side, MP m)
        {
            if (fo == null || hand == null) return;
            var par = fo.parent.parent != null ? fo.parent.parent : fo.parent;   // 镜头
            var wrist = hand.TransformPoint(new Vector3(0.012f * side, 0.07f, -0.004f));
            var elbow = par.TransformPoint(ElbowC(side) + new Vector3(curElbowOfs.x * side, curElbowOfs.y, curElbowOfs.z) + labElbow + m.rp * 0.5f + (side < 0 && !curDual ? new Vector3(0, -0.35f * (1 - Mathf.Clamp01(m.lv)), 0) : Vector3.zero));
            var khb = hand.GetComponentInChildren<HandBones>();
            if (khb != null && khb.kfore != null)
            {
                khb.AimForearm(elbow);
                if (fo.gameObject.activeSelf) foreach (var rr in fo.GetComponentsInChildren<Renderer>()) rr.enabled = false;
                return;
            }
            var d = elbow - wrist; float len = d.magnitude;
            fo.position = wrist;
            var dz = d / Mathf.Max(0.001f, len);
            fo.rotation = Quaternion.LookRotation(dz, Vector3.Cross(dz, hand.right * side));
            fo.localScale = new Vector3(1, 1, len / ForeLen);
        }
        // 相对待机姿势：屈伸 ±70°、桡尺侧偏 ±30°、旋前旋后 ±90°；多出来的部分交给刀在指间转
        // 以前直接拿欧拉角相减：350° 和 -10° 其实是同一个角度，却算成差了 360°，于是手腕被夹到极限、刀反向猛转一整圈。
        // 现在在四元数里求相对转动，每个分量换算到 (-180°, 180°] 再限幅。
        static bool wristQuat;
        public static Vector3 WristRange = new Vector3(60, 25, 70);   // 收紧：以前旋前旋后 ±90° 加上刀在手里转，看起来像手腕转了一整圈
        public static Vector3 WristDelta(Vector3 idle, Vector3 want)
        {
            var e = (Quaternion.Inverse(Quaternion.Euler(idle)) * Quaternion.Euler(want)).eulerAngles;
            return new Vector3(Mathf.DeltaAngle(0, e.x), Mathf.DeltaAngle(0, e.y), Mathf.DeltaAngle(0, e.z));
        }
        // 关键帧是按「待机角 + 偏移」写的连续欧拉角（Spin 会故意加 -360° 让刀转一圈）。
        // 每个轴：在范围内手腕照做；超出范围后手腕随剩余转角平滑回到原位，剩下的全交给刀在指间转——
        // 刀转满一整圈时手腕正好回到待机，动画结束不会再突然弹回 70°。函数连续，不会一帧翻面。
        static float WristAxis(float d, float range)
        {
            float s = Mathf.Sign(d), a = Mathf.Abs(d);
            a -= 360 * Mathf.Floor(a / 360);
            return s * (a <= range ? a : range * Mathf.Max(0, 360 - a) / (360 - range));
        }
        public static float[] wristTwistPrev = { 0, 0 };   // （保留给实验室检查用）
        static Quaternion WristLimit(Vector3 idle, Vector3 want, out Quaternion spin, int side = 1)
        {
            var d = want - idle;
            if (wristQuat)
            {
                // 长刀竖着拿：待机姿势的欧拉角离万向锁很近，按分量相减会让手腕一帧甩几十度；改成在待机手的局部坐标里算偏转（刀在手里不转圈，整圈翻转本来就丢掉）
                var qi = Quaternion.Euler(idle); var dq = (Quaternion.Inverse(qi) * Quaternion.Euler(want)).eulerAngles;
                dq = new Vector3(Mathf.DeltaAngle(0, dq.x), Mathf.DeltaAngle(0, dq.y), Mathf.DeltaAngle(0, dq.z));
                var cq = new Vector3(WristAxis(dq.x, WristRange.x), WristAxis(dq.y, WristRange.y), WristAxis(dq.z, WristRange.z));
                var qcq = qi * Quaternion.Euler(cq);
                spin = Quaternion.Inverse(qcq) * Quaternion.Euler(want);
                return qcq;
            }
            var c = new Vector3(WristAxis(d.x, WristRange.x), WristAxis(d.y, WristRange.y), WristAxis(d.z, WristRange.z));
            var qc = Quaternion.Euler(idle + c);
            spin = Quaternion.Inverse(qc) * Quaternion.Euler(want);
            return qc;
        }
        static void ApplyKnifeSpin(KnifeParts kp, Vector3 basePos, Quaternion baseRot, Quaternion spin, bool skip)
        {
            if (kp == null || skip) return;
            // 绕握持点（刀柄中段）转：刀在指间翻转，手指保持握拳
            kp.transform.localRotation = spin * baseRot;
            kp.transform.localPosition = spin * basePos;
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
            var swayT = new Vector2(Mathf.Clamp(-mouseDelta.x * 0.006f, -0.03f, 0.03f), Mathf.Clamp(-mouseDelta.y * 0.006f, -0.03f, 0.03f)) * cfSway;
            sway = Vector2.Lerp(sway, swayT, Mathf.Clamp01(dt * 10));
            m.rp += new Vector3(Mathf.Sin(bob) * 0.014f, -Mathf.Abs(Mathf.Cos(bob)) * 0.012f, 0) * bobAmt * cfSway + new Vector3(sway.x, sway.y, 0);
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
        // 参考视频里各把刀的检视时长
        public static float KnifeInspectDur(int id) { switch (id) { case 1: return 5.0f; case 8: return 4.4f; case 4: return 2.8f; case 5: return 3.0f; default: return 2.6f; } }
        bool StartInspect()
        {
            if ((slot == 2 && !GunSlot) || !Alive) return false;   // PVP 的 2 号位是手枪，也能检视
            if (drawT < drawDur) return false;
            if (slot == 1 && swingDur > 0 && swingT < swingDur) return false;
            if (slot != 1 && (reloadT > 0 || ads)) return false;
            if (inspectT > 0) return true;    // 已经在检视
            inspectDur = slot == 1 ? KnifeInspectDur(MyKnife.id) : 3.0f; inspectT = inspectDur; lastInspectStep = 0; lastReloadStep = 0;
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
                holder.localPosition = new Vector3(0.15f * v.gunSide, -0.25f, 0.34f);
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
