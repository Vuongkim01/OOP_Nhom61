using System;
using System.Collections.Generic;
using System.Linq;
using TamQuoc.Core;

public static class AIAndCampaignChecks
{
    public static void Register(Action<string, Action> add)
    {
        add("C01 - 15 ordered stages with elites and bosses", CampaignStages);
        add("C02 - elite and boss health across difficulties", CampaignHealth);
        add("C03 - defeat and draw never unlock stages", CampaignLoss);
        add("C04 - victory unlocks only next stage", CampaignVictory);
        add("C05 - each difficulty keeps separate progress", CampaignDifficulty);
        add("C06 - a battle result applies only once", CampaignReplay);
        add("C07 - forged locked stage cannot advance", CampaignLocked);
        add("C08 - snapshot restores progress and replay protection", CampaignRoundTrip);
        add("C09 - malformed snapshot cannot skip prior stages", CampaignMalformed);
        add("AI01 - Easy only chooses currently legal commands", EasyLegal);
        add("AI02 - Normal only chooses currently legal commands", NormalLegal);
        add("AI03 - Hard stays within node and depth budgets", HardBounded);
        add("AI04 - repeated strategy commands preserve legal progression", StrategyPlaythrough);
        add("AI05 - hidden shop, hand, and reserve identities never affect observations", HiddenInvariance);
        add("AI06 - Hard finds buff, readiness and lethal attack within three steps", HardLethalCombo);
        add("AI07 - sanitized simulations preserve blind hidden removal legality", BlindHiddenRemoval);
        add("AI08 - AI observations and simulations buy from their own reserved shop", SimulatedPurchase);
        add("AI09 - PvE can pay for Roll and simulations conceal newly dealt offers", SimulatedRoll);
    }

    private static void CampaignStages()
    {
        Require(CampaignCatalog.Stages.Count == 15, "Expected 15 stages.");
        Require(CampaignCatalog.Stages.Select(s => s.Id).Distinct().Count() == 15, "Stage IDs must be unique.");
        for (int i = 0; i < 15; i++)
        {
            StageDefinition stage = CampaignCatalog.Stages[i];
            Require(stage.Index == i, "Stage indexes must match campaign order.");
            Require(stage.IsBoss == (i % 5 == 4), "Each map must end with a boss.");
            Require(stage.IsElite == (i % 5 == 3), "Stage four in each map is elite.");
            if (stage.IsBoss) Require(CampaignCatalog.BossDescription(stage.BossId).Length > 50, "Boss skill preview required.");
        }
    }

    private static void CampaignHealth()
    {
        foreach (StageDefinition stage in CampaignCatalog.Stages)
        {
            foreach (Difficulty difficulty in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                int expected = stage.IsBoss ? (difficulty == Difficulty.Easy ? 40 : difficulty == Difficulty.Normal ? 45 : 50)
                    : stage.IsElite ? 35 : 30;
                Require(stage.GetEnemyHealth(difficulty) == expected, "Incorrect health for stage/difficulty.");
            }
        }
    }

    private static void CampaignLoss()
    {
        var progress = new CampaignProgress();
        string first = CampaignCatalog.Stages[0].Id;
        string next = CampaignCatalog.Stages[1].Id;
        Require(progress.IsUnlocked(first, Difficulty.Normal), "First stage must start unlocked.");
        Require(!progress.ApplyResult("defeat", first, Difficulty.Normal, BattleResult.AiWin), "Loss must not be applied.");
        Require(!progress.ApplyResult("draw", first, Difficulty.Normal, BattleResult.Draw), "Draw must not be applied.");
        Require(!progress.ApplyResult("running", first, Difficulty.Normal, BattleResult.InProgress), "Unfinished match must not be applied.");
        Require(!progress.IsUnlocked(next, Difficulty.Normal), "Loss/draw cannot unlock next stage.");
    }

    private static void CampaignVictory()
    {
        var progress = new CampaignProgress();
        for (int i = 0; i < 15; i++)
        {
            StageDefinition stage = CampaignCatalog.Stages[i];
            Require(progress.IsUnlocked(stage.Id, Difficulty.Normal), "Expected the next stage to be unlocked.");
            Require(progress.ApplyResult("win-" + i, stage.Id, Difficulty.Normal, BattleResult.PlayerWin), "Victory should apply.");
            Require(progress.IsCleared(stage.Id, Difficulty.Normal), "Victory should mark stage cleared.");
            if (i + 2 < 15) Require(!progress.IsUnlocked(CampaignCatalog.Stages[i + 2].Id, Difficulty.Normal), "Victory should not skip a stage.");
        }
        Require(progress.GetCleared(Difficulty.Normal).Count == 15, "Campaign must contain 15 clears.");
    }

