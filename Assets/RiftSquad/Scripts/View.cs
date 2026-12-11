// 裂隙小队 · 模型：敌人 / 队友 / 第一人称枪模 / 炮塔 / 拾取物（全部由倒角方块、球、柱等基础几何体程序拼成）
using System.Collections.Generic;
using UnityEngine;

namespace RiftSquad
{
    // 敌人模型的可动画部件
    public class EnemyView : MonoBehaviour
    {
        public int id, type; public bool elite;
        public Transform inner, head, armL, armR, core, shell, ring1, ring2, mark, jaw;
        public List<Transform> legs = new List<Transform>(), rotors = new List<Transform>(), wings = new List<Transform>(), spin = new List<Transform>();
        public List<Material> mats = new List<Material>(); public List<Color> baseEmis = new List<Color>();
        public Transform hb, hbFill, hbLag; public float flash, punch, lagK = 1; public Vector3 lastPos, knock; public float baseScale = 1;
        public bool gibbed;
        // 客户端动画状态
        public float walk, walkAmt, windT, lunge, hitTilt, hitRoll; public Transform chargeRing; public Material chargeMat;
    }
    public class EnemyPart : MonoBehaviour { public int eid; public bool head; }

    public class PlayerView : MonoBehaviour
    {
        public int cid; public string pname; public Transform inner, head, legL, legR, armL, armR, gun; public List<Material> mats = new List<Material>();
        public Vector3 lastPos; public float walk, walkAmt, crouchK;
        // 布料 / 翅膀 / 机械臂等程序动画部件
        public List<Transform> cloth = new List<Transform>(); public List<Vector3> clothRest = new List<Vector3>(); public List<float> clothAmp = new List<float>();
        public List<Transform> wings = new List<Transform>(); public List<Vector3> wingRest = new List<Vector3>();
        public List<Transform> mechArms = new List<Transform>(); public Transform drone, eye; public float lastYaw, turnVel;
        public Transform melee, gunModel, aim; // 第三人称近战武器 / 枪模 / 瞄准枢轴
        public int knife = -1, skin = -1, slot; public float swingT, swingDur; public int swingK;
        // 高精度角色：枪拿在哪一侧（-1 = 原来的程序化角色，+1 = 右手 / +X），命中框尺寸（挂在枢轴上）
        public float gunSide = -1;
        public bool hitCustom; public Vector3 hitHead, hitTorsoC, hitTorsoS, hitLegC, hitLegS; public float hitHeadR;
        public KaneAnimRig kaneAnim; public int lastHp = -1;   // 骨架动作（凯恩）；血量下降 = 受击
    }

    // 第一人称枪模的可动画部件
    public class GunRig : MonoBehaviour
    {
        public GunKind kind;
        public Transform muzzle, flash, mag, slide, pump, bolt, eject, handL, handR, gun, barrels;
        public Transform[] shells; public Light flashLight;
        public Vector3 magHome, slideHome, pumpHome, boltHome, handLHome, handRHome, gripR, gripL;
        public Quaternion magRot, handLRot, handRRot;
        public Vector3 hipAdj; // 每把枪的腰射位置微调
        public Vector3[] shellHome; public Vector3 boltRest; public bool fxSpawned;
        public float sightY; // 瞄准线高度（枪模本地坐标）
        public float slideT, pumpT;
        // PVP 武器：wid ≥ 0 时用 AnimPvp 里每把枪单独的换弹 / 检视
        public int wid = -1; public WStyle style; public Transform cyl, crane, cover, belt, hammer, loose;
        public Vector3 beltHome, looseHome, hammerHome;
    }

