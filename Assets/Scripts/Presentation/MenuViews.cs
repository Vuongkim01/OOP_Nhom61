using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TamQuoc.Core;

namespace TamQuoc.Presentation
{
    public sealed partial class GameApp
    {
        private static readonly Rarity[] CollectionRarities = GameRules.RaritiesInOrder.ToArray();
        private int _mapIndex, _collectionPage, _factionFilter = -1, _typeFilter = -1;
        private Rarity? _rarityFilter;
        private string _search = "";
        private Vector2 _guideScroll;
        private StageDefinition _previewStage;

        private void DrawHome()
        {
            GameTheme.Fill(new Rect(0, 92, 660, 866), new Color(.045f, .085f, .095f, .4f));
            GameTheme.Tag(new Rect(80, 167, 265, 32), "LOẠN THẾ XUẤT ANH HÙNG", GameTheme.Gold);
            GameTheme.Label(new Rect(75, 225, 800, 122), "TAM QUỐC", 86, GameTheme.TextColor, false, title: true);
            GameTheme.Label(new Rect(81, 349, 750, 47), "MỘT LÁ BÀI. ĐỔI CẢ SƠN HÀ.", 23, GameTheme.Gold, true);
            GameTheme.Label(new Rect(82, 418, 590, 100),
                "Chiêu mộ danh tướng, bày mưu lập kế.\nTự tay viết nên chiến thắng qua từng lượt bài.", 24, GameTheme.TextColor);
            StageDefinition next = CampaignCatalog.Stages.FirstOrDefault(s => !_profile.Progress.IsCleared(s.Id, _profile.Difficulty))
                ?? CampaignCatalog.Stages[14];
            if (GameTheme.Button(new Rect(82, 548, 300, 66), "XUẤT CHINH", true, true, 20))
            { _previewStage = next; _mapIndex = next.Index / 5; Navigate(Page.Campaign); }
            if (GameTheme.Button(new Rect(404, 548, 230, 66), "BỘ SƯU TẬP", false, true, 19)) Navigate(Page.Collection);
            string[] numbers = { _catalog.Cards.Count.ToString(), "15", "03" };
            string[] captions = { "THẺ CHIẾN THUẬT", "ẢI CHIẾN DỊCH", "MỨC ĐỘ THỬ THÁCH" };
            for (int i = 0; i < 3; i++)
            {
                GameTheme.Label(new Rect(82 + i * 205, 670, 190, 62), numbers[i], 43, GameTheme.Gold, false, title: true);
                GameTheme.Label(new Rect(82 + i * 205, 738, 200, 28), captions[i], 12, GameTheme.Muted, true);
            }
            DrawShowcaseCard(new Rect(865, 280, 240, 355), _catalog["H001"], -12);
            DrawShowcaseCard(new Rect(1270, 265, 240, 355), _catalog["H053"], 11);
            DrawShowcaseCard(new Rect(1073, 205, 265, 394), _catalog["H005"], 0);
            GameTheme.Label(new Rect(850, 681, 660, 45), "DANH TƯỚNG HỘI TỤ", 25, GameTheme.Gold, true, TextAnchor.MiddleCenter, true);
            GameTheme.Label(new Rect(900, 731, 550, 54), "Thục • Ngụy • Ngô • Quần\nTự do phối hợp những lá đã mua", 17, GameTheme.Muted, false, TextAnchor.MiddleCenter);
            GameTheme.Panel(new Rect(80, 820, 710, 104), true);
            GameTheme.Label(new Rect(105, 834, 620, 24), "HÀNH TRÌNH TIẾP THEO", 12, GameTheme.Gold, true);
            GameTheme.Label(new Rect(105, 867, 620, 40), next.MapName + "  /  " + next.Name, 23, GameTheme.TextColor);
            GameTheme.Panel(new Rect(815, 820, 705, 104));
            GameTheme.Label(new Rect(840, 834, 620, 24), "KHO BÀI CHUNG", 12, GameTheme.Muted, true);
            GameTheme.Label(new Rect(840, 867, 620, 40), _catalog.Cards.Count + " mã thẻ   ·   Mỗi bên có dãy 5 ô", 23);
        }

