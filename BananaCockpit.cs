using DooDesch.Localization;
using Chassis.Api;
using Il2CppTMPro;
using UnityEngine;

namespace Bananacar;

internal static class BananaCockpit
{
    private static readonly Color Green = new(.17f, .29f, .10f);
    private static readonly Color Ink = new(.06f, .11f, .04f);
    private static readonly Color Cream = new(.98f, .88f, .51f);
    private static readonly Color Lime = new(.56f, .75f, .24f);
    private static readonly Color Red = new(.85f, .19f, .065f);
    private const float ButtonFaceZ = .780f;
    private const float GaugeFaceZ = .8935f;

    internal static void Fit(ChassisProfile profile, Transform body, Material dial, Material bezel, Material peel)
    {
        profile.Interior = new InteriorProfile { Lining = false, Glass = null };
        var legend = new GameObject("BananaDashMarkings") { layer = body.gameObject.layer };
        legend.transform.SetParent(body, false);
        var font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            foreach (var loaded in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (loaded == null) continue;
                font = loaded;
                break;
            }
        }
        if (font == null) BananacarMod.Log.Warning("No cockpit font is loaded. The controls retain their Chassis hover labels.");

        void Piece(string name, string kind, Vector3 at, Vector3 size, Color color,
            Vector3 rotation = default, string parent = "") =>
            profile.Interior.Parts.Add(new KitPart
            {
                Name = name, Kind = kind, Position = at, Size = size,
                Color = color, Rotation = rotation, Parent = parent,
            });

        void Panel(string name, Vector3 at, Vector3 size, Color color) =>
            Piece(name, "panel", at, size, color);

        void Mark(string text, Vector3 at, float height = .016f)
        {
            if (font != null) AddLegend(legend.transform, font, text, at, height);
        }

        void Digits(string name, string caption, Vector3 at, string format, float size)
        {
            string anchor = "BananaGauge_" + name;
            Panel(anchor, at, new Vector3(.001f, .001f, .001f), Ink);
            profile.Gauges.Add(new GaugeProfile
            {
                Name = name, Kind = "digits", Path = anchor, Source = name, Format = format,
                Size = size, Color = Cream,
            });
            Mark(caption, at + new Vector3(0f, .025f, 0f), .015f);
        }

        void Lamp(string name, Vector3 at, Color glow)
        {
            string lens = "BananaLamp_" + name;
            Piece(lens, "lamp", at, new Vector3(.017f, .012f, .007f), Green);
            profile.Gauges.Add(new GaugeProfile { Name = name, Kind = "lamp", Path = lens, Source = name, Color = glow });
        }

        void Switch(string action, string label, string marking, float x, Color color, string source = "", float y = .234f)
        {
            var at = new Vector3(x, y, .771f);
            string name = "BananaSwitch_" + action;
            Panel(name, at, new Vector3(.044f, .034f, .018f), color);
            profile.Controls.Add(new ControlProfile
            {
                Name = action, Label = label, Path = name, Action = action, Source = source,
                Kind = source.Length == 0 ? "button" : "toggle", Axis = Vector3.forward,
                Angle = 0f, Press = .007f, Default = action == "auto_ignition" ? 1f : 0f,
            });
            Mark(marking, new Vector3(x, y + .042f, ButtonFaceZ), .017f);
        }

        Panel("BananaDashLeft", new(-.432f, .153f, .955f), new(.51f, .186f, .30f), Green);
        Panel("BananaCentreStack", new(.043f, .195f, .948f), new(.44f, .22f, .31f), Green);
        Panel("BananaSwitchFascia", new(.016f, .185f, .789f), new(.358f, .198f, .016f), Ink);
        Panel("BananaGaugeStand", new(.043f, .331f, .974f), new(.27f, .065f, .085f), Green);
        BuildInstruments(body, dial, bezel, peel);
        Digits("speed", "SPEED", new(-.084f, .47f, GaugeFaceZ), "0", .037f);
        Digits("rpm", "RPM", new(.152f, .47f, GaugeFaceZ), "0", .033f);
        Digits("odometer", "ODO", new(-.079f, .398f, GaugeFaceZ), "0.0", .024f);
        Digits("trip", "TRIP", new(.145f, .398f, GaugeFaceZ), "0.0", .024f);
        Lamp("indicator_left", new(-.157f, .502f, .893f), Lime);
        Lamp("indicator_right", new(.222f, .502f, .893f), Lime);
        Lamp("lights", new(.040f, .407f, .893f), new Color(.25f, .65f, 1f));
        Lamp("auto_ignition", new(-.114f, .129f, .786f), new Color(1f, .61f, .12f));

