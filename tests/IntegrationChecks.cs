using System;
using System.Linq;
using TamQuoc.Application;
using TamQuoc.Core;

public static class IntegrationChecks
{
    public static void Register(Action<string, Action> add)
    {
        add("Integration: all 15 stages complete with legal AI turns and bounded resources", () =>
        {
            CardCatalog catalog = CardCatalog.CreateDefault();
            foreach (StageDefinition stage in CampaignCatalog.Stages)
            {
                var battle = new BattleService(catalog, new BattleSetup(Difficulty.Normal, stage.Id, stage.BossId,
                    stage.GetEnemyHealth(Difficulty.Normal), 900 + stage.Index));
                var strategies = new[] { new AIController(catalog, Difficulty.Easy, 300 + stage.Index), new AIController(catalog, Difficulty.Normal) };
                var purchases = new int[2];
                string lastTurn = "";
                int actionsThisTurn = 0;
                var turnTrace = new System.Collections.Generic.List<string>();
                IGameCommand lastCommand = null;
                for (int action = 0; action < 2400 && battle.State.Result == BattleResult.InProgress; action++)
                {
                    string turn = battle.State.TurnNumber + ":" + battle.State.Phase + ":" + battle.State.CurrentPlayerId;
                    if (turn != lastTurn)
                    {
                        lastTurn = turn;
                        actionsThisTurn = 0; turnTrace.Clear();
                        lastCommand = null;
                    }
                    int actor = battle.State.CurrentPlayerId;
                    var command = actionsThisTurn >= 45 && battle.State.Phase == BattlePhase.Preparation
                        ? new EndTurnCommand(actor) : strategies[actor].ChooseAction(battle.GetObservation(actor));
                    turnTrace.Add(command.Kind + ":" + command.SourceId + ":" + command.TargetId + ":" + (command as MoveUnitCommand)?.SlotIndex);
                    Require(++actionsThisTurn <= 46, stage.Id + ": strategy did not finish within the game's action limit: " + string.Join(" / ", turnTrace));
                    Require(!(command is ToggleShopLockCommand && lastCommand is ToggleShopLockCommand),
                        stage.Id + ": strategy repeatedly flipped its shop lock without any other action");
                    lastCommand = command;
                    var result = battle.Execute(command);
                    Require(result.IsValid, stage.Id + ": illegal AI command " + result.Message);
                    if (command is BuyCardCommand) purchases[actor]++;
                    int allCopies = battle.State.ReserveCount;
                    foreach (PlayerState player in battle.State.Players)
                    {
                        Require(player.Supply >= 0 && player.Supply <= 20, "supply invariant");
                        Require(player.Hand.Count <= 8 && player.Board.Count <= 5 && player.Hidden.Count <= 2, "zone capacities");
                        Require(player.Board.All(u => u.Health > 0 && u.Health <= u.MaxHealth && u.ShieldStacks >= 0 && u.ShieldStacks <= 2), "unit invariants");
                        Require(player.Shop.Count == 5, "shop slot count");
                        Require(player.Shop.Count(c => c != null && c.Definition.Type != CardType.Unit) <= 1, "shop has more than one tactic or trap");
                        Require(player.Shop.All(c => c == null || c.Definition.Rarity != Rarity.Soldier || c.Definition.Type == CardType.Unit),
                            "shop has a non-unit Soldier");
                        allCopies += player.Shop.Count(c => c != null) + player.Hand.Count(c => !c.IsToken) + player.Hidden.Count + player.Discard.Count(c => !c.IsToken) + player.Board.Count(u => !u.IsToken) + player.Board.Concat(player.WaitingUnits.Values).Count(u => u.EquippedWeapon != null);
                    }
                    Require(allCopies == 636, "physical copies must be conserved across the shared stock and both players' zones");
                }
                Require(purchases.All(count => count > 0), stage.Id + ": both sides must actually buy from their shop");
                Require(battle.State.Phase == BattlePhase.Ended && battle.State.Result != BattleResult.InProgress,
                    stage.Id + ": battle reached the action cap at round " + battle.State.RoundNumber + " with " + battle.State.ReserveCount + " cards in stock");
            }
        });
        add("Application: locked stage is rejected and valid start needs no chosen deck", () =>
        {
            var catalog = CardCatalog.CreateDefault(); var repository = new MemoryRepository();
            var profile = new ProfileService(repository); profile.Load();
            var campaign = new CampaignController(catalog, profile);
            BattleController battle;
            Require(!campaign.StartStage("hulao_02", 10, out battle).IsValid && battle == null, "locked stage started");
            Require(campaign.StartStage("hulao_01", 10, out battle).IsValid, "valid stage rejected");
            foreach (PlayerState player in battle.Service.State.Players)
                Require(player.Shop.Count(c => c != null) == 5 && player.Hand.Count == 0, "five shop offers and empty starting hand");
            Require(battle.Service.State.ReserveCount == 626, "both shops reserve offers from one stock");
            Require(!campaign.ApplyResult(battle.Service.State).IsValid, "unfinished battle rewarded");
            battle.Dispose();
        });
        add("Application: observer detaches when battle controller is disposed", () =>
        {
            var catalog = CardCatalog.CreateDefault();
            var controller = new BattleController(catalog, new BattleSetup(Difficulty.Easy));
            int before = controller.Log.Count;
            controller.Dispose();
            Require(controller.Service.Execute(new EndTurnCommand(0)).IsValid, "command");
            Require(controller.Log.Count == before, "observer leaked after Dispose");
        });
        add("Application: BattleStatsObserver tracks player actions and detaches cleanly", () =>
        {
            var catalog = CardCatalog.CreateDefault();
            using (var controller = new BattleController(catalog, new BattleSetup(Difficulty.Easy, "hulao_01", "", 30, 101)))
            {
                var stats = new BattleStatsObserver(controller);
                int slot = Enumerable.Range(0, GameRules.ShopSize)
                    .First(i => controller.Service.State.Players[0].Shop[i] != null &&
                                controller.Service.State.Players[0].Shop[i].Cost <= controller.Service.State.Players[0].Supply);
                Require(controller.Execute(new BuyCardCommand(0, slot)).IsValid, "player buy");
                Require(stats.PlayerCardsBought == 1, "expected 1 player buy");
                stats.Dispose();
                int aiSlot = Enumerable.Range(0, GameRules.ShopSize)
                    .First(i => controller.Service.State.Players[1].Shop[i] != null &&
                                controller.Service.State.Players[1].Shop[i].Cost <= controller.Service.State.Players[1].Supply);
                Require(controller.Execute(new BuyCardCommand(1, aiSlot)).IsValid, "ai buy");
                Require(stats.PlayerCardsBought == 1, "disposed stats observer changed");
            }
        });
    }
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private sealed class MemoryRepository : IProfileRepository
    {
        public ProfileLoadResult Load() => new ProfileLoadResult(true, null, "");
        public ValidationResult Save(ProfileSnapshot snapshot) => ValidationResult.Success();
    }
}
