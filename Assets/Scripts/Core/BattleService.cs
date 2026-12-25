using System;
using System.Collections.Generic;
using System.Linq;

namespace TamQuoc.Core
{
    /// <summary>Deterministic, presentation-independent application service for one card battle.</summary>
    public sealed partial class BattleService : IBattleCommandReceiver
    {
        private readonly Random reserveRandom;
        private readonly Random shopLayoutRandom;
        private readonly Random combatRandom;
        private readonly Queue<int> previewedDrawSeeds = new Queue<int>();
        private readonly List<DeathReturn> pendingDeathReturns = new List<DeathReturn>();
        private int nextInstance, nextHidden;
        private bool resolvingDeaths, dispatchAuthorized, receiverClaimed;
        private IGameCommand dispatchingCommand;
        public BattleState State { get; }
        public event Action<BattleEvent> EventRaised;

        public BattleService(CardCatalog catalog, BattleSetup setup)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            reserveRandom = new Random(setup.Seed);
            combatRandom = new Random(setup.Seed ^ 741973);
            shopLayoutRandom = new Random(reserveRandom.Next());
            State = new BattleState { BattleId = Guid.NewGuid().ToString("N"), StageId = setup.StageId, Difficulty = setup.Difficulty, CurrentPlayerId = 0, FirstPlayerId = new Random(setup.Seed ^ 1374772973).Next(2), TurnNumber = 0, Phase = BattlePhase.Preparation, Result = BattleResult.InProgress, Boss = string.IsNullOrEmpty(setup.BossId) ? null : new BossState(setup.BossId) };
            State.MutablePlayers.Add(new PlayerState(0)); State.MutablePlayers.Add(new PlayerState(1, setup.EnemyHealth));
            foreach (var card in catalog.Cards.OrderBy(card => card.Id, StringComparer.Ordinal))
                for (int copy = 0; copy < GameRules.GetCopiesPerCard(card.Rarity); copy++)
                    State.MutableReserve.Add(new CardInstance("card:" + (++nextInstance), card));
            StartRound();
        }
        private BattleService(AIObservation observation)
        {
            combatRandom = new Random(0);
            State = new BattleState { BattleId = "simulation", StageId = "simulation", CurrentPlayerId = observation.CurrentPlayerId, TurnNumber = observation.TurnNumber, Phase = observation.Phase, Result = observation.Result, Boss = observation.Boss?.Copy(), UnknownReserveCount = observation.ReserveCount };
            State.ActiveUnitId = observation.ActiveUnitId; State.FirstPlayerId = observation.FirstPlayerId;
            for (int i = 0; i < 2; i++) State.PendingActions[i].AddRange(observation.PendingActions[i]);
            var players = new PlayerState[2]; players[observation.ViewerId] = observation.Own.Copy(true); players[1 - observation.ViewerId] = observation.Opponent.Copy(false);
            State.MutablePlayers.AddRange(players);
            nextInstance = Math.Max(100000, players.SelectMany(p => p.Hand.Select(c => c.InstanceId).Concat(p.Board.Select(u => u.InstanceId)).Concat(p.Hidden.Select(h => h.Card.InstanceId)).Concat(p.Discard.Select(c => c.InstanceId)).Concat(p.Shop.Where(c => c != null).Select(c => c.InstanceId)))
                .Select(id => { int value; return int.TryParse(id.Substring(id.LastIndexOf(':') + 1), out value) ? value : 0; }).DefaultIfEmpty(0).Max());
            players[1 - observation.ViewerId].UnknownHandCount = observation.OpponentHandCount;
            players[1 - observation.ViewerId].UnknownHiddenCount = observation.OpponentHiddenCount;
            nextHidden = players.SelectMany(p => p.Hidden).Select(h => h.Sequence).DefaultIfEmpty(0).Max();
        }
        public static BattleService CreateSimulation(CardCatalog catalog, AIObservation observation)
        {
            if (catalog == null || observation == null) throw new ArgumentNullException(catalog == null ? nameof(catalog) : nameof(observation));
            return new BattleService(observation);
        }
        public static BattleService CloneForSimulation(CardCatalog catalog, AIObservation observation) => CreateSimulation(catalog, observation);

