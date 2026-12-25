using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TamQuoc.Application;
using TamQuoc.Core;

namespace TamQuoc.Presentation
{
    public sealed partial class GameApp
    {
        private Vector2 _cardDetailScroll;
        private string _dragSource = "";
        private Vector2 _dragStart;
        private bool _dragging;
        private const float CombatAnimationDuration = .58f;
        private float EffectiveCombatDuration => CombatAnimationDuration / _battleSpeed;

        private sealed class FloatingText
        {
            public string Text;
            public Vector2 Origin;
            public Color Color;
            public float StartedAt;
            public float Duration;
            public int FontSize;
        }

        private readonly List<FloatingText> _floatingTexts = new List<FloatingText>();

        private sealed class CombatAnimation
        {
            public UnitInstance Attacker;
            public Rect Origin;
            public Rect Target;
            public BattleEvent Hit;
            public float StartedAt;
            public float Duration;
        }

        private CombatAnimation _combatAnimation;
        private readonly Queue<BattleVisual> _battleVisuals = new Queue<BattleVisual>();
        private BattleVisual _activeVisual;
        private float _visualStartedAt;
        private bool BattleVisualsPlaying => _activeVisual != null || _battleVisuals.Count > 0;
        private bool CombatAnimating => _combatAnimation != null
            && Time.unscaledTime - _combatAnimation.StartedAt < _combatAnimation.Duration;

        private sealed class BattleVisual
        {
            public BattleEvent Event;
            public CombatAnimation Combat;
            public float Duration;
        }

        private void Update()
        {
            PumpDebug();
            float now = Time.unscaledTime;
            for (int i = _floatingTexts.Count - 1; i >= 0; i--)
                if (now - _floatingTexts[i].StartedAt >= _floatingTexts[i].Duration)
                    _floatingTexts.RemoveAt(i);
            if (_activeVisual != null && now - _visualStartedAt >= _activeVisual.Duration)
            {
                _activeVisual = null;
                _combatAnimation = null;
            }
            if (_activeVisual != null || _battleVisuals.Count == 0) return;
            _activeVisual = _battleVisuals.Dequeue();
            _visualStartedAt = now;
            _combatAnimation = _activeVisual.Combat;
            if (_combatAnimation != null) _combatAnimation.StartedAt = _visualStartedAt;
        }

        private void ResetBattleVisuals()
        {
            _battleVisuals.Clear();
            _floatingTexts.Clear();
            _activeVisual = null;
            _combatAnimation = null;
        }

        private void SpawnFloatingText(string text, Vector2 origin, Color color, int fontSize = 24, float duration = 1.05f)
        {
            if (string.IsNullOrEmpty(text)) return;
            float offset = (_floatingTexts.Count % 3) * 16f - 16f;
            _floatingTexts.Add(new FloatingText
            {
                Text = text,
                Origin = new Vector2(origin.x + offset, origin.y),
                Color = color,
                StartedAt = Time.unscaledTime,
                Duration = duration / Mathf.Max(1f, _battleSpeed * 0.85f),
                FontSize = fontSize
            });
        }

        private static Vector2 TargetCenterFor(int playerId, int boardIndex)
        {
            bool enemy = playerId == 1;
            if (boardIndex >= 0 && boardIndex < GameRules.BoardLimit)
                return BattleUnitRect(boardIndex, enemy ? 251 : 489).center;
            return new Rect(53, enemy ? 277 : 503, 190, 158).center;
        }

        private void QueueFloatingText(BattleEvent e)
        {
            if (e == null) return;
            switch (e.Kind)
            {
                case "skill-damage":
                    if (e.Damage > 0)
                        SpawnFloatingText("−" + e.Damage, TargetCenterFor(e.CounterDamage, e.BoardIndex), GameTheme.Red, 28, 1.1f);
                    break;
                case "weapon":
                    if (e.Damage > 0)
                        SpawnFloatingText("−" + e.Damage, TargetCenterFor(1 - e.PlayerId, e.BoardIndex), GameTheme.Gold, 26, 1.1f);
                    break;
                case "heal":
                case "skill-heal":
                    if (e.Damage > 0)
                        SpawnFloatingText("+" + e.Damage, TargetCenterFor(e.PlayerId, e.BoardIndex), GameTheme.Jade, 28, 1.1f);
                    break;
                case "shield":
                    SpawnFloatingText("KHIÊN!", TargetCenterFor(e.PlayerId, e.BoardIndex), GameTheme.Gold, 22, 1.0f);
                    break;
                case "trap":
                    SpawnFloatingText("BẪY!", new Vector2(1110, e.PlayerId == 1 ? 196 : 692), GameTheme.Gold, 24, 1.2f);
                    break;
                case "boss":
                    SpawnFloatingText("BOSS!", new Vector2(148, 350), GameTheme.Red, 26, 1.25f);
                    break;
                case "fatigue":
                    SpawnFloatingText("MỆT MỎI!", new Vector2(148, 565), GameTheme.Red, 22, 1.15f);
                    break;
                case "buy":
                    if (e.PlayerId == 0 && e.Card != null)
                        SpawnFloatingText("−" + e.Card.Cost + " LƯƠNG", new Vector2(215, 694), GameTheme.Gold, 19, 0.9f);
                    break;
                case "sell":
                    if (e.PlayerId == 0 && e.Damage > 0)
                        SpawnFloatingText("+" + e.Damage + " LƯƠNG", new Vector2(215, 694), GameTheme.Jade, 20, 0.95f);
                    break;
                case "equip":
                    if (e.PlayerId == 0)
                        SpawnFloatingText("VŨ KHÍ!", new Vector2(745, 560), GameTheme.Gold, 24, 1.1f);
                    break;
            }
        }

        private void DrawFloatingTexts()
        {
            if (_floatingTexts.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < _floatingTexts.Count; i++)
            {
                FloatingText item = _floatingTexts[i];
                float progress = Mathf.Clamp01((now - item.StartedAt) / item.Duration);
                float alpha = 1f - progress * progress;
                float y = item.Origin.y - 22f - progress * 54f;
                Rect shadow = new Rect(item.Origin.x - 118, y + 2, 240, 42);
                Rect label = new Rect(item.Origin.x - 120, y, 240, 42);
                GameTheme.Label(shadow, item.Text, item.FontSize, new Color(0, 0, 0, alpha * 0.85f), true, TextAnchor.MiddleCenter);
                GameTheme.Label(label, item.Text, item.FontSize, new Color(item.Color.r, item.Color.g, item.Color.b, alpha), true, TextAnchor.MiddleCenter);
            }
        }

