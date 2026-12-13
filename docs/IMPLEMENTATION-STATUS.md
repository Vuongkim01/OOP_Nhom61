# Trạng thái triển khai

Đối chiếu tài liệu thiết kế v3 người dùng cung cấp. Không có file `Checklist_BTL_LTHDT_v2.pdf` trong đầu vào phiên này; các mục checklist chỉ được tham chiếu qua bản DOCX, chưa kiểm chứng PDF gốc. Các mục phân công/tiến độ trong DOCX là kế hoạch, không được xem là minh chứng đã thực hiện.

## Minh chứng hiện có

| Hạng mục | Trạng thái và giới hạn |
| --- | --- |
| C# domain/application | Đã biên dịch với C# 8 và chạy runner .NET 8. |
| Kiểm thử chính | Số ca đạt, chi tiết và thời điểm chạy nằm trong `TEST-RESULTS.md`. |
| Dữ liệu thẻ | JSON và catalog tích hợp khớp 177 mã theo danh sách thiết kế, gồm 106 tướng, 15 Lính, 28 mưu kế, 24 bẫy và 4 vũ khí. |
| Kho bài | Trận mở trực tiếp từ bản đồ, tạo kho chung 636 bản theo năm bậc và phát dãy riêng 5 ô mỗi bên. Hồ sơ chuyển tiếp trường bộ bài cũ nếu có. |
| Tương tác chiến đấu | Test dùng chung cho kho và dãy mua, khóa, Roll, cấu hình dãy, trọng số theo bậc, chuyển giai đoạn, quân lương, giao chiến, hồi máu, trạng thái, bài úp, mệt mỏi, thu hồi và phản mưu kế. |
| AI và bí mật | Ba strategy; sanitized simulation; kiểm thử hidden invariance, combo qua bước Sẵn sàng và ngân sách. |
| Campaign | 15 ải; ba Boss; chỉ thắng mở ải theo độ khó; mô phỏng cả 15 trận kết thúc và giữ bất biến tài nguyên. |
| Save repository | Kiểm thử file thực: round-trip, đường dẫn Unicode, backup, JSON lỗi, schema lỗi, không ghi đè hồ sơ hỏng. Adapter `JsonUtility` cần chạy trong Unity. |
| Compiler UI/Editor | Kiểm tra toàn bộ C# với Unity API stubs cục bộ ngoài Assets: đây **không phải** biên dịch bằng Unity, không xác nhận API native/runtime. Xem `tools/CompileCheck/README.md`. |
| JSON catalog adapter | `tools/CompileCheck` kiểm tra dữ liệu và tương thích catalog cũ qua JSON surrogate. |
| Unity project | Có scene, asmdef, .meta, package manifest, bootstrap và menu/script build. |
| Unity EditMode | **Đã chạy thành công** trực tiếp trong Unity Editor `2022.3.62f1` (13/12/2026): **127/127 passed, 0 failed**, Console 0 lỗi/0 cảnh báo. |
| Unity Play Mode | Đã chạy trực tiếp trong Unity Editor `2022.3.62f1` (13/12/2026): xác minh menu, tỷ lệ `16:10` sắc nét, font tiếng Việt, hiển thị thẻ và chân dung; đã phát hiện và bổ sung `AudioListener` vào `GameApp.cs` để khắc phục cảnh báo thiếu `AudioListener` và phát âm thanh bấm nút. |
| Windows `.exe` | **Đã full build sạch** trực tiếp từ Unity Editor `2022.3.62f1` (13/12/2026, không bật `TAMQUOC_LOCAL_TOOLS`) ra `Builds/Windows/TamQuoc.exe` (đủ 4 DLL mới, 4 file JSON, 2 ảnh nền, 95 chân dung PNG) và đóng gói sạch tại `Builds/TamQuoc-Windows-x64.zip`. |
| Máy khác | **Chưa kiểm thử**. Cần giải nén `Builds/TamQuoc-Windows-x64.zip` và chạy thử trên một máy Windows khác để hoàn thành T20 theo tài liệu. |
| UML và use case | Có tài liệu khớp tên lớp/hàm thực tế, bốn sơ đồ tuần tự, chín use case và kịch bản demo. |
| Git/phân công hai người | Chưa có lịch sử commit cá nhân; không tạo commit giả để đạt số lượng. Chưa gán tên cho A/B. |
| Cân bằng | Áp dụng kho chung, phát dãy theo bảng 10 vòng, vòng sau 10 dùng hàng 10; vòng 1–2 chỉ Lính, Roll giá 1 lương, mua bằng lương cộng dồn tới 20 và rút miễn phí từ kho qua hiệu ứng. Tỷ lệ cấu hình dãy thử nghiệm là 60% toàn quân và 40% có một ô đặc biệt; từ vòng 10, 20% ô đặc biệt ra vũ khí nếu còn kho (8% toàn dãy). |
| Đồ họa | Đã có **95 chân dung PNG riêng** trong `Assets/StreamingAssets/Portraits/` cùng ảnh nền thành ven sông và mặt bàn đấu; các thẻ chưa có ảnh dùng minh họa thủ tục theo phe/loại thẻ. |
| Mở rộng | Có 4 vũ khí riêng cho Quan Vũ/Tào Tháo/Chu Du/Lữ Bố; chưa triển khai duyên phận/PvP, phù hợp phạm vi lõi của tài liệu. |

