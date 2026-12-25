using System;
using System.Collections.Generic;
using System.Linq;

namespace TamQuoc.Core
{
    public sealed partial class BattleService
    {
        private sealed class EffectTarget
        {
            public PlayerState Player;
            public UnitInstance Unit;
            public EffectTarget(PlayerState player, UnitInstance unit = null) { Player = player; Unit = unit; }
        }
        private void RunEffects(CardDefinition definition, string trigger, PlayerState owner, UnitInstance source, ActionContext context)
        {
            if (source != null && source.IsSilenced) return;
            foreach (var effect in definition.Effects.Where(e => e.Trigger == trigger))
            {
                if (!IsPlaying) break;
                CardEffect resolver = CardEffect.FromDefinition(effect);
                if (resolver != null)
                {
                    var targets = ResolveTargets(effect.Target, owner, source, context);
                    resolver.Resolve(new EffectResolutionContext(amount => ApplyDamageGroup(owner, targets, amount), amount => ApplyHealing(targets, amount)));
                }
                else ResolveEffect(definition, effect, owner, source, context);
            }
        }
        private void ApplyDamageGroup(PlayerState owner, List<EffectTarget> targets, int amount)
        {
            foreach (var target in targets)
            {
                if (target.Unit != null)
                {
                    int actual = DealUnitDamage(target.Unit, amount);
                    if (actual > 0)
                        Emit(target.Unit.Definition.Name + " chịu " + actual + " sát thương kỹ năng.", "skill-damage",
                            damage: actual, counterDamage: target.Player.Id, card: target.Unit.Definition,
                            playerId: owner.Id, boardIndex: target.Unit.SlotIndex);
                }
                else if (target.Player.Id != owner.Id && GameRules.HasLivingDefenders(target.Player))
                    Emit("Quân phòng thủ chặn sát thương vào thành.");
                else
                {
                    int actual = Math.Min(Math.Max(0, target.Player.FortressHealth), Math.Max(0, amount));
                    target.Player.FortressHealth -= Math.Max(0, amount);
                    if (actual > 0)
                        Emit((target.Player.Id == 0 ? "Thành của bạn" : "Thành địch") + " chịu " + actual + " sát thương kỹ năng.",
                            "skill-damage", damage: actual, counterDamage: target.Player.Id, playerId: owner.Id, boardIndex: -1);
                }
            }
            CheckResult(); if (IsPlaying) ResolveDeaths();
        }
        private void ApplyHealing(List<EffectTarget> targets, int amount)
        {
            foreach (var target in targets)
            {
                if (target.Unit == null)
                {
                    int before = target.Player.FortressHealth;
                    HealFortress(target.Player, amount);
                    int actual = Math.Max(0, target.Player.FortressHealth - before);
                    if (actual > 0)
                        Emit((target.Player.Id == 0 ? "Thành của bạn" : "Thành địch") + " hồi +" + actual + " máu.",
                            "skill-heal", damage: actual, playerId: target.Player.Id, boardIndex: -1);
                }
                else if (target.Unit.Health > 0)
                {
                    int before = target.Unit.Health;
                    target.Unit.Health = Math.Min(target.Unit.MaxHealth, target.Unit.Health + Math.Max(0, amount));
                    int actual = Math.Max(0, target.Unit.Health - before);
                    if (actual > 0)
                        Emit(target.Unit.Definition.Name + " hồi +" + actual + " máu.",
                            "skill-heal", damage: actual, card: target.Unit.Definition, playerId: target.Player.Id, boardIndex: target.Unit.SlotIndex);
                }
            }
        }
        private void ResolveEffect(CardDefinition definition, EffectSpec effect, PlayerState owner, UnitInstance source, ActionContext context)
        {
            var enemy = State.Players[1 - owner.Id];
            if (effect.Operation == "draw") { for (int i = 0; i < effect.Amount && IsPlaying; i++) Draw(owner); return; }
            if (effect.Operation == "cancel_attack" || effect.Operation == "cancel_tactic") { if (context != null) context.Cancelled = true; return; }
            if (effect.Operation == "reduce_damage") { if (context != null) context.DamageReduction += effect.Amount; return; }
            if (effect.Operation == "protect_fortress") { owner.FortressProtected = true; return; }
            if (effect.Operation == "scout") { PreviewDraws(owner, effect.Amount); return; }
            if (effect.Operation == "summon")
            {
                var token = new UnitDefinition("token_militia", "", "Dân Binh", "Quân triệu hồi 1/1.", Faction.Neutral, Rarity.Common, 0, 1, 1);
                for (int i = 0; i < effect.Amount && owner.Board.Count < GameRules.BoardLimit; i++) owner.PlaceUnit(new UnitInstance(new CardInstance("token:" + (++nextInstance), token)) { IsToken = true });
                return;
            }
            if (effect.Operation == "destroy_hidden")
            {
                int knownRemoved = 0;
                foreach (var hidden in enemy.Hidden.OrderBy(h => h.Sequence).Take(effect.Amount).ToList())
                { knownRemoved++; enemy.MutableHidden.Remove(hidden); enemy.MutableDiscard.Add(hidden.Card); Emit("Lật và phá " + hidden.Card.Definition.Name + ".", "destroy_hidden"); }
                enemy.UnknownHiddenCount = Math.Max(0, enemy.UnknownHiddenCount - Math.Max(0, effect.Amount - knownRemoved));
                return;
            }
            if (effect.Operation == "return_dead")
            {
                var dead = context?.DeadAllies.Where(u => !u.IsToken).OrderByDescending(u => u.Definition.Cost).FirstOrDefault();
                if (dead != null && owner.TotalHandCount < GameRules.HandLimit)
                { var card = owner.Discard.FirstOrDefault(c => c.InstanceId == dead.InstanceId); if (card != null) { owner.MutableDiscard.Remove(card); owner.AddToHand(card); } }
                return;
            }
            List<EffectTarget> targets = ResolveTargets(effect.Target, owner, source, context);
            if (effect.Operation == "borrow_attack")
            {
                int amount = State.Players.SelectMany(p => p.Board).FirstOrDefault(u => u.InstanceId == context?.Command.TargetId)?.Attack ?? 0;
                ApplyDamageGroup(owner, targets, amount); return;
            }
            foreach (var target in targets)
            {
                var unit = target.Unit;
                if (unit == null || unit.Health <= 0 || !target.Player.Board.Contains(unit)) continue;
                switch (effect.Operation)
                {
                    case "shield":
                        bool legendaryUnit = definition is UnitDefinition && definition.Rarity == Rarity.Legendary && source != null;
                        if (legendaryUnit) unit.ShieldStacks = Math.Min(GameRules.ShieldLimit, unit.ShieldStacks + 1);
                        else if (unit.ShieldStacks == 0) unit.ShieldStacks = 1;
                        break;
                    case "buff":
                        int expiry = effect.Duration == 2 ? NearestOwnerEnd(target.Player.Id) : State.TurnNumber;
                        if (definition.Id == "B003") expiry = int.MinValue;
                        unit.Modifiers.Add(new TimedModifier { Kind = "attack", Amount = effect.Amount, ExpiresTurn = expiry }); break;
                    case "health_buff": unit.MaxHealth += effect.Amount; unit.Health += effect.Amount; break;
                    case "freeze": unit.IsFrozen = true; unit.FrozenThroughTurn = NearestOwnerEnd(target.Player.Id); break;
                    case "silence": unit.IsSilenced = true; unit.ShieldStacks = 0; unit.Modifiers.RemoveAll(m => m.Kind != "attack" && m.Kind != "max_health"); break;
                    case "poison": unit.PoisonTicks = Math.Max(1, effect.Duration); break;
                    case "burn": unit.BurnTicks = Math.Max(1, effect.Duration); break;
                    case "cleanse": unit.PoisonTicks = unit.BurnTicks = 0; unit.IsFrozen = false; unit.FrozenThroughTurn = -1; unit.Modifiers.RemoveAll(m => m.Kind == "attack" && m.Amount < 0); break;
                    case "lifesteal":
                    case "rush":
                    case "guard":
                        // Trap-granted Guard lasts until the defender's next turn starts.
                        unit.Modifiers.Add(new TimedModifier { Kind = effect.Operation, Amount = 1, ExpiresTurn = State.TurnNumber }); break;
                    case "bounce":
                        target.Player.MutableBoard.Remove(unit);
                        if (!unit.IsToken)
                        {
                            var card = unit.OriginalCard;
                            if (target.Player.TotalHandCount >= GameRules.HandLimit) { DiscardWeapon(target.Player, unit); target.Player.MutableDiscard.Add(card); }
                            else { unit.SlotIndex = -1; target.Player.WaitingUnits[unit.InstanceId] = unit; target.Player.AddToHand(card); }
                        }
                        break;
                }
            }
        }
        private static WeaponDefinition ActiveWeapon(UnitInstance unit)
            => unit.EquippedWeapon?.Definition as WeaponDefinition;

