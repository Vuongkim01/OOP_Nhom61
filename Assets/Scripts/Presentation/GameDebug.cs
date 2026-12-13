#if UNITY_EDITOR || DEVELOPMENT_BUILD || TAMQUOC_LOCAL_TOOLS
using System;
using System.IO;
using System.Linq;
using TamQuoc.Application;
using TamQuoc.Core;
using TamQuoc.Infrastructure;
using UnityEngine;

namespace TamQuoc.Presentation
{
    public sealed partial class GameApp
    {
        private LocalDebugServer _debugServer;
        private DebugSessionDiscovery _debugDiscovery;
        private bool _debugAiPaused;
        private string _debugError = "", _debugSessionFile;
        [Serializable] private sealed class SessionInfo { public int port; public string code; }

        partial void InitializeDebug()
        {
            try
            {
                UnityEngine.Application.runInBackground = true;
                _debugServer = new LocalDebugServer();
                _debugDiscovery = new DebugSessionDiscovery(_debugServer.Port, _debugServer.SessionCode);
                // Explicit opt-in for automated local testing. Never written by default or logged.
                var args = Environment.GetCommandLineArgs();
                int index = Array.IndexOf(args, "--tamquoc-debug-session");
                if (index >= 0 && index + 1 < args.Length)
                {
                    _debugSessionFile = Path.GetFullPath(args[index + 1]);
                    File.WriteAllText(_debugSessionFile, JsonUtility.ToJson(new SessionInfo { port = _debugServer.Port, code = _debugServer.SessionCode }));
                }
            }
            catch (Exception ex) { _debugError = "Debug: " + ex.Message; Debug.LogWarning(_debugError); }
        }

