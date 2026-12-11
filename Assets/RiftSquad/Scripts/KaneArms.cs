// 裂隙小队 · 凯恩第一人称手臂：用作者绑好骨的模型（Art/Kane/src/凯恩骨架动作.glb，Tools/bake_arms.py 切出来）
// 的前臂 + 手 + 五指蒙皮网格，替换程序化的手。骨骼直接挂在程序化手的关节枢轴上：
//   手掌 → HandBones 所在的手；四指三节 → fingers[]；拇指三节 → thumb[]；前臂 / 上臂 → kfore（每次从手腕对准肘部）。
// 所以握枪、握刀、换弹、检视的手指姿势（HandPose）和手腕限制都不用改，直接作用在凯恩的真实手指上。
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    public static partial class Models
    {
        class KaneArmData { public Vector3[] pos, nrm; public Vector2[] uv; public int[] idx; public BoneWeight[] bw; public string[] bones; public Dictionary<string, Vector3> J = new Dictionary<string, Vector3>(); }
        static KaneArmData[] kaneArm; static bool kaneArmTried; static Material kaneArmMat;
        public static bool KaneFpHands = true;
        public static int kaneHandsBuilt;   // 测试用计数

        static KaneArmData KaneArm(int side)
        {
            if (!kaneArmTried)
            {
                kaneArmTried = true;
                try
                {
                    var js = Resources.Load<TextAsset>("Kane/Arms/arms");
                    if (js != null)
                    {
                        var g = (Dictionary<string, object>)MiniJson.Parse(js.text);
                        var sides = (Dictionary<string, object>)g["sides"];
                        kaneArm = new KaneArmData[2];
                        for (int s = 0; s < 2; s++)
                        {
                            string key = s == 0 ? "R" : "L";
                            var ta = Resources.Load<TextAsset>("Kane/Arms/arm" + key); if (ta == null) { kaneArm = null; break; }
                            var d = new KaneArmData(); var sd = (Dictionary<string, object>)sides[key];
                            var bl = (List<object>)sd["bones"]; d.bones = new string[bl.Count]; for (int i = 0; i < bl.Count; i++) d.bones[i] = (string)bl[i];
                            foreach (var kv in (Dictionary<string, object>)sd["joints"]) d.J[kv.Key] = MiniJson.V3(kv.Value);
                            var b = ta.bytes; int nV = System.BitConverter.ToInt32(b, 4), nI = System.BitConverter.ToInt32(b, 8), o = 16;
                            var f = new float[nV * 8]; System.Buffer.BlockCopy(b, o, f, 0, nV * 32); o += nV * 32;
                            d.idx = new int[nI]; System.Buffer.BlockCopy(b, o, d.idx, 0, nI * 4); o += nI * 4;
                            var bi = new byte[nV * 4]; System.Buffer.BlockCopy(b, o, bi, 0, nV * 4); o += nV * 4;
                            var w = new float[nV * 4]; System.Buffer.BlockCopy(b, o, w, 0, nV * 16);
                            d.pos = new Vector3[nV]; d.nrm = new Vector3[nV]; d.uv = new Vector2[nV]; d.bw = new BoneWeight[nV];
                            for (int i = 0; i < nV; i++)
                            {
                                d.pos[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]);
                                var n = new Vector3(f[nV * 3 + i * 3], f[nV * 3 + i * 3 + 1], f[nV * 3 + i * 3 + 2]); d.nrm[i] = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                                d.uv[i] = new Vector2(f[nV * 6 + i * 2], f[nV * 6 + i * 2 + 1]);
                                d.bw[i] = new BoneWeight { boneIndex0 = bi[i * 4], boneIndex1 = bi[i * 4 + 1], boneIndex2 = bi[i * 4 + 2], boneIndex3 = bi[i * 4 + 3], weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3] };
                            }
                            kaneArm[s] = d;
                        }
                        var sh = Resources.Load<Shader>("Shaders/RiftCharPBR");
                        kaneArmMat = new Material(sh != null ? sh : Shader.Find("Standard")); kaneArmMat.SetFloat("_Boost", 1.05f);
                        kaneArmMat.SetTexture("_MainTex", Resources.Load<Texture2D>("Kane/Arms/arm_baseColor"));
                        kaneArmMat.SetTexture("_MetalSmooth", Resources.Load<Texture2D>("Kane/Arms/arm_metalSmooth"));
                        kaneArmMat.SetTexture("_BumpMap", Resources.Load<Texture2D>("Kane/Arms/arm_normal"));
                    }
                }
                catch (System.Exception e) { Debug.LogWarning("[KaneArms] load failed: " + e.Message); kaneArm = null; }
            }
            return kaneArm == null ? null : kaneArm[side > 0 ? 0 : 1];
        }
        public static bool KaneArmsAvailable { get { return KaneArm(1) != null; } }
        public static bool UseKaneHands(int cid) { return KaneFpHands && HDKane && cid == C.Gunslinger && KaneArmsAvailable; }

        // 把凯恩的手臂蒙皮挂到程序化手上（BuildHand 末尾调用）。h = 手掌（+z 手指，+x 手背（右手）/ 掌心（左手），+y 拇指一侧）
        static void AttachKaneHand(HandBones hb, int side)
        {
            var a = KaneArm(side); if (a == null) return;
            var h = hb.transform; string S = side > 0 ? "Right" : "Left";
            var Oh = a.J[S + "Hand"]; var mid = a.J[S + "MiddleProximal"];
            var zK = (mid - Oh).normalized;
            var back = Vector3.up - zK * Vector3.Dot(Vector3.up, zK); back.Normalize();   // T-pose 掌心朝下：手背 = +y
            var xT = back * side; var yT = Vector3.Cross(zK, xT);
            var Ri = Quaternion.Inverse(Quaternion.LookRotation(zK, yT));
            float k = 0.096f / (mid - Oh).magnitude;                         // 手腕到中指根 = 程序化手的 9.6 cm
            var Wp = new Vector3(0.002f * side, 0, -0.05f);                  // 程序化手的腕关节
            System.Func<Vector3, Vector3> T = P => Wp + k * (Ri * (P - Oh));

            // 关掉程序化的手掌 / 手指 / 护腕网格
            foreach (var r in h.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

            var bones = new Transform[a.bones.Length]; var bind = new Matrix4x4[a.bones.Length];
            // 前臂：单独的物体（挂在手的父物体上，不受手腕弯曲影响），每次从手腕对准肘部
            var kf = new GameObject(side > 0 ? "kaneForeR" : "kaneForeL").transform; kf.SetParent(h.parent, false); kf.localScale = h.localScale;
            var dirE = (Ri * (a.J[S + "LowerArm"] - Oh)).normalized;
            var Qf = Quaternion.LookRotation(dirE, Vector3.Cross(dirE, Vector3.right));
            var bf = Matrix4x4.TRS(Wp, Qf, Vector3.one).inverse;
            hb.kfore = kf; hb.kWp = Wp;
            bones[0] = kf; bind[0] = bf; bones[1] = kf; bind[1] = bf;
            bones[2] = h; bind[2] = Matrix4x4.identity;
            // 手指链：关节枢轴放到凯恩手指的真实位置，静止时（姿势 0°）手指沿 +z 伸直
            string[] FN = { "Thumb", "Index", "Middle", "Ring", "Little" };
            for (int f = 0; f < 5; f++)
            {
                var piv = new Transform[3];
                for (int j = 0; j < 3; j++) piv[j] = f == 0 ? hb.thumb[j] : hb.fingers[(f - 1) * 3 + j];
                if (piv[0] == null) continue;
                Vector3 p0 = T(a.J[S + FN[f] + "Proximal"]), p1 = T(a.J[S + FN[f] + "Intermediate"]), p2 = T(a.J[S + FN[f] + "Distal"]);
                var Q = Quaternion.FromToRotation(Vector3.forward, (p1 - p0).normalized);
                float l1 = (p1 - p0).magnitude, l2 = (p2 - p1).magnitude;
                piv[0].localPosition = p0; piv[1].localPosition = new Vector3(0, 0, l1); piv[2].localPosition = new Vector3(0, 0, l2);
                var H0 = Matrix4x4.TRS(p0, Q, Vector3.one); var H1 = H0 * Matrix4x4.Translate(new Vector3(0, 0, l1)); var H2 = H1 * Matrix4x4.Translate(new Vector3(0, 0, l2));
                int bi0 = 3 + f * 3;
                bones[bi0] = piv[0]; bind[bi0] = H0.inverse; bones[bi0 + 1] = piv[1]; bind[bi0 + 1] = H1.inverse; bones[bi0 + 2] = piv[2]; bind[bi0 + 2] = H2.inverse;
            }
            for (int i = 0; i < bones.Length; i++) if (bones[i] == null) { bones[i] = h; bind[i] = Matrix4x4.identity; }

            int nV = a.pos.Length; var pos = new Vector3[nV]; var nrm = new Vector3[nV];
            for (int i = 0; i < nV; i++) { pos[i] = T(a.pos[i]); nrm[i] = Ri * a.nrm[i]; }
            var m = new Mesh { name = "kaneArm" + S };
            m.vertices = pos; m.normals = nrm; m.uv = a.uv; m.triangles = a.idx; m.boneWeights = a.bw; m.bindposes = bind;
            m.RecalculateTangents(); m.RecalculateBounds();
            var go = new GameObject("kaneArm"); go.transform.SetParent(h, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>(); smr.sharedMesh = m; smr.bones = bones; smr.rootBone = h; smr.sharedMaterial = kaneArmMat;
            smr.quality = SkinQuality.Bone4; smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; smr.receiveShadows = false;
            hb.kaneSmr = smr;
            hb.AimForearm(h.TransformPoint(Wp + dirE * 0.3f));   // 默认：手腕伸直
            kaneHandsBuilt++;
        }
    }

    public partial class HandBones
    {
        public Transform kfore; public Vector3 kWp; public SkinnedMeshRenderer kaneSmr;
        // 凯恩前臂：手腕（跟着手）→ 肘部（世界坐标）
        public void AimForearm(Vector3 elbowWorld)
        {
            if (kfore == null) return;
            var w = transform.TransformPoint(kWp); var dz = elbowWorld - w; if (dz.sqrMagnitude < 1e-8f) return; dz.Normalize();
            kfore.position = w; kfore.rotation = Quaternion.LookRotation(dz, Vector3.Cross(dz, transform.right));
        }
    }
}
