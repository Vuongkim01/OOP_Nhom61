using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using TamQuoc.Core;
using TamQuoc.Infrastructure;

internal static class Program
{
    private static int _passed, _failed;
    private static int Main(string[] args)
    {
        Console.WriteLine("LOCAL C#8 SYNTAX/API-SHAPE CHECK ONLY. Stubs are not real Unity APIs or runtime.");
        Console.WriteLine("JSON checks below use a public-field surrogate, not Unity JsonUtility.");
        string source = Path.GetFullPath(args.Length > 0 ? args[0] : "Assets/StreamingAssets");
        string scratch = Path.Combine(Path.GetTempPath(), "tamquoc-loader-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            var original = File.ReadAllText(Path.Combine(source, "cards.json"));
            var decksJson = File.ReadAllText(Path.Combine(source, "decks.json"));
            Run("External catalog parses complete 177 definitions", () =>
            {
                var catalog = CatalogLoader.Load(source, out var warning);
                Assert(warning.Length == 0, warning);
                Assert(catalog.Cards.Count == 177, "Expected 177 cards.");
                var embedded = CardCatalog.CreateDefault();
                foreach (var actual in catalog.Cards)
                {
                    var expected = embedded[actual.Id];
                    Assert(actual.Name == expected.Name && actual.Description == expected.Description && actual.Cost == expected.Cost && actual.Type == expected.Type && actual.Rarity == expected.Rarity && actual.Faction == expected.Faction, actual.Id + " differs from embedded data.");
                    if (actual is UnitDefinition unit && expected is UnitDefinition embeddedUnit)
                        Assert(unit.Attack == embeddedUnit.Attack && unit.Health == embeddedUnit.Health, actual.Id + " has different combat stats from embedded data.");
                    if (actual is WeaponDefinition weapon && expected is WeaponDefinition embeddedWeapon)
                        Assert(weapon.RequiredCharacterId == embeddedWeapon.RequiredCharacterId && weapon.Ability == embeddedWeapon.Ability,
                            actual.Id + " has different weapon ownership or behavior from embedded data.");
                    Assert(actual.Effects.Count == expected.Effects.Count, actual.Id + " effects count mismatch.");
                    for (int i = 0; i < actual.Effects.Count; i++)
                    {
                        var a = actual.Effects[i]; var b = expected.Effects[i];
                        Assert(a.Trigger == b.Trigger && a.Operation == b.Operation && a.Target == b.Target && a.Amount == b.Amount && a.Duration == b.Duration, actual.Id + " effect differs.");
                    }
                }
            });
            Run("Unit opening and after-attack triggers load without fallback", () =>
            {
                var json = JsonNode.Parse(original);
                var effects = json["cards"].AsArray().Single(card => card["id"].GetValue<string>() == "H006")["effects"].AsArray();
                effects[0]["trigger"] = "combat_start";
                effects[1]["trigger"] = "after_attack";
                File.WriteAllText(Path.Combine(scratch, "cards.json"), json.ToJsonString());
                var catalog = CatalogLoader.Load(scratch, out var warning);
                Assert(warning.Length == 0 && catalog["H006"].Effects[0].Trigger == "combat_start" &&
                    catalog["H006"].Effects[1].Trigger == "after_attack", warning);
            });
            Run("Weapon target, ability and fixed price are validated", () =>
            {
                foreach (var mutation in new[] { (Field: "requiredCharacterId", Value: "H999"), (Field: "requiredCharacterId", Value: "H018"), (Field: "weaponAbility", Value: "Unknown") })
                {
                    string warning = RejectModified(original, scratch, json => json["cards"].AsArray().Single(card => card["id"].GetValue<string>() == "W001")[mutation.Field] = mutation.Value);
                    Assert(warning.Contains("W001"), warning);
                }
                string cost = RejectModified(original, scratch, json => json["cards"].AsArray().Single(card => card["id"].GetValue<string>() == "W001")["cost"] = 4);
                Assert(cost.Contains("W001"), cost);
            });
            Run("All five external decks parse and validate", () =>
            {
                var catalog = CatalogLoader.Load(source, out _);
                var decks = CatalogLoader.LoadDecks(catalog, source, out var warning);
                Assert(warning.Length == 0 && decks.Count == 5 && decks.All(d => new DeckValidator(catalog).Validate(d).IsValid), warning);
            });
            Run("Legacy Common soldier codes migrate without replacing catalog data", () =>
            {
                var json = JsonNode.Parse(original);
                var cards = json["cards"].AsArray();
                foreach (var card in cards.Where(card => card["id"].GetValue<string>().StartsWith("U", StringComparison.Ordinal)))
                    card["rarity"] = "Common";
                var soldier = cards.Single(card => card["id"].GetValue<string>() == "U001");
                soldier["rarity"] = "0";
                soldier["health"] = 9;
                var hero = cards.First(card => card["id"].GetValue<string>().StartsWith("H", StringComparison.Ordinal) && card["rarity"].GetValue<string>() == "Common");
                hero["rarity"] = "0";

                File.WriteAllText(Path.Combine(scratch, "cards.json"), json.ToJsonString());
                var catalog = CatalogLoader.Load(scratch, out var warning);
                Assert(warning.Length == 0, warning);
                Assert(catalog.Cards.Count(card => card.Rarity == Rarity.Soldier) == 15, "Expected 15 migrated soldiers.");
                Assert(((UnitDefinition)catalog["U001"]).Health == 9, "Legacy catalog customization did not survive.");
                Assert(catalog[hero["id"].GetValue<string>()].Rarity == Rarity.Common, "A Common hero changed rarity.");
            });
            Run("Soldier is reserved for skill-free U001–U015 units", () =>
            {
                foreach (string id in new[] { "H001", "M001", "B001" })
                {
                    string warning = RejectModified(original, scratch, json =>
                        json["cards"].AsArray().Single(card => card["id"].GetValue<string>() == id)["rarity"] = "Soldier");
                    Assert(warning.Contains(id) && warning.Contains("Lính dành riêng"), warning);
                }
                string skillWarning = RejectModified(original, scratch, json =>
                    json["cards"].AsArray().Single(card => card["id"].GetValue<string>() == "U001")["keywords"].AsArray().Add("guard"));
                Assert(skillWarning.Contains("U001") && skillWarning.Contains("Lính không có kỹ năng"), skillWarning);
            });
            Run("Missing catalog produces readable fallback", () =>
            {
                var catalog = CatalogLoader.Load(Path.Combine(scratch, "missing"), out var warning);
                Assert(catalog.Cards.Count == 177 && warning.Length > 0, "Missing file did not fall back.");
            });
            Run("Malformed JSON produces fallback", () =>
            {
                File.WriteAllText(Path.Combine(scratch, "cards.json"), "{ not-json");
                CatalogLoader.Load(scratch, out var warning);
                Assert(warning.Length > 0, "Malformed JSON accepted.");
            });
            Run("Wrong version is rejected", () => RejectModified(original, scratch, json => json["catalogVersion"] = "999"));
            Run("Incomplete catalog reports the actual count and missing design IDs", () =>
            {
                string warning = RejectModified(original, scratch, json =>
                {
                    var cards = json["cards"].AsArray();
                    foreach (string id in new[] { "H001", "B024" })
                        cards.Remove(cards.First(card => card["id"].GetValue<string>() == id));
                });
                Assert(warning.Contains("175/177") && warning.Contains("H001") && warning.Contains("B024"), warning);
                warning = RejectModified(original, scratch, json =>
                    json["cards"].AsArray().First(card => card["id"].GetValue<string>() == "H001")["id"] = "H107");
                Assert(warning.Contains("176/177") && warning.Contains("Thiếu mã H001") && warning.Contains("Mã ngoài danh sách H107"), warning);
            });
            Run("Duplicate ID rejected", () => RejectModified(original, scratch, json => json["cards"][1]["id"] = json["cards"][0]["id"].GetValue<string>()));
            Run("Negative unit health rejected", () => RejectModified(original, scratch, json =>
            {
                var card = json["cards"].AsArray().First(c => c["type"].GetValue<string>() == "Unit");
                card["health"] = -1;
            }));
            Run("Unknown effect operation rejected", () => RejectModified(original, scratch, json =>
            {
                var card = json["cards"].AsArray().First(c => c["effects"].AsArray().Count > 0);
                card["effects"][0]["operation"] = "missing_handler";
            }));
            Run("Invalid external deck uses valid sample fallback", () =>
            {
                var json = JsonNode.Parse(decksJson);
                json["decks"][0]["cardIds"].AsArray().RemoveAt(0);
                File.WriteAllText(Path.Combine(scratch, "decks.json"), json.ToJsonString());
                var catalog = CardCatalog.CreateDefault();
                var decks = CatalogLoader.LoadDecks(catalog, scratch, out var warning);
                Assert(warning.Length > 0 && decks.Count == 5 && decks.All(d => new DeckValidator(catalog).Validate(d).IsValid), "Invalid sample did not fall back.");
            });
        }
        finally
        {
            // This unique directory is created above directly under the OS temp root.
            foreach (var path in Directory.GetFiles(scratch)) File.Delete(path);
            Directory.Delete(scratch);
        }
        Console.WriteLine("JSON SURROGATE RESULT: " + _passed + " passed, " + _failed + " failed.");
        return _failed == 0 ? 0 : 1;
    }
    private static string RejectModified(string original, string path, Action<JsonNode> mutate)
    {
        var json = JsonNode.Parse(original); mutate(json);
        File.WriteAllText(Path.Combine(path, "cards.json"), json.ToJsonString());
        var fallback = CatalogLoader.Load(path, out var warning);
        Assert(warning.Length > 0 && fallback.Cards.Count == 177, "Invalid catalog accepted or fallback incomplete.");
        return warning;
    }
    private static void Run(string name, Action check)
    {
        try { check(); _passed++; Console.WriteLine("SURROGATE PASS " + name); }
        catch (Exception ex) { _failed++; Console.WriteLine("SURROGATE FAIL " + name + ": " + ex.Message); }
    }
    private static void Assert(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
