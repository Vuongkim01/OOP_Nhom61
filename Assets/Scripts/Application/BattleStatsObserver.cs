using System;
using TamQuoc.Core;

namespace TamQuoc.Application
{
    /// <summary>
    /// Observer Pattern extension: subscribes to BattleController.EventReceived to collect
    /// end-of-match statistics without modifying BattleService.
    /// </summary>
    public sealed class BattleStatsObserver : IDisposable
    {
        private readonly BattleController _controller;
        private bool _disposed;

        public int RoundsPlayed { get; private set; }
        public int PlayerDamageDealt { get; private set; }
        public int EnemyDamageDealt { get; private set; }
        public int PlayerHealingDone { get; private set; }
        public int EnemyUnitsDefeated { get; private set; }
        public int PlayerUnitsLost { get; private set; }
        public int PlayerCardsBought { get; private set; }
        public int PlayerRolls { get; private set; }
        public int TrapsTriggered { get; private set; }
        public int ShieldsBroken { get; private set; }

        public BattleStatsObserver(BattleController controller)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            RoundsPlayed = Math.Max(1, _controller.Service.State.RoundNumber);
            _controller.EventReceived += OnBattleEvent;
        }

        private void OnBattleEvent(BattleEvent battleEvent)
        {
            if (battleEvent == null) return;
            RoundsPlayed = Math.Max(RoundsPlayed, _controller.Service.State.RoundNumber);

            switch (battleEvent.Kind)
            {
                case "attack":
                case "skill-damage":
                case "weapon":
                    if (battleEvent.Damage > 0)
                    {
                        if (battleEvent.PlayerId == 0) PlayerDamageDealt += battleEvent.Damage;
                        else if (battleEvent.PlayerId == 1) EnemyDamageDealt += battleEvent.Damage;
                    }
                    break;
                case "heal":
                case "skill-heal":
                    if (battleEvent.Damage > 0 && battleEvent.PlayerId == 0)
                        PlayerHealingDone += battleEvent.Damage;
                    break;
                case "death":
                    if (battleEvent.PlayerId == 1) EnemyUnitsDefeated++;
                    else if (battleEvent.PlayerId == 0) PlayerUnitsLost++;
                    break;
                case "buy":
                    if (battleEvent.PlayerId == 0) PlayerCardsBought++;
                    break;
                case "shop-roll":
                    if (battleEvent.PlayerId == 0) PlayerRolls++;
                    break;
                case "trap":
                    TrapsTriggered++;
                    break;
                case "shield":
                    ShieldsBroken++;
                    break;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _controller.EventReceived -= OnBattleEvent;
        }
    }
}
