using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

public static class Program
{
    private static readonly List<KeyValuePair<string, Action>> Checks = new List<KeyValuePair<string, Action>>();
    public static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        CatalogChecks.Run(Add);
        RoundFlowChecks.Run(Add);
        BattleRuleChecks.Run(Add);
        AdvancedBattleChecks.Run(Add);
        AIAndCampaignChecks.Register(Add);
        PersistenceChecks.Register(Add);
        IntegrationChecks.Register(Add);
        int passed = 0;
        var report = new StringBuilder("# Kết quả kiểm thử C#\n\n");
        report.AppendLine("Thời điểm UTC: " + DateTime.UtcNow.ToString("O"));
        report.AppendLine("\nChạy logic C# và file repository bằng .NET 8; chưa thay thế Unity EditMode/PlayMode hoặc kiểm thử bản build trên máy khác.\n");
        var total = Stopwatch.StartNew();
        foreach (var check in Checks)
        {
            try
            {
                check.Value(); passed++;
                Console.WriteLine("PASS  " + check.Key);
                report.AppendLine("- PASS: " + check.Key);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL  " + check.Key + "\n" + ex);
                report.AppendLine("- FAIL: " + check.Key + " — " + ex.Message);
            }
        }
        string result = passed + "/" + Checks.Count + " passed; " + (Checks.Count - passed) + " failed; " + total.ElapsedMilliseconds + " ms";
        Console.WriteLine("\n" + result);
        report.AppendLine("\n" + result);
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../"));
        Directory.CreateDirectory(Path.Combine(root, "docs"));
        File.WriteAllText(Path.Combine(root, "docs", "TEST-RESULTS.md"), report.ToString());
        return passed == Checks.Count ? 0 : 1;
    }
    private static void Add(string name, Action check) { Checks.Add(new KeyValuePair<string, Action>(name, check)); }
}
