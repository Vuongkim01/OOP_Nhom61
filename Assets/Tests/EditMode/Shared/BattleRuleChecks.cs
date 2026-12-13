using System;
using System.Collections.Generic;
using System.Linq;
using TamQuoc.Core;

/// <summary>Independent domain regressions; fixtures use internal state access only in this test assembly.</summary>
internal static class BattleRuleChecks
{
    private static readonly CardCatalog Catalog = CardCatalog.CreateDefault();
    private static int _instance;

    public static void Run(Action<string, Action> test)
    {
        ShopOddsChecks(test);
        test("Battle: playing purchased cards is free and the five-unit capacity is atomic", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var expensive = PutInShop(own, 0, "U003");
            own.Supply = expensive.Definition.Cost;
            Yes(battle.Execute(new BuyCardCommand(0, 0)));
            Eq(own.Supply, 0, "Purchase did not debit the card price.");
            Yes(battle.Execute(new PlayCardCommand(0, expensive.InstanceId)));
            Eq(own.Supply, 0, "Deploying a bought card charged again.");
            Eq(own.Board.Count, 1, "Unit not placed.");
            while (own.Board.Count < 5) Board(own, "U001");
            var extra = Hand(own, "U001");
            int before = own.Hand.Count;
            No(battle.Execute(new PlayCardCommand(0, extra.InstanceId)), "Sixth unit accepted.");
            Eq(own.Hand.Count, before, "Full-board command consumed card.");
            Eq(own.Supply, 0, "Full-board command consumed supply.");
        });

        test("Battle: ordinary and rush units act in locked order once per round", () =>
        {
            var battle = Fresh(); var own = battle.State.Players[0];
            var ordinary = Hand(own, "U001"); Yes(battle.Execute(new PlayCardCommand(0, ordinary.InstanceId)));
            var rush = Hand(own, "H012"); Yes(battle.Execute(new PlayCardCommand(0, rush.InstanceId)));
            var defender = Tank(battle.State.Players[1], 0, 20);
            No(battle.Execute(new AttackCommand(0, ordinary.InstanceId, defender.InstanceId)), "Attacked in preparation.");
            Begin(battle);
            Yes(battle.Execute(new AttackCommand(0, ordinary.InstanceId, defender.InstanceId)));
            No(battle.Execute(new AttackCommand(0, ordinary.InstanceId, defender.InstanceId)), "Unit attacked twice.");
            Yes(battle.Execute(new AttackCommand(0, rush.InstanceId, defender.InstanceId)));
        });