        Switch("indicator_left", L10n.N("Left indicator"), "LEFT", -.141f, Lime);
        Switch("indicator_right", L10n.N("Right indicator"), "RIGHT", -.073f, Lime);
        Switch("hazard", L10n.N("Hazard lights"), "HAZ", -.005f, Red, "hazard");
        Switch("lights", L10n.N("Headlights"), "LIGHT", .063f, Cream, "lights");
        Switch("trip_reset", L10n.N("Reset trip meter"), "TRIP", .131f, Lime);
        Switch("auto_ignition", L10n.N("Auto ignition"), "AUTO", -.060f, Cream, "auto_ignition", .129f);

        var keyAt = new Vector3(-.25f, .139f, .795f);
        Piece("BananaKeySocket", "button", keyAt, new(.025f, 0f, .012f), Ink);
        Piece("Chassis_IgnitionKey", "key", keyAt + new Vector3(0f, 0f, -.015f),
            new(.009f, .03f, .048f), new Color(.65f, .7f, .57f));
        profile.Controls.Add(new ControlProfile
        {
            Name = "ignition", Label = L10n.N("Ignition"), Action = "ignition", Source = "ignition",
            Path = "Chassis_IgnitionKey", Kind = "toggle", Axis = Vector3.back, Angle = 45f,
        });
        Mark("KEY", new(-.25f, .185f, .804f));

        var cabinAt = new Vector3(.050f, .142f, .762f);
        Panel("Chassis_DomeLight", cabinAt, new(.06f, .028f, .024f), Cream);
        profile.Controls.Add(new ControlProfile
        {
            Name = "dome", Label = L10n.N("Cabin light"), Path = "Chassis_DomeLight", Kind = "knob",
            Min = 0f, Max = 2f, Step = 1f, Angle = 0f, Axis = Vector3.forward, Press = .006f,
        });
        Mark("CABIN", new Vector3(cabinAt.x, .181f, ButtonFaceZ));

        Panel("BananaGloveboxBack", new(.454f, .16f, 1.02f), new(.39f, .20f, .046f), Ink);
        Panel("BananaGloveboxShelf", new(.454f, .085f, .917f), new(.39f, .035f, .24f), Green);
        Panel("BananaGloveboxShade", new(.454f, .243f, .917f), new(.39f, .034f, .24f), Green);
        Panel("BananaGloveboxSideL", new(.282f, .16f, .917f), new(.045f, .18f, .24f), Green);
        Panel("BananaGloveboxSideR", new(.626f, .16f, .917f), new(.045f, .18f, .24f), Green);
        Panel("Chassis_GloveboxLid", new(.454f, .168f, .793f), new(.306f, .128f, .031f), Green);
        Piece("BananaGloveboxHandle", "panel", new(.454f, .196f, .770f), new(.11f, .015f, .023f),
            Cream, parent: "Chassis_GloveboxLid");
        profile.Controls.Add(new ControlProfile
        {
            Name = "glovebox", Label = L10n.N("Glovebox"), Path = "Chassis_GloveboxLid", Action = "glovebox",
            Axis = Vector3.forward, Press = .005f,
        });
        profile.Controls.Add(new ControlProfile
        {
            Name = "horn", Label = L10n.N("Banana horn"), Path = "BananaHornButton", Action = "horn",
            Axis = Vector3.forward, Press = .008f,
        });