        private void ResolveWeaponOpening(PlayerState owner, UnitInstance unit)
        {
            var weapon = ActiveWeapon(unit);
            if (weapon == null) return;
            if (weapon.Ability == WeaponAbility.Rally)
            {
                foreach (var ally in owner.Board.Where(u => u != unit && u.Health > 0).OrderByDescending(u => u.Attack).ThenBy(u => u.SlotIndex).Take(2).ToList())
                {
                    ally.Modifiers.Add(new TimedModifier { Kind = "attack", Amount = 2, ExpiresTurn = State.TurnNumber });
                    ally.Modifiers.Add(new TimedModifier { Kind = "max_health", Amount = 2, ExpiresTurn = State.TurnNumber });
                    ally.MaxHealth += 2; ally.Health += 2;
                }
                Emit(weapon.Name + " tăng Công và Máu cho đồng minh đến hết vòng.", "weapon", card: weapon, playerId: owner.Id);
            }
            else if (weapon.Ability == WeaponAbility.FireFan)
            {
                var targets = State.Players[1 - owner.Id].Board.Where(u => u.Health > 0).Select(u => new { Unit = u, WasBurning = u.BurnTicks > 0 }).ToList();
                foreach (var target in targets)
                    if (target.WasBurning) DealUnitDamage(target.Unit, 2);
                    else target.Unit.BurnTicks = 2;
                Emit(weapon.Name + " thiêu đốt quân chưa cháy và gây 2 sát thương lên quân đã cháy.", "weapon", card: weapon, playerId: owner.Id);
                ResolveDeaths(); CheckResult();
            }
        }

