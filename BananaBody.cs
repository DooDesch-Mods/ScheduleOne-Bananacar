using Chassis.Api;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Bananacar;

internal static class BananaBody
{
    private const float CushionTop = -0.07f;
    private const float RearSeatLift = .14f;
    private const float LeafSeatLift = .115f;
    private const string WheelName = "BananaSteering";
    private const int Sides = 30;
    private const int OpeningHalf = 6;
    private const int OpeningStart = 11;
    private const int OpeningEnd = 17;
    private const int CargoRear = 8;
    private const int CargoFront = 10;
    private const int CargoHalf = 3;

    // Rear to nose, in metres relative to the Hounddog's vehicle root.
    private static readonly (float Z, float Y, float Width, float Height)[] Rings =
    {
        (-2.88f, 1.56f, .074f, .054f),
        (-2.87f, 1.51f, .083f, .060f),
        (-2.84f, 1.41f, .078f, .062f),
        (-2.80f, 1.30f, .093f, .072f),
        (-2.75f, 1.19f, .118f, .094f),
        (-2.68f, .99f, .178f, .15f),
        (-2.57f, .74f, .27f, .24f),
        (-2.40f, .47f, .40f, .33f),
        (-2.20f, .28f, .53f, .42f),
        (-1.92f, .12f, .66f, .48f),
        (-1.61f, .02f, .75f, .50f),
        (-1.34f, -.01f, .83f, .50f),
        (-1.01f, -.03f, .89f, .48f),
        (-.65f, -.06f, .92f, .46f),
        (-.20f, -.09f, .93f, .44f),
        (.23f, -.08f, .93f, .44f),
        (.65f, -.05f, .90f, .44f),
        (1.13f, -.02f, .83f, .43f),
        (1.43f, .02f, .77f, .41f),
        (1.76f, .06f, .67f, .37f),
        (2.05f, .10f, .54f, .30f),
        (2.31f, .13f, .43f, .24f),
        (2.54f, .18f, .27f, .16f),
        (2.68f, .20f, .11f, .085f),
        (2.73f, .21f, .060f, .055f),
    };

    internal static ChassisProfile Fit(LandVehicle car)
    {
        if (car.vehicleModel == null || car.Seats == null || car.Seats.Length == 0)
            throw new InvalidOperationException("The Hounddog model or its seats are missing.");
        var root = car.transform;
        var stockModel = car.vehicleModel.transform;
        var paintShader = Shader.Find("Universal Render Pipeline/Lit");
        if (paintShader == null)
            throw new InvalidOperationException("The URP Lit shader is unavailable for the peel.");

        var wheels = car.GetComponentsInChildren<Wheel>(true);
        foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool wheelMesh = false;
            foreach (var wheel in wheels)
            {
                if (wheel.wheelModel == null || !renderer.transform.IsChildOf(wheel.wheelModel)) continue;
                wheelMesh = true;
                break;
            }
            if (!wheelMesh) renderer.enabled = false;
        }

        var body = new GameObject("BananaBody") { layer = stockModel.gameObject.layer };
        body.transform.SetParent(root, false);
        body.transform.SetParent(stockModel, true);

        Material Paint(string name, string hex, float gloss = .2f)
        {
            if (!ColorUtility.TryParseHtmlString("#" + hex, out var color))
                throw new ArgumentException($"Bad material colour for {name}.");
            var material = new Material(paintShader) { name = name, color = color };
            material.SetFloat("_Smoothness", gloss);
            return material;
        }

