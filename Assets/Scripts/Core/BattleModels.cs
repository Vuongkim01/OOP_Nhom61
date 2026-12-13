using System;
using System.Collections.Generic;
using System.Linq;

namespace TamQuoc.Core
{
    public sealed class ValidationResult
    {
        public bool IsValid { get; }
        public string Message { get; }
        private ValidationResult(bool valid, string message) { IsValid = valid; Message = message ?? ""; }
        public static ValidationResult Success(string message = "") => new ValidationResult(true, message);
        public static ValidationResult Failure(string message) => new ValidationResult(false, message);
    }
    public enum BattleResult { InProgress, PlayerWin, AiWin, Draw }
    public enum BattlePhase { Preparation, OpeningSkills, Combat, RoundEnd, Ended }
    public sealed class BattleSetup
    {
        public Difficulty Difficulty { get; }
        public string StageId { get; }
        public string BossId { get; }
        public int EnemyHealth { get; }
        public int Seed { get; }
        public BattleSetup(Difficulty difficulty, string stageId = "practice", string bossId = "", int enemyHealth = 30, int seed = 42)
        { Difficulty = difficulty; StageId = stageId ?? "practice"; BossId = bossId ?? ""; EnemyHealth = Math.Max(1, enemyHealth); Seed = seed; }
    }
    public sealed class CardInstance
    {
        public string InstanceId { get; }
        public CardDefinition Definition { get; }
        public int Cost => Definition.Cost;
        internal bool IsAnonymous { get; set; }
        public int UsableFromRound { get; internal set; }
        public int PurchasePrice { get; internal set; }
        public int HandSlot { get; internal set; } = -1;
        internal bool IsToken { get; set; }
        public CardInstance(string instanceId, CardDefinition definition)
        { InstanceId = instanceId ?? throw new ArgumentNullException(nameof(instanceId)); Definition = definition ?? throw new ArgumentNullException(nameof(definition)); }
        internal CardInstance Copy() => new CardInstance(InstanceId, Definition) { IsAnonymous = IsAnonymous, UsableFromRound = UsableFromRound, PurchasePrice = PurchasePrice, HandSlot = HandSlot, IsToken = IsToken };
    }
    internal sealed class TimedModifier
    {
        public string Kind;
        public int Amount;
        public int ExpiresTurn;
        public TimedModifier Copy() => new TimedModifier { Kind = Kind, Amount = Amount, ExpiresTurn = ExpiresTurn };
    }
    public sealed class UnitInstance
    {
        public string InstanceId { get; }
        public UnitDefinition Definition { get; }
        internal CardInstance OriginalCard { get; }
        internal bool IsToken { get => OriginalCard.IsToken; set => OriginalCard.IsToken = value; }
        public CardInstance EquippedWeapon { get; internal set; }
        public int SlotIndex { get; internal set; } = -1;
        public bool IsFrontline => GameRules.IsFrontlineSlot(SlotIndex);
        internal List<TimedModifier> Modifiers { get; } = new List<TimedModifier>();
        public int Attack => Math.Max(0, Definition.Attack + Modifiers.Where(m => m.Kind == "attack").Sum(m => m.Amount));
        public int Health { get; internal set; }
        public int MaxHealth { get; internal set; }
        public int ShieldStacks { get; internal set; }
        public int PoisonTicks { get; internal set; }
        public int BurnTicks { get; internal set; }
        internal int FrozenThroughTurn { get; set; } = -1;
        public bool IsFrozen { get; internal set; }
        public bool IsSilenced { get; internal set; }
        public bool HasActed { get; internal set; }
        public bool IsSummoningSick { get; internal set; } = true;
        public bool PendingEnter { get; internal set; } = true;
        public bool HasGuard => !IsSilenced && (Definition.Keywords.Contains("guard") || Modifiers.Any(m => m.Kind == "guard"));
        public bool HasRush => !IsSilenced && (Definition.Keywords.Contains("rush") || Modifiers.Any(m => m.Kind == "rush"));
        public bool HasLifesteal => !IsSilenced && (Definition.Keywords.Contains("lifesteal") || Modifiers.Any(m => m.Kind == "lifesteal"));
        public UnitInstance(CardInstance card)
        {
            if (card == null || !(card.Definition is UnitDefinition)) throw new ArgumentException("Lá bài phải là quân.");
            InstanceId = card.InstanceId; OriginalCard = card; Definition = (UnitDefinition)card.Definition;
            Health = MaxHealth = Definition.Health; ShieldStacks = Definition.Keywords.Contains("shield") ? 1 : 0;
        }
        internal UnitInstance Copy(CardInstance card = null)
        {
            var value = new UnitInstance(card ?? OriginalCard.Copy()) { Health = Health, MaxHealth = MaxHealth, ShieldStacks = ShieldStacks, PoisonTicks = PoisonTicks, BurnTicks = BurnTicks, FrozenThroughTurn = FrozenThroughTurn, IsFrozen = IsFrozen, IsSilenced = IsSilenced, HasActed = HasActed, IsSummoningSick = IsSummoningSick, IsToken = IsToken, PendingEnter = PendingEnter };
            value.SlotIndex = SlotIndex; value.EquippedWeapon = EquippedWeapon?.Copy();
            value.Modifiers.AddRange(Modifiers.Select(m => m.Copy())); return value;
        }
    }
    public sealed class HiddenCardState
    {
        public CardInstance Card { get; }
        public int PlacedTurn { get; }
        public int Sequence { get; }
        public bool Armed { get; internal set; }
        public HiddenCardState(CardInstance card, int placedTurn, int sequence, bool armed = false)
        { Card = card; PlacedTurn = placedTurn; Sequence = sequence; Armed = armed; }
        internal HiddenCardState Copy() => new HiddenCardState(Card.Copy(), PlacedTurn, Sequence, Armed);
    }
    public sealed class PlayerState
    {
        public int Id { get; internal set; }
        public int FortressHealth { get; internal set; }
        public int MaxFortressHealth { get; internal set; }
        public int Supply { get; internal set; }
        public int Fatigue { get; internal set; }
        public bool IsShopLocked { get; internal set; }
        public bool IsReady { get; internal set; }
        internal List<string> LockedFormation { get; } = new List<string>();
        internal bool FortressProtected { get; set; }
        internal IReadOnlyList<CardInstance> ScoutCards { get; set; } = Array.Empty<CardInstance>();
        internal int UnknownHandCount { get; set; }
        internal int UnknownHiddenCount { get; set; }
        internal int TotalHiddenCount => MutableHidden.Count + UnknownHiddenCount;
        internal int TotalHandCount => MutableHand.Count + UnknownHandCount;
        internal List<CardInstance> MutableHand { get; } = new List<CardInstance>();
        internal Dictionary<string, UnitInstance> WaitingUnits { get; } = new Dictionary<string, UnitInstance>();
        internal CardInstance[] MutableShop { get; } = new CardInstance[GameRules.ShopSize];
        internal List<UnitInstance> MutableBoard { get; } = new List<UnitInstance>();
        internal List<HiddenCardState> MutableHidden { get; } = new List<HiddenCardState>();
        internal List<CardInstance> MutableDiscard { get; } = new List<CardInstance>();
        public IReadOnlyList<CardInstance> Hand => MutableHand.AsReadOnly();
        public IReadOnlyList<CardInstance> Shop { get; }
        public IReadOnlyList<UnitInstance> Board => MutableBoard.AsReadOnly();
        public IReadOnlyList<HiddenCardState> Hidden => MutableHidden.AsReadOnly();
        public IReadOnlyList<CardInstance> Discard => MutableDiscard.AsReadOnly();
        public PlayerState(int id = 0, int health = 30)
        {
            Id = id; MaxFortressHealth = FortressHealth = health; Supply = GameRules.StartingSupply;
            Shop = Array.AsReadOnly(MutableShop);
        }
        public UnitInstance UnitAtSlot(int slot) => MutableBoard.FirstOrDefault(u => u.SlotIndex == slot);
        public CardInstance HandCardAtSlot(int slot) => MutableHand.FirstOrDefault(c => c.HandSlot == slot);
        public UnitInstance WaitingUnit(string id) => WaitingUnits.TryGetValue(id, out var unit) ? unit : null;
        internal void AddToHand(CardInstance card, int slot = -1)
        {
            if (slot == -1) slot = Enumerable.Range(0, GameRules.HandLimit).Where(i => HandCardAtSlot(i) == null).DefaultIfEmpty(-1).First();
            if (TotalHandCount >= GameRules.HandLimit || slot < 0 || slot >= GameRules.HandLimit || HandCardAtSlot(slot) != null)
                throw new InvalidOperationException("Ô hàng chờ không còn trống.");
            card.HandSlot = slot; MutableHand.Add(card); MutableHand.Sort((a, b) => a.HandSlot.CompareTo(b.HandSlot));
        }
        internal int FirstEmptySlot => Enumerable.Range(0, GameRules.BoardLimit).Where(slot => UnitAtSlot(slot) == null).DefaultIfEmpty(-1).First();
        internal void PlaceUnit(UnitInstance unit, int slot = -1)
        {
            if (slot == -1) slot = FirstEmptySlot;
            if (slot < 0 || slot >= GameRules.BoardLimit || UnitAtSlot(slot) != null)
                throw new InvalidOperationException("Ô quân không còn trống.");
            unit.SlotIndex = slot;
            MutableBoard.Add(unit);
            SortBoard();
        }
        internal void SortBoard() => MutableBoard.Sort((a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
        internal PlayerState Copy(bool revealPrivate)
        {
            var p = new PlayerState(Id, MaxFortressHealth)
            {
                FortressHealth = FortressHealth, Supply = Supply, Fatigue = Fatigue,
                IsShopLocked = IsShopLocked, IsReady = IsReady, FortressProtected = FortressProtected, UnknownHandCount = UnknownHandCount,
                UnknownHiddenCount = UnknownHiddenCount
            };
            p.LockedFormation.AddRange(LockedFormation);
            p.MutableBoard.AddRange(MutableBoard.Select(u => u.Copy())); p.MutableDiscard.AddRange(MutableDiscard.Select(c => c.Copy()));
            if (revealPrivate) { p.MutableHand.AddRange(MutableHand.Select(c => c.Copy())); p.MutableHidden.AddRange(MutableHidden.Select(h => h.Copy())); }
            if (revealPrivate) foreach (var entry in WaitingUnits)
                p.WaitingUnits.Add(entry.Key, entry.Value.Copy(p.Hand.First(c => c.InstanceId == entry.Key)));
            for (int slot = 0; slot < MutableShop.Length; slot++)
            {
                var card = MutableShop[slot];
                if (card != null) p.MutableShop[slot] = revealPrivate ? card.Copy() : UnknownCard(Id, slot);
            }
            return p;
        }
        private static readonly TacticDefinition UnknownDefinition = new TacticDefinition("unknown", "Bài chưa biết", "", Rarity.Common, 10, "none");
        internal static CardInstance UnknownCard(int id, int index) => new CardInstance("unknown:" + id + ":" + index, UnknownDefinition) { IsAnonymous = true };
    }
    public sealed class BossState
    {
        public string Id { get; internal set; }
        public bool Enraged { get; internal set; }
        public int TurnCounter { get; internal set; }
        public BossState(string id) { Id = id; }
        internal BossState Copy() => new BossState(Id) { Enraged = Enraged, TurnCounter = TurnCounter };
    }
    public sealed class BattleState
    {
        public string BattleId { get; internal set; }
        public string StageId { get; internal set; }
        public Difficulty Difficulty { get; internal set; }
        internal List<PlayerState> MutablePlayers { get; } = new List<PlayerState>();
        internal List<CardInstance> MutableReserve { get; } = new List<CardInstance>();
        internal int UnknownReserveCount { get; set; }
        public IReadOnlyList<PlayerState> Players => MutablePlayers.AsReadOnly();
        public int ReserveCount => MutableReserve.Count + UnknownReserveCount;
        public int CurrentPlayerId { get; internal set; }
        public int TurnNumber { get; internal set; }
        public string ActiveUnitId { get; internal set; } = "";
        internal List<string>[] PendingActions { get; } = { new List<string>(), new List<string>() };
        public int FirstPlayerId { get; internal set; }
        public int RoundNumber => TurnNumber == 0 ? 1 : (TurnNumber - 1) / 2 + 1;
        public BattlePhase Phase { get; internal set; }
        public BattleResult Result { get; internal set; }
        public BossState Boss { get; internal set; }
    }
    public sealed class BattleEvent
    {
        public string Message { get; }
        public string Kind { get; }
        public int Damage { get; }
        public int CounterDamage { get; }
        public CardDefinition Card { get; }
        public int PlayerId { get; }
        public int BoardIndex { get; }
        public BattleEvent(string message, string kind = "info", int damage = 0, int counterDamage = 0,
            CardDefinition card = null, int playerId = -1, int boardIndex = -1)
        {
            Message = message; Kind = kind; Damage = damage; CounterDamage = counterDamage;
            Card = card; PlayerId = playerId; BoardIndex = boardIndex;
        }
    }
    public sealed class AIObservation
    {
        public int ViewerId { get; internal set; }
        public string ActiveUnitId { get; internal set; } = "";
        public int FirstPlayerId { get; internal set; }
        internal List<string>[] PendingActions { get; } = { new List<string>(), new List<string>() };
        public int CurrentPlayerId { get; internal set; }
        public int TurnNumber { get; internal set; }
        public PlayerState Own { get; internal set; }
        public PlayerState Opponent { get; internal set; }
        public int OpponentHandCount { get; internal set; }
        public int OpponentHiddenCount { get; internal set; }
        public int ReserveCount { get; internal set; }
        public IReadOnlyList<IGameCommand> LegalActions { get; internal set; }
        public BattlePhase Phase { get; internal set; }
        public BattleResult Result { get; internal set; }
        public BossState Boss { get; internal set; }
    }
}