        test("Battle: guard blocks ordinary attacks, not targeted tactics", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var attacker = Board(own, "U013");
            var guard = Board(enemy, "H013");
            var other = Tank(enemy, 2, 5);
            No(battle.Execute(new AttackCommand(0, attacker.InstanceId, "fortress:1")), "Guard did not protect fortress.");
            No(battle.Execute(new AttackCommand(0, attacker.InstanceId, other.InstanceId)), "Guard did not protect other unit.");
            var fire = Hand(own, "M001");
            Yes(battle.Execute(new PlayCardCommand(0, fire.InstanceId, other.InstanceId)));
            Eq(other.Health, 2, "Guard blocked a tactic.");
            Begin(battle);
            No(battle.Execute(new AttackCommand(0, attacker.InstanceId, other.InstanceId)), "Guard did not protect other unit in combat.");
            Yes(battle.Execute(new AttackCommand(0, attacker.InstanceId, guard.InstanceId)));
        });

        test("Battle: normal attacks damage only their target", () =>
        {
            var battle = Fresh();
            var attacker = Tank(battle.State.Players[0], 2, 2); var defender = Tank(battle.State.Players[1], 2, 2);
            Begin(battle); Yes(battle.Execute(new AttackCommand(0, attacker.InstanceId, defender.InstanceId)));
            Eq(attacker.Health, 2, "Normal attack retaliated.");
            Eq(battle.State.Players[1].Board.Count, 0, "Defender survived lethal damage.");
        });

        test("Battle: either side can attack the fortress only after defeating the last defender", () =>
        {
            foreach (int playerId in new[] { 0, 1 })
            {
                var battle = Fresh();
                battle.State.CurrentPlayerId = playerId;
                var own = battle.State.Players[playerId];
                var enemy = battle.State.Players[1 - playerId];
                var firstAttacker = Tank(own, 5, 4);
                var secondAttacker = Tank(own, 5, 4);
                var siegeAttacker = Tank(own, 5, 4);
                var firstDefender = Tank(enemy, 0, 1);
                var lastDefender = Tank(enemy, 0, 1);
                string fortressId = "fortress:" + enemy.Id;
                var attackFortress = new AttackCommand(playerId, siegeAttacker.InstanceId, fortressId);

                battle.State.FirstPlayerId = playerId; Begin(battle);
                No(battle.Execute(attackFortress), "Fortress accepted an attack with ordinary defenders.");
                Check(!siegeAttacker.HasActed, "Rejected attack consumed an action.");
                Eq(enemy.FortressHealth, 30, "Rejected attack damaged the fortress.");
                Check(!battle.GetLegalActions(playerId).Any(c => c.TargetId == fortressId), "Defended fortress appeared in legal actions.");

                Yes(battle.Execute(new AttackCommand(playerId, firstAttacker.InstanceId, firstDefender.InstanceId)));
                No(battle.Execute(attackFortress), "Fortress accepted an attack with one defender left.");
                Yes(battle.Execute(new AttackCommand(playerId, secondAttacker.InstanceId, lastDefender.InstanceId)));
                Check(battle.GetLegalActions(playerId).Any(c => c.SourceId == siegeAttacker.InstanceId && c.TargetId == fortressId), "Undefended fortress was missing from legal actions.");
                Yes(battle.Execute(attackFortress));
                Eq(enemy.FortressHealth, 25, "Attack failed to damage the undefended fortress.");
                Eq(siegeAttacker.Health, 4, "Fortress incorrectly retaliated.");
            }
        });

        test("Battle: Loạn Tiễn damages the fortress after it clears the last defender", () =>
        {
            var battle = Fresh();
            var enemy = battle.State.Players[1];
            var firstDefender = Tank(enemy, 0, 2);
            var lastDefender = Tank(enemy, 0, 2);

            Cast(battle, 0, "M013", firstDefender.InstanceId);
            Eq(enemy.Board.Count, 1, "Loạn Tiễn failed to defeat the first defender.");
            Eq(enemy.FortressHealth, 30, "Loạn Tiễn damaged the fortress while another defender was alive.");

            Cast(battle, 0, "M013", lastDefender.InstanceId);
            Eq(enemy.Board.Count, 0, "Loạn Tiễn failed to defeat the last defender.");
            Eq(enemy.FortressHealth, 29, "Loạn Tiễn missed the fortress after clearing the last defender.");
        });

        test("Battle: healer uses buffed attack, cannot self-heal or attack", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var healer = Board(own, "H093");
            var patient = Tank(own, 3, 6);
            patient.Health = 1;
            No(battle.Execute(new HealCommand(0, healer.InstanceId, healer.InstanceId)), "Healer healed itself.");
            No(battle.Execute(new AttackCommand(0, healer.InstanceId, "fortress:1")), "Healer attacked fortress.");
            var buff = Hand(own, "M003");
            Yes(battle.Execute(new PlayCardCommand(0, buff.InstanceId, healer.InstanceId)));
            Begin(battle);
            Yes(battle.Execute(new HealCommand(0, healer.InstanceId, patient.InstanceId)));
            Eq(patient.Health, 5, "Healing ignored current buffed attack.");
            No(battle.Execute(new HealCommand(0, healer.InstanceId, patient.InstanceId)), "Healer acted twice.");
        });

        test("Battle: ordinary shields do not stack, legendary hero shields cap at two", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var target = Board(own, "U015");
            target.Health = 1;
            Cast(battle, 0, "M008", target.InstanceId);
            Eq(target.ShieldStacks, 1, "Normal shield missing.");
            Play(battle, 0, "H035");
            Eq(target.ShieldStacks, 1, "Ordinary hero shield stacked.");
            Play(battle, 0, "H002");
            Eq(target.ShieldStacks, 1, "Enter fired during preparation.");
            Play(battle, 0, "H004");
            Begin(battle);
            Eq(target.ShieldStacks, 2, "Legendary shield stacking or cap failed.");
            Drain(battle);
            battle.State.CurrentPlayerId = 1;
            Cast(battle, 1, "M007", target.InstanceId);
            Eq(target.ShieldStacks, 0, "Silence did not remove all shield layers.");
        });

        test("Battle: each positive hit consumes one shield before health", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var target = Tank(own, 1, 20);
            target.ShieldStacks = 2;
            battle.State.CurrentPlayerId = 1;
            Cast(battle, 1, "M001", target.InstanceId);
            Eq(target.ShieldStacks, 1, "First hit consumed wrong shield count.");
            Eq(target.Health, 20, "First shield failed to absorb.");
            Cast(battle, 1, "M001", target.InstanceId);
            Eq(target.ShieldStacks, 0, "Second hit did not remove second shield.");
            Eq(target.Health, 20, "Second shield failed to absorb.");
            Cast(battle, 1, "M001", target.InstanceId);
            Eq(target.Health, 17, "Unshielded hit failed.");
        });

        test("Battle: poison refreshes and coexists with two independent burn ticks", () =>
        {
            var battle = Fresh(); var target = Tank(battle.State.Players[1], 0, 40);
            Play(battle, 0, "H078"); Play(battle, 0, "H083"); Play(battle, 0, "H053");
            Eq(target.PoisonTicks, 0, "Enter fired in preparation."); Begin(battle);
            Eq(target.PoisonTicks, 2, "Poison stacked instead of refreshing."); Eq(target.BurnTicks, 2, "Burn missing.");
            Eq(target.Health, 38, "Enter damage mismatch.");
            Drain(battle); int health = target.Health;
            foreach (var unit in battle.State.Players[0].Board) unit.Modifiers.Add(new TimedModifier { Kind = "attack", Amount = -100, ExpiresTurn = int.MaxValue });
            Begin(battle); Drain(battle); Eq(target.Health, health - 2, "Independent status tick pair failed.");
            Eq(target.PoisonTicks, 0, "Poison lasted too long."); Eq(target.BurnTicks, 0, "Burn lasted too long.");
        });

        test("Battle: cleanse removes bad statuses while silence remains", () =>
        {
            var battle = Fresh();
            var target = Tank(battle.State.Players[0], 3, 20);
            battle.State.CurrentPlayerId = 1;
            target.PoisonTicks = 2;
            Cast(battle, 1, "M006", target.InstanceId);
            Cast(battle, 1, "M007", target.InstanceId);
            Check(target.PoisonTicks == 2 && target.IsFrozen && target.IsSilenced, "Status fixture failed.");
            battle.State.CurrentPlayerId = 0;
            Cast(battle, 0, "M015", target.InstanceId);
            Check(target.PoisonTicks == 0 && target.BurnTicks == 0 && !target.IsFrozen, "Cleanse missed bad status.");
            Check(target.IsSilenced, "Cleanse incorrectly removed silence.");
        });

        test("Battle: traps and tactics pay only at purchase, honor hidden capacity and reveal delay", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var enemyUnit = Tank(battle.State.Players[1], 1, 20);
            var tactic = PutInShop(own, 0, "M001");
            var trap = PutInShop(own, 1, "B001");
            own.Supply = tactic.Definition.Cost + trap.Definition.Cost;
            Yes(battle.Execute(new BuyCardCommand(0, 0)));
            Yes(battle.Execute(new BuyCardCommand(0, 1)));
            Eq(own.Supply, 0, "Hidden cards did not cost their prices at purchase.");
            var extra = Hand(own, "B002");
            Yes(battle.Execute(new SetHiddenCardCommand(0, tactic.InstanceId)));
            Eq(own.Supply, 0, "Setting tactic charged supply.");
            No(battle.Execute(new RevealTacticCommand(0, tactic.InstanceId, enemyUnit.InstanceId)), "Tactic revealed immediately.");
            Yes(battle.Execute(new SetHiddenCardCommand(0, trap.InstanceId)));
            Eq(own.Supply, 0, "Trap charged again when set.");
            Check(!own.Hidden.Last().Armed, "Trap armed before owner turn ended.");
            No(battle.Execute(new SetHiddenCardCommand(0, extra.InstanceId)), "Third shared hidden slot accepted.");
            End(battle, 0);
            Check(own.Hidden.Last().Armed, "Trap did not arm after owner ended turn.");
            End(battle, 1); Drain(battle);
            var supply = own.Supply;
            Yes(battle.Execute(new RevealTacticCommand(0, tactic.InstanceId, enemyUnit.InstanceId)));
            Eq(own.Supply, supply, "Revealing tactic charged again.");
            Check(!own.Hidden.Any(h => h.Card == tactic) && own.Discard.Contains(tactic), "Revealed tactic stayed hidden.");
        });

        test("Battle: only oldest eligible trap resolves per root attack", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var defender = Tank(own, 3, 6);
            var attacker = Tank(enemy, 1, 20);
            var oldest = Hand(own, "B009");
            var newest = Hand(own, "B006");
            Yes(battle.Execute(new SetHiddenCardCommand(0, oldest.InstanceId)));
            Yes(battle.Execute(new SetHiddenCardCommand(0, newest.InstanceId)));
            battle.State.FirstPlayerId = 1; Begin(battle);
            Yes(battle.Execute(new AttackCommand(1, attacker.InstanceId, defender.InstanceId)));
            Eq(own.Hidden.Count, 1, "More than one trap resolved for one action.");
            Check(own.Hidden[0].Card.Definition.Id == "B006", "Oldest eligible trap order wrong.");
            Eq(defender.ShieldStacks, 0, "Second trap effect incorrectly ran.");
            Eq(defender.Health, 5, "Combat after first trap mismatch.");
            Eq(attacker.Health, 19, "Trap damage mismatch or normal retaliation still applied.");
        });

        test("Battle: Trận Kỳ cancels a unit attack and grants temporary Guard", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var targeted = Tank(own, 1, 4);
            var healthiest = Tank(own, 1, 8);
            var attacker = Tank(enemy, 5, 10);
            var trap = Hand(own, "B016");

            Yes(battle.Execute(new SetHiddenCardCommand(0, trap.InstanceId)));
            battle.State.FirstPlayerId = 1; Begin(battle);
            Yes(battle.Execute(new AttackCommand(1, attacker.InstanceId, targeted.InstanceId)));

            Eq(targeted.Health, 4, "Trận Kỳ failed to cancel the attack.");
            Eq(attacker.Health, 10, "Canceled combat dealt retaliation damage.");
            Check(own.Hidden.Count == 0 && own.Discard.Contains(trap), "Triggered Trận Kỳ stayed hidden.");
            Check(healthiest.HasGuard && !targeted.HasGuard, "Trận Kỳ granted Guard to the wrong unit.");
            Drain(battle);
            Check(!healthiest.HasGuard, "Trận Kỳ Guard persisted into the owner's turn.");
        });

        test("Battle: selling free units repeatedly gives no refund and no death effect", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var deathDraw = Board(own, "H031");
            var other = Board(own, "U001");
            var reserveCount = battle.State.ReserveCount;
            var handCount = own.Hand.Count;
            Yes(battle.Execute(new SellUnitCommand(0, deathDraw.InstanceId)));
            Eq(battle.State.ReserveCount, reserveCount, "Recall triggered death draw.");
            Eq(own.Hand.Count, handCount, "Recall returned card to hand.");
            Eq(own.Supply, 10, "Recall changed supply.");
            Check(own.Discard.Any(c => c.InstanceId == deathDraw.InstanceId), "Recall did not discard original card.");
            Yes(battle.Execute(new SellUnitCommand(0, other.InstanceId)));
        });

        test("Battle: effect draws use the shared reserve for free and discard overflow", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            battle.State.MutableReserve.Clear();
            battle.State.MutableReserve.Add(new CardInstance(Id(), Catalog["U001"]));
            battle.State.MutableReserve.Add(new CardInstance(Id(), Catalog["U004"]));
            var draw = Hand(own, "M004");
            own.Supply = 0;
            while (own.Hand.Count < 8) Hand(own, "U001");
            var discarded = own.Discard.Count;
            var oldShops = battle.State.Players.SelectMany(p => p.Shop).ToArray();
            Yes(battle.Execute(new PlayCardCommand(0, draw.InstanceId)));
            Eq(own.Hand.Count, 8, "Hand exceeded cap or draw failed.");
            Eq(battle.State.ReserveCount, 0, "Overflow card remained in the reserve.");
            Eq(own.Discard.Count, discarded + 2, "Tactic plus overflow should enter discard.");
            Eq(own.Supply, 0, "An explicit draw cost supply.");
            Check(battle.State.Players.SelectMany(p => p.Shop).SequenceEqual(oldShops), "Effect draw consumed a reserved shop offer.");
        });

        test("Battle: fatigue escalates per player on every failed draw", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            battle.State.MutableReserve.Clear();
            Cast(battle, 0, "M004");
            Eq(own.Fatigue, 2, "Failed draw counter wrong.");
            Eq(own.FortressHealth, 27, "First fatigue draws should deal 1+2.");
            Cast(battle, 0, "M004");
            Eq(own.Fatigue, 4, "Fatigue counter reset.");
            Eq(own.FortressHealth, 20, "Next fatigue draws should deal 3+4.");
            Eq(battle.State.Players[1].Fatigue, 0, "Fatigue leaked to opponent.");
        });

        test("Battle: effect draws and scout leave closed cards in stock without fatigue", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            battle.State.MutableReserve.Clear();
            var closed = new CardInstance(Id(), Catalog["H001"]);
            battle.State.MutableReserve.Add(closed);
            var scout = Hand(own, "M016");
            No(battle.Execute(new PlayCardCommand(0, scout.InstanceId)), "Scout used stock with no open rarity.");
            Check(own.Hand.Single() == scout && battle.GetScoutCards(0).Count == 0, "Rejected scout changed the hand or preview.");

            var open = new CardInstance(Id(), Catalog["U001"]);
            battle.State.MutableReserve.Add(open);
            Yes(battle.Execute(new PlayCardCommand(0, scout.InstanceId)));
            Check(battle.GetScoutCards(0).Single().InstanceId == open.InstanceId, "Scout preview included a closed card.");
            Yes(battle.ConfirmScout(0));
            Cast(battle, 0, "M004");
            Check(own.Hand.Single() == open && battle.State.MutableReserve.Single() == closed, "Effect draw bypassed the rarity lock.");
            Check(own.Fatigue == 0 && own.FortressHealth == 30, "Missing an open rarity caused fatigue in a nonempty reserve.");
        });

        test("Battle: a fresh match has one shared 636-copy reserve and two shop rows, with empty hands", () =>
        {
            var battle = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: 309));
            Eq(battle.State.RoundNumber, 1, "Opening should begin in round one.");
            Check(battle.State.Phase == BattlePhase.Preparation && battle.State.CurrentPlayerId == battle.State.FirstPlayerId, "Preparation must start with the round's first side.");
            foreach (var player in battle.State.Players)
            {
                Eq(player.Shop.Count, 5, "The shop should have five slots.");
                Check(player.Shop.All(c => c != null && (c.Definition.Rarity == Rarity.Soldier || c.Definition.Rarity == Rarity.Common)),
                    "Opening shop is incomplete or contains a closed rarity.");
                Check(player.Shop.All(c => c.Definition.Rarity != Rarity.Soldier || c.Definition.Type == CardType.Unit),
                    "A Soldier appeared outside the unit group.");
                Eq(player.Hand.Count, 0, "Opening shop is separate from hand.");
                Check(!player.IsShopLocked, "A new shop starts unlocked.");
            }
            Eq(battle.State.ReserveCount, 626, "Ten shop offers must be reserved from the common stock.");
            var allCards = battle.State.MutableReserve.Concat(battle.State.Players.SelectMany(p => p.Shop)).ToArray();
            Eq(allCards.Select(c => c.InstanceId).Distinct().Count(), 636, "A physical copy must occupy at most one zone.");
            var byId = allCards.GroupBy(c => c.Definition.Id).ToDictionary(g => g.Key, g => g.Count());
            Eq(byId.Count, 177, "Catalog does not have all 177 card codes.");
            var counts = new[] { 4, 4, 3, 2, 5 };
            foreach (var card in Catalog.Cards)
                Eq(byId[card.Id], counts[(int)card.Rarity], "Incorrect copies of " + card.Id + ".");

            battle.State.MutableReserve.Clear();
            var fresh = new BattleService(Catalog, new BattleSetup(Difficulty.Normal));
            Eq(fresh.State.ReserveCount, 626, "A new match did not restore its stock.");
        });

        test("Battle: two sides cannot buy or recycle more than the two shared copies of Quan Vũ", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var copies = battle.State.MutableReserve.Where(c => c.Definition.Id == "H005").ToArray();
            Eq(copies.Length, 2, "Wrong number of Quan Vũ copies.");
            ResetShops(battle);
            battle.State.MutableReserve.Clear();
            own.MutableShop[0] = copies[0];
            enemy.MutableShop[0] = copies[1];
            int cost = copies[0].Definition.Cost;

            Check(battle.GetLegalActions(1).Any(c => c is BuyCardCommand), "Both sides must prepare.");
            Yes(battle.Execute(new BuyCardCommand(0, 0)));
            Eq(own.Supply, 10 - cost, "Player paid the wrong price.");
            Check(own.Hand.Single() == copies[0] && enemy.Shop[0] == copies[1], "Purchase affected the wrong reserved copy.");
            No(battle.Execute(new BuyCardCommand(0, 0)), "The same slot was purchased twice.");
            Yes(battle.Execute(new PlayCardCommand(0, copies[0].InstanceId)));
            Yes(battle.Execute(new SellUnitCommand(0, copies[0].InstanceId)));

            End(battle, 0);
            Yes(battle.Execute(new BuyCardCommand(1, 0)));
            Eq(enemy.Supply, 10 - cost, "AI paid the wrong price.");
            Check(enemy.Hand.Single() == copies[1], "AI bought the wrong physical copy.");
            End(battle, 1);
            Eq(battle.State.ReserveCount, 0, "Purchased, played, and discarded cards returned to stock.");
            Check(battle.State.Players.All(p => p.Shop.All(c => c == null) && p.Fatigue == 0), "Empty stock should leave empty shop slots without fatigue.");
            Check(own.Discard.Contains(copies[0]) && enemy.Hand.Contains(copies[1]), "Confirmed purchases moved out of their proper zones.");
        });

        test("Battle: failed purchases are atomic and each valid purchase leaves its slot empty", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var offered = PutInShop(own, 2, "U003");
            int price = offered.Definition.Cost;
            int stock = battle.State.ReserveCount;
            var shop = own.Shop.ToArray();
            own.Supply = price - 1;
            No(battle.Execute(new BuyCardCommand(0, 2)), "Purchase was allowed without enough supply.");
            Check(own.Supply == price - 1 && own.Hand.Count == 0 && own.Shop.SequenceEqual(shop), "Insufficient supply mutated the market.");

            own.Supply = price;
            for (int i = 0; i < 8; i++) Hand(own, "U001");
            No(battle.Execute(new BuyCardCommand(0, 2)), "Purchase was allowed with a full hand.");
            No(battle.Execute(new BuyCardCommand(0, -1)), "Negative slot index was accepted.");
            No(battle.Execute(new BuyCardCommand(0, 5)), "Index beyond the final slot was accepted.");
            Check(own.Supply == price && own.Hand.Count == 8 && own.Shop.SequenceEqual(shop) && battle.State.ReserveCount == stock,
                "Failed purchase mutated the hand, shop, reserve or supply.");

            own.MutableHand.RemoveAt(0);
            Yes(battle.Execute(new BuyCardCommand(0, 2)));
            Check(own.Supply == 0 && own.Hand.Count == 8 && own.Hand.Contains(offered), "Successful purchase did not take the exact reserved copy.");
            shop[2] = null;
            Check(own.Shop.SequenceEqual(shop) && battle.State.ReserveCount == stock, "Bought slot was refilled immediately or stock was decremented twice.");
        });

        test("Battle: paid Roll is repeatable, unlocks only the active shop, and is atomic when rejected", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var bought = own.Shop[2];
            int fee = GameRules.ShopRollCost;
            Eq(fee, 1, "Wrong Roll fee.");
            Yes(battle.Execute(new BuyCardCommand(0, 2)));
            Yes(battle.Execute(new ToggleShopLockCommand(0)));
            enemy.IsShopLocked = true;
            var oldOwn = own.Shop.ToArray();
            var oldEnemy = enemy.Shop.ToArray();
            var oldReserve = battle.State.MutableReserve.ToArray();
            own.Supply = fee - 1;

            enemy.IsReady = true;
            No(battle.Execute(new RollShopCommand(0)), "A Roll without enough supply was allowed.");
            Check(!battle.GetLegalActions(0).Any(c => c.Kind == CommandKind.RollShop), "Unaffordable Roll appeared in legal actions.");
            Check(own.Supply == fee - 1 && enemy.Supply == 10 && own.IsShopLocked && enemy.IsShopLocked &&
                own.Shop.SequenceEqual(oldOwn) && enemy.Shop.SequenceEqual(oldEnemy) && battle.State.MutableReserve.SequenceEqual(oldReserve),
                "Rejected Roll changed supply, either row, either lock, or the shared reserve.");

            own.Supply = 2 * fee;
            var copies = oldReserve.Concat(oldOwn.Where(c => c != null)).ToArray();
            for (int repeat = 1; repeat <= 2; repeat++)
            {
                Check(battle.GetLegalActions(0).Any(c => c.Kind == CommandKind.RollShop), "Affordable Roll was not offered as a legal action.");
                Yes(battle.Execute(new RollShopCommand(0)));
                Eq(own.Supply, (2 - repeat) * fee, "Roll did not deduct exactly one supply.");
                Check(!own.IsShopLocked && enemy.IsShopLocked && enemy.Shop.SequenceEqual(oldEnemy), "Roll changed the opponent or did not clear the acting lock.");
                Check(own.Shop.Count == 5 && own.Shop.All(c => c != null) && own.Hand.Single() == bought, "Roll did not refill five slots or changed the hand.");
                Check(new HashSet<CardInstance>(copies).SetEquals(battle.State.MutableReserve.Concat(own.Shop)) &&
                    battle.State.ReserveCount + own.Shop.Count == copies.Length, "Roll gained or lost a copy or recycled the bought card.");
                Eq(battle.State.RoundNumber, 1, "Roll advanced the round.");
            }
            No(battle.Execute(new RollShopCommand(0)), "A third Roll was allowed after spending all supply.");
        });

        test("Battle: paid Roll can redeal a returned unit and never consumes an opposing reservation", () =>
        {
            var battle = Fresh();
            ResetShops(battle);
            battle.State.MutableReserve.Clear();
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var returned = PutInShop(own, 4, "U001");
            var reserved = PutInShop(enemy, 2, "M001");
            Yes(battle.Execute(new ToggleShopLockCommand(0)));
            Yes(battle.Execute(new RollShopCommand(0)));
            Check(!own.IsShopLocked && own.Shop[0] == returned && own.Shop.Skip(1).All(card => card == null),
                "Roll failed to return its existing unit before dealing a short row with no tactics or traps.");
            Check(!enemy.IsShopLocked && enemy.Shop[2] == reserved && battle.State.ReserveCount == 0,
                "Roll consumed an offer reserved by the opposing shop.");
            End(battle, 0);
            int enemySupply = enemy.Supply;
            Yes(battle.Execute(new RollShopCommand(1)));
            Check(enemy.Supply == enemySupply - GameRules.ShopRollCost && own.Shop[0] == returned &&
                enemy.Shop.Count(card => card != null) <= 1 && enemy.Shop.All(card => card == null || card == reserved),
                "The AI Roll did not respect its fee, the opponent's reservation, or the one-special limit with no units.");
        });

        test("Battle: lock preserves the current round only and expires before the next free refresh", () =>
        {
            var battle = Fresh();
            var own = battle.State.Players[0];
            own.Supply = 20;
            var bought = new[] { own.Shop[1], own.Shop[3] };
            Yes(battle.Execute(new BuyCardCommand(0, 1)));
            Yes(battle.Execute(new BuyCardCommand(0, 3)));
            var locked = own.Shop.ToArray();
            Yes(battle.Execute(new ToggleShopLockCommand(0)));
            Check(own.IsShopLocked && own.Shop.SequenceEqual(locked), "Lock immediately changed current offers.");
            End(battle, 0);
            End(battle, 1);
            Check(!own.IsShopLocked && own.Shop.All(c => c != null && !bought.Contains(c)), "Round-scoped lock prevented the new round refresh.");
            Check(own.Hand.SequenceEqual(bought), "Round turnover drew into the hand.");
        });

        test("Battle: both unlocked shops return their offers before either side is dealt", () =>
        {
            var battle = Fresh();
            ResetShops(battle);
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            var onlyCard = battle.State.MutableReserve.First(card => card.Definition.Rarity == Rarity.Soldier);
            battle.State.MutableReserve.Clear();
            own.MutableShop[4] = onlyCard;
            End(battle, 0);
            Check(own.Shop[4] == onlyCard && enemy.Shop.All(c => c == null), "The next actor refreshed a shop during the same round.");
            End(battle, 1);
            Check(enemy.Shop[0] == onlyCard && enemy.Shop.Skip(1).All(c => c == null) && own.Shop.All(c => c == null),
                "Round two's first deal did not have access to both rows' returned cards.");
            Eq(battle.State.ReserveCount, 0, "Reserved offer remained available in the reserve.");
        });

        test("Battle: both sides share each round and carry supply through 3→4, 6→7, 9→10", () =>
        {
            var battle = new BattleService(Catalog, new BattleSetup(Difficulty.Normal));
            var own = battle.State.Players[0];
            var enemy = battle.State.Players[1];
            Eq(own.Supply, 3, "Player must start with three supply.");
            Eq(enemy.Supply, 3, "AI must start with three supply.");
            Eq(battle.State.RoundNumber, 1, "First player turn is in round one.");
            End(battle, 0);
            Eq(battle.State.RoundNumber, 1, "First AI turn must share round one.");
            Eq(enemy.Supply, 3, "AI received an extra grant in round one.");
            own.Supply = 1;
            enemy.Supply = 0;
            End(battle, 1);
            Eq(battle.State.RoundNumber, 2, "Both turns must complete before changing round.");
            Eq(own.Supply, 3, "Round two did not add two to remaining player supply.");
            Eq(GameRules.GetRoundPhase(3).SupplyGrant, 2, "Round three must still grant two supply.");
            End(battle, 0);
            Eq(enemy.Supply, 2, "Round two did not add two to remaining AI supply.");

            var boundaries = new[]
            {
                (FinishedRound: 3, Grant: 4, PlayerRemainder: 2, AiRemainder: 19, PlayerTotal: 6, AiTotal: 20),
                (FinishedRound: 6, Grant: 6, PlayerRemainder: 1, AiRemainder: 2, PlayerTotal: 7, AiTotal: 8),
                (FinishedRound: 9, Grant: 8, PlayerRemainder: 13, AiRemainder: 0, PlayerTotal: 20, AiTotal: 8)
            };
            foreach (var boundary in boundaries)
            {
                while (battle.State.RoundNumber < boundary.FinishedRound) End(battle, battle.State.CurrentPlayerId);
                End(battle, 0);
                Eq(battle.State.RoundNumber, boundary.FinishedRound, "Round changed before the AI finished its turn.");
                own.Supply = boundary.PlayerRemainder;
                enemy.Supply = boundary.AiRemainder;
                End(battle, 1);
                int nextRound = boundary.FinishedRound + 1;
                Eq(battle.State.RoundNumber, nextRound, "Round did not advance after both turns.");
                Eq(GameRules.GetRoundPhase(nextRound).SupplyGrant, boundary.Grant, "Wrong phase grant at boundary.");
                Eq(own.Supply, boundary.PlayerTotal, "Player received wrong supply at round " + nextRound + ".");
                Eq(enemy.Supply, boundary.AiTotal, "Both sides must receive supply at preparation start.");
                Check(own.Hand.Count == 0 && enemy.Hand.Count == 0, "Round refresh drew into a hand.");
                var newShops = battle.State.Players.SelectMany(p => p.Shop).ToArray();
                End(battle, 0);
                Eq(battle.State.RoundNumber, nextRound, "AI did not share the new round.");
                Eq(enemy.Supply, boundary.AiTotal, "AI received wrong supply at round " + nextRound + ".");
                Check(battle.State.Players.SelectMany(p => p.Shop).SequenceEqual(newShops) && enemy.Hand.Count == 0,
                    "AI turn changed the already refreshed shops or drew a card.");
            }
        });

        test("Battle: free and paid shops apply five rarity weights to units and normalize specials", () =>
        {
            var rarities = new[] { Rarity.Soldier, Rarity.Common, Rarity.Rare, Rarity.Epic, Rarity.Legendary };
            var phases = new[]
            {
                (Round: 3, Weights: new[] { 75, 25, 0, 0, 0 }),
                (Round: 4, Weights: new[] { 55, 30, 15, 0, 0 }),
                (Round: 5, Weights: new[] { 45, 33, 20, 2, 0 }),
                (Round: 6, Weights: new[] { 30, 40, 25, 5, 0 }),
                (Round: 7, Weights: new[] { 16, 30, 43, 10, 1 }),
                (Round: 8, Weights: new[] { 15, 20, 32, 30, 3 }),
                (Round: 9, Weights: new[] { 10, 17, 25, 33, 15 }),
                (Round: 10, Weights: new[] { 5, 10, 20, 40, 25 }),
                (Round: 23, Weights: new[] { 5, 10, 20, 40, 25 })
            };
            const int trials = 512;
            foreach (var phase in phases)
            {
                foreach (bool paid in new[] { false, true })
                {
                    var units = new int[rarities.Length];
                    var specials = new int[rarities.Length];
                    for (int i = 0; i < trials; i++)
                    {
                        var row = OffersForRound(i * 173 + 13, phase.Round, paid: paid);
                        units[Array.IndexOf(rarities, row.First(c => c.Type == CardType.Unit).Rarity)]++;
                        var special = row.SingleOrDefault(c => c.Type == CardType.Tactic || c.Type == CardType.Trap);
                        if (special != null) specials[Array.IndexOf(rarities, special.Rarity)]++;
                    }
                    int totalSpecials = specials.Sum();
                    Check(totalSpecials > 0 && specials[0] == 0, "A special row had no samples or included a Soldier.");
                    for (int rarity = 0; rarity < rarities.Length; rarity++)
                    {
                        int weight = phase.Weights[rarity];
                        Eq(GameRules.GetShopPhase(phase.Round).GetDrawWeight(rarities[rarity]), weight, "Incorrect rarity table value.");
                        Check(weight == 0 ? units[rarity] == 0 : Math.Abs(units[rarity] / (double)trials - weight / 100.0) < .075,
                            "Unit frequency for " + rarities[rarity] + " at round " + phase.Round + " was " + units[rarity] + "/" + trials + ".");
                        if (rarity == 0) continue;
                        double expectedSpecialWeight = weight / (100.0 - phase.Weights[0]);
                        Check(weight == 0 ? specials[rarity] == 0 : Math.Abs(specials[rarity] / (double)totalSpecials - expectedSpecialWeight) < .10,
                            "Special frequency for " + rarities[rarity] + " at round " + phase.Round + " was " + specials[rarity] + "/" + totalSpecials + ".");
                    }
                }
            }
        });

        test("Battle: depleted rarities redistribute across the remaining open tiers only", () =>
        {
            const int trials = 512;
            foreach (bool paid in new[] { false, true })
            {
                int rare = 0;
                for (int i = 0; i < trials; i++)
                {
                    var row = OffersForRound(i * 173 + 13, 6, state =>
                    {
                        var eligible = state.MutableReserve.Where(c => c.Definition.Type == CardType.Unit &&
                            (c.Definition.Rarity == Rarity.Rare || c.Definition.Rarity == Rarity.Epic || c.Definition.Rarity == Rarity.Legendary))
                            .GroupBy(c => c.Definition.Rarity).Select(cards => cards.First()).ToArray();
                        state.MutableReserve.RemoveAll(c => !eligible.Contains(c));
                    }, paid, combined: !paid);
                    var offerings = row.Where(card => card != null).ToArray();
                    Eq(offerings.Length, 2, "A closed Legendary was dealt when open rarities ran out.");
                    if (offerings[0].Rarity == Rarity.Rare) rare++;
                }
                Check(Math.Abs(rare / (double)trials - 25.0 / 30.0) < .075,
                    "Missing Soldier and Common tiers changed the relative weight of Rare and Epic.");
            }
        });

        test("Battle: closed cards stay in the reserve through refresh and Roll until their tier opens", () =>
        {
            var battle = Fresh();
            ResetShops(battle);
            battle.State.MutableReserve.Clear();
            var closed = new[] { new CardInstance(Id(), Catalog["H001"]), new CardInstance(Id(), Catalog["M025"]) };
            battle.State.MutableReserve.AddRange(closed);
            End(battle, 0);
            End(battle, 1);
            Check(battle.State.Players.All(player => player.Shop.All(card => card == null)), "Free refresh dealt a closed rarity.");
            Yes(battle.Execute(new RollShopCommand(0)));
            Check(battle.State.Players[0].Shop.All(card => card == null) && battle.State.MutableReserve.SequenceEqual(closed),
                "Roll dealt a closed rarity or consumed it from the reserve.");
            battle.State.TurnNumber = 17;
            End(battle, 0);
            battle.State.CurrentPlayerId = 1;
            End(battle, 1);
            Eq(battle.State.RoundNumber, 10, "Late refresh did not cross into the Legendary phase.");
            Check(battle.State.Players.SelectMany(player => player.Shop).Contains(closed[0]),
                "Opening the Legendary tier did not make the stocked unit eligible.");
        });

        test("Battle: free and paid shops roll composition once per row and spread the special slot evenly", () =>
        {
            const int trials = 640;
            var slotCounts = new int[3, GameRules.ShopSize];
            int bothSpecial = 0;
            for (int seed = 0; seed < trials; seed++)
            {
                var battle = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed * 173 + 13));
                battle.State.TurnNumber = 3; End(battle, 0); End(battle, 1);
                int ownSlot = FindSpecialOffer(battle.State.Players[0].Shop, slotCounts, 0);
                int enemySlot = FindSpecialOffer(battle.State.Players[1].Shop, slotCounts, 1);
                if (ownSlot >= 0 && enemySlot >= 0) bothSpecial++;
                Yes(battle.Execute(new RollShopCommand(0)));
                FindSpecialOffer(battle.State.Players[0].Shop, slotCounts, 2);
            }
            for (int row = 0; row < slotCounts.GetLength(0); row++)
            {
                int specials = 0;
                for (int slot = 0; slot < GameRules.ShopSize; slot++)
                {
                    int count = slotCounts[row, slot];
                    specials += count;
                    Check(Math.Abs(count / (double)trials - .08) < .035, "Special offers were not distributed evenly across the five positions.");
                }
                Check(Math.Abs(specials / (double)trials - .40) < .06, "A row's special offer did not occur in approximately 40% of trials.");
            }
            Check(Math.Abs(bothSpecial / (double)trials - .16) < .05, "The two opening shops shared one composition roll.");
        });

        test("Battle: group shortages leave empty unit slots and each group samples individual copies", () =>
        {
            const int trials = 512;
            var copies = new Dictionary<string, int> { ["U001"] = 1, ["U002"] = 2, ["M001"] = 3, ["B009"] = 4 };
            var sampledCategories = copies.ToDictionary(c => c.Key, _ => 0);
            for (int i = 0; i < trials; i++)
            {
                var row = OffersForRound(i * 173 + 13, 3, state =>
                {
                    state.MutableReserve.Clear();
                    foreach (var pair in copies)
                        for (int copy = 0; copy < pair.Value; copy++)
                            state.MutableReserve.Add(new CardInstance(Id(), Catalog[pair.Key]));
                });
                var units = row.Where(c => c != null && c.Type == CardType.Unit).ToArray();
                Check(units.Length >= 1 && units.Length <= 3, "Scarce units were not shared between both refreshed shops.");
                sampledCategories[units[0].Id]++;
                var special = row.SingleOrDefault(c => c != null && c.Type != CardType.Unit);
                if (special != null) sampledCategories[special.Id]++;
            }
            Check(Math.Abs(sampledCategories["U001"] / (double)trials - 1d / 3) < .075,
                "Soldiers were not sampled uniformly per physical copy within the unit group.");
            int totalSpecials = sampledCategories["M001"] + sampledCategories["B009"];
            Check(totalSpecials > 0 && Math.Abs(sampledCategories["M001"] / (double)totalSpecials - 3d / 7) < .10,
                "Mưu kế and bẫy were not sampled uniformly per physical copy within the combined group.");
        });

        test("Battle: missing open specials fall back to Soldiers while missing open units stay empty", () =>
        {
            bool foundSpecial = false;
            bool foundUnitsOnly = false;
            for (int seed = 0; seed < 40; seed++)
            {
                var row = OffersForRound(seed, 3, state =>
                {
                    state.MutableReserve.Clear();
                    state.MutableReserve.Add(new CardInstance(Id(), Catalog["H001"]));
                    for (int copy = 0; copy < 4; copy++) state.MutableReserve.Add(new CardInstance(Id(), Catalog["M001"]));
                });
                Check(row.All(c => c?.Id != "H001"), "A closed Legendary unit was dealt in an empty unit slot.");
                int specials = row.Count(c => c?.Id == "M001");
                Check(specials <= 1, "Positive-weight specials filled unfilled unit slots.");
                foundSpecial |= specials == 1;
                foundUnitsOnly |= specials == 0;

                var fallback = OffersForRound(seed, 3, state =>
                {
                    state.MutableReserve.Clear();
                    for (int copy = 0; copy < 5; copy++) state.MutableReserve.Add(new CardInstance(Id(), Catalog["U001"]));
                    state.MutableReserve.Add(new CardInstance(Id(), Catalog["M025"]));
                });
                Check(fallback.All(c => c == null || c.Id == "U001"), "An unopened special was dealt instead of an eligible Soldier.");
            }
            Check(foundSpecial && foundUnitsOnly, "A scarce unit group silently changed which rows can offer a special.");
        });
    }

    private static void ShopOddsChecks(Action<string, Action> test)
    {
        test("Shop odds: all ten rows match the requested table and later rounds use row ten", () =>
        {
            int[,] expected = {
                {100,0,0,0,0}, {90,10,0,0,0}, {75,25,0,0,0}, {55,30,15,0,0}, {45,33,20,2,0},
                {30,40,25,5,0}, {16,30,43,10,1}, {15,20,32,30,3}, {10,17,25,33,15}, {5,10,20,40,25}
            };
            for (int round = 1; round <= 40; round++)
            {
                var odds = GameRules.GetShopPhase(round);
                for (int tier = 0; tier < GameRules.RaritiesInOrder.Count; tier++)
                    Eq(odds.GetDrawWeight(GameRules.RaritiesInOrder[tier]), expected[Math.Min(round, 10) - 1, tier], "Wrong shop odds at round " + round);
            }
        });
        test("Shop odds: rounds one and two never deal Common units or specials even when Soldiers run out", () =>
        {
            var catalog = new CardCatalog(new CardDefinition[] { Catalog["H018"], Catalog["M001"], Catalog["H006"], Catalog["H001"] });
            var battle = new BattleService(catalog, new BattleSetup(Difficulty.Normal, seed: 20));
            int stock = battle.State.ReserveCount;
            for (int round = 1; round <= 2; round++)
            {
                foreach (var player in battle.State.Players)
                {
                    player.Supply = 10;
                    Check(player.Shop.All(card => card == null), "Early shop substituted another tier for Soldiers.");
                    Yes(battle.Execute(new RollShopCommand(player.Id)));
                    Check(player.Shop.All(card => card == null) && player.Fatigue == 0, "Early Roll used non-Soldiers or caused fatigue.");
                }
                Eq(battle.State.ReserveCount, stock, "Early shops consumed ineligible stock.");
                if (round == 1) { End(battle, 0); End(battle, 1); }
            }
        });
        test("Shop odds: scarce Soldiers are shared across both early shops and leave holes on free refresh and Roll", () =>
        {
            var battle = Fresh(); ResetShops(battle); battle.State.MutableReserve.Clear();
            for (int i = 0; i < 3; i++) battle.State.MutableReserve.Add(new CardInstance(Id(), Catalog["U001"]));
            var excluded = new[] { new CardInstance(Id(), Catalog["H018"]), new CardInstance(Id(), Catalog["M001"]), new CardInstance(Id(), Catalog["H006"]) };
            battle.State.MutableReserve.AddRange(excluded);
            End(battle, 0); End(battle, 1);
            for (int iteration = 0; iteration < 3; iteration++)
            {
                var cards = battle.State.Players.SelectMany(p => p.Shop).Where(c => c != null).ToArray();
                Eq(cards.Length, 3, "Soldier shortage did not leave seven empty slots.");
                Check(cards.All(c => c.Definition.Rarity == Rarity.Soldier), "Round two's positive Common weight bypassed Soldier-only rule.");
                Check(new HashSet<CardInstance>(battle.State.MutableReserve).SetEquals(excluded), "Excluded cards were consumed or reserved.");
                if (iteration < 2) Yes(battle.Execute(new RollShopCommand(iteration)));
            }
        });
        test("Shop odds: tier opening boundaries apply equally to both sides on refresh and Roll", () =>
        {
            var cases = new[] { (Id: "H018", Round: 3), (Id: "H017", Round: 4), (Id: "H006", Round: 5), (Id: "H001", Round: 7) };
            foreach (var sample in cases)
            foreach (bool paid in new[] { false, true })
            foreach (int playerId in new[] { 0, 1 })
            {
                foreach (int round in new[] { sample.Round - 1, sample.Round })
                {
                    var battle = Fresh(); ResetShops(battle); battle.State.MutableReserve.Clear();
                    var card = new CardInstance(Id(), Catalog[sample.Id]); battle.State.MutableReserve.Add(card);
                    battle.State.Players[1 - playerId].IsShopLocked = true;
                    battle.State.TurnNumber = 2 * (round - 1) - 1;
                    End(battle, 0); End(battle, 1);
                    if (paid)
                    {
                        foreach (var offer in battle.State.Players.SelectMany(p => p.Shop).Where(c => c != null)) battle.State.MutableReserve.Add(offer);
                        ResetShops(battle);
                        Yes(battle.Execute(new RollShopCommand(playerId)));
                    }
                    var row = paid ? battle.State.Players[playerId].Shop : battle.State.Players.SelectMany(p => p.Shop).ToArray();
                    Check(row.Count(c => c != null) == (round == sample.Round ? 1 : 0), "Wrong opening boundary for " + sample.Id + " at " + round);
                    Check(round != sample.Round || row.Contains(card), "Open tier was still blocked by old group limits.");
                    Eq(battle.State.ReserveCount, round == sample.Round ? 0 : 1, "Tier filtering lost a physical copy.");
                }
            }
        });
        test("Shop odds: effect draw eligibility and supply grants stay independent of shop changes", () =>
        {
            var battle = Fresh(); ResetShops(battle); battle.State.MutableReserve.Clear();
            battle.State.TurnNumber = 9;
            var epic = new CardInstance(Id(), Catalog["H006"]); battle.State.MutableReserve.Add(epic);
            Cast(battle, 0, "M004");
            Check(battle.State.MutableReserve.Single() == epic && battle.State.Players[0].Fatigue == 0, "Shop table changed effect draws.");
            Eq(GameRules.GetRoundPhase(5).SupplyGrant, 4, "Shop table changed supply.");
            Yes(battle.Execute(new RollShopCommand(0)));
            Check(battle.State.Players[0].Shop.Contains(epic), "Shop inherited the old effect-draw Epic block.");
        });
    }

    private static int FindSpecialOffer(IReadOnlyList<CardInstance> row, int[,] slotCounts, int sample)
    {
        Check(row.All(c => c != null), "The shop left a slot empty with a full reserve.");
        int special = -1;
        for (int slot = 0; slot < row.Count; slot++)
        {
            if (row[slot].Definition.Type == CardType.Unit) continue;
            Check(special == -1, "More than one tactic or trap appeared in a row.");
            special = slot;
            slotCounts[sample, slot]++;
        }
        return special;
    }

    private static CardDefinition[] OffersForRound(int seed, int round, Action<BattleState> prepare = null, bool paid = false, bool combined = false)
    {
        var battle = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed));
        var player = battle.State.Players[0];
        if (prepare != null)
        {
            foreach (var card in battle.State.Players.SelectMany(p => p.Shop).Where(c => c != null))
                battle.State.MutableReserve.Add(card);
            ResetShops(battle);
            battle.State.Players[1].IsShopLocked = true;
            prepare(battle.State);
            if (paid)
            {
                battle.State.TurnNumber = 2 * (round - 1) + 1;
                Yes(battle.Execute(new RollShopCommand(0)));
                return player.Shop.Select(c => c?.Definition).ToArray();
            }
        }
        if (round > 1)
        {
            battle.State.TurnNumber = 2 * (round - 1) - 1;
            End(battle, 0);
            battle.State.CurrentPlayerId = 1;
            End(battle, 1);
        }
        if (paid) Yes(battle.Execute(new RollShopCommand(0)));
        if (combined)
        {
            int first = (round - 1) % 2;
            return Enumerable.Range(0, GameRules.ShopSize).SelectMany(slot => new[] {
                battle.State.Players[first].Shop[slot]?.Definition, battle.State.Players[1 - first].Shop[slot]?.Definition }).ToArray();
        }
        return player.Shop.Select(c => c?.Definition).ToArray();
    }

    private static void ResetShops(BattleService battle)
    {
        foreach (var player in battle.State.Players)
            for (int slot = 0; slot < player.Shop.Count; slot++)
                player.MutableShop[slot] = null;
    }

    private static CardInstance PutInShop(PlayerState player, int slot, string definitionId)
    {
        var card = new CardInstance(Id(), Catalog[definitionId]);
        player.MutableShop[slot] = card;
        return card;
    }

    private static BattleService Fresh()
    {
        var battle = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: 121));
        battle.State.FirstPlayerId = 0;
        foreach (var player in battle.State.Players) player.Supply = 10;
        return battle;
    }
    private static string Id() { return "fixture-" + (++_instance); }
    private static CardInstance Hand(PlayerState player, string id)
    {
        var card = new CardInstance(Id(), Catalog[id]);
        player.AddToHand(card);
        return card;
    }
    private static UnitInstance Board(PlayerState player, string id)
    {
        var unit = new UnitInstance(new CardInstance(Id(), Catalog[id]));
        unit.IsSummoningSick = false;
        unit.HasActed = false;
        player.PlaceUnit(unit);
        return unit;
    }
    private static UnitInstance Tank(PlayerState player, int attack, int health)
    {
        var template = new UnitDefinition("fixture_tank", "", "Quân thử nghiệm", "Không kỹ năng.", Faction.Neutral, Rarity.Common, 1, attack, health);
        var unit = new UnitInstance(new CardInstance(Id(), template));
        unit.IsSummoningSick = false;
        unit.HasActed = false;
        player.PlaceUnit(unit);
        return unit;
    }
    private static void Cast(BattleService battle, int playerId, string definitionId, string targetId = "", string secondaryId = "")
    {
        var player = battle.State.Players[playerId];
        var card = Hand(player, definitionId);
        Yes(battle.Execute(new PlayCardCommand(playerId, card.InstanceId, targetId, secondaryId)));
    }
    private static void Play(BattleService battle, int playerId, string definitionId)
    { Cast(battle, playerId, definitionId); }
    private static void Begin(BattleService battle)
    { End(battle, 0); End(battle, 1); }
    private static void Drain(BattleService battle)
    {
        for (int i = 0; i < 12 && battle.State.Phase == BattlePhase.Combat; i++)
            Yes(battle.Execute(battle.GetLegalActions(battle.State.CurrentPlayerId).First(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal)));
        Check(battle.State.Phase != BattlePhase.Combat, "Round did not finish.");
    }
    private static void End(BattleService battle, int playerId)
    { Yes(battle.Execute(new EndTurnCommand(playerId))); }
    private static void Yes(ValidationResult result, string message = "Command rejected")
    { Check(result.IsValid, message + ": " + result.Message); }
    private static void No(ValidationResult result, string message)
    { Check(!result.IsValid, message); }
    private static void Eq(int actual, int expected, string message)
    { Check(actual == expected, message + " Expected " + expected + ", got " + actual + "."); }
    private static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}