        private void Emit(string message, string kind = "info", int damage = 0, int counterDamage = 0,
            CardDefinition card = null, int playerId = -1, int boardIndex = -1)
            => EventRaised?.Invoke(new BattleEvent(message, kind, damage, counterDamage, card, playerId, boardIndex));

        public IReadOnlyList<IGameCommand> GetLegalActions(int playerId) => GameRules.GetLegalActions(State, playerId);
        public AIObservation GetObservation(int viewerId)
        {
            if (viewerId < 0 || viewerId > 1) throw new ArgumentOutOfRangeException(nameof(viewerId));
            var enemy = State.Players[1 - viewerId];
            var observation = new AIObservation { ActiveUnitId = State.ActiveUnitId, FirstPlayerId = State.FirstPlayerId, ViewerId = viewerId, CurrentPlayerId = State.CurrentPlayerId, TurnNumber = State.TurnNumber, Own = State.Players[viewerId].Copy(true), Opponent = enemy.Copy(false), OpponentHandCount = enemy.TotalHandCount, OpponentHiddenCount = enemy.TotalHiddenCount, ReserveCount = State.ReserveCount, LegalActions = GetLegalActions(viewerId), Phase = State.Phase, Result = State.Result, Boss = State.Boss?.Copy() };
            for (int i = 0; i < 2; i++) observation.PendingActions[i].AddRange(State.PendingActions[i]);
            return observation;
        }