        private void QueuePublicBattleVisual(BattleEvent battleEvent)
        {
            CardDefinition card = battleEvent.Card;
            if (card == null) return;
            if (battleEvent.Kind == "death")
                _battleVisuals.Enqueue(new BattleVisual { Event = battleEvent, Duration = .55f / _battleSpeed });
            else if (battleEvent.Kind == "trap" || (battleEvent.Kind == "play" && card.Type == CardType.Tactic))
                _battleVisuals.Enqueue(new BattleVisual
                {
                    Event = battleEvent, Duration = (1.8f + Mathf.Min(card.Description.Length * .004f, 1.5f)) / _battleSpeed
                });
        }
        private void DrawBattle()
        {
            if (_battle == null) { Navigate(Page.Campaign); return; }
            BattleState state = _battle.Service.State;
            PlayerState you = state.Players[0], enemy = state.Players[1];
            GUI.enabled = !_settings && !_confirmLeave && state.Result == BattleResult.InProgress
                && (!BattleVisualsPlaying || state.Phase == BattlePhase.Combat);
            HandleFormationPointer(state, you);
            bool yourTurn = (state.Phase == BattlePhase.Preparation ? !you.IsReady : state.Phase == BattlePhase.Combat && state.CurrentPlayerId == 0) && !_aiBusy;
            DrawBattleBoard(yourTurn);
            GameTheme.Label(new Rect(53, 164, 560, 32), _stage.MapName.ToUpperInvariant() + "  /  " + _stage.Name, 23, GameTheme.Gold, true);
            GameTheme.Tag(new Rect(53, 202, 158, 29), GameTheme.DifficultyName(state.Difficulty), GameTheme.Muted);
            string enemyShop = "DÃY ĐỊCH " + enemy.Shop.Count(card => card != null) + "/" + enemy.Shop.Count;
            if (enemy.IsShopLocked) enemyShop += "  ·  ĐÃ KHÓA";
            GameTheme.Label(new Rect(240, 202, 540, 32), "ĐỊCH   " + enemy.Supply + "/" + GameRules.SupplyLimit + " LƯƠNG     " + enemyShop, 17, GameTheme.TextColor, true);
            float enemyHandX = 744 - (enemy.Hand.Count * 32 - 5) / 2f;
            for (int i = 0; i < enemy.Hand.Count; i++)
            {
                Rect back = new Rect(enemyHandX + i * 32, 160, 27, 36);
                GameTheme.Fill(back, GameTheme.Hex("263D3A"));
                GameTheme.Border(back, GameTheme.Hex("A48455"));
                GameTheme.Label(back, "◇", 17, GameTheme.Gold, false, TextAnchor.MiddleCenter);
            }
            for (int i = 0; i < 2; i++)
            {
                Rect r = new Rect(1035 + i * 90, 163, 78, 66);
                bool occupied = enemy.Hidden.Count > i;
                GameTheme.Fill(r, GameTheme.Ink); GameTheme.Border(r, occupied ? GameTheme.Red : GameTheme.Line);
                GameTheme.Label(r, occupied ? "?" : "Ô ÚP", occupied ? 28 : 12, occupied ? GameTheme.Red : GameTheme.Muted, true, TextAnchor.MiddleCenter);
            }
            DrawFortress(new Rect(53, 277, 190, 158), enemy, true);
            DrawFortress(new Rect(53, 503, 190, 158), you, false);
            DrawUnitRow(enemy, 251, true);
            DrawUnitRow(you, 489, false);
            string turnStatus = state.Result != BattleResult.InProgress ? "TRẬN ĐẤU KẾT THÚC"
                : _aiBusy ? "ĐỐI PHƯƠNG ĐANG TÍNH KẾ…" : yourTurn ? "ĐẾN LƯỢT BẠN" : "LƯỢT ĐỐI PHƯƠNG";
            Rect turnBanner = new Rect(53, 122, 1068, 33);
            GameTheme.Fill(turnBanner, GameTheme.Ink);
            GameTheme.Border(turnBanner, yourTurn ? GameTheme.Jade : GameTheme.Gold);
            GameTheme.Label(turnBanner, BattleRoundText(state.RoundNumber) + "  /  " + (state.Phase == BattlePhase.Preparation ? "CHUẨN BỊ · " : "GIAO CHIẾN · ") + turnStatus
                + (state.FirstPlayerId == 0 ? "  ·  BẠN ĐI TRƯỚC / ĐỊCH ĐI SAU" : "  ·  BẠN ĐI SAU / ĐỊCH ĐI TRƯỚC"),
                15, yourTurn ? GameTheme.Jade : GameTheme.Gold, true, TextAnchor.MiddleCenter);
            bool prevBannerGui = GUI.enabled;
            GUI.enabled = !_settings && !_confirmLeave;
            if (GameTheme.Button(new Rect(1128, 122, 102, 33), _battleSpeed > 1.5f ? "TỐC ĐỘ 2x" : "TỐC ĐỘ 1x", _battleSpeed > 1.5f, true, 13))
                ToggleBattleSpeed();
            GUI.enabled = prevBannerGui;
            GameTheme.Label(new Rect(53, 684, 550, 28), "BẠN   " + you.Supply + "/" + GameRules.SupplyLimit + " QUÂN LƯƠNG     KHO CHUNG " + state.ReserveCount + " LÁ", 17, GameTheme.Jade, true);
            for (int i = 0; i < 2; i++)
            {
                Rect r = new Rect(1026 + i * 94, 676, 84, 34);
                if (you.Hidden.Count > i)
                {
                    HiddenCardState hidden = you.Hidden[i];
                    bool selected = _selectedSource == hidden.Card.InstanceId;
                    GameTheme.Fill(r, selected ? GameTheme.Gold : GameTheme.Hex("354443"));
                    GameTheme.Border(r, GameTheme.Gold);
                    GameTheme.Label(r, hidden.Card.Definition.Type == CardType.Trap ? "BẪY" : "MƯU KẾ", 12, selected ? GameTheme.Ink : GameTheme.Gold, true, TextAnchor.MiddleCenter);
                    if (GameTheme.HitArea(r))
                    { SelectSource(hidden.Card.InstanceId, hidden.Card.Definition); }
                }
                else
                {
                    GameTheme.Border(r, GameTheme.Line);
                    GameTheme.Label(r, "Ô ÚP", 12, GameTheme.Muted, false, TextAnchor.MiddleCenter);
                }
            }
            bool beforeShop = GUI.enabled;
            GUI.enabled = !_settings && !_confirmLeave && state.Result == BattleResult.InProgress && _battle.GetScoutCards(0).Count == 0;
            DrawShop(you);
            GUI.enabled = beforeShop;
            DrawHand(you);
            DrawBattleSidebar(you, yourTurn);
            DrawCombatAnimation();
            DrawFloatingTexts();
            DrawPublicBattleVisual();
            DrawFormationDrag(you);
            GUI.enabled = !_settings && !_confirmLeave;
            if (!BattleVisualsPlaying && (state.Phase == BattlePhase.Ended || state.Result != BattleResult.InProgress)) DrawBattleResult(state);
            if (!BattleVisualsPlaying && _battle != null && state.Result == BattleResult.InProgress && _battle.GetScoutCards(0).Count > 0) DrawScoutOverlay();
        }

        private static void DrawBattleBoard(bool yourTurn)
        {
            Color bronze = GameTheme.Hex("A48455");
            Rect board = new Rect(30, 116, 1225, 608);
            GameTheme.Texture(board, GameArt.BattleTable);
            GameTheme.Fill(new Rect(262, 236, 972, 205), new Color(.29f, .13f, .10f, .29f));
            GameTheme.Fill(new Rect(262, 483, 972, 195), new Color(.085f, .25f, .22f, .34f));
            GameTheme.Border(new Rect(262, 236, 972, 205), bronze * (yourTurn ? .45f : .82f));
            GameTheme.Border(new Rect(262, 483, 972, 195), yourTurn ? GameTheme.Jade * .72f : bronze * .45f);
            GameTheme.Fill(new Rect(262, 463, 972, 2), bronze);
            GameTheme.Fill(new Rect(249, 236, 2, 442), bronze * .66f);
            Rect handDock = new Rect(30, 832, 1225, 150);
            GameTheme.Texture(handDock, GameArt.BattleTable);
            GameTheme.Fill(new Rect(39, 854, 1207, 1), bronze * .55f);
        }

