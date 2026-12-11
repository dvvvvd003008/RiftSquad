// 裂隙小队 · 高精度角色（目前是凯恩）：
//  - 游戏模型：T-pose 网格（Tools/bake_game.py 烘焙的 4 级 LOD），运行时按 rig_game.json 的关节和部位标签算蒙皮权重，
//    所有 LOD 共用同一套骨骼和 bindpose；骨骼挂在 PlayerView 原有的枢轴上（腿 / 头 / 身体），所以原来的程序动画
//    （走 / 跑 / 蹲 / 瞄准俯仰 / 挥刀）不用改；手臂用两段 IK 去握当前武器；风衣下摆是 4 条弹簧骨链，和腿胶囊碰撞。
//  - 展示模型：举枪姿势（Tools/bake_lods.py），选择界面 / 商店里用；拆出来的巨型左轮在肉鸽里给游戏模型拿着。
//  - 命中框挂在骨骼枢轴上，和网格、LOD 无关（GamePvp.AddHitboxes 读 PlayerView.hit*）。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i); char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++;
                while (true) { Ws(s, ref i); if (s[i] == '}') { i++; return d; } var k = (string)Val(s, ref i); Ws(s, ref i); i++; d[k] = Val(s, ref i); Ws(s, ref i); if (s[i] == ',') i++; }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++;
                while (true) { Ws(s, ref i); if (s[i] == ']') { i++; return l; } l.Add(Val(s, ref i)); Ws(s, ref i); if (s[i] == ',') i++; }
            }
            if (c == '"')
            {
                var sb = new System.Text.StringBuilder(); i++;
                while (s[i] != '"') { if (s[i] == '\\') { i++; char e = s[i]; if (e == 'u') { sb.Append((char)System.Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; } else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e); } else sb.Append(s[i]); i++; }
                i++; return sb.ToString();
            }
            if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
            if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
            if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
            int j = i; while (j < s.Length && "+-0123456789.eE".IndexOf(s[j]) >= 0) j++;
            var v = double.Parse(s.Substring(i, j - i), System.Globalization.CultureInfo.InvariantCulture); i = j; return v;
        }
        public static float F(object o) { return (float)(double)o; }
        public static Vector3 V3(object o) { var l = (List<object>)o; return new Vector3(F(l[0]), F(l[1]), F(l[2])); }
    }

    // 每个高精度角色实例上的运行时组件：手臂 IK + 风衣弹簧骨
    public class CharHDRig : MonoBehaviour
    {
        public PlayerView v;
        public Transform upL, foreL, handL, upR, foreR, handR, thighL, shinL, thighR, shinR, hips;
        public Transform[] coat; public Vector3[] coatRestLocal; public Quaternion[] coatRestRot; public int segs;
        public Vector3 gripR, gripL; public bool hasGrip, twoHand = true, revolver, external;
        public Transform revolverObj;
        public float legRadius, stiff, damp, scale; public LODGroup lodGroup;
        Vector3[] p, pp; bool init; Vector3 lastRoot;
        float lodSimSkip; int frame;

        void LateUpdate()
        {
            if (v == null || external) return;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            Arms();
            frame++;
            // 远处（LOD2 以后）降低风衣模拟频率
            Knees();
            var lg = lodGroup;
            bool far = lg != null && lg.enabled && LodLevel(lg) >= 2;
            if (far && frame % 3 != 0) return;
            Coat(far ? dt * 3 : dt);
        }
        static int LodLevel(LODGroup lg)
        {
            var lods = lg.GetLODs();
            for (int i = 0; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null && r.isVisible) return i;
            return 0;
        }

        // 膝盖：蹲下时弯（大腿前抬 62°，小腿往回折），走路时后摆的腿稍微弯
        void Knees()
        {
            float ck = Mathf.SmoothStep(0, 1, v.crouchK);
            foreach (var (leg, shin) in new[] { (v.legL, shinL), (v.legR, shinR) })
            {
                float lx = Mathf.DeltaAngle(0, leg.localEulerAngles.x);
                shin.localRotation = Quaternion.Euler(95 * ck + Mathf.Max(0, lx + 62 * ck) * 0.7f, 0, 0);
            }
        }

        // ---------- 两段 IK：肩 → 肘 → 手，肘尖朝下、朝外 ----------
        void Arms()
        {
            Transform tgtSpace = null; bool meleeOn = v.melee != null && v.melee.gameObject.activeInHierarchy;
            bool gunOn = v.gunModel != null && v.gunModel.gameObject.activeInHierarchy;

            Vector3 tR, tL; bool hasR = false, hasL = false; tR = tL = Vector3.zero;
            if (meleeOn) { tR = v.melee.position; hasR = true; }
            else if (gunOn && hasGrip) { tgtSpace = v.gunModel; tR = tgtSpace.TransformPoint(gripR); hasR = true; if (twoHand) { tL = tgtSpace.TransformPoint(gripL); hasL = true; } }
            Solve(upR, foreR, handR, hasR, tR, 1);
            Solve(upL, foreL, handL, hasL, tL, -1);
        }
        void Solve(Transform up, Transform fore, Transform hand, bool has, Vector3 t, int side)
        {
            up.localRotation = Quaternion.identity; fore.localRotation = Quaternion.identity; hand.localRotation = Quaternion.identity;
            var root = v.inner;
            Vector3 S = up.position, E = fore.position, H = hand.position;
            float a = (E - S).magnitude, b = (H - E).magnitude;
            if (!has) t = S + root.TransformDirection(new Vector3(0.12f * side, -1f, 0.08f)).normalized * (a + b) * 0.97f;   // 自然下垂
            var d = t - S; float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f); var dir = d.normalized;
            var pole = root.TransformDirection(new Vector3(0.45f * side, -1f, -0.35f));
            var perp = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float ca = Mathf.Clamp((a * a + dist * dist - b * b) / (2 * a * dist), -1, 1);
            var elbow = S + dir * a * ca + perp * a * Mathf.Sqrt(1 - ca * ca);
            up.rotation = Quaternion.FromToRotation(E - S, elbow - S) * up.rotation;
            E = fore.position; H = hand.position;
            fore.rotation = Quaternion.FromToRotation(H - E, S + dir * dist - E) * fore.rotation;
            // 手腕：手背朝外，手指朝武器方向
            if (has && v.aim != null)
            {
                var fwd = v.aim.forward; var cur = hand.TransformDirection(Vector3.right * side);
                hand.rotation = Quaternion.FromToRotation(cur, Vector3.Lerp(cur, fwd, 0.6f)) * hand.rotation;
            }
        }

        // ---------- 风衣：每条链 segs+1 个质点，Verlet + 回弹到静止姿势 + 和腿胶囊碰撞 ----------
        void Coat(float dt)
        {
            if (coat == null || coat.Length == 0) return;
            int nC = coat.Length / segs, nP = segs + 1;
            if (!init || (transform.position - lastRoot).sqrMagnitude > 4) { p = new Vector3[nC * nP]; pp = new Vector3[nC * nP]; for (int c = 0; c < nC; c++) for (int k = 0; k < nP; k++) p[c * nP + k] = pp[c * nP + k] = RestPoint(c, k); init = true; }
            lastRoot = transform.position;
            float sc = scale * v.inner.lossyScale.y;
            var caps = new[] { (thighL.position, shinL.position), (shinL.position, shinL.TransformPoint(new Vector3(0, -0.45f, 0.04f))),
                               (thighR.position, shinR.position), (shinR.position, shinR.TransformPoint(new Vector3(0, -0.45f, 0.04f))) };
            float rad = legRadius * sc;
            for (int c = 0; c < nC; c++)
            {
                p[c * nP] = pp[c * nP] = RestPoint(c, 0);
                for (int k = 1; k < nP; k++)
                {
                    int i = c * nP + k; var rest = RestPoint(c, k);
                    var vel = (p[i] - pp[i]) * Mathf.Clamp01(1 - damp * dt);
                    pp[i] = p[i];
                    p[i] += vel + ((rest - p[i]) * stiff + Vector3.down * 2.5f) * dt * dt;
                }
                for (int it = 0; it < 2; it++)
                    for (int k = 1; k < nP; k++)
                    {
                        int i = c * nP + k;
                        float len = (RestPoint(c, k) - RestPoint(c, k - 1)).magnitude;
                        var dd = p[i] - p[i - 1]; p[i] = p[i - 1] + dd.normalized * len;
                        foreach (var cp in caps)
                        {
                            var q = Closest(cp.Item1, cp.Item2, p[i]); var o = p[i] - q; float m = o.magnitude;
                            if (m < rad) p[i] = q + (m > 1e-4f ? o / m : v.inner.forward) * rad;
                        }
                        // 不能翻到太偏：离静止位置最多 0.45 段长 × 段号
                        var r2 = RestPoint(c, k); var off = p[i] - r2; float mx = len * 0.9f * k;
                        if (off.magnitude > mx) p[i] = r2 + off.normalized * mx;
                    }
                for (int k = 0; k < segs; k++)
                {
                    var bone = coat[c * segs + k];
                    var restA = RestPoint(c, k); var restB = RestPoint(c, k + 1);
                    bone.position = p[c * nP + k];
                    bone.rotation = Quaternion.FromToRotation(restB - restA, p[c * nP + k + 1] - p[c * nP + k]) * (hips.rotation * coatRestRot[c * segs + k]);
                }
            }
        }
        Vector3 RestPoint(int c, int k)
        {
            if (k < segs) return hips.TransformPoint(coatRestLocal[c * (segs + 1) + k]);
            return hips.TransformPoint(coatRestLocal[c * (segs + 1) + segs]);
        }
        static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p) { var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); return a + ab * t; }
    }

    public static partial class Models
    {
        public static bool HDKane = true;   // 设置里可以关掉（关掉就用原来的程序化凯恩）
        class HDData
        {
            public Dictionary<string, Vector3> J = new Dictionary<string, Vector3>();
            public float footY, height, hemTop, hemBottom, legRadius, stiff, damp, s; public int segs; public List<float> chainAng = new List<float>();
            public string[] parts; public Mesh[] mesh = new Mesh[4]; public byte[][] label = new byte[4][]; public Material[] mat = new Material[4];
            public Mesh[] gunMesh = new Mesh[4]; public Material[] gunMat = new Material[4]; public Mesh[] showMesh = new Mesh[4]; public Material[] showMat = new Material[4];
            public bool weighted; public Vector3 gunGrip; public float showFootY; public Mesh[] kmesh = new Mesh[4];
            public Vector3[][] coatRest;   // [chain][node]（网格空间）
        }
        static HDData hd; static bool hdTried;
        public static bool HDAvailable(int cid) { return cid == C.Gunslinger && HDKane && LoadHD() != null; }

        static HDData LoadHD()
        {
            if (hdTried) return hd; hdTried = true;
            try
            {
                var ta = Resources.Load<TextAsset>("Kane/Game/rig_game");
                if (ta == null) return null;
                var g = (Dictionary<string, object>)MiniJson.Parse(ta.text);
                var d = new HDData();
                foreach (var kv in (Dictionary<string, object>)g["joints"]) { var p = MiniJson.V3(kv.Value); d.J[kv.Key] = new Vector3(-p.x, p.y, p.z); }
                d.footY = MiniJson.F(g["footY"]); d.height = MiniJson.F(g["height"]);
                d.s = MiniJson.F(g["heightTarget"]) / d.height;
                var coat = (Dictionary<string, object>)g["coat"];
                d.hemTop = MiniJson.F(coat["hemTop"]); d.hemBottom = MiniJson.F(coat["hemBottom"]); d.segs = (int)MiniJson.F(coat["segments"]);
                d.stiff = MiniJson.F(coat["stiffness"]); d.damp = MiniJson.F(coat["damping"]); d.legRadius = MiniJson.F(coat["legRadius"]);
                foreach (var c in (List<object>)coat["chains"]) d.chainAng.Add(MiniJson.F(((Dictionary<string, object>)c)["angle"]));
                var pl = (List<object>)g["parts"]; d.parts = new string[pl.Count]; for (int i = 0; i < pl.Count; i++) d.parts[i] = (string)pl[i];
                var sh = Resources.Load<Shader>("Shaders/RiftCharPBR");
                for (int l = 0; l < 4; l++)
                {
                    d.mesh[l] = LoadRsm("Kane/Game/LOD" + l + "/body", out d.label[l]);
                    d.mat[l] = HDMat(sh, "Kane/Game/LOD" + l + "/body");
                    byte[] dummy;
                    d.gunMesh[l] = LoadRsm("Kane/Show/LOD" + l + "/gun", out dummy); d.gunMat[l] = HDMat(sh, "Kane/Show/LOD" + l + "/gun", 1.2f);
                    d.showMesh[l] = LoadRsm("Kane/Show/LOD" + l + "/body", out dummy); d.showMat[l] = HDMat(sh, "Kane/Show/LOD" + l + "/body", 1.05f);
                    if (d.mesh[l] == null) return null;
                }
                var rigShow = Resources.Load<TextAsset>("Kane/Show/rig");
                d.gunGrip = new Vector3(0.3f, -0.12f, -0.3f);
                if (rigShow != null) { var rs = (Dictionary<string, object>)MiniJson.Parse(rigShow.text); var gp = MiniJson.V3(((Dictionary<string, object>)rs["gun"])["grip"]); d.gunGrip = new Vector3(-gp.x, gp.y, gp.z); }
                d.showFootY = -0.952f;
                d.coatRest = CoatRest(d);
                hd = d;
            }
            catch (System.Exception e) { Debug.LogWarning("[CharHD] " + e); hd = null; }
            return hd;
        }
        static Material HDMat(Shader sh, string basePath, float boost = 1.5f)
        {
            var m = new Material(sh != null ? sh : Shader.Find("Standard")); m.SetFloat("_Boost", boost);
            m.SetTexture("_MainTex", Resources.Load<Texture2D>(basePath + "_baseColor"));
            m.SetTexture("_MetalSmooth", Resources.Load<Texture2D>(basePath + "_metalSmooth"));
            m.SetTexture("_BumpMap", Resources.Load<Texture2D>(basePath + "_normal"));
            m.enableInstancing = false;
            return m;
        }
        static Mesh LoadRsm(string path, out byte[] labels)
        {
            labels = null;
            var ta = Resources.Load<TextAsset>(path); if (ta == null) return null;
            var b = ta.bytes; bool v2 = b[3] == (byte)'2';
            int nV = System.BitConverter.ToInt32(b, 4), nI = System.BitConverter.ToInt32(b, 8), o = 12;
            var f = new float[nV * 8]; System.Buffer.BlockCopy(b, o, f, 0, nV * 32); o += nV * 32;
            var idx = new int[nI]; System.Buffer.BlockCopy(b, o, idx, 0, nI * 4); o += nI * 4;
            var pos = new Vector3[nV]; var nrm = new Vector3[nV]; var uv = new Vector2[nV];
            for (int i = 0; i < nV; i++) { pos[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); nrm[i] = new Vector3(f[nV * 3 + i * 3], f[nV * 3 + i * 3 + 1], f[nV * 3 + i * 3 + 2]); uv[i] = new Vector2(f[nV * 6 + i * 2], f[nV * 6 + i * 2 + 1]); }
            if (v2) { labels = new byte[nV]; System.Buffer.BlockCopy(b, o, labels, 0, nV); }
            var m = new Mesh(); m.name = path; if (nV > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            // 减面后个别顶点的法线 / 切线可能是 0 或 NaN（会在高光和泛光里变成白色亮点），统一修掉
            for (int i = 0; i < nV; i++) { var n = nrm[i]; if (float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z) || n.sqrMagnitude < 1e-8f) nrm[i] = Vector3.up; else nrm[i] = n.normalized; }
            m.vertices = pos; m.normals = nrm; m.uv = uv; m.triangles = idx; m.RecalculateTangents(); m.RecalculateBounds();
            var tg = m.tangents; bool bad = false;
            for (int i = 0; i < nV; i++) { var t4 = tg[i]; if (float.IsNaN(t4.x) || float.IsNaN(t4.y) || float.IsNaN(t4.z) || new Vector3(t4.x, t4.y, t4.z).sqrMagnitude < 1e-8f) { var a = Vector3.Cross(nrm[i], Mathf.Abs(nrm[i].y) < 0.9f ? Vector3.up : Vector3.right).normalized; tg[i] = new Vector4(a.x, a.y, a.z, 1); bad = true; } }
            if (bad) m.tangents = tg;
            return m;
        }

        // 风衣链的静止质点（网格空间）：从 hemTop 到 hemBottom，半径按该角度上风衣顶点的实际半径
        static Vector3[][] CoatRest(HDData d)
        {
            var mesh = d.mesh[0]; var V = mesh.vertices; var L = d.label[0];
            int coatId = System.Array.IndexOf(d.parts, "coat");
            var hip = d.J["hips"]; var res = new Vector3[d.chainAng.Count][];
            for (int c = 0; c < d.chainAng.Count; c++)
            {
                res[c] = new Vector3[d.segs + 1];
                float a = d.chainAng[c] * Mathf.Deg2Rad; var dirA = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));   // 0 = 前（+Z），90 = 角色左（Unity -X）
                for (int k = 0; k <= d.segs; k++)
                {
                    float y = Mathf.Lerp(d.hemTop, d.hemBottom, k / (float)d.segs);
                    var rs = new List<float>();
                    for (int i = 0; i < V.Length; i++)
                    {
                        if (L[i] != coatId || Mathf.Abs(V[i].y - y) > 0.05f) continue;
                        var h = new Vector3(V[i].x - hip.x, 0, V[i].z - hip.z); if (h.sqrMagnitude < 1e-6f) continue;
                        if (Vector3.Angle(h, dirA) < 25) rs.Add(h.magnitude);
                    }
                    rs.Sort(); float r = rs.Count > 0 ? rs[rs.Count / 2] : 0.2f;
                    res[c][k] = new Vector3(hip.x, y, hip.z) + dirA * r;
                }
            }
            return res;
        }

        // ---------- 骨骼表 ----------
        static readonly string[] BoneNames = { "hips", "chest", "neck", "head", "thighL", "shinL", "thighR", "shinR", "upArmL", "foreArmL", "handL", "upArmR", "foreArmR", "handR" };
        static void Seg(HDData d, int b, out Vector3 a, out Vector3 e)
        {
            var J = d.J;
            switch (b)
            {
                case 0: a = J["hips"]; e = J["chest"]; return;
                case 1: a = J["chest"]; e = J["neck"]; return;
                case 2: a = J["neck"]; e = J["head"]; return;
                case 3: a = J["head"]; e = J["head"] + Vector3.up * 0.25f; return;
                case 4: a = J["thighL"]; e = J["kneeL"]; return;
                case 5: a = J["kneeL"]; e = J["footL"] + new Vector3(0, -0.1f, 0.08f); return;
                case 6: a = J["thighR"]; e = J["kneeR"]; return;
                case 7: a = J["kneeR"]; e = J["footR"] + new Vector3(0, -0.1f, 0.08f); return;
                case 8: a = J["shoulderL"]; e = J["elbowL"]; return;
                case 9: a = J["elbowL"]; e = J["handL"]; return;
                case 10: a = J["handL"]; e = J["fingerL"]; return;
                case 11: a = J["shoulderR"]; e = J["elbowR"]; return;
                case 12: a = J["elbowR"]; e = J["handR"]; return;
                default: a = J["handR"]; e = J["fingerR"]; return;
            }
        }
        static float SegDist(Vector3 p, Vector3 a, Vector3 b) { var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude); return (a + ab * t - p).magnitude; }

        // 部位 → 允许的骨骼（手臂顶点只跟手臂，头帽只跟头……）
        static int[] Allowed(string part)
        {
            switch (part)
            {
                case "head": return new[] { 3 };
                case "armL": return new[] { 8, 9, 10 };
                case "armR": return new[] { 11, 12, 13 };
                case "scarf": case "collar": return new[] { 1, 2, 3 };
                case "body": return new[] { 0, 1, 2, 4, 5, 6, 7 };
                default: return new[] { 0, 1, 2, 8, 9, 11, 12 };   // 风衣上半（含袖子）
            }
        }

        static void Weights(HDData d, int lod)
        {
            var mesh = d.mesh[lod]; var V = mesh.vertices; var L = d.label[lod];
            var bw = new BoneWeight[V.Length];
            int coatId = System.Array.IndexOf(d.parts, "coat"); int nCh = d.chainAng.Count;
            var hip = d.J["hips"];
            var segA = new Vector3[14]; var segB = new Vector3[14];
            for (int b = 0; b < 14; b++) Seg(d, b, out segA[b], out segB[b]);
            var acc = new Dictionary<int, float>();
            for (int i = 0; i < V.Length; i++)
            {
                acc.Clear(); var p = V[i];
                string part = d.parts[L[i]];
                float coatK = L[i] == coatId ? Mathf.Clamp01((d.hemTop + 0.02f - p.y) / 0.16f) : 0;
                if (coatK < 1)
                {
                    var al = Allowed(part); float sum = 0;
                    var ws = new float[al.Length];
                    for (int k = 0; k < al.Length; k++) { float dd = SegDist(p, segA[al[k]], segB[al[k]]); ws[k] = 1f / Mathf.Pow(dd * dd + 4e-4f, 2); sum += ws[k]; }
                    for (int k = 0; k < al.Length; k++) Add(acc, al[k], ws[k] / sum * (1 - coatK));
                }
                if (coatK > 0)
                {
                    // 角度：在相邻两条链之间插值；高度：在相邻两段之间插值
                    var h = new Vector3(p.x - hip.x, 0, p.z - hip.z);
                    float ang = Mathf.Atan2(-h.x, h.z) * Mathf.Rad2Deg; if (ang < 0) ang += 360;
                    float step = 360f / nCh; float fa = ang / step; int c0 = Mathf.FloorToInt(fa) % nCh, c1 = (c0 + 1) % nCh; float ta = fa - Mathf.Floor(fa);
                    float ft = Mathf.Clamp((d.hemTop - p.y) / (d.hemTop - d.hemBottom) * d.segs - 0.5f, 0, d.segs - 1); int s0 = Mathf.FloorToInt(ft), s1 = Mathf.Min(d.segs - 1, s0 + 1); float ts = ft - s0;
                    Add(acc, 14 + c0 * d.segs + s0, coatK * (1 - ta) * (1 - ts)); Add(acc, 14 + c0 * d.segs + s1, coatK * (1 - ta) * ts);
                    Add(acc, 14 + c1 * d.segs + s0, coatK * ta * (1 - ts)); Add(acc, 14 + c1 * d.segs + s1, coatK * ta * ts);
                }
                // 最多 4 根骨
                var top = new List<KeyValuePair<int, float>>(acc); top.Sort((x, y) => y.Value.CompareTo(x.Value));
                float tot = 0; for (int k = 0; k < Mathf.Min(4, top.Count); k++) tot += top[k].Value;
                var w = new BoneWeight();
                if (top.Count > 0) { w.boneIndex0 = top[0].Key; w.weight0 = top[0].Value / tot; }
                if (top.Count > 1) { w.boneIndex1 = top[1].Key; w.weight1 = top[1].Value / tot; }
                if (top.Count > 2) { w.boneIndex2 = top[2].Key; w.weight2 = top[2].Value / tot; }
                if (top.Count > 3) { w.boneIndex3 = top[3].Key; w.weight3 = top[3].Value / tot; }
                bw[i] = w;
            }
            mesh.boneWeights = bw;
        }
        static void Add(Dictionary<int, float> a, int k, float w) { if (w <= 1e-5f) return; float o; a.TryGetValue(k, out o); a[k] = o + w; }

        // ---------- 游戏模型 ----------
        public static PlayerView PlayerHD(int cid, string name)
        {
            var d = LoadHD();
            var c = GameData.Chars[cid];
            var root = new GameObject("Player_" + name);
            var v = root.AddComponent<PlayerView>(); v.cid = cid; v.pname = name; v.gunSide = 1;
            var I = new GameObject("inner").transform; I.SetParent(root.transform, false); v.inner = I;
            float s = d.s; float yOff = -d.footY * s;
            System.Func<Vector3, Vector3> W = j => new Vector3(j.x * s, j.y * s + yOff, j.z * s);   // 网格空间 → inner 空间
            var kroot = new GameObject("hdMesh").transform; kroot.SetParent(I, false); kroot.localPosition = new Vector3(0, yOff, 0); kroot.localScale = Vector3.one * s;
            // 原有枢轴挪到模型的真实关节上
            System.Func<string, Transform, Vector3, Transform> Piv = (n, par, pos) => { var t = new GameObject(n).transform; t.SetParent(par, false); t.localPosition = pos; return t; };
            v.legL = Piv("legL", I, W(d.J["thighL"])); v.legR = Piv("legR", I, W(d.J["thighR"]));
            v.head = Piv("head", I, W(d.J["neck"]));
            var shoulderMid = (d.J["shoulderL"] + d.J["shoulderR"]) / 2;
            var aim = Piv("aim", I, W(shoulderMid)); v.aim = aim; v.armL = aim; v.armR = aim; v.gun = aim;
            // 骨骼
            var bones = new Transform[14 + d.chainAng.Count * d.segs];
            System.Func<int, Transform, Transform> B = (b, par) => { Vector3 a, e; Seg(d, b, out a, out e); var t = new GameObject("b_" + BoneNames[b]).transform; t.SetParent(par, false); t.position = I.TransformPoint(W(a)); bones[b] = t; return t; };
            var hips = B(0, I); B(1, I); B(2, I); B(3, v.head);
            var thL = B(4, v.legL); var shL = B(5, thL); var thR = B(6, v.legR); var shR = B(7, thR);
            var uL = B(8, I); var fL = B(9, uL); var hL = B(10, fL);
            var uR = B(11, I); var fR = B(12, uR); var hR = B(13, fR);
            var coatLocal = new Vector3[d.chainAng.Count * (d.segs + 1)]; var coatRot = new Quaternion[d.chainAng.Count * d.segs];
            for (int ch = 0; ch < d.chainAng.Count; ch++)
            {
                for (int k = 0; k <= d.segs; k++) coatLocal[ch * (d.segs + 1) + k] = hips.InverseTransformPoint(I.TransformPoint(W(d.coatRest[ch][k])));
                for (int k = 0; k < d.segs; k++)
                {
                    var t = new GameObject("b_coat" + ch + "_" + k).transform; t.SetParent(I, false); t.position = I.TransformPoint(W(d.coatRest[ch][k]));
                    bones[14 + ch * d.segs + k] = t; coatRot[ch * d.segs + k] = Quaternion.identity;
                }
            }
            // 带骨架模型的 60 根骨 + 动作（v1.3.1）：网格单独复制一份，换成从骨架模型转过来的权重
            var kr = KaneAnim ? LoadKaneRig() : null;
            if (kr != null) for (int l = 0; l < 4; l++) if (kr.skin[l] == null || kr.skin[l].Length != d.mesh[l].vertexCount) { Debug.LogWarning("[KaneRig] LOD" + l + " 顶点数不一致，退回旧骨骼"); kr = null; break; }
            Transform[] kb = kr != null ? BuildKaneSkeleton(kr, kroot) : null;
            // 4 级 LOD，共用骨骼和 bindpose
            var lods = new LOD[4]; float[] h = { 0.32f, 0.14f, 0.055f, 0.012f };
            for (int l = 0; l < 4; l++)
            {
                var go = new GameObject("LOD" + l); go.transform.SetParent(kroot, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                if (!d.weighted || d.mesh[l].bindposes.Length == 0)
                {
                    Weights(d, l);
                    var bp = new Matrix4x4[bones.Length]; for (int b = 0; b < bones.Length; b++) bp[b] = bones[b].worldToLocalMatrix * go.transform.localToWorldMatrix;
                    d.mesh[l].bindposes = bp;
                }
                smr.sharedMesh = d.mesh[l]; smr.bones = bones; smr.rootBone = kroot; smr.quality = SkinQuality.Bone4;
                if (kb != null)
                {
                    if (d.kmesh[l] == null)
                    {
                        var km = Object.Instantiate(d.mesh[l]); km.name = d.mesh[l].name + "_kane"; km.boneWeights = kr.skin[l];
                        var bp = new Matrix4x4[kb.Length]; for (int b = 0; b < kb.Length; b++) bp[b] = kb[b].worldToLocalMatrix * go.transform.localToWorldMatrix;
                        km.bindposes = bp; d.kmesh[l] = km;
                    }
                    smr.sharedMesh = d.kmesh[l]; smr.bones = kb;
                }
                smr.localBounds = new Bounds(new Vector3(0, 0, 0), new Vector3(2.2f, 2.2f, 2.2f));
                smr.sharedMaterial = d.mat[l]; smr.shadowCastingMode = l >= 2 ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                lods[l] = new LOD(h[l], new Renderer[] { smr });
            }
            d.weighted = true;
            v.mats.Add(d.mat[0]);
            // 武器（第三人称）：枪模放在右手边（+X），默认用程序化枪模（PVP 会换成实际武器）
            var gm = new GameObject("gunModel").transform; gm.SetParent(aim, false); v.gunModel = gm;
            var rig = root.AddComponent<CharHDRig>(); rig.v = v;
            rig.upL = uL; rig.foreL = fL; rig.handL = hL; rig.upR = uR; rig.foreR = fR; rig.handR = hR;
            rig.thighL = thL; rig.shinL = shL; rig.thighR = thR; rig.shinR = shR; rig.hips = hips;
            rig.coat = new Transform[d.chainAng.Count * d.segs]; System.Array.Copy(bones, 14, rig.coat, 0, rig.coat.Length);
            rig.coatRestLocal = coatLocal; rig.coatRestRot = coatRot; rig.segs = d.segs; rig.legRadius = d.legRadius; rig.stiff = d.stiff; rig.damp = d.damp; rig.scale = s;
            SetHDGun(v, false);
            // 命中框（挂在枢轴上，和网格 / LOD 无关）
            v.hitCustom = true;
            v.hitHead = d.J["head"] - d.J["neck"]; v.hitHead *= s; v.hitHead += new Vector3(0, 0.02f, 0.01f); v.hitHeadR = 0.15f;
            var tc = (W(d.J["hips"]) + W(d.J["neck"])) / 2; v.hitTorsoC = tc; v.hitTorsoS = new Vector3(0.56f, (d.J["neck"].y - d.J["hips"].y) * s + 0.16f, 0.38f);
            float legLen = (d.J["thighL"].y - d.J["footL"].y) * s + 0.1f; v.hitLegC = new Vector3(0, -legLen / 2 + 0.02f, 0); v.hitLegS = new Vector3(0.22f, legLen, 0.28f);
            var lg = root.AddComponent<LODGroup>(); lg.SetLODs(lods); lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = true; lg.RecalculateBounds();
            rig.lodGroup = lg;
            if (kb != null)
            {
                rig.external = true;   // 手臂 IK / 风衣由 KaneAnimRig 接管
                rig.upR = kb[kr.Ix("RightUpperArm")]; rig.foreR = kb[kr.Ix("RightLowerArm")]; rig.handR = kb[kr.Ix("RightHand")];
                rig.upL = kb[kr.Ix("LeftUpperArm")]; rig.foreL = kb[kr.Ix("LeftLowerArm")]; rig.handL = kb[kr.Ix("LeftHand")];
                var ka = root.AddComponent<KaneAnimRig>(); ka.v = v; ka.hd = rig; ka.d = kr; ka.J = kb; ka.kroot = kroot; ka.Init(); v.kaneAnim = ka;
            }
            return v;
        }

        // 武器：revolver = 肉鸽里凯恩的左轮（展示模型拆出来的那把，带贴图），以握把为中心缩到和原来游戏里那把枪一样长、握把位置不变；
        // 否则是程序化枪模（PVP 会换成实际武器）。gripR / gripL 是握把和护木，双手 IK 去握。
        static float oldGunLen = -1;
        static float OldGunLen(int cid)
        {
            if (oldGunLen > 0) return oldGunLen;
            var vm = ViewModel(cid, false); var b = new Bounds(); bool any = false;
            foreach (var r in vm.GetComponentsInChildren<Renderer>(true)) { if (Mats.IsFx(r.sharedMaterial)) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            oldGunLen = any ? b.size.z : 0.32f; Object.DestroyImmediate(vm.gameObject); return oldGunLen;
        }
        public static void SetHDGun(PlayerView v, bool revolver)
        {
            var rig = v.GetComponent<CharHDRig>(); var d = LoadHD(); if (rig == null || d == null) return;
            foreach (Transform ch in v.gunModel) Object.Destroy(ch.gameObject);
            rig.revolver = revolver; rig.revolverObj = null;
            bool pistol = GameData.Chars[v.cid].gun.kind == GunKind.Deagle; float gsc = pistol ? 1.0f : 0.82f;
            v.gunModel.localPosition = new Vector3(0.15f, -0.26f, 0.38f);
            var vm = ViewModel(v.cid, false);
            vm.transform.SetParent(v.gunModel, false); vm.transform.localPosition = new Vector3(0, 0.02f, pistol ? 0.08f : -0.02f); vm.transform.localScale = Vector3.one * gsc;
            SetHDGrips(v, vm, gsc);
            if (revolver)
            {
                float len = OldGunLen(v.cid) * gsc;
                Object.DestroyImmediate(vm.gameObject);
                var g = new GameObject("revolver").transform; g.SetParent(v.gunModel, false);
                float k = len / Mathf.Max(0.1f, d.gunMesh[0].bounds.size.y);   // 模型里枪管朝 +Y
                g.localRotation = Quaternion.Euler(90, 0, 0); g.localScale = Vector3.one * k;
                g.localPosition = rig.gripR - (g.localRotation * (d.gunGrip * k));
                var renders = new Renderer[4];
                for (int l = 0; l < 4; l++)
                {
                    var go = new GameObject("LOD" + l); go.transform.SetParent(g, false);
                    go.AddComponent<MeshFilter>().sharedMesh = d.gunMesh[l]; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = d.gunMat[l]; renders[l] = mr;
                }
                var lg = g.gameObject.AddComponent<LODGroup>(); float[] h = { 0.05f, 0.02f, 0.008f, 0.002f };
                var lods = new LOD[4]; for (int l = 0; l < 4; l++) lods[l] = new LOD(h[l], new[] { renders[l] });
                lg.SetLODs(lods); lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = true; lg.RecalculateBounds();
                rig.revolverObj = g;
            }
            else
            {
                foreach (var r in vm.GetComponentsInChildren<Renderer>(true)) if (!Mats.IsFx(r.sharedMaterial)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }
                Object.Destroy(vm);
            }
        }        public static void SetHDGrips(PlayerView v, GunRig vm, float sc)
        {
            var rig = v.GetComponent<CharHDRig>(); if (rig == null) return;
            rig.gripR = vm.transform.localPosition + vm.gripR * sc; rig.gripL = vm.transform.localPosition + vm.gripL * sc;
            rig.hasGrip = true; rig.twoHand = (rig.gripL - rig.gripR).magnitude > 0.06f;
        }

        // ---------- 展示模型（选择界面 / 商店）：举枪姿势，静态 ----------
        public static PlayerView PlayerShowcase(int cid, string name)
        {
            var d = LoadHD();
            var root = new GameObject("Showcase_" + name);
            var v = root.AddComponent<PlayerView>(); v.cid = cid; v.pname = name;
            var I = new GameObject("inner").transform; I.SetParent(root.transform, false); v.inner = I;
            v.head = new GameObject("head").transform; v.head.SetParent(I, false);
            v.aim = v.head; v.armL = v.armR = v.gun = v.head;
            float s = d.s; var k = new GameObject("show").transform; k.SetParent(I, false); k.localPosition = new Vector3(0, -d.showFootY * s, 0); k.localScale = Vector3.one * s;
            var lods = new LOD[4]; float[] h = { 0.3f, 0.12f, 0.05f, 0.01f };
            for (int l = 0; l < 4; l++)
            {
                var go = new GameObject("LOD" + l); go.transform.SetParent(k, false);
                var rs = new List<Renderer>();
                bool gunPart = false;
                // 展示模型不放那把拆出来的左轮：原模型的手并没有握住它，缩小后会悬在空中；模型自己右腿上已经有一把插在枪套里的手枪
                foreach (var pair in new[] { (d.showMesh[l], d.showMat[l]) })
                {
                    var p = new GameObject("part"); p.transform.SetParent(go.transform, false);
                    if (gunPart)
                    {   // 展示模型里那把缩到正常手枪大小（和游戏里一样长），原模型的手并没有握住它，所以插进右腿的枪套里：枪管朝下、握把朝前
                        float kk = OldGunLen(cid) / (Mathf.Max(0.1f, d.gunMesh[0].bounds.size.y) * s);
                        p.transform.localScale = Vector3.one * kk; p.transform.localRotation = Quaternion.Euler(180, 0, 0);
                        p.transform.localPosition = new Vector3(0.235f, 0.06f, 0.16f) - p.transform.localRotation * (d.gunGrip * kk);
                    }
                    gunPart = true;
                    p.AddComponent<MeshFilter>().sharedMesh = pair.Item1; var mr = p.AddComponent<MeshRenderer>(); mr.sharedMaterial = pair.Item2; rs.Add(mr);
                }
                lods[l] = new LOD(h[l], rs.ToArray());
            }
            var lg = root.AddComponent<LODGroup>(); lg.SetLODs(lods); lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = true; lg.RecalculateBounds();
            return v;
        }
    }
}
