using System;
using System.Collections.Generic;
using System.Linq;
using TamQuoc.Core;

internal static class RoundFlowChecks
{
    private static readonly CardCatalog Catalog = CardCatalog.CreateDefault();
    private static int sequence;
    public static void Run(Action<string, Action> test)
    {
        DeathRecycling(test);
        InitiativeSaleAndWaiting(test);
        AnytimeShop(test);
        test("Rows: both sides must attack living frontline and Guard only protects its own row", () =>
        {
            foreach (int id in new[] { 0, 1 })
            {
                var b = Fresh(); var owner = b.State.Players[id]; var enemy = b.State.Players[1 - id];
                var attacker = Put(b, id, 2, 30);
                var front = Put(b, 1 - id, 1, 30);
                var frontOther = Put(b, 1 - id, 1, 30);
                var rearGuard = new UnitInstance(new CardInstance("rear-guard:" + (++sequence), Catalog["H033"]));
                enemy.PlaceUnit(rearGuard, 3);
                var rearHealer = new UnitInstance(new CardInstance("rear-healer:" + (++sequence), Catalog["H093"]));
                enemy.PlaceUnit(rearHealer, 4);
                b.State.FirstPlayerId = id; ReadyBoth(b);
                Require(GameRules.ValidateAttackTarget(attacker, enemy, front.InstanceId).IsValid &&
                    GameRules.ValidateAttackTarget(attacker, enemy, frontOther.InstanceId).IsValid, "Rear Guard protected frontline.");
                Require(!b.Execute(new AttackCommand(id, attacker.InstanceId, rearHealer.InstanceId)).IsValid, "Bypassed living frontline.");
                Require(!b.Execute(new AttackCommand(id, attacker.InstanceId, rearGuard.InstanceId)).IsValid, "Attacked rear Guard while frontline lived.");
                Require(!b.Execute(new AttackCommand(id, attacker.InstanceId, "fortress:" + enemy.Id)).IsValid, "Attacked fortress with defenders.");
                var attackIds = b.GetLegalActions(id).Where(c => c.Kind == CommandKind.Attack).Select(c => c.TargetId).ToArray();
                Require(attackIds.SequenceEqual(new[] { front.InstanceId, frontOther.InstanceId }), "Shared legal actions did not enforce row targeting.");
                var sim = BattleService.CreateSimulation(Catalog, b.GetObservation(id));
                Require(sim.GetLegalActions(id).Where(c => c.Kind == CommandKind.Attack).Select(c => c.TargetId).SequenceEqual(attackIds), "AI simulation changed target rows.");
            }
        });
        test("Rows: empty frontline exposes rear Guard first and never exposes fortress early", () =>
        {
            var b = Fresh(); var attacker = Put(b, 0, 2, 30); var enemy = b.State.Players[1];
            var rearGuard = new UnitInstance(new CardInstance("rear-guard:" + (++sequence), Catalog["H013"])); enemy.PlaceUnit(rearGuard, 2);
            var rear = Put(b, 1, 1, 20); Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
            ReadyBoth(b);
            Require(b.GetLegalActions(0).Where(c => c.Kind == CommandKind.Attack).Select(c => c.TargetId).SequenceEqual(new[] { rearGuard.InstanceId }), "Rear Guard did not protect same-row ally.");
            Require(!b.Execute(new AttackCommand(0, attacker.InstanceId, "fortress:1")).IsValid, "Empty frontline exposed fortress despite rear units.");
            Require(!b.Execute(new AttackCommand(0, attacker.InstanceId, rear.InstanceId)).IsValid, "Ignored rear Guard.");
            Yes(b.Execute(new AttackCommand(0, attacker.InstanceId, rearGuard.InstanceId)));
            Require(rearGuard.SlotIndex == 2 && rear.SlotIndex == 4, "Rear units moved after attack.");
        });
        test("Rows: killing frontline preserves all rear slots, allowing rear to act next", () =>
        {
            var b = Fresh(); var first = Put(b, 0, 10, 30); var second = Put(b, 0, 10, 30);
            var lastFront = Put(b, 1, 1, 1); var rear = Put(b, 1, 1, 30);
            Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
            ReadyBoth(b); Yes(b.Execute(new AttackCommand(0, first.InstanceId, lastFront.InstanceId)));
            Require(b.State.Players[1].UnitAtSlot(0) == null && b.State.Players[1].UnitAtSlot(1) == null &&
                b.State.Players[1].UnitAtSlot(4) == rear, "Rear compacted into frontline.");
            Require(b.State.ActiveUnitId == rear.InstanceId, "Rear unit did not receive its ordered action.");
            Yes(b.Execute(new AttackCommand(1, rear.InstanceId, first.InstanceId)));
            Require(b.GetLegalActions(0).Any(c => c.SourceId == second.InstanceId && c.TargetId == rear.InstanceId), "Remaining rear was not targetable after frontline died.");
            Require(!b.GetLegalActions(0).Any(c => c.TargetId == "fortress:1"), "Fortress exposed before rear died.");
        });
        test("Rows: preparation deploys to any free slot and swaps occupied slots without shifting others", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var card = Give(p, Catalog["U001"]);
            Yes(b.Execute(new PlayCardCommand(0, card.InstanceId, slotIndex: 4)));
            var rear = p.UnitAtSlot(4); var front = Put(b, 0, 1, 30); var third = Put(b, 0, 1, 30);
            Require(rear != null && front.SlotIndex == 0 && third.SlotIndex == 1, "Explicit deployment slot ignored.");
            Yes(b.Execute(new MoveUnitCommand(0, front.InstanceId, 4)));
            Require(rear.SlotIndex == 0 && front.SlotIndex == 4 && third.SlotIndex == 1, "Swap shifted unrelated units.");
            Yes(b.Execute(new MoveUnitCommand(0, third.InstanceId, 3)));
            Require(p.UnitAtSlot(1) == null && third.SlotIndex == 3, "Empty slot movement compacted formation.");
            var extra = Give(p, Catalog["U001"]); int count = p.Hand.Count;
            foreach (int slot in new[] { -2, 5, 4 })
                Require(!b.Execute(new PlayCardCommand(0, extra.InstanceId, slotIndex: slot)).IsValid, "Invalid or occupied deployment accepted.");
            Require(p.Hand.Count == count && p.Board.Count == 3, "Rejected deployment mutated zones.");
            ReadyBoth(b);
            Require(b.State.ActiveUnitId == rear.InstanceId, "Combat order ignored fixed slot positions.");
            Require(!b.Execute(new MoveUnitCommand(0, front.InstanceId, 1)).IsValid, "Moved between rows during combat.");
        });
        test("Rows: tactics and skills retain their printed targets across rows", () =>
        {
            var b = Fresh(); var front = Put(b, 1, 1, 30); var rear = Put(b, 1, 8, 30);
            Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 3)));
            var fire = Give(b.State.Players[0], Catalog["M001"]);
            Yes(b.Execute(new PlayCardCommand(0, fire.InstanceId, rear.InstanceId)));
            Require(rear.Health == 27 && front.Health == 30, "Tactic was blocked by frontline.");
            Deploy(b, 0, Catalog["H005"]); ReadyBoth(b);
            Require(rear.Health == 22 && rear.SlotIndex == 3, "Opening skill target was changed by row restriction.");
        });
        test("Rows: AI deploys healers behind the front and obeys shared target validation", () =>
        {
            foreach (Difficulty difficulty in Enum.GetValues(typeof(Difficulty)))
            {
                var b = Fresh(); var first = Put(b, 0, 1, 30); var target = Put(b, 1, 1, 30);
                var rear = Put(b, 1, 1, 30); Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
                ReadyBoth(b);
                var ai = new AIController(Catalog, difficulty, 9);
                var command = ai.ChooseAction(b.GetObservation(0));
                Require(command.Kind == CommandKind.Attack && command.TargetId == target.InstanceId, "AI bypassed frontline.");
                Yes(b.Execute(command));
            }
            var prep = Fresh(); var p = prep.State.Players[0]; Put(prep, 0, 1, 30);
            for (int i = 0; i < GameRules.ShopSize; i++) p.MutableShop[i] = null;
            var healer = Give(p, Catalog["H093"]);
            var choice = new NormalAI(Catalog).ChooseAction(prep.GetObservation(0)) as PlayCardCommand;
            Require(choice != null && choice.SourceId == healer.InstanceId && !GameRules.IsFrontlineSlot(choice.SlotIndex), "AI did not choose rear slot for healer.");
            Yes(prep.Execute(choice));
        });
        test("Round: both sides prepare, readiness locks commands and grants occur once", () =>
        {
            var b = Fresh();
            var a = b.State.Players[0]; var enemy = b.State.Players[1];
            var shops = b.State.Players.SelectMany(p => p.Shop).ToArray();
            var card = Give(enemy, Catalog["U001"]);
            Yes(b.Execute(new PlayCardCommand(1, card.InstanceId)));
            Yes(b.Execute(new EndTurnCommand(1)));
            Require(b.State.Phase == BattlePhase.Preparation && enemy.IsReady && !a.IsReady, "Started before both ready.");
            int supply = enemy.Supply;
            foreach (var command in new IGameCommand[] { new EndTurnCommand(1), new SellUnitCommand(1, card.InstanceId), new MoveUnitCommand(1, card.InstanceId, 0) })
                Require(!b.Execute(command).IsValid, "Ready side could mutate preparation.");
            Require(enemy.Supply == supply && b.State.Players.SelectMany(p => p.Shop).SequenceEqual(shops), "Readiness refreshed supply or shop.");
            Yes(b.Execute(new EndTurnCommand(0)));
            Require(b.State.Phase == BattlePhase.Combat && b.State.CurrentPlayerId == 1, "Only eligible side must act.");
            Yes(b.Execute(new AttackCommand(1, card.InstanceId, "fortress:0")));
            Require(b.State.Phase == BattlePhase.Preparation && b.State.RoundNumber == 2 && a.Supply == 5 && enemy.Supply == 5, "Next round grants missing or duplicated.");
        });
        test("Round: 3 versus 4 units alternate, frozen and dead slots do not consume a side's turn", () =>
        {
            foreach (bool killFirst in new[] { false, true })
            {
                var b = Fresh();
                var a = Enumerable.Range(0, 3).Select(_ => Put(b, 0, 2, 30)).ToArray();
                var enemy = Enumerable.Range(0, 4).Select(_ => Put(b, 1, 1, 30)).ToArray();
                if (killFirst) enemy[0].Health = 1;
                ReadyBoth(b);
                var order = new List<string>();
                while (b.State.Phase == BattlePhase.Combat)
                {
                    var legal = b.GetLegalActions(b.State.CurrentPlayerId);
                    var action = legal.First(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal);
                    order.Add(action.SourceId); Yes(b.Execute(action));
                }
                var expected = killFirst ? new[] { a[0], enemy[1], a[1], enemy[2], a[2], enemy[3] }
                    : new[] { a[0], enemy[0], a[1], enemy[1], a[2], enemy[2], enemy[3] };
                Require(order.SequenceEqual(expected.Select(u => u.InstanceId)), "Wrong alternating identity order.");
            }
            var frozen = Fresh(); var first = Put(frozen, 0, 1, 20); var second = Put(frozen, 0, 1, 20);
            var f = Put(frozen, 1, 1, 20); var next = Put(frozen, 1, 1, 20);
            f.IsFrozen = true; f.FrozenThroughTurn = frozen.State.TurnNumber;
            ReadyBoth(frozen); Yes(frozen.Execute(new AttackCommand(0, first.InstanceId, next.InstanceId)));
            Require(frozen.State.ActiveUnitId == next.InstanceId && !frozen.GetLegalActions(1).Any(c => c.SourceId == f.InstanceId), "Frozen slot consumed opponent turn.");
            Yes(frozen.Execute(new AttackCommand(1, next.InstanceId, second.InstanceId)));
            Require(frozen.State.ActiveUnitId == second.InstanceId, "Did not return to A2.");
        });
        test("Round: opening alternates locked slots, completes effects and deaths before actions", () =>
        {
            var b = Fresh(); var trace = new List<string>();
            b.EventRaised += e => { if (e.Kind == "draw") trace.Add(e.Message); };
            var a1 = Deploy(b, 0, Hero("A1", new EffectSpec("enter", "draw", "own_deck", 1), new EffectSpec("enter", "damage", "enemy_lowest_health", 20)));
            var a2 = Deploy(b, 0, Hero("A2", new EffectSpec("enter", "draw", "own_deck", 1)));
            var b1 = Deploy(b, 1, Hero("B1", new EffectSpec("enter", "draw", "own_deck", 1)));
            var b2 = Deploy(b, 1, Hero("B2", new EffectSpec("enter", "draw", "own_deck", 1)));
            b.State.Players[1].MutableBoard[0].Health = 1;
            Require(trace.Count == 0, "Enter fired during preparation.");
            var activations = new List<int>();
            b.EventRaised += e => { if (e.Kind == "draw") activations.Add(b.State.CurrentPlayerId); };
            ReadyBoth(b);
            Require(activations.SequenceEqual(new[] { 0, 0, 1 }), "Dead opening unit ran or alternation changed.");
            Require(b.State.Phase == BattlePhase.Combat && b.State.ActiveUnitId == a1.InstanceId && !b.State.Players[1].Board.Any(u => u.InstanceId == b1.InstanceId), "Actions started before opening deaths.");
            Require(b.State.Players.SelectMany(p => p.Board).All(u => !u.HasActed), "Opening consumed an active action.");
        });
        test("Round: enter runs once per placement while combat_start repeats for survivors", () =>
        {
            var b = Fresh();
            var hero = Deploy(b, 0, Hero("persistent", new EffectSpec("enter", "draw", "own_deck", 1), new EffectSpec("combat_start", "draw", "own_deck", 1)));
            var owner = b.State.Players[0];
            ReadyBoth(b); Require(owner.Hand.Count == 2, "Initial enter/start count.");
            Drain(b); ReadyBoth(b); Require(owner.Hand.Count == 3, "Survivor reran enter or missed combat_start.");
            Drain(b);
            var bounce = Give(b.State.Players[1], Catalog["M027"]);
            Yes(b.Execute(new PlayCardCommand(1, bounce.InstanceId, hero.InstanceId)));
            Yes(b.Execute(new PlayCardCommand(0, hero.InstanceId)));
            int before = owner.Hand.Count;
            ReadyBoth(b); Require(owner.Hand.Count == before + 2, "Redeployment did not reset enter.");
        });
        test("Round: intact opening order is A1 B1 A2 B2 and reactive cleanse resolves before actions", () =>
        {
            var b = Fresh(); var order = new List<int>();
            foreach (int id in new[] { 0, 1, 0, 1 })
                Deploy(b, id, Hero("draw" + (++sequence), new EffectSpec("enter", "draw", "own_deck", 1)));
            b.EventRaised += e => { if (e.Kind == "draw") order.Add(b.State.CurrentPlayerId); };
            ReadyBoth(b);
            Require(order.SequenceEqual(new[] { 0, 1, 0, 1 }), "Opening was not interleaved by locked slot.");

            var cleanse = Fresh();
            Deploy(cleanse, 0, Hero("freezer", new EffectSpec("enter", "freeze", "enemy_highest_attack", 1)));
            var victim = Put(cleanse, 1, 2, 20);
            var trap = Give(cleanse.State.Players[1], Catalog["B015"]);
            Yes(cleanse.Execute(new SetHiddenCardCommand(1, trap.InstanceId)));
            ReadyBoth(cleanse);
            Require(!victim.IsFrozen && cleanse.State.Players[1].Hidden.Count == 0, "Opening status did not trigger reactive cleanse.");
        });
        test("Round: after_attack draws and combat death summons resolve before the next actor", () =>
        {
            var b = Fresh();
            var first = Deploy(b, 0, Hero("after", new EffectSpec("after_attack", "draw", "own_deck", 1)));
            var second = Put(b, 0, 1, 30);
            var dying = Deploy(b, 1, Hero("death-summon", new EffectSpec("death", "summon", "ally_all", 1)));
            b.State.Players[1].MutableBoard[0].Health = 1;
            var next = Put(b, 1, 1, 30);
            ReadyBoth(b);
            Require(b.State.Players[0].Hand.Count == 0, "After-attack ran at opening.");
            Yes(b.Execute(new AttackCommand(0, first.InstanceId, dying.InstanceId)));
            Require(b.State.Players[0].Hand.Single().UsableFromRound == 2, "After-attack draw was not immediate and locked.");
            var token = b.State.Players[1].Board.Single(u => u.IsToken);
            Require(b.State.ActiveUnitId == next.InstanceId && token.IsSummoningSick, "Combat summon acted or death resolution was delayed.");
            Yes(b.Execute(new AttackCommand(1, next.InstanceId, second.InstanceId)));
            Require(b.State.ActiveUnitId == second.InstanceId, "Combat token displaced A2.");
            Yes(b.Execute(new AttackCommand(0, second.InstanceId, next.InstanceId)));
            Require(b.State.Phase == BattlePhase.Preparation && token.Health > 0, "Combat token received a current-round action.");
        });
        test("Round: opening and death draws enter hand immediately, cap at eight and unlock next round", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var enemy = b.State.Players[1];
            var pang = Deploy(b, 0, Catalog["H006"]); var target = Put(b, 1, 10, 40);
            var stock = new CardInstance("next-round-tactic", Catalog["M001"]);
            b.State.MutableReserve.Clear(); b.State.MutableReserve.Add(stock);
            var shops = b.State.Players.SelectMany(x => x.Shop).ToArray();
            ReadyBoth(b);
            Require(p.Hand.Single() == stock && stock.UsableFromRound == 2 && b.State.ReserveCount == 0, "Opening draw was deferred or not locked.");
            Require(shops.SequenceEqual(b.State.Players.SelectMany(x => x.Shop)), "Draw refreshed shop.");
            foreach (int id in new[] { 0, 1 })
            {
                string source = b.State.Players[id].Board[0].InstanceId;
                var unused = Give(b.State.Players[id], Catalog["U001"]);
                foreach (var command in new IGameCommand[] { new PlayCardCommand(id, unused.InstanceId), new SellUnitCommand(id, source), new MoveUnitCommand(id, source, 0), new EndTurnCommand(id) })
                    Require(!b.Execute(command).IsValid, "Combat allowed preparation command " + command.Kind);
            }
            Yes(b.Execute(new AttackCommand(0, pang.InstanceId, target.InstanceId)));
            while (p.Hand.Count < 8) Give(p, Catalog["U001"]);
            var overflow = new CardInstance("death-overflow", Catalog["U001"]); b.State.MutableReserve.Add(overflow);
            Yes(b.Execute(new AttackCommand(1, target.InstanceId, pang.InstanceId)));
            Require(p.Discard.Contains(overflow) && p.Hand.Count == 8, "Death draw ignored hand cap.");
            Require(b.State.RoundNumber == 2 && stock.UsableFromRound == 0, "Next preparation did not unlock card.");
            Yes(b.Execute(new PlayCardCommand(0, stock.InstanceId, target.InstanceId)));
        });
        test("Round: opening summons wait until next round and moves determine locked order", () =>
        {
            var b = Fresh();
            var summoner = Deploy(b, 0, Hero("summoner", new EffectSpec("enter", "summon", "ally_all", 1)));
            var other = Put(b, 0, 1, 20);
            Yes(b.Execute(new MoveUnitCommand(0, other.InstanceId, 0)));
            ReadyBoth(b);
            Require(b.State.ActiveUnitId == other.InstanceId, "Move did not affect combat order.");
            var token = b.State.Players[0].Board.Single(u => u.IsToken);
            var acted = new List<string>(); b.EventRaised += e => { if (e.Kind == "attack") acted.Add(e.Message); };
            Drain(b);
            Require(acted.Count == 2 && !acted.Any(s => s.StartsWith(token.Definition.Name)), "Opening token acted immediately.");
            ReadyBoth(b); Drain(b);
            Require(acted.Count == 5, "Summon did not join next round or enter repeated.");
        });
        test("Round: all AI difficulties obey the active source and sanitized simulation queue", () =>
        {
            foreach (Difficulty difficulty in Enum.GetValues(typeof(Difficulty)))
            {
                var b = Fresh(); var a = Put(b, 0, 1, 30); Put(b, 0, 1, 30);
                var b1 = Put(b, 1, 1, 30); Put(b, 1, 1, 30);
                ReadyBoth(b); Yes(b.Execute(new AttackCommand(0, a.InstanceId, b1.InstanceId)));
                var observation = b.GetObservation(1); var sim = BattleService.CreateSimulation(Catalog, observation);
                var ai = new AIController(Catalog, difficulty, 12); var command = ai.ChooseAction(observation);
                Require(command.SourceId == b1.InstanceId && (command.Kind == CommandKind.Attack || command.Kind == CommandKind.Heal), "AI chose wrong unit or preparation action.");
                Yes(sim.Execute(command)); Yes(b.Execute(command));
                Require(sim.State.CurrentPlayerId == b.State.CurrentPlayerId && sim.State.ActiveUnitId == b.State.ActiveUnitId, "Simulation lost queue state.");
            }
        });
    }

    private static void DeathRecycling(Action<string, Action> test)
    {
        test("Recycling: both sides return the same dead card to stock and can draw it for free", () =>
        {
            foreach (int ownerId in new[] { 0, 1 })
            {
                var b = Fresh(); var owner = b.State.Players[ownerId]; var enemy = b.State.Players[1 - ownerId];
                var card = Give(owner, Catalog["U014"]); owner.MutableHand.Remove(card); owner.MutableShop[0] = card;
                Yes(b.Execute(new BuyCardCommand(ownerId, 0))); Yes(b.Execute(new PlayCardCommand(ownerId, card.InstanceId)));
                owner.Board.Single().Health = 1;
                b.State.MutableReserve.Clear(); var shops = b.State.Players.SelectMany(p => p.Shop).ToArray();
                var fire = Give(enemy, Catalog["M001"]);
                Yes(b.Execute(new PlayCardCommand(enemy.Id, fire.InstanceId, card.InstanceId)));
                Require(b.State.MutableReserve.Single() == card && !owner.Discard.Contains(card) && owner.Board.Count == 0, "Dead unit did not return its physical card.");
                Require(card.PurchasePrice == 0 && card.HandSlot == -1 && card.UsableFromRound == 0, "Recycled copy retained previous ownership metadata.");
                Require(shops.SequenceEqual(b.State.Players.SelectMany(p => p.Shop)), "Death refreshed existing shops.");
                var draw = Give(enemy, new TacticDefinition("recycle-draw", "Draw", "", Rarity.Common, 1, "none", new[] { new EffectSpec("cast", "draw", "own_deck", 1) }));
                Yes(b.Execute(new PlayCardCommand(enemy.Id, draw.InstanceId)));
                Require(enemy.Hand.Single() == card && b.State.ReserveCount == 0 && GameRules.GetSaleValue(enemy, card) == 0, "Recycled card could not be drawn or kept its old sale value.");
            }
        });
        test("Recycling: returned Soldier can appear in Roll, be bought again and deploy with fresh health", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var e = b.State.Players[1];
            var card = Deploy(b, 0, Catalog["U014"]); var corpse = p.Board.Single(); corpse.Health = 1;
            foreach (var owner in b.State.Players) for (int slot = 0; slot < GameRules.ShopSize; slot++) owner.MutableShop[slot] = null;
            b.State.MutableReserve.Clear();
            var fire = Give(e, Catalog["M001"]); Yes(b.Execute(new PlayCardCommand(1, fire.InstanceId, card.InstanceId)));
            Yes(b.Execute(new RollShopCommand(0)));
            Require(p.Shop[0] == card && b.State.ReserveCount == 0, "Returned copy did not appear in shop.");
            p.Supply = 10; Yes(b.Execute(new BuyCardCommand(0, 0))); Yes(b.Execute(new PlayCardCommand(0, card.InstanceId)));
            var replacement = p.Board.Single();
            Require(replacement != corpse && replacement.Health == replacement.MaxHealth && replacement.PendingEnter && card.PurchasePrice == card.Cost, "Redeal reused dead unit state or missed the new purchase.");
        });
        test("Recycling: opening deaths settle before the next unit draws and retain next-round hand lock", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var e = b.State.Players[1];
            Deploy(b, 0, Hero("opening-killer", new EffectSpec("enter", "damage", "enemy_lowest_health", 3)));
            var dead = Deploy(b, 1, Catalog["U001"]);
            Deploy(b, 1, Hero("opening-draw", new EffectSpec("enter", "draw", "own_deck", 1)));
            b.State.MutableReserve.Clear(); ReadyBoth(b);
            Require(e.Hand.Single() == dead && dead.UsableFromRound == 2 && b.State.ReserveCount == 0, "Opening draw did not use the recycled card immediately.");
            Require(!e.Discard.Contains(dead) && e.Board.All(u => u.InstanceId != dead.InstanceId), "Opening death duplicated its card.");
        });
        test("Recycling: end-round burn and poison deaths return before the next free shop refresh", () =>
        {
            var b = Fresh(); var first = Deploy(b, 0, Catalog["U001"]); var second = Deploy(b, 1, Catalog["U004"]);
            b.State.Players[0].Board.Single().Health = 1; b.State.Players[0].Board.Single().BurnTicks = 1;
            b.State.Players[1].Board.Single().Health = 1; b.State.Players[1].Board.Single().PoisonTicks = 1;
            foreach (var unit in b.State.Players.SelectMany(p => p.Board)) { unit.IsFrozen = true; unit.FrozenThroughTurn = b.State.TurnNumber; }
            foreach (var owner in b.State.Players) for (int slot = 0; slot < GameRules.ShopSize; slot++) owner.MutableShop[slot] = null;
            b.State.MutableReserve.Clear(); ReadyBoth(b);
            var offers = b.State.Players.SelectMany(p => p.Shop).Where(c => c != null).ToArray();
            Require(b.State.RoundNumber == 2 && new HashSet<CardInstance>(offers).SetEquals(new[] { first, second }), "Status deaths were not available to the next refresh.");
            Require(b.State.Players.All(p => p.Board.Count == 0 && !p.Discard.Contains(first) && !p.Discard.Contains(second)), "Status death left cards in discard.");
        });
        test("Recycling: recovery trap takes priority without creating a stock duplicate, and full hand returns to stock", () =>
        {
            foreach (bool full in new[] { false, true })
            {
                var b = Fresh(); b.State.FirstPlayerId = 1;
                var p = b.State.Players[0]; var e = b.State.Players[1]; p.FortressHealth = 20;
                foreach (var player in b.State.Players) player.IsShopLocked = true;
                var dead = Deploy(b, 0, Catalog["U001"]); var attacker = Put(b, 1, 10, 30);
                var trap = Give(p, Catalog["B023"]); Yes(b.Execute(new SetHiddenCardCommand(0, trap.InstanceId)));
                if (full) while (p.Hand.Count < 8) Give(p, Catalog["M001"]);
                int stock = b.State.ReserveCount;
                ReadyBoth(b); Yes(b.Execute(new AttackCommand(1, attacker.InstanceId, dead.InstanceId)));
                Require(p.FortressHealth == 23 && !p.Discard.Contains(dead), "Recovery heal failed or left dead card in discard.");
                Require(b.State.ReserveCount == stock + (full ? 1 : 0) && p.Hand.Contains(dead) == !full && b.State.MutableReserve.Contains(dead) == full,
                    "Recovery and recycling duplicated or lost the card.");
            }
        });
        test("Recycling: sanitized simulation gains the returned reserve count and tokens add no physical copies", () =>
        {
            var b = Fresh(); foreach (var player in b.State.Players) player.IsShopLocked = true;
            var attacker = Put(b, 0, 10, 30); var dead = Deploy(b, 1, Catalog["U001"]);
            ReadyBoth(b); var sim = BattleService.CreateSimulation(Catalog, b.GetObservation(0));
            int stock = b.State.ReserveCount; var attack = new AttackCommand(0, attacker.InstanceId, dead.InstanceId);
            Yes(sim.Execute(attack)); Yes(b.Execute(attack));
            Require(sim.State.ReserveCount == stock + 1 && b.State.ReserveCount == stock + 1, "Simulation did not account for recycled stock.");
            var tokens = Fresh(); var owner = tokens.State.Players[1];
            var summon = Give(owner, Catalog["M009"]); Yes(tokens.Execute(new PlayCardCommand(1, summon.InstanceId)));
            var token = owner.Board.First(); int before = tokens.State.ReserveCount;
            var fire = Give(tokens.State.Players[0], Catalog["M001"]); Yes(tokens.Execute(new PlayCardCommand(0, fire.InstanceId, token.InstanceId)));
            Require(tokens.State.ReserveCount == before && tokens.State.MutableReserve.All(c => !c.IsToken), "Generated token polluted the physical reserve.");
        });
    }

    private static void InitiativeSaleAndWaiting(Action<string, Action> test)
    {
        test("Sales: every purchased Soldier keeps full refund through deploy, bench, swap and simulation", () =>
        {
            foreach (var definition in Catalog.Cards.OfType<UnitDefinition>().Where(c => c.Rarity == Rarity.Soldier))
            foreach (int id in new[] { 0, 1 })
            for (int route = 0; route < 5; route++)
            {
                var b = Fresh(); var p = b.State.Players[id]; p.Supply = 10;
                var card = new CardInstance("soldier-refund:" + (++sequence), definition); p.MutableShop[0] = card;
                Yes(b.Execute(new BuyCardCommand(id, 0)));
                if (route > 0)
                {
                    if (route == 1) Yes(b.Execute(new PlayCardCommand(id, card.InstanceId, slotIndex: 0)));
                    else Yes(b.Execute(new MoveUnitCommand(id, card.InstanceId, 0)));
                }
                if (route >= 3)
                {
                    Yes(b.Execute(new MoveUnitCommand(id, card.InstanceId, 7, FormationZone.Waiting)));
                    if (route == 4)
                    {
                        var displaced = Put(b, id, 1, 20);
                        while (p.Hand.Count < GameRules.HandLimit) Give(p, Catalog["M001"]);
                        Yes(b.Execute(new MoveUnitCommand(id, card.InstanceId, displaced.SlotIndex)));
                    }
                }
                Require(GameRules.GetSaleValue(p, card.InstanceId) == definition.Cost, definition.Id + " lost purchase value on route " + route);
                var simulation = BattleService.CreateSimulation(Catalog, b.GetObservation(id));
                Require(GameRules.GetSaleValue(simulation.State.Players[id], card.InstanceId) == definition.Cost, "Simulation lost Soldier price.");
                Yes(b.Execute(new SellUnitCommand(id, card.InstanceId)));
                Require(p.Supply == 10, definition.Id + " did not restore exactly the purchased supply on route " + route);
            }
        });
        test("Initiative: preparation starts with the round's first side and alternates for both player and AI", () =>
        {
            var seen = new HashSet<int>();
            foreach (int seed in new[] { 42, 309 })
            {
                var b = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed));
                int initial = b.State.FirstPlayerId; seen.Add(initial);
                Put(b, 0, 1, 30); Put(b, 1, 1, 30);
                for (int round = 1; round <= 3; round++)
                {
                    int first = initial ^ ((round - 1) % 2), second = 1 - first;
                    Require(b.State.Phase == BattlePhase.Preparation && b.State.RoundNumber == round &&
                        b.State.CurrentPlayerId == first && b.State.FirstPlayerId == first, "Preparation did not start with the alternating first side.");
                    int[] supply = b.State.Players.Select(p => p.Supply).ToArray();
                    var offers = b.State.Players.SelectMany(p => p.Shop).ToArray();
                    Yes(b.Execute(new EndTurnCommand(first)));
                    Require(b.State.Phase == BattlePhase.Preparation && b.State.CurrentPlayerId == second &&
                        b.State.Players[first].IsReady && !b.State.Players[second].IsReady, "Preparation did not pass to the second side.");
                    Require(b.State.Players.Select(p => p.Supply).SequenceEqual(supply) &&
                        b.State.Players.SelectMany(p => p.Shop).SequenceEqual(offers), "Preparation handoff repeated supply/shop initialization.");
                    Yes(b.Execute(new EndTurnCommand(second)));
                    Require(b.State.Phase == BattlePhase.Combat && b.State.CurrentPlayerId == first && b.State.FirstPlayerId == first,
                        "Combat changed the initiative established in preparation.");
                    Drain(b);
                    Require(b.State.CurrentPlayerId == second && b.State.FirstPlayerId == second, "Next preparation did not flip exactly once.");
                }
            }
            Require(seen.Count == 2, "Preparation test must cover both starting sides.");
        });
        test("Initiative: seeded coin flip covers both sides fairly and is repeatable", () =>
        {
            int count = 0;
            for (int seed = 0; seed < 512; seed++)
            {
                var first = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed));
                var repeat = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed));
                Require(first.State.FirstPlayerId == repeat.State.FirstPlayerId, "Same seed changed initiative.");
                count += first.State.FirstPlayerId;
            }
            Require(count > 512 * .45 && count < 512 * .55, "Initiative distribution is not close to 50/50: " + count);
        });
        test("Initiative: opening and actions share first side and flip exactly once per finished round", () =>
        {
            foreach (int initial in new[] { 0, 1 })
            {
                var b = Fresh(); b.State.FirstPlayerId = initial;
                foreach (int id in new[] { 0, 1, 0, 1 })
                    Deploy(b, id, Hero("initiative:" + (++sequence), new EffectSpec("combat_start", "draw", "own_deck", 1)));
                var opening = new List<int>();
                b.EventRaised += e => { if (e.Kind == "draw" && b.State.Phase == BattlePhase.OpeningSkills) opening.Add(b.State.CurrentPlayerId); };
                for (int round = 0; round < 3; round++)
                {
                    int expected = initial ^ (round % 2); opening.Clear();
                    Require(b.State.FirstPlayerId == expected, "Incorrect preparation initiative.");
                    ReadyBoth(b);
                    Require(opening.SequenceEqual(new[] { expected, 1 - expected, expected, 1 - expected }), "Opening used another initiative.");
                    Require(b.State.CurrentPlayerId == expected, "Combat used another initiative.");
                    Drain(b);
                    Require(b.State.FirstPlayerId == 1 - expected, "Finished round did not flip once.");
                }
            }
            var skip = Fresh(); var frozen = Put(skip, 0, 1, 30); var actor = Put(skip, 1, 1, 30);
            frozen.IsFrozen = true; frozen.FrozenThroughTurn = skip.State.TurnNumber;
            ReadyBoth(skip); Require(skip.State.CurrentPlayerId == 1 && skip.State.FirstPlayerId == 0, "Skipping frozen changed round initiative.");
            Yes(skip.Execute(new AttackCommand(1, actor.InstanceId, frozen.InstanceId)));
            Require(skip.State.FirstPlayerId == 1 && skip.State.RoundNumber == 2, "Skipped side altered next initiative.");
        });
        test("Sales: purchased prices refund by rarity; repeated board and waiting sales discard without death", () =>
        {
            foreach (Rarity rarity in GameRules.RaritiesInOrder)
            {
                var b = Fresh(); var p = b.State.Players[0]; p.Supply = 20;
                var definition = Catalog.Cards.OfType<UnitDefinition>().First(c => c.Rarity == rarity);
                var card = new CardInstance("paid:" + (++sequence), definition); p.MutableShop[0] = card;
                Yes(b.Execute(new BuyCardCommand(0, 0))); p.Supply = 0;
                int expected = rarity == Rarity.Soldier ? definition.Cost : Math.Max(0, definition.Cost - 1);
                Require(card.PurchasePrice == definition.Cost && GameRules.GetSaleValue(p, card) == expected, "Incorrect recorded price or refund.");
                Yes(b.Execute(new PlayCardCommand(0, card.InstanceId, slotIndex: 0)));
                int stock = b.State.ReserveCount;
                Yes(b.Execute(new SellUnitCommand(0, card.InstanceId)));
                var free = Give(p, Catalog["H006"]); Yes(b.Execute(new SellUnitCommand(0, free.InstanceId)));
                Require(p.Supply == expected && p.Board.Count == 0 && p.Discard.Contains(card) && p.Discard.Contains(free), "Sale did not credit or discard correctly.");
                Require(b.State.ReserveCount == stock && p.Hand.Count == 0, "Sale returned to reserve or triggered death draw.");
            }
        });
        test("Sales: preview and payment both respect cap 20 and zero-cost units", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var card = Give(p, Catalog["H005"]); card.PurchasePrice = 8;
            p.Supply = 19;
            Require(GameRules.GetSaleValue(p, card.InstanceId) == 1, "Preview ignored remaining supply capacity.");
            Yes(b.Execute(new SellUnitCommand(0, card.InstanceId))); Require(p.Supply == 20, "Credited more than preview.");
            var paid = Give(p, Catalog["U001"]); paid.PurchasePrice = 1;
            Require(GameRules.GetSaleValue(p, paid) == 0, "Cap preview was not zero.");
            Yes(b.Execute(new SellUnitCommand(0, paid.InstanceId))); Require(p.Supply == 20, "Sale exceeded cap.");
            p.Supply = 0; var free = Give(p, Catalog["H005"]); Yes(b.Execute(new SellUnitCommand(0, free.InstanceId)));
            Require(p.Supply == 0, "Free received unit sold for printed cost.");
        });
        test("Sales: combat allows off-turn waiting sale without consuming active actions or unlocking preparation", () =>
        {
            var b = Fresh(); var active = Put(b, 0, 1, 30); var enemy = Put(b, 1, 1, 30);
            var card = Give(b.State.Players[1], Catalog["U001"]); card.PurchasePrice = 3; card.UsableFromRound = 2;
            ReadyBoth(b); var p = b.State.Players[1]; p.Supply = 4;
            Require(b.GetLegalActions(1).Any(c => c is SellUnitCommand), "Off-turn waiting sale was not offered.");
            Yes(b.Execute(new SellUnitCommand(1, card.InstanceId)));
            Require(p.Supply == 7 && b.State.ActiveUnitId == active.InstanceId && !active.HasActed && !enemy.HasActed, "Sale spent an active action.");
            foreach (var command in new IGameCommand[] { new SellUnitCommand(1, enemy.InstanceId), new MoveUnitCommand(1, enemy.InstanceId, 3) })
                Require(!b.Execute(command).IsValid, "Combat waiting sale unlocked prohibited action.");
            Drain(b); Require(p.Supply == 9, "Sale proceeds did not carry into next preparation with supply grant.");
        });
        test("Waiting: full board/full waiting swap preserves exact hand slot, object state and purchase price", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var incoming = Put(b, 0, 4, 10);
            incoming.Health = 3; incoming.ShieldStacks = 2; incoming.PoisonTicks = 2; incoming.BurnTicks = 1;
            incoming.IsFrozen = true; incoming.IsSilenced = true; incoming.PendingEnter = false; incoming.OriginalCard.PurchasePrice = 7;
            incoming.Modifiers.Add(new TimedModifier { Kind = "attack", Amount = -1, ExpiresTurn = int.MaxValue });
            Yes(b.Execute(new MoveUnitCommand(0, incoming.InstanceId, 6, FormationZone.Waiting)));
            for (int i = 0; i < 5; i++) Put(b, 0, 1, 20);
            while (p.Hand.Count < 8) Give(p, Catalog["M001"]);
            var displaced = p.UnitAtSlot(0); displaced.Health = 2; var slots = p.Hand.ToDictionary(c => c.InstanceId, c => c.HandSlot);
            int supply = p.Supply;
            var simulation = BattleService.CreateSimulation(Catalog, b.GetObservation(0));
            var command = new MoveUnitCommand(0, incoming.InstanceId, 0);
            Yes(simulation.Execute(command)); Yes(b.Execute(command));
            Require(p.Board.Count == 5 && p.Hand.Count == 8 && p.UnitAtSlot(0) == incoming && p.HandCardAtSlot(6) == displaced.OriginalCard, "Full swap required spare capacity or lost exact slot.");
            Require(incoming.Health == 3 && incoming.ShieldStacks == 2 && incoming.PoisonTicks == 2 && incoming.BurnTicks == 1 && incoming.IsFrozen && incoming.IsSilenced && incoming.Attack == 3, "Swap reset unit state.");
            Require(incoming.PendingEnter && p.WaitingUnit(displaced.InstanceId) == displaced && displaced.Health == 2 && p.Supply == supply, "Swap changed cost, unit identity or enter timing.");
            Require(p.Hand.Where(c => c.InstanceId != displaced.InstanceId).All(c => c.HandSlot == slots[c.InstanceId]), "Swap shifted another waiting slot.");
            var copied = simulation.State.Players[0].UnitAtSlot(0);
            Require(copied.Health == incoming.Health && copied.ShieldStacks == 2 && copied.OriginalCard.PurchasePrice == 7 && simulation.State.Players[0].HandCardAtSlot(6).InstanceId == displaced.InstanceId, "AI simulation lost waiting state or provenance.");
        });
        test("Waiting: invalid drops, ready lock and enemy sources leave formation unchanged", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var own = Put(b, 0, 1, 30); var enemy = Put(b, 1, 1, 30);
            Give(p, Catalog["U001"]);
            while (p.Hand.Count < 8) Give(p, Catalog["M001"]);
            string before = string.Join(",", p.Hand.Select(c => c.InstanceId + ":" + c.HandSlot));
            foreach (var command in new IGameCommand[] {
                new MoveUnitCommand(0, own.InstanceId, 0, FormationZone.Waiting), new MoveUnitCommand(0, own.InstanceId, 8, FormationZone.Waiting),
                new MoveUnitCommand(0, own.InstanceId, -1), new MoveUnitCommand(0, own.InstanceId, 1, (FormationZone)99),
                new MoveUnitCommand(0, enemy.InstanceId, 3), new MoveUnitCommand(0, p.Hand.First(c => c.Definition is TacticDefinition).InstanceId, 3) })
                Require(!b.Execute(command).IsValid, "Invalid drop accepted.");
            Require(p.UnitAtSlot(0) == own && string.Join(",", p.Hand.Select(c => c.InstanceId + ":" + c.HandSlot)) == before, "Invalid drop mutated formation.");
            Yes(b.Execute(new EndTurnCommand(0)));
            Require(!b.Execute(new MoveUnitCommand(0, own.InstanceId, 4)).IsValid && !b.Execute(new SellUnitCommand(0, own.InstanceId)).IsValid &&
                !b.Execute(new SellUnitCommand(0, p.Hand[0].InstanceId)).IsValid, "Ready side could change its preparation.");
        });
        test("Waiting: board movement never re-enters but returning from waiting enters once at next opening", () =>
        {
            var b = Fresh(); var card = Deploy(b, 0, Hero("waiting-enter", new EffectSpec("enter", "draw", "own_deck", 1)));
            var p = b.State.Players[0]; var unit = p.Board.Single(); ReadyBoth(b); Require(p.Hand.Count == 1, "Initial enter missing."); Drain(b);
            Yes(b.Execute(new MoveUnitCommand(0, card.InstanceId, 4))); ReadyBoth(b);
            Require(p.Hand.Count == 1, "Board move reran enter."); Drain(b);
            unit.Health = 7; unit.PoisonTicks = 2; int empty = Enumerable.Range(0, 8).First(i => p.HandCardAtSlot(i) == null);
            Yes(b.Execute(new MoveUnitCommand(0, card.InstanceId, empty, FormationZone.Waiting)));
            Require(p.WaitingUnit(card.InstanceId) == unit && unit.Health == 7 && unit.PoisonTicks == 2, "Benching reset state.");
            Yes(b.Execute(new MoveUnitCommand(0, card.InstanceId, 2))); Require(p.Hand.Count == 1 && unit.Health == 7, "Reentry fired early or healed.");
            ReadyBoth(b); Require(p.Hand.Count == 2 && !unit.PendingEnter, "Reentry did not fire once at opening.");
        });
    }

    private static void AnytimeShop(Action<string, Action> test)
    {
        test("Shop anytime: both sides can buy and Roll off-turn in every live phase, including after Ready", () =>
        {
            foreach (int id in new[] { 0, 1 })
            foreach (var scenario in new[] {
                (Phase: BattlePhase.Preparation, Ready: false), (Phase: BattlePhase.Preparation, Ready: true),
                (Phase: BattlePhase.OpeningSkills, Ready: true), (Phase: BattlePhase.Combat, Ready: true), (Phase: BattlePhase.RoundEnd, Ready: true) })
            {
                var b = Fresh(); var p = b.State.Players[id]; Put(b, 0, 1, 30); Put(b, 1, 1, 30);
                b.State.Phase = scenario.Phase; b.State.CurrentPlayerId = 1 - id;
                b.State.ActiveUnitId = b.State.Players[1 - id].Board[0].InstanceId;
                p.IsReady = scenario.Ready; p.Supply = 20;
                string actor = b.State.ActiveUnitId; int round = b.State.RoundNumber;
                var offer = p.Shop[0]; int cost = offer.Cost;
                Require(b.GetLegalActions(id).Any(c => c is BuyCardCommand) && b.GetLegalActions(id).Any(c => c is RollShopCommand), "Shop actions hidden in a live phase.");
                var simulation = BattleService.CreateSimulation(Catalog, b.GetObservation(id));
                Yes(simulation.Execute(new BuyCardCommand(id, 0)));
                Yes(b.Execute(new BuyCardCommand(id, 0)));
                Require(p.Hand.Contains(offer) && p.Shop[0] == null && p.Supply == 20 - cost && offer.PurchasePrice == cost, "Purchase price or zones changed.");
                Require(offer.UsableFromRound == (scenario.Phase == BattlePhase.Preparation && !scenario.Ready ? 0 : round + 1), "Purchase availability label is incorrect.");
                Require(simulation.State.Players[id].Supply == p.Supply && simulation.State.Players[id].Hand.Single().UsableFromRound == offer.UsableFromRound, "AI simulation uses different purchase rules.");
                var enemyOffers = b.State.Players[1 - id].Shop.ToArray();
                Yes(b.Execute(new ToggleShopLockCommand(id))); Require(p.IsShopLocked, "Lock unavailable after Ready/during combat.");
                Yes(b.Execute(new RollShopCommand(id)));
                Require(!p.IsShopLocked && p.Supply == 19 - cost && b.State.Players[1 - id].Shop.SequenceEqual(enemyOffers), "Roll cost, unlock or opponent offers changed.");
                Require(b.State.Phase == scenario.Phase && b.State.RoundNumber == round && b.State.CurrentPlayerId == 1 - id &&
                    b.State.ActiveUnitId == actor && b.State.Players.All(x => x.Board.All(u => !u.HasActed && u.Health == 30)), "Shopping consumed or changed combat/preparation actions.");
                while (p.Hand.Count < GameRules.HandLimit) Give(p, Catalog["U001"]);
                var before = p.Shop.ToArray(); int balance = p.Supply, stock = b.State.ReserveCount;
                Require(!b.Execute(new BuyCardCommand(id, 0)).IsValid && p.Supply == balance && p.Shop.SequenceEqual(before) && b.State.ReserveCount == stock, "Full-hand purchase was not atomic.");
                p.Supply = 0; p.IsShopLocked = true;
                Require(!b.Execute(new RollShopCommand(id)).IsValid && p.Supply == 0 && p.IsShopLocked && p.Shop.SequenceEqual(before) && b.State.ReserveCount == stock, "Unaffordable Roll changed state.");
                b.State.Result = BattleResult.Draw; b.State.Phase = BattlePhase.Ended;
                Require(!b.Execute(new BuyCardCommand(id, 0)).IsValid && !b.Execute(new RollShopCommand(id)).IsValid &&
                    !b.Execute(new ToggleShopLockCommand(id)).IsValid, "Ended battle allowed shopping.");
            }
        });
        test("Shop lock: both locks and purchased holes expire only when the next round begins", () =>
        {
            var b = Fresh(); Put(b, 0, 1, 30); Put(b, 1, 1, 30);
            foreach (int id in new[] { 0, 1 }) { b.State.Players[id].Supply = 20; Yes(b.Execute(new ToggleShopLockCommand(id))); }
            ReadyBoth(b);
            Require(b.State.Players.All(p => p.IsShopLocked), "Lock expired when combat started.");
            var card = b.State.Players[0].Shop[0]; Yes(b.Execute(new BuyCardCommand(0, 0)));
            Require(b.State.Players[0].IsShopLocked && b.State.Players[0].Shop[0] == null, "Purchase changed current-round lock or refilled its hole.");
            Require(!b.Execute(new PlayCardCommand(0, card.InstanceId)).IsValid, "Combat purchase could deploy immediately.");
            Drain(b);
            Require(b.State.RoundNumber == 2 && b.State.Players.All(p => !p.IsShopLocked && p.Shop.All(c => c != null)), "New round retained a lock or an old hole.");
            Require(b.State.Players[0].Hand.Contains(card) && card.UsableFromRound == 0, "Bought card was lost or not unlocked in next preparation.");
        });
    }

    private static BattleService Fresh()
    { var battle = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: 329)); battle.State.FirstPlayerId = 0; return battle; }
    private static UnitDefinition Hero(string id, params EffectSpec[] effects) => new UnitDefinition(id, id, id, "", Faction.Neutral, Rarity.Common, 1, 1, 30, effects: effects);
    private static CardInstance Give(PlayerState p, CardDefinition definition)
    { var card = new CardInstance("round:" + (++sequence), definition); p.AddToHand(card); return card; }
    private static CardInstance Deploy(BattleService b, int id, CardDefinition definition)
    { var card = Give(b.State.Players[id], definition); Yes(b.Execute(new PlayCardCommand(id, card.InstanceId))); return card; }
    private static UnitInstance Put(BattleService b, int id, int attack, int health)
    {
        var unit = new UnitInstance(new CardInstance("round:" + (++sequence), new UnitDefinition("fixture", "", "Fixture", "", Faction.Neutral, Rarity.Common, 1, attack, health)));
        b.State.Players[id].PlaceUnit(unit); return unit;
    }
    private static void ReadyBoth(BattleService b) { Yes(b.Execute(new EndTurnCommand(0))); Yes(b.Execute(new EndTurnCommand(1))); }
    private static void Drain(BattleService b)
    {
        for (int i = 0; i < 12 && b.State.Phase == BattlePhase.Combat; i++) Yes(b.Execute(b.GetLegalActions(b.State.CurrentPlayerId).First(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal)));
        Require(b.State.Phase != BattlePhase.Combat, "Round failed to finish.");
    }
    private static void Yes(ValidationResult r) => Require(r.IsValid, r.Message);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
