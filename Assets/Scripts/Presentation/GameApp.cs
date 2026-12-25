using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TamQuoc.Core;
using TamQuoc.Application;
using TamQuoc.Infrastructure;

namespace TamQuoc.Presentation
{
    public sealed partial class GameApp : MonoBehaviour
    {
        private enum Page { Home, Campaign, Collection, Battle, Guide }
        private const float Width = 1600, Height = 1000;
        private Page _page = Page.Home;
        private CardCatalog _catalog;
        private ProfileService _profile;
        private CampaignController _campaign;
        private BattleController _battle;
        private BattleStatsObserver _stats;
        private BattleAudioObserver _audioObserver;
        private StageDefinition _stage;
        private AIController _ai;
        private IReadOnlyList<IGameCommand> _legal = Array.Empty<IGameCommand>();
        private bool _aiBusy, _resultApplied, _settings, _confirmLeave;
        private string _toast = "", _fatal = "";
        private float _toastUntil;
        private AudioSource _audio;
        private AudioClip _clickTone;
        private float _sfxVolume = 0.7f;
        private float _battleSpeed = 1f;
        private string _selectedSource = "", _firstTarget = "";
        private CardDefinition _selectedDefinition;
        private List<IGameCommand> _pending = new List<IGameCommand>();
        private float _aiDelay = .45f;
        private int _maxAiActions = 45;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<GameApp>() != null) return;
            var root = new GameObject("Tam Quốc • Bootstrap");
            DontDestroyOnLoad(root);
            root.AddComponent<GameApp>();
        }

        private void Awake()
        {
            UnityEngine.Application.targetFrameRate = 60;
            GameTheme.Initialize();
            var cameraObject = new GameObject("UI Camera");
            cameraObject.transform.SetParent(transform);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = GameTheme.Ink;
            camera.cullingMask = 0;
            camera.orthographic = true;
            if (FindObjectOfType<AudioListener>() == null)
                cameraObject.AddComponent<AudioListener>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.volume = 1f;
            _clickTone = GameSoundBank.Click;
            try
            {
                string settingsWarning;
                RuntimeSettings settings = RuntimeSettings.Load(UnityEngine.Application.streamingAssetsPath, out settingsWarning);
                _aiDelay = settings.aiActionDelay; _maxAiActions = settings.maxAiActionsPerTurn;
                _sfxVolume = Mathf.Clamp01(settings.effectsVolume);
                if (!string.IsNullOrEmpty(settingsWarning)) Debug.LogWarning(settingsWarning);
                string warning;
                _catalog = CatalogLoader.Load(UnityEngine.Application.streamingAssetsPath, out warning);
                if (!string.IsNullOrEmpty(warning)) Debug.LogWarning(warning);
                _profile = new ProfileService(new JsonProfileRepository(UnityEngine.Application.persistentDataPath,
                    new UnityProfileSerializer(), message => Debug.LogWarning(message)));
                _profile.Load();
                _campaign = new CampaignController(_catalog, _profile);
                InitializeDebug();
                Toast(!string.IsNullOrEmpty(warning) ? warning : _profile.LoadMessage);
            }
            catch (Exception ex)
            {
                _fatal = "Không khởi tạo được dữ liệu game. Xem Console để biết chi tiết.";
                Debug.LogException(ex);
            }
        }

        private void OnApplicationFocus(bool focused) { if (!focused) CancelFormationDrag(); }
        partial void InitializeDebug();
        partial void PumpDebug();
        partial void DrawDebug();
        partial void ShutdownDebug();
        private void OnDestroy()
        {
            ShutdownDebug();
            _stats?.Dispose(); _stats = null;
            _audioObserver?.Dispose(); _audioObserver = null;
            _battle?.Dispose();
        }
        private bool DebugAiPaused
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TAMQUOC_LOCAL_TOOLS
                return _debugAiPaused;
#else
                return false;
