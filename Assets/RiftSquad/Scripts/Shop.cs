// 裂隙小队 · 商店（买刀 / 买皮肤 / 装备）与设置（键位 + 灵敏度等）界面。
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        int shopSel = 0, shopSkin = -1; float shopSpin;
        Camera shopCam; RenderTexture shopRT; Transform shopRoot; KnifeParts shopModel; int shopModelK = -1, shopModelS = -1;
        public bool settingsOpen; int bindingAct = -1; float bindFlash; string shopMsg = ""; float shopMsgT;
        static readonly Color GOLD = new Color(1f, 0.82f, 0.3f);

        // 改键捕获（Update 里调用）
        void TickBindCapture()
        {
            if (bindingAct < 0) return;
            KeyCode k;
            if (Binds.Capture(out k))
            {
                if (k != KeyCode.Escape) Binds.Set((Act)bindingAct, k);
                bindingAct = -1; bindFlash = 0.4f; Sfx.Play("uiClick", 0.6f);
            }
        }

        // ---------------- 商店 3D 预览 ----------------
        void UpdateShopPreview(bool on)
        {
            if (!on) { if (shopCam != null && shopCam.enabled) shopCam.enabled = false; return; }
            if (shopCam == null)
            {
                shopRoot = new GameObject("ShopPreview").transform; shopRoot.position = new Vector3(3000, 300, 3000);
                var cg = new GameObject("ShopCam"); cg.transform.SetParent(shopRoot, false);
                shopCam = cg.AddComponent<Camera>();
                shopCam.clearFlags = CameraClearFlags.SolidColor; shopCam.backgroundColor = new Color(0, 0, 0, 0);
                shopCam.fieldOfView = 30; shopCam.nearClipPlane = 0.05f; shopCam.farClipPlane = 20; shopCam.allowHDR = false; shopCam.allowMSAA = true;
                cg.transform.localPosition = new Vector3(0, 0, -2.4f);
                shopRT = new RenderTexture(1000, 640, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                shopCam.targetTexture = shopRT;
                foreach (var lp in new[] { new Vector3(1.2f, 1.5f, -2f), new Vector3(-1.5f, 0.6f, -1f), new Vector3(0, -1, 1.5f) })
                {
                    var l = new GameObject("sl").AddComponent<Light>(); l.transform.SetParent(shopRoot, false); l.transform.localPosition = lp;
                    l.type = LightType.Point; l.range = 8; l.intensity = lp.z > 0 ? 1.5f : 2.6f; l.color = lp.z > 0 ? CYAN : Color.white; l.shadows = LightShadows.None;
                }
            }
            shopCam.enabled = true;
            int s = shopSkin >= 0 ? shopSkin : Save.Skin(shopSel);
            if (shopModel == null || shopModelK != shopSel || shopModelS != s)
            {
                if (shopModel != null) Destroy(shopModel.gameObject);
                shopModel = Models.Knife(shopSel, s); shopModel.transform.SetParent(shopRoot, false);
                if (Knives.All[shopSel].dual)   // 双刀：展示一对（第二把翻面交叉摆放）
                {
                    var k2 = Models.Knife(shopSel, s); k2.transform.SetParent(shopModel.transform, false);
                    k2.transform.localPosition = new Vector3(0.006f, -0.006f, 0.01f); k2.transform.localRotation = Quaternion.Euler(16, 0, 180);
                }
                foreach (var r in shopModel.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shopModelK = shopSel; shopModelS = s;
            }
            // 按刀的长度缩放，让每把刀都填满预览
            float len = shopSel == 2 ? 1.0f : shopSel == 3 ? 1.05f : shopSel == 4 ? 0.62f : shopSel == 8 ? 0.3f : 0.36f;
            float sc = 1.6f / len;
            shopSpin += Time.unscaledDeltaTime * 30;
            var t = shopModel.transform;
            t.localScale = Vector3.one * sc;
            t.localRotation = Quaternion.Euler(0, 0, 18) * Quaternion.Euler(0, 90 + Mathf.Sin(shopSpin * 0.03f) * 35, 0) * Quaternion.Euler(Mathf.Sin(shopSpin * 0.05f) * 10, 0, 0);
            t.localPosition = t.localRotation * new Vector3(0, 0, -len * sc * 0.3f);
            if (shopSel == 1 && shopModel.partA != null) { shopModel.partA.localRotation = Quaternion.identity; shopModel.partB.localRotation = Quaternion.identity; }
        }

        void Coins(Rect r)
        {
            Save.Load();
            RR(r, new Color(0.08f, 0.07f, 0.03f, 0.85f), r.height / 2); RRB(r, A(GOLD, 0.6f), 1, r.height / 2);
            RR(new Rect(r.x + 10, r.y + r.height / 2 - 9, 18, 18), GOLD, 9);
            RR(new Rect(r.x + 14, r.y + r.height / 2 - 5, 10, 10), Color.Lerp(GOLD, Color.black, 0.35f), 5);
            Label(new Rect(r.x + 36, r.y + r.height / 2 - 13, r.width - 44, 26), "<b>" + Save.D.coins.ToString("N0") + "</b>", sText, GOLD);
        }

        // ---------------- 商店界面 ----------------
        void DrawShop()
        {
            Save.Load();
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.015f, 0.035f, 0.85f), new Color(0.01f, 0.01f, 0.02f, 0.96f), 0);
            Label(new Rect(60, 30, 600, 60), "军械库", sH1, Color.white, true);
            Fill(new Rect(62, 82, 70, 3), GOLD);
            Label(new Rect(60, 92, 900, 24), "打一局即可获得金币：层数 ×20 + 击杀数 + 首领 ×60 + 通关 400。刀以外观和手感为主，数值上各有取舍。", sSmall, GameData.Hex(0x9aa3b8));
            Coins(new Rect(VW - 240, 36, 180, 40));
            // 左：刀列表
            var lr = new Rect(60, 130, 340, 690);
            Panel(lr, 0.85f, GOLD);
            for (int i = 0; i < Knives.All.Length; i++)
            {
                var k = Knives.All[i];
                var r = new Rect(lr.x + 12, lr.y + 12 + i * 74, lr.width - 24, 66);
                bool sel = shopSel == i, own = Save.OwnsKnife(i), eq = Save.D.knife == i;
                bool hover = r.Contains(Event.current.mousePosition);
                Grad(r, sel ? new Color(0.25f, 0.2f, 0.08f, 0.95f) : new Color(0.08f, 0.1f, 0.16f, hover ? 0.95f : 0.8f), new Color(0.03f, 0.03f, 0.05f, 0.92f), 8);
                RRB(r, A(sel ? GOLD : CYAN, sel ? 0.9f : hover ? 0.5f : 0.15f), sel ? 2 : 1, 8);
                Label(new Rect(r.x + 14, r.y + 8, 200, 28), k.name, sH2, own ? Color.white : GameData.Hex(0xb0b8cc));
                Label(new Rect(r.x + 14, r.y + 36, 200, 22), k.style, sSmall, GameData.Hex(0x8890a4));
                string tag = eq ? "<color=#3dffb0>已装备</color>" : own ? "<color=#a8b0c4>已拥有</color>" : "<color=#ffd04a>◆ " + k.price + "</color>";
                Label(new Rect(r.x + 150, r.y + 20, r.width - 164, 26), tag, sRight);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { shopSel = i; shopSkin = -1; Sfx.Play("uiClick", 0.5f); }
            }
            // 中：预览
            var kd = Knives.All[shopSel];
            var pr = new Rect(430, 120, VW - 430 - 560, 470);
            GlowAt(new Vector2(pr.center.x, pr.center.y), pr.width * 1.1f, A(GOLD, 0.12f));
            if (shopRT != null) GUI.DrawTexture(pr, shopRT, ScaleMode.ScaleToFit, true);
            // 皮肤条
            int vs = shopSkin >= 0 ? shopSkin : Save.Skin(shopSel);
            var sr = new Rect(430, 600, VW - 430 - 560, 220);
            Panel(sr, 0.85f, CYAN);
            Label(new Rect(sr.x + 20, sr.y + 12, 300, 26), "<b>皮肤</b>  <color=#8890a4>点击预览</color>", sText);
            float sw = (sr.width - 40 - 5 * 10) / 6f;
            for (int s = 0; s < Knives.Skins.Length; s++)
            {
                var sk = Knives.Skins[s];
                var r = new Rect(sr.x + 20 + s * (sw + 10), sr.y + 48, sw, 150);
                bool sel = vs == s, own = Save.Owns(shopSel, s), eq = Save.Skin(shopSel) == s && Save.OwnsKnife(shopSel);
                bool hover = r.Contains(Event.current.mousePosition);
                Grad(r, new Color(0.08f, 0.1f, 0.16f, 0.95f), new Color(0.03f, 0.03f, 0.05f, 0.95f), 8);
                RRB(r, A(sel ? sk.edge : CYAN, sel ? 1 : hover ? 0.5f : 0.15f), sel ? 2 : 1, 8);
                // 色样：刀身 + 刃光
                var sw1 = new Rect(r.x + 12, r.y + 12, r.width - 24, 54);
                Grad(sw1, Color.Lerp(sk.blade, Color.white, 0.25f), sk.blade, 6);
                Fill(new Rect(sw1.x + 6, sw1.yMax - 12, sw1.width - 12, 4), sk.glow > 0 ? sk.edge : Color.Lerp(sk.blade, Color.white, 0.6f));
                if (sk.glow > 0) GlowAt(new Vector2(sw1.center.x, sw1.yMax - 10), sw1.width, A(sk.edge, 0.25f));
                RR(new Rect(sw1.x + 6, sw1.y + 8, 22, 22), sk.handle, 4); RR(new Rect(sw1.x + 32, sw1.y + 8, 14, 22), sk.accent, 4);
                Label(new Rect(r.x, r.y + 74, r.width, 26), sk.name, sCenter, Color.white);
                string tag = eq ? "<color=#3dffb0>使用中</color>" : own ? "<color=#a8b0c4>已拥有</color>" : "<color=#ffd04a>◆ " + Save.SkinPrice(shopSel, s) + "</color>";
                Label(new Rect(r.x, r.y + 104, r.width, 24), tag, sCenter);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { shopSkin = s; Sfx.Play("uiClick", 0.5f); }
            }
            // 右：详情 + 购买
            var dr = new Rect(VW - 520, 120, 460, 700);
            Panel(dr, 0.88f, GOLD);
            float x = dr.x + 24, w = dr.width - 48, y = dr.y + 20;
            Label(new Rect(x, y, w, 40), kd.name, sH1, GOLD, true); y += 44;
            Label(new Rect(x, y, w, 22), kd.style, sText, GameData.Hex(0xa8b0c4)); y += 30;
            Label(new Rect(x, y, w, 60), kd.desc, sText); y += 70;
            Fill(new Rect(x, y, w, 1), new Color(1, 1, 1, 0.08f)); y += 14;
            System.Action<string, MeleeAtk> Atk = (nm, a) =>
            {
                Label(new Rect(x, y, w, 24), "<b>" + nm + "</b>", sText); y += 26;
                string dmg = a.hits > 1 ? a.dmg + "×" + a.hits : a.dmg.ToString("0");
                StatRow(x, y, w, "伤害", a.dmg * a.hits / 140f, dmg, GameData.Hex(0xff8a5a)); y += 22;
                StatRow(x, y, w, "攻速", (1 / a.interval) / 3f, (1 / a.interval).ToString("0.0") + "/s", GameData.Hex(0xffd23d)); y += 22;
                StatRow(x, y, w, "距离", a.reach / 3.2f, a.reach.ToString("0.0") + "m", GameData.Hex(0x7af0ff)); y += 22;
                StatRow(x, y, w, "目标", a.targets / 3f, a.targets.ToString(), GameData.Hex(0x8a9cff)); y += 30;
            };
            Atk("轻击（" + Binds.Name(Act.Fire) + "）", kd.light);
            Atk("重击（" + Binds.Name(Act.Aim) + "）", kd.heavy);
            StatRow(x, y, w, "移速", (kd.moveMul - 1) / 0.15f, "+" + Mathf.RoundToInt((kd.moveMul - 1) * 100) + "%", GameData.Hex(0x3dffb0)); y += 40;
            Label(new Rect(x, y, w, 40), "伤害随强化（伤害倍率 / 暴击 / 吸血等）和层数提升。", sSmall, GameData.Hex(0x8890a4));
            // 按钮
            float by = dr.yMax - 140;
            bool ownK = Save.OwnsKnife(shopSel);
            if (!ownK)
            {
                bool can = Save.D.coins >= kd.price;
                if (Btn(new Rect(x, by, w, 56), "购买 " + kd.name + "   ◆ " + kd.price, true, can, GOLD))
                {
                    if (Save.Buy("k" + shopSel, kd.price)) { Save.D.knife = shopSel; Save.Write(); Sfx.Play("buy"); ShopToast("已购买并装备 " + kd.name); }
                    else { Sfx.Play("empty"); ShopToast("金币不足"); }
                }
            }
            else if (!Save.Owns(shopSel, vs))
            {
                int pr2 = Save.SkinPrice(shopSel, vs); bool can = Save.D.coins >= pr2;
                if (Btn(new Rect(x, by, w, 56), "购买皮肤「" + Knives.Skins[vs].name + "」  ◆ " + pr2, true, can, Knives.Skins[vs].edge))
                {
                    if (Save.Buy("k" + shopSel + "s" + vs, pr2)) { Save.D.skinOf[shopSel] = vs; Save.D.knife = shopSel; Save.Write(); Sfx.Play("buy"); ShopToast("已购买并使用皮肤 " + Knives.Skins[vs].name); }
                    else { Sfx.Play("empty"); ShopToast("金币不足"); }
                }
            }
            else
            {
                bool isEq = Save.D.knife == shopSel && Save.Skin(shopSel) == vs;
                if (Btn(new Rect(x, by, w, 56), isEq ? "已装备" : "装备", true, !isEq, GameData.Hex(0x3dffb0)) && !isEq)
                { Save.D.knife = shopSel; Save.D.skinOf[shopSel] = vs; Save.Write(); Sfx.Play("knifeDraw", 0.7f); ShopToast("已装备 " + kd.name + " · " + Knives.Skins[vs].name); }
            }
            if (Btn(new Rect(x, by + 70, w, 46), "返回")) { screen = UiScreen.Menu; shopSkin = -1; }
            if (shopMsgT > 0)
            {
                shopMsgT -= Time.unscaledDeltaTime;
                var mr = new Rect(VW / 2 - 220, VH - 70, 440, 40);
                RR(mr, new Color(0.05f, 0.08f, 0.12f, 0.92f * Mathf.Clamp01(shopMsgT * 2)), 8); RRB(mr, A(GOLD, 0.5f * Mathf.Clamp01(shopMsgT * 2)), 1, 8);
                Label(mr, shopMsg, sCenter, A(Color.white, Mathf.Clamp01(shopMsgT * 2)));
            }
        }
        void ShopToast(string m) { shopMsg = m; shopMsgT = 2.2f; }

        // ---------------- HUD：武器槽 + 近战面板 ----------------
        void DrawSlots(Rect r, CharDef c)
        {
            string[] names = { c.gun.name.Split(new[] { "「" }, System.StringSplitOptions.None)[0], MyKnife.name, "空" };
            float w = (r.width - 8) / 3;
            int[] order = { 0, 2, 1 };   // 显示顺序按默认键位：1 枪、2 空槽、3 刀
            for (int pi = 0; pi < 3; pi++)
            {
                int i = order[pi];
                var b = new Rect(r.x + pi * (w + 4), r.y, w, r.height);
                bool on = slot == i;
                RR(b, on ? A(Color.Lerp(c.color, Color.black, 0.5f), 0.85f) : new Color(0.03f, 0.04f, 0.07f, 0.6f), 6);
                RRB(b, A(on ? c.color : Color.white, on ? 0.9f : 0.12f), on ? 2 : 1, 6);
                Label(new Rect(b.x + 8, b.y, 22, b.height), "<b>" + Binds.Name(i == 0 ? Act.Slot1 : i == 1 ? Act.Slot2 : Act.Slot3) + "</b>", sSmall, on ? Color.white : GameData.Hex(0x8890a4));
                Label(new Rect(b.x + 26, b.y, b.width - 30, b.height), names[i], sSmall, on ? Color.white : GameData.Hex(i == 2 ? 0x5a6278 : 0xa8b0c4));
            }
        }
        void DrawMeleeHud(Rect ar, CharDef c)
        {
            Panel(ar, 0.7f, c.color);
            if (slot == 2)
            {
                Label(new Rect(ar.x + 16, ar.y + 12, 268, 26), "空槽（预留）", sText, GameData.Hex(0xa8b0c4));
                Label(new Rect(ar.x + 16, ar.y + 44, 268, 40), "暂未开放 · 按 " + Binds.Name(Act.Slot1) + " 切回主武器", sSmall, GameData.Hex(0x8890a4));
                return;
            }
            var k = MyKnife; var sk = Knives.Skins[Save.Skin(k.id)];
            Label(new Rect(ar.x + 16, ar.y + 8, 268, 22), sk.name + " · " + k.style, sSmall);
            Label(new Rect(ar.x + 16, ar.y + 26, 268, 40), "<b>" + k.name + "</b>", sH1, sk.glow > 0 ? Color.Lerp(sk.edge, Color.white, 0.4f) : Color.white, true);
            Label(new Rect(ar.x + 16, ar.y + 68, 268, 22), Binds.Name(Act.Fire) + " 轻击 " + k.light.dmg * k.light.hits + "　" + Binds.Name(Act.Aim) + " 重击 " + k.heavy.dmg * k.heavy.hits + "　移速 +" + Mathf.RoundToInt((k.moveMul - 1) * 100) + "%", sSmall, GameData.Hex(0xa8b0c4));
            float cdK = meleeCd > 0 ? Mathf.Clamp01(meleeCd / Mathf.Max(0.05f, swingDur)) : 0;
            Bar(new Rect(ar.x + 16, ar.yMax - 8, 268, 3), 1 - cdK, c.color, new Color(0, 0, 0, 0.4f), 2);
        }

        int settingsTab;
        // 画面与防晕：滑条改了马上生效（镜头代码每 0.5 秒读一次）
        void DrawComfort(Rect r, bool inGame)
        {
            float y = r.y + 76, lx = r.x + 40, sx = r.x + 330, sw = 300;
            System.Func<string, string, float, float, float, float> Row = (name, val, v, lo, hi) =>
            {
                RR(new Rect(r.x + 30, y - 6, r.width - 60, 40), new Color(1, 1, 1, 0.03f), 8);
                Label(new Rect(lx, y, 280, 26), name, sText);
                Label(new Rect(sx + sw + 20, y, 120, 26), "<b>" + val + "</b>", sText);
                float nv = Slider(new Rect(sx, y + 4, sw, 18), v, lo, hi, CYAN);
                y += 46; return nv;
            };
            System.Func<float, string> Pc = v => Mathf.RoundToInt(v * 100) + "%";
            float nf = Row("视野 FOV（越大越不容易晕）", Mathf.RoundToInt(fov).ToString(), fov, 70, 110);
            if (Mathf.Abs(nf - fov) > 0.01f) { fov = nf; PlayerPrefs.SetFloat("rift_fov", fov); }
            float nb = Row("亮度", Pc(PostFX.Bright), PostFX.Bright, 0.6f, 1.8f);
            if (Mathf.Abs(nb - PostFX.Bright) > 0.001f) PostFX.Bright = nb;
            float v;
            v = Row("动态模糊强度（转视角时画面更顺）", Comfort.Blur ? Pc(Comfort.BlurAmt) : "关", Comfort.BlurAmt, 0, 1); if (Mathf.Abs(v - Comfort.BlurAmt) > 0.001f) { Comfort.BlurAmt = v; Comfort.Blur = v > 0.01f; }
            v = Row("走路镜头晃动 / 落地下沉", Pc(Comfort.Bob), Comfort.Bob, 0, 1); if (Mathf.Abs(v - Comfort.Bob) > 0.001f) Comfort.Bob = v;
            v = Row("屏幕震动（受击 / 爆炸 / 开火）", Pc(Comfort.Shake), Comfort.Shake, 0, 1); if (Mathf.Abs(v - Comfort.Shake) > 0.001f) Comfort.Shake = v;
            v = Row("武器摆动", Pc(Comfort.Sway), Comfort.Sway, 0, 1); if (Mathf.Abs(v - Comfort.Sway) > 0.001f) Comfort.Sway = v;
            v = Row("冲刺 / 开火时视野缩放", Pc(Comfort.FovFx), Comfort.FovFx, 0, 1); if (Mathf.Abs(v - Comfort.FovFx) > 0.001f) Comfort.FovFx = v;
            v = Row("冲刺 / 横移镜头侧倾", Pc(Comfort.Tilt), Comfort.Tilt, 0, 1); if (Mathf.Abs(v - Comfort.Tilt) > 0.001f) Comfort.Tilt = v;
            y += 6;
            if (Btn(new Rect(r.x + 30, y, 280, 46), "动态模糊：" + (Comfort.Blur ? "开" : "关"))) { Comfort.Blur = !Comfort.Blur; if (Comfort.Blur && Comfort.BlurAmt < 0.05f) Comfort.BlurAmt = Comfort.DefBlur; Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.x + 325, y, 280, 46), "准星中心点常驻：" + (Comfort.Dot ? "开" : "关"))) { Comfort.Dot = !Comfort.Dot; Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.x + 620, y, 290, 46), "敌人描边：" + (Binds.EnemyOutline ? "开" : "关"))) { Binds.EnemyOutline = !Binds.EnemyOutline; outlineDirty = true; Sfx.Play("uiClick", 0.6f); }
            y += 62;
            Label(new Rect(r.x + 30, y, r.width - 60, 48), "<color=#8890a4>容易晕 3D：把视野调到 90 以上、关掉镜头晃动和侧倾、打开中心点。帧率忽高忽低也会晕，画面卡的话先降低画质。</color>", sSmall);
            float by = r.yMax - 76;
            if (Btn(new Rect(r.x + 30, by, 260, 50), "一键防晕预设", true, false, GOLD)) { fov = Comfort.ApplyPreset(); PlayerPrefs.SetFloat("rift_fov", fov); Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.x + 305, by, 220, 50), "恢复默认")) { Comfort.ResetDefaults(); fov = Comfort.DefFov; PlayerPrefs.SetFloat("rift_fov", fov); Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.xMax - 250, by, 220, 50), "返回", true, true)) { bindingAct = -1; if (inGame) settingsOpen = false; else screen = UiScreen.Menu; }
        }

        // ---------------- 设置：键位 + 常用滑条 ----------------
        void DrawSettings(bool inGame)
        {
            Grad(new Rect(0, 0, VW, VH), new Color(0, 0.005f, 0.02f, inGame ? 0.55f : 0.8f), new Color(0, 0, 0.01f, inGame ? 0.8f : 0.95f), 0);
            var r = new Rect(VW / 2 - 470, 50, 940, 800);
            Panel(r, 0.96f);
            Label(new Rect(r.x + 30, r.y + 18, 400, 40), "设置", sH1, Color.white, true);
            if (Btn(new Rect(r.x + 220, r.y + 18, 200, 40), "键位与声音", false, settingsTab == 0)) { settingsTab = 0; bindingAct = -1; }
            if (Btn(new Rect(r.x + 430, r.y + 18, 220, 40), "画面与防晕", false, settingsTab == 1)) { settingsTab = 1; bindingAct = -1; }
            if (settingsTab == 1) { DrawComfort(r, inGame); return; }
            float y = r.y + 70;
            // 滑条
            Label(new Rect(r.x + 30, y, 200, 26), "鼠标灵敏度  <b>" + sens.ToString("0.00") + "</b>", sText);
            float ns = Slider(new Rect(r.x + 240, y + 4, 200, 18), sens, 0.1f, 4f, CYAN);
            if (Mathf.Abs(ns - sens) > 0.0001f) { sens = ns; PlayerPrefs.SetFloat("rift_sens", sens); }
            Label(new Rect(r.x + 480, y, 200, 26), "视野 FOV  <b>" + Mathf.RoundToInt(fov) + "</b>", sText);
            float nf = Slider(new Rect(r.x + 680, y + 4, 220, 18), fov, 70, 110, CYAN);
            if (Mathf.Abs(nf - fov) > 0.01f) { fov = nf; PlayerPrefs.SetFloat("rift_fov", fov); }
            y += 40;
            Label(new Rect(r.x + 30, y, 200, 26), "音效音量  <b>" + Mathf.RoundToInt(Sfx.volume * 100) + "%</b>", sText);
            float nv = Slider(new Rect(r.x + 240, y + 4, 200, 18), Sfx.volume, 0, 1, CYAN);
            if (Mathf.Abs(nv - Sfx.volume) > 0.001f) { Sfx.volume = nv; PlayerPrefs.SetFloat("rift_vol", nv); }
            Label(new Rect(r.x + 480, y, 200, 26), "亮度  <b>" + Mathf.RoundToInt(PostFX.Bright * 100) + "%</b>", sText);
            float nb = Slider(new Rect(r.x + 680, y + 4, 220, 18), PostFX.Bright, 0.6f, 1.8f, CYAN);
            if (Mathf.Abs(nb - PostFX.Bright) > 0.001f) PostFX.Bright = nb;
            y += 40;
            Label(new Rect(r.x + 30, y, 200, 26), "音乐音量  <b>" + Mathf.RoundToInt(Music.volume * 100) + "%</b>", sText);
            float nm = Slider(new Rect(r.x + 240, y + 4, 200, 18), Music.volume, 0, 1, CYAN);
            if (Mathf.Abs(nm - Music.volume) > 0.001f) { Music.volume = nm; PlayerPrefs.SetFloat("rift_music", nm); }
            y += 46;
            Fill(new Rect(r.x + 30, y, r.width - 60, 1), new Color(1, 1, 1, 0.08f)); y += 12;
            Label(new Rect(r.x + 30, y, r.width - 60, 26), "<b>键位</b>  <color=#8890a4>点击右侧按键后按下新键（Esc 取消）。救援与检视可以设成同一个键：附近有倒地队友时按住是救援，否则轻按是检视。</color>", sSmall);
            y += 34;
            var acts = Binds.Order;
            int half = (acts.Length + 1) / 2;
            for (int i = 0; i < acts.Length; i++)
            {
                int col = i / half, row = i % half;
                var rr = new Rect(r.x + 30 + col * 450, y + row * 50, 430, 42);
                RR(rr, new Color(1, 1, 1, 0.03f), 8);
                Label(new Rect(rr.x + 14, rr.y + 9, 220, 26), Binds.Label(acts[i]), sText);
                bool cap = bindingAct == (int)acts[i];
                var kb = new Rect(rr.xMax - 170, rr.y + 4, 160, 34);
                string kn = cap ? "按下新键…" : Binds.Name(acts[i]);
                if (Btn(kb, kn, false, cap, cap ? GOLD : CYAN)) { bindingAct = (int)acts[i]; Sfx.Play("uiClick", 0.5f); }
            }
            float by = r.yMax - 76;
            if (Btn(new Rect(r.x + 30, by, 200, 50), "恢复默认键位")) { Binds.ResetAll(); bindingAct = -1; Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.x + 245, by, 200, 50), "蹲下方式：" + (Binds.CrouchToggle ? "切换" : "按住"))) { Binds.CrouchToggle = !Binds.CrouchToggle; crouchOn = false; Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.x + 460, by, 200, 50), "敌人描边：" + (Binds.EnemyOutline ? "开" : "关"))) { Binds.EnemyOutline = !Binds.EnemyOutline; outlineDirty = true; Sfx.Play("uiClick", 0.6f); }
            if (Btn(new Rect(r.xMax - 250, by, 220, 50), "返回", true, true)) { bindingAct = -1; if (inGame) settingsOpen = false; else screen = UiScreen.Menu; }
        }
    }
}
