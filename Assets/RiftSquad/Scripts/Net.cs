// 裂隙小队 · 联机：TCP 传输（主机/加入），全部在主线程轮询，不用多线程
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace RiftSquad
{
    // 长度前缀分帧：[int32 长度][内容]
    public class Framer
    {
        byte[] buf = new byte[1 << 16]; int len;
        public void Push(byte[] data, int n, List<byte[]> outMsgs)
        {
            if (len + n > buf.Length) Array.Resize(ref buf, Math.Max(buf.Length * 2, len + n));
            Buffer.BlockCopy(data, 0, buf, len, n); len += n;
            int off = 0;
            while (len - off >= 4)
            {
                int m = BitConverter.ToInt32(buf, off);
                if (m < 0 || m > (8 << 20)) throw new Exception("bad frame");
                if (len - off - 4 < m) break;
                var msg = new byte[m]; Buffer.BlockCopy(buf, off + 4, msg, 0, m);
                outMsgs.Add(msg); off += 4 + m;
            }
            if (off > 0) { Buffer.BlockCopy(buf, off, buf, 0, len - off); len -= off; }
        }
        public static byte[] Frame(byte[] payload)
        {
            var b = new byte[payload.Length + 4];
            Buffer.BlockCopy(BitConverter.GetBytes(payload.Length), 0, b, 0, 4);
            Buffer.BlockCopy(payload, 0, b, 4, payload.Length);
            return b;
        }
    }

    public class Conn : ILink
    {
        public Socket sock; public Framer framer = new Framer();
        public int pid { get; set; }
        public bool closed { get; private set; }
        static readonly byte[] tmp = new byte[1 << 16];
        public Conn(Socket s) { sock = s; s.NoDelay = true; s.Blocking = false; s.SendBufferSize = 1 << 20; }
        public void Send(byte[] payload)
        {
            if (closed) return;
            try
            {
                var f = Framer.Frame(payload); int sent = 0, guard = 0;
                while (sent < f.Length && guard++ < 2000)
                {
                    try { sent += sock.Send(f, sent, f.Length - sent, SocketFlags.None); }
                    catch (SocketException se) { if (se.SocketErrorCode == SocketError.WouldBlock) System.Threading.Thread.Sleep(1); else throw; }
                }
                if (sent < f.Length) Close();
            }
            catch { Close(); }
        }
        public void Poll(List<byte[]> outMsgs)
        {
            if (closed) return;
            try
            {
                while (sock.Available > 0)
                {
                    int n = sock.Receive(tmp, 0, Math.Min(tmp.Length, sock.Available), SocketFlags.None);
                    if (n <= 0) { Close(); return; }
                    framer.Push(tmp, n, outMsgs);
                }
                if (sock.Poll(0, SelectMode.SelectRead) && sock.Available == 0) Close(); // 对方断开
            }
            catch { Close(); }
        }
        public void Close() { if (closed) return; closed = true; try { sock.Close(); } catch { } }
    }

    // 主机：运行模拟 + 接受最多 3 个远程玩家
    public class HostSession
    {
        public const int Port = 7777;
        public const float TickDt = 1f / 30f;
        public Sim sim = new Sim();
        public int localId;
        public bool paused;
        TcpListener listener;
        public RelayHost relay;   // 房间码（Unity Relay）
        readonly List<ILink> conns = new List<ILink>();
        readonly List<ILink> fresh = new List<ILink>();
        int nextPid = 1, tickN; float acc;
        public Action<Snapshot> onLocalSnap;
        public string listenError;

        public HostSession(bool online, string name, int c)
        {
            if (online)
            {
                try { listener = new TcpListener(IPAddress.Any, Port); listener.Start(); }
                catch (Exception ex) { listenError = "无法监听端口 " + Port + "：" + ex.Message; listener = null; }
                relay = new RelayHost(); relay.Start();   // IP 直连和房间码同时可用
            }
            localId = nextPid++;
            sim.AddPlayer(localId, name, c);
            if (!online) sim.Handle(localId, new ClientMsg { t = Msg.Start });
        }

        public bool Online { get { return listener != null || relay != null; } }
        public int PlayerCount { get { return sim.players.Count; } }

        public void LocalSend(ClientMsg m) { sim.Handle(localId, m); }

        public void Update(float dt)
        {
            if (listener != null)
            {
                try
                {
                    while (listener.Pending())
                    {
                        var c = new Conn(listener.AcceptSocket());
                        conns.Add(c);
                    }
                }
                catch (Exception ex) { Debug.LogWarning(ex); }
            }
            if (relay != null) { fresh.Clear(); relay.Update(fresh); conns.AddRange(fresh); }
            var msgs = new List<byte[]>();
            foreach (var c in conns.ToArray())
            {
                msgs.Clear();
                c.Poll(msgs);
                foreach (var raw in msgs)
                {
                    ClientMsg m;
                    try { m = Proto.DecodeClient(raw); } catch { continue; }
                    if (c.pid == 0)
                    {
                        if (m.t != Msg.Join) continue;
                        int cap = sim.mode != PvpMode.None ? 10 : 4;
                        if (sim.players.Count >= cap) { c.Send(Proto.EncodeError("房间已满（最多 " + cap + " 人）")); c.Close(); break; }
                        c.pid = nextPid++;
                        sim.AddPlayer(c.pid, m.name, m.c);
                        c.Send(Proto.EncodeWelcome(c.pid));
                    }
                    else sim.Handle(c.pid, m);
                }
                if (c.closed)
                {
                    if (c.pid != 0) sim.RemovePlayer(c.pid);
                    conns.Remove(c);
                }
            }
            if (paused) return;
            acc += Mathf.Min(0.25f, dt);
            while (acc >= TickDt)
            {
                acc -= TickDt;
                sim.Tick(TickDt);
                tickN++;
                if (tickN % 2 == 0 || sim.mode != PvpMode.None)   // PVP：每个 tick 都发快照（30 Hz），对枪更跟手
                {
                    var snap = sim.MakeSnapshot();
                    if (conns.Count > 0)
                    {
                        var bytes = Proto.EncodeSnap(snap);
                        foreach (var c in conns) if (c.pid != 0) c.Send(bytes);
                    }
                    if (onLocalSnap != null) onLocalSnap(snap);
                }
            }
        }

        public void Stop()
        {
            foreach (var c in conns) c.Close();
            conns.Clear();
            if (listener != null) { try { listener.Stop(); } catch { } listener = null; }
            if (relay != null) { relay.Stop(); relay = null; }
        }

        public static List<string> LocalIPs()
        {
            var list = new List<string>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        var ip = ua.Address;
                        if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip) && !ip.ToString().StartsWith("169.254.") && !list.Contains(ip.ToString())) list.Add(ip.ToString());
                    }
                }
            }
            catch { }
            if (list.Count == 0)
            {
                try
                {
                    foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                        if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip)) list.Add(ip.ToString());
                }
                catch { }
            }
            return list;
        }
    }

    // 加入别人房间的客户端：IP 直连（TCP）或房间码（Relay）
    public class RemoteSession
    {
        Socket sock; ILink conn; IAsyncResult connecting; float connectTimer;
        RelayClient rc; bool joinSent;
        public bool connected, failed; public string error = "";
        public Action<int> onWelcome; public Action<Snapshot> onSnap; public Action<string> onError;
        readonly string name; readonly int cid;
        readonly List<byte[]> msgs = new List<byte[]>();

        public RemoteSession(string host, string name, int cid, bool roomCode = false)
        {
            this.name = name; this.cid = cid;
            if (roomCode) { rc = new RelayClient(); rc.Start(host); return; }
            try
            {
                string h = host.Trim(); int port = HostSession.Port;
                int colon = h.LastIndexOf(':');
                if (colon > 0 && int.TryParse(h.Substring(colon + 1), out int p)) { port = p; h = h.Substring(0, colon); }
                sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                connecting = sock.BeginConnect(h, port, null, null);
            }
            catch (Exception ex) { Fail("无法连接：" + ex.Message); }
        }

        void Fail(string msg) { failed = true; error = msg; if (onError != null) onError(msg); Close(); }

        public void Send(ClientMsg m) { if (conn != null && connected) conn.Send(Proto.EncodeClient(m)); }

        public void Update(float dt)
        {
            if (failed) return;
            msgs.Clear();
            if (rc != null)
            {
                rc.Tick();
                if (rc.error != null) { Fail(rc.error); return; }
                if (!connected)
                {
                    connectTimer += dt;
                    if (rc.link != null)
                    {
                        conn = rc.link;
                        rc.link.Poll(msgs);
                        if (rc.link.connected) { connected = true; conn.Send(Proto.EncodeClient(new ClientMsg { t = Msg.Join, name = name, c = cid })); }
                        else if (rc.link.closed) { Fail("房间码对应的房间已关闭，或房主已离开"); return; }
                    }
                    if (!connected) { if (connectTimer > 25) Fail("连接超时（房间码可能已失效）"); return; }
                }
            }
            else if (!connected)
            {
                if (connecting == null) return;
                connectTimer += dt;
                if (connecting.IsCompleted)
                {
                    try { sock.EndConnect(connecting); }
                    catch (Exception ex) { Fail("连接失败：" + ex.Message + "（检查 IP、主机是否已创建房间、防火墙是否放行端口 " + HostSession.Port + "）"); return; }
                    connected = true;
                    conn = new Conn(sock);
                    conn.Send(Proto.EncodeClient(new ClientMsg { t = Msg.Join, name = name, c = cid }));
                }
                else if (connectTimer > 8) { Fail("连接超时（检查 IP、主机是否已创建房间、防火墙是否放行端口 " + HostSession.Port + "）"); return; }
                return;
            }
            conn.Poll(msgs);
            foreach (var raw in msgs)
            {
                if (raw.Length == 0) continue;
                var t = (Msg)raw[0];
                try
                {
                    if (t == Msg.Welcome) { int id = raw[1] | (raw[2] << 8); if (onWelcome != null) onWelcome(id); }
                    else if (t == Msg.Snap) { var s = Proto.DecodeSnap(raw); if (onSnap != null) onSnap(s); }
                    else if (t == Msg.Error) { Fail(Proto.DecodeError(raw)); return; }
                }
                catch (Exception ex) { Debug.LogWarning("解析消息失败: " + ex); }
            }
            if (conn.closed) Fail("与主机的连接已断开");
        }

        public void Close()
        {
            if (rc != null) { rc.Stop(); return; }
            if (conn != null) conn.Close();
            else if (sock != null) { try { sock.Close(); } catch { } }
        }
    }
}