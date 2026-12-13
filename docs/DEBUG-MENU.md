# Menu chỉnh game Tam Quốc

## Mở và dùng

1. Mở **`Builds/Windows/TamQuoc.exe` bản thường đã cập nhật**. Không cần bản Windows-Debug.
2. Mở **`Builds/DebugMenu/TamQuoc.DebugMenu.exe`**. Giữ DLL và JSON cạnh EXE; menu dùng .NET 8 Desktop Runtime x64 đã cài trên máy.
3. Menu tự tìm game và tự kết nối. Không nhập cổng, mã phiên hay bấm kết nối. Nếu menu mở trước game, nó tự chờ; game mở lại thì nó tự kết nối lại. Nếu mở nhiều game cùng lúc, ưu tiên phiên mới nhất; nút Tìm lại game quét lại.
4. Chọn Người chơi/Máy PvE và chức năng cần dùng. Lệnh áp dụng lên trận đang chạy; phản hồi hiển thị trong menu, trạng thái cập nhật mỗi giây.

Bản thường tại Builds/Windows đã được cập nhật bốn DLL C# để hỗ trợ menu theo yêu cầu mới. Không build thêm game khác. Bản Windows-Debug cũ không cần dùng nữa. Giao diện game bản thường không hiện thanh DEBUG/cổng/mã.

## Chức năng

- Đặt quân lương 20 hoặc nhập 0–20, chọn người chơi hoặc máy.
- Tạo kịch bản vòng 10: thay trận hiện tại bằng trận thử ở Chuẩn bị, hai bên có 8 lương, sân/tay trống, dãy 5 ô mới, thứ tự đi trước đồng bộ. Không cộng thắng chiến dịch. AI tạm dừng để kiểm tra; bỏ chọn Tạm dừng AI để máy chơi tiếp.
- Chọn thẻ từ danh mục hoặc tìm theo tên/mã, đưa vào ô cửa hàng. Lấy một bản thật từ kho chung, trả lá bị thay về kho, giữ tối đa một ô đặc biệt. Không còn bản, sai mã/ô, đã Sẵn sàng hoặc đang Giao chiến đều bị từ chối.
- Mua và Roll được dùng bất cứ lúc nào trong trận, kể cả sau Sẵn sàng và trong Giao chiến; vẫn trả đúng giá và giới hạn tay 8 lá. Mua sau khi chốt đội hình/đang đánh có nhãn Dùng từ vòng sau. Khóa dãy chỉ giữ trong vòng hiện tại, đầu vòng mới tự bỏ khóa và làm mới miễn phí. Đưa quân lên sân, chơi bài và gắn vũ khí vẫn cần Chuẩn bị chưa Sẵn sàng. Các thao tác đều đi qua BattleController.Execute → BattleService.Execute → GameRules.Validate như giao diện game/AI.

Ví dụ Quan Vũ: đặt lương 20 → chọn H005 vào cửa hàng → mua (8 lương) → chọn lá trên tay và đưa lên sân → chọn W001 vào cửa hàng → mua (5 lương) → chọn W001 và Quan Vũ → Gắn miễn phí. Các cặp khác: H029/W002 Tào Tháo, H053/W003 Chu Du, H077/W004 Lữ Bố.

## Cách kết nối và cập nhật mã

Game chỉ bind 127.0.0.1 và vẫn xác thực bằng mã ngẫu nhiên 128 bit. Menu tự lấy thông tin từ thư mục phiên tạm của người dùng Windows hiện tại, kiểm tra PID/thời điểm bắt đầu tiến trình và bỏ qua phiên đã chết. Game xóa file phiên khi đóng bình thường. Lệnh được đưa qua hàng đợi và xử lý trên luồng chính Unity; không có thực thi mã/shell từ mạng.

Theo yêu cầu mới, bản thường cá nhân được bật cầu nối menu bằng symbol **TAMQUOC_LOCAL_TOOLS**. Đây là cập nhật mã managed trên player Mono hiện có; không phải chuyển native game sang Development Build. Điều kiện biên dịch hiện là UNITY_EDITOR hoặc DEVELOPMENT_BUILD hoặc TAMQUOC_LOCAL_TOOLS.

- Build/cập nhật thẳng bản thường và menu: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/Build-DebugTools.ps1`. Script giữ tên cũ để tương thích, không còn tạo/sao chép Windows-Debug.
- Chỉ cập nhật DLL bản thường có menu: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/Update-WindowsCode.ps1 -LocalTools -Apply`.
- Manifest Builds/Windows/CODE-UPDATE.json lưu LocalTools=true. Những lần cập nhật DLL sau tự giữ hỗ trợ menu.
- Nếu cần bản phát hành sạch không có cầu nối, dùng `Update-WindowsCode.ps1 -CleanRelease -Apply`; thao tác này bỏ hỗ trợ menu. Unity BuildPipeline mặc định không có symbol TAMQUOC_LOCAL_TOOLS cũng không chứa cầu nối.

## Kiểm tra

- docs/DEBUG-SMOKE-TESTS.txt: **38 kiểm tra** menu tự kết nối với bản thường đang chạy, mua/đưa tướng lên sân/mua và gắn vũ khí, lương hai bên, kho chung, Roll và mất kết nối. Bao gồm mua/Roll sau Sẵn sàng và trong Giao chiến, cùng kiểm tra AI chờ khi người chơi chuẩn bị trước, và AI tự chuẩn bị/Sẵn sàng trước khi tới người chơi ở vòng máy đi trước.
- docs/DEBUG-PORT-TESTS.txt: **3 kiểm tra** trực tiếp Builds/Windows/TamQuoc.exe, chỉ nhận localhost; cửa sổ menu thật mở không tham số/không nhập gì và tự kết nối thành công.
- docs/DEBUG-BUILD-GUARDS.txt: **13 kiểm tra** so sánh DLL không bật công cụ với bản có công cụ, dispatcher chỉ chạy trên luồng chủ và mã phiên ngẫu nhiên.
- Hồi quy: **138/138** C# và **130/130** kiểm tra trên Unity Mono với DLL đã cập nhật. docs/ANYTIME-SHOP-TESTS.txt gồm mua/Roll mọi pha và sau Sẵn sàng cho cả hai bên, giới hạn tay/lương, không tiêu lượt quân, khóa hết hạn đầu vòng và luân phiên bên chuẩn bị trước.

Chạy lại: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-DebugTools.ps1`. Script chỉ dừng các tiến trình thử chính nó tạo. Bố cục cửa sổ chưa được xác nhận bằng ảnh vì công cụ computer-use không kết nối được native pipe; đã kiểm tra cửa sổ thật khởi động và kết nối tự động.