    public static partial class Models
    {
        // ---------------- 基础几何体 ----------------
        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, bool collider = false)
        {
            var g = GameObject.CreatePrimitive(t);
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
            Shadows(r, m);
            return g;
        }
        static void Shadows(Renderer r, Material m)
        {
            bool fx = Mats.IsFx(m);
            r.shadowCastingMode = fx ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = !fx;
        }
        public static Transform Mesh(Transform p, Mesh mesh, Vector3 pos, Material m)
        {
            var g = new GameObject("mesh");
            g.transform.SetParent(p, false); g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; Shadows(r, m);
            return g.transform;
        }
        // 倒角方块（尺寸为米），col=true 时加 BoxCollider
        public static Transform Box(Transform p, float w, float h, float d, float x, float y, float z, Material m, bool col = false)
        {
            float mn = Mathf.Min(w, Mathf.Min(h, d));
            var t = Mesh(p, MeshGen.BevelBox(w, h, d, Mathf.Min(0.04f, mn * 0.18f), 2), new Vector3(x, y, z), m);
            t.name = "box";
            if (col) t.gameObject.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
            return t;
        }
        public static Transform Sph(Transform p, float r, float x, float y, float z, Material m, bool col = false)
        { return Prim(PrimitiveType.Sphere, p, new Vector3(x, y, z), Vector3.one * r * 2, m, col).transform; }
        public static Transform Cyl(Transform p, float r, float h, float x, float y, float z, Material m, bool col = false)
        { return Prim(PrimitiveType.Cylinder, p, new Vector3(x, y, z), new Vector3(r * 2, h / 2, r * 2), m, col).transform; }
        // 沿 Z 方向的圆柱（枪管等）
        public static Transform CylZ(Transform p, float r, float len, float x, float y, float z, Material m, int sides = 12)
        {
            var t = Mesh(p, MeshGen.Prism(sides, r, len), new Vector3(x, y, z), m);
            t.localRotation = Quaternion.Euler(90, 0, 0); return t;
        }
        public static Transform Spike(Transform p, float r, float h, Vector3 pos, Vector3 euler, Material m)
        {
            var t = Mesh(p, MeshGen.Prism(5, r, h, 0.02f), pos, m);
            t.localRotation = Quaternion.Euler(euler); return t;
        }
        public static Transform Crystal(Transform p, float r, float h, Material m)
        {
            var g = new GameObject("crystal").transform; g.SetParent(p, false);
            Mesh(g, MeshGen.Prism(6, r, h * 0.62f, 0.02f), new Vector3(0, h * 0.31f, 0), m);
            Mesh(g, MeshGen.Prism(6, r, h * 0.38f, 0.02f), new Vector3(0, -h * 0.19f, 0), m).localRotation = Quaternion.Euler(180, 0, 0);
            return g;
        }
        public static Transform Pivot(Transform parent, Vector3 pos, System.Action<Transform> build)
        {
            var t = new GameObject("pivot").transform; t.SetParent(parent, false); t.localPosition = pos;
            build(t); return t;
        }
        // 用小方块拼出一个圆环
        public static Transform Ring(Transform parent, float radius, float thick, Vector3 pos, Material m, int n = 24)
        {
            var t = new GameObject("ring").transform; t.SetParent(parent, false); t.localPosition = pos;
            float seg = 2 * Mathf.PI * radius / n * 1.06f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                var b = Mesh(t, MeshGen.BevelBox(seg, thick, thick, 0, 1), new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius), m);
                b.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90, 0);
            }
            return t;
        }

        static Texture2D MetA { get { Texture2D a, n; Tex.Metal(out a, out n); return a; } }
        static Texture2D MetN { get { Texture2D a, n; Tex.Metal(out a, out n); return n; } }
        static Material MetalSurf(Color c, float metal, float smooth, Color emis, bool shared = true)
        {
            return Mats.Surf(shared ? "ms" + c + metal + smooth + emis : null, c, MetA, MetN, metal, smooth, emis, null, 0.6f);
        }

        // ================= 敌人 =================
        public static EnemyView Enemy(int id, int type, bool elite)
        {
            var d = GameData.Enemies[type];
            var root = new GameObject("Enemy_" + d.key);
            var v = root.AddComponent<EnemyView>(); v.id = id; v.type = type; v.elite = elite;
            var inner = new GameObject("inner").transform; inner.SetParent(root.transform, false); v.inner = inner;
            Color col = elite ? GameData.Hex(0xffc23d) : d.color;
            var body = MetalSurf(Color.Lerp(GameData.Hex(0x15161f), col, 0.08f), 0.55f, 0.62f, col * 0.12f, false);
            var skin = MetalSurf(col * 0.85f, 0.15f, 0.5f, col * 0.22f, false);
            v.mats.Add(body); v.mats.Add(skin); v.baseEmis.Add(col * 0.08f); v.baseEmis.Add(col * 0.22f);
            var glowM = Mats.Glow(Color.Lerp(col, Color.white, 0.25f), 1, true, 1.9f);
            var eye = Mats.Glow(Color.Lerp(col, Color.white, 0.75f), 1, true, 3f);
            var bone = Mats.Lit(GameData.Hex(0xc9ccd6), Color.black, 0, 0.1f, 0.55f);
            var dark = Mats.Lit(GameData.Hex(0x0b0b10), Color.black, 0, 0.3f, 0.3f);
            float hy = d.headY, hr = d.headR;
            var I = inner;
            System.Func<Transform, Transform> H = t => { t.gameObject.AddComponent<EnemyPart>().head = true; return t; };

            switch (d.key)
            {
                case "crawler":
                    {
                        // 裂隙爬行者：三段式甲壳虫——宽扁的胸节 + 叠瓦背甲 + 鼓起的发光腹节，六条两节腿，钳状口器
                        Hid(Box(I, 0.85f, 0.5f, 0.8f, 0, 0.6f, 0.05f, body, true));
                        var ab = Hid(Sph(I, 0.42f, 0, 0.66f, -0.55f, skin, true)); ab.localScale = new Vector3(0.84f, 0.7f, 1.1f);
                        LatheZ(I, "thorax", new Vector3(0, 0.66f, 0.08f), 1.35f, 0.72f, body, -0.38f, 0.0f, -0.32f, 0.2f, -0.12f, 0.3f, 0.16f, 0.3f, 0.36f, 0.22f, 0.44f, 0.0f).localRotation = Quaternion.Euler(-24, 0, 0);   // 前半身抬起
                        TubeObj(I, new Vector3(0, 0.78f, 0.36f), new Vector3(0, hy - 0.06f, 0.42f), 0.15f, 0.13f, skin);   // 颈节
                        LatheZ(I, "abdomen", new Vector3(0, 0.66f, -0.5f), 1.0f, 0.8f, skin, -0.5f, 0.0f, -0.44f, 0.18f, -0.22f, 0.36f, 0.04f, 0.35f, 0.16f, 0.22f, 0.22f, 0.0f);
                        for (int k = 0; k < 3; k++) LatheZ(I, "abBand", new Vector3(0, 0.66f, -0.7f + k * 0.17f), 1.0f, 0.8f, glowM, -0.012f, 0.0f, -0.01f, 0.3f + k * 0.02f, 0.01f, 0.3f + k * 0.02f, 0.012f, 0.0f);
                        for (int k = 0; k < 3; k++)
                        {
                            float z = 0.3f - k * 0.26f, sc = 1 - k * 0.1f;
                            LatheY(I, "plate", new Vector3(0, 0.79f - k * 0.015f, z), 1.55f * sc, 0.75f, body, -0.04f, 0.27f * sc, 0.02f, 0.26f * sc, 0.07f, 0.18f * sc, 0.1f, 0.0f);   // 叠瓦背甲
                            Spike(I, 0.05f, 0.28f, new Vector3(0, 0.9f - k * 0.015f, z - 0.04f), new Vector3(-35, 0, 0), bone);
                        }
                        v.head = H(Hid(Sph(I, hr, 0, hy, 0.45f, skin, true)));
                        LatheZ(I, "skull", new Vector3(0, hy, 0.42f), 1.25f, 0.85f, skin, -0.2f, 0.0f, -0.12f, hr * 0.92f, 0.05f, hr, 0.2f, hr * 0.7f, 0.28f, 0.0f);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Sph(I, 0.055f, 0.11f * s, hy + 0.07f, 0.7f, eye); Sph(I, 0.035f, 0.19f * s, hy + 0.11f, 0.64f, eye); Sph(I, 0.03f, 0.06f * s, hy + 0.13f, 0.66f, eye);
                            // 钳状口器：两节弯钩
                            var m0 = new Vector3(0.1f * s, hy - 0.1f, 0.62f); var m1 = m0 + new Vector3(0.1f * s, -0.04f, 0.16f); var m2 = m1 + new Vector3(-0.08f * s, -0.02f, 0.1f);
                            TubeObj(I, m0, m1, 0.04f, 0.03f, body); TubeObj(I, m1, m2, 0.028f, 0.012f, bone);
                        }
                        for (int k = 0; k < 3; k++)
                            foreach (int s in new[] { -1, 1 })
                            {
                                float z = 0.32f - k * 0.32f;
                                v.legs.Add(Pivot(I, new Vector3(0.36f * s, 0.62f, z), t =>
                                {
                                    var knee = new Vector3(0.34f * s, 0.24f, 0); var foot = new Vector3(0.52f * s, -0.55f, 0.02f);
                                    TubeObj(t, Vector3.zero, knee, 0.06f, 0.045f, body);                 // 股节（往上拱）
                                    Sph(t, 0.055f, knee.x, knee.y, knee.z, skin);
                                    TubeObj(t, knee, foot, 0.042f, 0.018f, skin);                       // 胫节
                                    Spike(t, 0.03f, 0.12f, foot + new Vector3(0, -0.02f, 0), new Vector3(180, 0, 0), bone);
                                }));
                            }
                        break;
                    }
                case "spitter":
                    {
                        // 酸液射手：三足架 + 半透明的发光酸囊 + 弯曲长颈，头部是一根往前喷的喉管
                        Cyl(I, 0.45f, 1.4f, 0, 0.7f, 0, dark, true).GetComponent<Renderer>().enabled = false; // 命中体积
                        var acid = Mats.Glow(GameData.Hex(0xb6ff4a), 0.55f);
                        for (int k = 0; k < 3; k++)
                        {
                            float a = k * 120 * Mathf.Deg2Rad + 0.5f; var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                            int kk = k;
                            v.legs.Add(Pivot(I, new Vector3(0, 0.62f, 0) + dir * 0.22f, t =>
                            {
                                var knee = dir * 0.38f + new Vector3(0, 0.12f, 0); var foot = dir * 0.62f + new Vector3(0, -0.6f, 0);
                                TubeObj(t, Vector3.zero, knee, 0.07f, 0.05f, body); Sph(t, 0.06f, knee.x, knee.y, knee.z, skin);
                                TubeObj(t, knee, foot, 0.048f, 0.022f, skin);
                            }));
                        }
                        LatheY(I, "pelvis", Vector3.zero, 1, 1, body, 0.5f, 0.0f, 0.52f, 0.26f, 0.66f, 0.3f, 0.76f, 0.2f, 0.8f, 0.0f);
                        LatheY(I, "sac", new Vector3(0, 0, -0.06f), 1, 0.9f, acid, 0.7f, 0.0f, 0.74f, 0.3f, 0.95f, 0.46f, 1.2f, 0.44f, 1.38f, 0.28f, 1.45f, 0.0f);   // 酸液囊（半透明发光）
                        Sph(I, 0.22f, 0, 1.02f, -0.06f, glowM);
                        for (int k = 0; k < 3; k++) LatheY(I, "rib", new Vector3(0, 0, -0.06f), 1, 0.9f, body, 0.82f + k * 0.2f, 0.4f + (k == 1 ? 0.07f : 0), 0.85f + k * 0.2f, 0.48f + (k == 1 ? 0.07f : 0), 0.88f + k * 0.2f, 0.4f + (k == 1 ? 0.07f : 0));
                        var n0 = new Vector3(0, 1.4f, -0.05f); var n1 = new Vector3(0, 1.62f, 0.02f); var n2 = new Vector3(0, hy, 0.1f);
                        TubeObj(I, n0, n1, 0.13f, 0.11f, skin); TubeObj(I, n1, n2, 0.11f, 0.12f, skin);
                        foreach (int s in new[] { -1, 1 }) { CylZ(I, 0.06f, 0.45f, 0.3f * s, 1.15f, -0.45f, body); Sph(I, 0.05f, 0.3f * s, 1.15f, -0.68f, glowM); }
                        v.head = H(Hid(Sph(I, hr, 0, hy, 0, skin, true)));
                        LatheZ(I, "headShell", new Vector3(0, hy, 0.04f), 1.05f, 0.9f, body, -0.26f, 0.0f, -0.2f, hr * 0.9f, 0.0f, hr * 1.02f, 0.14f, hr * 0.8f, 0.2f, 0.0f);
                        LatheZ(I, "nozzle", new Vector3(0, hy - 0.05f, 0.18f), 1, 1, body, 0.0f, 0.12f, 0.14f, 0.09f, 0.24f, 0.11f, 0.27f, 0.08f);
                        CylZ(I, 0.075f, 0.06f, 0, hy - 0.05f, 0.44f, Mats.Glow(GameData.Hex(0xd8ff7a), 1, true, 3.5f));
                        foreach (int s in new[] { -1, 1 }) { Sph(I, 0.05f, 0.13f * s, hy + 0.1f, 0.22f, eye); Sph(I, 0.03f, 0.2f * s, hy + 0.04f, 0.2f, eye); }
                        break;
                    }
                case "bomber":
                    {
                        // 自爆虫：发光核心被三道转环和一层分瓣甲壳包住，甲壳之间漏光；四条细长的弓形腿踮着跑
                        v.core = Sph(I, 0.5f, 0, 0.5f, 0, skin, true); v.core.GetComponent<Renderer>().enabled = false;
                        Sph(v.core, 0.36f, 0, 0, 0, glowM);
                        for (int k = 0; k < 6; k++)
                        {
                            var pet = new GameObject("petal").transform; pet.SetParent(I, false); pet.localPosition = new Vector3(0, 0.5f, 0); pet.localRotation = Quaternion.Euler(0, k * 60, 0);
                            var sh = LatheY(pet, "shell", Vector3.zero, 0.42f, 1, skin, -0.5f, 0.0f, -0.4f, 0.32f, 0.0f, 0.5f, 0.38f, 0.34f, 0.5f, 0.0f);   // 一瓣甲壳（窄的车削体），六瓣围成一圈，缝里漏光
                            sh.localPosition = new Vector3(0, 0, 0.06f);
                        }
                        for (int k = 0; k < 2; k++)
                        {
                            var rg = Ring(I, 0.58f, 0.04f, new Vector3(0, 0.5f, 0), body, 18);
                            rg.localRotation = Quaternion.Euler(k * 70, k * 40, 90);
                            v.spin.Add(rg);
                        }
                        for (int k = 0; k < 6; k++)
                        {
                            var dir = Quaternion.Euler(k % 2 == 0 ? 25 : -20, k * 60 + 30, 0) * Vector3.forward;
                            var sp = Spike(I, 0.06f, 0.3f, new Vector3(0, 0.5f, 0) + dir * 0.55f, Vector3.zero, bone);
                            sp.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                        }
                        v.head = H(Hid(Sph(I, hr, 0, hy, 0.25f, body, true)));
                        LatheZ(I, "fuse", new Vector3(0, hy, 0.3f), 1, 1, body, -0.15f, 0.0f, -0.1f, hr * 0.9f, 0.08f, hr, 0.16f, hr * 0.6f, 0.2f, 0.0f);
                        Sph(I, 0.08f, 0, hy + 0.04f, 0.5f, eye);
                        LatheZ(I, "wick", new Vector3(0, hy + 0.2f, 0.1f), 1, 1, glowM, 0.0f, 0.03f, 0.1f, 0.02f, 0.12f, 0.0f).localRotation = Quaternion.Euler(-60, 0, 0);
                        foreach (var p in new[] { new Vector2(0.36f, 0.28f), new Vector2(-0.36f, 0.28f), new Vector2(0.36f, -0.28f), new Vector2(-0.36f, -0.28f) })
                        {
                            var pp = p;
                            v.legs.Add(Pivot(I, new Vector3(pp.x * 0.8f, 0.42f, pp.y * 0.8f), t =>
                            {
                                var o = new Vector3(pp.x, 0, pp.y).normalized; var knee = o * 0.26f + new Vector3(0, 0.12f, 0); var foot = o * 0.34f + new Vector3(0, -0.42f, 0);
                                TubeObj(t, Vector3.zero, knee, 0.04f, 0.032f, body); TubeObj(t, knee, foot, 0.03f, 0.012f, bone);
                            }));
                        }
                        break;
                    }
                case "drone":
                    {
                        // 蜂刺无人机：车削的扁圆机身 + 下垂的复眼炮塔 + 四根弯臂，每个旋翼带护圈
                        { var b = Box(I, 0.8f, 0.3f, 0.8f, 0, 0, 0, body, true); b.localRotation = Quaternion.Euler(0, 45, 0); b.GetComponent<Renderer>().enabled = false; }
                        LatheY(I, "hull", Vector3.zero, 1, 1, body, -0.16f, 0.0f, -0.14f, 0.26f, -0.04f, 0.42f, 0.06f, 0.4f, 0.14f, 0.24f, 0.2f, 0.0f);
                        LatheY(I, "band", Vector3.zero, 1, 1, glowM, -0.03f, 0.425f, -0.01f, 0.435f, 0.01f, 0.435f, 0.03f, 0.425f);
                        LatheY(I, "dome", new Vector3(0, 0.12f, -0.04f), 1, 1, skin, 0.0f, 0.22f, 0.08f, 0.18f, 0.14f, 0.08f, 0.15f, 0.0f);
                        v.head = H(Hid(Sph(I, hr, 0, hy - 0.25f, 0.25f, skin, true)));
                        LatheZ(I, "turret", new Vector3(0, hy - 0.25f, 0.25f), 1, 1, skin, -0.16f, 0.0f, -0.1f, hr * 0.95f, 0.06f, hr, 0.14f, hr * 0.7f, 0.18f, 0.0f);
                        Sph(I, 0.09f, 0, hy - 0.25f, 0.42f, eye);
                        foreach (int s in new[] { -1, 1 }) { Sph(I, 0.04f, 0.1f * s, hy - 0.19f, 0.38f, eye); CylZ(I, 0.03f, 0.3f, 0.12f * s, hy - 0.33f, 0.4f, body); }
                        foreach (var p in new[] { new Vector2(0.62f, 0.62f), new Vector2(-0.62f, 0.62f), new Vector2(0.62f, -0.62f), new Vector2(-0.62f, -0.62f) })
                        {
                            var o = new Vector3(p.x, 0, p.y);
                            TubeObj(I, o * 0.5f + new Vector3(0, 0.0f, 0), o * 0.82f + new Vector3(0, 0.1f, 0), 0.05f, 0.035f, body);
                            TubeObj(I, o * 0.82f + new Vector3(0, 0.1f, 0), o + new Vector3(0, 0.08f, 0), 0.035f, 0.04f, body);
                            Ring(I, 0.3f, 0.035f, new Vector3(p.x, 0.1f, p.y), skin, 18);
                            LatheY(I, "motor", new Vector3(p.x, 0.04f, p.y), 1, 1, body, 0.0f, 0.06f, 0.08f, 0.07f, 0.12f, 0.04f);
                            var rot = new GameObject("rotor").transform; rot.SetParent(I, false); rot.localPosition = new Vector3(p.x, 0.14f, p.y);
                            Box(rot, 0.5f, 0.012f, 0.06f, 0, 0, 0, Mats.Glow(col, 0.5f));
                            v.rotors.Add(rot);
                        }
                        break;
                    }
                case "brute":
                    {
                        // 重装蛮兵：驼背的猩猩式体型——肩宽胸厚、头埋在肩甲里、前臂比上臂粗，背上两根排气管
                        Hid(Box(I, 1.7f, 1.6f, 1.1f, 0, 1.5f, 0, body, true));
                        LatheY(I, "torso", new Vector3(0, 0, 0.02f), 1.05f, 0.7f, body, 0.85f, 0.0f, 0.9f, 0.46f, 1.2f, 0.6f, 1.7f, 0.82f, 2.12f, 0.86f, 2.4f, 0.6f, 2.5f, 0.0f);
                        for (int k = 0; k < 3; k++) LatheY(I, "belly", Vector3.zero, 1.05f, 0.72f, skin, 1.0f + k * 0.2f, 0.5f + k * 0.07f, 1.04f + k * 0.2f, 0.53f + k * 0.07f, 1.12f + k * 0.2f, 0.53f + k * 0.07f, 1.16f + k * 0.2f, 0.5f + k * 0.07f);
                        PlateObj(I, 1.25f, 0.75f, 0.14f, 0.2f, new Vector3(0, 1.82f, 0.56f), new Vector3(-14, 0, 0), skin);   // 胸甲
                        Sph(I, 0.2f, 0, 1.62f, 0.66f, glowM);
                        Ring(I, 0.26f, 0.05f, new Vector3(0, 1.62f, 0.67f), body, 14).localRotation = Quaternion.Euler(90, 0, 0);
                        foreach (int s in new[] { -1, 1 })
                        {
                            LatheY(I, "hump", new Vector3(0.62f * s, 2.15f, -0.1f), 1.1f, 1.0f, skin, -0.2f, 0.42f, 0.05f, 0.44f, 0.2f, 0.32f, 0.3f, 0.0f);   // 肩峰
                            Hid(Box(I, 0.7f, 1.0f, 0.7f, 0.45f * s, 0.5f, 0, body, true));
                            TubeObj(I, new Vector3(0.42f * s, 0.95f, 0), new Vector3(0.48f * s, 0.18f, 0.04f), 0.3f, 0.22f, body);
                            PlateObj(I, 0.42f, 0.36f, 0.08f, 0.1f, new Vector3(0.46f * s, 0.55f, 0.27f), new Vector3(6, 0, 0), skin);   // 护膝
                            Box(I, 0.8f, 0.2f, 0.9f, 0.45f * s, 0.08f, 0.1f, dark);
                            CylZ(I, 0.13f, 0.6f, 0.45f * s, 2.05f, -0.62f, dark).localRotation = Quaternion.Euler(60, 0, 0);
                            Sph(I, 0.08f, 0.45f * s, 2.32f, -0.79f, glowM);
                        }
                        System.Action<Transform, int> BruteArm = (t, s) =>
                        {
                            Hid(Box(t, 0.55f, 1.5f, 0.55f, 0, -0.7f, 0, skin, true));
                            LatheY(t, "shoulder", new Vector3(0.05f * s, 0.05f, 0), 1.0f, 1.0f, body, -0.2f, 0.4f, 0.05f, 0.42f, 0.22f, 0.28f, 0.3f, 0.0f);
                            TubeObj(t, new Vector3(0, -0.1f, 0), new Vector3(0, -0.78f, 0.05f), 0.25f, 0.21f, skin);    // 上臂
                            Sph(t, 0.24f, 0, -0.8f, 0.05f, body);                                                    // 肘
                            TubeObj(t, new Vector3(0, -0.82f, 0.06f), new Vector3(0, -1.38f, 0.1f), 0.24f, 0.32f, body);   // 前臂（越往下越粗）
                            LatheY(t, "fist", new Vector3(0, -1.55f, 0.1f), 1.0f, 1.0f, skin, -0.2f, 0.0f, -0.18f, 0.3f, 0.05f, 0.34f, 0.18f, 0.28f, 0.22f, 0.0f);
                            Box(t, 0.6f, 0.08f, 0.6f, 0, -1.3f, 0.06f, glowM);
                            for (int k = 0; k < 3; k++) Sph(t, 0.07f, (k - 1) * 0.16f, -1.66f, 0.38f, bone);   // 指节钉
                        };
                        v.armL = Pivot(I, new Vector3(1.12f, 2.05f, 0), t => BruteArm(t, 1));
                        v.armR = Pivot(I, new Vector3(-1.12f, 2.05f, 0), t => BruteArm(t, -1));
                        v.head = H(Hid(Box(I, hr * 1.6f, hr * 1.6f, hr * 1.6f, 0, hy, 0.1f, body, true)));
                        LatheY(I, "head", new Vector3(0, hy - 0.05f, 0.18f), 1.1f, 1.0f, body, -0.22f, 0.0f, -0.2f, hr * 0.78f, 0.02f, hr * 0.84f, 0.15f, hr * 0.6f, 0.22f, 0.0f);
                        Box(I, 0.5f, 0.08f, 0.1f, 0, hy + 0.03f, 0.52f, eye);
                        LatheY(I, "brow", new Vector3(0, hy + 0.12f, 0.2f), 1.25f, 1.0f, skin, -0.04f, hr * 0.86f, 0.04f, hr * 0.86f, 0.08f, hr * 0.5f, 0.1f, 0.0f);
                        foreach (int s in new[] { -1, 1 }) Spike(I, 0.09f, 0.5f, new Vector3(0.32f * s, hy + 0.32f, 0.05f), new Vector3(-20, 0, -35 * s), bone);
                        break;
                    }
                case "phaser":
                    {
                        // 相位潜行者：细长的反关节双足，躯干前倾，两臂是长镰刀；头像一弯月牙，身上有一道道"相位裂缝"
                        Hid(Box(I, 0.6f, 1.1f, 0.5f, 0, 1.15f, 0, body, true));
                        LatheY(I, "torso", new Vector3(0, 0, 0.05f), 1.3f, 0.7f, body, 0.98f, 0.0f, 1.02f, 0.11f, 1.18f, 0.12f, 1.42f, 0.24f, 1.58f, 0.27f, 1.66f, 0.12f, 1.68f, 0.0f);   // 细腰宽胸
                        LatheY(I, "pelvis", Vector3.zero, 1.25f, 0.8f, skin, 0.86f, 0.0f, 0.9f, 0.15f, 1.0f, 0.18f, 1.08f, 0.14f, 1.1f, 0.0f);
                        for (int k = 0; k < 3; k++) PlateObj(I, 0.36f - k * 0.05f, 0.08f, 0.02f, 0.03f, new Vector3(0, 1.48f - k * 0.16f, 0.2f - k * 0.02f), new Vector3(10, 0, 0), skin);
                        foreach (int s in new[] { -1, 1 }) Box(I, 0.015f, 0.5f, 0.02f, 0.12f * s, 1.3f, 0.22f, glowM).localRotation = Quaternion.Euler(10, 0, 8 * s);
                        foreach (int s in new[] { -1, 1 })
                            v.legs.Add(Pivot(I, new Vector3(0.14f * s, 0.98f, 0), t =>
                            {
                                var knee = new Vector3(0.03f * s, -0.4f, 0.22f); var ankle = new Vector3(0.04f * s, -0.72f, -0.12f); var toe = new Vector3(0.04f * s, -0.96f, 0.06f);
                                TubeObj(t, Vector3.zero, knee, 0.075f, 0.055f, body); TubeObj(t, knee, ankle, 0.05f, 0.035f, skin); TubeObj(t, ankle, toe, 0.035f, 0.02f, bone);
                                Sph(t, 0.05f, knee.x, knee.y, knee.z, skin);
                            }));
                        System.Action<Transform, int> Scythe = (t, s) =>
                        {
                            var el = new Vector3(0.06f * s, -0.36f, 0.12f); var wr = new Vector3(0.04f * s, -0.62f, 0.32f);
                            TubeObj(t, Vector3.zero, el, 0.06f, 0.045f, body); TubeObj(t, el, wr, 0.045f, 0.035f, skin);
                            var bl = new KM.B(1);
                            KM.Slab(bl, 0, new[] { new Vector2(0, 0), new Vector2(0.18f, 0.06f), new Vector2(0.5f, 0.02f), new Vector2(0.78f, -0.12f), new Vector2(0.5f, -0.04f), new Vector2(0.16f, -0.05f) }, 0.018f, 0.006f, Vector3.zero, Quaternion.identity);
                            var o = KM.Obj(t, "scythe", bl, new[] { glowM }); o.localPosition = wr; o.localRotation = Quaternion.Euler(-70, 0, 0);
                        };
                        v.armL = Pivot(I, new Vector3(0.3f, 1.56f, 0.06f), t => Scythe(t, 1));
                        v.armR = Pivot(I, new Vector3(-0.3f, 1.56f, 0.06f), t => Scythe(t, -1));
                        foreach (int s in new[] { -1, 1 }) LatheY(I, "shoulder", new Vector3(0.3f * s, 1.58f, 0.06f), 1, 1, skin, -0.07f, 0.09f, 0.03f, 0.1f, 0.09f, 0.0f);
                        v.head = H(Hid(Sph(I, hr, 0, hy, 0.1f, skin, true)));
                        var hd = new KM.B(1);
                        KM.Slab(hd, 0, new[] { new Vector2(-0.16f, 0.12f), new Vector2(0.06f, 0.16f), new Vector2(0.22f, 0.02f), new Vector2(0.14f, -0.1f), new Vector2(-0.04f, -0.06f), new Vector2(0.06f, 0.04f) }, 0.16f, 0.04f, Vector3.zero, Quaternion.identity);
                        var ho = KM.Obj(I, "crescent", hd, new[] { body }); ho.localPosition = new Vector3(0, hy, 0.06f); ho.localScale = Vector3.one * 1.6f;
                        Box(I, 0.14f, 0.025f, 0.02f, 0, hy + 0.02f, 0.27f, eye);
                        break;
                    }
                case "warden":
                    {
                        // 愈合图腾：悬浮的分节图腾柱，两圈转环，顶上一颗发光晶体；底下没有腿，靠一圈光盘浮着
                        Hid(Cyl(I, 0.45f, 1.8f, 0, 1.0f, 0, body, true));
                        LatheY(I, "disc", Vector3.zero, 1, 1, glowM, 0.18f, 0.0f, 0.2f, 0.5f, 0.24f, 0.5f, 0.26f, 0.0f);
                        float[] seg = { 0.45f, 0.8f, 1.12f, 1.42f };
                        for (int k = 0; k < seg.Length; k++)
                        {
                            float r0 = 0.3f - k * 0.04f;
                            LatheY(I, "seg", Vector3.zero, 1, 1, k % 2 == 0 ? body : skin, seg[k] - 0.14f, r0 * 0.8f, seg[k] - 0.1f, r0, seg[k] + 0.1f, r0, seg[k] + 0.14f, r0 * 0.8f);
                            if (k > 0) LatheY(I, "gap", Vector3.zero, 1, 1, glowM, seg[k] - 0.2f, r0 * 0.6f, seg[k] - 0.14f, r0 * 0.6f);
                        }
                        foreach (int s in new[] { -1, 1 })
                        {
                            var arm = PlateObj(I, 0.06f, 0.5f, 0.05f, 0.02f, new Vector3(0.34f * s, 1.25f, 0), new Vector3(0, 0, 25 * s), skin);
                            Sph(I, 0.06f, 0.46f * s, 1.48f, 0, glowM);
                        }
                        for (int k = 0; k < 2; k++)
                        {
                            var rg = Ring(I, 0.55f + k * 0.15f, 0.03f, new Vector3(0, 1.0f + k * 0.5f, 0), Mats.Glow(col, 0.8f), 24);
                            rg.localRotation = Quaternion.Euler(70 + k * 30, 0, 0); v.spin.Add(rg);
                        }
                        v.head = H(Hid(Sph(I, hr, 0, hy, 0, glowM, true)));
                        var cr = Crystal(I, 0.17f, 0.5f, Mats.Glow(Color.Lerp(col, Color.white, 0.4f), 1, true, 2.5f)); cr.localPosition = new Vector3(0, hy, 0);
                        v.core = cr;
                        break;
                    }
                case "splitter":
                    {
                        // 分裂囊虫：背着一个鼓胀的半透明育囊，里面看得见三只蜷着的幼虫；打爆后它们会爬出来
                        Hid(Sph(I, 0.6f, 0, 0.8f, -0.1f, skin, true));
                        LatheZ(I, "body", new Vector3(0, 0.55f, 0.1f), 1.2f, 0.7f, body, -0.45f, 0.0f, -0.4f, 0.24f, -0.1f, 0.34f, 0.25f, 0.3f, 0.45f, 0.18f, 0.52f, 0.0f);
                        var sacM = Mats.Glow(Color.Lerp(col, GameData.Hex(0xffe0a0), 0.3f), 0.42f);
                        LatheY(I, "sac", new Vector3(0, 0, -0.12f), 1.0f, 1.1f, sacM, 0.55f, 0.0f, 0.6f, 0.4f, 0.85f, 0.58f, 1.1f, 0.55f, 1.3f, 0.36f, 1.4f, 0.0f);
                        for (int k = 0; k < 3; k++)
                        {
                            float a = k * 2.1f;
                            var emb = LatheZ(I, "larva", new Vector3(Mathf.Cos(a) * 0.22f, 0.95f + (k - 1) * 0.08f, -0.12f + Mathf.Sin(a) * 0.22f), 1, 0.8f, Mats.Glow(col, 1, true, 1.6f), -0.13f, 0.0f, -0.08f, 0.08f, 0.06f, 0.09f, 0.13f, 0.0f);
                            emb.localRotation = Quaternion.Euler(20 * k, 50 + k * 110, 30);
                        }
                        for (int k = 0; k < 4; k++) LatheY(I, "vein", new Vector3(0, 0, -0.12f), 1.0f, 1.1f, body, 0.62f + k * 0.2f, 0.44f + Mathf.Sin(k * 1.1f) * 0.1f + (k == 1 || k == 2 ? 0.12f : 0), 0.64f + k * 0.2f, 0.47f + Mathf.Sin(k * 1.1f) * 0.1f + (k == 1 || k == 2 ? 0.12f : 0), 0.66f + k * 0.2f, 0.44f + Mathf.Sin(k * 1.1f) * 0.1f + (k == 1 || k == 2 ? 0.12f : 0));
                        v.head = H(Hid(Sph(I, hr, 0, hy, 0.6f, skin, true)));
                        LatheZ(I, "head", new Vector3(0, hy - 0.05f, 0.55f), 1.2f, 0.85f, skin, -0.12f, 0.0f, -0.06f, hr * 0.9f, 0.1f, hr, 0.22f, hr * 0.6f, 0.26f, 0.0f);
                        foreach (int s in new[] { -1, 1 }) { Sph(I, 0.05f, 0.12f * s, hy + 0.04f, 0.78f, eye); Spike(I, 0.04f, 0.22f, new Vector3(0.1f * s, hy - 0.16f, 0.78f), new Vector3(75, -s * 20, 0), bone); }
                        for (int k = 0; k < 2; k++)
                            foreach (int s in new[] { -1, 1 })
                            {
                                float z = 0.3f - k * 0.45f;
                                v.legs.Add(Pivot(I, new Vector3(0.3f * s, 0.5f, z), t =>
                                {
                                    var knee = new Vector3(0.3f * s, 0.12f, 0); var foot = new Vector3(0.45f * s, -0.48f, 0);
                                    TubeObj(t, Vector3.zero, knee, 0.075f, 0.06f, body); TubeObj(t, knee, foot, 0.058f, 0.025f, skin);
                                }));
                            }
                        break;
                    }
                case "colossus":
                    {
                        Box(I, 3.6f, 2.6f, 2.4f, 0, 2.8f, 0, body, true);
                        Box(I, 3.0f, 1.4f, 0.3f, 0, 3.3f, 1.25f, skin);
                        v.core = Sph(I, 0.7f, 0, 3.0f, 1.15f, Mats.Glow(GameData.Hex(0xff8a3d), 1, true, 3.5f));
                        Ring(I, 0.95f, 0.12f, new Vector3(0, 3.0f, 1.32f), body, 20).localRotation = Quaternion.Euler(90, 0, 0);
                        // 发光裂纹
                        var crack = Mats.Glow(GameData.Hex(0xff6a1a), 1, true, 3f);
                        Box(I, 0.08f, 1.6f, 0.04f, 1.2f, 2.5f, 1.21f, crack).localRotation = Quaternion.Euler(0, 0, 20);
                        Box(I, 0.08f, 1.2f, 0.04f, -1.1f, 2.3f, 1.21f, crack).localRotation = Quaternion.Euler(0, 0, -30);
                        Box(I, 1.4f, 0.08f, 0.04f, -0.6f, 1.8f, 1.21f, crack).localRotation = Quaternion.Euler(0, 0, 8);
                        Box(I, 3.2f, 0.5f, 2.0f, 0, 4.3f, -0.1f, skin);
                        Box(I, 2.4f, 0.6f, 1.8f, 0, 1.4f, 0, body);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Box(I, 1.4f, 1.6f, 1.4f, 0.9f * s, 0.8f, 0, body, true);
                            Box(I, 1.0f, 0.7f, 0.3f, 0.9f * s, 1.0f, 0.72f, skin);
                            Box(I, 1.6f, 0.35f, 1.8f, 0.9f * s, 0.15f, 0.15f, dark);
                            // 肩炮
                            var cannon = CylZ(I, 0.3f, 1.4f, 1.45f * s, 4.75f, 0.2f, dark);
                            Sph(I, 0.22f, 1.45f * s, 4.75f, 0.92f, crack);
                            Box(I, 0.9f, 0.5f, 1.0f, 1.45f * s, 4.6f, -0.3f, body);
                            _ = cannon;
                            for (int k = 0; k < 3; k++) Box(I, 0.2f, 0.12f, 0.6f, 0.8f * s, 3.6f + k * 0.3f, -1.25f, crack);
                        }
                        v.armL = Pivot(I, new Vector3(2.4f, 4.0f, 0), t =>
                        {
                            Box(t, 1.0f, 3.0f, 1.0f, 0, -1.4f, 0, skin, true);
                            Box(t, 1.5f, 0.9f, 1.4f, 0.1f, 0.15f, 0, body).localRotation = Quaternion.Euler(0, 0, -10);
                            Box(t, 1.3f, 1.0f, 1.3f, 0, -3.0f, 0.1f, body);
                            Box(t, 0.06f, 1.4f, 0.06f, 0.52f, -1.4f, 0.5f, crack);
                        });
                        v.armR = Pivot(I, new Vector3(-2.4f, 4.0f, 0), t =>
                        {
                            Box(t, 1.0f, 3.0f, 1.0f, 0, -1.4f, 0, skin, true);
                            Box(t, 1.5f, 0.9f, 1.4f, -0.1f, 0.15f, 0, body).localRotation = Quaternion.Euler(0, 0, 10);
                            Box(t, 1.3f, 1.0f, 1.3f, 0, -3.0f, 0.1f, body);
                            Box(t, 0.06f, 1.4f, 0.06f, -0.52f, -1.4f, 0.5f, crack);
                        });
                        v.head = H(Box(I, 1.5f, 1.4f, 1.5f, 0, hy, 0, skin, true));
                        Box(I, 1.1f, 0.18f, 0.1f, 0, hy + 0.1f, 0.78f, eye);
                        Box(I, 1.7f, 0.3f, 1.6f, 0, hy + 0.8f, -0.05f, body);
                        for (int k = -2; k <= 2; k++) Spike(I, 0.12f, 0.7f + (2 - Mathf.Abs(k)) * 0.25f, new Vector3(k * 0.35f, hy + 1.2f, -0.1f), new Vector3(-10, 0, -k * 10), bone);
                        break;
                    }
                case "queen":
                    {
                        Sph(I, 1.4f, 0, 0, -0.6f, body, true).localScale = new Vector3(2.8f, 2.24f, 4.48f);
                        Box(I, 1.8f, 0.4f, 2.6f, 0, 0.95f, -0.4f, skin).localRotation = Quaternion.Euler(-6, 0, 0);
                        for (int k = 0; k < 4; k++)
                        {
                            float z = -2.2f - k * 0.75f, s = 1.9f - k * 0.32f;
                            var seg = Sph(I, s * 0.5f, 0, 0.1f - k * 0.12f, z, k == 0 ? skin : body, k == 0);
                            seg.localScale = new Vector3(s, s * 0.8f, s * 0.75f);
                            Box(I, s * 0.75f, 0.06f, 0.1f, 0, 0.1f - k * 0.12f + s * 0.38f, z, glowM);
                        }
                        Spike(I, 0.18f, 1.2f, new Vector3(0, -0.4f, -5.0f), new Vector3(-110, 0, 0), bone);
                        v.head = H(Sph(I, hr, 0, hy - 0.9f, 1.2f, skin, true));
                        Box(I, hr * 2.2f, hr * 0.6f, hr * 1.4f, 0, hy - 0.35f, 1.05f, body);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Sph(I, 0.18f, 0.35f * s, hy - 0.7f, 1.85f, eye); Sph(I, 0.11f, 0.58f * s, hy - 0.52f, 1.68f, eye);
                            Spike(I, 0.12f, 0.9f, new Vector3(0.35f * s, hy - 1.35f, 1.85f), new Vector3(75, -s * 20, 0), bone);
                            Spike(I, 0.1f, 1.0f, new Vector3(0.4f * s, hy - 0.05f, 1.0f), new Vector3(-30, 0, -s * 30), bone);
                            for (int k = 0; k < 3; k++)
                            {
                                int kk = k;
                                v.legs.Add(Pivot(I, new Vector3(0.9f * s, -0.6f, 0.4f - kk * 0.7f), t =>
                                {
                                    Box(t, 0.14f, 1.1f, 0.14f, 0.2f * s, -0.5f, 0, body).localRotation = Quaternion.Euler(0, 0, 18 * s);
                                    Spike(t, 0.07f, 0.4f, new Vector3(0.38f * s, -1.15f, 0), new Vector3(180, 0, 0), bone);
                                }));
                            }
                        }
                        var membrane = Mats.Glow(GameData.Hex(0x3dd8ff), 0.28f);
                        var vein = Mats.Glow(GameData.Hex(0x7af0ff), 1, true, 2.5f);
                        foreach (int s in new[] { 1, -1 })
                        {
                            int side = s;
                            v.wings.Add(Pivot(I, new Vector3(side * 0.6f, 0.8f, -0.4f), t =>
                            {
                                Box(t, 4f, 0.03f, 1.6f, side * 2f, 0, 0, membrane);
                                Box(t, 4f, 0.06f, 0.06f, side * 2f, 0.02f, 0.75f, vein);
                                Box(t, 3.2f, 0.05f, 0.05f, side * 1.7f, 0.02f, 0.1f, vein).localRotation = Quaternion.Euler(0, side * 12, 0);
                                Box(t, 2.6f, 0.05f, 0.05f, side * 1.4f, 0.02f, -0.5f, vein).localRotation = Quaternion.Euler(0, side * 22, 0);
                                Box(t, 3f, 0.025f, 1.1f, side * 1.6f, -0.12f, -1.0f, membrane).localRotation = Quaternion.Euler(0, side * 18, 0);
                            }));
                        }
                        break;
                    }
                case "core":
                    {
                        v.shell = Box(I, 3.0f, 3.0f, 3.0f, 0, 1.6f, 0, body, true);
                        v.shell.localRotation = Quaternion.Euler(35, 45, 0);
                        foreach (var dir in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        {
                            var pl = Box(v.shell, 1.9f, 1.9f, 0.18f, 0, 0, 0, skin);
                            pl.localPosition = dir * 1.56f; pl.localRotation = Quaternion.LookRotation(dir);
                            var ln = Box(v.shell, 1.2f, 0.07f, 0.05f, 0, 0, 0, glowM);
                            ln.localPosition = dir * 1.68f; ln.localRotation = Quaternion.LookRotation(dir);
                        }
                        v.ring1 = Ring(I, 3.0f, 0.15f, new Vector3(0, 1.6f, 0), skin, 28);
                        v.ring2 = Ring(I, 3.5f, 0.1f, new Vector3(0, 1.6f, 0), Mats.Glow(GameData.Hex(0xff3dd0)), 28);
                        for (int k = 0; k < 6; k++)
                        {
                            float a = k * Mathf.PI / 3;
                            var cr = Crystal(v.ring1, 0.25f, 1.1f, glowM);
                            cr.localPosition = new Vector3(Mathf.Cos(a) * 3.0f, 0, Mathf.Sin(a) * 3.0f);
                            cr.localRotation = Quaternion.Euler(0, 0, 90);
                        }
                        v.head = H(Sph(I, hr, 0, hy, 0, Mats.Glow(Color.white, 1, true, 4f), true));
                        Sph(I, hr * 1.3f, 0, hy, 0, Mats.Glow(GameData.Hex(0xff3dd0), 0.35f));
                        Sph(I, hr * 1.7f, 0, hy, 0, Mats.Glow(GameData.Hex(0xff3dd0), 0.12f));
                        for (int k = 0; k < 4; k++)
                        {
                            float a = k * Mathf.PI / 2 + Mathf.PI / 4;
                            var py = Box(I, 0.5f, 2.2f, 0.5f, Mathf.Cos(a) * 2.6f, 0.6f, Mathf.Sin(a) * 2.6f, body);
                            py.localRotation = Quaternion.Euler(Mathf.Sin(a) * 15, 0, -Mathf.Cos(a) * 15);
                            Box(I, 0.12f, 1.6f, 0.12f, Mathf.Cos(a) * 2.6f * 0.97f, 0.7f, Mathf.Sin(a) * 2.6f * 0.97f, glowM).localRotation = py.localRotation;
                        }
                        break;
                    }
            }
            foreach (var part in inner.GetComponentsInChildren<Collider>())
            {
                var ep = part.GetComponent<EnemyPart>();
                if (ep == null) ep = part.gameObject.AddComponent<EnemyPart>();
                ep.eid = id;
            }
            float topY = (hy + hr + 0.35f);
            if (elite)
            {
                Ring(I, 0.35f, 0.06f, new Vector3(0, hy + hr + 0.35f, 0), Mats.Glow(GameData.Hex(0xffd23d), 1, true, 3));
                v.baseScale = 1.18f;
                inner.localScale = Vector3.one * 1.18f;
                topY *= 1.18f;
            }
            // 血条（带延迟掉血条）
            if (!d.boss)
            {
                var hb = new GameObject("hb").transform; hb.SetParent(root.transform, false);
                hb.localPosition = new Vector3(0, topY, 0);
                float barW = Mathf.Max(0.8f, d.bodyR * 2);
                var bg = Mats.Glow(Color.black, 0.65f);
                Mesh(hb, MeshGen.BevelBox(barW + 0.06f, 0.14f, 0.005f, 0, 1), Vector3.zero, bg);
                var lagPivot = new GameObject("lag").transform; lagPivot.SetParent(hb, false); lagPivot.localPosition = new Vector3(-barW / 2, 0, -0.005f);
                Mesh(lagPivot, MeshGen.BevelBox(barW, 0.09f, 0.005f, 0, 1), new Vector3(barW / 2, 0, 0), Mats.Glow(Color.white, 1, true, 1.3f));
                var fillPivot = new GameObject("fill").transform; fillPivot.SetParent(hb, false); fillPivot.localPosition = new Vector3(-barW / 2, 0, -0.01f);
                Mesh(fillPivot, MeshGen.BevelBox(barW, 0.09f, 0.005f, 0, 1), new Vector3(barW / 2, 0, 0), Mats.Glow(elite ? GameData.Hex(0xffd23d) : GameData.Hex(0xff4d5a), 1, true, 1.6f));
                v.hb = hb; v.hbFill = fillPivot; v.hbLag = lagPivot; hb.gameObject.SetActive(false);
                var mk = Mesh(root.transform, MeshGen.Prism(4, 0.25f, 0.5f, 0.02f), new Vector3(0, topY + 0.75f, 0), Mats.Glow(GameData.Hex(0xff3d5a), 1, true, 3));
                mk.localRotation = Quaternion.Euler(180, 0, 0);
                v.mark = mk; mk.gameObject.SetActive(false);
            }
            return v;
        }

        // ================= 队友 =================
        // ================= 其他 =================
        public static Transform Turret()
        {
            var g = new GameObject("Turret").transform;
            var col = GameData.Hex(0x3dffb0);
            var body = MetalSurf(GameData.Hex(0x1d2235), 0.7f, 0.6f, col * 0.1f);
            var dark = MetalSurf(GameData.Hex(0x0f1118), 0.7f, 0.5f, Color.black);
            var glow = Mats.Glow(col, 1, true, 3);
            for (int k = 0; k < 3; k++)
            {
                var leg = Box(g, 0.12f, 0.9f, 0.12f, 0, 0.4f, 0, dark);
                leg.localRotation = Quaternion.Euler(0, k * 120, 32); leg.localPosition = Quaternion.Euler(0, k * 120, 0) * new Vector3(0.28f, 0.38f, 0);
            }
            Cyl(g, 0.3f, 0.2f, 0, 0.75f, 0, body);
            Cyl(g, 0.1f, 0.9f, 0, 1.2f, 0, dark);
            Cyl(g, 0.32f, 0.04f, 0, 0.86f, 0, glow);
            var head = new GameObject("head").transform; head.SetParent(g, false); head.localPosition = new Vector3(0, 1.7f, 0);
            Box(head, 0.5f, 0.32f, 0.55f, 0, 0, 0, body);
            CylZ(head, 0.04f, 0.5f, 0.1f, 0, 0.4f, dark); CylZ(head, 0.04f, 0.5f, -0.1f, 0, 0.4f, dark);
            Sph(head, 0.09f, 0, 0.04f, 0.28f, glow);
            Box(head, 0.52f, 0.04f, 0.2f, 0, 0.17f, -0.05f, glow);
            Ring(head, 0.42f, 0.04f, Vector3.zero, Mats.Glow(col, 0.6f), 16);
            Ring(g, 6f, 0.08f, new Vector3(0, 0.05f, 0), Mats.Glow(col, 0.5f), 40);
            Cyl(g, 6f, 0.02f, 0, 0.03f, 0, Mats.Glow(col, 0.06f));
            return g;
        }

        public static Transform Pickup()
        {
            var g = new GameObject("Pickup").transform;
            var col = GameData.Hex(0x3dff7a);
            var m = Mats.Glow(col, 1, true, 3);
            var w = Mats.Glow(Color.white, 1, true, 2.5f);
            Box(g, 0.5f, 0.16f, 0.16f, 0, 0, 0, m); Box(g, 0.16f, 0.5f, 0.16f, 0, 0, 0, m);
            Box(g, 0.36f, 0.08f, 0.18f, 0, 0, 0, w); Box(g, 0.08f, 0.36f, 0.18f, 0, 0, 0, w);
            Sph(g, 0.45f, 0, 0, 0, Mats.Glow(col, 0.14f));
            Ring(g, 0.5f, 0.03f, Vector3.zero, Mats.Glow(col, 0.6f), 16).localRotation = Quaternion.Euler(90, 0, 0);
            return g;
        }

        public static Transform SpawnMarker()
        {
            var g = new GameObject("SpawnMarker").transform;
            var red = GameData.Hex(0xff3d5a);
            Cyl(g, 0.9f, 0.02f, 0, 0.05f, 0, Mats.Glow(red, 0.5f));
            Ring(g, 1.1f, 0.06f, new Vector3(0, 0.06f, 0), Mats.Glow(red, 1, true, 3), 20);
            Cyl(g, 0.35f, 12f, 0, 6f, 0, Mats.Glow(red, 0.18f));
            Cyl(g, 0.12f, 12f, 0, 6f, 0, Mats.Glow(red, 0.35f));
            return g;
        }
    }
}