    private static void CampaignDifficulty()
    {
        var progress = new CampaignProgress();
        progress.ApplyResult("easy-one", CampaignCatalog.Stages[0].Id, Difficulty.Easy, BattleResult.PlayerWin);
        Require(progress.IsUnlocked(CampaignCatalog.Stages[1].Id, Difficulty.Easy), "Easy unlock missing.");
        Require(!progress.IsUnlocked(CampaignCatalog.Stages[1].Id, Difficulty.Normal), "Easy win must not unlock Normal.");
        Require(!progress.IsUnlocked(CampaignCatalog.Stages[1].Id, Difficulty.Hard), "Easy win must not unlock Hard.");
    }

    private static void CampaignReplay()
    {
        var progress = new CampaignProgress();
        string first = CampaignCatalog.Stages[0].Id;
        Require(progress.ApplyResult("same-battle", first, Difficulty.Easy, BattleResult.PlayerWin), "First application should succeed.");
        Require(!progress.ApplyResult("same-battle", first, Difficulty.Easy, BattleResult.PlayerWin), "Duplicate result must be ignored.");
        Require(!progress.ApplyResult("same-battle", CampaignCatalog.Stages[1].Id, Difficulty.Easy, BattleResult.PlayerWin), "Duplicate battle cannot win another stage.");
        Require(progress.GetCleared(Difficulty.Easy).Count == 1, "Duplicate result must not change progression.");
    }

    private static void CampaignLocked()
    {
        var progress = new CampaignProgress();
        Require(!progress.ApplyResult("skip", CampaignCatalog.Stages[4].Id, Difficulty.Normal, BattleResult.PlayerWin), "Locked boss win must be rejected.");
        Require(!progress.ApplyResult("unknown", "does-not-exist", Difficulty.Normal, BattleResult.PlayerWin), "Unknown stage must be rejected.");
        Require(!progress.ApplyResult("", CampaignCatalog.Stages[0].Id, Difficulty.Normal, BattleResult.PlayerWin), "Empty battle identity must be rejected.");
        Require(progress.GetCleared(Difficulty.Normal).Count == 0, "Rejected results cannot clear stages.");
    }

    private static void CampaignRoundTrip()
    {
        var progress = new CampaignProgress();
        progress.ApplyResult("first", CampaignCatalog.Stages[0].Id, Difficulty.Hard, BattleResult.PlayerWin);
        progress.ApplyResult("second", CampaignCatalog.Stages[1].Id, Difficulty.Hard, BattleResult.PlayerWin);
        CampaignProgressSnapshot snapshot = progress.GetSnapshot();
        CampaignProgress restored = CampaignProgress.FromSnapshot(snapshot);
        Require(restored.GetCleared(Difficulty.Hard).SequenceEqual(progress.GetCleared(Difficulty.Hard)), "Round trip must retain stage order.");
        Require(!restored.ApplyResult("first", CampaignCatalog.Stages[2].Id, Difficulty.Hard, BattleResult.PlayerWin), "Round trip must retain replay protection.");
        snapshot.Entries.First(e => e.Difficulty == Difficulty.Hard).ClearedStageIds.Clear();
        Require(restored.GetCleared(Difficulty.Hard).Count == 2, "DTO mutation cannot alter imported progress.");
    }

    private static void CampaignMalformed()
    {
        var snapshot = new CampaignProgressSnapshot
        {
            Entries = new List<CampaignDifficultySnapshot>
            {
                new CampaignDifficultySnapshot { Difficulty = Difficulty.Normal,
                    ClearedStageIds = new List<string> { CampaignCatalog.Stages[0].Id, CampaignCatalog.Stages[3].Id, "unknown" } },
                null,
                new CampaignDifficultySnapshot { Difficulty = (Difficulty)99, ClearedStageIds = null }
            },
            AppliedBattleIds = new List<string> { null, "", "valid", "valid" }
        };
        var progress = CampaignProgress.FromSnapshot(snapshot);
        Require(progress.GetCleared(Difficulty.Normal).Count == 1, "Only contiguous known stages may be restored.");
        Require(!progress.IsUnlocked(CampaignCatalog.Stages[4].Id, Difficulty.Normal), "Malformed save must not unlock boss.");
        Require(CampaignProgress.FromSnapshot(null).GetCleared(Difficulty.Normal).Count == 0, "Missing snapshot must restore a clean profile.");
    }