        public ValidationResult Execute(IGameCommand command)
        {
            if (dispatchAuthorized) return ValidationResult.Failure("Đang xử lý một hành động khác.");
            ValidationResult validation = GameRules.Validate(State, command);
            if (!validation.IsValid) return validation;
            dispatchAuthorized = true; receiverClaimed = false; dispatchingCommand = command;
            try
            {
                // Virtual dispatch chooses a typed receiver; enum values are for UI and validation.
                command.Dispatch(this);
                ResolveDeaths(); CheckResult();
                FlushDeathReturns();
                foreach (var unit in State.Players.SelectMany(p => p.Board)) unit.Modifiers.RemoveAll(m => m.ExpiresTurn == int.MinValue);
                if (IsPlaying && State.Phase == BattlePhase.Combat &&
                    (command.Kind == CommandKind.Attack || command.Kind == CommandKind.Heal))
                    SelectNextActor(1 - command.PlayerId);
                return ValidationResult.Success();
            }
            finally { FlushDeathReturns(); dispatchAuthorized = false; dispatchingCommand = null; }
        }
        private void EnsureDispatch(IGameCommand command)
        {
            if (!dispatchAuthorized || receiverClaimed || !ReferenceEquals(command, dispatchingCommand)) throw new InvalidOperationException("Phải gửi lệnh qua Execute để kiểm tra luật.");
            receiverClaimed = true;
        }
        private ActionContext ContextFor(IGameCommand command) => new ActionContext { Command = command, Actor = State.Players[command.PlayerId], Defender = State.Players[1 - command.PlayerId] };
        void IBattleCommandReceiver.Receive(EndTurnCommand command) { EnsureDispatch(command); Ready(State.Players[command.PlayerId]); }
        void IBattleCommandReceiver.Receive(BuyCardCommand command)
        {
            EnsureDispatch(command);
            var player = State.Players[command.PlayerId];
            var card = player.MutableShop[command.SlotIndex];
            player.Supply -= card.Cost;
            player.MutableShop[command.SlotIndex] = null;
            card.PurchasePrice = card.Cost;
            if (State.Phase != BattlePhase.Preparation || player.IsReady) card.UsableFromRound = State.RoundNumber + 1;
            player.AddToHand(card);
            Emit(player.Id == 0 ? "Bạn mua " + card.Definition.Name + " với " + card.Cost + " quân lương." : "Địch mua một lá.", "buy", card: card.Definition, playerId: player.Id);
        }
        void IBattleCommandReceiver.Receive(ToggleShopLockCommand command)
        {
            EnsureDispatch(command);
            var player = State.Players[command.PlayerId];
            player.IsShopLocked = !player.IsShopLocked;
            Emit((player.Id == 0 ? "Bạn " : "Địch ") + (player.IsShopLocked ? "khóa dãy mua." : "bỏ khóa dãy mua."), "shop-lock");
        }
        void IBattleCommandReceiver.Receive(RollShopCommand command)
        {
            EnsureDispatch(command);
            var player = State.Players[command.PlayerId];
            player.Supply -= GameRules.ShopRollCost;
            player.IsShopLocked = false;
            ReturnShopOffers(player);

            var phase = GameRules.GetShopPhase(State.RoundNumber);
            int specialSlot = ChooseSpecialSlot();
            for (int slot = 0; slot < GameRules.ShopSize; slot++) DealShopSlot(player, slot, specialSlot, phase);
            Emit((player.Id == 0 ? "Bạn" : "Địch") + " Roll dãy mua với " + GameRules.ShopRollCost + " quân lương.", "shop-roll", playerId: player.Id);
        }
        void IBattleCommandReceiver.Receive(EquipWeaponCommand command)
        {
            EnsureDispatch(command); var owner = State.Players[command.PlayerId];
            var weapon = owner.Hand.First(c => c.InstanceId == command.SourceId);
            var unit = owner.Board.First(u => u.InstanceId == command.TargetId);
            owner.MutableHand.Remove(weapon); weapon.HandSlot = -1; unit.EquippedWeapon = weapon;
            Emit("Gắn " + weapon.Definition.Name + " cho " + unit.Definition.Name + ".", "equip", card: weapon.Definition, playerId: owner.Id);
        }
        private void DiscardWeapon(PlayerState owner, UnitInstance unit)
        {
            if (unit.EquippedWeapon == null) return;
            owner.MutableDiscard.Add(unit.EquippedWeapon); unit.EquippedWeapon = null;
        }
        void IBattleCommandReceiver.Receive(MoveUnitCommand command)
        {
            EnsureDispatch(command);
            var own = State.Players[command.PlayerId];
            var unit = own.Board.FirstOrDefault(u => u.InstanceId == command.SourceId);
            if (command.Destination == FormationZone.Waiting)
            {
                SendToWaiting(own, unit, command.SlotIndex);
            }
            else if (unit != null)
            {
                var displaced = own.UnitAtSlot(command.SlotIndex);
                if (displaced != null) displaced.SlotIndex = unit.SlotIndex;
                unit.SlotIndex = command.SlotIndex; own.SortBoard();
            }
            else
            {
                var card = own.Hand.First(c => c.InstanceId == command.SourceId);
                int waitingSlot = card.HandSlot;
                var displaced = own.UnitAtSlot(command.SlotIndex);
                own.MutableHand.Remove(card);
                if (displaced != null) SendToWaiting(own, displaced, waitingSlot);
                var deployed = TakeWaitingUnit(own, card);
                own.PlaceUnit(deployed, command.SlotIndex);
                var context = new ActionContext { Command = command, Actor = own, Defender = State.Players[1 - own.Id], PlayedUnit = deployed };
                TryTrap("after_unit_play", context); if (IsPlaying) TryTrap("after_enemy_action", context);
            }
            Emit("Cập nhật đội hình.", "move");
        }
        private void SendToWaiting(PlayerState owner, UnitInstance unit, int slot)
        {
            owner.MutableBoard.Remove(unit); unit.SlotIndex = -1;
            owner.WaitingUnits[unit.InstanceId] = unit;
            owner.AddToHand(unit.OriginalCard, slot);
        }
        private UnitInstance TakeWaitingUnit(PlayerState owner, CardInstance card)
        {
            var unit = owner.WaitingUnit(card.InstanceId) ?? new UnitInstance(card);
            owner.WaitingUnits.Remove(card.InstanceId); card.HandSlot = -1;
            unit.PendingEnter = true; unit.IsSummoningSick = true; unit.HasActed = false;
            return unit;
        }
        void IBattleCommandReceiver.Receive(AttackCommand command) { EnsureDispatch(command); ResolveAttack(ContextFor(command)); }
        void IBattleCommandReceiver.Receive(PlayCardCommand command) { EnsureDispatch(command); PlayCard(command, false); }
        void IBattleCommandReceiver.Receive(RevealTacticCommand command) { EnsureDispatch(command); PlayCard(command, true); }
        void IBattleCommandReceiver.Receive(SellUnitCommand command)
        {
            EnsureDispatch(command); var own = State.Players[command.PlayerId];
            var unit = own.Board.FirstOrDefault(u => u.InstanceId == command.SourceId);
            var card = unit?.OriginalCard ?? own.Hand.First(c => c.InstanceId == command.SourceId);
            int proceeds = GameRules.GetSaleValue(own, card);
            if (unit != null) { DiscardWeapon(own, unit); own.MutableBoard.Remove(unit); unit.SlotIndex = -1; }
            else { var waiting = own.WaitingUnit(card.InstanceId); if (waiting != null) DiscardWeapon(own, waiting); own.MutableHand.Remove(card); own.WaitingUnits.Remove(card.InstanceId); }
            card.HandSlot = -1; own.MutableDiscard.Add(card); own.Supply += proceeds;
            Emit("Bán " + card.Definition.Name + ": nhận " + proceeds + " quân lương.", "sell", damage: proceeds, card: card.Definition, playerId: own.Id);
        }
        void IBattleCommandReceiver.Receive(HealCommand command)
        {
            EnsureDispatch(command); var own = State.Players[command.PlayerId];
            var healer = own.Board.First(u => u.InstanceId == command.SourceId); var patient = own.Board.First(u => u.InstanceId == command.TargetId);
            healer.HasActed = true; int healed = Math.Min(healer.Attack, patient.MaxHealth - patient.Health); patient.Health += healed;
            Emit(healer.Definition.Name + " trị liệu " + patient.Definition.Name + " +" + healed + " máu.", "heal", damage: healed, card: healer.Definition, playerId: own.Id, boardIndex: patient.SlotIndex);
        }
        void IBattleCommandReceiver.Receive(SetHiddenCardCommand command)
        {
            EnsureDispatch(command); var own = State.Players[command.PlayerId];
            var set = own.Hand.First(c => c.InstanceId == command.SourceId); own.MutableHand.Remove(set);
            own.MutableHidden.Add(new HiddenCardState(set, State.TurnNumber, ++nextHidden));
            Emit("Bên " + (own.Id == 0 ? "bạn" : "máy") + " đặt một lá úp.", "hidden");
        }
        private void PlayCard(IGameCommand command, bool reveal)
        {
            var context = ContextFor(command); var own = context.Actor; CardInstance played;
            if (reveal) { var hidden = own.Hidden.First(h => h.Card.InstanceId == command.SourceId); played = hidden.Card; own.MutableHidden.Remove(hidden); }
            else { played = own.Hand.First(c => c.InstanceId == command.SourceId); own.MutableHand.Remove(played); }
            Emit("Dùng " + played.Definition.Name + ".", "play", card: played.Definition, playerId: own.Id);
            if (played.Definition is UnitDefinition)
            {
                var unit = TakeWaitingUnit(own, played); own.PlaceUnit(unit, ((PlayCardCommand)command).SlotIndex); context.PlayedUnit = unit;
                // Enter effects are pending until the next opening phase.
                if (IsPlaying) TryTrap("after_unit_play", context);
                if (IsPlaying) TryTrap("after_enemy_action", context);
            }
            else
            {
                own.MutableDiscard.Add(played); context.Tactic = (TacticDefinition)played.Definition;
                TryTrap("before_tactic", context);
                if (!context.Cancelled && IsPlaying) RunEffects(played.Definition, "cast", own, null, context);
                if (IsPlaying) TryTrap("after_enemy_action", context);
            }
        }
        private bool IsPlaying => State.Result == BattleResult.InProgress;