#endif
            }
        }

        private void OnGUI()
        {
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            if (screenWidth <= 0 || screenHeight <= 0) return;

            bool wasEnabled = GUI.enabled;
            GameTheme.BeginViewport(screenWidth, screenHeight, Width, Height);
            try
            {
                DrawFrame();
                DrawDebug();
            }
            finally
            {
                GUI.enabled = wasEnabled;
                GUI.EndGroup();
            }
        }

        private void DrawFrame()
        {
            GameTheme.Fill(new Rect(0, 0, Width, Height), GameTheme.Ink);
            Color previous = GUI.color;
            bool inBattle = _page == Page.Battle;
            GUI.color = new Color(1, 1, 1, inBattle || _page == Page.Home ? .9f : .4f);
            GameTheme.Texture(new Rect(0, 0, Width, Height), inBattle ? GameArt.BattleBackground : GameArt.Landscape, ScaleMode.ScaleAndCrop);
            GUI.color = previous;
            if (_fatal.Length > 0)
            {
                GameTheme.Panel(new Rect(300, 350, 1000, 230), true);
                GameTheme.Label(new Rect(340, 390, 920, 100), _fatal, 25);
                return;
            }
            bool battleOverlay = _page == Page.Battle && _battle != null &&
                (_battle.Service.State.Result != BattleResult.InProgress || _battle.GetScoutCards(0).Count > 0);
            GUI.enabled = !_settings && !_confirmLeave && !battleOverlay && !BattleVisualsPlaying;
            DrawHeader();
            switch (_page)
            {
                case Page.Home: DrawHome(); break;
                case Page.Campaign: DrawCampaign(); break;
                case Page.Collection: DrawCollection(); break;
                case Page.Battle: DrawBattle(); break;
                case Page.Guide: DrawGuide(); break;
            }
            if (_page != Page.Battle)
            {
                GameTheme.Fill(new Rect(40, 958, 1520, 1), GameTheme.Line);
                GameTheme.Label(new Rect(42, 969, 900, 24), "TAM QUỐC THẺ BÀI     /     C# + UNITY     /     CHƠI NGOẠI TUYẾN", 12, GameTheme.Muted);
                GameTheme.Label(new Rect(1180, 969, 380, 24), "THIẾT KẾ v3.0  •  TIẾN TRÌNH TỰ LƯU", 12, GameTheme.Muted, false, TextAnchor.UpperRight);
            }
            GUI.enabled = true;
            if (_settings) DrawSettings();
            if (_confirmLeave) DrawLeaveConfirmation();
            if (_toast.Length > 0 && Time.unscaledTime < _toastUntil)
            {
                GameTheme.Panel(new Rect(330, 914, 940, 54), true);
                GameTheme.Label(new Rect(350, 921, 900, 40), _toast, 16, GameTheme.TextColor, false, TextAnchor.MiddleCenter);
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                if (_settings) _settings = false;
                else if (_pending.Count > 0 || _selectedSource.Length > 0) ClearSelection();
                else if (_page == Page.Battle) _confirmLeave = true;
                else Navigate(Page.Home);
                Event.current.Use();
            }
        }

        private void DrawHeader()
        {
            GameTheme.Fill(new Rect(0, 0, Width, 92), new Color(.045f, .08f, .095f, .92f));
            GameTheme.Fill(new Rect(40, 91, 1520, 1), GameTheme.Line);
            GameTheme.Tag(new Rect(40, 22, 48, 48), "三", GameTheme.Gold);
            GameTheme.Label(new Rect(103, 25, 310, 30), "TAM QUỐC", 25, GameTheme.TextColor, true, title: true);
            GameTheme.Label(new Rect(104, 56, 300, 20), "T H Ẻ   B À I   C H I Ế N   T H U Ậ T", 10, GameTheme.Gold);
            if (GameTheme.HitArea(new Rect(40, 15, 370, 65)))
            { if (_page == Page.Battle) _confirmLeave = true; else Navigate(Page.Home); }
            string[] names = { "CHIẾN DỊCH", "BỘ SƯU TẬP", "CÁCH CHƠI" };
            Page[] pages = { Page.Campaign, Page.Collection, Page.Guide };
            for (int i = 0; i < names.Length; i++)
            {
                Rect rect = new Rect(708 + i * 176, 18, 160, 58);
                bool active = _page == pages[i];
                GameTheme.Label(rect, names[i], 16, active ? GameTheme.Gold : GameTheme.Muted, true, TextAnchor.MiddleCenter);
                if (active) GameTheme.Fill(new Rect(rect.x + 20, 89, 120, 3), GameTheme.Gold);
                if (GameTheme.HitArea(rect))
                { if (_page == Page.Battle) _confirmLeave = true; else Navigate(pages[i]); }
            }
            if (GameTheme.Button(new Rect(1408, 24, 150, 44), "TÙY CHỈNH", false, true, 14)) _settings = true;
        }

        private void Navigate(Page page)
        {
            _page = page; _settings = false; Click();
        }

        private void Toast(string text) { _toast = text ?? ""; _toastUntil = Time.unscaledTime + 6; }
        private void Report(ValidationResult result)
        { if (!result.IsValid || !string.IsNullOrEmpty(result.Message)) Toast(result.Message); }
        private void Click()
        {
            if (_profile != null && _profile.SoundEnabled && _audio != null && _sfxVolume > 0.001f)
                _audio.PlayOneShot(_clickTone ?? GameSoundBank.Click, _sfxVolume);
        }

        private void ToggleBattleSpeed()
        {
            _battleSpeed = _battleSpeed > 1.5f ? 1f : 2f;
            Click();
        }

        private void StartBattle(StageDefinition stage)
        {
            BattleController next;
            ValidationResult result = _campaign.StartStage(stage.Id, Environment.TickCount, out next);
            if (!result.IsValid) { Report(result); return; }
            StopAllCoroutines();
            _stats?.Dispose(); _stats = null;
            _audioObserver?.Dispose(); _audioObserver = null;
            _battle?.Dispose();
            _battle = next; _stage = stage; _resultApplied = false; _aiBusy = false;
            ResetBattleVisuals();
            _stats = new BattleStatsObserver(_battle);
            _audioObserver = new BattleAudioObserver(_battle, _audio,
                () => _profile != null && _profile.SoundEnabled, () => _sfxVolume);
            _battle.EventReceived += QueuePublicBattleVisual;
            _battle.EventReceived += QueueFloatingText;
            _ai = new AIController(_catalog, _profile.Difficulty, Environment.TickCount);
            ClearSelection(); _page = Page.Battle;
            RefreshBattle(); Click();
        }

        private void ClearSelection()
        { CancelFormationDrag(); _selectedSource = ""; _firstTarget = ""; _pending.Clear(); _selectedDefinition = null; }

        private void RefreshBattle()
        {
            if (_battle == null) return;
            _legal = _battle.Service.GetLegalActions(0);
            BattleState state = _battle.Service.State;
            if (state.Result != BattleResult.InProgress && !_resultApplied)
            {
                _resultApplied = true;
                Report(_campaign.ApplyResult(state));
                _aiBusy = false;
            }
            if (!DebugAiPaused && (state.Phase == BattlePhase.Preparation || state.Phase == BattlePhase.Combat) && state.CurrentPlayerId == 1 && !_aiBusy)
                StartCoroutine(RunAi());
        }

        private void Execute(IGameCommand command)
        {
            if (_battle == null || command == null) return;
            bool passiveSale = command.Kind == CommandKind.SellUnit && _battle.Service.State.Phase == BattlePhase.Combat;
            if (!passiveSale && !GameRules.IsShopCommand(command.Kind) && (_aiBusy || BattleVisualsPlaying)) return;
            ValidationResult result = ExecuteWithCombatAnimation(_battle, command);
            if (result.IsValid) { ClearSelection(); Click(); }
            else Report(result);
            RefreshBattle();
        }

        private IEnumerator RunAi()
        {
            _aiBusy = true;
            BattleController active = _battle;
            yield return new WaitForSeconds(_aiDelay / _battleSpeed);
            while (BattleVisualsPlaying) yield return null;
            for (int count = 0; count < _maxAiActions && active == _battle; count++)
            {
                BattleState state = active.Service.State;
                if (state.Result != BattleResult.InProgress || state.CurrentPlayerId != 1 || (state.Phase != BattlePhase.Preparation && state.Phase != BattlePhase.Combat)) break;
                IGameCommand command = _ai.ChooseAction(active.Service.GetObservation(1));
                ValidationResult result = ExecuteWithCombatAnimation(active, command);
                if (!result.IsValid) { Report(result); break; }
                if (active.Service.State.Result != BattleResult.InProgress)
                { RefreshBattle(); break; }
                yield return new WaitForSeconds(_aiDelay / _battleSpeed);
                while (BattleVisualsPlaying) yield return null;
            }
            if (active != _battle) yield break;
            if (active.Service.State.CurrentPlayerId == 1 && active.Service.State.Result == BattleResult.InProgress && active.Service.State.Phase == BattlePhase.Preparation)
                active.Execute(new EndTurnCommand(1));
            _aiBusy = false;
            RefreshBattle();
        }

        private void LeaveBattle()
        {
            if (_battle != null && _battle.Service.State.Result != BattleResult.InProgress && !_resultApplied)
            { _resultApplied = true; Report(_campaign.ApplyResult(_battle.Service.State)); }
            StopAllCoroutines();
            _stats?.Dispose(); _stats = null;
            _audioObserver?.Dispose(); _audioObserver = null;
            _battle?.Dispose(); _battle = null;
            ResetBattleVisuals();
            _aiBusy = false; _confirmLeave = false; ClearSelection(); Navigate(Page.Campaign);
        }

        private void DrawSettings()
        {
            GameTheme.Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, .77f));
            GameTheme.Panel(new Rect(460, 195, 680, 585), true);
            GameTheme.Label(new Rect(500, 228, 600, 55), "Tùy chỉnh", 34, GameTheme.Gold, title: true);

            GameTheme.Label(new Rect(500, 304, 340, 36), "Âm thanh hiệu ứng", 20);
            if (GameTheme.Button(new Rect(890, 299, 210, 44), _profile.SoundEnabled ? "ĐANG BẬT" : "ĐANG TẮT"))
            { Report(_profile.SetSound(!_profile.SoundEnabled)); Click(); }

            GameTheme.Label(new Rect(500, 368, 340, 36), "Âm lượng (" + Mathf.RoundToInt(_sfxVolume * 100f) + "%)", 20);
            if (GameTheme.Button(new Rect(890, 363, 44, 42), "−"))
            { _sfxVolume = Mathf.Clamp01(Mathf.Round((_sfxVolume - 0.1f) * 10f) / 10f); Click(); }
            Rect volTrack = new Rect(942, 377, 106, 14);
            GameTheme.Fill(volTrack, GameTheme.Line);
            GameTheme.Fill(new Rect(volTrack.x, volTrack.y, volTrack.width * _sfxVolume, volTrack.height), GameTheme.Gold);
            GameTheme.Border(volTrack, GameTheme.Gold * .7f);
            if (GameTheme.Button(new Rect(1056, 363, 44, 42), "+"))
            { _sfxVolume = Mathf.Clamp01(Mathf.Round((_sfxVolume + 0.1f) * 10f) / 10f); Click(); }

            GameTheme.Label(new Rect(500, 432, 340, 36), "Tốc độ trận đấu", 20);
            if (GameTheme.Button(new Rect(890, 427, 210, 44), _battleSpeed > 1.5f ? "2x · NHANH" : "1x · BÌNH THƯỜNG", _battleSpeed > 1.5f))
                ToggleBattleSpeed();

            GameTheme.Label(new Rect(500, 496, 340, 36), "Toàn màn hình", 20);
            if (GameTheme.Button(new Rect(890, 491, 210, 44), Screen.fullScreen ? "ĐANG BẬT" : "ĐANG TẮT")) Screen.fullScreen = !Screen.fullScreen;

            GameTheme.Label(new Rect(500, 560, 600, 74), "Game tự lưu độ khó và các ải đã thắng. Mỗi trận mới tạo lại kho bài chung.", 17, GameTheme.Muted);
            if (GameTheme.Button(new Rect(500, 678, 285, 54), "ĐÓNG", true)) _settings = false;
            if (GameTheme.Button(new Rect(815, 678, 285, 54), "THOÁT GAME")) UnityEngine.Application.Quit();
        }

        private void DrawLeaveConfirmation()
        {
            GameTheme.Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, .8f));
            GameTheme.Panel(new Rect(470, 335, 660, 290), true);
            GameTheme.Label(new Rect(510, 370, 580, 50), "Rời trận đấu?", 32, GameTheme.Gold, title: true);
            GameTheme.Label(new Rect(510, 430, 580, 68), "Các ải đã hoàn thành vẫn được lưu. Bạn sẽ bắt đầu lại ải này khi vào trận lần sau.", 20, GameTheme.Muted);
            if (GameTheme.Button(new Rect(510, 535, 275, 50), "TIẾP TỤC", true)) _confirmLeave = false;
            if (GameTheme.Button(new Rect(810, 535, 275, 50), "RỜI TRẬN")) LeaveBattle();
        }
    }
}
