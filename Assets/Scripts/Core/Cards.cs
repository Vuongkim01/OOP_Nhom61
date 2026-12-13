using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TamQuoc.Core
{
    public enum Faction { Shu, Wei, Wu, Neutral }
    // Preserve existing serialized values. GameRules.RaritiesInOrder defines gameplay and display order.
    public enum Rarity { Common = 0, Rare = 1, Epic = 2, Legendary = 3, Soldier = 4 }
    public enum CardType { Unit, Tactic, Trap, Weapon }
    public enum WeaponAbility { Cleave, Rally, FireFan, KillStrike }
    public enum UnitRole { Combat, Healer }
    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>Immutable, serializable-in-an-adapter instruction consumed by shared effect handlers.</summary>
    public sealed class EffectSpec
    {
        public string Trigger { get; }
        public string Operation { get; }
        public string Target { get; }
        public int Amount { get; }
        public int Duration { get; }

        public EffectSpec(string trigger, string operation, string target, int amount = 0, int duration = 0)
        {
            Trigger = trigger ?? string.Empty;
            Operation = operation ?? string.Empty;
            Target = target ?? string.Empty;
            Amount = amount;
            Duration = duration;
        }
    }

    /// <summary>A shared card template. Battle-specific damage and modifiers belong to instances.</summary>
    public abstract class CardDefinition
    {
        public string Id { get; }
        public string CharacterId { get; }
        public string Name { get; }
        public string Description { get; }
        public Faction Faction { get; }
        public Rarity Rarity { get; }
        public CardType Type { get; }
        public int Cost { get; }
        public IReadOnlyList<EffectSpec> Effects { get; }

        protected CardDefinition(string id, string characterId, string name, string description,
            Faction faction, Rarity rarity, CardType type, int cost, IEnumerable<EffectSpec> effects)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Mã thẻ không được trống.", nameof(id));
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Tên thẻ không được trống.", nameof(name));
            if (cost < 0 || cost > 10) throw new ArgumentOutOfRangeException(nameof(cost));
            Id = id;
            CharacterId = characterId ?? string.Empty;
            Name = name;
            Description = description ?? string.Empty;
            Faction = faction;
            Rarity = rarity;
            Type = type;
            Cost = cost;
            Effects = new ReadOnlyCollection<EffectSpec>((effects ?? Enumerable.Empty<EffectSpec>()).ToArray());
        }

        public virtual ValidationResult Validate()
        {
            if (!Enum.IsDefined(typeof(Faction), Faction) || !Enum.IsDefined(typeof(Rarity), Rarity))
                return ValidationResult.Failure("Phe hoặc bậc thẻ không hợp lệ.");
            if (Rarity == Rarity.Soldier && Type != CardType.Unit)
                return ValidationResult.Failure("Bậc Lính chỉ dành cho quân.");
            if (Effects.Any(e => e == null || string.IsNullOrEmpty(e.Operation)))
                return ValidationResult.Failure("Thẻ có hiệu ứng không hợp lệ.");
            return ValidationResult.Success();
        }
    }

    public sealed class UnitDefinition : CardDefinition
    {
        public int Attack { get; }
        public int Health { get; }
        public UnitRole Role { get; }
        public IReadOnlyList<string> Keywords { get; }

        public UnitDefinition(string id, string characterId, string name, string description,
            Faction faction, Rarity rarity, int cost, int attack, int health,
            UnitRole role = UnitRole.Combat, IEnumerable<string> keywords = null, IEnumerable<EffectSpec> effects = null)
            : base(id, characterId, name, description, faction, rarity, CardType.Unit, cost, effects)
        {
            if (attack < 0) throw new ArgumentOutOfRangeException(nameof(attack));
            if (health < 1) throw new ArgumentOutOfRangeException(nameof(health));
            Attack = attack;
            Health = health;
            Role = role;
            Keywords = new ReadOnlyCollection<string>((keywords ?? Enumerable.Empty<string>()).Distinct().ToArray());
        }

        public override ValidationResult Validate()
        {
            var common = base.Validate();
            if (!common.IsValid) return common;
            if (Rarity == Rarity.Soldier && (CharacterId.Length != 0 || Role != UnitRole.Combat || Keywords.Count != 0 || Effects.Count != 0))
                return ValidationResult.Failure("Lính là quân vô danh và không có kỹ năng.");
            if (Role == UnitRole.Healer && Keywords.Any(k => k == "rush" || k == "lifesteal"))
                return ValidationResult.Failure("Tướng trị liệu không nhận từ khóa đánh thường.");
            return ValidationResult.Success();
        }
    }

    public sealed class TacticDefinition : CardDefinition
    {
        public string TargetRule { get; }
        public TacticDefinition(string id, string name, string description, Rarity rarity, int cost,
            string targetRule, IEnumerable<EffectSpec> effects = null, Faction faction = Faction.Neutral)
            : base(id, string.Empty, name, description, faction, rarity, CardType.Tactic, cost, effects)
        { TargetRule = targetRule ?? "none"; }
    }

    public sealed class TrapDefinition : CardDefinition
    {
        public string Condition { get; }
        public TrapDefinition(string id, string name, string description, Rarity rarity, int cost,
            string condition, IEnumerable<EffectSpec> effects = null, Faction faction = Faction.Neutral)
            : base(id, string.Empty, name, description, faction, rarity, CardType.Trap, cost, effects)
        { Condition = condition ?? string.Empty; }
    }

    public sealed class WeaponDefinition : CardDefinition
    {
        public string RequiredCharacterId { get; }
        public WeaponAbility Ability { get; }
        public WeaponDefinition(string id, string name, string description, Faction faction, string requiredCharacterId, WeaponAbility ability)
            : base(id, string.Empty, name, description, faction, Rarity.Legendary, CardType.Weapon, 5, null)
        { RequiredCharacterId = requiredCharacterId ?? string.Empty; Ability = ability; }
        public override ValidationResult Validate()
        {
            var result = base.Validate();
            if (!result.IsValid) return result;
            return !string.IsNullOrWhiteSpace(RequiredCharacterId) && Enum.IsDefined(typeof(WeaponAbility), Ability)
                ? ValidationResult.Success() : ValidationResult.Failure("Vũ khí thiếu mã tướng hoặc hiệu ứng hợp lệ.");
        }
    }
}