        private void ResolveAttack(ActionContext context)
        {
            var command = context.Command;
            var attacker = context.Actor.Board.First(u => u.InstanceId == command.SourceId);
            var defender = context.Defender.Board.FirstOrDefault(u => u.InstanceId == command.TargetId);
            context.Attacker = attacker; context.DefendingUnit = defender; attacker.HasActed = true;
            bool fortress = defender == null;
            TryTrap(fortress ? "before_fortress_attack" : "before_unit_attack", context);
            if (context.Cancelled || !IsPlaying || !context.Actor.Board.Contains(attacker) || (!fortress && !context.Defender.Board.Contains(defender))) return;
            var weapon = ActiveWeapon(attacker);
            int bonus = !fortress && weapon?.Ability == WeaponAbility.Cleave && defender.Health >= 4 ? 3 : 0;
            int outgoing = Math.Max(0, attacker.Attack + bonus - context.DamageReduction);
            if (fortress)
            {
                int actual = Math.Min(context.Defender.FortressHealth, outgoing); context.FortressDamage = actual;
                context.Defender.FortressHealth -= outgoing;
                if (attacker.HasLifesteal) HealFortress(context.Actor, actual);
                Emit(attacker.Definition.Name + " đánh thành " + outgoing + " sát thương.", "attack", actual, playerId: context.Actor.Id, boardIndex: -1);
                CheckResult(); if (IsPlaying) TryTrap("after_fortress_attack", context);
            }
            else
            {
                int healthBefore = defender.Health; bool shielded = defender.ShieldStacks > 0;
                int actual = DealUnitDamage(defender, outgoing);
                if (attacker.HasLifesteal) HealFortress(context.Actor, actual);
                bool killed = defender.Health <= 0;
                Emit(attacker.Definition.Name + " giao chiến " + defender.Definition.Name + " gây " + outgoing + " sát thương.", "attack", actual, playerId: context.Actor.Id, boardIndex: defender.SlotIndex);
                if (killed) ResolveWeaponKill(context, attacker, shielded ? 0 : Math.Max(0, outgoing - healthBefore));
                context.DeadAllies.AddRange(context.Defender.Board.Where(u => u.Health <= 0 && !u.IsToken));
                ResolveDeaths(); CheckResult();
                if (IsPlaying && killed && context.Actor.Board.Contains(attacker) && !attacker.IsSilenced) RunEffects(attacker.Definition, "kill", context.Actor, attacker, context);
                if (IsPlaying) TryTrap("after_combat", context);
            }
            if (IsPlaying && context.Actor.Board.Contains(attacker) && !attacker.IsSilenced)
                RunEffects(attacker.Definition, "after_attack", context.Actor, attacker, context);
            ResolveDeaths(); CheckResult();
        }
        private void RefreshShops(RoundPhase phase)
        {
            foreach (var player in State.Players)
                if (!player.IsShopLocked) ReturnShopOffers(player);

            // Alternate slot deals and rotate who receives the first offer each round.
            var first = State.Players[(State.RoundNumber - 1) % 2];
            var second = State.Players[1 - first.Id];
            int firstSpecialSlot = first.IsShopLocked ? -1 : ChooseSpecialSlot();
            int secondSpecialSlot = second.IsShopLocked ? -1 : ChooseSpecialSlot();
            for (int slot = 0; slot < GameRules.ShopSize; slot++)
            {
                if (!first.IsShopLocked) DealShopSlot(first, slot, firstSpecialSlot, phase);
                if (!second.IsShopLocked) DealShopSlot(second, slot, secondSpecialSlot, phase);
            }
        }

