#if DEBUG
using System.Collections;
using System.Globalization;
using Chassis.Api;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;

namespace Bananacar.Debugging;

/// <summary>
/// Drives the car the local player sits in with the vanilla control override and samples what was drawn, once per
/// frame after rendering. The numbers say whether the car shakes on screen and which part moves against which:
/// <list type="bullet">
/// <item>screen: second difference of the car's spot in the viewport, per mille of the screen. A smooth chase camera
/// keeps it near zero; a body or camera updated in another phase than the other shows up here.</item>
/// <item>cam: second difference of the camera position in the car's frame, mm.</item>
/// <item>step: frame-to-frame change of the car's drawn velocity, m/s. High when the body is drawn at physics steps
/// (interpolation off, or a transform written against the rigidbody).</item>
/// <item>body: pitch and roll rate of the rigidbody, deg/s, and vertical speed, m/s. High when the car bounces.</item>
/// <item>rider: second difference of the local avatar's hips in the car's frame, mm.</item>
/// </list>
/// </summary>
internal static class JitterProbe
{
    private const float WarmUp = 1.5f;

    private struct Sample
    {
        internal float Dt;
        internal Vector3 Car, Cam, Viewport, Rider, Wheel, Head, Hand;
        // Steering wheel turn against its rest pose, per axis in degrees (-180..180).
        internal Vector3 SteerAngle;
        internal float PitchRoll, Vertical, Speed;
    }

