using System;
using System.Diagnostics;
using System.Text.Json;
using System.Text;
using HarmonyLib;
using SocketIO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrackSelect.Windows;

// Normal wheel sensor data, independent of the evaluation-only contact cache.
public sealed class WheelEncoderSampler : MonoBehaviour
{
    public WheelEncoderSampler(IntPtr pointer) : base(pointer) { }
    public void LateUpdate() => WheelEncoderTelemetry.Capture();
}

// Keep this transport hook independent of optional wheel-slip/contact diagnostics.
[HarmonyPatch(typeof(SocketIOComponent), nameof(SocketIOComponent.Emit), new[] { typeof(string), typeof(JSONObject) })]
internal static class EncoderEmitPatch
{
    private static bool warned;

    internal static void Prefix(string ev, JSONObject data)
    {
        if (ev != "Bridge" || data == null || data.HasField("V1 Wheel Encoders")) return;
        try
        {
            string encoders = WheelEncoderTelemetry.Encode();
            if (encoders != null)
                data.AddField("V1 Wheel Encoders", "base64:" +
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(encoders)));
        }
        catch (Exception e)
        {
            if (!warned) UnityEngine.Debug.LogWarning("[WheelEncoders] " + e.Message);
            warned = true;
        }
    }
}

internal sealed record EncoderReading(string session_id, long sample_sequence,
    double physics_time_s, double[] position_rad, double[] velocity_rad_s, long AcquiredTicks);

internal static class WheelEncoderTelemetry
{
    private static string session = Guid.NewGuid().ToString("N");
    private static volatile EncoderReading latest;
    private static global::Socket socket;
    private static long sequence;
    private static double previousPhysics = -1;
    private static bool warned;

    internal static void Initialize()
    {
        SceneManager.sceneLoaded += new Action<Scene,LoadSceneMode>((_,__) => {
            socket=null; latest=null; previousPhysics=-1; session=Guid.NewGuid().ToString("N");
        });
    }

    internal static void Capture()
    {
        try
        {
            if (socket == null) socket = UnityEngine.Object.FindObjectOfType<global::Socket>();
            if (socket == null || socket.LeftWheelEncoders == null || socket.RightWheelEncoders == null ||
                socket.LeftWheelEncoders.Length == 0 || socket.RightWheelEncoders.Length == 0) return;
            var left=socket.LeftWheelEncoders[0]; var right=socket.RightWheelEncoders[0];
            if (left == null || right == null || left.Wheel == null || right.Wheel == null) return;
            double physics=Time.fixedTimeAsDouble;
            if (physics < previousPhysics) { session=Guid.NewGuid().ToString("N"); previousPhysics=-1; }
            if (physics <= previousPhysics) return; // no fresh sample while physics is paused
            double[] angles={left.Angle,right.Angle};
            // Wheel rotational rate is the simulator equivalent of encoder/VESC RPM.
            // Never read chassis velocity, position, contact/slip or ground-truth odometry.
            double scale=2*Math.PI/60;
            double[] rates={left.Wheel.rpm*scale,right.Wheel.rpm*scale};
            if (!double.IsFinite(angles[0]) || !double.IsFinite(angles[1]) ||
                !double.IsFinite(rates[0]) || !double.IsFinite(rates[1])) { latest=null; return; }
            latest=new EncoderReading(session,++sequence,physics,angles,rates,Stopwatch.GetTimestamp());
            previousPhysics=physics;
        }
        catch(Exception e)
        {
            latest=null;
            if (!warned) UnityEngine.Debug.LogWarning("[WheelEncoders] "+e.Message);
            warned=true;
        }
    }

    internal static string Encode()
    {
        var r=latest;
        if (r == null) return null;
        double age=(Stopwatch.GetTimestamp()-r.AcquiredTicks)/(double)Stopwatch.Frequency;
        return JsonSerializer.Serialize(new {schema_version=1,r.session_id,r.sample_sequence,
            r.physics_time_s,r.position_rad,r.velocity_rad_s,sample_age_s=age});
    }
}
