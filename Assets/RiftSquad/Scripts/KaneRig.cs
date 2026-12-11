// 裂隙小队 · 第三人称凯恩：带骨架模型的 60 根骨 + 20 个动作接到高精度凯恩上（数据由 Tools/bake_kane_rig.py 生成）
// - 高模每个 LOD 的蒙皮权重是从骨架模型最近顶点抄过来的，LOD 体系不变
// - 下半身 / 躯干播动作（待机、走、跑、冲刺、后退、蹲走、跳、受击、死亡），按移动速度和方向自动选，远端也一样（速度、蹲、跳、受击、死亡都从同步的位置 / 血量推出来）
// - 上半身：脊柱跟着俯仰瞄准；右手 IK 握枪（左手托护木），手指弯成握把姿势
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public class KaneClip { public string name; public int nF; public float fps; public bool loop; public float[] f; public float Len { get { return (nF - 1) / fps; } } }
    public class KaneRigData
    {
        public string[] names; public int[] parent; public Vector3[] bpos; public Quaternion[] brot;
        public Dictionary<string, KaneClip> clips = new Dictionary<string, KaneClip>(); public BoneWeight[][] skin = new BoneWeight[4][];
        public int Ix(string n) { return System.Array.IndexOf(names, n); }
    }

    public static partial class Models
    {
        public static bool KaneAnim = true;   // 第三人称凯恩用骨架动作（关掉 = 以前的程序化 IK）
        static KaneRigData kaneRig; static bool kaneRigTried;
        public static KaneRigData LoadKaneRig()
        {
            if (kaneRigTried) return kaneRig; kaneRigTried = true;
            try
            {
                var sj = Resources.Load<TextAsset>("Kane/Rig/skel"); var an = Resources.Load<TextAsset>("Kane/Rig/anim");
                if (sj == null || an == null) return null;
                var g = (Dictionary<string, object>)MiniJson.Parse(sj.text); var d = new KaneRigData();
                var nl = (List<object>)g["names"]; int nJ = nl.Count;
                d.names = new string[nJ]; d.parent = new int[nJ]; d.bpos = new Vector3[nJ]; d.brot = new Quaternion[nJ];
                var pl = (List<object>)g["parent"]; var pp = (List<object>)g["pos"]; var pr = (List<object>)g["rot"];
                for (int i = 0; i < nJ; i++)
                {
                    d.names[i] = (string)nl[i]; d.parent[i] = (int)MiniJson.F(pl[i]); d.bpos[i] = MiniJson.V3(pp[i]);
                    var q = (List<object>)pr[i]; d.brot[i] = new Quaternion(MiniJson.F(q[0]), MiniJson.F(q[1]), MiniJson.F(q[2]), MiniJson.F(q[3]));
                }
                var b = an.bytes; int o = 4; int nC = System.BitConverter.ToInt32(b, o); o += 4; int nJ2 = System.BitConverter.ToInt32(b, o); o += 4;
                if (nJ2 != nJ) return null;
                for (int c = 0; c < nC; c++)
                {
                    int ln = b[o]; o += 1; var k = new KaneClip(); k.name = System.Text.Encoding.UTF8.GetString(b, o, ln); o += ln;
                    k.nF = System.BitConverter.ToInt32(b, o); o += 4; k.fps = System.BitConverter.ToSingle(b, o); o += 4; k.loop = b[o] != 0; o += 1;
                    int n = k.nF * (3 + 4 * nJ); k.f = new float[n]; System.Buffer.BlockCopy(b, o, k.f, 0, n * 4); o += n * 4;
                    d.clips[k.name] = k;
                }
                for (int l = 0; l < 4; l++)
                {
                    var sk = Resources.Load<TextAsset>("Kane/Rig/LOD" + l + "_skin"); if (sk == null) return null;
                    var sb = sk.bytes; int nV = System.BitConverter.ToInt32(sb, 4); var bw = new BoneWeight[nV]; int wo = 8 + nV * 4;
                    for (int i = 0; i < nV; i++)
                    {
                        var w = new BoneWeight();
                        w.boneIndex0 = sb[8 + i * 4]; w.boneIndex1 = sb[9 + i * 4]; w.boneIndex2 = sb[10 + i * 4]; w.boneIndex3 = sb[11 + i * 4];
                        w.weight0 = System.BitConverter.ToSingle(sb, wo + i * 16); w.weight1 = System.BitConverter.ToSingle(sb, wo + i * 16 + 4);
                        w.weight2 = System.BitConverter.ToSingle(sb, wo + i * 16 + 8); w.weight3 = System.BitConverter.ToSingle(sb, wo + i * 16 + 12);
                        bw[i] = w;
                    }
                    d.skin[l] = bw;
                }
                kaneRig = d;
            }
            catch (System.Exception e) { Debug.LogWarning("[KaneRig] " + e); kaneRig = null; }
            return kaneRig;
        }

        // 在 kroot（高模网格空间）下建 60 根骨，返回骨骼数组（绑定姿势）
        static Transform[] BuildKaneSkeleton(KaneRigData d, Transform kroot)
        {
            int n = d.names.Length; var t = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                t[i] = new GameObject("k_" + d.names[i]).transform;
                int p = d.parent[i]; t[i].SetParent(p < 0 ? kroot : t[p], false);
                var pr = p < 0 ? Quaternion.identity : d.brot[p]; var pp = p < 0 ? Vector3.zero : d.bpos[p];
                t[i].localRotation = Quaternion.Inverse(pr) * d.brot[i]; t[i].localPosition = Quaternion.Inverse(pr) * (d.bpos[i] - pp);
            }
            return t;
        }
    }

    public class KaneAnimRig : MonoBehaviour
    {
        public PlayerView v; public CharHDRig hd; public KaneRigData d; public Transform[] J; public Transform kroot;
        Quaternion[] bindL, cur, prev, tmpA, tmpB; Vector3 curHip, prevHip, bindHip;
        int iHips, iSpine, iChest, iNeck, iHead;
        readonly int[] armIx = new int[6]; readonly int[] legIx = new int[6];
        readonly List<int>[] fingers = { new List<int>(), new List<int>() }; readonly List<Vector3>[] fAxis = { new List<Vector3>(), new List<Vector3>() }; readonly List<bool>[] fThumb = { new List<bool>(), new List<bool>() };
        Vector3[] fingerLocal = new Vector3[2], palmLocal = new Vector3[2];
        Vector3 lastPos, vel; bool init; float phase, blendT = 1, oneT, deadT, hitT = -1; string state = "idle", oneShot;
        public bool dead; public float DeadT { get { return deadT; } }
        public string State { get { return oneShot ?? state; } }
        public float gripCurl;   // 测试用：当前握把弯曲
        Transform torsoHit; bool torsoSearched; float twistK, groundY = 1e9f, nextColScan; PlayerPart[] parts; bool colsOff;
        public static Vector3 RifleGunPos = new Vector3(0.06f, -0.2f, 0.26f);

        public void Init()
        {
            int n = d.names.Length; bindL = new Quaternion[n]; cur = new Quaternion[n]; prev = new Quaternion[n]; tmpA = new Quaternion[n]; tmpB = new Quaternion[n];
            for (int i = 0; i < n; i++) { bindL[i] = J[i].localRotation; cur[i] = bindL[i]; }
            iHips = d.Ix("Hips"); iSpine = d.Ix("Spine"); iChest = d.Ix("UpperChest"); iNeck = d.Ix("Neck"); iHead = d.Ix("Head");
            bindHip = J[iHips].localPosition; curHip = bindHip;
            string[] arm = { "RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand" };
            string[] leg = { "RightUpperLeg", "RightLowerLeg", "RightFoot", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot" };
            for (int i = 0; i < 6; i++) { armIx[i] = d.Ix(arm[i]); legIx[i] = d.Ix(leg[i]); }
            // 手指弯曲轴：绑定姿势是 T 字、掌心朝下 → 弯曲轴 = 手指方向 × 掌心法线；符号用试转校正（指尖要往掌心那边走）
            var down = -v.inner.up;
            for (int s = 0; s < 2; s++)
            {
                string S = s == 0 ? "Right" : "Left"; var hand = J[d.Ix(S + "Hand")];
                var mid = J[d.Ix(S + "MiddleProximal")];
                fingerLocal[s] = hand.InverseTransformDirection((mid.position - hand.position).normalized);
                palmLocal[s] = hand.InverseTransformDirection(down);
                foreach (var f in new[] { "Index", "Middle", "Ring", "Little", "Thumb" })
                    foreach (var seg in new[] { "Proximal", "Intermediate", "Distal" })
                    {
                        int k = d.Ix(S + f + seg); if (k < 0) continue;
                        var jt = J[k]; Vector3 dir;
                        if (jt.childCount > 0) dir = (jt.GetChild(0).position - jt.position).normalized; else dir = (jt.position - jt.parent.position).normalized;
                        var axisW = Vector3.Cross(dir, down); if (f == "Thumb") axisW = Vector3.Cross(dir, v.inner.forward * 0.3f + down).normalized * -1;
                        var ax = jt.InverseTransformDirection(axisW.normalized);
                        // 试转 30°：同一个局部方向转完以后应该往掌心那边（向下）走，不然轴取反
                        var dLocal = Quaternion.Inverse(jt.rotation) * dir;
                        var after = jt.rotation * Quaternion.AngleAxis(30, ax) * dLocal;
                        if (Vector3.Dot(after - dir, down) < 0 && f != "Thumb") ax = -ax;
                        fingers[s].Add(k); fAxis[s].Add(ax); fThumb[s].Add(f == "Thumb");
                    }
            }
            lastPos = transform.position; init = true;
        }

        void Sample(KaneClip c, float t, Quaternion[] outR, out Vector3 hip)
        {
            int n = d.names.Length, st = 3 + 4 * n;
            float ft = c.loop ? Mathf.Repeat(t, c.Len) * c.fps : Mathf.Clamp(t, 0, c.Len) * c.fps;
            int f0 = Mathf.Min(c.nF - 1, Mathf.FloorToInt(ft)), f1 = Mathf.Min(c.nF - 1, f0 + 1); float u = ft - f0;
            if (c.loop && f0 == c.nF - 1) { f1 = 0; }
            int a = f0 * st, b = f1 * st;
            hip = Vector3.Lerp(new Vector3(c.f[a], c.f[a + 1], c.f[a + 2]), new Vector3(c.f[b], c.f[b + 1], c.f[b + 2]), u);
            for (int i = 0; i < n; i++)
            {
                int ia = a + 3 + i * 4, ib = b + 3 + i * 4;
                outR[i] = Quaternion.Slerp(new Quaternion(c.f[ia], c.f[ia + 1], c.f[ia + 2], c.f[ia + 3]), new Quaternion(c.f[ib], c.f[ib + 1], c.f[ib + 2], c.f[ib + 3]), u);
            }
        }
        KaneClip C(string n) { KaneClip c; d.clips.TryGetValue(n, out c); return c; }

        public void Hit() { if (!dead && oneShot == null) { oneShot = null; hitT = 0; } }

        void LateUpdate()
        {
            if (!init || v == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            var p = transform.position; var raw = (p - lastPos) / dt; lastPos = p;
            if (raw.magnitude > 30) raw = Vector3.zero;   // 复活 / 传送
            vel = Vector3.Lerp(vel, raw, Mathf.Clamp01(dt * 10));
            var I = v.inner; var flat = new Vector3(vel.x, 0, vel.z);
            float fwd = Vector3.Dot(flat, I.forward), side = Vector3.Dot(flat, I.right), spd = flat.magnitude;
            float ck = Mathf.SmoothStep(0, 1, v.crouchK);
            int n = d.names.Length;

            // ---------- 选状态 ----------
            string want;
            if (dead) want = "dead";
            else if (ck > 0.5f) want = "crouch";
            else if (spd < 0.35f) want = "idle";
            else if (fwd < -0.3f && -fwd > Mathf.Abs(side) * 0.8f) want = "back";
            else want = spd > 6.2f ? "sprint" : spd > 3.2f ? "run" : "walk";
            if (dead) { deadT += dt; } else deadT = 0;
            // 起跳：离开「最近的地面高度」超过 25 cm 且还在往上（台阶 / 坡 / 网络抖动不会触发）
            groundY = Mathf.Min(groundY + dt * 2.5f, p.y); if (p.y < groundY) groundY = p.y;
            if (!dead && p.y - groundY > 0.25f && vel.y > 1.5f && oneShot == null) { oneShot = "Jump_Over_Obstacle_2_inplace"; oneT = 0.12f; }
            if (want != state) { System.Array.Copy(cur, prev, n); prevHip = curHip; blendT = 0; state = want; }

            // 基础姿势
            Vector3 hip = bindHip; float yaw = 0;
            switch (state)
            {
                case "idle":
                    System.Array.Copy(bindL, tmpA, n); hip = bindHip + new Vector3(0, Mathf.Sin(Time.time * 1.6f) * 0.004f, 0);
                    break;
                case "dead":
                    { var c = C("dying_backwards"); Sample(c, deadT, tmpA, out hip); }
                    break;
                case "crouch":
                    { var c = C("Crouch_Walk_Left_with_Gun"); phase += dt * Mathf.Clamp(spd / 1.4f, 0, 1.6f) / c.Len; Sample(c, phase * c.Len, tmpA, out hip); yaw = MoveYaw(fwd, side, spd, false); }
                    break;
                case "back":
                    { var c = C("Walk_Backward_with_Gun_1_inplace"); phase += dt * Mathf.Clamp(spd / 1.6f, 0.4f, 2f) / c.Len; Sample(c, phase * c.Len, tmpA, out hip); yaw = MoveYaw(fwd, side, spd, true); }
                    break;
                default:
                    {
                        // 走 / 跑 / 冲刺：按速度在两个循环之间混合，相位共用
                        KaneClip a = C("Walking"), b = C("Running"); float k = Mathf.InverseLerp(1.8f, 4.5f, spd), rate = Mathf.Lerp(spd / 1.5f / a.Len, spd / 4.8f / b.Len, k);
                        if (spd > 5.5f) { a = C("Running"); b = C("run_fast_3"); k = Mathf.InverseLerp(5.5f, 7f, spd); rate = Mathf.Lerp(spd / 4.8f / a.Len, spd / 6.5f / b.Len, k); }
                        phase += dt * rate;
                        Vector3 ha, hb2; Sample(a, phase * a.Len, tmpA, out ha); Sample(b, phase * b.Len, tmpB, out hb2);
                        for (int i = 0; i < n; i++) tmpA[i] = Quaternion.Slerp(tmpA[i], tmpB[i], k);
                        hip = Vector3.Lerp(ha, hb2, k); yaw = MoveYaw(fwd, side, spd, false);
                    }
                    break;
            }
            // 单次动作（跳）盖在上面
            if (oneShot != null)
            {
                var c = C(oneShot); oneT += dt;
                if (c == null || oneT >= c.Len) oneShot = null;
                else
                {
                    Vector3 h2; Sample(c, oneT, tmpB, out h2); float w = Mathf.Clamp01(Mathf.Min(oneT / 0.1f, (c.Len - oneT) / 0.15f));
                    for (int i = 0; i < n; i++) tmpA[i] = Quaternion.Slerp(tmpA[i], tmpB[i], w);
                    hip = Vector3.Lerp(hip, new Vector3(h2.x, bindHip.y + (h2.y - bindHip.y) * 0.4f, h2.z), w);   // 原地跳：真正的高度由位置同步给，髋部只保留一部分
                }
            }
            // 受击：只盖上半身（脊柱 / 头），腿继续走
            if (hitT >= 0 && !dead)
            {
                var c = C("Hit_Reaction_1"); hitT += dt;
                if (c == null || hitT > 0.7f) hitT = -1;
                else
                {
                    Vector3 h2; Sample(c, hitT + 0.15f, tmpB, out h2); float w = 0.7f * Mathf.Clamp01(Mathf.Min(hitT / 0.06f, (0.7f - hitT) / 0.25f));
                    foreach (int i in new[] { iSpine, iChest, iNeck, iHead }) if (i >= 0) tmpA[i] = Quaternion.Slerp(tmpA[i], tmpB[i], w);
                }
            }
            // 状态切换淡入
            blendT = Mathf.Min(1, blendT + dt / 0.18f); float bw = Mathf.SmoothStep(0, 1, blendT);
            for (int i = 0; i < n; i++) cur[i] = bw >= 1 ? tmpA[i] : Quaternion.Slerp(prev[i], tmpA[i], bw);
            curHip = bw >= 1 ? hip : Vector3.Lerp(prevHip, hip, bw);
            for (int i = 0; i < n; i++) J[i].localRotation = cur[i];
            J[iHips].localPosition = curHip;

            // 下半身转向移动方向（侧移），上半身转回来对着瞄准方向
            if (Mathf.Abs(yaw) > 0.1f && !dead)
            {
                J[iHips].rotation = Quaternion.AngleAxis(yaw, I.up) * J[iHips].rotation;
                if (iSpine >= 0) J[iSpine].rotation = Quaternion.AngleAxis(-yaw * 0.5f, I.up) * J[iSpine].rotation;
                if (iChest >= 0) J[iChest].rotation = Quaternion.AngleAxis(-yaw * 0.5f, I.up) * J[iChest].rotation;
            }
            // 双手武器：胸口往右拧 28°（左肩往前送，左手才够得到护木），枪托往肩窝收
            bool two = hd != null && hd.hasGrip && hd.twoHand && v.gunModel != null && v.gunModel.gameObject.activeInHierarchy && !dead;
            twistK = Mathf.MoveTowards(twistK, two ? 1 : 0, dt * 4);
            if (twistK > 0.001f)
            {
                if (iSpine >= 0) J[iSpine].rotation = Quaternion.AngleAxis(10 * twistK, I.up) * J[iSpine].rotation;
                if (iChest >= 0) J[iChest].rotation = Quaternion.AngleAxis(18 * twistK, I.up) * J[iChest].rotation;
                if (iNeck >= 0) J[iNeck].rotation = Quaternion.AngleAxis(-20 * twistK, I.up) * J[iNeck].rotation;
            }
            if (v.gunModel != null && hd != null) v.gunModel.localPosition = Vector3.Lerp(new Vector3(0.14f, -0.25f, 0.33f), RifleGunPos, twistK);   // 单手枪也往回收一点，手臂够得着
            // 俯仰瞄准：胸 35%、脖子 25%、头 25%（剩下的由枪的枢轴自己转）
            float pitch = v.head != null ? -Mathf.DeltaAngle(0, v.head.localEulerAngles.x) : 0;
            if (!dead)
            {
                if (iChest >= 0) J[iChest].rotation = Quaternion.AngleAxis(-pitch * 0.35f, I.right) * J[iChest].rotation;
                if (iNeck >= 0) J[iNeck].rotation = Quaternion.AngleAxis(-pitch * 0.25f, I.right) * J[iNeck].rotation;
                if (iHead >= 0) J[iHead].rotation = Quaternion.AngleAxis(-pitch * 0.25f, I.right) * J[iHead].rotation;
            }

            // 枢轴跟着骨骼走：头（命中框）、瞄准（枪模）、腿（命中框）、躯干命中框
            var neckP = J[iNeck].position;
            if (v.head != null) v.head.position = neckP;
            if (v.aim != null) v.aim.position = (J[armIx[0]].position + J[armIx[3]].position) * 0.5f;
            if (v.legL != null) PlaceLeg(v.legL, legIx[3], legIx[5]);
            if (v.legR != null) PlaceLeg(v.legR, legIx[0], legIx[2]);
            if (!torsoSearched || torsoHit == null) { torsoSearched = true; var th = I.Find("hit1"); if (th != null) torsoHit = th; }
            if (torsoHit != null) torsoHit.position = (J[iHips].position + neckP) * 0.5f;
            if (Time.time > nextColScan) { nextColScan = Time.time + 1; parts = GetComponentsInChildren<PlayerPart>(true); }
            if (parts != null && dead != colsOff) { colsOff = dead; foreach (var pp in parts) { var col = pp.GetComponent<Collider>(); if (col != null) col.enabled = !dead; } }

            // ---------- 手臂 IK + 握把手指 ----------
            if (dead) { if (v.gunModel != null) v.gunModel.gameObject.SetActive(false); if (v.melee != null) v.melee.gameObject.SetActive(false); return; }
            bool meleeOn = v.melee != null && v.melee.gameObject.activeInHierarchy;
            bool gunOn = v.gunModel != null && v.gunModel.gameObject.activeInHierarchy;
            if (meleeOn)
            {
                Arm(0, true, v.melee.position, null, 1);
                // 刀跟着手走：挥刀时持械枢轴转得很大，手够不着的那部分不再让刀飘在空中
                var hr = J[armIx[2]]; v.melee.position = hr.position + hr.rotation * (fingerLocal[0] * 0.07f);
                // 双刀：第二把刀在左手里（以前挂在持械枢轴右边，看起来像别在腰上）
                Transform k2 = v.melee.childCount >= 2 ? v.melee.GetChild(1) : null;
                if (k2 != null)
                {
                    var tgt = (v.aim != null ? v.aim : I).TransformPoint(new Vector3(-0.2f, -0.28f, 0.3f));
                    Arm(1, true, tgt, null, -1); var hl = J[armIx[5]]; k2.position = hl.position + hl.rotation * (fingerLocal[1] * 0.07f);
                }
                else Arm(1, false, Vector3.zero, null, -1);
            }
            else if (gunOn && hd != null && hd.hasGrip)
            {
                var g = v.gunModel;
                if (hd.twoHand && iChest >= 0)
                {   // 左手够不着护木（冲刺 / 大幅动作时）：胸口再多拧一点，把左肩送过去（最多 15°）
                    var S = J[armIx[3]].position; float reach = (J[armIx[4]].position - S).magnitude + (J[armIx[5]].position - J[armIx[4]].position).magnitude;
                    float over = (g.TransformPoint(hd.gripL) - S).magnitude - reach * 0.98f;
                    if (over > 0) J[iChest].rotation = Quaternion.AngleAxis(Mathf.Min(15, over / 0.2f * Mathf.Rad2Deg), I.up) * J[iChest].rotation;
                }
                Arm(0, true, g.TransformPoint(hd.gripR), g, 1);
                if (hd.twoHand) Arm(1, true, g.TransformPoint(hd.gripL), g, -1); else Arm(1, false, Vector3.zero, null, -1);
            }
            else { Arm(0, false, Vector3.zero, null, 1); Arm(1, false, Vector3.zero, null, -1); }
        }
        float MoveYaw(float fwd, float side, float spd, bool back)
        {
            if (spd < 0.3f) return 0;
            float a = back ? Mathf.Atan2(-side, -fwd) * Mathf.Rad2Deg : Mathf.Atan2(side, Mathf.Max(fwd, -0.0f)) * Mathf.Rad2Deg;
            return Mathf.Clamp(a, -65, 65) * Mathf.Clamp01(spd / 1.2f);
        }
        void PlaceLeg(Transform piv, int hipJ, int footJ)
        {
            var a = J[hipJ].position; var b = J[footJ].position; piv.position = a;
            piv.rotation = Quaternion.FromToRotation(-v.inner.up, (b - a).normalized) * v.inner.rotation;
        }

        // s = 0 右手 / 1 左手。has = 有目标就 IK 过去，没有就让动作自己摆（待机时手自然下垂）
        void Arm(int s, bool has, Vector3 t, Transform gun, int sideSign)
        {
            int o = s * 3; var up = J[armIx[o]]; var fore = J[armIx[o + 1]]; var hand = J[armIx[o + 2]];
            if (!has)
            {
                if (state != "idle" || oneShot != null) { Curl(s, 0.25f); return; }
                t = up.position + v.inner.TransformDirection(new Vector3(0.1f * sideSign, -1f, 0.05f)).normalized * ((fore.position - up.position).magnitude + (hand.position - fore.position).magnitude) * 0.97f;
            }
            Vector3 S = up.position, E = fore.position, H = hand.position;
            float a = (E - S).magnitude, b = (H - E).magnitude;
            var dd = t - S; float dist = Mathf.Clamp(dd.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f); var dir = dd.normalized;
            var pole = v.inner.TransformDirection(new Vector3(0.45f * sideSign, -1f, -0.35f));
            var perp = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float ca = Mathf.Clamp((a * a + dist * dist - b * b) / (2 * a * dist), -1, 1);
            var elbow = S + dir * a * ca + perp * a * Mathf.Sqrt(1 - ca * ca);
            up.rotation = Quaternion.FromToRotation(E - S, elbow - S) * up.rotation;
            E = fore.position; H = hand.position;
            fore.rotation = Quaternion.FromToRotation(H - E, S + dir * dist - E) * fore.rotation;
            if (!has) { Curl(s, 0.2f); return; }
            // 手掌朝向：手背朝外、手指沿枪身往前绕握把
            Vector3 F, P;
            if (gun != null)
            {
                var gr = gun.right; var gu = gun.up; var gf = gun.forward;
                if (s == 0) { F = (gf - gu * 0.35f).normalized; P = -gr; }
                else { F = (gf * 0.75f + gr * 0.65f).normalized; P = (gu * 0.85f + gr * 0.25f).normalized; }
            }
            else { F = (v.inner.forward - v.inner.up * 0.2f).normalized; P = -v.inner.right * sideSign; }
            var Po = (P - F * Vector3.Dot(P, F)).normalized;
            var fl = fingerLocal[s]; var pl = (palmLocal[s] - fl * Vector3.Dot(palmLocal[s], fl)).normalized;
            hand.rotation = Quaternion.LookRotation(F, Po) * Quaternion.Inverse(Quaternion.LookRotation(fl, pl));
            Curl(s, gun != null ? (s == 0 ? 1f : 0.75f) : 1f);
        }
        void Curl(int s, float k)
        {
            if (s == 0) gripCurl = k;
            for (int i = 0; i < fingers[s].Count; i++)
            {
                int j = fingers[s][i]; float ang = fThumb[s][i] ? 28 * k : 72 * k;
                J[j].localRotation = bindL[j] * Quaternion.AngleAxis(ang, fAxis[s][i]);
            }
        }
    }
}
