#if UNITY_EDITOR || DEVELOPMENT_BUILD || TAMQUOC_LOCAL_TOOLS
using System;
using System.Linq;

namespace TamQuoc.Core
{
    public sealed partial class BattleService
    {
        public int DebugStock(string cardId) => State.MutableReserve.Count(c => c.Definition.Id == cardId);
        // Debug entry points are absent from release assemblies.
        public static BattleService DebugRound10(CardCatalog catalog, BattleSetup setup)
        {
            var service = new BattleService(catalog, setup);
            service.State.TurnNumber = 17; // StartRound advances the existing two-tick clock to round 10.
            foreach (var player in service.State.Players) player.Supply = 0;
            service.StartRound(); // Same shop, supply, readiness and initiative initialization as normal play.
            return service;
        }

        public ValidationResult DebugSetSupply(int playerId, int amount)
        {
            if (!IsPlaying) return ValidationResult.Failure("Trận đã kết thúc.");
            if (playerId < 0 || playerId > 1 || amount < 0 || amount > GameRules.SupplyLimit)
                return ValidationResult.Failure("Chọn bên hợp lệ và quân lương từ 0–20.");
            State.Players[playerId].Supply = amount;
            return ValidationResult.Success("Đã đặt quân lương thành " + amount + ".");
        }

        public ValidationResult DebugPutShopCard(int playerId, int slot, string cardId)
        {
            if (!IsPlaying || playerId < 0 || playerId > 1)
                return ValidationResult.Failure("Chưa có trận đang chơi hoặc bên không hợp lệ.");
            var player = State.Players[playerId];
            if (State.Phase != BattlePhase.Preparation || player.IsReady)
                return ValidationResult.Failure("Chỉ sửa cửa hàng trong Chuẩn bị, trước khi bên đó Sẵn sàng.");
            if (slot < 0 || slot >= GameRules.ShopSize) return ValidationResult.Failure("Ô cửa hàng phải từ 1–5.");
            var old = player.MutableShop[slot];
            if (old?.Definition.Id == cardId) return ValidationResult.Success("Ô này đã có đúng thẻ.");
            var card = State.MutableReserve.FirstOrDefault(c => c.Definition.Id == cardId);
            if (card == null) return ValidationResult.Failure("Không còn bản " + cardId + " trong kho chung (hoặc mã không tồn tại).");
            if (card.Definition.Type != CardType.Unit && player.Shop.Where((c, i) => i != slot).Any(c => c != null && c.Definition.Type != CardType.Unit))
                return ValidationResult.Failure("Dãy đã có ô đặc biệt khác. Hãy thay đúng ô đó hoặc đổi ô đó sang quân trước.");
            State.MutableReserve.Remove(card);
            if (old != null) State.MutableReserve.Add(old);
            player.MutableShop[slot] = card;
            return ValidationResult.Success("Đã lấy " + card.Definition.Name + " từ kho chung vào ô " + (slot + 1) + ".");
        }
    }
}
#endif