        private void DrawUnitRow(PlayerState player, float y, bool enemy)
        {
            for (int i = 0; i < GameRules.BoardLimit; i++)
            {
                Rect slot = BattleUnitRect(i, y);
                bool front = GameRules.IsFrontlineSlot(i);
                UnitInstance unit = player.UnitAtSlot(i);
                Color rim = enemy ? GameTheme.Red : GameTheme.Jade;
                GameTheme.Label(new Rect(slot.x - 28, slot.y + 32, 24, 22), (i + 1).ToString(), 13, rim, true, TextAnchor.MiddleCenter);
                if (unit == null)
                {
                    GameTheme.Texture(slot, GameArt.BattleSlot);
                    bool destination = !enemy && _pending.Any(c => (c is MoveUnitCommand move && move.Destination == FormationZone.Board && move.SlotIndex == i) ||
                        (c is PlayCardCommand play && play.SlotIndex == i));
                    GameTheme.Border(slot, destination ? GameTheme.Gold : GameTheme.Line);
                    GameTheme.Label(new Rect(slot.x, slot.y + 30, slot.width, 25), front ? "TIỀN TUYẾN" : "HẬU TUYẾN", 12, GameTheme.Muted, false, TextAnchor.MiddleCenter);
                    if (!enemy && GameTheme.HitArea(slot)) TryBoardSlot(i);
                    continue;
                }
                bool target = IsPossibleTarget(unit.InstanceId) || (!enemy && _pending.OfType<MoveUnitCommand>().Any(c => c.Destination == FormationZone.Board && c.SlotIndex == i));
                bool selected = _selectedSource == unit.InstanceId || _battle.Service.State.ActiveUnitId == unit.InstanceId;
                if (!CombatAnimating || unit != _combatAnimation.Attacker)
                    DrawBattleCard(slot, unit.Definition, selected || target, unit);
                if (GameTheme.HitArea(slot))
                {
                    if (_pending.Count > 0 && TryTarget(unit.InstanceId)) continue;
                    if (!enemy)
                    {
                        if (TryBoardSlot(i)) continue;
                        SelectSource(unit.InstanceId, unit.Definition);
                        _pending = _legal.Where(c => c.SourceId == unit.InstanceId &&
                            (c.Kind == CommandKind.Attack || c.Kind == CommandKind.Heal || (c is MoveUnitCommand move && move.Destination == FormationZone.Board))).ToList();
                    }
                    else if (_pending.Count == 0) SelectSource("", unit.Definition);
                }
            }
        }

        private bool TryBoardSlot(int slot)
        {
            IGameCommand command = _pending.FirstOrDefault(c => (c is MoveUnitCommand move && move.Destination == FormationZone.Board && move.SlotIndex == slot) ||
                (c is PlayCardCommand play && play.SlotIndex == slot));
            if (command == null) return false;
            Execute(command); return true;
        }

        private static Rect BattleUnitRect(int index, float y)
        {
            bool front = GameRules.IsFrontlineSlot(index);
            bool enemy = y < 450;
            float rowY = y + (front == enemy ? 100 : 0);
            float x = front ? 556 + index * 250 : 433 + (index - GameRules.FrontlineSize) * 247;
            return new Rect(x, rowY, 194, 86);
        }

        private ValidationResult ExecuteWithCombatAnimation(BattleController controller, IGameCommand command)
        {
            if (!(command is AttackCommand attack)) return controller.Execute(command);

            BattleState state = controller.Service.State;
            bool isEnemy = attack.PlayerId == 1;
            var attacking = state.Players[attack.PlayerId].Board.ToList();
            var defending = state.Players[1 - attack.PlayerId].Board.ToList();
            int sourceIndex = attacking.FindIndex(unit => unit.InstanceId == attack.SourceId);
            if (sourceIndex < 0) return controller.Execute(command);
            int targetIndex = defending.FindIndex(unit => unit.InstanceId == attack.TargetId);
            Rect origin = BattleUnitRect(attacking[sourceIndex].SlotIndex, isEnemy ? 251 : 489);
            Rect target = targetIndex >= 0 ? BattleUnitRect(defending[targetIndex].SlotIndex, isEnemy ? 489 : 251)
                : new Rect(53, isEnemy ? 503 : 277, 190, 158);

            void CaptureHit(BattleEvent battleEvent)
            {
                if (battleEvent.Kind != "attack") return;
                float duration = EffectiveCombatDuration;
                _battleVisuals.Enqueue(new BattleVisual
                {
                    Duration = duration,
                    Combat = new CombatAnimation
                    {
                        Attacker = attacking[sourceIndex], Origin = origin, Target = target, Hit = battleEvent, Duration = duration
                    }
                });
            }
            controller.EventReceived += CaptureHit;
            try
            {
                return controller.Execute(command);
            }
            finally
            {
                controller.EventReceived -= CaptureHit;
            }
        }

        private void DrawPublicBattleVisual()
        {
            if (_activeVisual?.Event == null) return;
            BattleEvent moment = _activeVisual.Event;
            CardDefinition card = moment.Card;
            float progress = Mathf.Clamp01((Time.unscaledTime - _visualStartedAt) / _activeVisual.Duration);
            if (moment.Kind == "death")
            {
                Rect slot = BattleUnitRect(moment.BoardIndex, moment.PlayerId == 1 ? 251 : 489);
                Texture2D image = GameArt.Portrait(card);
                Color previous = GUI.color;
                GUI.color = new Color(1f, .78f, .6f, 1f - progress);
                for (int row = 0; row < 2; row++)
                for (int column = 0; column < 2; column++)
                {
                    Rect part = new Rect(slot.x + column * slot.width / 2 + (column == 0 ? -1 : 1) * progress * 40,
                        slot.y + row * slot.height / 2 + (row == 0 ? -1 : 1) * progress * 42, slot.width / 2, slot.height / 2);
                    GUI.DrawTextureWithTexCoords(GameTheme.PixelRect(part), image, new Rect(column * .5f, (1 - row) * .5f, .5f, .5f));
                }
                GUI.color = previous;
                GameTheme.Label(new Rect(slot.x - 12, slot.y + 48 + progress * 15, slot.width + 24, 33),
                    "TỬ TRẬN", 20, new Color(1, .63f, .42f, 1 - progress), true, TextAnchor.MiddleCenter);
                return;
            }

            Color accent = GameTheme.RarityColor(card.Rarity);
            GameTheme.Fill(new Rect(0, 92, Width, Height - 92), new Color(.02f, .05f, .05f, .32f));
            GameTheme.Panel(new Rect(434, 330, 732, 311), true);
            string owner = moment.PlayerId == 0 ? "BẠN" : "ĐỊCH";
            GameTheme.Label(new Rect(461, 353, 680, 34), owner + (moment.Kind == "trap" ? " KÍCH HOẠT BẪY" : " DÙNG MƯU KẾ"),
                21, moment.PlayerId == 0 ? GameTheme.Jade : GameTheme.Red, true, TextAnchor.MiddleCenter);
            Rect art = new Rect(463, 402, 190, 190);
            GameTheme.Texture(art, GameArt.Portrait(card), ScaleMode.ScaleAndCrop);
            GameTheme.Border(art, accent, 3);
            GameTheme.Label(new Rect(681, 402, 447, 51), card.Name, 28, accent, true);
            GameTheme.Label(new Rect(681, 463, 447, 151), card.Description, 18);
        }

