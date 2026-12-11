// 裂隙小队 · 实验室：高精度凯恩的截图和性能测试（-riftlabset kanehd）
using System.Collections;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        // 模拟远端玩家的每帧动画（和 Game 里同步其他玩家的写法一致）
        void LabDrive(PlayerView v, float spd, float pitch, float crouch, float dt, float t)
        {
            v.crouchK = crouch; float ck = Mathf.SmoothStep(0, 1, crouch);
            v.inner.localPosition = new Vector3(0, v.kaneAnim != null ? 0 : -0.34f * ck, 0);
            v.head.localRotation = Quaternion.Euler(-pitch, 0, 0);
            v.walkAmt = Mathf.Clamp01(spd / 6f); v.walk += spd * dt * 1.7f;
            float sw = Mathf.Sin(v.walk) * 38 * v.walkAmt;
            if (v.legL != null) { v.legL.localRotation = Quaternion.Euler(sw * (1 - 0.5f * ck) - 62 * ck, 0, 0); v.legR.localRotation = Quaternion.Euler(-sw * (1 - 0.5f * ck) - 48 * ck, 0, 0); }
            Models.AnimatePlayer(v, spd, dt, t);
            if (v.aim != null) v.aim.localRotation = Quaternion.Euler(-pitch * 0.8f, 0, 0);
        }

        // 第三人称凯恩骨架动作：每个状态一张图 + 数值（手到握把的距离、手指弯曲、脚离地、包围盒）
        void LabGive(PlayerView v, int wid)
        {
            foreach (Transform ch in v.gunModel) Destroy(ch.gameObject);
            var w = GameData.Weapon(wid); var vm = Models.PvpViewModel(wid, v.cid, false);
            vm.transform.SetParent(v.gunModel, false); vm.transform.localPosition = new Vector3(0, 0.02f, w.pistol ? 0.08f : -0.02f); vm.transform.localScale = Vector3.one * (w.pistol ? 1.0f : 0.82f);
            Models.SetHDGrips(v, vm, w.pistol ? 1.0f : 0.82f); Destroy(vm);
        }
        public static int kaneTpBad;
        IEnumerator LabKaneTP()
        {
            float t = 0, dt = 1 / 60f; kaneTpBad = 0;
            var v = Models.Player(C.Gunslinger, "tp"); v.transform.position = LAB; var ka = v.kaneAnim; var hd = v.GetComponent<CharHDRig>();
            Debug.Log("[KaneTP] rig=" + (ka != null) + " clips=" + (ka != null ? ka.d.clips.Count : 0));
            if (ka == null) { kaneTpBad++; yield break; }
            int rifle = -1, pistol = -1; for (int w = 0; w < GameData.Weapons.Length; w++) { var wd = GameData.Weapon(w); if (wd == null) continue; if (wd.pistol && pistol < 0) pistol = w; if (!wd.pistol && rifle < 0 && w >= 5) rifle = w; }
            var states = new (string n, float f, float s, float c, float p, int act, int wid, float yaw)[] {
                ("idle_rifle", 0, 0, 0, 0, 0, rifle, 150), ("idle_pistol", 0, 0, 0, 0, 0, pistol, 150), ("walk", 1.6f, 0, 0, 0, 0, rifle, 100), ("run", 4.6f, 0, 0, 0, 0, rifle, 100),
                ("sprint", 6.8f, 0, 0, 0, 0, rifle, 100), ("back", -1.8f, 0, 0, 0, 0, rifle, 100), ("strafe", 0, 3f, 0, 0, 0, rifle, 160), ("crouch", 0, 0, 1, 0, 0, rifle, 120),
                ("crouchwalk", 1.2f, 0, 1, 0, 0, rifle, 100), ("aimup", 0, 0, 0, 35, 0, rifle, 110), ("aimdown", 0, 0, 0, -35, 0, rifle, 110), ("jump", 2f, 0, 0, 0, 1, rifle, 100),
                ("hit", 0, 0, 0, 0, 2, rifle, 150), ("dead", 0, 0, 0, 0, 3, rifle, 120), ("knife", 1.6f, 0, 0, 0, 4, rifle, 120), ("knife_dual", 0, 0, 0, 0, 5, rifle, 150) };
            foreach (var st in states)
            {
                LabGive(v, st.wid); v.transform.position = LAB; ka.dead = false; yield return null;
                bool kn = st.act >= 4; int dualIx = 0; for (int q = 0; q < Knives.All.Length; q++) if (Knives.All[q].dual) dualIx = q;
                var ps = new PlayerState { slot = kn ? 1 : 0, kn = st.act == 5 ? dualIx : 0, ks = 0 };
                if (kn) UpdateRemoteWeapon(v, ps, 0.016f);
                if (v.melee != null) v.melee.gameObject.SetActive(kn); v.gunModel.gameObject.SetActive(!kn);
                v.inner.localRotation = Quaternion.Euler(0, st.yaw, 0);
                float dur = st.act == 3 ? 2.4f : st.act == 1 ? 0.42f : st.act == 2 ? 0.22f : 1.0f; float vy = 0, y = 0, el = 0; bool jumped = false, hitDone = false, deadDone = false;
                for (int f = 0; el < dur; f++)
                {
                    dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f); t += dt; el += dt;
                    var dv = v.inner.rotation * new Vector3(st.s, 0, st.f);
                    if (st.act == 1 && !jumped && el > 0.05f) { vy = 5.2f; jumped = true; }
                    if (vy != 0 || y > 0) { vy -= 15 * dt; y = Mathf.Max(0, y + vy * dt); if (y <= 0) vy = 0; }
                    v.transform.position += dv * dt; v.transform.position = new Vector3(v.transform.position.x, LAB.y + y, v.transform.position.z);
                    if (st.act == 2 && !hitDone && el > 0.03f) { ka.Hit(); hitDone = true; }
                    if (st.act == 3 && !deadDone && el > 0.03f) { ka.dead = true; deadDone = true; }
                    LabDrive(v, dv.magnitude, st.p, st.c, dt, t);
                    if (kn) { if (el > 0.5f && v.swingT <= 0 && el < 0.6f) { v.swingT = v.swingDur = 0.45f; v.swingK = 0; } UpdateRemoteWeapon(v, ps, dt); }
                    var rel = v.transform.position - LAB; var fw = v.inner.forward;
                    LabCam(rel + new Vector3(0, 1.25f, 0) + Quaternion.Euler(0, 35, 0) * fw * 3.0f, rel + new Vector3(0, 0.95f, 0), 40);
                    yield return null;
                }
                // 数值
                bool noMelee = kn && v.melee == null;
                float knifeErr = kn && v.melee != null ? Vector3.Distance(hd.handR.position, v.melee.position) : 0;
                float errR = hd.hasGrip && !kn ? Vector3.Distance(hd.handR.position, v.gunModel.TransformPoint(hd.gripR)) : 0;
                float errL = hd.hasGrip && hd.twoHand && !kn ? Vector3.Distance(hd.handL.position, v.gunModel.TransformPoint(hd.gripL)) : 0;
                float footMin = 99; foreach (var nm in new[] { "LeftFoot", "RightFoot", "LeftToes", "RightToes" }) footMin = Mathf.Min(footMin, ka.J[ka.d.Ix(nm)].position.y - v.transform.position.y);
                var head = ka.J[ka.d.Ix("Head")].position.y - v.transform.position.y;
                bool ok = st.act == 3 ? head < 0.8f : (errR < 0.04f && errL < 0.05f && head > (st.c > 0 ? 0.9f : 1.45f) && footMin > -0.12f && (st.act == 1 || footMin < 0.2f) && !noMelee && ka.gripCurl > 0.5f && knifeErr < 0.1f);
                if (!ok) kaneTpBad++;
                Debug.Log("[KaneTP] " + st.n + " state=" + ka.State + " handErrR=" + (errR * 100).ToString("0.0") + "cm L=" + (errL * 100).ToString("0.0") + "cm curl=" + ka.gripCurl.ToString("0.00") + " knifeErr=" + (knifeErr * 100).ToString("0.0") + "cm" + " head=" + head.ToString("0.00") + " foot=" + footMin.ToString("0.00") + (ok ? " OK" : " BAD"));
                yield return Shot("tp_" + st.n);
            }
            Debug.Log("[KaneTP] bad=" + kaneTpBad);
            Destroy(v.gameObject);
        }

        // 每把武器：凯恩第三人称拿枪（和 PvpRemoteExtras / 肉鸽 SetHDGun 同一条路径），另外拍一张其他角色对照
        IEnumerator LabKaneGuns()
        {
            float t = 0, dt = 1 / 60f;
            for (int c = 0; c < 5; c += 4)
            {
                var v = Models.Player(c, "g" + c); v.transform.position = LAB; Models.SetHDGun(v, true);
                v.inner.localRotation = Quaternion.Euler(0, 125, 0);
                for (int f = 0; f < 30; f++) { t += dt; LabDrive(v, 0, 0, 0, dt, t); yield return null; }
                LabCam(new Vector3(0, 1.4f, -2.6f), new Vector3(0, 1.2f, 0), 40);
                int vis = 0; foreach (var r in v.gunModel.GetComponentsInChildren<Renderer>()) if (r.enabled && r.isVisible) vis++;
                Debug.Log("[KaneGun] char " + c + " rogue gunRenderers visible=" + vis + " active=" + v.gunModel.gameObject.activeInHierarchy);
                yield return Shot("g" + c + "_rogue");
                for (int wid = 0; wid < GameData.Weapons.Length; wid++)
                {
                    var w = GameData.Weapon(wid); if (w == null) continue;
                    foreach (Transform ch in v.gunModel) Destroy(ch.gameObject);
                    yield return null;
                    var vm = Models.PvpViewModel(wid, c, false);
                    vm.transform.SetParent(v.gunModel, false);
                    vm.transform.localPosition = new Vector3(0, 0.02f, w.pistol ? 0.08f : -0.02f);
                    vm.transform.localScale = Vector3.one * (w.pistol ? 1.0f : 0.82f);
                    Models.SetHDGrips(v, vm, w.pistol ? 1.0f : 0.82f); Destroy(vm);
                    for (int f = 0; f < 6; f++) { t += dt; LabDrive(v, 0, 0, 0, dt, t); yield return null; }
                    vis = 0; foreach (var r in v.gunModel.GetComponentsInChildren<Renderer>()) if (r.enabled && r.isVisible) vis++;
                    var bb = new Bounds(v.gunModel.position, Vector3.zero); foreach (var r in v.gunModel.GetComponentsInChildren<Renderer>()) bb.Encapsulate(r.bounds);
                    Debug.Log("[KaneGun] char " + c + " wid " + wid + " visible=" + vis + " size=" + bb.size.ToString("F2"));
                    yield return Shot("g" + c + "_w" + wid.ToString("00"));
                }
                Destroy(v.gameObject);
            }
        }

        IEnumerator LabKane()
        {
            float t = 0, dt = 1 / 60f;
            // 1) 展示模型：正面 / 背面 / 侧面
            var sv = Models.PlayerShowcase(C.Gunslinger, "show"); sv.transform.position = LAB;
            foreach (var a in new[] { (180f, "k00_show_front"), (0f, "k01_show_back"), (115f, "k02_show_side") })
            {
                sv.inner.localRotation = Quaternion.Euler(0, a.Item1, 0);
                LabCam(new Vector3(0, 1.15f, -3.6f), new Vector3(0, 1.0f, 0), 38);
                yield return LabFrames(3); yield return Shot(a.Item2);
            }
            Destroy(sv.gameObject);

            // 2) 游戏模型：肉鸽（巨型左轮）站立、走、跑、蹲、俯仰
            var v = Models.Player(C.Gunslinger, "hd"); v.transform.position = LAB; Models.SetHDGun(v, true);
            var walk = new[] { (0f, 0f, 0f, 150f, "k10_idle_front"), (0f, 0f, 0f, 30f, "k11_idle_back"), (3.5f, 0f, 0f, 120f, "k12_walk"), (7f, 0f, 0f, 120f, "k13_run"), (7f, 0f, 0f, 30f, "k14_run_back"), (0f, 0f, 1f, 130f, "k15_crouch"), (0f, 35f, 0f, 150f, "k16_aim_up"), (0f, -30f, 0f, 150f, "k17_aim_down") };
            foreach (var w in walk)
            {
                v.inner.localRotation = Quaternion.Euler(0, w.Item4, 0);
                for (int f = 0; f < 50; f++) { t += dt; LabDrive(v, w.Item1, w.Item2, w.Item3, dt, t); yield return null; }
                LabCam(new Vector3(0, 1.2f, -3.8f), new Vector3(0, 1.0f, 0), 38);
                yield return Shot(w.Item5);
            }
            // 跑步逐帧（看风衣和腿）
            v.inner.localRotation = Quaternion.Euler(0, 100, 0);
            for (int f = 0; f < 40; f++)
            {
                t += dt; LabDrive(v, 7f, 0, 0, dt, t); yield return null;
                if (f >= 24 && f % 2 == 0) yield return Shot("k2" + (f - 24) / 2 + "_runframe");
            }
            Destroy(v.gameObject);

            // 3) PVP：拿步枪，远处红色描边 + 补光
            var pv = Models.Player(C.Gunslinger, "pvp"); pv.transform.position = LAB + new Vector3(0, 0, 4);
            var vm = Models.PvpViewModel(5, C.Gunslinger, false);
            foreach (Transform ch in pv.gunModel) Destroy(ch.gameObject);
            vm.transform.SetParent(pv.gunModel, false); vm.transform.localPosition = new Vector3(0, 0.02f, -0.02f); vm.transform.localScale = Vector3.one * 0.82f;
            Models.SetHDGrips(pv, vm, 0.82f); Destroy(vm);
            var sh = Resources.Load<Shader>("Shaders/RiftOutline"); var om = new Material(sh); om.SetColor("_Color", new Color(1f, 0.16f, 0.1f, 1)); om.SetFloat("_Width", 3.2f);
            SetOutline(pv, om); SetBodyLight(pv, true); AddHitboxes(pv, 99);
            pv.inner.localRotation = Quaternion.Euler(0, 160, 0);
            for (int f = 0; f < 40; f++) { t += dt; LabDrive(pv, 3f, 5, 0, dt, t); yield return null; }
            LabCam(new Vector3(0, 1.6f, -13.5f), new Vector3(0, 1.1f, 4), 40);
            yield return Shot("k30_pvp_far");
            LabCam(new Vector3(0, 1.4f, 1.2f), new Vector3(0, 1.1f, 4), 40);
            yield return Shot("k31_pvp_near");
            showHitboxes = true; DebugHitboxes(pv); yield return LabFrames(2); yield return Shot("k32_hitboxes"); showHitboxes = false;
            // 命中框对齐：每级 LOD 的包围盒和命中框比较
            var lg = pv.GetComponent<LODGroup>();
            int li = 0;
            foreach (var lod in lg.GetLODs())
            {
                var b = lod.renderers[0].bounds;
                var head = System.Array.Find(pv.GetComponentsInChildren<PlayerPart>(), q => q.zone == 0).transform.position;
                Debug.Log("[KaneHD] LOD" + li + " tris " + (((SkinnedMeshRenderer)lod.renderers[0]).sharedMesh.triangles.Length / 3) + " bounds top " + b.max.y.ToString("0.000") + " head hit y " + head.y.ToString("0.000") + " bones " + ((SkinnedMeshRenderer)lod.renderers[0]).bones.Length);
                li++;
            }
            Destroy(pv.gameObject);

            // 4) 和其他四个角色站一起
            var views = new PlayerView[5];
            for (int i = 0; i < 5; i++)
            {
                views[i] = Models.Player(i, "lab" + i); if (i == C.Gunslinger) Models.SetHDGun(views[i], true);
                views[i].transform.position = LAB + new Vector3((i - 2) * 1.5f, 0, 0);
                views[i].inner.localRotation = Quaternion.Euler(0, 180, 0);
            }
            for (int f = 0; f < 20; f++) { t += dt; foreach (var x in views) LabDrive(x, 0, 0, 0, dt, t); yield return null; }
            LabCam(new Vector3(0, 1.4f, -7.2f), new Vector3(0, 1.0f, 0), 42);
            yield return Shot("k40_lineup");
            foreach (var x in views) Destroy(x.gameObject);

            // 5) 性能：10 个凯恩同屏跑动，记录帧时间（先关垂直同步和帧率上限）
            int vs = QualitySettings.vSyncCount, tf = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            foreach (var dist in new[] { 2f, 5f })
            {
                var many = new PlayerView[10];
                for (int i = 0; i < 10; i++) { many[i] = Models.Player(C.Gunslinger, "p" + i); Models.SetHDGun(many[i], true); many[i].transform.position = LAB + new Vector3((i % 5 - 2) * 1.6f, 0, dist + (i / 5) * 2.5f); many[i].inner.localRotation = Quaternion.Euler(0, 180 + i * 20, 0); }
                LabCam(new Vector3(0, 1.6f, dist < 3 ? -4f : -13.5f), new Vector3(0, 1.0f, dist), 60);
                for (int f = 0; f < 30; f++) { t += dt; foreach (var x in many) LabDrive(x, 6, 0, 0, dt, t); yield return null; }
                var sw = System.Diagnostics.Stopwatch.StartNew(); int n = 0; float worst = 0; float last = Time.realtimeSinceStartup;
                while (sw.ElapsedMilliseconds < 4000) { foreach (var x in many) LabDrive(x, 6, 0, 0, Time.deltaTime, Time.time); yield return null; n++; float now = Time.realtimeSinceStartup; worst = Mathf.Max(worst, now - last); last = now; }
                Debug.Log("[KaneHD] perf 10x dist " + dist + " frames " + n + " avg " + (4000f / n).ToString("0.00") + "ms fps " + (n / 4f).ToString("0") + " worst " + (worst * 1000).ToString("0.0") + "ms");
                yield return Shot("k5" + (dist < 10 ? 0 : 1) + "_perf10");
                foreach (var x in many) Destroy(x.gameObject);
            }
            // 对照：10 个原来的程序化角色
            Models.HDKane = false;
            {
                var many = new PlayerView[10];
                for (int i = 0; i < 10; i++) { many[i] = Models.Player(i % 5, "q" + i); many[i].transform.position = LAB + new Vector3((i % 5 - 2) * 1.6f, 0, 6 + (i / 5) * 2.5f); }
                for (int f = 0; f < 30; f++) { t += dt; foreach (var x in many) LabDrive(x, 6, 0, 0, dt, t); yield return null; }
                var sw = System.Diagnostics.Stopwatch.StartNew(); int n = 0;
                while (sw.ElapsedMilliseconds < 4000) { foreach (var x in many) LabDrive(x, 6, 0, 0, Time.deltaTime, Time.time); yield return null; n++; }
                Debug.Log("[KaneHD] perf 10x procedural frames " + n + " avg " + (4000f / n).ToString("0.00") + "ms fps " + (n / 4f).ToString("0"));
                foreach (var x in many) Destroy(x.gameObject);
            }
            Models.HDKane = true;
            QualitySettings.vSyncCount = vs; Application.targetFrameRate = tf;
        }
    }
}
