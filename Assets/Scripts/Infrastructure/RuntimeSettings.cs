using System;
using System.IO;
using UnityEngine;

namespace TamQuoc.Infrastructure
{
    [Serializable]
    public sealed class RuntimeSettings
    {
        public float aiActionDelay = .45f;
        public int maxAiActionsPerTurn = 45;
        public float effectsVolume = .75f;

        public static RuntimeSettings Load(string streamingAssetsPath, out string warning)
        {
            warning = "";
            try
            {
                string path = Path.Combine(streamingAssetsPath, "game-settings.json");
                var settings = JsonUtility.FromJson<RuntimeSettings>(File.ReadAllText(path));
                if (settings == null) throw new ArgumentException("Cấu hình rỗng.");
                settings.aiActionDelay = Mathf.Clamp(settings.aiActionDelay, .1f, 2f);
                settings.maxAiActionsPerTurn = Mathf.Clamp(settings.maxAiActionsPerTurn, 20, 100);
                settings.effectsVolume = Mathf.Clamp01(settings.effectsVolume);
                return settings;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                warning = "Đang dùng tùy chỉnh mặc định: " + ex.Message;
                return new RuntimeSettings();
            }
        }
    }
}
