// 裂隙小队 · 程序化手部骨骼：手掌（掌骨）+ 四指各三节指骨（近节 / 中节 / 远节，各自一个关节枢轴）
// + 可对掌的拇指（腕掌关节 → 掌指关节 → 指间关节）+ 独立的手腕关节和护腕。
// 本地坐标（右手）：+z = 手指方向，+x = 手背，+y = 拇指 / 食指一侧。左手沿 x 镜像。
using UnityEngine;

namespace RiftSquad
{
    public partial class HandBones : MonoBehaviour
    {
        public Transform[] fingers = new Transform[12];   // [指 * 3 + 节]
        public Transform[] thumb = new Transform[3];
        public Transform wrist; public int side = 1;
        // 当前姿势（度）：每根手指三节的弯曲；拇指腕掌关节朝向 + 两节弯曲
        public void Pose(HandPose p)
        {
            for (int f = 0; f < 4; f++)
                for (int j = 0; j < 3; j++)
                {
                    var t = fingers[f * 3 + j]; if (t == null) continue;
                    float c = p.curl[f * 3 + j];
                    float spread = j == 0 ? p.spread * (f - 1.2f) : 0;
                    t.localRotation = Quaternion.Euler(spread * side, -c * side, 0);
                }
            if (thumb[0] != null)
            {
                var r = p.thumbBase; thumb[0].localRotation = Quaternion.Euler(r.x, r.y * side, r.z * side);
                thumb[1].localRotation = Quaternion.Euler(0, -p.thumbCurl.x * side, 0);
                thumb[2].localRotation = Quaternion.Euler(0, -p.thumbCurl.y * side, 0);
            }
        }
    }

    public struct HandPose
    {
        public float[] curl; public float spread; public Vector3 thumbBase; public Vector2 thumbCurl;
        // a = 食指，b = 中 / 无名 / 小指（各三节）
        public static HandPose Make(Vector3 index, Vector3 rest, Vector3 thumbBase, Vector2 thumbCurl, float spread = 4, float pinkyExtra = 6)
        {
            var p = new HandPose { curl = new float[12], spread = spread, thumbBase = thumbBase, thumbCurl = thumbCurl };
            for (int f = 0; f < 4; f++)
            {
                var v = f == 0 ? index : rest + (f == 3 ? new Vector3(pinkyExtra, pinkyExtra, 0) : Vector3.zero);
                p.curl[f * 3] = v.x; p.curl[f * 3 + 1] = v.y; p.curl[f * 3 + 2] = v.z;
            }
            return p;
        }
        // 握枪（食指搭扳机）
        // 绕半径约 1.6 cm 的握把：每节指骨是圆上的一段弦，关节弯曲 = 相邻两段弦的夹角（掌指 ~54° / 近指间 ~85° / 远指间 ~55°）
        public static HandPose Trigger { get { return Make(new Vector3(20, 34, 16), new Vector3(54, 85, 55), new Vector3(35, -50, 90), new Vector2(22, 26), 3, 4); } }
        // 全握（握刀柄 / 握护木）
        public static HandPose Fist { get { return Make(new Vector3(52, 85, 55), new Vector3(54, 86, 56), new Vector3(35, -50, 90), new Vector2(26, 30), 2, 4); } }
        // 托住护木：手指半弯
        public static HandPose Support { get { return Make(new Vector3(26, 40, 28), new Vector3(30, 45, 30), new Vector3(-64, -56, 40), new Vector2(6, 10), 5, 4); } }
        // 捏住投掷物
        public static HandPose Pinch { get { return Make(new Vector3(40, 46, 22), new Vector3(58, 62, 30), new Vector3(-35, -40, 80), new Vector2(20, 24), 8, 6); } }
    }

    public static partial class Models
    {
        public static bool LabThumb;
        static readonly float[] PhxLen = { 0.040f, 0.025f, 0.020f,   0.044f, 0.028f, 0.022f,   0.041f, 0.026f, 0.021f,   0.033f, 0.020f, 0.018f };
        static readonly float[] FingerR = { 0.0094f, 0.0098f, 0.0093f, 0.0082f };
        static readonly float[] FingerT = { 0.028f, 0.0095f, -0.0085f, -0.0255f };   // 掌指关节沿 y 的位置
        static readonly float[] FingerZ = { 0.043f, 0.046f, 0.044f, 0.039f };       // 掌指关节沿 z 的位置（中指最靠前）

