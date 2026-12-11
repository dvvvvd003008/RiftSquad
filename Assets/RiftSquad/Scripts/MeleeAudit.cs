// 裂隙小队 · 持刀姿势的客观检查（相机空间，逐帧）：
//   backDot   手背法线 · 指向相机的方向：待机 < 0.3（相机看到的是拇指 / 食指一侧和握刀的手指，不是整块手背）
//   bladeSide 握点→刀尖 · 手的拇指侧方向：正握 > 0.5（刀从虎口一侧伸出）；反手刀 / 爪子刀 < -0.5（从小指一侧伸出）
//   thumbUp   拇指侧方向在相机空间的 y > 0
//   foreX/Y   前臂（手腕→肘）在相机空间：右手 x > 0、y < 0（从画面右下进入）；左手 x < 0
//   wrap      四个指尖到刀柄轴线的最大距离 < 4 cm（真的握住了）
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        public struct GripM { public float backDot, bladeSide, thumbUp, foreX, foreY, wrap, wristBend; public bool tipOnScreen; }

        static GripM MeasureGrip(Transform camT, Transform outerHand, Transform fo, KnifeParts kp, int side)
        {
            var g = new GripM();
            var hb = outerHand.GetComponentInChildren<HandBones>(); if (hb == null || kp == null) return g;
            var h = hb.transform; var hp = h.position;
            var back = h.right * hb.side;
            var toCam = (camT.position - hp).normalized;
            g.backDot = Vector3.Dot(back, toCam);
            // 刀从拳头哪一侧伸出：用刀柄轴（刀模本地 +z，指向刀身）；爪子刀是弯刃，用刀尖
            var tipT = kp.trailTip != null ? kp.trailTip : kp.blade != null ? kp.blade : kp.transform;
            var bladeDir = kp.id == 8 ? (tipT.position - hp).normalized : kp.transform.forward;
            g.bladeSide = Vector3.Dot(bladeDir, h.up);
            g.thumbUp = camT.InverseTransformDirection(h.up).y;
            var foreDir = hb.kfore != null ? hb.kfore.forward : fo != null ? fo.forward : -h.forward;
            var fc = camT.InverseTransformDirection(foreDir); g.foreX = fc.x * side; g.foreY = fc.y;
            // 手腕弯曲：前臂（手腕→肘）和「手指反方向」的夹角。真人手腕屈伸 ±70°、侧偏 ±30°，这里要求 < 50°，
            // 否则手会对着前臂折过去（看起来就是反关节）
            g.wristBend = Vector3.Angle(foreDir, -h.forward);
            var tc = camT.InverseTransformPoint(tipT.position);
            g.tipOnScreen = tc.z > 0.15f && Mathf.Abs(tc.x / tc.z) < 0.85f && Mathf.Abs(tc.y / tc.z) < 0.5f;
            var ax = kp.transform.forward; var a0 = kp.transform.position; float sc = Mathf.Max(1e-4f, h.lossyScale.x); float worst = 0;
            for (int f = 0; f < 4; f++)
            {
                var d = hb.fingers[f * 3 + 2]; if (d == null) continue;
                var tip = d.TransformPoint(new Vector3(0, 0, 0.018f));
                var v = tip - a0; var perp = v - ax * Vector3.Dot(v, ax);
                worst = Mathf.Max(worst, perp.magnitude / sc);
            }
            g.wrap = worst;
            return g;
        }

        // 网格搜索每把刀的手背方向：满足待机各项后，取手背最接近「侧对镜头」（backDot ≈ -0.1）且拇指朝上的
        public void GripSearch()
        {
            var camT = new GameObject("gripSearchCam").transform; drawT = 9; drawDur = 1;
            for (int kn = 0; kn < Knives.All.Length; kn++)
            {
                var k = Knives.All[kn]; if (k.id != 5) continue;
                var r = BuildMeleeRig(kn, 0, 0); r.transform.SetParent(camT, false);
                bool pinky = k.id == 6 || k.id == 8; float best = 1e9f; Vector3 bp = Vector3.zero, bgo = Vector3.zero, beo = Vector3.zero; GripM bg = new GripM(); int nearL = 0, okR = 0; float minL = 999; string lDbg = "";
                // 刀身方向 D（相机空间）：水平角 yaw（负 = 朝左）、仰角 pitch；手背方向 pn 网格
                foreach (var eo in new[] { Vector3.zero, new Vector3(0.05f, 0.15f, -0.12f), new Vector3(0.1f, 0.28f, -0.25f), new Vector3(0.12f, 0.35f, -0.4f), new Vector3(-0.08f, 0.2f, -0.2f) })
                for (int yawI = -12; yawI <= 11; yawI++)
                    for (int pitI = 0; pitI < 6; pitI++)
                    {
                        float yaw = yawI * 15f, pit = (pinky ? -50f : 10f) + pitI * 14f;
                        var D = Quaternion.Euler(-pit, yaw, 0) * Vector3.forward;
                        foreach (float x in new[] { -0.4f, -0.1f, 0.2f, 0.5f, 0.8f, 1.1f })
                            foreach (float y in new[] { -0.6f, -0.3f, 0f, 0.3f, 0.6f, 0.9f })
                                foreach (float z in new[] { -0.7f, -0.4f, -0.1f, 0.2f, 0.5f, 0.8f })
                                {
                                    labPn = new Vector3(x, y, z); labGripAbs = D; labElbowOfs = eo == Vector3.zero ? new Vector3(0, 0, 1e-5f) : eo;
                                    var I0 = Idle(k); float gx = Mathf.DeltaAngle(0, I0.hr.x); if (Mathf.Abs(gx) > 62) continue;   // 欧拉角离万向锁远一点，挥砍时手腕才不会一帧甩几十度
                                    ApplyMeleePose(r, I0, k);
                                    var g = MeasureGrip(camT, r.handR, r.foreR, r.k1, 1);
                                    var hc = camT.InverseTransformPoint(r.handR.position); var tc = camT.InverseTransformPoint((r.k1.trailTip != null ? r.k1.trailTip : r.k1.transform).position);
                                    bool longB = k.id == 2 || k.id == 3;
                                    bool tipOk = longB ? tc.z > 0.15f && tc.y > hc.y && tc.x / tc.z > hc.x / hc.z - 0.02f : g.tipOnScreen && (pinky || (tc.y > hc.y + 0.02f && tc.x < hc.x));
                                    bool ok = g.backDot < 0.25f && g.backDot > -0.6f && g.thumbUp > (k.id == 8 ? 0.02f : 0.15f) && g.foreX > 0 && g.foreY < 0 && (pinky ? g.bladeSide < -0.5f : g.bladeSide > 0.5f) && g.wristBend < 45 && tipOk && g.wrap < 0.04f;
                                    if (ok) okR++; if (k.dual && r.k2 != null) { var gl = MeasureGrip(camT, r.handL, r.foreL, r.k2, -1); if (ok && gl.wristBend < 70) nearL++; if (ok && gl.wristBend < minL) { minL = gl.wristBend; lDbg = "L backDot=" + gl.backDot.ToString("0.00") + " thumbUp=" + gl.thumbUp.ToString("0.00") + " foreX=" + gl.foreX.ToString("0.00") + " bend=" + gl.wristBend.ToString("0") + " D=" + D.ToString("F2") + " pn=" + labPn.ToString("F2") + " eo=" + eo.ToString("F2"); } ok &= gl.backDot < 0.3f && gl.thumbUp > 0 && gl.wristBend < 50 && gl.foreX > 0; }
                                    if (!ok) continue;
                                    float sc = g.wristBend / 45f + Mathf.Abs(g.backDot + 0.1f) - 0.3f * g.thumbUp - (longB || k.id == 4 ? 1.2f * D.y : 0) + 0.8f * eo.magnitude + 0.5f * (D - GripDir(k.id, 1)).magnitude * 0 ;
                                    if (sc < best) { best = sc; bp = labPn; bgo = D; beo = eo; bg = g; }
                                }
                    }
                Debug.Log("[GripSearch] knife " + kn + " id " + k.id + (best < 1e8f ? " best pn=" + bp.ToString("F2") + " gripDir=" + bgo.ToString("F2") + " elbowOfs=" + beo.ToString("F2") + " wristBend=" + bg.wristBend.ToString("0") + " backDot=" + bg.backDot.ToString("0.00") + " thumbUp=" + bg.thumbUp.ToString("0.00") + " side=" + bg.bladeSide.ToString("0.00") + " fore=(" + bg.foreX.ToString("0.00") + "," + bg.foreY.ToString("0.00") + ")" : " NONE") + (k.dual ? " nearL=" + nearL + " okR=" + okR + " " + lDbg : ""));
                DestroyImmediate(r.gameObject);
            }
            labPn = Vector3.zero; labGripAbs = Vector3.zero; labElbowOfs = Vector3.zero; DestroyImmediate(camT.gameObject);
        }

        // 返回不通过的项数；log 里是每把刀每项指标的数值
        public int GripAudit(StringBuilder log, int charId)
        {
            int bad = 0, nbArm = 0; float maxInspBend = 0;
            var camT = new GameObject("gripAuditCam").transform;
            float dt0 = drawT, dd0 = drawDur; drawT = 9; drawDur = 1;
            for (int kn = 0; kn < Knives.All.Length; kn++)
            {
                var k = Knives.All[kn];
                var r = BuildMeleeRig(kn, 0, charId); r.transform.SetParent(camT, false);
                bool pinky = k.id == 6 || k.id == 8;
                // 待机
                var I = Idle(k); ApplyMeleePose(r, I, k);
                var gi = MeasureGrip(camT, r.handR, r.foreR, r.k1, 1); maxInspBend = 0;
                // 挥砍 / 检视全过程
                float maxBack = gi.backDot, minSide = pinky ? -gi.bladeSide : gi.bladeSide, maxWrap = gi.wrap;
                var sets = new List<List<MKey>> { SwingKeys(k, 0, 0), SwingKeys(k, 0, 1), SwingKeys(k, 0, 2), SwingKeys(k, 1, 0), InspectKeys(k) };
                for (int s = 0; s < sets.Count; s++)
                    for (int i = 0; i <= 30; i++)
                    {
                        var m = Sample(sets[s], i / 30f, s < 4); if (k.id == 3) m.x = 1;
                        float it0 = inspectT; if (s == 4) inspectT = 1;
                        ApplyMeleePose(r, m, k); inspectT = it0;
                        var g = MeasureGrip(camT, r.handR, r.foreR, r.k1, 1);
                        if (s == 4) maxInspBend = Mathf.Max(maxInspBend, g.wristBend);
                        maxBack = Mathf.Max(maxBack, g.backDot); if (k.id != 8) minSide = Mathf.Min(minSide, pinky ? -g.bladeSide : g.bladeSide);   // 爪子刀转刀时刀会绕指环翻过来
                        if (k.id != 8) maxWrap = Mathf.Max(maxWrap, g.wrap);   // 爪子刀转刀时是挂在食指指环上转，手指本来就松开
                    }
                bool okBend = gi.wristBend < 50 && (gi.tipOnScreen || k.id == 2 || k.id == 3 || k.id == 4 || k.id == 6);   // 反手刀：刀尖朝下，可以出画面
                // v1.3.1：以前只查手背和视线的夹角，漏掉了「前臂几乎竖直、刀尖朝回指着镜头」——镜头看到的是拳头顶上的指背，像反握。
                // 现在加两项：前臂（肘→腕）在镜头空间里不能太竖（y < 0.6），正握的刀身不能朝镜头倒（z > -0.15）
                ApplyMeleePose(r, I, k);
                var fdc = camT.InverseTransformDirection(-(r.handR.GetComponentInChildren<HandBones>().kfore != null ? r.handR.GetComponentInChildren<HandBones>().kfore.forward : r.foreR.forward));
                var bdc = camT.InverseTransformDirection(r.k1.transform.forward);
                bool okArm = fdc.y < 0.6f && fdc.z > 0.4f && (pinky || bdc.z > -0.15f); nbArm = okArm ? 0 : 1;
                bool okBack = gi.backDot < (k.id == 8 ? 0.55f : 0.3f), okSide = k.id == 8 || (pinky ? gi.bladeSide < -0.5f : gi.bladeSide > 0.5f), okThumb = gi.thumbUp > (k.id == 8 ? -0.3f : 0), okFore = gi.foreX > 0 && gi.foreY < 0, okWrap = gi.wrap < 0.04f;
                bool okAll = okSide && (k.id == 8 || minSide > 0.5f) && maxWrap < 0.04f;   // 握法全过程不能变（刀固定在拳头里）
                int nb = nbArm + (okBend ? 0 : 1) + (okBack ? 0 : 1) + (okSide ? 0 : 1) + (okThumb ? 0 : 1) + (okFore ? 0 : 1) + (okWrap ? 0 : 1) + (okAll ? 0 : 1);
                bad += nb;
                string line = "[GripAudit] char " + charId + " knife " + kn + " (" + k.name + ") idle backDot=" + gi.backDot.ToString("0.00") + (okBack ? "" : "!") +
                    " bladeSide=" + gi.bladeSide.ToString("0.00") + (okSide ? "" : "!") + " thumbUp=" + gi.thumbUp.ToString("0.00") + (okThumb ? "" : "!") +
                    " fore=(" + gi.foreX.ToString("0.00") + "," + gi.foreY.ToString("0.00") + ")" + (okFore ? "" : "!") + " wrap=" + (gi.wrap * 100).ToString("0.0") + "cm" + (okWrap ? "" : "!") + " wristBend=" + gi.wristBend.ToString("0") + (gi.tipOnScreen ? "" : " tipOff") + (okBend ? "" : "!") +
                    " foreUp=" + fdc.y.ToString("0.00") + " foreFwd=" + fdc.z.ToString("0.00") + " bladeZ=" + bdc.z.ToString("0.00") + (okArm ? "" : "!") + " inspBend=" + maxInspBend.ToString("0") + " | swings maxBack=" + maxBack.ToString("0.00") + " minSide=" + minSide.ToString("0.00") + " maxWrap=" + (maxWrap * 100).ToString("0.0") + "cm" + (okAll ? "" : "!") + (nb == 0 ? " OK" : " BAD");
                Debug.Log(line); if (log != null) log.AppendLine(line);
                // 双刀：左手也查
                if (k.dual && r.k2 != null)
                {
                    ApplyMeleePose(r, I, k);
                    var gl = MeasureGrip(camT, r.handL, r.foreL, r.k2, -1);
                    bool okL = gl.backDot < 0.3f && gl.bladeSide > 0.5f && gl.thumbUp > 0 && gl.foreX > 0 && gl.wrap < 0.04f;
                    if (!okL) bad++;
                    string l2 = "[GripAudit] char " + charId + " knife " + kn + " LEFT idle backDot=" + gl.backDot.ToString("0.00") + " bladeSide=" + gl.bladeSide.ToString("0.00") + " thumbUp=" + gl.thumbUp.ToString("0.00") + " fore=(" + gl.foreX.ToString("0.00") + "," + gl.foreY.ToString("0.00") + ") wrap=" + (gl.wrap * 100).ToString("0.0") + "cm" + (okL ? " OK" : " BAD");
                    Debug.Log(l2); if (log != null) log.AppendLine(l2);
                }
                DestroyImmediate(r.gameObject);
            }
            drawT = dt0; drawDur = dd0;
            DestroyImmediate(camT.gameObject);
            return bad;
        }
    }
}
