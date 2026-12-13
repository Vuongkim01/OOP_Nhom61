using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TamQuoc.Core;
using UnityEngine;

namespace TamQuoc.Infrastructure
{
    /// <summary>Infrastructure adapter: external editable JSON becomes immutable, validated domain data.</summary>
    public static class CatalogLoader
    {
        private static readonly HashSet<string> Operations = new HashSet<string>(StringComparer.Ordinal)
        {
            "borrow_attack", "bounce", "buff", "burn", "cancel_attack", "cancel_tactic", "cleanse",
            "damage", "destroy_hidden", "draw", "freeze", "guard", "heal", "health_buff", "lifesteal",
            "poison", "protect_fortress", "reduce_damage", "return_dead", "rush", "scout", "shield", "silence", "summon"
        };
        private static readonly HashSet<string> Triggers = new HashSet<string>(StringComparer.Ordinal)
        { "enter", "combat_start", "after_attack", "death", "kill", "cast", "trap" };
        private static readonly HashSet<string> Targets = new HashSet<string>(StringComparer.Ordinal)
        {
            "ally_all", "ally_lowest_health", "ally_highest_health", "enemy_all", "enemy_highest_attack",
            "enemy_lowest_health", "self", "own_deck", "own_fortress", "enemy_fortress", "enemy_hidden",
            "chosen", "chosen2", "attacker", "defender", "played_unit", "attack", "tactic",
            "targeted_ally_lowest_health", "dead_ally_highest_cost"
        };
        private static readonly HashSet<string> TargetRules = new HashSet<string>(StringComparer.Ordinal)
        { "none", "ally", "enemy", "ally_or_fortress", "enemy_then_ally", "two_enemies" };
        private static readonly HashSet<string> Conditions = new HashSet<string>(StringComparer.Ordinal)
        {
            "before_fortress_attack", "before_unit_attack", "after_fortress_attack", "after_unit_play", "after_combat",
            "after_enemy_action", "before_tactic", "before_targeted_tactic", "before_single_target_tactic", "after_combat_ally_died"
        };
        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
        { "guard", "rush", "shield", "lifesteal" };
        private static readonly string[] ExpectedCardIds = new[]
        {
            new { Prefix = "H", Count = 106 }, new { Prefix = "U", Count = 15 },
            new { Prefix = "M", Count = 28 }, new { Prefix = "B", Count = 24 }, new { Prefix = "W", Count = 4 }
        }.SelectMany(group => Enumerable.Range(1, group.Count)
            .Select(index => group.Prefix + index.ToString("000", CultureInfo.InvariantCulture))).ToArray();