        private void DrawCombatAnimation()
        {
            if (!CombatAnimating) return;
            CombatAnimation effect = _combatAnimation;
            float progress = (Time.unscaledTime - effect.StartedAt) / Mathf.Max(0.05f, effect.Duration);
            float lunge = Mathf.Sin(Mathf.PI * Mathf.Clamp01(progress / .64f)) * .55f;
            Rect moving = new Rect(
                effect.Origin.x + (effect.Target.center.x - effect.Origin.center.x) * lunge,
                effect.Origin.y + (effect.Target.center.y - effect.Origin.center.y) * lunge,
                effect.Origin.width, effect.Origin.height);
            if (progress < .64f || effect.Attacker.Health > 0)
                DrawBattleCard(moving, effect.Attacker.Definition, true, effect.Attacker);
            if (progress > .17f)
            {
                float impact = Mathf.Clamp01((progress - .17f) / .83f);
                DrawCombatImpact(effect.Target, effect.Hit.Damage, impact);
                if (effect.Hit.CounterDamage > 0)
                    DrawCombatImpact(effect.Origin, effect.Hit.CounterDamage, impact);
            }
        }

        private static void DrawCombatImpact(Rect area, int damage, float progress)
        {
            float flash = 1 - Mathf.Clamp01(progress * 3);
            Color glow = damage > 0 ? GameTheme.Red : GameTheme.Gold;
            GameTheme.Fill(area, new Color(glow.r, glow.g, glow.b, flash * .48f));
            GameTheme.Border(area, new Color(glow.r, glow.g, glow.b, flash), 4);
            Rect number = new Rect(area.center.x - 48, area.y + 4 - progress * 45, 96, 46);
            GameTheme.Label(number, damage > 0 ? "−" + damage : "0", 30,
                new Color(glow.r, glow.g, glow.b, 1 - progress), true, TextAnchor.MiddleCenter);
        }

