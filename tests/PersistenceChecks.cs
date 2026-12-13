using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TamQuoc.Application;
using TamQuoc.Core;
using TamQuoc.Infrastructure;

public static class PersistenceChecks
{
    public static void Register(Action<string, Action> add)
    {
        add("Save: missing profile starts with default settings and an unlocked first stage", () => WithFolder(path =>
        {
            var profile = Load(path);
            Require(profile.Difficulty == Difficulty.Normal && profile.SoundEnabled, "default settings");
            Require(profile.Progress.IsUnlocked("hulao_01", Difficulty.Normal), "first stage is unlocked");
            Require(profile.Save().IsValid, "default profile can be saved");
            Require(Repository(path).Load().Snapshot.decks.Count == 0, "new profile generated legacy decks");
        }));
        add("Save: settings and campaign survive reload with Unicode path", () => WithFolder(path =>
        {
            var profile = Load(path);
            Require(profile.SetDifficulty(Difficulty.Hard).IsValid && profile.SetSound(false).IsValid, "settings can be saved");
            profile.Progress.ApplyResult("battle-save", "hulao_01", Difficulty.Hard, BattleResult.PlayerWin);
            Require(profile.Save().IsValid, "write");
            var reload = Load(path);
            Require(reload.Difficulty == Difficulty.Hard && !reload.SoundEnabled, "difficulty and sound");
            Require(reload.Progress.IsCleared("hulao_01", Difficulty.Hard), "progress");
            Require(!reload.Progress.IsCleared("hulao_01", Difficulty.Normal), "difficulty isolation");
        }));
        add("Save: atomic replacement creates backup and consumes temp file", () => WithFolder(path =>
        {
            var profile = Load(path); profile.Save(); profile.SetSound(false);
            Require(File.Exists(Path.Combine(path, "profile.json.bak")), "backup");
            Require(!File.Exists(Path.Combine(path, "profile.json.tmp")), "temp removed");
        }));
        add("Save: malformed primary recovers good backup", () => WithFolder(path =>
        {
            var profile = Load(path); profile.Save(); profile.Save();
            File.WriteAllText(Path.Combine(path, "profile.json"), "{broken");
            var repository = Repository(path); var loaded = repository.Load();
            Require(loaded.IsValid && loaded.Snapshot != null, "backup recovered");
            Require(loaded.Message.Contains("dự phòng"), "visible recovery");
            Require(repository.Save(loaded.Snapshot).IsValid, "recovered save works");
        }));
        add("Save: corrupt files remain preserved and writing is blocked", () => WithFolder(path =>
        {
            string save = Path.Combine(path, "profile.json"); File.WriteAllText(save, "broken-original");
            var repository = Repository(path); Require(!repository.Load().IsValid, "failure typed");
            Require(!repository.Save(new ProfileSnapshot()).IsValid, "no corrupt overwrite");
            Require(File.ReadAllText(save) == "broken-original", "original preserved");
        }));
        add("Save: unsupported schema rejected without replacing file", () => WithFolder(path =>
        {
            string json = new Serializer().Serialize(new ProfileSnapshot { schemaVersion = 99, progress = new CampaignProgressSnapshot() });
            File.WriteAllText(Path.Combine(path, "profile.json"), json);
            var repository = Repository(path); Require(!repository.Load().IsValid, "unknown version");
            Require(!repository.Save(new ProfileSnapshot()).IsValid, "write blocked");
        }));
        add("Profile: settings save preserves unused legacy decks and selection", () => WithFolder(path =>
        {
            var oldSnapshot = new ProfileSnapshot
            {
                selectedDeckId = "old-selection-without-a-matching-deck",
                decks = new List<DeckSnapshot>
                {
                    new DeckSnapshot
                    {
                        id = "old-custom", name = "Bộ đã lưu",
                        cardIds = new List<string> { "H001", "H002", "H004", "unknown-legacy-card" }
                    }
                },
                progress = new CampaignProgress().GetSnapshot()
            };
            var repository = Repository(path);
            Require(repository.Save(oldSnapshot).IsValid, "legacy fixture saved");
            Require(Load(path).SetSound(false).IsValid, "legacy metadata blocked saving settings");
            var updated = repository.Load().Snapshot;
            Require(updated.selectedDeckId == oldSnapshot.selectedDeckId && !updated.soundEnabled, "selection was altered or settings were lost");
            var expected = oldSnapshot.decks.Single();
            var actual = updated.decks.Single();
            Require(actual.id == expected.id && actual.name == expected.name && actual.cardIds.SequenceEqual(expected.cardIds),
                "legacy deck contents were changed or validated on save");
        }));
        add("Profile: missing legacy deck metadata permits starting and saving campaign progress", () => WithFolder(path =>
        {
            const string json = "{\"format\":\"tamquoc.profile\",\"schemaVersion\":1,\"difficulty\":1,\"soundEnabled\":true,\"progress\":{},\"decks\":null}";
            File.WriteAllText(Path.Combine(path, "profile.json"), json);
            var repository = Repository(path);
            Require(repository.Load().IsValid, "optional legacy fields blocked loading");
            var profile = Load(path);
            var campaign = new CampaignController(CardCatalog.CreateDefault(), profile);
            Require(campaign.StartStage("hulao_01", 19, out var controller).IsValid, "no legacy decks blocked a valid stage");
            using (controller)
            {
                Require(controller.Service.State.ReserveCount == 626 &&
                    controller.Service.State.Players.All(p => p.Shop.Count(c => c != null) == 5 && p.Hand.Count == 0),
                    "stage did not start with the shared reserve and opening offers");
                controller.Service.State.Result = BattleResult.PlayerWin;
                Require(campaign.ApplyResult(controller.Service.State).IsValid, "legacy metadata blocked saving progression");
            }
            Require(Load(path).Progress.IsUnlocked("hulao_02", Difficulty.Normal), "campaign progress did not survive reload");
        }));
    }
    private static ProfileService Load(string path)
    { var p = new ProfileService(Repository(path)); p.Load(); return p; }
    private static JsonProfileRepository Repository(string path) => new JsonProfileRepository(path, new Serializer());
    private static void WithFolder(Action<string> test)
    {
        string path = Path.Combine(Path.GetTempPath(), "TamQuoc-kiểm-thử-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try { test(path); }
        finally { Directory.Delete(path, true); }
    }
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private sealed class Serializer : IProfileSerializer
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };
        public ProfileSnapshot Deserialize(string json)
        {
            try { return JsonSerializer.Deserialize<ProfileSnapshot>(json, Options); }
            catch (JsonException ex) { throw new FormatException("JSON invalid", ex); }
        }
        public string Serialize(ProfileSnapshot snapshot) => JsonSerializer.Serialize(snapshot, Options);
    }
}
