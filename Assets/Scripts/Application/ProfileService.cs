using System;
using System.Collections.Generic;
using TamQuoc.Core;

namespace TamQuoc.Application
{
    [Serializable]
    public sealed class DeckSnapshot
    {
        public string id;
        public string name;
        public List<string> cardIds = new List<string>();
    }

    [Serializable]
    public sealed class ProfileSnapshot
    {
        public string format = "tamquoc.profile";
        public int schemaVersion = 1;
        public string selectedDeckId;
        public int difficulty = 1;
        public bool soundEnabled = true;
        public List<DeckSnapshot> decks = new List<DeckSnapshot>();
        public CampaignProgressSnapshot progress;
    }

    public sealed class ProfileLoadResult
    {
        public bool IsValid { get; }
        public ProfileSnapshot Snapshot { get; }
        public string Message { get; }
        public ProfileLoadResult(bool valid, ProfileSnapshot snapshot, string message)
        { IsValid = valid; Snapshot = snapshot; Message = message; }
    }

    public interface IProfileRepository
    {
        ProfileLoadResult Load();
        ValidationResult Save(ProfileSnapshot snapshot);
    }

    public interface IProfileSerializer
    {
        ProfileSnapshot Deserialize(string json);
        string Serialize(ProfileSnapshot snapshot);
    }

    // Application owns use cases; storage/Unity are supplied through ports.
    public sealed class ProfileService
    {
        private readonly IProfileRepository _repository;
        // Preserve legacy deck data when resaving a profile.
        private string _legacySelectedDeckId;
        private List<DeckSnapshot> _legacyDecks = new List<DeckSnapshot>();
        public CampaignProgress Progress { get; private set; } = new CampaignProgress();
        public Difficulty Difficulty { get; private set; } = Difficulty.Normal;
        public bool SoundEnabled { get; private set; } = true;
        public string LoadMessage { get; private set; } = "";

        public ProfileService(IProfileRepository repository)
        { _repository = repository ?? throw new ArgumentNullException(nameof(repository)); }

        public void Load()
        {
            ProfileLoadResult result = _repository.Load();
            LoadMessage = result.Message;
            if (!result.IsValid || result.Snapshot == null) return;
            ProfileSnapshot snapshot = result.Snapshot;
            _legacySelectedDeckId = snapshot.selectedDeckId;
            _legacyDecks = snapshot.decks ?? new List<DeckSnapshot>();
            if (Enum.IsDefined(typeof(Difficulty), snapshot.difficulty)) Difficulty = (Difficulty)snapshot.difficulty;
            SoundEnabled = snapshot.soundEnabled;
            Progress = CampaignProgress.FromSnapshot(snapshot.progress);
        }

        public ValidationResult Save()
        {
            return _repository.Save(new ProfileSnapshot
            {
                selectedDeckId = _legacySelectedDeckId,
                difficulty = (int)Difficulty,
                soundEnabled = SoundEnabled,
                decks = _legacyDecks,
                progress = Progress.GetSnapshot()
            });
        }

        public ValidationResult SetDifficulty(Difficulty difficulty)
        {
            if (!Enum.IsDefined(typeof(Difficulty), difficulty)) return ValidationResult.Failure("Độ khó không hợp lệ.");
            Difficulty = difficulty;
            return Save();
        }

        public ValidationResult SetSound(bool enabled) { SoundEnabled = enabled; return Save(); }
    }
}