        private void DrawShowcaseCard(Rect rect, CardDefinition card, float angle)
        {
            Matrix4x4 before = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, GameTheme.PixelRect(rect).center);
            try
            {
                DrawCard(rect, card);
            }
            finally
            {
                GUI.matrix = before;
            }
        }

        private void DrawCampaign()
        {
            GameTheme.Label(new Rect(55, 128, 750, 60), "Chinh phục loạn thế", 42, GameTheme.TextColor, title: true);
            GameTheme.Label(new Rect(58, 196, 900, 37), "Ba chiến trường. Mười lăm trận đấu. Một hành trình thống nhất.", 20, GameTheme.Muted);
            DrawDifficultySelector(new Rect(1080, 144, 465, 46));
            string[] maps = { "HỔ LAO QUAN", "QUAN ĐỘ", "XÍCH BÍCH" };
            string[] subs = { "Cửa ải quần hùng", "Tranh bá trung nguyên", "Lửa đỏ Trường Giang" };
            for (int i = 0; i < 3; i++)
            {
                Rect tab = new Rect(55 + i * 342, 260, 324, 91);
                GameTheme.Panel(tab, i == _mapIndex);
                GameTheme.Label(new Rect(tab.x + 22, tab.y + 16, 280, 30), maps[i], 21, i == _mapIndex ? GameTheme.Gold : GameTheme.TextColor, true);
                GameTheme.Label(new Rect(tab.x + 22, tab.y + 52, 280, 26), subs[i], 15, GameTheme.Muted);
                if (GameTheme.HitArea(tab)) { _mapIndex = i; _previewStage = null; Click(); }
            }
            GameTheme.Panel(new Rect(55, 383, 1008, 511));
            GameTheme.Label(new Rect(85, 407, 920, 32), maps[_mapIndex] + "  /  TUYẾN CHIẾN DỊCH", 15, GameTheme.Gold, true);
            float[] ys = { 560, 510, 580, 495, 551 };
            for (int i = 0; i < 4; i++) DrawMapLine(new Vector2(162 + i * 190, ys[i] + 45), new Vector2(352 + i * 190, ys[i + 1] + 45));
            for (int i = 0; i < 5; i++)
            {
                StageDefinition stage = CampaignCatalog.Stages[_mapIndex * 5 + i];
                bool unlocked = _profile.Progress.IsUnlocked(stage.Id, _profile.Difficulty);
                bool cleared = _profile.Progress.IsCleared(stage.Id, _profile.Difficulty);
                bool selected = _previewStage != null && _previewStage.Id == stage.Id;
                Rect node = new Rect(116 + i * 190, ys[i], 92, 92);
                Color color = selected ? GameTheme.Gold : cleared ? GameTheme.Jade : unlocked ? GameTheme.TextColor : GameTheme.Line;
                GameTheme.Fill(node, GameTheme.Ink);
                GameTheme.Border(node, color, selected ? 3 : 1);
                GameTheme.Label(node, stage.IsBoss ? "帥" : cleared ? "✓" : unlocked ? (i + 1).ToString() : "×", stage.IsBoss ? 43 : 32, color, true, TextAnchor.MiddleCenter);
                GameTheme.Label(new Rect(node.x - 45, node.yMax + 20, 182, 64), stage.Name, 17, unlocked ? GameTheme.TextColor : GameTheme.Muted, true, TextAnchor.UpperCenter);
                GameTheme.Label(new Rect(node.x - 30, node.yMax + 85, 152, 26), stage.IsBoss ? "BOSS" : cleared ? "HOÀN THÀNH" : stage.IsElite ? "TINH ANH" : unlocked ? "SẴN SÀNG" : "CHƯA MỞ", 12, color, true, TextAnchor.UpperCenter);
                if (GameTheme.HitArea(node)) { _previewStage = stage; Click(); }
            }
            GameTheme.Label(new Rect(85, 827, 915, 34), "Thắng ải để mở trận kế tiếp. Bạn có thể đánh lại mọi ải đã hoàn thành.", 17, GameTheme.Muted);
            StageDefinition preview = _previewStage ?? CampaignCatalog.Stages[_mapIndex * 5];
            GameTheme.Panel(new Rect(1090, 260, 455, 634), true);
            GameTheme.Tag(new Rect(1120, 291, 170, 30), preview.IsBoss ? "ĐẠI CHIẾN BOSS" : preview.IsElite ? "ẢI TINH ANH" : "ẢI CHIẾN DỊCH", GameTheme.Gold);
            GameTheme.Label(new Rect(1120, 346, 395, 95), preview.Name, 36, GameTheme.TextColor, false, title: true);
            GameTheme.Label(new Rect(1120, 452, 395, 115), preview.Description, 19, GameTheme.Muted);
            GameTheme.Label(new Rect(1120, 582, 395, 42), "THÀNH ĐỊCH: " + preview.GetEnemyHealth(_profile.Difficulty) + " MÁU", 19, GameTheme.Red, true);
            if (preview.IsBoss)
                GameTheme.Label(new Rect(1120, 624, 395, 78), CampaignCatalog.BossDescription(preview.BossId), 14, GameTheme.Muted);
            GameTheme.Label(new Rect(1120, 745, 395, 40), "Mỗi bên mua từ dãy 5 ô được phát bằng kho chung.", 16, GameTheme.Muted);
            bool canPlay = _profile.Progress.IsUnlocked(preview.Id, _profile.Difficulty);
            if (GameTheme.Button(new Rect(1120, 805, 395, 58), canPlay ? "VÀO TRẬN" : "HOÀN THÀNH ẢI TRƯỚC", true, canPlay, 18))
                StartBattle(preview);
        }

