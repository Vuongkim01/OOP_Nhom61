#if UNITY_EDITOR || DEVELOPMENT_BUILD || TAMQUOC_LOCAL_TOOLS
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TamQuoc.Infrastructure
{
    /// <summary>Transport only. Never reads or changes Unity/domain state on socket threads.</summary>
    public sealed class LocalDebugServer : IDisposable
    {
        private sealed class Pending
        {
            public readonly string Json;
            public readonly TaskCompletionSource<string> Reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            public int State; // 0 queued, 1 executing, 2 expired
            public Pending(string json) { Json = json; }
        }
        private readonly TcpListener listener;
        private readonly ConcurrentQueue<Pending> queue = new ConcurrentQueue<Pending>();
        private readonly List<TcpClient> clients = new List<TcpClient>();
        private readonly int mainThread = Thread.CurrentThread.ManagedThreadId;
        private volatile bool disposed;
        public int Port { get; }
        public string SessionCode { get; }

        public LocalDebugServer()
        {
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            SessionCode = BitConverter.ToString(bytes).Replace("-", "");
            listener = new TcpListener(IPAddress.Parse("127.0.0.1"), 0);
            listener.Start(4);
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task.Run(Accept);
        }

        private async Task Accept()
        {
            while (!disposed)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                catch (SocketException) { break; }
                catch (ObjectDisposedException) { break; }
                lock (clients)
                {
                    if (disposed || clients.Count >= 4 || !((IPEndPoint)client.Client.RemoteEndPoint).Address.Equals(IPAddress.Parse("127.0.0.1")))
                    { client.Close(); continue; }
                    clients.Add(client);
                }
                _ = Task.Run(() => Serve(client));
            }
        }

        private static string ReadLine(Stream stream)
        {
            // Bound allocation even for a peer sending a line without a newline.
            var bytes = new List<byte>();
            for (int i = 0; i < 8192; i++)
            {
                int value = stream.ReadByte();
                if (value < 0) return null;
                if (value == 10) return new UTF8Encoding(false, true).GetString(bytes.ToArray()).TrimEnd('\r');
                bytes.Add((byte)value);
            }
            throw new IOException("Debug request exceeds 8192 bytes.");
        }

        private bool Authenticate(string candidate)
        {
            if (candidate == null || candidate.Length != SessionCode.Length) return false;
            int difference = 0;
            for (int i = 0; i < candidate.Length; i++) difference |= candidate[i] ^ SessionCode[i];
            return difference == 0;
        }

        private void Serve(TcpClient client)
        {
            try
            {
                client.NoDelay = true; client.ReceiveTimeout = 10000; client.SendTimeout = 5000;
                using (client)
                using (var stream = client.GetStream())
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
                {
                    if (!Authenticate(ReadLine(stream)))
                    { writer.WriteLine("{\"ok\":false,\"message\":\"Sai mã phiên. Kết nối bị từ chối.\"}"); return; }
                    writer.WriteLine("{\"ok\":true,\"message\":\"Đã xác thực.\"}");
                    while (!disposed)
                    {
                        string json = ReadLine(stream);
                        if (json == null) break;
                        var pending = new Pending(json); queue.Enqueue(pending);
                        if (!pending.Reply.Task.Wait(5000))
                        {
                            if (Interlocked.CompareExchange(ref pending.State, 2, 0) == 0)
                            { writer.WriteLine("{\"ok\":false,\"message\":\"Game không xử lý kịp (có thể Editor đang Pause). Lệnh chưa chạy.\"}"); break; }
                            pending.Reply.Task.Wait(); // Main thread already owns this command; don't report a false failure.
                        }
                        writer.WriteLine(pending.Reply.Task.Result);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is AggregateException || ex is DecoderFallbackException) { }
            finally { lock (clients) clients.Remove(client); client.Close(); }
        }

        public void Pump(Func<string, string> execute)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread) throw new InvalidOperationException("Debug commands require the Unity main thread.");
            for (int i = 0; i < 4 && queue.TryDequeue(out var pending); i++)
            {
                if (Interlocked.CompareExchange(ref pending.State, 1, 0) != 0) continue;
                try { pending.Reply.TrySetResult(execute(pending.Json)); }
                catch { pending.Reply.TrySetResult("{\"ok\":false,\"message\":\"Game không xử lý được lệnh. Xem Console.\"}"); }
            }
        }

        public void Dispose()
        {
            disposed = true; listener.Stop();
            lock (clients) foreach (var client in clients) client.Close();
            while (queue.TryDequeue(out var pending))
            { Interlocked.Exchange(ref pending.State, 2); pending.Reply.TrySetResult("{\"ok\":false,\"message\":\"Game đã đóng.\"}"); }
        }
    }

    [Serializable] public sealed class DebugRequest
    {
        public string op, cardId, sourceId, targetId;
        public int player = -1, slot = -1, value = -1;
    }
    [Serializable] public sealed class DebugReply
    {
        public bool ok, hasBattle, aiPaused;
        public string message, phase, battleId;
        public int round, firstPlayer, reserve;
        public DebugPlayer[] players;
        public DebugCard[] catalog;
    }
    [Serializable] public sealed class DebugPlayer
    {
        public int id, supply;
        public bool ready;
        public DebugCard[] shop, hand, board;
    }
    [Serializable] public sealed class DebugCard
    {
        public string id, instanceId, name, type, characterId, weaponId;
        public int slot, cost, stock, health, attack, usableFromRound;
    }
}
#endif
