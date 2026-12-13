# Kiến trúc và luồng xử lý thực tế

Tài liệu này mô tả mã nguồn trong dự án, dựa trên thiết kế Tam Quốc Thẻ Bài v3.0. Tên lớp và hàm bên dưới là tên đang dùng trong code; không dùng các tên dự kiến như `CardView`, `DeckController` hay `TurnService` khi chúng chưa được tạo thành lớp riêng.

Đây là mô tả triển khai và cách kiểm chứng. Chạy kiểm thử C# không chứng minh Unity Editor đã chạy được giao diện, bản Windows đã được xuất hoặc các thành viên đã có đủ commit cá nhân.

## Các tầng và chiều phụ thuộc

| Tầng | Mã nguồn | Trách nhiệm thực tế |
| --- | --- | --- |
| Presentation | `Assets/Scripts/Presentation/` | `GameApp` là một lớp `MonoBehaviour` chia thành ba file partial cho khởi tạo, menu/bộ sưu tập và chiến đấu. `GameTheme` và `GameArt` dựng giao diện và hình minh họa. |
| Application | `Assets/Scripts/Application/` | `BattleController` nhận lệnh, ghi log và đăng ký event. `CampaignController` kiểm tra mở ải, tạo trận và áp dụng kết quả. `ProfileService` lưu độ khó, tiến độ và chuyển tiếp các trường bộ bài cũ ở cấp snapshot. |
| Domain | `Assets/Scripts/Core/` | Chứa dữ liệu thẻ bất biến, luật kho bài/trận đấu, command, trạng thái, hiệu ứng, chiến dịch và AI. Core chọn chiến thuật qua `IAIStrategy` và chạy độc lập với Unity. |
| Infrastructure | `Assets/Scripts/Infrastructure/` | `CatalogLoader` nhập dữ liệu, `JsonProfileRepository` đọc/ghi hồ sơ, `UnityProfileSerializer` dùng `JsonUtility`. Đường dẫn được truyền từ bootstrap bằng `Application.streamingAssetsPath` và `Application.persistentDataPath`. |

```mermaid
flowchart LR
    P[Presentation: GameApp] --> A[Application: controllers và ProfileService]
    A --> D[Domain: TamQuoc.Core]
    P -. truy vấn trạng thái chỉ đọc .-> D
    I[Infrastructure: JSON và Unity adapters] --> A
    I --> D
```

Các assembly definition tách Domain khỏi Unity. `BattleService` tạo một `CardInstance` riêng cho từng bản vật lý trong kho chung, dùng `CardDefinition` bất biến từ `CardCatalog`. Máu hiện tại và lượt hành động của quân nằm trong `UnitInstance`.

## Sơ đồ lớp theo mã nguồn

Sơ đồ tập trung vào hơn 16 lớp thực tế, quan hệ sở hữu và ba pattern. Các DTO snapshot và một số lớp trợ giúp được lược bỏ để sơ đồ dễ đọc.