        var yellow = Paint("Ripe peel", "FFD236");
        var seam = Paint("Peel ribs", "F2AD25");
        var bruise = Paint("Peel freckles", "CA912F");
        var lime = Paint("Green neck", "9CBA3D");
        var stem = Paint("Stalk", "58743D");
        var tip = Paint("Dried tip", "473621");
        var inside = Paint("Inside the peel", "D6AB5A");
        var rubber = Paint("Scrapyard black", "242625");
        var leaf = Paint("Banana leaf", "669733", .38f);
        var leafShade = Paint("Folded leaf", "456D35", .35f);
        var leafFace = Paint("Banana leaf blade", "FFFFFF", .32f);
        var leafBack = Paint("Banana leaf underside", "C0D4AA", .24f);
        var veins = MakeLeafTexture();
        leafFace.SetTexture("_BaseMap", veins);
        leafBack.SetTexture("_BaseMap", veins);
        var leaves = new[] { leafFace, leafBack };
        var metal = Paint("Bolt heads", "91968C", .48f);
        var headLamp = Paint("Headlamp lens", "FFF0B7", .5f);
        var tailLamp = Paint("Tail lamp lens", "AB3326", .5f);
        var indicatorLamp = Paint("Indicator lens", "BC6A20", .53f);
        var reverseLamp = Paint("Reverse lamp lens", "D6DABE", .45f);
        var plate = Paint("Plate enamel", "FFF2B3", .55f);

        var cockpit = body.transform;
        var profile = new ChassisProfile
        {
            Code = BananacarMod.Code,
            Horn = new HornProfile { Clip = BananacarMod.Horn, Position = new Vector3(0f, .06f, 2f) },
            Lamps = new LampProfile(),
            AutoLights = true,
        };
        BuildPeel(cockpit, profile, new[] { yellow, seam, bruise, lime, stem, tip, inside });

        Block(cockpit, "Footwell", new(0f, -.25f, -.09f), new(1.30f, .09f, 1.98f), rubber);
        Block(cockpit, "Front bumper", new(0f, -.10f, 2.40f), new(.89f, .15f, .18f), rubber);
        Block(cockpit, "Rear bumper", new(0f, -.20f, -2.37f), new(1.25f, .15f, .18f), rubber);
        Block(cockpit, "Plate", new(0f, -.18f, -2.47f), new(.56f, .16f, .035f), plate);
        BuildPlate(cockpit, rubber);

