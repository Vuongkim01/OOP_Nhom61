using System;
using System.Collections.Generic;
using NUnit.Framework;

public sealed class DomainRegressionTests
{
    public static IEnumerable<TestCaseData> Cases()
    {
        var tests = new List<TestCaseData>();
        Action<string, Action> add = (name, body) => tests.Add(new TestCaseData(body).SetName(name));
        CatalogChecks.Run(add);
        RoundFlowChecks.Run(add);
        BattleRuleChecks.Run(add);
        AdvancedBattleChecks.Run(add);
        AIAndCampaignChecks.Register(add);
        return tests;
    }

    [TestCaseSource(nameof(Cases))]
    public void DomainRule(Action body) { body(); }
}