```mermaid
classDiagram
    class CardDefinition {
        <<abstract>>
        +string Id
        +string CharacterId
        +int Cost
        +Validate()
    }
    class UnitDefinition {
        +int Attack
        +int Health
        +UnitRole Role
    }
    class TacticDefinition {
        +string TargetRule
    }
    class TrapDefinition {
        +string Condition
    }
    class EffectSpec {
        +string Trigger
        +string Operation
        +string Target
        +int Amount
    }
    class CardEffect {
        <<abstract>>
        +int Amount
        +Resolve()
        +FromDefinition()
    }
    class DamageEffect {
        +Resolve()
    }
    class HealEffect {
        +Resolve()
    }
    class EffectResolutionContext {
        +Damage()
        +Heal()
    }
    class CardCatalog {
        +Cards
        +TryGet()
        +CreateDefault()
    }
    class CardInstance {
        +string InstanceId
        +int Cost
    }
    class UnitInstance {
        +int Attack
        +int Health
        +int ShieldStacks
        +bool HasActed
    }
    class HiddenCardState {
        +int PlacedTurn
        +int Sequence
        +bool Armed
    }
    class PlayerState {
        +int FortressHealth
        +int Supply
        +bool IsShopLocked
        +Shop
        +Hand
        +Board
        +Hidden
    }
    class BattleState {
        +int CurrentPlayerId
        +int RoundNumber
        +int ReserveCount
        +BattlePhase Phase
        +BattleResult Result
    }
    class BossState {
        +string Id
        +bool Enraged
        +int TurnCounter
    }
    class BattleService {
        +Execute()
        +GetLegalActions()
        +GetObservation()
        +CreateSimulation()
        +EventRaised
    }
    class GameRules {
        +Validate()
        +GetLegalActions()
        +GetRoundPhase()
    }
    class IGameCommand {
        <<interface>>
        +Dispatch()
    }
    class GameCommand {
        <<abstract>>
        +int PlayerId
        +string SourceId
        +string TargetId
        +Dispatch()
    }
    class PlayCardCommand
    class AttackCommand
    class HealCommand
    class SetHiddenCardCommand
    class RevealTacticCommand
    class RecallCommand
    class EndTurnCommand
    class BuyCardCommand {
        +int SlotIndex
    }
    class ToggleShopLockCommand
    class RollShopCommand
    class IBattleCommandReceiver {
        <<interface>>
        +Receive()
    }
    class BattleController {
        +Execute()
        +ConfirmScout()
        +Dispose()
        +EventReceived
    }
    class AIObservation {
        +Own
        +Opponent
        +int ReserveCount
        +int OpponentHandCount
        +int OpponentHiddenCount
        +LegalActions
    }
    class IAIStrategy {
        <<interface>>
        +ChooseAction()
    }
    class EasyAI
    class NormalAI
    class HardAI
    class AIController {
        +ChooseAction()
    }
    class StageDefinition {
        +string Id
        +int Index
        +string BossId
        +GetEnemyHealth()
    }
    class CampaignProgress {
        +IsUnlocked()
        +ApplyResult()
        +GetSnapshot()
        +FromSnapshot()
    }
    class CampaignController {
        +StartStage()
        +ApplyResult()
    }
    class ProfileService {
        +Load()
        +Save()
    }
    class IProfileRepository {
        <<interface>>
        +Load()
        +Save()
    }
    class JsonProfileRepository
    class IProfileSerializer {
        <<interface>>
        +Deserialize()
        +Serialize()
    }
    class UnityProfileSerializer

    CardDefinition <|-- UnitDefinition
    CardDefinition <|-- TacticDefinition
    CardDefinition <|-- TrapDefinition
    CardDefinition *-- EffectSpec
    CardEffect <|-- DamageEffect
    CardEffect <|-- HealEffect
    CardEffect ..> EffectSpec : FromDefinition
    CardEffect ..> EffectResolutionContext
    CardCatalog o-- CardDefinition
    CardInstance --> CardDefinition
    UnitInstance --> UnitDefinition
    UnitInstance --> CardInstance : lá gốc
    HiddenCardState *-- CardInstance
    PlayerState *-- UnitInstance
    PlayerState *-- CardInstance : các vùng bài
    PlayerState *-- HiddenCardState
    BattleState *-- PlayerState
    BattleState *-- CardInstance : kho chung
    BattleState *-- BossState
    BattleService *-- BattleState
    BattleService ..> GameRules
    BattleService ..> IGameCommand
    BattleService ..> CardEffect : Resolve
    IGameCommand <|.. GameCommand
    GameCommand <|-- PlayCardCommand
    GameCommand <|-- AttackCommand
    GameCommand <|-- HealCommand
    GameCommand <|-- SetHiddenCardCommand
    GameCommand <|-- RevealTacticCommand
    GameCommand <|-- RecallCommand
    GameCommand <|-- EndTurnCommand
    GameCommand <|-- BuyCardCommand
    GameCommand <|-- ToggleShopLockCommand
    GameCommand <|-- RollShopCommand
    IGameCommand ..> IBattleCommandReceiver
    IBattleCommandReceiver <|.. BattleService
    BattleController --> BattleService
    BattleController ..> BattleService : đăng ký EventRaised
    AIController --> IAIStrategy
    IAIStrategy <|.. EasyAI
    IAIStrategy <|.. NormalAI
    IAIStrategy <|.. HardAI
    IAIStrategy ..> AIObservation
    NormalAI ..> BattleService : simulation đã che dữ liệu
    HardAI ..> BattleService : simulation đã che dữ liệu
    CampaignController ..> StageDefinition
    CampaignController --> BattleController
    CampaignController --> ProfileService
    ProfileService *-- CampaignProgress
    ProfileService --> IProfileRepository
    IProfileRepository <|.. JsonProfileRepository
    JsonProfileRepository --> IProfileSerializer
    IProfileSerializer <|.. UnityProfileSerializer
```