        private static void DrawMapLine(Vector2 from, Vector2 to)
        {
            int steps = 14;
            for (int n = 0; n < steps; n++)
            {
                Vector2 p = Vector2.Lerp(from, to, n / (float)steps);
                GameTheme.Fill(new Rect(p.x, p.y, 7, 3), GameTheme.Line);
            }
        }

        private void DrawDifficultySelector(Rect rect)
        {
            for (int i = 0; i < 3; i++)
            {
                bool active = (int)_profile.Difficulty == i;
                if (GameTheme.Button(new Rect(rect.x + i * (rect.width / 3), rect.y, rect.width / 3 - 5, rect.height),
                    GameTheme.DifficultyName((Difficulty)i), active, true, 15)) Report(_profile.SetDifficulty((Difficulty)i));
            }
        }

        private void DrawCollection()
        {
            GameTheme.Label(new Rect(55, 125, 900, 60), "Danh tướng & binh thư", 41, title: true);
            GameTheme.Label(new Rect(58, 190, 1100, 33), "Toàn bộ " + _catalog.Cards.Count + " mã thẻ trong kho chung. Chọn một thẻ để xem chi tiết.", 19, GameTheme.Muted);
            GameTheme.Fill(new Rect(55, 245, 370, 44), GameTheme.PanelColor);
            GameTheme.Label(new Rect(68, 256, 64, 26), "TÌM", 13, GameTheme.Gold, true);
            string nextSearch = GameTheme.TextField(new Rect(130, 252, 280, 32), _search, 40, 18);
            if (nextSearch != _search) { _search = nextSearch; _collectionPage = 0; }
            string[] factions = { "TẤT CẢ", "THỤC", "NGỤY", "NGÔ", "QUẦN" };
            for (int i = 0; i < factions.Length; i++)
                if (GameTheme.Button(new Rect(450 + i * 123, 245, 112, 44), factions[i], _factionFilter == i - 1, true, 13))
                { _factionFilter = i - 1; _collectionPage = 0; }
            string[] types = { "MỌI LOẠI", "QUÂN", "MƯU KẾ", "BẪY", "VŨ KHÍ" };
            for (int i = 0; i < types.Length; i++)
                if (GameTheme.Button(new Rect(55 + i * 123, 308, 115, 37), types[i], _typeFilter == i - 1, true, 13))
                { _typeFilter = i - 1; _collectionPage = 0; }
            for (int i = 0; i <= CollectionRarities.Length; i++)
            {
                Rarity? rarity = i == 0 ? (Rarity?)null : CollectionRarities[i - 1];
                string title = rarity.HasValue ? GameTheme.RarityName(rarity.Value) : "MỌI BẬC";
                if (GameTheme.Button(new Rect(695 + i * 142, 308, 135, 37), title, _rarityFilter == rarity, true, 13))
                {
                    _rarityFilter = rarity;
                    _collectionPage = 0;
                }
            }
            List<CardDefinition> filtered = _catalog.Cards.Where(c => (_factionFilter < 0 || (int)c.Faction == _factionFilter)
                && (_typeFilter < 0 || (int)c.Type == _typeFilter)
                && (!_rarityFilter.HasValue || c.Rarity == _rarityFilter.Value)
                && (_search.Length == 0 || c.Name.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
                    || c.Id.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderBy(c => Array.IndexOf(CollectionRarities, c.Rarity)).ToList();
            const int pageSize = 10;
            int pageCount = Math.Max(1, (filtered.Count + pageSize - 1) / pageSize);
            _collectionPage = Math.Min(_collectionPage, pageCount - 1);
            const int columns = 5;
            const float cardWidth = 232;
            const float gap = 21;
            const float cardHeight = 257;
            for (int i = 0; i < pageSize; i++)
            {
                int index = _collectionPage * pageSize + i;
                if (index >= filtered.Count) break;
                CardDefinition card = filtered[index];
                Rect r = new Rect(55 + (i % columns) * (cardWidth + gap), 367 + (i / columns) * (cardHeight + 17), cardWidth, cardHeight);
                DrawCard(r, card, null, _selectedDefinition == card);
                if (GameTheme.HitArea(r))
                {
                    _selectedDefinition = card;
                    Click();
                }
            }
            GameTheme.Label(new Rect(55, 915, 500, 29), filtered.Count + " THẺ   /   TRANG " + (_collectionPage + 1) + " / " + pageCount, 14, GameTheme.Muted, true);
            if (GameTheme.Button(new Rect(1250, 910, 110, 36), "TRƯỚC", false, _collectionPage > 0, 13)) _collectionPage--;
            if (GameTheme.Button(new Rect(1375, 910, 110, 36), "SAU", false, _collectionPage + 1 < pageCount, 13)) _collectionPage++;
            if (_selectedDefinition != null) DrawCardTooltip(_selectedDefinition);
        }

        private void DrawCardTooltip(CardDefinition card)
        {
            GameTheme.Panel(new Rect(1346, 367, 199, 527), true);
            GameTheme.Label(new Rect(1362, 385, 166, 55), card.Name, 23, GameTheme.Gold, true, title: true);
            GameTheme.Label(new Rect(1362, 457, 166, 20), GameTheme.RarityName(card.Rarity), 13, GameTheme.RarityColor(card.Rarity), true);
            GameTheme.Label(new Rect(1362, 479, 166, 20), GameTheme.FactionName(card.Faction), 13, GameTheme.Muted);
            string detail = card.Rarity == Rarity.Soldier && card is UnitDefinition unit
                ? "CÔNG " + unit.Attack + "\nMÁU " + unit.Health : card.Description;
            GameTheme.Label(new Rect(1362, 519, 166, 321), detail, 17);
            GameTheme.Label(new Rect(1362, 855, 166, 25), card.Id + "  /  GIÁ MUA " + card.Cost, 13, GameTheme.Gold);
        }

        private void DrawGuide()
        {
            GameTheme.Label(new Rect(70, 135, 1000, 65), "Binh pháp nhập môn", 42, title: true);
            GameTheme.Label(new Rect(73, 208, 1200, 35), "Đọc thế trận, giữ nhịp quân lương và tận dụng từng lần hành động.", 21, GameTheme.Muted);
            string[] titles = { "KHO CHUNG & DÃY MUA", "MUA BÀI & KHÓA DÃY", "ROLL DÃY", "THÀNH PHẦN DÃY", "VÒNG & QUÂN LƯƠNG", "TỶ LỆ PHÁT Ô QUÂN THEO VÒNG", "CHƠI BÀI & CHỌN MỤC TIÊU", "RÚT BÀI BẰNG HIỆU ỨNG", "GIAO CHIẾN & TRỊ LIỆU", "BÀI ÚP & THU HỒI", "KHIÊN & HIỆU ỨNG", "CHIẾN DỊCH & AI" };
            string[] paragraphs = {
                "Mỗi trận tạo kho chung từ " + _catalog.Cards.Count + " mã thẻ. Số bản mỗi mã theo thứ tự Lính, Thường, Hiếm, Sử thi, Huyền thoại là 5, 4, 4, 3, 2. Lính gồm 15 quân vô danh, mỗi lá có giá mua, Công và Máu. Hai bên bắt đầu với tay trống và một dãy 5 ô riêng.",
                "Có thể Mua bất cứ lúc nào trong trận để trả lương và lấy lá vào tay (tối đa 8 lá), kể cả sau Sẵn sàng hoặc khi Giao chiến. Ô vừa mua để trống. Bài mua khi đánh/chốt đội hình chờ Chuẩn bị vòng sau. Khóa dãy chỉ giữ trong vòng hiện tại; đầu vòng mới tự bỏ khóa và phát lại cả hai dãy.",
                $"Có thể Roll bất cứ lúc nào trong trận, mỗi lần tốn {GameRules.ShopRollCost} quân lương. Roll bỏ khóa dãy của bạn, trả lá chưa mua về kho rồi phát lại theo tỷ lệ của vòng hiện tại. Lá vừa trả có thể xuất hiện lại. Bạn có thể Roll nhiều lần nếu đủ lương. Dãy của đối phương giữ nguyên.",
                $"Vòng 1–2 chỉ phát Lính; hết Lính thì để trống. Từ vòng 3, cả dãy có {100 - GameRules.ShopSpecialChancePercent}% ra toàn quân và {GameRules.ShopSpecialChancePercent}% ra 4 quân cùng 1 mưu kế hoặc bẫy ở vị trí ngẫu nhiên. Ô mưu kế hoặc bẫy bỏ trọng số Lính. Bậc 0% chưa mở. Tỷ lệ được chia lại giữa các bậc đã mở còn lá trong nhóm. Từ vòng 10, nếu kho còn vũ khí, ô đặc biệt có 20% ra vũ khí (8% cả dãy). Nếu không ra vũ khí, phát mưu kế/bẫy; hết lá hợp lệ thì thử quân đã mở. Ô để trống khi hết lá hợp lệ.",
                $"Mỗi vòng: Chuẩn bị → Kỹ năng mở màn → Giao chiến luân phiên → Kết thúc vòng. Hai bên bấm Sẵn sàng để chốt đội hình. Mỗi bên bắt đầu với {GameRules.StartingSupply} quân lương. Đầu Chuẩn bị, mỗi bên nhận lương đúng một lần: +2 ở vòng 2–3, +4 ở vòng 4–6, +6 ở vòng 7–9 và +8 từ vòng 10. Quân lương cộng dồn vào số dư, tối đa {GameRules.SupplyLimit}.",
                string.Join("\n", Enumerable.Range(1, 10).Select(DrawRateLine)) + "\nVòng 1–2 chỉ phát Lính, bỏ qua ô mưu kế/bẫy. Thường mở vòng 3; Hiếm vòng 4; Sử thi vòng 5; Huyền thoại vòng 7. Dãy đã khóa tiếp tục được giữ nguyên.",
                "Mỗi bên có 2 ô tiền tuyến (1–2) và 3 ô hậu tuyến (3–5). Trong Chuẩn bị, chọn Chơi bài rồi bấm ô trống; chọn quân rồi bấm ô khác để chuyển hoặc đổi chỗ. Hậu tuyến giữ nguyên ô khi tiền tuyến chết. Khi đã Sẵn sàng, đội hình được chốt. Mỗi bên tối đa một tướng cùng mã nhân vật trên sân. Vũ khí giá 5, chọn Gắn vũ khí rồi chọn đúng tướng Huyền thoại trên sân; mỗi tướng một món. Vũ khí đi theo quân xuống hàng chờ, vào chồng bỏ khi quân bán hoặc chết. Bạn trả lương khi mua; gắn và chơi bài miễn phí. Nếu cần mục tiêu, các đối tượng hợp lệ sẽ sáng viền. Esc hủy chọn.",
                "Kỹ năng rút ngay từ kho chung vào tay, không làm mới dãy mua. Rút trong mở màn/giao chiến có nhãn “Dùng từ vòng sau”, vẫn tính giới hạn 8 lá và mở khóa đầu Chuẩn bị kế tiếp. Khi tay đầy, lá rút vào chồng bỏ. Nếu kho chỉ còn bậc chưa mở thì bỏ qua lần rút. Rút hụt khi kho trống gây mệt mỏi 1, 2, 3…",
                "Quân tử trận xử lý kỹ năng và bẫy cứu quân, rồi lá gốc quay về kho chung để mua/rút lại. Quân triệu hồi không có lá gốc biến mất. Vào sân chờ mở màn, chỉ chạy một lần khi đặt; Đầu giao chiến chạy mỗi vòng. Mở màn luân phiên theo ô rồi mới đánh. Chọn mục tiêu cho quân đang sáng: mỗi quân tối đa một hành động/vòng; đòn thường chỉ gây sát thương mục tiêu. Bỏ qua quân chết, Đóng băng; quân sinh trong giao chiến chờ vòng sau. Trị liệu dùng Công chữa đồng minh. Đánh thường phải đánh tiền tuyến nếu còn quân; tiền tuyến trống mới đánh hậu tuyến. Hộ vệ ưu tiên trong hàng đang bị đánh. Hết cả hai hàng mới đánh thành. Mưu kế/kỹ năng theo mục tiêu ghi trên thẻ. Giao chiến vẫn được mua và Roll; chơi bài, gắn vũ khí và đổi vị trí chờ Chuẩn bị.",
                "Có 2 ô chung cho bẫy và mưu kế úp. Bẫy được kích hoạt tự động sau khi Sẵn sàng, kể cả trong giao chiến. Mưu kế chỉ lật trong Chuẩn bị từ vòng sau. Tối đa một bẫy kích hoạt mỗi lệnh gốc. Thu hồi một quân tối đa 1 lần/vòng, đưa quân vào chồng bỏ mà không kích hoạt Tử trận.",
                "Mỗi lớp Khiên chặn một lần sát thương dương; chỉ buff từ tướng Huyền thoại cộng đến 2 lớp. Câm lặng bỏ kỹ năng và toàn bộ Khiên. Độc/Thiêu đốt gây 1 sát thương cuối vòng trong 2 lần; Thiêu đốt trước Độc. Thanh tẩy xóa chúng, Đóng băng và giảm Công tạm; không khôi phục kỹ năng bị câm lặng.",
                "Chọn độ khó rồi thắng từng ải để mở ải kế. Tiến độ Dễ/Thường/Khó tách riêng. Boss cuồng nộ một lần khi còn 1–20 máu. AI dùng cùng kho và cùng luật mua bài, khóa dãy, cấp lương. Bài trên tay và bài úp của hai bên được giữ kín." };
            float[] sectionHeights = paragraphs.Select(text => Math.Max(170f, GameTheme.TextHeight(text, 1335, 20) + 64)).ToArray();
            _guideScroll = GameTheme.BeginScrollView(new Rect(70, 282, 1460, 622), _guideScroll, new Rect(0, 0, 1410, sectionHeights.Sum()));
            float sectionY = 0;
            for (int i = 0; i < titles.Length; i++)
            {
                GameTheme.Label(new Rect(10, sectionY, 1340, 32), titles[i], 19, GameTheme.Gold, true);
                GameTheme.Label(new Rect(10, sectionY + 42, 1335, sectionHeights[i] - 50), paragraphs[i], 20, GameTheme.TextColor);
                sectionY += sectionHeights[i];
            }
            GUI.EndScrollView();
        }

        private static string RoundRange(RoundPhase phase)
        {
            return phase.LastRound == int.MaxValue ? phase.FirstRound + "+" : phase.FirstRound == phase.LastRound ? phase.FirstRound.ToString() : phase.FirstRound + "–" + phase.LastRound;
        }

        private static string DrawRateLine(int round)
        {
            RoundPhase phase = GameRules.GetShopPhase(round);
            return $"Vòng {RoundRange(phase)}   •   Lính {phase.GetDrawWeight(Rarity.Soldier)}%   •   Thường {phase.GetDrawWeight(Rarity.Common)}%   •   Hiếm {phase.GetDrawWeight(Rarity.Rare)}%   •   Sử thi {phase.GetDrawWeight(Rarity.Epic)}%   •   Huyền thoại {phase.GetDrawWeight(Rarity.Legendary)}%";
        }
    }
}
