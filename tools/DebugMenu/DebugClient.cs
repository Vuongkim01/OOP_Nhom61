using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TamQuoc.Infrastructure;

namespace TamQuoc.DebugMenu
{
    public sealed class DebugClient : IDisposable
    {
        internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };
        private TcpClient socket;
        private StreamReader reader;
        private StreamWriter writer;
        public bool Connected => socket != null;
        public async Task<DebugSessionDiscovery.Session> ConnectToRunningGame()
        {
            Exception lastError = null;
            foreach (var session in DebugSessionDiscovery.FindRunningGames())
            {
                try { await Connect(session.Port, session.Code); return session; }
                catch (Exception ex) { lastError = ex; }
            }
            throw new IOException(lastError == null ? "Đang chờ game. Mở Builds/Windows/TamQuoc.exe." : "Game chưa sẵn sàng kết nối: " + lastError.Message);
        }
        public async Task Connect(int port, string code)
        {
            Dispose();
            if (port < 1 || port > 65535 || code == null || code.Length != 32 || code.IndexOfAny(new[] { '\n', '\r' }) >= 0)
                throw new InvalidOperationException("Nhập cổng 1–65535 và mã phiên 32 ký tự hiển thị trong game.");
            try
            {
                socket = new TcpClient();
                using (var timeout = new CancellationTokenSource(3000))
                    await socket.ConnectAsync(IPAddress.Parse("127.0.0.1"), port, timeout.Token);
                socket.NoDelay = true;
                reader = new StreamReader(socket.GetStream(), new UTF8Encoding(false), false, 4096, true);
                writer = new StreamWriter(socket.GetStream(), new UTF8Encoding(false), 4096, true) { AutoFlush = true, NewLine = "\n" };
                await writer.WriteLineAsync(code);
                var response = await Read();
                if (!response.ok) throw new InvalidOperationException(response.message);
            }
            catch { Dispose(); throw; }
        }
        public async Task<DebugReply> Send(DebugRequest request)
        {
            if (!Connected) throw new IOException("Chưa kết nối game.");
            try { await writer.WriteLineAsync(JsonSerializer.Serialize(request, Json)); return await Read(); }
            catch { Dispose(); throw; }
        }
        private async Task<DebugReply> Read()
        {
            using (var timeout = new CancellationTokenSource(8000))
            {
                var line = await reader.ReadLineAsync(timeout.Token);
                if (line == null) throw new IOException("Game đã ngắt kết nối hoặc đã đóng.");
                return JsonSerializer.Deserialize<DebugReply>(line, Json) ?? throw new IOException("Phản hồi rỗng từ game.");
            }
        }
        public void Dispose()
        {
            socket?.Dispose(); socket = null;
            try { reader?.Dispose(); } catch (IOException) { }
            try { writer?.Dispose(); } catch (IOException) { } catch (ObjectDisposedException) { }
            reader = null; writer = null;
        }
    }
}
