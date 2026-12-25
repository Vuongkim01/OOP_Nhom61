# Tam Quốc Thẻ Bài

> **Đồ án môn học Lập trình Hướng đối tượng — Nhóm 61**
> Game chiến thuật thẻ bài PvE ngoại tuyến chủ đề Tam Quốc, phát triển bằng **C# 8** và **Unity 2022.3 LTS** (Windows x64).

![Unity](https://img.shields.io/badge/Unity-2022.3%20LTS-000000?logo=unity&logoColor=white)
![Language](https://img.shields.io/badge/Language-C%23%208-239120?logo=csharp&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?logo=windows&logoColor=white)
![Tests](https://img.shields.io/badge/Tests-127%20Unity%20%7C%20138%20.NET-brightgreen)

---

## Giới thiệu

**Tam Quốc Thẻ Bài** kết hợp lối chơi chiêu mộ bài từ **kho chung** (shared pool) theo từng vòng đấu với chiến thuật xếp đội hình **2 hàng (Tiền tuyến / Hậu tuyến)**, sử dụng mưu kế, đặt bẫy phản ứng và trang bị vũ khí trấn phái cho danh tướng.

Trò chơi hoạt động hoàn toàn **ngoại tuyến (offline)**, không yêu cầu máy chủ hay tài khoản, và có kiến trúc tách biệt hoàn toàn tầng nghiệp vụ (`TamQuoc.Core`) khỏi `UnityEngine` để phục vụ kiểm thử tự động và minh họa rõ các nguyên lý Lập trình Hướng đối tượng.

---

## Tính năng nổi bật

- **177 thẻ bài (636 bản trong kho chung):**
  - **106 danh tướng** thuộc 4 phe *Thục, Ngụy, Ngô, Quần Hùng* (tích hợp **95 chân dung PNG** vẽ theo phong cách thủy mặc; các thẻ còn lại có minh họa thủ tục theo phe).
  - **15 quân Lính** (`U001`–`U015`), **28 mưu kế**, **24 bẫy phản ứng** và **4 vũ khí riêng** bậc Huyền thoại (*Thanh Long Yển Nguyệt Đao* cho Quan Vũ, *Ỷ Thiên Kiếm* cho Tào Tháo, *Hỏa Vũ Phiến* cho Chu Du, *Phương Thiên Họa Kích* cho Lữ Bố).
- **Chiến dịch 15 ải & 3 Boss lớn:** Vượt qua 3 chiến trường kinh điển **Hổ Lao Quan → Quan Độ → Xích Bích**, đối đầu 3 Boss (**Lữ Bố, Tào Tháo, Chu Du**) có kỹ năng chỉ huy và cơ chế Cuồng nộ.
- **3 cấp độ AI tách biệt chiến thuật:** *Dễ* (chọn theo trọng số), *Thường* (đánh giá 1 bước), *Khó* (tìm chuỗi tối đa 3 bước trong ngân sách nút/thời gian). AI chỉ nhận bản quan sát (`AIObservation`) đã che toàn bộ thông tin bí mật của người chơi.
- **Cơ chế chiến đấu giàu tương tác:** Đột kích, Hộ vệ, Hút máu, Trị liệu theo Công, Khiên, Câm lặng, Thanh tẩy, Đóng băng, Độc, Thiêu đốt, Bẫy phản ứng theo cửa sổ sự kiện, Mưu kế úp/lật, Trinh Sát và sát thương Mệt mỏi khi cạn kho.
- **Lưu trữ hồ sơ an toàn:** Tự động lưu tiến độ tách riêng theo từng độ khó dưới dạng JSON nguyên tử (file tạm + bản sao lưu `.bak`), tự phục hồi nếu file chính lỗi và không ghi đè dữ liệu hỏng.

---

## Luật chơi & Cơ chế cốt lõi

### 1. Luồng một vòng đấu
Mỗi vòng diễn ra theo 4 giai đoạn: **Chuẩn bị → Kỹ năng Mở màn → Giao chiến luân phiên theo ô → Kết thúc vòng**.
- **Đội hình 5 ô cố định:** 2 ô **Tiền tuyến** và 3 ô **Hậu tuyến** (hậu tuyến không tự dồn lên khi tiền tuyến tử trận). Đòn đánh thường ưu tiên tiền tuyến và quân có **Hộ vệ** trong hàng bị đánh; dọn sạch cả hai hàng mới tấn công được Thành địch.
- **Thứ tự đi trước:** Chọn ngẫu nhiên 50/50 ở đầu trận và đảo đều đúng 1 lần sau mỗi vòng.
- **Quân lương:** Đầu trận có 3 lương; từ vòng 2 cộng dồn đầu pha Chuẩn bị (vòng 2–3: `+2`, vòng 4–6: `+4`, vòng 7–9: `+6`, từ vòng 10: `+8`, tối đa **20**).

### 2. Kho chung & Cửa hàng 5 ô
- Mỗi bậc có số bản cố định trong kho chung: **Lính (5)**, **Thường (4)**, **Hiếm (4)**, **Sử thi (3)**, **Huyền thoại (2)**.
- Mua bài chỉ tốn quân lương theo giá in trên thẻ; đặt quân, dùng mưu kế, đặt/lật bẫy và gắn vũ khí đều **miễn phí**.
- Có thể **Mua bài** hoặc **Roll** (tốn **1 lương**) ở mọi pha; bài mua sau khi bấm *Sẵn sàng* hoặc trong *Giao chiến* mang nhãn **Dùng từ vòng sau**. Khóa dãy giữ trong vòng hiện tại và tự mở khóa, làm mới miễn phí ở đầu vòng kế tiếp.
- Quân tử trận trả đúng lá gốc về lại kho chung (sau khi xử lý kỹ năng/bẫy cứu quân).

<details>
<summary><b>Xem bảng tỷ lệ xuất hiện theo bậc của Cửa hàng (Vòng 1–10+)</b></summary>

| Vòng | Lính | Thường | Hiếm | Sử thi | Huyền thoại | Ghi chú mở bậc |
| :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **1** | 100% | 0% | 0% | 0% | 0% | Chỉ phát Lính |
| **2** | 90% | 10% | 0% | 0% | 0% | Chỉ phát Lính tại cửa hàng |
| **3** | 75% | 25% | 0% | 0% | 0% | Mở bậc **Thường** & ô đặc biệt (40%) |
| **4** | 55% | 30% | 15% | 0% | 0% | Mở bậc **Hiếm** |
| **5** | 45% | 33% | 20% | 2% | 0% | Mở bậc **Sử thi** |
| **6** | 30% | 40% | 25% | 5% | 0% | — |
| **7** | 16% | 30% | 43% | 10% | 1% | Mở bậc **Huyền thoại** |
| **8** | 15% | 20% | 32% | 30% | 3% | — |
| **9** | 10% | 17% | 25% | 33% | 15% | — |
| **10+** | 5% | 10% | 20% | 40% | 25% | Ô đặc biệt có 20% ra **Vũ khí riêng** (8% cả dãy) |

</details>

### 3. Điều khiển nhanh

| Thao tác | Cách thực hiện |
| :--- | :--- |
| **Mua / Roll / Khóa** | Chọn lá trên dãy 5 ô để mua; bấm **Roll** (1 lương) để làm mới; bấm **Khóa** giữ dãy trong vòng hiện tại. |
| **Đặt / Đổi vị trí quân** | Chọn lá trên tay → **Chơi bài** → chọn ô Tiền tuyến/Hậu tuyến; kéo thả để đổi vị trí trong pha Chuẩn bị. |
| **Gắn vũ khí** | Chọn vũ khí trên tay → **Gắn vũ khí** → chọn đúng danh tướng sở hữu đang trên sân. |
| **Úp / Lật bài** | Chọn bẫy/mưu kế trên tay → **Úp bài**; chọn ô mưu kế úp từ lượt sau → **Lật mưu kế**. |
| **Giao chiến / Trị liệu** | Chọn quân mình → chọn mục tiêu sáng viền (hoặc Thành địch khi sân địch trống). |
| **Sẵn sàng / Hủy chọn** | Bấm **Sẵn sàng** để chốt đội hình; nhấn `Esc` để hủy thao tác đang chọn. |

---

## Kiến trúc & Áp dụng Lập trình Hướng đối tượng

Dự án tổ chức theo **kiến trúc 4 tầng**, tách riêng bằng các tệp Assembly Definition (`.asmdef`):

```text
Presentation (GameApp, BattleView, MenuViews, GameArt, GameTheme)
      │
      ▼
Application  (BattleController, CampaignController, ProfileService)
      │                                     ▲
      ▼                                     │ (implements interfaces)
Core / Domain (BattleService, GameRules, Cards, Commands, AI, Campaign)
      ▲                                     │
      └────────────── Infrastructure (CatalogLoader, JsonProfileRepository, RuntimeSettings)
```

### Các mẫu thiết kế (Design Patterns) & nguyên lý OOP chính

| Mẫu / Nguyên lý | Cài đặt thực tế trong mã nguồn | Vai trò |
| :--- | :--- | :--- |
| **Command** | `IGameCommand`, `GameCommand` → 12 lớp lệnh (`PlayCardCommand`, `AttackCommand`, `BuyCardCommand`, `RollShopCommand`, `MoveUnitCommand`, `EquipWeaponCommand`…) + `IBattleCommandReceiver` | Thống nhất đường thực thi cho cả người chơi và AI qua `BattleService.Execute()` và `GameRules.Validate()`. |
| **Strategy** | `IAIStrategy` → `EasyAI`, `NormalAI`, `HardAI` + `AIController` | Hoán đổi thuật toán AI theo độ khó mà không sửa luồng điều khiển trận đấu. |
| **Observer** | `BattleService.EventRaised` (`BattleEvent`) → `BattleController` (`EventReceived`, `Dispose`) | Tách phát sinh sự kiện chiến đấu khỏi việc ghi nhật ký và hiệu ứng hiển thị. |
| **Repository** | `IProfileRepository` → `JsonProfileRepository`; `IProfileSerializer` → `UnityProfileSerializer` | Tách logic hồ sơ khỏi hệ thống file và Unity `JsonUtility`, hỗ trợ test độc lập trên .NET. |
| **Kế thừa & Đa hình** | `CardDefinition` → `UnitDefinition`, `TacticDefinition`, `TrapDefinition`, `WeaponDefinition`; `CardEffect` → `DamageEffect`, `HealEffect` | Ghi đè `Validate()` và `Resolve()` an toàn theo nguyên lý thay thế Liskov. |

---

## Cấu trúc thư mục

```text
Assets/
├── Editor/               # Menu mở nhanh scene & script build Windows x64
├── Scenes/               # Main.unity (tự khởi tạo UI qua RuntimeInitializeOnLoadMethod)
├── Scripts/
│   ├── Core/             # Tầng Domain thuần C# (luật chơi, mô hình, Command, Effect, AI, Campaign)
│   ├── Application/      # Điều phối trận đấu, chiến dịch và hồ sơ người chơi
│   ├── Infrastructure/   # Nạp JSON catalog, lưu hồ sơ nguyên tử, cấu hình runtime
│   └── Presentation/     # Giao diện tiếng Việt, bàn đấu, bộ sưu tập và đồ họa
├── StreamingAssets/      # Dữ liệu JSON (cards, decks, balance, settings), ảnh nền & 95 chân dung
└── Tests/EditMode/       # Bộ kiểm thử hồi quy NUnit cho Unity Test Runner
tests/                    # Bộ runner .NET 8 kiểm thử domain, lưu file thực và tích hợp 15 ải
tools/                    # Script PowerShell build/test và công cụ DebugMenu cục bộ
docs/                     # Tài liệu kiến trúc UML, kịch bản demo và kết quả kiểm thử
```

---

## Cài đặt & Chạy dự án

### Yêu cầu môi trường
- **Chơi bản phát hành:** Windows 10/11 (64-bit), không cần cài Unity hay .NET.
- **Mở mã nguồn / Build:** [Unity Hub](https://unity.com/download) + **Unity Editor `2022.3 LTS`** (khuyến nghị `2022.3.62f1`) kèm module **Windows Build Support (Mono)**.
- **Chạy kiểm thử độc lập (tùy chọn):** .NET SDK 8 trở lên.

### 1. Mở và chạy trong Unity Editor
1. Clone repository về máy:
   ```bash
   git clone https://github.com/Vuongkim01/OOP_Nhom61.git
   ```
2. Mở **Unity Hub** → chọn **Add → Add project from disk** và trỏ tới thư mục vừa clone.
3. Mở dự án bằng **Unity 2022.3 LTS**, chờ Unity khôi phục gói `Test Framework` và biên dịch C#.
4. Mở `Assets/Scenes/Main.unity` (hoặc trên thanh menu chọn **Tam Quốc → Mở scene chính**) rồi bấm **Play**.

### 2. Build bản chạy Windows x64
- **Trong Unity Editor:** Chọn menu **Tam Quốc → Build Windows x64**. Kết quả xuất tại `Builds/Windows/TamQuoc.exe`.
- **Hoặc qua PowerShell:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File tools/Build-Windows.ps1
  ```
  Script sẽ chạy Unity batch mode, lưu log tại `Logs/build-windows.log` và đóng gói thành `Builds/TamQuoc-Windows-x64.zip`.

*(Khi chia sẻ bản build sang máy khác, cần gửi toàn bộ thư mục `Builds/Windows` hoặc file zip đi kèm.)*

---

## Kiểm thử

- **Unity EditMode Test Runner:** Trong Unity mở **Window → General → Test Runner → EditMode → Run All** (đã xác nhận **127/127 passed** trên Unity `2022.3.62f1`).
- **Bộ kiểm thử .NET 8 (Domain + File Repository + Mô phỏng 15 ải):**
  ```powershell
  dotnet run --project tests/TamQuoc.Checks.csproj --configuration Release
  ```
  Kết quả chi tiết được ghi tại [docs/TEST-RESULTS.md](docs/TEST-RESULTS.md) (**138/138 passed**).

---

## Tài liệu chi tiết

- [Kiến trúc hệ thống, UML Class/Sequence & Use Cases](docs/ARCHITECTURE.md)
- [Kịch bản demo & hướng dẫn kiểm tra](docs/DEMO.md)
- [Kết quả kiểm thử tự động](docs/TEST-RESULTS.md)
- [Trạng thái triển khai & cân bằng chỉ số](docs/IMPLEMENTATION-STATUS.md)

---

## Nhóm thực hiện — Nhóm 61

| Thành viên | Tài khoản GitHub | Phân hệ phụ trách | Nhánh chính |
| :--- | :--- | :--- | :--- |
| **Kim Duy Vương** | `@Vuongkim01` | Phân hệ Trận đấu, Luật chơi, Command/Strategy/Observer, AI, BattleView & Build/Tools | `feature/phan-he-tran-dau` |
| **Hoàng Quốc Việt** | `@HoangViet567` | Phân hệ Dữ liệu Thẻ bài, Chiến dịch 15 ải, Lưu trữ Hồ sơ (Repository), Menu/Đồ họa & Kiểm thử tích hợp | `feature/phan-he-chien-dich-ho-so` |