        private void ReturnShopOffers(PlayerState player)
        {
            for (int slot = 0; slot < GameRules.ShopSize; slot++)
            {
                var card = player.MutableShop[slot];
                if (card == null) continue;
                if (reserveRandom == null) State.UnknownReserveCount++;
                else State.MutableReserve.Add(card);
                player.MutableShop[slot] = null;
            }
        }

        private int ChooseSpecialSlot()
        {
            if (State.RoundNumber <= 2 || shopLayoutRandom == null || shopLayoutRandom.Next(100) >= GameRules.ShopSpecialChancePercent) return -1;
            return shopLayoutRandom.Next(GameRules.ShopSize);
        }

        private void DealShopSlot(PlayerState player, int slot, int specialSlot, RoundPhase phase)
        {
            if (slot == specialSlot && State.RoundNumber >= 10 && reserveRandom != null)
            {
                var weapons = State.MutableReserve.Where(card => card.Definition is WeaponDefinition).ToList();
                if (weapons.Count > 0 && shopLayoutRandom.Next(100) < GameRules.ShopWeaponChancePercent)
                {
                    var weapon = weapons[reserveRandom.Next(weapons.Count)];
                    State.MutableReserve.Remove(weapon); player.MutableShop[slot] = weapon; return;
                }
            }
            player.MutableShop[slot] = TakeReserveCard(player.Id, phase, unitGroup: slot != specialSlot, soldiersOnly: State.RoundNumber <= 2);
        }