    private static void EasyLegal()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        for (int seed = 1; seed <= 24; seed++)
        {
            BattleService battle = CreateOnAITurn(catalog, seed);
            AIObservation observation = battle.GetObservation(1);
            var strategy = new EasyAI(catalog, seed);
            IGameCommand command = strategy.ChooseAction(observation);
            Require(observation.LegalActions.Any(c => Same(c, command)), "Easy must choose a legal observed command.");
            Require(battle.Execute(command).IsValid, "Easy command must execute through normal rules.");
        }
    }

    private static void NormalLegal()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        for (int seed = 1; seed <= 8; seed++)
        {
            BattleService battle = CreateOnAITurn(catalog, seed);
            AIObservation observation = battle.GetObservation(1);
            IGameCommand command = new NormalAI(catalog).ChooseAction(observation);
            Require(observation.LegalActions.Any(c => Same(c, command)), "Normal must choose a legal observed command.");
            Require(battle.Execute(command).IsValid, "Normal command must execute through normal rules.");
        }
        BattleService lethal = CreateOnAITurn(catalog, 191);
        PlayerState own = lethal.State.Players[1];
        PlayerState opponent = lethal.State.Players[0];
        own.MutableBoard.Clear(); own.MutableHand.Clear(); own.MutableHidden.Clear();
        opponent.MutableBoard.Clear(); opponent.MutableHidden.Clear();
        var attacker = new UnitInstance(new CardInstance("normal-lethal", catalog["U009"]))
            { HasActed = false, IsSummoningSick = false };
        own.PlaceUnit(attacker);
        own.AddToHand(new CardInstance("normal-distraction", catalog["U010"]));
        own.Supply = 1;
        opponent.FortressHealth = attacker.Attack;
        Require(lethal.Execute(new EndTurnCommand(1)).IsValid, "AI readiness failed.");
        AIObservation before = lethal.GetObservation(1);
        string unchanged = ObservationSignature(before);
        IGameCommand finish = new NormalAI(catalog).ChooseAction(before);
        Require(ObservationSignature(lethal.GetObservation(1)) == unchanged, "Choosing an action must not mutate the live battle.");
        Require(finish.Kind == CommandKind.Attack && finish.SourceId == "normal-lethal" && finish.TargetId == "fortress:0",
            "Normal should choose an immediate victory over developing its board.");
        Require(lethal.Execute(finish).IsValid && lethal.State.Result == BattleResult.AiWin, "Chosen lethal must win under actual rules.");
    }

    private static void HardBounded()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        BattleService battle = CreateOnAITurn(catalog, 113);
        AIObservation observation = battle.GetObservation(1);
        var strategy = new HardAI(catalog, 18, 3) { TimeBudgetMilliseconds = 1000 };
        IGameCommand command = strategy.ChooseAction(observation);
        Require(strategy.LastExpandedNodes > 0 && strategy.LastExpandedNodes <= 18, "Hard must respect the expansion budget.");
        Require(strategy.LastDepthReached >= 1 && strategy.LastDepthReached <= 3, "Hard must respect the depth budget.");
        Require(observation.LegalActions.Any(c => Same(c, command)), "Hard must return a legal first command.");
        Require(battle.Execute(command).IsValid, "Hard command must execute through normal rules.");
    }

    private static void StrategyPlaythrough()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        var battle = new BattleService(catalog, new BattleSetup(Difficulty.Normal, seed: 617));
        IAIStrategy player = new EasyAI(catalog, 617);
        IAIStrategy opponent = new NormalAI(catalog);
        int actionsThisTurn = 0;
        int priorPlayer = battle.State.CurrentPlayerId;
        for (int action = 0; action < 140 && battle.State.Result == BattleResult.InProgress; action++)
        {
            int acting = battle.State.CurrentPlayerId;
            if (acting != priorPlayer) { actionsThisTurn = 0; priorPlayer = acting; }
            AIObservation observation = battle.GetObservation(acting);
            IGameCommand command = ++actionsThisTurn > 18 ? new EndTurnCommand(acting)
                : (acting == 0 ? player : opponent).ChooseAction(observation);
            Require(battle.Execute(command).IsValid, "Every command in strategy progression must remain legal.");
            foreach (PlayerState state in battle.State.Players)
            {
                Require(state.Board.Count <= 5 && state.Hidden.Count <= 2 && state.Hand.Count <= 8, "Zone limits cannot be exceeded.");
                Require(state.Supply >= 0 && state.Supply <= GameRules.SupplyLimit, "Resource limits cannot be exceeded.");
            }
        }
        Require(battle.State.TurnNumber >= 4 || battle.State.Result != BattleResult.InProgress, "Strategies must progress beyond opening turns.");
    }

    private static void HiddenInvariance()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        BattleService battle = CreateOnAITurn(catalog, 229);
        PlayerState hiddenOpponent = battle.State.Players[0];
        hiddenOpponent.AddToHand(new CardInstance("private-hand", catalog["U001"]));
        hiddenOpponent.MutableHidden.Add(new HiddenCardState(new CardInstance("concealed", catalog["B001"]), 1, 1, true));
        AIObservation before = battle.GetObservation(1);
        for (int i = 0; i < hiddenOpponent.MutableHand.Count; i++)
        {
            CardInstance old = hiddenOpponent.MutableHand[i];
            hiddenOpponent.MutableHand[i] = new CardInstance(old.InstanceId, catalog[i % 2 == 0 ? "H001" : "M025"]);
        }
        hiddenOpponent.MutableHidden[0] = new HiddenCardState(new CardInstance("concealed", catalog["M003"]), 1, 1, true);
        hiddenOpponent.MutableShop[0] = new CardInstance("private-offer", catalog["H005"]);
        battle.State.MutableReserve.Reverse();
        AIObservation after = battle.GetObservation(1);
        Require(before.Opponent.Hand.Count == 0 && before.Opponent.Hidden.Count == 0, "Enemy concealed definitions must be absent from observation.");
        Require(after.Opponent.Hand.Count == 0 && after.Opponent.Hidden.Count == 0, "Enemy concealed definitions must remain absent.");
        Require(after.Opponent.Shop.All(card => card != null && card.IsAnonymous), "Observation exposed the enemy shop's card identities or hid public slot occupancy.");
        Require(ObservationSignature(before) == ObservationSignature(after), "Replacing hidden identities/order must leave observation unchanged.");
        Require(Same(new EasyAI(catalog, 59).ChooseAction(before), new EasyAI(catalog, 59).ChooseAction(after)), "Seeded Easy must ignore hidden identities.");
        Require(Same(new NormalAI(catalog).ChooseAction(before), new NormalAI(catalog).ChooseAction(after)), "Normal must ignore hidden identities.");
    }

    private static void HardLethalCombo()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        BattleService battle = CreateOnAITurn(catalog, 337);
        PlayerState own = battle.State.Players[1];
        PlayerState opponent = battle.State.Players[0];
        own.MutableHand.Clear(); own.MutableBoard.Clear(); own.MutableHidden.Clear();
        opponent.MutableHand.Clear(); opponent.MutableBoard.Clear(); opponent.MutableHidden.Clear();
        own.Supply = 1;
        opponent.FortressHealth = 3;
        own.PlaceUnit(new UnitInstance(new CardInstance("combo-attacker", catalog["U010"]))
            { HasActed = false, IsSummoningSick = false });
        own.AddToHand(new CardInstance("combo-buff", catalog["M003"]));
        own.AddToHand(new CardInstance("combo-distractor", catalog["U010"]));
        AIObservation observation = battle.GetObservation(1);
        var strategy = new HardAI(catalog, 100, 3) { TimeBudgetMilliseconds = 2000 };
        IGameCommand command = strategy.ChooseAction(observation);
        Require(command.Kind == CommandKind.PlayCard && command.SourceId == "combo-buff" && command.TargetId == "combo-attacker",
            "Hard should play Cổ Vũ before the attack, instead of summoning a stronger immediate board.");
        Require(strategy.LastDepthReached >= 2, "Combo test must actually search at least two steps.");
        Require(battle.Execute(command).IsValid, "Buff command must be legal.");
        Require(battle.Execute(new EndTurnCommand(1)).IsValid, "Readiness before combat must be legal.");
        Require(battle.Execute(new AttackCommand(1, "combo-attacker", "fortress:0")).IsValid, "Follow-up attack must be legal.");
        Require(battle.State.Result == BattleResult.AiWin, "Two-step sequence must win the match.");
    }

    private static string ObservationSignature(AIObservation observation)
    {
        return string.Join("|", new[]
        {
            observation.ViewerId.ToString(), observation.CurrentPlayerId.ToString(), observation.TurnNumber.ToString(), observation.FirstPlayerId.ToString(),
            observation.Phase.ToString(), observation.Result.ToString(),
            observation.Own.FortressHealth.ToString(), observation.Opponent.FortressHealth.ToString(),
            observation.Own.Supply.ToString(), observation.Opponent.Supply.ToString(),
            observation.OpponentHandCount.ToString(), observation.OpponentHiddenCount.ToString(),
            string.Join(",", observation.Own.Hand.Select(c => c.InstanceId + ":" + c.Definition.Id + ":" + c.HandSlot + ":" + c.PurchasePrice)),
            string.Join(",", observation.Own.Shop.Select(c => c?.InstanceId + ":" + c?.Definition.Id)),
            string.Join(",", observation.Opponent.Shop.Select(c => c?.Definition.Id)),
            string.Join(",", observation.Own.Board.Select(u => u.InstanceId + ":" + u.Health + ":" + u.Attack + ":" + u.SlotIndex)),
            string.Join(",", observation.Opponent.Board.Select(u => u.InstanceId + ":" + u.Health + ":" + u.Attack + ":" + u.SlotIndex)),
            string.Join(",", observation.LegalActions.Select(c => c.Kind + ":" + c.SourceId + ":" + c.TargetId + ":" + c.SecondaryTargetId + ":" + (c as BuyCardCommand)?.SlotIndex))
        });
    }

    private static void BlindHiddenRemoval()
    {
        CardCatalog catalog = CardCatalog.CreateDefault();
        BattleService battle = CreateOnAITurn(catalog, 443);
        PlayerState own = battle.State.Players[1];
        PlayerState enemy = battle.State.Players[0];
        own.MutableHand.Clear(); own.MutableBoard.Clear(); own.MutableHidden.Clear(); enemy.MutableHidden.Clear();
        own.Supply = 0;
        own.AddToHand(new CardInstance("blind-removal", catalog["M010"]));
        own.MutableHidden.Add(new HiddenCardState(new CardInstance("own-trap-one", catalog["B009"]), 1, 1, true));
        own.MutableHidden.Add(new HiddenCardState(new CardInstance("own-trap-two", catalog["B010"]), 1, 2, true));
        enemy.MutableHidden.Add(new HiddenCardState(new CardInstance("secret-one", catalog["B001"]), 1, 3, true));
        enemy.MutableHidden.Add(new HiddenCardState(new CardInstance("secret-two", catalog["M003"]), 1, 4, false));
        AIObservation observation = battle.GetObservation(1);
        IGameCommand command = observation.LegalActions.Single(c => c.Kind == CommandKind.PlayCard && c.SourceId == "blind-removal");
        BattleService simulation = BattleService.CreateSimulation(catalog, observation);
        Require(simulation.Execute(command).IsValid, "Unknown concealed identity must not make blind removal illegal in simulation.");
        Require(simulation.GetObservation(1).OpponentHiddenCount == 1, "Simulation must consume one concealed slot without learning its identity.");
        Require(Same(new NormalAI(catalog).ChooseAction(observation), command), "Normal should evaluate useful blind removal from public slot counts.");
    }

    private static BattleService CreateOnAITurn(CardCatalog catalog, int seed)
    {
        var battle = new BattleService(catalog, new BattleSetup(Difficulty.Normal, seed: seed));
        battle.State.FirstPlayerId = 1;
        Require(battle.Execute(new EndTurnCommand(0)).IsValid, "Player should be able to end the opening turn.");
        return battle;
    }

    private static void SimulatedPurchase()
    {
        var catalog = CardCatalog.CreateDefault();
        var battle = CreateOnAITurn(catalog, 437);
        var own = battle.State.Players[1];
        var offer = new CardInstance("simulated-offer", catalog["U001"]);
        for (int slot = 0; slot < own.Shop.Count; slot++) own.MutableShop[slot] = null;
        own.MutableShop[2] = offer;
        AIObservation observation = battle.GetObservation(1);
        var command = observation.LegalActions.OfType<BuyCardCommand>().Single(c => c.SlotIndex == 2);
        foreach (Difficulty difficulty in Enum.GetValues(typeof(Difficulty)))
        {
            var controller = new AIController(catalog, difficulty, seed: 1);
            Require(Same(controller.ChooseAction(observation), command), difficulty + " did not buy its affordable opening unit.");
        }
        var simulation = BattleService.CreateSimulation(catalog, observation);
        Require(simulation.Execute(command).IsValid, "A legal purchase was rejected by the AI's sanitized simulation.");
        var simulatedOwn = simulation.GetObservation(1).Own;
        Require(simulatedOwn.Shop[2] == null && simulatedOwn.Hand.Single().InstanceId == offer.InstanceId &&
            simulatedOwn.Supply == own.Supply - offer.Definition.Cost, "The simulated purchase did not model its actual cost and transfer.");
        Require(own.Shop[2] == offer && own.Hand.Count == 0, "Simulation took the real reserved copy.");
        Require(battle.Execute(command).IsValid && own.Hand.Single() == offer, "AI could not buy the same offer in the live game.");
    }

    private static void SimulatedRoll()
    {
        var catalog = CardCatalog.CreateDefault();
        var battle = CreateOnAITurn(catalog, 194);
        var own = battle.State.Players[1];
        var opponent = battle.State.Players[0];
        for (int slot = 0; slot < own.Shop.Count; slot++) own.MutableShop[slot] = null;
        own.Supply = 8;
        own.IsShopLocked = true;
        var enemyShop = opponent.Shop.ToArray();
        int reserve = battle.State.ReserveCount;
        var observation = battle.GetObservation(1);
        var roll = observation.LegalActions.OfType<RollShopCommand>().Single();
        foreach (Difficulty difficulty in Enum.GetValues(typeof(Difficulty)))
        {
            var controller = new AIController(catalog, difficulty, seed: 1);
            Require(Same(controller.ChooseAction(observation), roll), difficulty + " did not Roll an empty shop with room to buy and play.");
        }

        var simulation = BattleService.CreateSimulation(catalog, observation);
        Require(simulation.Execute(roll).IsValid, "A legal Roll was rejected by the AI's sanitized simulation.");
        var simulated = simulation.GetObservation(1);
        Require(!simulated.Own.IsShopLocked && simulated.Own.Supply == 8 - GameRules.ShopRollCost &&
            simulated.ReserveCount == reserve - GameRules.ShopSize, "The simulated Roll did not account for lock, supply and reserved copies.");
        Require(simulated.Own.Shop.All(card => card != null && card.IsAnonymous) &&
            !simulated.LegalActions.Any(command => command is BuyCardCommand), "A simulated Roll let the AI see or buy unseen cards.");
        Require(own.IsShopLocked && own.Supply == 8 && own.Shop.All(card => card == null) && battle.State.ReserveCount == reserve,
            "Simulation changed the live shop or stock.");
        Require(battle.Execute(roll).IsValid && !own.IsShopLocked && own.Supply == 8 - GameRules.ShopRollCost &&
            own.Shop.All(card => card != null && !card.IsAnonymous) && opponent.Shop.SequenceEqual(enemyShop),
            "The live Roll failed to deal real cards only for the active AI.");
    }

    private static bool Same(IGameCommand a, IGameCommand b)
    {
        return a != null && b != null && a.PlayerId == b.PlayerId && a.Kind == b.Kind &&
            a.SourceId == b.SourceId && a.TargetId == b.TargetId && a.SecondaryTargetId == b.SecondaryTargetId &&
            (a as BuyCardCommand)?.SlotIndex == (b as BuyCardCommand)?.SlotIndex &&
            (a as PlayCardCommand)?.SlotIndex == (b as PlayCardCommand)?.SlotIndex &&
            (a as MoveUnitCommand)?.SlotIndex == (b as MoveUnitCommand)?.SlotIndex &&
            (a as MoveUnitCommand)?.Destination == (b as MoveUnitCommand)?.Destination;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