        private void DrawFortress(Rect rect, PlayerState player, bool enemy)
        {
            string id = "fortress:" + player.Id;
            bool target = IsPossibleTarget(id);
            GameTheme.Fill(rect, GameTheme.Ink);
            GameTheme.Border(rect, target ? GameTheme.Gold : enemy ? GameTheme.Red * .65f : GameTheme.Jade * .65f, target ? 3 : 1);
            GameTheme.Label(new Rect(rect.x, rect.y + 15, rect.width, 28), enemy ? (_stage.IsBoss ? _stage.Name.ToUpperInvariant() : "THÀNH ĐỊCH") : "THÀNH CỦA BẠN", 15, enemy ? GameTheme.Red : GameTheme.Jade, true, TextAnchor.MiddleCenter);
            GameTheme.Label(new Rect(rect.x, rect.y + 41, rect.width, 59), Math.Max(0, player.FortressHealth).ToString(), 44, GameTheme.TextColor, false, TextAnchor.MiddleCenter, true);
            Rect bar = new Rect(rect.x + 19, rect.y + 108, rect.width - 38, 7);
            GameTheme.Fill(bar, GameTheme.Line);
            GameTheme.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(player.FortressHealth / (float)player.MaxFortressHealth), bar.height), enemy ? GameTheme.Red : GameTheme.Jade);
            GameTheme.Label(new Rect(rect.x, rect.y + 117, rect.width, 17), "/ " + player.MaxFortressHealth + " MÁU", 12, GameTheme.Muted, false, TextAnchor.MiddleCenter);
            if (GameRules.HasLivingDefenders(player))
                GameTheme.Label(new Rect(rect.x, rect.y + 134, rect.width, 22), enemy ? "HẠ HẾT QUÂN ĐỊCH TRƯỚC" : "CÓ QUÂN TRẤN GIỮ",
                    12, GameTheme.Gold, true, TextAnchor.MiddleCenter);
            if (GameTheme.HitArea(rect) && _pending.Count > 0) TryTarget(id);
        }

        private void DrawShop(PlayerState you)
        {
            Rect panel = new Rect(30, 726, 1225, 98);
            GameTheme.Texture(panel, GameArt.BattleTable);
            GameTheme.Border(panel, GameTheme.Gold * .62f);
            GameTheme.Label(new Rect(47, 734, 171, 23), "DÃY MUA CỦA BẠN", 15, GameTheme.Gold, true);
            IGameCommand toggleLock = _legal.FirstOrDefault(command => command.Kind == CommandKind.ToggleShopLock);
            if (GameTheme.Button(new Rect(47, 759, 164, 25), you.IsShopLocked ? "MỞ KHÓA DÃY" : "KHÓA VÒNG NÀY",
                you.IsShopLocked, toggleLock != null, 13)) Execute(toggleLock);
            IGameCommand roll = _legal.FirstOrDefault(command => command.Kind == CommandKind.RollShop);
            if (GameTheme.Button(new Rect(47, 789, 164, 25), "ROLL · " + GameRules.ShopRollCost + " LƯƠNG",
                true, roll != null, 13)) Execute(roll);

            for (int index = 0; index < you.Shop.Count; index++)
            {
                Rect slot = new Rect(226 + index * 202, 735, 194, 80);
                CardInstance card = you.Shop[index];
                GameTheme.Fill(slot, GameTheme.Ink);
                if (card == null)
                {
                    GameTheme.Border(slot, GameTheme.Line);
                    GameTheme.Label(slot, "Ô TRỐNG", 13, GameTheme.Muted, false, TextAnchor.MiddleCenter);
                    continue;
                }

                bool selected = _selectedSource == card.InstanceId;
                Rarity tier = card.Definition.Rarity;
                Color rarity = GameTheme.RarityColor(tier);
                GameTheme.Border(slot, selected && tier != Rarity.Soldier ? GameTheme.TextColor : rarity, selected ? 2 : 1);
                Rect portrait = new Rect(slot.x + 4, slot.y + 4, 59, 72);
                Rect title = new Rect(slot.x + 68, slot.y + 4, 119, 41);
                GameTheme.Texture(portrait, GameArt.Portrait(card.Definition), ScaleMode.ScaleAndCrop);
                if (tier == Rarity.Soldier) DrawSoldierLabel(new Rect(portrait.x, portrait.yMax - 15, portrait.width, 15));
                GameTheme.Label(title, card.Definition.Name.Replace(" [Tạm]", ""),
                    14, GameTheme.TextColor, true, TextAnchor.MiddleLeft);
                bool portraitSelected = GameTheme.HitArea(portrait);
                bool titleSelected = GameTheme.HitArea(title);
                if (portraitSelected || titleSelected) SelectSource(card.InstanceId, card.Definition);

                var buy = _legal.OfType<BuyCardCommand>().FirstOrDefault(command => command.SlotIndex == index);
                bool canBuy = buy != null;
                if (GameTheme.Button(new Rect(slot.x + 67, slot.y + 46, 122, 29), "MUA · " + card.Cost + " LƯƠNG",
                    canBuy, canBuy, 13)) Execute(buy);
            }
        }

        private static Rect WaitingSlotRect(int slot) => new Rect(32 + slot * 153, 861, 144, 116);

        private void DrawHand(PlayerState you)
        {
            GameTheme.Label(new Rect(38, 836, 1000, 19), "HÀNG CHỜ / BÀI TRÊN TAY  ·  " + you.Hand.Count + "/" + GameRules.HandLimit
                + "     ·     KÉO THẢ ĐỂ XẾP QUÂN     ·     BÀI BỎ " + you.Discard.Count, 14, GameTheme.TextColor, true);
            for (int slot = 0; slot < GameRules.HandLimit; slot++)
            {
                Rect rect = WaitingSlotRect(slot);
                var card = you.HandCardAtSlot(slot);
                if (card == null)
                {
                    GameTheme.Fill(rect, GameTheme.Ink); GameTheme.Border(rect, GameTheme.Line);
                    GameTheme.Label(rect, "Ô CHỜ " + (slot + 1), 12, GameTheme.Muted, false, TextAnchor.MiddleCenter);
                    continue;
                }
                DrawBattleCard(rect, card.Definition, _selectedSource == card.InstanceId, you.WaitingUnit(card.InstanceId));
                if (card.UsableFromRound > _battle.Service.State.RoundNumber)
                {
                    GameTheme.Fill(new Rect(rect.x, rect.yMax - 25, rect.width, 25), GameTheme.Ink);
                    GameTheme.Label(new Rect(rect.x, rect.yMax - 25, rect.width, 25), "Dùng từ vòng sau", 12, GameTheme.Gold, true, TextAnchor.MiddleCenter);
                }
                if (GameTheme.HitArea(rect)) SelectSource(card.InstanceId, card.Definition);
            }
        }

        private void CancelFormationDrag() { _dragSource = ""; _dragging = false; }

        private void HandleFormationPointer(BattleState state, PlayerState you)
        {
            Event input = Event.current;
            bool allowed = state.Phase == BattlePhase.Preparation && !you.IsReady && !_aiBusy && !BattleVisualsPlaying && !_settings && !_confirmLeave && _battle.GetScoutCards(0).Count == 0;
            if (!allowed || (input.type == EventType.KeyDown && input.keyCode == KeyCode.Escape))
            { CancelFormationDrag(); return; }
            if (input.type == EventType.MouseDown && input.button == 0)
            {
                if (_pending.Any(c => !string.IsNullOrEmpty(c.TargetId))) return;
                string source = "";
                foreach (var unit in you.Board)
                    if (GameTheme.PixelRect(BattleUnitRect(unit.SlotIndex, 489)).Contains(input.mousePosition)) source = unit.InstanceId;
                foreach (var card in you.Hand)
                    if (card.Definition is UnitDefinition && GameTheme.PixelRect(WaitingSlotRect(card.HandSlot)).Contains(input.mousePosition)) source = card.InstanceId;
                if (source.Length == 0) return;
                _dragSource = source; _dragStart = input.mousePosition; _dragging = false;
                input.Use(); return;
            }
            if (_dragSource.Length == 0) return;
            if (input.type == EventType.MouseDrag)
            {
                float dx = input.mousePosition.x - _dragStart.x, dy = input.mousePosition.y - _dragStart.y;
                if (dx * dx + dy * dy > 36) _dragging = true;
                input.Use(); return;
            }
            if (input.type != EventType.MouseUp || input.button != 0) return;
            string sourceId = _dragSource; bool dragged = _dragging; CancelFormationDrag();
            if (dragged)
            {
                MoveUnitCommand command = null;
                for (int slot = 0; slot < GameRules.BoardLimit; slot++)
                    if (GameTheme.PixelRect(BattleUnitRect(slot, 489)).Contains(input.mousePosition)) command = new MoveUnitCommand(0, sourceId, slot);
                for (int slot = 0; slot < GameRules.HandLimit; slot++)
                    if (GameTheme.PixelRect(WaitingSlotRect(slot)).Contains(input.mousePosition)) command = new MoveUnitCommand(0, sourceId, slot, FormationZone.Waiting);
                input.Use();
                if (command != null) Execute(command);
                return;
            }
            var boardUnit = you.Board.FirstOrDefault(u => u.InstanceId == sourceId);
            var handCard = you.Hand.FirstOrDefault(c => c.InstanceId == sourceId);
            if (boardUnit != null && GameTheme.PixelRect(BattleUnitRect(boardUnit.SlotIndex, 489)).Contains(input.mousePosition))
            {
                input.Use();
                if (TryBoardSlot(boardUnit.SlotIndex)) return;
                SelectSource(sourceId, boardUnit.Definition);
                _pending = _legal.Where(c => c.SourceId == sourceId && c is MoveUnitCommand move && move.Destination == FormationZone.Board).ToList();
            }
            else if (handCard != null && GameTheme.PixelRect(WaitingSlotRect(handCard.HandSlot)).Contains(input.mousePosition))
            { input.Use(); SelectSource(sourceId, handCard.Definition); }
        }

        private void DrawFormationDrag(PlayerState you)
        {
            if (!_dragging || _dragSource.Length == 0) return;
            var unit = you.Board.FirstOrDefault(u => u.InstanceId == _dragSource) ?? you.WaitingUnit(_dragSource);
            CardDefinition definition = unit?.Definition ?? you.Hand.FirstOrDefault(c => c.InstanceId == _dragSource)?.Definition;
            if (definition == null) { CancelFormationDrag(); return; }
            Vector2 point = GameTheme.DesignPoint(Event.current.mousePosition);
            DrawBattleCard(new Rect(point.x - 97, point.y - 43, 194, 86), definition, true, unit);
        }

        private void DrawBattleSidebar(PlayerState you, bool yourTurn)
        {
            Rect controls = new Rect(1278, 116, 292, 862);
            GameTheme.Texture(controls, GameArt.BattleTable);
            GameTheme.Fill(new Rect(1290, 127, 268, 837), new Color(.034f, .09f, .085f, .83f));
            GameTheme.Border(controls, GameTheme.Hex("A48455"), 2);
            GameTheme.Label(new Rect(1300, 135, 245, 28), "THẾ TRẬN", 18, GameTheme.Gold, true);
            if (_selectedDefinition != null)
            {
                DrawSelectedCard(_selectedDefinition);
                List<IGameCommand> sourceActions = _legal.Where(a => a.SourceId == _selectedSource).ToList();
                IGameCommand play = sourceActions.FirstOrDefault(a => a.Kind == CommandKind.PlayCard || a.Kind == CommandKind.RevealTactic || a.Kind == CommandKind.EquipWeapon);
                IGameCommand hidden = sourceActions.FirstOrDefault(a => a.Kind == CommandKind.SetHidden);
                IGameCommand sell = sourceActions.FirstOrDefault(a => a.Kind == CommandKind.SellUnit);
                if (play != null && GameTheme.Button(new Rect(1300, 532, 246, 43), play.Kind == CommandKind.EquipWeapon ? "GẮN VŨ KHÍ" : play.Kind == CommandKind.RevealTactic ? "LẬT MƯU KẾ" : "CHƠI BÀI", true, yourTurn, 15))
                    BeginAction(sourceActions.Where(a => a.Kind == play.Kind).ToList());
                if (hidden != null && GameTheme.Button(new Rect(1300, 584, 246, 40), "ÚP BÀI", false, yourTurn, 15)) Execute(hidden);
                if (_selectedDefinition is UnitDefinition && (you.Board.Any(u => u.InstanceId == _selectedSource) || you.Hand.Any(c => c.InstanceId == _selectedSource)))
                {
                    string label = "BÁN QUÂN · NHẬN " + GameRules.GetSaleValue(you, _selectedSource) + " LƯƠNG";
                    if (GameTheme.Button(new Rect(1300, 584, 246, 40), label, false, sell != null, 14)) Execute(sell);
                }
                if (_pending.Count > 0)
                    GameTheme.Label(new Rect(1300, 635, 246, 62), _pending.Any(c => c is MoveUnitCommand) ? "Chọn ô để chuyển quân hoặc đổi chỗ. Esc để hủy." : _pending.Any(c => c is PlayCardCommand play && play.SlotIndex >= 0) ? "Chọn ô tiền tuyến hoặc hậu tuyến còn trống." : _firstTarget.Length > 0 ? "Chọn mục tiêu thứ hai đang sáng viền." : "Chọn mục tiêu đang sáng viền. Esc để hủy.", 16, GameTheme.Gold);
                else if (sourceActions.Count == 0 && yourTurn)
                {
                    bool inShop = you.Shop.Any(card => card != null && card.InstanceId == _selectedSource);
                    string hint = "Chưa thể dùng thẻ này. Kiểm tra lượt chờ, ô trống và mục tiêu hợp lệ.";
                    if (you.Hand.Any(card => card.InstanceId == _selectedSource && card.UsableFromRound > _battle.Service.State.RoundNumber)) hint = "Dùng từ vòng sau.";
                    else if (inShop)
                    {
                        if (you.Hand.Count >= GameRules.HandLimit) hint = "Tay đã đủ lá. Dùng bài để có chỗ mua thêm.";
                        else if (you.Supply < _selectedDefinition.Cost) hint = "Thiếu quân lương để mua lá này.";
                        else hint = "Bấm Mua ở dãy để lấy lá vào tay.";
                    }
                    GameTheme.Label(new Rect(1300, 533, 246, 96), hint, 17, GameTheme.TextColor);
                }
            }
            else
            {
                GameTheme.Label(new Rect(1300, 205, 245, 132), "Chọn một lá ở dãy mua hoặc trên tay để xem chi tiết.", 19, GameTheme.Muted);
                if (_stage.IsBoss && _battle.Service.State.Boss != null)
                    GameTheme.Tag(new Rect(1300, 548, 245, 38), _battle.Service.State.Boss.Enraged ? "BOSS ĐÃ CUỒNG NỘ" : "CUỒNG NỘ: CÒN 20 MÁU", GameTheme.Red);
            }
            GameTheme.Fill(new Rect(1300, 715, 246, 1), GameTheme.Line);
            GameTheme.Label(new Rect(1300, 732, 246, 27), "NHẬT KÝ GIAO CHIẾN", 15, GameTheme.TextColor, true);
            int total = _battle.Log.Count;
            for (int i = Math.Max(0, total - 3), row = 0; i < total; i++, row++)
                GameTheme.Label(new Rect(1300, 767 + row * 43, 246, 40), _battle.Log[i], 13, i == total - 1 ? GameTheme.TextColor : GameTheme.Muted);
            IGameCommand end = _legal.FirstOrDefault(a => a.Kind == CommandKind.EndTurn);
            if (GameTheme.Button(new Rect(1298, 900, 250, 60), _aiBusy ? "ĐỊCH ĐANG ĐI…" : you.IsReady ? "ĐÃ SẴN SÀNG" : "SẴN SÀNG", true, yourTurn && end != null, 19)) Execute(end);
        }

        private void DrawSelectedCard(CardDefinition card)
        {
            Color accent = GameTheme.FactionColor(card.Faction);
            GameTheme.Label(new Rect(1300, 168, 245, 58), card.Name, 24, title: true);
            Rect art = new Rect(1300, 231, 246, 148);
            GameTheme.Texture(art, GameArt.Portrait(card), ScaleMode.ScaleAndCrop);
            GameTheme.CardFrame(art, card.Rarity, false);
            string stats = "GIÁ MUA " + card.Cost;
            if (card is UnitDefinition unit) stats += "   •   CÔNG " + unit.Attack + "   •   MÁU " + unit.Health;
            GameTheme.Tag(new Rect(art.xMax - 114, art.yMax - 23, 111, 20), GameTheme.RarityName(card.Rarity), GameTheme.RarityColor(card.Rarity));
            GameTheme.Label(new Rect(1300, 390, 246, 23), stats, 14, accent, true);
            if (card.Rarity == Rarity.Soldier) return;

            const float textWidth = 198;
            string description = card.Description;
            var selectedUnit = _battle.Service.State.Players[0].Board.FirstOrDefault(u => u.InstanceId == _selectedSource)
                ?? _battle.Service.State.Players[0].WaitingUnit(_selectedSource);
            if (selectedUnit?.EquippedWeapon != null) description += "\n\nVŨ KHÍ: " + selectedUnit.EquippedWeapon.Definition.Name + "\n" + selectedUnit.EquippedWeapon.Definition.Description;
            float textHeight = GameTheme.TextHeight(description, textWidth, 16);
            _cardDetailScroll = GameTheme.BeginScrollView(new Rect(1300, 423, 246, 98), _cardDetailScroll,
                new Rect(0, 0, textWidth, textHeight));
            GameTheme.Label(new Rect(0, 0, textWidth, textHeight), description, 16);
            GUI.EndScrollView();
        }

        private void SelectSource(string id, CardDefinition definition)
        {
            if (_selectedSource != id || _selectedDefinition != definition) _cardDetailScroll = default;
            _selectedSource = id;
            _selectedDefinition = definition;
            _pending.Clear();
            _firstTarget = "";
            Click();
        }

        private void BeginAction(List<IGameCommand> candidates)
        {
            if (candidates.Count == 0) return;
            if (candidates.Any(c => c is PlayCardCommand play && play.SlotIndex >= 0))
            { _pending = candidates; _firstTarget = ""; return; }
            IGameCommand noTarget = candidates.FirstOrDefault(a => string.IsNullOrEmpty(a.TargetId));
            if (noTarget != null) { Execute(noTarget); return; }
            _pending = candidates; _firstTarget = "";
        }

        private bool IsPossibleTarget(string id)
        { return _pending.Any(c => (_firstTarget.Length == 0 ? c.TargetId : c.SecondaryTargetId) == id); }

        private bool TryTarget(string id)
        {
            List<IGameCommand> matches = _pending.Where(c => (_firstTarget.Length == 0 ? c.TargetId : c.SecondaryTargetId) == id).ToList();
            if (matches.Count == 0) return false;
            if (_firstTarget.Length > 0 || string.IsNullOrEmpty(matches[0].SecondaryTargetId)) Execute(matches[0]);
            else { _firstTarget = id; _pending = matches; Click(); }
            return true;
        }

        private static string BattleRoundText(int round)
        {
            return "VÒNG " + round;
        }

        private void DrawBattleResult(BattleState state)
        {
            bool won = state.Result == BattleResult.PlayerWin;
            GameTheme.Fill(new Rect(0, 92, Width, 908), new Color(0, 0, 0, .82f));
            GameTheme.Panel(new Rect(370, 200, 860, 595), true);
            GameTheme.Label(new Rect(410, 232, 780, 34), _stage.MapName.ToUpperInvariant() + "  ·  " + _stage.Name.ToUpperInvariant(), 17, GameTheme.Muted, true, TextAnchor.MiddleCenter);
            GameTheme.Label(new Rect(410, 272, 780, 74), won ? "CHIẾN THẮNG" : state.Result == BattleResult.Draw ? "BẤT PHÂN THẮNG BẠI" : "BẠI TRẬN", 46, won ? GameTheme.Gold : GameTheme.Red, true, TextAnchor.MiddleCenter, true);
            GameTheme.Label(new Rect(430, 352, 740, 56), won ? "Ải đã hoàn thành. Tiến độ chiến dịch được ghi nhận." : "Bạn sẽ có kho bài đầy đủ khi đánh lại. Các ải đã hoàn thành vẫn được lưu.", 19, GameTheme.Muted, false, TextAnchor.MiddleCenter);

            if (_stats != null)
            {
                string[] titles =
                {
                    "SỐ VÒNG ĐẤU",
                    "SÁT THƯƠNG GÂY RA",
                    "HỒI PHỤC",
                    "QUÂN ĐỊCH HẠ GỤC",
                    "MUA BÀI / ROLL",
                    "BẪY / KHIÊN PHÁ"
                };
                string[] values =
                {
                    _stats.RoundsPlayed.ToString(),
                    _stats.PlayerDamageDealt.ToString(),
                    _stats.PlayerHealingDone.ToString(),
                    _stats.EnemyUnitsDefeated.ToString(),
                    _stats.PlayerCardsBought + " / " + _stats.PlayerRolls,
                    _stats.TrapsTriggered + " / " + _stats.ShieldsBroken
                };
                Color[] colors = { GameTheme.Gold, GameTheme.Red, GameTheme.Jade, GameTheme.Gold, GameTheme.TextColor, GameTheme.Gold };
                for (int i = 0; i < 6; i++)
                {
                    int col = i % 3;
                    int row = i / 3;
                    Rect cell = new Rect(425 + col * 255, 428 + row * 110, 240, 94);
                    GameTheme.Fill(cell, GameTheme.Ink);
                    GameTheme.Border(cell, GameTheme.Line);
                    GameTheme.Label(new Rect(cell.x + 10, cell.y + 12, cell.width - 20, 22), titles[i], 12, GameTheme.Muted, true, TextAnchor.MiddleCenter);
                    GameTheme.Label(new Rect(cell.x + 10, cell.y + 38, cell.width - 20, 44), values[i], 30, colors[i], true, TextAnchor.MiddleCenter);
                }
            }

            if (GameTheme.Button(new Rect(470, 695, 305, 58), "VỀ CHIẾN DỊCH", true, true, 18)) LeaveBattle();
            if (GameTheme.Button(new Rect(825, 695, 305, 58), "ĐÁNH LẠI", false, true, 18)) StartBattle(_stage);
        }

        private void DrawScoutOverlay()
        {
            IReadOnlyList<CardInstance> cards = _battle.GetScoutCards(0);
            GameTheme.Fill(new Rect(0, 92, Width, 908), new Color(0, 0, 0, .86f));
            GameTheme.Panel(new Rect(370, 236, 860, 502), true);
            GameTheme.Label(new Rect(405, 268, 790, 45), "TRINH SÁT", 31, GameTheme.Gold, true, TextAnchor.MiddleCenter);
            GameTheme.Label(new Rect(405, 324, 790, 53), "Các lá có thể rút miễn phí trong vòng này nếu kho chung còn nguyên.", 19, GameTheme.Muted, false, TextAnchor.MiddleCenter);
            float firstCardX = 800 - (200 + (cards.Count - 1) * 239) / 2f;
            for (int i = 0; i < cards.Count; i++)
            {
                Rect rect = new Rect(firstCardX + i * 239, 395, 200, 230);
                DrawCard(rect, cards[i].Definition);
                GameTheme.Label(new Rect(rect.x, 630, rect.width, 20), "DỰ KIẾN LÁ " + (i + 1), 14, GameTheme.Gold, true, TextAnchor.MiddleCenter);
            }
            if (GameTheme.Button(new Rect(665, 656, 270, 49), "ĐÓNG", true))
            {
                Report(_battle.ConfirmScout()); RefreshBattle();
            }
        }

        private string UnitActionStatus(UnitInstance unit)
        {
            if (unit.IsFrozen) return "ĐÓNG BĂNG";
            if (unit.IsSilenced) return "CÂM LẶNG";
            BattleState state = _battle?.Service.State;
            if (state != null && state.Phase == BattlePhase.Preparation) return "CHUẨN BỊ";
            if (unit.IsSummoningSick) return "DÙNG TỪ VÒNG SAU";
            if (unit.HasActed) return "ĐÃ HÀNH ĐỘNG";
            return state != null && state.ActiveUnitId == unit.InstanceId ? "ĐẾN LƯỢT" : "CHỜ ĐẾN LƯỢT";
        }

        private void DrawBattleCard(Rect rect, CardDefinition card, bool selected, UnitInstance unit = null)
        {
            if (rect.height <= 100 && card is UnitDefinition compactUnit)
            {
                DrawCompactUnitCard(rect, compactUnit, selected, unit);
                return;
            }
            Color rim = GameTheme.RarityColor(card.Rarity);
            GameTheme.Fill(new Rect(rect.x + 4, rect.y + 5, rect.width, rect.height), new Color(0, 0, 0, .4f));
            GameTheme.Fill(rect, GameTheme.Ink);
            Rect art = new Rect(rect.x + 4, rect.y + 4, rect.width - 8, rect.height - 47);
            GameTheme.Texture(art, GameArt.Portrait(card), ScaleMode.ScaleAndCrop);
            if (card.Rarity == Rarity.Soldier)
                DrawSoldierLabel(new Rect(art.x, art.y + (unit == null ? 0 : 17), 43, 15));

            Rect nameBand = new Rect(rect.x + 4, rect.yMax - 43, rect.width - 8, 39);
            GameTheme.Fill(nameBand, Color.Lerp(GameTheme.Ink, rim, .19f));
            GameTheme.Fill(new Rect(nameBand.x, nameBand.y, nameBand.width, 3), rim);
            GameTheme.Label(new Rect(nameBand.x + 3, nameBand.y + 4, nameBand.width - 6, 17),
                card.Name.Replace(" [Tạm]", ""), 12, GameTheme.TextColor, true, TextAnchor.MiddleCenter);
            if (card is UnitDefinition definition)
            {
                string stats = "CÔNG " + (unit?.Attack ?? definition.Attack) + "  •  MÁU " + (unit?.Health ?? definition.Health);
                GameTheme.Label(new Rect(nameBand.x, nameBand.y + 21, nameBand.width, 16), stats, 12,
                    unit != null && unit.Health < unit.MaxHealth ? GameTheme.Red : GameTheme.Jade, true, TextAnchor.MiddleCenter);
            }
            else
            {
                GameTheme.Label(new Rect(nameBand.x, nameBand.y + 21, nameBand.width, 16),
                    card.Type == CardType.Weapon ? "VŨ KHÍ" : card.Type == CardType.Trap ? "BẪY" : "MƯU KẾ", 12, rim, true, TextAnchor.MiddleCenter);
            }

            if (unit != null)
            {
                string status = UnitActionStatus(unit);
                string effects = (unit.HasGuard ? " HỘ VỆ" : "") + (unit.ShieldStacks > 0 ? " KHIÊN " + unit.ShieldStacks : "")
                    + (unit.PoisonTicks > 0 ? " ĐỘC" : "") + (unit.BurnTicks > 0 ? " LỬA" : "");
                GameTheme.Fill(new Rect(art.x, art.y, art.width, 17), GameTheme.Ink);
                GameTheme.Label(new Rect(art.x, art.y, art.width, 17), status, 11, GameTheme.TextColor, true, TextAnchor.MiddleCenter);
                if (effects.Length > 0)
                {
                    GameTheme.Fill(new Rect(art.x, art.yMax - 19, art.width, 19), GameTheme.Ink);
                    GameTheme.Label(new Rect(art.x, art.yMax - 19, art.width, 19), effects.Trim(), 10, GameTheme.Gold, true, TextAnchor.MiddleCenter);
                }
            }
            GameTheme.CardFrame(rect, card.Rarity, selected);
        }

        private void DrawCompactUnitCard(Rect rect, UnitDefinition card, bool selected, UnitInstance unit)
        {
            Color rim = GameTheme.RarityColor(card.Rarity);
            GameTheme.Fill(new Rect(rect.x + 4, rect.y + 5, rect.width, rect.height), new Color(0, 0, 0, .4f));
            GameTheme.Fill(rect, GameTheme.Ink);
            float portraitSize = rect.height - 8;
            Rect portrait = new Rect(rect.x + 4, rect.y + 4, portraitSize, portraitSize);
            GameTheme.Texture(portrait, GameArt.Portrait(card), ScaleMode.ScaleAndCrop);
            if (card.Rarity == Rarity.Soldier)
                DrawSoldierLabel(new Rect(portrait.x, portrait.yMax - 14, portrait.width, 14));

            if (unit?.EquippedWeapon != null)
                GameTheme.Tag(new Rect(portrait.xMax - 25, portrait.y, 25, 15), "VK", GameTheme.Gold);
            float textX = portrait.xMax + 5;
            float textWidth = rect.xMax - textX - 5;
            GameTheme.Fill(new Rect(textX - 2, rect.y + 4, textWidth + 3, rect.height - 8), Color.Lerp(GameTheme.Ink, rim, .12f));
            GameTheme.Label(new Rect(textX, rect.y + 4, textWidth, 14), unit == null ? "CHUẨN BỊ" : UnitActionStatus(unit),
                9, unit != null && unit.IsFrozen ? GameTheme.Hex("8CBFD7") : GameTheme.Muted, true, TextAnchor.MiddleCenter);
            GameTheme.Label(new Rect(textX, rect.y + 21, textWidth, 18), card.Name.Replace(" [Tạm]", ""),
                12, GameTheme.TextColor, true, TextAnchor.MiddleCenter);
            GameTheme.Label(new Rect(textX, rect.y + 42, textWidth, 16), "CÔNG " + (unit?.Attack ?? card.Attack) + " · MÁU " + (unit?.Health ?? card.Health),
                10, unit != null && unit.Health < unit.MaxHealth ? GameTheme.Red : GameTheme.Jade, true, TextAnchor.MiddleCenter);
            if (unit != null)
            {
                string effects = (unit.HasGuard ? "HỘ VỆ " : "") + (unit.ShieldStacks > 0 ? "KHIÊN " + unit.ShieldStacks + " " : "")
                    + (unit.PoisonTicks > 0 ? "ĐỘC " : "") + (unit.BurnTicks > 0 ? "LỬA" : "");
                GameTheme.Label(new Rect(textX, rect.y + 61, textWidth, 20), effects.Trim(), 9, GameTheme.Gold, true, TextAnchor.MiddleCenter);
            }
            GameTheme.CardFrame(rect, card.Rarity, selected);
        }

        private static void DrawSoldierLabel(Rect rect)
        {
            GameTheme.Fill(rect, GameTheme.Ink);
            GameTheme.Label(rect, GameTheme.RarityName(Rarity.Soldier), 10, GameTheme.RarityColor(Rarity.Soldier), true, TextAnchor.MiddleCenter);
        }

        private void DrawCard(Rect rect, CardDefinition card, UnitInstance unit = null, bool selected = false)
        {
            bool small = rect.height < 250;
            Color accent = GameTheme.FactionColor(card.Faction);
            Color rarity = GameTheme.RarityColor(card.Rarity);
            GameTheme.Fill(new Rect(rect.x + 4, rect.y + 5, rect.width, rect.height), new Color(0, 0, 0, .3f));
            GameTheme.Fill(rect, GameTheme.Hex("17252C"));
            float artHeight = small ? rect.height * .47f : rect.height * .49f;
            Rect art = new Rect(rect.x + 6, rect.y + 6, rect.width - 12, artHeight);
            GameTheme.Texture(art, GameArt.Portrait(card), ScaleMode.ScaleAndCrop);
            Rect cardBand = new Rect(rect.x + 6, rect.y + artHeight - 13, rect.width - 12, 24);
            GameTheme.Fill(cardBand, Color.Lerp(GameTheme.Ink, rarity, .24f));
            GameTheme.Label(new Rect(cardBand.x + 5, cardBand.y, 55, cardBand.height), GameTheme.FactionName(card.Faction), 11, accent, true, TextAnchor.MiddleLeft);
            GameTheme.Label(new Rect(cardBand.x + 60, cardBand.y, cardBand.width - 65, cardBand.height),
                GameTheme.RarityName(card.Rarity), 11, rarity, true, TextAnchor.MiddleRight);
            GameTheme.Fill(new Rect(rect.x + 9, rect.y + 9, 32, 34), GameTheme.Ink);
            GameTheme.Border(new Rect(rect.x + 9, rect.y + 9, 32, 34), GameTheme.Gold);
            GameTheme.Label(new Rect(rect.x + 9, rect.y + 9, 32, 34), card.Cost.ToString(), 21, GameTheme.Gold, true, TextAnchor.MiddleCenter);
            float nameY = rect.y + artHeight + 17;
            GameTheme.Label(new Rect(rect.x + 12, nameY, rect.width - 24, small ? 40 : 51), card.Name.Replace(" [Tạm]", ""), small ? 16 : 22, GameTheme.TextColor, true, TextAnchor.UpperLeft, !small);
            if (unit != null)
            {
                string status = UnitActionStatus(unit);
                Color statusColor = unit.IsFrozen ? GameTheme.Hex("8CBFD7") : unit.HasActed || unit.IsSummoningSick ? GameTheme.Muted : GameTheme.Jade;
                GameTheme.Label(new Rect(rect.x + 12, rect.yMax - 51, rect.width - 24, 18), status, 10, statusColor, true);
                string extra = (unit.HasGuard ? " HỘ VỆ" : "") + (unit.ShieldStacks > 0 ? " KHIÊN " + unit.ShieldStacks : "")
                    + (unit.PoisonTicks > 0 ? " ĐỘC" : "") + (unit.BurnTicks > 0 ? " LỬA" : "");
                if (extra.Length > 0) GameTheme.Label(new Rect(rect.x + 43, rect.y + 10, rect.width - 50, 34), extra.Trim(), 10, GameTheme.Gold, true, TextAnchor.UpperRight);
                DrawStats(rect, unit.Attack, unit.Health, unit.Health < unit.MaxHealth);
            }
            else
            {
                float descY = nameY + (small ? 35 : 58);
                if (rect.height > 255 && card.Rarity != Rarity.Soldier)
                    GameTheme.Label(new Rect(rect.x + 12, descY, rect.width - 24, rect.yMax - descY - 44), card.Description, rect.height > 330 ? 15 : 12, GameTheme.Muted);
                if (card is UnitDefinition definition) DrawStats(rect, definition.Attack, definition.Health, false);
                else GameTheme.Label(new Rect(rect.x + 12, rect.yMax - 27, rect.width - 24, 20), card.Type == CardType.Weapon ? "VŨ KHÍ" : card.Type == CardType.Trap ? "BẪY" : "MƯU KẾ", small ? 10 : 12, rarity, true, TextAnchor.MiddleCenter);
            }
            GameTheme.CardFrame(rect, card.Rarity, selected);
        }

        private static void DrawStats(Rect rect, int attack, int health, bool wounded)
        {
            GameTheme.Fill(new Rect(rect.x + 8, rect.yMax - 29, rect.width - 16, 23), GameTheme.Ink);
            GameTheme.Label(new Rect(rect.x + 15, rect.yMax - 28, rect.width / 2 - 15, 22), "CÔNG " + attack, 15, GameTheme.Gold, true);
            GameTheme.Label(new Rect(rect.center.x, rect.yMax - 28, rect.width / 2 - 15, 22), "MÁU " + health, 15, wounded ? GameTheme.Red : GameTheme.Jade, true, TextAnchor.UpperRight);
        }
    }
}
