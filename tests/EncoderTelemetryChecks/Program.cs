using System.Text;
using System.Text.Json;
using TrackSelect.Windows;
using UnityEngine;

int count = 0;
void Check(bool value, string text)
{
    if (!value) throw new Exception(text);
    count++;
    Console.WriteLine("PASS " + text);
}
JsonElement Read() => JsonDocument.Parse(WheelEncoderTelemetry.Encode()).RootElement;

WheelEncoderTelemetry.Initialize();
Socket.Instance.LeftWheelEncoders[0].Angle = 11;
Socket.Instance.RightWheelEncoders[0].Angle = 22;
Socket.Instance.LeftWheelEncoders[0].Wheel.rpm = 60;
Socket.Instance.RightWheelEncoders[0].Wheel.rpm = 120;
WheelEncoderTelemetry.Capture();
var first = Read();
Check(first.GetProperty("position_rad")[0].GetDouble() == 11 &&
      first.GetProperty("position_rad")[1].GetDouble() == 22,
      "positions come from matching encoder sensors");
Check(Math.Abs(first.GetProperty("velocity_rad_s")[0].GetDouble() - 2 * Math.PI) < 1e-6 &&
      Math.Abs(first.GetProperty("velocity_rad_s")[1].GetDouble() - 4 * Math.PI) < 1e-6,
      "wheel RPM converts to rad/s");

WheelEncoderTelemetry.Capture();
Check(Read().GetProperty("sample_sequence").GetInt64() == first.GetProperty("sample_sequence").GetInt64(),
      "paused physics cannot create a fresh sample");
Time.fixedTimeAsDouble += .001;
Socket.Instance.LeftWheelEncoders[0].Wheel.rpm = -60;
WheelEncoderTelemetry.Capture();
Check(Read().GetProperty("velocity_rad_s")[0].GetDouble() < 0,
      "reverse wheel rotation preserves sign");

string session = Read().GetProperty("session_id").GetString();
UnityEngine.SceneManagement.SceneManager.Reset();
Time.fixedTimeAsDouble = 0;
WheelEncoderTelemetry.Capture();
Check(Read().GetProperty("session_id").GetString() != session,
      "scene reset starts a new sensor epoch");
Time.fixedTimeAsDouble += .001;
Socket.Instance.LeftWheelEncoders[0].Wheel.rpm = float.NaN;
WheelEncoderTelemetry.Capture();
Check(WheelEncoderTelemetry.Encode() == null, "nonfinite sensor values invalidate cache");
Socket.Instance.LeftWheelEncoders[0].Wheel.rpm = 0;
WheelEncoderTelemetry.Capture();
Check(Read().GetProperty("sample_age_s").GetDouble() >= 0,
      "sample age uses monotonic elapsed time");

var packet = new JSONObject();
packet.AddField("V1 Wheel Slip", "existing-slip-data");
EncoderEmitPatch.Prefix("Bridge", packet);
string wire = packet.Fields["V1 Wheel Encoders"];
var decoded = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(wire[7..]))).RootElement;
Check(decoded.GetProperty("schema_version").GetInt32() == 1 &&
      packet.Fields["V1 Wheel Slip"] == "existing-slip-data",
      "sensor transport works independently of existing slip telemetry");
EncoderEmitPatch.Prefix("Bridge", packet);
Check(packet.Fields["V1 Wheel Encoders"] == wire,
      "existing encoder data is not overwritten or appended twice");
var unrelated = new JSONObject();
EncoderEmitPatch.Prefix("Other", unrelated);
Check(unrelated.Fields.Count == 0, "other socket events remain unchanged");
Console.WriteLine($"{count} checks passed");
