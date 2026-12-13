using System;
using System.Collections.Generic;
using System.Linq;

namespace TamQuoc.Core
{
    public sealed class StageDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string MapName { get; }
        public string BossId { get; }
        public string Description { get; }
        public int Index { get; }
        public bool IsBoss { get { return !string.IsNullOrEmpty(BossId); } }
        public bool IsElite { get; }

        internal StageDefinition(string id, string name, string map, int index,
            string description, bool elite = false, string bossId = "")
        {
            Id = id;
            Name = name;
            MapName = map;
            Index = index;
            Description = description;
            IsElite = elite;
            BossId = bossId ?? "";
        }

        public int GetEnemyHealth(Difficulty difficulty)
        {
            if (!IsBoss) return IsElite ? 35 : 30;
            switch (difficulty)
            {
                case Difficulty.Easy: return 40;
                case Difficulty.Normal: return 45;
                case Difficulty.Hard: return 50;
                default: throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }
    }

    public static class CampaignCatalog
    {
        private static readonly IReadOnlyList<StageDefinition> stages = Array.AsReadOnly(new[]
        {
            new StageDefinition("hulao_01", "Dẹp loạn", "Hổ Lao Quan", 0, "Dân binh nổi dậy chặn đường tiến quân. Làm quen với quân lương và nhịp rút bài."),
            new StageDefinition("hulao_02", "Tiền đồn", "Hổ Lao Quan", 1, "Phá hàng phòng thủ tiền đồn. Hộ vệ buộc đối phương phải chọn mục tiêu đúng."),
            new StageDefinition("hulao_03", "Phục binh", "Hổ Lao Quan", 2, "Bài úp đang chờ. Tìm cách phá mưu kế và bẫy trước khi tiến đánh."),
            new StageDefinition("hulao_04", "Hoa Hùng tinh anh", "Hổ Lao Quan", 3, "Hoa Hùng giữ ải với thành 35 máu. Giữ quân chủ lực cho thời điểm quyết định.", true),
            new StageDefinition("hulao_05", "Lữ Bố", "Hổ Lao Quan", 4, "Vượt cửa quan cuối cùng, đối đầu mãnh tướng Lữ Bố.", false, "lu_bu"),
            new StageDefinition("guandu_01", "Trinh sát", "Quan Độ", 5, "Trinh sát thế trận Ngụy. Trao đổi quân có lợi để giành thế chủ động."),
            new StageDefinition("guandu_02", "Đoạn lương", "Quan Độ", 6, "Cắt nhịp tiếp vận của đối thủ bằng những lượt dùng quân lương hiệu quả."),
            new StageDefinition("guandu_03", "Phá doanh", "Quan Độ", 7, "Đánh vào doanh trại. Kết hợp câm lặng và hỏa công để phá quân phòng thủ."),
            new StageDefinition("guandu_04", "Trương Liêu tinh anh", "Quan Độ", 8, "Trương Liêu bảo vệ thành 35 máu. Đừng để quân đột kích giành thế chủ động.", true),
            new StageDefinition("guandu_05", "Tào Tháo", "Quan Độ", 9, "Tào Tháo giữ Quan Độ với thế trận phục hồi sau mỗi ba lượt.", false, "cao_cao"),
            new StageDefinition("chibi_01", "Bến sông", "Xích Bích", 10, "Tiến đến bờ Trường Giang. Thủy quân Ngô đang chờ giao chiến."),
            new StageDefinition("chibi_02", "Thủy trại", "Xích Bích", 11, "Phá thủy trại trước khi đối thủ hoàn thiện đội hình."),
            new StageDefinition("chibi_03", "Hỏa trận", "Xích Bích", 12, "Thiêu đốt có thể vượt qua Khiên từng lớp. Dùng Thanh tẩy và quân trị liệu đúng lúc."),
            new StageDefinition("chibi_04", "Lục Tốn tinh anh", "Xích Bích", 13, "Lục Tốn trấn thủ thành 35 máu. Quản lý máu quân và bài úp qua từng lượt.", true),
            new StageDefinition("chibi_05", "Chu Du", "Xích Bích", 14, "Trận cuối chiến dịch. Ngăn hỏa kế của Chu Du trước khi toàn quân bị thiêu đốt.", false, "zhou_yu")
        });

        public static IReadOnlyList<StageDefinition> Stages { get { return stages; } }

        public static StageDefinition Find(string stageId)
        {
            return stages.FirstOrDefault(s => string.Equals(s.Id, stageId, StringComparison.Ordinal));
        }

