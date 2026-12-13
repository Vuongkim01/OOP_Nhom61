namespace TamQuoc.Core
{
    public enum FormationZone { Board, Waiting }
    public enum CommandKind { PlayCard, Attack, Heal, SetHidden, RevealTactic, SellUnit, EndTurn, BuyCard, ToggleShopLock, RollShop, MoveUnit, EquipWeapon }
    public interface IGameCommand
    {
        int PlayerId { get; }
        CommandKind Kind { get; }
        string SourceId { get; }
        string TargetId { get; }
        string SecondaryTargetId { get; }
        void Dispatch(IBattleCommandReceiver receiver);
    }
    public interface IBattleCommandReceiver
    {
        void Receive(PlayCardCommand command);
        void Receive(AttackCommand command);
        void Receive(HealCommand command);
        void Receive(SetHiddenCardCommand command);
        void Receive(RevealTacticCommand command);
        void Receive(SellUnitCommand command);
        void Receive(EndTurnCommand command);
        void Receive(BuyCardCommand command);
        void Receive(ToggleShopLockCommand command);
        void Receive(RollShopCommand command);
        void Receive(MoveUnitCommand command);
        void Receive(EquipWeaponCommand command);
    }
    public abstract class GameCommand : IGameCommand
    {
        public int PlayerId { get; }
        public abstract CommandKind Kind { get; }
        public string SourceId { get; }
        public string TargetId { get; }
        public string SecondaryTargetId { get; }
        public abstract void Dispatch(IBattleCommandReceiver receiver);
        protected GameCommand(int playerId, string sourceId, string targetId, string secondaryTargetId)
        { PlayerId = playerId; SourceId = sourceId ?? ""; TargetId = targetId ?? ""; SecondaryTargetId = secondaryTargetId ?? ""; }
    }
    public sealed class PlayCardCommand : GameCommand
    {
        public int SlotIndex { get; }
        public override CommandKind Kind => CommandKind.PlayCard;
        public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this);
        public PlayCardCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "", int slotIndex = -1)
            : base(playerId, sourceId, targetId, secondaryTargetId) { SlotIndex = slotIndex; }
    }
    public sealed class EquipWeaponCommand : GameCommand
    {
        public override CommandKind Kind => CommandKind.EquipWeapon;
        public EquipWeaponCommand(int playerId, string sourceId, string targetId) : base(playerId, sourceId, targetId, "") { }
        public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this);
    }
    public sealed class AttackCommand : GameCommand
    { public override CommandKind Kind => CommandKind.Attack; public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this); public AttackCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "") : base(playerId, sourceId, targetId, secondaryTargetId) { } }
    public sealed class HealCommand : GameCommand
    { public override CommandKind Kind => CommandKind.Heal; public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this); public HealCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "") : base(playerId, sourceId, targetId, secondaryTargetId) { } }
    public sealed class SetHiddenCardCommand : GameCommand
    { public override CommandKind Kind => CommandKind.SetHidden; public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this); public SetHiddenCardCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "") : base(playerId, sourceId, targetId, secondaryTargetId) { } }
    public sealed class RevealTacticCommand : GameCommand
    { public override CommandKind Kind => CommandKind.RevealTactic; public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this); public RevealTacticCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "") : base(playerId, sourceId, targetId, secondaryTargetId) { } }
    public sealed class SellUnitCommand : GameCommand
    { public override CommandKind Kind => CommandKind.SellUnit; public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this); public SellUnitCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "") : base(playerId, sourceId, targetId, secondaryTargetId) { } }
    public sealed class EndTurnCommand : GameCommand
    { public override CommandKind Kind => CommandKind.EndTurn; public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this); public EndTurnCommand(int playerId, string sourceId = "", string targetId = "", string secondaryTargetId = "") : base(playerId, sourceId, targetId, secondaryTargetId) { } }
    public sealed class BuyCardCommand : GameCommand
    {
        public int SlotIndex { get; }
        public override CommandKind Kind => CommandKind.BuyCard;
        public BuyCardCommand(int playerId, int slotIndex) : base(playerId, "shop:" + slotIndex, "", "") { SlotIndex = slotIndex; }
        public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this);
    }
    public sealed class ToggleShopLockCommand : GameCommand
    {
        public override CommandKind Kind => CommandKind.ToggleShopLock;
        public ToggleShopLockCommand(int playerId) : base(playerId, "", "", "") { }
        public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this);
    }
    public sealed class MoveUnitCommand : GameCommand
    {
        public int SlotIndex { get; }
        public FormationZone Destination { get; }
        public override CommandKind Kind => CommandKind.MoveUnit;
        public MoveUnitCommand(int playerId, string sourceId, int slotIndex, FormationZone destination = FormationZone.Board) : base(playerId, sourceId, "", "") { SlotIndex = slotIndex; Destination = destination; }
        public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this);
    }
    public sealed class RollShopCommand : GameCommand
    {
        public override CommandKind Kind => CommandKind.RollShop;
        public RollShopCommand(int playerId) : base(playerId, "", "", "") { }
        public override void Dispatch(IBattleCommandReceiver receiver) => receiver.Receive(this);
    }
}
