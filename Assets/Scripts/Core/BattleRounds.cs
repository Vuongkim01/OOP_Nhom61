using System;
using System.Linq;

namespace TamQuoc.Core
{
    public sealed partial class BattleService
    {
        private void StartRound()
        {
            if (!IsPlaying) return;
            // TurnNumber remains a two-ticks-per-round clock for existing timed modifiers.
            if (State.TurnNumber > 0) State.FirstPlayerId = 1 - State.FirstPlayerId;
            State.TurnNumber = State.TurnNumber == 0 ? 1 : State.TurnNumber + 2;
            State.Phase = BattlePhase.Preparation;
            State.CurrentPlayerId = State.FirstPlayerId;
            State.ActiveUnitId = "";
            var phase = GameRules.GetRoundPhase(State.RoundNumber);
            foreach (var player in State.Players) player.IsShopLocked = false;
            RefreshShops(GameRules.GetShopPhase(State.RoundNumber));
            foreach (var player in State.Players)
            {
                player.IsReady = false;
                player.LockedFormation.Clear(); State.PendingActions[player.Id].Clear();
                player.Supply = Math.Min(GameRules.SupplyLimit, player.Supply + phase.SupplyGrant);
                player.FortressProtected = false;
                foreach (var card in player.Hand)
                    if (card.UsableFromRound <= State.RoundNumber) card.UsableFromRound = 0;
                foreach (var unit in player.Board) { unit.HasActed = false; unit.IsSummoningSick = false; }
            }
            BossStartTurn();
            Emit("Vòng " + State.RoundNumber + " · Chuẩn bị. Hai bên xếp quân rồi xác nhận Sẵn sàng.", "phase");
        }

        private void Ready(PlayerState player)
        {
            player.IsReady = true;
            player.ScoutCards = Array.Empty<CardInstance>();
            player.LockedFormation.AddRange(Enumerable.Range(0, GameRules.BoardLimit).Select(slot => player.UnitAtSlot(slot)?.InstanceId ?? ""));
            foreach (var hidden in player.Hidden)
                if (hidden.Card.Definition.Type == CardType.Trap) hidden.Armed = true;
            Emit((player.Id == 0 ? "Bạn" : "Máy") + " đã Sẵn sàng.", "ready");
            if (State.Players.All(p => p.IsReady)) BeginCombat();
            else State.CurrentPlayerId = 1 - player.Id;
        }

        private void BeginCombat()
        {
            State.Phase = BattlePhase.OpeningSkills;
            Emit("Kỹ năng mở màn.", "phase");
            // Capture identities before any opening summon, bounce, death or board compaction.
            var formations = State.Players.Select(p => p.LockedFormation.ToArray()).ToArray();
            foreach (var player in State.Players)
            {
                State.PendingActions[player.Id].AddRange(formations[player.Id]);
                foreach (var unit in player.Board) unit.IsSummoningSick = false;
            }
            for (int slot = 0; slot < GameRules.BoardLimit && IsPlaying; slot++)
                for (int offset = 0; offset < 2 && IsPlaying; offset++)
                {
                    int id = (State.FirstPlayerId + offset) % 2;
                    if (slot >= formations[id].Length) continue;
                    var owner = State.Players[id];
                    var unit = owner.Board.FirstOrDefault(u => u.InstanceId == formations[id][slot] && u.Health > 0);
                    if (unit == null) continue;
                    State.CurrentPlayerId = id;
                    var context = new ActionContext
                    {
                        Command = new PlayCardCommand(id, unit.InstanceId), Actor = owner,
                        Defender = State.Players[1 - id], PlayedUnit = unit
                    };
                    bool activated = !unit.IsSilenced && unit.Definition.Effects.Any(e =>
                        e.Trigger == "combat_start" || (unit.PendingEnter && e.Trigger == "enter"));
                    var openingWeapon = ActiveWeapon(unit);
                    activated |= openingWeapon?.Ability == WeaponAbility.Rally || openingWeapon?.Ability == WeaponAbility.FireFan;
                    if (unit.PendingEnter)
                    {
                        unit.PendingEnter = false;
                        RunEffects(unit.Definition, "enter", owner, unit, context);
                        ResolveDeaths(); CheckResult();
                    }
                    if (IsPlaying && owner.Board.Contains(unit) && unit.Health > 0)
                        RunEffects(unit.Definition, "combat_start", owner, unit, context);
                    if (IsPlaying && owner.Board.Contains(unit) && unit.Health > 0) ResolveWeaponOpening(owner, unit);
                    if (IsPlaying && activated) TryTrap("after_enemy_action", context);
                    ResolveDeaths(); CheckResult();
                    FlushDeathReturns();
                }
            if (!IsPlaying) return;
            State.Phase = BattlePhase.Combat;
            Emit("Giao chiến luân phiên.", "phase");
            SelectNextActor(State.FirstPlayerId);
        }

        private void SelectNextActor(int preferredId)
        {
            State.ActiveUnitId = "";
            // Each side advances its own cursor. A dead B1 is skipped in favor of B2,
            // before returning to A2; units created after locking never enter this queue.
            for (int offset = 0; offset < 2; offset++)
            {
                int id = (preferredId + offset) % 2;
                var owner = State.Players[id];
                var queue = State.PendingActions[id];
                while (queue.Count > 0)
                {
                    string unitId = queue[0]; queue.RemoveAt(0);
                    var unit = owner.Board.FirstOrDefault(u => u.InstanceId == unitId && u.Health > 0);
                    if (unit == null || unit.HasActed) continue;
                    State.CurrentPlayerId = id; State.ActiveUnitId = unitId;
                    if (!unit.IsFrozen && GameRules.GetLegalActions(State, id).Any(c => c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal))
                    {
                        Emit("Đến lượt " + unit.Definition.Name + ".", "action", playerId: id,
                            boardIndex: unit.SlotIndex);
                        return;
                    }
                    unit.HasActed = true;
                }
            }
            FinishRound();
        }

        private void FinishRound()
        {
            State.Phase = BattlePhase.RoundEnd; State.ActiveUnitId = "";
            Emit("Kết thúc vòng " + State.RoundNumber + ".", "phase");
            foreach (var player in State.Players)
            {
                foreach (var unit in player.Board.ToList())
                    if (unit.BurnTicks > 0) { unit.BurnTicks--; DealUnitDamage(unit, 1); }
                ResolveDeaths(); CheckResult(); if (!IsPlaying) return;
                foreach (var unit in player.Board.ToList())
                    if (unit.PoisonTicks > 0) { unit.PoisonTicks--; DealUnitDamage(unit, 1); }
                ResolveDeaths(); CheckResult(); if (!IsPlaying) return;
            }
            BossEndTurn();
            ResolveDeaths(); CheckResult(); if (!IsPlaying) return;
            FlushDeathReturns();
            foreach (var unit in State.Players.SelectMany(p => p.Board.Concat(p.WaitingUnits.Values)))
            {
                ExpireRoundModifiers(unit);
                if (unit.IsFrozen && unit.FrozenThroughTurn <= State.TurnNumber) unit.IsFrozen = false;
            }
            StartRound();
        }
    }
}
