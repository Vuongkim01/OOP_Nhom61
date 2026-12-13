using System;
using System.Collections.Generic;
using System.Linq;
using TamQuoc.Core;

internal static class CatalogChecks
{
    public static void Run(Action<string, Action> test)
    {
        var catalog = CardCatalog.CreateDefault();
        var samples = SampleDecks.Create(catalog);
        var validator = new DeckValidator(catalog);
        Action<bool, string> assert = (ok, message) => { if (!ok) throw new InvalidOperationException(message); };
        test("Catalog: 177 unique IDs and exact category counts", () =>
        {
            assert(catalog.Cards.Count == 177, "Expected 177 definitions.");
            assert(catalog.Cards.Select(c => c.Id).Distinct().Count() == 177, "Duplicate IDs.");
            assert(catalog.Cards.Count(c => c.Id.StartsWith("H")) == 106, "Expected 106 heroes.");
            assert(catalog.Cards.Count(c => c.Id.StartsWith("U")) == 15, "Expected 15 basic units.");
            assert(catalog.Cards.Count(c => c.Type == CardType.Tactic) == 28, "Expected 28 tactics.");
            assert(catalog.Cards.Count(c => c.Type == CardType.Trap) == 24, "Expected 24 traps.");
        });
        test("Catalog: only U001–U015 are skill-free Soldiers and old rarity values are stable", () =>
        {
            var expected = Enumerable.Range(1, 15).Select(number => $"U{number:000}");
            var soldiers = catalog.Cards.Where(card => card.Rarity == Rarity.Soldier).ToArray();
            assert(soldiers.Select(card => card.Id).OrderBy(id => id).SequenceEqual(expected), "Soldier IDs differ from U001–U015.");
            assert(soldiers.All(card => card is UnitDefinition unit && unit.Role == UnitRole.Combat && unit.CharacterId.Length == 0 &&
                unit.Keywords.Count == 0 && unit.Effects.Count == 0 && unit.Cost > 0 && unit.Attack > 0 && unit.Health > 0),
                "Soldiers must have only purchase price and combat stats.");
            assert((int)Rarity.Common == 0 && (int)Rarity.Rare == 1 && (int)Rarity.Epic == 2 && (int)Rarity.Legendary == 3,
                "Legacy rarity values changed.");
            assert(GameRules.RaritiesInOrder.SequenceEqual(new[] { Rarity.Soldier, Rarity.Common, Rarity.Rare, Rarity.Epic, Rarity.Legendary }),
                "The displayed rarity order is wrong.");
            assert(catalog["H018"].Rarity == Rarity.Common && catalog["H094"].Rarity == Rarity.Common &&
                catalog.Cards.OfType<UnitDefinition>().Count(card => card.Id.StartsWith("H") && card.Rarity == Rarity.Common) == 35,
                "Common heroes were promoted to a different rarity.");
        });
        test("Catalog: all 121 unit prices and basic stat profiles match the balance by rarity", () =>
        {
            var units = catalog.Cards.OfType<UnitDefinition>().ToArray();
            assert(units.Length == 121, "Expected 121 units to balance.");
            foreach (var unit in units)
            {
                var (minCost, maxCost) = unit.Rarity switch
                {
                    Rarity.Soldier => (1, 2),
                    Rarity.Common => (2, 3),
                    Rarity.Rare => (3, 4),
                    Rarity.Epic => (5, 6),
                    Rarity.Legendary => (7, 9),
                    _ => throw new InvalidOperationException("Unknown unit rarity.")
                };
                assert(unit.Cost >= minCost && unit.Cost <= maxCost, unit.Id + " is outside its rarity's price range.");
                var stats = (unit.Attack, unit.Health);
                if (unit.Rarity == Rarity.Soldier)
                    assert(unit.Cost == 1 ? stats == (1, 2) : stats == (1, 3) || stats == (2, 2), unit.Id + " has an invalid Soldier profile.");
                if (unit.Rarity == Rarity.Common)
                    assert(unit.Cost == 2 ? stats == (2, 3) : stats == (3, 3) || stats == (2, 4), unit.Id + " has an invalid Common profile.");
            }
        });
        test("Catalog: common heroes have no skills; healers keep two healing with three health", () =>
        {
            foreach (var unit in catalog.Cards.OfType<UnitDefinition>().Where(c => c.Rarity == Rarity.Common))
                assert(unit.Effects.Count == 0 && unit.Keywords.Count == 0 && unit.Role == UnitRole.Combat, unit.Id + " has a skill.");
            foreach (var id in new[] { "H063", "H093" })
            {
                var unit = (UnitDefinition)catalog[id];
                assert(unit.Role == UnitRole.Healer && unit.Cost == 3 && unit.Attack == 2 && unit.Health == 3, "Healer balance mismatch.");
                assert(unit.Effects.Count == 0, "Healer must not retain old enter-heal.");
            }
        });
        test("Catalog: Soldier definitions reject non-units and skills", () =>
        {
            var tactic = new TacticDefinition("bad_tactic", "Invalid tactic", "", Rarity.Soldier, 1, "none");
            var trap = new TrapDefinition("bad_trap", "Invalid trap", "", Rarity.Soldier, 1, "after_unit_play");
            var skilled = new UnitDefinition("bad_soldier", "", "Invalid Soldier", "", Faction.Neutral, Rarity.Soldier, 1, 1, 1,
                keywords: new[] { "guard" });
            var hero = new UnitDefinition("bad_hero", "hero", "Invalid hero", "", Faction.Neutral, Rarity.Soldier, 1, 1, 1);
            foreach (var invalid in new CardDefinition[] { tactic, trap, skilled, hero })
                assert(!invalid.Validate().IsValid, invalid.Id + " was accepted as a Soldier.");
        });
        test("Catalog: legendary hero shields and tactic target semantics", () =>
        {
            assert(catalog["H002"].Rarity == Rarity.Legendary && catalog["H002"].Effects.Any(e => e.Operation == "shield" && e.Target == "ally_all"), "Missing Gia Cat Luong shield.");
            assert(((TacticDefinition)catalog["M020"]).TargetRule == "enemy_then_ally", "M020 needs two targets.");
            assert(((TacticDefinition)catalog["M024"]).TargetRule == "two_enemies", "M024 needs two distinct enemies.");
            assert(catalog["M010"].Effects.Any(e => e.Operation == "destroy_hidden"), "M010 must remove all hidden card types.");
        });
        test("Deck: all five samples have valid 30 cards and quota boundaries", () =>
        {
            assert(samples.Count == 5 && samples.Select(d => d.Id).Distinct().Count() == 5, "Expected 5 unique samples.");
            foreach (var deck in samples)
            {
                assert(validator.Validate(deck).IsValid, deck.Id + " invalid.");
                assert(deck.CardIds.Count == 30, "Deck size mismatch.");
                assert(deck.CardIds.Count(id => catalog[id].Rarity == Rarity.Legendary) == 2, "Sample should exercise 2 legend boundary.");
                assert(deck.CardIds.Count(id => catalog[id].Rarity == Rarity.Epic) == 6, "Sample should exercise 6 epic boundary.");
            }
        });
        test("Deck: reject 29/31 cards, allow exact 30", () =>
        {
            var ids = samples[0].CardIds.ToList();
            assert(validator.Validate(samples[0]).IsValid, "30 rejected.");
            assert(!validator.Validate(new DeckDefinition("x", "x", ids.Take(29))).IsValid, "29 accepted.");
            ids.Add("U008");
            assert(!validator.Validate(new DeckDefinition("x", "x", ids)).IsValid, "31 accepted.");
        });
        test("Deck: third legendary rejected across unit/tactic types", () =>
        {
            var ids = samples[0].CardIds.ToList();
            ids[0] = "M025";
            assert(!validator.Validate(new DeckDefinition("x", "x", ids)).IsValid, "Third legendary accepted.");
        });
        test("Deck: seventh epic rejected", () =>
        {
            var ids = samples[0].CardIds.ToList();
            ids[0] = "H007";
            assert(!validator.Validate(new DeckDefinition("x", "x", ids)).IsValid, "Seventh epic accepted.");
        });
        test("Deck: normal card third copy rejected; two allowed", () =>
        {
            var ids = samples[0].CardIds.ToList();
            assert(ids.Count(id => id == "M001") == 2 && validator.Validate(samples[0]).IsValid, "Two copies rejected.");
            ids[0] = "M001";
            assert(!validator.Validate(new DeckDefinition("x", "x", ids)).IsValid, "Third normal copy accepted.");
        });
        test("Deck: hero duplicates and CharacterId variants rejected", () =>
        {
            var ids = samples[0].CardIds.ToList();
            ids[0] = "H093";
            assert(!validator.Validate(new DeckDefinition("x", "x", ids)).IsValid, "Duplicate hero accepted.");
            var variant = new UnitDefinition("VARIANT", "H093", "Hoa Đà biến thể", "Trị liệu", Faction.Neutral, Rarity.Rare, 3, 2, 4, UnitRole.Healer);
            var withVariant = new CardCatalog(catalog.Cards.Concat(new[] { variant }));
            ids[0] = variant.Id;
            var result = new DeckValidator(withVariant).Validate(new DeckDefinition("x", "x", ids));
            assert(!result.IsValid && result.Message.Contains("CharacterId"), "CharacterId bypass accepted.");
        });
        test("Catalog/deck: missing IDs, nulls and mutable source arrays isolated", () =>
        {
            var ids = samples[0].CardIds.ToArray();
            var deck = new DeckDefinition("x", "x", ids);
            ids[0] = "NOT_FOUND";
            assert(validator.Validate(deck).IsValid, "Source array mutates deck.");
            assert(!validator.Validate(new DeckDefinition("x", "x", ids)).IsValid, "Missing ID accepted.");
            assert(!validator.Validate(null).IsValid, "Null deck accepted.");
            assert(!catalog.TryGet(null, out _) && !catalog.TryGet("NOT_FOUND", out _), "Lookup contract wrong.");
            var input = new List<string> { "guard" };
            var unit = new UnitDefinition("X", "", "Test", "Test", Faction.Neutral, Rarity.Rare, 1, 1, 1, UnitRole.Combat, input);
            input.Add("rush");
            assert(unit.Keywords.Count == 1, "Source keyword list mutates card template.");
        });
    }
}
