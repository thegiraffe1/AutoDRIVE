namespace UnityEngine
{
    public class Object { public static Socket FindObjectOfType<T>() => Socket.Instance; }
    public class MonoBehaviour { public MonoBehaviour(System.IntPtr pointer) { } }
    public static class Time { public static double fixedTimeAsDouble = 1; }
    public static class Debug { public static void LogWarning(string message) { } }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { }
    public enum LoadSceneMode { Single }
    public static class SceneManager
    {
        public static event System.Action<Scene, LoadSceneMode> sceneLoaded;
        public static void Reset() => sceneLoaded?.Invoke(new Scene(), LoadSceneMode.Single);
    }
}

namespace HarmonyLib
{
    public class HarmonyPatch : System.Attribute
    {
        public HarmonyPatch(System.Type type, string name, System.Type[] arguments) { }
    }
}

namespace SocketIO
{
    public class SocketIOComponent { public void Emit(string ev, JSONObject data) { } }
}

public class JSONObject
{
    public readonly System.Collections.Generic.Dictionary<string, string> Fields = new();
    public bool HasField(string name) => Fields.ContainsKey(name);
    public void AddField(string name, string value) => Fields.Add(name, value);
}

public class Wheel { public float rpm; }
public class WheelEncoder { public float Angle; public Wheel Wheel = new(); }
public class Socket
{
    public static Socket Instance = new();
    public WheelEncoder[] LeftWheelEncoders = { new() };
    public WheelEncoder[] RightWheelEncoders = { new() };
}
