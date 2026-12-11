// 裂隙小队 · PVP 界面：房间选队、HUD（比分 / 计时 / 金钱 / 护甲 / Q E）、购买菜单、计分板、击杀信息、比赛结算。
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    public partial class Game
    {
        static readonly Color MONEY = new Color(0.45f, 1f, 0.55f);
        int buyHover = -1;

        // ================= 房间 =================
        void DrawPvpLobby()
        {
            var L = latest; var pv = L.pv; var mode = (PvpMode)pv.mode;
            Grad(new Rect(0, 0, VW, VH), new Color(0.01f, 0.01f, 0.03f, 0.35f), new Color(0.01f, 0.01f, 0.03f, 0.9f), 0);
            bool amHost = L.host == myId;
            float lx = 50;
            Label(new Rect(lx, 22, 900, 50), "<b>PVP 房间</b>  <color=#8890a4>·</color>  " + GameData.PvpModeNames[(int)mode] + "  <color=#8890a4>·</color>  " + GameData.PvpMapNames[pv.map], sH1, Color.white, true);
            // 连接信息
            var info = new Rect(lx, 78, 980, host != null && host.Online ? 64 : 40);
            RR(info, new Color(0.03f, 0.05f, 0.09f, 0.75f), 8);
            if (host != null && host.Online)
            {
                if (ipCache == null || Time.unscaledTime - ipCacheT > 10) { ipCache = HostSession.LocalIPs(); ipCacheT = Time.unscaledTime; }
                DrawRoomCode(new Rect(info.x + 16, info.y + 4, 700, 32));
                Label(new Rect(info.x + 16, info.y + 38, info.width - 30, 24), "局域网也可以填 IP：<color=#7af0ff>" + (ipCache.Count > 0 ? string.Join("  /  ", ipCache.ToArray()) : "?") + "</color>（端口 " + HostSession.Port + "）· 最多 10 人", sSmall);
            }
            else Label(new Rect(info.x + 16, info.y + 9, info.width - 30, 24), "已加入房间 · 选择你的队伍和角色，等待房主开始", sSmall);

            // 模式 / 地图（房主可改）
            float y = host != null && host.Online ? 154 : 132;
            Label(new Rect(lx, y + 8, 60, 24), "模式", sText, GameData.Hex(0x8890a4));
            for (int i = 1; i <= 3; i++)
            {
                bool sel = (int)mode == i; var r = new Rect(lx + 60 + (i - 1) * 190, y, 180, 40);
                if (amHost) { if (Btn(r, GameData.PvpModeNames[i], false, sel, sel ? CYAN : (Color?)null)) Send(new ClientMsg { t = Msg.PvpCfg, c = i, i = pv.map }); }
                else { RR(r, sel ? A(CYAN, 0.25f) : new Color(1, 1, 1, 0.05f), 8); Label(r, GameData.PvpModeNames[i], sCenter, sel ? Color.white : GameData.Hex(0x8890a4)); }
            }
            if (amHost && Btn(new Rect(lx + 640, y, 180, 40), "改回肉鸽合作")) Send(new ClientMsg { t = Msg.PvpCfg, c = 0, i = 0 });
            y += 52;
            Label(new Rect(lx, y + 8, 60, 24), "地图", sText, GameData.Hex(0x8890a4));
            for (int i = 0; i < GameData.PvpMapNames.Length; i++)
            {
                bool sel = pv.map == i; var r = new Rect(lx + 60 + i * 190, y, 180, 40);
                if (amHost) { if (Btn(r, GameData.PvpMapNames[i], false, sel, sel ? GOLD : (Color?)null)) Send(new ClientMsg { t = Msg.PvpCfg, c = (int)mode, i = i }); }
                else { RR(r, sel ? A(GOLD, 0.25f) : new Color(1, 1, 1, 0.05f), 8); Label(r, GameData.PvpMapNames[i], sCenter, sel ? Color.white : GameData.Hex(0x8890a4)); }
            }
            Label(new Rect(lx + 640, y + 10, 400, 22), GameData.PvpMapDesc[pv.map], sSmall, GameData.Hex(0xa8b0c4));
            y += 60;

            // 队伍栏
            int cols = mode == PvpMode.FFA ? 1 : 2;
            float cw = mode == PvpMode.FFA ? 640 : 480, ch = 330;
            for (int c = 0; c < cols; c++)
            {
                int team = c + 1;
                var r = new Rect(lx + c * (cw + 20), y, cw, ch);
                Color tc = mode == PvpMode.FFA ? GOLD : GameData.TeamColors[team];
                Panel(r, 0.8f, tc);
                int cap = mode == PvpMode.Duel ? 1 : mode == PvpMode.FFA ? 10 : 5;
                var members = L.players.Where(p => p.team == team).ToList();
                Label(new Rect(r.x + 18, r.y + 12, 300, 30), "<b>" + (mode == PvpMode.FFA ? "参战玩家" : GameData.TeamNames[team]) + "</b>  <color=#8890a4>" + members.Count + "/" + cap + "</color>", sH2, tc);
                var me0 = me;
                if (me0 != null && me0.team != team && members.Count < cap && Btn(new Rect(r.xMax - 128, r.y + 10, 112, 34), "加入", false, true, tc)) Send(new ClientMsg { t = Msg.Team, i = team });
                for (int i = 0; i < members.Count; i++)
                {
                    var p = members[i];
                    var pr = mode == PvpMode.FFA ? new Rect(r.x + 16 + (i % 2) * 308, r.y + 54 + (i / 2) * 52, 300, 46) : new Rect(r.x + 16, r.y + 54 + i * 52, cw - 32, 46);
                    DrawLobbyRow(pr, p, tc, amHost, mode);
                }
            }
            // 观战席
            var spec = L.players.Where(p => p.team == 0).ToList();
            var sr = new Rect(lx, y + ch + 14, cols == 1 ? 640 : 980, 92);
            Panel(sr, 0.7f);
            Label(new Rect(sr.x + 16, sr.y + 8, 300, 26), "<b>观战</b>  <color=#8890a4>" + spec.Count + "</color>", sText);
            if (me != null && me.team != 0 && Btn(new Rect(sr.xMax - 128, sr.y + 6, 112, 30), "去观战")) Send(new ClientMsg { t = Msg.Team, i = 0 });
            for (int i = 0; i < spec.Count; i++) DrawLobbyRow(new Rect(sr.x + 16 + i * 236, sr.y + 40, 228, 44), spec[i], GameData.TeamColors[0], amHost, mode);

            // 角色（右侧）：PVP 里角色决定 Q / E 技能
            float rx = VW - 540;
            Label(new Rect(rx, 132, 400, 26), "选择角色（决定 Q 投掷物 和 E 签名技能）", sSmall, GameData.Hex(0x8890a4));
            int myC = me != null ? me.c : selChar;
            for (int i = 0; i < GameData.Chars.Length; i++)
            {
                int ci = i; var r = new Rect(rx + (i % 3) * 166, 160 + (i / 3) * 80, 156, 70);
                if (CharTile(r, GameData.Chars[i], myC == i)) { selChar = ci; PlayerPrefs.SetInt("rift_char", ci); Send(new ClientMsg { t = Msg.Char, c = ci }); }
            }
            DrawKit(new Rect(rx, 330, 490, 250), myC);
            // 规则摘要
            var rr = new Rect(rx, 592, 490, 150);
            Panel(rr, 0.7f);
            string rules = mode == PvpMode.FFA
                ? "· 各自为战，先拿 25 杀或 8 分钟后击杀最多者获胜\n· 武器免费，随时按 B 换枪；阵亡 2.5 秒后复活，出生保护 2 秒\n· 不能用投掷物（Q），签名技能（E）冷却 30 秒"
                : "· 每回合 15 秒购买时间（按 B），" + (mode == PvpMode.Duel ? "先赢 5 回合" : "先赢 7 回合") + "获胜，打满一半换边重置经济\n· 起始 $800，赢 $3250，输 $1400 起（连败递增至 $3400）\n· 击杀奖励按武器不同；阵亡会丢掉身上的武器\n· E 每回合免费一次，Q 投掷物需要购买";
            Label(new Rect(rr.x + 16, rr.y + 12, rr.width - 32, rr.height - 20), rules, sSmall);

            // 开始 / 离开
            float by = VH - 120;
            string why = PvpStartBlock(L, mode);
            if (amHost)
            {
                if (why == null) { if (Btn(new Rect(rx + 60, by, 370, 60), "开始比赛", true, true, GOLD)) Send(new ClientMsg { t = Msg.Start }); }
                else { RR(new Rect(rx + 60, by, 370, 60), new Color(1, 1, 1, 0.06f), 10); Label(new Rect(rx + 60, by, 370, 60), why, sCenter, GameData.Hex(0x8890a4)); }
            }
            else Label(new Rect(rx + 60, by, 370, 60), "等待房主开始…", sCenter, GameData.Hex(0xa8b0c4));
            if (Btn(new Rect(rx + 145, by + 70, 200, 40), "离开房间")) ToMenu("");
        }
        static string PvpStartBlock(Snapshot L, PvpMode mode)
        {
            int a = L.players.Count(p => p.team == 1), b = L.players.Count(p => p.team == 2);
            if (mode == PvpMode.FFA) return a >= 2 ? null : "至少需要 2 名参战玩家";
            if (a < 1 || b < 1) return "两边各需要至少 1 人";
            return null;
        }
        void DrawLobbyRow(Rect r, PlayerState p, Color tc, bool amHost, PvpMode mode)
        {
            var pc = GameData.Chars[Mathf.Clamp(p.c, 0, GameData.Chars.Length - 1)];
            Grad(r, A(Color.Lerp(tc, Color.black, 0.72f), 0.9f), new Color(0.02f, 0.03f, 0.05f, 0.9f), 8);
            RRB(r, A(tc, p.id == myId ? 0.9f : 0.3f), p.id == myId ? 2 : 1, 8);
            Fill(new Rect(r.x + 8, r.y + 10, 3, r.height - 20), pc.color);
            Label(new Rect(r.x + 18, r.y + 4, r.width - 20, 22), "<b>" + p.n + "</b>" + (p.id == latest.host ? "  <color=#ffd23d>房主</color>" : "") + (p.id == myId ? "  <color=#7af0ff>你</color>" : ""), sText);
            Label(new Rect(r.x + 18, r.y + 24, r.width - 20, 20), "<color=#" + Hx(pc.color) + ">" + pc.name + "</color> · " + GameData.Kits[pc.id].qName + " / " + GameData.Kits[pc.id].eName, sTiny);
            if (amHost && p.id != myId && r.width > 260)
            {
                float bx = r.xMax - 8;
                int[] opts = mode == PvpMode.FFA ? new[] { 0, 1 } : new[] { 0, 1, 2 };
                foreach (int t in opts.Reverse())
                {
                    if (t == p.team) continue;
                    bx -= 60;
                    if (Btn(new Rect(bx, r.y + 8, 56, 30), t == 0 ? "观战" : mode == PvpMode.FFA ? "参战" : GameData.TeamNames[t], false, false, GameData.TeamColors[t])) Send(new ClientMsg { t = Msg.Team, c = p.id, i = t });
                }
            }
        }
        void DrawKit(Rect r, int cid0)
        {
            var c = GameData.Chars[Mathf.Clamp(cid0, 0, GameData.Chars.Length - 1)]; var k = GameData.Kits[c.id];
            Panel(r, 0.82f, c.color);
            Label(new Rect(r.x + 18, r.y + 12, r.width - 36, 30), "<b>" + c.name + "</b>  <color=#8890a4>" + c.title + "</color>", sH2, c.color);
            KitRow(new Rect(r.x + 16, r.y + 52, r.width - 32, 90), Binds.Name(Act.Skill), k.qName, "$" + k.qPrice + (k.qMax > 1 ? " · 最多 " + k.qMax + " 个" : ""), k.qDesc, c.color);
            KitRow(new Rect(r.x + 16, r.y + 148, r.width - 32, 90), Binds.Name(Act.Skill2), k.eName, "每回合免费 1 次", k.eDesc, c.color);
        }
        void KitRow(Rect r, string key, string name, string sub, string desc, Color col)
        {
            RR(r, A(col, 0.08f), 8); RRB(r, A(col, 0.3f), 1, 8);
            var kr = new Rect(r.x + 10, r.y + 10, 34, 34);
            RR(kr, col, 6); Label(kr, "<b>" + key + "</b>", sCenter, Color.black);
            Label(new Rect(r.x + 54, r.y + 8, r.width - 60, 24), "<b>" + name + "</b>  <color=#a8b0c4>" + sub + "</color>", sText, col);
            Label(new Rect(r.x + 54, r.y + 34, r.width - 62, 54), desc, sSmall);
        }

        // ================= 游戏内 =================
        void DrawPvpInGame(float dt)
        {
            var L = latest; var pv = L.pv; var mode = (PvpMode)pv.mode;
            float cx = VW / 2, cy = VH / 2;
            DrawPvpWorld(dt);
            // 狙击镜
            if (scopeOn)
            {
                float sz = VH;
                Fill(new Rect(0, 0, cx - sz / 2 + 1, VH), Color.black);
                Fill(new Rect(cx + sz / 2 - 1, 0, VW - cx - sz / 2 + 1, VH), Color.black);
                GUI.DrawTexture(new Rect(cx - sz / 2, 0, sz, sz), texScope);
                RR(new Rect(cx - 1.5f, cy - 1.5f, 3, 3), new Color(1, 0.2f, 0.2f, 0.95f), 1.5f);
            }
            if (opticOn > 0) DrawOptic(cx, cy, opticOn);
            // 受击方向
            for (int i = hurtDirs.Count - 1; i >= 0; i--)
            {
                var h = hurtDirs[i]; h.t -= dt;
                if (h.t <= 0) { hurtDirs.RemoveAt(i); continue; }
                float rel = (h.a - yaw) * Mathf.Rad2Deg; var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(rel, new Vector2(cx * S, cy * S));
                float a = Mathf.Clamp01(h.t);
                GlowAt(new Vector2(cx, cy - 170), 120, new Color(1, 0.1f, 0.1f, a * 0.35f));
                RR(new Rect(cx - 50, cy - 172, 100, 7), new Color(1, 0.25f, 0.2f, a), 3.5f);
                GUI.matrix = m;
            }
            DrawPvpCrosshair(dt);
            DrawPvpTop(L, pv, mode);
            DrawKillFeed();
            DrawPvpBottom(dt, L, mode);
            // 横幅
            if (bannerT > 0)
            {
                bannerT -= dt;
                float a = Mathf.Clamp01(bannerT * 2) * Mathf.Clamp01((3 - bannerT) * 4);
                var gold = new Color(1, 0.85f, 0.35f, a);
                GlowAt(new Vector2(cx, 225), 700, new Color(1, 0.6f, 0.2f, a * 0.1f));
                Fill(new Rect(cx - 300, 192, 600, 1), A(gold, a * 0.6f)); Fill(new Rect(cx - 300, 260, 600, 1), A(gold, a * 0.6f));
                Label(new Rect(0, 196, VW, 60), bannerText, sCenterBig, gold, true);
                if (!string.IsNullOrEmpty(bannerSub)) Label(new Rect(0, 264, VW, 30), bannerSub, sCenter, new Color(1, 1, 1, a), true);
            }
            // 消息
            float fy = VH - 360;
            for (int i = feed.Count - 1; i >= 0; i--) { feed[i].t -= dt; if (feed[i].t <= 0) feed.RemoveAt(i); }
            foreach (var f in feed) { float a = Mathf.Clamp01(f.t); Label(new Rect(20, fy, 560, 24), f.text, sSmall, new Color(0.9f, 0.95f, 1, a), true); fy += 24; }
            // 闪光致盲（盖在所有 HUD 上）
            if (pvpBlind > 0)
            {
                float a = Mathf.Clamp01(pvpBlind / 0.9f);
                Fill(new Rect(0, 0, VW, VH), new Color(1, 1, 1, a));
            }
            if (L.ph == Phase.MatchEnd) { DrawMatchEnd(L, pv, mode); return; }
            if (buyOpen) DrawBuyMenu(mode);
            else if (pauseOpen && settingsOpen) DrawSettings(true);
            else if (pauseOpen) DrawPause();
            else if (!locked && (L.ph == Phase.Round || L.ph == Phase.Buy || L.ph == Phase.RoundEnd))
            {
                Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.35f));
                var r = new Rect(cx - 220, cy + 50, 440, 50);
                RR(r, new Color(0.03f, 0.05f, 0.09f, 0.9f), 10); RRB(r, A(CYAN, 0.5f), 1, 10);
                Label(r, "点击屏幕回到战斗（Esc 打开菜单）", sCenter);
                if (GUI.Button(new Rect(0, 0, VW, VH), GUIContent.none, GUIStyle.none)) Lock();
            }
            if (showTab && !pauseOpen && !buyOpen) DrawPvpScoreboard(L, pv, mode);
        }

        void DrawPvpWorld(float dt)
        {
            // 伤害数字
            for (int i = dmgNums.Count - 1; i >= 0; i--)
            {
                var d = dmgNums[i]; d.t += dt;
                if (d.t > 0.8f) { dmgNums.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(d.p + Vector3.up * d.t * 0.8f);
                if (sp.z <= 0) continue;
                float a = 1 - Mathf.Clamp01((d.t - 0.5f) / 0.3f);
                var col = d.head ? new Color(1, 0.35f, 0.3f, a) : new Color(1, 1, 1, a);
                sNum.fontSize = d.head ? 22 : 17;
                Outline(new Rect(sp.x / S - 60, (UnityEngine.Screen.height - sp.y) / S - 16, 120, 32), d.v.ToString(), sNum, col, new Color(0, 0, 0, a * 0.8f), 1.5f);
            }
            sNum.fontSize = 18;
            if (me == null) return;
            // 队友名字 + 被标记的敌人
            foreach (var p in latest.players)
            {
                if (p.dead || p.id == myId) continue;
                bool mate = IsMate(p);
                bool rev = revealedEnemies.Any(q => q.id == p.id);
                if (!mate && !rev) continue;
                var wp = PlayerPos(p.id) + Vector3.up * 2.15f;
                var sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0) continue;
                float x = sp.x / S, y = (UnityEngine.Screen.height - sp.y) / S;
                if (mate)
                {
                    var tc = GameData.TeamColors[p.team];
                    float dist = Vector3.Distance(wp, pos);
                    float a = Mathf.Clamp01(1.3f - dist / 60);
                    var m = GUI.matrix; GUIUtility.RotateAroundPivot(45, new Vector2(x * S, y * S));
                    RR(new Rect(x - 5, y - 5, 10, 10), A(tc, 0.9f), 2); GUI.matrix = m;
                    if (dist < 35) Label(new Rect(x - 80, y - 30, 160, 20), p.n, sTiny, A(tc, a), true);
                }
                else
                {
                    float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 12);
                    GlowAt(new Vector2(x, y + 20), 60, new Color(1, 0.1f, 0.1f, 0.35f * pulse));
                    var m = GUI.matrix; GUIUtility.RotateAroundPivot(45, new Vector2(x * S, (y + 20) * S));
                    RRB(new Rect(x - 12, y + 8, 24, 24), new Color(1, 0.2f, 0.2f, pulse), 2.5f, 3); GUI.matrix = m;
                }
            }
            // 购买区提示
            if (latest.ph == Phase.Buy && me.team > 0 && map != null)
            {
                var bz = Sim.BuyZone(map, me.team);
                var sp = cam.WorldToScreenPoint(bz + Vector3.up * 0.2f);
                _ = sp;
            }
        }

        void DrawPvpCrosshair(float dt)
        {
            float cx = VW / 2, cy = VH / 2;
            var w = CurWeapon;
            if (me != null && Alive && !scopeOn && opticOn == 0 && (latest.ph == Phase.Round || latest.ph == Phase.Buy))
            {
                float gap;
                if (w != null) gap = 4 + PvpSpread(w) * 520 + recoil * 4;
                else gap = 8;
                if (w != null && w.kind == GunKind.Sniper && !ads) gap = 0;
                gap = Mathf.Min(gap, 70);
                var col = new Color(0.55f, 1f, 0.6f, 0.95f); var sh = new Color(0, 0, 0, 0.6f);
                float len = 7, th = 2;
                System.Action<Rect> L2 = rr => { RR(new Rect(rr.x - 1, rr.y - 1, rr.width + 2, rr.height + 2), sh, 1.5f); RR(rr, col, 1); };
                if (w == null || !(w.kind == GunKind.Sniper && !ads))
                {
                    L2(new Rect(cx - gap - len, cy - th / 2, len, th)); L2(new Rect(cx + gap, cy - th / 2, len, th));
                    L2(new Rect(cx - th / 2, cy - gap - len, th, len)); L2(new Rect(cx - th / 2, cy + gap, th, len));
                }
                RR(new Rect(cx - 1, cy - 1, 2, 2), col, 1);
            }
            if (cfDot && me != null && Alive && !scopeOn) { RR(new Rect(cx - 3, cy - 3, 6, 6), new Color(0, 0, 0, 0.6f), 3); RR(new Rect(cx - 2, cy - 2, 4, 4), new Color(1, 1, 1, 0.95f), 2); }   // 防晕：中心点常驻
            hitPop = Mathf.Max(0, hitPop - dt * 6);
            if (hitmarkerT > 0)
            {
                float a = Mathf.Clamp01(hitmarkerT * 4);
                var col = hitmarkerHead ? new Color(1, 0.3f, 0.25f, a) : new Color(1, 1, 1, a);
                float s = 1 + hitPop * 0.5f, inner = 6 * s, len = (hitmarkerHead ? 11 : 8) * s;
                var m = GUI.matrix; GUIUtility.RotateAroundPivot(45, new Vector2(cx * S, cy * S));
                RR(new Rect(cx - inner - len, cy - 1.5f, len, 3), col, 1.5f); RR(new Rect(cx + inner, cy - 1.5f, len, 3), col, 1.5f);
                RR(new Rect(cx - 1.5f, cy - inner - len, 3, len), col, 1.5f); RR(new Rect(cx - 1.5f, cy + inner, 3, len), col, 1.5f);
                GUI.matrix = m; hitmarkerT -= dt;
            }
            if (killMarkT > 0)
            {
                killMarkT -= dt;
                float k = 1 - killMarkT / 0.45f, a = Mathf.Clamp01(killMarkT * 4), rad = 14 + k * 26;
                RRB(new Rect(cx - rad, cy - rad, rad * 2, rad * 2), new Color(1, 0.25f, 0.25f, a * 0.8f), 2.5f, rad);
            }
        }

        void DrawPvpTop(Snapshot L, PvpSnap pv, PvpMode mode)
        {
            float cx = VW / 2;
            int secs = Mathf.CeilToInt(pv.timer);
            string tm = (secs / 60) + ":" + (secs % 60).ToString("00");
            bool lowT = L.ph == Phase.Round && pv.timer < 10;
            if (mode == PvpMode.FFA)
            {
                var r = new Rect(cx - 170, 12, 340, 56);
                Grad(r, new Color(0.06f, 0.08f, 0.14f, 0.85f), new Color(0.02f, 0.03f, 0.06f, 0.85f), 12);
                sHuge.fontSize = 30; sHuge.alignment = TextAnchor.MiddleCenter;
                Label(new Rect(r.x, r.y, r.width, 40), tm, sHuge, lowT ? GameData.Hex(0xff6a6a) : Color.white, true);
                var top = L.players.Where(p => p.team > 0).OrderByDescending(p => p.k).FirstOrDefault();
                Label(new Rect(r.x, r.y + 34, r.width, 22), "领先：" + (top != null ? top.n + " " + top.k : "-") + "  ·  目标 " + pv.killTo + " 杀  ·  你 " + (me != null ? me.k : 0), sTiny, GameData.Hex(0xa8b0c4));
                return;
            }
            var tr = new Rect(cx - 210, 10, 420, 64);
            Grad(tr, new Color(0.06f, 0.08f, 0.14f, 0.85f), new Color(0.02f, 0.03f, 0.06f, 0.85f), 12);
            var ca = GameData.TeamColors[1]; var cb = GameData.TeamColors[2];
            sHuge.fontSize = 40; sHuge.alignment = TextAnchor.MiddleCenter;
            Label(new Rect(tr.x + 10, tr.y + 4, 110, 56), pv.scoreA.ToString(), sHuge, ca, true);
            Label(new Rect(tr.xMax - 120, tr.y + 4, 110, 56), pv.scoreB.ToString(), sHuge, cb, true);
            sHuge.fontSize = 28;
            string mid = L.ph == Phase.Buy ? "购买 " + secs : L.ph == Phase.RoundEnd ? "—" : tm;
            Label(new Rect(cx - 90, tr.y + 2, 180, 40), mid, sHuge, L.ph == Phase.Buy ? MONEY : lowT ? GameData.Hex(0xff6a6a) : Color.white, true);
            Label(new Rect(cx - 90, tr.y + 40, 180, 20), "第 " + pv.round + " 回合 · 先赢 " + pv.winTo, sTiny, GameData.Hex(0x8890a4));
            // 两边存活人头
            int ai = 0, bi = 0;
            foreach (var p in L.players.Where(q => q.team > 0))
            {
                bool A1 = p.team == 1; int idx = A1 ? ai++ : bi++;
                var pr = A1 ? new Rect(tr.x - 34 - idx * 30, tr.y + 18, 26, 26) : new Rect(tr.xMax + 8 + idx * 30, tr.y + 18, 26, 26);
                var tc = A1 ? ca : cb;
                RR(pr, p.dead ? new Color(0.15f, 0.15f, 0.18f, 0.8f) : A(Color.Lerp(tc, Color.black, 0.2f), 0.95f), 6);
                RRB(pr, A(tc, p.dead ? 0.3f : 1), 1.5f, 6);
                Label(pr, p.dead ? "✕" : p.n.Substring(0, 1), sCenter, p.dead ? GameData.Hex(0x5a6070) : Color.white);
            }
            if (me != null && me.team == 0) Label(new Rect(cx - 200, 80, 400, 22), "你在观战席", sCenter, GameData.Hex(0x8890a4), true);
        }

        void DrawKillFeed()
        {
            float y = 90, rx = VW - 20;
            foreach (var k in killFeed)
            {
                float a = Mathf.Clamp01(k.t);
                string txt = (k.killer != "" ? "<color=#" + Hx(k.kc) + ">" + k.killer + "</color>  " : "") + "<color=#c8d0e0>[" + k.weapon + (k.head ? " · 爆头" : "") + "]</color>  <color=#" + Hx(k.vc) + ">" + k.victim + "</color>";
                float w = sText.CalcSize(new GUIContent(StripColor(txt))).x + 28;
                var r = new Rect(rx - w, y, w, 28);
                RR(r, (k.mine || k.meDied) ? new Color(0.35f, 0.06f, 0.06f, 0.75f * a) : new Color(0.02f, 0.03f, 0.06f, 0.6f * a), 6);
                if (k.mine) RRB(r, new Color(1, 0.3f, 0.3f, a), 1.5f, 6);
                Label(new Rect(r.x + 14, r.y + 3, w, 24), txt, sText, new Color(1, 1, 1, a));
                y += 32;
            }
        }

        void DrawPvpBottom(float dt, Snapshot L, PvpMode mode)
        {
            if (me == null) return;
            float cx = VW / 2, cy = VH / 2;
            var cdef = GameData.Chars[Mathf.Clamp(me.c, 0, GameData.Chars.Length - 1)];
            var kit = GameData.Kits[cdef.id];
            if (me.team == 0) return;
            // 金钱
            if (mode != PvpMode.FFA)
            {
                var mr = new Rect(20, VH - 178, 210, 44);
                RR(mr, new Color(0.02f, 0.04f, 0.03f, 0.7f), 10);
                sHuge.fontSize = 28; sHuge.alignment = TextAnchor.MiddleLeft;
                Label(new Rect(mr.x + 14, mr.y, 190, 44), "$ " + me.money, sHuge, MONEY, true);
                float py = mr.y - 26;
                foreach (var mp in moneyPops.AsEnumerable().Reverse())
                {
                    float a = Mathf.Clamp01(mp.t);
                    Label(new Rect(mr.x + 14, py, 360, 22), (mp.v >= 0 ? "<color=#73ff8c>+" + mp.v : "<color=#ff8a7a>" + mp.v) + "</color>  " + mp.why, sSmall, new Color(1, 1, 1, a), true);
                    py -= 22;
                }
                if (CanBuyNow && !buyOpen) Label(new Rect(mr.xMax + 10, mr.y + 12, 260, 22), "按 <b>" + Binds.Name(Act.Buy) + "</b> 打开商店", sSmall, MONEY, true);
            }
            else if (CanBuyNow && !buyOpen) Label(new Rect(20, VH - 160, 300, 22), "按 <b>" + Binds.Name(Act.Buy) + "</b> 换武器（免费）", sSmall, MONEY, true);
            // 生命 + 护甲
            var hr = new Rect(20, VH - 124, 340, 104);
            Panel(hr, 0.7f, cdef.color);
            float hk = Mathf.Clamp01(me.hp / 100f);
            if (hpLag < 0 || hpLag < hk) hpLag = hk; else hpLag = Mathf.MoveTowards(hpLag, hk, dt * 0.6f);
            sHuge.fontSize = 40; sHuge.alignment = TextAnchor.MiddleLeft;
            Label(new Rect(hr.x + 18, hr.y + 8, 120, 50), "✚ " + Mathf.Max(0, Mathf.CeilToInt(me.hp)), sHuge, hk < 0.3f ? GameData.Hex(0xff6a6a) : Color.white, true);
            Label(new Rect(hr.x + 180, hr.y + 8, 150, 50), (me.helmet ? "⛨ " : "◇ ") + me.armor, sHuge, me.armor > 0 ? GameData.Hex(0x8ac8ff) : GameData.Hex(0x5a6070), true);
            var hb = new Rect(hr.x + 18, hr.y + 64, 150, 10);
            RR(hb, new Color(0, 0, 0, 0.6f), 3); RR(new Rect(hb.x, hb.y, hb.width * hpLag, hb.height), new Color(1, 1, 1, 0.6f), 3);
            RR(new Rect(hb.x, hb.y, hb.width * hk, hb.height), hk < 0.3f ? GameData.Hex(0xff4d4d) : GameData.Hex(0xe8f0ff), 3);
            var ab = new Rect(hr.x + 180, hr.y + 64, 140, 10);
            RR(ab, new Color(0, 0, 0, 0.6f), 3); RR(new Rect(ab.x, ab.y, ab.width * me.armor / 100f, ab.height), GameData.Hex(0x6ab0ff), 3);
            Label(new Rect(hr.x + 18, hr.y + 78, 320, 20), cdef.name + (me.helmet ? " · 重甲" : me.armor > 0 ? " · 轻甲" : " · 无护甲"), sTiny, GameData.Hex(0x8890a4));
            // Q / E
            var qr = new Rect(cx - 170, VH - 96, 160, 76); var er = new Rect(cx + 10, VH - 96, 160, 76);
            bool qOk = mode != PvpMode.FFA && me.q > 0;
            AbilityBox(qr, Binds.Name(Act.Skill), kit.qName, mode == PvpMode.FFA ? "死斗禁用" : "×" + me.q, qOk, cdef.color, 1);
            float ek = me.eReady ? 1 : mode == PvpMode.FFA ? 1 - me.eCd / 30f : 0;
            AbilityBox(er, Binds.Name(Act.Skill2), kit.eName, me.eReady ? "就绪" : mode == PvpMode.FFA ? Mathf.CeilToInt(me.eCd) + "s" : "本回合已用", me.eReady, cdef.color, ek);
            if (me.st2 > 0) Label(new Rect(er.x, er.y - 22, er.width, 20), "节拍生效 " + me.st2.ToString("0.0") + "s", sTiny, GameData.Hex(0xffd23d), true);
            if (me.cd > 0) Label(new Rect(cx - 100, cy + 60, 200, 22), "⚡ 被减速", sCenter, GameData.Hex(0x7af0ff), true);
            // 武器栏
            float wx = VW - 330;
            string[] slotNames = { me.wP >= 0 ? GameData.Weapon(me.wP).name : "（无主武器）", MyKnife.name, me.wS >= 0 ? GameData.Weapon(me.wS).name : "（无手枪）" };
            int[] order = { 0, 2, 1 }; string[] keys = { Binds.Name(Act.Slot1), Binds.Name(Act.Slot3), Binds.Name(Act.Slot2) };
            for (int i = 0; i < 3; i++)
            {
                int s = order[i]; bool sel = slot == s;
                var r = new Rect(wx, VH - 228 + i * 34, 310, 30);
                RR(r, sel ? new Color(0.1f, 0.14f, 0.2f, 0.85f) : new Color(0.02f, 0.03f, 0.06f, 0.5f), 6);
                if (sel) RRB(r, A(CYAN, 0.7f), 1.5f, 6);
                Label(new Rect(r.x + 10, r.y + 5, 30, 22), keys[i], sSmall, sel ? CYAN : GameData.Hex(0x6a7288));
                Label(new Rect(r.x + 40, r.y + 4, 260, 24), slotNames[s], sText, sel ? Color.white : GameData.Hex(0x9aa4bc));
            }
            var w = CurWeapon;
            var ar = new Rect(wx, VH - 118, 310, 98);
            Panel(ar, 0.7f, cdef.color);
            if (w != null)
            {
                Label(new Rect(ar.x + 16, ar.y + 10, 280, 22), w.name + "  <color=#8890a4>" + w.cls + "</color>", sSmall);
                sHuge.fontSize = 46; sHuge.alignment = TextAnchor.MiddleRight;
                bool low = ammo <= Mathf.Max(1, w.mag / 4);
                Label(new Rect(ar.x + 16, ar.y + 26, 180, 56), ammo.ToString(), sHuge, low ? GameData.Hex(0xff8a5a) : Color.white, true);
                Label(new Rect(ar.x + 204, ar.y + 46, 90, 26), "/ " + w.mag, sText, GameData.Hex(0x8890a4));
                if (w.burst > 0) Label(new Rect(ar.x + 16, ar.y + 74, 200, 20), "三连发", sTiny, GameData.Hex(0xd36aff));
                if (reloadT > 0)
                {
                    float rk = PumpReloading ? (ammo / (float)w.mag) : 1 - reloadT / Mathf.Max(0.01f, reloadDur);
                    Bar(new Rect(ar.x + 16, ar.y + 86, 278, 4), rk, GameData.Hex(0xffd23d), new Color(0, 0, 0, 0.5f), 2);
                    Label(new Rect(cx - 80, cy + 34, 160, 22), PumpReloading ? "装填中" : "换弹中", sCenter, GameData.Hex(0xffd23d), true);
                }
                else if (ammo <= 0 && Alive) Label(new Rect(cx - 100, cy + 34, 200, 22), "按 " + Binds.Name(Act.Reload) + " 换弹", sCenter, GameData.Hex(0xffb23d), true);
            }
            else
            {
                Label(new Rect(ar.x + 16, ar.y + 10, 280, 22), MyKnife.name, sSmall);
                Label(new Rect(ar.x + 16, ar.y + 36, 280, 40), "近战：轻击 " + (int)Sim.KnifeLight + " · 重击 " + (int)Sim.KnifeHeavy + " · 背刺 ×2.2", sSmall, GameData.Hex(0xa8b0c4));
            }
            // 阵亡 / 观战
            if (me.dead && L.ph != Phase.MatchEnd)
            {
                Label(new Rect(0, 110, VW, 46), "你已阵亡", sCenterBig, GameData.Hex(0xff4d4d), true);
                string sub = mode == PvpMode.FFA ? "即将复活…" : "下回合复活";
                if (spectating != null) sub += " · 正在观战 " + spectating.n + "（左键切换）";
                Label(new Rect(0, 158, VW, 28), sub, sCenter, null, true);
            }
            if (me.prot && Alive) Label(new Rect(0, cy + 90, VW, 24), "出生保护中", sCenter, GameData.Hex(0x7af0ff), true);
        }
        void AbilityBox(Rect r, string key, string name, string sub, bool ready, Color col, float k)
        {
            Panel(r, 0.7f, col);
            var ic = new Rect(r.x + 10, r.y + 12, 52, 52);
            if (ready) GlowAt(ic.center, 100, A(col, 0.22f));
            RR(ic, ready ? A(Color.Lerp(col, Color.black, 0.3f), 1) : new Color(0.1f, 0.11f, 0.15f, 1), 8);
            if (!ready && k > 0 && k < 1) RR(new Rect(ic.x, ic.yMax - ic.height * k, ic.width, ic.height * k), A(col, 0.4f), 8);
            RRB(ic, A(col, ready ? 1 : 0.4f), ready ? 2 : 1, 8);
            sHuge.fontSize = 24; sHuge.alignment = TextAnchor.MiddleCenter;
            Label(ic, key, sHuge, ready ? Color.white : GameData.Hex(0x8890a4), true);
            Label(new Rect(r.x + 70, r.y + 12, r.width - 74, 24), "<b>" + name + "</b>", sSmall, ready ? col : GameData.Hex(0x9aa4bc));
            Label(new Rect(r.x + 70, r.y + 38, r.width - 74, 22), sub, sTiny, ready ? Color.white : GameData.Hex(0x8890a4));
        }

        // ================= 购买菜单 =================
        void DrawBuyMenu(PvpMode mode)
        {
            bool free = mode == PvpMode.FFA;
            Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.45f));
            var r = new Rect(VW / 2 - 640, 70, 1280, 720);
            Panel(r, 0.95f, MONEY);
            Label(new Rect(r.x + 28, r.y + 18, 400, 40), "<b>商店</b>", sH1);
            sHuge.fontSize = 32; sHuge.alignment = TextAnchor.MiddleRight;
            if (!free) Label(new Rect(r.xMax - 330, r.y + 14, 300, 46), "$ " + me.money, sHuge, MONEY, true);
            else Label(new Rect(r.xMax - 430, r.y + 22, 400, 30), "死斗模式：全部免费", sRight, MONEY);
            float timeLeft = latest.pv.timer;
            if (latest.ph == Phase.Buy) Label(new Rect(r.x + 160, r.y + 28, 760, 24), "购买时间剩余 " + Mathf.CeilToInt(timeLeft) + " 秒 · 按 " + Binds.Name(Act.Buy) + " / Esc 关闭 · 本回合买的可右键原价退款", sSmall, GameData.Hex(0xa8b0c4));
            string[] cats = { "手枪", "冲锋枪 / 霰弹枪", "步枪", "狙击枪 / 机枪", "装备" };
            int[][] items = { new[] { 0, 1, 2 }, new[] { 3, 12, 4 }, new[] { 5, 6, 7, 11 }, new[] { 8, 9, 10 }, new[] { Sim.BuyKevlar, Sim.BuyHelmet, Sim.BuyUtil } };
            float colW = 240, x0 = r.x + 24, y0 = r.y + 76;
            buyHover = -1;
            for (int c = 0; c < cats.Length; c++)
            {
                float x = x0 + c * (colW + 8);
                Label(new Rect(x, y0, colW, 24), cats[c], sText, GameData.Hex(0x8890a4));
                for (int i = 0; i < items[c].Length; i++)
                {
                    int id = items[c][i];
                    float step = items[c].Length > 3 ? 82 : 104;
                    var br = new Rect(x, y0 + 30 + i * step, colW, step - 8);
                    if (BuyItem(br, id, free)) { Send(new ClientMsg { t = Msg.Buy, i = id }); }
                }
            }
            // 详情 + 伤害表
            var dr = new Rect(r.x + 24, r.y + 430, r.width - 48, 270);
            RR(dr, new Color(1, 1, 1, 0.04f), 10);
            var w = GameData.Weapon(buyHover);
            if (w != null)
            {
                Label(new Rect(dr.x + 18, dr.y + 12, 600, 30), "<b>" + w.name + "</b>  <color=#8890a4>" + w.cls + (free ? "" : " · $" + w.price + " · 击杀奖励 $" + w.kill) + "</color>", sH2, Models.WeaponAccent(w.id));
                Label(new Rect(dr.x + 18, dr.y + 46, 560, 44), w.blurb, sText);
                float sy = dr.y + 96;
                StatRow(dr.x + 18, sy, 520, "伤害", w.dmg * w.pellets / 140f, w.pellets > 1 ? w.dmg + "×" + w.pellets : w.dmg.ToString("0"), GameData.Hex(0xff8a5a)); sy += 24;
                StatRow(dr.x + 18, sy, 520, "射速", Mathf.Clamp01((w.burst > 0 ? w.rate * w.burst : w.rate) / 14f), (w.burst > 0 ? w.rate.ToString("0.0") + " 次点射" : w.rate.ToString("0.0")) + "/s", GameData.Hex(0xffd23d)); sy += 24;
                StatRow(dr.x + 18, sy, 520, "精准", 1 - Mathf.Clamp01((w.spread + w.moveSpread * 0.5f) / 0.08f), (w.moveSpread < 0.03f ? "移动也稳" : "需要停步"), GameData.Hex(0x7af0ff)); sy += 24;
                StatRow(dr.x + 18, sy, 520, "爆头", w.H[0] / 260f, w.H[0].ToString("0") + (w.pellets > 1 ? "×" + w.pellets : "") + " / 腿 " + w.Lg[0].ToString("0"), GameData.Hex(0x8ac8ff)); sy += 24;
                StatRow(dr.x + 18, sy, 520, "移速", (w.speed - 0.7f) / 0.38f, Mathf.RoundToInt(w.speed * 100) + "%", GameData.Hex(0x3dffb0)); sy += 24;
                Label(new Rect(dr.x + 18, sy + 4, 520, 20), "弹匣 " + w.mag + " · 换弹 " + w.reload + (w.style == WStyle.Pump ? "s / 发" : "s") + (w.optic == 3 ? " · 狙击镜 " + w.zoom + "×" : w.optic == 2 ? " · " + w.zoom + "× 瞄准镜" : w.optic == 1 ? " · 红点镜" : " · 无瞄具（靠准星）"), sSmall, GameData.Hex(0xa8b0c4));
                // 击杀所需命中 / TTK（10 米）
                var tr = new Rect(dr.x + 600, dr.y + 16, 620, 240);
                Label(new Rect(tr.x, tr.y, 600, 24), "<b>致死所需命中（10 米 · 满血）</b>", sText);
                string[] zn = { "头部", "身体", "腿部" };
                string[] an = { "无甲", "轻甲", "重甲" };
                for (int a = 0; a < 3; a++) Label(new Rect(tr.x + 110 + a * 160, tr.y + 32, 150, 22), an[a], sSmall, GameData.Hex(0x8890a4));
                for (int z = 0; z < 3; z++)
                {
                    Label(new Rect(tr.x, tr.y + 60 + z * 34, 100, 24), zn[z], sText);
                    for (int a = 0; a < 3; a++)
                    {
                        int n = GameData.ShotsToKill(w, z, 10, a > 0, a > 1);
                        float t = GameData.TTK(w, z, 10, a > 0, a > 1);
                        var cr = new Rect(tr.x + 110 + a * 160, tr.y + 56 + z * 34, 150, 30);
                        RR(cr, n == 1 ? new Color(0.5f, 0.12f, 0.1f, 0.6f) : new Color(1, 1, 1, 0.05f), 6);
                        Label(cr, "<b>" + n + "</b> 发" + (n > 1 ? "  <color=#8890a4>" + Mathf.RoundToInt(t * 1000) + "ms</color>" : ""), sCenter, n == 1 ? GameData.Hex(0xffb0a0) : Color.white);
                    }
                }
                Label(new Rect(tr.x, tr.y + 168, 600, 60), (w.rng.Length > 1 ? "超过 " + w.rng[0] + " 米伤害降低。" : "任何距离伤害不变。") + "护甲每次吸收 66% 伤害，直到耗尽。", sSmall, GameData.Hex(0x8890a4));
            }
            else if (buyHover >= 20)
            {
                var kit = GameData.Kits[me.c];
                string t = buyHover == Sim.BuyKevlar ? "轻甲：25 点护甲。每次中弹由护甲吸收 66% 伤害，直到护甲耗尽。" :
                           buyHover == Sim.BuyHelmet ? "重甲：50 点护甲，吸收 66% 伤害。步枪身体要多挨一枪；爆头 150 以上的武器照样一枪。已有轻甲只需补 $" + GameData.HelmetUpgrade + "。" :
                           kit.qName + "：" + kit.qDesc;
                Label(new Rect(dr.x + 18, dr.y + 16, dr.width - 36, 80), t, sText);
            }
            else Label(new Rect(dr.x + 18, dr.y + 16, dr.width - 36, 30), "把鼠标移到物品上查看详情。阵亡会丢掉身上的武器和护甲；活下来的人会带到下一回合。", sSmall, GameData.Hex(0x8890a4));
            if (Btn(new Rect(r.xMax - 180, r.yMax - 54, 160, 40), "关闭")) { buyOpen = false; Lock(); }
        }
        bool BuyItem(Rect r, int id, bool free)
        {
            string name, sub; int price; bool owned, can;
            var w = GameData.Weapon(id);
            var kit = GameData.Kits[me.c];
            if (w != null) { name = w.name; price = w.price; owned = (w.pistol ? me.wS : me.wP) == w.id; sub = w.cls; }
            else if (id == Sim.BuyKevlar) { name = "轻甲"; price = GameData.KevlarPrice; owned = me.armor >= GameData.LightArmor; sub = "护甲 25"; }
            else if (id == Sim.BuyHelmet) { name = "重甲"; price = me.helmet || me.armor >= GameData.LightArmor ? GameData.HelmetUpgrade : GameData.HelmetPrice; owned = me.armor >= GameData.HeavyArmor; sub = "护甲 50"; }
            else { name = kit.qName; price = kit.qPrice; owned = me.q >= kit.qMax; sub = "Q 投掷物 · 持有 " + me.q + "/" + kit.qMax; if (free) { owned = true; sub = "死斗禁用"; } }
            can = !owned && (free || me.money >= price);
            // 可退款：这一回合自己买的、还没用过（主机同步过来的 rf 位）
            int rfN = free || latest.ph != Phase.Buy ? 0 : w != null ? ((me.rf & (w.pistol ? 2 : 1)) != 0 && owned ? 1 : 0) : id == Sim.BuyUtil ? (me.rf >> 3) & 7 : (me.rf & 4) != 0 && owned && (id == Sim.BuyHelmet ? me.helmet : !me.helmet) ? 1 : 0;
            bool hover = r.Contains(Event.current.mousePosition);
            if (hover) buyHover = id;
            var acc = w != null ? Models.WeaponAccent(w.id) : MONEY;
            Grad(r, owned ? new Color(0.05f, 0.18f, 0.1f, 0.9f) : hover && can ? A(Color.Lerp(acc, Color.black, 0.6f), 0.95f) : new Color(0.06f, 0.08f, 0.12f, 0.9f), new Color(0.02f, 0.03f, 0.05f, 0.92f), 8);
            RRB(r, owned ? A(MONEY, 0.8f) : A(acc, hover ? 0.9f : can ? 0.35f : 0.12f), hover ? 2 : 1, 8);
            Fill(new Rect(r.x + 8, r.y + 12, 3, r.height - 24), can || owned ? acc : new Color(0.3f, 0.3f, 0.35f));
            Label(new Rect(r.x + 20, r.y + 10, r.width - 26, 26), "<b>" + name + "</b>", sText, can || owned ? Color.white : GameData.Hex(0x6a7080));
            if (r.height >= 90) Label(new Rect(r.x + 20, r.y + 38, r.width - 26, 20), sub, sTiny, GameData.Hex(0x8890a4));
            string ps = owned ? "已拥有" : free ? "免费" : "$" + price;
            if (rfN > 0)
            {   // 退款标记：右上角小标签
                var tg = new Rect(r.xMax - 92, r.y + 8, 84, 22);
                RR(tg, new Color(0.95f, 0.75f, 0.2f, 0.9f), 5);
                Label(tg, "<b>可退款</b>" + (id == Sim.BuyUtil && rfN > 1 ? "×" + rfN : ""), sCenter, new Color(0.1f, 0.08f, 0.02f));
                if (owned) ps = "已拥有 · " + (hover ? "点击退款" : "可退款");
                else if (hover) ps = "$" + price + " · 右键退款";
            }
            float py = r.height < 90 ? 48 : 62; Label(new Rect(r.x + 20, r.y + py, r.width - 30, 26), ps, sText, owned ? MONEY : can ? MONEY : GameData.Hex(0xff6a5a));
            if (w != null)
            {
                int hk = GameData.ShotsToKill(w, 0, 10, true, true), bk = GameData.ShotsToKill(w, 1, 10, true, true);
                Label(new Rect(r.x + 90, r.y + py + 2, r.width - 100, 22), "爆头 " + hk + " · 身体 " + bk, sRight, GameData.Hex(0x8890a4));
            }
            // 右键 = 退款；已拥有的再点一次左键也是退款
            if (hover && rfN > 0 && Event.current.type == EventType.MouseDown && Event.current.button == 1)
            { Send(new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + id }); Sfx.Play("uiClick", 0.7f); Event.current.Use(); return false; }
            bool click = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (click && owned && rfN > 0) { Send(new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + id }); Sfx.Play("uiClick", 0.7f); return false; }
            if (click && !can) Sfx.Play("empty", 0.5f);
            return click && can;
        }

        // 红点 / 中倍镜：开镜后隐藏枪模，画一个干净、不挡视野的镜内画面
        void DrawOptic(float cx, float cy, int kind)
        {
            var acc = CurWeapon != null ? Models.WeaponAccent(CurWeapon.id) : Color.white;
            if (kind == 2)
            {
                float rad = VH * 0.47f;
                // 镜筒外的暗角：四周压暗但不全黑，保留余光
                var dark = new Color(0, 0, 0, 0.82f);
                Fill(new Rect(0, 0, cx - rad, VH), dark); Fill(new Rect(cx + rad, 0, VW - cx - rad, VH), dark);
                GUI.color = dark; GUI.DrawTexture(new Rect(cx - rad, cy - rad, rad * 2, rad * 2), texScope); GUI.color = Color.white;
                // 十字 + 中心 V 形
                var lc = new Color(0.05f, 0.05f, 0.05f, 0.85f);
                Fill(new Rect(cx - rad, cy - 0.75f, rad - 46, 1.5f), lc); Fill(new Rect(cx + 46, cy - 0.75f, rad - 46, 1.5f), lc);
                Fill(new Rect(cx - 0.75f, cy + 46, 1.5f, rad - 46), lc);
                var m = GUI.matrix; var rc = new Color(acc.r, acc.g, acc.b, 0.95f);
                GUIUtility.RotateAroundPivot(40, new Vector2(cx * S, cy * S)); Fill(new Rect(cx - 0.9f, cy, 1.8f, 14), rc); GUI.matrix = m;
                GUIUtility.RotateAroundPivot(-40, new Vector2(cx * S, cy * S)); Fill(new Rect(cx - 0.9f, cy, 1.8f, 14), rc); GUI.matrix = m;
                RR(new Rect(cx - 1.5f, cy - 1.5f, 3, 3), rc, 1.5f);
            }
            else
            {
                // 红点镜：细框 + 发光红点，几乎不挡视野
                float w = 300, h = 230;
                RRB(new Rect(cx - w / 2, cy - h / 2, w, h), new Color(0.05f, 0.06f, 0.08f, 0.9f), 6, 18);
                Fill(new Rect(cx - w / 2 - 40, cy + h / 2 - 2, w + 80, 70), new Color(0.06f, 0.07f, 0.09f, 0.95f));
                GlowAt(new Vector2(cx, cy), 18, new Color(1, 0.15f, 0.1f, 0.5f));
                RR(new Rect(cx - 2.5f, cy - 2.5f, 5, 5), new Color(1, 0.25f, 0.2f, 1), 2.5f);
            }
        }

        // ================= 计分板 / 结算 =================
        void DrawPvpScoreboard(Snapshot L, PvpSnap pv, PvpMode mode)
        {
            var r = new Rect(VW / 2 - 560, 110, 1120, mode == PvpMode.FFA ? 600 : 640);
            Panel(r, 0.94f);
            Label(new Rect(r.x + 26, r.y + 16, 900, 36), "<b>" + GameData.PvpModeNames[(int)mode] + "</b>  <color=#8890a4>" + GameData.PvpMapNames[pv.map] + (mode != PvpMode.FFA ? " · 第 " + pv.round + " 回合" : "") + "</color>", sH2);
            if (mode == PvpMode.FFA) { ScoreTable(new Rect(r.x + 20, r.y + 64, r.width - 40, 520), L.players.Where(p => p.team > 0).OrderByDescending(p => p.k).ThenBy(p => p.deaths).ToList(), GOLD, "玩家", false); return; }
            for (int t = 1; t <= 2; t++)
            {
                var tr = new Rect(r.x + 20, r.y + 64 + (t - 1) * 286, r.width - 40, 276);
                int sc = t == 1 ? pv.scoreA : pv.scoreB;
                bool mine = me != null && me.team == t;
                ScoreTable(tr, L.players.Where(p => p.team == t).OrderByDescending(p => p.k).ToList(), GameData.TeamColors[t], GameData.TeamNames[t] + "  " + sc, mine);
            }
        }
        void ScoreTable(Rect r, List<PlayerState> ps, Color tc, string title, bool showMoney)
        {
            RR(r, A(tc, 0.06f), 8); RRB(r, A(tc, 0.35f), 1, 8);
            Label(new Rect(r.x + 16, r.y + 8, 400, 28), "<b>" + title + "</b>", sH2, tc);
            string[] hd = { "击杀", "阵亡", "助攻", "伤害", showMoney ? "金钱" : "" };
            float[] cxs = { 480, 580, 680, 780, 900 };
            for (int i = 0; i < hd.Length; i++) Label(new Rect(r.x + cxs[i], r.y + 14, 100, 20), hd[i], sSmall, GameData.Hex(0x8890a4));
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i]; float y = r.y + 44 + i * 44;
                if (y > r.yMax - 40) break;
                var row = new Rect(r.x + 8, y, r.width - 16, 40);
                RR(row, p.id == myId ? new Color(1, 1, 1, 0.1f) : new Color(1, 1, 1, 0.03f), 6);
                var pc = GameData.Chars[Mathf.Clamp(p.c, 0, GameData.Chars.Length - 1)];
                Fill(new Rect(row.x + 8, row.y + 10, 3, 20), pc.color);
                Label(new Rect(row.x + 20, row.y + 8, 300, 24), (p.dead ? "<color=#6a7080>" : "") + "<b>" + p.n + "</b>" + (p.dead ? "</color>" : "") + "  <color=#8890a4>" + pc.name + "</color>" + (p.id == latest.host ? " <color=#ffd23d>★</color>" : ""), sText);
                if (p.dead) Label(new Rect(row.x + 330, row.y + 10, 100, 20), "阵亡", sSmall, GameData.Hex(0xff6a6a));
                else if (showMoney || p.id == myId) { var wn = p.wP >= 0 ? GameData.Weapon(p.wP).name : p.wS >= 0 ? GameData.Weapon(p.wS).name : ""; Label(new Rect(row.x + 330, row.y + 10, 140, 20), wn, sTiny, GameData.Hex(0xa8b0c4)); }
                float[] cx = { 480, 580, 680, 780, 900 };
                string[] v = { p.k.ToString(), p.deaths.ToString(), p.assists.ToString(), p.dmg.ToString(), showMoney ? "$" + p.money : "" };
                for (int k = 0; k < v.Length; k++) Label(new Rect(r.x + cx[k], row.y + 8, 110, 24), v[k], sText, k == 4 ? MONEY : Color.white);
            }
        }
        void DrawMatchEnd(Snapshot L, PvpSnap pv, PvpMode mode)
        {
            Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.55f));
            bool amHost = L.host == myId;
            string title; Color col;
            if (mode == PvpMode.FFA)
            {
                var w = L.Player(pv.winner);
                title = w != null ? w.n + " 获胜！" : "比赛结束"; col = w != null && w.id == myId ? GOLD : Color.white;
            }
            else if (pv.winner == 0) { title = "平局"; col = Color.white; }
            else
            {
                bool won = me != null && me.team == pv.winner;
                title = (me != null && me.team > 0 ? (won ? "胜利！" : "失败") + "  " : "") + GameData.TeamNames[pv.winner] + " 获胜";
                col = me != null && me.team > 0 ? (won ? GOLD : GameData.Hex(0xff6a6a)) : GameData.TeamColors[pv.winner];
            }
            Label(new Rect(0, 40, VW, 70), title, sCenterBig, col, true);
            if (mode != PvpMode.FFA) Label(new Rect(0, 104, VW, 40), "<color=#" + Hx(GameData.TeamColors[1]) + ">" + pv.scoreA + "</color>  :  <color=#" + Hx(GameData.TeamColors[2]) + ">" + pv.scoreB + "</color>", sCenterBig);
            DrawPvpScoreboard(L, pv, mode);
            float by = VH - 90;
            if (amHost)
            {
                if (Btn(new Rect(VW / 2 - 350, by, 320, 56), "再来一局", true, true, GOLD)) Send(new ClientMsg { t = Msg.Start });
                if (Btn(new Rect(VW / 2 + 30, by, 320, 56), "回到房间（换队 / 换图）", true)) Send(new ClientMsg { t = Msg.ToLobby });
            }
            else Label(new Rect(0, by, VW, 56), "等待房主…", sCenter, GameData.Hex(0xa8b0c4));
            if (Btn(new Rect(VW - 220, by + 8, 190, 40), "离开房间")) ToMenu("");
        }
    }
}
