// 裂隙小队 · 客户端主逻辑：连接、本地玩家移动、射击、实体同步、事件
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    public enum UiScreen { Menu, Help, Connecting, InGame, Shop, Settings }

    public partial class Game : MonoBehaviour
    {
        public static Game I;

        // 自动启动：任何场景按 Play 都会创建游戏
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var g = new GameObject("RiftSquad");
            DontDestroyOnLoad(g);
            g.AddComponent<Game>();
        }

        const float EYE = 1.6f, PR = 0.4f, GRAV = 24, JUMP = 8.6f, INTERP = 0.11f;

        // ---- 连接 ----
        HostSession host; RemoteSession remote;
        public int myId; public bool solo;
        public UiScreen screen = UiScreen.Menu;
        public string menuMsg = "";
        public Snapshot latest; readonly List<Snapshot> snaps = new List<Snapshot>();
        public PlayerState me;
        Phase lastPhase = (Phase)255;

        // ---- 设置 ----
        public float sens = 1, fov = 80;
        public string playerName = ""; public int selChar; public string joinIp = "", joinCode = "";

        // ---- 场景 ----
        Camera cam; Light sun; Transform viewModel, muzzle, flash; GunRig rig; PostFX post;
        GameObject mapRoot; int mapSeed;
        public MapData map;
        readonly Dictionary<int, EnemyView> enemyObjs = new Dictionary<int, EnemyView>();
        readonly Dictionary<int, PlayerView> playerObjs = new Dictionary<int, PlayerView>();
        readonly Dictionary<int, Transform> projObjs = new Dictionary<int, Transform>();
        readonly Dictionary<int, Transform> pickupObjs = new Dictionary<int, Transform>();
        readonly Dictionary<int, Transform> turretObjs = new Dictionary<int, Transform>();
        readonly List<Transform> markerObjs = new List<Transform>();

        // ---- 本地玩家 ----
        public Vector3 pos; Vector3 vel; public float yaw, pitch;
        bool onGround = true; int jumpsLeft; float dashT, dashCd; Vector3 dashDir; float chargeT;
        float fireCd, lastShotT; public int rampN; public int ammo; public float reloadT, reloadDur; public int cid = -1;
        float recoil, kick, bob, flashT, shake, killRateT;
        // 手感：弹簧、后坐回正、镜头冲击
        static readonly Vector3 VM_HIP = new Vector3(0.19f, -0.19f, 0.34f); const float VM_SCALE = 0.62f;
        Vector3 vmPos, vmVel, vmRot, vmRotVel; float camKick, camKickVel, fovKick, recoilDebt, recoilYawDebt, lastFireT;
        float pendingShell = -1, landKick; Vector2 mouseDelta, sway; public float hitPop, killMarkT; int lastReloadStep;
        bool mouseDown, triggerPulled; float triggerT; public bool ads; public bool locked;
        int reviveTarget; public PlayerState nearDowned;
        float lastSend; int lastFloorTp = -1;
        public float hitmarkerT; public bool hitmarkerHead; public float hurtFlash;
        public Stats myStats = new Stats();

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 144;
            Application.runInBackground = true;
            playerName = PlayerPrefs.GetString("rift_name", "");
            selChar = Mathf.Clamp(PlayerPrefs.GetInt("rift_char", 0), 0, GameData.Chars.Length - 1);
            joinIp = PlayerPrefs.GetString("rift_ip", ""); joinCode = PlayerPrefs.GetString("rift_code", "");
            sens = PlayerPrefs.GetFloat("rift_sens", 1); fov = PlayerPrefs.GetFloat("rift_fov", Comfort.DefFov);
            Sfx.Init(gameObject); Music.Init(gameObject);
            SetupScene();
            InitUI();
            CheckAutoShot();
            StartCoroutine(CheckUpdate());
        }

        void SetupScene()
        {
            foreach (var c in FindObjectsOfType<Camera>()) c.gameObject.SetActive(false);
            var camGo = new GameObject("MainCamera"); camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>();
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 600; cam.fieldOfView = fov;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = GameData.Hex(0x0b0d18);
            cam.allowHDR = true; cam.allowMSAA = true;
            post = camGo.AddComponent<PostFX>();
            { var pf2 = new GameObject("camFill").AddComponent<Light>(); pf2.transform.SetParent(camGo.transform, false); pf2.transform.localPosition = new Vector3(0, 0.6f, -0.5f); pf2.type = LightType.Point; pf2.range = 15f; pf2.intensity = 0.95f; pf2.color = new Color(0.85f, 0.9f, 1f); pf2.shadows = LightShadows.None; pf2.renderMode = LightRenderMode.ForcePixel; }   // 跟随镜头的柔和补光：近处永远看得清
            { var fl = new GameObject("vmFill").AddComponent<Light>(); fl.transform.SetParent(camGo.transform, false); fl.transform.localPosition = new Vector3(0.35f, 0.35f, 0.05f); fl.type = LightType.Point; fl.range = 1.6f; fl.intensity = 1.0f; fl.color = new Color(0.8f, 0.88f, 1f); fl.shadows = LightShadows.None; fl.renderMode = LightRenderMode.ForcePixel; }
            cam.transform.position = new Vector3(0, 12, -25); cam.transform.LookAt(Vector3.zero);
            foreach (var l in FindObjectsOfType<Light>()) l.gameObject.SetActive(false);
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.0f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55, 30, 0);
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = 70; QualitySettings.shadowCascades = 4;
            QualitySettings.pixelLightCount = 10;
            QualitySettings.antiAliasing = Mathf.Max(QualitySettings.antiAliasing, 4);
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.realtimeReflectionProbes = true;
            World.ApplyMood(World.MoodFor(0), cam, sun, 1);
        }

        // ================= 连接 =================
        public void StartSolo()
        {
            Cleanup();
            solo = true;
            host = new HostSession(false, PlayerName(), selChar);
            myId = host.localId;
            host.onLocalSnap = OnSnap;
            screen = UiScreen.InGame;
            Lock();
        }
        public void StartHost()
        {
            Cleanup();
            solo = false;
            host = new HostSession(true, PlayerName(), selChar);
            // IP 直连端口被占用时仍然可以用房间码联机，所以不再直接退回菜单
            myId = host.localId;
            host.onLocalSnap = OnSnap;
            screen = UiScreen.InGame;
        }
        public void StartJoin()
        {
            if (string.IsNullOrEmpty(joinIp.Trim())) { menuMsg = "请输入主机的 IP 地址"; return; }
            PlayerPrefs.SetString("rift_ip", joinIp);
            Cleanup();
            solo = false;
            remote = new RemoteSession(joinIp, PlayerName(), selChar);
            remote.onWelcome = id => { myId = id; screen = UiScreen.InGame; };
            remote.onSnap = OnSnap;
            remote.onError = msg => { var m = msg; ToMenu(m); };
            screen = UiScreen.Connecting; menuMsg = "正在连接 " + joinIp + " …";
            if (remote.failed) ToMenu(remote.error);
        }
        public void StartJoinCode()
        {
            var code = (joinCode ?? "").Trim().ToUpperInvariant().Replace(" ", "");
            if (code.Length < 4) { menuMsg = "请输入房主给你的房间码"; return; }
            PlayerPrefs.SetString("rift_code", code);
            Cleanup();
            solo = false;
            remote = new RemoteSession(code, PlayerName(), selChar, true);
            remote.onWelcome = id => { myId = id; screen = UiScreen.InGame; };
            remote.onSnap = OnSnap;
            remote.onError = msg => { var m = msg; ToMenu(m); };
            screen = UiScreen.Connecting; menuMsg = "正在用房间码 " + code + " 加入 …";
            if (remote.failed) ToMenu(remote.error);
        }
        // 房主侧：房间码状态文字
        public string RoomCodeText()
        {
            if (host == null || host.relay == null) return null;
            var r = host.relay;
            if (r.joinCode != null) return r.joinCode;
            if (r.starting) return "";
            return null;
        }
        string PlayerName()
        {
            var n = playerName.Trim();
            if (n.Length == 0) n = "玩家" + Random.Range(100, 999);
            if (n.Length > 12) n = n.Substring(0, 12);
            PlayerPrefs.SetString("rift_name", playerName);
            return n;
        }
        public bool IsHostLocal { get { return host != null; } }
        public HostSession Host { get { return host; } }

        public void Send(ClientMsg m)
        {
            if (host != null) host.LocalSend(m);
            else if (remote != null) remote.Send(m);
        }

        public void ToMenu(string msg = "")
        {
            Cleanup();
            screen = UiScreen.Menu; menuMsg = msg ?? "";
            Sfx.Ambient(null);
            Unlock();
        }
        void Cleanup()
        {
            if (host != null) { host.Stop(); host = null; }
            if (remote != null) { var r = remote; remote = null; r.onError = null; r.Close(); }
            latest = null; me = null; snaps.Clear(); lastPhase = (Phase)255; cid = -1; lastFloorTp = -1;
            ClearEntities();
            if (mapRoot != null) { Destroy(mapRoot); mapRoot = null; mapSeed = 0; map = null; }
            if (viewModel != null) { Destroy(viewModel.gameObject); viewModel = null; }
            pickedFloor = -1;
        }

        public void Pause(bool on) { if (host != null && solo && !Pvp) host.paused = on; }

        // ================= 快照 =================
        void OnSnap(Snapshot s)
        {
            s.time = Time.time;
            latest = s;
            snaps.Add(s);
            while (snaps.Count > 30) snaps.RemoveAt(0);
            me = s.Player(myId);
            if (me != null)
            {
                myStats = s.pv != null ? PvpLocalStats() : GameData.StatsFor(me.c, me.ups);
                if (me.c != cid) SetCharacter(me.c);
                if (me.floorTp != lastFloorTp) // 换层时同步出生点（防止事件丢失）
                {
                    if (lastFloorTp >= 0 || s.ph != Phase.Lobby) TeleportTo(new Vector3(me.x, me.y, me.z), s.pv != null ? (float?)me.yaw : null);
                    lastFloorTp = me.floorTp;
                }
            }
            if (s.seed != 0 && s.seed != mapSeed && s.ph != Phase.Lobby) BuildMap(s.seed, s.fl);
            if (s.pv != null) OnPvpSnap(s);
            foreach (var e in s.ev) HandleEvent(e);
            if (s.ph != lastPhase) OnPhaseChange(lastPhase, s.ph);
            lastPhase = s.ph;
        }

        void OnPhaseChange(Phase prev, Phase ph)
        {
            if (ph == Phase.Lobby) Unlock();
            if (ph == Phase.Playing && prev != Phase.Clear && prev != Phase.Playing) Lock();
            if ((ph == Phase.Buy || ph == Phase.Round) && (prev == Phase.Lobby || prev == Phase.MatchEnd)) Lock();
            if (ph == Phase.MatchEnd) { Unlock(); buyOpen = false; }
            if (ph == Phase.Buy) OnPvpBuyPhase();
            if (ph == Phase.GameOver || ph == Phase.Victory) { Unlock(); Pause(false); }
            if (ph == Phase.Upgrade) { pickedFloor = -1; Unlock(); Sfx.Play("upgrade"); }
        }

        void SetCharacter(int c)
        {
            cid = c; Sfx.gunCtx = Sfx.GunSound(GameData.Chars[c].gun.kind);
            if (viewModel != null) Destroy(viewModel.gameObject);
            rig = Models.ViewModel(c);
            viewModel = rig.transform; muzzle = rig.muzzle; flash = rig.flash;
            viewModel.SetParent(cam.transform, false);
            viewModel.localPosition = VM_HIP;
            viewModel.localScale = Vector3.one * VM_SCALE;
            ammo = MagSize();
            slot = 0; drawT = 0; drawDur = 0.4f; inspectT = 0;
            if (mrig != null) { Destroy(mrig.gameObject); mrig = null; meleeVM = null; }
        }

        public int MagSize() { var g = CurGun; return g == null ? 0 : CurWeapon != null ? g.mag : Mathf.Max(1, Mathf.RoundToInt(g.mag * myStats.magMul)); }
        public bool Alive { get { return me != null && !me.dead && !me.dn; } }
        bool CanAct { get { return latest != null && (latest.ph == Phase.Playing || latest.ph == Phase.Clear || latest.ph == Phase.Round); } }
        public bool AssaultSkillOn { get { return me != null && me.c == C.Assault && me.st2 > 0; } }
        float ZoomFactor { get { var g = CurGun; return g != null ? g.zoom : 1; } }

        void TeleportTo(Vector3 p, float? newYaw)
        {
            pos = p; vel = Vector3.zero; pitch = 0; ammo = MagSize(); reloadT = 0; dashT = 0; chargeT = 0; recoilDebt = 0; recoilYawDebt = 0;
            if (newYaw.HasValue) yaw = newYaw.Value;
            else if (map != null && map.boss) yaw = Mathf.PI;
            else yaw = Mathf.Atan2(-p.x, -p.z);
        }

        // ================= 地图 =================
        void BuildMap(int seed, int floor)
        {
            if (mapRoot != null) Destroy(mapRoot);
            mapSeed = seed;
            map = seed >= 900000 && seed < 900100 ? GameData.GenPvpMap(seed - 900000) : GameData.GenMap(seed, floor);
            var mood = map.pvp >= 0 ? WorldPvp.MoodFor(map.pvp) : World.MoodFor(map.act);
            World.ApplyMood(mood, cam, sun, seed);
            mapRoot = World.Build(map, mood);
            Decals.Clear();
            Sfx.Ambient("amb" + map.act);
        }

        // ================= 输入 =================
        public void Lock() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; locked = true; }
        public void Unlock() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; locked = false; mouseDown = false; triggerPulled = false; ads = false; }

        void HandleInput()
        {
            locked = Cursor.lockState == CursorLockMode.Locked || (autoMode && screen == UiScreen.InGame);
            if (!locked) { mouseDown = false; ads = false; triggerPulled = false; }
            if (screen != UiScreen.InGame || latest == null) return;
            if (Input.GetKeyDown(KeyCode.Escape) && !autoMode && bindingAct < 0 && bindFlash <= 0 && settingsOpen) settingsOpen = false;
            else if (Input.GetKeyDown(KeyCode.Escape) && !autoMode && bindingAct < 0 && bindFlash <= 0)
            {
                if (pauseOpen) { pauseOpen = false; Lock(); Pause(false); }
                else if (latest.ph == Phase.Playing || latest.ph == Phase.Clear) { pauseOpen = true; Unlock(); Pause(true); }
                // PVP：对局里也能打开菜单改设置；游戏不暂停，只是屏蔽操作、显示鼠标（买枪界面开着时 Esc 先关买枪界面）
                else if (Pvp && !buyOpen && latest.ph != Phase.Lobby && latest.ph != Phase.MatchEnd) { pauseOpen = true; Unlock(); }
            }
            showTab = Binds.Held(Act.Score);
            for (int i = 0; i < 4; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) PickUpgrade(i);
            if (Pvp) PvpMenuInput();
            if (!locked) return;
            float k = 2.2f * sens * (ads ? 1 / ZoomFactor : 1);
            float mxi = Input.GetAxisRaw("Mouse X"), myi = Input.GetAxisRaw("Mouse Y");
            mouseDelta = new Vector2(mxi, myi);
            yaw += mxi * k * 0.0174533f * 2.2f;
            pitch = Mathf.Clamp(pitch + myi * k * 0.0174533f * 2.2f, -1.5f, 1.5f);
            // 玩家主动下拉时抵消后坐回正量，避免"拉过头"
            if (myi < 0 && recoilDebt > 0) recoilDebt = Mathf.Max(0, recoilDebt + myi * k * 0.0174533f * 2.2f);
            if (Binds.Down(Act.Fire) || autoFire) { triggerPulled = true; triggerT = Time.time; }
            mouseDown = Binds.Held(Act.Fire) || autoFire;
            ads = GunSlot && (Binds.Held(Act.Aim) || autoAds) && (!Pvp || (CurWeapon != null && CurWeapon.optic > 0));   // PVP：只有带镜的枪能开镜，其余靠准星
            if (Binds.Down(Act.Jump)) TryJump();
            if (Binds.Down(Act.Reload)) StartReload();
            if (Binds.Down(Act.Skill)) UseSkill();
            if (Pvp && Binds.Down(Act.Skill2)) PvpUseUtil(1);
            if (Pvp) PvpUtilInput();
            if (!Pvp && Binds.Down(Act.Dash)) TryDash();
            HandleSlotInput();
        }

        Vector3 Fwd { get { return new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); } }
        Vector3 Right { get { return new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)); } }
        Vector3 MoveDir()
        {
            if (autoMode && playFloors > 0) return autoMoveDir;
            if (pauseOpen) return Vector3.zero;   // 菜单开着：不走动（PVP 菜单不暂停游戏）
            float f = (Binds.Held(Act.Forward) ? 1 : 0) - (Binds.Held(Act.Back) ? 1 : 0);
            float r = (Binds.Held(Act.Right) ? 1 : 0) - (Binds.Held(Act.Left) ? 1 : 0);
            var v = Fwd * f + Right * r;
            return v.sqrMagnitude > 0 ? v.normalized : Vector3.zero;
        }

        void TryJump()
        {
            if (me == null || me.dead || me.dn) return;
            float jm = myStats.jumpMul;
            if (onGround) { vel.y = JUMP * jm; onGround = false; jumpsLeft = myStats.jumps - 1; Sfx.Play("jump"); }
            else if (jumpsLeft > 0) { jumpsLeft--; vel.y = JUMP * 0.9f * jm; Sfx.Play("jump"); }
        }
        void TryDash()
        {
            if (!Alive || dashCd > 0) return;
            var d = MoveDir(); if (d.sqrMagnitude < 0.01f) d = Fwd;
            dashDir = d.normalized; dashT = 0.17f; dashCd = 2.4f * myStats.dashCdMul;
            Sfx.Play("dash");
        }
        // 弹壳审计（日志）：每次换弹开始时，报告上一段时间的开枪数 / 开火弹壳数 / 换弹弹壳数
        public int shotsSinceAudit, lastAllowR; public static int auditBad;
        void ShellAudit()
        {
            if (Shells.inReload == null) Shells.inReload = () => reloadT > 0 || pumpStage > 0;
            var w = Pvp ? CurWeapon : null;
            int rs = Shells.reloadSpawned, fs = Shells.fireSpawned;
            bool revolver = w != null && w.style == WStyle.Revolver, dbl = !Pvp && cid == C.Shotgun;
            bool bad = rs > lastAllowR;
            lastAllowR = revolver ? Mathf.Min(6, MagSize() - ammo) : dbl ? 2 : 0;
            if (bad) auditBad++;
            if (autoMode || bad) Debug.Log("[ShellAudit] " + (Pvp ? "pvp wid " + (w != null ? w.id : -1) : "rogue char " + cid) + " shots=" + shotsSinceAudit + " fireShells=" + fs + " reloadShells=" + rs + (bad ? " BAD" : ""));
            Shells.reloadSpawned = 0; Shells.fireSpawned = 0; shotsSinceAudit = 0;
        }
        void StartReload()
        {
            if (!Alive || reloadT > 0 || ammo >= MagSize() || AssaultSkillOn || !GunSlot || CurGun == null) return;
            ShellAudit();
            inspectT = 0;
            if (Pvp) { PvpStartReload(); return; }
            spentShells = Mathf.Clamp(MagSize() - ammo, 0, 2);   // 双管：打了几发退几发（最多 2）
            if (rig != null) rig.fxSpawned = false;
            reloadT = reloadDur = GameData.Chars[cid].gun.reload * myStats.reloadMul;
            Sfx.Play("reload"); Sfx.Play("reloadStart", 0.6f);
        }
        void UseSkill()
        {
            if (Pvp) { PvpUseUtil(0); return; }
            if (!Alive || latest == null || latest.ph != Phase.Playing || me.cd > 0) return;
            var f = Fwd;
            var m = new ClientMsg { t = Msg.Skill, x = pos.x, z = pos.z, dx = f.x, dz = f.z };
            if (cid == C.Shotgun) { chargeT = 0.3f; dashDir = f; shake = Mathf.Max(shake, 0.4f); }
            if (cid == C.Engineer && map != null)
            {
                var p = pos + f * 2 + Right * 1.6f;
                var v = GameData.PushOut(p.x, p.z, 0.7f, map.obs); m.x = v.x; m.z = v.y;
            }
            me.cd = 999;
            Send(m);
        }

        // ================= 射击 =================
        void TryFire(float dt)
        {
            fireCd -= dt;
            if (killRateT > 0) killRateT -= dt;
            if (triggerPulled && Time.time - triggerT > 0.2f) triggerPulled = false; // 点击只缓存 0.2 秒，避免"自己开枪"
            if (!Alive || !CanAct || cid < 0) { triggerPulled = false; return; }
            if (!GunSlot) return;
            var c = GameData.Chars[cid]; var g = CurGun; if (g == null) return;
            if (reloadT > 0 && !(Pvp && CurWeapon.style == WStyle.Pump && ammo > 0)) return;
            if (Pvp && burstLeft > 0) return;
            bool want = g.auto ? mouseDown : triggerPulled;
            // 冷却用「累加」而不是「重置」：射速高于帧率（或掉帧）时，一帧可以补打多发，
            // 否则高射速会被帧率截断（例如 30 帧时 20 发/秒只能打出 15 发，看起来像没加攻速）
            if (!want) { if (fireCd < 0) fireCd = 0; return; }
            if (fireCd > 0) return;
            if (drawT < drawDur * 0.8f) return;
            for (int shots = 0; shots < 6 && fireCd <= 0; shots++)
            {
                triggerPulled = false;
                bool inf = AssaultSkillOn;
                if (ammo <= 0 && !inf) { Sfx.Play("empty"); StartReload(); fireCd = Mathf.Max(fireCd, 0); return; }
                inspectT = 0; reloadT = 0;
                if (Time.time - lastShotT > 0.6f) rampN = 0;
                if (Time.time - lastShotT > 0.35f) sprayN = 0;
                float rate = EffectiveRate(c, inf);
                if (myStats.rateRamp > 0) rampN = Mathf.Min(myStats.rampMax, rampN + 1);
                lastShotT = Time.time;
                fireCd = NextCooldown(fireCd, rate);
                if (!inf) ammo--;
                FireShot(c);
                if (Pvp && CurWeapon.burst > 1) { burstLeft = Mathf.Min(CurWeapon.burst - 1, ammo); burstT = CurWeapon.burstGap; }
                if (ammo <= 0 && !inf) { StartReload(); break; }
                if (!g.auto) break;   // 半自动：一次点击一发
            }
        }
        public float EffectiveRate(CharDef c, bool inf)
        {
            if (Pvp) return CurGun.rate * (me.st2 > 0 ? 1.15f : 1) * (ads && CurWeapon != null ? CurWeapon.adsRate : 1);
            return c.gun.rate * Mathf.Max(0.2f, myStats.rateMul) * (inf ? 2 : 1) * (killRateT > 0 ? 1 + myStats.killRate : 1) * (1 + myStats.rateRamp * rampN) * (me.c == C.Sniper && me.ch > 0 ? 1 + myStats.snPhantomRate : 1);
        }
        // 射击冷却：在剩余（可能为负）的冷却上累加一个间隔；负值最多保留一个间隔，避免停顿后连发
        public static float NextCooldown(float cd, float rate) { float iv = 1f / Mathf.Max(0.01f, rate); return Mathf.Max(cd, -0.1f) + iv; }   // 欠下的时间最多补 0.1 秒：低帧率也打满射速，松开扳机后又不会攒一串

        void FireShot(CharDef c)
        {
            var s = myStats; var gd = CurGun; var pw = CurWeapon;
            bool phantom = !Pvp && me.c == C.Sniper && me.ch > 0;
            int pellets = gd.pellets + (Pvp ? 0 : s.extraPellets * (gd.kind == GunKind.Shotgun ? 3 : 1));
            float spread = gd.spread * (ads ? 0.45f : 1) * (onGround ? 1 : 1.6f) * (1 - 0.3f * crouchK);
            if (gd.kind == GunKind.Sniper && !ads) spread = 0.012f;
            if (!Pvp && gd.kind != GunKind.Shotgun && s.extraPellets > 0) spread = Mathf.Max(spread, 0.02f + 0.01f * s.extraPellets);
            if (pw != null) spread = PvpSpread(pw);
            int pierce = Pvp ? 0 : phantom ? 99 : s.pierce + (AssaultSkillOn && s.asPower > 0 ? 1 : 0);
            Physics.SyncTransforms();
            // 瞄准方向只用 yaw/pitch（不受镜头晃动、视觉后坐影响）
            var aimRot = Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0);
            var origin = new Vector3(pos.x, pos.y + (me.dn ? 0.55f : EyeH), pos.z);
            var fwd = aimRot * Vector3.forward; var up = aimRot * Vector3.up; var right = aimRot * Vector3.right;
            var mz = muzzle != null ? muzzle.position : origin;
            var hits = new Dictionary<int, HitInfo>();
            var msg = new ClientMsg { t = Msg.Fire, o = mz, wid = pw != null ? pw.id : -1 };
            bool anyHit = false, anyHead = false;
            var tracerCol = phantom ? GameData.Hex(0xd08aff) : pw != null ? PvpTracerColor : c.color;
            for (int i = 0; i < pellets; i++)
            {
                var dir = fwd;
                if (spread > 0)
                {
                    float a = Random.value * Mathf.PI * 2, r = Mathf.Sqrt(Random.value) * spread;
                    dir = (fwd + right * Mathf.Cos(a) * r + up * Mathf.Sin(a) * r).normalized;
                }
                var all = Physics.RaycastAll(origin, dir, gd.range).OrderBy(h => h.distance).ToArray();
                float endT = gd.range; bool hitWorld = false; int pierced = 0; Vector3 hitN = Vector3.up;
                var seen = new HashSet<int>();
                foreach (var h in all)
                {
                    var pp = h.collider.GetComponent<PlayerPart>();
                    if (pp != null)
                    {
                        if (!Pvp || pp.pid == myId || !IsEnemy(pp.pid)) continue;
                        HitInfo phi;
                        if (!hits.TryGetValue(pp.pid, out phi)) { phi = new HitInfo { e = pp.pid, d = h.distance }; hits[pp.pid] = phi; }
                        if (pp.zone == 0) { phi.h++; anyHead = true; } else if (pp.zone == 1) phi.b++; else phi.l++;
                        anyHit = true;
                        Effects.EnemyHit(h.point, dir, GameData.Hex(0xff3a3a), pp.zone == 0);
                        endT = h.distance; break;
                    }
                    var ep = h.collider.GetComponent<EnemyPart>();
                    if (ep == null)
                    {
                        if (h.collider.GetComponentInParent<PlayerView>() != null) continue;
                        endT = h.distance; hitWorld = true; hitN = h.normal; break;
                    }
                    if (seen.Contains(ep.eid)) continue;
                    seen.Add(ep.eid);
                    HitInfo hi;
                    if (!hits.TryGetValue(ep.eid, out hi)) { hi = new HitInfo { e = ep.eid, d = h.distance }; hits[ep.eid] = hi; }
                    if (ep.head) { hi.h++; anyHead = true; } else hi.b++;
                    anyHit = true;
                    HitEnemyFx(ep.eid, h.point, dir, ep.head, gd.kind);
                    if (pierced++ >= pierce) { endT = h.distance; break; }
                }
                var end = origin + dir * endT;
                msg.ends.Add(end);
                bool showTracer = gd.kind != GunKind.Shotgun || i % 2 == 0;
                if (showTracer) Effects.Tracer(mz, end, tracerCol, gd.kind == GunKind.Sniper ? 0.045f : gd.kind == GunKind.Shotgun ? 0.02f : 0.028f, gd.kind == GunKind.Sniper ? 0.35f : 0.06f);
                if (hitWorld) Effects.Impact(end, hitN, pw != null ? GameData.Hex(0xffc080) : c.color, true);
            }
            msg.hits = hits.Values.ToList();
            Send(msg);
            if (anyHit)
            {
                hitmarkerT = 0.3f; hitmarkerHead = anyHead; hitPop = 1;
                Sfx.Play(anyHead ? "headshot" : "hit", anyHead ? 1 : 0.8f);
            if (anyHead) Sfx.Play("headTick", 0.5f);
            }
            OnShotFeel(c, phantom);
        }

        // 开枪手感：后坐（会回正）、枪模弹簧冲击、镜头冲击、枪口火光、弹壳
        void OnShotFeel(CharDef c, bool phantom)
        {
            var k = CurGun.kind; shotsSinceAudit++;
            float kickMul = k == GunKind.Rifle ? 0.011f : k == GunKind.Shotgun ? 0.05f : k == GunKind.Sniper ? 0.065f : k == GunKind.Deagle ? 0.045f : 0.0065f;
            if (CurWeapon != null) PvpRecoil(CurWeapon);
            else
            {
                float aimKick = kickMul * (ads ? 0.6f : 1);
                pitch = Mathf.Clamp(pitch + aimKick, -1.5f, 1.5f);
                recoilDebt += aimKick * (k == GunKind.Rifle || k == GunKind.Smg ? 0.75f : 0.85f);
                float yk = (Random.value - 0.5f) * kickMul * 0.6f;
                yaw += yk; recoilYawDebt += yk * 0.6f;
            }
            lastFireT = Time.time;
            // 枪模冲击（位移 z 后退、y 上抬；旋转 x 上抬）
            float back, upK, rotK;
            switch (k)
            {
                case GunKind.Shotgun: back = 0.11f; upK = 0.02f; rotK = 16; break;
                case GunKind.Sniper: back = 0.12f; upK = 0.02f; rotK = 14; break;
                case GunKind.Deagle: back = 0.08f; upK = 0.035f; rotK = 22; break;
                case GunKind.Smg: back = 0.025f; upK = 0.004f; rotK = 2.2f; break;
                default: back = 0.035f; upK = 0.006f; rotK = 3.2f; break;
            }
            float am = ads ? 0.55f : 1;
            vmVel += new Vector3((Random.value - 0.5f) * back * 4, upK * 30, -back * 30) * am;
            vmRotVel += new Vector3(-rotK * 30, (Random.value - 0.5f) * rotK * 8, (Random.value - 0.5f) * rotK * 14) * am;
            camKickVel += (k == GunKind.Smg || k == GunKind.Rifle ? 18 : 70) * am;
            if (k == GunKind.Shotgun || k == GunKind.Sniper || k == GunKind.Deagle) { fovKick += k == GunKind.Shotgun ? 4 : 2.5f; shake = Mathf.Max(shake, 0.28f); }
            recoil = Mathf.Min(1, recoil + (k == GunKind.Smg ? 0.12f : k == GunKind.Rifle ? 0.18f : 0.6f));
            kick = Mathf.Min(1, kick + 0.5f);
            flashT = k == GunKind.Smg ? 0.035f : 0.05f;
            if (flash != null)
            {
                flash.localScale = Vector3.one * Random.Range(0.8f, 1.25f) * (k == GunKind.Shotgun ? 1.6f : k == GunKind.Sniper ? 1.5f : k == GunKind.Smg ? 0.8f : 1);
                flash.localRotation = Quaternion.Euler(0, 0, Random.value * 360);
            }
            if (rig != null)
            {
                if (rig.flashLight != null) rig.flashLight.intensity = k == GunKind.Smg ? 2.5f : 4.5f;
                if (k == GunKind.Deagle) rig.slideT = 1;
                bool pvpRig = rig.wid >= 0;
                if (k == GunKind.Sniper) { rig.pumpT = 1; pendingShell = 0.28f; }
                else if (pvpRig && rig.style == WStyle.Pump) { rig.pumpT = 1; pendingShell = 0.32f; }
                else if (pvpRig && rig.style == WStyle.Revolver) { if (rig.hammer != null) rig.slideT = 1; }
                else if (k != GunKind.Shotgun) EjectShell();   // 双管霰弹：开火不退壳，空壳留在膛里，换弹掰开时才弹出
                // 枪口烟
                PFX.Emit(PFX.Smoke, rig.muzzle.position + cam.transform.forward * 0.1f, cam.transform.forward * 0.6f + Vector3.up * 0.3f, k == GunKind.Smg ? 0.12f : 0.22f, 0.5f, new Color(0.7f, 0.7f, 0.75f, 0.18f), Random.value * 6);
                if (k == GunKind.Shotgun || k == GunKind.Sniper || k == GunKind.Deagle)
                    for (int i = 0; i < 5; i++) PFX.Emit(PFX.Sparks, rig.muzzle.position, (cam.transform.forward + Random.insideUnitSphere * 0.35f) * Random.Range(6, 12), 0.025f, 0.12f, new Color(3, 2, 1, 1));
            }
            Sfx.Play(CurWeapon != null ? Sfx.PvpGun(CurWeapon.id) : Sfx.GunSound(k));
            if (phantom) Sfx.Play("zap");
        }

        void EjectShell()
        {
            if (rig == null || rig.eject == null) return;
            var ct = cam.transform;
            var v = ct.right * Random.Range(1.6f, 2.6f) + ct.up * Random.Range(1.4f, 2.4f) - ct.forward * Random.Range(0.2f, 0.8f) + new Vector3(vel.x, 0, vel.z);
            Effects.Shell(rig.eject.position, v, ct.rotation, pos.y, rig.kind == GunKind.Shotgun);
        }

        void HitEnemyFx(int eid, Vector3 p, Vector3 dir, bool head, GunKind k)
        {
            EnemyView v;
            if (!enemyObjs.TryGetValue(eid, out v)) return;
            v.flash = head ? 1 : 0.75f; v.punch = 1;
            float kn = k == GunKind.Shotgun ? 0.06f : k == GunKind.Sniper || k == GunKind.Deagle ? 0.12f : 0.035f;
            var d = GameData.Enemies[v.type];
            if (d.boss) kn *= 0.25f;
            v.knock += new Vector3(dir.x, 0, dir.z).normalized * kn;
            v.hitTilt -= (head ? 16 : 9) * (d.boss ? 0.3f : 1) * (kn > 0.05f ? 1.6f : 1);
            v.hitRoll += Random.Range(-8f, 8f) * (d.boss ? 0.3f : 1);
            Effects.EnemyHit(p, dir, v.elite ? GameData.Hex(0xffd23d) : d.color, head);
        }
        // ================= 每帧 =================
        void Update()
        {
            Sfx.Tick(Time.unscaledDeltaTime);
            TickMusic();
            if (labActive) return;
            TickCheatKey();
            TickBindCapture();
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            if (host != null) host.Update(Time.deltaTime);
            if (remote != null) remote.Update(Time.deltaTime);
            HandleInput();
            TickMeta(dt);
            if (screen != UiScreen.InGame || latest == null || latest.ph == Phase.Lobby) { IdleCamera(); if (latest == null || latest.ph == Phase.Lobby) ClearPvpClient(); return; }
            UpdateLocal(dt);
            if (Pvp) TickPvpClient(dt);
            TryFire(dt);
            TryMelee(dt);
            UpdateEntities(dt);
            UpdateCamera(dt);
            if (Time.time - lastSend > 0.05f && me != null)
            {
                lastSend = Time.time;
                Send(new ClientMsg { t = Msg.State, x = pos.x, y = pos.y, z = pos.z, yaw = yaw, pitch = pitch, rv = reviveTarget, slot = Pvp ? slot : 0, cr = crouchK > 0.5f });   // 当前武器槽：以前没发，别人眼里你永远拿主武器（只有手枪时什么都不拿、双手垂下）
            }
            if (hitmarkerT > 0) hitmarkerT -= dt;
            if (bindFlash > 0) bindFlash -= Time.unscaledDeltaTime;
            if (hurtFlash > 0) hurtFlash -= dt * 1.6f;
        }

        void IdleCamera()
        {
            if (viewModel != null) viewModel.gameObject.SetActive(false);
            if (post != null) { post.hurt = 0; post.desat = 0; post.chroma = 0; }
            if (mapRoot == null) BuildMap(20241210, 1 + (int)(Time.realtimeSinceStartup / 60) % 3 * 5); // 菜单背景
            float t = Time.time * 0.1f;
            cam.transform.position = new Vector3(Mathf.Sin(t) * 25, 12, Mathf.Cos(t) * 25);
            cam.transform.LookAt(Vector3.zero);
        }

        // 蹲下：按住 / 切换；蹲下时移速 -45%、散布 -30%、视角平滑降低 0.55 米
        public bool crouchOn; public float crouchK;
        void UpdateCrouch(float dt)
        {
            bool can = me != null && !me.dn && !me.dead && locked;
            if (!can) crouchOn = false;
            else if (Binds.CrouchToggle) { if (Binds.Down(Act.Crouch)) crouchOn = !crouchOn; }
            else crouchOn = Binds.Held(Act.Crouch);
            crouchK = Mathf.MoveTowards(crouchK, crouchOn ? 1 : 0, dt * 6f);
        }
        float EyeH { get { return EYE - 0.55f * Mathf.SmoothStep(0, 1, crouchK); } }

        void UpdateLocal(float dt)
        {
            if (me == null || map == null) return;
            if (!autoMode) UpdateCrouch(dt);
            var s = myStats; var c = GameData.Chars[me.c];
            if (dashCd > 0) dashCd -= dt;
            if (reloadT > 0 && !PumpReloading) { reloadT -= dt; if (reloadT <= 0) { ammo = MagSize(); Sfx.Play("reloadDone"); } }
            if (AssaultSkillOn && reloadT > 0) { reloadT = 0; ammo = MagSize(); }
            if (me.dead) return;
            bool frozen = latest.ph == Phase.GameOver || latest.ph == Phase.Victory;
            float speed = c.speed * s.speedMul * MoveMulSlot;
            if (Pvp) speed = PvpMoveSpeed();
            if (AssaultSkillOn) speed *= 1.2f;
            if (ads && !Pvp) speed *= 0.65f;
            speed *= Mathf.Lerp(1, Pvp ? 0.34f : 0.55f, crouchK);
            if (me.dn) speed = 1.3f;
            var dir = (locked && !frozen) ? MoveDir() : Vector3.zero;
            if (Pvp) PvpAccelerate(dir, speed, dt);
            else
            {
                float acc = onGround ? 14 : 5;
                vel.x = Mathf.Lerp(vel.x, dir.x * speed, Mathf.Clamp01(acc * dt));
                vel.z = Mathf.Lerp(vel.z, dir.z * speed, Mathf.Clamp01(acc * dt));
            }
            float mx = vel.x, mz = vel.z;
            if (dashT > 0) { dashT -= dt; mx = dashDir.x * 26; mz = dashDir.z * 26; }
            if (chargeT > 0) { chargeT -= dt; mx = dashDir.x * 34; mz = dashDir.z * 34; }
            vel.y -= GRAV * dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(mx * mx + mz * mz) * dt / 0.3f));
            for (int i = 0; i < steps; i++)
            {
                var v = GameData.PushOut(pos.x + mx * dt / steps, pos.z + mz * dt / steps, PR, MoveObs, pos.y + 0.4f);
                pos.x = v.x; pos.z = v.y;
            }
            pos.y += vel.y * dt;
            float gh = GroundAt(pos.x, pos.z, pos.y);
            if (pos.y <= gh)
            {
                if (!onGround && vel.y < -12) shake = Mathf.Max(shake, 0.15f);
                if (!onGround && vel.y < -4) { landKick = Mathf.Clamp(-vel.y / 14f, 0.2f, 1f); vmVel += new Vector3(0, -0.6f * landKick, 0); Sfx.Play("land", 0.25f + landKick * 0.4f); }
                pos.y = gh; vel.y = 0; onGround = true; jumpsLeft = s.jumps - 1;
            }
            else if (pos.y > gh + 0.05f) onGround = false;
            float lim = map.half - PR;
            pos.x = Mathf.Clamp(pos.x, -lim, lim); pos.z = Mathf.Clamp(pos.z, -lim, lim);
            if (Pvp) PvpClampLocal();
            bob += Mathf.Sqrt(vel.x * vel.x + vel.z * vel.z) * dt * (onGround ? 1.6f : 0);

            reviveTarget = 0; nearDowned = null;
            if (!me.dn)
            {
                foreach (var p in latest.players)
                {
                    if (p.id == me.id || !p.dn) continue;
                    if (new Vector2(p.x - pos.x, p.z - pos.z).magnitude < 2.6f) { nearDowned = p; break; }
                }
            }
            if (nearDowned != null && locked && Binds.Held(Act.Revive)) reviveTarget = nearDowned.id;
        }

        float GroundAt(float x, float z, float y)
        {
            float g = 0;
            foreach (var o in MoveObs)
            {
                if (o.h > y + 0.42f || o.Hole) continue;
                if (Mathf.Abs(x - o.x) < o.w / 2 + PR * 0.6f && Mathf.Abs(z - o.z) < o.d / 2 + PR * 0.6f) g = Mathf.Max(g, o.h);
            }
            return g;
        }

        static void Spring(ref Vector3 x, ref Vector3 v, float k, float d, float dt)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f)); float h = dt / n;
            for (int i = 0; i < n; i++) { v += (-k * x - d * v) * h; x += v * h; }
        }
        static void Spring(ref float x, ref float v, float k, float d, float dt)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f)); float h = dt / n;
            for (int i = 0; i < n; i++) { v += (-k * x - d * v) * h; x += v * h; }
        }
        static float Ease(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3 - 2 * t); }

        void UpdateCamera(float dt)
        {
            bool sniperScope = ads && Alive && (Pvp ? CurWeapon != null && CurWeapon.optic == 3 : cid == C.Sniper);
            opticOn = Pvp && ads && Alive && CurWeapon != null && (CurWeapon.optic == 1 || CurWeapon.optic == 2) && adsBlend > 0.82f ? CurWeapon.optic : 0;
            // 后坐回正：停火一小段时间后把枪口慢慢拉回原位
            // PVP：必须真正停火（超过一个射击间隔）才开始回正；以前固定 0.09 秒，比步枪射击间隔还短，连射时每两发之间就自动回正，等于没有后坐力
            float recWait = 0.09f;
            if (Pvp && CurWeapon != null && CurWeapon.rate > 0) recWait = 1f / (CurWeapon.rate * (ads && CurWeapon.optic > 0 ? CurWeapon.adsRate : 1)) + 0.06f;
            if (Time.time - lastFireT > recWait && recoilDebt > 0)
            {
                float r = Mathf.Min(recoilDebt, dt * (2.2f + recoilDebt * 9));
                pitch -= r; recoilDebt -= r;
                float ry = recoilYawDebt * Mathf.Clamp01(dt * 8); yaw -= ry; recoilYawDebt -= ry;
            }
            fovKick = Mathf.Lerp(fovKick, 0, Mathf.Clamp01(dt * 10));
            // 舒适度设置每 0.5 秒读一次（改了马上生效，又不用每帧读 PlayerPrefs）
            if (Time.unscaledTime > cfReadT) { cfReadT = Time.unscaledTime + 0.5f; cfBob = Comfort.Bob; cfShake = Comfort.Shake; cfSway = Comfort.Sway; cfFovFx = Comfort.FovFx; cfTilt = Comfort.Tilt; cfDot = Comfort.Dot; }
            float targetFov = fov / (ads && Alive ? ZoomFactor : 1) + (fovKick + (dashT > 0 ? 6 : 0)) * cfFovFx;   // 防晕：冲刺 / 开火的 FOV 变化可调
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Mathf.Clamp01(dt * 18));
            scopeOn = sniperScope && cam.fieldOfView < fov / 2;
            if (viewModel != null) viewModel.gameObject.SetActive(!scopeOn && opticOn == 0 && Alive && GunSlot && CurGun != null && utilHold < 0);
            if (utilHold >= 0 && meleeVM != null) meleeVM.gameObject.SetActive(false);
            if (meleeVM != null && slot != 1) meleeVM.gameObject.SetActive(false);
            UpdatePost(dt);
            if (me != null && me.dead)
            {
                var mate = Pvp ? PvpSpectateTarget() : latest.players.FirstOrDefault(p => !p.dead && p.id != me.id);
                spectating = mate;
                if (mate != null)
                {
                    PlayerView pv; var tp = new Vector3(mate.x, mate.y, mate.z);
                    if (playerObjs.TryGetValue(mate.id, out pv)) tp = pv.transform.position;
                    var fw = new Vector3(Mathf.Sin(mate.yaw), 0, Mathf.Cos(mate.yaw));
                    cam.transform.position = Vector3.Lerp(cam.transform.position, tp - fw * 5 + Vector3.up * 4, Mathf.Clamp01(dt * 5));
                    cam.transform.LookAt(tp + Vector3.up * 1.5f);
                }
                return;
            }
            spectating = null;
            float eye = me != null && me.dn ? 0.55f : EyeH;
            // 镜头冲击（弹簧）与平滑噪声震动
            Spring(ref camKick, ref camKickVel, 260, 22, dt);
            shake = Mathf.Max(0, shake - dt * 1.6f);
            float sh = shake * shake, tt = Time.time * 22;
            sh *= cfShake;
            Vector3 shakePos = new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, tt) - 0.5f, 0) * sh * 0.5f;
            Vector3 shakeRot = new Vector3(Mathf.PerlinNoise(tt, 3.1f) - 0.5f, Mathf.PerlinNoise(5.3f, tt) - 0.5f, Mathf.PerlinNoise(tt, 9.7f) - 0.5f) * sh * 7f;
            float speedH = new Vector2(vel.x, vel.z).magnitude;
            float bobAmt = onGround ? Mathf.Clamp01(speedH / 7f) : 0;
            float headBob = Mathf.Sin(bob * 2) * 0.035f * bobAmt * (ads ? 0.3f : 1) * cfBob;
            int stepIdx = Mathf.FloorToInt(bob * 2 / Mathf.PI + 0.5f);
            if (stepIdx != lastStepIdx) { if (bobAmt > 0.3f && screen == UiScreen.InGame) Sfx.Play("step" + (stepIdx % 3 + 3) % 3, 0.12f + bobAmt * 0.12f); lastStepIdx = stepIdx; }
            landKick = Mathf.Max(0, landKick - dt * 3);
            var cp = new Vector3(pos.x, pos.y + eye + headBob - landKick * 0.08f * cfBob, pos.z);
            cam.transform.position = cp + Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * shakePos;
            // 冲刺时镜头侧倾
            float dashRoll = 0;
            if (dashT > 0 || chargeT > 0) dashRoll = -Vector3.Dot(dashDir, Right) * 5f;
            dashTiltV = Mathf.Lerp(dashTiltV, dashRoll * cfTilt, Mathf.Clamp01(dt * 12));
            float strafe = -Vector3.Dot(new Vector3(vel.x, 0, vel.z), Right) * 0.18f * cfTilt;
            recoil = Mathf.Max(0, recoil - dt * 4);
            cam.transform.rotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg - camKick * 0.06f + shakeRot.x, yaw * Mathf.Rad2Deg + shakeRot.y, (me != null && me.dn ? 17 : 0) + dashTiltV + strafe + shakeRot.z);
            if (utilHold >= 0) AnimateUtil(dt);
            else if (GunSlot && viewModel != null) AnimateViewModel(dt, bobAmt);
            else if (slot == 1) AnimateMelee(dt, bobAmt);
            else drawT += dt;
        }

        float dashTiltV; int lastStepIdx;
        float cfReadT = -1, cfBob = Comfort.DefBob, cfShake = Comfort.DefShake, cfSway = Comfort.DefSway, cfFovFx = Comfort.DefFovFx, cfTilt = Comfort.DefTilt; public bool cfDot;

        // 第一人称枪模：弹簧后坐 + 惯性摆动 + 走路摆动 + 瞄准对齐准星 + 换弹动画
        void AnimateViewModel(float dt, float bobAmt)
        {
            Spring(ref vmPos, ref vmVel, 170, 16, dt);
            Spring(ref vmRot, ref vmRotVel, 200, 17, dt);
            kick = Mathf.Max(0, kick - dt * 6);
            // 惯性摆动（鼠标）
            var swayT = new Vector2(Mathf.Clamp(-mouseDelta.x * 0.006f, -0.03f, 0.03f), Mathf.Clamp(-mouseDelta.y * 0.006f, -0.03f, 0.03f)) * cfSway;
            if (ads) swayT *= 0.25f;
            sway = Vector2.Lerp(sway, swayT, Mathf.Clamp01(dt * 10));
            float adsK = ads ? 1 : 0;
            adsBlend = Mathf.Lerp(adsBlend, adsK, Mathf.Clamp01(dt * 14));
            var hip = VM_HIP + (rig != null ? rig.hipAdj : Vector3.zero);
            var aim = rig != null ? new Vector3(0, -rig.sightY * VM_SCALE, 0.26f) : new Vector3(0, -0.12f, 0.3f);
            var basePos = Vector3.Lerp(hip, aim, adsBlend);
            float bAmp = Mathf.Lerp(1, 0.15f, adsBlend) * bobAmt * cfSway;
            var bobOff = new Vector3(Mathf.Sin(bob) * 0.012f, -Mathf.Abs(Mathf.Cos(bob)) * 0.01f, 0) * bAmp;
            // 冲刺 / 空中
            var moveOff = Vector3.zero;
            if (dashT > 0 || chargeT > 0) moveOff += new Vector3(0, -0.03f, -0.04f);
            if (!onGround) moveOff += new Vector3(0, Mathf.Clamp(-vel.y * 0.002f, -0.02f, 0.02f), 0);
            // 换弹
            float rp = reloadT > 0 && reloadDur > 0 ? 1 - reloadT / reloadDur : -1;
            Vector3 relPos = Vector3.zero, relRot = Vector3.zero;
            if (rig != null) ReloadAnim(rp, ref relPos, ref relRot);
            if (rig != null && rp < 0 && inspectT > 0) { inspectT -= dt; InspectGun(1 - Mathf.Clamp01(inspectT / inspectDur), ref relPos, ref relRot); if (inspectT <= 0) { ResetRigPose(); lastReloadStep = 0; } }
            drawT += dt; GunDrawOffset(ref relPos, ref relRot);
            viewModel.localPosition = basePos + bobOff + moveOff + vmPos * 0.1f + new Vector3(sway.x, sway.y, 0) + relPos;
            viewModel.localRotation = Quaternion.Euler(vmRot.x * 0.1f + sway.y * 60 + relRot.x - adsBlend * 0.5f,
                vmRot.y * 0.1f - sway.x * 70 + Mathf.Sin(bob) * 0.8f * bAmp + relRot.y,
                vmRot.z * 0.1f + relRot.z + Mathf.Sin(bob) * 1.2f * bAmp - dashTiltV * 1.5f);
            // 枪口火光
            flashT -= dt;
            if (flash != null) flash.gameObject.SetActive(flashT > 0);
            if (rig != null && rig.flashLight != null) rig.flashLight.intensity = Mathf.Max(0, rig.flashLight.intensity - dt * 60);
            // 套筒 / 泵动 / 枪栓
            if (rig != null)
            {
                if (rig.slide != null && reloadT <= 0)
                {
                    rig.slideT = Mathf.Max(0, rig.slideT - dt * 9);
                    float s = rig.slideT > 0.6f ? 1 : rig.slideT / 0.6f;
                    if (ammo <= 0 && !AssaultSkillOn) s = 1; // 空仓挂机
                    rig.slide.localPosition = rig.slideHome + new Vector3(0, 0, -0.06f * s);
                }
                if (rig.pumpT > 0)
                {
                    rig.pumpT = Mathf.Max(0, rig.pumpT - dt * 2.2f);
                    float ph = 1 - rig.pumpT; // 0→1
                    float pull = ph < 0.25f ? 0 : ph < 0.55f ? Ease(0.25f, 0.55f, ph) : 1 - Ease(0.55f, 0.85f, ph);
                    if (rig.pump != null) rig.pump.localPosition = rig.pumpHome + new Vector3(0, 0, -0.1f * pull);
                    if (rig.bolt != null && rig.kind == GunKind.Sniper)
                    {
                        float up = ph < 0.2f ? 0 : ph < 0.35f ? Ease(0.2f, 0.35f, ph) : ph < 0.75f ? 1 : 1 - Ease(0.75f, 0.9f, ph);
                        float back = ph < 0.35f ? 0 : ph < 0.5f ? Ease(0.35f, 0.5f, ph) : 1 - Ease(0.6f, 0.75f, ph);
                        rig.bolt.localRotation = Quaternion.Euler(0, 0, 70 * up);
                        rig.bolt.localPosition = rig.boltHome + new Vector3(0, 0, -0.07f * back);
                    }
                    if (rig.kind == GunKind.Sniper || rig.kind == GunKind.Shotgun)
                        viewModel.localRotation *= Quaternion.Euler(pull * 4, 0, pull * (rig.kind == GunKind.Sniper ? -8 : 6));
                    if (pull > 0.9f && !pumpSoundDone) { pumpSoundDone = true; Sfx.Play(rig.kind == GunKind.Shotgun ? "pump" : "bolt", 0.7f); }
                    if (rig.pumpT <= 0) pumpSoundDone = false;
                }
                if (pendingShell > 0) { pendingShell -= dt; if (pendingShell <= 0) EjectShell(); }
            }
        }
        float adsBlend; bool pumpSoundDone;

        // 后处理参数：受伤红晕、低血量去饱和、冲刺色差
        void UpdatePost(float dt)
        {
            if (post == null) return;
            float low = 0;
            if (me != null && !me.dead && me.mhp > 0) low = 1 - Mathf.Clamp01(me.hp / (me.mhp * 0.35f));
            if (me != null && me.dn) low = 1;
            float pulse = low > 0 ? (0.75f + Mathf.Sin(Time.time * 6) * 0.25f) : 0;
            post.hurt = Mathf.Max(hurtFlash * 0.85f, low * 0.4f * pulse);
            post.desat = low * 0.35f + (me != null && me.dead ? 0.6f : 0);
            post.chroma = hurtFlash * 0.18f + (dashT > 0 || chargeT > 0 ? 0.12f : 0) + low * 0.08f;
            if (lowHpBeat > 0) lowHpBeat -= dt;
            if (low > 0.3f && lowHpBeat <= 0 && me != null && !me.dead) { Sfx.Play("heartbeat", 0.5f + low * 0.5f); lowHpBeat = 1.1f - low * 0.4f; }
        }
        float lowHpBeat;
        // ================= 实体插值 =================
        void InterpPair(out Snapshot a, out Snapshot b, out float k)
        {
            float rt = Time.time - INTERP;
            a = b = snaps[snaps.Count - 1]; k = 0;
            if (snaps.Count < 2) return;
            for (int i = snaps.Count - 1; i > 0; i--)
            {
                if (snaps[i - 1].time <= rt)
                {
                    a = snaps[i - 1]; b = snaps[i];
                    k = Mathf.Clamp01((rt - a.time) / Mathf.Max(0.001f, b.time - a.time));
                    return;
                }
            }
            a = b = snaps[0];
        }

        void UpdateEntities(float dt)
        {
            if (snaps.Count == 0) return;
            Snapshot a, b; float k;
            InterpPair(out a, out b, out k);
            float time = Time.time;
            var aEn = new Dictionary<int, EnemyState>();
            foreach (var e in a.en) aEn[e.id] = e;
            var seen = new HashSet<int>();
            foreach (var eb in b.en)
            {
                seen.Add(eb.id);
                EnemyState ea; if (!aEn.TryGetValue(eb.id, out ea)) ea = eb;
                EnemyView v;
                if (!enemyObjs.TryGetValue(eb.id, out v)) { v = Models.Enemy(eb.id, eb.type, (eb.flags & 1) != 0); enemyObjs[eb.id] = v; v.lastPos = new Vector3(eb.x, eb.y, eb.z); }
                var d = GameData.Enemies[eb.type];
                var np = new Vector3(Mathf.Lerp(ea.x, eb.x, k), Mathf.Lerp(ea.y, eb.y, k), Mathf.Lerp(ea.z, eb.z, k));
                bool moving = (np - v.transform.position).sqrMagnitude > 1e-6f;
                v.transform.position = np;
                float targetYaw = eb.yaw * Mathf.Rad2Deg;
                var ir = v.inner.localEulerAngles;
                float yy = Mathf.LerpAngle(ir.y, targetYaw, Mathf.Clamp01(dt * 12));
                int flags = eb.flags;
                // —— 动作：按真实移动速度驱动步伐；蓄力后仰下蹲 → 出手前冲；受击后仰 ——
                float spdE = new Vector2(np.x - v.lastPos.x, np.z - v.lastPos.z).magnitude / Mathf.Max(0.001f, dt);
                v.lastPos = np;
                v.walkAmt = Mathf.Lerp(v.walkAmt, Mathf.Clamp01(spdE / Mathf.Max(1.5f, d.spd)), Mathf.Clamp01(dt * 8));
                v.walk += dt * (4f + spdE * 2.2f / Mathf.Max(0.6f, v.baseScale));
                bool windNow = (flags & 2) != 0;
                if (windNow) { if (v.windT == 0 && d.boss) Sfx.Play("bossCharge", 0.7f); v.windT += dt; } else { if (v.windT > 0.12f) v.lunge = 1; v.windT = 0; }
                v.lunge = Mathf.Max(0, v.lunge - dt * 4.5f);
                float windK = Mathf.Clamp01(v.windT / 0.35f);
                v.hitTilt = Mathf.Lerp(v.hitTilt, 0, Mathf.Clamp01(dt * 10));
                v.hitRoll = Mathf.Lerp(v.hitRoll, 0, Mathf.Clamp01(dt * 10));
                float lungeK = Mathf.Sin(Mathf.Clamp01(v.lunge) * Mathf.PI);
                float pitchE = ((flags & 16) != 0 ? 14 : 0) + v.walkAmt * 7 - windK * 13 + lungeK * 20 + v.hitTilt;
                float rollE = Mathf.Sin(v.walk) * 4.5f * v.walkAmt + ((flags & 4) != 0 ? Mathf.Sin(time * 25) * 8 : 0) + v.hitRoll;
                if (d.fly > 0) { pitchE = v.walkAmt * 12 - windK * 10 + lungeK * 14 + v.hitTilt; rollE = Mathf.Sin(time * 1.7f + eb.id) * 6 + v.hitRoll; }
                v.inner.localRotation = Quaternion.Euler(pitchE, yy, rollE);
                // 受击：缩放冲击 + 击退位移
                v.punch = Mathf.Max(0, v.punch - dt * 9);
                v.knock = Vector3.Lerp(v.knock, Vector3.zero, Mathf.Clamp01(dt * 12));
                float pk = v.punch * v.punch;
                float crouch = windK * 0.09f * (d.fly > 0 ? 0.3f : 1);
                v.inner.localScale = new Vector3(1 + pk * 0.07f + crouch * 0.5f, 1 - pk * 0.06f - crouch + lungeK * 0.05f, 1 + pk * 0.07f + crouch * 0.5f) * v.baseScale;
                float bobE = d.fly > 0 ? Mathf.Sin(time * 2.4f + eb.id) * 0.12f : Mathf.Abs(Mathf.Sin(v.walk)) * 0.07f * v.walkAmt * v.baseScale;
                Vector3 fwdE = Quaternion.Euler(0, yy, 0) * Vector3.forward;
                v.inner.localPosition = v.knock + new Vector3(0, bobE, 0) + fwdE * (lungeK * 0.25f - windK * 0.08f) * v.baseScale;
                if (v.jaw != null) v.jaw.localRotation = Quaternion.Euler(windK * 28 + lungeK * 10 + Mathf.Max(0, Mathf.Sin(time * 3 + eb.id)) * 4, 0, 0);
                if (v.head != null && d.fly <= 0) v.head.localRotation = Quaternion.Euler(Mathf.Sin(v.walk * 2) * 3 * v.walkAmt - windK * 8, Mathf.Sin(time * 0.9f + eb.id) * 10 * (1 - windK), 0);
                foreach (var sp in v.spin) sp.Rotate(dt * 90 * (1 + windK * 3), dt * 140 * (1 + windK * 3), 0, Space.Self);
                for (int i = 0; i < v.legs.Count; i++)
                {
                    float ph = v.walk + (i % 2 == 0 ? 0 : Mathf.PI) + (i / 2) * 0.9f;
                    float sw = Mathf.Sin(ph) * 36 * v.walkAmt;
                    v.legs[i].localRotation = Quaternion.Euler(sw - windK * 18, 0, Mathf.Max(0, Mathf.Cos(ph)) * 10 * v.walkAmt * (i % 2 == 0 ? 1 : -1));
                }
                // 首领 / 重型敌人蓄力：脚下红色收缩光环（读招用）
                if (d.boss || d.key == "brute")
                {
                    if (windNow && v.chargeRing == null)
                    {
                        v.chargeMat = Mats.Glow(GameData.Hex(0xff3a2a), 1, false, 3f);
                        v.chargeRing = Models.Ring(v.transform, 1, 0.08f, new Vector3(0, 0.06f, 0), v.chargeMat, 40);
                    }
                    if (v.chargeRing != null)
                    {
                        v.chargeRing.gameObject.SetActive(windNow);
                        if (windNow)
                        {
                            float rr = (d.boss ? 3.2f : 1.6f) * Mathf.Lerp(1.6f, 0.7f, Mathf.Repeat(v.windT * 1.8f, 1));
                            v.chargeRing.localScale = new Vector3(rr, 1, rr);
                            Mats.SetFxColor(v.chargeMat, GameData.Hex(0xff3a2a), 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(time * 18)), 3f);
                            if (d.boss && Random.value < dt * 30) PFX.Emit(PFX.Embers, np + Random.insideUnitSphere.normalized * 2.5f + Vector3.up * 0.3f, Vector3.up * 3, 0.6f, 0.08f, GameData.Hex(0xff5a2a) * 3);
                        }
                    }
                }
                foreach (var r in v.rotors) r.Rotate(0, dt * 1700, 0, Space.Self);
                for (int i = 0; i < v.wings.Count; i++) v.wings[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(time * 18) * 17 * (i == 0 ? 1 : -1));
                if (v.armL != null)
                {
                    bool wind = (flags & 2) != 0;
                    v.armL.localRotation = Quaternion.Euler(wind ? -90 : Mathf.Sin(time * 4) * 17, 0, 0);
                    v.armR.localRotation = Quaternion.Euler(wind ? -90 : -Mathf.Sin(time * 4) * 17, 0, 0);
                }
                if (v.core != null)
                {
                    bool wind = (flags & 2) != 0;
                    float sc = 1 + Mathf.Sin(time * (wind ? 30 : 5)) * (wind ? 0.25f : 0.08f);
                    v.core.localScale = Vector3.one * (d.key == "colossus" ? 1.4f : 1f) * sc;
                }
                if (v.shell != null) { v.shell.Rotate(dt * 20, dt * 35, 0); v.ring1.localRotation = Quaternion.Euler(time * 45, 0, 0); v.ring2.localRotation = Quaternion.Euler(90 + Mathf.Sin(time) * 30, time * 60, 0); }
                v.flash = Mathf.Max(0, v.flash - dt * 7);
                bool windup = (flags & 2) != 0;
                for (int i = 0; i < v.mats.Count; i++)
                {
                    Color em;
                    if (windup && Mathf.Sin(time * 40) > 0) em = Color.Lerp(v.baseEmis[i], Color.white * 0.8f, 0.7f);
                    else if (v.flash > 0) em = Color.Lerp(v.baseEmis[i], Color.white * 0.9f, v.flash * 0.55f);
                    else if ((flags & 32) != 0) em = GameData.Hex(0x5ad8ff) * 0.6f;
                    else if ((flags & 8) != 0) em = GameData.Hex(0xff6a1a) * (0.5f + Mathf.Sin(time * 20) * 0.2f);
                    else em = v.baseEmis[i];
                    Mats.SetEmission(v.mats[i], em);
                }
                if (v.hb != null)
                {
                    float hpk = eb.hp / (float)Mathf.Max(1, eb.mhp);
                    if (hpk < 0.999f)
                    {
                        v.hb.gameObject.SetActive(true); v.hbFill.localScale = new Vector3(Mathf.Max(0.001f, hpk), 1, 1); v.hb.rotation = cam.transform.rotation;
                        if (v.lagK < hpk) v.lagK = hpk; else v.lagK = Mathf.MoveTowards(v.lagK, hpk, dt * (v.punch > 0.01f ? 0.05f : 0.9f));
                        if (v.hbLag != null) v.hbLag.localScale = new Vector3(Mathf.Max(0.001f, v.lagK), 1, 1);
                    }
                    bool mk = b.ph == Phase.Playing && b.left <= 3;
                    v.mark.gameObject.SetActive(mk);
                    if (mk) v.mark.Rotate(0, dt * 170, 0, Space.World);
                }
            }
            foreach (var id in enemyObjs.Keys.ToList()) if (!seen.Contains(id)) { Destroy(enemyObjs[id].gameObject); enemyObjs.Remove(id); }

            // 其他玩家
            var seenP = new HashSet<int>();
            foreach (var pb in b.players)
            {
                if (pb.id == myId) continue;
                seenP.Add(pb.id);
                var pa = a.Player(pb.id) ?? pb;
                PlayerView v;
                if (!playerObjs.TryGetValue(pb.id, out v) || v.cid != pb.c)
                {
                    if (v != null) Destroy(v.gameObject);
                    v = Models.Player(pb.c, pb.n); playerObjs[pb.id] = v;
                    if (!Pvp && v.GetComponent<CharHDRig>() != null) Models.SetHDGun(v, true);   // 肉鸽：凯恩拿巨型左轮
                    if (Pvp) AddHitboxes(v, pb.id);
                }
                var ka = v.kaneAnim;
                if (ka != null)
                {   // 骨架动作：死了先播 2.2 秒倒地再消失；血量掉了播受击
                    ka.dead = pb.dead; v.gameObject.SetActive(!pb.dead || ka.DeadT < 2.6f);
                    if (!pb.dead && v.lastHp >= 0 && pb.hp < v.lastHp) ka.Hit();
                    v.lastHp = pb.dead ? -1 : pb.hp;
                }
                else v.gameObject.SetActive(!pb.dead);
                v.transform.position = new Vector3(Mathf.Lerp(pa.x, pb.x, k), Mathf.Lerp(pa.y, pb.y, k), Mathf.Lerp(pa.z, pb.z, k));
                float y = Mathf.LerpAngle(v.inner.localEulerAngles.y, pb.yaw * Mathf.Rad2Deg, Mathf.Clamp01(dt * 15));
                v.crouchK = Mathf.MoveTowards(v.crouchK, pb.cr ? 1 : 0, dt * 6);
                float ck = Mathf.SmoothStep(0, 1, v.crouchK);
                float tilt = ka != null ? 0 : 10 * ck, sink = ka != null ? 0 : -0.34f * ck;   // 骨架动作自己会蹲
                v.inner.localRotation = Quaternion.Euler(pb.dn ? -90 : tilt, y, 0);
                v.inner.localPosition = new Vector3(0, pb.dn ? 0.3f : sink, 0);   // 蹲姿：身体下沉、微微前倾，双腿前屈
                v.head.localRotation = Quaternion.Euler(-pb.pitch * Mathf.Rad2Deg, 0, 0);
                // 走路动画
                var wp = v.transform.position; float spd = new Vector2(wp.x - v.lastPos.x, wp.z - v.lastPos.z).magnitude / Mathf.Max(0.001f, dt);
                v.lastPos = wp;
                v.walkAmt = Mathf.Lerp(v.walkAmt, Mathf.Clamp01(spd / 6f), Mathf.Clamp01(dt * 8));
                v.walk += spd * dt * 1.7f;
                float sw = Mathf.Sin(v.walk) * 38 * v.walkAmt;
                if (v.legL != null) { v.legL.localRotation = Quaternion.Euler(sw * (1 - 0.5f * ck) - 62 * ck, 0, 0); v.legR.localRotation = Quaternion.Euler(-sw * (1 - 0.5f * ck) - 48 * ck, 0, 0); }
                Models.AnimatePlayer(v, spd, dt, time);
                if (v.gun != null) v.gun.localRotation = Quaternion.Euler(-pb.pitch * Mathf.Rad2Deg * 0.8f, 0, 0);
                if (v.armL != null) { v.armL.localRotation = Quaternion.Euler(-pb.pitch * Mathf.Rad2Deg * 0.8f, 0, 0); v.armR.localRotation = v.armL.localRotation; }
                UpdateRemoteWeapon(v, pb, dt);
                if (Pvp) PvpRemoteExtras(v, pb, dt);
                foreach (var r in v.GetComponentsInChildren<Renderer>(true)) r.enabled = !pb.inv || Mathf.Sin(time * 30) > 0.6f;
            }
            foreach (var id in playerObjs.Keys.ToList()) if (!seenP.Contains(id)) { Destroy(playerObjs[id].gameObject); playerObjs.Remove(id); }
            UpdateOutlines();

            var L = latest;
            float age = Time.time - L.time;
            // 敌方子弹（外推）
            var seenB = new HashSet<int>();
            foreach (var q in L.pr)
            {
                seenB.Add(q.id);
                Transform o;
                if (!projObjs.TryGetValue(q.id, out o) && q.kind >= 10) { o = Models.Nade(q.kind - 10); projObjs[q.id] = o; }
                if (o == null)
                {
                    var col = q.kind == 1 ? GameData.Hex(0x3dd8ff) : q.kind == 2 ? GameData.Hex(0xff3dd0) : GameData.Hex(0x9dff3d);
                    o = Models.Sph(null, q.r, 0, 0, 0, Mats.Glow(col));
                    Models.Sph(o, 0.9f, 0, 0, 0, Mats.Glow(col, 0.18f)).localScale = Vector3.one * 1.35f;
                    projObjs[q.id] = o;
                    if (new Vector2(q.x - pos.x, q.z - pos.z).magnitude < 40) Sfx.Play("enemyShot", 0.5f);
                }
                o.position = new Vector3(q.x + q.vx * age, q.y + q.vy * age - (q.kind >= 10 ? 9.5f * age * age : 0), q.z + q.vz * age);
                if (q.kind >= 10) o.rotation = Quaternion.Euler(Time.time * 400 + q.id, Time.time * 250, 0);
            }
            foreach (var id in projObjs.Keys.ToList()) if (!seenB.Contains(id)) { Destroy(projObjs[id].gameObject); projObjs.Remove(id); }

            var seenK = new HashSet<int>();
            foreach (var q in L.pk)
            {
                seenK.Add(q.id);
                Transform o;
                if (!pickupObjs.TryGetValue(q.id, out o)) { o = Models.Pickup(); pickupObjs[q.id] = o; }
                o.position = new Vector3(q.x, 0.7f + Mathf.Sin(time * 3 + q.id) * 0.15f, q.z);
                o.rotation = Quaternion.Euler(0, time * 115, 0);
            }
            foreach (var id in pickupObjs.Keys.ToList()) if (!seenK.Contains(id)) { Destroy(pickupObjs[id].gameObject); pickupObjs.Remove(id); }

            var seenT = new HashSet<int>();
            foreach (var q in L.tu)
            {
                seenT.Add(q.id);
                Transform o;
                if (!turretObjs.TryGetValue(q.id, out o)) { o = Models.Turret(); turretObjs[q.id] = o; }
                o.position = new Vector3(q.x, 0, q.z);
                var head = o.Find("head");
                if (head != null) { head.localRotation = Quaternion.Euler(0, time * 170, 0); head.localPosition = new Vector3(0, 1.7f + Mathf.Sin(time * 4) * 0.08f, 0); }
            }
            foreach (var id in turretObjs.Keys.ToList()) if (!seenT.Contains(id)) { Destroy(turretObjs[id].gameObject); turretObjs.Remove(id); }

            while (markerObjs.Count < L.mk.Count) markerObjs.Add(Models.SpawnMarker());
            for (int i = 0; i < markerObjs.Count; i++)
            {
                bool on = i < L.mk.Count;
                markerObjs[i].gameObject.SetActive(on);
                if (!on) continue;
                var m = L.mk[i];
                markerObjs[i].position = new Vector3(m.x, 0, m.z);
                float s = (m.boss ? 3 : 1) * (1 + (1 - m.t) * 0.8f);
                markerObjs[i].localScale = new Vector3(s, 1, s);
            }
        }

        void FlashEnemy(int id) { EnemyView v; if (enemyObjs.TryGetValue(id, out v)) { v.flash = Mathf.Max(v.flash, 0.6f); v.punch = Mathf.Max(v.punch, 0.6f); } }

        void ClearEntities()
        {
            foreach (var v in enemyObjs.Values) if (v != null) Destroy(v.gameObject);
            foreach (var v in playerObjs.Values) if (v != null) Destroy(v.gameObject);
            foreach (var d in new[] { projObjs, pickupObjs, turretObjs }) { foreach (var t in d.Values) if (t != null) Destroy(t.gameObject); d.Clear(); }
            foreach (var t in markerObjs) if (t != null) Destroy(t.gameObject);
            enemyObjs.Clear(); playerObjs.Clear(); markerObjs.Clear();
            dmgNums.Clear(); feed.Clear(); Decals.Clear();
        }

        // ================= 事件 =================
        void HandleEvent(Ev e)
        {
            switch (e.k)
            {
                case EvK.Dmg:
                    if (e.p == myId) AddDmgNumber(new Vector3(e.x, e.y, e.z), e.v, (e.f & 1) != 0, (e.f & 2) != 0, (e.f & 4) != 0);
                    FlashEnemy(e.e);
                    break;
                case EvK.Kill:
                    {
                        var d = GameData.Enemies[e.t];
                        bool elite = (e.f & 8) != 0;
                        var p = new Vector3(e.x, e.y + 0.8f, e.z);
                        var kc = elite ? GameData.Hex(0xffd23d) : d.color;
                        Effects.Burst(p, kc, d.boss ? 60 : 16, d.boss ? 14 : 7, d.boss ? 0.4f : 0.14f, d.boss ? 1.4f : 0.7f);
                        EnemyView gv;
                        if (enemyObjs.TryGetValue(e.e, out gv)) Effects.Gibs(gv, (p - pos).normalized, kc);
                        if (d.key == "bomber") { } else Effects.FlashLight(p, kc, d.boss ? 30 : 6, d.boss ? 8 : 2.5f, 0.2f);
                        if (d.boss) { Effects.Explosion(p + Vector3.up, 8, d.color, false); shake = 1; }
                        float dv = Mathf.Clamp(1 - Vector3.Distance(p, pos) / 50, 0.15f, 1);
                        Sfx.Play("enemyDie", dv); Sfx.Play("gib", dv * 0.7f);
                        if (d.boss) Sfx.Play("bossDie", 1);
                        if (e.p == myId)
                        {
                            Sfx.Play("kill", 0.5f); Sfx.Play("killConfirm", 0.8f); killMarkT = 0.45f; hitPop = 1;
                            if (hitmarkerHead && hitmarkerT > 0) Sfx.Play("headKill", 0.7f);
                            if (cid == C.Gunslinger) killRateT = 2;
                            if (cid == C.Sniper && (e.f & 2) != 0) ammo = Mathf.Min(MagSize(), ammo + 1);
                        }
                        break;
                    }
                case EvK.Shot:
                    if (Pvp) { PvpShotEvent(e); break; }
                    if ((e.p != myId || (e.f & 64) != 0) && e.pts != null)
                    {
                        var pl = latest != null ? latest.Player(e.p) : null;
                        var c = GameData.Chars[pl != null ? pl.c : 0];
                        var from = new Vector3(e.x, e.y, e.z);
                        bool ph = (e.f & 16) != 0;
                        foreach (var end in e.pts) Effects.Tracer(from, end, ph ? GameData.Hex(0xd08aff) : c.color, c.gun.kind == GunKind.Sniper ? 0.05f : 0.025f, c.gun.kind == GunKind.Sniper ? 0.25f : 0.07f);
                        if (e.p != myId) Sfx.Play(Sfx.GunSound(c.gun.kind), Mathf.Clamp(1 - Vector3.Distance(from, pos) / 60, 0.08f, 0.6f));
                    }
                    break;
                case EvK.Melee:
                    if (e.p != myId)
                    {
                        PlayerView mv;
                        if (playerObjs.TryGetValue(e.p, out mv))
                        {
                            var kd = Knives.All[Mathf.Clamp(e.t, 0, Knives.All.Length - 1)];
                            mv.swingDur = mv.swingT = (e.v == 1 ? kd.heavy : kd.light).interval; mv.swingK = e.v + (mv.swingK >= 2 ? 0 : 2) * 0;
                            Sfx.Play(kd.id == 3 ? "saberSwing" : e.v == 1 ? "knifeHeavy" : "knifeSwing", Mathf.Clamp(1 - Vector3.Distance(mv.transform.position, pos) / 40, 0.05f, 0.5f));
                        }
                    }
                    break;
                case EvK.Hurt:
                    if (e.p == myId)
                    {
                        hurtFlash = Mathf.Clamp(e.v / 25f, 0.35f, 1);
                        AddHurtDir(e.x, e.z);
                        shake = Mathf.Max(shake, Mathf.Clamp(e.v / 30f, 0.15f, 0.6f));
                        Sfx.Play("hurt");
                    }
                    break;
                case EvK.Boom:
                    {
                        bool ring = (e.f & 32) != 0;
                        Color col = e.col.a > 0 ? (Color)e.col : (ring ? GameData.Hex(0xff5a2a) : GameData.Hex(0xff8a3d));
                        Effects.Explosion(new Vector3(e.x, e.y, e.z), e.r, col, ring);
                        float d = new Vector2(e.x - pos.x, e.z - pos.z).magnitude;
                        shake = Mathf.Max(shake, Mathf.Clamp01(1 - d / (e.r * 3 + 8)) * (ring ? 0.9f : 0.6f));
                        Sfx.Play("boom", Mathf.Clamp(1 - d / 60, 0.1f, 1));
                        break;
                    }
                case EvK.Chain:
                    if (e.pts != null && e.pts.Count > 1) { Effects.Lightning(e.pts, (e.f & 2) != 0 ? GameData.Hex(0xb8fff0) : (e.f & 1) != 0 ? GameData.Hex(0x3dffb0) : GameData.Hex(0x7af0ff)); Sfx.Play("zap", (e.f & 1) != 0 ? 0.25f : (e.f & 2) != 0 ? 0.4f : 0.6f); }
                    if ((e.f & 2) != 0 && e.p == myId && e.v > 0 && GunSlot) ammo = Mathf.Min(MagSize(), ammo + e.v);
                    break;
                case EvK.Tele: Effects.Telegraph(e.x, e.z, e.r, e.a); if (e.r > 5) Sfx.Play("tele"); break;
                case EvK.Tp: if (e.p == myId) TeleportTo(new Vector3(e.x, e.y, e.z), e.a); break;
                case EvK.Banner: ShowBanner(e.text, e.sub); Sfx.Play("banner"); break;
                case EvK.Msg: AddFeed(e.text); break;
                case EvK.Skill:
                    Sfx.Play("skill");
                    if (e.t == C.Shotgun) Effects.Burst(new Vector3(e.x + e.a * 10, 1, e.z + e.b * 10), GameData.Hex(0x4da3ff), 20, 10, 0.15f, 0.6f);
                    if (e.t == C.Gunslinger && e.p == myId) { ammo = MagSize(); reloadT = 0; }
                    break;
                case EvK.Downed: if (e.p == myId) Sfx.Play("downed"); break;
                case EvK.Revived: if (e.p == myId) Sfx.Play("revive"); break;
                case EvK.Pickup: if (e.p == myId) Sfx.Play("pickup"); break;
                case EvK.Splash: Effects.Burst(new Vector3(e.x, 0.2f, e.z), GameData.Hex(0xff3dd0), 6, 4, 0.12f, 0.4f); break;
                case EvK.Roar: Sfx.Play("roar", 0.4f); Sfx.Play("bossRoar", 0.8f); shake = Mathf.Max(shake, 0.35f); break;
                case EvK.PKill: case EvK.Flash: case EvK.Bounce: case EvK.Money: case EvK.PHit: case EvK.Util: PvpEvent(e); break;
                case EvK.GameOver: Sfx.Play("lose"); break;
                case EvK.Victory: Sfx.Play("win"); break;
            }
        }

        void OnApplicationQuit() { Cleanup(); }
    }
}