Getter và `IReadOnlyList` là API đọc của UI. Kho chung thuộc `BattleState`. Mỗi `PlayerState` có dãy 5 ô giữ riêng, tay, sân, bài úp và chồng bỏ. Core quản lý các vùng bài. Các test .NET biên dịch cùng mã Core để dựng tình huống qua API nội bộ.

`RoundNumber` tăng sau khi cả hai bên đã đi. Trước lượt đầu vòng, `BattleService` trả các lá trong cả hai dãy mở rồi mới phát theo từng ô luân phiên, đổi bên nhận trước mỗi vòng. Dãy khóa giữ nguyên vị trí của lá và ô trống. `GameRules.GetRoundPhase` dùng số vòng để chọn mức cấp lương và trọng số bậc. `BattleService` cấp vào số lương còn dư từ vòng 2, giữ trần 20. `BuyCardCommand` trừ giá mua và chuyển bản đã giữ từ dãy sang tay. `RollShopCommand` trừ 2 lương, bỏ khóa dãy của bên đang đi, trả các lá chưa mua rồi phát lại dãy đó theo trọng số vòng hiện tại.

Mỗi lượt phát dãy xác định cấu hình một lần. Có 60% phát toàn quân và 40% dành một vị trí ngẫu nhiên cho mưu kế hoặc bẫy. Ô quân chọn đều một bản ở bậc được lấy theo trọng số của các bậc đã mở còn lá. Ô mưu kế hoặc bẫy loại bậc Lính rồi tính lại trọng số. Khi ô đó hết lá hợp lệ, game thử phát quân từ bậc đã mở. Ô không còn lá hợp lệ để trống.

Trận bắt đầu với tay trống và dãy vòng 1. Các hiệu ứng `draw` dùng cùng hàm lấy bản có trọng số từ bậc đã mở trong kho chung. Tràn tay đưa lá vào chồng bỏ. Hiệu ứng dừng nếu kho chỉ còn bậc chưa mở. Khi kho thực sự trống, lượt rút hụt qua hiệu ứng áp dụng mệt mỏi. `GetScoutCards` cho xem thử những lá có thể rút bằng hiệu ứng trong vòng hiện tại nếu kho giữ nguyên.

## Ba pattern đang dùng

**Command.** `IGameCommand` và các lớp lệnh mang thông tin cần thiết để định danh hành động và vị trí lá. `BattleService` thực thi `IBattleCommandReceiver`. `BattleService.Execute` kiểm tra `GameRules` trước thay đổi, cấp quyền dispatch trong phạm vi lệnh rồi gọi `command.Dispatch(this)`. Implementation của command chọn đúng overload `Receive`. Người chơi và AI đưa lệnh vào cùng đường xử lý. `CommandKind` dùng để tạo hành động hợp lệ và hiển thị. `EnsureDispatch` chặn gọi trực tiếp receiver trước `Execute`.

Hiệu ứng còn có đa hình riêng trong `Effects/CardEffect.cs`: `DamageEffect` và `HealEffect` kế thừa `CardEffect`, override `Resolve(EffectResolutionContext)`. `RunEffects` gọi resolver này cho damage/heal; context chuyển về `ApplyDamageGroup` hoặc `ApplyHealing` của service. Các hiệu ứng trạng thái, triệu hồi và bài úp dùng handler chung trong `BattleEffects.cs`, không khẳng định mọi loại hiệu ứng đều có lớp con riêng.

**Observer.** `BattleService.EventRaised` phát `BattleEvent` khi có hành động, sát thương, tử trận, đổi lượt hoặc kết quả. `BattleController` đăng ký `OnBattleEvent`, giữ log và chuyển tiếp qua `EventReceived`; `Dispose` bỏ đăng ký. Giao diện hiện đọc trạng thái và log trong `OnGUI`, nên không khẳng định đã có một lớp `BattleView` đăng ký event riêng. `BattleView.cs` là phần partial của `GameApp`.

**Strategy.** `EasyAI`, `NormalAI`, `HardAI` thực thi cùng `IAIStrategy.ChooseAction`. `AIController` chọn implementation theo độ khó và gọi qua interface. Dễ lấy ngẫu nhiên có trọng số trong lệnh hợp lệ; Thường chấm một hành động; Khó dùng beam search cho phần còn lại của lượt, sâu tối đa 3 bước, beam 6, mặc định tối đa 100 lần mở rộng và ngân sách thời gian 70 ms. Search có thể dừng sớm vì ngân sách, không được mô tả là tìm tối ưu toàn bộ trận.

