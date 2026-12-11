// 裂隙小队 · 开发用自动截图：命令行带 -riftshot <目录> 时自动开局、瞄准、开火并截图后退出。
// 正常游玩不会触发。
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        bool meleeHeavyBot; int botSwings, botMeleeHits; string shotDir; bool autoMode, autoFire, autoAds; int autoChar = -1; int playFloors; Vector3 autoMoveDir;
        public bool AutoMode { get { return autoMode; } }

        // 射速自检：在不同帧率 / 掉帧抖动 / 松开扳机的情况下，模拟按住扳机 20 秒，比较实际射速与理论射速
        static void RateCheck()
        {
            var sb = new System.Text.StringBuilder(); bool allOk = true; var rnd = new System.Random(7);
            foreach (float fps in new[] { 30f, 45f, 60f, 144f, -1f })
                foreach (float rate in new[] { 9f, 16.2f, 25.2f, 32f, 50f })
                {
                    float t = 0, cdNew = 0, cdOld = 0; int nNew = 0, nOld = 0; float held = 0;
                    while (t < 20f)
                    {
                        float dt = fps > 0 ? 1f / fps : (float)(1.0 / (25 + rnd.NextDouble() * 115));   // -1 = 25~140 帧随机抖动
                        t += dt; cdNew -= dt; cdOld -= dt;
                        bool want = (t % 3f) < 2.6f;   // 每 3 秒松开扳机 0.4 秒
                        if (want) held += dt;
                        // 旧算法：冷却重置，每帧最多一发
                        if (want && cdOld <= 0) { cdOld = 1 / rate; nOld++; }
                        // 新算法：冷却累加，一帧可补多发
                        if (!want) { if (cdNew < 0) cdNew = 0; }
                        else for (int s = 0; s < 6 && cdNew <= 0; s++) { cdNew = NextCooldown(cdNew, rate); nNew++; }
                    }
                    float ideal = held * rate, rNew = nNew / ideal, rOld = nOld / ideal;
                    bool ok = rNew > 0.97f && rNew < 1.06f; allOk &= ok;
                    sb.AppendLine(string.Format("[RateCheck] fps={0,4} rate={1,5:0.0}/s  new={2:0.000}  old={3:0.000}  {4}", fps < 0 ? "jit" : fps.ToString("0"), rate, rNew, rOld, ok ? "OK" : "FAIL"));
                }
            sb.AppendLine("[RateCheck] result=" + (allOk ? "PASS" : "FAIL"));
            Debug.Log(sb.ToString());
        }

        void CheckAutoShot()
        {
            if (CheckLab()) return;
            var args = System.Environment.GetCommandLineArgs();
            foreach (var a in args) if (a == "-riftratecheck") { RateCheck(); Application.Quit(); return; }
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-riftqa") { System.IO.File.WriteAllText(args[i + 1], QA.Run(this)); Application.Quit(); return; }
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-riftsfxdump") { Sfx.DumpGuns(args[i + 1]); Application.Quit(); return; }
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-riftshot" || args[i] == "-riftplay" || args[i] == "-riftlab") AudioListener.volume = 0;   // 自动测试全程静音（不影响玩家音量设置）
                if (args[i] == "-riftshot") shotDir = args[i + 1];
                if (args[i] == "-riftchar") int.TryParse(args[i + 1], out autoChar);
                if (args[i] == "-riftplay") { int.TryParse(args[i + 1], out playFloors); Save.Load(); Save.D.knife = System.Diagnostics.Process.GetCurrentProcess().Id % Knives.All.Length; }
            }
            if (playFloors > 0) { autoMode = true; StartCoroutine(AutoPlay()); return; }
            if (string.IsNullOrEmpty(shotDir)) return;
            autoMode = true;
            Directory.CreateDirectory(shotDir);
            StartCoroutine(AutoRun());
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, name + ".png"));
            yield return null; yield return null;
        }

        void GodMode()
        {
            if (host == null) return;
            foreach (var p in host.sim.players.Values) { p.hp = p.stats.maxHp; p.downed = false; p.dead = false; }
        }

        void AimAtNearest()
        {
            if (latest == null || latest.en.Count == 0) return;
            var e = latest.en.OrderBy(q => (new Vector3(q.x, q.y, q.z) - pos).sqrMagnitude).First();
            var d = new Vector3(e.x, e.y + GameData.Enemies[e.type].headY * 0.7f, e.z) - (pos + Vector3.up * EYE);
            yaw = Mathf.Atan2(d.x, d.z);
            pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude);
        }

        void JumpFloor(int floor)
        {
            if (host == null) return;
            host.sim.floor = floor - 1;
            typeof(Sim).GetMethod("NextFloor", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(host.sim, null);
        }

        // ===== 自动试玩：机器人按正常规则打若干层，记录每层耗时、补血次数、卡住的敌人、异常 =====
        IEnumerator AutoPlay()
        {
            {
                var a0 = System.Environment.GetCommandLineArgs(); int pm = 0, pmap = 2, need = 2; float dur = 150; string mpp = "host";
                for (int i = 0; i < a0.Length - 1; i++)
                {
                    if (a0[i] == "-riftpvp") int.TryParse(a0[i + 1], out pm);
                    if (a0[i] == "-riftpvpmap") int.TryParse(a0[i + 1], out pmap);
                    if (a0[i] == "-riftpvpshot") pvpShotDir = a0[i + 1];
                    if (a0[i] == "-riftn") int.TryParse(a0[i + 1], out need);
                    if (a0[i] == "-rifttime") float.TryParse(a0[i + 1], out dur);
                    if (a0[i] == "-riftmp") mpp = a0[i + 1];
                }
                if (pm > 0) { if (autoChar >= 0) selChar = autoChar; yield return new WaitForSeconds(1f); yield return PvpBotRun(mpp, pm, pmap, need, dur); yield break; }
                // 房间码联机自测：-riftrelay host|join <房间码文件>
                string rr = null, rf = null; for (int i = 0; i < a0.Length - 2; i++) if (a0[i] == "-riftrelay") { rr = a0[i + 1]; rf = a0[i + 2]; }
                if (rr != null) { yield return RelaySelfTest(rr, rf); yield break; }
            }
            int errors = 0; var errList = new System.Collections.Generic.List<string>();
            Application.logMessageReceived += (msg, st, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) { errors++; if (errList.Count < 6) errList.Add(msg + " @ " + (st ?? "").Split('\n')[0]); }
            };
            if (autoChar >= 0) selChar = autoChar;
            yield return new WaitForSeconds(1f);
            var av = System.Environment.GetCommandLineArgs();
            string mp = null; for (int i = 0; i < av.Length - 1; i++) if (av[i] == "-riftmp") mp = av[i + 1];
            if (mp == "host")
            {
                // 联机测试：本机开房，等另一个实例连进来再开始
                StartHost(); float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 60 && (latest == null || latest.players.Count < 2)) yield return null;
                Debug.Log("[RiftPlay] mp host sees players=" + (latest != null ? latest.players.Count : 0));
                Send(new ClientMsg { t = Msg.Start });
            }
            else if (mp == "join")
            {
                joinIp = "127.0.0.1"; yield return new WaitForSeconds(3f); StartJoin(); float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 30 && (latest == null || me == null)) yield return null;
                Debug.Log("[RiftPlay] mp client joined id=" + myId + " ok=" + (me != null));
            }
            else StartSolo();
            Time.timeScale = mp == null ? 2f : 1f;   // 联机时两边都用正常速度
            int startFl = 1;
            for (int i = 0; i < av.Length - 1; i++) if (av[i] == "-riftstart") int.TryParse(av[i + 1], out startFl);
            if (startFl > 1) { Sim.testGod = true; yield return new WaitForSeconds(1f); JumpFloor(startFl); }
            // 流派测试：-riftflow <流派> [-riftgrant N]：开局直接给 N 张该流派的卡（含进阶卡），之后选卡也优先选这个流派
            string flow = null; int grant = 0;
            for (int i = 0; i < av.Length - 1; i++) { if (av[i] == "-riftflow") flow = av[i + 1]; if (av[i] == "-riftgrant") int.TryParse(av[i + 1], out grant); }
            if (flow != null && grant > 0 && host != null)
            {
                yield return new WaitForSeconds(0.5f);
                var sp = host.sim.players[myId]; int guard = 0;
                while (sp.ups.Count < grant && guard++ < 400)
                {
                    var cand = Enumerable.Range(0, GameData.Upgrades.Count).Where(i => { var u = GameData.Upgrades[i]; return u.tag == flow && (u.only < 0 || u.only == sp.c) && sp.ups.Count(x => x == i) < u.max && (string.IsNullOrEmpty(u.req) || sp.ups.Contains(GameData.UpgradeIndex(u.req))); }).ToList();
                    if (cand.Count == 0) break;
                    sp.ups.Add(cand[Random.Range(0, cand.Count)]);
                }
                host.sim.Recalc(sp); sp.hp = sp.stats.maxHp;
                Debug.Log("[RiftPlay] flow=" + flow + " granted " + string.Join(",", sp.ups.Select(i => GameData.Upgrades[i].id).ToArray()));
            }
            float tStart = Time.time, floorT = Time.time; int lastFloor = -1, heals = 0, floorHeals = 0, stuckLogged = 0, upgrades = 0;
            float strafeT = 0, strafe = 1, lowestHpK = 1; string lastLayout = "";
            var lastSeen = new System.Collections.Generic.Dictionary<int, Vector4>(); // x,z,time,flagged
            var sb = new System.Text.StringBuilder();
            string cname = GameData.Chars[selChar].name;
            while (Time.time - tStart < 1500)
            {
                yield return null;
                if (latest == null || me == null || map == null) continue;
                if (latest.fl != lastFloor)
                {
                    if (lastFloor > 0) sb.AppendFormat("  floor {0} [{4}]: {1:0}s heals={2} lowestHp={3:0}%\n", lastFloor, Time.time - floorT, floorHeals, lowestHpK * 100, lastLayout);
                    lastLayout = map.layout;
                    lastFloor = latest.fl; floorT = Time.time; floorHeals = 0; lowestHpK = 1; lastSeen.Clear();
                }
                if (latest.fl > playFloors || latest.ph == Phase.GameOver || latest.ph == Phase.Victory) break;
                if (startFl > 1) GodMode();   // 跳关测试只看地图 / 敌人能不能正常打完，不看难度
                if (latest.ph == Phase.Upgrade)
                {
                    autoFire = false; autoMoveDir = Vector3.zero;
                    if (me.offers != null && pickedFloor != latest.fl)
                    {
                        int pick = Random.Range(0, me.offers.Count);
                        if (flow != null) for (int q = 0; q < me.offers.Count; q++) if (GameData.Upgrades[me.offers[q]].tag == flow) { pick = q; break; }
                        PickUpgrade(pick); upgrades++;
                    }
                    continue;
                }
                // 补血：低于 25% 记一次（用来衡量难度），保证测试能继续
                if (host != null)
                    foreach (var sp in host.sim.players.Values)
                    {
                        float k = sp.hp / Mathf.Max(1, sp.stats.maxHp);
                        lowestHpK = Mathf.Min(lowestHpK, k);
                        if (k < 0.25f || sp.downed) { sp.hp = sp.stats.maxHp; sp.downed = false; sp.dead = false; heals++; floorHeals++; }
                    }
                if (Time.time - floorT > 240) { sb.AppendFormat("  floor {0}: TIMEOUT [{5}] enemies={1} wave={2}/{3} queue={4} player=({6:0},{7:0}) at: {8}\n", latest.fl, latest.en.Count, latest.wv, latest.wvs, host.sim.spawnQueue.Count, map.layout, pos.x, pos.z, string.Join(" ", latest.en.Select(q => GameData.Enemies[q.type].key + "(" + q.x.ToString("0") + "," + q.z.ToString("0") + "," + q.y.ToString("0") + ")").ToArray())); JumpFloor(latest.fl + 1); floorT = Time.time; continue; }
                // 卡住检测：非飞行敌人 8 秒移动不到 0.6 米、且离玩家 > 6 米
                foreach (var e in latest.en)
                {
                    var d = GameData.Enemies[e.type];
                    Vector4 ls;
                    if (!lastSeen.TryGetValue(e.id, out ls)) { lastSeen[e.id] = new Vector4(e.x, e.z, Time.time, 0); continue; }
                    if (new Vector2(e.x - ls.x, e.z - ls.y).magnitude > 0.6f) { lastSeen[e.id] = new Vector4(e.x, e.z, Time.time, 0); continue; }
                    if (ls.w == 0 && Time.time - ls.z > 8 && d.fly <= 0 && d.spd > 0.5f && !d.boss && new Vector2(e.x - pos.x, e.z - pos.z).magnitude > (d.pref > 0 ? 30 : 6))   // 远程怪在 30 米内站桩射击是正常行为，和 Sim.CheckStuck 判定一致
                    {
                        lastSeen[e.id] = new Vector4(ls.x, ls.y, ls.z, 1);
                        if (stuckLogged++ < 12) sb.AppendFormat("  STUCK? floor {0} {1} at ({2:0.0},{3:0.0}) player ({4:0.0},{5:0.0})\n", latest.fl, d.key, e.x, e.z, pos.x, pos.z);
                    }
                }
                // 选目标：最近且有视线的敌人
                EnemyState best = default(EnemyState); float bd = 1e9f; bool has = false;
                foreach (var e in latest.en)
                {
                    float dd = new Vector2(e.x - pos.x, e.z - pos.z).sqrMagnitude;
                    bool los = !GameData.SegBlocked(pos.x, pos.z, e.x, e.z, map.obs, Mathf.Max(0.5f, e.y + 0.6f));
                    if (!los) dd *= 6;
                    if (dd < bd) { bd = dd; best = e; has = true; }
                }
                float dt = Time.deltaTime;
                strafeT -= dt; if (strafeT <= 0) { strafeT = Random.Range(0.8f, 2f); strafe = -strafe; }
                if (has)
                {
                    var ed = GameData.Enemies[best.type];
                    var tgt = new Vector3(best.x, best.y + ed.headY * 0.75f, best.z) + Random.insideUnitSphere * 0.15f;
                    var dv = tgt - (pos + Vector3.up * EYE);
                    float wy = Mathf.Atan2(dv.x, dv.z), wp = Mathf.Atan2(dv.y, new Vector2(dv.x, dv.z).magnitude);
                    yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, wy * Mathf.Rad2Deg, Mathf.Clamp01(dt * 9)) * Mathf.Deg2Rad;
                    pitch = Mathf.Lerp(pitch, wp, Mathf.Clamp01(dt * 9));
                    float err = Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, wy * Mathf.Rad2Deg));
                    float dist = new Vector2(dv.x, dv.z).magnitude;
                    bool los = !GameData.SegBlocked(pos.x, pos.z, best.x, best.z, map.obs, Mathf.Max(0.5f, best.y + 0.6f));
                    autoFire = los && err < 4 && dist < 45;
                    // 近战测试：贴脸切刀，拉开切回枪
                    if (slot == 0 && dist < 2.6f && los && reloadT <= 0) SwitchSlot(1);
                    else if (slot == 1 && dist > 5.5f) SwitchSlot(0);
                    if (slot == 1) { autoFire = err < 25 && dist < MyKnife.light.reach + 0.8f; meleeHeavyBot = Random.value < 0.3f; }
                    var to = new Vector3(dv.x, 0, dv.z).normalized; var side = new Vector3(to.z, 0, -to.x) * strafe;
                    autoMoveDir = (side + (dist < 7 ? -to : dist > 22 || !los ? to : Vector3.zero)).normalized;
                    if (ammo <= 0) StartReload();
                    if (me.cd <= 0 && latest.en.Count >= 3 && dist < 20 && los) UseSkill();
                    if (dist < 4 && Random.value < dt * 2) TryDash();
                }
                else { autoFire = false; autoMoveDir = (-new Vector3(pos.x, 0, pos.z)).normalized * (new Vector2(pos.x, pos.z).magnitude > 4 ? 1 : 0); if (ammo < MagSize()) StartReload(); }
            }
            Time.timeScale = 1;
            var L = latest;
            var mp2 = L != null ? L.players.FirstOrDefault(q => q.id == myId) : null; var mpS = mp2;
            Debug.Log("[RiftPlay] mp=" + (mp ?? "solo") + " flow=" + (flow ?? "-") + " ups=" + (mp2 != null ? string.Join(",", mp2.ups.Select(i => GameData.Upgrades[i].id).ToArray()) : "?") + " dmgMul=" + myStats.dmgMul.ToString("0.00") + " rateMul=" + myStats.rateMul.ToString("0.00") + " maxHp=" + myStats.maxHp);
            Debug.Log("[RiftPlay] char=" + selChar + " " + cname + " reached floor " + (L != null ? L.fl : -1) + " phase=" + (L != null ? L.ph.ToString() : "?") +
                " time=" + (Time.time - tStart).ToString("0") + "s kills=" + (mp2 != null ? mp2.k : -1) + " dmg=" + (mp2 != null ? mp2.dmg : -1) + " heals=" + heals + " knife=" + MyKnife.name + " swings=" + botSwings + " meleeHits=" + botMeleeHits + " upgrades=" + upgrades + " stuck=" + stuckLogged + " errors=" + errors + "\n" + sb +
                string.Join("\n", errList.ToArray()));
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
        IEnumerator AutoRun()
        {
            if (autoChar >= 0) selChar = autoChar;
            yield return new WaitForSeconds(1.5f);
            yield return Shot("01_menu");
            StartSolo();
            float t0 = Time.time;
            while (Time.time - t0 < 2.5f) { GodMode(); yield return null; }
            yield return Shot("02_spawn");
            yaw += Mathf.PI * 0.75f;
            yield return null;
            yield return Shot("03_look");
            // 等敌人出现
            t0 = Time.time;
            while (Time.time - t0 < 12f && (latest == null || latest.en.Count == 0)) { GodMode(); yield return null; }
            t0 = Time.time;
            while (Time.time - t0 < 2.5f) { GodMode(); yield return null; }
            AimAtNearest();
            yield return Shot("04_enemies");
            // 开火
            t0 = Time.time; int n = 0;
            while (Time.time - t0 < 1.6f)
            {
                GodMode(); AimAtNearest();
                autoFire = true;
                yield return null;
                if (++n == 6) yield return Shot("05_firing");
            }
            autoFire = false;
            autoAds = true;
            t0 = Time.time;
            while (Time.time - t0 < 0.5f) { GodMode(); AimAtNearest(); yield return null; }
            yield return Shot("06_ads");
            autoAds = false;
            JumpFloor(6);
            t0 = Time.time;
            while (Time.time - t0 < 2.5f) { GodMode(); yield return null; }
            yield return Shot("07_act2");
            JumpFloor(11);
            t0 = Time.time;
            while (Time.time - t0 < 2.5f) { GodMode(); yield return null; }
            yaw += Mathf.PI * 0.5f;
            yield return Shot("08_act3");
            JumpFloor(5);
            t0 = Time.time;
            while (Time.time - t0 < 5f) { GodMode(); yield return null; }
            AimAtNearest();
            yield return Shot("09_boss");
            // 强化界面
            host.sim.floor = 1;
            foreach (var e in host.sim.enemies.Values.ToList()) host.sim.enemies.Remove(e.id);
            host.sim.spawnQueue.Clear();
            host.sim.wave = host.sim.waves;
            t0 = Time.time;
            while (Time.time - t0 < 8f && (latest == null || latest.ph != Phase.Upgrade)) { GodMode(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            yield return Shot("10_upgrade");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
