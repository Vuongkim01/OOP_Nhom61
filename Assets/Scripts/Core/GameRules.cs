using System;
using System.Collections.Generic;
using System.Linq;

namespace TamQuoc.Core
{
    public readonly struct RoundPhase
    {
        public int FirstRound { get; }
        public int LastRound { get; }
        public int SupplyGrant { get; }
        private readonly int soldier, common, rare, epic, legendary;

        internal RoundPhase(int firstRound, int lastRound, int supplyGrant, int soldier, int common, int rare, int epic, int legendary)
        {
            FirstRound = firstRound; LastRound = lastRound; SupplyGrant = supplyGrant;
            this.soldier = soldier; this.common = common; this.rare = rare; this.epic = epic; this.legendary = legendary;
        }

        public int GetDrawWeight(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Soldier: return soldier;
                case Rarity.Common: return common;
                case Rarity.Rare: return rare;
                case Rarity.Epic: return epic;
                case Rarity.Legendary: return legendary;
                default: throw new ArgumentOutOfRangeException(nameof(rarity));
            }
        }
    }

    /// <summary>The same pure rules validate commands from people and every AI difficulty.</summary>
    public static class GameRules
    {
        public const int HandLimit = 8, BoardLimit = 5, HiddenLimit = 2, StartingSupply = 3, SupplyLimit = 20, ShieldLimit = 2, ShopSize = 5;
        public const int FrontlineSize = 2, BacklineSize = 3;
        public static bool IsFrontlineSlot(int slot) => slot >= 0 && slot < FrontlineSize;
        public const int ShopRollCost = 1, ShopSpecialChancePercent = 40, ShopWeaponChancePercent = 20;
        public static bool IsShopCommand(CommandKind kind) => kind == CommandKind.BuyCard || kind == CommandKind.RollShop || kind == CommandKind.ToggleShopLock;
        public static IReadOnlyList<Rarity> RaritiesInOrder { get; } = Array.AsReadOnly(new[]
        {
            Rarity.Soldier, Rarity.Common, Rarity.Rare, Rarity.Epic, Rarity.Legendary
        });

        public static int GetCopiesPerCard(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Soldier: return 5;
                case Rarity.Common:
                case Rarity.Rare: return 4;
                case Rarity.Epic: return 3;
                case Rarity.Legendary: return 2;
                default: throw new ArgumentOutOfRangeException(nameof(rarity));
            }
        }

        public static RoundPhase GetRoundPhase(int round)
        {
            if (round <= 3) return new RoundPhase(1, 3, round <= 1 ? 0 : 2, 60, 40, 0, 0, 0);
            if (round <= 6) return new RoundPhase(4, 6, 4, 35, 30, 35, 0, 0);
            if (round <= 9) return new RoundPhase(7, 9, 6, 15, 25, 35, 25, 0);
            return new RoundPhase(10, int.MaxValue, 8, 5, 10, 30, 35, 20);
        }

        // Shop odds are independent of supply grants and effect draws.
        private static readonly RoundPhase[] ShopPhases =
        {
            new RoundPhase(1, 1, 0, 100, 0, 0, 0, 0),
            new RoundPhase(2, 2, 0, 90, 10, 0, 0, 0),
            new RoundPhase(3, 3, 0, 75, 25, 0, 0, 0),
            new RoundPhase(4, 4, 0, 55, 30, 15, 0, 0),
            new RoundPhase(5, 5, 0, 45, 33, 20, 2, 0),
            new RoundPhase(6, 6, 0, 30, 40, 25, 5, 0),
            new RoundPhase(7, 7, 0, 16, 30, 43, 10, 1),
            new RoundPhase(8, 8, 0, 15, 20, 32, 30, 3),
            new RoundPhase(9, 9, 0, 10, 17, 25, 33, 15),
            new RoundPhase(10, int.MaxValue, 0, 5, 10, 20, 40, 25)
        };
        public static RoundPhase GetShopPhase(int round) => ShopPhases[Math.Max(1, Math.Min(10, round)) - 1];

        public static ValidationResult Validate(BattleState state, IGameCommand command)
        {
            if (state == null || command == null) return ValidationResult.Failure("Lệnh không hợp lệ.");
            if (state.Result != BattleResult.InProgress) return ValidationResult.Failure("Trận chưa bắt đầu hoặc đã kết thúc.");
            if (command.PlayerId < 0 || command.PlayerId > 1) return ValidationResult.Failure("Chưa đến lượt bạn.");
            var own = state.Players[command.PlayerId]; var enemy = state.Players[1 - command.PlayerId];
            bool activeAction = command.Kind == CommandKind.Attack || command.Kind == CommandKind.Heal;
            if (activeAction)
            {
                if (state.Phase != BattlePhase.Combat || state.CurrentPlayerId != command.PlayerId || state.ActiveUnitId != command.SourceId)
                    return ValidationResult.Failure("Chưa đến lượt hành động của quân này.");
            }
            else if (command.Kind == CommandKind.SellUnit)
            {
                if (state.Phase != BattlePhase.Combat && (state.Phase != BattlePhase.Preparation || own.IsReady))
                    return ValidationResult.Failure("Chỉ bán quân khi Chuẩn bị chưa Sẵn sàng hoặc bán hàng chờ trong Giao chiến.");
            }
            else if (!IsShopCommand(command.Kind) && (state.Phase != BattlePhase.Preparation || own.IsReady))
                return ValidationResult.Failure("Chỉ được thao tác khi đang Chuẩn bị và chưa Sẵn sàng.");
            if (IsShopCommand(command.Kind) && state.Phase == BattlePhase.Ended)
                return ValidationResult.Failure("Trận đã kết thúc.");
            UnitInstance source = own.Board.FirstOrDefault(u => u.InstanceId == command.SourceId);
            switch (command.Kind)
            {
                case CommandKind.EquipWeapon:
                    var equipment = own.Hand.FirstOrDefault(c => c.InstanceId == command.SourceId);
                    var wielder = own.Board.FirstOrDefault(u => u.InstanceId == command.TargetId && u.Health > 0);
                    if (equipment == null || equipment.IsAnonymous || !(equipment.Definition is WeaponDefinition weapon) || equipment.UsableFromRound > state.RoundNumber)
                        return ValidationResult.Failure("Vũ khí chưa thể dùng.");
                    if (wielder == null || wielder.Definition.Rarity != Rarity.Legendary || wielder.Definition.CharacterId != weapon.RequiredCharacterId)
                        return ValidationResult.Failure("Vũ khí chỉ gắn cho đúng tướng Huyền thoại trên sân.");
                    return wielder.EquippedWeapon == null ? ValidationResult.Success() : ValidationResult.Failure("Tướng đã có một vũ khí.");
                case CommandKind.MoveUnit:
                    if (!(command is MoveUnitCommand move)) return ValidationResult.Failure("Lệnh đổi đội hình không hợp lệ.");
                    var waitingCard = own.Hand.FirstOrDefault(c => c.InstanceId == command.SourceId);
                    if (move.Destination == FormationZone.Waiting)
                    {
                        if (source == null || move.SlotIndex < 0 || move.SlotIndex >= HandLimit || own.TotalHandCount >= HandLimit || own.HandCardAtSlot(move.SlotIndex) != null)
                            return ValidationResult.Failure("Chọn ô hàng chờ còn trống.");
                        return ValidationResult.Success();
                    }
                    if (move.Destination != FormationZone.Board || move.SlotIndex < 0 || move.SlotIndex >= BoardLimit)
                        return ValidationResult.Failure("Vị trí quân không hợp lệ.");
                    if (source != null)
                        return source.SlotIndex != move.SlotIndex ? ValidationResult.Success() : ValidationResult.Failure("Quân đang ở ô này.");
                    if (waitingCard == null || waitingCard.IsAnonymous || !(waitingCard.Definition is UnitDefinition) || waitingCard.UsableFromRound > state.RoundNumber)
                        return ValidationResult.Failure("Quân hàng chờ chưa thể lên sân.");
                    return ValidateHeroDeployment(own, (UnitDefinition)waitingCard.Definition, move.SlotIndex);
                case CommandKind.EndTurn: return ValidationResult.Success();
                case CommandKind.BuyCard:
                    if (!(command is BuyCardCommand buy) || buy.SlotIndex < 0 || buy.SlotIndex >= ShopSize)
                        return ValidationResult.Failure("Ô mua không hợp lệ.");
                    var offer = own.Shop[buy.SlotIndex];
                    if (offer == null || offer.IsAnonymous) return ValidationResult.Failure("Ô này không có lá để mua.");
                    if (own.TotalHandCount >= HandLimit) return ValidationResult.Failure("Tay đã đủ 8 lá.");
                    if (offer.Cost > own.Supply) return ValidationResult.Failure("Không đủ quân lương để mua lá này.");
                    return ValidationResult.Success();
                case CommandKind.ToggleShopLock: return ValidationResult.Success();
                case CommandKind.RollShop:
                    return own.Supply >= ShopRollCost ? ValidationResult.Success()
                        : ValidationResult.Failure("Không đủ " + ShopRollCost + " quân lương để Roll.");
                case CommandKind.SellUnit:
                    var sellCard = own.Hand.FirstOrDefault(c => c.InstanceId == command.SourceId);
                    if (source != null && source.Health > 0 && state.Phase == BattlePhase.Preparation) return ValidationResult.Success();
                    if (sellCard != null && !sellCard.IsAnonymous && sellCard.Definition is UnitDefinition) return ValidationResult.Success();
                    return ValidationResult.Failure("Giao chiến chỉ được bán quân trong hàng chờ.");
                case CommandKind.Attack:
                    if (source == null || source.Definition.Role != UnitRole.Combat) return ValidationResult.Failure("Tướng trị liệu không thể tấn công.");
                    if (source.Health <= 0 || source.HasActed || source.IsFrozen || source.Attack <= 0) return ValidationResult.Failure("Quân không thể hành động lúc này.");
                    return ValidateAttackTarget(source, enemy, command.TargetId);
                case CommandKind.Heal:
                    if (source == null || source.Definition.Role != UnitRole.Healer || source.IsSilenced || source.Health <= 0 || source.HasActed || source.IsFrozen || source.Attack <= 0)
                        return ValidationResult.Failure("Tướng trị liệu chưa thể hành động.");
                    var patient = own.Board.FirstOrDefault(u => u.InstanceId == command.TargetId);
                    if (patient == null || patient == source || patient.Health >= patient.MaxHealth) return ValidationResult.Failure("Chọn một quân đồng minh khác đang thiếu máu.");
                    return ValidationResult.Success();
                case CommandKind.SetHidden:
                    var setCard = own.Hand.FirstOrDefault(c => c.InstanceId == command.SourceId);
                    if (setCard == null || setCard.IsAnonymous || (setCard.Definition.Type != CardType.Trap && setCard.Definition.Type != CardType.Tactic)) return ValidationResult.Failure("Chỉ được úp bẫy hoặc mưu kế từ tay.");
                    if (setCard.UsableFromRound > state.RoundNumber) return ValidationResult.Failure("Dùng từ vòng sau.");
                    if (own.Hidden.Count >= HiddenLimit) return ValidationResult.Failure("Đã đủ hai ô bài úp.");
                    if (setCard.Definition.Type == CardType.Trap && own.Hidden.Any(h => h.Card.Definition.Id == setCard.Definition.Id))
                        return ValidationResult.Failure("Không được úp hai bẫy cùng mã.");
                    return ValidationResult.Success();
                case CommandKind.PlayCard:
                case CommandKind.RevealTactic:
                    CardInstance card;
                    if (command.Kind == CommandKind.PlayCard) card = own.Hand.FirstOrDefault(c => c.InstanceId == command.SourceId);
                    else
                    {
                        var hidden = own.Hidden.FirstOrDefault(h => h.Card.InstanceId == command.SourceId);
                        if (hidden == null || hidden.Card.Definition.Type != CardType.Tactic || hidden.PlacedTurn >= state.TurnNumber) return ValidationResult.Failure("Mưu kế úp chỉ lật được trong Chuẩn bị từ vòng tiếp theo.");
                        card = hidden.Card;
                    }
                    if (card == null || card.IsAnonymous || (card.Definition.Type == CardType.Trap || card.Definition.Type == CardType.Weapon)) return ValidationResult.Failure("Lá bài không thể chơi trực tiếp.");
                    if (card.UsableFromRound > state.RoundNumber) return ValidationResult.Failure("Dùng từ vòng sau.");
                    if (card.Definition.Type == CardType.Unit)
                    {
                        if (own.Board.Count >= BoardLimit) return ValidationResult.Failure("Sân đã đủ năm quân.");
                        if (!(command is PlayCardCommand deploy) || deploy.SlotIndex < -1 || deploy.SlotIndex >= BoardLimit ||
                            (deploy.SlotIndex >= 0 && own.UnitAtSlot(deploy.SlotIndex) != null))
                            return ValidationResult.Failure("Chọn một ô quân trống.");
                        return ValidateHeroDeployment(own, (UnitDefinition)card.Definition);
                    }
                    return ValidateTactic(state, own, enemy, (TacticDefinition)card.Definition, command);
                default: return ValidationResult.Failure("Loại lệnh không được hỗ trợ.");
            }
        }

        private static ValidationResult ValidateHeroDeployment(PlayerState owner, UnitDefinition candidate, int replacedSlot = -1)
        {
            if (!string.IsNullOrEmpty(candidate.CharacterId) && owner.Board.Any(u => u.Health > 0 && u.SlotIndex != replacedSlot && u.Definition.CharacterId == candidate.CharacterId))
                return ValidationResult.Failure("Mỗi bên chỉ có một tướng cùng mã nhân vật trên sân.");
            return ValidationResult.Success();
        }

        private static ValidationResult ValidateTactic(BattleState state, PlayerState own, PlayerState enemy, TacticDefinition definition, IGameCommand command)
        {
            var ally = own.Board.FirstOrDefault(u => u.InstanceId == command.TargetId);
            var opponent = enemy.Board.FirstOrDefault(u => u.InstanceId == command.TargetId);
            var secondAlly = own.Board.FirstOrDefault(u => u.InstanceId == command.SecondaryTargetId);
            var secondEnemy = enemy.Board.FirstOrDefault(u => u.InstanceId == command.SecondaryTargetId);
            bool valid = false;
            switch (definition.TargetRule)
            {
                case "none": valid = string.IsNullOrEmpty(command.TargetId) && string.IsNullOrEmpty(command.SecondaryTargetId); break;
                case "ally": valid = ally != null; break;
                case "enemy": valid = opponent != null; break;
                case "ally_or_fortress": valid = ally != null || command.TargetId == "fortress:" + own.Id; break;
                case "enemy_then_ally": valid = opponent != null && secondAlly != null; break;
                case "two_enemies": valid = opponent != null && secondEnemy != null && opponent != secondEnemy; break;
            }
            if (definition.TargetRule != "enemy_then_ally" && definition.TargetRule != "two_enemies" && !string.IsNullOrEmpty(command.SecondaryTargetId)) valid = false;
            if (!valid) return ValidationResult.Failure("Mục tiêu mưu kế không hợp lệ.");
            if (definition.Id == "M002" && (ally != null ? ally.Health >= ally.MaxHealth : own.FortressHealth >= own.MaxFortressHealth)) return ValidationResult.Failure("Mục tiêu không thiếu máu.");
            if (definition.Id == "M009" && own.Board.Count >= BoardLimit) return ValidationResult.Failure("Không còn ô triệu hồi.");
            if (definition.Id == "M010" && enemy.TotalHiddenCount == 0) return ValidationResult.Failure("Đối thủ không có lá úp.");
            if (definition.Id == "M015" && !HasRemovableStatus(ally)) return ValidationResult.Failure("Quân không có trạng thái để Thanh tẩy.");
            if (definition.Id == "M016" && state.UnknownReserveCount == 0)
            {
                var phase = GetRoundPhase(state.RoundNumber);
                if (!state.MutableReserve.Any(card => phase.GetDrawWeight(card.Definition.Rarity) > 0))
                    return ValidationResult.Failure("Kho chung không có lá thuộc bậc đã mở.");
            }
            if (definition.Id == "M021" && !own.Board.Any(u => HasRemovableStatus(u) || u.Health < u.MaxHealth)) return ValidationResult.Failure("Không có quân cần hồi phục hoặc Thanh tẩy.");
            if (definition.Id == "M022" && enemy.TotalHiddenCount == 0 && enemy.Board.Count == 0) return ValidationResult.Failure("Không có quân hoặc lá úp để Phá Trận.");
            if (definition.Id == "M025" && enemy.Board.Count == 0) return ValidationResult.Failure("Đối thủ không có quân.");
            if (definition.Id == "M028" && enemy.Board.Count == 0 && !own.Board.Any(u => u.ShieldStacks == 0)) return ValidationResult.Failure("Không có mục tiêu hữu ích cho Bát Trận Đồ.");
            return ValidationResult.Success();
        }
        public static int GetSaleValue(PlayerState owner, string sourceId)
            => GetSaleValue(owner, owner?.Board.FirstOrDefault(u => u.InstanceId == sourceId)?.OriginalCard
                ?? owner?.Hand.FirstOrDefault(c => c.InstanceId == sourceId));

        public static int GetSaleValue(PlayerState owner, CardInstance card)
        {
            if (owner == null || card == null || !(card.Definition is UnitDefinition) || card.PurchasePrice <= 0) return 0;
            int price = card.Definition.Rarity == Rarity.Soldier ? card.PurchasePrice : Math.Max(0, card.PurchasePrice - 1);
            return Math.Min(price, Math.Max(0, SupplyLimit - owner.Supply));
        }

        public static ValidationResult ValidateAttackTarget(UnitInstance attacker, PlayerState defender, string targetId)
        {
            if (attacker == null || defender == null) return ValidationResult.Failure("Quân tấn công không hợp lệ.");
            if (targetId == "fortress:" + defender.Id)
            {
                if (HasLivingDefenders(defender)) return ValidationResult.Failure("Phải dọn hết cả hai hàng trước khi đánh thành.");
                return defender.FortressProtected ? ValidationResult.Failure("Thành đang được bảo vệ.") : ValidationResult.Success();
            }
            var target = defender.Board.FirstOrDefault(u => u.InstanceId == targetId && u.Health > 0);
            if (target == null) return ValidationResult.Failure("Chọn quân địch hoặc thành địch.");
            bool frontRemains = defender.Board.Any(u => u.Health > 0 && u.IsFrontline);
            if (frontRemains && !target.IsFrontline) return ValidationResult.Failure("Phải đánh tiền tuyến trước.");
            if (!target.HasGuard && defender.Board.Any(u => u.Health > 0 && u.IsFrontline == target.IsFrontline && u.HasGuard))
                return ValidationResult.Failure("Phải đánh quân Hộ vệ trong hàng đang chọn trước.");
            return ValidationResult.Success();
        }

        public static bool HasLivingDefenders(PlayerState defender) => defender.Board.Any(u => u.Health > 0);

        public static bool HasRemovableStatus(UnitInstance unit) => unit != null && (unit.PoisonTicks > 0 || unit.BurnTicks > 0 || unit.IsFrozen || unit.Modifiers.Any(m => m.Kind == "attack" && m.Amount < 0));

        public static IReadOnlyList<IGameCommand> GetLegalActions(BattleState state, int playerId)
        {
            var actions = new List<IGameCommand>();
            if (playerId < 0 || playerId > 1 || state.Result != BattleResult.InProgress || state.Phase == BattlePhase.Ended) return actions.AsReadOnly();
            var own = state.Players[playerId]; var enemy = state.Players[1 - playerId];
            Action<IGameCommand> add = c => { if (Validate(state, c).IsValid) actions.Add(c); };
            for (int slot = 0; slot < ShopSize; slot++) add(new BuyCardCommand(playerId, slot));
            add(new ToggleShopLockCommand(playerId));
            add(new RollShopCommand(playerId));
            foreach (var card in own.Hand)
            {
                if (card.Definition.Type == CardType.Unit)
                {
                    for (int slot = 0; slot < BoardLimit; slot++)
                        if (own.UnitAtSlot(slot) == null) add(new PlayCardCommand(playerId, card.InstanceId, slotIndex: slot));
                }
                else if (card.Definition.Type == CardType.Weapon)
                    foreach (var unit in own.Board) add(new EquipWeaponCommand(playerId, card.InstanceId, unit.InstanceId));
                else if (card.Definition.Type == CardType.Tactic) AddTacticTargets(card, false, own, enemy, add);
                add(new SetHiddenCardCommand(playerId, card.InstanceId));
                if (card.Definition is UnitDefinition)
                {
                    add(new SellUnitCommand(playerId, card.InstanceId));
                    for (int slot = 0; slot < BoardLimit; slot++) add(new MoveUnitCommand(playerId, card.InstanceId, slot));
                }
            }
            foreach (var hidden in own.Hidden.Where(h => h.Card.Definition.Type == CardType.Tactic)) AddTacticTargets(hidden.Card, true, own, enemy, add);
            foreach (var unit in own.Board)
            {
                for (int slot = 0; slot < BoardLimit; slot++)
                    if (slot != unit.SlotIndex) add(new MoveUnitCommand(playerId, unit.InstanceId, slot));
                for (int slot = 0; slot < HandLimit; slot++)
                    if (own.HandCardAtSlot(slot) == null) add(new MoveUnitCommand(playerId, unit.InstanceId, slot, FormationZone.Waiting));
                add(new SellUnitCommand(playerId, unit.InstanceId));
                add(new AttackCommand(playerId, unit.InstanceId, "fortress:" + enemy.Id));
                foreach (var target in enemy.Board) add(new AttackCommand(playerId, unit.InstanceId, target.InstanceId));
                foreach (var target in own.Board) add(new HealCommand(playerId, unit.InstanceId, target.InstanceId));
            }
            add(new EndTurnCommand(playerId)); return actions.AsReadOnly();
        }
        private static void AddTacticTargets(CardInstance card, bool reveal, PlayerState own, PlayerState enemy, Action<IGameCommand> add)
        {
            var tactic = (TacticDefinition)card.Definition;
            Action<string, string> command = (a, b) => add(reveal ? (IGameCommand)new RevealTacticCommand(own.Id, card.InstanceId, a, b) : new PlayCardCommand(own.Id, card.InstanceId, a, b));
            if (tactic.TargetRule == "none") command("", "");
            if (tactic.TargetRule == "ally" || tactic.TargetRule == "ally_or_fortress") foreach (var u in own.Board) command(u.InstanceId, "");
            if (tactic.TargetRule == "ally_or_fortress") command("fortress:" + own.Id, "");
            if (tactic.TargetRule == "enemy") foreach (var u in enemy.Board) command(u.InstanceId, "");
            if (tactic.TargetRule == "enemy_then_ally") foreach (var e in enemy.Board) foreach (var a in own.Board) command(e.InstanceId, a.InstanceId);
            if (tactic.TargetRule == "two_enemies") foreach (var a in enemy.Board) foreach (var b in enemy.Board) if (a != b) command(a.InstanceId, b.InstanceId);
        }
    }
}