    internal static IEnumerator Run(LandVehicle car, float seconds, float throttle, float steer, float flip = 0f)
    {
        int gc0 = GC.CollectionCount(0);
        int il2cppGc = Il2CppSystem.GC.CollectionCount(0);
        float yawSum = 0f;
        int yawCount = 0;
        var samples = new List<Sample>(2048);
        var rb = car.GetComponent<Rigidbody>();
        var interpolation = new HashSet<string>();
        // The driver as drawn: head and a hand of the local avatar, and the steering wheel Chassis turns.
        Transform head = null, hand = null;
        var avatar = Player.Local != null ? Player.Local.Avatar : null;
        if (avatar != null)
            foreach (var bone in avatar.GetComponentsInChildren<Transform>(true))
            {
                string bn = bone.name.ToLowerInvariant();
                if (head == null && bn.EndsWith("head")) head = bone;
                if (hand == null && bn.Contains("hand") && (bn.Contains("right") || bn.EndsWith("_r") || bn.EndsWith(".r"))) hand = bone;
            }
        var steering = FindDeep(car.transform, "BananaSteering");
        // The wheel is tilted in the cockpit; measuring against its rest pose keeps that tilt out of the turn angle.
        var steerRest = steering != null ? steering.localRotation : Quaternion.identity;
        DebugConsole.Say("probe: tracking head " + (head != null ? head.name : "none") + ", hand " + (hand != null ? hand.name : "none")
            + ", steering wheel " + (steering != null ? steering.name : "none"));
        Transform wheel = null;
        foreach (var candidate in car.GetComponentsInChildren<Wheel>(true))
            if (candidate.wheelModel != null && (wheel == null || car.transform.InverseTransformPoint(candidate.wheelModel.position).z > car.transform.InverseTransformPoint(wheel.position).z))
                wheel = candidate.wheelModel;
        float start = Time.time;
        float until = start + WarmUp + seconds;
        var wait = new WaitForEndOfFrame();
        // VehicleCamera.LimitCameraPosition: a ray from the camera origin towards the camera on layer Default; a hit
        // pulls the camera in front of it. Every collider such a ray meets is counted here.
        var chase = car.GetComponentInChildren<VehicleCamera>(true);
        var origin = chase != null ? chase.cameraOrigin : null;
        int defaultMask = 1 << LayerMask.NameToLayer("Default");
        var blockers = new Dictionary<string, int>();
        int pulled = 0;
        while (car != null && Time.time < until)
        {
            car.overrideControls = true;
            car.throttleOverride = Mathf.Clamp(throttle, -1f, 1f);
            // flip > 0: a slalom, the steering swaps sides every flip seconds like keyboard taps.
            float side = flip > 0f && ((int)((Time.time - start) / flip) & 1) == 1 ? -1f : 1f;
            car.steerOverride = Mathf.Clamp(steer * side, -1f, 1f);
            yield return wait;
            if (car == null) break;
            if (Time.time - start < WarmUp) continue;
            var camera = Camera.main;
            if (camera == null) continue;
            var frame = car.transform;
            var focus = frame.position + frame.up;
            var hips = Player.Local != null && Player.Local.Avatar != null ? Player.Local.Avatar.transform : null;
            var spin = rb != null ? frame.InverseTransformDirection(rb.angularVelocity) * Mathf.Rad2Deg : Vector3.zero;
            if (rb != null) interpolation.Add(rb.interpolation.ToString());
            yawSum += spin.y * spin.y;
            yawCount++;
            if (origin != null)
            {
                var to = camera.transform.position - origin.position;
                var hits = Physics.RaycastAll(origin.position, to.normalized, to.magnitude + .45f, defaultMask);
                if (hits.Length > 0) pulled++;
                foreach (var hit in hits)
                {
                    var collider = hit.collider;
                    string key = collider == null ? "?" : (collider.transform.IsChildOf(frame) ? "car:" : "world:") + collider.name
                        + (collider.isTrigger ? " (trigger)" : "");
                    blockers[key] = blockers.TryGetValue(key, out int count) ? count + 1 : 1;
                }
            }
            samples.Add(new Sample
            {
                Dt = Time.unscaledDeltaTime,
                Car = frame.position,
                Cam = frame.InverseTransformPoint(camera.transform.position),
                Viewport = camera.WorldToViewportPoint(focus),
                Rider = hips != null ? frame.InverseTransformPoint(hips.position) : Vector3.zero,
                Head = head != null ? frame.InverseTransformPoint(head.position) : Vector3.zero,
                Hand = hand != null ? frame.InverseTransformPoint(hand.position) : Vector3.zero,
                SteerAngle = steering != null ? Wrap((Quaternion.Inverse(steerRest) * steering.localRotation).eulerAngles) : Vector3.zero,
                Wheel = wheel != null ? frame.InverseTransformPoint(wheel.position) : Vector3.zero,
                PitchRoll = new Vector2(spin.x, spin.z).magnitude,
                Vertical = rb != null ? Vector3.Dot(rb.velocity, frame.up) : 0f,
                Speed = car.Speed_Kmh,
            });
        }
        if (car == null)
        {
            BananacarMod.Log.Warning("[Probe] the car is gone, no result.");
            yield break;
        }
        car.overrideControls = false;
        car.throttleOverride = 0f;
        car.steerOverride = 0f;
        DebugConsole.Say("probe: gc gen0 managed " + (GC.CollectionCount(0) - gc0) + ", il2cpp " + (Il2CppSystem.GC.CollectionCount(0) - il2cppGc)
            + ", yaw rate rms " + Mathf.Sqrt(yawSum / Mathf.Max(1, yawCount)).ToString("F1", CultureInfo.InvariantCulture) + " deg/s, effects " + (BananaVfx.Off ? "off" : "on"));
        DebugConsole.Say("probe: camera ray blocked in " + pulled + " of " + samples.Count + " frames"
            + (origin == null ? " (no VehicleCamera origin found)" : "")
            + (blockers.Count == 0 ? "" : ": " + string.Join(", ", blockers.OrderByDescending(b => b.Value).Take(8).Select(b => b.Key + " x" + b.Value))));
        Report(car, samples, string.Join("/", interpolation));
    }

