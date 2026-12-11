// 裂隙小队 · PVP 客户端：当前武器 / 弹药 / 换枪、散布与固定弹道、受击判定框、投掷物与场地物件、
// 闪光致盲、观战、远处脚步声、击杀信息。
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    // 玩家身上的受击判定框（zone：0 头 1 身体 2 腿）
    public class PlayerPart : MonoBehaviour { public int pid, zone; }

    public partial class Game
    {
        public bool Pvp { get { return latest != null && latest.pv != null; } }
        public PvpMode PvpModeNow { get { return Pvp ? (PvpMode)latest.pv.mode : PvpMode.None; } }
        public WeaponDef CurWeapon
        {
            get
            {
                if (!Pvp || me == null) return null;
                return slot == 0 ? GameData.Weapon(me.wP) : slot == 2 ? GameData.Weapon(me.wS) : null;
            }
        }
        public GunDef CurGun
        {
            get
            {
                if (Pvp) { var w = CurWeapon; return w != null ? w.gun : null; }
                return cid >= 0 ? GameData.Chars[cid].gun : null;
            }
        }
        bool GunSlot { get { return Pvp ? (slot == 0 || slot == 2) && CurWeapon != null : slot == 0; } }
        bool PumpReloading { get { return pumpStage > 0; } }
        Color PvpTracerColor { get { return GameData.Hex(0xffe0a0); } }

        int burstLeft; float burstT; int sprayN;
        public bool buyOpen;
        int pumpStage; bool pumpFirst, pumpStartEmpty; float pumpCycleStart;
        bool pvpAmmoFresh; int rigWid = -2; readonly int[] savedAmmo = new int[2]; readonly int[] savedWid = { -1, -1 };
        int lastWP = -1, lastWS = -1;
        public float pvpBlind, pvpBlindMax;
        int spectateIdx; float pvpCleanT;
        readonly Dictionary<int, Transform> pvpObjViews = new Dictionary<int, Transform>();
        readonly Dictionary<int, byte> pvpObjKinds = new Dictionary<int, byte>();
        readonly List<Obstacle> pvpMoveObs = new List<Obstacle>();
        readonly Dictionary<int, int> remoteWid = new Dictionary<int, int>();
        readonly Dictionary<int, float> remoteStep = new Dictionary<int, float>();
        readonly Dictionary<int, Vector3> remoteLast = new Dictionary<int, Vector3>();
        public class KillLine { public string killer, victim, weapon; public bool head, mine, meDied; public Color kc, vc; public float t; }
        public readonly List<KillLine> killFeed = new List<KillLine>();
        public class MoneyPop { public int v; public string why; public float t; }
        public readonly List<MoneyPop> moneyPops = new List<MoneyPop>();
        public readonly List<PlayerState> revealedEnemies = new List<PlayerState>();
        bool pvpClientActive;

        List<Obstacle> MoveObs { get { return Pvp && pvpMoveObs.Count > 0 ? pvpMoveObs : map.obs; } }

        public bool IsEnemy(int pid)
        {
            if (!Pvp || me == null) return false;
            if (PvpModeNow == PvpMode.FFA) return pid != myId;
            var p = latest.Player(pid);
            return p != null && p.team != me.team && p.team > 0;
        }
        public bool IsMate(PlayerState p) { return Pvp && me != null && p != null && p.id != myId && PvpModeNow != PvpMode.FFA && p.team == me.team && p.team > 0; }

        Stats PvpLocalStats() { var s = new Stats(); s.maxHp = 100; s.jumps = 1; return s; }

        // ---------------- 每帧 ----------------
        void TickPvpClient(float dt)
        {
            pvpClientActive = true;
            if (me == null) return;
            if (cid != me.c && me.c >= 0) { cid = me.c; rigWid = -2; }
            // 买了新主武器 → 自动切过去；主武器没了 → 切手枪
            if (me.wP != lastWP) { if (me.wP >= 0 && lastWP != me.wP && slot != 1) { if (slot != 0) SwitchSlot(0); rigWid = -2; } lastWP = me.wP; }
            if (me.wS != lastWS) { lastWS = me.wS; if (slot == 2) rigWid = -2; }
            if (slot == 0 && me.wP < 0 && wantSlot < 0) SwitchSlot(me.wS >= 0 ? 2 : 1);
            if (slot == 2 && me.wS < 0 && wantSlot < 0) SwitchSlot(me.wP >= 0 ? 0 : 1);
            // 枪模跟当前武器走
            var w = CurWeapon;
            if (w != null && (rig == null || rig.wid != w.id || rigWid == -2)) BuildPvpRig(w);
            // 连发
            if (burstLeft > 0)
            {
                burstT -= dt;
                if (burstT <= 0 && Alive && ammo > 0 && w != null && reloadT <= 0)
                {
                    burstLeft--; burstT = w.burstGap; ammo--; lastShotT = Time.time;
                    FireShot(GameData.Chars[cid]);
                    if (ammo <= 0) { burstLeft = 0; StartReload(); }
                }
                else if (ammo <= 0 || w == null) burstLeft = 0;
            }
            // 霰弹逐发装填
            if (pumpStage > 0)
            {
                if (w == null || w.style != WStyle.Pump || !Alive || lastShotT >= pumpCycleStart) { pumpStage = 0; reloadT = 0; }
                else
                {
                    reloadT -= dt;
                    if (reloadT <= 0)
                    {
                        ammo = Mathf.Min(MagSize(), ammo + 1);
                        Send(new ClientMsg { t = Msg.Reload, wid = w.id });
                        if (ammo >= MagSize())
                        {
                            pumpStage = 0; reloadT = 0;
                            if (pumpStartEmpty && rig != null) rig.pumpT = 1;
                            Sfx.Play("reloadDone", 0.5f);
                        }
                        else { pumpFirst = false; reloadT = reloadDur = w.reload * TempoMul; lastReloadStep = 0; pumpCycleStart = Time.time; }
                    }
                }
            }
            if (pvpBlind > 0) pvpBlind = Mathf.Max(0, pvpBlind - dt);
            for (int i = killFeed.Count - 1; i >= 0; i--) { killFeed[i].t -= dt; if (killFeed[i].t <= 0) killFeed.RemoveAt(i); }
            for (int i = moneyPops.Count - 1; i >= 0; i--) { moneyPops[i].t -= dt; if (moneyPops[i].t <= 0) moneyPops.RemoveAt(i); }
            if (me.dead && buyOpen) { buyOpen = false; Lock(); }
            if (me.dead && Binds.Down(Act.Fire) && locked) spectateIdx++;
            AnimatePvpObjs(dt);
        }
        float TempoMul { get { return me != null && me.st2 > 0 ? 0.6f : 1; } }

        void BuildPvpRig(WeaponDef w)
        {
            // 新回合重建枪模时不能把上一回合剩的子弹存回去（否则同一把枪开局就是空弹夹 / 半弹夹）
            if (rig != null && rig.wid >= 0 && !pvpAmmoFresh) SaveRigAmmo();
            pvpAmmoFresh = false;
            if (viewModel != null) Destroy(viewModel.gameObject);
            rig = Models.PvpViewModel(w.id, cid);
            viewModel = rig.transform; muzzle = rig.muzzle; flash = rig.flash;
            viewModel.SetParent(cam.transform, false);
            viewModel.localPosition = VM_HIP; viewModel.localScale = Vector3.one * VM_SCALE;
            int s = w.pistol ? 1 : 0;
            ammo = savedWid[s] == w.id ? savedAmmo[s] : w.mag;
            reloadT = 0; pumpStage = 0; burstLeft = 0; inspectT = 0; rigDirty = false; lastReloadStep = 0;
            drawT = 0; drawDur = (w.pistol ? 0.4f : w.style == WStyle.Awp || w.style == WStyle.Lmg ? 0.85f : 0.6f) * TempoMul;
            Sfx.gunCtx = Sfx.GunSound(w.kind);
            Sfx.Play(w.pistol ? "slideRel" : "bolt", 0.5f);
            rigWid = w.id;
        }
        void SaveRigAmmo()
        {
            if (rig == null || rig.wid < 0) return;
            var w = GameData.Weapon(rig.wid); if (w == null) return;
            int s = w.pistol ? 1 : 0; savedAmmo[s] = ammo; savedWid[s] = rig.wid;
        }

        void OnPvpBuyPhase()
        {
            savedWid[0] = savedWid[1] = -1; rigWid = -2; pumpStage = 0; reloadT = 0; burstLeft = 0; sprayN = 0; pvpAmmoFresh = true;
            pvpBlind = 0; buyOpen = false;
            if (me != null) { lastWP = me.wP; lastWS = me.wS; SwitchSlot(me.wP >= 0 ? 0 : 2); }
            // SwitchSlot 里会把当前枪的子弹存一次，所以清空记录必须放在它之后（否则上一回合剩的子弹会被带进新回合）
            savedWid[0] = savedWid[1] = -1; pvpAmmoFresh = true; rigWid = -2;
            Sfx.Play("roundStart", 0.8f);
        }

        void ClearPvpClient()
        {
            if (!pvpClientActive) return;
            pvpClientActive = false;
            foreach (var t in pvpObjViews.Values) if (t != null) Destroy(t.gameObject);
            pvpObjViews.Clear(); pvpObjKinds.Clear(); pvpMoveObs.Clear(); remoteWid.Clear();
            buyOpen = false; pvpBlind = 0; killFeed.Clear(); moneyPops.Clear(); burstLeft = 0; pumpStage = 0;
            savedWid[0] = savedWid[1] = -1; lastWP = lastWS = -1;
            if (rig != null && rig.wid >= 0 && cid >= 0) SetCharacter(cid);
            rigWid = -2;
        }

        // ---------------- 换弹 ----------------
        void PvpStartReload()
        {
            var w = CurWeapon; if (w == null) return;
            burstLeft = 0; spentShells = Mathf.Max(0, MagSize() - ammo);
            if (rig != null) rig.fxSpawned = false;
            if (w.style == WStyle.Pump)
            {
                pumpStage = 1; pumpFirst = true; pumpStartEmpty = ammo == 0; pumpCycleStart = Time.time;
                reloadT = reloadDur = w.reload * 1.3f * TempoMul; lastReloadStep = 0;
                Sfx.Play("reloadStart", 0.5f);
                return;
            }
            reloadT = reloadDur = w.reload * TempoMul; lastReloadStep = 0;
            Send(new ClientMsg { t = Msg.Reload, wid = w.id });
            Sfx.Play("reloadStart", 0.6f);
        }

        // ---------------- 散布 / 后坐 / 移速 ----------------
        float PvpSpread(WeaponDef w)
        {
            float h = new Vector2(vel.x, vel.z).magnitude;
            float run = GameData.PvpBaseSpeed * w.speed;
            float mv = Mathf.Clamp01((h - run * 0.34f) / (run * 0.66f));
            float air = onGround ? 0 : w.airSpread;
            if (w.style == WStyle.Scout && !onGround && Mathf.Abs(vel.y) < 1.6f) air *= 0.08f;   // 飞鸟：跳到最高点也准
            float s = w.spread + w.moveSpread * mv + air + Mathf.Min(w.sprayMax, w.sprayGrow * sprayN);
            if (w.kind == GunKind.Sniper && !ads) s += w.style == WStyle.Scout ? 0.05f : 0.08f;
            if (w.style == WStyle.Pump) s = w.spread * (ads ? 0.85f : 1) + w.moveSpread * mv + air;
            s *= 1 - 0.25f * crouchK;
            if (ads && w.optic > 0 && w.kind != GunKind.Sniper) s *= w.adsSpread;
            return s;
        }
        void PvpRecoil(WeaponDef w)
        {
            var k = GameData.RecoilKick(w, sprayN);
            float m = (ads && w.optic != 2 ? 0.9f : 1) * (1 - 0.15f * crouchK);   // 带倍镜步枪开镜不减后坐（参考 CS 开镜步枪）
            pitch = Mathf.Clamp(pitch + k.x * m, -1.5f, 1.5f);
            yaw += k.y * m;
            recoilDebt += k.x * m * (w.kind == GunKind.Sniper || w.pistol ? 0.85f : 0.55f);
            recoilYawDebt += k.y * m * 0.4f;
            sprayN++;
        }
        // PVP 移动：Source 引擎式的摩擦 + 加速（CS2 的 sv_friction 5.2 / sv_accelerate 5.5 / stopspeed 80u）。
        // 结果：反向键急停约 75ms 降到 34% 速度以下（这时就能精准射击），只松开按键约 200ms。
        // 空中几乎不能变向（只有很小的空中控制），落地前的速度保持。
        const float PFriction = 5.2f, PAccel = 5.5f, PStopSpeed = 2.1f, PAirAccel = 12f, PAirWish = 0.8f;
        void PvpAccelerate(Vector3 wish, float maxSpeed, float dt)
        {
            var h = new Vector3(vel.x, 0, vel.z);
            if (onGround)
            {
                float sp = h.magnitude;
                if (sp > 0.001f)
                {
                    float drop = Mathf.Max(sp, PStopSpeed) * PFriction * dt;
                    h *= Mathf.Max(0, sp - drop) / sp;
                }
            }
            if (wish.sqrMagnitude > 0.001f)
            {
                wish.y = 0; wish.Normalize();
                float wishSpd = onGround ? maxSpeed : Mathf.Min(maxSpeed, PAirWish);
                float cur = Vector3.Dot(h, wish), add = wishSpd - cur;
                if (add > 0) h += wish * Mathf.Min(add, (onGround ? PAccel : PAirAccel) * maxSpeed * dt);
            }
            if (onGround && h.magnitude > maxSpeed * 1.02f) h = h.normalized * Mathf.Lerp(h.magnitude, maxSpeed, Mathf.Clamp01(dt * 10));   // 开镜 / 切枪减速时平滑降到上限
            vel.x = h.x; vel.z = h.z;
        }
        float PvpMoveSpeed()
        {
            var w = CurWeapon;
            float sp = GameData.PvpBaseSpeed * (slot == 1 ? 1.08f : w != null ? w.speed : 1);
            if (ads && w != null && w.kind == GunKind.Sniper) sp *= 0.55f;
            else if (ads) sp *= 0.76f;
            if (Binds.Held(Act.Dash)) sp *= 0.52f;              // 静步走（不发出脚步声）
            if (me != null && me.cd > 0) sp *= 0.6f;           // 被电弧地雷减速
            if (latest != null && latest.ph == Phase.Buy) sp *= 1;
            return sp;
        }
        void PvpClampLocal()
        {
            if (latest == null || me == null || map == null) return;
            if (latest.ph != Phase.Buy || me.team == 0) return;
            var c = Sim.BuyZone(map, me.team);
            pos.x = Mathf.Clamp(pos.x, c.x - 9, c.x + 9); pos.z = Mathf.Clamp(pos.z, c.z - 5, c.z + 5);
        }

        // ---------------- 投掷物 / 技能 ----------------
        static bool Throwable(UtilKind k) { return k == UtilKind.Frag || k == UtilKind.Flash || k == UtilKind.Smoke || k == UtilKind.Molotov || k == UtilKind.Dart; }

        // ---------------- 手持投掷物（参考 CS2 / Valorant）----------------
        // Q / E 先把投掷物拿到手上（0.4 秒），左键 = 过肩远抛（全力），右键 = 低手近抛（远抛的 1/3），两个一起 = 中等（2/3）；
        // 力度只看「按下的是哪个键」，不看按了多久、也不看松开时的顺序（以前松开左键那一帧右键还按着就会变成近抛 = 肌无力）。
        // 拉环至少 0.28 秒，松开才出手；出手动画 0.3 秒后切回原来的武器。再按一次同一个键收起。
        // 远抛 19 m/s（CS2 约 750 单位/秒）；视线自动抬高 (90-|俯仰|)×10/90 度；继承玩家 1.25 倍水平速度和向上的速度（跑投、跳投更远），
        // 下落中的向下速度不继承（以前落地前扔会被往下拽）。重力 8.1 m/s²，撞墙保留 45% 速度，地面滚动有摩擦。
        public int utilHold = -1; int utilSlot; UtilKind utilKind; float utilT, pinT, throwT = -1; int pinBtn; bool pinReleased; float throwStr;
        Transform utilVM, utilNade;
        const float UtilEquip = 0.4f, PinTime = 0.28f, ThrowAnim = 0.3f, ThrowSpeed = 19f;
        void PvpUseUtil(int which) { PvpUseUtil(which, false); }
        void PvpUseUtil(int which, bool instant)
        {
            if (!Alive || latest == null || latest.ph != Phase.Round || me == null) return;
            var kit = GameData.Kits[Mathf.Clamp(me.c, 0, GameData.Kits.Length - 1)];
            if (which == 0) { if (PvpModeNow == PvpMode.FFA || me.q <= 0) return; }
            else if (!me.eReady) return;
            var kind = which == 0 ? kit.q : kit.e;
            if (Throwable(kind) && !instant)
            {
                if (utilHold == which && throwT < 0) { EndUtilHold(); return; }   // 再按一次：收起
                if (throwT >= 0) return;
                utilHold = which; utilSlot = slot; utilKind = kind; utilT = 0; pinT = 0; pinBtn = 0; pinReleased = false; inspectT = 0; reloadT = 0; ads = false;
                BuildUtilVM(kind); Sfx.Play("draw", 0.5f);
                return;
            }
            if (Throwable(kind)) { utilKind = kind; SendThrow(which, 1); return; }
            var f = cam.transform.forward;
            var eye = pos + Vector3.up * EyeH;
            Send(new ClientMsg { t = Msg.Util, i = which, o = eye, x = f.x, y = f.y, z = f.z });
            if (kind == UtilKind.Dash)
            {
                var d = MoveDir(); if (d.sqrMagnitude < 0.01f) d = Fwd;
                dashDir = d.normalized; dashT = 0.22f; Sfx.Play("dash");
                if (GunSlot) { ammo = MagSize(); reloadT = 0; pumpStage = 0; }
            }
            else if (kind == UtilKind.Tempo) Sfx.Play("skill");
            else { Sfx.Play("whoosh", 0.7f); kick = 1; }
            inspectT = 0;
        }

        void BuildUtilVM(UtilKind kind)
        {
            if (utilVM != null) Destroy(utilVM.gameObject);
            utilVM = new GameObject("utilVM").transform; utilVM.SetParent(cam.transform, false);
            var hand = Models.HandGrip(utilVM, Vector3.zero, 12, me.c);
            utilNade = Models.Nade((int)kind); utilNade.SetParent(hand, false);
            utilNade.localPosition = new Vector3(0.012f, -0.028f, 0.03f); utilNade.localScale = Vector3.one * (kind == UtilKind.Dart ? 0.8f : 1.15f);
            foreach (var r in utilVM.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            AnimateUtil(0);
        }
        void EndUtilHold()
        {
            utilHold = -1; throwT = -1;
            if (utilVM != null) { Destroy(utilVM.gameObject); utilVM = null; }
            drawT = 0;   // 切回武器时重新播放拔枪
        }
        // 在 Game.HandleInput 里调用：手上拿着投掷物时，左右键控制拉环 / 出手，不开枪
        void PvpUtilInput()
        {
            if (utilHold < 0) return;
            if (!Alive || latest == null || latest.ph != Phase.Round || slot != utilSlot) { EndUtilHold(); return; }
            mouseDown = false; triggerPulled = false; ads = false;
            if (throwT >= 0 || utilT < UtilEquip) return;
            bool l = Binds.Held(Act.Fire), r = Binds.Held(Act.Aim);
            if (pinBtn == 0 && (l || r)) { pinBtn = 1; pinT = 0; throwStr = l && r ? 0.5f : l ? 1f : 0f; Sfx.Play("slideRel", 0.5f); }
            if (pinBtn == 1)
            {
                if (l && r) throwStr = 0.5f;          // 拉环过程中两个都按过 = 中等；只会升不会降
                if (!l && !r) pinReleased = true;
                if (pinReleased && pinT >= PinTime) { SendThrow(utilHold, throwStr); throwT = 0; Sfx.Play("whoosh", 0.7f); }
            }
        }
        void SendThrow(int which, float str)
        {
            // 抬高出手角：和 CS 一样，平视时抬 10°，越往上 / 下看抬得越少
            var v = ThrowVelocity(pitch, yaw, str, new Vector3(vel.x, vel.y, vel.z), utilKind == UtilKind.Dart);
            var eye = pos + Vector3.up * EyeH + Right * 0.12f;
            Send(new ClientMsg { t = Msg.Util, i = which, o = eye, x = v.x, y = v.y, z = v.z });
            kick = 0.6f;
        }
        // 出手速度（QA 也用这个）：str 1 = 远抛，0.5 = 中，0 = 近抛
        public static Vector3 ThrowVelocity(float pitchRad, float yawRad, float str, Vector3 playerVel, bool dart = false)
        {
            float pitchDeg = pitchRad * Mathf.Rad2Deg;
            float lift = (90 - Mathf.Abs(pitchDeg)) * 10f / 90f;
            var dir = Quaternion.Euler(-(pitchDeg + lift), yawRad * Mathf.Rad2Deg, 0) * Vector3.forward;
            float k = str >= 0.75f ? 1f : str >= 0.25f ? 2f / 3f : 1f / 3f;
            float spd = (dart ? 30f : ThrowSpeed) * k;
            var inherit = new Vector3(playerVel.x, Mathf.Max(0, playerVel.y), playerVel.z) * 1.25f;
            var v = dir * spd + inherit;
            if (v.magnitude < 1.6f) v = v.normalized * 1.6f;
            return v;
        }
        void AnimateUtil(float dt)
        {
            if (utilVM == null) return;
            utilT += dt; if (pinBtn == 1) pinT += dt;
            if (throwT >= 0) { throwT += dt; if (throwT >= ThrowAnim) { EndUtilHold(); return; } }
            // 姿态：拿出（从下方抬起）→ 持握 → 拉环（过肩向后举 / 低手向下沉）→ 出手（向前甩出，手里的弹消失）
            float eq = Ease(0, UtilEquip, utilT);
            var idleP = new Vector3(0.2f, -0.24f, 0.34f); var idleR = new Vector3(-8, -12, 4);
            var p = Vector3.Lerp(idleP + new Vector3(0.05f, -0.25f, -0.05f), idleP, eq);
            var r = Vector3.Lerp(idleR + new Vector3(40, 0, 0), idleR, eq);
            if (pinBtn == 1)
            {
                float k = Ease(0, PinTime, pinT);
                bool under = throwStr < 0.25f;
                var cockP = under ? new Vector3(0.16f, -0.36f, 0.28f) : new Vector3(0.26f, -0.12f, 0.12f);
                var cockR = under ? new Vector3(30, -5, 10) : new Vector3(-35, -25, 20);
                p = Vector3.Lerp(p, cockP, k); r = Vector3.Lerp(r, cockR, k);
            }
            if (throwT >= 0)
            {
                float k = Ease(0, 0.12f, throwT), back = Ease(0.15f, ThrowAnim, throwT);
                bool under = throwStr < 0.25f;
                var relP = under ? new Vector3(0.08f, -0.18f, 0.55f) : new Vector3(0.02f, -0.2f, 0.6f);
                var relR = under ? new Vector3(-40, 0, 0) : new Vector3(60, 10, -10);
                p = Vector3.Lerp(p, relP, k) + new Vector3(0, -0.3f, 0) * back; r = Vector3.Lerp(r, relR, k);
                if (utilNade != null) utilNade.gameObject.SetActive(throwT < 0.06f);
            }
            float bobK = Mathf.Sin(bob) * 0.01f;
            utilVM.localPosition = p + new Vector3(sway.x, sway.y + bobK, 0);
            utilVM.localRotation = Quaternion.Euler(r);
        }

        // ---------------- 菜单输入 ----------------
        bool CanBuyNow { get { return Pvp && me != null && !me.dead && me.team > 0 && (latest.ph == Phase.Buy || (PvpModeNow == PvpMode.FFA && latest.ph == Phase.Round)); } }
        void PvpMenuInput()
        {
            if (Binds.Down(Act.Buy) && !pauseOpen)
            {
                if (buyOpen) { buyOpen = false; Lock(); }
                else if (CanBuyNow) { buyOpen = true; Unlock(); Sfx.Play("uiClick"); }
            }
            if (buyOpen && (!CanBuyNow || Input.GetKeyDown(KeyCode.Escape))) { buyOpen = false; Lock(); }
            if (Input.GetKeyDown(KeyCode.F9) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) ToggleHitboxDebug();
        }
        int PvpScrollSlot(float wh)
        {
            var order = new List<int>();
            if (me != null && me.wP >= 0) order.Add(0);
            if (me != null && me.wS >= 0) order.Add(2);
            order.Add(1);
            int i = order.IndexOf(slot); if (i < 0) i = 0;
            i = (i + (wh < 0 ? 1 : -1) + order.Count) % order.Count;
            return order[i];
        }

        void PvpMeleeTargets(MeleeAtk a, Vector3 eye, Vector3 fh, Vector3 fw, float cone, List<HitInfo> hits)
        {
            float best = 999; PlayerState bp = null;
            foreach (var p in latest.players)
            {
                if (p.id == myId || p.dead || !IsEnemy(p.id)) continue;
                PlayerView v; var c = new Vector3(p.x, p.y + 1.0f, p.z);
                if (playerObjs.TryGetValue(p.id, out v)) c = v.transform.position + Vector3.up * 1.0f;
                var to = c - eye; var th = new Vector3(to.x, 0, to.z);
                float dist = th.magnitude - 0.35f;
                if (dist > a.reach + 0.3f || Mathf.Abs(to.y) > 1.8f) continue;
                if (th.magnitude > 0.6f && Vector3.Angle(fh, th) > cone) continue;
                if (map != null && GameData.SegBlocked(eye.x, eye.z, c.x, c.z, MoveObs)) continue;
                if (dist < best) { best = dist; bp = p; }
            }
            if (bp == null) return;
            hits.Add(new HitInfo { e = bp.id, b = 1, d = best });
            Effects.EnemyHit(new Vector3(bp.x, bp.y + 1.2f, bp.z), fh, GameData.Hex(0xff3a3a), false);
            Sfx.Play("knifeHit", 0.8f);
            hitmarkerT = 0.25f; hitmarkerHead = false; hitPop = 1;
        }

        // ---------------- 观战 ----------------
        PlayerState PvpSpectateTarget()
        {
            var list = latest.players.Where(p => !p.dead && p.id != myId && p.team > 0 && (me.team == 0 || PvpModeNow == PvpMode.FFA || p.team == me.team)).ToList();
            if (list.Count == 0) list = latest.players.Where(p => !p.dead && p.id != myId && p.team > 0).ToList();
            if (list.Count == 0) return null;
            return list[((spectateIdx % list.Count) + list.Count) % list.Count];
        }

        // ---------------- 远端玩家 ----------------
        void AddHitboxes(PlayerView v, int pid)
        {
            outlineState.Remove(pid);
            System.Action<Transform, Vector3, Vector3, int, bool> add = (par, c, size, zone, sphere) =>
            {
                var go = new GameObject("hit" + zone); go.transform.SetParent(par, false); go.transform.localPosition = c;
                if (sphere) go.AddComponent<SphereCollider>().radius = size.x; else go.AddComponent<BoxCollider>().size = size;
                var pp = go.AddComponent<PlayerPart>(); pp.pid = pid; pp.zone = zone;
            };
            // 和模型对齐：头跟着头的俯仰转；躯干从骨盆到脖子（含肩）；两条腿各一个盒子挂在腿骨上，蹲下时跟着弯
            var root = v.inner != null ? v.inner : v.transform;
            if (v.hitCustom)
            {
                add(v.head, v.hitHead, new Vector3(v.hitHeadR, 0, 0), 0, true);
                add(root, v.hitTorsoC, v.hitTorsoS, 1, false);
                add(v.legL, v.hitLegC, v.hitLegS, 2, false); add(v.legR, v.hitLegC, v.hitLegS, 2, false);
                add(v.aim, new Vector3(0.1f * v.gunSide, -0.2f, 0.2f), new Vector3(0.5f, 0.2f, 0.34f), 1, false);
                if (showHitboxes) DebugHitboxes(v);
                return;
            }
            if (v.head != null) add(v.head, new Vector3(0, 0.015f, 0.02f), new Vector3(0.165f, 0, 0), 0, true);
            add(root, new Vector3(0, 1.28f, 0), new Vector3(0.62f, 0.76f, 0.4f), 1, false);
            if (v.legL != null && v.legR != null && v.legL != v.legR)
            {
                add(v.legL, new Vector3(0, -0.45f, 0.02f), new Vector3(0.22f, 0.94f, 0.28f), 2, false);
                add(v.legR, new Vector3(0, -0.45f, 0.02f), new Vector3(0.22f, 0.94f, 0.28f), 2, false);
            }
            else add(root, new Vector3(0, 0.47f, 0), new Vector3(0.44f, 0.92f, 0.3f), 2, false);
            // 手臂（持枪的前臂）算身体伤害，和 CS 一样
            if (v.aim != null) add(v.aim, new Vector3(0, -0.12f, 0.16f), new Vector3(0.6f, 0.2f, 0.34f), 1, false);
            if (showHitboxes) DebugHitboxes(v);
        }
        // 敌人描边：反向外壳描边，和普通模型一样做深度测试——被墙挡住就看不到（不是透视）。
        // 敌人红色（死斗里所有人都是敌人），队友不描边（头顶有蓝色名字）。
        public bool outlineDirty;
        Dictionary<int, int> outlineState = new Dictionary<int, int>();
        static Material outlineEnemy;
        void UpdateOutlines()
        {
            if (!Pvp) return;
            if (outlineEnemy == null)
            {
                var sh = Resources.Load<Shader>("Shaders/RiftOutline");
                if (sh == null) return;
                outlineEnemy = new Material(sh); outlineEnemy.SetColor("_Color", new Color(1f, 0.16f, 0.1f, 1)); outlineEnemy.SetFloat("_Width", 3.2f);
            }
            bool on = Binds.EnemyOutline;
            foreach (var kv in playerObjs)
            {
                int want = on && kv.Key != myId && IsEnemy(kv.Key) ? 1 : 0;
                int cur; if (!outlineDirty && outlineState.TryGetValue(kv.Key, out cur) && cur == want) continue;
                outlineState[kv.Key] = want;
                SetOutline(kv.Value, want == 1 ? outlineEnemy : null);
                SetBodyLight(kv.Value, kv.Key != myId);
            }
            outlineDirty = false;
        }
        // 角色补光：每个其他玩家身上挂一盏很小的点光，让模型在阴影里、掩体后面也比背景亮一档，站着不动也认得出轮廓
        const int BodyLayer = 9;
        static void SetBodyLight(PlayerView v, bool on)
        {
            var t = v.transform.Find("bodyLight");
            if (!on) { if (t != null) Object.Destroy(t.gameObject); return; }
            if (t != null) return;
            // 只照亮角色自己（第 9 层），不照到墙和地面——否则掩体后面的人会被光暴露位置
            foreach (var tr in v.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = BodyLayer;
            var g = new GameObject("bodyLight"); g.transform.SetParent(v.transform, false); g.transform.localPosition = new Vector3(0, 1.3f, 0.9f);
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 2.6f; l.intensity = 1.1f; l.color = new Color(1f, 0.96f, 0.9f); l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel; l.cullingMask = 1 << BodyLayer;
        }
        static void SetOutline(PlayerView v, Material m)
        {
            foreach (var r in v.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && (!(r is MeshRenderer) || r.name == "dbg" || r.GetComponent<MeshFilter>() == null)) continue;
                var mats = r.sharedMaterials;
                if (mats.Length == 0 || Mats.IsFx(mats[0])) continue;
                var keep = new List<Material>();
                foreach (var x in mats) if (x != null && x.shader != null && x.shader.name != "RiftSquad/Outline") keep.Add(x);
                if (m != null) keep.Add(m);
                r.sharedMaterials = keep.ToArray();
            }
        }

        // 调试：Ctrl+F9 显示所有玩家的命中盒（半透明）
        public static bool showHitboxes;
        void DebugHitboxes(PlayerView v)
        {
            foreach (var pp in v.GetComponentsInChildren<PlayerPart>(true))
            {
                if (pp.transform.Find("dbg") != null) continue;
                var sc = pp.GetComponent<SphereCollider>(); var bc = pp.GetComponent<BoxCollider>();
                var go = GameObject.CreatePrimitive(sc != null ? PrimitiveType.Sphere : PrimitiveType.Cube); go.name = "dbg";
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(pp.transform, false);
                go.transform.localScale = sc != null ? Vector3.one * sc.radius * 2 : bc.size;
                go.GetComponent<Renderer>().sharedMaterial = Mats.Glow(pp.zone == 0 ? new Color(1, 0.2f, 0.2f) : pp.zone == 1 ? new Color(1, 0.8f, 0.2f) : new Color(0.2f, 0.8f, 1), 0.35f);
            }
        }
        void ToggleHitboxDebug()
        {
            showHitboxes = !showHitboxes;
            foreach (var v in playerObjs.Values)
            {
                if (showHitboxes) DebugHitboxes(v);
                else foreach (var pp in v.GetComponentsInChildren<PlayerPart>(true)) { var d = pp.transform.Find("dbg"); if (d != null) Destroy(d.gameObject); }
            }
        }

        void PvpRemoteExtras(PlayerView v, PlayerState pb, float dt)
        {
            int wid = pb.slot == 0 ? pb.wP : pb.slot == 2 ? pb.wS : -1;
            int cur; remoteWid.TryGetValue(pb.id, out cur);
            if (!remoteWid.ContainsKey(pb.id)) cur = -99;
            if (v.gunModel != null && wid >= 0 && cur != wid)
            {
                foreach (Transform ch in v.gunModel) Destroy(ch.gameObject);
                var w = GameData.Weapon(wid);
                var vm = Models.PvpViewModel(wid, pb.c, false);
                vm.transform.SetParent(v.gunModel, false);
                vm.transform.localPosition = new Vector3(0, 0.02f, w.pistol ? 0.08f : -0.02f);
                vm.transform.localScale = Vector3.one * (w.pistol ? 1.0f : 0.82f);
                Models.SetHDGrips(v, vm, w.pistol ? 1.0f : 0.82f);
                foreach (var r in vm.GetComponentsInChildren<Renderer>(true)) if (!Mats.IsFx(r.sharedMaterial)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }
                Destroy(vm);   // 只要模型，不要 GunRig 组件
                remoteWid[pb.id] = wid;
            }
            if (v.gunModel != null) v.gunModel.gameObject.SetActive(pb.slot != 1 && wid >= 0);
            foreach (var pp in v.GetComponentsInChildren<PlayerPart>(true)) { var c = pp.GetComponent<Collider>(); if (c != null) c.enabled = !pb.dead; }
            // 脚步声：跑动才有声音，静步走（< 4.5 m/s）听不见
            Vector3 last; var now = v.transform.position;
            if (!remoteLast.TryGetValue(pb.id, out last)) last = now;
            remoteLast[pb.id] = now;
            float sp = new Vector2(now.x - last.x, now.z - last.z).magnitude / Mathf.Max(0.001f, dt);
            float st; remoteStep.TryGetValue(pb.id, out st);
            st -= dt;
            if (!pb.dead && sp > 4.5f && sp < 20 && Mathf.Abs(pb.y - Mathf.Round(pb.y * 2) / 2) < 0.5f && st <= 0)
            {
                st = 0.34f;
                PlayAtWorld("step", now, 32, 0.9f);
            }
            remoteStep[pb.id] = st;
        }

        // 带距离衰减 + 左右声道的世界音效
        void PlayAtWorld(string name, Vector3 at, float range, float vol)
        {
            float d = Vector3.Distance(at, pos);
            if (d > range) return;
            float v = vol * Mathf.Pow(1 - d / range, 1.4f);
            var lr = cam != null ? cam.transform.InverseTransformPoint(at) : Vector3.zero;
            float pan = lr.sqrMagnitude > 0.01f ? Mathf.Clamp(lr.x / Mathf.Max(1, lr.magnitude), -1, 1) * 0.8f : 0;
            Sfx.PlayPan(name, v, pan);
        }

        // ---------------- 快照 ----------------
        void OnPvpSnap(Snapshot s)
        {
            var pv = s.pv;
            var seen = new HashSet<int>();
            pvpMoveObs.Clear();
            if (map != null) pvpMoveObs.AddRange(map.obs);
            foreach (var o in pv.objs)
            {
                seen.Add(o.id);
                Transform t;
                if (!pvpObjViews.TryGetValue(o.id, out t) || t == null) { t = BuildPvpObj(o); pvpObjViews[o.id] = t; pvpObjKinds[o.id] = o.kind; }
                if (o.kind == 3)
                {
                    bool ax = o.a < 45;
                    pvpMoveObs.Add(new Obstacle { kind = "ewall", x = o.x, z = o.z, w = ax ? 4.2f : 0.45f, d = ax ? 0.45f : 4.2f, h = 2.8f });
                }
                var po = t.GetComponent<PvpObjView>(); if (po != null) po.data = o;
            }
            foreach (var id in pvpObjViews.Keys.ToList())
                if (!seen.Contains(id)) { var t = pvpObjViews[id]; if (t != null) Destroy(t.gameObject); pvpObjViews.Remove(id); pvpObjKinds.Remove(id); }
            revealedEnemies.Clear();
            foreach (var p in s.players) if (p.revealed && !p.dead && IsEnemy(p.id)) revealedEnemies.Add(p);
        }

        Transform BuildPvpObj(PvpObj o)
        {
            var t = new GameObject("pvpObj" + o.kind).transform;
            t.position = new Vector3(o.x, o.y, o.z);
            var v = t.gameObject.AddComponent<PvpObjView>(); v.data = o;
            Color tc = GameData.TeamColors[Mathf.Clamp(o.team, 0, 2)];
            switch (o.kind)
            {
                case 1:   // 烟雾：一圈大面片 + 持续冒出的烟团
                    {
                        var m = Mats.Particle(Tex.Smoke(), false, "pvpSmoke"); m.color = new Color(0.62f, 0.66f, 0.72f, 0.92f);
                        v.puffs = new List<Transform>();
                        var rng = new System.Random(o.id);
                        for (int i = 0; i < 26; i++)
                        {
                            float a = (float)rng.NextDouble() * Mathf.PI * 2, r = (float)rng.NextDouble() * 3.6f;
                            var q = Models.Mesh(t, MeshGen.Quad(), new Vector3(Mathf.Cos(a) * r, 0.6f + (float)rng.NextDouble() * 2.6f, Mathf.Sin(a) * r), m);
                            float sz = 3.2f + (float)rng.NextDouble() * 2.2f; q.localScale = Vector3.one * sz;
                            v.puffs.Add(q);
                        }
                        Sfx.Play("smokePop", Mathf.Clamp(1 - Vector3.Distance(t.position, pos) / 50, 0.1f, 0.8f));
                        break;
                    }
                case 2:   // 火区
                    {
                        var disc = Models.Mesh(t, MeshGen.Prism(16, 3.2f, 0.04f), new Vector3(0, 0.03f, 0), Mats.Glow(GameData.Hex(0xff6a1a), 0.55f));
                        disc.name = "fireDisc";
                        var lg = new GameObject("fireLight").AddComponent<Light>(); lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0, 1.2f, 0);
                        lg.type = LightType.Point; lg.color = GameData.Hex(0xff8a3a); lg.range = 9; lg.intensity = 3; lg.shadows = LightShadows.None; v.light = lg;
                        Sfx.Play("fireIgnite", Mathf.Clamp(1 - Vector3.Distance(t.position, pos) / 50, 0.1f, 0.9f));
                        break;
                    }
                case 3:   // 能量护墙（带碰撞体，子弹打不穿）
                    {
                        bool ax = o.a < 45;
                        var m = Mats.Glow(Color.Lerp(tc, GameData.Hex(0x7af0ff), 0.4f), 0.4f, false);
                        var wall = Models.Box(t, ax ? 4.2f : 0.45f, 2.8f, ax ? 0.45f : 4.2f, 0, 1.4f, 0, m, true);
                        wall.name = "ewall";
                        var edge = Mats.Glow(Color.Lerp(tc, Color.white, 0.4f), 1, true, 3);
                        Models.Box(t, ax ? 4.25f : 0.5f, 0.06f, ax ? 0.5f : 4.25f, 0, 2.8f, 0, edge);
                        Models.Box(t, ax ? 4.25f : 0.5f, 0.06f, ax ? 0.5f : 4.25f, 0, 0.03f, 0, edge);
                        for (int i = 0; i < 5; i++) Models.Box(t, ax ? 0.04f : 0.5f, 2.8f, ax ? 0.5f : 0.04f, ax ? -2 + i : 0, 1.4f, ax ? 0 : -2 + i, edge);
                        Sfx.Play("wallUp", Mathf.Clamp(1 - Vector3.Distance(t.position, pos) / 50, 0.15f, 0.9f));
                        break;
                    }
                case 4:   // 电弧地雷
                    {
                        Models.Cyl(t, 0.22f, 0.08f, 0, 0.04f, 0, Mats.Lit(GameData.Hex(0x2a2e38), Color.black, 0, 0.6f, 0.5f));
                        var core = Models.Sph(t, 0.07f, 0, 0.1f, 0, Mats.Glow(GameData.Hex(0x7af0ff), 1, false, 3)); core.name = "core";
                        Models.Ring(t, 0.24f, 0.02f, new Vector3(0, 0.09f, 0), Mats.Glow(tc, 1, true, 2.5f), 16);
                        Sfx.Play("mineArm", Mathf.Clamp(1 - Vector3.Distance(t.position, pos) / 30, 0.05f, 0.7f));
                        break;
                    }
                case 5:   // 侦察箭
                    {
                        var shaft = Models.CylZ(t, 0.015f, 0.5f, 0, 0, 0, Mats.Lit(GameData.Hex(0x30343c), Color.black, 0, 0.6f, 0.5f)); shaft.localRotation = Quaternion.Euler(-60, 0, 0);
                        Models.Sph(t, 0.07f, 0, 0.2f, 0, Mats.Glow(GameData.Hex(0x5ad8ff), 1, true, 3));
                        Sfx.Play("dartPing", Mathf.Clamp(1 - Vector3.Distance(t.position, pos) / 60, 0.15f, 0.8f));
                        break;
                    }
            }
            return t;
        }

        void AnimatePvpObjs(float dt)
        {
            foreach (var kv in pvpObjViews)
            {
                var t = kv.Value; if (t == null) continue;
                var v = t.GetComponent<PvpObjView>(); if (v == null) continue;
                var o = v.data; v.age += dt;
                switch (o.kind)
                {
                    case 1:
                        {
                            float grow = Mathf.Clamp01(v.age / 1.2f), fade = Mathf.Clamp01(o.t / 2f);
                            var camT = cam.transform;
                            for (int i = 0; i < v.puffs.Count; i++)
                            {
                                var q = v.puffs[i];
                                q.rotation = Quaternion.LookRotation(q.position - camT.position) * Quaternion.Euler(0, 0, i * 37 + v.age * (i % 2 == 0 ? 6 : -6));
                                float sz = (3.2f + (i % 5) * 0.45f) * (0.3f + 0.7f * grow) * (0.85f + 0.15f * fade);
                                q.localScale = Vector3.one * sz;
                            }
                            if (v.puffs.Count > 0) { var m = v.puffs[0].GetComponent<Renderer>().sharedMaterial; m.color = new Color(0.62f, 0.66f, 0.72f, 0.92f); }
                            if (fade < 1) foreach (var q in v.puffs) q.localScale *= fade;
                            if (Random.value < dt * 10) PFX.Emit(PFX.Smoke, t.position + new Vector3(Random.Range(-3f, 3f), Random.Range(0.3f, 2.5f), Random.Range(-3f, 3f)), Vector3.up * 0.3f, 2.2f, 2.5f, new Color(0.6f, 0.64f, 0.7f, 0.35f * fade), Random.value * 6);
                            break;
                        }
                    case 2:
                        if (v.light != null) v.light.intensity = 2.5f + Mathf.PerlinNoise(Time.time * 8, o.id) * 2.5f;
                        for (int i = 0; i < 3; i++) if (Random.value < dt * 30)
                            {
                                float a = Random.value * Mathf.PI * 2, r = Mathf.Sqrt(Random.value) * 3f;
                                PFX.Emit(PFX.Sparks, t.position + new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r), Vector3.up * Random.Range(1.5f, 3.5f), Random.Range(0.25f, 0.5f), Random.Range(0.35f, 0.7f), new Color(3, 1.2f, 0.3f, 1));
                            }
                        if (Random.value < dt * 4) PFX.Emit(PFX.Smoke, t.position + new Vector3(Random.Range(-2f, 2f), 1, Random.Range(-2f, 2f)), Vector3.up * 1.2f, 1.2f, 1.8f, new Color(0.15f, 0.12f, 0.1f, 0.4f), 0);
                        break;
                    case 4:
                        {
                            var core = t.Find("core");
                            if (core != null) core.gameObject.SetActive(o.t < 0.5f ? Mathf.Repeat(Time.time, 1) < 0.15f : Mathf.Repeat(Time.time * 2, 1) < 0.5f);
                            break;
                        }
                    case 5:
                        t.localScale = Vector3.one * (1 + 0.15f * Mathf.Sin(Time.time * 10));
                        break;
                }
            }
        }

        // ---------------- 事件 ----------------
        void PvpShotEvent(Ev e)
        {
            if (e.p == myId || e.pts == null) return;
            var w = GameData.Weapon(e.t);
            PlayerView v; Vector3 from = new Vector3(e.x, e.y, e.z);
            if (playerObjs.TryGetValue(e.p, out v) && v.gunModel != null) from = v.gunModel.position + v.gunModel.forward * 0.6f;
            bool sn = w != null && w.kind == GunKind.Sniper;
            foreach (var end in e.pts) Effects.Tracer(from, end, PvpTracerColor, sn ? 0.05f : 0.022f, sn ? 0.3f : 0.06f);
            Effects.FlashLight(from, GameData.Hex(0xffb060), 6, 2.5f, 0.05f);
            if (w != null) PlayAtWorld(Sfx.PvpGun(w.id), from, w.kind == GunKind.Sniper ? 140 : 100, 0.85f);
        }

        void PvpEvent(Ev e)
        {
            switch (e.k)
            {
                case EvK.PKill:
                    {
                        var k = latest != null ? latest.Player(e.p) : null; var vi = latest != null ? latest.Player(e.e) : null;
                        string wn = e.t == 99 ? "近战刀" : e.t == 100 ? "投掷物" : GameData.Weapon(e.t) != null ? GameData.Weapon(e.t).name : "";
                        killFeed.Add(new KillLine
                        {
                            killer = k != null && e.p != e.e ? k.n : "", victim = vi != null ? vi.n : "?", weapon = wn, head = (e.f & 2) != 0, t = 6,
                            mine = e.p == myId, meDied = e.e == myId,
                            kc = k != null ? TeamCol(k) : Color.white, vc = vi != null ? TeamCol(vi) : Color.white
                        });
                        if (killFeed.Count > 6) killFeed.RemoveAt(0);
                        var at = new Vector3(e.x, e.y + 1, e.z);
                        Effects.Burst(at, GameData.Hex(0xff3a3a), 14, 5, 0.1f, 0.6f);
                        if (e.p == myId && e.e != myId) { Sfx.Play("killConfirm", 0.9f); killMarkT = 0.45f; hitPop = 1; if ((e.f & 2) != 0) Sfx.Play("headKill", 0.8f); }
                        if (e.e == myId) { Sfx.Play("downed", 0.8f); spectateIdx = 0; buyOpen = false; }
                        break;
                    }
                case EvK.PHit:
                    if (e.p == myId) { botPvpHits++; hitmarkerT = 0.25f; hitmarkerHead = (e.f & 2) != 0; hitPop = 1; Sfx.Play(hitmarkerHead ? "headshot" : "hit", hitmarkerHead ? 0.8f : 0.55f); AddDmgNumber(PlayerPos(e.e) + Vector3.up * 1.9f, e.v, hitmarkerHead, false, false); }
                    break;
                case EvK.Flash:
                    {
                        var fp = new Vector3(e.x, e.y, e.z);
                        Effects.FlashLight(fp, Color.white, 30, 12, 0.25f);
                        Effects.Burst(fp, Color.white, 20, 8, 0.12f, 0.3f);
                        PlayAtWorld("flashBang", fp, 80, 1f);
                        if (!Alive) break;
                        var eye = pos + Vector3.up * EyeH;
                        float d = Vector3.Distance(eye, fp);
                        if (d > 34) break;
                        if (FlashBlocked(eye, fp)) break;
                        float facing = Vector3.Dot(cam.transform.forward, (fp - eye).normalized);
                        float near = 1 - Mathf.Clamp01(d / 34);
                        float amt = facing > 0.35f ? 1.1f + 2.6f * near * Mathf.Clamp01((facing - 0.35f) / 0.5f + 0.3f) : 0.35f + 0.4f * near;
                        if (PvpModeNow != PvpMode.FFA && e.t == me.team && e.p != myId) amt *= 0.6f;   // 队友的闪也会闪到自己，但轻一点
                        pvpBlind = Mathf.Max(pvpBlind, amt); pvpBlindMax = Mathf.Max(pvpBlind, 0.01f);
                        if (amt > 1) Sfx.Play("ring", 0.6f);
                        break;
                    }
                case EvK.Bounce:
                    PlayAtWorld(e.t == 99 ? "extinguish" : "nadeBounce", new Vector3(e.x, e.y, e.z), 30, 0.8f);
                    break;
                case EvK.Money:
                    if (e.p == myId)
                    {
                        if (e.v != 0 || e.t == 1) moneyPops.Add(new MoneyPop { v = e.v, why = e.text, t = 2.4f });
                        if (moneyPops.Count > 5) moneyPops.RemoveAt(0);
                        if (e.t == 1) Sfx.Play("buy", 0.6f); else if (e.v > 0) Sfx.Play("coin", 0.4f);
                    }
                    break;
                case EvK.Util:
                    if (e.p != myId)
                    {
                        var kind = (UtilKind)e.t; var at = new Vector3(e.x, e.y, e.z);
                        PlayAtWorld(kind == UtilKind.Tempo ? "skill" : kind == UtilKind.Dash ? "dash" : "whoosh", at, 40, 0.7f);
                    }
                    break;
            }
        }
        Color TeamCol(PlayerState p) { return PvpModeNow == PvpMode.FFA ? (p.id == myId ? GameData.Hex(0xffd23d) : GameData.Hex(0xff8a7a)) : GameData.TeamColors[Mathf.Clamp(p.team, 0, 2)]; }
        Vector3 PlayerPos(int pid)
        {
            PlayerView v; if (playerObjs.TryGetValue(pid, out v)) return v.transform.position;
            var p = latest != null ? latest.Player(pid) : null; return p != null ? new Vector3(p.x, p.y, p.z) : pos;
        }
        // 闪光遮挡：用真实的场景碰撞体做射线（墙、箱子、门……），外加障碍数据和烟雾。
        // 从爆点附近取几个采样点，只要有一条光线能直达眼睛才算被闪（爆点贴墙时也不会穿墙）。
        bool FlashBlocked(Vector3 eye, Vector3 fp)
        {
            if (SmokeBetween(eye, fp)) return true;
            var toEye = (eye - fp); float dist = toEye.magnitude; if (dist < 0.3f) return false;
            var dir = toEye / dist;
            var samples = new[] { fp + dir * 0.25f, fp + dir * 0.25f + Vector3.up * 0.35f };
            foreach (var s in samples)
            {
                if (map != null && GameData.SegBlocked(s.x, s.z, eye.x, eye.z, MoveObs, Mathf.Min(eye.y, s.y) + 0.05f)) continue;
                if (RayBlocked(s, eye)) continue;
                return false;
            }
            return true;
        }
        bool RayBlocked(Vector3 a, Vector3 b)
        {
            var d = b - a; float len = d.magnitude; if (len < 0.01f) return false;
            foreach (var h in Physics.RaycastAll(a, d / len, len - 0.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponent<PlayerPart>() != null || h.collider.GetComponentInParent<PlayerView>() != null) continue;
                if (h.collider.GetComponentInParent<PvpObjView>() != null) continue;
                return true;
            }
            return false;
        }
        bool SmokeBetween(Vector3 a, Vector3 b)
        {
            if (latest == null || latest.pv == null) return false;
            foreach (var o in latest.pv.objs)
            {
                if (o.kind != 1) continue;
                var c = new Vector3(o.x, 1.5f, o.z);
                var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                var pnt = a + ab * t;
                if (new Vector2(pnt.x - c.x, pnt.z - c.z).magnitude < 3.8f && pnt.y < 4.5f) return true;
            }
            return false;
        }
    }

    public class PvpObjView : MonoBehaviour { public PvpObj data; public float age; public List<Transform> puffs = new List<Transform>(); public Light light; }
}