## Luồng vòng đấu cập nhật

Chuẩn bị cấp lương/làm mới dãy một lần cho cả hai bên; Sẵn sàng chốt 5 ô cố định: 2 tiền tuyến và 3 hậu tuyến. Chọn ô khi đặt quân; đổi chỗ hoặc chuyển vào ô trống trong Chuẩn bị. Hậu tuyến giữ nguyên vị trí khi tiền tuyến chết. `ValidateAttackTarget` dùng chung cho người chơi và AI: tiền tuyến trước, Hộ vệ theo hàng, hết cả hai hàng mới đánh thành. Không triển khai khả năng Đánh hậu tuyến theo yêu cầu mới nhất. Mở màn xử lý luân phiên theo ô, Vào sân chỉ chạy một lần đặt; sau đó hàng đợi hành động luân phiên bỏ qua quân chết/Đóng băng. Trị liệu dùng hành động chủ động, đòn thường không phản sát thương. Quân tử trận xử lý hiệu ứng rồi trả đúng lá gốc về kho chung; bẫy cứu về tay có ưu tiên, không tạo thêm bản. Quân triệu hồi không có lá gốc không vào kho. Quân sinh trong mở màn/giao chiến chờ vòng sau. Lệnh chuẩn bị bị chặn ở cả luật và giao diện trong giao chiến. Bài kỹ năng rút vào tay ngay, giữ giới hạn 8, mở khóa đầu Chuẩn bị kế tiếp. `EndTurnCommand` hiện là lệnh xác nhận Sẵn sàng; `MoveUnitCommand` đổi thứ tự quân trong Chuẩn bị.

## Trạng thái nghiệm thu trước khi nộp

1. [x] Cài Unity Editor `2022.3.62f1` và Windows Build Support (Mono); import project, Console 0 lỗi.
2. [x] Chạy nhóm EditMode trong Unity Test Runner: **127/127 passed, 0 failed**.
3. [x] Chạy Play Mode `Main.unity`, sửa bổ sung `AudioListener` trong `GameApp.cs`, kiểm tra giao diện `16:10`, font tiếng Việt có dấu và chân dung tướng.
4. [x] Full build Windows x64 sạch từ Unity Editor `2022.3.62f1` và đóng gói `Builds/TamQuoc-Windows-x64.zip`.
5. [ ] Giải nén `Builds/TamQuoc-Windows-x64.zip` chạy thử trên một máy Windows khác chưa cài Unity để hoàn tất mục T20 (và kiểm tra chuỗi thắng ải → lưu → mở lại).
6. [ ] Điền tên thành viên, phân công, lịch sử commit (nếu giảng viên yêu cầu) và hoàn thiện hồ sơ báo cáo nộp bài.

