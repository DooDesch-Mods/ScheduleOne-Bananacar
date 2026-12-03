using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;
using NetworkObject = Il2CppFishNet.Object.NetworkObject;
using Random = System.Random;

namespace Bananacar;

internal sealed class BananaVfx : MonoBehaviour
{
    private const float ViewDistance = 48f;
    private static readonly HashSet<BananaVfx> Active = new();
    private static bool registered;
    private static Mesh banana;
    private static Mesh sparkle;
    private static Material[] colors;

    private readonly Fragment[] fragments = new Fragment[64];
    private readonly List<Fragment> visible = new(64);
    private readonly List<Wheel> rearWheels = new(2);
    private readonly Random random = new();
    private LandVehicle car;
    private NetworkObject network;
    private Transform frame;
    private Transform effects;
    private bool launchReady;
    private float peelUntil;
    private float nextWake;
    private float nextExhaust;
    private float nextHonk;
    private int cursor;

    public BananaVfx(IntPtr pointer) : base(pointer) { }

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<BananaVfx>();
            registered = true;
            var receive = AccessTools.Method("Chassis.Vehicles.Horn:OnHonk", new[] { typeof(int), typeof(bool) });
            if (receive == null)
            {
                BananacarMod.Log.Warning("Chassis horn playback hook is unavailable. The horn keeps its sound without confetti.");
                return;
            }
            harmony.Patch(receive, postfix: new HarmonyMethod(typeof(BananaVfx), nameof(AfterHonk)));
        }
        catch (Exception ex)
        {
            BananacarMod.Log.Warning($"Could not register all Bananacar effects: {ex}");
        }
    }

    internal static void Attach(GameObject prefab)
    {
        if (!registered) return;
        try
        {
            EnsureAssets();
            prefab.AddComponent<BananaVfx>();
        }
        catch (Exception ex)
        {
            BananacarMod.Log.Warning($"Could not attach the Bananacar effects. The normal vehicle remains available: {ex}");
        }
    }

#if DEBUG
    internal static bool Off;
#endif

    private static void AfterHonk(int __0)
    {
        foreach (var effect in Active)
        {
            if (effect.network == null || effect.network.ObjectId != __0) continue;
            try
            {
                bool played = effect.HornBurst();
#if DEBUG
                BananacarMod.Log.Msg(played
                    ? "Horn confetti on " + effect.gameObject.name + " (object " + __0 + ")."
                    : "Horn confetti skipped on " + effect.gameObject.name + ": camera too far or the last burst is under 0.55 s old.");
#endif
            }
            catch (Exception ex) { effect.Fail("horn confetti", ex); }
            return;
        }
    }

    private void Awake()
    {
        frame = transform;
        car = GetComponent<LandVehicle>();
        network = GetComponent<NetworkObject>();
        foreach (var wheel in GetComponentsInChildren<Wheel>(true))
        {
            var collider = wheel.wheelCollider;
            if (collider != null && frame.InverseTransformPoint(collider.transform.TransformPoint(collider.center)).z < 0f)
                rearWheels.Add(wheel);
        }
        if (rearWheels.Count != 2)
            BananacarMod.Log.Warning($"Peel-out expected two rear wheels and found {rearWheels.Count}. It uses any rear wheels it found.");
    }

    private void OnEnable() => Active.Add(this);

    private void OnDisable()
    {
        Active.Remove(this);
        launchReady = false;
        peelUntil = nextHonk = nextExhaust = 0f;
        foreach (var fragment in visible)
        {
            fragment.Live = false;
            if (fragment.Object != null) fragment.Object.SetActive(false);
        }
        visible.Clear();
    }

    private void LateUpdate()
    {
        try
        {
            float now = Time.time;
#if DEBUG
            if (Off) return;
#endif
            UpdateLaunch(now);
            for (int i = visible.Count - 1; i >= 0; i--)
            {
                var fragment = visible[i];
                float t = now - fragment.Start;
                if (t >= fragment.Lifetime)
                {
                    int last = visible.Count - 1;
                    visible[i] = visible[last];
                    visible.RemoveAt(last);
                    fragment.Live = false;
                    fragment.Object.SetActive(false);
                    continue;
                }
                var pose = fragment.Pose;
                pose.SetPositionAndRotation(fragment.Origin + fragment.Velocity * t + Vector3.down * (fragment.Drop * t * t),
                    fragment.Rotation * Quaternion.Euler(fragment.Tumble * t));
                pose.localScale = Vector3.one * (fragment.Size * Mathf.Clamp01((fragment.Lifetime - t) * 3f));
            }
        }
        catch (Exception ex) { Fail("motion effects", ex); }
    }

    private void UpdateLaunch(float now)
    {
        if (!car.LocalPlayerIsDriver)
        {
            launchReady = false;
            peelUntil = 0f;
            return;
        }

        float speed = Mathf.Abs(car.Speed_Kmh);
        float throttle = car.currentThrottle;
        if (speed < 2f && throttle < .25f && now >= peelUntil) launchReady = true;
        if (speed >= 3f && throttle >= .65f && now >= nextExhaust && NearCamera())
        {
            nextExhaust = now + .24f;
            ExhaustPuff(now);
            if (launchReady && speed <= 18f)
            {
                launchReady = false;
                peelUntil = now + .60f;
                nextWake = now;
            }
        }
        if (now >= peelUntil || now < nextWake) return;
        nextWake = now + .13f;
        foreach (var wheel in rearWheels)
        {
            var collider = wheel.wheelCollider;
            if (!collider.isGrounded) continue;
            Vector3 centre = wheel.wheelModel != null ? wheel.wheelModel.position : collider.transform.TransformPoint(collider.center);
            Vector3 contact = centre - frame.up * collider.radius + Vector3.up * .09f;
            float side = Mathf.Sign(frame.InverseTransformPoint(centre).x);
            for (int i = 0; i < 2; i++)
            {
                Vector3 velocity = -frame.forward * Range(.85f, 2.45f) + frame.right * (side * Range(.4f, 1.65f))
                    + Vector3.up * Range(.85f, 2.3f);
                Emit(i == 0, contact, velocity, Range(.44f, .82f), Range(.10f, .23f), 1.8f, now);
            }
        }
    }

