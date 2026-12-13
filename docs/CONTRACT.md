# Hợp đồng triển khai

Unity 2022.3 LTS, C# 8, namespace `TamQuoc.Core`; Domain không Unity/File/JSON. Root làm Presentation/Infrastructure/Editor; các agent không sửa file của nhau.

## Catalog agent sở hữu
`Assets/Scripts/Core/Cards.cs`, `CardCatalog.cs`, `Decks.cs`; `Assets/StreamingAssets/cards.json`, `decks.json`.

Enums gồm `Faction { Shu, Wei, Wu, Neutral }`, `Rarity { Common = 0, Rare = 1, Epic = 2, Legendary = 3, Soldier = 4 }`, `CardType { Unit, Tactic, Trap }`, `UnitRole { Combat, Healer }` và `Difficulty { Easy, Normal, Hard }`. `GameRules.RaritiesInOrder` cung cấp thứ tự Lính, Thường, Hiếm, Sử thi, Huyền thoại. Catalog chỉ dùng `Soldier` cho các mã `U001`–`U015`, đủ giá mua, Công và Máu và không có kỹ năng. Loader đọc `Common` từ dữ liệu cũ thành `Soldier` cho các mã này.

`CardDefinition`: getter `Id, CharacterId, Name, Description` string; `Faction`, `Rarity`, `Type`, `Cost` int; `Effects` IReadOnlyList<EffectSpec>. Subclasses `UnitDefinition` getter `Attack, Health` int, `Role`, `Keywords` IReadOnlyList<string>; `TacticDefinition` getter `TargetRule` string; `TrapDefinition` getter `Condition` string. Constructors public; immutable collections.

`EffectSpec`: getter `Trigger, Operation, Target` string; `Amount, Duration` int. Operation/trigger codes MUST coordinate with battle engine agent; use semantic operation names (damage, heal, draw, shield, buff, freeze, silence, poison, burn, cleanse, summon, destroy_hidden, bounce, scout, protect_fortress, lifesteal, guard, kill). Engine may branch on card IDs for special rules.