        public static CardCatalog Load(string streamingAssetsPath, out string warning)
        {
            warning = string.Empty;
            try
            {
                var path = Path.Combine(streamingAssetsPath, "cards.json");
                var dto = JsonUtility.FromJson<CatalogDto>(File.ReadAllText(path, Encoding.UTF8));
                Require(dto != null && dto.catalogVersion == CardCatalog.Version, "Phiên bản catalog không được hỗ trợ.");
                ValidateInventory(dto.cards);
                var definitions = new List<CardDefinition>();
                foreach (var card in dto.cards)
                {
                    Require(!string.IsNullOrWhiteSpace(card.name), card.id + ": thiếu tên thẻ.");
                    Require(!string.IsNullOrWhiteSpace(card.description), card.id + ": thiếu mô tả.");
                    Require(card.cost >= 0 && card.cost <= 10, card.id + ": chi phí phải từ 0 đến 10.");
                    var faction = ParseEnum<Faction>(card.faction, card.id + ": phe");
                    var rarity = ParseEnum<Rarity>(card.rarity, card.id + ": bậc");
                    var type = ParseEnum<CardType>(card.type, card.id + ": loại");
                    bool isSoldierCode = card.id.StartsWith("U", StringComparison.Ordinal);
                    if (isSoldierCode && rarity == Rarity.Common) rarity = Rarity.Soldier;
                    Require(isSoldierCode == (rarity == Rarity.Soldier), card.id + ": bậc Lính dành riêng cho các mã U001–U015.");
                    var effects = ConvertEffects(card);
                    if (type == CardType.Unit)
                    {
                        Require(card.id.StartsWith("H", StringComparison.Ordinal) || card.id.StartsWith("U", StringComparison.Ordinal), card.id + ": sai nhóm mã quân.");
                        Require(card.attack >= 0 && card.health >= 1, card.id + ": Công/Máu không hợp lệ.");
                        var role = ParseEnum<UnitRole>(card.role, card.id + ": vai trò");
                        var keywords = card.keywords ?? Array.Empty<string>();
                        Require(keywords.All(k => k != null && Keywords.Contains(k)), card.id + ": từ khóa không hỗ trợ.");
                        Require(keywords.Distinct().Count() == keywords.Length, card.id + ": từ khóa bị lặp.");
                        if (card.id.StartsWith("H", StringComparison.Ordinal))
                            Require(!string.IsNullOrWhiteSpace(card.characterId), card.id + ": thiếu CharacterId danh tướng.");
                        else Require(string.IsNullOrEmpty(card.characterId), card.id + ": quân thường không có CharacterId.");
                        if (rarity == Rarity.Soldier || rarity == Rarity.Common)
                        {
                            string unitTier = rarity == Rarity.Soldier ? "Lính" : "quân Thường";
                            Require(effects.Count == 0 && keywords.Length == 0 && role == UnitRole.Combat, card.id + ": " + unitTier + " không có kỹ năng.");
                        }
                        Require(effects.All(e => e.Trigger == "enter" || e.Trigger == "combat_start" || e.Trigger == "after_attack" || e.Trigger == "death" || e.Trigger == "kill"), card.id + ": sai thời điểm kỹ năng quân.");
                        definitions.Add(new UnitDefinition(card.id, card.characterId, card.name, card.description,
                            faction, rarity, card.cost, card.attack, card.health, role, keywords, effects));
                    }
                    else if (type == CardType.Tactic)
                    {
                        Require(card.id.StartsWith("M", StringComparison.Ordinal), card.id + ": sai nhóm mã mưu kế.");
                        Require(TargetRules.Contains(card.targetRule ?? string.Empty), card.id + ": luật mục tiêu không hỗ trợ.");
                        Require(effects.Count > 0 && effects.All(e => e.Trigger == "cast"), card.id + ": thiếu/sai hiệu ứng mưu kế.");
                        definitions.Add(new TacticDefinition(card.id, card.name, card.description, rarity, card.cost, card.targetRule, effects, faction));
                    }
                    else if (type == CardType.Weapon)
                    {
                        Require(card.id.StartsWith("W", StringComparison.Ordinal) && rarity == Rarity.Legendary && card.cost == 5, card.id + ": vũ khí phải là Huyền thoại giá 5.");
                        Require(effects.Count == 0, card.id + ": vũ khí dùng weaponAbility.");
                        var ability = ParseEnum<WeaponAbility>(card.weaponAbility, card.id + ": kỹ năng vũ khí");
                        definitions.Add(new WeaponDefinition(card.id, card.name, card.description, faction, card.requiredCharacterId, ability));
                    }
                    else
                    {
                        Require(card.id.StartsWith("B", StringComparison.Ordinal), card.id + ": sai nhóm mã bẫy.");
                        Require(Conditions.Contains(card.condition ?? string.Empty), card.id + ": điều kiện bẫy không hỗ trợ.");
                        Require(effects.Count > 0 && effects.All(e => e.Trigger == "trap"), card.id + ": thiếu/sai hiệu ứng bẫy.");
                        definitions.Add(new TrapDefinition(card.id, card.name, card.description, rarity, card.cost, card.condition, effects, faction));
                    }
                }
                foreach (var weapon in definitions.OfType<WeaponDefinition>())
                    Require(definitions.OfType<UnitDefinition>().Any(unit => unit.CharacterId == weapon.RequiredCharacterId && unit.Rarity == Rarity.Legendary), weapon.Id + ": mã tướng Huyền thoại không hợp lệ.");
                return new CardCatalog(definitions);
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                warning = "Không đọc được cards.json: " + ex.Message + " Đang dùng catalog 177 thẻ tích hợp.";
                return CardCatalog.CreateDefault();
            }
        }