        private void Draw(PlayerState player)
        {
            if (!IsPlaying) return;
            var card = TakeReserveCard(player.Id, GameRules.GetRoundPhase(State.RoundNumber));
            if (card == null)
            {
                if (State.ReserveCount > 0)
                {
                    Emit("Kho chung chỉ còn lá thuộc bậc chưa mở.", "draw");
                    return;
                }
                player.Fatigue++;
                player.FortressHealth -= player.Fatigue;
                Emit("Kho chung đã hết. Mệt mỏi gây " + player.Fatigue + " sát thương lên thành.", "fatigue");
                CheckResult();
                return;
            }
            if (player.TotalHandCount >= GameRules.HandLimit) { player.MutableDiscard.Add(card); Emit("Tay đủ 8 lá: lá rút chuyển vào chồng bỏ.", "overflow"); }
            else
            {
                if (State.Phase == BattlePhase.OpeningSkills || State.Phase == BattlePhase.Combat || State.Phase == BattlePhase.RoundEnd)
                    card.UsableFromRound = State.RoundNumber + 1;
                player.AddToHand(card);
                Emit("Rút " + card.Definition.Name + (card.UsableFromRound > State.RoundNumber ? " · Dùng từ vòng sau." : "."), "draw");
            }
        }

        private CardInstance TakeReserveCard(int playerId, RoundPhase phase, bool? unitGroup = null, bool soldiersOnly = false)
        {
            if (State.ReserveCount == 0) return null;
            if (reserveRandom == null)
            {
                State.UnknownReserveCount--;
                return PlayerState.UnknownCard(playerId, ++nextInstance);
            }

            if (previewedDrawSeeds.Count == 0) previewedDrawSeeds.Enqueue(reserveRandom.Next());
            var random = new Random(previewedDrawSeeds.Peek());
            int index = SelectDrawIndex(State.MutableReserve, phase, random, unitGroup, soldiersOnly);
            if (index < 0 && unitGroup == false) index = SelectDrawIndex(State.MutableReserve, phase, random, unitGroup: true, soldiersOnly: soldiersOnly);
            if (index < 0) return null;

            previewedDrawSeeds.Dequeue();
            var card = State.MutableReserve[index];
            State.MutableReserve.RemoveAt(index);
            return card;
        }

