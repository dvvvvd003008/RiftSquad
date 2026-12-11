// 裂隙小队 · 开发用“摄影棚”：命令行 -riftlab <目录> 时在远处搭一个中性灰棚，
// 给角色模型、第一人称枪模、换弹 / 检视 / 近战动画逐帧拍照后退出。正常游玩不会触发。
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        public bool labActive; string labDir, labSet = "all";
        static readonly Vector3 LAB = new Vector3(0, 1000, 0);

        bool CheckLab()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-riftlab") { labDir = args[i + 1]; AudioListener.volume = 0; }
                if (args[i] == "-riftlabset") labSet = args[i + 1];
            }
            if (string.IsNullOrEmpty(labDir)) return false;
            labActive = true; autoMode = true; shotDir = labDir;
            Directory.CreateDirectory(labDir);
            StartCoroutine(LabRun());
            return true;
        }

        bool LabWants(string k) { return labSet == "all" || labSet.Contains(k); }

        Transform BuildStudio()
        {
            var root = new GameObject("Studio").transform; root.position = LAB;
            var floor = Mats.Lit(GameData.Hex(0x5a5e66), Color.black, 0, 0.1f, 0.3f);
            var wall = Mats.Lit(GameData.Hex(0x3c4048), Color.black, 0, 0.1f, 0.2f);
            Models.Box(root, 40, 0.2f, 40, 0, -0.1f, 0, floor);
            Models.Box(root, 40, 20, 0.2f, 0, 10, 8, wall);
            Models.Box(root, 40, 20, 0.2f, 0, 10, -14, wall);
            foreach (var lp in new[] { new Vector3(-4, 4, -5), new Vector3(5, 3, -3), new Vector3(0, 5, 6) })
            {
                var l = new GameObject("lab light").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = lp;
                l.type = LightType.Point; l.range = 18; l.intensity = lp.z > 0 ? 1.4f : 2.2f; l.color = lp.z > 0 ? new Color(0.6f, 0.75f, 1f) : Color.white;
            }
            RenderSettings.fog = false;
            return root;
        }

        void LabCam(Vector3 localPos, Vector3 lookAt, float fov = 40)
        {
            cam.transform.position = LAB + localPos; cam.transform.LookAt(LAB + lookAt); cam.fieldOfView = fov;
        }

        // 第一人称动画逐帧：kind = "reload" / "inspect" / "melee"
        IEnumerator LabAnim(string kind, int charId, int frames, int wid = -1)
        {
            LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
            rig = wid >= 0 ? Models.PvpViewModel(wid, charId) : Models.ViewModel(charId); viewModel = rig.transform; cid = charId;
            viewModel.SetParent(cam.transform, false); viewModel.localScale = Vector3.one * VM_SCALE;
            lastReloadStep = 0; rigDirty = false; int shells0 = Shells.spawned; spentShells = 2;
            for (int i = 0; i < frames; i++)
            {
                float p = (i + 0.5f) / frames;
                Vector3 pos = Vector3.zero, rot = Vector3.zero;
                if (kind == "reload") ReloadAnim(p, ref pos, ref rot);
                else LabAnimHook(kind, p, ref pos, ref rot);
                viewModel.localPosition = VM_HIP + rig.hipAdj + pos;
                viewModel.localRotation = Quaternion.Euler(rot);
                yield return null;
                yield return Shot((wid >= 0 ? "w" + wid.ToString("00") + "_" : "") + kind.Substring(0, 1) + charId + "_" + i.ToString("00"));
            }
            if (kind == "reload") Debug.Log("[ShellCheck] wid " + wid + " char " + charId + " " + GameData.Chars[charId].gun.kind + " reload spawned " + (Shells.spawned - shells0) + " shells");
            Destroy(viewModel.gameObject); rig = null; viewModel = null;
        }
        void LabAnimHook(string kind, float p, ref Vector3 pos, ref Vector3 rot) { if (kind == "inspect") InspectGun(p, ref pos, ref rot); }

        // 刀：kind 0 轻击A 1 轻击B 2 重击 3 拔出 4 检视
        IEnumerator LabKnife(int knife, int skin, int kind, int frames)
        {
            LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
            var r = BuildMeleeRig(knife, skin, labKnifeChar); r.transform.SetParent(cam.transform, false);
            var k = Knives.All[knife];
            for (int i = 0; i < frames; i++)
            {
                float u = frames == 1 ? 0f : (i + 0.5f) / frames;   // 单帧 = 待机姿势
                if (frames > 1 && (kind <= 2 || kind == 5)) u = 0.08f + 0.84f * i / (frames - 1);   // 挥砍：蓄力 → 切过 → 甩出 → 从下方收回
                List<MKey> keys = kind <= 2 ? SwingKeys(k, kind == 2 ? 1 : 0, kind == 1 ? 1 : 0) : kind == 5 ? SwingKeys(k, 0, 2) : kind == 3 ? DrawKeys(k) : InspectKeys(k);
                var m = Sample(keys, u, kind <= 2 || kind == 5); if (knife == 3 && kind != 3) m.x = 1;
                drawT = 9; drawDur = 1; float it0 = inspectT; if (kind == 4) inspectT = 1;
                ApplyMeleePose(r, m, k); inspectT = it0;
                yield return null;
                yield return Shot("k" + knife + "_" + kind + "_" + i.ToString("00"));
            }
            Destroy(r.gameObject);
        }

        int labKnifeChar;
        // 手腕检查：每把刀的挥砍（轻 / 重 / 连击）和检视逐帧采样，限幅后手腕相对待机的转角不能超范围，
        // 刀在手里的转动速度、手腕每帧转动速度也要在合理范围（防止一帧之内整只手翻转）
        void WristAudit()
        {
            int bad = 0;
            for (int kn = 0; kn < Knives.All.Length; kn++)
            {
                var k = Knives.All[kn]; var I = Idle(k);
                var sets = new System.Collections.Generic.List<KeyValuePair<string, List<MKey>>>();
                sets.Add(new KeyValuePair<string, List<MKey>>("light", SwingKeys(k, 0, 0))); sets.Add(new KeyValuePair<string, List<MKey>>("light2", SwingKeys(k, 0, 1)));
                sets.Add(new KeyValuePair<string, List<MKey>>("heavy", SwingKeys(k, 1, 0))); sets.Add(new KeyValuePair<string, List<MKey>>("light3", SwingKeys(k, 0, 2))); sets.Add(new KeyValuePair<string, List<MKey>>("inspect", InspectKeys(k)));
                foreach (var s in sets)
                {
                    float dur = s.Key == "inspect" ? KnifeInspectDur(k.id) : s.Key == "heavy" ? k.heavy.interval : k.light.interval; int N = Mathf.CeilToInt(dur * 60);
                    Quaternion prev = Quaternion.identity; float maxStep = 0, maxD = 0, stepAt = 0; wristTwistPrev[0] = 0; wristQuat = (k.id == 2 || k.id == 3) && s.Key != "inspect";
                    for (int i = 0; i <= N; i++)
                    {
                        var m = Sample(s.Value, i / (float)N, s.Key != "inspect");
                        Quaternion sp; var q = WristLimit(I.hr, m.hr, out sp);
                        maxD = Mathf.Max(maxD, Quaternion.Angle(Quaternion.Euler(I.hr), q) / (WristRange.x + WristRange.z));
                        var world = Quaternion.Euler(m.rr) * Quaternion.Euler(m.ar) * q;
                        if (i > 0) { float st = Quaternion.Angle(prev, world); if (st > maxStep) { maxStep = st; stepAt = i / (float)N; } }
                        prev = world;
                    }
                    bool ok = maxD <= 1.001f && maxStep <= (s.Key == "inspect" ? 22 : 40);   // 每帧（60fps）：检视 ≤22°（≈1300°/s），挥砍 ≤40°（≈2400°/s，真人甩刀的上限量级）
                    if (!ok) bad++;
                    Debug.Log("[WristAudit] knife " + kn + " " + s.Key + " range=" + (maxD * 100).ToString("0") + "% maxStep=" + maxStep.ToString("0.0") + "deg/frame at " + stepAt.ToString("0.00") + " " + (ok ? "OK" : "BAD"));
                }
            }
            Debug.Log("[WristAudit] bad=" + bad);
        }
        IEnumerator LabExtra()
        {
            if (LabWants("wristaudit")) WristAudit();
            if (LabWants("gripaudit")) for (int c = 0; c < 5; c++) GripAudit(null, c);
            if (LabWants("gripsearch")) GripSearch();
            if (LabWants("kaneknife"))
            {
                labKnifeChar = C.Gunslinger;
                for (int kn = 0; kn < Knives.All.Length; kn++)
                {
                    yield return LabKnife(kn, 0, 0, 1); yield return null; yield return null;
                    foreach (var f in System.IO.Directory.GetFiles(labDir, "k" + kn + "_0_00.png")) { var dst = System.IO.Path.Combine(labDir, "kk" + kn + ".png"); if (System.IO.File.Exists(dst)) System.IO.File.Delete(dst); System.IO.File.Move(f, dst); }
                }
                labKnifeChar = 0;
            }
            if (LabWants("gripview"))
            {
                // 握刀调参：从 labDir 上一级的 grip_cands.txt 读候选（名字 刀号 角色 刀向xyz 手背xyz 肘偏移xyz，0 0 0 = 用默认），
                // 每个候选拍三张：玩家视角、放大到手、从右侧看；并打印相机空间里的手背 / 指节 / 拇指方向和手腕弯曲
                var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(labDir.TrimEnd('\\', '/')), "grip_cands.txt");
                foreach (var line in System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path) : new string[0])
                {
                    var a = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries); if (a.Length < 12 || a[0].StartsWith("#")) continue;
                    System.Func<int, float> F = i => float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
                    int kn = int.Parse(a[1]); labKnifeChar = int.Parse(a[2]);
                    // 名字 刀号 角色 指节xyz 手背xyz 肘偏移xyz 斜放角
                    labFingers = new Vector3(F(3), F(4), F(5)); labPn = new Vector3(F(6), F(7), F(8)); labElbowOfs = new Vector3(F(9), F(10), F(11)); labTilt = a.Length > 12 ? F(12) : float.NaN; labRp = a.Length > 15 ? new Vector3(F(13), F(14), F(15)) : Vector3.zero;
                    for (int vi = 0; vi < 3; vi++)
                    {
                        LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
                        var r = BuildMeleeRig(kn, 0, labKnifeChar); r.transform.SetParent(cam.transform, false);
                        var k = Knives.All[kn]; drawT = 9; drawDur = 1; ApplyMeleePose(r, Idle(k), k);
                        var hb = r.handR.GetComponentInChildren<HandBones>(); var h = hb.transform; var ct = cam.transform;
                        if (vi == 0)
                        {
                            var fd = hb.kfore != null ? hb.kfore.forward : r.foreR.forward;
                            Debug.Log("[GripView] " + a[0] + " back=" + ct.InverseTransformDirection(h.right * hb.side).ToString("F2") + " fingers=" + ct.InverseTransformDirection(h.forward).ToString("F2") + " thumb=" + ct.InverseTransformDirection(h.up).ToString("F2") + " blade=" + ct.InverseTransformDirection(r.k1.transform.forward).ToString("F2") + " fore=" + ct.InverseTransformDirection(-fd).ToString("F2") + " bend=" + Vector3.Angle(fd, -h.forward).ToString("0") + " hand=" + ct.InverseTransformPoint(h.position).ToString("F2") + " foreEnd=" + ct.InverseTransformPoint(r.foreR.TransformPoint(new Vector3(0, 0, ForeLen))).ToString("F2") + " foreScale=" + r.foreR.lossyScale.ToString("F2") + " near=" + cam.nearClipPlane.ToString("F3") + " backDot=" + Vector3.Dot(h.right * hb.side, (ct.position - h.position).normalized).ToString("0.00"));
                        }
                        var hp = h.position;
                        if (vi > 0)
                        {
                            r.transform.SetParent(null, true);
                            var c0 = ct.position; var q0 = ct.rotation;
                            if (vi == 1) { ct.position = c0 + (hp - c0) * 0.45f; ct.LookAt(hp); cam.fieldOfView = 40; }
                            else { ct.position = hp + q0 * new Vector3(0.45f, 0.05f, 0.05f); ct.LookAt(hp); cam.fieldOfView = 40; }
                        }
                        yield return null; yield return Shot("gv_" + a[0] + "_v" + vi);
                        Destroy(r.gameObject);
                    }
                }
                labFingers = labPn = labElbowOfs = labRp = Vector3.zero; labTilt = float.NaN; labKnifeChar = 0;
            }
            if (LabWants("kanehand"))
            {
                // 凯恩手模特写：张开（姿势 0）/ 握拳 / 握枪，正面和侧面
                var poses = new[] { HandPose.Make(Vector3.zero, Vector3.zero, Vector3.zero, Vector2.zero, 0, 0), HandPose.Fist, HandPose.Trigger };
                for (int pi = 0; pi < poses.Length; pi++)
                    for (int vi = 0; vi < 2; vi++)
                    {
                        var root = new GameObject("handLab").transform; root.position = LAB + new Vector3(0, 1.5f, 0);
                        var hb = Models.BuildHand(root, Vector3.zero, Quaternion.identity, 1, C.Gunslinger, poses[pi], 1);
                        hb.AimForearm(hb.transform.TransformPoint(new Vector3(0, 0, -0.4f)));
                        LabCam(new Vector3(vi == 0 ? 0.25f : 0.02f, 1.62f, vi == 0 ? 0.02f : -0.28f), new Vector3(0, 1.5f, 0.0f), 40);
                        yield return LabFrames(2); yield return Shot("kh_p" + pi + "_v" + vi);
                        Destroy(root.gameObject);
                    }
            }
            if (LabWants("kanefp"))
            {
                LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
                for (int wid = -1; wid < GameData.Weapons.Length; wid++)
                {
                    if (wid >= 0 && GameData.Weapon(wid) == null) continue;
                    rig = wid >= 0 ? Models.PvpViewModel(wid, C.Gunslinger) : Models.ViewModel(C.Gunslinger); viewModel = rig.transform; cid = C.Gunslinger;
                    viewModel.SetParent(cam.transform, false); viewModel.localScale = Vector3.one * VM_SCALE; viewModel.localPosition = VM_HIP + rig.hipAdj; viewModel.localRotation = Quaternion.identity;
                    yield return null; yield return Shot("kfp_" + (wid < 0 ? "rogue" : "w" + wid.ToString("00")));
                    Destroy(viewModel.gameObject); rig = null; viewModel = null;
                }
            }
            if (LabWants("backgrid"))
            {
                var bs = new[] { Vector3.zero, new Vector3(-0.35f, 0.2f, 1.0f), new Vector3(-0.45f, 0.4f, 0.8f), new Vector3(-0.15f, 0, 1.2f), new Vector3(-0.55f, 0.3f, 0.5f), new Vector3(-0.25f, 0.6f, 1.1f) };
                for (int b = 0; b < bs.Length; b++)
                    foreach (int kn in new[] { 0, 1, 2, 5, 7 })
                    {
                        labBack = bs[b]; yield return LabKnife(kn, 0, 0, 1);
                        foreach (var f in System.IO.Directory.GetFiles(labDir, "k" + kn + "_0_00.png")) System.IO.File.Move(f, System.IO.Path.Combine(labDir, "bg" + b + "_k" + kn + ".png"));
                    }
                labBack = Vector3.zero;
            }
            if (LabWants("knifechars"))
                for (int c = 0; c < 5; c++) { labKnifeChar = c; yield return LabKnife(0, 0, 0, 1); foreach (var f in System.IO.Directory.GetFiles(labDir, "k0_0_00.png")) System.IO.File.Move(f, System.IO.Path.Combine(labDir, "kc" + c + ".png")); yield return LabKnife(1, 0, 0, 1); foreach (var f in System.IO.Directory.GetFiles(labDir, "k1_0_00.png")) System.IO.File.Move(f, System.IO.Path.Combine(labDir, "kc" + c + "_b.png")); }
            labKnifeChar = 0;
            if (LabWants("pvpvm"))
            {
                LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
                for (int i = 0; i < GameData.Weapons.Length; i++)
                {
                    var r = Models.PvpViewModel(i, 0);
                    r.transform.SetParent(cam.transform, false); r.transform.localPosition = VM_HIP + r.hipAdj; r.transform.localScale = Vector3.one * VM_SCALE;
                    yield return LabFrames(2); yield return Shot("pv" + i.ToString("00") + "_hip");
                    // 侧面特写（不带手）
                    Destroy(r.gameObject);
                    var s = Models.PvpViewModel(i, 0, false);
                    s.transform.position = LAB + new Vector3(0, 1.2f, 0); s.transform.rotation = Quaternion.Euler(0, -90, 0);
                    LabCam(new Vector3(0.0f, 1.25f, -1.25f), new Vector3(0, 1.2f, 0), 40);
                    yield return LabFrames(2); yield return Shot("pv" + i.ToString("00") + "_side");
                    Destroy(s.gameObject);
                    LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
                }
            }
            for (int w = 0; w < GameData.Weapons.Length; w++)
            {
                if (LabWants("pvpreload" + w + ".") || LabWants("pvpreloadall")) yield return LabAnim("reload", 0, 10, w);
                if (LabWants("pvpinspect" + w + ".") || LabWants("pvpinspectall")) yield return LabAnim("inspect", 0, 8, w);
            }
            if (LabWants("pvpmaps"))
            {
                for (int m = 0; m < GameData.PvpMapNames.Length; m++)
                {
                    BuildMap(900000 + m, 0);
                    cam.fieldOfView = 60; cam.farClipPlane = 600;
                    cam.transform.position = new Vector3(0, map.half * 1.4f, -map.half * 1.15f); cam.transform.LookAt(Vector3.zero);
                    yield return LabFrames(4); yield return Shot("pvpmap" + m + "_top");
                    var sp = Sim.BuyZone(map, 1);
                    cam.fieldOfView = 75; cam.transform.position = sp + Vector3.up * 1.7f; cam.transform.rotation = Quaternion.Euler(4, 0, 0);
                    yield return LabFrames(3); yield return Shot("pvpmap" + m + "_eye");
                    Debug.Log("[Maps] pvp " + m + " obs=" + map.obs.Count + " spA=" + map.spA.Count + " spF=" + map.spF.Count);
                }
            }
            for (int c = 0; c < 5; c++) if (LabWants("reload" + c) || LabWants("reloadall")) yield return LabAnim("reload", c, 10);
            for (int c = 0; c < 5; c++) if (LabWants("inspect" + c) || LabWants("inspectall")) yield return LabAnim("inspect", c, 10);
            for (int kn = 0; kn < Knives.All.Length; kn++)
                for (int kind = 0; kind < 6; kind++)
                    if (LabWants("knife" + kn + "." + kind) || LabWants("knifeall") || (kind == 0 && LabWants("knifeidle")))
                        yield return LabKnife(kn, LabWants("skin") ? 2 : 0, kind, LabWants("knife" + kn + "." + kind) ? (kind == 4 ? 12 : 8) : LabWants("knifeidle") ? 1 : 8);
            if (LabWants("ui"))
            {
                // 商店 / 设置界面截图（临时打开 OnGUI）
                Save.Load(); Save.D.coins = Mathf.Max(Save.D.coins, 2600);
                labActive = false; cam.enabled = false;
                screen = UiScreen.Shop; shopSel = 1; shopSkin = 4; yield return LabFrames(20); yield return Shot("ui_shop1");
                shopSel = 3; shopSkin = 2; yield return LabFrames(20); yield return Shot("ui_shop2");
                screen = UiScreen.Settings; yield return LabFrames(6); yield return Shot("ui_settings");
                screen = UiScreen.Menu; labActive = true; cam.enabled = true; Save.Load();
            }
            if (LabWants("shotgrid"))
            {
                foreach (float sp in new[] { 0f, 50f, -50f })
                {
                    labShotPitch = sp; yield return LabAnim("reload", 1, 10);
                    foreach (var f in Directory.GetFiles(labDir, "r1_*.png")) File.Move(f, Path.Combine(labDir, "p" + (sp < 0 ? "m" : "") + Mathf.Abs((int)sp) + "_" + Path.GetFileName(f)));
                }
                labShotPitch = 0;
            }
            if (LabWants("idlegrid"))
            {
                var C = new[] {
                    new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero },
                    new[] { new Vector3(0.06f, -0.02f, 0), Vector3.zero, Vector3.zero, new Vector3(0, 25, 0) },
                    new[] { new Vector3(0.06f, -0.02f, 0), Vector3.zero, Vector3.zero, new Vector3(-20, 30, 15) },
                    new[] { new Vector3(0.08f, -0.04f, 0.02f), Vector3.zero, Vector3.zero, new Vector3(-15, 40, 25) },
                    new[] { new Vector3(0.05f, 0, 0), Vector3.zero, Vector3.zero, new Vector3(0, 20, 30) },
                    new[] { new Vector3(0.08f, -0.03f, 0), Vector3.zero, Vector3.zero, new Vector3(-30, 35, 0) },
                    new[] { new Vector3(0.07f, -0.05f, 0), Vector3.zero, Vector3.zero, new Vector3(-40, 45, 20) },
                };
                for (int c = 0; c < C.Length; c++)
                {
                    labRp = C[c][0]; labRr = C[c][1]; labAr = C[c][2]; labHr = C[c][3];
                    foreach (int kn in new[] { 2, 3 }) { yield return LabKnife(kn, 0, 0, 1); }
                    foreach (var f in Directory.GetFiles(labDir, "k*_0_00.png")) File.Move(f, Path.Combine(labDir, "g" + c + "_" + Path.GetFileName(f)));
                }                labRp = labRr = labAr = labHr = Vector3.zero;
            }
            if (LabWants("hands"))
            {
                // 手部特写：握刀拳（刀柄沿 z）、握枪右手（握把沿 y）、托护木左手；每个从三个角度拍
                var root = new GameObject("handLab").transform; root.position = LAB + new Vector3(0, 1.6f, 0);
                var mat = Mats.Lit(new Color(0.8f, 0.3f, 0.2f), Color.black, 0, 0.3f, 0.3f);
                var items = new List<Transform>();
                var a = new GameObject("fist").transform; a.SetParent(root, false); a.localPosition = new Vector3(-0.22f, 0, 0);
                Fist(a, Vector3.zero, 1, 0); Models.CylZ(a, 0.016f, 0.13f, 0, 0, 0.0f, mat); items.Add(a);
                var b = new GameObject("grip").transform; b.SetParent(root, false); b.localPosition = new Vector3(0, 0, 0);
                Models.HandGrip(b, Vector3.zero, 0, 0, false); Models.Cyl(b, 0.016f, 0.12f, 0.005f, -0.03f, 0.04f, mat); items.Add(b);
                var c = new GameObject("support").transform; c.SetParent(root, false); c.localPosition = new Vector3(0.22f, 0, 0);
                Models.HandSupport(c, Vector3.zero, 0, false, false); Models.CylZ(c, 0.045f, 0.16f, -0.003f, -0.01f, 0, mat); items.Add(c);
                var views = new[] { new Vector3(-0.35f, 0.12f, 0.2f), new Vector3(0.35f, 0.12f, 0.1f), new Vector3(0, 0.1f, 0.4f), new Vector3(0.05f, 0.35f, -0.05f) };
                for (int i = 0; i < items.Count; i++)
                    for (int vi = 0; vi < views.Length; vi++)
                    {
                        var c0 = items[i].position; cam.transform.position = c0 + views[vi]; cam.transform.LookAt(c0); cam.fieldOfView = 40;
                        yield return LabFrames(2); yield return Shot("hand" + i + "_v" + vi);
                    }
                Destroy(root.gameObject);
            }
            if (LabWants("heads"))
            {
                // 头部特写：3/4 正面 + 正侧面
                for (int i = 0; i < 5; i++)
                {
                    var v0 = Models.Player(i, "head" + i); v0.transform.position = LAB;
                    float t = 0; for (int f = 0; f < 4; f++) { t += 0.05f; Models.AnimatePlayer(v0, 0, 0.05f, t); yield return null; }
                    var hp = v0.head.position - LAB;
                    foreach (var yaw in new[] { 150f, 90f })
                    {
                        v0.inner.localRotation = Quaternion.Euler(0, yaw, 0); yield return LabFrames(2);
                        LabCam(hp + new Vector3(0, 0.05f, -1.1f), hp, 32);
                        yield return Shot("h" + i + "_" + (int)yaw);
                    }
                    Destroy(v0.gameObject);
                }
            }
            if (LabWants("enemies"))
            {
                // 小怪逐个特写（3/4 前侧 + 侧面）
                foreach (int ty in new[] { 0, 1, 2, 3, 4, 8, 9, 10 })
                {
                    var ev = Models.Enemy(9000 + ty, ty, false); ev.transform.position = LAB + new Vector3(0, ty == 3 ? 1.4f : 0, 0); ev.transform.rotation = Quaternion.identity;
                    float sz = ty == 4 ? 2.6f : ty == 8 || ty == 9 || ty == 1 ? 2.0f : 1.4f;
                    foreach (var vw in new[] { new Vector3(1.1f, 0.6f, 2.2f), new Vector3(2.6f, 0.4f, 0.2f) })
                    { cam.transform.position = ev.transform.position + Vector3.up * sz * 0.45f + vw * sz; cam.transform.LookAt(ev.transform.position + Vector3.up * sz * 0.4f); cam.fieldOfView = 40; yield return LabFrames(3); yield return Shot("en" + ty + "_" + (vw.x > 2 ? "side" : "front")); }
                    Destroy(ev.gameObject);
                }
            }
            if (LabWants("thumbgrid"))
            {
                Models.LabThumb = true;
                var root = new GameObject("thumbLab").transform; root.position = LAB + new Vector3(0, 1.6f, 0);
                var mat = Mats.Lit(new Color(0.8f, 0.3f, 0.2f), Color.black, 0, 0.3f, 0.3f);
                var T = new[] { new Vector3(-6, -60, 90), new Vector3(6, -60, 90), new Vector3(-6, -60, -90), new Vector3(-6, 60, 90), new Vector3(30, -50, 90), new Vector3(-40, -70, 60) };
                for (int i = 0; i < T.Length; i++)
                {
                    var a = new GameObject("fist" + i).transform; a.SetParent(root, false); a.localPosition = new Vector3(-0.5f + i * 0.2f, 0, 0);
                    Fist(a, Vector3.zero, 1, 0); Models.CylZ(a, 0.016f, 0.13f, 0, 0, 0.0f, mat);
                    var hb = a.GetComponentInChildren<HandBones>(); var p = HandPose.Fist; p.thumbBase = T[i]; hb.Pose(p);
                }
                Models.LabThumb = false;
                foreach (var vw in new[] { new Vector3(0, 0.05f, 0.9f), new Vector3(0, 0.05f, -0.9f), new Vector3(0, 0.9f, 0.05f) })
                { cam.transform.position = root.position + vw; cam.transform.LookAt(root.position); cam.fieldOfView = 40; yield return LabFrames(2); yield return Shot("thumb_" + vw.z.ToString("0.0") + "_" + vw.y.ToString("0.0")); }
                Destroy(root.gameObject);
            }
            if (LabWants("gripgrid"))
            {
                // 每行：刀 id、握持轴偏移、位置偏移、爪子刀底座角度
                var G = new[] {
                    new[] { new Vector3(8, 0, 0), Vector3.zero, new Vector3(-0.08f, 0.05f, 0), new Vector3(0, 180, 0) },
                    new[] { new Vector3(8, 0, 0), new Vector3(0.4f, 0.1f, 0.4f), new Vector3(-0.08f, 0.05f, 0), new Vector3(0, 180, 0) },
                    new[] { new Vector3(8, 0, 0), new Vector3(0.5f, 0.35f, 0.5f), new Vector3(-0.08f, 0.05f, 0), new Vector3(0, 180, 0) },
                    new[] { new Vector3(8, 0, 0), new Vector3(0.6f, 0.0f, 0.7f), new Vector3(-0.05f, 0.05f, 0), new Vector3(0, 180, 0) },
                    new[] { new Vector3(8, 0, 0), new Vector3(0.3f, 0.5f, 0.2f), new Vector3(-0.05f, 0.03f, 0), new Vector3(0, 180, 0) },
                    new[] { new Vector3(8, 0, 0), new Vector3(0.7f, 0.3f, 0.3f), new Vector3(-0.05f, 0.03f, 0), new Vector3(0, 180, 0) },
                    new[] { new Vector3(4, 0, 0), new Vector3(-0.25f, 0, 0), new Vector3(0.08f, 0, 0), Vector3.zero },
                    new[] { new Vector3(4, 0, 0), new Vector3(-0.4f, 0, 0.1f), new Vector3(0.1f, -0.02f, 0), Vector3.zero },
                    new[] { new Vector3(4, 0, 0), new Vector3(-0.3f, -0.15f, 0.25f), new Vector3(0.12f, -0.05f, 0), Vector3.zero },
                    new[] { new Vector3(4, 0, 0), new Vector3(-0.5f, 0.1f, 0.3f), new Vector3(0.14f, -0.04f, 0.02f), Vector3.zero },
                    new[] { new Vector3(4, 0, 0), new Vector3(-0.5f, 0.1f, 0.3f), new Vector3(0.14f, -0.04f, 0.02f), Vector3.zero },
                };
                for (int c = 0; c < G.Length; c++)
                {
                    int kn = (int)G[c][0].x; labGrip = G[c][1]; labRp = G[c][2];
                    if (kn == 8) karaBase1 = G[c][3];
                    yield return LabKnife(kn, 0, 0, 1);
                    foreach (var f in Directory.GetFiles(labDir, "k" + kn + "_0_00.png")) File.Move(f, Path.Combine(labDir, "gg" + c.ToString("00") + "_k" + kn + ".png"));
                }
                labGrip = labRp = Vector3.zero; karaBase1 = new Vector3(0, 180, 0);
            }
            if (LabWants("karagrid"))
            {
                var B = new[] {
                    new[] { new Vector3(0, 180, 0), Vector3.zero },
                    new[] { new Vector3(0, 180, 0), new Vector3(0, 0, 180) },
                };
                var P = new[] { new[] { Vector3.zero, Vector3.zero }, new[] { Vector3.zero, new Vector3(60, 0, 0) }, new[] { Vector3.zero, new Vector3(85, 0, 20) }, new[] { Vector3.zero, new Vector3(-60, 0, 0) }, new[] { new Vector3(0.02f, 0.03f, 0), new Vector3(70, 20, -20) } };
                karaRingAt = new Vector3(0.01f, -0.03f, 0.03f);                for (int b = 0; b < B.Length; b++)
                    for (int p = 0; p < P.Length; p++)
                    {
                        karaBase1 = B[b][0]; karaBase2 = B[b][1]; labRp = P[p][0]; labHr = P[p][1];
                        yield return LabKnife(8, 0, 0, 1);
                        foreach (var f in Directory.GetFiles(labDir, "k8_0_00.png")) File.Move(f, Path.Combine(labDir, "kara_b" + b + "_p" + p + ".png"));
                    }
                labRp = labHr = Vector3.zero; karaBase1 = new Vector3(160, 180, 0); karaBase2 = Vector3.zero;
            }
            if (LabWants("maps"))
            {
                // 每种布局各拍一张俯瞰 + 一张出生点视角；最后是三个首领场地
                var list = new List<Vector2Int>();
                for (int a = 0; a < 3; a++) for (int l = 0; l < GameData.LayoutNames[a].Length; l++) list.Add(new Vector2Int(a * 5 + 1 + l, l));
                list.Add(new Vector2Int(5, 0)); list.Add(new Vector2Int(10, 0)); list.Add(new Vector2Int(15, 0));
                foreach (var it in list)
                {
                    GameData.forceLayout = it.y; BuildMap(1234 + it.x * 7, it.x); GameData.forceLayout = -1;
                    cam.fieldOfView = 60; cam.farClipPlane = 600;
                    cam.transform.position = new Vector3(0, 62, -50); cam.transform.LookAt(new Vector3(0, 0, -2));
                    yield return LabFrames(4); yield return Shot("map_f" + it.x.ToString("00") + "_top");
                    float cz = GameData.BossAt(it.x) >= 0 ? 18 : 0;
                    cam.fieldOfView = 75; cam.transform.position = new Vector3(0, 1.7f, cz); cam.transform.rotation = Quaternion.Euler(4, cz > 0 ? 180 : 0, 0);
                    yield return LabFrames(3); yield return Shot("map_f" + it.x.ToString("00") + "_eye");
                    Debug.Log("[Maps] floor " + it.x + " layout=" + map.layout + " obs=" + map.obs.Count);
                }
            }
            if (LabWants("shopall"))
            {
                Save.Load(); labActive = false; cam.enabled = false; screen = UiScreen.Shop;
                for (int kn = 0; kn < Knives.All.Length; kn++) { shopSel = kn; shopSkin = 0; yield return LabFrames(12); yield return Shot("shop_" + kn); }
                screen = UiScreen.Menu; labActive = true; cam.enabled = true;
            }
            for (int kn = 0; kn < Knives.All.Length; kn++)
                if (LabWants("kclose") || LabWants("kclose" + kn))
                {
                    // 单把刀特写：侧面 + 斜面两张
                    var kp = Models.Knife(kn, LabWants("skin") ? 2 : 0);
                    float len = kn == 2 ? 1.0f : kn == 3 ? 1.05f : kn == 4 ? 0.62f : kn == 8 ? 0.3f : 0.36f;
                    kp.transform.position = LAB + new Vector3(0, 1.2f, 0);
                    LabCam(new Vector3(0, 1.2f, -len * 1.35f), new Vector3(0, 1.2f, 0), 40);
                    kp.transform.rotation = Quaternion.Euler(0, 90, 0); kp.transform.position = LAB + new Vector3(0, 1.2f, 0) + new Vector3(-len * 0.25f, 0, 0);
                    yield return LabFrames(2); yield return Shot("kc" + kn + "_side");
                    kp.transform.rotation = Quaternion.Euler(-25, 125, 15);
                    yield return LabFrames(2); yield return Shot("kc" + kn + "_angle");
                    Destroy(kp.gameObject);
                }
            if (LabWants("knives"))
            {
                // 刀阵列（商店展示）
                LabCam(new Vector3(0, 1.2f, -1.4f), new Vector3(0, 1.2f, 0), 40);
                var list = new List<GameObject>();
                for (int kn = 0; kn < Knives.All.Length; kn++)
                {
                    var kp = Models.Knife(kn, kn % Knives.Skins.Length);
                    kp.transform.position = LAB + new Vector3(-0.8f + (kn % 5) * 0.4f, 1.45f - (kn / 5) * 0.55f, 0);
                    kp.transform.rotation = Quaternion.Euler(0, 0, 25) * Quaternion.Euler(0, 90, 0);
                    list.Add(kp.gameObject);
                }
                yield return LabFrames(2);
                yield return Shot("knives_all");
                foreach (var o in list) Destroy(o);
            }
        }
        IEnumerator LabFrames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator LabRun()
        {
            yield return null;
            var studio = BuildStudio();
            // ---------- 角色阵列 ----------
            if (LabWants("chars"))
            {
                var views = new PlayerView[5];
                for (int i = 0; i < 5; i++)
                {
                    views[i] = Models.Player(i, "lab" + i);
                    views[i].transform.position = LAB + new Vector3((i - 2) * 1.5f, 0, 0);
                    views[i].inner.localRotation = Quaternion.Euler(0, 180, 0);
                }
                float t = 0;
                for (int f = 0; f < 10; f++) { t += 0.05f; foreach (var v in views) Models.AnimatePlayer(v, 0.5f, 0.05f, t); yield return null; }
                LabCam(new Vector3(0, 1.4f, -7.2f), new Vector3(0, 1.0f, 0), 42);
                yield return Shot("c00_lineup_front");
                foreach (var v in views) v.inner.localRotation = Quaternion.Euler(0, 20, 0);
                yield return LabFrames(3);
                yield return Shot("c01_lineup_back");
                // 单人特写：正面 3/4 + 背面 3/4 + 跑动
                for (int i = 0; i < 5; i++)
                {
                    foreach (var v in views) v.gameObject.SetActive(v == views[i]);
                    var v0 = views[i]; v0.transform.position = LAB;
                    v0.inner.localRotation = Quaternion.Euler(0, 150, 0);
                    LabCam(new Vector3(0.0f, 1.5f, -3.0f), new Vector3(0, 1.1f, 0), 38);
                    for (int f = 0; f < 4; f++) { t += 0.05f; Models.AnimatePlayer(v0, 0.5f, 0.05f, t); yield return null; }
                    yield return Shot("c1" + i + "_front");
                    v0.inner.localRotation = Quaternion.Euler(0, 35, 0);
                    for (int f = 0; f < 12; f++) { t += 0.05f; Models.AnimatePlayer(v0, 7f, 0.05f, t); yield return null; }
                    yield return Shot("c2" + i + "_back_run");
                }
                foreach (var v in views) Destroy(v.gameObject);
            }
            if (LabWants("kanehd")) yield return LabKane();
            if (LabWants("kanegun")) yield return LabKaneGuns();
            if (LabWants("kanetp")) yield return LabKaneTP();
            // ---------- 第一人称枪模 ----------
            if (LabWants("vm"))
            {
                LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
                for (int i = 0; i < 5; i++)
                {
                    var r = Models.ViewModel(i);
                    r.transform.SetParent(cam.transform, false); r.transform.localPosition = VM_HIP + r.hipAdj; r.transform.localScale = Vector3.one * VM_SCALE;
                    yield return LabFrames(2);
                    yield return Shot("v0" + i + "_hip");
                    Destroy(r.gameObject);
                    var s = Models.ViewModel(i, false);
                    s.transform.position = LAB + new Vector3(0, 1.2f, 0); s.transform.rotation = Quaternion.Euler(0, -90, 0);
                    LabCam(new Vector3(0.0f, 1.25f, -1.25f), new Vector3(0, 1.2f, 0), 40);
                    yield return LabFrames(2); yield return Shot("v0" + i + "_side");
                    LabCam(new Vector3(0.0f, 2.6f, -0.01f), new Vector3(0, 1.2f, 0), 40);
                    yield return LabFrames(2); yield return Shot("v0" + i + "_top");
                    Destroy(s.gameObject);
                    LabCam(new Vector3(0, 1.6f, -2), new Vector3(0, 1.6f, 10), 72);
                }
            }
            yield return LabExtra();
            yield return new WaitForSeconds(0.3f);
            Application.Quit();
        }
    }
}