`CardCatalog`: constructor `CardCatalog(IEnumerable<CardDefinition>)`; `Cards` IReadOnlyList<CardDefinition>; indexer `[string id]`; `TryGet(string id, out CardDefinition)`; static `CreateDefault()` must load the ENTIRE 173 catalog with effects without Unity or JSON dependency (generated C# data allowed). JSON mirrors data for reference/adapter. `Version` constant string.

`DeckDefinition`, `DeckValidator` và `SampleDecks` hỗ trợ đối chiếu bộ mẫu thiết kế cũ. `BattleService` tạo một kho chung từ `CardCatalog.Cards`. Số bản mỗi mã theo bậc Lính, Thường, Hiếm, Sử thi và Huyền thoại lần lượt là 5, 4, 4, 3 và 2.

## Battle engine agent sở hữu
`Assets/Scripts/Core/Battle*.cs`, `Commands.cs`, `GameRules.cs`, `Effects/*.cs`.

`ValidationResult`: `bool IsValid`, `string Message`, static `Success(string message="")`, static `Failure(string message)`.
`BattleResult { InProgress, PlayerWin, AiWin, Draw }`, `BattlePhase { Playing, Ended }`, `CommandKind { PlayCard, Attack, Heal, SetHidden, RevealTactic, Recall, EndTurn, BuyCard, ToggleShopLock, RollShop }`.

`IGameCommand`: getter `int PlayerId`, `CommandKind Kind`, `string SourceId, TargetId, SecondaryTargetId`. Các lệnh chiến đấu dùng `SourceId` cho ID thực thể lá tay, bài úp hoặc quân. `TargetId` là ID thực thể quân, `fortress:0`, `fortress:1` hoặc chuỗi rỗng khi bỏ qua mục tiêu. Các lệnh chiến đấu giữ constructor `(int playerId, string sourceId="", string targetId="", string secondaryTargetId="")`. Mua bài dùng `BuyCardCommand(int playerId, int slotIndex)` với `SlotIndex` từ 0 đến 4. Khóa hoặc mở dùng `ToggleShopLockCommand(int playerId)`. Phát lại có phí dùng `RollShopCommand(int playerId)`.

`BattleSetup`: constructor `(Difficulty difficulty, string stageId="practice", string bossId="", int enemyHealth=30, int seed=42)`. `BattleService(CardCatalog, BattleSetup)` công bố `State`, `EventRaised`, `Execute`, `GetLegalActions` và `GetObservation`. Trận bắt đầu ở `Playing`, vòng 1, tay trống, 3 quân lương và tối đa 5 lá trong mỗi dãy. Người chơi đi trước.

`BattleState`: getters `BattleId, StageId` string; `Difficulty`; `Players` IReadOnlyList<PlayerState> index0 human index1 AI; `CurrentPlayerId, TurnNumber, RoundNumber, ReserveCount` int; `Phase`; `Result`; `Boss` BossState engine-owned optional. `ReserveCount` đếm bản chưa giữ trong dãy.
`PlayerState`: getters `Id, FortressHealth, MaxFortressHealth, Supply, Fatigue` int; `Hand`, `Shop` và `Discard` IReadOnlyList<CardInstance>; `Board` IReadOnlyList<UnitInstance>; `Hidden` IReadOnlyList<HiddenCardState>; `RecallUsed`, `IsShopLocked` bool. `Shop` có năm vị trí, `null` khi ô trống.

`GameRules.GetRoundPhase(round)` trả về mức cấp lương và trọng số bậc cho vòng. Cộng lương đầu lượt từ vòng 2 đến tối đa 20. Khi sang vòng, `BattleService` thu những lá chưa mua trong cả hai dãy mở trước khi phát theo từng ô luân phiên. Bên phát trước đổi sau mỗi vòng. Dãy đang khóa giữ nguyên lá và ô trống khi sang vòng. Mua hợp lệ chuyển lá vào tay, trừ lương theo `Cost` rồi để trống ô. Dùng lá đã sở hữu miễn phí.

`RollShopCommand` chỉ hợp lệ trong lượt của bên yêu cầu và cần `GameRules.ShopRollCost` bằng 2. Lệnh thành công trừ lương, bỏ khóa, thu dãy của bên yêu cầu và phát lại theo trọng số vòng hiện tại. Dãy đối phương giữ nguyên. Lệnh bị từ chối giữ nguyên lương, dãy và khóa.

Cả hai đường phát chọn cấu hình đúng một lần cho mỗi dãy. Có 60% chọn năm ô quân và 40% chọn một vị trí ngẫu nhiên cho mưu kế hoặc bẫy. Trọng số bậc tính trên các bậc đã mở còn lá đúng nhóm. Ô mưu kế hoặc bẫy loại bậc Lính. Khi ô đó hết lá hợp lệ, game thử dùng quân thuộc bậc đã mở. Ô không có lá hợp lệ để trống.

Hiệu ứng `draw` với mã mục tiêu dữ liệu `own_deck` lấy miễn phí từ các bản thuộc bậc đã mở chưa giữ trong dãy. Tràn tay chuyển lá vào chồng bỏ. Kho chỉ còn bậc chưa mở thì dừng rút. Kho thực sự trống gây mệt mỏi khi rút hụt. `GetScoutCards` trả tối đa ba lá có thể rút bằng hiệu ứng trong vòng hiện tại nếu kho chưa đổi. `ConfirmScout` đóng dự báo.

`CardInstance`: getters `InstanceId` string, `Definition` CardDefinition, `Cost` int là giá mua của thẻ. `UnitInstance`: getters InstanceId string, Definition UnitDefinition, Attack/Health/MaxHealth/ShieldStacks/PoisonTicks/BurnTicks int; IsFrozen/IsSilenced/HasActed/IsSummoningSick/HasGuard/HasRush/HasLifesteal bool. Status display via these public fields.
`HiddenCardState`: getters Card CardInstance, PlacedTurn/Sequence int, Armed bool.
`BossState`: getters Id string, Enraged bool, TurnCounter int.
`BattleEvent`: getters Message/Kind string.

`AIObservation` cung cấp `ViewerId`, `CurrentPlayerId`, `TurnNumber`, `Own`, `Opponent`, `ReserveCount`, số lá tay và bài úp địch, `LegalActions`, `Phase`, `Result` và `Boss`. AI thấy tay, quân, ô úp và dãy mua của mình. Với đối phương, AI thấy sân, thành, lương, bài bỏ, trạng thái khóa và các vị trí còn lá trong dãy. `BattleService.CreateSimulation(CardCatalog, AIObservation)` tạo trạng thái để chấm hành động từ dữ liệu đã che, với số lượng công khai cho kho chung.

## AI/Campaign agent sở hữu
`Assets/Scripts/Core/AI/*.cs`, `Campaign*.cs`, `SaveContracts.cs`; may create `tests/AIAndCampaignChecks.cs` with static tests later.

`IAIStrategy.ChooseAction(AIObservation)` -> IGameCommand. EasyAI(CardCatalog,int seed=42), NormalAI(CardCatalog), HardAI(CardCatalog,int nodeBudget=100,int depth=3); Hard beam search using CreateSimulation and ONLY sanitized observation; bounded nodes. `AIController(CardCatalog,Difficulty,int seed=42)`; ChooseAction(AIObservation) wrapper. Recompute after each real action.

`StageDefinition` cung cấp ID, tên, bản đồ, mô tả, chỉ số ải, loại ải, mã Boss và `GetEnemyHealth(Difficulty)`. `CampaignCatalog.Stages` chứa 15 ải và `BossDescription` mô tả kỹ năng Boss. `CampaignProgress` cung cấp `IsUnlocked`, `IsCleared`, `ApplyResult` và `GetCleared`. Kết quả thắng áp dụng một lần cho mỗi trận tại độ khó tương ứng. `ProfileService(IProfileRepository)` lưu tiến độ, tùy chọn và chuyển tiếp các trường bộ bài cũ ở cấp snapshot.

Root owns JSON repository with Unity JsonUtility under Infrastructure, using serialized DTO + reconstruction public methods. AI/Campaign agent please provide `CampaignProgress` import/export public snapshot safely.

## Integration rules
Campaign và PvE dùng chung `BattleService` để khởi tạo kho, phát dãy, khóa, Roll, mua, cấp lương và xử lý hiệu ứng rút bài.