        public static string BossDescription(string bossId)
        {
            switch (bossId)
            {
                case "lu_bu":
                    return "LỮ BỐ — Đầu lượt: quân có Công cao nhất +1 Công trong lượt. Cuồng nộ một lần khi thành còn 1–20 máu: cấp Khiên thường cho toàn quân hiện có; từ đó buff đầu lượt tăng thành +2 Công.";
                case "cao_cao":
                    return "TÀO THÁO — Cuối lượt Boss thứ 3, 6, 9…: hồi 2 máu mọi quân. Cuồng nộ một lần khi thành còn 1–20 máu: rút 1 lá; từ đó kỹ năng hồi 3 máu thay vì 2.";
                case "zhou_yu":
                    return "CHU DU — Cuối lượt Boss thứ 3, 6, 9…: Thiêu đốt quân địch có Công cao nhất. Cuồng nộ một lần khi thành còn 1–20 máu: gây 1 sát thương toàn quân địch; từ đó mỗi lần chọn tối đa 2 quân Công cao nhất khác nhau.";
                default: return "";
            }
        }
    }

    [Serializable]
    public sealed class CampaignDifficultySnapshot
    {
        public Difficulty Difficulty;
        public List<string> ClearedStageIds = new List<string>();
        public CampaignDifficultySnapshot() { }
    }

    [Serializable]
    public sealed class CampaignProgressSnapshot
    {
        public List<CampaignDifficultySnapshot> Entries = new List<CampaignDifficultySnapshot>();
        public List<string> AppliedBattleIds = new List<string>();
        public CampaignProgressSnapshot() { }
    }

    public sealed class CampaignProgress
    {
        private readonly Dictionary<Difficulty, HashSet<string>> cleared = new Dictionary<Difficulty, HashSet<string>>();
        private readonly HashSet<string> appliedBattles = new HashSet<string>(StringComparer.Ordinal);

        public CampaignProgress()
        {
            cleared[Difficulty.Easy] = new HashSet<string>(StringComparer.Ordinal);
            cleared[Difficulty.Normal] = new HashSet<string>(StringComparer.Ordinal);
            cleared[Difficulty.Hard] = new HashSet<string>(StringComparer.Ordinal);
        }

        public bool IsUnlocked(string stageId, Difficulty difficulty)
        {
            StageDefinition stage = CampaignCatalog.Find(stageId);
            if (stage == null || !cleared.ContainsKey(difficulty)) return false;
            return stage.Index == 0 || cleared[difficulty].Contains(CampaignCatalog.Stages[stage.Index - 1].Id);
        }

        public bool IsCleared(string stageId, Difficulty difficulty)
        {
            return cleared.TryGetValue(difficulty, out HashSet<string> set) && set.Contains(stageId ?? "");
        }

        public bool ApplyResult(string battleId, string stageId, Difficulty difficulty, BattleResult result)
        {
            if (result != BattleResult.PlayerWin || string.IsNullOrWhiteSpace(battleId) ||
                appliedBattles.Contains(battleId) || !IsUnlocked(stageId, difficulty)) return false;
            appliedBattles.Add(battleId);
            cleared[difficulty].Add(stageId);
            return true;
        }

        public IReadOnlyList<string> GetCleared(Difficulty difficulty)
        {
            if (!cleared.TryGetValue(difficulty, out HashSet<string> set)) return Array.Empty<string>();
            return Array.AsReadOnly(CampaignCatalog.Stages.Where(s => set.Contains(s.Id)).Select(s => s.Id).ToArray());
        }

        public CampaignProgressSnapshot GetSnapshot()
        {
            return new CampaignProgressSnapshot
            {
                Entries = new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard }.Select(d =>
                    new CampaignDifficultySnapshot { Difficulty = d, ClearedStageIds = GetCleared(d).ToList() }).ToList(),
                AppliedBattleIds = appliedBattles.OrderBy(id => id, StringComparer.Ordinal).ToList()
            };
        }

        public static CampaignProgress FromSnapshot(CampaignProgressSnapshot snapshot)
        {
            var result = new CampaignProgress();
            if (snapshot == null) return result;
            foreach (CampaignDifficultySnapshot item in snapshot.Entries ?? new List<CampaignDifficultySnapshot>())
            {
                if (item == null || !result.cleared.ContainsKey(item.Difficulty)) continue;
                var supplied = new HashSet<string>((item.ClearedStageIds ?? new List<string>()).Where(id => id != null), StringComparer.Ordinal);
                // Import only a contiguous prefix: edited/corrupt saves cannot unlock later maps alone.
                foreach (StageDefinition stage in CampaignCatalog.Stages)
                {
                    if (!supplied.Contains(stage.Id)) break;
                    result.cleared[item.Difficulty].Add(stage.Id);
                }
            }
            foreach (string id in snapshot.AppliedBattleIds ?? new List<string>())
                if (!string.IsNullOrWhiteSpace(id) && id.Length <= 160) result.appliedBattles.Add(id);
            return result;
        }
    }
}
