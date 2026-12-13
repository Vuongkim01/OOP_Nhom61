using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Threading.Tasks;
using TamQuoc.Infrastructure;

namespace TamQuoc.DebugMenu
{
    internal static class BuildChecks
    {
        private static string[] Symbols(string path)
        {
            using var file = File.OpenRead(path);
            using var pe = new PEReader(file);
            var reader = pe.GetMetadataReader();
            return reader.TypeDefinitions.Select(h => reader.GetString(reader.GetTypeDefinition(h).Name))
                .Concat(reader.MethodDefinitions.Select(h => reader.GetString(reader.GetMethodDefinition(h).Name)))
                .Concat(reader.FieldDefinitions.Select(h => reader.GetString(reader.GetFieldDefinition(h).Name))).ToArray();
        }
        public static int Run(string release, string development, string reportPath)
        {
            var report = new List<string>();
            void Check(bool condition, string name) { if (!condition) throw new Exception(name); report.Add("PASS " + name); }
            try
            {
                foreach (var pair in new[] {
                    ("Core", new[] { "DebugSetSupply", "DebugPutShopCard", "DebugRound10" }),
                    ("Application", new[] { "DebugRound10" }),
                    ("Infrastructure", new[] { "LocalDebugServer", "DebugRequest", "DebugReply", "DebugSessionDiscovery" }),
                    ("Presentation", new[] { "InitializeDebug", "HandleDebug", "_debugServer" }) })
                {
                    var production = Symbols(Path.Combine(release, "TamQuoc." + pair.Item1 + ".dll"));
                    var debug = Symbols(Path.Combine(development, "TamQuoc." + pair.Item1 + ".dll"));
                    foreach (var name in pair.Item2)
                        Check(!production.Contains(name) && debug.Contains(name), pair.Item1 + ": " + name + " exists only in the tool-enabled build");
                }
                using (var server = new LocalDebugServer())
                {
                    bool refused = Task.Run(() => { try { server.Pump(_ => "{}"); return false; } catch (InvalidOperationException) { return true; } }).GetAwaiter().GetResult();
                    Check(refused, "Dispatcher refuses execution outside owner/main thread");
                    using var another = new LocalDebugServer();
                    Check(server.SessionCode.Length == 32 && another.SessionCode.Length == 32 && server.SessionCode != another.SessionCode, "Each game session gets a fresh 128-bit code");
                }
                report.Add("RESULT " + report.Count + " checks passed.");
                File.WriteAllLines(reportPath, report); return 0;
            }
            catch (Exception ex) { report.Add("FAIL " + ex); File.WriteAllLines(reportPath, report); return 1; }
        }
    }
}
