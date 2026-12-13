# Cập nhật mã C# của bản Windows Mono

Mở `Builds/Windows/TamQuoc.exe` để chơi luồng vòng mới. Đóng game đang chạy trước khi mở lại. Nút trong trận là **Sẵn sàng**, thay cho **Kết thúc lượt**.

Unity Editor 2022.3.62f1 hiện chưa có license hợp lệ nên chưa thể full build. Bản Windows hiện có dùng Mono; bốn assembly `TamQuoc.Core`, `TamQuoc.Application`, `TamQuoc.Infrastructure`, `TamQuoc.Presentation` đã được biên dịch lại từ nguồn bằng Roslyn C# 8, tham chiếu trực tiếp thư viện thật trong `TamQuoc_Data/Managed`. Không dùng Unity API stubs trong bản chạy.

`TamQuoc.exe`, engine và scene/assets được giữ từ bản build Unity hiện có. Mã gameplay và giao diện được cập nhật qua các DLL; vì vậy thời gian sửa của riêng file `.exe` vẫn cũ. `Builds/Windows/CODE-UPDATE.json` ghi hash DLL và đường dẫn sao lưu bản cũ.

## Kiểm chứng

- 86/86 ca kiểm thử domain, luồng vòng, AI, campaign và integration chạy trực tiếp trên các DLL đã biên dịch bằng Mono của Unity. Có mô phỏng cả 15 ải. Báo cáo: `docs/PLAYER-MONO-TESTS.txt`.
- Player khởi động bằng `-batchmode -nographics`, tải assembly và scene thành công, không ghi lỗi managed/thiếu method/thiếu assembly. Log: `docs/PLAYER-STARTUP.log`. Các thông báo shader không được hỗ trợ là do chạy không có thiết bị đồ họa.
- Chưa xác minh giao diện render hoặc thao tác trực tiếp trong lần cập nhật DLL này.

## Lặp lại khi chỉ sửa C#

Đóng game, chạy từ thư mục project:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Update-WindowsCode.ps1 -Apply
```

Script biên dịch vào staging, kiểm thử trước khi áp dụng, sao lưu DLL cũ rồi cập nhật `Builds/Windows`. Không truyền `-Apply` nếu chỉ muốn biên dịch và kiểm thử.

Khi sửa scene, asset, shader, package hoặc thiết lập player, cần full build bằng Unity đã kích hoạt license; dùng `tools/Build-Windows.ps1`.