        private void ResolveWeaponKill(ActionContext context, UnitInstance attacker, int overkill)
        {
            var weapon = ActiveWeapon(attacker);
            if (weapon == null) return;
            var candidates = context.Defender.Board.Where(u => u.Health > 0).ToList();
            UnitInstance target = null; int damage = 0;
            if (weapon.Ability == WeaponAbility.Cleave && overkill > 0 && candidates.Count > 0)
            { target = candidates[combatRandom.Next(candidates.Count)]; damage = overkill; }
            else if (weapon.Ability == WeaponAbility.KillStrike)
            { target = candidates.OrderBy(u => u.Health).ThenBy(u => u.SlotIndex).FirstOrDefault(); damage = 3; }
            if (target == null || damage <= 0) return;
            int actual = DealUnitDamage(target, damage);
            Emit(weapon.Name + " gây " + actual + " sát thương lên " + target.Definition.Name + ".", "weapon", actual, card: weapon, playerId: context.Actor.Id);
        }

        private void ExpireRoundModifiers(UnitInstance unit)
        {
            int healthBonus = unit.Modifiers.Where(m => m.Kind == "max_health" && m.ExpiresTurn <= State.TurnNumber).Sum(m => m.Amount);
            unit.Modifiers.RemoveAll(m => m.ExpiresTurn <= State.TurnNumber);
            unit.MaxHealth = Math.Max(1, unit.MaxHealth - healthBonus);
            unit.Health = Math.Min(unit.Health, unit.MaxHealth);
        }