        private static int SelectDrawIndex(List<CardInstance> reserve, RoundPhase phase, Random random, bool? unitGroup = null, bool soldiersOnly = false)
        {
            var counts = new int[GameRules.RaritiesInOrder.Count];
            foreach (var card in reserve)
            {
                if (!MatchesGroup(card, unitGroup, soldiersOnly)) continue;
                counts[(int)card.Definition.Rarity]++;
            }

            int total = 0;
            foreach (Rarity rarity in GameRules.RaritiesInOrder)
                if (counts[(int)rarity] > 0) total += phase.GetDrawWeight(rarity);
            if (total == 0) return -1;

            int roll = random.Next(total);
            foreach (Rarity rarity in GameRules.RaritiesInOrder)
            {
                int count = counts[(int)rarity];
                if (count == 0) continue;
                roll -= phase.GetDrawWeight(rarity);
                if (roll >= 0) continue;

                int position = random.Next(count);
                for (int i = 0; i < reserve.Count; i++)
                {
                    var card = reserve[i];
                    if (card.Definition.Rarity == rarity && MatchesGroup(card, unitGroup, soldiersOnly) && position-- == 0)
                        return i;
                }
                break;
            }
            throw new InvalidOperationException("Không tìm thấy lá thuộc bậc đã rút.");
        }

        private static bool MatchesGroup(CardInstance card, bool? unitGroup, bool soldiersOnly)
            => (!soldiersOnly || card.Definition.Rarity == Rarity.Soldier) &&
                (!unitGroup.HasValue || (unitGroup.Value ? card.Definition.Type == CardType.Unit : card.Definition.Type == CardType.Tactic || card.Definition.Type == CardType.Trap));
        private int DealUnitDamage(UnitInstance unit, int amount)
        {
            if (unit == null || unit.Health <= 0 || amount <= 0) return 0;
            if (unit.ShieldStacks > 0)
            {
                unit.ShieldStacks--;
                int ownerId = State.Players[0].Board.Contains(unit) ? 0 : 1;
                Emit(unit.Definition.Name + " mất một lớp Khiên.", "shield", playerId: ownerId, boardIndex: unit.SlotIndex);
                return 0;
            }
            int actual = Math.Min(unit.Health, amount); unit.Health -= amount; return actual;
        }
        private void HealFortress(PlayerState player, int amount)
        { if (player.FortressHealth > 0) player.FortressHealth = Math.Min(player.MaxFortressHealth, player.FortressHealth + Math.Max(0, amount)); }
        private void ResolveDeaths()
        {
            if (resolvingDeaths || !IsPlaying) return;
            resolvingDeaths = true;
            try
            {
                for (int safety = 0; safety < 50 && IsPlaying; safety++)
                {
                    var dead = State.Players.SelectMany(p => p.Board.Select((u, index) => new { Player = p, Unit = u, Index = u.SlotIndex })
                        .Where(entry => entry.Unit.Health <= 0)).ToList();
                    if (dead.Count == 0) break;
                    foreach (var item in dead)
                    {
                        item.Player.MutableBoard.Remove(item.Unit);
                        DiscardWeapon(item.Player, item.Unit);
                        if (!item.Unit.IsToken)
                        {
                            // Keep the card available to death/recovery effects until this
                            // action finishes, then return that same physical copy to stock.
                            item.Player.MutableDiscard.Add(item.Unit.OriginalCard);
                            pendingDeathReturns.Add(new DeathReturn { Owner = item.Player, Card = item.Unit.OriginalCard });
                        }
                        Emit(item.Unit.Definition.Name + " tử trận.", "death", card: item.Unit.Definition,
                            playerId: item.Player.Id, boardIndex: item.Index);
                    }
                    foreach (var item in dead) if (IsPlaying && !item.Unit.IsSilenced) RunEffects(item.Unit.Definition, "death", item.Player, item.Unit, null);
                }
            }
            finally { resolvingDeaths = false; }
        }
        private sealed class DeathReturn
        {
            public PlayerState Owner;
            public CardInstance Card;
        }
        private void FlushDeathReturns()
        {
            if (resolvingDeaths || pendingDeathReturns.Count == 0) return;
            var pending = pendingDeathReturns.ToArray(); pendingDeathReturns.Clear();
            foreach (var item in pending)
            {
                // A recovery trap may already have moved this exact copy back to hand.
                if (!item.Owner.MutableDiscard.Remove(item.Card)) continue;
                item.Card.PurchasePrice = 0; item.Card.HandSlot = -1; item.Card.UsableFromRound = 0;
                if (reserveRandom == null) State.UnknownReserveCount++;
                else State.MutableReserve.Add(item.Card);
                Emit(item.Card.Definition.Name + " quay về kho chung.", "reserve-return");
            }
        }
        private void CheckResult()
        {
            if (!IsPlaying) return;
            bool a = State.Players[0].FortressHealth <= 0, b = State.Players[1].FortressHealth <= 0;
            if (a || b)
            {
                State.Result = a && b ? BattleResult.Draw : b ? BattleResult.PlayerWin : BattleResult.AiWin;
                State.Phase = BattlePhase.Ended;
                int winnerId = State.Result == BattleResult.PlayerWin ? 0 : State.Result == BattleResult.AiWin ? 1 : -1;
                Emit(State.Result == BattleResult.PlayerWin ? "Chiến thắng!" : State.Result == BattleResult.AiWin ? "Thất bại." : "Hòa trận.", "result", playerId: winnerId);
                return;
            }
            CheckEnrage();
        }

