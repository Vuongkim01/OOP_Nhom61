# Kịch bản demo và kiểm tra trong Unity

Đây là hướng dẫn chạy kiểm chứng, chưa phải biên bản demo đã thực hiện.

## Luồng người chơi

1. Mở `Assets/Scenes/Main.unity`, bấm Play: kiểm tra chữ có dấu, âm thanh bấm nút, màn hình menu và ba thẻ minh họa nổi bật.
2. Bộ sưu tập hiển thị **177 thẻ** (106 danh tướng, 15 quân Lính, 28 mưu kế, 24 bẫy và 4 vũ khí riêng) cùng **95 chân dung PNG** đã tích hợp. Lọc bậc Lính để thấy 15 lá có viền và nhãn trắng (`U001`–`U015`), trong đó có Nghĩa Binh Thục và Cung Thủ Thục. Tìm Hoa Đà để xem giá 3 lương, hồi 2 máu mỗi lần Trị liệu và có 3 Máu.
3. Chiến dịch có tiến độ riêng theo độ khó. Ải hai mở khi thắng ải một. Chọn ải mở rồi bấm **Vào trận** để hai bên dùng một kho chung **636 bản từ 177 mã**.
4. Vòng 1, mỗi bên có dãy 5 ô (chỉ gồm quân Lính), tay trống và 3 quân lương. Mua một lá vừa lương, kiểm tra lương giảm theo giá in và ô mua để trống. Đầu vòng mới, tay chỉ tăng nếu có thao tác mua hoặc hiệu ứng rút.
5. Chọn lá vừa mua trên tay rồi đưa quân lên một trong 5 ô cố định (2 tiền tuyến, 3 hậu tuyến) trong pha Chuẩn bị. Kiểm tra quân lương vẫn bằng số dư sau khi mua. Bấm **Sẵn sàng** để chốt đội hình và chuyển sang Mở màn → Giao chiến luân phiên theo ô.
6. Khi Giao chiến, chọn quân còn lượt đánh khi đối thủ vẫn còn quân trên sân. Xác nhận đòn đánh thường ưu tiên tiền tuyến và Hộ vệ trong hàng bị đánh; chỉ khi dọn hết cả hai hàng mới đánh được thành địch.
7. Đặt bẫy hoặc mưu kế vào hai ô úp và kiểm tra chỉ mua lá mới trừ lương. Mưu kế úp sẵn sàng từ lượt mình tiếp theo. Kiểm tra tên bài úp đối thủ được ẩn.
8. Dùng thu hồi, xác nhận một lần/lượt; xem nhật ký giao chiến.
9. Thắng ải: quay bản đồ, ải kế mở. Thoát và mở lại, xác nhận tiến độ còn đúng.
10. Vào ải kế tiếp, xác nhận kho chung được tạo lại đầy đủ trước khi phát dãy. Tiến đến Boss (Lữ Bố, Tào Tháo, Chu Du) và xem kỹ năng cùng ngưỡng cuồng nộ trước khi đấu.

## Tương tác trọng điểm

- Trong Unity Test Runner chạy các test có tên shield, healer, simultaneous, trap, hidden, fatigue để trình bày trạng thái được kiểm soát.
- Xem số vòng, giai đoạn và quân lương trên giao diện. Kiểm tra cấp quân lương đầu Chuẩn bị (vòng 1 có sẵn 3; vòng 2–3 cộng 2; vòng 4–6 cộng 4; vòng 7–9 cộng 6; từ vòng 10 cộng 8, tối đa 20). Đầu vòng 4, còn 2 lương thì lên 6, còn 18 thì chạm 20.
- Mua hai lá rồi khóa dãy. Kiểm tra khóa chỉ giữ trong vòng hiện tại; sang vòng mới cả hai bên tự bỏ khóa và làm mới miễn phí toàn bộ 5 ô (bao gồm lấp lại ô đã mua).
- Có thể mua bài và bấm **Roll** bất cứ lúc nào trong trận (kể cả sau khi Sẵn sàng hoặc đang Giao chiến; bài mua muộn có nhãn *Dùng từ vòng sau*). Mỗi lần **Roll** trả **1 quân lương**, tự bỏ khóa dãy mình, trả lá chưa mua về kho và phát lại theo tỷ lệ vòng hiện tại; dãy địch giữ nguyên. Thử Roll nhiều lần và kiểm tra lệnh thiếu lương giữ nguyên số dư, dãy và khóa.
- Kiểm tra cả khi phát đầu vòng lẫn khi Roll. Mỗi dãy có 5 ô và nhiều nhất 1 ô đặc biệt. Vòng 1–2 chỉ phát quân Lính (không phát ô đặc biệt); Thường mở vòng 3, Hiếm vòng 4, Sử thi vòng 5, Huyền thoại vòng 7. Từ vòng 3 cấu hình dãy là 60% toàn quân và 40% có một ô đặc biệt; từ vòng 10, nếu kho còn vũ khí (`W001`–`W004`), ô đặc biệt có 20% phát vũ khí (8% trên cả dãy). Khi kho thiếu lá thuộc bậc đã mở, kiểm tra ô đặc biệt thử thay bằng quân hợp lệ trước khi để trống.
- Trong bộ test kho chung, kiểm tra hai bên chỉ có thể lấy tổng cộng hai bản Quan Vũ, lá giữ riêng trong dãy chưa dùng cho bên kia và trọng số được tính lại nếu một bậc cạn.
- Dùng Tiếp Vận và kiểm tra hai lá rút miễn phí từ kho chung. Dùng Trinh Sát để xem trước tối đa ba lá có thể rút bằng hiệu ứng trong vòng hiện tại nếu kho giữ nguyên. Kiểm tra số lá trong kho giữ nguyên sau khi xem.
- Chỉ ra `GameCommand.Dispatch` và receiver: thêm command mới phải có hành vi thực thi, không chỉ thêm enum.
- Chỉ ra `CardEffect.Resolve` và hai lớp con `DamageEffect`/`HealEffect`; thẻ vẫn dùng data, không có 106 lớp tướng.
- Chỉ ra `IAIStrategy`, `NormalAI`, `HardAI`; test combo buff → kết liễu và test thay nội dung ẩn mà observation không đổi.
- Chỉ ra đăng ký/hủy `BattleEvent` trong `BattleController.Dispose()` và test observer không còn nhận sự kiện sau khi hủy.
- Chỉ ra repository qua interface; kiểm tra file hỏng, bản dự phòng và schema không hỗ trợ trong runner .NET.

## Trước khi nộp

Kiểm tra Play Mode, âm thanh, từng cửa sổ modal, 1280×800/1920×1080, đổi toàn màn hình, chữ tiếng Việt trên máy khác, build Windows và chạy toàn bộ thư mục build trên máy chưa có Unity. Ghi kết quả thật vào bảng trạng thái. Điền tên A/B, phân công, lịch sử commit và hồ sơ báo cáo theo công việc thực tế.