Repository là cổng hỗ trợ: Application phụ thuộc `IProfileRepository`; `JsonProfileRepository` thực thi lưu tệp, còn `IProfileSerializer` cho phép đổi serializer khi chạy test hoặc Unity.

## Bốn sơ đồ tuần tự

### SD01 — Chơi quân và bẫy sau Vào sân

```mermaid
sequenceDiagram
    actor User as Người chơi
    participant UI as GameApp
    participant BC as BattleController
    participant BS as BattleService
    participant Rules as GameRules
    participant Cmd as PlayCardCommand
    User->>UI: Chọn lá và Chơi bài
    UI->>BC: Execute(command)
    BC->>BS: Execute(command)
    BS->>Rules: Validate(State, command)
    alt Lá tay sai hoặc sân đủ 5 quân
        Rules-->>BS: ValidationResult.Failure
        BS-->>UI: Lỗi; trạng thái không đổi
    else Hợp lệ
        Rules-->>BS: Success
        BS->>Cmd: Dispatch(this)
        Cmd->>BS: IBattleCommandReceiver.Receive(PlayCardCommand)
        BS->>BS: PlayCard(command, false)
        Note over BS: Rời tay và vào sân<br/>Quân lương đã xử lý ở bước mua
        BS->>BS: RunEffects(..., enter, ...)
        Note over BS: Giải quyết Vào sân và quân chết trước bẫy
        BS->>BS: TryTrap(after_unit_play, context)
        BS->>BS: TryTrap(after_enemy_action, context)
        Note over BS: context.TrapUsed giới hạn một bẫy mỗi lệnh gốc
        BS->>BS: ResolveDeaths(); CheckResult()
        BS-->>BC: EventRaised(BattleEvent)
        BC->>BC: OnBattleEvent; thêm log
        BS-->>UI: ValidationResult.Success
        UI->>UI: RefreshBattle()
    end
```

### SD02 — Tấn công và sát thương đồng thời

```mermaid
sequenceDiagram
    actor User as Người chơi
    participant UI as GameApp
    participant BC as BattleController
    participant BS as BattleService
    participant Rules as GameRules
    User->>UI: Chọn quân mình và mục tiêu
    UI->>BC: Execute(AttackCommand)
    BC->>BS: Execute(command)
    BS->>Rules: Validate(State, command)
    Note over Rules: Role, hành động đã dùng, Đóng băng,<br/>lượt chờ, Đột kích, Hộ vệ, quân còn trấn giữ và Không Thành Kế
    alt Mục tiêu không hợp lệ
        Rules-->>UI: ValidationResult.Failure
    else Hợp lệ
        BS->>BS: ResolveAttack(context)
        BS->>BS: TryTrap(before_unit_attack hoặc before_fortress_attack)
        alt Đòn bị hủy hoặc nguồn chết
            BS-->>BC: EventRaised
        else Giao chiến hai quân
            Note over BS: Chụp Công hai bên; áp dụng cả hai sát thương<br/>trước khi loại quân chết; Khiên chặn từng hit
            BS->>BS: DealUnitDamage cho cả hai phía
            BS->>BS: ResolveDeaths(); CheckResult()
            opt Nguồn chủ động kết liễu và còn sống
                BS->>BS: RunEffects(..., kill, ...)
            end
            BS->>BS: TryTrap(after_combat, context)
        else Đánh thành
            Note over BS: Thành không phản sát thương
            BS->>BS: Trừ máu thành; CheckResult()
        end
        BS-->>BC: EventRaised; kết quả lệnh
        UI->>UI: RefreshBattle()
    end
```

Trị liệu đi bằng `HealCommand` riêng: engine kiểm tra role Healer, đồng minh khác đang bị thương và quyền hành động; lượng hồi bằng Công hiện tại, không vượt `MaxHealth`, không có phản sát thương.

### SD03 — Chọn ải, kết thúc trận và lưu chiến thắng