        partial void PumpDebug() { _debugServer?.Pump(HandleDebug); }
        partial void ShutdownDebug()
        {
            _debugServer?.Dispose();
            _debugDiscovery?.Dispose();
            if (_debugSessionFile != null)
                try { File.Delete(_debugSessionFile); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        partial void DrawDebug()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GUI.enabled = true;
            GameTheme.Panel(new Rect(8, 966, 1245, 32), true);
            string text = _debugError.Length > 0 || _debugServer == null ? _debugError : "DEBUG · Menu tự kết nối với game này" + (_debugAiPaused ? "   · AI TẠM DỪNG" : "");
            GameTheme.Label(new Rect(16, 968, 1080, 27), text, 14, GameTheme.Gold);
#endif
        }

        private string HandleDebug(string json)
        {
            DebugRequest request;
            try { request = new DebugRequest(); JsonUtility.FromJsonOverwrite(json, request); }
            catch (Exception) { return DebugSnapshot(false, "JSON lệnh không hợp lệ."); }
            if (request == null || string.IsNullOrEmpty(request.op)) return DebugSnapshot(false, "Thiếu tên lệnh.");
            ValidationResult result;
            if (request.op == "status") return DebugSnapshot(true, "Đã cập nhật trạng thái.");
            if (request.op == "catalog") return DebugSnapshot(true, "Danh mục thẻ.", true);
            if (request.op == "round10")
            {
                var next = BattleController.DebugRound10(_catalog, new BattleSetup(_profile.Difficulty, "debug_round10", seed: request.value >= 0 ? request.value : Environment.TickCount));
                StopAllCoroutines(); _battle?.Dispose();
                _battle = next; _stage = CampaignCatalog.Stages[0];
                _resultApplied = true; // Test scenarios never award campaign progression.
                _aiBusy = false; _debugAiPaused = true; _settings = _confirmLeave = false;
                _ai = new AIController(_catalog, _profile.Difficulty, Environment.TickCount);
                ResetBattleVisuals(); ClearSelection(); _page = Page.Battle;
                _battle.EventReceived += QueuePublicBattleVisual;
                RefreshBattle();
                return DebugSnapshot(true, "Đã tạo trận thử vòng 10: Chuẩn bị, cấp lương đầu vòng, dãy mới, thứ tự đi trước đồng bộ. AI đang tạm dừng.");
            }
            if (request.op == "pause_ai")
            {
                _debugAiPaused = request.value != 0;
                if (_debugAiPaused) { StopAllCoroutines(); _aiBusy = false; }
                RefreshBattle();
                return DebugSnapshot(true, _debugAiPaused ? "Đã tạm dừng AI." : "AI tiếp tục chơi.");
            }
            if (_battle == null) return DebugSnapshot(false, "Chưa có trận. Vào trận trong game hoặc chọn Tạo kịch bản vòng 10.");
            if (request.op == "supply") result = _battle.Service.DebugSetSupply(request.player, request.value);
            else if (request.op == "put_shop") result = _battle.Service.DebugPutShopCard(request.player, request.slot, request.cardId?.Trim().ToUpperInvariant());
            else
            {
                if ((_aiBusy || BattleVisualsPlaying) && request.op != "buy" && request.op != "roll") return DebugSnapshot(false, "Game đang xử lý AI/hiệu ứng. Chờ xong hoặc tạm dừng AI.");
                IGameCommand command;
                switch (request.op)
                {
                    case "buy": command = new BuyCardCommand(request.player, request.slot); break;
                    case "equip": command = new EquipWeaponCommand(request.player, request.sourceId, request.targetId); break;
                    case "deploy": command = new MoveUnitCommand(request.player, request.sourceId, request.slot); break;
                    case "ready": command = new EndTurnCommand(request.player); break;
                    case "roll": command = new RollShopCommand(request.player); break;
                    default: return DebugSnapshot(false, "Lệnh không được hỗ trợ: " + request.op);
                }
                // All purchases, placement, readiness and equipment go through the same rule validation as the game UI/AI.
                result = _battle.Execute(command);
            }
            if (result.IsValid) { ClearSelection(); RefreshBattle(); }
            return DebugSnapshot(result.IsValid, string.IsNullOrEmpty(result.Message) ? "Đã thực hiện " + request.op + "." : result.Message);
        }

        private static DebugCard DebugCardView(CardInstance card, int slot)
        {
            if (card == null) return new DebugCard { slot = slot, id = "", name = "(trống)" };
            return new DebugCard { slot = slot, id = card.Definition.Id, name = card.Definition.Name,
                instanceId = card.InstanceId, type = card.Definition.Type.ToString(), cost = card.Cost,
                characterId = card.Definition.CharacterId, usableFromRound = card.UsableFromRound };
        }

        private string DebugSnapshot(bool ok, string message, bool includeCatalog = false)
        {
            var state = _battle?.Service.State;
            var reply = new DebugReply { ok = ok, message = message, hasBattle = state != null, aiPaused = _debugAiPaused,
                round = state?.RoundNumber ?? 0, phase = state?.Phase.ToString() ?? "Chưa vào trận",
                firstPlayer = state?.FirstPlayerId ?? -1, reserve = state?.ReserveCount ?? 0, battleId = state?.BattleId ?? "" };
            if (state != null)
                reply.players = state.Players.Select(p => new DebugPlayer { id = p.Id, supply = p.Supply, ready = p.IsReady,
                    shop = p.Shop.Select((c, i) => DebugCardView(c, i)).ToArray(), hand = p.Hand.Select(c => DebugCardView(c, c.HandSlot)).ToArray(),
                    board = p.Board.Select(u => { var c = DebugCardView(new CardInstance(u.InstanceId, u.Definition), u.SlotIndex); c.health = u.Health; c.attack = u.Attack; c.weaponId = u.EquippedWeapon?.Definition.Id ?? ""; return c; }).ToArray() }).ToArray();
            if (includeCatalog)
                reply.catalog = _catalog.Cards.Select(c => new DebugCard { id = c.Id, name = c.Name, type = c.Type.ToString(),
                    cost = c.Cost, characterId = c is WeaponDefinition w ? w.RequiredCharacterId : c.CharacterId,
                    stock = state == null ? 0 : _battle.Service.DebugStock(c.Id) }).ToArray();
            return JsonUtility.ToJson(reply);
        }
    }
}
#endif
