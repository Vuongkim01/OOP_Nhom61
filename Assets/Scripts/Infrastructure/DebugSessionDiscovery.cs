#if UNITY_EDITOR || DEVELOPMENT_BUILD || TAMQUOC_LOCAL_TOOLS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace TamQuoc.Infrastructure
{
    /// <summary>Per-user discovery; the random authentication code is exchanged automatically.</summary>
    public sealed class DebugSessionDiscovery : IDisposable
    {
        public sealed class Session
        {
            public int Port, ProcessId;
            public long StartedUtcTicks;
            public string Code;
        }
        private readonly string path;
        private static string DirectoryPath => Path.Combine(Environment.GetEnvironmentVariable("TEMP") ?? Path.GetTempPath(), "TamQuocDebug", "Sessions");

        public DebugSessionDiscovery(int port, string code)
        {
            using (var process = Process.GetCurrentProcess())
            {
                Directory.CreateDirectory(DirectoryPath);
                path = Path.Combine(DirectoryPath, process.Id + ".session");
                // The current Windows user's temporary directory supplies discovery storage.
                // Publish atomically so a menu scanning during startup never reads half a session.
                string temporary = path + ".tmp";
                File.WriteAllLines(temporary, new[] { "TamQuocDebug/1", process.Id.ToString(), process.StartTime.ToUniversalTime().Ticks.ToString(), port.ToString(), code }, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temporary, path);
            }
        }

        public static IReadOnlyList<Session> FindRunningGames()
        {
            var sessions = new List<Session>();
            try
            {
                if (!Directory.Exists(DirectoryPath)) return sessions;
                foreach (var file in Directory.GetFiles(DirectoryPath, "*.session"))
                {
                    try
                    {
                        if (new FileInfo(file).Length > 256) continue;
                        var lines = File.ReadAllLines(file);
                        if (lines.Length != 5 || lines[0] != "TamQuocDebug/1" ||
                            !int.TryParse(lines[1], out int pid) || !long.TryParse(lines[2], out long start) ||
                            !int.TryParse(lines[3], out int port) || port < 1 || port > 65535 || start <= 0 || start > DateTime.MaxValue.Ticks ||
                            lines[4].Length != 32 || lines[4].Any(c => !Uri.IsHexDigit(c))) continue;
                        using (var process = Process.GetProcessById(pid))
                        {
                            if (process.HasExited || Math.Abs(process.StartTime.ToUniversalTime().Ticks - start) > TimeSpan.TicksPerSecond) continue;
                            if (!string.Equals(process.ProcessName, "TamQuoc", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(process.ProcessName, "Unity", StringComparison.OrdinalIgnoreCase)) continue;
                        }
                        sessions.Add(new Session { Port = port, Code = lines[4], ProcessId = pid, StartedUtcTicks = start });
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return sessions.OrderByDescending(s => s.StartedUtcTicks).ToArray();
        }

        public void Dispose()
        {
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
#endif