        var head = new MeshRenderer[2];
        var tail = new MeshRenderer[2];
        var reverse = new MeshRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Block(cockpit, "Leaf green side step", new(side * .935f, -.25f, -.09f), new(.115f, .075f, 1.31f), stem);
            Block(cockpit, "Rear bumper bracket", new(side * .43f, -.15f, -2.165f), new(.14f, .15f, .47f), rubber);
            Block(cockpit, "Headlamp shell", new(side * .36f, .03f, 2.27f), new(.31f, .21f, .20f), rubber);
            head[i] = Block(cockpit, "Headlamp", new(side * .36f, .03f, 2.38f), new(.24f, .14f, .035f), headLamp);
            tail[i] = Block(cockpit, "Tail lamp", new(side * .49f, -.10f, -2.36f), new(.22f, .13f, .04f), tailLamp);
            reverse[i] = Block(cockpit, "Reverse lamp", new(side * .341f, -.10f, -2.44f), new(.056f, .068f, .033f), reverseLamp);
            string indicator = i == 0 ? "BananaIndicatorLeft" : "BananaIndicatorRight";
            Block(cockpit, indicator + "Front", new(side * .55f, .036f, 2.285f), new(.124f, .088f, .042f), indicatorLamp);
            Block(cockpit, indicator + "Rear", new(side * .49f, .014f, -2.371f), new(.216f, .076f, .04f), indicatorLamp);
            var groups = i == 0 ? profile.Lamps.Left : profile.Lamps.Right;
            groups.Add(indicator + "Front");
            groups.Add(indicator + "Rear");
            Block(cockpit, "Bumper bolt", new(side * .37f, -.10f, 2.50f), new(.06f, .06f, .025f), metal);
        }
        FitLights(car, head, tail, reverse);

        var seats = car.Seats;
        for (int i = 0; i < seats.Length; i++)
        {
            var seat = seats[i];
            if (seat == null || i >= 4) throw new InvalidOperationException($"Unexpected Hounddog seat at index {i}.");
            float x = Mathf.Sign(root.InverseTransformPoint(seat.transform.position).x) * .38f;
            bool rear = i >= 2;
            float z = rear ? -.85f : .27f;
            var point = new Vector3(x, CushionTop + (rear ? RearSeatLift : 0f), z);
            seat.transform.position = root.TransformPoint(point);

            var leafSeat = point + Vector3.up * LeafSeatLift;
            BuildSeatSupport(cockpit, leafSeat, stem, leafShade);
            BuildLeaf(cockpit, "Leaf cushion", leafSeat + new Vector3(0f, -.027f, -.18f),
                Quaternion.Euler(-90f, 180f, 0f), .48f, .45f, Mathf.Sign(x), .006f, leaves);
            BuildLeaf(cockpit, "Leaf backrest", leafSeat + new Vector3(0f, -.035f, -.183f),
                Quaternion.Euler(-11f, 0f, 0f), .51f, .55f, Mathf.Sign(x), .035f, leaves);

            Transform steering = null;
            if (i == 0)
            {
                steering = BuildWheel(cockpit, new Vector3(x, .41f, .80f), rubber, metal, leaf);
                profile.Steering = new SteeringProfile { Path = RelativePath(root, steering), Ratio = 3.8f };
            }
            var seatProfile = ChassisApi.FitSeat(car, i, root, steering, hipHeight: .035f);
            seatProfile.Eyes = point + new Vector3(0f, .88f, .09f);
            seatProfile.Feet.Position = new Vector3(x + .13f, -.21f, z + .48f);
            profile.Seats.Add(seatProfile);
        }
        BananaCockpit.Fit(profile, cockpit, rubber, stem, yellow);
        return profile;
    }

    private static void FitLights(LandVehicle car, MeshRenderer[] head, MeshRenderer[] tail, MeshRenderer[] reverse)
    {
        var lights = car.GetComponent<VehicleLights>();
        if (lights == null) throw new InvalidOperationException("The Hounddog has no VehicleLights component.");
        lights.headLightMeshes = head;
        lights.brakeLightMeshes = tail;
        lights.hasReverseLights = true;
        lights.reverseLightMeshes = reverse;
        lights.headLightMat_Off = head[0].sharedMaterial;
        lights.brakeLightMat_Off = tail[0].sharedMaterial;
        lights.headlightMat_On = Glow(head[0].sharedMaterial, new Color(2.4f, 2.1f, 1.5f));
        lights.brakeLightMat_On = Glow(tail[0].sharedMaterial, new Color(2.6f, .12f, .025f));
        lights.reverseLightMat_Off = reverse[0].sharedMaterial;
        lights.reverseLightMat_On = Glow(reverse[0].sharedMaterial, new Color(2.2f, 2.2f, 1.85f));
        if (lights.headLightSources == null) return;
        foreach (var light in lights.headLightSources)
        {
            if (light == null) continue;
            Vector3 local = car.transform.InverseTransformPoint(light.transform.position);
            light.transform.position = car.transform.TransformPoint(new Vector3(Mathf.Sign(local.x) * .36f, .03f, 2.42f));
        }
    }

    private static Material Glow(Material lens, Color emission)
    {
        var material = new Material(lens);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", emission);
        return material;
    }

    private static void BuildPeel(Transform parent, ChassisProfile profile, Material[] materials)
    {
        var vertices = new List<Vector3>();
        var faces = new List<int>[materials.Length];
        for (int i = 0; i < faces.Length; i++) faces[i] = new List<int>();
        for (int ring = 0; ring < Rings.Length; ring++)
        {
            var (z, y, width, height) = Rings[ring];
            // Cross-sections turn with the rising neck so the stem grows out of the peel.
            var before = Rings[Mathf.Max(0, ring - 1)];
            var after = Rings[Mathf.Min(Rings.Length - 1, ring + 1)];
            float bend = Mathf.InverseLerp(-1.92f, -2.24f, z);
            float tilt = Mathf.Atan2(before.Y - after.Y, after.Z - before.Z) * bend;
            Vector3 up = new(0f, Mathf.Cos(tilt), Mathf.Sin(tilt));
            Vector3 center = new(0f, y, z);
            for (int side = 0; side < Sides; side++)
            {
                float a = side * Mathf.PI * 2f / Sides;
                float rib = 1f + .038f * Mathf.Cos(a * 5f);
                vertices.Add(center + Vector3.right * (width * Mathf.Sin(a) * rib) + up * (height * Mathf.Cos(a) * rib));
            }
        }

        for (int ring = 0; ring < Rings.Length - 1; ring++)
        {
            for (int side = 0; side < Sides; side++)
            {
                bool open = side < OpeningHalf || side >= Sides - OpeningHalf;
                if (ring >= OpeningStart && ring < OpeningEnd && open) continue;
                bool hatch = side < CargoHalf || side >= Sides - CargoHalf;
                if (ring >= CargoRear && ring < CargoFront && hatch) continue;
                int next = (side + 1) % Sides;
                int paint = 0;
                if (side % 6 == 2) paint = 1;
                if (((ring - 4) * 17 + side * 11) % 79 == 3 && ring > 6 && ring < Rings.Length - 3) paint = 2;
                if (ring < 7 || (ring == 7 && side % 6 < 2)) paint = ring < 4 ? 4 : 3;
                if (ring == 0 || ring == Rings.Length - 2) paint = 5;
                Quad(faces[paint], ring * Sides + side, (ring + 1) * Sides + side,
                    (ring + 1) * Sides + next, ring * Sides + next);
            }
        }
        int nose = Rings.Length - 1;
        for (int side = 1; side < Sides - 1; side++)
        {
            faces[5].AddRange(new[] { 0, side, side + 1 });
            faces[5].AddRange(new[] { nose * Sides, nose * Sides + side + 1, nose * Sides + side });
        }

        // The omitted upper panels become the two lips of a recessed, continuous cockpit.
        const int row = OpeningHalf * 2 + 1;
        int inner = vertices.Count;
        for (int ring = OpeningStart; ring <= OpeningEnd; ring++)
        {
            int lip = ring * Sides + OpeningHalf;
            Vector3 edge = vertices[lip];
            for (int j = 0; j < row; j++)
            {
                float across = (j - OpeningHalf) / (float)OpeningHalf;
                float slope = Mathf.Pow(Mathf.Abs(across), 5f);
                vertices.Add(new Vector3(edge.x * across, Mathf.Lerp(-.27f, edge.y, slope), edge.z));
            }
        }
        for (int r = 0; r < OpeningEnd - OpeningStart; r++)
        {
            for (int j = 0; j < row - 1; j++)
            {
                int p = inner + r * row + j;
                Quad(faces[6], p, p + row, p + row + 1, p + 1);
            }
        }
        for (int j = 0; j < row - 1; j++)
        {
            int side = (Sides + j - OpeningHalf) % Sides;
            int next = (side + 1) % Sides;
            int frontInner = inner + (OpeningEnd - OpeningStart) * row + j;
            Quad(faces[6], OpeningStart * Sides + next, OpeningStart * Sides + side, inner + j, inner + j + 1);
            Quad(faces[6], OpeningEnd * Sides + side, OpeningEnd * Sides + next, frontInner + 1, frontInner);
        }

        MeshPart(parent, "Peel", vertices, faces, materials);
        BuildCargo(parent, profile, vertices, materials);
    }

    private static void BuildCargo(Transform parent, ChassisProfile profile, List<Vector3> shell, Material[] materials)
    {
        const int row = CargoHalf * 2 + 1;
        const int rows = CargoFront - CargoRear + 1;
        const int count = row * rows;
        var rim = new List<Vector3>(count);
        for (int ring = CargoRear; ring <= CargoFront; ring++)
        {
            for (int j = -CargoHalf; j <= CargoHalf; j++)
                rim.Add(shell[ring * Sides + (j + Sides) % Sides]);
        }

        Vector3 hingeAt = rim[count - CargoHalf - 1];
        var hinge = new GameObject("BananaCargoHinge") { layer = parent.gameObject.layer };
        hinge.transform.SetParent(parent, false);
        hinge.transform.localPosition = hingeAt;
        profile.Parts.Add(new PartProfile
        {
            Name = "cargo", Path = hinge.name, Storage = "rear", Axis = Vector3.right,
            Sign = 1f, Angle = 64f, Seconds = .65f,
        });

        Vector3 rimCentre = rim[row + CargoHalf];
        var panel = new List<Vector3>(count * 2);
        var lining = new List<Vector3>(count * 2);
        foreach (var point in rim)
        {
            panel.Add(Vector3.Lerp(point, rimCentre, .027f) - hingeAt + Vector3.up * .004f);
            lining.Add(new Vector3(point.x * .91f, .075f, point.z));
        }
        for (int i = 0; i < count; i++) panel.Add(panel[i] - Vector3.up * .025f);
        lining.AddRange(rim);

        var lidFaces = new[] { new List<int>(), new List<int>(), new List<int>() };
        var trayFaces = new List<int>();
        for (int rowIndex = 0; rowIndex < rows - 1; rowIndex++)
        {
            for (int j = 0; j < row - 1; j++)
            {
                int a = rowIndex * row + j;
                int side = (j - CargoHalf + Sides) % Sides;
                Quad(lidFaces[side % 6 == 2 ? 1 : 0], a, a + row, a + row + 1, a + 1);
                Quad(lidFaces[2], a + count + 1, a + count + row + 1, a + count + row, a + count);
                Quad(trayFaces, a, a + row, a + row + 1, a + 1);
            }
        }

        void Edge(int a, int b)
        {
            Quad(lidFaces[2], a, b, b + count, a + count);
            Quad(trayFaces, a, b, b + count, a + count);
        }

        for (int j = 0; j < row - 1; j++)
        {
            Edge(j, j + 1);
            Edge(count - row + j + 1, count - row + j);
        }
        for (int i = 0; i < rows - 1; i++)
        {
            Edge((i + 1) * row, i * row);
            Edge(i * row + row - 1, (i + 1) * row + row - 1);
        }

        MeshPart(hinge.transform, "CargoPeel", panel, lidFaces, new[] { materials[0], materials[1], materials[6] });
        MeshPart(parent, "Cargo tray", lining, new[] { trayFaces }, new[] { materials[6] });
    }

    private static void BuildSeatSupport(Transform parent, Vector3 seat, Material stem, Material shoot)
    {
        const float floor = -.209f;
        float underside = seat.y - .006f;
        float height = underside - floor;
        var root = new Vector3(seat.x, floor, seat.z - .09f);
        Stalk("Leaf seat stalk", stem, root, new(0f, height * .54f, -.006f),
            new(0f, height, -.036f), new(.094f, .075f), new(.053f, .065f));
        Stalk("Leaf seat shoot", shoot, root + new Vector3(0f, height * .27f, .014f),
            new(0f, height * .43f, .075f), new(0f, height * .73f - .024f, .192f), new(.044f, .052f), new(.027f, .025f),
            -.15f);

        void Stalk(string name, Material material, Vector3 start, Vector3 middle, Vector3 end,
            Vector2 startRadius, Vector2 endRadius, float tipSlope = 0f)
        {
            const int sides = 8;
            const int segments = 5;
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            for (int ring = 0; ring <= segments; ring++)
            {
                float t = ring / (float)segments;
                Vector3 centre = start + Vector3.Lerp(Vector3.Lerp(Vector3.zero, middle, t), Vector3.Lerp(middle, end, t), t);
                Vector2 radius = Vector2.Lerp(startRadius, endRadius, Mathf.Sqrt(t));
                for (int side = 0; side < sides; side++)
                {
                    float angle = 2f * Mathf.PI * side / sides;
                    float z = radius.y * Mathf.Sin(angle);
                    vertices.Add(centre + new Vector3(radius.x * Mathf.Cos(angle), t * z * tipSlope, z));
                    if (ring == 0) continue;
                    int next = (side + 1) % sides;
                    Quad(faces, (ring - 1) * sides + side, ring * sides + side,
                        ring * sides + next, (ring - 1) * sides + next);
                }
            }
            for (int side = 1; side < sides - 1; side++)
                faces.AddRange(new[] { segments * sides, segments * sides + side + 1, segments * sides + side });
            MeshPart(parent, name, vertices, new[] { faces }, new[] { material });
        }
    }

    private static Texture2D MakeLeafTexture()
    {
        const int size = 256;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float t = y / (size - 1f);
            for (int x = 0; x < size; x++)
            {
                float u = 2f * x / (size - 1f) - 1f;
                float edge = MathF.Abs(u);
                float arch = .22f * edge - .068f * edge * edge;
                float phase = (t - arch) * 11.6f + .06f * MathF.Sin(3.3f * u + 20f * t);
                float distance = MathF.Abs(phase - MathF.Round(phase));
                float vein = Falloff(distance, .014f, .115f) * (.44f + .56f * (1f - edge));
                vein *= 1f - .42f * (1f - Falloff(edge, .86f, 1f)) * Falloff(t, .08f, .18f);
                float rib = Falloff(edge, .009f, .055f - .028f * t) * (1f - .54f * t);
                float rim = (1f - Falloff(edge, .79f, 1f)) * .055f;
                float tone = .043f * MathF.Sin(MathF.PI * t) + .022f * u + .015f * MathF.Sin(5f * t + 2.8f * u);
                pixels[y * size + x] = new Color32(
                    Channel(.32f + tone + .135f * vein + .28f * rib - rim),
                    Channel(.55f + tone + .10f * vein + .135f * rib - rim),
                    Channel(.235f + tone + .035f * vein + .065f * rib - rim * .5f), 255);
            }
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "Banana leaf veins",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;

        static byte Channel(float value) => (byte)(Math.Clamp(value, 0f, 1f) * 255f);
        static float Falloff(float value, float start, float end)
        {
            float t = Math.Clamp((value - start) / (end - start), 0f, 1f);
            return 1f - t * t * (3f - 2f * t);
        }
    }

    private static void BuildLeaf(Transform parent, string name, Vector3 position, Quaternion rotation,
        float width, float length, float lean, float ribDepth, Material[] palette)
    {
        const int rows = 17, columns = 11, oneSide = rows * columns;
        var vertices = new List<Vector3>(oneSide * 2);
        var backside = new List<Vector3>(oneSide);
        var uv = new Vector2[oneSide * 2];
        for (int i = 0; i < rows; i++)
        {
            float t = i / (rows - 1f);
            float belly = Mathf.Sin(Mathf.PI * Mathf.Pow(t, .87f));
            float outline = Mathf.Lerp(.47f, .016f, t) + .75f * Mathf.Max(0f, belly) * (1f - .15f * t);
            for (int j = 0; j < columns; j++)
            {
                float s = j / (columns - 1f);
                float u = 2f * s - 1f;
                float edge = u * u;
                float waviness = Mathf.Sin(t * 21f + u * 2f) * .008f * edge * edge;
                float rib = Mathf.Exp(-49f * edge) * (1f - t) * (1f - t);
                var blade = new Vector3(
                    width * (outline * u * .5f + lean * .12f * t * t),
                    t * length,
                    .028f * (1f - edge) - .055f * t * t + waviness + .003f * rib);
                vertices.Add(position + rotation * blade);
                float thickness = Mathf.Lerp(.009f, .004f, edge) * (1f - .65f * t) + ribDepth * rib;
                backside.Add(position + rotation * (blade - Vector3.forward * thickness));
                uv[i * columns + j] = uv[oneSide + i * columns + j] = new Vector2(s, t);
            }
        }
        vertices.AddRange(backside);

        var face = new List<int>();
        var back = new List<int>();
        for (int i = 0; i < rows - 1; i++)
        {
            int row = i * columns;
            for (int j = 0; j < columns - 1; j++)
            {
                int a = row + j;
                Quad(face, a, a + 1, a + columns + 1, a + columns);
                int b = a + oneSide;
                Quad(back, b, b + columns, b + columns + 1, b + 1);
            }
            Seal(row, row + columns);
            Seal(row + 2 * columns - 1, row + columns - 1);
        }
        for (int j = 0; j < columns - 1; j++)
        {
            Seal(j + 1, j);
            Seal(oneSide - columns + j, oneSide - columns + j + 1);
        }
        MeshPart(parent, name, vertices, new[] { face, back }, palette, uv);

        void Seal(int from, int to) => Quad(back, from, to, to + oneSide, from + oneSide);
    }

    private static Transform BuildWheel(Transform parent, Vector3 position, Material rubber, Material metal, Material leaf)
    {
        var wheel = new GameObject(WheelName) { layer = parent.gameObject.layer };
        wheel.transform.SetParent(parent, false);
        wheel.transform.localPosition = position;
        wheel.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);

        const int segments = 20;
        const int tube = 6;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            for (int j = 0; j < tube; j++)
            {
                float b = j * Mathf.PI * 2f / tube;
                float r = .166f + .024f * Mathf.Cos(b);
                vertices.Add(new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), .024f * Mathf.Sin(b)));
                int nextI = (i + 1) % segments;
                int nextJ = (j + 1) % tube;
                Quad(triangles, i * tube + j, nextI * tube + j, nextI * tube + nextJ, i * tube + nextJ);
            }
        }
        MeshPart(wheel.transform, "Rubber rim", vertices, new[] { triangles }, new[] { rubber });
        Block(wheel.transform, "Spoke", Vector3.zero, new Vector3(.31f, .035f, .034f), metal);
        Block(wheel.transform, "Hub", Vector3.zero, new Vector3(.10f, .087f, .064f), rubber);
        Block(wheel.transform, "BananaHornButton", new Vector3(0f, 0f, -.039f), new Vector3(.077f, .057f, .025f), leaf);
        return wheel.transform;
    }

    private static void BuildPlate(Transform parent, Material ink)
    {
        // The back-facing plate reads ESTONIA from left to right.
        string[] letters =
        {
            "1111110000111101000011111", "1111110000111110000111111",
            "1111100100001000010000100", "0111010001100011000101110",
            "1000111001101011001110001", "1111100100001000010011111",
            "0111010001111111000110001",
        };
        const int letterWidth = 5;
        const float pixel = .011f;
        var points = new List<Vector3>();
        var faces = new List<int>();
        for (int letter = 0; letter < letters.Length; letter++)
        {
            for (int i = 0; i < letters[letter].Length; i++)
            {
                if (letters[letter][i] == '0') continue;
                float x = -.2255f + (letter * (letterWidth + 1) + i % letterWidth) * pixel;
                float y = -.1525f - (i / letterWidth) * pixel;
                int p = points.Count;
                points.Add(new Vector3(x, y, -2.490f));
                points.Add(new Vector3(x + pixel, y, -2.490f));
                points.Add(new Vector3(x + pixel, y - pixel, -2.490f));
                points.Add(new Vector3(x, y - pixel, -2.490f));
                Quad(faces, p, p + 1, p + 2, p + 3);
            }
        }
        MeshPart(parent, "Estonia lettering", points, new[] { faces }, new[] { ink });
    }

    private static string RelativePath(Transform root, Transform child)
    {
        string path = child.name;
        for (var node = child.parent; node != root; node = node.parent) path = node.name + "/" + path;
        return path;
    }

    private static MeshRenderer Block(Transform parent, string name, Vector3 center, Vector3 size,
        Material material, float tilt = 0f)
    {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(block.GetComponent<Collider>());
        block.name = name;
        block.layer = parent.gameObject.layer;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = center;
        block.transform.localScale = size;
        block.transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
        var renderer = block.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    internal static void MeshPart(Transform parent, string name, List<Vector3> vertices, List<int>[] faces,
        Material[] materials, Vector2[] uv = null)
    {
        var part = new GameObject(name) { layer = parent.gameObject.layer };
        part.transform.SetParent(parent, false);
        var mesh = new Mesh { name = name, vertices = vertices.ToArray(), subMeshCount = faces.Length };
        if (uv != null) mesh.uv = uv;
        for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i].ToArray(), i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterials = materials;
    }

    private static void Quad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
        triangles.Add(a);
        triangles.Add(c);
        triangles.Add(d);
    }
}
