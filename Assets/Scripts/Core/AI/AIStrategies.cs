using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace TamQuoc.Core
{
    public interface IAIStrategy
    {
        IGameCommand ChooseAction(AIObservation observation);
    }

    /// <summary>The controller receives an observation, never the live battle service.</summary>
    public sealed class AIController
    {
        private readonly IAIStrategy strategy;
        public IAIStrategy Strategy { get { return strategy; } }

        public AIController(CardCatalog catalog, Difficulty difficulty, int seed = 42)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            switch (difficulty)
            {
                case Difficulty.Easy: strategy = new EasyAI(catalog, seed); break;
                case Difficulty.Normal: strategy = new NormalAI(catalog); break;
                case Difficulty.Hard: strategy = new HardAI(catalog); break;
                default: throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }

        public IGameCommand ChooseAction(AIObservation observation)
        {
            var action = strategy.ChooseAction(observation);
            if (action.Kind != CommandKind.EndTurn) return action;

            // Locks expire at the next round, so the AI no longer locks offers to save for later income.
            var own = observation.Own;
            if (observation.Phase == BattlePhase.Preparation && own.Supply > GameRules.ShopRollCost && own.Board.Count < GameRules.BoardLimit &&
                own.Hand.Count < GameRules.HandLimit && (observation.ReserveCount > 0 || own.Shop.Any(card => card != null)) &&
                !observation.LegalActions.Any(c => c.Kind == CommandKind.BuyCard))
            {
                var roll = observation.LegalActions.FirstOrDefault(c => c.Kind == CommandKind.RollShop);
                if (roll != null) return roll;
            }
            return action;
        }
    }

    public sealed class EasyAI : IAIStrategy
    {
        private readonly Random random;

        public EasyAI(CardCatalog catalog, int seed = 42)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            random = new Random(seed);
        }

        public IGameCommand ChooseAction(AIObservation observation)
        {
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            IReadOnlyList<IGameCommand> legal = NormalAI.DecisionActions(observation).ToArray();
            if (legal == null || legal.Count == 0) return new EndTurnCommand(observation.ViewerId);
            double total = 0;
            var weights = new double[legal.Count];
            for (int i = 0; i < legal.Count; i++)
            {
                weights[i] = Weight(legal[i], observation);
                total += weights[i];
            }
            double pick = random.NextDouble() * total;
            for (int i = 0; i < legal.Count; i++)
            {
                pick -= weights[i];
                if (pick < 0) return legal[i];
            }
            return legal[legal.Count - 1];
        }

        private static double Weight(IGameCommand command, AIObservation observation)
        {
            switch (command.Kind)
            {
                case CommandKind.EndTurn: return 0.04;
                case CommandKind.MoveUnit: return Math.Max(0, AIEvaluator.MoveImprovement(observation.Own, (MoveUnitCommand)command)) * 0.2;
                case CommandKind.ToggleShopLock: return 0;
                case CommandKind.RollShop: return 0;
                case CommandKind.BuyCard: return AIEvaluator.HandCardValue(observation.Own.Shop[((BuyCardCommand)command).SlotIndex]);
                case CommandKind.SellUnit: return observation.Own.Board.Count == 5 ? 0.04 : 0.001;
                case CommandKind.Attack: return 2.8;
                case CommandKind.Heal: return 2.5;
                case CommandKind.EquipWeapon: return 5;
                case CommandKind.PlayCard: return 3.5;
                case CommandKind.SetHidden: return 1.2;
                case CommandKind.RevealTactic: return 3.0;
                default: return 1.0;
            }
        }
    }

    public sealed class NormalAI : IAIStrategy
    {
        private readonly CardCatalog catalog;
        public NormalAI(CardCatalog catalog)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public IGameCommand ChooseAction(AIObservation observation)
        {
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            IGameCommand best = FindEndTurn(observation);
            double bestScore = double.NegativeInfinity;
            foreach (IGameCommand command in DecisionActions(observation))
            {
                if (command.Kind == CommandKind.ToggleShopLock || command.Kind == CommandKind.RollShop) continue;
                if (command is MoveUnitCommand move && AIEvaluator.MoveImprovement(observation.Own, move) <= 0) continue;
                BattleService simulation = BattleService.CreateSimulation(catalog, observation);
                ValidationResult result = simulation.Execute(command);
                if (!result.IsValid) continue;
                AIObservation next = simulation.GetObservation(observation.ViewerId);
                if (command.Kind == CommandKind.MoveUnit && AIEvaluator.Evaluate(next) <= AIEvaluator.Evaluate(observation)) continue;
                double score = AIEvaluator.Evaluate(next) + AIEvaluator.ActionPreference(command);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = command;
                }
            }
            return best;
        }

        internal static IGameCommand FindEndTurn(AIObservation observation)
        {
            return observation.LegalActions.FirstOrDefault(c => c.Kind == CommandKind.EndTurn)
                ?? DecisionActions(observation).FirstOrDefault() ?? new EndTurnCommand(observation.ViewerId);
        }
        internal static IEnumerable<IGameCommand> DecisionActions(AIObservation observation)
        {
            // Shopping is legal during combat, but the AI resolves an available unit action first.
            if (observation.Phase == BattlePhase.Combat && observation.LegalActions.Any(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal))
                return observation.LegalActions.Where(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal);
            return observation.LegalActions;
        }
    }

    /// <summary>
    /// Bounded beam search over a sanitized, public model of the current turn.
    /// Enemy offers, concealed cards and future draws from the shared reserve stay unknown.
    /// </summary>
    public sealed class HardAI : IAIStrategy
    {
        private readonly CardCatalog catalog;
        private readonly int nodeBudget;
        private readonly int maxDepth;
        private const int BeamWidth = 6;
        public int LastExpandedNodes { get; private set; }
        public int LastDepthReached { get; private set; }
        public int TimeBudgetMilliseconds { get; set; } = 70;

        public HardAI(CardCatalog catalog, int nodeBudget = 100, int depth = 3)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            if (nodeBudget < 1) throw new ArgumentOutOfRangeException(nameof(nodeBudget));
            if (depth < 1 || depth > 3) throw new ArgumentOutOfRangeException(nameof(depth));
            this.nodeBudget = Math.Min(nodeBudget, 1000);
            maxDepth = depth;
        }

        public IGameCommand ChooseAction(AIObservation observation)
        {
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            LastExpandedNodes = 0;
            LastDepthReached = 0;
            IGameCommand best = NormalAI.FindEndTurn(observation);
            if (observation.LegalActions.Count == 0) return best;
            double bestScore = double.NegativeInfinity;
            var frontier = new List<SearchNode> { new SearchNode(observation, null, AIEvaluator.Evaluate(observation), 0) };
            var clock = Stopwatch.StartNew();

            for (int depth = 1; depth <= maxDepth && frontier.Count > 0; depth++)
            {
                var children = new List<SearchNode>();
                int perNodeLimit = Math.Max(1, Math.Min(24, nodeBudget / Math.Max(1, maxDepth * frontier.Count)));
                foreach (SearchNode node in frontier)
                {
                    if (node.Observation.Result != BattleResult.InProgress ||
                        node.Observation.CurrentPlayerId != observation.ViewerId) continue;
                    // Stable ordering ensures identical observations produce the same branch order.
                    foreach (IGameCommand command in OrderActions(node.Observation).Take(perNodeLimit))
                    {
                        if (LastExpandedNodes >= nodeBudget ||
                            (LastExpandedNodes > 0 && clock.ElapsedMilliseconds >= Math.Max(1, TimeBudgetMilliseconds)))
                            return best;
                        BattleService simulation = BattleService.CreateSimulation(catalog, node.Observation);
                        ValidationResult executed = simulation.Execute(command);
                        LastExpandedNodes++;
                        if (!executed.IsValid) continue;
                        AIObservation next = simulation.GetObservation(observation.ViewerId);
                        if (command.Kind == CommandKind.MoveUnit && AIEvaluator.Evaluate(next) <= AIEvaluator.Evaluate(node.Observation)) continue;
                        IGameCommand first = node.First ?? command;
                        double score = AIEvaluator.Evaluate(next)
                            + AIEvaluator.ActionPreference(first) - 0.012 * (depth - 1);
                        LastDepthReached = Math.Max(LastDepthReached, depth);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = first;
                        }
                        if (AIEvaluator.IsOwnWin(next)) return first;
                        if (next.Result == BattleResult.InProgress && next.CurrentPlayerId == observation.ViewerId)
                            children.Add(new SearchNode(next, first, score, depth));
                    }
                }
                // Keep readiness transitions in the beam so immediate combat outcomes can be searched.
                frontier = children.OrderByDescending(n => n.Observation.Phase == BattlePhase.Combat)
                    .ThenByDescending(n => n.Score).Take(BeamWidth).ToList();
            }
            return best;
        }

        private static IEnumerable<IGameCommand> OrderActions(AIObservation observation)
        {
            // Round-robin sources so a board's many attack targets cannot starve spells.
            var ordered = NormalAI.DecisionActions(observation).Where(c => c.Kind != CommandKind.ToggleShopLock && c.Kind != CommandKind.RollShop)
                .Where(c => !(c is MoveUnitCommand move) || AIEvaluator.MoveImprovement(observation.Own, move) > 0)
                .OrderByDescending(c => QuickPriority(c, observation))
                .ThenBy(c => c.SourceId, StringComparer.Ordinal)
                .ThenBy(c => c.TargetId, StringComparer.Ordinal)
                .ThenBy(c => c.SecondaryTargetId, StringComparer.Ordinal).ToList();
            var groups = ordered.GroupBy(c => c.Kind + ":" + c.SourceId)
                .Select(g => new Queue<IGameCommand>(g)).ToList();
            while (groups.Any(g => g.Count > 0))
                foreach (Queue<IGameCommand> group in groups)
                    if (group.Count > 0) yield return group.Dequeue();
        }

        private static double QuickPriority(IGameCommand command, AIObservation observation)
        {
            if (command.Kind == CommandKind.EndTurn && observation.Phase == BattlePhase.Preparation) return 5;
            if (command.Kind == CommandKind.Attack)
            {
                UnitInstance attacker = observation.Own.Board.FirstOrDefault(u => u.InstanceId == command.SourceId);
                if (command.TargetId == "fortress:" + observation.Opponent.Id)
                    return attacker != null && attacker.Attack >= observation.Opponent.FortressHealth ? 10000 : 10;
                return 8;
            }
            if (command.Kind == CommandKind.PlayCard || command.Kind == CommandKind.RevealTactic) return 7;
            if (command.Kind == CommandKind.EquipWeapon) return 7.5;
            if (command.Kind == CommandKind.Heal) return 6;
            if (command is BuyCardCommand buy) return 4 + AIEvaluator.HandCardValue(observation.Own.Shop[buy.SlotIndex]);
            if (command.Kind == CommandKind.SetHidden) return 3;
            if (command.Kind == CommandKind.SellUnit) return 1;
            return 0;
        }

        private sealed class SearchNode
        {
            public readonly AIObservation Observation;
            public readonly IGameCommand First;
            public readonly double Score;
            public readonly int Depth;
            public SearchNode(AIObservation observation, IGameCommand first, double score, int depth)
            { Observation = observation; First = first; Score = score; Depth = depth; }
        }
    }

    public static class AIEvaluator
    {
        public static bool IsOwnWin(AIObservation observation)
        {
            return (observation.ViewerId == 0 && observation.Result == BattleResult.PlayerWin) ||
                (observation.ViewerId == 1 && observation.Result == BattleResult.AiWin);
        }

        public static double Evaluate(AIObservation observation)
        {
            if (IsOwnWin(observation)) return 100000;
            if (observation.Result != BattleResult.InProgress)
                return observation.Result == BattleResult.Draw ? -500 : -100000;
            PlayerState own = observation.Own;
            PlayerState enemy = observation.Opponent;
            double score = (own.FortressHealth - enemy.FortressHealth) * 1.7;
            score += own.Board.Sum(UnitValue) - enemy.Board.Sum(UnitValue);
            score += own.Board.Sum(PositionValue) - enemy.Board.Sum(PositionValue);
            score += own.Hand.Sum(HandCardValue) - observation.OpponentHandCount * 0.9;
            score += own.Hidden.Sum(h => 1.25 + 0.12 * h.Card.Cost) - observation.OpponentHiddenCount * 1.4;
            score += own.Supply * 0.025;
            if (own.FortressHealth <= 8) score -= (9 - own.FortressHealth) * 0.8;
            if (enemy.FortressHealth <= 8) score += (9 - enemy.FortressHealth) * 0.8;
            return score;
        }

        private static double PositionValue(UnitInstance unit) => PositionValueAt(unit, unit.IsFrontline);
        private static double PositionValueAt(UnitInstance unit, bool front)
        {
            if (unit == null) return 0;
            if (unit.Definition.Role == UnitRole.Healer) return front ? -0.8 : 0.8;
            if (unit.HasGuard) return front ? 0.45 : 0;
            return 0;
        }
        internal static double MoveImprovement(PlayerState owner, MoveUnitCommand command)
        {
            if (command.Destination != FormationZone.Board) return 0;
            if (owner.Hand.Any(c => c.InstanceId == command.SourceId) && owner.UnitAtSlot(command.SlotIndex) == null) return 0;
            var unit = owner.Board.FirstOrDefault(u => u.InstanceId == command.SourceId);
            if (unit == null)
            {
                var card = owner.Hand.FirstOrDefault(c => c.InstanceId == command.SourceId);
                if (!(card?.Definition is UnitDefinition)) return 0;
                var incoming = owner.WaitingUnit(card.InstanceId) ?? new UnitInstance(card);
                var previous = owner.UnitAtSlot(command.SlotIndex);
                return UnitValue(incoming) + PositionValueAt(incoming, GameRules.IsFrontlineSlot(command.SlotIndex)) - HandCardValue(card)
                    + (previous == null ? 0 : HandCardValue(previous.OriginalCard) - UnitValue(previous) - PositionValue(previous));
            }
            var displaced = owner.UnitAtSlot(command.SlotIndex);
            return PositionValueAt(unit, GameRules.IsFrontlineSlot(command.SlotIndex)) - PositionValue(unit)
                + (displaced == null ? 0 : PositionValueAt(displaced, unit.IsFrontline) - PositionValue(displaced));
        }

        private static double UnitValue(UnitInstance unit)
        {
            double value = 1.8 + unit.Attack * 1.1 + unit.Health * 0.67 + unit.ShieldStacks * 1.6;
            if (unit.EquippedWeapon != null) value += 5;
            if (unit.HasGuard) value += 1.1;
            if (unit.HasLifesteal) value += 0.7;
            if (unit.Definition.Role == UnitRole.Healer && !unit.IsSilenced) value += 0.7;
            if (unit.IsFrozen) value -= Math.Min(2.5, unit.Attack * 0.4);
            if (unit.IsSilenced && unit.Definition.Role == UnitRole.Healer) value -= 1.5;
            value -= Math.Min(unit.Health, unit.PoisonTicks + unit.BurnTicks) * 0.35;
            if (unit.IsSummoningSick) value -= 0.15;
            return value;
        }

        internal static double HandCardValue(CardInstance card)
        {
            if (card.Definition is UnitDefinition unit) return 0.7 + unit.Attack * 0.16 + unit.Health * 0.08;
            return 0.9;
        }

        internal static double ActionPreference(IGameCommand command)
        {
            if (command.Kind == CommandKind.EndTurn) return -0.08;
            if (command.Kind == CommandKind.MoveUnit) return -0.2;
            if (command.Kind == CommandKind.SellUnit) return -0.03;
            return 0;
        }
    }
}