Các thay đổi cân bằng thẻ có thể thực hiện trong `StreamingAssets/cards.json`. `game-settings.json` được đọc thật. `game-balance.json` là bảng tham chiếu các giới hạn cứng; sửa nó không thay luật trong engine.

## Cân bằng giá mua, Công và Máu

Đã rà 121 thẻ quân từ catalog của bản Windows và điều chỉnh 94 lá. Thay đổi nằm ở ba trường giá mua, Công và Máu của thẻ quân. Kết quả được đồng bộ vào catalog tích hợp để game dùng cùng chỉ số khi đọc dữ liệu dự phòng.

| Bậc | Số lá rà | Số lá đổi | Phân bố giá sau cân bằng |
| --- | ---: | ---: | --- |
| Lính | 15 | 12 | 4 lá giá 1, 11 lá giá 2 |
| Thường | 35 | 35 | 13 lá giá 2, 22 lá giá 3 |
| Hiếm | 36 | 23 | 27 lá giá 3, 9 lá giá 4 |
| Sử thi | 19 | 15 | 14 lá giá 5, 5 lá giá 6 |
| Huyền thoại | 16 | 9 | 11 lá giá 7, 5 lá giá 8 |

- **Lính và Thường.** Lính giá 1 dùng 1/2, giá 2 dùng 1/3 hoặc 2/2. Kỵ Binh `U013` giảm từ giá 4 và 5/4 xuống giá 2 và 2/2. Danh tướng Thường có lựa chọn giá 2 với 2/3 và giá 3 với 3/3 hoặc 2/4.
- **Hiếm.** Hộ vệ như Mạnh Hoạch `H013` giá 4 với 2/5. Đột kích giá 3 dùng 2/3 và các lá gây 2 sát thương Vào sân như Hoàng Trung `H017` dùng 2/2. Đại Kiều `H063` và Hoa Đà `H093` giữ 2 Công để mỗi lần Trị liệu hồi 2, giảm Máu từ 4 xuống 3.
- **Sử thi.** Tính cả sức mạnh Vào sân, Đột kích, Khiên và Hút máu. Mã Siêu `H007` lên giá 6 với Đột kích và Khiên. Hứa Chử `H032` giá 6 giảm từ 4/8 xuống 3/7 vì đã có Hộ vệ và Khiên. Nhóm hỗ trợ như Giả Hủ `H081` và Nam Hoa `H083` giữ 2 Công để đổi lấy hiệu ứng diện rộng và thân 2/6.

### So sánh quân Huyền thoại với hai lá Hiếm

Mỗi cặp Hiếm dùng giá và chỉ số sau cân bằng. Mua hai lá cho hai thân và có thể chia qua hai lượt. Huyền thoại chiếm một ô và có thể dồn lợi thế vào cùng một lần Vào sân. Dải thử nghiệm dùng giá 7–8 để mỗi lá có một cặp Hiếm đồng giá. Hai lá Hiếm có tổng giá tối đa 8.

