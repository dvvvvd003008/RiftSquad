// 裂隙小队 · 网络协议：消息类型、快照结构与二进制读写
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace RiftSquad
{
    public enum Phase : byte { Lobby, Playing, Clear, Upgrade, GameOver, Victory, Buy, Round, RoundEnd, MatchEnd }

    public enum Msg : byte
    {
        // 客户端 → 服务器
        Join = 1, Char, Start, ToLobby, State, Fire, Skill, Pick, Melee, Loadout,
        Team, PvpCfg, Buy, Reload, Util,   // PVP：选队 / 房间设置 / 购买 / 换弹 / 投掷物与技能
        // 服务器 → 客户端
        Welcome = 50, Error, Snap,
    }

    public enum EvK : byte
    {
        Msg, Banner, Tp, Hurt, Dmg, Kill, Shot, Boom, Chain, Tele, Skill, Downed, Revived, Pickup, Splash, Roar, GameOver, Victory, Melee,
        PKill, Flash, Bounce, Money, PHit, Util,
    }

    // 通用事件：不同类型用不同字段
    public class Ev
    {
        public EvK k; public int p, e, v, t; public float x, y, z, r, a, b; public byte f; // f 位标志：1暴击 2爆头 4燃烧 8精英 16技能 32环形
        public Color32 col; public string text = "", sub = ""; public List<Vector3> pts;
    }

    public class HitInfo { public int e, h, b, l; public float d; }   // l = 腿部命中（PVP）

    public class PlayerState
    {
        public int id; public string n = ""; public int c;
        public float x, y, z, yaw, pitch;
        public int hp, sh, mhp; public bool dn, dead, inv, cr;
        public float dt, rv, cd, st2; public int ch, k, dmg, dw, floorTp;
        public List<int> offers; // null = 不在选择中
        public List<int> ups = new List<int>();
        public int kn, ks, slot; // 装备的刀 / 皮肤 / 当前武器槽
        // ---- PVP ----
        public int team, money, armor, wP = -1, wS = -1, q, deaths, assists, rf; public bool helmet, eReady, prot, revealed; public float eCd;   // rf：可退款（bit0 主武器 / bit1 手枪 / bit2 护甲 / bit3-5 投掷物个数）
    }
    // PVP 场景物体：1 烟雾 2 燃烧区 3 能量护墙 4 电弧地雷 5 侦察箭
    public struct PvpObj { public int id, owner, team; public byte kind; public float x, y, z, t, a; }
    public class PvpSnap
    {
        public byte mode, map; public int round, scoreA, scoreB, winTo, killTo, winner, half; public float timer;
        public List<PvpObj> objs = new List<PvpObj>();
    }
    public struct EnemyState { public int id; public byte type; public float x, y, z; public int hp, mhp; public byte flags; public float yaw; }
    public struct ProjState { public int id; public float x, y, z, vx, vy, vz; public byte kind; public float r; }
    public struct PickupState { public int id; public float x, z; }
    public struct TurretState { public int id; public float x, z; public int owner; public float t; }
    public struct MarkerState { public float x, z, t; public bool boss; }

    public class Snapshot
    {
        public Phase ph; public int fl, wv, wvs, seed, host, left, rt, tk; public float pt;
        public string bossName = ""; public int bossHp, bossM;
        public List<PlayerState> players = new List<PlayerState>();
        public List<EnemyState> en = new List<EnemyState>();
        public List<ProjState> pr = new List<ProjState>();
        public List<PickupState> pk = new List<PickupState>();
        public List<TurretState> tu = new List<TurretState>();
        public List<MarkerState> mk = new List<MarkerState>();
        public List<Ev> ev = new List<Ev>();
        public PvpSnap pv;   // null = 肉鸽模式
        // 客户端使用
        [NonSerialized] public float time;
        public PlayerState Player(int id) { foreach (var p in players) if (p.id == id) return p; return null; }
    }

    // 客户端发送的输入消息
    public class ClientMsg
    {
        public Msg t; public string name = ""; public int c; public float x, y, z, yaw, pitch, dx, dz; public int rv, i, slot; public bool cr; public int wid = -1;
        public Vector3 o; public List<Vector3> ends = new List<Vector3>(); public List<HitInfo> hits = new List<HitInfo>();
    }

    public static class Proto
    {
        // ---------- 写 ----------
        static void W(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s ?? ""); w.Write((ushort)Mathf.Min(b.Length, 60000)); w.Write(b, 0, Mathf.Min(b.Length, 60000)); }
        static string RS(BinaryReader r) { int n = r.ReadUInt16(); return Encoding.UTF8.GetString(r.ReadBytes(n)); }
        static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 RV(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
        static void WH(BinaryWriter w, float v) { w.Write(Mathf.FloatToHalf(v)); }
        static float RH(BinaryReader r) { return Mathf.HalfToFloat(r.ReadUInt16()); }

        public static byte[] EncodeClient(ClientMsg m)
        {
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)m.t);
                switch (m.t)
                {
                    case Msg.Join: W(w, m.name); w.Write((byte)m.c); break;
                    case Msg.Char: w.Write((byte)m.c); break;
                    case Msg.State: w.Write(m.x); w.Write(m.y); w.Write(m.z); w.Write(m.yaw); w.Write(m.pitch); w.Write(m.rv); w.Write((byte)(m.slot | (m.cr ? 128 : 0))); break;
                    case Msg.Loadout: w.Write((byte)m.c); w.Write((byte)m.i); break;
                    case Msg.Melee:
                        w.Write((byte)m.i); W(w, m.o);
                        w.Write((byte)Mathf.Min(m.hits.Count, 8));
                        for (int i = 0; i < Mathf.Min(m.hits.Count, 8); i++) { var h = m.hits[i]; w.Write(h.e); w.Write((byte)h.h); w.Write((byte)h.b); w.Write(h.d); }
                        break;
                    case Msg.Fire:
                        W(w, m.o); w.Write((sbyte)m.wid);
                        w.Write((byte)Mathf.Min(m.ends.Count, 32)); for (int i = 0; i < Mathf.Min(m.ends.Count, 32); i++) W(w, m.ends[i]);
                        w.Write((byte)Mathf.Min(m.hits.Count, 32));
                        for (int i = 0; i < Mathf.Min(m.hits.Count, 32); i++) { var h = m.hits[i]; w.Write(h.e); w.Write((byte)h.h); w.Write((byte)h.b); w.Write((byte)h.l); w.Write(h.d); }
                        break;
                    case Msg.Skill: w.Write(m.x); w.Write(m.z); w.Write(m.dx); w.Write(m.dz); break;
                    case Msg.Pick: w.Write((byte)m.i); break;
                    case Msg.Team: w.Write((byte)m.i); w.Write(m.c); break;
                    case Msg.PvpCfg: w.Write((byte)m.c); w.Write((byte)m.i); w.Write((byte)m.slot); break;
                    case Msg.Buy: w.Write((byte)m.i); break;
                    case Msg.Reload: w.Write((sbyte)m.wid); break;
                    case Msg.Util: w.Write((byte)m.i); W(w, m.o); w.Write(m.x); w.Write(m.y); w.Write(m.z); break;
                }
                return ms.ToArray();
            }
        }

        public static ClientMsg DecodeClient(byte[] data)
        {
            using (var ms = new MemoryStream(data)) using (var r = new BinaryReader(ms))
            {
                var m = new ClientMsg { t = (Msg)r.ReadByte() };
                switch (m.t)
                {
                    case Msg.Join: m.name = RS(r); m.c = r.ReadByte(); break;
                    case Msg.Char: m.c = r.ReadByte(); break;
                    case Msg.State: m.x = r.ReadSingle(); m.y = r.ReadSingle(); m.z = r.ReadSingle(); m.yaw = r.ReadSingle(); m.pitch = r.ReadSingle(); m.rv = r.ReadInt32(); { int sb = r.ReadByte(); m.slot = sb & 127; m.cr = sb >= 128; } break;
                    case Msg.Loadout: m.c = r.ReadByte(); m.i = r.ReadByte(); break;
                    case Msg.Melee:
                        {
                            m.i = r.ReadByte(); m.o = RV(r);
                            int nm = r.ReadByte();
                            for (int i = 0; i < nm; i++) m.hits.Add(new HitInfo { e = r.ReadInt32(), h = r.ReadByte(), b = r.ReadByte(), d = r.ReadSingle() });
                            break;
                        }
                    case Msg.Fire:
                        m.o = RV(r); m.wid = r.ReadSByte();
                        int ne = r.ReadByte(); for (int i = 0; i < ne; i++) m.ends.Add(RV(r));
                        int nh = r.ReadByte();
                        for (int i = 0; i < nh; i++) m.hits.Add(new HitInfo { e = r.ReadInt32(), h = r.ReadByte(), b = r.ReadByte(), l = r.ReadByte(), d = r.ReadSingle() });
                        break;
                    case Msg.Skill: m.x = r.ReadSingle(); m.z = r.ReadSingle(); m.dx = r.ReadSingle(); m.dz = r.ReadSingle(); break;
                    case Msg.Pick: m.i = r.ReadByte(); break;
                    case Msg.Team: m.i = r.ReadByte(); m.c = r.ReadInt32(); break;
                    case Msg.PvpCfg: m.c = r.ReadByte(); m.i = r.ReadByte(); m.slot = r.ReadByte(); break;
                    case Msg.Buy: m.i = r.ReadByte(); break;
                    case Msg.Reload: m.wid = r.ReadSByte(); break;
                    case Msg.Util: m.i = r.ReadByte(); m.o = RV(r); m.x = r.ReadSingle(); m.y = r.ReadSingle(); m.z = r.ReadSingle(); break;
                }
                return m;
            }
        }

        public static byte[] EncodeWelcome(int id) { return new byte[] { (byte)Msg.Welcome, (byte)id, (byte)(id >> 8), 0, 0 }; }
        public static byte[] EncodeError(string msg)
        {
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) { w.Write((byte)Msg.Error); W(w, msg); return ms.ToArray(); }
        }
        public static string DecodeError(byte[] d) { using (var ms = new MemoryStream(d, 1, d.Length - 1)) using (var r = new BinaryReader(ms)) return RS(r); }

        public static byte[] EncodeSnap(Snapshot s)
        {
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)Msg.Snap);
                w.Write((byte)s.ph); w.Write(s.pv != null); w.Write((byte)s.fl); w.Write((byte)s.wv); w.Write((byte)s.wvs); w.Write(s.seed); w.Write(s.host);
                w.Write((short)s.left); w.Write(s.rt); w.Write(s.tk); w.Write(s.pt);
                W(w, s.bossName); w.Write(s.bossHp); w.Write(s.bossM);
                w.Write((byte)s.players.Count);
                foreach (var p in s.players)
                {
                    w.Write(p.id); W(w, p.n); w.Write((byte)p.c);
                    w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(p.yaw); w.Write(p.pitch);
                    w.Write((short)p.hp); w.Write((short)p.sh); w.Write((short)p.mhp);
                    w.Write((byte)((p.dn ? 1 : 0) | (p.dead ? 2 : 0) | (p.inv ? 4 : 0) | (p.cr ? 8 : 0)));
                    WH(w, p.dt); WH(w, p.rv); WH(w, p.cd); WH(w, p.st2);
                    w.Write((byte)p.ch); w.Write(p.k); w.Write(p.dmg); w.Write((byte)p.dw); w.Write((byte)p.floorTp);
                    if (p.offers == null) w.Write((byte)255); else { w.Write((byte)p.offers.Count); foreach (var o in p.offers) w.Write((byte)o); }
                    w.Write((byte)p.ups.Count); foreach (var u in p.ups) w.Write((byte)u);
                    w.Write((byte)p.kn); w.Write((byte)p.ks); w.Write((byte)p.slot);
                    if (s.pv != null)
                    {
                        w.Write((byte)p.team); w.Write(p.money); w.Write((byte)p.armor); w.Write((sbyte)p.wP); w.Write((sbyte)p.wS); w.Write((byte)p.q); w.Write((byte)p.rf);
                        w.Write((short)p.deaths); w.Write((byte)p.assists); WH(w, p.eCd);
                        w.Write((byte)((p.helmet ? 1 : 0) | (p.eReady ? 2 : 0) | (p.prot ? 4 : 0) | (p.revealed ? 8 : 0)));
                    }
                }
                w.Write((ushort)s.en.Count);
                foreach (var e in s.en) { w.Write(e.id); w.Write(e.type); w.Write(e.x); WH(w, e.y); w.Write(e.z); w.Write(e.hp); w.Write(e.mhp); w.Write(e.flags); WH(w, e.yaw); }
                w.Write((ushort)s.pr.Count);
                foreach (var q in s.pr) { w.Write(q.id); w.Write(q.x); w.Write(q.y); w.Write(q.z); WH(w, q.vx); WH(w, q.vy); WH(w, q.vz); w.Write(q.kind); WH(w, q.r); }
                w.Write((ushort)s.pk.Count);
                foreach (var k in s.pk) { w.Write(k.id); w.Write(k.x); w.Write(k.z); }
                w.Write((byte)s.tu.Count);
                foreach (var t in s.tu) { w.Write(t.id); w.Write(t.x); w.Write(t.z); w.Write(t.owner); WH(w, t.t); }
                w.Write((byte)Mathf.Min(255, s.mk.Count));
                for (int i = 0; i < Mathf.Min(255, s.mk.Count); i++) { var m = s.mk[i]; w.Write(m.x); w.Write(m.z); WH(w, m.t); w.Write(m.boss); }
                if (s.pv != null)
                {
                    var v = s.pv;
                    w.Write(v.mode); w.Write(v.map); w.Write((byte)v.round); w.Write((byte)v.scoreA); w.Write((byte)v.scoreB); w.Write((byte)v.winTo); w.Write((byte)v.killTo); w.Write((sbyte)v.winner); w.Write((byte)v.half); w.Write(v.timer);
                    w.Write((byte)Mathf.Min(255, v.objs.Count));
                    for (int i = 0; i < Mathf.Min(255, v.objs.Count); i++) { var o = v.objs[i]; w.Write(o.id); w.Write(o.owner); w.Write((byte)o.team); w.Write(o.kind); w.Write(o.x); w.Write(o.y); w.Write(o.z); WH(w, o.t); WH(w, o.a); }
                }
                w.Write((ushort)s.ev.Count);
                foreach (var e in s.ev)
                {
                    w.Write((byte)e.k); w.Write(e.p); w.Write(e.e); w.Write(e.v); w.Write(e.t);
                    w.Write(e.x); w.Write(e.y); w.Write(e.z); w.Write(e.r); w.Write(e.a); w.Write(e.b); w.Write(e.f);
                    w.Write(e.col.r); w.Write(e.col.g); w.Write(e.col.b); w.Write(e.col.a);
                    W(w, e.text); W(w, e.sub);
                    int np = e.pts == null ? 0 : e.pts.Count; w.Write((byte)np);
                    for (int i = 0; i < np; i++) W(w, e.pts[i]);
                }
                return ms.ToArray();
            }
        }

        public static Snapshot DecodeSnap(byte[] data)
        {
            using (var ms = new MemoryStream(data)) using (var r = new BinaryReader(ms))
            {
                r.ReadByte();
                var s = new Snapshot();
                s.ph = (Phase)r.ReadByte(); bool hasPv = r.ReadBoolean(); s.fl = r.ReadByte(); s.wv = r.ReadByte(); s.wvs = r.ReadByte(); s.seed = r.ReadInt32(); s.host = r.ReadInt32();
                s.left = r.ReadInt16(); s.rt = r.ReadInt32(); s.tk = r.ReadInt32(); s.pt = r.ReadSingle();
                s.bossName = RS(r); s.bossHp = r.ReadInt32(); s.bossM = r.ReadInt32();
                int np = r.ReadByte();
                for (int i = 0; i < np; i++)
                {
                    var p = new PlayerState();
                    p.id = r.ReadInt32(); p.n = RS(r); p.c = r.ReadByte();
                    p.x = r.ReadSingle(); p.y = r.ReadSingle(); p.z = r.ReadSingle(); p.yaw = r.ReadSingle(); p.pitch = r.ReadSingle();
                    p.hp = r.ReadInt16(); p.sh = r.ReadInt16(); p.mhp = r.ReadInt16();
                    byte fl = r.ReadByte(); p.dn = (fl & 1) != 0; p.dead = (fl & 2) != 0; p.inv = (fl & 4) != 0; p.cr = (fl & 8) != 0;
                    p.dt = RH(r); p.rv = RH(r); p.cd = RH(r); p.st2 = RH(r);
                    p.ch = r.ReadByte(); p.k = r.ReadInt32(); p.dmg = r.ReadInt32(); p.dw = r.ReadByte(); p.floorTp = r.ReadByte();
                    int no = r.ReadByte();
                    if (no != 255) { p.offers = new List<int>(); for (int j = 0; j < no; j++) p.offers.Add(r.ReadByte()); }
                    int nu = r.ReadByte(); for (int j = 0; j < nu; j++) p.ups.Add(r.ReadByte());
                    p.kn = r.ReadByte(); p.ks = r.ReadByte(); p.slot = r.ReadByte();
                    if (hasPv)
                    {
                        p.team = r.ReadByte(); p.money = r.ReadInt32(); p.armor = r.ReadByte(); p.wP = r.ReadSByte(); p.wS = r.ReadSByte(); p.q = r.ReadByte(); p.rf = r.ReadByte();
                        p.deaths = r.ReadInt16(); p.assists = r.ReadByte(); p.eCd = RH(r);
                        int pf = r.ReadByte(); p.helmet = (pf & 1) != 0; p.eReady = (pf & 2) != 0; p.prot = (pf & 4) != 0; p.revealed = (pf & 8) != 0;
                    }
                    s.players.Add(p);
                }
                int ne = r.ReadUInt16();
                for (int i = 0; i < ne; i++)
                    s.en.Add(new EnemyState { id = r.ReadInt32(), type = r.ReadByte(), x = r.ReadSingle(), y = RH(r), z = r.ReadSingle(), hp = r.ReadInt32(), mhp = r.ReadInt32(), flags = r.ReadByte(), yaw = RH(r) });
                int npr = r.ReadUInt16();
                for (int i = 0; i < npr; i++)
                    s.pr.Add(new ProjState { id = r.ReadInt32(), x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), vx = RH(r), vy = RH(r), vz = RH(r), kind = r.ReadByte(), r = RH(r) });
                int nk = r.ReadUInt16();
                for (int i = 0; i < nk; i++) s.pk.Add(new PickupState { id = r.ReadInt32(), x = r.ReadSingle(), z = r.ReadSingle() });
                int nt = r.ReadByte();
                for (int i = 0; i < nt; i++) s.tu.Add(new TurretState { id = r.ReadInt32(), x = r.ReadSingle(), z = r.ReadSingle(), owner = r.ReadInt32(), t = RH(r) });
                int nm = r.ReadByte();
                for (int i = 0; i < nm; i++) s.mk.Add(new MarkerState { x = r.ReadSingle(), z = r.ReadSingle(), t = RH(r), boss = r.ReadBoolean() });
                if (hasPv)
                {
                    var v = new PvpSnap();
                    v.mode = r.ReadByte(); v.map = r.ReadByte(); v.round = r.ReadByte(); v.scoreA = r.ReadByte(); v.scoreB = r.ReadByte(); v.winTo = r.ReadByte(); v.killTo = r.ReadByte(); v.winner = r.ReadSByte(); v.half = r.ReadByte(); v.timer = r.ReadSingle();
                    int no2 = r.ReadByte();
                    for (int i = 0; i < no2; i++) v.objs.Add(new PvpObj { id = r.ReadInt32(), owner = r.ReadInt32(), team = r.ReadByte(), kind = r.ReadByte(), x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), t = RH(r), a = RH(r) });
                    s.pv = v;
                }
                int nev = r.ReadUInt16();
                for (int i = 0; i < nev; i++)
                {
                    var e = new Ev();
                    e.k = (EvK)r.ReadByte(); e.p = r.ReadInt32(); e.e = r.ReadInt32(); e.v = r.ReadInt32(); e.t = r.ReadInt32();
                    e.x = r.ReadSingle(); e.y = r.ReadSingle(); e.z = r.ReadSingle(); e.r = r.ReadSingle(); e.a = r.ReadSingle(); e.b = r.ReadSingle(); e.f = r.ReadByte();
                    e.col = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    e.text = RS(r); e.sub = RS(r);
                    int n = r.ReadByte();
                    if (n > 0) { e.pts = new List<Vector3>(); for (int j = 0; j < n; j++) e.pts.Add(RV(r)); }
                    s.ev.Add(e);
                }
                return s;
            }
        }
    }
}
