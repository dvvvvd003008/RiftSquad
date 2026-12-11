// 裂隙小队 · PVP 自动测试机器人（只用于私下自动化测试，正式游戏没有机器人）：
// -riftplay 1 -riftmp host|join -riftpvp <模式 1 团队 2 单挑 3 死斗> [-riftpvpmap N] [-riftn 人数] [-rifttime 秒]
using System.Collections;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        public int botPvpHits, botPvpShots;

        public static string pvpShotDir;
        // 开发用：截买枪（退款标记）、对局中设置菜单、转视角动态模糊
        System.Collections.IEnumerator PvpUiShots()
        {
            System.Action<string> Cap = nm => { System.IO.Directory.CreateDirectory(pvpShotDir); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(pvpShotDir, nm + ".png")); };
            while (latest == null || me == null || latest.ph != Phase.Buy) yield return null;
            yield return new WaitForSeconds(1.2f);
            buyOpen = true;
            Send(new ClientMsg { t = Msg.Buy, i = me.money >= 2700 ? 5 : 2 });
            Send(new ClientMsg { t = Msg.Buy, i = Sim.BuyKevlar });
            yield return new WaitForSeconds(0.8f);
            Cap("ui_buy_refund");
            yield return new WaitForSeconds(0.3f);
            buyOpen = false;
            while (latest.ph != Phase.Round) yield return null;
            yield return new WaitForSeconds(3f);
            pauseOpen = true; settingsOpen = true; settingsTab = 1;
            yield return new WaitForSeconds(0.4f); Cap("ui_comfort");
            yield return new WaitForSeconds(0.3f); settingsOpen = false;
            yield return new WaitForSeconds(0.4f); Cap("ui_pause_pvp");
            yield return new WaitForSeconds(0.3f); pauseOpen = false;
            yield return new WaitForSeconds(1f);
            Cap("ui_blur_still");
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < 6; i++) { yaw += 0.09f; if (i == 5) Cap("ui_blur_turn"); yield return null; }
        }
        // 远端凯恩检查：每 2.5 秒用一台临时相机拍一次别的客户端里的凯恩，并记录武器 / 手臂 IK 状态
        public static int remoteKaneBad, remoteKaneSeen;
        System.Collections.IEnumerator WatchRemoteKane()
        {
            var go = new GameObject("watchCam"); var wc = go.AddComponent<Camera>(); wc.enabled = false; wc.fieldOfView = 40; wc.nearClipPlane = 0.05f;
            int n = 0; var seenW = new System.Collections.Generic.HashSet<int>();
            while (true)
            {
                yield return new WaitForSeconds(2.5f);
                yield return new WaitForEndOfFrame();   // 等 LateUpdate（骨架动作 / IK）跑完再量、再拍
                if (latest == null) continue;
                foreach (var pb in latest.players)
                {
                    if (pb.id == myId || pb.dead || pb.c != C.Gunslinger) continue;
                    PlayerView v; if (!playerObjs.TryGetValue(pb.id, out v) || v == null) continue;
                    var hd = v.GetComponent<CharHDRig>(); if (hd == null) continue;
                    int wid = pb.slot == 0 ? pb.wP : pb.slot == 2 ? pb.wS : -1;
                    int rn = 0; float sz = 0;
                    if (v.gunModel != null) foreach (var r in v.gunModel.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) { rn++; sz = Mathf.Max(sz, r.bounds.size.magnitude); }
                    bool gunOn = v.gunModel != null && v.gunModel.gameObject.activeInHierarchy;
                    float handErr = gunOn && hd.hasGrip ? Vector3.Distance(hd.handR.position, v.gunModel.TransformPoint(hd.gripR)) : -1;
                    float armDrop = Vector3.Dot(hd.handR.position - hd.upR.position, v.inner.up);   // 手比肩低多少（垂下 ≈ -0.7）
                    float errL = gunOn && hd.hasGrip && hd.twoHand && v.kaneAnim != null ? Vector3.Distance(hd.handL.position, v.gunModel.TransformPoint(hd.gripL)) : -1;
                    string ast = v.kaneAnim != null ? v.kaneAnim.State : "none";
                    bool meleeOn = v.melee != null && v.melee.gameObject.activeInHierarchy;
                    float knifeErr = meleeOn ? Vector3.Distance(hd.handR.position, v.melee.position) : -1;
                    bool bad = wid >= 0 && pb.slot != 1 && (!gunOn || rn == 0 || sz < 0.15f || handErr > 0.12f) || v.kaneAnim == null || errL > 0.08f || knifeErr > 0.12f || (pb.slot == 1 && !meleeOn);
                    remoteKaneSeen++; if (bad) remoteKaneBad++;
                    Debug.Log("[RemoteKane] id " + pb.id + " slot " + pb.slot + " wid " + wid + " gunOn=" + gunOn + " renderers=" + rn + " size=" + sz.ToString("0.00") + " hasGrip=" + hd.hasGrip + " handErr=" + handErr.ToString("0.000") + " armDrop=" + armDrop.ToString("0.00") + " handErrL=" + errL.ToString("0.000") + " knifeErr=" + knifeErr.ToString("0.000") + " anim=" + ast + (bad ? " BAD" : ""));
                    if (pvpShotDir != null && n < 30 && seenW.Add((wid + 2) * 1000 + pb.slot * 100 + (ast.GetHashCode() & 63)))
                    {
                        var c = v.transform.position + Vector3.up * 1.2f; var side = v.inner.TransformDirection(new Vector3(0.9f, 0.15f, 0.9f)).normalized;
                        float camD = 2.6f; RaycastHit wh; if (Physics.SphereCast(c, 0.15f, side, out wh, 2.6f, ~0, QueryTriggerInteraction.Ignore) && wh.collider.GetComponentInParent<PlayerView>() == null) camD = Mathf.Max(0.8f, wh.distance - 0.1f);
                        if (camD < 1.5f) { side = Quaternion.AngleAxis(180, Vector3.up) * side; camD = 2.6f; if (Physics.SphereCast(c, 0.15f, side, out wh, 2.6f, ~0, QueryTriggerInteraction.Ignore) && wh.collider.GetComponentInParent<PlayerView>() == null) camD = Mathf.Max(0.8f, wh.distance - 0.1f); }
                        wc.transform.position = c + side * camD; wc.transform.LookAt(c);
                        var rt = RenderTexture.GetTemporary(960, 540, 24); wc.targetTexture = rt; wc.Render();
                        var prev = RenderTexture.active; RenderTexture.active = rt; var tx = new Texture2D(960, 540, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tx.Apply(); RenderTexture.active = prev;
                        System.IO.Directory.CreateDirectory(pvpShotDir); System.IO.File.WriteAllBytes(System.IO.Path.Combine(pvpShotDir, "kane_" + (n++).ToString("00") + "_w" + wid + "_s" + pb.slot + "_" + ast + ".png"), tx.EncodeToPNG());
                        wc.targetTexture = null; RenderTexture.ReleaseTemporary(rt); Destroy(tx);
                    }
                }
            }
        }
        IEnumerator PvpBotRun(string mp, int pvpMode, int pvpMap, int need, float dur)
        {
            float nextShot = 6; int shotN = 0;
            int errors = 0; var errList = new System.Collections.Generic.List<string>();
            Application.logMessageReceived += (msg, st, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) { errors++; if (errList.Count < 6) errList.Add(msg + " @ " + (st ?? "").Split('\n')[0]); }
            };
            if (mp == "host")
            {
                StartHost();
                yield return new WaitForSeconds(0.5f);
                Send(new ClientMsg { t = Msg.PvpCfg, c = pvpMode, i = pvpMap });
                float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 90 && (latest == null || latest.players.Count < need)) yield return null;
                yield return new WaitForSeconds(1f);
                Debug.Log("[RiftPvp] host sees players=" + latest.players.Count + " teams=" + string.Join(",", latest.players.Select(p => p.team.ToString()).ToArray()));
                Send(new ClientMsg { t = Msg.Start });
            }
            else
            {
                joinIp = "127.0.0.1"; yield return new WaitForSeconds(3f + (System.Diagnostics.Process.GetCurrentProcess().Id % 5) * 0.4f); StartJoin();
                float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 40 && (latest == null || me == null)) yield return null;
                Debug.Log("[RiftPvp] joined id=" + myId + " ok=" + (me != null) + " pvp=" + Pvp);
            }
            Time.timeScale = 1;
            var rnd = new System.Random(System.Diagnostics.Process.GetCurrentProcess().Id);
            int[] prefs = { 5, 6, 7, 3, 4, 8, 9, 10 };
            int pref = prefs[rnd.Next(prefs.Length)];
            float tStart = Time.time, strafeT = 0, strafe = 1, utilT = 5, switchT = 8, stuckT = 0; Vector3 lastPos = pos;
            if (pvpShotDir != null) StartCoroutine(PvpUiShots());
            StartCoroutine(WatchRemoteKane());
            int rounds = 0, buys = 0, utils = 0, lastRound = -1, reloads = 0, inspects = 0; Phase lastPh = Phase.Lobby;
            var weaponsUsed = new System.Collections.Generic.HashSet<int>();
            var phases = new System.Text.StringBuilder();
            while (Time.time - tStart < dur)
            {
                yield return null;
                if (latest == null || me == null || map == null || !Pvp) continue;
                var pv = latest.pv;
                if (latest.ph != lastPh)
                {
                    phases.Append(latest.ph + "@" + (Time.time - tStart).ToString("0") + " "); lastPh = latest.ph;
                    // 回合开始时检查：手上的枪必须是满弹夹（以前同一把枪会带着上一回合剩的子弹进入新回合）
                    if (latest.ph == Phase.Round && GunSlot && CurWeapon != null && reloadT <= 0 && ammo < MagSize()) { errors++; errList.Add("round start ammo " + ammo + "/" + MagSize() + " wid " + CurWeapon.id); }
                }
                if (latest.ph == Phase.MatchEnd) break;
                if (pvpShotDir != null && Time.time - tStart > nextShot && shotN < 40)
                {
                    // 开发用：PVP 对局中定时截图（看描边、对比度、地图）
                    nextShot += 3.5f; System.IO.Directory.CreateDirectory(pvpShotDir);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(pvpShotDir, "p" + (shotN++).ToString("00") + "_" + latest.ph + ".png"));
                }
                if (pv.round != lastRound) { lastRound = pv.round; rounds++; }
                float dt = Time.deltaTime;
                // 购买
                if (CanBuyNow && Random.value < dt * 3)
                {
                    var want = GameData.Weapon(pref);
                    bool ffa = PvpModeNow == PvpMode.FFA;
                    if (ffa && Random.value < 0.3f) pref = prefs[rnd.Next(prefs.Length)];
                    if (me.wP != pref && (ffa || me.money >= want.price + 650)) { Send(new ClientMsg { t = Msg.Buy, i = pref }); buys++; }
                    else if (me.armor < GameData.HeavyArmor && me.money >= GameData.HelmetPrice + 400) { Send(new ClientMsg { t = Msg.Buy, i = Sim.BuyHelmet }); buys++; }
                    else if (me.armor < GameData.LightArmor && me.money >= GameData.KevlarPrice) { Send(new ClientMsg { t = Msg.Buy, i = Sim.BuyKevlar }); buys++; }
                    else if (!ffa && me.q < GameData.Kits[me.c].qMax && me.money >= GameData.Kits[me.c].qPrice) { Send(new ClientMsg { t = Msg.Buy, i = Sim.BuyUtil }); buys++; }
                    else if (me.wP < 0 && me.wS == 0 && me.money >= 700) { Send(new ClientMsg { t = Msg.Buy, i = 1 + rnd.Next(2) }); buys++; }
                }
                if (CurWeapon != null) weaponsUsed.Add(CurWeapon.id);
                if (!Alive || latest.ph != Phase.Round) { autoFire = false; autoMoveDir = Vector3.zero; if (latest.ph == Phase.Buy && Random.value < dt * 0.3f && inspectT <= 0) { StartInspect(); inspects++; } continue; }
                // 目标：最近的敌人（有视线的优先）
                PlayerState best = null; float bd = 1e9f; bool bestLos = false;
                foreach (var p in latest.players)
                {
                    if (p.dead || !IsEnemy(p.id)) continue;
                    var pp = PlayerPos(p.id);
                    bool los = !GameData.SegBlocked(pos.x, pos.z, pp.x, pp.z, MoveObs, Mathf.Max(pos.y, pp.y) + 1.3f) && !SmokeBetween(pos + Vector3.up * 1.5f, pp + Vector3.up * 1.4f);
                    float d = (pp - pos).sqrMagnitude * (los ? 1 : 4);
                    if (d < bd) { bd = d; best = p; bestLos = los; }
                }
                strafeT -= dt; if (strafeT <= 0) { strafeT = Random.Range(0.6f, 1.6f); strafe = -strafe; }
                if ((pos - lastPos).sqrMagnitude < 0.0004f) stuckT += dt; else stuckT = 0; lastPos = pos;
                if (best != null)
                {
                    var bp = PlayerPos(best.id);
                    var tgt = bp + Vector3.up * (Random.value < 0.3f ? 1.72f : 1.25f) + Random.insideUnitSphere * 0.12f;
                    var dv = tgt - (pos + Vector3.up * EyeH);
                    float wy = Mathf.Atan2(dv.x, dv.z), wp = Mathf.Atan2(dv.y, new Vector2(dv.x, dv.z).magnitude);
                    yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, wy * Mathf.Rad2Deg, Mathf.Clamp01(dt * 8)) * Mathf.Deg2Rad;
                    pitch = Mathf.Lerp(pitch, wp, Mathf.Clamp01(dt * 8));
                    float err = Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, wy * Mathf.Rad2Deg));
                    float dist = new Vector2(dv.x, dv.z).magnitude;
                    var w = CurWeapon;
                    autoAds = w != null && w.kind == GunKind.Sniper && bestLos && dist > 6;
                    autoFire = bestLos && err < 3.5f && (w == null ? dist < 2.5f : dist < w.range);
                    if (w != null && w.auto && sprayN > 8 && Random.value < 0.4f) autoFire = false;   // 点射控枪
                    if (autoFire && w != null && GunSlot) botPvpShots++;
                    var to = new Vector3(dv.x, 0, dv.z).normalized; var side = new Vector3(to.z, 0, -to.x) * strafe;
                    autoMoveDir = (bestLos ? side * 0.8f + (dist > 18 ? to : dist < 5 ? -to : Vector3.zero) : to + side * 0.6f).normalized;
                    if (stuckT > 0.6f) autoMoveDir = (side * 2 - to).normalized;
                    if (ammo <= 0 && GunSlot && reloadT <= 0) { StartReload(); reloads++; }
                    utilT -= dt;
                    if (utilT <= 0 && dist < 25) { utilT = Random.Range(6f, 14f); if (me.q > 0) { PvpUseUtil(0, true); utils++; } else if (me.eReady) { PvpUseUtil(1, true); utils++; } }
                    if (Random.value < dt * 0.5f && onGround) TryJump();
                }
                else { autoFire = false; autoMoveDir = (-new Vector3(pos.x, 0, pos.z)).normalized; if (stuckT > 0.6f) autoMoveDir = new Vector3(strafe, 0, 0.3f).normalized; if (GunSlot && ammo < MagSize() && reloadT <= 0) { StartReload(); reloads++; } }
                switchT -= dt;
                if (switchT <= 0 && reloadT <= 0) { switchT = Random.Range(6f, 12f); int s = Random.value < 0.6f ? 0 : Random.value < 0.5f ? 2 : 1; if ((s == 0 && me.wP >= 0) || (s == 2 && me.wS >= 0) || s == 1) SwitchSlot(s); }
            }
            autoFire = false;
            var L = latest; var m2 = L != null ? L.Player(myId) : null;
            Debug.Log("[RiftPvp] role=" + mp + " char=" + (m2 != null ? m2.c : -1) + " team=" + (m2 != null ? m2.team : -1) + " phase=" + (L != null ? L.ph.ToString() : "?") +
                " score=" + (L != null && L.pv != null ? L.pv.scoreA + ":" + L.pv.scoreB : "?") + " rounds=" + rounds + " kills=" + (m2 != null ? m2.k : -1) + " deaths=" + (m2 != null ? m2.deaths : -1) +
                " dmg=" + (m2 != null ? m2.dmg : -1) + " shotsFrames=" + botPvpShots + " hits=" + botPvpHits + " buys=" + buys + " utils=" + utils + " reloads=" + reloads + " inspects=" + inspects +
                " money=" + (m2 != null ? m2.money : -1) + " weapons=" + string.Join(",", weaponsUsed.Select(i => i.ToString()).ToArray()) + " errors=" + errors + "\n  phases: " + phases + "\n" + string.Join("\n", errList.ToArray()));
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
namespace RiftSquad
{
    public partial class Game
    {
        System.Collections.IEnumerator RelaySelfTest(string role, string file)
        {
            yield return new UnityEngine.WaitForSeconds(1f);
            float t0 = UnityEngine.Time.realtimeSinceStartup;
            if (role == "host")
            {
                StartHost();
                while (UnityEngine.Time.realtimeSinceStartup - t0 < 40 && RoomCodeText() == "") yield return null;
                var code = RoomCodeText();
                UnityEngine.Debug.Log("[RiftRelay] host code=" + (code ?? "null") + " err=" + (host.relay != null ? host.relay.error : "-"));
                if (!string.IsNullOrEmpty(code)) System.IO.File.WriteAllText(file, code);
                while (UnityEngine.Time.realtimeSinceStartup - t0 < 90 && (latest == null || latest.players.Count < 2)) yield return null;
                UnityEngine.Debug.Log("[RiftRelay] host players=" + (latest != null ? latest.players.Count : 0));
                if (latest != null && latest.players.Count >= 2) { Send(new ClientMsg { t = Msg.Start }); yield return new UnityEngine.WaitForSeconds(12f); UnityEngine.Debug.Log("[RiftRelay] host phase=" + latest.ph + " players=" + latest.players.Count); }
            }
            else
            {
                while (UnityEngine.Time.realtimeSinceStartup - t0 < 50 && !System.IO.File.Exists(file)) yield return null;
                joinCode = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : "";
                StartJoinCode();
                float t1 = UnityEngine.Time.realtimeSinceStartup;
                while (UnityEngine.Time.realtimeSinceStartup - t1 < 40 && (latest == null || me == null) && screen != UiScreen.Menu) yield return null;
                UnityEngine.Debug.Log("[RiftRelay] join code=" + joinCode + " ok=" + (me != null) + " id=" + myId + " msg=" + menuMsg);
                float t2 = UnityEngine.Time.realtimeSinceStartup; int snaps = 0; Snapshot last = null;
                while (UnityEngine.Time.realtimeSinceStartup - t2 < 15) { if (latest != last) { snaps++; last = latest; } yield return null; }
                UnityEngine.Debug.Log("[RiftRelay] join snaps in 15s=" + snaps + " phase=" + (latest != null ? latest.ph.ToString() : "?"));
            }
            yield return new UnityEngine.WaitForSecondsRealtime(1f);
            UnityEngine.Application.Quit();
        }
    }
}
