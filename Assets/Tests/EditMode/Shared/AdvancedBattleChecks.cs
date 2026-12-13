using System;
using System.Linq;
using TamQuoc.Core;

internal static class AdvancedBattleChecks
{
    private static readonly CardCatalog Catalog = CardCatalog.CreateDefault();
    private static int sequence;
    public static void Run(Action<string, Action> test)
    {
        WeaponChecks(test);
        test("Battle edge: counter-tactic resolves before hidden destruction", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var e = b.State.Players[1];
            Hidden(e, "B005", 1); Hidden(e, "B001", 2); var tank = Unit(e, 1, 10);
            Cast(b, 0, "M022");
            Require(p.Supply == 10 && e.Hidden.Count == 1 && e.Hidden[0].Card.Definition.Id == "B001", "Counter did not cancel before removal or charged again.");
            Require(tank.Health == 10 && e.Discard.Any(c => c.Definition.Id == "B005"), "Canceled tactic still applied damage.");
        });
        test("Battle edge: combat-only attack reduction is removed immediately", () =>
        {
            var b = Fresh(); var attacker = Unit(b.State.Players[0], 4, 10); var defender = Unit(b.State.Players[1], 0, 10);
            Hidden(b.State.Players[1], "B003", 1);
            Begin(b); Yes(b.Execute(new AttackCommand(0, attacker.InstanceId, defender.InstanceId)));
            Require(defender.Health == 8 && attacker.Attack == 4, "Combat reduction duration wrong.");
        });
        test("Battle edge: return-dead trap recovers original card and heals fortress", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var e = b.State.Players[1]; p.FortressHealth = 20;
            var defender = Unit(p, 1, 2); var attacker = Unit(e, 3, 10); Hidden(p, "B023", 1); b.State.CurrentPlayerId = 1;
            b.State.FirstPlayerId = 1; Begin(b); Yes(b.Execute(new AttackCommand(1, attacker.InstanceId, defender.InstanceId)));
            Require(p.Board.Count == 0 && p.Hand.Any(c => c.InstanceId == defender.InstanceId) && p.FortressHealth == 23, "Return-dead resolution wrong.");
        });
        test("Battle edge: freeze blocks owner's next turn and then expires", () =>
        {
            var b = Fresh(); var enemy = Unit(b.State.Players[1], 2, 10); Cast(b, 0, "M006", enemy.InstanceId);
            Yes(b.Execute(new EndTurnCommand(0))); Require(enemy.IsFrozen, "Freeze expired before owner's action.");
            Require(!b.Execute(new AttackCommand(1, enemy.InstanceId, "fortress:0")).IsValid, "Frozen unit attacked.");
            Yes(b.Execute(new EndTurnCommand(1))); Require(!enemy.IsFrozen, "Freeze failed to expire after owner turn.");
            Begin(b); Yes(b.Execute(new AttackCommand(1, enemy.InstanceId, "fortress:0")));
        });
        test("Battle edge: lifesteal caps healing by actual damage and respects shields", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; p.FortressHealth = 20;
            var attacker = Unit(p, 5, 10, new[] { "lifesteal" }); var enemy = Unit(b.State.Players[1], 0, 1);
            Begin(b); Yes(b.Execute(new AttackCommand(0, attacker.InstanceId, enemy.InstanceId))); Require(p.FortressHealth == 21, "Overkill healed more than actual damage.");
            attacker.HasActed = false; var shield = Unit(b.State.Players[1], 0, 10); shield.ShieldStacks = 1;
            Begin(b); Yes(b.Execute(new AttackCommand(0, attacker.InstanceId, shield.InstanceId))); Require(p.FortressHealth == 21 && shield.Health == 10, "Absorbed damage gave lifesteal.");
        });
        test("Battle edge: scout forecasts explicit effect draws without changing the shared reserve or random sequence", () =>
        {
            var battle = Fresh();
            var control = Fresh();
            var reserve = battle.State.MutableReserve.Select(c => c.InstanceId).ToArray();
            var shops = battle.State.Players.SelectMany(p => p.Shop).ToArray();
            Cast(battle, 0, "M016");
            var forecast = battle.GetScoutCards(0).Select(c => c.InstanceId).ToArray();
            Require(forecast.Length == 3 && battle.GetScoutCards(1).Count == 0, "Scout visibility invalid.");
            Require(battle.GetScoutCards(0).Select(c => c.InstanceId).SequenceEqual(forecast), "Reading scout again changed its result.");
            Require(battle.State.MutableReserve.Select(c => c.InstanceId).SequenceEqual(reserve) &&
                battle.State.Players.SelectMany(p => p.Shop).SequenceEqual(shops) && battle.State.Players[0].Hand.Count == 0,
                "Seeing the forecast transferred or mutated cards.");
            Yes(battle.ConfirmScout(0));
            Require(battle.GetScoutCards(0).Count == 0, "Confirmed forecast stayed open.");
            foreach (var match in new[] { battle, control })
            {
                Cast(match, 0, "M004");
                Cast(match, 0, "M004");
                Require(match.State.Players[0].Hand.Take(3).Select(c => c.InstanceId).SequenceEqual(forecast),
                    "Forecast did not match explicit draws from an unchanged shared reserve and phase.");
            }
            Require(battle.State.MutableReserve.Select(c => c.InstanceId)
                .SequenceEqual(control.State.MutableReserve.Select(c => c.InstanceId)), "Scouting altered the shared draw sequence.");
        });
        test("Battle edge: fortress protection expires at next owner turn", () =>
        {
            var b = Fresh(); var enemy = Unit(b.State.Players[1], 2, 10); Cast(b, 0, "M026");
            Yes(b.Execute(new EndTurnCommand(0))); Require(!b.Execute(new AttackCommand(1, enemy.InstanceId, "fortress:0")).IsValid, "Protected fortress could be attacked.");
            Yes(b.Execute(new EndTurnCommand(1))); Begin(b);
            Yes(b.Execute(new AttackCommand(1, enemy.InstanceId, "fortress:0")));
        });
        test("Battle edge: bounce returns the same unit to hand and redeployment is free", () =>
        {
            var b = Fresh(); var p = b.State.Players[1]; var enemy = Unit(p, 2, 8);
            int reserveCount = b.State.ReserveCount;
            Cast(b, 0, "M027", enemy.InstanceId); var card = b.State.Players[1].Hand.Single(c => c.InstanceId == enemy.InstanceId);
            Require(card == enemy.OriginalCard && p.Board.Count == 0 && b.State.ReserveCount == reserveCount - 1, "Bounce moved the wrong copy or failed its explicit draw.");
            p.Supply = 0;
            b.State.CurrentPlayerId = 1; Yes(b.Execute(new PlayCardCommand(1, card.InstanceId)));
            Require(p.Supply == 0 && p.Board.Single().InstanceId == card.InstanceId, "Redeploying a bounced unit charged a fee or lost the card.");
        });
        test("Battle edge: boss enrages once at threshold and cannot rescue lethal", () =>
        {
            var b = Fresh("lu_bu");
            var enemy = b.State.Players[1];
            var defender = Unit(enemy, 2, 8);
            enemy.FortressHealth = 21;
            b.State.MutableReserve.Clear();
            Yes(b.Execute(new EndTurnCommand(0)));
            Require(enemy.FortressHealth == 21 && !b.State.Boss.Enraged, "Opening turn still drew a card or caused fatigue.");
            Cast(b, 1, "M004");
            Require(enemy.FortressHealth == 18 && b.State.Boss.Enraged && defender.ShieldStacks == 1, "Lữ Bố threshold missing.");

            defender.ShieldStacks = 0;
            enemy.FortressHealth = 27;
            Cast(b, 1, "M004");
            Require(enemy.FortressHealth == 20 && defender.ShieldStacks == 0, "Boss enrage repeated after healing.");

            var lethal = Fresh("lu_bu"); lethal.State.Players[1].FortressHealth = 4; var killer = Unit(lethal.State.Players[0], 5, 10);
            lethal.State.Players[1].FortressHealth = 45; Begin(lethal); lethal.State.Players[1].FortressHealth = 4;
            Yes(lethal.Execute(new AttackCommand(0, killer.InstanceId, "fortress:1"))); Require(lethal.State.Result == BattleResult.PlayerWin && !lethal.State.Boss.Enraged, "Enrage rescued lethal boss.");
        });
        test("Battle edge: other boss enrage effects are one-time and correctly routed", () =>
        {
            var cao = Fresh("cao_cao"); var p = cao.State.Players[0]; var e = cao.State.Players[1]; e.FortressHealth = 21; var attacker = Unit(p, 1, 10); int reserveCount = cao.State.ReserveCount;
            Begin(cao); Yes(cao.Execute(new AttackCommand(0, attacker.InstanceId, "fortress:1"))); Require(cao.State.ReserveCount == reserveCount - 1 && e.Hand.Count == 1 && cao.State.Boss.Enraged, "Tào Tháo did not draw from the shared stock on enrage.");
            attacker.HasActed = false; e.FortressHealth = 21; Begin(cao); Yes(cao.Execute(new AttackCommand(0, attacker.InstanceId, "fortress:1"))); Require(cao.State.ReserveCount == reserveCount - 1, "Tào Tháo redrew on second threshold.");
            var zhou = Fresh("zhou_yu"); var ally = Unit(zhou.State.Players[0], 1, 10); zhou.State.Players[1].FortressHealth = 21;
            Begin(zhou); Yes(zhou.Execute(new AttackCommand(0, ally.InstanceId, "fortress:1"))); Require(ally.Health == 9 && zhou.State.Boss.Enraged, "Chu Du enrage damage missing.");
        });
        test("Battle edge: dispatch cannot bypass validation and effects really dispatch", () =>
        {
            var b = Fresh(); int turn = b.State.TurnNumber; bool threw = false;
            try { new EndTurnCommand(0).Dispatch(b); } catch (InvalidOperationException) { threw = true; }
            Require(threw && b.State.TurnNumber == turn, "Direct receiver bypass mutated state.");
            int damage = 0, heal = 0; var ctx = new EffectResolutionContext(x => damage += x, x => heal += x);
            CardEffect first = new DamageEffect(3), second = new HealEffect(2); first.Resolve(ctx); second.Resolve(ctx);
            Require(damage == 3 && heal == 2, "Effect virtual dispatch failed.");
        });
    }
    private static void WeaponChecks(Action<string, Action> test)
    {
        test("Weapons: four price-five Legendary definitions map to the intended character IDs", () =>
        {
            var weapons = Catalog.Cards.OfType<WeaponDefinition>().OrderBy(w => w.Id).ToArray();
            Require(weapons.Length == 4 && weapons.Select(w => w.RequiredCharacterId).SequenceEqual(new[] { "H005", "H029", "H053", "H077" }), "Wrong weapon ownership data.");
            Require(weapons.All(w => w.Cost == 5 && w.Rarity == Rarity.Legendary && GameRules.GetCopiesPerCard(w.Rarity) == 2), "Weapon price or stock copies differ.");
        });
        test("Heroes: each side may field the same hero but cannot field two copies or character variants", () =>
        {
            var b = Fresh(); var p = b.State.Players[0];
            var first = Give(p, "H005"); Yes(b.Execute(new PlayCardCommand(0, first.InstanceId)));
            var second = Give(p, "H005"); var enemy = Give(b.State.Players[1], "H005");
            Require(!b.Execute(new PlayCardCommand(0, second.InstanceId, slotIndex: 1)).IsValid, "Played a second copy.");
            Require(!b.Execute(new MoveUnitCommand(0, second.InstanceId, 4)).IsValid, "Dragged a duplicate into empty slot.");
            var unrelated = Unit(p, 1, 5);
            Require(!b.Execute(new MoveUnitCommand(0, second.InstanceId, unrelated.SlotIndex)).IsValid, "Swap bypassed hero uniqueness.");
            var variant = new CardInstance(Id(), new UnitDefinition("variant", "H005", "Quan Vũ khác", "", Faction.Shu, Rarity.Legendary, 8, 6, 6)); p.AddToHand(variant);
            Require(!b.Execute(new PlayCardCommand(0, variant.InstanceId)).IsValid, "Character variant bypassed uniqueness.");
            Yes(b.Execute(new PlayCardCommand(1, enemy.InstanceId)));
            Yes(b.Execute(new MoveUnitCommand(0, second.InstanceId, 0)));
            Require(p.UnitAtSlot(0).InstanceId == second.InstanceId && p.HandCardAtSlot(0).InstanceId == first.InstanceId && b.State.Players[1].Board.Single().Definition.CharacterId == "H005", "Replacing same-character slot or mirrored teams failed.");
        });
        test("Weapons: purchase pays five once, equip validates owner, phase and one-item limit", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var guan = Hero(b, 0, "H005"); var other = Hero(b, 0, "H029");
            var weapon = new CardInstance(Id(), Catalog["W001"]); p.MutableShop[0] = weapon; p.Supply = 10;
            Yes(b.Execute(new BuyCardCommand(0, 0))); Require(p.Supply == 5 && p.Hand.Contains(weapon), "Weapon purchase cost wrong.");
            Require(!b.Execute(new EquipWeaponCommand(0, weapon.InstanceId, other.InstanceId)).IsValid, "Equipped wrong character.");
            Require(!b.Execute(new SetHiddenCardCommand(0, weapon.InstanceId)).IsValid && !b.Execute(new PlayCardCommand(0, weapon.InstanceId)).IsValid, "Weapon was played as another card type.");
            Yes(b.Execute(new EquipWeaponCommand(0, weapon.InstanceId, guan.InstanceId)));
            Require(guan.EquippedWeapon == weapon && p.Supply == 5 && p.Hand.Count == 0, "Equip charged money or left item in hand.");
            var duplicate = Give(p, "W001"); Require(!b.Execute(new EquipWeaponCommand(0, duplicate.InstanceId, guan.InstanceId)).IsValid, "Two weapons equipped on one hero.");
            var sim = BattleService.CreateSimulation(Catalog, b.GetObservation(0));
            Require(sim.State.Players[0].Board.First(u => u.InstanceId == guan.InstanceId).EquippedWeapon.InstanceId == weapon.InstanceId, "AI clone lost equipped item.");
            Yes(b.Execute(new EndTurnCommand(0)));
            Require(!b.Execute(new EquipWeaponCommand(0, duplicate.InstanceId, guan.InstanceId)).IsValid, "Equipped after ready.");
            Yes(b.Execute(new EndTurnCommand(1)));
            Require(!b.Execute(new EquipWeaponCommand(0, duplicate.InstanceId, guan.InstanceId)).IsValid, "Equipped in combat.");
        });
        test("Weapons: equipment follows slots and waiting; selling or death discards item only once", () =>
        {
            var b = Fresh(); var p = b.State.Players[0]; var hero = Armed(b, 0, "H005", "W001"); var weapon = hero.EquippedWeapon;
            hero.OriginalCard.PurchasePrice = 8;
            Yes(b.Execute(new MoveUnitCommand(0, hero.InstanceId, 4))); Yes(b.Execute(new MoveUnitCommand(0, hero.InstanceId, 6, FormationZone.Waiting)));
            Require(p.WaitingUnit(hero.InstanceId).EquippedWeapon == weapon, "Bench transfer lost equipment.");
            Yes(b.Execute(new MoveUnitCommand(0, hero.InstanceId, 0))); Require(hero.EquippedWeapon == weapon, "Reentry lost equipment.");
            p.Supply = 0; Yes(b.Execute(new SellUnitCommand(0, hero.InstanceId)));
            Require(p.Supply == 7 && p.Discard.Count(c => c == weapon) == 1 && p.Discard.Contains(hero.OriginalCard), "Sale included item value or lost item.");
            var death = Fresh(); var doomed = Armed(death, 1, "H005", "W001"); var item = doomed.EquippedWeapon;
            doomed.ShieldStacks = 0; doomed.Health = 1; var fire = Give(death.State.Players[0], "M001");
            Yes(death.Execute(new PlayCardCommand(0, fire.InstanceId, doomed.InstanceId)));
            Require(death.State.MutableReserve.Contains(doomed.OriginalCard) && !death.State.MutableReserve.Contains(item) && death.State.Players[1].Discard.Count(c => c == item) == 1 && doomed.EquippedWeapon == null, "Death recycled equipment with hero.");
        });
        test("Weapons: Quan Vu adds damage at four HP, cleaves exact overkill once and obeys shields", () =>
        {
            foreach (int mode in new[] { 0, 1, 2, 3, 4, 5 })
            {
                var b = Fresh(); var guan = Armed(b, 0, "H005", "W001"); var enemy = b.State.Players[1];
                var target = Unit(enemy, 0, mode == 4 ? 3 : mode == 5 ? 4 : 5); var rear = Unit(enemy, 0, 20);
                Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
                if (mode == 1) target.ShieldStacks = 1;
                if (mode == 2) rear.ShieldStacks = 1;
                if (mode == 3) Hidden(enemy, "B002", 1); // Fortress-only reduction must not affect unit attacks.
                Begin(b); Yes(b.Execute(new AttackCommand(0, guan.InstanceId, target.InstanceId)));
                if (mode == 1) Require(target.Health == 5 && rear.Health == 20 && target.ShieldStacks == 0, "Shield leaked primary overkill.");
                else if (mode == 2) Require(rear.Health == 20 && rear.ShieldStacks == 0, "Secondary shield did not block cleave.");
                else Require(rear.Health == (mode == 4 ? 17 : mode == 5 ? 15 : 16), "Wrong bonus threshold or overkill amount.");
                Require((guan.HasActed || b.State.RoundNumber == 2) && !b.Execute(new AttackCommand(0, guan.InstanceId, rear.InstanceId)).IsValid, "Weapon granted an extra action.");
            }
            var reduced = Fresh(); var attacker = Armed(reduced, 0, "H005", "W001"); var e = reduced.State.Players[1];
            var victim = Unit(e, 0, 5); var other = Unit(e, 0, 20); Hidden(e, "B003", 1);
            Begin(reduced); Yes(reduced.Execute(new AttackCommand(0, attacker.InstanceId, victim.InstanceId)));
            Require(other.Health == 18 && attacker.Attack == 6, "Cleave ignored temporary attack reduction or kept it after attack.");
        });
        test("Weapons: Quan Vu spill chooses one living target across rows and cannot chain or hit fortress", () =>
        {
            var b = Fresh(); var hero = Armed(b, 0, "H005", "W001"); var e = b.State.Players[1];
            var primary = Unit(e, 0, 5); var first = Unit(e, 0, 1); var rear = Unit(e, 0, 1);
            Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
            Begin(b); Yes(b.Execute(new AttackCommand(0, hero.InstanceId, primary.InstanceId)));
            Require(e.Board.Count == 1 && (e.Board[0] == first || e.Board[0] == rear) && e.FortressHealth == 30, "Cleave chained or damaged fortress.");
        });
        test("Weapons: Cao Cao buffs top two other allies by current attack and slot, then removes health safely", () =>
        {
            var b = Fresh(); var cao = Armed(b, 0, "H029", "W002"); var p = b.State.Players[0]; var e = b.State.Players[1];
            var tieFirst = Unit(p, 5, 6); var tieSecond = Unit(p, 5, 6); var highest = Unit(p, 8, 6);
            highest.MaxHealth = 9; highest.Health = 4;
            e.FortressHealth = e.MaxFortressHealth = 999;
            Begin(b);
            Require(cao.Attack == 4 && tieFirst.Attack == 7 && tieFirst.MaxHealth == 8 && tieSecond.Attack == 5 && tieSecond.MaxHealth == 6, "Rally self-buffed or tie order failed.");
            Require(highest.Attack == 10 && highest.MaxHealth == 11 && highest.Health == 6, "Rally ignored current health or existing maximum.");
            tieFirst.Health = tieFirst.MaxHealth; highest.Health = 1;
            FinishCombat(b);
            Require(tieFirst.Attack == 5 && tieFirst.MaxHealth == 6 && tieFirst.Health == 6 && highest.Attack == 8 && highest.MaxHealth == 9 && highest.Health == 1, "Temporary health expiry reset base max or healed unit.");
            Begin(b); Require(highest.MaxHealth == 11 && tieFirst.MaxHealth == 8, "Rally did not repeat or stacked permanently.");
        });
        test("Weapons: Zhou Yu snapshots burning targets, preserves duration and lets shields block damage", () =>
        {
            var b = Fresh(); Armed(b, 0, "H053", "W003"); var e = b.State.Players[1];
            var clean = Unit(e, 1, 10); var burning = Unit(e, 1, 10); burning.BurnTicks = 1;
            var shielded = Unit(e, 1, 10); shielded.BurnTicks = 2; shielded.ShieldStacks = 1;
            Begin(b);
            Require(clean.Health == 10 && clean.BurnTicks == 2, "Newly ignited unit took immediate damage.");
            Require(burning.Health == 8 && burning.BurnTicks == 1, "Existing burn was refreshed or not damaged.");
            Require(shielded.Health == 10 && shielded.ShieldStacks == 0 && shielded.BurnTicks == 2, "Shield or burn duration incorrect.");
        });
        test("Weapons: opening equipment runs after enter and a hero killed before its opening cannot activate", () =>
        {
            var b = Fresh(); Armed(b, 0, "H053", "W003", true); var target = Unit(b.State.Players[1], 1, 10);
            Begin(b); Require(target.Health == 6 && target.BurnTicks == 2, "Fan ran before enter damage/burn.");
            var killed = Fresh(); killed.State.FirstPlayerId = 1;
            var doomed = Armed(killed, 0, "H053", "W003"); doomed.Health = 1; var weapon = doomed.EquippedWeapon;
            var killer = Hero(killed, 1, "H005", true);
            Begin(killed);
            Require(!killed.State.Players[0].Board.Contains(doomed) && killer.BurnTicks == 0 && killed.State.Players[0].Discard.Contains(weapon), "Dead opening owner activated fan.");
        });
        test("Weapons: Lu Bu kill strike targets lowest health with slot tie break, across rows, once", () =>
        {
            var b = Fresh(); var lu = Armed(b, 0, "H077", "W004"); var e = b.State.Players[1];
            var primary = Unit(e, 1, 2); Unit(e, 0, 8); var rearFirst = Unit(e, 0, 3); var rearSecond = Unit(e, 0, 3);
            Begin(b); Yes(b.Execute(new AttackCommand(0, lu.InstanceId, primary.InstanceId)));
            Require(!e.Board.Contains(rearFirst) && e.Board.Contains(rearSecond) && rearSecond.Health == 3 && e.FortressHealth == 30, "Kill strike ignored health/slot or chained.");
            var blocked = Fresh(); var fighter = Armed(blocked, 0, "H077", "W004"); var enemy = blocked.State.Players[1];
            var victim = Unit(enemy, 0, 2); var shield = Unit(enemy, 0, 2); shield.ShieldStacks = 1;
            Begin(blocked); Yes(blocked.Execute(new AttackCommand(0, fighter.InstanceId, victim.InstanceId)));
            Require(shield.Health == 2 && shield.ShieldStacks == 0, "Kill strike bypassed shield.");
        });
        test("Weapons: shops use one shared special slot with eight-percent weapon rate from round ten", () =>
        {
            foreach (bool paid in new[] { false, true })
            foreach (int id in new[] { 0, 1 })
            {
                int specials = 0, weapons = 0;
                const int trials = 1200;
                for (int seed = 0; seed < trials; seed++)
                {
                    var b = ShopBattle(seed * 173 + 13, 10, id, paid);
                    var row = b.State.Players[id].Shop;
                    Require(row.Count(c => c != null && c.Definition.Type != CardType.Unit) <= 1, "Weapon created second special slot.");
                    specials += row.Count(c => c != null && c.Definition.Type != CardType.Unit);
                    weapons += row.Count(c => c?.Definition is WeaponDefinition);
                    Require(!b.State.Players[1 - id].IsShopLocked, "Next round retained opponent lock.");
                }
                Require(Math.Abs(weapons / (double)trials - .08) < .025 && Math.Abs(specials / (double)trials - .4) < .06 && Math.Abs(weapons / (double)specials - .2) < .065, "Wrong 40%/20%/8% rates: " + specials + "/" + weapons);
                for (int seed = 0; seed < 80; seed++)
                    Require(ShopBattle(seed, 9, id, paid).State.Players[id].Shop.All(c => !(c?.Definition is WeaponDefinition)), "Weapon appeared before round ten.");
            }
        });
        test("Weapons: random cleave can select either row and never adds damage to fortress attacks", () =>
        {
            int rearHits = 0;
            for (int seed = 0; seed < 80; seed++)
            {
                var b = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed)); b.State.FirstPlayerId = 0;
                foreach (var owner in b.State.Players) owner.IsShopLocked = true;
                var guan = Armed(b, 0, "H005", "W001"); var e = b.State.Players[1];
                var victim = Unit(e, 0, 5); var front = Unit(e, 0, 20); var rear = Unit(e, 0, 20);
                Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
                Begin(b); Yes(b.Execute(new AttackCommand(0, guan.InstanceId, victim.InstanceId)));
                Require((front.Health == 16 && rear.Health == 20) || (rear.Health == 16 && front.Health == 20), "Cleave hit multiple targets or no target.");
                if (rear.Health == 16) rearHits++;
            }
            Require(rearHits > 15 && rearHits < 65, "Random cleave was fixed to one row.");
            var castle = Fresh(); var attacker = Armed(castle, 0, "H005", "W001"); Begin(castle);
            Yes(castle.Execute(new AttackCommand(0, attacker.InstanceId, "fortress:1")));
            Require(castle.State.Players[1].FortressHealth == 24, "Weapon added damage to fortress.");
        });
        test("Weapons: a nonlethal Lu Bu hit does not trigger kill strike and reduction affects exact spill", () =>
        {
            var b = Fresh(); var lu = Armed(b, 0, "H077", "W004"); var e = b.State.Players[1];
            var front = Unit(e, 0, 30); var rear = Unit(e, 0, 2);
            Yes(b.Execute(new MoveUnitCommand(1, rear.InstanceId, 4)));
            Begin(b); Yes(b.Execute(new AttackCommand(0, lu.InstanceId, front.InstanceId)));
            Require(front.Health == 24 && rear.Health == 2, "Nonlethal normal hit triggered kill strike.");
            var reduced = Fresh(); var guan = Armed(reduced, 0, "H005", "W001"); var enemy = reduced.State.Players[1];
            var primary = Unit(enemy, 0, 5); var secondary = Unit(enemy, 0, 20);
            var reduction = new TrapDefinition("weapon-reduction", "Reduction", "", Rarity.Common, 1, "before_unit_attack", new[] { new EffectSpec("trap", "reduce_damage", "attack", 2) });
            enemy.MutableHidden.Add(new HiddenCardState(new CardInstance(Id(), reduction), 0, 1, true));
            Begin(reduced); Yes(reduced.Execute(new AttackCommand(0, guan.InstanceId, primary.InstanceId)));
            Require(secondary.Health == 18, "Damage reduction was not subtracted before overkill.");
        });
        test("Weapons: stock selection is per remaining copy and ignores opposing reserved weapons", () =>
        {
            int first = 0, second = 0;
            for (int seed = 0; seed < 1600; seed++)
            {
                var b = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed * 173 + 13));
                foreach (var player in b.State.Players) for (int slot = 0; slot < GameRules.ShopSize; slot++) player.MutableShop[slot] = null;
                b.State.Players[1].IsShopLocked = true;
                var held = new CardInstance(Id(), Catalog["W002"]); b.State.Players[1].MutableShop[0] = held;
                b.State.MutableReserve.Clear();
                b.State.MutableReserve.Add(new CardInstance(Id(), Catalog["W001"])); b.State.MutableReserve.Add(new CardInstance(Id(), Catalog["W001"]));
                b.State.MutableReserve.Add(new CardInstance(Id(), Catalog["W004"]));
                b.State.TurnNumber = 19; b.State.Players[0].Supply = 20; Yes(b.Execute(new RollShopCommand(0)));
                var weapon = b.State.Players[0].Shop.SingleOrDefault(c => c != null);
                if (weapon != null)
                {
                    Require(weapon.Definition.Type == CardType.Weapon && weapon != held, "Dealt an opposing reservation or wrong group.");
                    if (weapon.Definition.Id == "W001") first++; else if (weapon.Definition.Id == "W004") second++; else throw new Exception("Unknown weapon selected.");
                }
                Require(b.State.Players[1].Shop[0] == held, "Changed opponent reservation.");
            }
            Require(first + second > 80 && Math.Abs(first / (double)(first + second) - 2d / 3) < .13, "Weapon identities were sampled per code rather than remaining copy: " + first + "/" + second);
        });
        test("Weapons: all AI levels can equip using the shared legal-action list", () =>
        {
            foreach (Difficulty difficulty in Enum.GetValues(typeof(Difficulty)))
            {
                var b = Fresh(); b.State.CurrentPlayerId = 1; var hero = Hero(b, 1, "H005");
                var weapon = Give(b.State.Players[1], "W001"); var observation = b.GetObservation(1);
                var legal = observation.LegalActions.OfType<EquipWeaponCommand>().Single();
                Yes(BattleService.CreateSimulation(Catalog, observation).Execute(legal));
                var ai = new AIController(Catalog, difficulty, 7); var command = ai.ChooseAction(observation);
                Require(observation.LegalActions.Any(c => c.Kind == command.Kind && c.SourceId == command.SourceId && c.TargetId == command.TargetId), "AI bypassed weapon validation.");
                Yes(b.Execute(legal)); Require(hero.EquippedWeapon.InstanceId == weapon.InstanceId, "AI-side equipment failed.");
            }
        });
    }
    private static CardInstance Give(PlayerState player, string id)
    { var card = new CardInstance(Id(), Catalog[id]); player.AddToHand(card); return card; }
    private static UnitInstance Hero(BattleService b, int id, string hero, bool enter = false)
    {
        var unit = new UnitInstance(new CardInstance(Id(), Catalog[hero])) { PendingEnter = enter, IsSummoningSick = false };
        b.State.Players[id].PlaceUnit(unit); return unit;
    }
    private static UnitInstance Armed(BattleService b, int id, string hero, string weapon, bool enter = false)
    {
        var unit = Hero(b, id, hero, enter); var item = Give(b.State.Players[id], weapon);
        Yes(b.Execute(new EquipWeaponCommand(id, item.InstanceId, unit.InstanceId))); return unit;
    }
    private static void FinishCombat(BattleService b)
    {
        for (int i = 0; i < 12 && b.State.Phase == BattlePhase.Combat; i++)
            Yes(b.Execute(b.GetLegalActions(b.State.CurrentPlayerId).First(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal)));
        Require(b.State.Phase == BattlePhase.Preparation, "Round did not finish.");
    }
    private static BattleService ShopBattle(int seed, int round, int id, bool paid)
    {
        var b = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, seed: seed));
        b.State.Players[1 - id].IsShopLocked = true;
        b.State.TurnNumber = 2 * (round - 1) - 1; Begin(b);
        if (paid) Yes(b.Execute(new RollShopCommand(id)));
        return b;
    }
    private static BattleService Fresh(string bossId = "")
    {
        var b = new BattleService(Catalog, new BattleSetup(Difficulty.Normal, bossId: bossId, enemyHealth: bossId.Length > 0 ? 45 : 30));
        b.State.FirstPlayerId = 0;
        foreach (var p in b.State.Players) { p.Supply = 10; p.IsShopLocked = true; }
        return b;
    }
    private static void Begin(BattleService b) { Yes(b.Execute(new EndTurnCommand(0))); Yes(b.Execute(new EndTurnCommand(1))); }
    private static string Id() => "edge:" + (++sequence);
    private static UnitInstance Unit(PlayerState p, int attack, int health, string[] keywords = null)
    {
        var card = new CardInstance(Id(), new UnitDefinition("edge_unit", "", "Quân kiểm thử", "", Faction.Neutral, Rarity.Common, 1, attack, health, keywords: keywords));
        var unit = new UnitInstance(card) { IsSummoningSick = false }; p.PlaceUnit(unit); return unit;
    }
    private static void Hidden(PlayerState p, string id, int seq) => p.MutableHidden.Add(new HiddenCardState(new CardInstance(Id(), Catalog[id]), 0, seq, true));
    private static void Cast(BattleService b, int player, string id, string target = "")
    { var p = b.State.Players[player]; var c = new CardInstance(Id(), Catalog[id]); p.AddToHand(c); Yes(b.Execute(new PlayCardCommand(player, c.InstanceId, target))); }
    private static void Yes(ValidationResult r) => Require(r.IsValid, r.Message);
    private static void Require(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); }
}