```mermaid
sequenceDiagram
    actor User as Người chơi
    participant UI as GameApp
    participant CC as CampaignController
    participant Profile as ProfileService
    participant Progress as CampaignProgress
    participant BC as BattleController
    participant Repo as IProfileRepository
    User->>UI: Chọn ải và Vào trận
    UI->>CC: StartStage(stageId, seed, out battle)
    CC->>Progress: IsUnlocked(stageId, difficulty)
    alt Ải khóa hoặc ID sai
        CC-->>UI: ValidationResult.Failure
    else Hợp lệ
        CC->>BC: new BattleController(catalog, BattleSetup)
        Note over CC,BC: Tạo kho chung từ 173 mã và phát hai dãy vòng 1<br/>Máu tinh anh/Boss theo độ khó
        CC-->>UI: BattleController và Success
        Note over UI,BC: Trận diễn ra qua cùng bộ command
        UI->>CC: ApplyResult(BattleState)
        CC->>Progress: ApplyResult(battleId, stageId, difficulty, result)
        alt Thắng ải đang mở và battleId chưa áp dụng
            Progress-->>CC: true; ghi ải hoàn thành
            CC->>Profile: Save()
            Profile->>Progress: GetSnapshot()
            Profile->>Repo: Save(ProfileSnapshot)
            Note over Repo: Ghi tệp tạm; thay thế hồ sơ và giữ .bak
            Repo-->>UI: Success hoặc thông báo lỗi lưu
        else Thua, hòa hoặc kết quả trùng
            Progress-->>CC: false; không mở thêm ải
        end
    end
```

`GameApp.RefreshBattle` dùng `_resultApplied` để xử lý kết quả một lần trong phiên. `CampaignProgress` còn giữ tập battle ID đã áp dụng trong snapshot. `LeaveBattle` cũng bảo đảm xử lý kết quả đã kết thúc trước khi hủy controller. Thông báo lỗi ghi tệp không được coi là một bản lưu thành công.

### SD04 — Lượt AI và mô phỏng không có bài bí mật

```mermaid
sequenceDiagram
    participant UI as GameApp.RunAi
    participant BC as BattleController
    participant BS as BattleService
    participant AI as AIController
    participant Strategy as IAIStrategy
    participant Sim as BattleService simulation
    loop Trong lượt AI, tối đa 45 hành động
        UI->>BS: GetObservation(1)
        BS-->>UI: Own, public Opponent, counts, LegalActions
        Note over BS,AI: Đối phương chỉ có số lượng cho các vùng bài ẩn
        UI->>AI: ChooseAction(observation)
        AI->>Strategy: ChooseAction(observation)
        opt Strategy Thường hoặc Khó
            Strategy->>Sim: CreateSimulation(catalog, observation)
            Note over Sim: Bài chưa biết dùng dữ liệu vô danh/số lượng<br/>không sao chép thông tin bí mật từ trận thật
            Strategy->>Sim: Execute(candidate)
            Sim-->>Strategy: GetObservation(viewer)
            Strategy->>Strategy: AIEvaluator.Evaluate
        end
        Strategy-->>UI: IGameCommand
        UI->>BC: Execute(command)
        BC->>BS: Execute(command)
        BS-->>UI: ValidationResult
        alt Trận đã kết thúc
            UI->>UI: RefreshBattle; áp dụng kết quả trước khi chờ
        else Trận tiếp tục
            Note over UI: Chờ hoạt ảnh/nhịp hiển thị rồi lấy observation mới
        end
    end
    opt Lệnh lỗi hoặc hết giới hạn vòng lặp
        UI->>BC: Execute(EndTurnCommand(1))
    end
```

AI dùng observation từ trận thật và service riêng để mô phỏng. Trạng thái ẩn có thể làm kết quả thực khác mô phỏng, nên sau mỗi lệnh AI lấy observation mới. AI thấy các lá trong dãy của mình cùng trạng thái khóa và vị trí lá còn lại của bên kia. Các số liệu công khai như ô úp, ô mua và số bản trong kho được giữ trong mô phỏng.

## Use case gắn với hàm thực tế

