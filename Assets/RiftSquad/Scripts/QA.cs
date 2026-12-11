// 裂隙小队 · 自动化 QA：命令行 -riftqa <日志> 时运行，不打开画面。
// 1) 每张强化卡：在固定随机种子的主机模拟里实际开火 / 击杀 / 受伤 / 放技能 / 回合 tick，
//    和不拿卡时对比，确认卡的效果真的改变了数值或行为。
// 2) 流派等级：每一级都要让属性发生变化；专属流派只对本角色生效。
// 3) 强化选项：专属卡不会刷给别的角色、进阶卡要先有前置卡、不会超过上限。
// 4) 联机协议：客户端消息 / 快照编码后再解码，关键字段一致（含蹲下）。
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace RiftSquad
{
    public static class QA
    {
        static StringBuilder log; static int fails, checks;
        static void Check(bool ok, string what) { checks++; if (!ok) { fails++; log.AppendLine("FAIL " + what); } }

        // 只在玩家本地（客户端）生效、主机模拟里测不到的属性：用公式检查
        static readonly HashSet<string> ClientFields = new HashSet<string> { "rateMul", "magMul", "reloadMul", "speedMul", "jumps", "jumpMul", "dashCdMul", "pickupRange",
            "rateRamp", "rampMax", "pierce", "snPhantomRate", "killRate", "dropBonus", "pickupHeal", "taunt", "chainJumps", "boomR", "markTargets", "turretMax" };

        public static string Run(Game g = null)
        {
            log = new StringBuilder(); fails = 0; checks = 0;
            if (g != null)
            {
                // 持刀姿势（相机空间数值检查）：每个角色 × 每把刀，待机 + 挥砍 + 检视逐帧
                try
                {
                    for (int c = 0; c < 5; c++)
                    {
                        var gl = new StringBuilder(); int nb = g.GripAudit(gl, c);
                        Check(nb == 0, "knife grip char " + c + " bad=" + nb + "\n" + gl);
                        if (c == C.Gunslinger) log.Append(gl);
                    }
                    Check(!Models.UseKaneHands(C.Gunslinger) || Models.kaneHandsBuilt > 0, "kane fp hands built");
                }
                catch (System.Exception ex) { Check(false, "grip audit threw " + ex); }
            }
            Sim.testGod = false;
            CardChecks();
            TagChecks();
            OfferChecks();
            ProtoChecks();
            ClientFormulaChecks();
            try { PvpChecks(); } catch (System.Exception ex) { Check(false, "PVP checks threw " + ex); }
            try { MusicChecks(); } catch (System.Exception ex) { Check(false, "music checks threw " + ex); }
            // 更新提示的版本比较
            Check(Game.NewerThan("v1.2.0", "1.1.0") && Game.NewerThan("v1.1.1", "1.1.0") && Game.NewerThan("v2", "1.9.9") && Game.NewerThan("v1.10.0", "1.9.0"), "version newer");
            // 高精度凯恩：4 级 LOD 共用同一套骨骼；命中框和每级网格的包围盒对齐
            Check(Models.HDAvailable(C.Gunslinger), "kane hd loads");
            if (Models.HDAvailable(C.Gunslinger))
            {
                var kv = Models.Player(C.Gunslinger, "qa");
                var lods = kv.GetComponent<LODGroup>().GetLODs();
                Check(lods.Length == 4, "kane hd 4 lods");
                var b0 = ((SkinnedMeshRenderer)lods[0].renderers[0]).bones;
                bool same = true; float topErr = 0;
                foreach (var l in lods) { var smr = (SkinnedMeshRenderer)l.renderers[0]; if (smr.bones.Length != b0.Length || smr.sharedMesh.bindposes.Length != b0.Length) same = false; for (int i = 0; i < b0.Length && i < smr.bones.Length; i++) if (smr.bones[i] != b0[i] || smr.bones[i].name != b0[i].name) same = false; float top = smr.sharedMesh.bounds.max.y * kv.transform.Find("inner/hdMesh").localScale.y + kv.transform.Find("inner/hdMesh").localPosition.y; topErr = Mathf.Max(topErr, Mathf.Abs(top - 2.0f)); }
                Check(same, "kane hd lods share bones");
                Check(topErr < 0.06f, "kane hd lod height " + topErr);
                var headC = kv.head.TransformPoint(kv.hitHead); var torso = kv.inner.TransformPoint(kv.hitTorsoC);
                Check(headC.y > 1.6f && headC.y < 1.95f && kv.hitHeadR > 0.1f && kv.hitHeadR < 0.2f, "kane hd head hitbox " + headC.y);
                Check(torso.y > 0.9f && torso.y < 1.5f && headC.y - kv.hitHeadR > torso.y + kv.hitTorsoS.y / 2 - 0.12f, "kane hd torso hitbox");
                // v1.3.1 骨架动作：60 根骨、各级网格权重齐全、需要的动作都在、绑定姿势下脚在地上
                var kr = Models.LoadKaneRig();
                Check(kr != null && kv.kaneAnim != null, "kane rig loads");
                if (kr != null)
                {
                    Check(kr.names.Length == 60 && b0.Length == 60, "kane rig 60 bones " + b0.Length);
                    foreach (var cn in new[] { "Walking", "Running", "run_fast_3", "Walk_Backward_with_Gun_1_inplace", "Crouch_Walk_Left_with_Gun", "Jump_Over_Obstacle_2_inplace", "Hit_Reaction_1", "dying_backwards", "Cheer_with_Both_Hands" })
                        Check(kr.clips.ContainsKey(cn) && kr.clips[cn].nF > 5, "kane clip " + cn);
                    bool wOk = true; foreach (var l in lods) { var m = ((SkinnedMeshRenderer)l.renderers[0]).sharedMesh; var bw = m.boneWeights; for (int i = 0; i < bw.Length; i += 97) { float s = bw[i].weight0 + bw[i].weight1 + bw[i].weight2 + bw[i].weight3; if (Mathf.Abs(s - 1) > 0.01f || bw[i].boneIndex0 >= 60) wOk = false; } }
                    Check(wOk, "kane rig weights normalized");
                    var footY = kv.kaneAnim.J[kr.Ix("LeftFoot")].position.y - kv.transform.position.y;
                    Check(footY > -0.05f && footY < 0.2f, "kane rig foot on ground " + footY);
                }
                Object.DestroyImmediate(kv.gameObject);
            }
            Check(!Game.NewerThan("v1.1.0", "1.1.0") && !Game.NewerThan("v1.0", "1.1.0") && !Game.NewerThan("", "1.1.0") && !Game.NewerThan("v1.1.0-beta", "1.1.0"), "version not newer");
            Check(Game.TestBuild && Game.DevBuild, "test build has F8 menu");
            // 游戏内更新：只接受本仓库 Release 地址；校验文件解析；更新脚本带备份 / 还原 / 重启
            Check(Game.UpdateUrlOk(Game.AssetPrefix + "v1.4.0/RiftSquad_Game.zip", false), "update url ok");
            Check(!Game.UpdateUrlOk("https://evil.example.com/RiftSquad_Game.zip", false) && !Game.UpdateUrlOk("https://github.com/someone/RiftSquad/releases/download/v1/RiftSquad_Game.zip", false)
                && !Game.UpdateUrlOk("http://127.0.0.1:8000/x.zip", false) && Game.UpdateUrlOk("http://127.0.0.1:8000/x.zip", true) && !Game.UpdateUrlOk(Game.AssetPrefix + "../../x.zip", false) && !Game.UpdateUrlOk(null, true), "update url rejects others");
            Check(Game.ParseSha("ABCDEF0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789  RiftSquad_Game.zip\n") == "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789" && Game.ParseSha("nope") == null, "update sha parse");
            var us = Game.UpdateScript(123, @"C:\t\new", @"C:\Games\Rift Squad's", @"C:\t\u.log", "", @"C:\t");
            Check(us.Contains("_backup") && us.Contains("/MIR") && us.Contains("RiftSquad.exe") && us.Contains("'C:\\Games\\Rift Squad''s'") && us.Contains("-Id 123"), "update script backup/restore/quote");
            log.AppendLine("[QA] checks=" + checks + " fails=" + fails + " result=" + (fails == 0 ? "PASS" : "FAIL"));
            return log.ToString();
        }

        // ---------- 1. 每张卡 ----------
        static Dictionary<string, float> Measure(int c, List<int> ups, int seed)
        {
            var R = new Dictionary<string, float>();
            var sim = new Sim(); sim.Seed(seed);
            sim.AddPlayer(1, "qa", c); sim.AddPlayer(2, "ally", C.Engineer);
            sim.Handle(1, new ClientMsg { t = Msg.Start });
            sim.enemies.Clear(); sim.spawnQueue.Clear(); sim.proj.Clear();
            var p = sim.players[1]; var p2 = sim.players[2];
            p.ups.AddRange(ups); sim.Recalc(p);
            R["maxHp"] = p.stats.maxHp;
            // 进入新的一层：开局护盾
            p.shield = 0; sim.NextFloor(); sim.enemies.Clear(); sim.spawnQueue.Clear(); sim.proj.Clear(); R["floorShield"] = p.shield;
            // 满血时的溢出治疗
            p.hp = p.stats.maxHp; p.shield = 0; sim.HealPlayer(p, 50); R["overShield"] = p.shield;
            p.x = 0; p.z = 0; p2.x = 1.5f; p2.z = 0;
            p.hp = p.stats.maxHp * 0.4f; p.shield = 0; p2.hp = p2.stats.maxHp * 0.5f;
            System.Func<SEnemy, float> lost = e => e.mhp - e.hp;
            System.Func<int, float, float, bool, SEnemy> spawn = (type, x, z, el) => { var e = sim.SpawnEnemy(type, x, z, el); e.hp = e.mhp = 100000; return e; };
            System.Action<SEnemy, bool> fire = (e, head) => sim.Handle(1, new ClientMsg { t = Msg.Fire, o = new Vector3(0, 1.5f, 0),
                hits = new List<HitInfo> { new HitInfo { e = e.id, h = head ? 20 : 0, b = head ? 0 : 20, d = Mathf.Sqrt(e.x * e.x + e.z * e.z) } } });

            // 开火 30 次（每 3 次一次爆头）
            var e1 = spawn(GameData.Brute, 0, 6, false); var e2 = spawn(GameData.Brute, 2.5f, 7, true); var e3 = spawn(GameData.Crawler, -2, 7.5f, false);
            float hp0 = p.hp, ahp0 = p2.hp;
            for (int i = 0; i < 90; i++) fire(e1, i % 3 == 0);
            R["dmg"] = lost(e1); R["splash"] = lost(e2) + lost(e3);
            R["heal"] = p.hp - hp0; R["allyHeal"] = p2.hp - ahp0; R["shield"] = p.shield;
            R["slow"] = e1.slowT > 0 ? e1.slow : 0; R["burn"] = e1.burnDps;
            // 精英伤害
            float e2before = lost(e2); fire(e2, false); R["eliteHit"] = lost(e2) - e2before;
            // 对燃烧 / 减速中的敌人
            var el = spawn(GameData.Brute, -3, 6, false); el.burnT = 3; el.slowT = 2; el.slow = 0.2f; fire(el, false); R["elemHit"] = lost(el); sim.enemies.Remove(el.id);
            // 远距离 / 贴脸
            var far = spawn(GameData.Brute, 0, 40, false); fire(far, false); R["farHit"] = lost(far);
            var near = spawn(GameData.Brute, 0, 3, false); fire(near, false); R["nearHit"] = lost(near);
            sim.enemies.Remove(far.id); sim.enemies.Remove(near.id);

            // 击杀：e1 剩 1 血（带燃烧）
            e1.hp = 1; e1.burnT = 3; e1.burnDps = 5; e3.burnT = 0;
            hp0 = p.hp; float sp0 = lost(e2) + lost(e3); float cd0 = p.skillCd = 10;
            fire(e1, true);
            R["killHeal"] = p.hp - hp0; R["killSplash"] = lost(e2) + lost(e3) - sp0; R["frenzy"] = p.frenzyT; R["burnSpread"] = e3.burnT;
            R["killCdr"] = cd0 - p.skillCd;
            // 斩杀 / 残血加成：1000 血剩 12.5%
            var ex = sim.SpawnEnemy(GameData.Brute, 0, 6, false); ex.mhp = 1000; ex.hp = 125;
            fire(ex, false); R["exec"] = sim.enemies.ContainsKey(ex.id) ? 125 - ex.hp : 999;
            sim.enemies.Remove(ex.id);

            // 受伤：残血 30%，一只爬行者贴身攻击
            var m = spawn(GameData.Crawler, 0, 1, false);
            p.hp = p.stats.maxHp * 0.3f; p.shield = 0; hp0 = p.hp; p.lastHurt = -99;
            sim.HurtPlayer(p, 20, m.x, m.z, m);
            R["hurt"] = hp0 - p.hp; R["reflect"] = lost(m);
            p.hp = 1; sim.HurtPlayer(p, 50, m.x, m.z, null); R["secondLife"] = p.downed ? 0 : 1; p.downed = false; p.hp = p.stats.maxHp * 0.5f;
            sim.enemies.Remove(m.id);

            // 技能
            foreach (var e in sim.enemies.Values.ToList()) sim.enemies.Remove(e.id);
            var s1 = spawn(GameData.Brute, 0, 5, false); var s2 = spawn(GameData.Crawler, 3, 12, false); s2.hp = 30;
            p.skillCd = 0; p.shield = 0; hp0 = p.hp;
            sim.Handle(1, new ClientMsg { t = Msg.Skill, dx = 0, dz = 1, x = 0, z = 0 });
            R["skillCd"] = p.skillCd; R["skillT"] = p.skillT; R["charges"] = p.charges; R["skillShield"] = p.shield;
            R["skillDmg"] = lost(s1) + lost(s2); R["turrets"] = sim.turrets.Count; R["skillHeal"] = p.hp - hp0;
            R["turretT"] = sim.turrets.Count > 0 ? sim.turrets.Values.Max(t => t.t) : 0;
            R["fort"] = p.fortT - sim.time;
            // 技能持续期间开火 / 击杀（突击：伤害加成、击杀延长）
            if (p.skillT > 0 && c == C.Assault)
            {
                float d0 = lost(s1); fire(s1, false); R["skillHit"] = lost(s1) - d0;
                var k1 = spawn(GameData.Crawler, 1, 6, false); k1.hp = 1; float t0 = p.skillT; fire(k1, false); R["skillExtend"] = p.skillT - t0;
            }
            // 哨塔工作 2 秒
            if (sim.turrets.Count > 0)
            {
                float d0 = lost(s1) + lost(s2); p.hp = p.stats.maxHp * 0.5f; hp0 = p.hp;
                var s3 = spawn(GameData.Crawler, 0, -14, false);   // 只有范围更大时才够得着
                for (int i = 0; i < 20; i++) sim.TickTurrets(0.1f);
                R["turretDmg"] = lost(s1) + lost(s2) - d0; R["turretFar"] = lost(s3); R["turretHeal"] = p.hp - hp0;
            }
            // 狙击：幻影子弹
            if (p.charges > 0) { float d0 = lost(s1); fire(s1, false); R["phantomHit"] = lost(s1) - d0; R["phantomHeal"] = p.hp - hp0; }

            // 回合 tick：没有敌人时的自然回复 / 护盾回充
            foreach (var e in sim.enemies.Values.ToList()) sim.enemies.Remove(e.id);
            p.hp = p.stats.maxHp * 0.5f; p.shield = 0; p.shieldBudget = p.stats.shieldRegen; p.lastHurt = -99; hp0 = p.hp;
            for (int i = 0; i < 30; i++) sim.TickPlayers(0.1f, false);
            R["regen"] = p.hp - hp0; R["shieldRegen"] = p.shield;
            // 强化选项数量
            R["offers"] = sim.RollOffers(p).Count;
            // 挑衅：爬行者在两人中间更靠近队友
            var tz = spawn(GameData.Crawler, 1.2f, 0.6f, false); var nt = sim.NearestTarget(tz); R["taunt"] = nt == p ? 1 : 0;
            return R;
        }

        static List<string> StatDiff(Stats a, Stats b)
        {
            var o = new List<string>();
            foreach (var f in typeof(Stats).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (!Equals(f.GetValue(a), f.GetValue(b))) o.Add(f.Name);
            return o;
        }

        static void CardChecks()
        {
            var baseCache = new Dictionary<int, Dictionary<string, float>>();
            for (int i = 0; i < GameData.Upgrades.Count; i++)
            {
                var u = GameData.Upgrades[i];
                int c = u.only >= 0 ? u.only : CharFor(u);
                var ups = new List<int>();
                if (!string.IsNullOrEmpty(u.req)) ups.Add(GameData.UpgradeIndex(u.req));
                var before = GameData.StatsFor(c, ups);
                var withU = new List<int>(ups) { i };
                var after = GameData.StatsFor(c, withU);
                var diff = StatDiff(before, after);
                Check(diff.Count > 0, "card " + u.id + " (" + u.name + ") changes no stat");
                // 每次都用同一个种子，前置卡也一样
                Dictionary<string, float> mb;
                int key = c * 1000 + (ups.Count > 0 ? ups[0] + 1 : 0);
                if (!baseCache.TryGetValue(key, out mb)) baseCache[key] = mb = Measure(c, ups, 1234);
                var ma = Measure(c, withU, 1234);
                var changed = ma.Keys.Where(k => !mb.ContainsKey(k) || Mathf.Abs(ma[k] - mb[k]) > 1e-3f).ToList();
                bool clientOnly = diff.All(ClientFields.Contains);
                bool ok = changed.Count > 0 || clientOnly;
                Check(ok, "card " + u.id + " (" + u.name + ") stats " + string.Join(",", diff.ToArray()) + " but no observed effect in sim");
                log.AppendLine((ok ? "ok   " : "BAD  ") + u.id.PadRight(12) + " c" + c + "  stats[" + string.Join(",", diff.ToArray()) + "]  sim[" + string.Join(",", changed.Select(k => k + ":" + mb.GetValueOrDefault0(k).ToString("0.#") + "→" + ma[k].ToString("0.#")).ToArray()) + "]");
            }
        }
        // 通用卡选一个能体现效果的角色（技能类的看对应角色）
        static int CharFor(UpgradeDef u)
        {
            if (u.id == "skillheal" || u.id == "cdr" || u.id == "timewarp") return C.Shotgun;
            return C.Assault;
        }
        static float GetValueOrDefault0(this Dictionary<string, float> d, string k) { float v; return d.TryGetValue(k, out v) ? v : 0; }

        // ---------- 2. 流派等级 ----------
        static void TagChecks()
        {
            foreach (var tb in GameData.TagBonuses)
            {
                var cards = Enumerable.Range(0, GameData.Upgrades.Count).Where(i => GameData.Upgrades[i].tag == tb.tag && string.IsNullOrEmpty(GameData.Upgrades[i].req)).ToList();
                int c = tb.owner >= 0 ? tb.owner : C.Assault;
                cards = cards.Where(i => GameData.Upgrades[i].only < 0 || GameData.Upgrades[i].only == c).ToList();
                foreach (int lvl in tb.at)
                {
                    // 拿 lvl 张该流派卡 vs lvl-1 张：差别里必须有「流派加成」带来的部分
                    var ups = new List<int>(); int k = 0;
                    while (ups.Count < lvl && k < 200) { int id = cards[k % cards.Count]; if (ups.Count(x => x == id) < GameData.Upgrades[id].max) ups.Add(id); k++; }
                    Check(ups.Count == lvl, "tag " + tb.tag + " not enough cards to reach " + lvl);
                    var withB = GameData.StatsFor(c, ups);
                    // 不加流派加成时的属性
                    var raw = GameData.BaseStats(c); foreach (var u in ups) GameData.Upgrades[u].apply(raw);
                    for (int t = 0; t < tb.at.Length; t++) if (tb.at[t] < lvl) tb.apply[t](raw);
                    if (raw.leechShare > 0) { raw.regen = 0; raw.pickupHeal = 0; }
                    var diff = StatDiff(raw, withB);
                    Check(diff.Count > 0, "tag " + tb.tag + " tier " + lvl + " adds nothing");
                    log.AppendLine("tag  " + tb.tag + " lv" + lvl + " → " + string.Join(",", diff.ToArray()));
                }
                // 专属流派：别的角色拿不到
                if (tb.owner >= 0)
                    foreach (var i in Enumerable.Range(0, GameData.Upgrades.Count).Where(i => GameData.Upgrades[i].tag == tb.tag))
                        Check(GameData.Upgrades[i].only == tb.owner, "exclusive card " + GameData.Upgrades[i].id + " not locked to its owner");
            }
        }

        // ---------- 3. 强化选项 ----------
        static void OfferChecks()
        {
            var rnd = new System.Random(5);
            for (int c = 0; c < GameData.Chars.Length; c++)
            {
                var sim = new Sim(); sim.Seed(77 + c); sim.AddPlayer(1, "qa", c); sim.Handle(1, new ClientMsg { t = Msg.Start });
                var p = sim.players[1];
                int bad = 0, seenExclusive = 0, seenAdv = 0;
                for (int run = 0; run < 60; run++)
                {
                    p.ups.Clear();
                    for (int fl = 0; fl < 14; fl++)
                    {
                        sim.Recalc(p);
                        var offers = sim.RollOffers(p);
                        if (offers.Count != offers.Distinct().Count()) bad++;
                        foreach (var o in offers)
                        {
                            var u = GameData.Upgrades[o];
                            if (u.only >= 0 && u.only != c) bad++;
                            if (u.only == c) seenExclusive++;
                            if (!string.IsNullOrEmpty(u.req)) { seenAdv++; if (!p.ups.Contains(GameData.UpgradeIndex(u.req))) bad++; }
                            if (p.ups.Count(x => x == o) >= u.max) bad++;
                        }
                        if (offers.Count > 0) p.ups.Add(offers[rnd.Next(offers.Count)]);
                    }
                }
                Check(bad == 0, "offers for char " + c + " broke rules " + bad + " times");
                Check(seenExclusive > 0, "char " + c + " never offered an exclusive card");
                log.AppendLine("offers c" + c + ": bad=" + bad + " exclusive=" + seenExclusive + " advanced=" + seenAdv);
            }
        }

        // ---------- 4. 协议 ----------
        static void ProtoChecks()
        {
            foreach (bool cr in new[] { false, true })
                foreach (int slot in new[] { 0, 1, 2 })
                {
                    var m = new ClientMsg { t = Msg.State, x = 3.5f, y = 1.2f, z = -7.25f, yaw = 1.1f, pitch = -0.3f, rv = 5, slot = slot, cr = cr };
                    var d = Proto.DecodeClient(Proto.EncodeClient(m));
                    Check(d.t == m.t && Mathf.Abs(d.x - m.x) < 0.01f && Mathf.Abs(d.z - m.z) < 0.01f && d.slot == slot && d.cr == cr && d.rv == m.rv, "client State roundtrip slot=" + slot + " cr=" + cr);
                }
            var f = new ClientMsg { t = Msg.Fire, o = new Vector3(1, 2, 3), ends = new List<Vector3> { new Vector3(4, 5, 6) }, hits = new List<HitInfo> { new HitInfo { e = 300, h = 2, b = 7, d = 12.5f } } };
            var fd = Proto.DecodeClient(Proto.EncodeClient(f));
            Check(fd.hits.Count == 1 && fd.hits[0].e == 300 && fd.hits[0].h == 2 && fd.hits[0].b == 7 && Mathf.Abs(fd.hits[0].d - 12.5f) < 0.1f, "client Fire roundtrip");
            // 快照：用真实主机模拟生成
            var sim = new Sim(); sim.AddPlayer(1, "甲", 0); sim.AddPlayer(2, "乙", 3); sim.Handle(1, new ClientMsg { t = Msg.Start });
            sim.players[2].crouch = true; sim.players[1].ups.Add(0);
            sim.Tick(0.05f);
            var snap = sim.MakeSnapshot();
            var sd = Proto.DecodeSnap(Proto.EncodeSnap(snap));
            Check(sd.players.Count == 2, "snapshot player count");
            Check(sd.players.Any(q => q.id == 2 && q.cr) && sd.players.Any(q => q.id == 1 && !q.cr), "snapshot crouch flag");
            Check(sd.fl == snap.fl && sd.en.Count == snap.en.Count, "snapshot floor / enemies");
            Check(sd.players.First(q => q.id == 1).ups.Count == 1, "snapshot upgrades");
        }

        // ---------- 5. 只在客户端生效的属性 ----------
        static void ClientFormulaChecks()
        {
            var s = GameData.StatsFor(C.Assault, new List<int>());
            var g = GameData.StatsFor(C.Assault, new List<int> { GameData.UpgradeIndex("gatling") });
            Check(g.rateMul > s.rateMul && g.magMul > s.magMul, "gatling raises rate + mag");
            // 射速随累加冷却算法：拿了加特林后的有效射速应接近 9 × 1.8
            float rate = 9 * g.rateMul, cd = 0; int shots = 0; float tt = 0;
            for (int i = 0; i < 600; i++) { cd -= 1 / 30f; tt += 1 / 30f; for (int k = 0; k < 6 && cd <= 0; k++) { cd = Game.NextCooldown(cd, rate); shots++; } }
            Check(Mathf.Abs(shots / tt - rate) / rate < 0.05f, "effective fire rate with gatling at 30fps: " + (shots / tt).ToString("0.0") + " vs " + rate.ToString("0.0"));
            // 负数保护：叠满减伤害 / 减射速的卡也不会变成 0 或负数
            var worst = new List<int>(); foreach (var id in new[] { "gatling", "bulletstorm", "lightammo", "lightammo", "lightammo", "glass", "juggernaut", "thor", "en_storm", "lifelink", "blackhole" }) worst.Add(GameData.UpgradeIndex(id));
            var w = GameData.StatsFor(C.Engineer, worst);
            Check(w.dmgMul >= 0.2f && w.rateMul >= 0.3f && w.magMul >= 0.3f, "stacked penalty cards keep multipliers positive (dmg " + w.dmgMul + ", rate " + w.rateMul + ", mag " + w.magMul + ")");
        }
        // ---------- 6. PVP：伤害 / TTK 平衡表、经济、回合流程、命中校验、投掷物、协议 ----------
        // 音乐：每首都能合成、没有 NaN / 爆音、长度够、彼此不同、循环无接缝
        static void MusicChecks()
        {
            var keys = Music.AllKeys(); var sig = new Dictionary<string, string>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var k in keys)
            {
                var d = Music.Render(k); float peak = 0, rms = 0; bool nan = false;
                for (int i = 0; i < d.Length; i++) { if (float.IsNaN(d[i]) || float.IsInfinity(d[i])) nan = true; peak = Mathf.Max(peak, Mathf.Abs(d[i])); rms += d[i] * d[i]; }
                rms = Mathf.Sqrt(rms / Mathf.Max(1, d.Length));
                Check(!nan && peak <= 1.001f && peak > 0.3f && rms > 0.03f && d.Length > 22050 * 12, "music " + k + " (len " + (d.Length / 22050f).ToString("0") + "s peak " + peak.ToString("0.00") + " rms " + rms.ToString("0.000") + ")");
                var s = new System.Text.StringBuilder(); for (int i = 0; i < 64; i++) s.Append((int)(d[(i * 7919 + 1000) % d.Length] * 100)).Append(","); sig[k] = d.Length + ":" + s;
                Check(Mathf.Abs(d[d.Length - 1] - d[0]) < 0.35f, "music " + k + " loops without a click");
            }
            Check(sig.Values.Distinct().Count() == sig.Count, "every music track is different (" + sig.Count + " tracks)");
            log.AppendLine("[MUSIC] render total " + sw.ElapsedMilliseconds + "ms for " + keys.Length + " tracks");
        }

        static void PvpChecks()
        {
            System.Func<int, int, bool, bool, int> STK = (wid, zone, ar, hel) => GameData.ShotsToKill(GameData.Weapon(wid), zone, 10, ar, hel);
            foreach (var w in GameData.Weapons)
            {
                string row = "[TTK] " + w.name.PadRight(12) + " $" + w.price;
                foreach (var cfg in new[] { new[] { 0, 0, 0 }, new[] { 0, 1, 1 }, new[] { 1, 0, 0 }, new[] { 1, 1, 0 }, new[] { 2, 1, 0 } })
                {
                    int n = GameData.ShotsToKill(w, cfg[0], 10, cfg[1] > 0, cfg[2] > 0); float t = GameData.TTK(w, cfg[0], 10, cfg[1] > 0, cfg[2] > 0);
                    row += "  " + new[] { "头", "身", "腿" }[cfg[0]] + (cfg[1] > 0 ? (cfg[2] > 0 ? "盔" : "甲") : "裸") + "=" + n + "(" + Mathf.RoundToInt(t * 1000) + "ms)";
                }
                log.AppendLine(row);
            }
            Check(STK(5, 0, true, true) == 1, "AK-7 one-taps helmet at 10m");
            Check(STK(6, 0, true, true) == 1 && GameData.ShotsToKill(GameData.Weapon(6), 0, 25, true, true) == 2, "R4: one-tap heavy within 20m, two beyond");
            Check(STK(10, 0, false, false) >= 2, "M240 never one-taps the head");
            Check(STK(11, 0, true, true) == 1 && GameData.Weapon(11).optic == 2 && GameData.Weapon(12).optic == 1, "AG-3 scoped one-tap; V9 red dot");
            foreach (var w in GameData.Weapons) Check((w.optic > 0) == (w.id == 8 || w.id == 9 || w.id == 11 || w.id == 12), w.name + " optic rule");
            Check(STK(1, 0, true, true) == 1, "R50 one-taps helmet at 10m");
            Check(STK(9, 1, true, false) == 1 && STK(9, 2, true, false) > 1, "HX-50: body one-shot, legs not");
            Check(STK(8, 0, true, true) == 1 && STK(8, 1, true, false) == 2, "SR-2: head 1, body 2");
            Check(STK(0, 0, false, false) == 2 && STK(0, 1, false, false) == 4, "P9: head 2, body 4");
            Check(STK(2, 1, false, false) == 2 && STK(2, 0, true, true) == 1, "M6: body 2, head 1");
            Check(GameData.ShotsToKill(GameData.Weapon(4), 1, 2, true, false) == 1 && GameData.ShotsToKill(GameData.Weapon(4), 1, 14, true, false) >= 2, "S12: one-shot point blank, not at 14m");
            foreach (var w in GameData.Weapons) if (w.id != 9 && w.id != 4 && w.id != 8) Check(GameData.ShotsToKill(w, 1, 10, false, false) >= 2, w.name + " cannot one-shot bare body");
            float tAk = GameData.TTK(GameData.Weapon(5), 1, 10, true, false), tM4 = GameData.TTK(GameData.Weapon(6), 1, 10, true, false), tSmg = GameData.TTK(GameData.Weapon(3), 1, 10, true, false);
            Check(tAk > 0.2f && tAk < 0.6f && tM4 > 0.2f && tM4 < 0.6f && tSmg < 0.8f, "rifle / smg body TTK within 0.2–0.8s (AK " + tAk + ", R4 " + tM4 + ", K9 " + tSmg + ")");
            Check(GameData.LossBonus(1) == 1400 && GameData.LossBonus(3) == 2400 && GameData.LossBonus(9) == 3400, "loss bonus ladder");
            Check(GameData.KillReward(3, false, false) == 600 && GameData.KillReward(9, false, false) == 100 && GameData.KillReward(-1, true, false) == 1500, "kill rewards");

            // ---- 地图：两边出生点互相看不见；出生点不在障碍物里 ----
            for (int mi = 0; mi < GameData.PvpMapNames.Length; mi++)
            {
                var pm = GameData.GenPvpMap(mi); int seen = 0, inside = 0;
                foreach (var a in pm.spA) foreach (var b in pm.spB) if (!GameData.SegBlocked(a.x, a.z, b.x, b.z, pm.obs, 1.0f)) seen++;
                foreach (var a in pm.spA.Concat(pm.spB).Concat(pm.spF)) if (GameData.InsideObstacle(a.x, a.z, 0.4f, pm.obs, 0.5f)) inside++;
                var bzA = Sim.BuyZone(pm, 1);
                bool zoneFree = true; for (float x = -9; x <= 9; x += 1) for (float z = -4.5f; z <= 5; z += 1) if (GameData.InsideObstacle(bzA.x + x, bzA.z + z, 0.3f, pm.obs, 0.2f)) zoneFree = false;
                Check(seen == 0, GameData.PvpMapNames[mi] + ": spawns cannot see each other (" + seen + " open lines)");
                Check(inside == 0 && pm.spF.Count >= 10, GameData.PvpMapNames[mi] + ": spawn points clear (" + inside + " blocked, ffa " + pm.spF.Count + ")");
                Check(zoneFree, GameData.PvpMapNames[mi] + ": buy zone is open floor");
            }

            // ---- 团队模式完整流程 ----
            Sim.pvpTestFF = false;
            var sim = new Sim(); sim.Seed(77);
            sim.AddPlayer(1, "甲", 0); sim.AddPlayer(2, "乙", 3); sim.AddPlayer(3, "丙", 1);
            sim.Handle(1, new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.Team, i = 0 });
            Check(sim.mode == PvpMode.Team, "PvpCfg sets team mode");
            Check(sim.players[1].team == 1 && sim.players[2].team == 2 && sim.players[3].team == 1, "auto team assignment A/B/A (got " + sim.players[1].team + sim.players[2].team + sim.players[3].team + ")");
            sim.Handle(2, new ClientMsg { t = Msg.Team, c = 3, i = 2 });   // 非房主不能移动别人
            Check(sim.players[3].team == 1, "non-host cannot move others");
            sim.Handle(1, new ClientMsg { t = Msg.Team, c = 3, i = 0 });   // 房主把丙移到观战
            Check(sim.players[3].team == 0, "host moves player to spectators");
            sim.Handle(3, new ClientMsg { t = Msg.Team, i = 1 });
            Check(sim.players[3].team == 1, "player picks own team");
            sim.Handle(1, new ClientMsg { t = Msg.Start });
            Check(sim.phase == Phase.Buy && sim.round == 1, "start → buy phase round 1");
            var p1 = sim.players[1]; var p2 = sim.players[2]; var p3 = sim.players[3];
            Check(p1.money == 800 && p1.wS == 0 && p1.wP < 0, "start money 800 + starter pistol");
            sim.Handle(1, new ClientMsg { t = Msg.Buy, i = 5 });
            Check(p1.wP < 0 && p1.money == 800, "cannot afford AK with 800");
            sim.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.BuyKevlar });
            Check(p1.armor == GameData.LightArmor && p1.money == 400, "buy light armor 400");
            sim.Handle(2, new ClientMsg { t = Msg.Buy, i = 1 });
            Check(p2.wS == 1 && p2.money == 100, "buy R50 700");
            // 购买区限制
            sim.Handle(1, new ClientMsg { t = Msg.State, x = 0, y = 0, z = 0, slot = 2 });
            Check(Mathf.Abs(p1.z - Sim.BuyZone(sim.map, 1).z) <= 5.01f, "buy phase clamps to spawn zone");
            for (int i = 0; i < 17 * 20; i++) sim.Tick(0.05f);
            Check(sim.phase == Phase.Round, "buy time over → round");
            // 把三个人摆到同一片空地（视线畅通）
            var spot = sim.map.spA[0];
            foreach (var p in new[] { p1, p2, p3 }) { p.x = spot.x; p.z = spot.z; p.y = 0; p.histN = 0; }
            p2.z = spot.z + 3; p3.x = spot.x + 2;
            Check(!GameData.SegBlocked(p1.x, p1.z, p2.x, p2.z, sim.map.obs), "test spot has line of sight");
            // 友军伤害关闭
            sim.Handle(1, new ClientMsg { t = Msg.Fire, wid = 0, o = new Vector3(p1.x, 1.5f, p1.z), hits = new List<HitInfo> { new HitInfo { e = 3, b = 1, d = 2 } } });
            Check(p3.hp >= 100, "no friendly fire");
            // 没有的武器不能开枪
            sim.Handle(1, new ClientMsg { t = Msg.Fire, wid = 9, o = new Vector3(p1.x, 1.5f, p1.z), hits = new List<HitInfo> { new HitInfo { e = 2, h = 1, d = 3 } } });
            Check(p2.hp >= 100, "cannot fire unowned weapon");
            // 腿 → 身体：P9 身体 30（无甲）
            for (int i = 0; i < 10; i++) sim.Tick(0.05f);
            sim.Handle(1, new ClientMsg { t = Msg.Fire, wid = 0, o = new Vector3(p1.x, 1.5f, p1.z), hits = new List<HitInfo> { new HitInfo { e = 2, b = 1, d = 3 } } });
            Check(p2.hp < 100 && p2.hp > 60, "P9 body hit ~30 (hp " + p2.hp + ")");
            // 射速令牌：同一时刻连发 10 条只接受到令牌数
            int before = p1.ammo[1];
            for (int i = 0; i < 10; i++) sim.Handle(1, new ClientMsg { t = Msg.Fire, wid = 0, o = new Vector3(p1.x, 1.5f, p1.z) });
            Check(before - p1.ammo[1] <= 3, "fire-rate tokens cap burst spam (" + (before - p1.ammo[1]) + " accepted)");
            // 爆头击杀 → 回合结束、奖励
            for (int i = 0; i < 10; i++) sim.Tick(0.05f);
            int m1 = p1.money, m2 = p2.money;
            sim.Handle(1, new ClientMsg { t = Msg.Fire, wid = 0, o = new Vector3(p1.x, 1.5f, p1.z), hits = new List<HitInfo> { new HitInfo { e = 2, h = 1, d = 3 } } });
            Check(p2.dead && p1.kills == 1 && p2.deaths == 1, "P9 headshot kills bare-headed enemy");
            Check(sim.phase == Phase.RoundEnd && sim.scoreA == 1, "team wipe ends round, A scores");
            Check(p1.money == m1 + 300 + 3250 && p2.money == m2 + 1400, "kill + win / loss money (" + p1.money + ", " + p2.money + ")");
            for (int i = 0; i < 6 * 20; i++) sim.Tick(0.05f);
            Check(sim.phase == Phase.Buy && sim.round == 2 && !p2.dead && p2.hp == 100, "next round respawns everyone");
            Check(p2.wS == 0 && p2.armor == 0, "dead player loses gear");
            Check(p1.armor == GameData.LightArmor, "survivor keeps armor");
            // 半场：第 7 回合重置经济
            sim.phase = Phase.RoundEnd; sim.pvpTimer = 0; sim.round = 6;
            sim.Tick(0.05f);
            Check(sim.round == 7 && p1.money == 800 && p1.armor == 0, "halftime resets economy");
            // 拿满 7 回合 → 比赛结束
            sim.scoreA = 6; for (int i = 0; i < 17 * 20; i++) sim.Tick(0.05f);
            foreach (var p in new[] { p1, p2, p3 }) { p.x = spot.x; p.z = spot.z; p.histN = 0; }
            p2.z = spot.z + 3; p2.hp = 1; p2.armor = 0;
            sim.Handle(1, new ClientMsg { t = Msg.Fire, wid = 0, o = new Vector3(p1.x, 1.5f, p1.z), hits = new List<HitInfo> { new HitInfo { e = 2, b = 1, d = 3 } } });
            for (int i = 0; i < 6 * 20; i++) sim.Tick(0.05f);
            Check(sim.phase == Phase.MatchEnd && sim.winner == 1, "first to 7 wins the match (phase " + sim.phase + ", winner " + sim.winner + ")");
            // 协议往返（含 PVP 数据）
            var snap = sim.MakeSnapshot();
            var sd = Proto.DecodeSnap(Proto.EncodeSnap(snap));
            Check(sd.pv != null && sd.pv.scoreA == snap.pv.scoreA && sd.pv.mode == (byte)PvpMode.Team && sd.pv.round == snap.pv.round, "snapshot pvp block roundtrip");
            Check(sd.players.First(q => q.id == 1).money == p1.money && sd.players.First(q => q.id == 2).team == 2, "snapshot pvp player fields");
            var fm = Proto.DecodeClient(Proto.EncodeClient(new ClientMsg { t = Msg.Fire, wid = 7, o = Vector3.one, hits = new List<HitInfo> { new HitInfo { e = 5, h = 1, b = 2, l = 3, d = 4 } } }));
            Check(fm.wid == 7 && fm.hits[0].l == 3, "fire msg carries weapon id + leg hits");

            // ---- 死斗：免费武器 / 复活 / 出生保护 ----
            var ffa = new Sim(); ffa.Seed(5);
            ffa.AddPlayer(1, "A", 0); ffa.AddPlayer(2, "B", 2);
            ffa.Handle(1, new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.FFA, i = 2 });
            ffa.Handle(1, new ClientMsg { t = Msg.Start });
            var f1 = ffa.players[1]; var f2 = ffa.players[2];
            Check(ffa.phase == Phase.Round && f1.wP == 5 && f1.armor == GameData.HeavyArmor, "FFA starts in round with free AK + armor");
            ffa.Handle(1, new ClientMsg { t = Msg.Buy, i = 9 });
            Check(f1.wP == 9, "FFA buy is free");
            for (int i = 0; i < 50; i++) ffa.Tick(0.05f);   // 过出生保护
            f2.x = f1.x; f2.z = f1.z + 3; f2.histN = 0; f1.histN = 0;
            if (GameData.SegBlocked(f1.x, f1.z, f2.x, f2.z, ffa.map.obs)) { f1.x = 0; f1.z = 0; f2.x = 0; f2.z = 3; }
            for (int i = 0; i < 30; i++) ffa.Tick(0.05f);
            ffa.Handle(1, new ClientMsg { t = Msg.Fire, wid = 9, o = new Vector3(f1.x, 1.5f, f1.z), hits = new List<HitInfo> { new HitInfo { e = 2, b = 1, d = 3 } } });
            Check(f2.dead, "FFA: HX-50 body kills armored");
            for (int i = 0; i < 60; i++) ffa.Tick(0.05f);
            Check(!f2.dead && f2.protUntil > ffa.time, "FFA respawn with spawn protection");

            // ---- 投掷物：手雷 ----
            var gs = new Sim(); gs.Seed(9);
            gs.AddPlayer(1, "投", 0); gs.AddPlayer(2, "靶", 1);
            gs.Handle(1, new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.Duel, i = 2 });
            gs.Handle(1, new ClientMsg { t = Msg.Start });
            var g1 = gs.players[1]; var g2 = gs.players[2];
            gs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.BuyUtil });
            Check(g1.q == 1 && g1.money == 500, "buy frag 300");
            for (int i = 0; i < 12 * 20; i++) gs.Tick(0.05f);
            Check(gs.phase == Phase.Round, "duel buy time 10s");
            g1.x = 0; g1.z = -6; g2.x = 0; g2.z = -3; g1.histN = g2.histN = 0;
            gs.Handle(1, new ClientMsg { t = Msg.Util, i = 0, o = new Vector3(0, 1.5f, -6), x = 0, y = -0.2f, z = 0.98f });
            Check(g1.q == 0 && gs.nades.Count == 1, "frag thrown");
            for (int i = 0; i < 40; i++) gs.Tick(0.05f);
            Check(gs.nades.Count == 0 && g2.hp < 100, "frag detonates and damages (hp " + g2.hp + ")");
            gs.Handle(2, new ClientMsg { t = Msg.Util, i = 1, o = new Vector3(0, 1.5f, -3), x = 0, y = 0, z = -1 });
            Check(gs.objs.Any(o => o.kind == 3) && gs.dynObs.Count == 1, "energy wall placed");
            Check(GameData.SegBlocked(0, -12, 0, 2, gs.dynObs) && !GameData.SegBlocked(-8, -12, -8, 2, gs.dynObs), "energy wall blocks line of sight (only where it stands)");
            gs.Handle(2, new ClientMsg { t = Msg.Util, i = 1, o = new Vector3(0, 1.5f, -3), x = 0, y = 0, z = -1 });
            Check(gs.dynObs.Count == 1, "signature only once per round");

            // ---- 投掷力度：左键远抛 / 右键近抛，只看按键，不看按住多久 ----
            System.Func<Vector3, float> Range = v0 =>
            {   // 从 1.6 米高平地出手，第一次落地的水平距离（和主机一样的重力）
                float y = 1.6f, x = 0, h = 1 / 180f; var v = v0;
                for (int i = 0; i < 2000 && y > 0.06f; i++) { v.y -= Sim.NadeGravity * h; y += v.y * h; x += new Vector2(v.x, v.z).magnitude * h; }
                return x;
            };
            var vFar = Game.ThrowVelocity(0, 0, 1, Vector3.zero);
            var vMid = Game.ThrowVelocity(0, 0, 0.5f, Vector3.zero);
            var vNear = Game.ThrowVelocity(0, 0, 0, Vector3.zero);
            float rFar = Range(vFar), rMid = Range(vMid), rNear = Range(vNear);
            Check(Mathf.Abs(vFar.magnitude - 19f) < 0.01f, "far throw 19 m/s (" + vFar.magnitude.ToString("F1") + ")");
            Check(Mathf.Abs(vNear.magnitude / vFar.magnitude - 1 / 3f) < 0.01f && Mathf.Abs(vMid.magnitude / vFar.magnitude - 2 / 3f) < 0.01f, "near = 1/3, mid = 2/3 of far");
            Check(rFar > 14 && rFar < 26, "far throw lands 14-26 m on flat ground (" + rFar.ToString("F1") + ")");
            Check(rNear > 2 && rNear < 5.5f && rMid > rNear && rMid < rFar, "near throw 2-5.5 m (" + rNear.ToString("F1") + "), mid in between (" + rMid.ToString("F1") + ")");
            var vRun = Game.ThrowVelocity(0, 0, 1, new Vector3(0, 0, 5.5f));
            var vJump = Game.ThrowVelocity(0, 0, 1, new Vector3(0, 4f, 0));
            var vFall = Game.ThrowVelocity(0, 0, 1, new Vector3(0, -6f, 0));
            Check(Range(vRun) > rFar + 3, "running throw goes further (" + Range(vRun).ToString("F1") + ")");
            Check(Range(vJump) > rFar + 1, "jump throw goes further (" + Range(vJump).ToString("F1") + ")");
            Check(Mathf.Abs(Range(vFall) - rFar) < 0.01f, "throw while falling is not dragged down");
            var vBack = Game.ThrowVelocity(0, 0, 1, new Vector3(0, 0, -5.5f));
            Check(Range(vBack) > 8, "backpedal throw still > 8 m (" + Range(vBack).ToString("F1") + ")");
            var vUp = Game.ThrowVelocity(30 * Mathf.Deg2Rad, 0, 1, Vector3.zero);
            Check(vUp.y > 0 && Range(vUp) > rFar, "30 deg up throw arcs further");
            // 贴墙扔：出手点不能在障碍物里（否则第一步就被弹回 45%）
            var ob = gs.map.obs.FirstOrDefault(o => !o.Hole && o.h > 2f && o.w > 0.8f && o.d > 0.8f && !gs.InsideObstacle(new Vector3(o.x, 1.5f, o.z - o.d / 2 - 0.35f)));
            if (ob != null)
            {
                var eye = new Vector3(ob.x, 1.5f, ob.z - ob.d / 2 - 0.35f);
                var so = gs.SafeThrowOrigin(eye, Vector3.forward);
                Check(!gs.InsideObstacle(so), "throw origin next to a wall is outside the wall");
                int nBefore = gs.nades.Count; g1.q = 1; g1.dead = false;
                gs.Handle(1, new ClientMsg { t = Msg.Util, i = 0, o = eye, x = 0, y = 0, z = 19 });
                var nn = gs.nades.Count > nBefore ? gs.nades[gs.nades.Count - 1] : null;
                Check(nn != null && !gs.InsideObstacle(new Vector3(nn.x, nn.y, nn.z)), "nade spawned against a wall starts outside it");
            }
            else Check(true, "no tall obstacle on duel map (skip wall test)");

            // ---- 购买阶段退款（参考 Valorant）----
            var rs = new Sim(); rs.Seed(11);
            rs.AddPlayer(1, "买", 0); rs.AddPlayer(2, "对", 1);
            rs.Handle(1, new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.Duel, i = 2 });
            rs.Handle(1, new ClientMsg { t = Msg.Start });
            var r1 = rs.players[1]; r1.money = 6000;
            int m0 = r1.money, ws0 = r1.wS;
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = 5 });
            Check(r1.wP == 5 && r1.money == m0 - GameData.Weapon(5).price && (Sim.RefundMask(r1) & 1) != 0, "bought rifle is refundable");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + 5 });
            Check(r1.wP == -1 && r1.money == m0, "rifle refund gives full price back");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = 6 }); rs.Handle(1, new ClientMsg { t = Msg.Buy, i = 5 });
            Check(r1.wP == 5 && r1.money == m0 - GameData.Weapon(5).price - GameData.Weapon(6).price, "swap-buy within the round");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + 5 });
            Check(r1.wP == -1 && r1.money == m0, "refund after swap-buy returns everything");
            int pid = GameData.Weapon(1) != null && GameData.Weapon(1).pistol && ws0 != 1 ? 1 : 2;
            int a1 = r1.ammo[1];
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = pid });
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + pid });
            Check(r1.wS == ws0 && r1.money == m0 && r1.ammo[1] == a1, "pistol refund returns the old pistol with ammo");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.BuyKevlar }); rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.BuyHelmet });
            Check(r1.armor == GameData.HeavyArmor && (Sim.RefundMask(r1) & 4) != 0, "armor refundable");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + Sim.BuyHelmet });
            Check(r1.armor == 0 && !r1.helmet && r1.money == m0, "armor refund (kevlar + helmet) gives all back");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.BuyUtil });
            Check(r1.q == 1 && ((Sim.RefundMask(r1) >> 3) & 7) == 1, "utility refundable count 1");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + Sim.BuyUtil });
            Check(r1.q == 0 && r1.money == m0, "utility refund");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + Sim.BuyUtil });
            Check(r1.money == m0, "cannot refund what was not bought");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = 5 });
            int mBuy = r1.money;
            for (int i = 0; i < 12 * 20; i++) rs.Tick(0.05f);
            Check(rs.phase == Phase.Round, "duel round started");
            rs.Handle(1, new ClientMsg { t = Msg.Buy, i = Sim.RefundBase + 5 });
            Check(r1.wP == 5 && r1.money == mBuy, "no refund after buy time");
            Check(Sim.RefundMask(r1) == 0 || rs.phase != Phase.Buy, "refund flags off in round");
            // 上回合留下的不能退：直接调用 BeginBuy 的效果 = 清空记录
            r1.buys.Clear();
            Check(Sim.RefundMask(r1) == 0, "carried-over weapon not refundable");
            var rec = new BuyRec { item = 5, price = 2700, prevW = -1 }; r1.buys.Add(rec); Sim.MarkUsed(r1, 5);
            Check((Sim.RefundMask(r1) & 1) == 0, "fired weapon not refundable");
            r1.buys.Clear();
            var ffaR = new Sim(); ffaR.Seed(3); ffaR.AddPlayer(1, "A", 0); ffaR.AddPlayer(2, "B", 1);
            ffaR.Handle(1, new ClientMsg { t = Msg.PvpCfg, c = (int)PvpMode.FFA, i = 2 }); ffaR.Handle(1, new ClientMsg { t = Msg.Start });
            ffaR.Handle(1, new ClientMsg { t = Msg.Buy, i = 9 });
            Check(!ffaR.PvpRefund(ffaR.players[1], 9), "FFA has no refunds (everything free)");

            // ---- 动态模糊 / 防晕设置 ----
            var mb = Resources.Load<Shader>("Shaders/RiftMotionBlur");
            Check(mb != null && (mb.isSupported || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null), "motion blur shader loads");
            float[] keep = { Comfort.Bob, Comfort.Shake, Comfort.Sway, Comfort.FovFx, Comfort.Tilt, Comfort.BlurAmt };
            bool kDot = Comfort.Dot, kBlur = Comfort.Blur;
            float pf = Comfort.ApplyPreset();
            Check(pf == 95 && Comfort.Bob <= 0.2f && Comfort.Shake <= 0.3f && Comfort.Tilt == 0 && Comfort.FovFx == 0 && Comfort.Dot && Comfort.Blur && Comfort.BlurAmt > 0.2f && Comfort.BlurAmt < 0.5f, "anti-motion-sickness preset");
            Comfort.ResetDefaults();
            Check(Comfort.DefFov >= 88 && Comfort.Blur && Comfort.BlurAmt <= 0.4f && Comfort.Bob <= 0.6f, "comfort defaults are gentle (FOV 90, blur on low)");
            Comfort.Bob = keep[0]; Comfort.Shake = keep[1]; Comfort.Sway = keep[2]; Comfort.FovFx = keep[3]; Comfort.Tilt = keep[4]; Comfort.BlurAmt = keep[5]; Comfort.Dot = kDot; Comfort.Blur = kBlur;
        }
    }
}
