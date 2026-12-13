// LOCAL COMPILER HARNESS ONLY. Never copy this file into Assets or a Unity build.
// These deliberately small signatures enable C# syntax/type checks without an installed Editor.
// They are NOT Unity assemblies, renderer, lifecycle, player builder, or API compatibility certification.
using System;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
        public static T FindObjectOfType<T>() where T : Object { return null; }
        public static void DontDestroyOnLoad(Object target) { }
        public static void Destroy(Object target) { }
    }
    public class GameObject : Object
    {
        public GameObject(string name) { this.name = name; }
        public Transform transform { get { return null; } }
        public T AddComponent<T>() where T : Component { return (T)Activator.CreateInstance(typeof(T)); }
    }
    public class Component : Object
    {
        public GameObject gameObject { get { return null; } }
        public Transform transform { get { return null; } }
    }
    public class Transform : Component { public void SetParent(Transform parent) { } }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) { return null; }
        public void StopAllCoroutines() { }
    }
    public sealed class Coroutine : Object { }
    public sealed class WaitForSeconds { public WaitForSeconds(float seconds) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { } }
    public enum CameraClearFlags { Skybox = 1, SolidColor = 2, Depth = 3, Nothing = 4 }
    public class Camera : Behaviour
    {
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public int cullingMask { get; set; }
        public bool orthographic { get; set; }
    }
    public class AudioSource : Behaviour { public float volume { get; set; } public void PlayOneShot(AudioClip clip) { } }
    public class AudioClip : Object
    {
        public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream) { return new AudioClip { name = name }; }
        public bool SetData(float[] data, int offsetSamples) { return true; }
    }
    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color operator *(Color color, float multiplier) { return new Color(color.r * multiplier, color.g * multiplier, color.b * multiplier, color.a * multiplier); }
        public static Color Lerp(Color a, Color b, float t)
        { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static float Distance(Vector2 a, Vector2 b) { return (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y)); }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }
    public struct Quaternion { public static Quaternion identity { get { return default; } } }
    public struct Matrix4x4 { public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) { return default; } }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public float xMax { get { return x + width; } set { width = value - x; } }
        public float yMax { get { return y + height; } set { height = value - y; } }
        public Vector2 center { get { return new Vector2(x + width / 2, y + height / 2); } }
        public bool Contains(Vector2 point) { return point.x >= x && point.x < xMax && point.y >= y && point.y < yMax; }
    }
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Sin(float f) { return (float)Math.Sin(f); }
        public static float Sqrt(float f) { return (float)Math.Sqrt(f); }
        public static int RoundToInt(float f) { return (int)Math.Round(f); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Clamp01(float value) { return Math.Max(0, Math.Min(1, value)); }
        public static float Clamp(float value, float min, float max) { return Math.Max(min, Math.Min(max, value)); }
        public static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }
    }
    public enum TextureFormat { RGB24, RGBA32 }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public class Texture : Object { public FilterMode filterMode { get; set; } }
    public class Texture2D : Texture
    {
        public static Texture2D whiteTexture { get; } = new Texture2D(1, 1, TextureFormat.RGB24, false);
        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain) { }
        public void SetPixels(Color[] colors) { }
        public void Apply(bool updateMipmaps = true, bool makeNoLongerReadable = false) { }
    }
    public static class ImageConversion
    {
        public static bool LoadImage(Texture2D texture, byte[] data, bool markNonReadable) { return false; }
    }
    public class Font : Object
    { public static Font CreateDynamicFontFromOSFont(string[] fontnames, int size) { return new Font(); } }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public class RectOffset { public RectOffset(int left, int right, int top, int bottom) { } }
    public class GUIStyleState { public Color textColor { get; set; } }
    public class GUIStyle
    {
        public static GUIStyle none { get; } = new GUIStyle();
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
        public float CalcHeight(GUIContent content, float width) { return 0; }
        public Font font { get; set; }
        public int fontSize { get; set; }
        public FontStyle fontStyle { get; set; }
        public TextAnchor alignment { get; set; }
        public bool wordWrap { get; set; }
        public bool richText { get; set; }
        public RectOffset padding { get; set; }
        public GUIStyleState normal { get; } = new GUIStyleState();
    }
    public class GUISkin { public GUIStyle label { get; } = new GUIStyle(); }
    public class GUIContent
    {
        public GUIContent() { }
        public GUIContent(string text) { }
        public static GUIContent none { get; } = new GUIContent();
    }
    public enum ScaleMode { StretchToFill, ScaleAndCrop, ScaleToFit }
    public static class GUI
    {
        public static Matrix4x4 matrix { get; set; }
        public static Color color { get; set; }
        public static bool enabled { get; set; } = true;
        public static GUISkin skin { get; } = new GUISkin();
        public static void BeginGroup(Rect position) { }
        public static void EndGroup() { }
        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode = ScaleMode.StretchToFill, bool alphaBlend = true, float imageAspect = 0) { }
        public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords) { }
        public static void Label(Rect position, string text, GUIStyle style) { }
        public static bool Button(Rect position, GUIContent content, GUIStyle style) { return false; }
        public static string TextField(Rect position, string text, int maxLength, GUIStyle style) { return text; }
        public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect) { return scrollPosition; }
        public static void EndScrollView() { }
    }
    public static class GUIUtility { public static void RotateAroundPivot(float angle, Vector2 pivotPoint) { } }
    public enum EventType { MouseDown, MouseUp, MouseMove, MouseDrag, KeyDown, KeyUp, ScrollWheel, Repaint, Layout, Used, Ignore }
    public enum KeyCode { None, Escape }
    public sealed class Event
    {
        public static Event current { get; } = new Event();
        public EventType type { get; set; }
        public int button { get; set; }
        public KeyCode keyCode { get; set; }
        public Vector2 mousePosition { get; set; }
        public void Use() { type = EventType.Used; }
    }
    public static class Screen { public static int width { get; } = 1440; public static int height { get; } = 900; public static bool fullScreen { get; set; } }
    public static class Time { public static float unscaledTime { get; } }
    public enum FullScreenMode { ExclusiveFullScreen, FullScreenWindow, MaximizedWindow, Windowed }
    public static class Application
    {
        public static int targetFrameRate { get; set; }
        public static string streamingAssetsPath { get; } = "Assets/StreamingAssets";
        public static string persistentDataPath { get; } = ".";
        public static bool isBatchMode { get; }
        public static void Quit() { }
    }
    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogException(Exception exception) { }
    }

    // JSON SURROGATE ONLY: maps public fields, uses zero defaults and ignores unknown members.
    // It exercises repository/loader control flow; differences from native JsonUtility may remain.
    public static class JsonUtility
    {
        public static T FromJson<T>(string json)
        {
            try
            {
                using (var document = JsonDocument.Parse(json))
                    return (T)ReadFieldValue(document.RootElement, typeof(T));
            }
            catch (JsonException ex) { throw new ArgumentException("Invalid JSON in local surrogate.", ex); }
            catch (InvalidOperationException ex) { throw new ArgumentException("Unexpected JSON field type in local surrogate.", ex); }
        }
        public static string ToJson(object obj, bool prettyPrint = false)
        { return JsonSerializer.Serialize(obj, obj.GetType(), new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true, WriteIndented = prettyPrint }); }
        private static object ReadFieldValue(JsonElement element, Type type)
        {
            if (element.ValueKind == JsonValueKind.Null)
                return type.IsValueType ? Activator.CreateInstance(type) : null;
            if (type == typeof(string)) return element.GetString();
            if (type == typeof(int)) return element.GetInt32();
            if (type == typeof(bool)) return element.GetBoolean();
            if (type == typeof(float)) return element.GetSingle();
            if (type.IsEnum) return (element.ValueKind == JsonValueKind.String ? Enum.Parse(type, element.GetString()) : Enum.ToObject(type, element.GetInt32()));
            if (type.IsArray)
            {
                var items = element.EnumerateArray();
                var array = Array.CreateInstance(type.GetElementType(), element.GetArrayLength());
                int index = 0;
                foreach (var item in items) array.SetValue(ReadFieldValue(item, type.GetElementType()), index++);
                return array;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(System.Collections.Generic.List<>))
            {
                var result = (IList)Activator.CreateInstance(type);
                foreach (var item in element.EnumerateArray()) result.Add(ReadFieldValue(item, type.GetGenericArguments()[0]));
                return result;
            }
            var value = RuntimeHelpers.GetUninitializedObject(type);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (element.TryGetProperty(field.Name, out var property)) field.SetValue(value, ReadFieldValue(property, field.FieldType));
            return value;
        }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { public string path { get; set; } public bool isDirty { get; set; } }
    public static class SceneManager { public static Scene GetActiveScene() { return default; } }
}
namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class InitializeOnLoadAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class MenuItem : Attribute { public MenuItem(string itemName) { } }
    public static class EditorApplication
    {
        public delegate void CallbackFunction();
        public static CallbackFunction delayCall;
        public static bool isPlayingOrWillChangePlaymode { get; }
    }
    public class EditorWindow
    {
        public bool maximized { get; set; }
        public static EditorWindow GetWindow(Type type) { return new EditorWindow(); }
    }
    public enum BuildTargetGroup { Unknown, Standalone }
    public enum BuildTarget { StandaloneWindows64 }
    public enum ScriptingImplementation { Mono2x, IL2CPP }
    public static class PlayerSettings
    {
        public static string companyName { get; set; }
        public static string productName { get; set; }
        public static string bundleVersion { get; set; }
        public static int defaultScreenWidth { get; set; }
        public static int defaultScreenHeight { get; set; }
        public static UnityEngine.FullScreenMode fullScreenMode { get; set; }
        public static bool resizableWindow { get; set; }
        public static bool runInBackground { get; set; }
        public static void SetScriptingBackend(BuildTargetGroup targetGroup, ScriptingImplementation backend) { }
    }
    public enum SerializationMode { Mixed, ForceBinary, ForceText }
    public static class EditorSettings { public static SerializationMode serializationMode { get; set; } }
    public sealed class EditorBuildSettingsScene { public EditorBuildSettingsScene(string path, bool enabled) { } }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes { get; set; } }
    [Flags] public enum BuildOptions { None = 0, Development = 1 }
    public struct BuildPlayerOptions { public string[] scenes; public string locationPathName; public BuildTarget target; public BuildOptions options; }
    public static class BuildPipeline
    { public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions buildPlayerOptions) { throw new NotSupportedException("No Unity Editor: local stubs cannot build a player."); } }
}
namespace UnityEditor.SceneManagement
{
    public static class EditorSceneManager
    { public static UnityEngine.SceneManagement.Scene OpenScene(string scenePath) { return default; } }
}
namespace UnityEditor.Build
{
    public sealed class BuildFailedException : Exception { public BuildFailedException(string message) : base(message) { } }
}
namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Unknown, Succeeded, Failed, Cancelled }
    public struct BuildSummary { public BuildResult result { get; set; } }
    public sealed class BuildReport { public BuildSummary summary { get; } }
}
