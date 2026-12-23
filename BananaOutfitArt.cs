using Il2CppScheduleOne.Clothing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Bananacar;

/// <summary>
/// Paints the shirt and cap textures and their icons. The game's textures are read at runtime and recoloured, so the mod
/// ships only its own emblem.
/// </summary>
internal static class BananaOutfitArt
{
    private static readonly Color32 Yellow = new(255, 210, 54, 255);
    private static readonly Color32 Trim = new(244, 172, 24, 255);
    private static Texture2D emblem;

    private static Texture2D Emblem => emblem != null ? emblem : emblem = Load("emblem.png", linear: false);

    internal static Texture2D Load(string name, bool linear, bool mips = true)
    {
        using var stream = typeof(BananaOutfitArt).Assembly.GetManifestResourceStream("Bananacar.assets." + name)
            ?? throw new InvalidOperationException($"The embedded {name} is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mips, linear)
        {
            name = "Bananacar_" + name,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4,
        };
        if (!ImageConversion.LoadImage(texture, memory.ToArray()))
            throw new InvalidOperationException($"The embedded {name} could not be read.");
        texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return texture;
    }

    // The shirt on the body atlas: the game's white shirt turned yellow, the banana centred on the chest.
    internal static Texture2D PaintShirt(Texture2D source)
    {
        if (source == null) throw new InvalidOperationException("The T-shirt layer has no texture.");
        const int size = 2048;
        var pixels = Read(source, new Rect(0, 0, source.width, source.height), size, size);
        PaintCloth(pixels);
        Stamp(pixels, size, centreX: .336f, centreY: .19f, width: .135f, quarterTurn: false);
        return Make(pixels, size, "Bananacar_shirt");
    }

    // The cap: plain yellow, the banana on the front panel. That panel lies on its side in the cap's UV layout.
    internal static void PaintCap(SkinnedMeshRenderer[] renderers)
    {
        const int size = 1024;
        var pixels = new Color32[size * size];
        Array.Fill(pixels, Yellow);
        Stamp(pixels, size, centreX: .060f, centreY: .217f, width: .105f, quarterTurn: true);
        var texture = Make(pixels, size, "Bananacar_cap");

        foreach (var renderer in renderers)
        {
            var original = renderer.sharedMaterials;
            var own = new Material[original.Length];
            for (int i = 0; i < original.Length; i++)
            {
                own[i] = new Material(original[i]) { name = "Bananacar_cap", hideFlags = HideFlags.DontUnloadUnusedAsset };
                own[i].SetTexture("_BaseMap", texture);
                own[i].SetTexture("_MainTex", texture);
            }
            renderer.sharedMaterials = own;
        }
    }

    // Shirt and cap keep the game's icon, turned yellow with the banana on it. The sneakers have their own render.
    internal static Sprite Icon(string source, ClothingDefinition definition)
    {
        Texture2D texture;
        if (source == "sneakers") texture = Load("sneaker_icon.png", linear: false, mips: false);
        else
        {
            var original = definition.Icon;
            if (original == null)
            {
                BananacarMod.Log.Warning($"The game's {source} has no icon; the banana one keeps none of its own.");
                return null;
            }
            const int size = 512;
            var pixels = Read(original.texture, original.textureRect, size, size);
            Multiply(pixels, Yellow);
            bool shirt = source == "tshirt";
            Stamp(pixels, size, centreX: .5f, centreY: shirt ? .48f : .45f, width: shirt ? .34f : .26f, quarterTurn: false);
            texture = Make(pixels, size, "Bananacar_icon", mips: false);
        }
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f);
        sprite.name = texture.name;
        sprite.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return sprite;
    }

    // Copies part of a texture the CPU cannot read through a render texture.
    private static Color32[] Read(Texture source, Rect part, int width, int height)
    {
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(source, target, new Vector2(part.width / source.width, part.height / source.height),
                new Vector2(part.x / source.width, part.y / source.height));
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            copy.Apply();
            return copy.GetPixels32().ToArray();
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(copy);
        }
    }

    private static void Multiply(Color32[] pixels, Color32 colour)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            pixels[i] = new Color32((byte)(p.r * colour.r / 255), (byte)(p.g * colour.g / 255),
                (byte)(p.b * colour.b / 255), p.a);
        }
    }

    // The white shirt's grey collar, cuffs and hem would turn olive when tinted, so they are painted amber.
    private static void PaintCloth(Color32[] pixels)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            float light = (p.r + p.g + p.b) / 765f;
            var cloth = Color32.Lerp(Yellow, Trim, Mathf.Clamp01((.945f - light) / .05f));
            pixels[i] = new Color32(cloth.r, cloth.g, cloth.b, p.a);
        }
    }

    // Blends the emblem over the pixels. Centre and width are shares of the texture, centreY counted from the top;
    // quarterTurn turns the emblem a quarter clockwise.
    private static void Stamp(Color32[] pixels, int size, float centreX, float centreY, float width, bool quarterTurn)
    {
        var art = Emblem;
        int side = Mathf.RoundToInt(width * size);
        int left = Mathf.RoundToInt(centreX * size - side / 2f);
        int bottom = Mathf.RoundToInt((1f - centreY) * size - side / 2f);
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            int px = left + x, py = bottom + y;
            if (px < 0 || py < 0 || px >= size || py >= size) continue;
            float u = (x + .5f) / side, v = (y + .5f) / side;
            var top = quarterTurn ? art.GetPixelBilinear(1f - v, u) : art.GetPixelBilinear(u, v);
            if (top.a <= 0f) continue;
            var under = (Color)pixels[py * size + px];
            var mixed = Color.Lerp(under, top, top.a);
            mixed.a = Mathf.Max(under.a, top.a);
            pixels[py * size + px] = mixed;
        }
    }

    private static Texture2D Make(Color32[] pixels, int size, string name, bool mips = true)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, mips)
        {
            name = name,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4,
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return texture;
    }
}