#if DEBUG
    internal void DebugPeel()
    {
        float now = Time.time;
        ExhaustPuff(now);
        peelUntil = now + .60f;
        nextWake = now;
    }
#endif

    private void ExhaustPuff(float now)
    {
        // The two fruit silhouettes open outward as they leave the rear valance.
        for (int i = 0; i < 2; i++)
        {
            float side = 2f * i - 1f;
            var origin = frame.TransformPoint(side * .42f, -.23f, -2.64f);
            var velocity = frame.TransformDirection(.83f * side, 1.2f, -2.25f);
            var rotation = frame.rotation * Quaternion.Euler(22f, -side * 30f, side * 32f);
            Emit(true, origin, velocity, .53f, Range(.36f, .46f), .55f, now, rotation);
            Emit(false, origin, velocity * 1.28f, .45f, .17f, .8f, now);
        }
    }

    // Returns false when the burst is skipped: the camera is too far to see it, or the previous one is still flying.
    private bool HornBurst()
    {
        float now = Time.time;
        if (now < nextHonk || !NearCamera()) return false;
        nextHonk = now + .55f;
        for (int i = 0; i < 36; i++)
        {
            bool fruit = i < 16;
            Vector3 source = frame.TransformPoint(Range(-.32f, .32f), .37f, Range(1.43f, 1.82f));
            Vector3 velocity = frame.TransformDirection(Range(-2.8f, 2.8f), Range(1.25f, 3.25f), Range(.45f, 2.2f));
            Emit(fruit, source, velocity, Range(.86f, 1.52f), fruit ? Range(.19f, .36f) : Range(.065f, .17f), 2.1f, now);
        }
        return true;
    }

    private void Emit(bool fruit, Vector3 start, Vector3 velocity, float lifetime, float size, float drop,
        float now, Quaternion? rotation = null)
    {
        if (effects == null)
        {
            var holder = new GameObject("Bananacar VFX") { layer = gameObject.layer };
            effects = holder.transform;
            effects.SetParent(frame, false);
        }
        int index = cursor;
        cursor = (cursor + 1) % fragments.Length;
        var fragment = fragments[index] ??= new Fragment(effects);
        fragment.Filter.sharedMesh = fruit ? banana : sparkle;
        fragment.Renderer.sharedMaterial = colors[random.Next(fruit ? 2 : colors.Length)];
        fragment.Start = now;
        fragment.Lifetime = lifetime;
        fragment.Size = size;
        fragment.Drop = drop;
        fragment.Origin = start;
        fragment.Velocity = velocity;
        fragment.Rotation = rotation ?? Quaternion.Euler(Range(0f, 360f), Range(0f, 360f), Range(0f, 360f));
        fragment.Tumble = rotation.HasValue ? new Vector3(30f, 52f, 60f) : new Vector3(Range(-210f, 210f), Range(-310f, 310f), Range(-290f, 290f));
        fragment.Pose.SetPositionAndRotation(start, fragment.Rotation);
        fragment.Pose.localScale = Vector3.one * size;
        if (fragment.Live) return;
        fragment.Live = true;
        visible.Add(fragment);
        fragment.Object.SetActive(true);
    }

    private bool NearCamera()
    {
        var camera = Camera.main;
        return camera != null && (camera.transform.position - frame.position).sqrMagnitude <= ViewDistance * ViewDistance;
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    // Managed-only: Il2CppInterop cannot expose a System.Exception parameter to the IL2CPP side.
    [HideFromIl2Cpp]
    private void Fail(string effect, Exception error)
    {
        BananacarMod.Log.Warning($"Could not play {effect} on {gameObject.name}. Its visual effects were disabled: {error}");
        enabled = false;
    }

    private sealed class Fragment
    {
        internal readonly GameObject Object;
        internal readonly Transform Pose;
        internal readonly MeshFilter Filter;
        internal readonly MeshRenderer Renderer;
        internal Vector3 Origin, Velocity, Tumble;
        internal Quaternion Rotation;
        internal float Start, Lifetime, Size, Drop;
        internal bool Live;

        internal Fragment(Transform parent)
        {
            Object = new GameObject("Banana spark") { layer = parent.gameObject.layer };
            Pose = Object.transform;
            Pose.SetParent(parent, false);
            Object.SetActive(false);
            Filter = Object.AddComponent<MeshFilter>();
            Renderer = Object.AddComponent<MeshRenderer>();
            Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Renderer.receiveShadows = false;
        }
    }

    private static void EnsureAssets()
    {
        if (colors != null) return;
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) throw new InvalidOperationException("URP/Unlit is unavailable.");
        banana = MakeBanana();
        sparkle = MakeMesh("Banana sparkle", new[]
        {
            new Vector3(0f, .59f, 0f), new Vector3(.20f, 0f, 0f), new Vector3(0f, -.59f, 0f),
            new Vector3(-.20f, 0f, 0f), new Vector3(0f, 0f, .17f), new Vector3(0f, 0f, -.17f),
        }, new[] { 4, 0, 3, 4, 3, 2, 4, 2, 1, 4, 1, 0, 5, 3, 0, 5, 2, 3, 5, 1, 2, 5, 0, 1 });
        colors = new[]
        {
            Paint("Peel gold", new Color(1f, .64f, .025f)), Paint("Lemon yellow", new Color(1f, .93f, .21f)),
            Paint("Leaf green", new Color(.53f, .96f, .16f)), Paint("Vanilla glint", new Color(1f, .98f, .69f)),
        };

        Material Paint(string name, Color color)
        {
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            material.SetColor("_BaseColor", color);
            return material;
        }
    }

    private static Mesh MakeBanana()
    {
        const int rings = 8, sides = 6;
        var vertices = new List<Vector3>(rings * sides);
        var faces = new List<int>();
        for (int i = 0; i < rings; i++)
        {
            float arc = Mathf.Lerp(-1.28f, 1.28f, i / (rings - 1f));
            var outward = new Vector3(Mathf.Sin(arc), -Mathf.Cos(arc), 0f);
            float radius = .019f + .134f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(arc * 1.20f)), .68f);
            for (int j = 0; j < sides; j++)
            {
                float phase = j * Mathf.PI * 2f / sides;
                vertices.Add(outward * (.45f + radius * Mathf.Cos(phase)) + Vector3.forward * (radius * Mathf.Sin(phase)));
                if (i == 0) continue;
                int next = (j + 1) % sides;
                int a = (i - 1) * sides + j, b = i * sides + j, c = i * sides + next, d = (i - 1) * sides + next;
                faces.AddRange(new[] { a, b, c, a, c, d });
            }
        }
        int last = (rings - 1) * sides;
        for (int j = 1; j < sides - 1; j++)
            faces.AddRange(new[] { 0, j, j + 1, last, last + j + 1, last + j });
        return MakeMesh("Tumbling mini-banana", vertices.ToArray(), faces.ToArray());
    }

    private static Mesh MakeMesh(string name, Vector3[] vertices, int[] triangles)
    {
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles, hideFlags = HideFlags.DontUnloadUnusedAsset };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