        Vector3 eye = profile.Seats[0].Eyes;
        var rear = new Vector3(.02f, .733f, 1.075f);
        Panel("BananaCentreMirrorStem", new(.02f, .606f, 1.102f), new(.029f, .202f, .03f), Green);
        Panel("BananaCentreMirrorBase", new(.02f, .504f, 1.05f), new(.068f, .044f, .14f), Green);
        Piece("Chassis_RearMirror", "mirror", rear, new(.298f, .091f, .03f), Ink,
            MirrorRotation(rear, new Vector3(0f, -.018f, -1f)));
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            string direction = i == 0 ? "L" : "R";
            var housing = new Vector3(side * .744f, .53f, 1.36f);
            Panel("BananaMirrorBase" + direction, new(side * .675f, .211f, 1.40f), new(.094f, .083f, .095f), Green);
            Piece("BananaMirrorStand" + direction, "panel", new(side * .709f, .35f, 1.402f), new(.038f, .276f, .041f),
                Green, new Vector3(0f, 0f, -side * 13f));
            Vector3 rotation = MirrorRotation(housing, new Vector3(side * .268f, -.035f, -1f));
            // Chassis gives side mirrors a glass anchor and uses the existing car for the housing.
            Vector3 backing = housing + Quaternion.Euler(rotation) * new Vector3(0f, 0f, .012f);
            Piece("BananaMirrorHousing" + direction, "panel", backing, new(.229f, .13f, .042f), Ink, rotation);
            Piece("Chassis_SideMirror" + direction, "mirror", housing, new(.211f, .112f, .036f), Ink, rotation);
        }

        Vector3 MirrorRotation(Vector3 housing, Vector3 rearward)
        {
            // The reflective normal bisects the rays to the driver's eye and the road behind it.
            Vector3 normal = ((eye - housing).normalized + rearward.normalized).normalized;
            return Quaternion.LookRotation(-normal, Vector3.up).eulerAngles;
        }
    }

    private static void BuildInstruments(Transform body, Material dial, Material bezel, Material peel)
    {
        Vector2[] outline =
        {
            new(-.193f, -.088f), new(-.231f, -.042f), new(-.227f, .042f), new(-.182f, .081f),
            new(.171f, .081f), new(.225f, .045f), new(.231f, -.033f), new(.199f, -.088f),
        };
        var vertices = new List<Vector3>();
        var face = new List<int>();
        var edge = new List<int>();
        var back = new List<int>();
        var centre = new Vector3(.037f, .439f, GaugeFaceZ + .001f);
        foreach (var corner in outline)
            vertices.Add(centre + new Vector3(corner.x * .96f, corner.y * .89f, 0f));
        foreach (var corner in outline)
            vertices.Add(centre + new Vector3(corner.x, corner.y, .014f));
        foreach (var corner in outline)
            vertices.Add(centre + new Vector3(corner.x * .8f, corner.y * .78f, .13f));
        int n = outline.Length;
        for (int i = 0; i < n; i++)
        {
            if (i > 0 && i < n - 1)
            {
                face.AddRange(new[] { 0, i, i + 1 });
                back.AddRange(new[] { n * 2, n * 2 + i + 1, n * 2 + i });
            }
            int j = (i + 1) % n;
            edge.AddRange(new[] { i, i + n, j + n, i, j + n, j });
            back.AddRange(new[] { i + n, i + n * 2, j + n * 2, i + n, j + n * 2, j + n });
        }
        BananaBody.MeshPart(body, "Banana instrument cluster", vertices, new[] { face, edge, back }, new[] { dial, bezel, dial });

        Vector2[] crest =
        {
            new(-.036f, .012f), new(-.034f, .017f),
            new(-.023f, .002f), new(-.019f, .011f),
            new(-.005f, -.006f), new(.003f, .008f),
            new(.017f, -.006f), new(.016f, .014f),
            new(.033f, .005f), new(.024f, .027f),
            new(.036f, .023f), new(.028f, .036f),
            new(.032f, .042f), new(.026f, .042f),
        };
        var mark = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var point in crest)
            mark.Add(new Vector3(.04f + point.x, .453f + point.y, GaugeFaceZ));
        for (int i = 0; i < crest.Length - 2; i += 2)
            triangles.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 });
        BananaBody.MeshPart(body, "Banana instrument emblem", mark, new[] { triangles }, new[] { peel });
    }

    private static void AddLegend(Transform parent, TMP_FontAsset font, string words, Vector3 at, float height)
    {
        var item = new GameObject(words) { layer = parent.gameObject.layer };
        item.transform.SetParent(parent, false);
        item.transform.localPosition = at;
        var label = item.AddComponent<TextMeshPro>();
        label.font = font;
        label.fontSize = 8f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Cream;
        label.text = words;
        item.transform.localScale = Vector3.one * (height / Mathf.Max(.001f, label.preferredHeight));
    }
}
