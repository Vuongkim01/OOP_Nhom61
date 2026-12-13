# Tam Quốc Thẻ Bài — C# + Unity

Dự án game chiến thuật thẻ bài PvE theo **Tam_Quoc_Thiet_Ke_va_Phan_Cong_v3.docx**, dùng Unity **2022.3 LTS** và C# 8. Bản nguồn cấu hình cho **2022.3.62f1**, Windows x64. Không cần máy chủ, tài khoản hay asset trả phí.

## Mở và chơi

1. Trong Unity Hub, cài **Unity Editor 2022.3 LTS** cùng **Windows Build Support (Mono)**.
2. Chọn **Add / Add project from disk**, trỏ đến thư mục chứa README này (`tamquoc`).
3. Chờ Unity nhập mã và khôi phục package Test Framework. Lần đầu cần mạng để tải package.
4. Mở `Assets/Scenes/Main.unity`, hoặc menu **Tam Quốc → Mở scene chính**.
5. Bấm **Play**. Bootstrap tự tạo giao diện; scene không cần kéo thả reference.
6. Vào **Chiến dịch**, chọn **Dễ / Thường / Khó**, chọn ải đầu và **Vào trận**.

Dự án có bản phát hành sạch Windows x64 được full build bằng Unity 2022.3.62f1 tại `Builds/Windows/TamQuoc.exe` (đóng gói sẵn tại `Builds/TamQuoc-Windows-x64.zip`). Xem [kết quả kiểm thử](docs/TEST-RESULTS.md) và [trạng thái triển khai thực tế](docs/IMPLEMENTATION-STATUS.md).

## Nội dung đã có trong mã

Menu debug Windows độc lập nằm tại `Builds/DebugMenu/TamQuoc.DebugMenu.exe`. Bản phát hành sạch `Builds/Windows/TamQuoc.exe` mặc định **không** kèm cầu nối debug; nếu cần dùng menu debug ngoài Unity Editor, chạy `tools/Update-WindowsCode.ps1 -LocalTools -Apply` (xem [hướng dẫn debug](docs/DEBUG-MENU.md) và [cách cập nhật mã bản Windows](docs/PLAYER-CODE-UPDATE.md)).

- Bộ sưu tập cho phép tìm và lọc **177 thẻ**, gồm 106 danh tướng, 15 quân thường, 28 mưu kế, 24 bẫy và 4 vũ khí riêng.
- Mỗi trận dùng chung 636 bản từ 177 mã. Vào ải trực tiếp, mua lá từ dãy 5 ô riêng rồi chọn lá từ tay để chơi.
- Vòng, giai đoạn, quân lương và số bản còn trong kho chung hiển thị trong trận. Người chơi và AI dùng cùng quy tắc cấp lương, phát dãy, mua, Roll và khóa.
- Mỗi vòng đi qua Chuẩn bị → Kỹ năng mở màn → Giao chiến luân phiên theo ô → Kết thúc vòng. Hai bên xếp 2 ô tiền tuyến và 3 ô hậu tuyến, rồi Sẵn sàng để chốt đội hình; mỗi quân tối đa một hành động/vòng, đánh thường chỉ gây sát thương mục tiêu. Đánh thường ưu tiên tiền tuyến và Hộ vệ trong hàng bị đánh; dọn hết cả hai hàng mới đánh thành. Hậu tuyến không tự dồn lên. Có Đột kích, Hộ vệ, Hút máu, Trị liệu bằng Công, Khiên, Câm lặng, Thanh tẩy, Độc và Thiêu đốt.
- Bài rút bởi kỹ năng trong mở màn/giao chiến vào tay ngay, tối đa 8 lá, có nhãn **Dùng từ vòng sau** và mở khóa đầu Chuẩn bị kế tiếp. Vào sân chỉ chạy cho lần đặt mới; `combat_start` chạy mỗi vòng, `after_attack` chạy sau đòn chủ động.
- Bẫy theo cửa sổ phản ứng, tối đa một bẫy/lệnh; mưu kế chơi thẳng hoặc úp rồi lật, thu hồi một quân/lượt.
- **15 ải** qua Hổ Lao Quan, Quan Độ, Xích Bích; Boss Lữ Bố, Tào Tháo, Chu Du có kỹ năng chỉ huy và cuồng nộ một lần.
- AI Dễ có trọng số; Thường chấm một hành động; Khó tìm chuỗi tối đa ba bước với ngân sách nút/thời gian. AI chỉ nhận observation đã che thông tin riêng của đối thủ.
- Lưu JSON, thay tệp qua file tạm, bản dự phòng và phục hồi khi file chính lỗi. Tiến độ từng độ khó tách riêng; không cộng thắng khi rời trận.
- Giao diện tiếng Việt, âm thanh thao tác, điều chỉnh âm thanh/toàn màn hình. Thẻ tự nạp chân dung riêng theo mã tướng (hiện đã có sẵn **95 chân dung PNG** trong `Assets/StreamingAssets/Portraits`). Tướng/thẻ chưa có ảnh dùng minh họa thủ tục mặc định theo phe.