        // 造一只手。at / rot：在 parent 里的位置和朝向（rot 作用在上面那套本地坐标上）；sc 缩放；pose 初始姿势
        public static HandBones BuildHand(Transform parent, Vector3 at, Quaternion rot, int side, int cid, HandPose pose, float sc = 1, bool wristCuff = true, bool fp = true)
        {
            Material glove, plate, sleeve, accent, glow; HandMats(cid, out glove, out plate, out sleeve, out accent, out glow);
            var h = new GameObject(side > 0 ? "handR" : "handL").transform; h.SetParent(parent, false); h.localPosition = at; h.localRotation = rot; h.localScale = Vector3.one * sc;
            var hb = h.gameObject.AddComponent<HandBones>(); hb.side = side;
            float s = side;
            // 手掌：掌骨形成的圆润掌块（手背微拱、掌心有肉垫），手背一块分段装甲
            var b = new KM.B(4);
            KM.Slab(b, 0, KM.RoundRect(0.092f, 0.07f, 0.024f), 0.03f, 0.012f, new Vector3(0.002f * s, 0.001f, 0.0f), Quaternion.identity);
            KM.Capsule(b, 0, new Vector3(-0.01f * s, 0.022f, -0.032f), new Vector3(-0.012f * s, 0.024f, 0.012f), 0.014f);     // 大鱼际（拇指根的肉）
            KM.Capsule(b, 0, new Vector3(-0.009f * s, -0.024f, -0.03f), new Vector3(-0.01f * s, -0.026f, 0.02f), 0.012f);     // 小鱼际
            for (int f = 0; f < 4; f++) KM.Capsule(b, 0, new Vector3(0.006f * s, FingerT[f] * 0.9f, -0.03f), new Vector3(0.004f * s, FingerT[f], FingerZ[f] - 0.004f), FingerR[f] * 1.05f, 8);   // 掌骨的起伏
            KM.Slab(b, 1, KM.RoundRect(0.046f, 0.048f, 0.016f), 0.007f, 0.003f, new Vector3(0.018f * s, 0.002f, 0.004f), Quaternion.identity);   // 手背甲（缩小，不再像一块板）
            KM.Slab(b, 1, KM.RoundRect(0.016f, 0.06f, 0.006f), 0.007f, 0.0025f, new Vector3(0.017f * s, 0.002f, 0.038f), Quaternion.identity); // 指根护条
            KM.Capsule(b, 2, new Vector3(0.022f * s, -0.012f, -0.004f), new Vector3(0.022f * s, 0.014f, -0.004f), 0.0014f, 6);                // 手背细条（不发光，免得抢刀的视线）
            KM.Obj(h, "palm", b, new[] { glove, plate, accent, glow });
            // 四指：每节一个枢轴（掌指关节 → 近节指间关节 → 远节指间关节），关节处有护甲
            for (int f = 0; f < 4; f++)
            {
                Transform cur = h; var p0 = new Vector3(0.003f * s, FingerT[f], FingerZ[f]);
                float r = FingerR[f];
                for (int j = 0; j < 3; j++)
                {
                    var pv = new GameObject("f" + f + "_" + j).transform; pv.SetParent(cur, false); pv.localPosition = j == 0 ? p0 : new Vector3(0, 0, PhxLen[f * 3 + j - 1]);
                    float L = PhxLen[f * 3 + j], rr = r * (1 - j * 0.09f);
                    var fb = new KM.B(2);
                    KM.Capsule(fb, 0, Vector3.zero, new Vector3(0, 0, L - (j == 2 ? rr * 0.6f : 0)), rr, 10);
                    if (j < 2) KM.Capsule(fb, 1, new Vector3(rr * 0.55f * s, 0, L * 0.2f), new Vector3(rr * 0.55f * s, 0, L * 0.72f), rr * 0.62f, 8);   // 指背护甲
                    else KM.Capsule(fb, 1, new Vector3(rr * 0.45f * s, 0, L * 0.25f), new Vector3(rr * 0.35f * s, 0, L * 0.6f), rr * 0.55f, 8);
                    KM.Obj(pv, "phx", fb, new[] { glove, plate });
                    hb.fingers[f * 3 + j] = pv; cur = pv;
                }
            }
            // 拇指：腕掌关节在掌根靠拇指一侧，掌骨朝掌心方向斜出（对掌）
            {
                var t0 = new GameObject("thumb0").transform; t0.SetParent(h, false); t0.localPosition = new Vector3(-0.004f * s, 0.03f, -0.03f);
                var tb = new KM.B(2); KM.Capsule(tb, 0, Vector3.zero, new Vector3(0, 0, 0.036f), 0.0125f, 10); KM.Obj(t0, "tm", tb, new[] { LabThumb ? accent : glove, plate });
                var t1 = new GameObject("thumb1").transform; t1.SetParent(t0, false); t1.localPosition = new Vector3(0, 0, 0.036f);
                tb = new KM.B(2); KM.Capsule(tb, 0, Vector3.zero, new Vector3(0, 0, 0.03f), 0.0108f, 10); KM.Capsule(tb, 1, new Vector3(0.006f * s, 0, 0.006f), new Vector3(0.006f * s, 0, 0.022f), 0.0068f, 8); KM.Obj(t1, "tp", tb, new[] { glove, plate });
                var t2 = new GameObject("thumb2").transform; t2.SetParent(t1, false); t2.localPosition = new Vector3(0, 0, 0.03f);
                tb = new KM.B(2); KM.Capsule(tb, 0, Vector3.zero, new Vector3(0, 0, 0.019f), 0.0098f, 10); KM.Obj(t2, "td", tb, new[] { LabThumb ? glow : glove, plate });
                hb.thumb[0] = t0; hb.thumb[1] = t1; hb.thumb[2] = t2;
            }
            // 手腕：独立关节（腕骨的窄段）+ 车削护腕，和前臂分开
            var w = new GameObject("wrist").transform; w.SetParent(h, false); w.localPosition = new Vector3(0.002f * s, 0.0f, -0.05f); hb.wrist = w;
            {
                var wb = new KM.B(4);
                KM.Capsule(wb, 0, new Vector3(0, -0.012f, 0.004f), new Vector3(0, 0.012f, 0.004f), 0.019f, 10);   // 腕骨（比手掌和前臂都窄）
                if (wristCuff)
                {
                    KM.Lathe(wb, 1, KM.Prof(-0.05f, 0.03f, -0.044f, 0.034f, -0.014f, 0.0345f, -0.008f, 0.03f), 18, Vector3.zero, Quaternion.identity, 0.92f, 1);
                    KM.Lathe(wb, 2, KM.Prof(-0.036f, 0.0352f, -0.033f, 0.0362f, -0.026f, 0.0362f, -0.023f, 0.0352f), 18, Vector3.zero, Quaternion.identity, 0.92f, 1, false);
                }
                KM.Obj(w, "wristJ", wb, new[] { glove, plate, accent, glow });
            }
            if (fp && UseKaneHands(cid)) AttachKaneHand(hb, side);
            hb.Pose(pose);
            return hb;
        }
    }
}
