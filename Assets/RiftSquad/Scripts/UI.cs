// 裂隙小队 · 界面（IMGUI）：主菜单（3D 角色预览）、房间、HUD、强化选择、暂停、结算
// 圆角面板/渐变/按钮全部用代码绘制，不依赖任何美术资源。
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        class DmgNum { public Vector3 p; public int v; public bool crit, head, burn; public float t; public float dx; }
        class HurtDir { public float a, t; }
        class FeedLine { public string text; public float t; }

        // 被 Game.cs 引用的界面状态
        public bool pauseOpen, showTab, scopeOn; public int opticOn;
        public PlayerState spectating;
        public int pickedFloor = -1;
        readonly List<DmgNum> dmgNums = new List<DmgNum>();
        readonly List<HurtDir> hurtDirs = new List<HurtDir>();
        readonly List<FeedLine> feed = new List<FeedLine>();
        string bannerText = "", bannerSub = ""; float bannerT;

        // 界面资源
        Font uiFont; bool stylesReady;
        GUIStyle sTitle, sH1, sH2, sText, sSmall, sCenter, sCenterBig, sBtn, sBtnBig, sField, sBox, sNum, sRight, sTiny, sHuge, sThumb, sSliderBg;
        Texture2D texScope, texVignette, texCircle, texGrad, texField, texFieldOn, texGlow;
        float S = 1; float VW = 1600, VH = 900; // 虚拟分辨率（高度固定 900）
        Vector2 upScroll;
        List<string> ipCache; float ipCacheT;
        float hpLag = -1, bossLag = -1, ammoPulse;
        static readonly Color CYAN = new Color(0.48f, 0.94f, 1f);

        // 角色预览
        Camera previewCam; RenderTexture previewRT; Transform previewRoot; PlayerView previewModel; int previewChar = -1;

        void InitUI()
        {
            Sfx.volume = PlayerPrefs.GetFloat("rift_vol", 0.5f);
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "PingFang SC", "Hiragino Sans GB", "Noto Sans CJK SC", "Source Han Sans SC", "WenQuanYi Micro Hei", "SimHei", "Arial Unicode MS", "Arial" }, 16);
            }
            catch { uiFont = null; }
            texScope = MakeScopeTex(512);
            texVignette = MakeVignetteTex(256);
            texCircle = MakeCircleTex(64);
            texGrad = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++) texGrad.SetPixel(0, i, new Color(1, 1, 1, i / 63f));
            texGrad.Apply();
            texField = MakeRoundTex(32, 7, new Color(0.02f, 0.03f, 0.06f, 0.92f), new Color(0.48f, 0.94f, 1f, 0.28f));
            texFieldOn = MakeRoundTex(32, 7, new Color(0.03f, 0.05f, 0.09f, 0.96f), new Color(0.48f, 0.94f, 1f, 0.85f));
            texGlow = Tex.Soft();
        }

        static Texture2D MakeScopeTex(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = n / 2f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01((d - 0.96f) * 40);
                    a = Mathf.Max(a, Mathf.Clamp01((d - 0.75f) * 2.5f) * 0.55f);
                    bool line = (Mathf.Abs(x - c) < 1.2f || Mathf.Abs(y - c) < 1.2f) && d < 0.96f && d > 0.04f;
                    bool thick = (Mathf.Abs(x - c) < 3f || Mathf.Abs(y - c) < 3f) && d < 0.96f && d > 0.5f;
                    bool tick = (Mathf.Abs(x - c) < 1.2f && Mathf.Abs((y - c) % 24) < 1.2f && d < 0.3f) || (Mathf.Abs(y - c) < 1.2f && Mathf.Abs((x - c) % 24) < 1.2f && d < 0.3f);
                    if (line || thick) a = Mathf.Max(a, 0.9f);
                    if (tick) a = Mathf.Max(a, 0.6f);
                    t.SetPixel(x, y, new Color(0, 0, 0, a));
                }
            t.Apply();
            return t;
        }
        static Texture2D MakeVignetteTex(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = n / 2f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((d - 0.55f) * 1.6f)));
                }
            t.Apply();
            return t;
        }
        static Texture2D MakeCircleTex(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = n / 2f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c + 0.5f) * (x - c + 0.5f) + (y - c + 0.5f) * (y - c + 0.5f));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(c - d)));
                }
            t.Apply();
            return t;
        }
        // 9 宫格圆角贴图（输入框用）
        static Texture2D MakeRoundTex(int n, float rad, Color fill, Color border)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float qx = Mathf.Max(Mathf.Max(rad - x - 0.5f, x + 0.5f - (n - rad)), 0);
                    float qy = Mathf.Max(Mathf.Max(rad - y - 0.5f, y + 0.5f - (n - rad)), 0);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - rad; // <0 内部
                    float inside = Mathf.Clamp01(-d + 0.5f);
                    float edge = Mathf.Clamp01(1 - Mathf.Abs(d + 1f));
                    var c = Color.Lerp(fill, border, edge * border.a / Mathf.Max(0.01f, border.a));
                    c.a = Mathf.Lerp(fill.a, border.a, edge) * inside;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        void BuildStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            if (uiFont != null) GUI.skin.font = uiFont;
            GUIStyle Lbl(int size, FontStyle fs, TextAnchor an, Color col)
            {
                var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = fs, alignment = an, wordWrap = true, richText = true, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
                s.normal.textColor = col;
                return s;
            }
            sTitle = Lbl(68, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            sHuge = Lbl(52, FontStyle.Bold, TextAnchor.MiddleRight, Color.white); sHuge.wordWrap = false;
            sH1 = Lbl(30, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            sH2 = Lbl(20, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            sText = Lbl(16, FontStyle.Normal, TextAnchor.UpperLeft, GameData.Hex(0xd8deea));
            sSmall = Lbl(13, FontStyle.Normal, TextAnchor.UpperLeft, GameData.Hex(0xa8b0c4));
            sTiny = Lbl(11, FontStyle.Bold, TextAnchor.MiddleCenter, GameData.Hex(0xa8b0c4)); sTiny.wordWrap = false;
            sCenter = Lbl(18, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            sCenterBig = Lbl(40, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            sNum = Lbl(18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white); sNum.wordWrap = false;
            sRight = Lbl(15, FontStyle.Normal, TextAnchor.MiddleRight, Color.white); sRight.wordWrap = false;
            sBtn = Lbl(18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white); sBtn.wordWrap = false;
            sBtnBig = Lbl(22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white); sBtnBig.wordWrap = false;
            sField = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleLeft, border = new RectOffset(10, 10, 10, 10), padding = new RectOffset(12, 12, 4, 4) };
            sField.normal.background = texField; sField.hover.background = texField; sField.focused.background = texFieldOn; sField.active.background = texFieldOn;
            sField.normal.textColor = sField.focused.textColor = sField.hover.textColor = Color.white;
            sBox = new GUIStyle(GUI.skin.box);
            sThumb = new GUIStyle { fixedWidth = 18, fixedHeight = 18 };
            sSliderBg = new GUIStyle { fixedHeight = 18 };
            if (uiFont != null)
                foreach (var s in new[] { sTitle, sHuge, sH1, sH2, sText, sSmall, sTiny, sCenter, sCenterBig, sNum, sRight, sBtn, sBtnBig, sField, sBox }) s.font = uiFont;
        }

        // ================= 绘制工具 =================
        void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }
        void RR(Rect r, Color c, float rad = 8) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, rad); }
        void RRB(Rect r, Color c, float w = 1, float rad = 8) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, w, rad); }
        // 竖向渐变（top → bottom）
        void Grad(Rect r, Color top, Color bottom, float rad = 8)
        {
            RR(r, bottom, rad);
            GUI.DrawTexture(r, texGrad, ScaleMode.StretchToFill, true, 0, top, 0, rad);
        }
        void GlowAt(Vector2 c, float size, Color col)
        {
            var o = GUI.color; GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - size / 2, c.y - size / 2, size, size), texGlow);
            GUI.color = o;
        }
        void Frame(Rect r, Color c, float w = 2) { RRB(r, c, w, 8); }
        void Panel(Rect r, float alpha = 0.82f, Color? accent = null)
        {
            var a = accent ?? CYAN;
            Grad(r, new Color(0.07f, 0.09f, 0.15f, alpha), new Color(0.02f, 0.025f, 0.05f, alpha), 10);
            RRB(r, new Color(a.r, a.g, a.b, 0.22f), 1, 10);
            Fill(new Rect(r.x + 12, r.y, r.width - 24, 1), new Color(a.r, a.g, a.b, 0.35f));
        }
        void Bar(Rect r, float k, Color c, Color bg, float rad = 3)
        {
            RR(r, bg, rad);
            k = Mathf.Clamp01(k);
            if (k > 0.001f)
            {
                var fr = new Rect(r.x, r.y, Mathf.Max(r.height, r.width * k), r.height);
                Grad(fr, Color.Lerp(c, Color.white, 0.25f), c, rad);
            }
        }
        void Label(Rect r, string text, GUIStyle st, Color? col = null, bool shadow = false)
        {
            if (shadow)
            {
                var sc = st.normal.textColor; st.normal.textColor = new Color(0, 0, 0, 0.75f * (col.HasValue ? col.Value.a : 1));
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), StripColor(text), st);
                st.normal.textColor = sc;
            }
            if (col.HasValue) { var o = st.normal.textColor; st.normal.textColor = col.Value; GUI.Label(r, text, st); st.normal.textColor = o; }
            else GUI.Label(r, text, st);
        }
        // 描边文字
        void Outline(Rect r, string text, GUIStyle st, Color col, Color outline, float w = 1.5f)
        {
            var o = st.normal.textColor; st.normal.textColor = outline;
            string plain = StripColor(text);
            GUI.Label(new Rect(r.x - w, r.y, r.width, r.height), plain, st); GUI.Label(new Rect(r.x + w, r.y, r.width, r.height), plain, st);
            GUI.Label(new Rect(r.x, r.y - w, r.width, r.height), plain, st); GUI.Label(new Rect(r.x, r.y + w, r.width, r.height), plain, st);
            st.normal.textColor = col; GUI.Label(r, text, st); st.normal.textColor = o;
        }
        static string StripColor(string s) { return System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", ""); }
        static string Hx(Color c) { return ColorUtility.ToHtmlStringRGB(c); }
        static Color A(Color c, float a) { c.a = a; return c; }

        // 流派进度：已解锁的加成 + 下一档
        static string TagProgress(string tag, int n)
        {
            var tb = GameData.FindTagBonus(tag);
            string col = tb != null && tb.owner >= 0 ? Hx(GameData.Chars[tb.owner].color) : TagColor(tag);
            string line = "<color=#" + col + "><b>" + tag + "流 ×" + n + "</b></color>";
            if (tb == null) return line;
            for (int k = 0; k < tb.at.Length; k++)
            {
                if (n >= tb.at[k]) line += "　<color=#3dffb0>✓" + tb.desc[k] + "</color>";
                else { line += "　<color=#8890a4>(" + tb.at[k] + " 张：" + tb.desc[k] + ")</color>"; break; }
            }
            return line;
        }
        static string TagColor(string tag)
        {
            switch (tag)
            {
                case "火力": return "ff8a3d"; case "攻速": return "ffd23d"; case "元素": return "7af0ff"; case "坦克": return "8a9cff";
                case "回血": return "3dff7a"; case "吸血": return "ff4d6a"; case "机动": return "d8deea"; case "团队": return "ffb23d"; default: return "c46bff";
            }
        }

        // 按钮：圆角底 + 悬停高亮边 + 底部光条
        bool Btn(Rect r, string text, bool big = false, bool primary = false, Color? accent = null)
        {
            var a = accent ?? CYAN;
            bool hover = r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            var rr = down ? new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2) : r;
            if (primary)
            {
                Grad(rr, Color.Lerp(a, Color.white, hover ? 0.25f : 0.05f) * new Color(1, 1, 1, 0.95f), Color.Lerp(a, Color.black, hover ? 0.25f : 0.45f) * new Color(1, 1, 1, 0.95f), 9);
                if (hover) GlowAt(rr.center, rr.width * 1.2f, A(a, 0.25f));
            }
            else
            {
                Grad(rr, hover ? new Color(0.16f, 0.2f, 0.3f, 0.96f) : new Color(0.1f, 0.12f, 0.19f, 0.92f), hover ? new Color(0.08f, 0.1f, 0.16f, 0.96f) : new Color(0.04f, 0.05f, 0.09f, 0.92f), 9);
            }
            RRB(rr, A(a, hover ? 0.95f : primary ? 0.6f : 0.3f), hover ? 2 : 1, 9);
            if (hover && !primary) Fill(new Rect(rr.x + 14, rr.yMax - 3, rr.width - 28, 2), a);
            Label(rr, text, big ? sBtnBig : sBtn, primary ? Color.white : hover ? Color.white : GameData.Hex(0xc8d2e4), primary);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        float Slider(Rect r, float v, float min, float max, Color c)
        {
            float k = Mathf.InverseLerp(min, max, v);
            var track = new Rect(r.x, r.y + r.height / 2 - 3, r.width, 6);
            RR(track, new Color(1, 1, 1, 0.1f), 3);
            RR(new Rect(track.x, track.y, track.width * k, 6), c, 3);
            var hc = new Vector2(track.x + track.width * k, track.center.y);
            GlowAt(hc, 34, A(c, 0.35f));
            RR(new Rect(hc.x - 8, hc.y - 8, 16, 16), Color.white, 8);
            return GUI.HorizontalSlider(r, v, min, max, sSliderBg, sThumb);
        }

        // ================= 事件接口 =================
        void AddDmgNumber(Vector3 p, int v, bool crit, bool head, bool burn)
        {
            dmgNums.Add(new DmgNum { p = p + Vector3.up * 0.4f, v = v, crit = crit, head = head, burn = burn, t = 0, dx = Random.Range(-0.5f, 0.5f) });
            if (dmgNums.Count > 60) dmgNums.RemoveAt(0);
        }
        void AddHurtDir(float x, float z)
        {
            if (Mathf.Abs(x - pos.x) < 0.01f && Mathf.Abs(z - pos.z) < 0.01f) return;
            hurtDirs.Add(new HurtDir { a = Mathf.Atan2(x - pos.x, z - pos.z), t = 1.2f });
            if (hurtDirs.Count > 8) hurtDirs.RemoveAt(0);
        }
        void ShowBanner(string text, string sub) { bannerText = text ?? ""; bannerSub = sub ?? ""; bannerT = 3f; }
        void AddFeed(string text)
        {
            feed.Add(new FeedLine { text = text ?? "", t = 6 });
            if (feed.Count > 6) feed.RemoveAt(0);
        }

        public void PickUpgrade(int i)
        {
            if (latest == null || latest.ph != Phase.Upgrade || me == null || me.offers == null) return;
            if (pickedFloor == latest.fl || i < 0 || i >= me.offers.Count) return;
            pickedFloor = latest.fl;
            Send(new ClientMsg { t = Msg.Pick, i = i });
            Sfx.Play("pickup");
        }

        // ================= 主绘制 =================
        void OnGUI()
        {
            if (labActive) return;
            BuildStyles();
            S = UnityEngine.Screen.height / 900f;
            if (S <= 0.01f) S = 1;
            VH = 900; VW = UnityEngine.Screen.width / S;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(S, S, 1));
            float dt = Time.unscaledDeltaTime;
            bool wantPreview = (screen == UiScreen.Menu && (newRelease == null || updateDismissed)) || (screen == UiScreen.InGame && latest != null && latest.ph == Phase.Lobby);   // 更新弹窗时不画 3D 预览，免得盖住弹窗
            if (Event.current.type == EventType.Repaint) { UpdatePreview(wantPreview); UpdateShopPreview(screen == UiScreen.Shop); }
            if (bindFlash > 0 && screen != UiScreen.InGame) bindFlash -= Time.unscaledDeltaTime * 0.5f;

            bool updModal = screen == UiScreen.Menu && newRelease != null && !updateDismissed;
            if (updModal) GUI.enabled = false;   // 更新弹窗打开时，下面的主菜单按钮不响应
            switch (screen)
            {
                case UiScreen.Menu: DrawMenu(); break;
                case UiScreen.Help: DrawHelp(); break;
                case UiScreen.Connecting: DrawConnecting(); break;
                case UiScreen.InGame: DrawInGame(dt); break;
                case UiScreen.Shop: DrawShop(); break;
                case UiScreen.Settings: DrawSettings(false); break;
            }
            GUI.enabled = true;
            if (screen == UiScreen.Menu) DrawVersionAndUpdate();
            DrawCheat();
        }

        // ---------------- 3D 角色预览 ----------------
        void UpdatePreview(bool on)
        {
            if (!on)
            {
                if (previewCam != null && previewCam.enabled) previewCam.enabled = false;
                return;
            }
            if (previewCam == null)
            {
                previewRoot = new GameObject("CharPreview").transform;
                previewRoot.position = new Vector3(2000, 300, 2000);
                DontDestroyOnLoad(previewRoot.gameObject);
                var cg = new GameObject("PreviewCam"); cg.transform.SetParent(previewRoot, false);
                previewCam = cg.AddComponent<Camera>();
                previewCam.clearFlags = CameraClearFlags.SolidColor; previewCam.backgroundColor = new Color(0, 0, 0, 0);
                previewCam.fieldOfView = 26; previewCam.nearClipPlane = 0.1f; previewCam.farClipPlane = 30;
                previewCam.allowHDR = false; previewCam.allowMSAA = true;
                cg.transform.localPosition = new Vector3(0, 1.45f, 7.4f); cg.transform.localRotation = Quaternion.Euler(7, 180, 0);
                previewRT = new RenderTexture(720, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                previewCam.targetTexture = previewRT;
                // 灯光：主光 + 两侧轮廓光
                AddPreviewLight(new Vector3(1.8f, 2.8f, 3.5f), Color.white, 3.6f, 14);
                AddPreviewLight(new Vector3(-2.6f, 2.2f, -1.5f), CYAN, 3.5f, 9);
                AddPreviewLight(new Vector3(2.6f, 1.2f, -2f), GameData.Hex(0xff3d8b), 3f, 9);
                // 底座
                var ped = new GameObject("pedestal").transform; ped.SetParent(previewRoot, false);
                Models.Mesh(ped, MeshGen.Prism(32, 1.0f, 0.18f), new Vector3(0, -0.09f, 0), Mats.Lit(GameData.Hex(0x15171f), Color.black, 0, 0.7f, 0.7f));
                Models.Ring(ped, 1.02f, 0.03f, new Vector3(0, 0.0f, 0), Mats.Glow(CYAN * 0.6f, 1, false, 1f), 40);
                Models.Ring(ped, 0.8f, 0.02f, new Vector3(0, 0.005f, 0), Mats.Glow(CYAN * 0.5f, 1, false, 1f), 32);
            }
            previewCam.enabled = true;
            int want = me != null && latest != null && latest.ph == Phase.Lobby ? me.c : selChar;
            if (want != previewChar || previewModel == null)
            {
                if (previewModel != null) Destroy(previewModel.gameObject);
                previewModel = Models.HDAvailable(want) ? Models.PlayerShowcase(want, "preview") : Models.Player(want, "preview");
                previewModel.transform.SetParent(previewRoot, false);
                previewModel.transform.localPosition = Vector3.zero;
                previewChar = want;
                foreach (var r in previewRoot.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float t = Time.unscaledTime;
            previewModel.inner.localRotation = Quaternion.Euler(0, 28 + Mathf.Sin(t * 0.45f) * 38, 0);
            previewModel.head.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f) * 4, 0, 0);
            float br = Mathf.Sin(t * 2f) * 0.01f;
            previewModel.inner.localPosition = new Vector3(0, br, 0);
            Models.AnimatePlayer(previewModel, 1.5f, Time.unscaledDeltaTime, t);
        }
        void AddPreviewLight(Vector3 p, Color c, float i, float range)
        {
            var l = new GameObject("pl").AddComponent<Light>(); l.transform.SetParent(previewRoot, false); l.transform.localPosition = p;
            l.type = LightType.Point; l.color = c; l.intensity = i; l.range = range; l.shadows = LightShadows.None;
        }
        void DrawPreview(Rect r, Color accent)
        {
            if (previewRT == null) return;
            GlowAt(new Vector2(r.center.x, r.yMax - r.height * 0.12f), r.width * 1.1f, A(accent, 0.25f));
            GUI.DrawTexture(r, previewRT, ScaleMode.ScaleToFit, true);
        }

        // ---------------- 主菜单 ----------------
        void DrawMenu()
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.01f, 0.03f, 0.25f), new Color(0.01f, 0.01f, 0.03f, 0.8f), 0);
            var c = GameData.Chars[selChar];
            // 标题
            float lx = 60;
            for (int i = 0; i < 3; i++) Label(new Rect(lx + (i - 1) * 2, 34, 600, 80), "裂隙小队", sTitle, A(c.color, 0.25f));
            Label(new Rect(lx, 34, 600, 80), "裂隙小队", sTitle, Color.white, true);
            Fill(new Rect(lx + 2, 116, 90, 3), c.color);
            Label(new Rect(lx, 124, 700, 26), "RIFT SQUAD  ·  第一人称 · 1–4 人联机 · 肉鸽射击", sText, GameData.Hex(0xa8b0c4));

            // 3D 预览（中左）
            var pr = new Rect(lx + 280, 120, 520, 650);
            DrawPreview(pr, c.color);

            // 角色详情（右）
            var dr = new Rect(VW - 560, 60, 500, 420);
            DrawCharDetail(dr, c);

            // 角色选择条（底部）
            int n = GameData.Chars.Length;
            float tw = 150, th = 70, gap = 12;
            float x0 = lx;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (tw + gap), VH - 110, tw, th);
                int ci = i;
                if (CharTile(r, GameData.Chars[i], selChar == i)) { selChar = ci; PlayerPrefs.SetInt("rift_char", ci); Sfx.Play("reloadDone", 0.6f); }
            }
            Label(new Rect(x0, VH - 140, 400, 24), "选择角色", sSmall, GameData.Hex(0x8890a4));

            // 开始面板（右下）
            var pp = new Rect(VW - 560, 492, 500, 356);
            Panel(pp, 0.85f, c.color);
            float y = pp.y + 18;
            Label(new Rect(pp.x + 22, y + 6, 80, 30), "昵称", sH2);
            playerName = GUI.TextField(new Rect(pp.x + 92, y, 240, 40), playerName, 12, sField);
            Label(new Rect(pp.x + 344, y + 10, 150, 24), "不填则随机", sSmall);
            y += 56;
            if (Btn(new Rect(pp.x + 22, y, 456, 58), "单人开始", true, true, c.color)) StartSolo();
            y += 70;
            if (Btn(new Rect(pp.x + 22, y, 260, 46), "创建房间（合作）")) StartHost();
            if (Btn(new Rect(pp.x + 292, y, 186, 46), "PVP 对战房间", false, true, GameData.Hex(0xff5a3d))) { StartHost(); if (host != null) Send(new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.Team, i = 0 }); }
            y += 58;
            joinCode = GUI.TextField(new Rect(pp.x + 22, y, 300, 44), joinCode, 12, sField);
            if (string.IsNullOrEmpty(joinCode)) Label(new Rect(pp.x + 36, y + 12, 280, 24), "房间码（房主创建房间后会显示）", sSmall, GameData.Hex(0x5a6278));
            if (Btn(new Rect(pp.x + 334, y, 144, 44), "房间码加入", false, true, CYAN)) StartJoinCode();
            y += 54;
            joinIp = GUI.TextField(new Rect(pp.x + 22, y, 300, 40), joinIp, 64, sField);
            if (string.IsNullOrEmpty(joinIp)) Label(new Rect(pp.x + 36, y + 10, 280, 24), "或填主机 IP（局域网），例如 192.168.1.23", sSmall, GameData.Hex(0x5a6278));
            if (Btn(new Rect(pp.x + 334, y, 144, 40), "IP 加入")) StartJoin();
            y += 54;
            if (Btn(new Rect(pp.x + 22, y, 108, 38), "商店", false, true, GOLD)) { screen = UiScreen.Shop; shopSel = Save.D.knife; shopSkin = -1; }
            if (Btn(new Rect(pp.x + 138, y, 108, 38), "设置")) screen = UiScreen.Settings;
            if (Btn(new Rect(pp.x + 254, y, 108, 38), "操作说明")) screen = UiScreen.Help;
            if (Btn(new Rect(pp.x + 370, y, 108, 38), "退出")) Application.Quit();
            Coins(new Rect(VW - 760, 64, 180, 40));
            Save.Load();
            Label(new Rect(VW - 760, 108, 190, 22), "近战：" + Knives.All[Save.D.knife].name + " · " + Knives.Skins[Save.Skin(Save.D.knife)].name, sSmall, GameData.Hex(0xa8b0c4));

            if (!string.IsNullOrEmpty(menuMsg))
            {
                var mr = new Rect(VW / 2 - 400, VH - 190, 800, 40);
                RR(mr, new Color(0.3f, 0.15f, 0.02f, 0.85f), 8);
                Label(mr, menuMsg, sCenter, GameData.Hex(0xffc66a));
            }
        }

        // 房主：大字显示房间码 + 复制按钮
        void DrawRoomCode(Rect r)
        {
            var code = RoomCodeText();
            if (code == null)
            {
                var err = host != null && host.relay != null ? host.relay.error : null;
                Label(new Rect(r.x, r.y + 4, r.width, 26), "<color=#ffb060>房间码不可用：" + (err ?? "联机服务未启用") + "</color>", sSmall);
                return;
            }
            if (code == "") { Label(new Rect(r.x, r.y + 4, r.width, 26), "你是房主 · 正在获取房间码 …", sText); return; }
            Label(new Rect(r.x, r.y, 170, r.height), "你是房主 · 房间码", sText);
            Label(new Rect(r.x + 170, r.y - 4, 200, r.height + 6), "<b><color=#7af0ff>" + code + "</color></b>", sH1);
            if (Btn(new Rect(r.x + 370, r.y, 110, r.height), "复制")) { GUIUtility.systemCopyBuffer = code; Sfx.Play("reloadDone", 0.5f); copiedT = 1.5f; }
            if (copiedT > 0) { copiedT -= Time.unscaledDeltaTime; Label(new Rect(r.x + 490, r.y + 6, 200, 24), "已复制，发给朋友吧", sSmall, GameData.Hex(0x3dffb0)); }
        }
        float copiedT;

        bool CharTile(Rect r, CharDef c, bool sel)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (sel) GlowAt(r.center, r.width * 1.5f, A(c.color, 0.25f));
            Grad(r, sel ? A(Color.Lerp(c.color, Color.black, 0.55f), 0.95f) : new Color(0.08f, 0.1f, 0.16f, hover ? 0.95f : 0.85f), new Color(0.02f, 0.03f, 0.05f, 0.92f), 10);
            RRB(r, A(c.color, sel ? 1 : hover ? 0.7f : 0.3f), sel ? 2 : 1, 10);
            Fill(new Rect(r.x + 10, r.y + 10, 4, r.height - 20), c.color);
            Label(new Rect(r.x + 22, r.y + 10, r.width - 28, 28), c.name, sH2, sel ? Color.white : GameData.Hex(0xd8deea));
            Label(new Rect(r.x + 22, r.y + 38, r.width - 28, 22), c.title, sSmall, A(c.color, 0.9f));
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void StatRow(float x, float y, float w, string name, float k, string val, Color c)
        {
            Label(new Rect(x, y, 70, 20), name, sSmall);
            Bar(new Rect(x + 60, y + 7, w - 130, 6), k, c, new Color(1, 1, 1, 0.08f));
            Label(new Rect(x + w - 64, y - 1, 64, 20), val, sRight, GameData.Hex(0xd8deea));
        }

        void DrawCharDetail(Rect r, CharDef c)
        {
            Panel(r, 0.85f, c.color);
            float x = r.x + 24, w = r.width - 48, y = r.y + 18;
            Label(new Rect(x, y, w, 40), c.name, sH1, c.color, true); y += 42;
            Label(new Rect(x, y, w, 22), c.title, sText, GameData.Hex(0xa8b0c4)); y += 26;
            Label(new Rect(x, y, w, 44), c.blurb, sText); y += 50;
            StatRow(x, y, w, "生命", c.hp / 160f, c.hp.ToString("0"), GameData.Hex(0x3dffb0)); y += 22;
            StatRow(x, y, w, "速度", (c.speed - 6) / 2.5f, c.speed.ToString("0.0"), GameData.Hex(0x7af0ff)); y += 22;
            StatRow(x, y, w, "减伤", c.armor / 0.3f, Mathf.RoundToInt(c.armor * 100) + "%", GameData.Hex(0x8a9cff)); y += 30;
            Fill(new Rect(x, y, w, 1), new Color(1, 1, 1, 0.08f)); y += 10;
            Label(new Rect(x, y, w, 22), "<b>武器</b>  " + c.gun.name, sText); y += 24;
            Label(new Rect(x, y, w, 20), "伤害 " + c.gun.dmg + (c.gun.pellets > 1 ? "×" + c.gun.pellets : "") + "　射速 " + c.gun.rate + "/s　弹匣 " + c.gun.mag + "　换弹 " + c.gun.reload + "s", sSmall); y += 30;
            var sk = new Rect(x, y, w, 76);
            RR(sk, A(c.color, 0.1f), 8); RRB(sk, A(c.color, 0.35f), 1, 8);
            RR(new Rect(sk.x + 10, sk.y + 10, 30, 30), c.color, 6);
            Label(new Rect(sk.x + 10, sk.y + 10, 30, 30), "<b>Q</b>", sCenter, Color.black);
            Label(new Rect(sk.x + 50, sk.y + 8, w - 60, 24), "<b>" + c.skillName + "</b>  <color=#a8b0c4>冷却 " + c.skillCd + "s</color>", sText, c.color);
            Label(new Rect(sk.x + 50, sk.y + 32, w - 60, 44), c.skillDesc, sSmall);
            y += 86;
            Label(new Rect(x, y, w, 20), "<b>被动 · " + c.passiveName + "</b>", sText); y += 22;
            Label(new Rect(x, y, w, 44), c.passiveDesc, sSmall);
        }

        // 房间里用的小角色卡
        void DrawCharCard(Rect r, CharDef c, bool sel, System.Action onPick)
        {
            if (CharTile(r, c, sel)) onPick();
        }

        void DrawHelp()
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.02f, 0.04f, 0.7f), new Color(0.01f, 0.02f, 0.04f, 0.92f), 0);
            var r = new Rect(VW / 2 - 460, 50, 920, 790);
            Panel(r, 0.95f);
            Label(new Rect(r.x + 32, r.y + 22, 800, 40), "操作说明", sH1);
            string[,] keys = { { Binds.Name(Act.Forward) + Binds.Name(Act.Left) + Binds.Name(Act.Back) + Binds.Name(Act.Right), "移动" }, { "鼠标", "视角" }, { Binds.Name(Act.Fire), "射击 / 刀轻击" }, { Binds.Name(Act.Aim), "瞄准 / 刀重击" }, { Binds.Name(Act.Jump), "跳跃（可二段跳强化）" }, { Binds.Name(Act.Dash), "冲刺" }, { Binds.Name(Act.Reload), "换弹" }, { Binds.Name(Act.Skill), "角色技能" }, { Binds.Name(Act.Slot1) + " / " + Binds.Name(Act.Slot2) + " · 滚轮", "切换 主武器 / 近战刀（" + Binds.Name(Act.Slot3) + " 为预留空槽）" }, { Binds.Name(Act.Inspect), "检视武器（附近有倒地队友时按住为救援）" }, { Binds.Name(Act.Score), "队伍与已获得强化" }, { "1–4", "强化界面快速选择" } };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                float kx = r.x + 32 + (i % 2) * 430, ky = r.y + 80 + (i / 2) * 40;
                var kr = new Rect(kx, ky, 96, 30);
                RR(kr, new Color(1, 1, 1, 0.08f), 6); RRB(kr, A(CYAN, 0.4f), 1, 6);
                Label(kr, "<b>" + keys[i, 0] + "</b>", sCenter, CYAN);
                Label(new Rect(kx + 110, ky + 5, 300, 24), keys[i, 1], sText);
            }
            string t =
                "<b>流程</b>：共 15 层，每层若干波敌人。清完一层后每个人从 3 张强化卡中选 1 张（稀有度：普通 / 稀有 / 史诗 / 传说）。第 5、10、15 层是首领战。\n\n" +
                "<b>倒地与复活</b>：生命归零会倒地 30 秒，队友靠近按住 F 可救起；时间耗尽则阵亡，下一层自动复活。所有人都倒下或阵亡即失败。单人模式没有队友，请善用强化里的「第二条命」类效果。\n\n" +
                "<b>联机</b>：一人点「创建房间」当房主，房间里会显示一个<b>房间码</b>，把它发给朋友，朋友在主菜单的「房间码」框里输入后点「房间码加入」即可，不需要端口转发。也可以用 IP 直连：其余人在「主机 IP」里填房主的 IP 后加入。同一局域网直接填房主显示的 IP；不在同一网络时，需要房主做端口转发（TCP 7777），或大家一起用 ZeroTier / Radmin VPN 等虚拟局域网工具。第一次创建房间时 Windows 防火墙可能会弹窗，请点「允许」。\n\n" +
                "<b>小技巧</b>：爆头伤害更高；精英敌人（金色）掉落更好；剩余 3 个以内的敌人会显示红色标记。";
            Label(new Rect(r.x + 32, r.y + 330, r.width - 64, 380), t, sText);
            if (Btn(new Rect(r.center.x - 110, r.yMax - 72, 220, 50), "返回", true)) screen = UiScreen.Menu;
        }

        void DrawConnecting()
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.02f, 0.04f, 0.4f), new Color(0.01f, 0.02f, 0.04f, 0.85f), 0);
            var r = new Rect(VW / 2 - 300, VH / 2 - 100, 600, 200);
            Panel(r, 0.95f);
            float t = Time.unscaledTime;
            for (int i = 0; i < 3; i++)
            {
                float a = 0.3f + 0.7f * Mathf.Clamp01(Mathf.Sin(t * 5 - i * 0.8f));
                RR(new Rect(r.center.x - 30 + i * 22, r.y + 36, 14, 14), A(CYAN, a), 7);
            }
            Label(new Rect(r.x, r.y + 64, r.width, 40), menuMsg ?? "正在连接", sCenter);
            if (Btn(new Rect(r.x + 200, r.y + 124, 200, 46), "取消")) ToMenu("");
        }

        // ---------------- 游戏内 ----------------
        void DrawInGame(float dt)
        {
            if (latest == null)
            {
                Label(new Rect(0, VH / 2 - 20, VW, 40), "正在进入…", sCenter);
                return;
            }
            var ph = latest.ph;
            if (ph == Phase.Lobby) { if (Pvp) DrawPvpLobby(); else DrawLobby(); return; }
            if (Pvp) { DrawPvpInGame(dt); return; }

            DrawWorldOverlays(dt);
            DrawHud(dt);

            if (ph == Phase.Upgrade) DrawUpgrade();
            else if (ph == Phase.GameOver || ph == Phase.Victory) DrawResult(ph == Phase.Victory);
            else if (pauseOpen && settingsOpen) DrawSettings(true);
            else if (pauseOpen) DrawPause();
            else if (!locked && (ph == Phase.Playing || ph == Phase.Clear))
            {
                Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.4f));
                var r = new Rect(VW / 2 - 220, VH / 2 + 50, 440, 50);
                RR(r, new Color(0.03f, 0.05f, 0.09f, 0.9f), 10); RRB(r, A(CYAN, 0.5f), 1, 10);
                Label(r, "点击屏幕回到战斗（Esc 打开菜单）", sCenter);
                if (GUI.Button(new Rect(0, 0, VW, VH), GUIContent.none, GUIStyle.none)) Lock();
            }
            if (showTab && !pauseOpen) DrawTab();
        }

        void DrawLobby()
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.01f, 0.03f, 0.3f), new Color(0.01f, 0.01f, 0.03f, 0.85f), 0);
            float lx = 60;
            bool amHost = latest.host == myId;
            int myC = me != null ? me.c : selChar;
            var c = GameData.Chars[myC];
            Label(new Rect(lx, 30, 600, 60), solo ? "准备中" : "房间", sCenterBig, Color.white, true);
            sCenterBig.alignment = TextAnchor.MiddleCenter;

            // 连接信息
            var info = new Rect(lx, 100, 760, 74);
            Panel(info);
            if (host != null && host.Online)
            {
                if (ipCache == null || Time.unscaledTime - ipCacheT > 10) { ipCache = HostSession.LocalIPs(); ipCacheT = Time.unscaledTime; }
                var ips = ipCache;
                string ipText = ips.Count > 0 ? string.Join("  /  ", ips.ToArray()) : "（未能获取，请在系统网络设置中查看本机 IP）";
                DrawRoomCode(new Rect(info.x + 20, info.y + 6, info.width - 40, 34));
                Label(new Rect(info.x + 20, info.y + 44, info.width - 40, 26), "同一局域网也可以填 IP：<color=#7af0ff>" + ipText + "</color>（端口 " + HostSession.Port + "）", sSmall);
            }
            else Label(new Rect(info.x + 20, info.y + 24, info.width - 40, 30), "已连接到房主，等待开始。可以在下面切换角色。", sText);

            // 队员
            var pl = new Rect(lx, 190, 760, 66 + 4 * 0);
            Label(new Rect(lx, 190, 400, 30), "队员（" + latest.players.Count + "/4）", sH2);
            for (int i = 0; i < latest.players.Count; i++)
            {
                var p = latest.players[i]; var pc = GameData.Chars[p.c];
                var r = new Rect(lx + i * 190, 224, 180, 84);
                Grad(r, A(Color.Lerp(pc.color, Color.black, 0.6f), 0.9f), new Color(0.02f, 0.03f, 0.05f, 0.9f), 10);
                RRB(r, A(pc.color, p.id == myId ? 1 : 0.4f), p.id == myId ? 2 : 1, 10);
                Label(new Rect(r.x + 14, r.y + 10, r.width - 20, 26), p.n, sH2);
                Label(new Rect(r.x + 14, r.y + 38, r.width - 20, 22), "<color=#" + Hx(pc.color) + ">" + pc.name + "</color> · " + pc.title, sSmall);
                string tag = (p.id == latest.host ? "<color=#ffd23d>房主</color> " : "") + (p.id == myId ? "<color=#7af0ff>你</color>" : "");
                Label(new Rect(r.x + 14, r.y + 60, r.width - 20, 20), tag, sSmall);
            }
            _ = pl;

            // 角色选择
            int n = GameData.Chars.Length;
            float tw = 150, th = 70, gap = 12;
            Label(new Rect(lx, 330, 400, 24), "切换角色", sSmall, GameData.Hex(0x8890a4));
            for (int i = 0; i < n; i++)
            {
                int ci = i;
                DrawCharCard(new Rect(lx + (i % 5) * (tw + gap), 358, tw, th), GameData.Chars[i], myC == i, () =>
                {
                    selChar = ci; PlayerPrefs.SetInt("rift_char", ci);
                    Send(new ClientMsg { t = Msg.Char, c = ci });
                });
            }
            DrawCharDetail(new Rect(lx, 446, 500, 440), c);
            DrawPreview(new Rect(VW - 640, 80, 520, 650), c.color);

            float by = VH - 150;
            float bx = VW - 380;
            if (amHost) { if (Btn(new Rect(bx - 40, by, 360, 62), "开始游戏", true, true, c.color)) Send(new ClientMsg { t = Msg.Start }); }
            if (amHost && !solo && Btn(new Rect(bx - 40, by - 56, 360, 44), "改为 PVP 对战", false, false, GameData.Hex(0xff5a3d))) Send(new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.Team, i = 0 });
            else Label(new Rect(bx - 40, by, 360, 62), "等待房主开始游戏…", sCenter, GameData.Hex(0xa8b0c4));
            if (Btn(new Rect(bx + 40, by + 76, 200, 44), "离开房间")) ToMenu("");
        }

        void DrawWorldOverlays(float dt)
        {
            // 伤害数字：弹出放大 → 回落 → 上飘淡出
            for (int i = dmgNums.Count - 1; i >= 0; i--)
            {
                var d = dmgNums[i]; d.t += dt;
                if (d.t > 0.95f) { dmgNums.RemoveAt(i); continue; }
                float rise = d.t * 1.2f - d.t * d.t * 0.4f;
                var wp = d.p + new Vector3(d.dx * d.t, rise, 0);
                var sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0) continue;
                float x = sp.x / S, y = (UnityEngine.Screen.height - sp.y) / S;
                float a = 1 - Mathf.Clamp01((d.t - 0.6f) / 0.35f);
                bool big = d.head || d.crit;
                Color col = d.burn ? GameData.Hex(0xff8a3d) : d.head ? GameData.Hex(0xff4d4d) : d.crit ? GameData.Hex(0xffd23d) : Color.white;
                col.a = a;
                float pop = d.t < 0.08f ? Mathf.Lerp(1.9f, 1.25f, d.t / 0.08f) : d.t < 0.2f ? Mathf.Lerp(1.25f, 1f, (d.t - 0.08f) / 0.12f) : 1;
                int fs = Mathf.RoundToInt((big ? 26 : 18) * pop);
                sNum.fontSize = fs;
                var r = new Rect(x - 80, y - 20, 160, 40);
                string txt = d.v.ToString() + (d.head ? "!" : "");
                if (big) GlowAt(new Vector2(x, y), 70 * pop, A(col, 0.18f * a));
                Outline(r, txt, sNum, col, new Color(0, 0, 0, a * 0.85f), big ? 2 : 1.5f);
            }
            sNum.fontSize = 18;

            // 倒地队友标记
            foreach (var p in latest.players)
            {
                if (p.id == myId || !p.dn) continue;
                var sp = cam.WorldToScreenPoint(new Vector3(p.x, p.y + 1.2f, p.z));
                if (sp.z <= 0) continue;
                float x = Mathf.Clamp(sp.x / S, 40, VW - 40), y = Mathf.Clamp((UnityEngine.Screen.height - sp.y) / S, 40, VH - 40);
                var r = new Rect(x - 90, y - 34, 180, 26);
                RR(r, new Color(0.25f, 0.02f, 0.04f, 0.8f), 13);
                Label(r, "✚ " + p.n + " 倒地 " + Mathf.CeilToInt(p.dt) + "s", sNum, GameData.Hex(0xff6a6a));
                Bar(new Rect(x - 50, y - 4, 100, 5), p.rv, GameData.Hex(0x3dffb0), new Color(0, 0, 0, 0.6f), 2);
            }
        }

        void DrawHud(float dt)
        {
            var L = latest;
            float cx = VW / 2, cy = VH / 2;

            // 狙击镜
            if (scopeOn)
            {
                float sz = VH;
                Fill(new Rect(0, 0, cx - sz / 2 + 1, VH), Color.black);
                Fill(new Rect(cx + sz / 2 - 1, 0, VW - cx - sz / 2 + 1, VH), Color.black);
                GUI.DrawTexture(new Rect(cx - sz / 2, 0, sz, sz), texScope);
                RR(new Rect(cx - 2, cy - 2, 4, 4), new Color(1, 0.2f, 0.2f, 0.95f), 2);
            }
            if (me != null && me.dn)
            {
                var o = GUI.color; GUI.color = new Color(0.6f, 0.05f, 0.05f, 0.5f); GUI.DrawTexture(new Rect(0, 0, VW, VH), texVignette); GUI.color = o;
            }

            // 受击方向
            for (int i = hurtDirs.Count - 1; i >= 0; i--)
            {
                var h = hurtDirs[i]; h.t -= dt;
                if (h.t <= 0) { hurtDirs.RemoveAt(i); continue; }
                float rel = (h.a - yaw) * Mathf.Rad2Deg;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(rel, new Vector2(cx * S, cy * S));
                float a = Mathf.Clamp01(h.t);
                GlowAt(new Vector2(cx, cy - 170), 120, new Color(1, 0.1f, 0.1f, a * 0.35f));
                RR(new Rect(cx - 50, cy - 172, 100, 7), new Color(1, 0.25f, 0.2f, a), 3.5f);
                RR(new Rect(cx - 9, cy - 186, 18, 10), new Color(1, 0.25f, 0.2f, a * 0.9f), 3);
                GUI.matrix = m;
            }

            // 准星
            if (me != null && Alive && !scopeOn && (L.ph == Phase.Playing || L.ph == Phase.Clear) && cid >= 0)
            {
                var g = GameData.Chars[cid].gun;
                float gap = 7 + recoil * 16 + (g.kind == GunKind.Shotgun ? 24 : 0) + (onGround ? 0 : 8) + new Vector2(vel.x, vel.z).magnitude * 0.6f;
                if (ads) gap *= 0.45f;
                var col = new Color(1, 1, 1, 0.95f); var sh = new Color(0, 0, 0, 0.55f);
                float len = 9, th = 2;
                System.Action<Rect> L2 = rr => { RR(new Rect(rr.x - 1, rr.y - 1, rr.width + 2, rr.height + 2), sh, 1.5f); RR(rr, col, 1); };
                L2(new Rect(cx - gap - len, cy - th / 2, len, th)); L2(new Rect(cx + gap, cy - th / 2, len, th));
                L2(new Rect(cx - th / 2, cy - gap - len, th, len)); L2(new Rect(cx - th / 2, cy + gap, th, len));
                RR(new Rect(cx - 1.5f, cy - 1.5f, 3, 3), col, 1.5f);
            }
            if (cfDot && me != null && Alive && !scopeOn) { RR(new Rect(cx - 3, cy - 3, 6, 6), new Color(0, 0, 0, 0.6f), 3); RR(new Rect(cx - 2, cy - 2, 4, 4), new Color(1, 1, 1, 0.95f), 2); }   // 防晕：中心点常驻
            // 命中标记（弹出缩放）/ 击杀标记
            hitPop = Mathf.Max(0, hitPop - dt * 6);
            if (hitmarkerT > 0)
            {
                float a = Mathf.Clamp01(hitmarkerT * 4);
                var col = hitmarkerHead ? new Color(1, 0.3f, 0.25f, a) : new Color(1, 1, 1, a);
                float s = 1 + hitPop * 0.5f, inner = 6 * s, len = (hitmarkerHead ? 11 : 8) * s;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45, new Vector2(cx * S, cy * S));
                RR(new Rect(cx - inner - len, cy - 1.5f, len, 3), col, 1.5f); RR(new Rect(cx + inner, cy - 1.5f, len, 3), col, 1.5f);
                RR(new Rect(cx - 1.5f, cy - inner - len, 3, len), col, 1.5f); RR(new Rect(cx - 1.5f, cy + inner, 3, len), col, 1.5f);
                GUI.matrix = m;
                hitmarkerT -= dt;
            }
            if (killMarkT > 0)
            {
                killMarkT -= dt;
                float k = 1 - killMarkT / 0.45f, a = Mathf.Clamp01(killMarkT * 4);
                float rad = 14 + k * 26;
                RRB(new Rect(cx - rad, cy - rad, rad * 2, rad * 2), new Color(1, 0.25f, 0.25f, a * 0.8f), 2.5f, rad);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45, new Vector2(cx * S, cy * S));
                float len = 16, inner = 8;
                var kc = new Color(1, 0.2f, 0.2f, a);
                RR(new Rect(cx - inner - len, cy - 2, len, 4), kc, 2); RR(new Rect(cx + inner, cy - 2, len, 4), kc, 2);
                RR(new Rect(cx - 2, cy - inner - len, 4, len), kc, 2); RR(new Rect(cx - 2, cy + inner, 4, len), kc, 2);
                GUI.matrix = m;
            }

            // 顶部信息条
            bool bossFloor = GameData.BossAt(L.fl) >= 0;
            var tr = new Rect(cx - 260, 14, 520, 44);
            Grad(tr, new Color(0.06f, 0.08f, 0.14f, 0.82f), new Color(0.02f, 0.03f, 0.06f, 0.82f), 22);
            RRB(tr, A(bossFloor ? GameData.Hex(0xff4d4d) : CYAN, 0.35f), 1, 22);
            sText.alignment = TextAnchor.MiddleLeft; Label(new Rect(tr.x + 22, tr.y, 160, tr.height), "<b>第 " + L.fl + "</b><color=#8890a4>/" + GameData.MaxFloor + " 层</color>", sText, null); sText.alignment = TextAnchor.UpperLeft;
            var tc = new Rect(tr.x + 22, tr.y + 12, 160, 22); _ = tc;
            string mid;
            if (L.ph == Phase.Clear) mid = "<color=#3dffb0><b>区域肃清！</b></color>";
            else if (bossFloor) mid = "<color=#ff6a6a><b>首领战</b></color>";
            else mid = "第 <b>" + Mathf.Max(1, L.wv) + "</b>/" + Mathf.Max(1, L.wvs) + " 波";
            Label(tr, mid, sCenter);
            var er = new Rect(tr.xMax - 118, tr.y + 9, 100, 26);
            RR(er, L.left <= 3 && L.left > 0 ? new Color(0.5f, 0.08f, 0.1f, 0.9f) : new Color(1, 1, 1, 0.08f), 13);
            Label(er, "敌人 <b>" + L.left + "</b>", sCenter, Color.white);
            sText.alignment = TextAnchor.UpperLeft;
            Label(new Rect(cx - 280, 62, 560, 22), FmtTime(L.rt) + "  ·  击杀 " + L.tk + (map != null ? "  ·  " + map.theme.name : ""), sCenter, GameData.Hex(0x9aa4bc), true);

            // 首领血条（带延迟掉血）
            if (L.bossM > 0 && L.bossHp > 0)
            {
                float k = L.bossHp / (float)L.bossM;
                if (bossLag < k || bossLag < 0) bossLag = k; else bossLag = Mathf.MoveTowards(bossLag, k, dt * 0.25f);
                var br = new Rect(cx - 380, 112, 760, 16);
                Label(new Rect(br.x, br.y - 12, br.width, 24), "<b>" + L.bossName + "</b>", sCenter, GameData.Hex(0xffb0b0), true);
                var bb = new Rect(br.x, br.y + 12, br.width, 14);
                RR(new Rect(bb.x - 3, bb.y - 3, bb.width + 6, bb.height + 6), new Color(0, 0, 0, 0.6f), 6);
                RR(new Rect(bb.x, bb.y, bb.width * bossLag, bb.height), new Color(1, 0.9f, 0.85f, 0.85f), 4);
                Grad(new Rect(bb.x, bb.y, Mathf.Max(8, bb.width * k), bb.height), GameData.Hex(0xff6a7a), GameData.Hex(0xc8203a), 4);
                for (int i = 1; i < 10; i++) Fill(new Rect(bb.x + bb.width * i / 10f, bb.y, 1, bb.height), new Color(0, 0, 0, 0.35f));
                RRB(bb, new Color(1, 1, 1, 0.3f), 1, 4);
            }
            else bossLag = -1;

            // 横幅：上下装饰线 + 滑入
            if (bannerT > 0)
            {
                bannerT -= dt;
                float a = Mathf.Clamp01(bannerT * 2) * Mathf.Clamp01((3 - bannerT) * 4);
                float slide = (1 - Mathf.Clamp01((3 - bannerT) * 4)) * 40;
                var gold = new Color(1, 0.85f, 0.35f, a);
                GlowAt(new Vector2(cx, 205), 700, new Color(1, 0.6f, 0.2f, a * 0.12f));
                Fill(new Rect(cx - 300 - slide, 172, 600 + slide * 2, 1), A(gold, a * 0.6f));
                Fill(new Rect(cx - 300 - slide, 240, 600 + slide * 2, 1), A(gold, a * 0.6f));
                Label(new Rect(0, 176, VW, 60), bannerText, sCenterBig, gold, true);
                if (!string.IsNullOrEmpty(bannerSub)) Label(new Rect(0, 244, VW, 30), bannerSub, sCenter, new Color(1, 1, 1, a), true);
            }

            // 消息
            float fy = VH - 330;
            for (int i = feed.Count - 1; i >= 0; i--) { feed[i].t -= dt; if (feed[i].t <= 0) feed.RemoveAt(i); }
            foreach (var f in feed)
            {
                float a = Mathf.Clamp01(f.t);
                var fr = new Rect(20, fy, Mathf.Min(560, sText.CalcSize(new GUIContent(StripColor(f.text))).x + 28), 26);
                RR(fr, new Color(0.02f, 0.03f, 0.06f, 0.55f * a), 13);
                Fill(new Rect(fr.x + 8, fr.y + 8, 3, 10), A(CYAN, a));
                Label(new Rect(fr.x + 18, fr.y + 3, 560, 24), f.text, sText, new Color(0.9f, 0.95f, 1, a));
                fy += 30;
            }

            if (me == null) return;
            var cdef = GameData.Chars[me.c];

            // 左下：生命 / 护盾 / 冲刺
            var hr = new Rect(20, VH - 118, 400, 98);
            Panel(hr, 0.7f, cdef.color);
            Fill(new Rect(hr.x + 14, hr.y + 14, 4, 22), cdef.color);
            Label(new Rect(hr.x + 26, hr.y + 12, 300, 26), "<b>" + cdef.name + "</b>  <color=#8890a4>" + me.n + "</color>", sText, cdef.color);
            float mhp = Mathf.Max(1, me.mhp);
            float hk = me.hp / mhp;
            if (hpLag < 0 || hpLag < hk) hpLag = hk; else hpLag = Mathf.MoveTowards(hpLag, hk, dt * (hurtFlash > 0.2f ? 0.05f : 0.5f));
            var hb = new Rect(hr.x + 14, hr.y + 44, 300, 18);
            RR(hb, new Color(0, 0, 0, 0.6f), 4);
            RR(new Rect(hb.x, hb.y, hb.width * hpLag, hb.height), new Color(1, 0.95f, 0.9f, 0.75f), 4);
            Color hc = hk < 0.35f ? GameData.Hex(0xff4d4d) : hk < 0.6f ? GameData.Hex(0xffc23d) : GameData.Hex(0x3dffb0);
            if (hk > 0) Grad(new Rect(hb.x, hb.y, Mathf.Max(8, hb.width * hk), hb.height), Color.Lerp(hc, Color.white, 0.3f), hc, 4);
            int ticks = Mathf.Clamp(Mathf.RoundToInt(mhp / 25), 1, 20);
            for (int i = 1; i < ticks; i++) Fill(new Rect(hb.x + hb.width * i / ticks, hb.y + 2, 1, hb.height - 4), new Color(0, 0, 0, 0.35f));
            if (me.sh > 0) { var sb = new Rect(hb.x, hb.y - 6, hb.width * Mathf.Clamp01(me.sh / mhp), 4); RR(sb, GameData.Hex(0x7af0ff), 2); }
            sHuge.fontSize = 30; sHuge.alignment = TextAnchor.MiddleRight;
            Label(new Rect(hr.xMax - 84, hr.y + 34, 70, 36), Mathf.CeilToInt(me.hp).ToString(), sHuge, hk < 0.35f ? GameData.Hex(0xff6a6a) : Color.white, true);
            Label(new Rect(hr.x + 14, hr.y + 64, 300, 20), "<color=#8890a4>/ " + me.mhp + "</color>" + (me.sh > 0 ? "  <color=#7af0ff>护盾 +" + me.sh + "</color>" : ""), sSmall);
            // 冲刺（两段式小条）
            float dk = dashCd > 0 ? 1 - dashCd / (2.4f * myStats.dashCdMul) : 1;
            var dr = new Rect(hr.x + 200, hr.y + 68, 110, 14);
            Label(new Rect(dr.x - 40, dr.y - 2, 40, 18), "冲刺", sSmall, dk >= 1 ? Color.white : GameData.Hex(0x8890a4));
            Bar(new Rect(dr.x, dr.y + 4, dr.width, 6), dk, dk >= 1 ? CYAN : new Color(1, 1, 1, 0.45f), new Color(0, 0, 0, 0.6f), 3);
            if (myStats.jumps > 1) Label(new Rect(hr.xMax - 84, hr.y + 66, 70, 20), "跳跃×" + myStats.jumps, sRight, GameData.Hex(0xa8b0c4));

            // 下方中间：技能方块
            float maxCd = cdef.skillCd * myStats.skillCdMul;
            bool ready = me.cd <= 0;
            float skk = ready ? 1 : (me.cd >= 900 ? 0 : 1 - me.cd / Mathf.Max(0.1f, maxCd));
            var sr = new Rect(cx - 150, VH - 104, 300, 84);
            Panel(sr, 0.7f, cdef.color);
            var ic = new Rect(sr.x + 12, sr.y + 12, 60, 60);
            if (ready) GlowAt(ic.center, 120, A(cdef.color, 0.3f + Mathf.Sin(Time.time * 4) * 0.08f));
            RR(ic, ready ? A(Color.Lerp(cdef.color, Color.black, 0.3f), 1) : new Color(0.1f, 0.11f, 0.15f, 1), 10);
            if (!ready) RR(new Rect(ic.x, ic.yMax - ic.height * skk, ic.width, ic.height * skk), A(cdef.color, 0.45f), 10);
            RRB(ic, A(cdef.color, ready ? 1 : 0.5f), ready ? 2 : 1, 10);
            sHuge.fontSize = 30; sHuge.alignment = TextAnchor.MiddleCenter;
            Label(ic, ready ? Binds.Name(Act.Skill) : me.cd >= 900 ? "…" : Mathf.CeilToInt(me.cd).ToString(), sHuge, ready ? Color.white : GameData.Hex(0xd8deea), true);
            Label(new Rect(sr.x + 84, sr.y + 14, 200, 26), "<b>" + cdef.skillName + "</b>", sText, ready ? cdef.color : GameData.Hex(0xb8c0d4));
            string skSub = ready ? "就绪 · 按 " + Binds.Name(Act.Skill) : me.cd >= 900 ? "…" : "冷却中 " + Mathf.CeilToInt(me.cd) + "s";
            if (me.st2 > 0) skSub = "<color=#ffd23d>生效中 " + me.st2.ToString("0.0") + "s</color>";
            if (me.c == C.Sniper && me.ch > 0) skSub = "<color=#d08aff>幻影子弹 ×" + me.ch + "</color>";
            Label(new Rect(sr.x + 84, sr.y + 42, 200, 22), skSub, sSmall);
            Bar(new Rect(sr.x + 84, sr.y + 66, 200, 4), skk, ready ? cdef.color : new Color(1, 1, 1, 0.5f), new Color(0, 0, 0, 0.5f), 2);

            // 右下：武器槽
            DrawSlots(new Rect(VW - 320, VH - 158, 300, 34), cdef);
            if (slot != 0) DrawMeleeHud(new Rect(VW - 320, VH - 118, 300, 98), cdef);
            else {
            // 右下：弹药（大数字 + 子弹格）
            var ar = new Rect(VW - 320, VH - 118, 300, 98);
            Panel(ar, 0.7f, cdef.color);
            Label(new Rect(ar.x + 16, ar.y + 10, 268, 22), cdef.gun.name, sSmall);
            int mag = MagSize();
            bool lowAmmo = !AssaultSkillOn && ammo <= Mathf.Max(1, mag / 4);
            sHuge.fontSize = 46; sHuge.alignment = TextAnchor.MiddleRight;
            if (AssaultSkillOn) Label(new Rect(ar.x + 16, ar.y + 22, 200, 56), "∞", sHuge, GameData.Hex(0xffd23d), true);
            else Label(new Rect(ar.x + 16, ar.y + 22, 200, 56), ammo.ToString(), sHuge, lowAmmo ? GameData.Hex(0xff8a5a) : Color.white, true);
            Label(new Rect(ar.x + 222, ar.y + 44, 70, 26), "/ " + mag, sText, GameData.Hex(0x8890a4));
            // 子弹格
            int shown = Mathf.Min(mag, 40);
            float pw = Mathf.Min(8, 268f / Mathf.Max(1, shown) - 2);
            for (int i = 0; i < shown; i++)
            {
                bool full = AssaultSkillOn || i < Mathf.CeilToInt(ammo * shown / (float)Mathf.Max(1, mag));
                RR(new Rect(ar.xMax - 16 - (i + 1) * (pw + 2), ar.y + 80, pw, 8), full ? A(cdef.color, 0.95f) : new Color(1, 1, 1, 0.12f), 1.5f);
            }
            if (reloadT > 0)
            {
                float rk = 1 - reloadT / Mathf.Max(0.01f, reloadDur);
                Label(new Rect(ar.x + 16, ar.y + 34, 140, 26), "换弹中", sText, GameData.Hex(0xffd23d));
                // 准星下方的环形进度（用小方块拼）
                for (int i = 0; i < 24; i++)
                {
                    float ang = i / 24f * Mathf.PI * 2 - Mathf.PI / 2;
                    bool on = i / 24f < rk;
                    var pc = new Vector2(cx + Mathf.Cos(ang) * 26, cy + Mathf.Sin(ang) * 26);
                    RR(new Rect(pc.x - 2, pc.y - 2, 4, 4), on ? new Color(1, 0.85f, 0.3f, 0.95f) : new Color(1, 1, 1, 0.15f), 2);
                }
            }
            else if (lowAmmo && Alive)
            {
                var lr = new Rect(cx - 70, cy + 40, 140, 26);
                RR(lr, new Color(0.3f, 0.1f, 0.02f, 0.75f), 13);
                Label(lr, ammo <= 0 ? "按 " + Binds.Name(Act.Reload) + " 换弹" : "弹药不足", sCenter, GameData.Hex(0xffb23d));
            }
            }

            // 右上：实时伤害
            if (L.players.Count > 0) DrawDamagePanel();

            // 救援 / 倒地 / 观战
            if (nearDowned != null && Alive)
            {
                Label(new Rect(cx - 200, cy + 70, 400, 28), "按住 <b>" + Binds.Name(Act.Revive) + "</b> 救援 " + nearDowned.n, sCenter, GameData.Hex(0x3dffb0), true);
                Bar(new Rect(cx - 100, cy + 102, 200, 6), nearDowned.rv, GameData.Hex(0x3dffb0), new Color(0, 0, 0, 0.6f));
            }
            if (me.dn)
            {
                Label(new Rect(0, cy - 130, VW, 50), "你倒地了！", sCenterBig, GameData.Hex(0xff4d4d), true);
                Label(new Rect(0, cy - 80, VW, 30), "等待队友救援 · " + Mathf.CeilToInt(me.dt) + "s", sCenter, null, true);
                Bar(new Rect(cx - 120, cy - 44, 240, 6), me.rv, GameData.Hex(0x3dffb0), new Color(0, 0, 0, 0.6f));
            }
            if (me.dead && L.ph != Phase.GameOver)
            {
                Label(new Rect(0, 130, VW, 50), "你已阵亡", sCenterBig, GameData.Hex(0xff4d4d), true);
                Label(new Rect(0, 180, VW, 30), "进入下一层时会自动复活" + (spectating != null ? " · 正在观战 " + spectating.n : ""), sCenter, null, true);
            }
        }

        static string FmtTime(int s) { return (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); }

        void DrawDamagePanel()
        {
            var ps = latest.players.OrderByDescending(p => p.dmg).ToList();
            int maxD = Mathf.Max(1, ps.Count > 0 ? ps[0].dmg : 1);
            long total = 0; foreach (var p in ps) total += p.dmg;
            var r = new Rect(VW - 310, 14, 294, 40 + ps.Count * 46);
            Panel(r, 0.7f);
            Label(new Rect(r.x + 14, r.y + 10, 200, 22), "<b>实时伤害</b>", sText);
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i]; var c = GameData.Chars[p.c];
                float y = r.y + 38 + i * 46;
                if (p.id == myId) RR(new Rect(r.x + 6, y - 4, r.width - 12, 42), new Color(1, 1, 1, 0.05f), 6);
                string st = p.dead ? " <color=#ff4d4d>阵亡</color>" : p.dn ? " <color=#ffb23d>倒地</color>" : "";
                RR(new Rect(r.x + 14, y + 5, 8, 8), c.color, 2);
                Label(new Rect(r.x + 28, y, 170, 22), p.n + (p.id == myId ? " <color=#7af0ff>(你)</color>" : "") + st, sSmall, Color.white);
                float pct = total > 0 ? p.dmg * 100f / total : 0;
                Label(new Rect(r.x + 14, y, 266, 22), p.dmg.ToString("N0") + "  <color=#8890a4>" + pct.ToString("0") + "%</color>", sRight);
                Bar(new Rect(r.x + 14, y + 22, 266, 5), p.dmg / (float)maxD, c.color, new Color(1, 1, 1, 0.08f), 2);
                Bar(new Rect(r.x + 14, y + 30, 266, 3), p.mhp > 0 ? p.hp / (float)p.mhp : 0, GameData.Hex(0x3dffb0), new Color(1, 1, 1, 0.05f), 1.5f);
            }
        }

        // ---------------- 强化选择 ----------------
        void DrawUpgrade()
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.02f, 0.05f, 0.6f), new Color(0.01f, 0.02f, 0.05f, 0.9f), 0);
            float cx = VW / 2;
            Label(new Rect(0, 50, VW, 60), "第 " + latest.fl + " 层完成 · 选择强化", sCenterBig, null, true);
            float left = Mathf.Max(0, 45 - latest.pt);
            Label(new Rect(0, 108, VW, 28), "剩余 " + Mathf.CeilToInt(left) + " 秒（超时自动选第一张）· 数字键 1–" + (me != null && me.offers != null ? me.offers.Count : 3) + " 快速选择", sCenter, GameData.Hex(0xa8b0c4));
            Bar(new Rect(cx - 200, 142, 400, 4), left / 45f, left < 10 ? GameData.Hex(0xff6a6a) : CYAN, new Color(1, 1, 1, 0.1f), 2);

            bool picked = me == null || me.offers == null || pickedFloor == latest.fl;
            if (!picked)
            {
                int n = me.offers.Count;
                float cw = 300, ch = 400, gap = 26;
                float total = n * cw + (n - 1) * gap;
                float sc = Mathf.Min(1, (VW - 40) / total);
                float x0 = cx - total * sc / 2;
                for (int i = 0; i < n; i++)
                {
                    int id = me.offers[i];
                    if (id < 0 || id >= GameData.Upgrades.Count) continue;
                    var u = GameData.Upgrades[id];
                    var r0 = new Rect(x0 + i * (cw + gap) * sc, 180, cw * sc, ch);
                    bool hover = r0.Contains(Event.current.mousePosition);
                    var r = hover ? new Rect(r0.x - 6, r0.y - 10, r0.width + 12, r0.height + 12) : r0;
                    var rc = GameData.RarityColor[Mathf.Clamp(u.rarity, 0, 4)];
                    Color own = u.only >= 0 ? GameData.Chars[u.only].color : rc;
                    // 卡面
                    GlowAt(new Vector2(r.center.x, r.y + 40), r.width * 1.4f, A(rc, hover ? 0.35f : 0.18f));
                    Grad(r, A(Color.Lerp(rc, Color.black, 0.62f), 0.97f), new Color(0.02f, 0.025f, 0.05f, 0.97f), 14);
                    if (u.rarity == 4) RR(r, new Color(1, 0.7f, 0.24f, 0.05f + Mathf.Sin(Time.time * 3) * 0.03f), 14);
                    RRB(r, A(rc, hover ? 1 : 0.6f), hover ? 2.5f : 1.5f, 14);
                    // 顶部：按键徽章 + 稀有度
                    var kb = new Rect(r.x + 14, r.y + 14, 30, 30);
                    RR(kb, new Color(0, 0, 0, 0.45f), 8); RRB(kb, A(rc, 0.7f), 1, 8);
                    Label(kb, "<b>" + (i + 1) + "</b>", sCenter, rc);
                    string tcol = u.only >= 0 ? Hx(GameData.Chars[u.only].color) : TagColor(u.tag);
                    Label(new Rect(r.x + 54, r.y + 14, r.width - 68, 16), GameData.RarityName[Mathf.Clamp(u.rarity, 0, 4)], sSmall, rc);
                    Label(new Rect(r.x + 54, r.y + 30, r.width - 68, 16), "<color=#" + tcol + ">" + u.tag + "流</color>" + (string.IsNullOrEmpty(u.req) ? "" : "  ·  <color=#ffd23d>进阶</color>"), sSmall);
                    // 中央图标
                    var icc = new Vector2(r.center.x, r.y + 100);
                    GlowAt(icc, 130, A(own, 0.4f));
                    RR(new Rect(icc.x - 30, icc.y - 30, 60, 60), A(Color.Lerp(own, Color.black, 0.4f), 1), 30);
                    RRB(new Rect(icc.x - 30, icc.y - 30, 60, 60), A(own, 0.9f), 2, 30);
                    sHuge.fontSize = 28; sHuge.alignment = TextAnchor.MiddleCenter;
                    Label(new Rect(icc.x - 30, icc.y - 30, 60, 60), u.tag.Length > 0 ? u.tag.Substring(0, 1) : "★", sHuge, Color.white, true);
                    float ny = r.y + 142;
                    if (u.only >= 0)
                    {
                        // 角色专属标识
                        var oc = GameData.Chars[u.only].color;
                        var br = new Rect(r.x + 24, ny, r.width - 48, 26);
                        Grad(br, A(Color.Lerp(oc, Color.white, 0.2f), 0.95f), A(oc, 0.95f), 13);
                        Label(br, "<b>★ " + GameData.Chars[u.only].name + " 专属</b>", sCenter, Color.black);
                        ny += 34;
                    }
                    var ns = new GUIStyle(sH1) { alignment = TextAnchor.UpperCenter, fontSize = 26 };
                    Label(new Rect(r.x + 16, ny, r.width - 32, 40), u.name, ns, Color.Lerp(rc, Color.white, 0.3f), true);
                    var ds = new GUIStyle(sText) { alignment = TextAnchor.UpperCenter };
                    Label(new Rect(r.x + 22, ny + 42, r.width - 44, 110), u.desc, ds);
                    var tbn = GameData.FindTagBonus(u.tag);
                    if (tbn != null)
                    {
                        int tn = GameData.TagCount(me.ups, u.tag);
                        string prog = u.tag + "流 " + tn + " → " + (tn + 1) + " 张";
                        for (int k = 0; k < tbn.at.Length; k++)
                            if (tn < tbn.at[k]) { prog += (tn + 1 >= tbn.at[k] ? "，<color=#3dffb0>拿下即解锁</color>：" : "，" + tbn.at[k] + " 张解锁：") + tbn.desc[k]; break; }
                        var pb = new Rect(r.x + 14, r.yMax - 100, r.width - 28, 56);
                        RR(pb, new Color(0, 0, 0, 0.3f), 8);
                        Label(new Rect(pb.x + 10, pb.y + 6, pb.width - 20, 48), prog, sSmall);
                    }
                    int have = me.ups.Count(x => x == id);
                    string foot = (u.only >= 0 ? "<color=#" + Hx(GameData.Chars[u.only].color) + ">" + GameData.Chars[u.only].name + " 专属</color>  " : "") + "已有 " + have + "/" + u.max;
                    Label(new Rect(r.x + 16, r.yMax - 36, r.width - 32, 24), foot, sSmall);
                    if (GUI.Button(r0, GUIContent.none, GUIStyle.none)) PickUpgrade(i);
                }
            }
            else
            {
                Label(new Rect(0, 250, VW, 40), "已选择，等待队友…", sCenter);
                float y = 300;
                foreach (var p in latest.players)
                {
                    bool waiting = p.offers != null;
                    var pr = new Rect(cx - 180, y, 360, 32);
                    RR(pr, new Color(1, 1, 1, 0.05f), 8);
                    Label(pr, p.n + "：" + (waiting ? "<color=#ffb23d>选择中</color>" : "<color=#3dffb0>已选好 ✓</color>"), sCenter);
                    y += 38;
                }
            }
            DrawOwnedUpgrades(new Rect(cx - 520, 610, 1040, 270));
        }

        void DrawOwnedUpgrades(Rect r)
        {
            if (me == null) return;
            Panel(r, 0.8f);
            Label(new Rect(r.x + 18, r.y + 10, 400, 26), "已获得的强化（" + me.ups.Count + "）", sH2);
            var groups = me.ups.GroupBy(x => x).Select(g => new { id = g.Key, n = g.Count() }).Where(g => g.id >= 0 && g.id < GameData.Upgrades.Count)
                .OrderByDescending(g => GameData.Upgrades[g.id].rarity).ToList();
            var sb = new System.Text.StringBuilder();
            foreach (var g in groups)
            {
                var u = GameData.Upgrades[g.id];
                sb.Append("<color=#").Append(Hx(GameData.RarityColor[Mathf.Clamp(u.rarity, 0, 4)])).Append(">").Append(u.name).Append("</color>");
                if (g.n > 1) sb.Append(" ×").Append(g.n);
                sb.Append("　 ");
            }
            if (groups.Count == 0) sb.Append("还没有强化");
            else
            {
                var tagLine = me.ups.Where(x => x >= 0 && x < GameData.Upgrades.Count).GroupBy(x => GameData.Upgrades[x].tag).OrderByDescending(g => g.Count())
                    .Select(g => TagProgress(g.Key, g.Count()));
                sb.Insert(0, string.Join("\n", tagLine.ToArray()) + "\n\n");
            }
            var inner = new Rect(r.x + 18, r.y + 42, r.width - 36, r.height - 52);
            float h = Mathf.Max(inner.height, sText.CalcHeight(new GUIContent(sb.ToString()), inner.width - 20));
            upScroll = GUI.BeginScrollView(inner, upScroll, new Rect(0, 0, inner.width - 20, h));
            GUI.Label(new Rect(0, 0, inner.width - 20, h), sb.ToString(), sText);
            GUI.EndScrollView();
        }

        // ---------------- Tab 面板 ----------------
        void DrawTab()
        {
            float cx = VW / 2;
            var r = new Rect(cx - 520, 110, 1040, 70 + latest.players.Count * 40);
            Panel(r, 0.94f);
            Label(new Rect(r.x + 20, r.y + 14, 300, 30), "队伍", sH2);
            string[] heads = { "玩家", "角色", "生命", "击杀", "伤害", "倒地次数", "强化数" };
            float[] xs = { 20, 260, 470, 600, 700, 830, 950 };
            for (int i = 0; i < heads.Length; i++) Label(new Rect(r.x + xs[i], r.y + 44, 200, 22), heads[i], sSmall);
            for (int j = 0; j < latest.players.Count; j++)
            {
                var p = latest.players[j]; var c = GameData.Chars[p.c];
                float y = r.y + 68 + j * 38;
                RR(new Rect(r.x + 8, y - 4, r.width - 16, 32), p.id == myId ? new Color(1, 1, 1, 0.07f) : new Color(1, 1, 1, 0.02f), 6);
                RR(new Rect(r.x + 10, y, 3, 24), c.color, 1);
                Label(new Rect(r.x + xs[0], y, 230, 26), p.n + (p.id == latest.host ? " <color=#ffd23d>★</color>" : ""), sText);
                Label(new Rect(r.x + xs[1], y, 200, 26), "<color=#" + Hx(c.color) + ">" + c.name + "</color>", sText);
                Label(new Rect(r.x + xs[2], y, 120, 26), p.dead ? "<color=#ff4d4d>阵亡</color>" : p.dn ? "<color=#ffb23d>倒地</color>" : p.hp + "/" + p.mhp, sText);
                Label(new Rect(r.x + xs[3], y, 100, 26), p.k.ToString(), sText);
                Label(new Rect(r.x + xs[4], y, 120, 26), p.dmg.ToString("N0"), sText);
                Label(new Rect(r.x + xs[5], y, 100, 26), p.dw.ToString(), sText);
                Label(new Rect(r.x + xs[6], y, 100, 26), p.ups.Count.ToString(), sText);
            }
            DrawOwnedUpgrades(new Rect(cx - 520, r.yMax + 14, 1040, 240));
        }

        // ---------------- 暂停 ----------------
        void DrawPause()
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.45f), new Color(0, 0, 0, 0.75f), 0);
            var r = new Rect(VW / 2 - 270, VH / 2 - 266, 540, 532);
            Panel(r, 0.96f);
            Label(new Rect(r.x, r.y + 20, r.width, 44), solo && !Pvp ? "已暂停" : Pvp ? "菜单（对局中游戏不会暂停，操作已屏蔽）" : "菜单（联机中游戏不会暂停）", solo && !Pvp ? sCenterBig : sCenter);
            float y = r.y + 96;
            Label(new Rect(r.x + 36, y, 200, 26), "鼠标灵敏度  <b>" + sens.ToString("0.00") + "</b>", sText);
            float ns = Slider(new Rect(r.x + 250, y + 4, 250, 18), sens, 0.1f, 4f, CYAN);
            if (Mathf.Abs(ns - sens) > 0.0001f) { sens = ns; PlayerPrefs.SetFloat("rift_sens", sens); }
            y += 52;
            Label(new Rect(r.x + 36, y, 200, 26), "视野 FOV  <b>" + Mathf.RoundToInt(fov) + "</b>", sText);
            float nf = Slider(new Rect(r.x + 250, y + 4, 250, 18), fov, 70, 110, CYAN);
            if (Mathf.Abs(nf - fov) > 0.01f) { fov = nf; PlayerPrefs.SetFloat("rift_fov", fov); }
            y += 52;
            Label(new Rect(r.x + 36, y, 200, 26), "音效音量  <b>" + Mathf.RoundToInt(Sfx.volume * 100) + "%</b>", sText);
            float nv = Slider(new Rect(r.x + 250, y + 4, 250, 18), Sfx.volume, 0, 1, CYAN);
            if (Mathf.Abs(nv - Sfx.volume) > 0.001f) { Sfx.volume = nv; PlayerPrefs.SetFloat("rift_vol", nv); }
            y += 52;
            Label(new Rect(r.x + 36, y, 200, 26), "音乐音量  <b>" + Mathf.RoundToInt(Music.volume * 100) + "%</b>", sText);
            float nmv = Slider(new Rect(r.x + 250, y + 4, 250, 18), Music.volume, 0, 1, CYAN);
            if (Mathf.Abs(nmv - Music.volume) > 0.001f) { Music.volume = nmv; PlayerPrefs.SetFloat("rift_music", nmv); }
            y += 52;
            Label(new Rect(r.x + 36, y, 200, 26), "亮度  <b>" + Mathf.RoundToInt(PostFX.Bright * 100) + "%</b>", sText);
            float nb = Slider(new Rect(r.x + 250, y + 4, 250, 18), PostFX.Bright, 0.6f, 1.8f, CYAN);
            if (Mathf.Abs(nb - PostFX.Bright) > 0.001f) PostFX.Bright = nb;
            y += 50;
            if (Btn(new Rect(r.x + 110, y, 320, 44), "更多设置（键位 / 画面 / 防晕）")) settingsOpen = true;
            y += 58;
            if (Btn(new Rect(r.x + 110, y, 320, 56), "继续游戏", true, true)) { pauseOpen = false; Pause(false); Lock(); }
            y += 66;
            if (Btn(new Rect(r.x + 110, y, 320, 48), IsHostLocal && !solo ? "解散房间并返回主菜单" : "返回主菜单")) { pauseOpen = false; ToMenu(""); }
        }

        // ---------------- 结算 ----------------
        void DrawResult(bool win)
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.02f, 0.04f, 0.65f), new Color(0.01f, 0.02f, 0.04f, 0.92f), 0);
            float cx = VW / 2;
            var tc = win ? GameData.Hex(0xffd23d) : GameData.Hex(0xff4d4d);
            GlowAt(new Vector2(cx, 105), 900, A(tc, 0.15f));
            Label(new Rect(0, 70, VW, 70), win ? "胜利！裂隙已封闭" : "全员阵亡", sCenterBig, tc, true);
            Label(new Rect(0, 140, VW, 30), "到达第 " + latest.fl + " 层 · 用时 " + FmtTime(latest.rt) + " · 总击杀 " + latest.tk, sCenter, null, true);
            if (lastReward >= 0) { Label(new Rect(0, 168, VW, 28), "<b>+" + lastReward + " 金币</b>　<color=#a8b0c4>（共 " + Save.D.coins.ToString("N0") + "，可在主菜单「商店」使用）</color>", sCenter, GOLD, true); }
            var ps = latest.players.OrderByDescending(p => p.dmg).ToList();
            var r = new Rect(cx - 480, 200, 960, 64 + ps.Count * 48);
            Panel(r, 0.92f);
            string[] heads = { "玩家", "角色", "伤害", "击杀", "倒地", "强化" };
            float[] xs = { 24, 300, 520, 680, 790, 880 };
            for (int i = 0; i < heads.Length; i++) Label(new Rect(r.x + xs[i], r.y + 18, 200, 22), heads[i], sSmall);
            for (int j = 0; j < ps.Count; j++)
            {
                var p = ps[j]; var c = GameData.Chars[p.c];
                float y = r.y + 48 + j * 48;
                RR(new Rect(r.x + 10, y - 6, r.width - 20, 40), j == 0 && ps.Count > 1 ? new Color(1, 0.82f, 0.24f, 0.08f) : new Color(1, 1, 1, 0.03f), 8);
                Label(new Rect(r.x + xs[0], y, 270, 28), (j == 0 && ps.Count > 1 ? "<color=#ffd23d>MVP</color> " : "") + p.n, sH2);
                Label(new Rect(r.x + xs[1], y + 2, 220, 26), "<color=#" + Hx(c.color) + ">" + c.name + "</color> · " + c.title, sText);
                Label(new Rect(r.x + xs[2], y + 2, 150, 26), p.dmg.ToString("N0"), sText);
                Label(new Rect(r.x + xs[3], y + 2, 100, 26), p.k.ToString(), sText);
                Label(new Rect(r.x + xs[4], y + 2, 80, 26), p.dw.ToString(), sText);
                Label(new Rect(r.x + xs[5], y + 2, 80, 26), p.ups.Count.ToString(), sText);
            }
            float by = r.yMax + 40;
            bool amHost = latest.host == myId;
            if (amHost)
            {
                if (Btn(new Rect(cx - 350, by, 220, 56), "再来一局", true, true)) Send(new ClientMsg { t = Msg.Start });
                if (!solo && Btn(new Rect(cx - 110, by, 220, 56), "回到房间", true)) Send(new ClientMsg { t = Msg.ToLobby });
            }
            else Label(new Rect(cx - 350, by, 450, 56), "等待房主选择再来一局或回到房间…", sCenter, GameData.Hex(0xa8b0c4));
            if (Btn(new Rect(cx + 130, by, 220, 56), "主菜单", true)) ToMenu("");
        }
    }
}
