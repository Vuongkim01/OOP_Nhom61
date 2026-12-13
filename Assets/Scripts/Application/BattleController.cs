using System;
using System.Collections.Generic;
using TamQuoc.Core;

namespace TamQuoc.Application
{
    public sealed class BattleController : IDisposable
    {
        private readonly List<string> _log = new List<string>();
        public BattleService Service { get; }
        public IReadOnlyList<string> Log => _log.AsReadOnly();
        public event Action<BattleEvent> EventReceived;

        public BattleController(CardCatalog catalog, BattleSetup setup)
            : this(new BattleService(catalog, setup)) { }

        private BattleController(BattleService service)
        {
            Service = service;
            Service.EventRaised += OnBattleEvent;
            _log.Add("Vòng 1 bắt đầu. Mua lá từ dãy của bạn để lấy bài vào tay.");
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TAMQUOC_LOCAL_TOOLS
        public static BattleController DebugRound10(CardCatalog catalog, BattleSetup setup)
            => new BattleController(BattleService.DebugRound10(catalog, setup));
#endif

        private void OnBattleEvent(BattleEvent battleEvent)
        {
            _log.Add(battleEvent.Message);
            if (_log.Count > 100) _log.RemoveAt(0);
            EventReceived?.Invoke(battleEvent);
        }

        public ValidationResult Execute(IGameCommand command) => Service.Execute(command);
        public IReadOnlyList<CardInstance> GetScoutCards(int playerId) => Service.GetScoutCards(playerId);
        public ValidationResult ConfirmScout() => Service.ConfirmScout(0);
        public void Dispose() { Service.EventRaised -= OnBattleEvent; EventReceived = null; }
    }
}
