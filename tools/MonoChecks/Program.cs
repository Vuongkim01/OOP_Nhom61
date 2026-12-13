using System;
using System.Collections.Generic;
using System.Text;

internal static class Program
{
    private static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var checks = new List<KeyValuePair<string, Action>>();
        Action<string, Action> add = (name, check) => checks.Add(new KeyValuePair<string, Action>(name, check));
        CatalogChecks.Run(add);
        RoundFlowChecks.Run(add);
        BattleRuleChecks.Run(add);
        AdvancedBattleChecks.Run(add);
        AIAndCampaignChecks.Register(add);
        IntegrationChecks.Register(add);
        int failed = 0;
        foreach (var check in checks)
        {
            try { check.Value(); Console.WriteLine("PASS " + check.Key); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL " + check.Key + "\n" + ex); }
        }
        Console.WriteLine((checks.Count - failed) + "/" + checks.Count + " passed against the compiled player DLLs on Unity Mono; " + failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
