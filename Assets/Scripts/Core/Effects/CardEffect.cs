using System;

namespace TamQuoc.Core
{
    /// <summary>Small effect execution port: the battle owns target resolution and damage groups.</summary>
    public sealed class EffectResolutionContext
    {
        private readonly Action<int> damage;
        private readonly Action<int> heal;
        public EffectResolutionContext(Action<int> damage, Action<int> heal)
        { this.damage = damage ?? throw new ArgumentNullException(nameof(damage)); this.heal = heal ?? throw new ArgumentNullException(nameof(heal)); }
        public void Damage(int amount) => damage(amount);
        public void Heal(int amount) => heal(amount);
    }
    public abstract class CardEffect
    {
        public int Amount { get; }
        protected CardEffect(int amount) { Amount = Math.Max(0, amount); }
        public abstract void Resolve(EffectResolutionContext context);
        public static CardEffect FromDefinition(EffectSpec definition)
        {
            if (definition.Operation == "damage") return new DamageEffect(definition.Amount);
            if (definition.Operation == "heal") return new HealEffect(definition.Amount);
            return null;
        }
    }
    public sealed class DamageEffect : CardEffect
    {
        public DamageEffect(int amount) : base(amount) { }
        public override void Resolve(EffectResolutionContext context) => context.Damage(Amount);
    }
    public sealed class HealEffect : CardEffect
    {
        public HealEffect(int amount) : base(amount) { }
        public override void Resolve(EffectResolutionContext context) => context.Heal(Amount);
    }
}