        private static void ValidateInventory(CardDto[] cards)
        {
            int rowCount = cards?.Length ?? 0;
            var listedIds = (cards ?? Array.Empty<CardDto>()).Select(card => card?.id).ToArray();
            var foundIds = new HashSet<string>(listedIds, StringComparer.Ordinal);
            var missingIds = ExpectedCardIds.Where(id => !foundIds.Contains(id)).ToArray();
            if (rowCount == ExpectedCardIds.Length && missingIds.Length == 0) return;

            int matchedCount = ExpectedCardIds.Length - missingIds.Length;
            string report = $"Có {rowCount} mục, khớp {matchedCount}/{ExpectedCardIds.Length} mã thẻ thiết kế.";
            if (missingIds.Length > 0) report += " Thiếu mã " + string.Join(", ", missingIds) + ".";
            var unexpectedIds = foundIds.Where(id => !string.IsNullOrWhiteSpace(id))
                .Except(ExpectedCardIds, StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (unexpectedIds.Length > 0) report += " Mã ngoài danh sách " + string.Join(", ", unexpectedIds) + ".";
            var duplicateIds = listedIds.Where(id => !string.IsNullOrWhiteSpace(id))
                .GroupBy(id => id, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
            if (duplicateIds.Length > 0) report += " Trùng mã " + string.Join(", ", duplicateIds) + ".";
            throw new FormatException(report);
        }

        public static IReadOnlyList<DeckDefinition> LoadDecks(CardCatalog catalog, string streamingAssetsPath, out string warning)
        {
            warning = string.Empty;
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            try
            {
                var path = Path.Combine(streamingAssetsPath, "decks.json");
                var dto = JsonUtility.FromJson<DecksDto>(File.ReadAllText(path, Encoding.UTF8));
                Require(dto != null && dto.catalogVersion == CardCatalog.Version, "Phiên bản bộ mẫu không được hỗ trợ.");
                Require(dto.decks != null && dto.decks.Length == 5, "Cần đúng năm bộ mẫu.");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var decks = new List<DeckDefinition>();
                var validator = new DeckValidator(catalog);
                foreach (var item in dto.decks)
                {
                    Require(item != null && !string.IsNullOrWhiteSpace(item.id), "Thiếu mã bộ mẫu.");
                    Require(ids.Add(item.id), "Trùng mã bộ mẫu " + item.id + ".");
                    Require(!string.IsNullOrWhiteSpace(item.name), item.id + ": thiếu tên bộ mẫu.");
                    var deck = new DeckDefinition(item.id, item.name, item.cardIds);
                    var validation = validator.Validate(deck);
                    Require(validation.IsValid, item.id + ": " + validation.Message);
                    decks.Add(deck);
                }
                Require(new[] { "starter", "shu", "wei", "wu", "neutral" }.All(ids.Contains), "Thiếu mã bộ mẫu dùng trong chiến dịch.");
                var order = new[] { "starter", "shu", "wei", "wu", "neutral" };
                return Array.AsReadOnly(order.Select(id => decks.First(d => d.Id == id)).ToArray());
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                warning = "Không đọc được decks.json: " + ex.Message + " Đang dùng năm bộ mẫu tích hợp.";
                return SampleDecks.Create(catalog);
            }
        }

        private static IReadOnlyList<EffectSpec> ConvertEffects(CardDto card)
        {
            var effects = new List<EffectSpec>();
            foreach (var effect in card.effects ?? Array.Empty<EffectDto>())
            {
                Require(effect != null && Triggers.Contains(effect.trigger ?? string.Empty), card.id + ": thời điểm hiệu ứng không hỗ trợ.");
                Require(Operations.Contains(effect.operation ?? string.Empty), card.id + ": loại hiệu ứng không hỗ trợ.");
                Require(Targets.Contains(effect.target ?? string.Empty), card.id + ": mục tiêu hiệu ứng không hỗ trợ.");
                Require(effect.duration >= 0 && effect.duration <= 10, card.id + ": thời hạn hiệu ứng không hợp lệ.");
                Require(effect.amount >= -20 && effect.amount <= 30, card.id + ": trị số hiệu ứng không hợp lệ.");
                effects.Add(new EffectSpec(effect.trigger, effect.operation, effect.target, effect.amount, effect.duration));
            }
            return effects.AsReadOnly();
        }

        private static T ParseEnum<T>(string value, string label) where T : struct
        {
            if (value == null || !Enum.TryParse<T>(value, false, out var parsed) || !Enum.IsDefined(typeof(T), parsed))
                throw new FormatException(label + " không hợp lệ.");
            return parsed;
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new FormatException(message); }
        private static bool IsDataError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is FormatException || ex is System.Security.SecurityException || ex is NotSupportedException;
        }

        [Serializable] private sealed class CatalogDto { public string catalogVersion; public CardDto[] cards; }
        [Serializable] private sealed class CardDto
        {
            public string id, characterId, name, description, faction, rarity, type, role, targetRule, condition, requiredCharacterId, weaponAbility;
            public int cost, attack, health;
            public string[] keywords;
            public EffectDto[] effects;
        }
        [Serializable] private sealed class EffectDto { public string trigger, operation, target; public int amount, duration; }
        [Serializable] private sealed class DecksDto { public string catalogVersion; public DeckDto[] decks; }
        [Serializable] private sealed class DeckDto { public string id, name; public string[] cardIds; }
    }
}
