// 裂隙小队 · 房间码联机：Unity Gaming Services 的 Relay（中继）+ Unity Transport。
// 房主向 Relay 申请一个房间，拿到 6 位房间码；朋友输码加入。不需要公网 IP、不需要端口转发。
// 传输层沿用现有协议：把「长度前缀分帧」后的字节流切成小块，走可靠有序通道发送，对端再拼回去。
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace RiftSquad
{
    // 主机侧的一条连接（TCP 或 Relay）
    public interface ILink
    {
        int pid { get; set; }
        bool closed { get; }
        void Send(byte[] payload);
        void Poll(List<byte[]> outMsgs);
        void Close();
    }

    public static class Ugs
    {
        static Task<string> signing;
        public const int MaxRelayConns = 9;

        // 初始化 + 匿名登录；成功返回 null，失败返回中文错误
        public static Task<string> EnsureSignedIn()
        {
            if (signing == null || (signing.IsCompleted && signing.Result != null)) signing = DoSignIn();
            return signing;
        }
        static async Task<string> DoSignIn()
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
                return "这个版本还没有关联 Unity 云项目，房间码联机不可用（可以改用 IP 联机）";
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                return null;
            }
            catch (Exception ex) { Debug.LogWarning(ex); return "连接 Unity 联机服务失败（检查网络）：" + Short(ex.Message); }
        }
        public static string Short(string s) { if (string.IsNullOrEmpty(s)) return ""; s = s.Replace("\n", " "); return s.Length > 90 ? s.Substring(0, 90) + "…" : s; }

        public static string RelayError(Exception ex)
        {
            var re = ex as RelayServiceException;
            if (re != null)
            {
                if (re.Reason == RelayExceptionReason.JoinCodeNotFound || re.Reason == RelayExceptionReason.InvalidRequest) return "房间码不存在或已失效";
                if (re.Reason == RelayExceptionReason.AllocationNotFound) return "房间已关闭";
                if (re.Reason == RelayExceptionReason.Unauthorized || re.Reason == RelayExceptionReason.Forbidden) return "Unity 云项目没有开启 Relay 服务";
            }
            return "联机服务出错：" + Short(ex.Message);
        }

        public static RelayServerData ServerData(List<RelayServerEndpoint> eps, byte[] allocId, byte[] conn, byte[] hostConn, byte[] key)
        {
            RelayServerEndpoint ep = null;
            foreach (var e in eps) if (e.ConnectionType == "dtls") ep = e;
            if (ep == null) foreach (var e in eps) if (e.ConnectionType == "udp") ep = e;
            if (ep == null) throw new Exception("没有可用的中继服务器");
            return new RelayServerData(ep.Host, (ushort)ep.Port, allocId, conn, hostConn, key, ep.Secure);
        }
    }

    // 一个 NetworkDriver（主机或客户端各一个）
    public class RelayDriver
    {
        public NetworkDriver driver; public NetworkPipeline pipe; public bool ok;
        public RelayDriver(ref RelayServerData data, bool host)
        {
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref data);
            settings.WithReliableStageParameters(windowSize: 64);
            settings.WithNetworkConfigParameters(disconnectTimeoutMS: 15000, heartbeatTimeoutMS: 1000);
            driver = NetworkDriver.Create(settings);
            pipe = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0) { Debug.LogWarning("relay bind failed"); return; }
            if (host && driver.Listen() != 0) { Debug.LogWarning("relay listen failed"); return; }
            ok = true;
        }
        public void Tick() { if (driver.IsCreated) driver.ScheduleUpdate().Complete(); }
        public void Dispose() { if (driver.IsCreated) driver.Dispose(); }
    }

    // 一条 Relay 连接：分帧字节流 → 切块（≤1000 字节）→ 可靠有序发送；接收端拼回字节流
    public class RelayLink : ILink
    {
        const int Chunk = 1000;
        readonly RelayDriver d; public NetworkConnection conn;
        readonly Framer framer = new Framer();
        readonly Queue<byte[]> outq = new Queue<byte[]>();
        int queuedBytes;
        public int pid { get; set; }
        public bool closed { get; private set; }
        public bool connected;
        public RelayLink(RelayDriver d, NetworkConnection c, bool connected) { this.d = d; conn = c; this.connected = connected; }

        public void Send(byte[] payload)
        {
            if (closed) return;
            var f = Framer.Frame(payload);
            for (int off = 0; off < f.Length; off += Chunk)
            {
                int n = Math.Min(Chunk, f.Length - off); var b = new byte[n]; Buffer.BlockCopy(f, off, b, 0, n);
                outq.Enqueue(b); queuedBytes += n;
            }
            if (queuedBytes > (4 << 20)) { Debug.LogWarning("relay send backlog too large, closing"); Close(); return; }   // 对方卡死
            Flush();
        }

        public void Flush()
        {
            if (closed || !connected) return;
            while (outq.Count > 0)
            {
                var b = outq.Peek();
                if (d.driver.BeginSend(d.pipe, conn, out var w) != 0) break;
                using (var na = new NativeArray<byte>(b, Allocator.Temp)) w.WriteBytes(na);
                if (d.driver.EndSend(w) < 0) break;    // 可靠窗口满了，下一帧再发
                outq.Dequeue(); queuedBytes -= b.Length;
            }
        }

        public void Poll(List<byte[]> outMsgs)
        {
            if (closed) return;
            NetworkEvent.Type ev;
            while ((ev = d.driver.PopEventForConnection(conn, out var reader)) != NetworkEvent.Type.Empty)
            {
                if (ev == NetworkEvent.Type.Connect) connected = true;
                else if (ev == NetworkEvent.Type.Data)
                {
                    int n = reader.Length; if (n <= 0) continue;
                    var na = new NativeArray<byte>(n, Allocator.Temp); reader.ReadBytes(na);
                    var arr = na.ToArray(); na.Dispose();
                    try { framer.Push(arr, arr.Length, outMsgs); } catch { Close(); return; }
                }
                else if (ev == NetworkEvent.Type.Disconnect) { closed = true; return; }
            }
            Flush();
        }

        public void Close()
        {
            if (closed) return; closed = true;
            try { if (d.driver.IsCreated) { d.driver.Disconnect(conn); d.driver.ScheduleUpdate().Complete(); } } catch { }
        }
    }

    // 主机：申请房间、拿房间码、接受连接
    public class RelayHost
    {
        public string joinCode, error; public bool starting = true;
        RelayDriver d; bool stopped;
        public async void Start()
        {
            var err = await Ugs.EnsureSignedIn();
            if (stopped) return;
            if (err != null) { error = err; starting = false; return; }
            try
            {
                var a = await RelayService.Instance.CreateAllocationAsync(Ugs.MaxRelayConns);
                var code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                if (stopped) return;
                var data = Ugs.ServerData(a.ServerEndpoints, a.AllocationIdBytes, a.ConnectionData, a.ConnectionData, a.Key);
                d = new RelayDriver(ref data, true);
                if (!d.ok) { error = "无法连接中继服务器"; d.Dispose(); d = null; }
                else joinCode = code;
            }
            catch (Exception ex) { Debug.LogWarning(ex); error = Ugs.RelayError(ex); }
            starting = false;
        }
        // 每帧：驱动网络 + 返回新接入的连接
        public void Update(List<ILink> fresh)
        {
            if (d == null) return;
            d.Tick();
            NetworkConnection c;
            while ((c = d.driver.Accept()) != default(NetworkConnection)) fresh.Add(new RelayLink(d, c, true));
        }
        public void Stop() { stopped = true; if (d != null) { d.Dispose(); d = null; } }
    }

    // 客户端：用房间码加入
    public class RelayClient
    {
        public RelayLink link; public string error; public bool done;
        RelayDriver d; bool stopped;
        public async void Start(string code)
        {
            var err = await Ugs.EnsureSignedIn();
            if (stopped) return;
            if (err != null) { error = err; return; }
            try
            {
                var j = await RelayService.Instance.JoinAllocationAsync(code.Trim().ToUpperInvariant());
                if (stopped) return;
                var data = Ugs.ServerData(j.ServerEndpoints, j.AllocationIdBytes, j.ConnectionData, j.HostConnectionData, j.Key);
                d = new RelayDriver(ref data, false);
                if (!d.ok) { error = "无法连接中继服务器"; return; }
                link = new RelayLink(d, d.driver.Connect(data.Endpoint), false);
            }
            catch (Exception ex) { Debug.LogWarning(ex); error = Ugs.RelayError(ex); }
        }
        public void Tick() { if (d != null) d.Tick(); }
        public void Stop() { stopped = true; if (link != null) link.Close(); if (d != null) { d.Dispose(); d = null; } }
    }
}
