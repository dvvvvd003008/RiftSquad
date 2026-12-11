// 裂隙小队 · 权威游戏模拟（只在主机上运行）
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftSquad
{
    public class SPlayer
    {
        public int id; public string name; public int c;
        public float x, y, z, yaw, pitch;
        public float hp, shield; public bool downed, dead, crouch; public float downT, revive; public int reviving;
        public Stats stats; public List<int> ups = new List<int>(); public List<int> offers;
        public int kills, downs; public float dmg;
        public float skillCd, skillT, invisT; public int charges; public float lastHurt = -99;
        public int hitN, frenzyN; public float frenzyT, shieldBudget; public int secondLifeUsed; public int floorTp; public float fortT;
        public int knife, skin, slot; public float meleeNext;
        // ---- PVP ----
        public int team, money, armor, wP = -1, wS = 0, q, deaths, assists; public bool helmet, eUsed;
        public List<BuyRec> buys = new List<BuyRec>();   // 本回合购买记录（退款用）
        public float eCd, protUntil, respawnAt = -1, revealUntil, tempoUntil, slowUntil, tokens = 3;
        public int[] ammo = new int[2]; public float[] reloadUntil = new float[2];
        public Dictionary<int, float> dmgBy = new Dictionary<int, float>();
        public Vector3[] hist = new Vector3[16]; public float[] histT = new float[16]; public int histN;
    }

    public class SEnemy
    {
        public int id, type; public float x, y, z, hp, mhp; public bool elite;
        public float dmgMul, spdMul, atkCd, wind, stun, burnT, burnDps, burnAcc; public int burnSrc;
        public float yaw, t, charge, vx, vz, orbit, slowT, slow; public int state, atk;
        public int side; public float detourT, stuckClock, sx = float.NaN, sz = float.NaN; public int stuckN;
        public List<Vector2> tx = new List<Vector2>();
    }

    public class SProj { public int id; public float x, y, z, vx, vy, vz, dmg, life, r, g; public byte kind; }
    public class SPickup { public int id; public float x, z; }
    public class STurret { public int id, owner, boost; public float x, z, t, cd; }
    public class SMarker { public float x, z, t; public bool boss; }
    public class SSpawn { public float at; public int type; public bool elite, boss, marked, hasPos; public float x, z; }

    public class DmgOpt { public bool crit, head, noProc, burn, gun; }

    public partial class Sim
    {
        public Dictionary<int, SPlayer> players = new Dictionary<int, SPlayer>();
        public List<int> order = new List<int>(); // 玩家加入顺序
        public Dictionary<int, SEnemy> enemies = new Dictionary<int, SEnemy>();
        public Dictionary<int, SProj> proj = new Dictionary<int, SProj>();
        public Dictionary<int, SPickup> pickups = new Dictionary<int, SPickup>();
        public Dictionary<int, STurret> turrets = new Dictionary<int, STurret>();
        public List<SMarker> markers = new List<SMarker>();
        public List<SSpawn> spawnQueue = new List<SSpawn>();
        public List<Ev> events = new List<Ev>();
        int nextId = 1;
        public Phase phase = Phase.Lobby;
        public int floor, wave, waves, hostId, bossId, totalKills;
        public float time, waveTimer, phaseTimer, runTime;
        public MapData map;
        System.Random rnd = new System.Random();
        public void Seed(int s) { rnd = new System.Random(s); }   // 测试用：固定随机数

        float R01() { return (float)rnd.NextDouble(); }
        float Rand(float a, float b) { return a + R01() * (b - a); }
        static float D2(float ax, float az, float bx, float bz) { return (ax - bx) * (ax - bx) + (az - bz) * (az - bz); }
        int NewId() { return nextId++; }
        void Ev(Ev e) { events.Add(e); }
        void Msg(string text) { Ev(new Ev { k = EvK.Msg, text = text }); }
        EnemyDef Def(SEnemy e) { return GameData.Enemies[e.type]; }
        IEnumerable<SPlayer> Players { get { return order.Where(players.ContainsKey).Select(i => players[i]); } }

        void ResetRunState()
        {
            wave = 0; waves = 0; waveTimer = 0; spawnQueue.Clear(); phaseTimer = 0; bossId = 0; runTime = 0; totalKills = 0;
            enemies.Clear(); proj.Clear(); pickups.Clear(); turrets.Clear(); markers.Clear();
        }

        // ---------------- 玩家 ----------------
        public void AddPlayer(int id, string name, int c)
        {
            if (c < 0 || c >= GameData.Chars.Length) c = 0;
            name = string.IsNullOrEmpty(name) ? "玩家" : (name.Length > 12 ? name.Substring(0, 12) : name);
            var p = new SPlayer { id = id, name = name, c = c, stats = GameData.BaseStats(c) };
            p.hp = p.stats.maxHp;
            if (phase != Phase.Lobby) { p.dead = true; p.hp = 0; }
            players[id] = p; order.Add(id);
            if (hostId == 0) hostId = id;
            if (mode != PvpMode.None) PvpOnJoin(p);
            Msg(p.name + " 加入了游戏");
        }

        public void RemovePlayer(int id)
        {
            SPlayer p;
            if (players.TryGetValue(id, out p)) Msg(p.name + " 离开了游戏");
            players.Remove(id); order.Remove(id);
            if (hostId == id) hostId = order.Count > 0 ? order[0] : 0;
            if (phase == Phase.Upgrade) CheckAllPicked();
            if (mode != PvpMode.None && phase != Phase.Lobby) PvpCheckRoundEnd();
        }

        internal void Recalc(SPlayer p) { p.stats = GameData.StatsFor(p.c, p.ups); p.stats.secondLife -= p.secondLifeUsed; }

        public void Handle(int pid, ClientMsg m)
        {
            SPlayer p;
            if (!players.TryGetValue(pid, out p) || m == null) return;
            switch (m.t)
            {
                case RiftSquad.Msg.Char:
                    if (phase == Phase.Lobby && m.c >= 0 && m.c < GameData.Chars.Length) { p.c = m.c; Recalc(p); p.hp = p.stats.maxHp; }
                    break;
                case RiftSquad.Msg.Start:
                    if ((phase == Phase.Lobby || phase == Phase.GameOver || phase == Phase.Victory || phase == Phase.MatchEnd) && pid == hostId) { if (mode != PvpMode.None) StartPvp(); else StartRun(); }
                    break;
                case RiftSquad.Msg.ToLobby:
                    if ((phase == Phase.GameOver || phase == Phase.Victory || phase == Phase.MatchEnd) && pid == hostId) { phase = Phase.Lobby; ResetRunState(); map = null; }
                    break;
                case RiftSquad.Msg.Team: PvpTeam(p, m); break;
                case RiftSquad.Msg.PvpCfg: if (pid == hostId && phase == Phase.Lobby) PvpConfig((PvpMode)Mathf.Clamp(m.c, 0, 3), m.i); break;
                case RiftSquad.Msg.Buy: PvpBuy(p, m.i); break;
                case RiftSquad.Msg.Reload: PvpReload(p, m.wid); break;
                case RiftSquad.Msg.Util: PvpUtil(p, m); break;
                case RiftSquad.Msg.State:
                    if (!float.IsNaN(m.x) && !float.IsInfinity(m.x) && !float.IsNaN(m.z))
                    {
                        float lim = (map != null ? map.half : 40) + 1;
                        p.x = Mathf.Clamp(m.x, -lim, lim); p.z = Mathf.Clamp(m.z, -lim, lim);
                        p.y = Mathf.Clamp(m.y, 0, 20); p.yaw = m.yaw; p.pitch = m.pitch; p.reviving = m.rv; p.slot = Mathf.Clamp(m.slot, 0, 2); p.crouch = m.cr;
                        if (mode != PvpMode.None) PvpClampPos(p);
                    }
                    break;
                case RiftSquad.Msg.Fire: if (mode != PvpMode.None) PvpFire(p, m); else HandleFire(p, m); break;
                case RiftSquad.Msg.Skill: HandleSkill(p, m); break;
                case RiftSquad.Msg.Pick: HandlePick(p, m.i); break;
                case RiftSquad.Msg.Melee: if (mode != PvpMode.None) PvpMelee(p, m); else HandleMelee(p, m); break;
                case RiftSquad.Msg.Loadout: p.knife = Mathf.Clamp(m.c, 0, Knives.All.Length - 1); p.skin = Mathf.Clamp(m.i, 0, Knives.Skins.Length - 1); break;
            }
        }

        // ---------------- 流程 ----------------
        void StartRun()
        {
            ResetRunState();
            foreach (var p in Players)
            {
                p.ups.Clear(); p.secondLifeUsed = 0; Recalc(p); p.hp = p.stats.maxHp; p.shield = 0;
                p.downed = p.dead = false; p.kills = 0; p.dmg = 0; p.downs = 0; p.skillCd = 0; p.skillT = 0;
                p.charges = 0; p.invisT = 0; p.offers = null;
            }
            floor = 0;
            NextFloor();
        }

        internal void NextFloor()
        {
            floor++;
            enemies.Clear(); proj.Clear(); pickups.Clear(); turrets.Clear(); markers.Clear(); spawnQueue.Clear();
            int seed = rnd.Next(1, 1000000000);
            map = GameData.GenMap(seed, floor);
            phase = Phase.Playing;
            wave = 0; waveTimer = 0; bossId = 0;
            int bossType = GameData.BossAt(floor);
            int n = players.Count, i = 0;
            foreach (var p in Players)
            {
                float a = (i++ / (float)Mathf.Max(1, n)) * Mathf.PI * 2;
                float cz = bossType >= 0 ? 18 : 0;
                p.x = Mathf.Cos(a) * 2.5f; p.z = cz + Mathf.Sin(a) * 2.5f; p.y = 0;
                if (p.dead || p.downed) { p.dead = false; p.downed = false; p.hp = Mathf.Round(p.stats.maxHp * 0.5f); }
                else p.hp = Mathf.Min(p.stats.maxHp, p.hp + Mathf.Round(p.stats.maxHp * 0.2f));
                p.shield = Mathf.Min(150, p.shield + p.stats.shieldStart);
                p.shieldBudget = p.stats.shieldRegen; p.frenzyT = 0; p.offers = null;
                p.floorTp = (p.floorTp + 1) % 250;
                Ev(new Ev { k = EvK.Tp, p = p.id, x = p.x, y = 0, z = p.z, a = bossType >= 0 ? Mathf.PI : Mathf.Atan2(-p.x, -p.z) });
            }
            if (bossType >= 0)
            {
                waves = 1; wave = 1;
                spawnQueue.Add(new SSpawn { at = 2.5f, type = bossType, x = 0, z = -14, hasPos = true, boss = true });
                Ev(new Ev { k = EvK.Banner, text = "第 " + floor + " 层 · 首领战", sub = GameData.Enemies[bossType].name });
            }
            else
            {
                waves = floor >= 7 ? 4 : 3;
                Ev(new Ev { k = EvK.Banner, text = "第 " + floor + " 层", sub = map.theme.name });
                phaseTimer = 0;
                StartWave();
            }
        }

        void StartWave()
        {
            wave++; waveTimer = 0;
            int n = Mathf.Max(1, players.Count);
            float budget = (3.5f + floor * 2.3f + wave * 1.3f) * (1 + 0.65f * (n - 1)) * (floor >= 8 ? 1 + 0.05f * (floor - 7) : 1);
            var pool = new List<KeyValuePair<int, float>> { new KeyValuePair<int, float>(GameData.Crawler, 4), new KeyValuePair<int, float>(GameData.Spitter, 2.5f) };
            if (floor >= 2) pool.Add(new KeyValuePair<int, float>(GameData.Bomber, 2));
            if (floor >= 3) pool.Add(new KeyValuePair<int, float>(GameData.Drone, 2));
            if (floor >= 4) pool.Add(new KeyValuePair<int, float>(GameData.Brute, 0.9f + floor * 0.08f));
            if (floor >= 2) pool.Add(new KeyValuePair<int, float>(GameData.Splitter, 1.3f));
            if (floor >= 3) pool.Add(new KeyValuePair<int, float>(GameData.Phaser, 1.4f));
            if (floor >= 5) pool.Add(new KeyValuePair<int, float>(GameData.Warden, 0.7f));
            float tw = pool.Sum(kv => kv.Value);
            float t = 1;
            while (budget > 0)
            {
                float roll = R01() * tw; int type = pool[0].Key;
                foreach (var kv in pool) { roll -= kv.Value; if (roll <= 0) { type = kv.Key; break; } }
                budget -= GameData.Enemies[type].cost;
                bool elite = floor >= 3 && R01() < 0.06f + floor * 0.012f + 0.03f * (n - 1);
                spawnQueue.Add(new SSpawn { at = t, type = type, elite = elite });
                t += Rand(0.15f, 0.55f);
            }
            if (wave > 1) Msg("第 " + wave + "/" + waves + " 波来袭！");
        }

        Vector2 FindSpawn(float minDist = 14)
        {
            float half = map.half;
            for (int i = 0; i < 60; i++)
            {
                float x = Rand(-half + 2, half - 2), z = Rand(-half + 2, half - 2);
                if (GameData.InsideObstacle(x, z, 0.5f, map.obs, 1.2f)) continue;
                bool ok = true;
                foreach (var p in Players) if (!p.dead && D2(x, z, p.x, p.z) < minDist * minDist) { ok = false; break; }
                if (ok) return new Vector2(x, z);
            }
            return new Vector2(Rand(-half + 3, half - 3), Rand(-half + 3, half - 3));
        }

        internal SEnemy SpawnEnemy(int type, float x, float z, bool elite)
        {
            var d = GameData.Enemies[type];
            int n = Mathf.Max(1, players.Count);
            // 后期（第 8 层起）额外成长；联机人数越多越硬
            float late = floor > 7 ? 1 + 0.08f * (floor - 7) : 1;
            float hp = d.hp * (1 + 0.17f * (floor - 1)) * late;
            if (d.boss) hp = d.hp * (1 + 0.9f * (n - 1)) * (1 + 0.05f * (floor - 5)) * (floor > 10 ? 1.15f : 1);
            else hp *= 1 + 0.3f * (n - 1);
            if (elite) hp *= 2.6f;
            var e = new SEnemy
            {
                id = NewId(), type = type, x = x, z = z, y = d.fly, hp = hp, mhp = hp, elite = elite,
                dmgMul = (1 + 0.075f * (floor - 1)) * (floor > 7 ? 1 + 0.04f * (floor - 7) : 1) * (1 + 0.08f * (n - 1)) * (elite ? 1.35f : 1), spdMul = (elite ? 1.15f : 1) * (1 + 0.012f * floor),
                atkCd = Rand(0.5f, 1.5f), orbit = R01() * 6.28f,
            };
            enemies[e.id] = e;
            if (d.boss) { bossId = e.id; e.atkCd = 3; }
            return e;
        }

        List<SPlayer> AlivePlayers() { return Players.Where(p => !p.dead && !p.downed).ToList(); }

        internal SPlayer NearestTarget(SEnemy e)
        {
            SPlayer best = null; float bd = float.MaxValue;
            foreach (var p in Players)
            {
                if (p.dead || p.downed || p.invisT > 0) continue;
                float d = D2(e.x, e.z, p.x, p.z);
                if (p.stats.taunt > 0) d *= 0.15f; // 挑衅：更容易成为目标
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // ---------------- 主循环 ----------------
        public void Tick(float dt)
        {
            time += dt;
            if (mode != PvpMode.None && phase != Phase.Lobby) { TickPvp(dt); return; }
            if (phase == Phase.Playing) TickPlaying(dt);
            else if (phase == Phase.Upgrade)
            {
                phaseTimer += dt;
                TickPlayers(dt, true);
                if (phaseTimer > 45) foreach (var p in Players.ToList()) if (p.offers != null) HandlePick(p, 0);
            }
            else if (phase == Phase.Clear)
            {
                phaseTimer += dt;
                TickPlayers(dt, true);
                TickPickups();
                if (phaseTimer > 2.5f) BeginUpgrade();
            }
        }

        void TickPlaying(float dt)
        {
            runTime += dt; waveTimer += dt;
            for (int i = spawnQueue.Count - 1; i >= 0; i--)
            {
                var s = spawnQueue[i];
                s.at -= dt;
                if (s.at <= 1.0f && !s.marked)
                {
                    s.marked = true;
                    if (!s.hasPos) { var v = FindSpawn(); s.x = v.x; s.z = v.y; s.hasPos = true; }
                    markers.Add(new SMarker { x = s.x, z = s.z, t = 1, boss = s.boss });
                }
                if (s.at <= 0) { spawnQueue.RemoveAt(i); SpawnEnemy(s.type, s.x, s.z, s.elite); }
            }
            foreach (var m in markers) m.t -= dt;
            markers.RemoveAll(m => m.t <= 0);

            TickPlayers(dt, false);
            TickEnemies(dt);
            TickProjectiles(dt);
            TickTurrets(dt);
            TickPickups();
            if (phase != Phase.Playing) return;

            int alive = enemies.Count;
            if (GameData.BossAt(floor) < 0)
            {
                if (spawnQueue.Count == 0)
                {
                    if (wave < waves && (alive <= 2 || waveTimer > 40)) StartWave();
                    else if (wave >= waves && alive == 0) FloorCleared();
                    else if (wave >= waves && alive <= 3 && waveTimer > 45)
                    {
                        waveTimer = 30;
                        foreach (var e in enemies.Values.ToList()) if (!Def(e).boss) Relocate(e);
                        Msg("最后的敌人被逼了出来！");
                    }
                }
            }
            else if (spawnQueue.Count == 0 && bossId != 0 && !enemies.ContainsKey(bossId))
            {
                foreach (var e in enemies.Values.ToList()) KillEnemy(e, null, true);
                FloorCleared();
            }

            if (players.Count > 0 && Players.All(p => p.dead || p.downed))
            {
                phase = Phase.GameOver;
                Ev(new Ev { k = EvK.GameOver });
            }
        }

        void FloorCleared()
        {
            if (phase != Phase.Playing) return;
            if (floor >= GameData.MaxFloor) { phase = Phase.Victory; Ev(new Ev { k = EvK.Victory }); return; }
            phase = Phase.Clear; phaseTimer = 0;
            proj.Clear();
            Ev(new Ev { k = EvK.Banner, text = "区域已清理", sub = "收集血球，准备选择强化" });
        }

        void BeginUpgrade()
        {
            phase = Phase.Upgrade; phaseTimer = 0;
            foreach (var p in Players)
            {
                if (p.downed || p.dead) { p.downed = false; p.dead = false; p.hp = Mathf.Round(p.stats.maxHp * 0.4f); }
                p.offers = RollOffers(p);
            }
        }

        internal List<int> RollOffers(SPlayer p)
        {
            var counts = new Dictionary<int, int>();
            foreach (var u in p.ups) { int c; counts.TryGetValue(u, out c); counts[u] = c + 1; }
            var avail = new List<int>();
            for (int i = 0; i < GameData.Upgrades.Count; i++)
            {
                var u = GameData.Upgrades[i]; int c; counts.TryGetValue(i, out c);
                if (!string.IsNullOrEmpty(u.req) && !p.ups.Contains(GameData.UpgradeIndex(u.req))) continue;
                if ((u.only < 0 || u.only == p.c) && c < u.max) avail.Add(i);
            }
            // 流派倾向：已经拿过同流派的强化越多，越容易再刷到这个流派
            var tagN = new Dictionary<string, int>();
            foreach (var u in p.ups) { var tg = GameData.Upgrades[u].tag; int c; tagN.TryGetValue(tg, out c); tagN[tg] = c + 1; }
            var outList = new List<int>();
            float bonus = GameData.BossAt(floor) >= 0 ? 2 : 1;
            for (int k = 0; k < 3 + p.stats.extraOffer && avail.Count > 0; k++)
            {
                var ws = avail.Select(i => { var u = GameData.Upgrades[i]; int tn; tagN.TryGetValue(u.tag, out tn); return GameData.RarityWeight[u.rarity] * (u.rarity >= 3 ? bonus : 1) * (u.only >= 0 ? 3f : 1) * Mathf.Min(2.5f, 1 + 0.3f * tn) * (string.IsNullOrEmpty(u.req) ? 1 : 1.8f); }).ToList();
                float roll = R01() * ws.Sum(); int idx = 0;
                for (; idx < ws.Count; idx++) { roll -= ws[idx]; if (roll <= 0) break; }
                idx = Mathf.Min(idx, avail.Count - 1);
                outList.Add(avail[idx]); avail.RemoveAt(idx);
            }
            // 每次三选一至少保底一张角色专属卡（还有能拿的专属卡时）
            if (outList.Count > 0 && !outList.Any(i => GameData.Upgrades[i].only >= 0))
            {
                var ex = avail.Where(i => GameData.Upgrades[i].only >= 0).ToList();
                if (ex.Count > 0) outList[outList.Count - 1] = ex[Mathf.Min(ex.Count - 1, (int)(R01() * ex.Count))];
            }
            return outList;
        }

        void HandlePick(SPlayer p, int i)
        {
            if (phase != Phase.Upgrade || p.offers == null || p.offers.Count == 0) return;
            int id = p.offers[Mathf.Clamp(i, 0, p.offers.Count - 1)];
            float oldMax = p.stats.maxHp;
            p.ups.Add(id); Recalc(p);
            if (p.stats.maxHp > oldMax) p.hp += p.stats.maxHp - oldMax;
            p.hp = Mathf.Min(p.hp, p.stats.maxHp);
            Msg(p.name + " 获得了「" + GameData.Upgrades[id].name + "」");
            p.offers = null;
            CheckAllPicked();
        }
        void CheckAllPicked()
        {
            if (phase != Phase.Upgrade) return;
            foreach (var p in Players) if (p.offers != null) return;
            NextFloor();
        }

        internal void TickPlayers(float dt, bool safe)
        {
            foreach (var p in Players)
            {
                if (p.skillCd > 0) p.skillCd = Mathf.Max(0, p.skillCd - dt);
                if (p.skillT > 0) { p.skillT -= dt; if (p.skillT <= 0 && p.c == C.Sniper) p.charges = 0; }
                if (p.invisT > 0) p.invisT -= dt;
                if (p.dead) continue;
                if (p.downed)
                {
                    if (safe) continue;
                    p.downT -= dt;
                    SPlayer helper = null;
                    foreach (var q in Players)
                        if (q != p && !q.dead && !q.downed && q.reviving == p.id && D2(q.x, q.z, p.x, p.z) < 3.2f * 3.2f) { helper = q; break; }
                    if (helper != null)
                    {
                        p.revive += dt / (helper.c == C.Engineer ? 1.5f : 3f);
                        if (p.revive >= 1)
                        {
                            p.downed = false; p.hp = Mathf.Round(p.stats.maxHp * 0.35f); p.revive = 0;
                            Msg(helper.name + " 救起了 " + p.name);
                            Ev(new Ev { k = EvK.Revived, p = p.id });
                        }
                    }
                    else p.revive = Mathf.Max(0, p.revive - dt * 0.5f);
                    if (p.downed && p.downT <= 0) { p.downed = false; p.dead = true; p.hp = 0; Msg(p.name + " 阵亡了（下一层复活）"); }
                    continue;
                }
                var s = p.stats;
                if (s.regen > 0) p.hp = Mathf.Min(s.maxHp, p.hp + s.regen * dt);
                if (s.immortal) p.hp = Mathf.Min(s.maxHp, p.hp + s.maxHp * 0.04f * dt);
                if (p.frenzyT > 0) p.frenzyT -= dt;
                if (s.shieldRegen > 0 && !safe && time - p.lastHurt > 4 && p.shieldBudget > 0)
                {
                    float add = Mathf.Min(6 * dt, p.shieldBudget); p.shield += add; p.shieldBudget -= add;
                }
            }
        }

        public static bool testGod;   // 只给自动测试用（跳关检查地图），正常游戏永远是 false
        internal void HurtPlayer(SPlayer p, float dmg, float fromX, float fromZ, SEnemy melee = null)
        {
            if (p.dead || p.downed || phase != Phase.Playing || testGod) return;
            var s = p.stats;
            dmg *= (1 - s.armor) * s.dmgTaken;
            if (s.lowHpArmor > 0 && p.hp < s.maxHp * 0.35f) dmg *= 1 - s.lowHpArmor;
            bool fort = p.fortT > time;
            if (fort) dmg *= 0.7f;
            float refl = s.reflect * (fort ? 3 : 1);
            if (refl > 0 && dmg > 0)
            {
                SEnemy tgtE = melee;
                if (tgtE == null || !enemies.ContainsKey(tgtE.id))
                {
                    float bd = 15 * 15; tgtE = null;
                    foreach (var q in enemies.Values) { float dd = D2(q.x, q.z, p.x, p.z); if (dd < bd) { bd = dd; tgtE = q; } }
                }
                if (tgtE != null)
                {
                    Ev(new Ev { k = EvK.Chain, f = 1, pts = new List<Vector3> { new Vector3(p.x, p.y + 1.2f, p.z), new Vector3(tgtE.x, tgtE.y + 1, tgtE.z) } });
                    DamageEnemy(tgtE, dmg * refl * (1 + 0.05f * floor), p, new DmgOpt { noProc = true });
                }
            }
            p.lastHurt = time;
            if (p.shield > 0) { float a = Mathf.Min(p.shield, dmg); p.shield -= a; dmg -= a; }
            p.hp -= dmg;
            Ev(new Ev { k = EvK.Hurt, p = p.id, v = Mathf.RoundToInt(dmg), x = fromX, z = fromZ });
            if (melee != null && s.thorns > 0 && enemies.ContainsKey(melee.id)) DamageEnemy(melee, s.thorns * (fort ? 3 : 1), p, new DmgOpt { noProc = true });
            if (p.hp <= 0)
            {
                if (s.secondLife > 0)
                {
                    p.secondLifeUsed++; s.secondLife--; p.hp = Mathf.Round(s.maxHp * 0.5f);
                    Msg(p.name + " 浴火重生！");
                    Ev(new Ev { k = EvK.Boom, x = p.x, y = 1, z = p.z, r = 5, col = GameData.Hex(0xffb23d) });
                    foreach (var e in enemies.Values.ToList()) if (D2(e.x, e.z, p.x, p.z) < 25) DamageEnemy(e, 100, p, new DmgOpt { noProc = true });
                    return;
                }
                p.hp = 0; p.downed = true; p.downT = 30; p.revive = 0; p.downs++; p.shield = 0;
                Msg(p.name + " 倒地了！靠近按住 F 救援");
                Ev(new Ev { k = EvK.Downed, p = p.id });
            }
        }

        internal void HealPlayer(SPlayer p, float v)
        {
            if (p == null || p.dead || p.downed || v <= 0) return;
            float over = p.hp + v - p.stats.maxHp;
            p.hp = Mathf.Min(p.stats.maxHp, p.hp + v);
            if (over > 0 && p.stats.overShield > 0 && p.shield < 100) p.shield = Mathf.Min(100, p.shield + over * p.stats.overShield);
        }

        // ---------------- 射击结算 ----------------
        void HandleFire(SPlayer p, ClientMsg m)
        {
            if (phase != Phase.Playing && phase != Phase.Clear) return;
            if (p.dead || p.downed) return;
            var c = GameData.Chars[p.c]; var s = p.stats;
            bool phantom = false;
            if (p.c == C.Sniper && p.charges > 0) { p.charges--; phantom = true; }
            var shot = new Ev { k = EvK.Shot, p = p.id, x = m.o.x, y = m.o.y, z = m.o.z, f = (byte)(phantom ? 16 : 0), pts = m.ends.Take(16).ToList() };
            Ev(shot);
            int maxPellets = c.gun.pellets + s.extraPellets * (c.gun.kind == GunKind.Shotgun ? 3 : 1);
            float berserk = 1 + s.berserk * Mathf.Floor((1 - p.hp / s.maxHp) * 10);
            int total = 0;
            foreach (var h in m.hits.Take(24))
            {
                SEnemy e;
                if (!enemies.TryGetValue(h.e, out e)) continue;
                int head = Mathf.Min(maxPellets, h.h), body = Mathf.Min(maxPellets, h.b);
                float fall = c.gun.kind == GunKind.Shotgun ? Mathf.Max(0.35f, 1 - Mathf.Max(0, h.d - 8) / 30) : 1;
                for (int i = 0; i < head + body; i++)
                {
                    if (total++ > maxPellets * 6) break;
                    bool isHead = i < head;
                    float dmg = c.gun.dmg * Mathf.Max(0.2f, s.dmgMul) * berserk * fall * DmgMods(p, e, h.d);
                    if (isHead) dmg *= s.headMul;
                    bool crit = phantom || R01() < s.crit;
                    if (crit) { dmg *= s.critMul; if (s.doubleCrit > 0 && R01() < s.doubleCrit) dmg *= s.critMul; } else dmg *= s.noncritMul;
                    if (phantom) dmg *= 2;
                    if (s.gamble) { float r = R01(); if (r < 0.2f) dmg *= 5; else if (r < 0.35f) dmg = 0; }
                    if (s.everyNth > 0 && (++p.hitN % 3 == 0)) dmg *= 1 + s.everyNth;
                    if (phantom && s.phantomHeal > 0) HealPlayer(p, dmg * s.phantomHeal);
                    float ex0 = e.x, ez0 = e.z, ey0 = e.y;
                    DamageEnemy(e, dmg, p, new DmgOpt { crit = crit, head = isHead, gun = true });
                    if (s.ricochet > 0 && R01() < s.ricochet)
                    {
                        SEnemy rb = null; float rbd = 100;
                        foreach (var q in enemies.Values) { if (q == e) continue; float dd = D2(q.x, q.z, ex0, ez0); if (dd < rbd) { rbd = dd; rb = q; } }
                        if (rb != null)
                        {
                            Ev(new Ev { k = EvK.Shot, p = p.id, x = ex0, y = ey0 + 1, z = ez0, f = 64, pts = new List<Vector3> { new Vector3(rb.x, rb.y + Def(rb).headY * 0.7f, rb.z) } });
                            DamageEnemy(rb, dmg * 0.6f, p, new DmgOpt { crit = crit, noProc = true });
                        }
                    }
                    if (!enemies.ContainsKey(e.id)) break;
                }
            }
        }

        // 近战：主机校验冷却 + 距离，伤害走正常伤害管线（吸血 / 团队治疗 / 燃烧等可触发）
        void HandleMelee(SPlayer p, ClientMsg m)
        {
            if (phase != Phase.Playing && phase != Phase.Clear) return;
            if (p.dead || p.downed) return;
            var k = Knives.All[Mathf.Clamp(p.knife, 0, Knives.All.Length - 1)];
            bool heavy = m.i == 1; var a = heavy ? k.heavy : k.light;
            if (time < p.meleeNext - 0.12f) return;                    // 冷却（留一点网络抖动余量）
            p.meleeNext = time + a.interval;
            Ev(new Ev { k = EvK.Melee, p = p.id, v = heavy ? 1 : 0, t = p.knife });
            var s = p.stats;
            float berserk = 1 + s.berserk * Mathf.Floor((1 - p.hp / s.maxHp) * 10);
            int n = 0;
            foreach (var h in m.hits)
            {
                if (n >= a.targets) break;
                SEnemy e;
                if (!enemies.TryGetValue(h.e, out e)) continue;
                float dist = Mathf.Sqrt(D2(e.x, e.z, p.x, p.z));
                if (dist > a.reach + Def(e).bodyR + 1.2f) continue;        // 距离校验
                n++;
                for (int hit = 0; hit < a.hits; hit++)
                {
                    if (!enemies.ContainsKey(e.id)) break;
                    float dmg = a.dmg * Mathf.Max(0.2f, s.dmgMul) * berserk * (1 + 0.04f * (floor - 1)) * DmgMods(p, e, dist);
                    bool crit = R01() < s.crit;
                    if (crit) dmg *= s.critMul; else dmg *= s.noncritMul;
                    if (h.h > 0) dmg *= 1.25f;                                  // 刺到头部小幅加成
                    DamageEnemy(e, dmg, p, new DmgOpt { crit = crit, head = h.h > 0 });
                }
            }
        }

        float DmgMods(SPlayer p, SEnemy e, float dist)
        {
            var s = p.stats; float m = 1;
            if (s.distBonus > 0) m += Mathf.Min(15 * s.distBonus, s.distBonus * Mathf.Floor(dist / 5));
            if (s.closeBonus > 0 && dist < 7) m += s.closeBonus;
            if (s.eliteDmg > 0 && (e.elite || Def(e).boss)) m += s.eliteDmg;
            if (s.lowHpExec > 0 && e.hp < e.mhp * s.lowHpExec) m += s.lowHpExecMul;
            if (p.frenzyT > 0) m += p.frenzyN * s.frenzy;
            if (s.elemBonus > 0 && (e.burnT > 0 || e.slowT > 0)) m += s.elemBonus;
            if (s.shieldDmg > 0 && p.shield > 0) m += s.shieldDmg;
            if (s.hpToDmg > 0 && s.maxHp > 100) m += s.hpToDmg * Mathf.Floor((s.maxHp - 100) / 10);
            if (s.lowHpDmg > 0 && p.hp < s.maxHp * 0.5f) m += s.lowHpDmg;
            if (s.asPower > 0 && p.c == C.Assault && p.skillT > 0) m += s.asPower;
            float banner = 0;
            foreach (var q in Players)
                if (q.stats.banner > 0 && !q.dead && (q == p || D2(q.x, q.z, p.x, p.z) < 144)) banner += q.stats.banner;
            return m * (1 + banner);
        }

        void DamageEnemy(SEnemy e, float dmg, SPlayer p, DmgOpt o)
        {
            if (!enemies.ContainsKey(e.id)) return;
            var d = Def(e);
            e.hp -= dmg;
            if (p != null)
            {
                p.dmg += dmg;
                if (!o.noProc)
                {
                    if (p.stats.lifesteal > 0)
                    {
                        float ls = dmg * p.stats.lifesteal * (p.hp < p.stats.maxHp * 0.5f ? p.stats.lowHpLeech : 1);
                        HealPlayer(p, ls);
                        if (p.stats.leechShare > 0) foreach (var q in Players) if (q != p && D2(q.x, q.z, p.x, p.z) < 225) HealPlayer(q, ls * p.stats.leechShare);
                    }
                    if (p.stats.teamHeal > 0)
                    {
                        float th = dmg * p.stats.teamHeal;
                        foreach (var q in Players) if (D2(q.x, q.z, p.x, p.z) < 225) HealPlayer(q, q == p ? th * 0.5f : th);
                    }
                    if (p.stats.slow > 0) { e.slowT = 2; e.slow = p.stats.slow; }
                    if (p.stats.burn > 0) { e.burnT = 3; e.burnDps = Mathf.Max(e.burnDps, p.stats.burn * (1 + 0.05f * floor)); e.burnSrc = p.id; }
                }
            }
            Ev(new Ev { k = EvK.Dmg, e = e.id, v = Mathf.RoundToInt(dmg), p = p != null ? p.id : 0, x = e.x, y = e.y + d.headY, z = e.z,
                f = (byte)((o.crit ? 1 : 0) | (o.head ? 2 : 0) | (o.burn ? 4 : 0)) });
            if (p != null && !o.noProc)
            {
                if (p.stats.chain > 0 && R01() < p.stats.chain) ChainLightning(e, dmg * 0.5f, p);
                if (o.gun && p.stats.arc > 0 && R01() < p.stats.arc) ArcLightning(e, dmg, p);
                if (p.stats.explosive > 0 && R01() < p.stats.explosive) Explode(e.x, e.y + 0.8f, e.z, 3.2f * p.stats.boomR, dmg * 0.7f + 10, p, e, 0);
            }
            if (p != null && p.stats.exec > 0 && e.hp > 0 && !d.boss && e.hp < e.mhp * p.stats.exec)
            {
                Ev(new Ev { k = EvK.Dmg, e = e.id, v = Mathf.RoundToInt(e.hp), p = p.id, x = e.x, y = e.y + d.headY, z = e.z, f = 1 });
                p.dmg += e.hp; e.hp = 0;
            }
            if (e.hp <= 0)
            {
                float over = -e.hp;
                KillEnemy(e, p, false, o.head);
                if (p != null && p.stats.overkill && over > 1 && !o.noProc)
                {
                    SEnemy best = null; float bd = 15 * 15;
                    foreach (var q in enemies.Values) { float dd = D2(q.x, q.z, e.x, e.z); if (dd < bd) { bd = dd; best = q; } }
                    if (best != null)
                    {
                        Ev(new Ev { k = EvK.Chain, pts = new List<Vector3> { new Vector3(e.x, e.y + 1, e.z), new Vector3(best.x, best.y + 1, best.z) } });
                        DamageEnemy(best, over, p, new DmgOpt { noProc = true });
                    }
                }
            }
        }

        // 伏特专属「连锁闪电」：从被打中的敌人跳向附近敌人，每跳伤害按 arcDmg 衰减
        void ArcLightning(SEnemy src, float dmg, SPlayer p)
        {
            var s = p.stats;
            var pts = new List<Vector3> { new Vector3(src.x, src.y + 1, src.z) };
            var cur = src; var hit = new HashSet<int> { src.id };
            float dd = dmg, r2 = s.arcRange * s.arcRange; int refund = 0;
            for (int j = 0; j < s.arcJumps; j++)
            {
                SEnemy best = null; float bd = r2;
                foreach (var e in enemies.Values)
                {
                    if (hit.Contains(e.id)) continue;
                    float d = D2(e.x, e.z, cur.x, cur.z);
                    if (d < bd) { bd = d; best = e; }
                }
                if (best == null) break;
                hit.Add(best.id);
                dd *= Mathf.Min(1, s.arcDmg);
                pts.Add(new Vector3(best.x, best.y + 1, best.z));
                if (s.arcSlow > 0) { best.slowT = 1.5f; best.slow = Mathf.Max(best.slow, s.arcSlow); }
                DamageEnemy(best, dd * Mathf.Max(1, s.arcDmg), p, new DmgOpt { noProc = true });
                if (!enemies.ContainsKey(best.id)) refund += Mathf.RoundToInt(s.arcRefund);
                cur = best;
            }
            if (pts.Count > 1) Ev(new Ev { k = EvK.Chain, f = 2, p = p.id, v = refund, pts = pts });
        }

        void ChainLightning(SEnemy src, float dmg, SPlayer p)
        {
            var pts = new List<Vector3> { new Vector3(src.x, src.y + 1, src.z) };
            var cur = src; var hit = new HashSet<int> { src.id };
            int jumps = p != null ? p.stats.chainJumps : 2;
            for (int j = 0; j < jumps; j++)
            {
                SEnemy best = null; float bd = 64;
                foreach (var e in enemies.Values)
                {
                    if (hit.Contains(e.id)) continue;
                    float d = D2(e.x, e.z, cur.x, cur.z);
                    if (d < bd) { bd = d; best = e; }
                }
                if (best == null) break;
                hit.Add(best.id);
                pts.Add(new Vector3(best.x, best.y + 1, best.z));
                DamageEnemy(best, dmg, p, new DmgOpt { noProc = true });
                cur = best;
            }
            if (pts.Count > 1) Ev(new Ev { k = EvK.Chain, pts = pts });
        }

        void Explode(float x, float y, float z, float r, float dmg, SPlayer p, SEnemy except, float hurtsPlayers, Color32? col = null, bool ring = false)
        {
            var ev = new Ev { k = EvK.Boom, x = x, y = y, z = z, r = r, f = (byte)(ring ? 32 : 0) };
            if (col.HasValue) ev.col = col.Value;
            Ev(ev);
            if (dmg > 0)
            {
                foreach (var e in enemies.Values.ToList())
                {
                    if (e == except) continue;
                    float d = Mathf.Sqrt(D2(e.x, e.z, x, z));
                    if (d < r + Def(e).r) DamageEnemy(e, dmg * (1 - 0.5f * d / (r + 1)), p, new DmgOpt { noProc = true });
                }
            }
            if (hurtsPlayers > 0)
            {
                foreach (var q in Players.ToList())
                {
                    float d = Mathf.Sqrt(D2(q.x, q.z, x, z));
                    if (d < r && Mathf.Abs(q.y - y) < 3) HurtPlayer(q, hurtsPlayers * (1 - 0.4f * d / r), x, z);
                }
            }
        }

        void KillEnemy(SEnemy e, SPlayer p, bool silent = false, bool head = false)
        {
            if (!enemies.ContainsKey(e.id)) return;
            enemies.Remove(e.id);
            var d = Def(e);
            Ev(new Ev { k = EvK.Kill, e = e.id, x = e.x, y = e.y, z = e.z, t = e.type, p = p != null ? p.id : 0, f = (byte)((e.elite ? 8 : 0) | (head ? 2 : 0)) });
            if (silent) return;
            totalKills++;
            if (p != null)
            {
                p.kills++;
                if (p.stats.killHeal > 0) HealPlayer(p, p.stats.killHeal);
                if (p.c == C.Assault) p.skillCd = Mathf.Max(0, p.skillCd - 1);
                if (p.stats.burnSpread > 0 && e.burnT > 0)
                    foreach (var q in enemies.Values)
                        if (D2(q.x, q.z, e.x, e.z) < 36) { q.burnT = 3; q.burnDps = Mathf.Max(q.burnDps, e.burnDps); q.burnSrc = p.id; }
                if (p.c == C.Sniper && head) { HealPlayer(p, 4); if (p.stats.snHeadCdr > 0) p.skillCd = Mathf.Max(0, p.skillCd - p.stats.snHeadCdr); }
                if (p.c == C.Assault && p.skillT > 0 && p.stats.asExtend > 0) p.skillT += p.stats.asExtend;
                if (p.stats.frenzy > 0) { p.frenzyN = Mathf.Min(10, (p.frenzyT > 0 ? p.frenzyN : 0) + 1); p.frenzyT = 5; }
                if (p.stats.corpseBoom > 0 && !d.boss) Explode(e.x, e.y + 0.6f, e.z, 3.5f, e.mhp * p.stats.corpseBoom, p, e, 0);
            }
            if (e.type == GameData.Bomber) Explode(e.x, 0.6f, e.z, d.blast, d.dmg * e.dmgMul, null, e, d.dmg * e.dmgMul * 0.6f);
            if (e.type == GameData.Splitter)
            {
                // 分裂囊虫：死后囊袋破开，放出 3 只爬行者（精英放 4 只）
                Ev(new Ev { k = EvK.Splash, x = e.x, z = e.z });
                int kids = e.elite ? 4 : 3;
                for (int i = 0; i < kids; i++) { float a = i * Mathf.PI * 2 / kids + R01(); spawnQueue.Add(new SSpawn { at = 0.05f + i * 0.06f, type = GameData.Crawler, hasPos = true, x = e.x + Mathf.Cos(a) * 1.1f, z = e.z + Mathf.Sin(a) * 1.1f }); }
            }
            float drop = d.boss || e.elite ? 1 : 0.07f + (e.type == GameData.Brute ? 0.25f : 0) + (p != null ? p.stats.dropBonus : 0);
            if (R01() < drop)
            {
                int count = d.boss ? 6 : 1;
                for (int i = 0; i < count; i++)
                {
                    int id = NewId();
                    pickups[id] = new SPickup { id = id, x = e.x + (count > 1 ? Rand(-3, 3) : 0), z = e.z + (count > 1 ? Rand(-3, 3) : 0) };
                }
            }
        }

        // ---------------- 技能 ----------------
        void HandleSkill(SPlayer p, ClientMsg m)
        {
            if (phase != Phase.Playing || p.dead || p.downed || p.skillCd > 0) return;
            var c = GameData.Chars[p.c]; var s = p.stats;
            p.skillCd = c.skillCd * s.skillCdMul;
            if (s.skillHeal > 0) HealPlayer(p, s.skillHeal);
            float nl = Mathf.Sqrt(m.dx * m.dx + m.dz * m.dz); if (nl < 1e-4f) nl = 1;
            float ux = m.dx / nl, uz = m.dz / nl;
            if (p.c == C.Assault)
            {
                p.skillT = c.skillDur + s.skillDur;
                Ev(new Ev { k = EvK.Skill, p = p.id, t = p.c });
            }
            else if (p.c == C.Shotgun)
            {
                float len = 10, x0 = m.x, z0 = m.z;
                float rad = 2.6f + (s.chargePower - 1) * 1.5f;
                p.shield = Mathf.Min(150, p.shield + 60 + (s.shieldDmg > 0 ? 40 : 0));
                if (s.sgFortress > 0) p.fortT = time + 3 + 2 * s.sgFortress;
                if (s.sgQuake > 0)
                {
                    float qx = x0 + ux * len, qz = z0 + uz * len;
                    var qv = GameData.PushOut(qx, qz, 0.5f, map.obs);
                    Explode(qv.x, 0.5f, qv.y, 6, 80 * s.chargePower * Mathf.Max(0.2f, s.dmgMul), p, null, 0, GameData.Hex(0x4da3ff), true);
                }
                foreach (var e in enemies.Values.ToList())
                {
                    float ex = e.x - x0, ez = e.z - z0;
                    float t = Mathf.Clamp(ex * ux + ez * uz, 0, len);
                    float px = x0 + ux * t, pz = z0 + uz * t;
                    float rr = rad + Def(e).r;
                    if (D2(e.x, e.z, px, pz) < rr * rr && e.y < 4)
                    {
                        if (!Def(e).boss)
                        {
                            e.stun = 1.5f;
                            float side = Mathf.Sign(ex * -uz + ez * ux); if (side == 0) side = 1;
                            e.vx = ux * 6 + -uz * side * 9; e.vz = uz * 6 + ux * side * 9;
                        }
                        DamageEnemy(e, 50 * s.chargePower * s.dmgMul, p, new DmgOpt { noProc = true });
                    }
                }
                Ev(new Ev { k = EvK.Skill, p = p.id, t = p.c, x = x0, z = z0, a = ux, b = uz });
            }
            else if (p.c == C.Sniper)
            {
                p.charges = s.phantomShots; p.skillT = c.skillDur; p.invisT = 3;
                foreach (var e in enemies.Values)
                {
                    float dd = D2(e.x, e.z, p.x, p.z);
                    if (dd < 49 && !Def(e).boss)
                    {
                        float l = Mathf.Sqrt(dd); if (l < 0.01f) l = 1;
                        e.stun = 1.2f; e.vx = (e.x - p.x) / l * 12; e.vz = (e.z - p.z) / l * 12;
                    }
                }
                Ev(new Ev { k = EvK.Boom, x = p.x, y = 0.3f, z = p.z, r = 7, col = GameData.Hex(0xb46bff), f = 32 });
                Ev(new Ev { k = EvK.Skill, p = p.id, t = p.c });
            }
            else if (p.c == C.Gunslinger)
            {
                var cands = new List<KeyValuePair<float, SEnemy>>();
                foreach (var e in enemies.Values)
                {
                    float ex = e.x - p.x, ez = e.z - p.z, el = Mathf.Sqrt(ex * ex + ez * ez); if (el < 0.01f) el = 0.01f;
                    if (el > 70) continue;
                    if ((ex * ux + ez * uz) / el < Mathf.Cos(0.75f)) continue;
                    if (Def(e).fly <= 0 && GameData.SegBlocked(p.x, p.z, e.x, e.z, map.obs, 1.4f)) continue;
                    cands.Add(new KeyValuePair<float, SEnemy>(el, e));
                }
                var tg = cands.OrderBy(kv => kv.Key).Take(s.markTargets).Select(kv => kv.Value).ToList();
                Ev(new Ev { k = EvK.Skill, p = p.id, t = p.c });
                if (tg.Count > 0)
                    Ev(new Ev { k = EvK.Shot, p = p.id, x = p.x, y = p.y + 1.5f, z = p.z, f = 16 | 64, pts = tg.Select(e => new Vector3(e.x, e.y + Def(e).headY, e.z)).ToList() });
                foreach (var e in tg)
                {
                    float dmg = c.gun.dmg * s.dmgMul * DmgMods(p, e, 10) * s.headMul * 3;
                    if (R01() < s.crit) dmg *= s.critMul;
                    DamageEnemy(e, dmg, p, new DmgOpt { head = true, crit = true });
                    if (s.gsBoom > 0) Explode(e.x, e.y + 1, e.z, 3, dmg * s.gsBoom, p, null, 0, GameData.Hex(0xff4d4d));
                    if (s.gsReset > 0 && !enemies.ContainsKey(e.id)) p.skillCd = Mathf.Max(0, p.skillCd - s.gsReset);
                }
            }
            else if (p.c == C.Engineer)
            {
                float x = m.x, z = m.z;
                if (float.IsNaN(x) || float.IsNaN(z)) { x = p.x; z = p.z; }
                int count = 1 + s.turretCount;
                // 同一玩家最多同时存在 6 座，超出移除最早的
                var mine = turrets.Values.Where(t => t.owner == p.id).OrderBy(t => t.id).ToList();
                for (int i = 0; i < mine.Count + count - s.turretMax && i < mine.Count; i++) turrets.Remove(mine[i].id);
                for (int i = 0; i < count; i++)
                {
                    // 额外的哨塔放在玩家左右两侧
                    float ox = 0, oz = 0;
                    if (i > 0) { float side = i % 2 == 1 ? -1 : 1; float dist = 3.2f * ((i + 1) / 2); ox = -uz * side * dist; oz = ux * side * dist; }
                    var v = GameData.PushOut(x + ox, z + oz, 0.6f, map.obs);
                    float lim = map.half - 1; v.x = Mathf.Clamp(v.x, -lim, lim); v.y = Mathf.Clamp(v.y, -lim, lim);
                    int id = NewId();
                    turrets[id] = new STurret { id = id, owner = p.id, x = v.x, z = v.y, t = c.skillDur + 6 * s.turretBoost, boost = s.turretBoost };
                    Ev(new Ev { k = EvK.Skill, p = p.id, t = p.c, x = v.x, z = v.y });
                }
            }
        }

        internal void TickTurrets(float dt)
        {
            foreach (var t in turrets.Values.ToList())
            {
                t.t -= dt;
                if (t.t <= 0) { turrets.Remove(t.id); continue; }
                float mul = 1 + 0.5f * t.boost;
                SPlayer owner; players.TryGetValue(t.owner, out owner);
                var os = owner != null ? owner.stats : null;
                float range = os != null ? os.turretRange : 1;
                foreach (var p in Players) if (!p.dead && !p.downed && D2(p.x, p.z, t.x, t.z) < 36 * range * range) HealPlayer(p, 8 * mul * dt * (os != null ? os.turretHeal : 1));
                t.cd -= dt;
                if (t.cd <= 0)
                {
                    SEnemy best = null; float bd = 18 * 18 * range * range;
                    foreach (var e in enemies.Values)
                    {
                        float d = D2(e.x, e.z, t.x, t.z);
                        if (d < bd && !GameData.SegBlocked(t.x, t.z, e.x, e.z, map.obs, 1.6f)) { bd = d; best = e; }
                    }
                    if (best != null)
                    {
                        t.cd = 0.25f / (1 + (os != null ? os.turretRate : 0));
                        float td = 12 * mul * (os != null ? Mathf.Max(0.5f, os.dmgMul + 0.2f * os.turretChain) : 1);
                        Ev(new Ev { k = EvK.Chain, f = 1, pts = new List<Vector3> { new Vector3(t.x, 1.9f, t.z), new Vector3(best.x, best.y + 1, best.z) } });
                        DamageEnemy(best, td, owner, new DmgOpt { noProc = true });
                        if (os != null && os.turretChain > 0 && enemies.ContainsKey(best.id)) ChainLightning(best, td * 0.6f, owner);
                    }
                    else t.cd = 0.1f;
                }
            }
        }

        void TickPickups()
        {
            foreach (var k in pickups.Values.ToList())
            {
                foreach (var p in Players)
                {
                    if (p.dead || p.downed) continue;
                    float pr = 1.8f * p.stats.pickupRange;
                    if (p.stats.pickupHeal > 0 && D2(p.x, p.z, k.x, k.z) < pr * pr && p.hp < p.stats.maxHp)
                    {
                        HealPlayer(p, 25 * p.stats.pickupHeal);
                        pickups.Remove(k.id);
                        Ev(new Ev { k = EvK.Pickup, p = p.id });
                        break;
                    }
                }
            }
        }

        // ---------------- 敌人 AI ----------------
        void FireProj(SEnemy e, float tx, float ty, float tz, float spd, float dmg, float sy = float.NaN, float r = 0.35f, byte kind = 0, float life = 5)
        {
            float syy = e.y + (float.IsNaN(sy) ? Def(e).headY * 0.8f : sy);
            float dx = tx - e.x, dy = ty - syy, dz = tz - e.z;
            float l = Mathf.Sqrt(dx * dx + dy * dy + dz * dz); if (l < 1e-4f) l = 1;
            int id = NewId();
            proj[id] = new SProj { id = id, x = e.x, y = syy, z = e.z, vx = dx / l * spd, vy = dy / l * spd, vz = dz / l * spd, dmg = dmg, life = life, r = r, kind = kind };
        }

        void TickEnemies(float dt)
        {
            var obs = map.obs;
            flowT -= dt; if (flowT <= 0 || flowMap != map) { flowT = 0.4f; UpdateFlow(); }
            var list = enemies.Values.ToList();
            foreach (var e in list)
            {
                if (!enemies.ContainsKey(e.id)) continue;
                var d = Def(e);
                if (e.burnT > 0)
                {
                    e.burnT -= dt; e.burnAcc += e.burnDps * dt;
                    if (e.burnAcc >= 3 || e.burnT <= 0)
                    {
                        float v = e.burnAcc; e.burnAcc = 0;
                        SPlayer src; players.TryGetValue(e.burnSrc, out src);
                        DamageEnemy(e, v, src, new DmgOpt { noProc = true, burn = true });
                        if (!enemies.ContainsKey(e.id)) continue;
                    }
                }
                if (Mathf.Abs(e.vx) + Mathf.Abs(e.vz) > 0.05f)
                {
                    e.x += e.vx * dt; e.z += e.vz * dt;
                    float k = Mathf.Pow(0.02f, dt); e.vx *= k; e.vz *= k;
                }
                if (e.stun > 0) { e.stun -= dt; e.wind = 0; CollideEnemy(e); continue; }

                var tgt = NearestTarget(e);
                e.atkCd -= dt;
                if (d.boss) { BossAI(e, d, tgt, dt); CollideEnemy(e); continue; }
                if (tgt == null) { CollideEnemy(e); continue; }
                float dx = tgt.x - e.x, dz = tgt.z - e.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz); if (dist < 0.001f) dist = 0.001f;
                float ux = dx / dist, uz = dz / dist;
                e.yaw = Mathf.Atan2(ux, uz);
                if (e.slowT > 0) e.slowT -= dt;
                float spd = d.spd * e.spdMul * (e.slowT > 0 ? 1 - e.slow : 1);
                float mx = 0, mz = 0;

                if (e.type == GameData.Phaser && PhaserBlink(e, tgt, dist, ux, uz, dt)) { CollideEnemy(e); continue; }
                if (e.type == GameData.Crawler || e.type == GameData.Brute || e.type == GameData.Phaser || e.type == GameData.Splitter)
                {
                    if (e.wind > 0)
                    {
                        e.wind -= dt;
                        if (e.wind <= 0)
                        {
                            e.atkCd = d.cd;
                            if (dist < d.range + 0.6f && Mathf.Abs(tgt.y - e.y) < 2.5f) HurtPlayer(tgt, d.dmg * e.dmgMul, e.x, e.z, e);
                        }
                    }
                    else if (dist < d.range && e.atkCd <= 0) e.wind = e.type == GameData.Brute ? 0.55f : e.type == GameData.Splitter ? 0.4f : 0.3f;
                    else
                    {
                        float s = spd;
                        if (e.type == GameData.Brute)
                        {
                            e.charge -= dt;
                            if (e.charge < -7 && dist < 18 && dist > 5) { e.charge = 1.1f; Ev(new Ev { k = EvK.Roar, e = e.id, x = e.x, z = e.z }); }
                            if (e.charge > 0) s *= 3.2f;
                        }
                        mx = ux * s; mz = uz * s;
                    }
                }
                else if (e.type == GameData.Bomber)
                {
                    if (e.wind > 0)
                    {
                        e.wind -= dt;
                        if (e.wind <= 0) { KillEnemy(e, null); continue; }
                        mx = ux * spd * 0.3f; mz = uz * spd * 0.3f;
                    }
                    else if (dist < 2.4f) e.wind = 0.55f;
                    else { mx = ux * spd; mz = uz * spd; }
                }
                else if (e.type == GameData.Warden)
                {
                    // 愈合图腾：躲在后排（保持 ~14 米），每 4.5 秒给 9 米内的同伴回 25% 血；自己不攻击，所以要优先打掉
                    if (dist > d.pref + 3) { mx = ux * spd; mz = uz * spd; }
                    else if (dist < d.pref - 3) { mx = -ux * spd; mz = -uz * spd; }
                    else { float sgn = e.id % 2 == 1 ? 1 : -1; mx = -uz * spd * 0.5f * sgn; mz = ux * spd * 0.5f * sgn; }
                    if (e.atkCd <= 0) { e.atkCd = d.cd; WardenPulse(e); }
                }
                else if (e.type == GameData.Spitter || e.type == GameData.Drone)
                {
                    float ty = tgt.y + (tgt.crouch ? 0.8f : 1.2f);
                    bool los = !GameData.SegBlocked(e.x, e.z, tgt.x, tgt.z, obs, Mathf.Min(e.y + 1, ty));
                    e.orbit += dt * 0.6f;
                    if (!los || dist > d.pref + 4) { mx = ux * spd; mz = uz * spd; }
                    else if (dist < d.pref - 4) { mx = -ux * spd * 0.8f; mz = -uz * spd * 0.8f; }
                    else { float sgn = e.id % 2 == 1 ? 1 : -1; mx = -uz * spd * 0.6f * sgn; mz = ux * spd * 0.6f * sgn; }
                    if (e.wind > 0)
                    {
                        e.wind -= dt; mx *= 0.2f; mz *= 0.2f;
                        if (e.wind <= 0)
                        {
                            e.atkCd = d.cd * Rand(0.85f, 1.2f);
                            if (e.type == GameData.Drone)
                            {
                                for (int k = 0; k < 2; k++) FireProj(e, tgt.x + Rand(-0.5f, 0.5f), ty, tgt.z + Rand(-0.5f, 0.5f), d.pspd, d.dmg * e.dmgMul, float.NaN, 0.22f, 1);
                            }
                            else
                            {
                                FireProj(e, tgt.x, ty, tgt.z, d.pspd, d.dmg * e.dmgMul);
                                if (e.elite) { FireProj(e, tgt.x + 2, ty, tgt.z + 2, d.pspd, d.dmg * e.dmgMul); FireProj(e, tgt.x - 2, ty, tgt.z - 2, d.pspd, d.dmg * e.dmgMul); }
                            }
                        }
                    }
                    else if (los && e.atkCd <= 0 && dist < 34) e.wind = 0.45f;
                    if (e.type == GameData.Drone) e.y = d.fly + Mathf.Sin(time * 2 + e.id) * 0.4f;
                }
                if (d.fly <= 0 && (mx != 0 || mz != 0)) { var v = Steer(e, mx, mz, tgt); mx = v.x; mz = v.y; }
                e.x += mx * dt; e.z += mz * dt;
                CollideEnemy(e);
                CheckStuck(e, tgt, dist, dt);
            }
            // 互相分离
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i]; if (!enemies.ContainsKey(a.id)) continue;
                float ra = Def(a).r;
                for (int j = i + 1; j < list.Count; j++)
                {
                    var b = list[j]; if (!enemies.ContainsKey(b.id)) continue;
                    if (Mathf.Abs(a.y - b.y) > 2) continue;
                    float rr = ra + Def(b).r;
                    float dx = b.x - a.x, dz = b.z - a.z, d2 = dx * dx + dz * dz;
                    if (d2 < rr * rr && d2 > 1e-6f)
                    {
                        float dd = Mathf.Sqrt(d2), push = (rr - dd) * 0.5f;
                        float wa = Def(a).boss ? 0 : 1, wb = Def(b).boss ? 0 : 1;
                        a.x -= dx / dd * push * wa; a.z -= dz / dd * push * wa;
                        b.x += dx / dd * push * wb; b.z += dz / dd * push * wb;
                    }
                }
            }
        }

        // ===== 流场寻路：1 米格子，从所有活着的玩家开始做 BFS，每 0.4 秒更新 =====
        int[] flow; bool[] fblk; int fn; float fx0, flowT; MapData flowMap;
        readonly Queue<int> fq = new Queue<int>();
        void BuildFlowGrid()
        {
            fn = Mathf.CeilToInt(map.half * 2) + 2; fx0 = -fn / 2f;
            fblk = new bool[fn * fn]; flow = new int[fn * fn]; flowMap = map;
            for (int j = 0; j < fn; j++) for (int i = 0; i < fn; i++)
                fblk[j * fn + i] = GameData.InsideObstacle(fx0 + i + 0.5f, fx0 + j + 0.5f, 0.5f, map.obs, 0.55f) || Mathf.Abs(fx0 + i + 0.5f) > map.half - 0.5f || Mathf.Abs(fx0 + j + 0.5f) > map.half - 0.5f;
        }
        void UpdateFlow()
        {
            if (flowMap != map || flow == null) BuildFlowGrid();
            for (int k = 0; k < flow.Length; k++) flow[k] = int.MaxValue;
            fq.Clear();
            foreach (var p in Players)
            {
                if (p.dead || p.downed) continue;
                int pi = Mathf.FloorToInt(p.x - fx0), pj = Mathf.FloorToInt(p.z - fx0);
                // 玩家站在高台 / 墙边时自己的格子是「挡住」的：从附近能走的格子出发
                for (int rad = 0; rad <= 4; rad++)
                {
                    bool any = false;
                    for (int dj = -rad; dj <= rad; dj++) for (int di = -rad; di <= rad; di++)
                    {
                        int i = pi + di, j = pj + dj; if (i < 0 || j < 0 || i >= fn || j >= fn) continue;
                        int c = j * fn + i; if (fblk[c] || flow[c] == 0) continue;
                        flow[c] = 0; fq.Enqueue(c); any = true;
                    }
                    if (any && rad >= 1) break;
                }
            }
            while (fq.Count > 0)
            {
                int c = fq.Dequeue(), ci = c % fn, cj = c / fn, v = flow[c] + 1;
                if (ci > 0 && !fblk[c - 1] && flow[c - 1] > v) { flow[c - 1] = v; fq.Enqueue(c - 1); }
                if (ci < fn - 1 && !fblk[c + 1] && flow[c + 1] > v) { flow[c + 1] = v; fq.Enqueue(c + 1); }
                if (cj > 0 && !fblk[c - fn] && flow[c - fn] > v) { flow[c - fn] = v; fq.Enqueue(c - fn); }
                if (cj < fn - 1 && !fblk[c + fn] && flow[c + fn] > v) { flow[c + fn] = v; fq.Enqueue(c + fn); }
            }
        }
        // 当前位置往「离玩家更近」的相邻格子走的方向；没有可用信息时返回 0
        public Vector2 FlowDir(float x, float z)
        {
            if (flow == null || flowMap != map) return Vector2.zero;
            int ci = Mathf.FloorToInt(x - fx0), cj = Mathf.FloorToInt(z - fx0);
            if (ci < 1 || cj < 1 || ci >= fn - 1 || cj >= fn - 1) return Vector2.zero;
            int best = int.MaxValue; int bi = 0, bj = 0;
            for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
            {
                if (di == 0 && dj == 0) continue;
                int c = (cj + dj) * fn + ci + di;
                if (fblk[c] || flow[c] == int.MaxValue) continue;
                if (di != 0 && dj != 0 && (fblk[cj * fn + ci + di] || fblk[(cj + dj) * fn + ci])) continue;   // 不切墙角
                int v = flow[c] * 2 + (di != 0 && dj != 0 ? 1 : 0);
                if (v < best) { best = v; bi = di; bj = dj; }
            }
            if (best == int.MaxValue) return Vector2.zero;
            var dir = new Vector2(fx0 + ci + bi + 0.5f - x, fx0 + cj + bj + 0.5f - z);
            return dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.zero;
        }

        // 简单绕障
        Vector2 Steer(SEnemy e, float mx, float mz, SPlayer tgt)
        {
            float sp = Mathf.Sqrt(mx * mx + mz * mz);
            if (sp < 0.01f) return new Vector2(mx, mz);
            var obs = map.obs;
            float r = Def(e).r, look = r + 1.0f, ux = mx / sp, uz = mz / sp;
            Func<float, float, bool> free = (ax, az) => !GameData.InsideObstacle(e.x + ax * look, e.z + az * look, 0.5f, obs, r * 0.8f);
            // y = 0.1：深渊 / 熔岩 / 台阶 / 矮掩体都算挡路（地面敌人跨不过去）
            bool direct = tgt == null || !GameData.SegBlocked(e.x, e.z, tgt.x, tgt.z, obs, 0.1f);
            if (!direct)
            {
                // 绕不过去的长墙 / 深渊：沿流场（到最近玩家的寻路距离）走
                var fd = FlowDir(e.x, e.z);
                if (fd.sqrMagnitude > 0.01f) { e.detourT = 0; return fd * sp; }
            }
            if (free(ux, uz) && (direct || e.detourT <= 0)) { e.detourT = 0; return new Vector2(mx, mz); }
            if (e.detourT > 0) e.detourT -= 1f / 30f;
            if (e.side == 0) e.side = R01() < 0.5f ? 1 : -1;
            foreach (float a in new[] { 0.5f, 0.9f, 1.3f, 1.7f, 2.2f })
            {
                foreach (int sd in new[] { e.side, -e.side })
                {
                    float c = Mathf.Cos(a * sd), sn = Mathf.Sin(a * sd);
                    float vx = ux * c - uz * sn, vz = ux * sn + uz * c;
                    if (free(vx, vz)) { e.side = sd; e.detourT = 0.6f; return new Vector2(vx * sp, vz * sp); }
                }
            }
            return new Vector2(mx, mz);
        }

        void CheckStuck(SEnemy e, SPlayer tgt, float dist, float dt)
        {
            e.stuckClock += dt;
            if (e.stuckClock < 2) return;
            e.stuckClock = 0;
            float moved = float.IsNaN(e.sx) ? 99 : Mathf.Sqrt(D2(e.x, e.z, e.sx, e.sz));
            e.sx = e.x; e.sz = e.z;
            bool ranged = e.type == GameData.Spitter || e.type == GameData.Drone || e.type == GameData.Warden;
            if (tgt != null && moved < 0.6f && e.stun <= 0 && dist > (ranged ? 30 : 4)) e.stuckN++; else e.stuckN = 0;
            if (e.stuckN >= 3) { e.stuckN = 0; Relocate(e); }
        }

        // 相位潜行者：每隔几秒先在目标身后亮起预警圈，0.45 秒后闪现过去再出手（state 1 = 正在蓄力闪现）
        bool PhaserBlink(SEnemy e, SPlayer tgt, float dist, float ux, float uz, float dt)
        {
            if (e.state == 1)
            {
                e.orbit -= dt;
                if (e.orbit <= 0 && e.tx.Count > 0)
                {
                    Ev(new Ev { k = EvK.Splash, x = e.x, z = e.z });
                    e.x = e.tx[0].x; e.z = e.tx[0].y; e.state = 0; e.charge = 0;
                    Ev(new Ev { k = EvK.Splash, x = e.x, z = e.z });
                    e.atkCd = 0; e.wind = 0.32f;
                }
                return true;
            }
            if (tgt == null) return false;
            e.charge -= dt;
            if (e.charge < -4.5f && e.wind <= 0 && dist > 5 && dist < 22)
            {
                for (int k = 0; k < 6; k++)
                {
                    float a = Mathf.Atan2(uz, ux) + Rand(-0.9f, 0.9f);
                    float x = tgt.x + Mathf.Cos(a) * 2.2f, z = tgt.z + Mathf.Sin(a) * 2.2f;
                    if (Mathf.Abs(x) > map.half - 1 || Mathf.Abs(z) > map.half - 1 || GameData.InsideObstacle(x, z, 0.5f, map.obs, 0.3f)) continue;
                    e.tx.Clear(); e.tx.Add(new Vector2(x, z)); e.state = 1; e.orbit = 0.45f;
                    Ev(new Ev { k = EvK.Tele, x = x, z = z, r = 1.3f, a = 0.45f });
                    return true;
                }
                e.charge = -3;
            }
            return false;
        }
        // 愈合图腾的脉冲：用绿色电弧连到每个被治疗的同伴
        void WardenPulse(SEnemy e)
        {
            var pts = new List<Vector3>(); int n = 0;
            foreach (var q in enemies.Values)
            {
                if (q == e || Def(q).boss || q.hp >= q.mhp || D2(q.x, q.z, e.x, e.z) > 81) continue;
                q.hp = Mathf.Min(q.mhp, q.hp + q.mhp * 0.25f); n++;
                Ev(new Ev { k = EvK.Chain, f = 1, pts = new List<Vector3> { new Vector3(e.x, e.y + 1.9f, e.z), new Vector3(q.x, q.y + 1, q.z) } });
            }
            Ev(new Ev { k = EvK.Tele, x = e.x, z = e.z, r = 9, a = 0.35f });
        }

        void Relocate(SEnemy e)
        {
            var ps = AlivePlayers();
            if (ps.Count == 0) return;
            var p = ps[rnd.Next(ps.Count)];
            float h = map.half - 2;
            for (int i = 0; i < 40; i++)
            {
                float a = R01() * Mathf.PI * 2, rr = 9 + R01() * 7;
                float x = p.x + Mathf.Cos(a) * rr, z = p.z + Mathf.Sin(a) * rr;
                if (Mathf.Abs(x) > h || Mathf.Abs(z) > h || GameData.InsideObstacle(x, z, 0.5f, map.obs, 1.2f)) continue;
                if (GameData.SegBlocked(x, z, p.x, p.z, map.obs, 1.2f)) continue;
                markers.Add(new SMarker { x = x, z = z, t = 0.6f });
                e.x = x; e.z = z; e.vx = e.vz = 0;
                return;
            }
        }

        void CollideEnemy(SEnemy e)
        {
            var d = Def(e);
            if (d.fly > 0)
            {
                float h = map.half - 1;
                e.x = Mathf.Clamp(e.x, -h, h); e.z = Mathf.Clamp(e.z, -h, h);
                return;
            }
            var v = GameData.PushOut(e.x, e.z, d.r, map.obs);
            float lim = map.half - d.r - 0.1f;
            e.x = Mathf.Clamp(v.x, -lim, lim); e.z = Mathf.Clamp(v.y, -lim, lim);
        }

        void BossAI(SEnemy e, EnemyDef d, SPlayer tgt, float dt)
        {
            int n = players.Count;
            bool enraged = e.hp < e.mhp * 0.5f;
            e.t += dt;
            if (e.type == GameData.Colossus)
            {
                // 裂隙巨像：近身横扫 / 震地 / 三连震地 / 冲撞 / 落石 / 弹幕环 / 召唤。每招都有地面预警，半血后更快更凶。
                float cdMul = enraged ? 0.6f : 1;
                if (tgt != null && e.atk == 0)
                {
                    float dx = tgt.x - e.x, dz = tgt.z - e.z, dist = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz));
                    e.yaw = Mathf.Atan2(dx, dz);
                    float sp = d.spd * (enraged ? 1.45f : 1);
                    if (dist > 3.5f) { var v = Steer(e, dx / dist * sp, dz / dist * sp, tgt); e.x += v.x * dt; e.z += v.y * dt; }
                }
                if (e.atk == 0 && e.atkCd <= 0 && tgt != null)
                {
                    float dist = Mathf.Sqrt(D2(tgt.x, tgt.z, e.x, e.z));
                    float r = R01(); e.state = 0;
                    if (dist < 6.5f && r < 0.55f) e.atk = 6;                      // 近身横扫
                    else if (dist > 9 && r < 0.35f) e.atk = 4;                    // 冲撞
                    else { r = R01(); e.atk = r < 0.2f ? 1 : r < 0.38f ? 7 : r < 0.58f ? 2 : r < 0.82f ? 5 : r < 0.9f ? 4 : 3; }
                    if (e.atk == 3 && enemies.Count > 10) e.atk = 5;
                    switch (e.atk)
                    {
                        case 1: e.wind = enraged ? 0.9f : 1.15f; Ev(new Ev { k = EvK.Tele, x = e.x, z = e.z, r = 10, a = e.wind }); break;
                        case 2: e.wind = 0.55f; break;
                        case 3: e.wind = 0.7f; Ev(new Ev { k = EvK.Roar, e = e.id, x = e.x, z = e.z }); break;
                        case 4:
                        {
                            e.wind = enraged ? 0.7f : 0.9f;
                            float dx = tgt.x - e.x, dz = tgt.z - e.z, l = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz));
                            e.tx.Clear(); e.tx.Add(new Vector2(dx / l, dz / l));
                            for (int i = 1; i <= 6; i++) Ev(new Ev { k = EvK.Tele, x = e.x + dx / l * i * 3, z = e.z + dz / l * i * 3, r = 2.4f, a = e.wind + 0.15f * i });
                            Ev(new Ev { k = EvK.Roar, e = e.id, x = e.x, z = e.z });
                            break;
                        }
                        case 5:
                            e.wind = 0.4f;
                            foreach (var p in AlivePlayers())
                                for (int i = 0; i < (enraged ? 5 : 3); i++)
                                {
                                    float x = p.x + (i == 0 ? 0 : Rand(-4.5f, 4.5f)), z = p.z + (i == 0 ? 0 : Rand(-4.5f, 4.5f));
                                    Ev(new Ev { k = EvK.Tele, x = x, z = z, r = 2.2f, a = 1.25f });
                                    int id = NewId();
                                    proj[id] = new SProj { id = id, x = x, y = 19, z = z, vy = -15, dmg = 24 * e.dmgMul, life = 3, r = 1.9f, kind = 2 };
                                }
                            break;
                        case 6:
                        {
                            e.wind = enraged ? 0.45f : 0.6f;
                            float fx = Mathf.Sin(e.yaw), fz = Mathf.Cos(e.yaw);
                            e.tx.Clear(); e.tx.Add(new Vector2(e.x + fx * 3.2f, e.z + fz * 3.2f));
                            Ev(new Ev { k = EvK.Tele, x = e.tx[0].x, z = e.tx[0].y, r = 5f, a = e.wind });
                            break;
                        }
                        case 7: e.wind = 0.75f; e.tx.Clear(); e.tx.Add(new Vector2(tgt.x, tgt.z)); Ev(new Ev { k = EvK.Tele, x = tgt.x, z = tgt.z, r = 6, a = 0.75f }); break;
                    }
                }
                if (e.atk != 0)
                {
                    e.wind -= dt;
                    if (e.atk == 1 && e.wind <= 0)
                    {
                        Ev(new Ev { k = EvK.Boom, x = e.x, y = 0.3f, z = e.z, r = 10, f = 32 });
                        foreach (var p in Players.ToList()) if (D2(p.x, p.z, e.x, e.z) < 100 && p.y < 0.9f) HurtPlayer(p, d.dmg * e.dmgMul, e.x, e.z);
                        e.atk = 0; e.atkCd = 1.6f * cdMul;
                    }
                    else if (e.atk == 2 && e.wind <= 0)
                    {
                        int k = enraged ? 22 : 16;
                        for (int i = 0; i < k; i++)
                        {
                            float a = (i / (float)k) * Mathf.PI * 2 + e.state * 0.19f;
                            FireProj(e, e.x + Mathf.Cos(a) * 10, 1.2f, e.z + Mathf.Sin(a) * 10, 14, 12 * e.dmgMul, 2.5f, 0.5f, 2);
                        }
                        e.state++; e.wind = 0.42f;
                        if (e.state >= (enraged ? 4 : 3)) { e.atk = 0; e.atkCd = 1.5f * cdMul; }
                    }
                    else if (e.atk == 3 && e.wind <= 0)
                    {
                        for (int i = 0; i < 2 + n; i++) { var v = FindSpawn(10); spawnQueue.Add(new SSpawn { at = 1, type = R01() < 0.6f ? GameData.Crawler : GameData.Bomber, x = v.x, z = v.y, hasPos = true }); }
                        e.atk = 0; e.atkCd = 1.4f * cdMul;
                    }
                    else if (e.atk == 4 && e.wind <= 0)
                    {
                        // 冲撞：1.1 秒内高速直冲，撞到的人吃伤害并被击退
                        if (e.state == 0) { e.state = 1; e.charge = 1.1f; }
                        var dir = e.tx.Count > 0 ? e.tx[0] : new Vector2(Mathf.Sin(e.yaw), Mathf.Cos(e.yaw));
                        e.charge -= dt;
                        e.x += dir.x * 16 * dt; e.z += dir.y * 16 * dt;
                        foreach (var p in Players.ToList())
                        {
                            int bit = 1 << (p.id & 15);
                            if ((e.state & (bit << 1)) != 0 || D2(p.x, p.z, e.x, e.z) > (d.r + 1.1f) * (d.r + 1.1f) || p.y > 2) continue;
                            e.state |= bit << 1;
                            HurtPlayer(p, 30 * e.dmgMul, e.x, e.z);
                        }
                        bool wall = GameData.InsideObstacle(e.x + dir.x * (d.r + 0.4f), e.z + dir.y * (d.r + 0.4f), 0.5f, map.obs);
                        if (e.charge <= 0 || wall)
                        {
                            Ev(new Ev { k = EvK.Boom, x = e.x, y = 0.3f, z = e.z, r = 5, f = 32 });
                            foreach (var p in Players.ToList()) if (D2(p.x, p.z, e.x, e.z) < 25 && p.y < 0.9f) HurtPlayer(p, 18 * e.dmgMul, e.x, e.z);
                            e.atk = 0; e.charge = 0; e.atkCd = (wall ? 1.9f : 1.3f) * cdMul; if (wall) e.stun = 0.9f;
                        }
                    }
                    else if (e.atk == 5 && e.wind <= 0) { e.atk = 0; e.atkCd = 1.2f * cdMul; }
                    else if (e.atk == 6 && e.wind <= 0)
                    {
                        var c = e.tx.Count > 0 ? e.tx[0] : new Vector2(e.x, e.z);
                        Ev(new Ev { k = EvK.Boom, x = c.x, y = 0.6f, z = c.y, r = 5, f = 32 });
                        foreach (var p in Players.ToList()) if (D2(p.x, p.z, c.x, c.y) < 25 && p.y < 2.2f) HurtPlayer(p, 26 * e.dmgMul, e.x, e.z);
                        e.state++;
                        if (enraged && e.state < 2) { e.wind = 0.45f; float fx = Mathf.Sin(e.yaw), fz = Mathf.Cos(e.yaw); if (tgt != null) e.yaw = Mathf.Atan2(tgt.x - e.x, tgt.z - e.z); fx = Mathf.Sin(e.yaw); fz = Mathf.Cos(e.yaw); e.tx[0] = new Vector2(e.x + fx * 3.2f, e.z + fz * 3.2f); Ev(new Ev { k = EvK.Tele, x = e.tx[0].x, z = e.tx[0].y, r = 5, a = 0.45f }); }
                        else { e.atk = 0; e.atkCd = 0.9f * cdMul; }
                    }
                    else if (e.atk == 7 && e.wind <= 0)
                    {
                        // 追踪三连震地：每次砸在目标脚下，半径 6
                        var c = e.tx.Count > 0 ? e.tx[0] : new Vector2(e.x, e.z);
                        Ev(new Ev { k = EvK.Boom, x = c.x, y = 0.3f, z = c.y, r = 6, f = 32 });
                        foreach (var p in Players.ToList()) if (D2(p.x, p.z, c.x, c.y) < 36 && p.y < 0.9f) HurtPlayer(p, 20 * e.dmgMul, c.x, c.y);
                        e.state++;
                        if (e.state < 3 && tgt != null) { e.wind = enraged ? 0.5f : 0.65f; e.tx[0] = new Vector2(tgt.x, tgt.z); Ev(new Ev { k = EvK.Tele, x = tgt.x, z = tgt.z, r = 6, a = e.wind }); }
                        else { e.atk = 0; e.atkCd = 1.3f * cdMul; }
                    }
                }
            }            else if (e.type == GameData.Queen)
            {
                float cx = tgt != null ? tgt.x : 0, cz = tgt != null ? tgt.z : 0;
                e.orbit += dt * (enraged ? 0.55f : 0.4f);
                float gx = cx + Mathf.Cos(e.orbit) * 13, gz = cz + Mathf.Sin(e.orbit) * 13;
                float dx = gx - e.x, dz = gz - e.z, dl = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz));
                float sp = Mathf.Min(dl, d.spd * dt * 1.6f);
                e.x += dx / dl * sp; e.z += dz / dl * sp;
                e.y = d.fly + Mathf.Sin(time * 1.3f) * 1.2f;
                if (tgt != null) e.yaw = Mathf.Atan2(tgt.x - e.x, tgt.z - e.z);
                if (e.atk == 0 && e.atkCd <= 0)
                {
                    float r = R01();
                    e.atk = r < 0.45f ? 1 : r < 0.75f ? 2 : 3; e.wind = 0.5f; e.state = 0;
                }
                if (e.atk != 0)
                {
                    e.wind -= dt;
                    if (e.atk == 1 && e.wind <= 0)
                    {
                        foreach (var p in AlivePlayers()) if (p.invisT <= 0) FireProj(e, p.x + Rand(-1, 1), p.y + 1.1f, p.z + Rand(-1, 1), 24, d.dmg * e.dmgMul, 0, 0.3f, 1);
                        e.state++; e.wind = 0.18f;
                        if (e.state >= (enraged ? 8 : 5)) { e.atk = 0; e.atkCd = 1.6f; }
                    }
                    else if (e.atk == 2 && e.wind <= 0)
                    {
                        foreach (var p in AlivePlayers())
                        {
                            for (int i = 0; i < (enraged ? 7 : 5); i++)
                            {
                                float x = p.x + Rand(-5, 5), z = p.z + Rand(-5, 5);
                                Ev(new Ev { k = EvK.Tele, x = x, z = z, r = 1.6f, a = 1.2f });
                                int id = NewId();
                                proj[id] = new SProj { id = id, x = x, y = 16, z = z, vy = -12, dmg = 18 * e.dmgMul, life = 3, r = 1.2f, kind = 2 };
                            }
                        }
                        e.atk = 0; e.atkCd = 2.2f;
                    }
                    else if (e.atk == 3 && e.wind <= 0)
                    {
                        for (int i = 0; i < 2 + n; i++) spawnQueue.Add(new SSpawn { at = 0.8f, type = GameData.Drone, x = e.x + Rand(-3, 3), z = e.z + Rand(-3, 3), hasPos = true });
                        e.atk = 0; e.atkCd = 2.5f;
                    }
                }
            }
            else if (e.type == GameData.Core)
            {
                e.x = 0; e.z = 0; e.y = d.fly + Mathf.Sin(time) * 0.5f;
                e.yaw = Mathf.Repeat(e.yaw + dt * (enraged ? 1.2f : 0.7f), Mathf.PI * 2);
                e.charge -= dt;
                if (e.charge <= 0)
                {
                    e.charge = enraged ? 0.16f : 0.22f;
                    int arms = enraged ? 4 : 3;
                    for (int i = 0; i < arms; i++)
                    {
                        float a = e.yaw + (i / (float)arms) * Mathf.PI * 2;
                        FireProj(e, Mathf.Cos(a) * 20, 1.3f, Mathf.Sin(a) * 20, 11, 10 * e.dmgMul, 0, 0.45f, 2, 6);
                    }
                }
                if (e.atk == 0 && e.atkCd <= 0)
                {
                    e.atk = R01() < 0.5f ? 1 : 2; e.wind = e.atk == 1 ? 1.5f : 0.3f;
                    var alive = AlivePlayers();
                    if (e.atk == 1) foreach (var p in alive) Ev(new Ev { k = EvK.Tele, x = p.x, z = p.z, r = 3.5f, a = 1.5f });
                    e.tx = alive.Select(p => new Vector2(p.x, p.z)).ToList();
                }
                if (e.atk != 0)
                {
                    e.wind -= dt;
                    if (e.atk == 1 && e.wind <= 0)
                    {
                        foreach (var v in e.tx) Explode(v.x, 0.5f, v.y, 3.5f, 0, null, null, 30 * e.dmgMul);
                        e.atk = 0; e.atkCd = 3;
                    }
                    else if (e.atk == 2 && e.wind <= 0)
                    {
                        int[] types = { GameData.Crawler, GameData.Bomber, GameData.Spitter, GameData.Drone, GameData.Brute };
                        int lim = enraged ? 5 : 4;
                        for (int i = 0; i < 2 + n + (enraged ? 2 : 0); i++) { var v = FindSpawn(10); spawnQueue.Add(new SSpawn { at = 1, type = types[rnd.Next(lim)], x = v.x, z = v.y, hasPos = true }); }
                        e.atk = 0; e.atkCd = 4;
                    }
                }
            }
        }

        void TickProjectiles(float dt)
        {
            var obs = map.obs;
            foreach (var pr in proj.Values.ToList())
            {
                pr.life -= dt; pr.vy -= pr.g * dt;
                pr.x += pr.vx * dt; pr.y += pr.vy * dt; pr.z += pr.vz * dt;
                bool dead = pr.life <= 0 || pr.y < 0 || Mathf.Abs(pr.x) > map.half + 2 || Mathf.Abs(pr.z) > map.half + 2;
                if (!dead && GameData.InsideObstacle(pr.x, pr.z, pr.y, obs)) dead = true;
                if (!dead)
                {
                    foreach (var p in Players.ToList())
                    {
                        if (p.dead || p.downed) continue;
                        float hh = p.crouch ? 0.65f : 0.9f;   // 蹲下：受击判定矮一截
                        float dy = pr.y - (p.y + hh), rr = pr.r + 0.45f;
                        if (D2(pr.x, pr.z, p.x, p.z) < rr * rr && Mathf.Abs(dy) < hh + 0.1f + pr.r)
                        {
                            HurtPlayer(p, pr.dmg, pr.x - pr.vx, pr.z - pr.vz);
                            dead = true; break;
                        }
                    }
                }
                if (dead)
                {
                    if (pr.y < 0.3f && pr.kind == 2) Ev(new Ev { k = EvK.Splash, x = pr.x, z = pr.z });
                    proj.Remove(pr.id);
                }
            }
        }

        // ---------------- 快照 ----------------
        public Snapshot MakeSnapshot()
        {
            var s = new Snapshot
            {
                ph = phase, fl = floor, wv = wave, wvs = waves, seed = map != null ? map.seed : 0, host = hostId,
                left = enemies.Count + spawnQueue.Count, pt = phaseTimer, rt = Mathf.RoundToInt(runTime), tk = totalKills,
            };
            SEnemy boss;
            if (bossId != 0 && enemies.TryGetValue(bossId, out boss)) { s.bossName = Def(boss).name; s.bossHp = Mathf.CeilToInt(boss.hp); s.bossM = Mathf.CeilToInt(boss.mhp); }
            foreach (var p in Players)
            {
                s.players.Add(new PlayerState
                {
                    id = p.id, n = p.name, c = p.c, x = p.x, y = p.y, z = p.z, yaw = p.yaw, pitch = p.pitch,
                    hp = Mathf.CeilToInt(p.hp), sh = Mathf.CeilToInt(p.shield), mhp = Mathf.RoundToInt(p.stats.maxHp),
                    dn = p.downed, dead = p.dead, inv = p.invisT > 0, cr = p.crouch && !p.downed, dt = p.downT, rv = p.revive, cd = p.skillCd, st2 = Mathf.Max(0, p.skillT),
                    ch = p.charges, k = p.kills, dmg = Mathf.RoundToInt(p.dmg), dw = p.downs, floorTp = p.floorTp,
                    offers = p.offers != null ? new List<int>(p.offers) : null, ups = new List<int>(p.ups),
                    kn = p.knife, ks = p.skin, slot = p.slot,
                });
            }
            foreach (var e in enemies.Values)
            {
                s.en.Add(new EnemyState
                {
                    id = e.id, type = (byte)e.type, x = e.x, y = e.y, z = e.z, hp = Mathf.CeilToInt(e.hp), mhp = Mathf.CeilToInt(e.mhp), yaw = e.yaw,
                    flags = (byte)((e.elite ? 1 : 0) | (e.wind > 0 ? 2 : 0) | (e.stun > 0 ? 4 : 0) | (e.burnT > 0 ? 8 : 0) | (e.charge > 0 ? 16 : 0) | (e.slowT > 0 ? 32 : 0)),
                });
            }
            foreach (var q in proj.Values) s.pr.Add(new ProjState { id = q.id, x = q.x, y = q.y, z = q.z, vx = q.vx, vy = q.vy, vz = q.vz, kind = q.kind, r = q.r });
            foreach (var k in pickups.Values) s.pk.Add(new PickupState { id = k.id, x = k.x, z = k.z });
            foreach (var t in turrets.Values) s.tu.Add(new TurretState { id = t.id, x = t.x, z = t.z, owner = t.owner, t = t.t });
            foreach (var m in markers) s.mk.Add(new MarkerState { x = m.x, z = m.z, t = m.t, boss = m.boss });
            if (mode != PvpMode.None) FillPvpSnap(s);
            s.ev = events; events = new List<Ev>();
            return s;
        }
    }
}