## Kho chung, dãy mua và quân lương

Thứ tự bậc là Lính, Thường, Hiếm, Sử thi và Huyền thoại, với lần lượt 5, 4, 4, 3 và 2 bản mỗi mã. Bậc Lính gồm 15 quân vô danh `U001`–`U015`. Các lá Lính có viền trắng và chỉ có giá mua, Công, Máu. Mỗi vòng có một pha Chuẩn bị chung cho hai bên, sau đó mở màn, giao chiến theo từng quân và kết thúc vòng. Hai bên bắt đầu với 3 quân lương. Từ vòng 2, quân lương đầu Chuẩn bị cộng vào số còn dư một lần cho mỗi bên, tối đa 20.

Quân lương giữ luật hiện tại: vòng 1 có sẵn 3, vòng 2–3 cộng 2, vòng 4–6 cộng 4, vòng 7–9 cộng 6 và từ vòng 10 cộng 8.

Bên đi trước được chọn 50/50 đầu trận và đảo đúng một lần mỗi vòng. Pha Chuẩn bị bắt đầu theo cùng bên đi trước của mở màn/giao chiến: vòng máy trước thì máy chuẩn bị và Sẵn sàng trước khi đến người chơi; vòng người chơi trước thì máy chờ người chơi Sẵn sàng.

Tỷ lệ cửa hàng theo từng vòng, dùng hàng 10 cho các vòng sau đó:

| Vòng | Lính | Thường | Hiếm | Sử thi | Huyền thoại |
| --- | --- | --- | --- | --- | --- |
| 1 | 100% | 0% | 0% | 0% | 0% |
| 2 | 90% | 10% | 0% | 0% | 0% |
| 3 | 75% | 25% | 0% | 0% | 0% |
| 4 | 55% | 30% | 15% | 0% | 0% |
| 5 | 45% | 33% | 20% | 2% | 0% |
| 6 | 30% | 40% | 25% | 5% | 0% |
| 7 | 16% | 30% | 43% | 10% | 1% |
| 8 | 15% | 20% | 32% | 30% | 3% |
| 9 | 10% | 17% | 25% | 33% | 15% |
| 10+ | 5% | 10% | 20% | 40% | 25% |

**Vòng 1–2 chỉ phát Lính**, không chọn ô mưu kế/bẫy; thiếu Lính để trống. Thường mở vòng 3, Hiếm vòng 4, Sử thi vòng 5 và Huyền thoại vòng 7. Bảng mới chỉ đổi cửa hàng; trọng số rút bài bằng hiệu ứng giữ nguyên.

Hai bên bắt đầu với tay trống và dãy riêng được phát theo tỷ lệ vòng 1. Khi sang vòng, tất cả lá chưa mua của cả hai dãy đang mở được trả trước khi phát lại. Lá vừa trả có thể được phát lại. Hai dãy mở nhận lá luân phiên theo từng ô và đổi bên phát trước mỗi vòng. Khóa dãy chỉ giữ trong vòng hiện tại. Sang vòng mới, cả hai bên tự bỏ khóa và làm mới miễn phí, bao gồm lấp lại ô đã mua.

