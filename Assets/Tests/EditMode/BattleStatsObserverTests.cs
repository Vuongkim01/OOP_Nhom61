using System.Linq;
using NUnit.Framework;
using TamQuoc.Application;
using TamQuoc.Core;

namespace TamQuoc.Tests
{
    public sealed class BattleStatsObserverTests
    {
        [Test]
        public void TracksBuysAndRollsForPlayerOnly()
        {
            var catalog = CardCatalog.CreateDefault();
            using (var controller = new BattleController(catalog, new BattleSetup(Difficulty.Easy, "hulao_01", "", 30, 101)))
            using (var stats = new BattleStatsObserver(controller))
            {
                int slot = Enumerable.Range(0, GameRules.ShopSize)
                    .First(i => controller.Service.State.Players[0].Shop[i] != null &&
                                controller.Service.State.Players[0].Shop[i].Cost <= controller.Service.State.Players[0].Supply);
                Assert.IsTrue(controller.Execute(new BuyCardCommand(0, slot)).IsValid);
                Assert.AreEqual(1, stats.PlayerCardsBought);
                Assert.AreEqual(0, stats.PlayerRolls);

                if (controller.Service.State.Players[0].Supply >= GameRules.ShopRollCost)
                {
                    Assert.IsTrue(controller.Execute(new RollShopCommand(0)).IsValid);
                    Assert.AreEqual(1, stats.PlayerRolls);
                }

                // AI buy must not increment player counter
                int aiSlot = Enumerable.Range(0, GameRules.ShopSize)
                    .First(i => controller.Service.State.Players[1].Shop[i] != null &&
                                controller.Service.State.Players[1].Shop[i].Cost <= controller.Service.State.Players[1].Supply);
                Assert.IsTrue(controller.Execute(new BuyCardCommand(1, aiSlot)).IsValid);
                Assert.AreEqual(1, stats.PlayerCardsBought);
            }
        }

        [Test]
        public void TracksCombatDamageAndDeathsAcrossFullSimulatedMatch()
        {
            var catalog = CardCatalog.CreateDefault();
            var stage = CampaignCatalog.Stages[0];
            using (var controller = new BattleController(catalog, new BattleSetup(
                Difficulty.Easy, stage.Id, stage.BossId, stage.GetEnemyHealth(Difficulty.Easy), 77)))
            using (var stats = new BattleStatsObserver(controller))
            {
                var p0 = new AIController(catalog, Difficulty.Normal, 11);
                var p1 = new AIController(catalog, Difficulty.Easy, 22);
                int guard = 0;
                while (controller.Service.State.Result == BattleResult.InProgress && guard++ < 1200)
                {
                    int actor = controller.Service.State.CurrentPlayerId;
                    var cmd = (actor == 0 ? p0 : p1).ChooseAction(controller.Service.GetObservation(actor));
                    var res = controller.Execute(cmd);
                    if (!res.IsValid) controller.Execute(new EndTurnCommand(actor));
                }

                Assert.AreNotEqual(BattleResult.InProgress, controller.Service.State.Result);
                Assert.GreaterOrEqual(stats.RoundsPlayed, 2);
                Assert.Greater(stats.PlayerCardsBought, 0);
                Assert.Greater(stats.PlayerDamageDealt + stats.EnemyDamageDealt, 0);
                Assert.Greater(stats.EnemyUnitsDefeated + stats.PlayerUnitsLost, 0);
            }
        }

        [Test]
        public void UnsubscribesCleanlyWhenDisposed()
        {
            var catalog = CardCatalog.CreateDefault();
            using (var controller = new BattleController(catalog, new BattleSetup(Difficulty.Easy, "hulao_01", "", 30, 55)))
            {
                var stats = new BattleStatsObserver(controller);
                stats.Dispose();
                stats.Dispose(); // idempotent

                int slot = Enumerable.Range(0, GameRules.ShopSize)
                    .First(i => controller.Service.State.Players[0].Shop[i] != null &&
                                controller.Service.State.Players[0].Shop[i].Cost <= controller.Service.State.Players[0].Supply);
                Assert.IsTrue(controller.Execute(new BuyCardCommand(0, slot)).IsValid);
                Assert.AreEqual(0, stats.PlayerCardsBought);
            }
        }
    }
}
