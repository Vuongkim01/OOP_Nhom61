using System;
using System.Linq;
using TamQuoc.Core;

namespace TamQuoc.Application
{
    public sealed class CampaignController
    {
        private readonly CardCatalog _catalog;
        private readonly ProfileService _profile;
        public CampaignController(CardCatalog catalog, ProfileService profile)
        { _catalog = catalog; _profile = profile; }

        public ValidationResult StartStage(string stageId, int seed, out BattleController battle)
        {
            battle = null;
            StageDefinition stage = CampaignCatalog.Stages.FirstOrDefault(s => s.Id == stageId);
            if (stage == null || !_profile.Progress.IsUnlocked(stageId, _profile.Difficulty))
                return ValidationResult.Failure("Hãy hoàn thành ải trước để mở ải này.");
            battle = new BattleController(_catalog, new BattleSetup(
                _profile.Difficulty, stage.Id, stage.BossId, stage.GetEnemyHealth(_profile.Difficulty), seed));
            return ValidationResult.Success();
        }

        public ValidationResult ApplyResult(BattleState battle)
        {
            if (battle.Result == BattleResult.InProgress) return ValidationResult.Failure("Trận đấu chưa kết thúc.");
            bool applied = _profile.Progress.ApplyResult(battle.BattleId, battle.StageId, battle.Difficulty, battle.Result);
            return applied ? _profile.Save() : ValidationResult.Success();
        }
    }
}