Có thể mua bài và Roll bất cứ lúc nào trong trận, kể cả đang chờ máy, đã Sẵn sàng hoặc đang Giao chiến. Bài mua sau khi chốt đội hình hoặc trong Giao chiến có nhãn Dùng từ vòng sau; chỉ đưa quân lên sân/gắn vũ khí/chơi bài trong Chuẩn bị chưa Sẵn sàng. Mỗi lần **Roll** trả 1 quân lương, bỏ khóa dãy của mình, trả lá chưa mua về kho và phát lại theo tỷ lệ bậc của vòng hiện tại. Lá vừa trả có thể xuất hiện lại. Dãy đối phương giữ nguyên. Có thể Roll nhiều lần nếu đủ lương. Khi thiếu lương, dãy, lương và khóa giữ nguyên.

Từ vòng 3, mỗi lần phát mới chọn cấu hình một lần cho cả dãy. Xác suất là 60% toàn quân và 40% dành ngẫu nhiên một trong năm ô cho thẻ đặc biệt. Từ vòng 10, nếu kho còn vũ khí, ô đặc biệt có 20% phát vũ khí (8% trên cả dãy). Nếu không ra vũ khí thì chọn mưu kế/bẫy theo tỷ lệ hiện tại; hết nhóm này thì thử quân. Ô quân dùng bảng trên cho cả danh tướng và quân vô danh. Ô mưu kế hoặc bẫy bỏ trọng số Lính và chuẩn hóa các bậc còn lại. Mỗi ô chỉ xét bậc đã mở có trọng số dương và còn lá đúng nhóm. Sau khi chọn bậc, game chọn đều từng bản trong bậc đó. Ở vòng 3, mưu kế hoặc bẫy được phát luôn thuộc bậc Thường. Nếu ô mưu kế hoặc bẫy hết lá hợp lệ, game thử phát quân thuộc bậc đã mở. Ô không có lá hợp lệ để trống. Quy tắc áp dụng cả khi phát đầu vòng và khi Roll.

Trong lượt mình, mua lá trừ quân lương theo giá in trên thẻ, chuyển lá vào tay tối đa 8 lá và để trống ô đã mua. Chơi quân, dùng mưu kế, đặt bẫy và lật mưu kế đã sở hữu đều miễn phí. Lá vào tay, lên sân, được úp hoặc vào chồng bỏ nằm ngoài kho chung. Khi quân tử trận, kỹ năng và bẫy cứu quân giải quyết trước; lá gốc còn lại trở về kho chung, có thể xuất hiện lại ở cửa hàng hoặc được rút bằng kỹ năng. Quân triệu hồi không có lá gốc biến mất. Lá đã bán tiếp tục nằm ở chồng bỏ. Lá được rút lại từ kho là miễn phí; lá mua lại ghi nhận giá mua mới.

Các hiệu ứng ghi “rút bài” lấy miễn phí từ những bản thuộc bậc đã mở và chưa giữ cho dãy mua, theo trọng số của vòng hiện tại. Rút bằng hiệu ứng khi tay đầy đưa lá vào chồng bỏ. Nếu kho chỉ còn các bậc chưa mở, hiệu ứng rút dừng. Khi kho thực sự trống, rút hụt gây 1, 2, 3… sát thương mệt mỏi theo từng bên. Trinh Sát xem trước tối đa ba lá có thể rút bằng hiệu ứng trong vòng hiện tại nếu kho chung giữ nguyên. Dãy mua thay cho chia bài mở đầu, đổi bài và rút tự động.

Vũ khí giá 5 lương/món, bậc Huyền thoại với 2 bản/mã trong kho chung: W001 cho Quan Vũ (H005), W002 cho Tào Tháo (H029), W003 cho Chu Du (H053), W004 cho Lữ Bố (H077). Gắn miễn phí bằng nút **Gắn vũ khí** trong Chuẩn bị lên đúng tướng trên sân; một món mỗi tướng. Vũ khí theo quân xuống hàng chờ và vào chồng bỏ khi quân bán hoặc tử trận. Mỗi bên tối đa một tướng cùng CharacterId trên sân; hai bên có thể dùng cùng tướng.

## Điều khiển