| Use case | Tiền điều kiện | Luồng chính và hàm | Luồng lỗi/thay thế | Hậu điều kiện |
| --- | --- | --- | --- | --- |
| UC01 Chơi quân | Đang lượt mình, có quân trên tay | `BattleController.Execute(PlayCardCommand)` → `BattleService.Execute` → `GameRules.Validate`, đặt quân, xử lý Vào sân rồi bẫy | Lá tay sai hoặc sân đầy trả `ValidationResult.Failure` và giữ nguyên trạng thái | Quân vào sân miễn phí. Hoàn tất hiệu ứng trước lệnh sau |
| UC02 Đánh hoặc trị liệu | Có quân mình trên sân trong lượt mình | `Execute(AttackCommand)` hoặc `Execute(HealCommand)`; kiểm tra role/quyền hành động/mục tiêu | Thành còn quân trấn giữ, Hộ vệ, Đóng băng, chờ lượt, đã hành động, tự chữa hoặc mục tiêu đầy máu bị từ chối | Một hành động được dùng; sát thương/hồi và Tử trận xử lý đúng nhóm |
| UC03 Úp/lật bài | Có lá trên tay hoặc mưu kế đang úp | `Execute(SetHiddenCardCommand)` hoặc `Execute(RevealTacticCommand)` | Hết 2 ô, trùng bẫy hoặc lật cùng lượt bị từ chối | Úp hoặc lật miễn phí. AI và UI ẩn tên bài úp của đối phương |
| UC04 Thu hồi/kết thúc lượt | Đang lượt mình | `Execute(RecallCommand)` hoặc `Execute(EndTurnCommand)` | Thu hồi lần hai hoặc nguồn không còn trên sân bị từ chối | Cuối lượt xử lý Thiêu đốt, Độc và trạng thái hết hạn. Khi sang vòng mới xử lý dãy trước lượt đầu. Cấp lương đầu lượt theo giai đoạn |
| UC05 Xem thẻ | Catalog đã tải | `GameApp.DrawCollection` lọc và xem chi tiết từng thẻ | Catalog thiếu mã hiển thị cảnh báo và dùng bản tích hợp | Người chơi xem tên, chi phí, bậc và kỹ năng thẻ |
| UC06 Chọn map/vào ải | Hồ sơ đã tải | `CampaignController.StartStage` kiểm tra mở ải rồi tạo `BattleSetup` và `BattleController` | Từ chối nếu ải khóa hoặc ID sai | Trận tạo kho chung và hai dãy mua, cả hai tay trống, máu thành/Boss và độ khó theo ải |
| UC07 Chọn độ khó/đấu máy | Độ khó Easy/Normal/Hard hợp lệ | `ProfileService.SetDifficulty`; `AIController.ChooseAction` trong `GameApp.RunAi`; thực thi qua `BattleController.Execute` | Lệnh không thực thi được hoặc hết bộ đếm: EndTurn; search hết ngân sách: trả phương án tốt nhất hiện có | Máy dùng cùng luật, không đọc bài ẩn, lượt tiếp tục hoặc kết thúc có giới hạn |
| UC08 Lưu/tải/nhận kết quả | Có repository/serializer; với kết quả trận phải đã kết thúc | `ProfileService.Load/Save`, `CampaignController.ApplyResult`, `CampaignProgress.ApplyResult` | Mất hồ sơ: mặc định; chính lỗi: dùng .bak; cả hai lỗi/khác schema: bảo toàn tệp, không ghi đè | Chỉ thắng mở ải tiếp theo, độc lập độ khó; battle ID trùng không áp dụng lại |
| UC09 Mua, khóa hoặc Roll dãy | Đang lượt mình | `Execute(BuyCardCommand)` mua theo chỉ số ô, `Execute(ToggleShopLockCommand)` chuyển trạng thái khóa, `Execute(RollShopCommand)` phát lại dãy của mình | Mua thất bại hoặc Roll thiếu lương giữ nguyên trạng thái | Mua trừ giá in. Dãy khóa giữ ô và lá khi sang vòng. Roll trừ 2 lương và bỏ khóa |

## Đối chiếu kiểm thử và giới hạn xác minh

`Assets/Tests/EditMode/Shared/AIAndCampaignChecks.cs` kiểm tra tuyến 15 ải, máu Boss, thắng/thua/hòa, phân tách độ khó, chống replay, snapshot lỗi, hành động hợp lệ của ba AI, thắng ngay, combo hai bước và bất biến khi thay danh tính bài bí mật. Nó còn kiểm tra lệnh phá bài úp vẫn hợp lệ trong simulation chỉ có số lượng ô úp công khai.

Các file `BattleRuleChecks.cs`, `AdvancedBattleChecks.cs` và `CatalogChecks.cs` trong cùng thư mục Shared là nguồn minh chứng bổ sung cho luật, Boss và catalog. Bốn file Shared được đăng ký cho cả runner .NET và wrapper NUnit EditMode. `tests/PersistenceChecks.cs` và `tests/IntegrationChecks.cs` bổ sung các nhóm kiểm thử repository/Application trong runner .NET; chúng không nằm trong bộ Shared EditMode. Không lấy sơ đồ này để thay thế kết quả chạy.

Kiểm thử .NET xác minh Domain, Application và phần repository không phụ thuộc Unity. Unity `JsonUtility`, font tiếng Việt, thao tác IMGUI, hình ảnh, âm thanh và bản Windows cần tiếp tục kiểm tra trong Unity Editor/player. Không ghi các mục này là đã pass chỉ vì các test C# pass.
