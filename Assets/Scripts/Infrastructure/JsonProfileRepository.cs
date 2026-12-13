using System;
using System.IO;
using TamQuoc.Core;
using TamQuoc.Application;

namespace TamQuoc.Infrastructure
{
    // I/O errors stay at this boundary. A corrupt file never overwrites a valid backup.
    public sealed class JsonProfileRepository : IProfileRepository
    {
        private readonly string _path;
        private readonly IProfileSerializer _serializer;
        private readonly Action<string> _log;
        private bool _canWrite = true;
        public JsonProfileRepository(string directory, IProfileSerializer serializer, Action<string> log = null)
        { _path = Path.Combine(directory, "profile.json"); _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer)); _log = log; }

        public ProfileLoadResult Load()
        {
            if (!File.Exists(_path) && !File.Exists(_path + ".bak"))
                return new ProfileLoadResult(true, null, "Hồ sơ mới. Tiến trình được lưu sau mỗi chiến thắng.");
            ProfileSnapshot snapshot;
            string error;
            if (TryRead(_path, out snapshot, out error)) return new ProfileLoadResult(true, snapshot, "Đã tải hồ sơ.");
            string backupError;
            if (TryRead(_path + ".bak", out snapshot, out backupError))
            {
                // Restore the good backup before the next atomic save rotates it.
                try { File.Copy(_path + ".bak", _path, true); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                { _canWrite = false; _log?.Invoke("Không thể phục hồi hồ sơ: " + ex.Message); }
                return new ProfileLoadResult(true, snapshot, "Đã phục hồi hồ sơ từ bản dự phòng.");
            }
            _canWrite = false;
            _log?.Invoke("Không đọc được hồ sơ: " + error + "; " + backupError);
            return new ProfileLoadResult(false, null,
                "Hồ sơ lỗi hoặc khác phiên bản. Đang dùng dữ liệu mặc định; tệp cũ được giữ nguyên. Xem README để phục hồi.");
        }

        private bool TryRead(string path, out ProfileSnapshot snapshot, out string error)
        {
            snapshot = null; error = "";
            try
            {
                if (!File.Exists(path)) { error = "Không có tệp"; return false; }
                if (new FileInfo(path).Length > 2 * 1024 * 1024) { error = "Tệp quá lớn"; return false; }
                string json = File.ReadAllText(path);
                if (!json.TrimStart().StartsWith("{", StringComparison.Ordinal)) { error = "JSON không hợp lệ"; return false; }
                if (json.IndexOf("\"format\"", StringComparison.Ordinal) < 0 || json.IndexOf("\"schemaVersion\"", StringComparison.Ordinal) < 0)
                { error = "Thiếu phiên bản hồ sơ"; return false; }
                snapshot = _serializer.Deserialize(json);
                if (snapshot == null || snapshot.format != "tamquoc.profile" || snapshot.schemaVersion != 1
                    || snapshot.progress == null || snapshot.difficulty < 0 || snapshot.difficulty > 2)
                { snapshot = null; error = "Schema không được hỗ trợ"; return false; }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is FormatException)
            { error = ex.Message; return false; }
        }

        public ValidationResult Save(ProfileSnapshot snapshot)
        {
            if (!_canWrite) return ValidationResult.Failure("Đang bảo toàn hồ sơ lỗi. Hãy sao lưu rồi đổi tên profile.json và profile.json.bak trước khi mở lại game.");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string temp = _path + ".tmp";
                File.WriteAllText(temp, _serializer.Serialize(snapshot));
                if (File.Exists(_path)) File.Replace(temp, _path, _path + ".bak");
                else File.Move(temp, _path);
                return ValidationResult.Success("Đã lưu.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                _log?.Invoke("Lưu hồ sơ thất bại: " + ex.Message);
                return ValidationResult.Failure("Chưa lưu được hồ sơ. Hãy kiểm tra quyền ghi và dung lượng ổ đĩa.");
            }
        }
    }
}