| Thao tác | Cách dùng |
| --- | --- |
| Mua bài | Trong lượt mình, mua lá từ dãy 5 ô theo quân lương và chỗ trống trên tay. |
| Khóa dãy | Chỉ giữ trong vòng hiện tại. Sang vòng mới tự bỏ khóa và làm mới miễn phí cả dãy. |
| Roll | Trong lượt mình, trả 1 lương để bỏ khóa và phát lại dãy của mình theo tỷ lệ vòng hiện tại. |
| Chơi quân/mưu kế | Bấm lá trên tay → **Chơi bài** → chọn mục tiêu sáng viền nếu có. |
| Đánh/chữa | Bấm quân mình → chọn quân địch. Khi sân địch đã hết quân, có thể chọn thành địch. Tướng trị liệu chọn đồng minh khác bị thương. |
| Úp bài | Chọn bẫy/mưu kế trên tay → **Úp bài**. |
| Lật mưu kế | Bấm ô mưu kế của mình → **Lật mưu kế**, từ lượt mình tiếp theo. |
| Thu hồi | Chọn quân mình → **Thu hồi quân**, tối đa một lần/lượt. |
| Trinh Sát | Xem trước tối đa ba lá có thể rút bằng hiệu ứng trong vòng hiện tại nếu kho giữ nguyên. Đóng bảng xem để tiếp tục. |
| Hủy chọn | `Esc`. |
| Sẵn sàng | Nút ở góc dưới bên phải chốt đội hình; cả hai bên xác nhận mới mở màn. |

## Thêm chân dung tướng

1. Mở `Assets/StreamingAssets/cards.json`, tìm tướng theo `name` rồi lấy giá trị `characterId`.
2. Đặt ảnh PNG ngang, ưu tiên tỷ lệ 3:2 và để gương mặt gần giữa khung. Lưu vào `Assets/StreamingAssets/Portraits` với tên `<characterId>.png`, ví dụ `H029.png` cho Tào Tháo.
3. Dừng rồi bấm Play lại trong Unity. Với bản Windows có hỗ trợ chân dung, đặt ảnh vào `TamQuoc_Data/StreamingAssets/Portraits` cạnh tệp thực thi, sau đó mở lại game. Để ảnh có trong các lần build sau, lưu thêm bản gốc vào thư mục nguồn ở bước 2.

Dự án hiện đã tích hợp **95 chân dung PNG** trong `Assets/StreamingAssets/Portraits` (gồm cả ba chân dung mẫu đầu tiên là `H001.png` Triệu Vân, `H005.png` Quan Vũ và `H053.png` Chu Du). Các thẻ có cùng `characterId` tự dùng chung ảnh.

Ảnh mẫu được tạo bằng ImageGen. Để tạo thêm ảnh cùng phong cách, dùng prompt chung dưới đây rồi nối thêm dòng mô tả tướng.

> Create an original Three Kingdoms general illustration for a Vietnamese strategy card game. Wide landscape 3:2, chest-up centered portrait. Put head, shoulders and identifying details safely in the middle 65% so the image works cropped to 16:9. Stylized hand-painted ink and gouache, clean legible shapes at thumbnail size, high contrast warm light on the face, dark muted teal mountain mist behind. Frame is entirely illustration, with no borders, text, symbols used as lettering, logos or watermarks.

- Triệu Vân (Zhao Yun), youthful and composed, silver lamellar armor with pale jade accents and white cape, distinctive silver helmet, spear held behind his shoulder.
- Quan Vũ (Guan Yu), dignified mature commander with long flowing black beard and warm red-toned face, green robes over gold-trimmed lamellar armor, crescent guandao rising behind shoulder.
- Chu Du (Zhou Yu), elegant young Wu commander with a composed strategic gaze, burgundy robe and bronze lamellar armor, styled dark hair and subtle red river-war banners in the background.

## Build Windows

Trong Unity chọn **Tam Quốc → Build Windows x64**. Kết quả là `Builds/Windows/TamQuoc.exe` và các thư mục dữ liệu đi kèm. Khi gửi máy khác, gửi **toàn bộ thư mục Windows**, không gửi riêng `.exe`.

Hoặc dùng PowerShell từ thư mục dự án:

```powershell
powershell -ExecutionPolicy Bypass -File tools/Build-Windows.ps1 -UnityEditor "C:\Program Files\Unity\Hub\Editor\2022.3.62f1\Editor\Unity.exe"
```