    private static void Report(LandVehicle car, List<Sample> s, string interpolation)
    {
        int n = s.Count;
        if (n < 10)
        {
            DebugConsole.Say("probe: only " + n + " frames sampled, no result");
            DebugConsole.FlushToConsole();
            return;
        }
        var dts = s.Select(x => x.Dt).OrderBy(x => x).ToArray();
        float median = dts[n / 2];
        int hitches = s.Count(x => x.Dt > median * 2f);
        var screen = new List<float>();
        var cam = new List<float>();
        var step = new List<float>();
        var rider = new List<float>();
        var headJerk = new List<float>();
        var handJerk = new List<float>();
        var steerJerk = new List<float>();
        var wheel = new List<float>();
        var wheelZ = s.Select(x => x.Wheel.z).ToList();
        float wheelMid = wheelZ.Average();
        for (int i = 1; i < n - 1; i++)
        {
            wheel.Add(Second(s[i - 1].Wheel, s[i].Wheel, s[i + 1].Wheel) * 1000f);
            screen.Add(Second(s[i - 1].Viewport, s[i].Viewport, s[i + 1].Viewport, true) * 1000f);
            cam.Add(Second(s[i - 1].Cam, s[i].Cam, s[i + 1].Cam) * 1000f);
            rider.Add(Second(s[i - 1].Rider, s[i].Rider, s[i + 1].Rider) * 1000f);
            headJerk.Add(Second(s[i - 1].Head, s[i].Head, s[i + 1].Head) * 1000f);
            handJerk.Add(Second(s[i - 1].Hand, s[i].Hand, s[i + 1].Hand) * 1000f);
            steerJerk.Add(Second(s[i - 1].SteerAngle, s[i].SteerAngle, s[i + 1].SteerAngle));
            var before = (s[i].Car - s[i - 1].Car) / Mathf.Max(1e-4f, s[i].Dt);
            var after = (s[i + 1].Car - s[i].Car) / Mathf.Max(1e-4f, s[i + 1].Dt);
            step.Add((after - before).magnitude);
        }
        var c = CultureInfo.InvariantCulture;
        string F(float v, string f = "F2") => v.ToString(f, c);
        DebugConsole.Say("probe: " + car.vehicleCode + " " + n + " frames, " + F(1f / median, "F0") + " fps median, dt max "
            + F(dts[n - 1] * 1000f, "F0") + " ms, dt p95 " + F(dts[(int)(n * .95f)] * 1000f, "F0") + " ms, hitches " + hitches + ", speed avg " + F(s.Average(x => Mathf.Abs(x.Speed)), "F0")
            + " km/h, interpolation " + interpolation + ", first person " + ChassisApi.FirstPersonActive);
        DebugConsole.Say("probe: screen rms " + F(Rms(screen)) + " p95 " + F(P95(screen)) + " permille"
            + " | cam rms " + F(Rms(cam)) + " p95 " + F(P95(cam)) + " mm"
            + " | step rms " + F(Rms(step)) + " p95 " + F(P95(step)) + " m/s"
            + " | body pitch/roll rms " + F(Rms(s.Select(x => x.PitchRoll).ToList())) + " deg/s, vertical rms " + F(Rms(s.Select(x => x.Vertical).ToList())) + " m/s"
            + " | rider rms " + F(Rms(rider)) + " mm, head rms " + F(Rms(headJerk)) + " p95 " + F(P95(headJerk))
            + " mm, hand rms " + F(Rms(handJerk)) + " p95 " + F(P95(handJerk)) + " mm, steering wheel rms " + F(Rms(steerJerk)) + " p95 " + F(P95(steerJerk)) + " deg"
            + " | wheel rms " + F(Rms(wheel)) + " p95 " + F(P95(wheel)) + " mm, wheel z spread " + F((wheelZ.Max() - wheelZ.Min()) * 1000f, "F0")
            + " mm around " + F(wheelMid));
        try
        {
            string path = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Bananacar-probe-" + car.vehicleCode + ".csv");
            var rows = new List<string> { "frame,dt_ms,speed_kmh,screen_x,screen_y,cam_x,cam_y,cam_z,wheel_x,wheel_y,wheel_z" };
            for (int i = 0; i < n; i++)
            {
                var x = s[i];
                rows.Add(string.Join(",", i, F(x.Dt * 1000f), F(x.Speed), F(x.Viewport.x, "F5"), F(x.Viewport.y, "F5"),
                    F(x.Cam.x, "F4"), F(x.Cam.y, "F4"), F(x.Cam.z, "F4"), F(x.Wheel.x, "F4"), F(x.Wheel.y, "F4"), F(x.Wheel.z, "F4")));
            }
            File.WriteAllLines(path, rows);
            DebugConsole.Say("probe: frames written to " + path);
        }
        catch (Exception e) { BananacarMod.Log.Warning("[Probe] could not write the frame table: " + e.Message); }
        DebugConsole.FlushToConsole();
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }

    private static Vector3 Wrap(Vector3 euler) =>
        new(Mathf.DeltaAngle(0f, euler.x), Mathf.DeltaAngle(0f, euler.y), Mathf.DeltaAngle(0f, euler.z));

    private static float Second(Vector3 a, Vector3 b, Vector3 c, bool flat = false)
    {
        var d = a - 2f * b + c;
        if (flat) d.z = 0f;
        return d.magnitude;
    }

    private static float Rms(List<float> values) => values.Count == 0 ? 0f : Mathf.Sqrt(values.Sum(v => v * v) / values.Count);

    private static float P95(List<float> values)
    {
        if (values.Count == 0) return 0f;
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * .95f))];
    }
}
#endif
