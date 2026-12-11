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
            v.inner.localPosition = new Vector3(0, -0.34f * ck, 0);
            v.head.localRotation = Quaternion.Euler(-pitch, 0, 0);
            v.walkAmt = Mathf.Clamp01(spd / 6f); v.walk += spd * dt * 1.7f;
            float sw = Mathf.Sin(v.walk) * 38 * v.walkAmt;
            if (v.legL != null) { v.legL.localRotation = Quaternion.Euler(sw * (1 - 0.5f * ck) - 62 * ck, 0, 0); v.legR.localRotation = Quaternion.Euler(-sw * (1 - 0.5f * ck) - 48 * ck, 0, 0); }
            Models.AnimatePlayer(v, spd, dt, t);
            if (v.aim != null) v.aim.localRotation = Quaternion.Euler(-pitch * 0.8f, 0, 0);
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