Script chạy Unity batch mode, lưu log tại `Logs/build-windows.log` và chỉ tạo `Builds/TamQuoc-Windows-x64.zip` sau khi build thành công. Cần Editor đã được cấp phép và module build phù hợp. Cơ chế `-batchmode`/`-executeMethod` dựa trên [tài liệu Unity](https://docs.unity.cn/2022.3/Documentation/Manual/EditorCommandLineArguments.html).

## Kiểm thử

Máy có .NET SDK 8 trở lên:

```powershell
dotnet run --project tests/TamQuoc.Checks.csproj --configuration Release
```

Runner dùng thư viện chuẩn .NET, trả mã lỗi khác 0 nếu có ca thất bại và ghi `docs/TEST-RESULTS.md`. Bộ test kiểm tra kho chung, mua, Roll, khóa dãy, cấu hình dãy, trọng số theo bậc, chuyển vòng, giới hạn quân lương, ba AI, che thông tin, chiến dịch, file lưu lỗi và mô phỏng cả 15 ải với tài nguyên hợp lệ.

Trong Unity: **Window → General → Test Runner → EditMode → Run All** để chạy lại các nhóm domain dùng chung. Phần test ghi file dùng serializer .NET trong runner ngoài Unity; cần kiểm chứng adapter `JsonUtility` qua checklist Play Mode.

## Dữ liệu và hồ sơ

- `Assets/StreamingAssets/cards.json` là dữ liệu thẻ nạp khi mở game. Nếu thiếu mã, cảnh báo ghi số lượng và các mã còn thiếu trước khi dùng catalog C# dự phòng. Catalog gồm 173 mã từ thiết kế gốc và 4 vũ khí W001–W004. Khi mở catalog cũ, mã `U001`–`U015` còn ghi `Common` sẽ được đọc thành `Soldier`.
- `Assets/StreamingAssets/decks.json` lưu năm bộ mẫu của thiết kế cũ để đối chiếu.
- `Assets/StreamingAssets/game-settings.json`: độ trễ hành động AI, giới hạn hành động/lượt và âm lượng. Giá trị được giới hạn trong phạm vi an toàn.
- `Assets/StreamingAssets/game-balance.json` ghi số bản mỗi mã, kích thước và tỷ lệ cấu hình dãy, phí Roll, giới hạn lương/tay và trọng số theo vòng. Game áp dụng luật trong `GameRules` và `BattleService`. Thông số từng thẻ lấy từ catalog.
- `docs/design-source.txt`: nội dung chữ trích từ tài liệu v3 để đối chiếu, không phải báo cáo hoàn thành.

Hồ sơ đặt tại `Application.persistentDataPath/profile.json`; Windows thường là:

```text
%USERPROFILE%\AppData\LocalLow\TamQuocTeam\Tam Quoc The Bai\profile.json
```

Nếu file chính hỏng, game thử `profile.json.bak`. Nếu cả hai không hợp lệ/khác schema, game giữ nguyên chúng, chặn ghi đè và cho chơi với dữ liệu mặc định trong phiên đó. Để bắt đầu lại, thoát game, **sao lưu** rồi đổi tên cả hai tệp trước khi mở lại. Hồ sơ lưu tùy chọn, tiến độ ải đã thắng và chuyển tiếp dữ liệu bộ bài cũ nếu có. Kho bài được tạo lại ở mỗi trận.

## Tổ chức mã

```text
Assets/Scripts/Core/            Luật, trạng thái, command, hiệu ứng, AI, catalog, campaign
Assets/Scripts/Application/     Điều phối trận/chiến dịch/hồ sơ qua cổng repository
Assets/Scripts/Infrastructure/  JSON catalog, hồ sơ, cấu hình
Assets/Scripts/Presentation/    Menu, bản đồ, bộ sưu tập, giao diện trận và minh họa
Assets/Editor/                 Chuẩn bị project và build Windows
Assets/Tests/EditMode/          Bộ kiểm thử domain dùng chung
tests/                         Runner .NET và kiểm thử repository/tích hợp
docs/                          Kiến trúc, minh chứng test, trạng thái thực tế
```

Xem [kiến trúc, UML và luồng use case](docs/ARCHITECTURE.md), [kịch bản demo](docs/DEMO.md). Chưa triển khai duyên phận, trang bị hoặc PvP; tài liệu gốc cũng tách các phần này khỏi lõi bắt buộc. Không tạo lịch sử Git/commit hoặc minh chứng chạy máy khác giả.
