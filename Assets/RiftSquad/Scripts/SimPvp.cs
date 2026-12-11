// 裂隙小队 · PVP 主机逻辑：房间选队、回合 / 经济、主机校验的命中结算、投掷物与签名技能。
// 命中校验：武器是否持有、射速（令牌桶）、弹药 / 换弹（主机计数）、射程、视线（回溯 0.4 秒内的位置）。
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    public class BuyRec { public int item, price, prevW = -1, prevAmmo, prevArmor; public bool prevHelmet, used; public string name = ""; }
    public class SNade { public int id, owner, team; public UtilKind kind; public float x, y, z, vx, vy, vz, fuse, rest; public bool stuck; }
    public class SPvpObj { public int id, owner, team; public byte kind; public float x, y, z, t, a, tick; public bool armed; public int pulses; }

    public partial class Sim
    {
        public PvpMode mode = PvpMode.None;
        public int pvpMap, round, scoreA, scoreB, winner = -1, halfRound, winTo, killTo;
        public float pvpTimer; int[] lossStreak = new int[3];
        public List<SNade> nades = new List<SNade>();
        public List<SPvpObj> objs = new List<SPvpObj>();
        public List<Obstacle> dynObs = new List<Obstacle>();
        List<Obstacle> allObs = new List<Obstacle>();
        public static bool pvpTestFF;   // 自动测试用：允许打队友（正常 false）

        IEnumerable<SPlayer> Fighters { get { return Players.Where(p => p.team > 0); } }
        bool Enemies(SPlayer a, SPlayer b) { return a != b && (mode == PvpMode.FFA || a.team != b.team || pvpTestFF); }
        int CurWid(SPlayer p) { return p.slot == 0 ? p.wP : p.slot == 2 ? p.wS : -1; }

        // ---------------- 房间 ----------------
        int TeamCap(int team)
        {
            if (team == 0) return 10;
            if (mode == PvpMode.Duel) return 1;
            if (mode == PvpMode.FFA) return team == 1 ? 10 : 0;
            return 5;
        }
        int TeamCount(int team, SPlayer except = null) { return Players.Count(q => q.team == team && q != except); }
        void PvpOnJoin(SPlayer p)
        {
            if (phase != Phase.Lobby)
            {
                if (mode == PvpMode.FFA) { p.team = 1; p.dead = true; p.respawnAt = time + 1; }
                else { p.team = 0; p.dead = true; }
                return;
            }
            p.team = AutoTeam(p);
        }
        int AutoTeam(SPlayer p)
        {
            if (mode == PvpMode.FFA) return TeamCount(1, p) < 10 ? 1 : 0;
            int a = TeamCount(1, p), b = TeamCount(2, p);
            if (a <= b && a < TeamCap(1)) return 1;
            if (b < TeamCap(2)) return 2;
            if (a < TeamCap(1)) return 1;
            return 0;
        }
        public void PvpConfig(PvpMode m, int map)
        {
            var old = mode; mode = m; pvpMap = Mathf.Clamp(map, 0, GameData.PvpMapNames.Length - 1);
            if (m == PvpMode.None) { foreach (var p in Players) p.team = 0; return; }
            if (old != m) foreach (var p in Players) p.team = -1;
            foreach (var p in Players) if (p.team < 0 || p.team > 0 && TeamCount(p.team, p) >= TeamCap(p.team) && Players.TakeWhile(q => q != p).Count(q => q.team == p.team) >= TeamCap(p.team)) p.team = AutoTeam(p);
            foreach (var p in Players) if (p.team < 0) p.team = AutoTeam(p);
        }
        void PvpTeam(SPlayer from, ClientMsg m)
        {
            if (mode == PvpMode.None || phase != Phase.Lobby) return;
            var target = from;
            if (m.c != 0 && m.c != from.id) { if (from.id != hostId) return; if (!players.TryGetValue(m.c, out target)) return; }
            int t = Mathf.Clamp(m.i, 0, 2);
            if (t == target.team) return;
            if (TeamCount(t, target) >= TeamCap(t)) return;
            target.team = t;
            Msg(target.name + " → " + GameData.TeamNames[t]);
        }

        // ---------------- 流程 ----------------
        void StartPvp()
        {
            ResetRunState(); nades.Clear(); objs.Clear(); dynObs.Clear();
            map = GameData.GenPvpMap(pvpMap);
            round = 0; scoreA = scoreB = 0; winner = -1; lossStreak = new int[3];
            winTo = mode == PvpMode.Duel ? 5 : 7; halfRound = mode == PvpMode.Duel ? 4 : 6;
            killTo = 25;
            foreach (var p in Players)
            {
                if (mode == PvpMode.FFA && p.team != 0) p.team = 1;
                p.kills = p.deaths = p.assists = 0; p.dmg = 0;
                p.money = GameData.StartMoney; p.armor = 0; p.helmet = false; p.wP = -1; p.wS = 0; p.q = 0; p.buys.Clear();
                p.ups.Clear(); p.offers = null; p.downed = false; p.c = Mathf.Clamp(p.c, 0, GameData.Chars.Length - 1);
                p.stats = PvpStats();
            }
            if (mode == PvpMode.FFA)
            {
                phase = Phase.Round; pvpTimer = GameData.FfaTime;
                foreach (var p in Players) { if (p.team == 0) { p.dead = true; continue; } p.armor = GameData.HeavyArmor; p.helmet = true; p.wP = 5; FfaSpawn(p); }
                Ev(new Ev { k = EvK.Banner, text = "死斗开始", sub = "先拿到 " + killTo + " 个击杀获胜 · 武器免费，按 " + "B 购买" });
            }
            else BeginBuy();
        }
        static Stats PvpStats() { var s = new Stats(); s.maxHp = 100; return s; }

        void BeginBuy()
        {
            round++;
            phase = Phase.Buy;
            foreach (var bp in Players) bp.buys.Clear();   // 上回合买的 / 留下的都不能退
            pvpTimer = mode == PvpMode.Duel ? GameData.DuelBuyTime : GameData.BuyTime;
            nades.Clear(); objs.Clear(); dynObs.Clear(); proj.Clear();
            bool halfStart = round == halfRound + 1;
            int ia = 0, ib = 0;
            foreach (var p in Players)
            {
                if (p.team == 0) { p.dead = true; continue; }
                if (halfStart) { p.money = GameData.StartMoney; p.wP = -1; p.wS = 0; p.armor = 0; p.helmet = false; p.q = 0; }
                if (p.dead) { p.wP = -1; p.wS = 0; p.armor = 0; p.helmet = false; p.q = 0; }   // 阵亡的人这回合重新买
                p.dead = false; p.hp = 100; p.eUsed = false; p.eCd = 0; p.tempoUntil = 0; p.slowUntil = 0; p.revealUntil = 0; p.dmgBy.Clear();
                p.tokens = 3; p.reloadUntil[0] = p.reloadUntil[1] = 0;
                RefillAmmo(p);
                var list = p.team == 1 ? map.spA : map.spB;
                var sp = mode == PvpMode.Duel ? list[2] : list[(p.team == 1 ? ia++ : ib++) % list.Count];
                SpawnAt(p, sp, p.team == 1 ? 0 : Mathf.PI);
            }
            string sub = mode == PvpMode.Duel ? "单挑 · 先赢 " + winTo + " 回合" : "先赢 " + winTo + " 回合";
            Ev(new Ev { k = EvK.Banner, text = halfStart ? "下半场 · 第 " + round + " 回合" : "第 " + round + " 回合", sub = (halfStart ? "金钱重置，重新开始手枪局 · " : "") + "购买阶段 · 按 B 打开商店" });
            _ = sub;
        }
        void RefillAmmo(SPlayer p)
        {
            var a = GameData.Weapon(p.wP); var b = GameData.Weapon(p.wS);
            p.ammo[0] = a != null ? a.mag : 0; p.ammo[1] = b != null ? b.mag : 0;
        }
        // 出生朝向：在默认方向附近找一个视野最开阔的方向（不要一出生脸贴着集装箱 / 墙）
        float OpenYaw(Vector3 sp, float yaw0)
        {
            float best = yaw0, bs = -1;
            for (int k = 0; k < 24; k++)
            {
                float a = yaw0 + (k - 12) * Mathf.PI / 12;
                float dx = Mathf.Sin(a), dz = Mathf.Cos(a), free = 0;
                for (float r = 1.5f; r <= 24; r += 1.5f) { if (GameData.SegBlocked(sp.x, sp.z, sp.x + dx * r, sp.z + dz * r, map.obs, 1.6f) || Mathf.Abs(sp.x + dx * r) > map.half || Mathf.Abs(sp.z + dz * r) > map.half) break; free = r; }
                float score = free + 6 * Mathf.Cos(a - yaw0);
                if (score > bs) { bs = score; best = a; }
            }
            return best;
        }
        void SpawnAt(SPlayer p, Vector3 sp, float yaw)
        {
            yaw = OpenYaw(sp, yaw);
            p.x = sp.x; p.y = 0; p.z = sp.z; p.yaw = yaw; p.histN = 0;
            p.floorTp = (p.floorTp + 1) % 250;
            Ev(new Ev { k = EvK.Tp, p = p.id, x = sp.x, y = 0, z = sp.z, a = yaw });
        }
        void FfaSpawn(SPlayer p)
        {
            Vector3 best = map.spF.Count > 0 ? map.spF[0] : Vector3.zero; float bd = -1;
            foreach (var s in map.spF)
            {
                float md = 9999;
                foreach (var q in Players) if (q != p && !q.dead && q.team > 0) md = Mathf.Min(md, D2(s.x, s.z, q.x, q.z));
                md += R01() * 30;
                if (md > bd) { bd = md; best = s; }
            }
            p.dead = false; p.hp = 100; p.armor = GameData.HeavyArmor; p.helmet = true; p.respawnAt = -1; p.protUntil = time + GameData.SpawnProtect; p.dmgBy.Clear();
            if (p.wS < 0) p.wS = 0;
            RefillAmmo(p); p.reloadUntil[0] = p.reloadUntil[1] = 0; p.tokens = 3;
            SpawnAt(p, best, Mathf.Atan2(-best.x, -best.z));
        }

        void TickPvp(float dt)
        {
            pvpTimer -= dt;
            allObs.Clear(); if (map != null) allObs.AddRange(map.obs); allObs.AddRange(dynObs);
            foreach (var p in Players)
            {
                if (!p.dead) { int i = p.histN % p.hist.Length; p.hist[i] = new Vector3(p.x, p.y, p.z); p.histT[i] = time; p.histN++; }
                if (p.eCd > 0) p.eCd = Mathf.Max(0, p.eCd - dt);
                var w = GameData.Weapon(CurWid(p));
                float cap = w != null && w.burst > 0 ? w.burst + 1 : 3;
                float rate = w != null ? w.rate * (w.burst > 0 ? w.burst : 1) * 1.3f * (p.tempoUntil > time ? 1.2f : 1) : 4;
                p.tokens = Mathf.Min(cap, p.tokens + rate * dt);
                for (int s = 0; s < 2; s++) if (p.reloadUntil[s] > 0 && time >= p.reloadUntil[s]) { p.reloadUntil[s] = 0; var rw = GameData.Weapon(s == 0 ? p.wP : p.wS); if (rw != null) p.ammo[s] = rw.style == WStyle.Pump ? Mathf.Min(rw.mag, p.ammo[s]) : rw.mag; }
                if (mode == PvpMode.FFA && p.dead && p.team > 0 && p.respawnAt > 0 && time >= p.respawnAt && phase == Phase.Round) FfaSpawn(p);
            }
            if (phase == Phase.Round || phase == Phase.RoundEnd) { TickNades(dt); TickObjs(dt); }
            switch (phase)
            {
                case Phase.Buy:
                    if (pvpTimer <= 0) { phase = Phase.Round; pvpTimer = mode == PvpMode.Duel ? GameData.DuelRoundTime : GameData.RoundTime; Ev(new Ev { k = EvK.Banner, text = "开战！", sub = "" }); }
                    break;
                case Phase.Round:
                    if (mode == PvpMode.FFA)
                    {
                        var top = Fighters.OrderByDescending(q => q.kills).FirstOrDefault();
                        if (top != null && (top.kills >= killTo || pvpTimer <= 0)) EndMatch(top.id);
                    }
                    else PvpCheckRoundEnd();
                    break;
                case Phase.RoundEnd:
                    if (pvpTimer <= 0)
                    {
                        if (scoreA >= winTo || scoreB >= winTo) EndMatch(scoreA > scoreB ? 1 : 2);
                        else if (round >= halfRound * 2 + 1) EndMatch(scoreA > scoreB ? 1 : scoreB > scoreA ? 2 : 0);
                        else BeginBuy();
                    }
                    break;
            }
        }

        public void PvpCheckRoundEnd()
        {
            if (phase != Phase.Round || mode == PvpMode.FFA) return;
            int a = Players.Count(q => q.team == 1 && !q.dead), b = Players.Count(q => q.team == 2 && !q.dead);
            int ta = Players.Count(q => q.team == 1), tb = Players.Count(q => q.team == 2);
            if (ta == 0 || tb == 0) { if (ta + tb > 0) EndRound(ta > 0 ? 1 : 2, "对手已离开"); return; }
            if (a == 0 && b == 0) EndRound(0, "同归于尽");
            else if (a == 0) EndRound(2, "全歼对手");
            else if (b == 0) EndRound(1, "全歼对手");
            else if (pvpTimer <= 0)
            {
                float ha = Players.Where(q => q.team == 1 && !q.dead).Sum(q => q.hp), hb = Players.Where(q => q.team == 2 && !q.dead).Sum(q => q.hp);
                if (a != b) EndRound(a > b ? 1 : 2, "时间到 · 存活人数更多");
                else if (Mathf.Abs(ha - hb) > 0.5f) EndRound(ha > hb ? 1 : 2, "时间到 · 剩余生命更多");
                else EndRound(0, "时间到 · 平局");
            }
        }
        void EndRound(int win, string why)
        {
            phase = Phase.RoundEnd; pvpTimer = GameData.RoundEndTime; winner = win;
            if (win == 1) scoreA++; else if (win == 2) scoreB++;
            for (int t = 1; t <= 2; t++)
            {
                bool won = t == win;
                if (won) lossStreak[t] = 0; else lossStreak[t]++;
                int pay = won ? GameData.WinReward : GameData.LossBonus(lossStreak[t]);
                foreach (var p in Players.Where(q => q.team == t)) AddMoney(p, pay, won ? "回合胜利" : "回合失败补偿");
            }
            Ev(new Ev { k = EvK.Banner, text = win == 0 ? "平局" : GameData.TeamNames[win] + " 赢下本回合", sub = why + " · " + scoreA + " : " + scoreB, t = win, f = 1 });
        }
        void EndMatch(int win)
        {
            phase = Phase.MatchEnd; winner = win; pvpTimer = 0; nades.Clear(); objs.Clear(); dynObs.Clear();
            string text = mode == PvpMode.FFA ? (players.ContainsKey(win) ? players[win].name + " 获胜！" : "比赛结束") : win == 0 ? "平局" : GameData.TeamNames[win] + " 获胜！";
            Ev(new Ev { k = EvK.Banner, text = text, sub = mode == PvpMode.FFA ? "死斗结束" : scoreA + " : " + scoreB, t = win, f = 2 });
        }
        void AddMoney(SPlayer p, int v, string why)
        {
            if (mode == PvpMode.FFA || v == 0) return;
            int before = p.money;
            p.money = Mathf.Clamp(p.money + v, 0, GameData.MaxMoney);
            if (p.money != before) Ev(new Ev { k = EvK.Money, p = p.id, v = p.money - before, text = why });
        }

        // 购买阶段把人限制在出生区；其余时间限制在地图内
        void PvpClampPos(SPlayer p)
        {
            if (phase != Phase.Buy || map == null || p.team == 0) return;
            var c = BuyZoneCenter(p);
            p.x = Mathf.Clamp(p.x, c.x - 9, c.x + 9); p.z = Mathf.Clamp(p.z, c.z - 5, c.z + 5);
        }
        public Vector3 BuyZoneCenter(SPlayer p) { return BuyZone(map, p.team); }
        public static Vector3 BuyZone(MapData map, int team) { float sz = map.half - 5; return new Vector3(0, 0, team == 2 ? sz : -sz); }

        // ---------------- 购买 ----------------
        public const int BuyKevlar = 20, BuyHelmet = 21, BuyUtil = 30;
        bool CanBuy(SPlayer p)
        {
            if (p.dead || p.team == 0) return false;
            if (mode == PvpMode.FFA) return phase == Phase.Round;
            return phase == Phase.Buy;
        }
        // ---------------- 退款（参考 Valorant）----------------
        // 购买时间内、这一回合自己买的东西可以原价退：武器退了换回买之前手上那把（连同子弹），护甲退回买之前的护甲，投掷物退掉一个。
        // 开过火的武器、扔出去的投掷物、上回合留下的东西都不能退（每回合开始清空记录）。死斗模式全部免费，不需要退款。
        // 同一回合连续换购：新买的武器 / 护甲会把上一次的购买合并进来，退款时一次性退回全部花费、回到最初的状态。
        public const int RefundBase = 128;   // Msg.Buy 的 i >= 128 表示退款，i - 128 = 物品
        public static int RefundMask(SPlayer p)
        {
            int m = 0, u = 0;
            foreach (var b in p.buys)
            {
                if (b.used) continue;
                var w = GameData.Weapon(b.item);
                if (w != null) { if (w.pistol ? p.wS == b.item : p.wP == b.item) m |= w.pistol ? 2 : 1; }
                else if (b.item == BuyKevlar || b.item == BuyHelmet) m |= 4;
                else if (b.item == BuyUtil) u++;
            }
            return m | (Mathf.Min(Mathf.Min(u, p.q), 7) << 3);
        }
        BuyRec FindRec(SPlayer p, System.Func<BuyRec, bool> f) { for (int i = p.buys.Count - 1; i >= 0; i--) if (!p.buys[i].used && f(p.buys[i])) return p.buys[i]; return null; }
        public bool PvpRefund(SPlayer p, int item)
        {
            if (!CanBuy(p) || mode == PvpMode.FFA) return false;
            var w = GameData.Weapon(item);
            BuyRec rec;
            if (w != null)
            {
                rec = FindRec(p, b => b.item == item);
                if (rec == null || (w.pistol ? p.wS : p.wP) != item) return false;
                int s = w.pistol ? 1 : 0;
                if (w.pistol) p.wS = rec.prevW; else p.wP = rec.prevW;
                p.ammo[s] = rec.prevAmmo; p.reloadUntil[s] = 0;
            }
            else if (item == BuyKevlar || item == BuyHelmet)
            {
                rec = FindRec(p, b => b.item == BuyKevlar || b.item == BuyHelmet);
                if (rec == null) return false;
                p.armor = rec.prevArmor; p.helmet = rec.prevHelmet;
            }
            else if (item == BuyUtil)
            {
                rec = FindRec(p, b => b.item == BuyUtil);
                if (rec == null || p.q <= 0) return false;
                p.q--;
            }
            else return false;
            p.buys.Remove(rec);
            p.money = Mathf.Min(p.money + rec.price, GameData.MaxMoney);
            Ev(new Ev { k = EvK.Money, p = p.id, v = rec.price, text = "退款 " + rec.name, t = 1 });
            return true;
        }
        // 开火 / 投掷后，对应的购买就不能退了
        public static void MarkUsed(SPlayer p, int item) { foreach (var b in p.buys) if (b.item == item) b.used = true; }

        public void PvpBuy(SPlayer p, int item)
        {
            if (item >= RefundBase) { PvpRefund(p, item - RefundBase); return; }
            if (!CanBuy(p)) return;
            bool free = mode == PvpMode.FFA;
            var w = GameData.Weapon(item);
            if (w != null)
            {
                if ((w.pistol ? p.wS : p.wP) == w.id) return;
                if (!free && p.money < w.price) return;
                if (!free)
                {
                    // 记录买之前的武器；如果替换的是这回合刚买的，就把那次购买合并进来（钱一起记，退款回到最初那把）
                    int s0 = w.pistol ? 1 : 0, cur = w.pistol ? p.wS : p.wP;
                    var old = FindRec(p, b => b.item == cur && GameData.Weapon(b.item) != null && GameData.Weapon(b.item).pistol == w.pistol);
                    var rec = new BuyRec { item = w.id, price = w.price, prevW = cur, prevAmmo = p.ammo[s0], name = w.name };
                    if (old != null) { rec.price += old.price; rec.prevW = old.prevW; rec.prevAmmo = old.prevAmmo; p.buys.Remove(old); }
                    p.buys.Add(rec);
                }
                if (!free) p.money -= w.price;
                if (w.pistol) { p.wS = w.id; p.ammo[1] = w.mag; p.reloadUntil[1] = 0; } else { p.wP = w.id; p.ammo[0] = w.mag; p.reloadUntil[0] = 0; }
                Ev(new Ev { k = EvK.Money, p = p.id, v = free ? 0 : -w.price, text = w.name, t = 1 });
                return;
            }
            if (item == BuyKevlar && p.armor < GameData.LightArmor)
            {
                if (!free && p.money < GameData.KevlarPrice) return;
                if (!free) { ArmorRec(p, BuyKevlar, GameData.KevlarPrice, "轻甲"); p.money -= GameData.KevlarPrice; }
                p.armor = GameData.LightArmor; p.helmet = false;
                Ev(new Ev { k = EvK.Money, p = p.id, v = free ? 0 : -GameData.KevlarPrice, text = "轻甲", t = 1 });
            }
            else if (item == BuyHelmet && p.armor < GameData.HeavyArmor)
            {
                int price = p.helmet || p.armor >= GameData.LightArmor ? GameData.HelmetUpgrade : GameData.HelmetPrice;
                if (!free && p.money < price) return;
                if (!free) { ArmorRec(p, BuyHelmet, price, "重甲"); p.money -= price; }
                p.armor = GameData.HeavyArmor; p.helmet = true;
                Ev(new Ev { k = EvK.Money, p = p.id, v = free ? 0 : -price, text = "重甲", t = 1 });
            }
            else if (item == BuyUtil && mode != PvpMode.FFA)
            {
                var kit = GameData.Kits[p.c];
                if (p.q >= kit.qMax || p.money < kit.qPrice) return;
                p.money -= kit.qPrice; p.q++;
                p.buys.Add(new BuyRec { item = BuyUtil, price = kit.qPrice, name = kit.qName });
                Ev(new Ev { k = EvK.Money, p = p.id, v = -kit.qPrice, text = kit.qName, t = 1 });
            }
        }

        void ArmorRec(SPlayer p, int item, int price, string name)
        {
            var old = FindRec(p, b => b.item == BuyKevlar || b.item == BuyHelmet);
            if (old != null) { old.item = item; old.price += price; old.name = name; return; }
            p.buys.Add(new BuyRec { item = item, price = price, prevArmor = p.armor, prevHelmet = p.helmet, name = name });
        }

        void PvpReload(SPlayer p, int wid)
        {
            if (p.dead) return;
            int s = wid == p.wP && wid >= 0 ? 0 : wid == p.wS && wid >= 0 ? 1 : -1;
            if (s < 0) return;
            var w = GameData.Weapon(wid);
            if (p.ammo[s] >= w.mag || p.reloadUntil[s] > 0) return;
            float mul = p.tempoUntil > time ? 0.6f : 1;
            if (w.style == WStyle.Pump) { p.ammo[s]++; return; }   // 霰弹：客户端每装一发报一次
            p.reloadUntil[s] = time + w.reload * mul * 0.85f;      // 给网络延迟留一点余量
        }

        // ---------------- 命中结算 ----------------
        void PvpFire(SPlayer p, ClientMsg m)
        {
            if (phase != Phase.Round || p.dead || p.team == 0) return;
            var w = GameData.Weapon(m.wid);
            if (w == null || (m.wid != p.wP && m.wid != p.wS)) return;
            int s = m.wid == p.wP ? 0 : 1;
            if (p.reloadUntil[s] > 0 && w.style != WStyle.Pump) return;
            if (p.ammo[s] <= 0) return;
            if (p.tokens < 0.999f) return;
            p.tokens -= 1; p.ammo[s]--; p.reloadUntil[s] = 0; MarkUsed(p, w.id);
            p.protUntil = 0;
            Ev(new Ev { k = EvK.Shot, p = p.id, x = m.o.x, y = m.o.y, z = m.o.z, t = w.id, pts = m.ends.Take(12).ToList() });
            foreach (var h in m.hits.Take(10))
            {
                SPlayer v;
                if (!players.TryGetValue(h.e, out v) || v.dead || !Enemies(p, v) || v.protUntil > time) continue;
                int n = Mathf.Min(w.pellets, h.h + h.b + h.l); if (n <= 0) continue;
                float dist;
                if (!PvpVisible(p, v, w.range + 3, out dist, m.o)) continue;
                int head = Mathf.Min(n, h.h), body = Mathf.Min(n - head, h.b), leg = Mathf.Min(n - head - body, h.l);
                for (int i = 0; i < head + body + leg && !v.dead; i++)
                {
                    int zone = i < head ? 0 : i < head + body ? 1 : 2;
                    float hd, ad; GameData.PvpDamage(w, zone, dist, v.armor, v.helmet, out hd, out ad);
                    ApplyPvpDamage(v, p, hd, ad, w.id, zone == 0, false, false);
                }
            }
        }
        // 主机视线校验（宽松的延迟补偿）：射手枪口 → 目标最近 0.5 秒内任一位置的头 / 肩 / 身体 / 腿，
        // 只要有一条线没被墙挡就算有效。射手看到的是插值后的旧画面，探头时只露半个肩膀也要算。
        static readonly float[] visH = { 1.65f, 1.25f, 0.6f };
        static readonly float[] visSide = { 0, 0.3f, -0.3f };
        bool PvpVisible(SPlayer a, SPlayer b, float maxDist, out float dist, Vector3 muzzle = default(Vector3))
        {
            float ax = a.x, az = a.z;
            if (muzzle != default(Vector3) && D2(muzzle.x, muzzle.z, a.x, a.z) < 2.5f * 2.5f) { ax = muzzle.x; az = muzzle.z; }   // 用客户端开火时的位置（防作弊：不能离服务器位置太远）
            dist = Mathf.Sqrt(D2(ax, az, b.x, b.z));
            if (dist > maxDist) return false;
            int n = Mathf.Min(b.histN, b.hist.Length);
            for (int k = -1; k < n; k++)
            {
                Vector3 bp;
                if (k < 0) bp = new Vector3(b.x, b.y, b.z);
                else { int i = (b.histN - 1 - k) % b.hist.Length; if (time - b.histT[i] > 0.5f) break; bp = b.hist[i]; }
                float dx = bp.x - ax, dz = bp.z - az, len = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz));
                float px = -dz / len, pz = dx / len;
                foreach (float hy in visH)
                    foreach (float sd in visSide)
                        if (!GameData.SegBlocked(ax, az, bp.x + px * sd, bp.z + pz * sd, allObs, Mathf.Min(a.y + 1.5f, bp.y + hy))) return true;
            }
            return false;
        }
        void ApplyPvpDamage(SPlayer v, SPlayer by, float hd, float ad, int wid, bool head, bool knife, bool util)
        {
            if (v.dead || hd <= 0) return;
            v.armor = Mathf.Max(0, v.armor - Mathf.RoundToInt(ad));
            if (v.armor <= 0) v.helmet = false;
            float real = Mathf.Min(v.hp, hd);
            v.hp -= hd;
            if (by != null) { float o; v.dmgBy.TryGetValue(by.id, out o); v.dmgBy[by.id] = o + real; by.dmg += real; }
            Ev(new Ev { k = EvK.PHit, p = by != null ? by.id : 0, e = v.id, v = Mathf.RoundToInt(real), f = (byte)(head ? 2 : 0), x = by != null ? by.x : v.x, z = by != null ? by.z : v.z });
            Ev(new Ev { k = EvK.Hurt, p = v.id, v = Mathf.RoundToInt(real), x = by != null ? by.x : v.x, z = by != null ? by.z : v.z });
            if (v.hp <= 0) PvpKill(v, by, wid, head, knife, util);
        }
        void PvpKill(SPlayer v, SPlayer by, int wid, bool head, bool knife, bool util)
        {
            v.dead = true; v.hp = 0; v.deaths++;
            if (mode == PvpMode.FFA) v.respawnAt = time + GameData.FfaRespawn;
            if (by != null && by != v)
            {
                by.kills++;
                AddMoney(by, GameData.KillReward(wid, knife, util), "击杀");
                if (by.tempoUntil > time) by.tempoUntil = time + 6;
            }
            foreach (var kv in v.dmgBy) { SPlayer a; if ((by == null || kv.Key != by.id) && kv.Value >= 40 && players.TryGetValue(kv.Key, out a) && Enemies(a, v)) a.assists++; }
            v.dmgBy.Clear();
            Ev(new Ev { k = EvK.PKill, p = by != null ? by.id : 0, e = v.id, t = knife ? 99 : util ? 100 : wid, f = (byte)((head ? 2 : 0) | (knife ? 8 : 0) | (util ? 16 : 0)), x = v.x, y = v.y, z = v.z });
            if (mode != PvpMode.FFA) PvpCheckRoundEnd();
        }

        // 近战：所有刀的 PVP 伤害相同（刀只是外观）；从背后捅伤害翻倍
        public const float KnifeLight = 40, KnifeHeavy = 65;
        void PvpMelee(SPlayer p, ClientMsg m)
        {
            if (phase != Phase.Round || p.dead || p.team == 0) return;
            var k = Knives.All[Mathf.Clamp(p.knife, 0, Knives.All.Length - 1)];
            bool heavy = m.i == 1; var a = heavy ? k.heavy : k.light;
            if (time < p.meleeNext - 0.12f) return;
            p.meleeNext = time + a.interval; p.protUntil = 0;
            Ev(new Ev { k = EvK.Melee, p = p.id, v = heavy ? 1 : 0, t = p.knife });
            foreach (var h in m.hits.Take(1))
            {
                SPlayer v;
                if (!players.TryGetValue(h.e, out v) || v.dead || !Enemies(p, v) || v.protUntil > time) continue;
                float dist = Mathf.Sqrt(D2(p.x, p.z, v.x, v.z));
                if (dist > a.reach + 1.4f) continue;
                if (GameData.SegBlocked(p.x, p.z, v.x, v.z, allObs, 1.2f)) continue;
                var vf = new Vector2(Mathf.Sin(v.yaw), Mathf.Cos(v.yaw)); var dir = new Vector2(v.x - p.x, v.z - p.z).normalized;
                bool back = Vector2.Dot(vf, dir) > 0.5f;
                float dmg = (heavy ? KnifeHeavy : KnifeLight) * (back ? 2.2f : 1);
                ApplyPvpDamage(v, p, dmg, 0, -1, false, true, false);
            }
        }

        // ---------------- 投掷物 / 签名技能 ----------------
        void PvpUtil(SPlayer p, ClientMsg m)
        {
            if (p.dead || p.team == 0 || phase != Phase.Round) return;
            var kit = GameData.Kits[p.c];
            var dir = new Vector3(m.x, m.y, m.z); if (dir.sqrMagnitude < 0.01f) return; dir.Normalize();
            var o = m.o; if ((new Vector2(o.x - p.x, o.z - p.z)).sqrMagnitude > 4) o = new Vector3(p.x, p.y + 1.5f, p.z);
            UtilKind kind;
            if (m.i == 0)
            {
                if (mode == PvpMode.FFA || p.q <= 0) return;
                p.q--; kind = kit.q; { var ur = FindRec(p, b => b.item == BuyUtil); if (ur != null) ur.used = true; }
            }
            else
            {
                if (mode == PvpMode.FFA) { if (p.eCd > 0) return; p.eCd = 30; }
                else { if (p.eUsed) return; p.eUsed = true; }
                kind = kit.e;
            }
            p.protUntil = 0;
            Ev(new Ev { k = EvK.Util, p = p.id, t = (int)kind, x = o.x, y = o.y, z = o.z, a = dir.x, b = dir.z });
            switch (kind)
            {
                case UtilKind.Frag: case UtilKind.Flash: case UtilKind.Smoke: case UtilKind.Molotov: case UtilKind.Dart:
                    {
                        // 新客户端直接发出手速度（含力度和继承的移动速度）；旧格式（单位方向）按满力处理
                        Vector3 v0;
                        if (dir.magnitude > 1.5f) v0 = Vector3.ClampMagnitude(dir, kind == UtilKind.Dart ? 34 : 28);
                        else { float spd = kind == UtilKind.Dart ? 30 : 19f; v0 = dir.normalized * spd + Vector3.up * (kind == UtilKind.Dart ? 1.5f : 2.5f); }
                        var nd = v0.normalized;
                        // 出手点：眼睛前方 0.4 米；贴着墙 / 箱子扔时这个点会在障碍物里面，第一步就被弹回来只剩 45% 速度（另一种「肌无力」），
                        // 所以沿出手方向往回找一个不在障碍物里的点
                        var sp = SafeThrowOrigin(o, nd);
                        var n = new SNade { id = NewId(), owner = p.id, team = p.team, kind = kind, x = sp.x, y = sp.y, z = sp.z,
                            vx = v0.x, vy = v0.y, vz = v0.z, fuse = kind == UtilKind.Frag ? 1.5f : kind == UtilKind.Flash ? 1.5f : kind == UtilKind.Molotov ? 2.0f : 8 };
                        nades.Add(n);
                        break;
                    }
                case UtilKind.Wall:
                    {
                        var f = new Vector2(dir.x, dir.z).normalized;
                        float cx = p.x + f.x * 3.2f, cz = p.z + f.y * 3.2f;
                        bool alongX = Mathf.Abs(f.y) >= Mathf.Abs(f.x);   // 墙面垂直于朝向
                        var ob = new Obstacle { kind = "ewall", x = cx, z = cz, w = alongX ? 4.2f : 0.45f, d = alongX ? 0.45f : 4.2f, h = 2.8f };
                        dynObs.Add(ob);
                        objs.Add(new SPvpObj { id = NewId(), owner = p.id, team = p.team, kind = 3, x = cx, y = 0, z = cz, t = 9, a = alongX ? 0 : 90 });
                        break;
                    }
                case UtilKind.Mine:
                    objs.Add(new SPvpObj { id = NewId(), owner = p.id, team = p.team, kind = 4, x = p.x, y = p.y, z = p.z, t = 999, tick = 1 });
                    break;
                case UtilKind.Tempo: p.tempoUntil = time + 6; break;
                case UtilKind.Dash:   // 冲刺位移在客户端本地完成；主机这边把当前武器装满
                    {
                        int s = p.slot == 2 ? 1 : 0; var cw = GameData.Weapon(s == 0 ? p.wP : p.wS);
                        if (cw != null && p.slot != 1) { p.ammo[s] = cw.mag; p.reloadUntil[s] = 0; }
                        break;
                    }
            }
        }

        public bool InsideObstacle(Vector3 q)
        {
            if (Mathf.Abs(q.x) > map.half - 0.1f || Mathf.Abs(q.z) > map.half - 0.1f || q.y < 0.06f) return true;
            foreach (var ob in allObs) if (!ob.Hole && q.y <= ob.h && Mathf.Abs(q.x - ob.x) < ob.w / 2 + 0.1f && Mathf.Abs(q.z - ob.z) < ob.d / 2 + 0.1f) return true;
            return false;
        }
        public Vector3 SafeThrowOrigin(Vector3 eye, Vector3 nd)
        {
            for (float d = 0.4f; d > 0.01f; d -= 0.05f) { var q = eye + nd * d; if (!InsideObstacle(q)) return q; }
            return eye;
        }
        void TickNades(float dt)
        {
            for (int i = nades.Count - 1; i >= 0; i--)
            {
                var n = nades[i];
                n.fuse -= dt;
                if (!n.stuck)
                {
                    int steps = 3; float h = dt / steps;
                    for (int s = 0; s < steps; s++)
                    {
                        n.vy -= (n.kind == UtilKind.Dart ? 9 : NadeGravity) * h;
                        float nx = n.x + n.vx * h, ny = n.y + n.vy * h, nz = n.z + n.vz * h;
                        bool hit = false;
                        foreach (var o in allObs)
                        {
                            if (o.Hole || ny > o.h) continue;
                            if (Mathf.Abs(nx - o.x) < o.w / 2 + 0.1f && Mathf.Abs(nz - o.z) < o.d / 2 + 0.1f)
                            {
                                bool wasAbove = n.y > o.h - 0.05f;
                                if (wasAbove) { ny = o.h + 0.06f; GroundBounce(n, h); }
                                else
                                {
                                    bool inX = Mathf.Abs(n.x - o.x) < o.w / 2 + 0.1f;
                                    if (inX) { n.vz = -n.vz * NadeElastic; nz = n.z; } else { n.vx = -n.vx * NadeElastic; nx = n.x; }
                                    n.vy *= 0.8f;
                                }
                                hit = true;
                            }
                        }
                        if (ny < 0.06f) { ny = 0.06f; GroundBounce(n, h); hit = true; }
                        if (Mathf.Abs(nx) > map.half - 0.1f) { n.vx = -n.vx * 0.45f; nx = Mathf.Clamp(nx, -map.half + 0.1f, map.half - 0.1f); hit = true; }
                        if (Mathf.Abs(nz) > map.half - 0.1f) { n.vz = -n.vz * 0.45f; nz = Mathf.Clamp(nz, -map.half + 0.1f, map.half - 0.1f); hit = true; }
                        n.x = nx; n.y = ny; n.z = nz;
                        if (hit)
                        {
                            if (n.kind == UtilKind.Dart) { n.stuck = true; n.vx = n.vy = n.vz = 0; n.fuse = 0; break; }
                            if (n.kind == UtilKind.Molotov && (ny <= 0.1f || n.vy < 3)) { n.fuse = 0; break; }
                            if (new Vector3(n.vx, n.vy, n.vz).magnitude > 2.5f) Ev(new Ev { k = EvK.Bounce, x = n.x, y = n.y, z = n.z, t = (int)n.kind });
                        }
                    }
                    if (n.kind == UtilKind.Smoke && new Vector3(n.vx, n.vy, n.vz).magnitude < 0.8f && n.y < 0.2f) { n.rest += dt; if (n.rest > 0.3f) n.fuse = 0; }
                }
                if (n.fuse <= 0 || n.stuck) { Detonate(n); nades.RemoveAt(i); }
            }
        }

        // 投掷物物理（参考 Source 引擎的手雷）：重力 = 0.4 × 800 单位/秒² ≈ 8.1 m/s²；撞墙 / 落地保留 45% 速度；
        // 贴地滚动时每秒按摩擦减速，低于 0.5 m/s 就停下。
        public const float NadeGravity = 8.1f, NadeElastic = 0.45f, NadeRollFriction = 2.4f;
        static void GroundBounce(SNade n, float h)
        {
            if (n.vy < -1.2f) { n.vy = -n.vy * NadeElastic; n.vx *= 0.75f; n.vz *= 0.75f; }
            else
            {
                n.vy = 0;
                float s = Mathf.Sqrt(n.vx * n.vx + n.vz * n.vz), ns = Mathf.Max(0, s - NadeRollFriction * s * h - 0.6f * h);
                if (ns < 0.5f) ns = 0;
                if (s > 0.0001f) { n.vx *= ns / s; n.vz *= ns / s; }
            }
        }
        void Detonate(SNade n)
        {
            SPlayer owner; players.TryGetValue(n.owner, out owner);
            switch (n.kind)
            {
                case UtilKind.Frag:
                    Ev(new Ev { k = EvK.Boom, x = n.x, y = n.y + 0.3f, z = n.z, r = 5.5f, col = GameData.Hex(0xffa040) });
                    foreach (var v in Fighters.ToList())
                    {
                        if (v.dead || (owner != null && !Enemies(owner, v) && v != owner) || v.protUntil > time) continue;
                        float d = Vector3.Distance(new Vector3(v.x, v.y + 0.9f, v.z), new Vector3(n.x, n.y, n.z));
                        if (d > 5.5f || GameData.SegBlocked(n.x, n.z, v.x, v.z, allObs, Mathf.Max(n.y, v.y) + 0.5f)) continue;
                        float dmg = 98 * (1 - d / 5.5f) * (v == owner ? 0.5f : 1);
                        float hp, ad; GameData.ArmorSplit(dmg, v.armor, out hp, out ad);
                        ApplyPvpDamage(v, owner, hp, ad, -1, false, false, true);
                    }
                    break;
                case UtilKind.Flash:
                    Ev(new Ev { k = EvK.Flash, p = n.owner, x = n.x, y = n.y + 0.2f, z = n.z, t = n.team });
                    break;
                case UtilKind.Smoke:
                    objs.RemoveAll(o => o.kind == 2 && D2(o.x, o.z, n.x, n.z) < 5.5f * 5.5f);   // 烟雾扑灭火焰
                    objs.Add(new SPvpObj { id = NewId(), owner = n.owner, team = n.team, kind = 1, x = n.x, y = 0, z = n.z, t = 16 });
                    break;
                case UtilKind.Molotov:
                    if (objs.Any(o => o.kind == 1 && D2(o.x, o.z, n.x, n.z) < 4.5f * 4.5f)) { Ev(new Ev { k = EvK.Bounce, x = n.x, y = n.y, z = n.z, t = 99 }); break; }   // 落进烟里：熄灭
                    objs.Add(new SPvpObj { id = NewId(), owner = n.owner, team = n.team, kind = 2, x = n.x, y = GroundHeight(n.x, n.z, n.y + 0.3f), z = n.z, t = 7 });
                    break;
                case UtilKind.Dart:
                    objs.Add(new SPvpObj { id = NewId(), owner = n.owner, team = n.team, kind = 5, x = n.x, y = n.y, z = n.z, t = 3.2f, tick = 0.3f });
                    break;
            }
        }
        float GroundHeight(float x, float z, float y)
        {
            float g = 0; foreach (var o in map.obs) if (!o.Hole && o.h <= y && Mathf.Abs(x - o.x) < o.w / 2 && Mathf.Abs(z - o.z) < o.d / 2) g = Mathf.Max(g, o.h);
            return g;
        }

        void TickObjs(float dt)
        {
            for (int i = objs.Count - 1; i >= 0; i--)
            {
                var o = objs[i];
                o.t -= dt;
                SPlayer owner; players.TryGetValue(o.owner, out owner);
                switch (o.kind)
                {
                    case 2:   // 火区：每 0.25 秒结算一次
                        o.tick -= dt;
                        if (o.tick <= 0)
                        {
                            o.tick = 0.25f;
                            foreach (var v in Fighters.ToList())
                                if (!v.dead && v.protUntil <= time && (owner == null || Enemies(owner, v) || v == owner) && D2(v.x, v.z, o.x, o.z) < 3.2f * 3.2f && v.y < o.y + 0.8f)
                                    ApplyPvpDamage(v, owner, 32 * 0.25f * (v == owner ? 0.5f : 1), 0, -1, false, false, true);
                        }
                        break;
                    case 4:   // 电弧地雷
                        if (o.tick > 0) { o.tick -= dt; break; }
                        o.armed = true;
                        foreach (var v in Fighters.ToList())
                        {
                            if (v.dead || owner == null || !Enemies(owner, v) || v.protUntil > time) continue;
                            if (D2(v.x, v.z, o.x, o.z) < 2f * 2f && Mathf.Abs(v.y - o.y) < 1.5f)
                            {
                                Ev(new Ev { k = EvK.Boom, x = o.x, y = o.y + 0.3f, z = o.z, r = 2.5f, col = GameData.Hex(0x7af0ff), f = 32 });
                                v.slowUntil = time + 2; v.revealUntil = time + 2;
                                ApplyPvpDamage(v, owner, v.armor > 0 ? 28 : 40, v.armor > 0 ? 6 : 0, -1, false, false, true);
                                o.t = 0; break;
                            }
                        }
                        break;
                    case 5:   // 侦察箭：落地 0.3 秒后、再过 2 秒各扫描一次
                        o.tick -= dt;
                        if (o.tick <= 0 && o.pulses < 2)
                        {
                            o.pulses++; o.tick = 2;
                            Ev(new Ev { k = EvK.Boom, x = o.x, y = o.y, z = o.z, r = 14, col = GameData.Hex(0x5ad8ff), f = 32 | 64 });
                            foreach (var v in Fighters) if (!v.dead && owner != null && Enemies(owner, v) && D2(v.x, v.z, o.x, o.z) < 14 * 14) v.revealUntil = time + 1.5f;
                        }
                        break;
                }
                if (o.t <= 0)
                {
                    if (o.kind == 3) dynObs.RemoveAll(ob => Mathf.Abs(ob.x - o.x) < 0.01f && Mathf.Abs(ob.z - o.z) < 0.01f);
                    objs.RemoveAt(i);
                }
            }
        }

        // ---------------- 快照 ----------------
        void FillPvpSnap(Snapshot s)
        {
            var v = new PvpSnap { mode = (byte)mode, map = (byte)pvpMap, round = round, scoreA = scoreA, scoreB = scoreB, winTo = winTo, killTo = killTo, winner = winner, half = halfRound, timer = Mathf.Max(0, pvpTimer) };
            foreach (var o in objs) v.objs.Add(new PvpObj { id = o.id, owner = o.owner, team = o.team, kind = o.kind, x = o.x, y = o.y, z = o.z, t = o.kind == 4 ? (o.armed ? 1 : 0) : o.t, a = o.a });
            s.pv = v;
            if (phase != Phase.Lobby && map != null) s.seed = map.seed;
            foreach (var n in nades) s.pr.Add(new ProjState { id = n.id, x = n.x, y = n.y, z = n.z, vx = n.vx, vy = n.vy, vz = n.vz, kind = (byte)(10 + (int)n.kind), r = 0.1f });
            foreach (var ps in s.players)
            {
                SPlayer p; if (!players.TryGetValue(ps.id, out p)) continue;
                ps.team = p.team; ps.money = p.money; ps.armor = p.armor; ps.helmet = p.helmet; ps.wP = p.wP; ps.wS = p.wS; ps.q = p.q; ps.rf = RefundMask(p); ps.deaths = p.deaths; ps.assists = p.assists;
                ps.eReady = mode == PvpMode.FFA ? p.eCd <= 0 : !p.eUsed; ps.eCd = p.eCd; ps.prot = p.protUntil > time; ps.revealed = p.revealUntil > time;
                ps.st2 = Mathf.Max(0, p.tempoUntil - time); ps.cd = Mathf.Max(0, p.slowUntil - time); ps.mhp = 100;
            }
        }
    }
}