        private int NearestOwnerEnd(int ownerId) => State.TurnNumber;
        private List<EffectTarget> ResolveTargets(string rule, PlayerState owner, UnitInstance source, ActionContext context)
        {
            var result = new List<EffectTarget>(); var enemy = State.Players[1 - owner.Id];
            Action<PlayerState, UnitInstance> add = (p, u) => { if (u != null && u.Health > 0 && p.Board.Contains(u)) result.Add(new EffectTarget(p, u)); };
            switch (rule)
            {
                case "self": add(owner, source); break;
                case "ally_all": foreach (var u in owner.Board.ToList()) add(owner, u); break;
                case "enemy_all": foreach (var u in enemy.Board.ToList()) add(enemy, u); break;
                case "ally_lowest_health":
                    var candidates = owner.Board.AsEnumerable();
                    if (context != null && context.Command != null && context.Command.PlayerId != owner.Id && context.TrapUsed && context.Tactic != null) candidates = candidates.Where(GameRules.HasRemovableStatus);
                    add(owner, candidates.OrderBy(u => u.Health).FirstOrDefault()); break;
                case "ally_highest_health": add(owner, owner.Board.OrderByDescending(u => u.Health).FirstOrDefault()); break;
                case "enemy_highest_attack": add(enemy, enemy.Board.OrderByDescending(u => u.Attack).ThenBy(u => u.Health).FirstOrDefault()); break;
                case "enemy_lowest_health": add(enemy, enemy.Board.OrderBy(u => u.Health).FirstOrDefault()); break;
                case "own_fortress": result.Add(new EffectTarget(owner)); break;
                case "enemy_fortress": result.Add(new EffectTarget(enemy)); break;
                case "chosen": AddById(context?.Command.TargetId, result); break;
                case "chosen2": AddById(context?.Command.SecondaryTargetId, result); break;
                case "attacker": add(enemy, context?.Attacker); break;
                case "defender": add(owner, context?.DefendingUnit); break;
                case "played_unit": add(enemy, context?.PlayedUnit); break;
                case "targeted_ally_lowest_health":
                    if (context != null) add(owner, owner.Board.Where(u => u.InstanceId == context.Command.TargetId || u.InstanceId == context.Command.SecondaryTargetId).OrderBy(u => u.Health).FirstOrDefault()); break;
            }
            return result;
        }
        private void AddById(string id, List<EffectTarget> targets)
        {
            if (string.IsNullOrEmpty(id)) return;
            foreach (var player in State.Players)
            {
                if (id == "fortress:" + player.Id) { targets.Add(new EffectTarget(player)); return; }
                var unit = player.Board.FirstOrDefault(u => u.InstanceId == id);
                if (unit != null && unit.Health > 0) { targets.Add(new EffectTarget(player, unit)); return; }
            }
        }
        private void TryTrap(string phase, ActionContext context)
        {
            if (!IsPlaying || context == null || context.TrapUsed) return;
            var owner = context.Defender;
            if (owner.Id == context.Actor.Id) return;
            var trap = owner.Hidden.Where(h => h.Armed && h.Card.Definition is TrapDefinition).OrderBy(h => h.Sequence)
                .FirstOrDefault(h => TrapMatches((TrapDefinition)h.Card.Definition, phase, context));
            if (trap == null) return;
            context.TrapUsed = true; owner.MutableHidden.Remove(trap); owner.MutableDiscard.Add(trap.Card);
            Emit("Bẫy kích hoạt: " + trap.Card.Definition.Name + ".", "trap", card: trap.Card.Definition, playerId: owner.Id);
            if (trap.Card.Definition.Id == "B015")
            {
                var target = owner.Board.Where(GameRules.HasRemovableStatus).OrderBy(u => u.Health).FirstOrDefault();
                if (target != null) { target.PoisonTicks = target.BurnTicks = 0; target.IsFrozen = false; target.Modifiers.RemoveAll(m => m.Kind == "attack" && m.Amount < 0); }
            }
            else RunEffects(trap.Card.Definition, "trap", owner, null, context);
            ResolveDeaths(); CheckResult();
        }
        private bool TrapMatches(TrapDefinition trap, string phase, ActionContext c)
        {
            bool condition = trap.Condition == phase;
            var targeted = c.Defender.Board.Where(u => u.InstanceId == c.Command.TargetId || u.InstanceId == c.Command.SecondaryTargetId).ToList();
            if (phase == "before_tactic") condition = trap.Condition == "before_tactic" || (trap.Condition == "before_targeted_tactic" && targeted.Count > 0) || (trap.Condition == "before_single_target_tactic" && targeted.Count == 1 && string.IsNullOrEmpty(c.Command.SecondaryTargetId));
            if (phase == "after_combat") condition = trap.Condition == "after_combat" || (trap.Condition == "after_combat_ally_died" && c.DeadAllies.Count > 0);
            if (!condition) return false;
            switch (trap.Id)
            {
                case "B004": return c.PlayedUnit != null && c.Actor.Board.Contains(c.PlayedUnit);
                case "B006": return c.DefendingUnit != null && c.DefendingUnit.ShieldStacks == 0;
                case "B007": return c.Attacker != null && c.DefendingUnit != null && c.Actor.Board.Contains(c.Attacker) && c.Defender.Board.Contains(c.DefendingUnit);
                case "B011": return c.FortressDamage > 0 && c.Defender.FortressHealth > 0;
                case "B013": case "B014": return c.Attacker != null && c.Actor.Board.Contains(c.Attacker);
                case "B015": return (c.Tactic != null || c.PlayedUnit != null) && c.Defender.Board.Any(GameRules.HasRemovableStatus);
                case "B017": case "B021": case "B024": return c.Actor.Board.Count >= 3;
                case "B018": return c.DefendingUnit != null && c.DefendingUnit.Health <= 3;
                case "B020": return c.PlayedUnit != null && c.Actor.Board.Contains(c.PlayedUnit) && c.PlayedUnit.Attack >= 4;
                case "B023": return c.DeadAllies.Count > 0;
                default: return true;
            }
        }
        private void CheckEnrage()
        {
            var boss = State.Boss;
            if (boss == null || boss.Enraged || State.Players[1].FortressHealth > 20 || State.Players[1].FortressHealth <= 0) return;
            boss.Enraged = true; Emit("Boss cuồng nộ!", "boss");
            if (boss.Id == "lu_bu") { foreach (var unit in State.Players[1].Board) if (unit.ShieldStacks == 0) unit.ShieldStacks = 1; }
            else if (boss.Id == "cao_cao") Draw(State.Players[1]);
            else if (boss.Id == "zhou_yu")
            { foreach (var unit in State.Players[0].Board.ToList()) DealUnitDamage(unit, 1); ResolveDeaths(); }
        }
        private void BossStartTurn()
        {
            var boss = State.Boss; if (boss == null) return;
            boss.TurnCounter++;
            if (boss.Id == "lu_bu")
            {
                var unit = State.Players[1].Board.OrderByDescending(u => u.Attack).FirstOrDefault();
                if (unit != null) { unit.Modifiers.Add(new TimedModifier { Kind = "attack", Amount = boss.Enraged ? 2 : 1, ExpiresTurn = State.TurnNumber }); Emit("Lữ Bố tăng Công cho " + unit.Definition.Name + ".", "boss"); }
            }
        }
        private void BossEndTurn()
        {
            var boss = State.Boss; if (boss == null || boss.TurnCounter == 0 || boss.TurnCounter % 3 != 0) return;
            if (boss.Id == "cao_cao")
            { foreach (var unit in State.Players[1].Board) unit.Health = Math.Min(unit.MaxHealth, unit.Health + (boss.Enraged ? 3 : 2)); Emit("Tào Tháo hồi phục toàn quân.", "boss"); }
            if (boss.Id == "zhou_yu")
            { foreach (var unit in State.Players[0].Board.OrderByDescending(u => u.Attack).Take(boss.Enraged ? 2 : 1)) unit.BurnTicks = 2; Emit("Chu Du thiêu đốt quân đối phương.", "boss"); }
        }
    }
}