        public IReadOnlyList<CardInstance> GetScoutCards(int playerId)
        {
            if (!IsPlaying || playerId < 0 || playerId > 1 || State.Phase != BattlePhase.Preparation || State.Players[playerId].IsReady)
                return Array.Empty<CardInstance>();
            return State.Players[playerId].ScoutCards;
        }

        public ValidationResult ConfirmScout(int playerId)
        {
            if (GetScoutCards(playerId).Count == 0) return ValidationResult.Failure("Chưa có lá để xem trước.");
            State.Players[playerId].ScoutCards = Array.Empty<CardInstance>();
            return ValidationResult.Success();
        }

        private void PreviewDraws(PlayerState player, int amount)
        {
            var phase = GameRules.GetRoundPhase(State.RoundNumber);
            var remaining = State.MutableReserve.Where(card => phase.GetDrawWeight(card.Definition.Rarity) > 0).ToList();
            int count = Math.Min(amount, remaining.Count);
            if (count == 0) return;

            var preview = new List<CardInstance>(count);
            // Preview consumes neither the shared cards nor the random choices used to select them.
            while (previewedDrawSeeds.Count < count) previewedDrawSeeds.Enqueue(reserveRandom.Next());
            foreach (int seed in previewedDrawSeeds.Take(count))
            {
                int index = SelectDrawIndex(remaining, phase, new Random(seed));
                preview.Add(remaining[index].Copy());
                remaining.RemoveAt(index);
            }
            player.ScoutCards = preview.AsReadOnly();
            Emit("Trinh Sát: xem trước " + count + " lá có thể rút từ kho chung.", "scout");
        }
        private sealed class ActionContext
        {
            public IGameCommand Command;
            public PlayerState Actor, Defender;
            public UnitInstance Attacker, DefendingUnit, PlayedUnit;
            public TacticDefinition Tactic;
            public bool TrapUsed, Cancelled;
            public int DamageReduction, FortressDamage;
            public List<UnitInstance> DeadAllies = new List<UnitInstance>();
        }
    }
}
