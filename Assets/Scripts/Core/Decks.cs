using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TamQuoc.Core
{
    public sealed class DeckDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> CardIds { get; }
        public DeckDefinition(string id, string name, IEnumerable<string> cardIds)
        {
            Id = id ?? string.Empty;
            Name = name ?? string.Empty;
            CardIds = new ReadOnlyCollection<string>((cardIds ?? Enumerable.Empty<string>()).ToArray());
        }
    }

    public sealed class DeckValidator
    {
        public const int RequiredCards = 30;
        public const int MaximumLegendaries = 2;
        public const int MaximumEpics = 6;
        private readonly CardCatalog _catalog;
        public DeckValidator(CardCatalog catalog) { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); }

        public ValidationResult Validate(DeckDefinition deck)
        {
            if (deck == null) return ValidationResult.Failure("Chưa chọn bộ bài.");
            if (deck.CardIds.Count != RequiredCards)
                return ValidationResult.Failure("Bộ bài phải có đúng 30 lá (hiện có " + deck.CardIds.Count + ").");
            var definitions = new List<CardDefinition>();
            foreach (var id in deck.CardIds)
            {
                if (!_catalog.TryGet(id, out var card))
                    return ValidationResult.Failure("Mã thẻ không tồn tại: " + (id ?? "(trống)"));
                definitions.Add(card);
            }
            if (definitions.Count(c => c.Rarity == Rarity.Legendary) > MaximumLegendaries)
                return ValidationResult.Failure("Tối đa 2 lá Huyền thoại trong một bộ bài.");
            if (definitions.Count(c => c.Rarity == Rarity.Epic) > MaximumEpics)
                return ValidationResult.Failure("Tối đa 6 lá Sử thi trong một bộ bài.");
            foreach (var group in definitions.GroupBy(c => c.Id))
            {
                var card = group.First();
                var maximum = !string.IsNullOrEmpty(card.CharacterId) || card.Rarity == Rarity.Legendary ? 1 : 2;
                if (group.Count() > maximum)
                    return ValidationResult.Failure(card.Name + ": tối đa " + maximum + " bản trong bộ bài.");
            }
            foreach (var group in definitions.Where(c => !string.IsNullOrEmpty(c.CharacterId)).GroupBy(c => c.CharacterId))
                if (group.Count() > 1)
                    return ValidationResult.Failure("Mỗi danh tướng tối đa một bản theo CharacterId: " + group.First().Name + ".");
            return ValidationResult.Success("Bộ bài hợp lệ: 30 lá.");
        }
    }

    public static class SampleDecks
    {
        public static IReadOnlyList<DeckDefinition> Create(CardCatalog catalog)
        {
            var decks = new[]
            {
                new DeckDefinition("starter", "Khởi nghiệp anh hùng", new[] {
                    "U001","U001","U004","U004","U007","U007","U010","U010","U012","U012",
                    "M001","M001","M002","M002","M003","M003",
                    "H093","H037","H040","H063","M004","M006",
                    "H003","H006","H008","M011","B005","B008","H001","H029" }),
                new DeckDefinition("shu", "Thục • Đào viên kết nghĩa", new[] {
                    "U001","U001","U002","U002","U003","U003","M001","M001","M002","M002","M003","M003",
                    "H009","H012","H013","H014","H016","H093","M004","M006","M008","B001",
                    "H003","H006","H007","H008","M011","B005","H001","H002" }),
                new DeckDefinition("wei", "Ngụy • Thiết kỵ trung nguyên", new[] {
                    "U004","U004","U005","U005","U006","U006","M001","M001","M013","M013","M015","M015",
                    "H037","H038","H039","H040","H041","H042","H043","H044","M004","M007",
                    "H030","H031","H032","H033","H035","B008","H029","H034" }),
                new DeckDefinition("wu", "Ngô • Hỏa thiêu Xích Bích", new[] {
                    "U007","U007","U008","U008","U009","U009","M001","M001","M002","M002","M003","M003",
                    "H061","H062","H063","H064","H065","H066","H067","H068","M004","M006",
                    "H055","H057","H058","H059","M005","M011","H053","H060" }),
                new DeckDefinition("neutral", "Quần • Loạn thế quần hùng", new[] {
                    "U010","U010","U011","U011","U012","U012","U014","U014","M001","M001","M002","M002",
                    "H085","H086","H087","H088","H089","H090","H091","H092","H093","M004",
                    "H079","H080","H081","H082","H083","H084","H077","H078" })
            };
            var validator = new DeckValidator(catalog);
            foreach (var deck in decks)
            {
                var result = validator.Validate(deck);
                if (!result.IsValid) throw new InvalidOperationException("Bộ mẫu " + deck.Id + ": " + result.Message);
            }
            return Array.AsReadOnly(decks);
        }
    }
}