| Huyền thoại | Cũ → mới | Hai lá Hiếm đồng giá | Đánh đổi khi mua |
| --- | --- | --- | --- |
| Triệu Vân `H001` | 6 lương · 5/5 → 7 lương · 6/5 | Chúc Dung `H012` (3 lương · 2/3) + Mạnh Hoạch `H013` (4 lương · 2/5) | Triệu Vân gom Đột kích và 2 sát thương Vào sân vào một lượt, rồi có thể tự hồi nếu hạ quân. Chúc Dung và Mạnh Hoạch chia sức tấn công và Hộ vệ trên hai thân, linh hoạt hơn khi đối thủ có Khiên. |
| Gia Cát Lượng `H002` | 7 lương · 3/6 → 7 lương · 3/6 | Tào Nhân `H045` (3 lương · 2/3) + Mã Tắc `H010` (4 lương · 2/4) | Khiên diện rộng và Đóng băng quân Công cao nhất bảo vệ đội đang có mặt ngay một lượt. Tào Nhân và Mã Tắc cho hai thân cùng Câm lặng lâu dài, hữu ích hơn khi sân mình còn ít quân. |
| Lưu Bị `H004` | 7 lương · 3/6 → 7 lương · 3/6 | Hoa Đà `H093` (3 lương · 2/3) + Vu Cấm `H040` (4 lương · 2/5) | Hồi 3 cho toàn quân và thành rồi cấp Khiên là lượt cứu thế trận rõ ràng. Hoa Đà chữa nhiều lượt bên cạnh Hộ vệ Vu Cấm và hiệu quả hơn nếu đội chỉ bị thương nhẹ từng lượt. |
| Quan Vũ `H005` | 7 lương · 6/6 → 8 lương · 6/6 | Ngụy Diên `H016` (4 lương · 3/4) + Mã Tắc `H010` (4 lương · 2/4) | Khiên và 5 sát thương tức thì có thể loại quân Công cao trước giao chiến. Ngụy Diên và Mã Tắc có Hút máu cùng Câm lặng, chịu đòn trên hai thân và linh hoạt hơn trước mục tiêu đang có Khiên. |
| Tào Tháo `H029` | 7 lương · 4/6 → 7 lương · 4/6 | Từ Thứ `H014` (3 lương · 2/3) + Mã Tắc `H010` (4 lương · 2/4) | Tào Tháo rút như Từ Thứ, đồng thời chạm toàn sân địch và tăng Công quân mình trong lượt để mở nhiều trao đổi. Mã Tắc đóng góp Câm lặng lâu dài và cặp Hiếm dễ chia ra mua ở hai thời điểm. |
| Tư Mã Ý `H034` | 7 lương · 4/6 → 7 lương · 4/6 | Hoàng Trung `H017` (3 lương · 2/2) + Mã Tắc `H010` (4 lương · 2/4) | Tư Mã Ý dồn 2 sát thương diện rộng và Câm lặng quân mạnh còn sống trong một lượt xuống bài. Hoàng Trung và Mã Tắc thêm một thân và tách thời điểm dùng sát thương với Câm lặng khi địch chỉ có một mục tiêu. |
| Trương Liêu `H036` | 6 lương · 5/5 → 7 lương · 5/6 | Trương Cáp `H037` (3 lương · 2/3) + Ngụy Diên `H016` (4 lương · 3/4) | Trương Liêu gây 1 sát thương Vào sân và có thể dùng Công 5 để Đột kích, hồi thành ngay trong đòn đó. Trương Cáp và Ngụy Diên có hai thân nhưng Hút máu tách khỏi quân đánh được ngay. |
| Bàng Đức `H052` | 7 lương · 5/6 → 7 lương · 4/7 | Tào Nhân `H045` (3 lương · 2/3) + Mạnh Hoạch `H013` (4 lương · 2/5) | Bàng Đức tập trung Hộ vệ, Khiên và Máu 7 để chặn quân chủ lực, rồi gây 3 sát thương khi Tử trận. Khiên của Tào Nhân và Hộ vệ của Mạnh Hoạch phân bố trên hai thân nên chống một đòn loại bỏ đơn mục tiêu tốt hơn. |
| Chu Du `H053` | 7 lương · 4/5 → 8 lương · 4/5 | Mã Tắc `H010` (4 lương · 2/4) + Mạnh Hoạch `H013` (4 lương · 2/5) | Hai sát thương diện rộng cộng tối đa hai nhịp Thiêu đốt tạo áp lực lên nhiều quân cùng lúc. Mã Tắc và Mạnh Hoạch có Câm lặng, Hộ vệ và hiệu quả ngay cả khi đối thủ chỉ có một quân hoặc có Thanh tẩy. |
| Tôn Sách `H054` | 7 lương · 6/5 → 7 lương · 5/5 | Chúc Dung `H012` (3 lương · 2/3) + Mã Tắc `H010` (4 lương · 2/4) | Tôn Sách có sát thương Vào sân, Đột kích và Khiên để đổi quân ngay. Chúc Dung và Mã Tắc cho hai thân cùng Câm lặng nên linh hoạt hơn khi cần vô hiệu hóa kỹ năng trước. |
| Lục Tốn `H056` | 7 lương · 3/6 → 7 lương · 3/6 | Trương Giác `H088` (3 lương · 2/3) + Mã Tắc `H010` (4 lương · 2/4) | Thiêu đốt toàn sân gây sức ép qua hai lần cuối lượt, Câm lặng xử lý quân Công cao ngay. Trương Giác và Mã Tắc chỉ gây sát thương vào một quân nhưng có hai thân và ít phụ thuộc số mục tiêu. |
| Tôn Quyền `H060` | 6 lương · 4/6 → 7 lương · 5/6 | Chúc Dung `H012` (3 lương · 2/3) + Mạnh Hoạch `H013` (4 lương · 2/5) | Công 5 giúp Tôn Quyền tự giao chiến ở lượt sau, còn buff toàn quân có giá trị khi nhiều đồng minh đã sẵn sàng đánh. Khi sân mình trống, Chúc Dung và Mạnh Hoạch có Đột kích cùng Hộ vệ và tạo tác động độc lập hơn. |
| Lữ Bố `H077` | 8 lương · 7/7 → 8 lương · 6/7 | Mã Tắc `H010` (4 lương · 2/4) + Mạnh Hoạch `H013` (4 lương · 2/5) | Lữ Bố tạo sức bật ngay bằng 2 sát thương toàn sân và Đóng băng mục tiêu Công cao, sau đó để lại thân 6/7. Mã Tắc và Mạnh Hoạch có hai thân và Câm lặng lâu dài, ổn định hơn trước một mục tiêu có kỹ năng nguy hiểm. |
| Tả Từ `H078` | 7 lương · 3/6 → 7 lương · 3/6 | Phí Y `H009` (3 lương · 2/3) + Mạnh Hoạch `H013` (4 lương · 2/5) | Độc toàn sân địch và hồi 2 cho cả đội tạo chênh lệch khi hai bên đã dàn quân. Phí Y hồi một mục tiêu, Mạnh Hoạch có Hộ vệ, nên cặp Hiếm hiệu quả hơn khi sân ít quân hoặc địch có Thanh tẩy. |
| Thủy Kính `H101` | 8 lương · 2/6 → 8 lương · 2/6 | Ngụy Diên `H016` (4 lương · 3/4) + Mạnh Hoạch `H013` (4 lương · 2/5) | Hai lá rút miễn phí và Khiên toàn đội đem lại tài nguyên lẫn bảo vệ nếu tay còn chỗ. Ngụy Diên và Mạnh Hoạch có chỉ số giao chiến cao hơn và vẫn hữu dụng khi tay đầy hoặc kho cạn. |
| Lữ Linh Khởi `H102` | 7 lương · 5/6 → 8 lương · 6/6 | Ngụy Diên `H016` (4 lương · 3/4) + Vu Cấm `H040` (4 lương · 2/5) | Lữ Linh Khởi dồn 2 sát thương Vào sân, Đột kích Công 6 và Hút máu vào một lượt. Ngụy Diên và Vu Cấm để lại hai thân và Hộ vệ giữ đội tốt hơn khi ưu tiên thủ thành. |

### Đề xuất thử nghiệm kỹ năng

Các đề xuất dưới đây cần đối chiếu qua chơi thử. Bản hiện tại giữ kỹ năng và chỉ áp dụng điều chỉnh giá cùng chỉ số.

- **Lục Tốn `H056`.** Nếu Thiêu đốt còn quá chậm ở giá 7, thử để chính mục tiêu vừa bị Câm lặng chịu thêm 1 sát thương ngay.
- **Tôn Quyền `H060`.** Nếu giá 7 vẫn khó cạnh tranh khi sân ít quân, thử kéo +1 Công của quân đồng minh đến hết lượt đối thủ để buff còn hiệu lực khi phản công.
