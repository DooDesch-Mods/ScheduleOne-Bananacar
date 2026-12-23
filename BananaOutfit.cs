using DooDesch.Compat;
using DooDesch.Localization;
using Il2CppScheduleOne.Avatar;
using Il2CppScheduleOne.Clothing;
using Il2CppScheduleOne.Core.Avatar;
using S1API.Items.Clothing;
using S1API.Lifecycle;
using S1API.Shops;
using UnityEngine;
using Il2CppAvatarLayers = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Core.Avatar.AvatarLayer>;
using Object = UnityEngine.Object;
using Registry = Il2CppScheduleOne.Registry;

namespace Bananacar;

/// <summary>
/// The banana shirt, cap and sneakers: clothing items cloned from the game's own, each with its own avatar object, sold
/// wherever the game sells the item it was cloned from. Their colour lives in the textures, so the item colour stays white.
/// </summary>
internal static class BananaOutfit
{
    internal sealed record Piece(string Id, string Source, string Name, string Description);

    internal static readonly Piece[] Pieces =
    {
        new("doodesch_bananacar_shirt", "tshirt", "Banana T-Shirt", "A yellow shirt with a banana."),
        new("doodesch_bananacar_cap", "cap", "Banana Cap", "A yellow cap with a banana."),
        new("doodesch_bananacar_sneakers", "sneakers", "Banana Sneakers", "Far too good for a banana."),
    };

    private static readonly Dictionary<string, AvatarObject> avatarObjects = new();
    private static readonly Dictionary<string, Sprite> icons = new();
    private static GameObject holder;

    internal static void Install()
    {
        GameLifecycle.OnPreLoad += RegisterItems;
        GameLifecycle.OnLoadComplete += Stock;
    }

    // Before the save's items are read, so a saved outfit is found. The registry is rebuilt with every load.
    private static void RegisterItems()
    {
        foreach (var piece in Pieces)
        {
            try { Register(piece); }
            catch (Exception ex) { BananacarMod.Log.Error($"{piece.Id} could not be registered. {ex}"); }
        }
    }

    private static void Register(Piece piece)
    {
        var source = Registry.GetItem(piece.Source)?.TryCast<ClothingDefinition>()
            ?? throw new InvalidOperationException($"The game's {piece.Source} is not in the registry.");

        if (!avatarObjects.TryGetValue(piece.Id, out var avatarObject) || avatarObject == null)
        {
            avatarObject = BuildAvatarObject(piece, source.ClothingAvatarObject);
            avatarObjects[piece.Id] = avatarObject;
        }
        var library = AvatarObjectLibrary._avatarObjects
            ?? throw new InvalidOperationException("The avatar library is not ready.");
        if (!library.ContainsKey(piece.Id)) library.Add(piece.Id, avatarObject);

        if (Registry.GetItem(piece.Id) == null)
        {
            var builder = ClothingItemCreator.CloneFrom(piece.Source)
                ?? throw new InvalidOperationException($"S1API could not clone {piece.Source}.");
            builder.WithBasicInfo(piece.Id, L10n.T(piece.Name), L10n.T(piece.Description), S1API.Items.ItemCategory.Clothing)
                .Build();
        }
        var definition = Registry.GetItem(piece.Id)?.TryCast<ClothingDefinition>()
            ?? throw new InvalidOperationException("The item is missing from the registry after its build.");
        definition.ClothingAvatarObject = avatarObject;
        definition.Colorable = false;
        definition.DefaultColor = EClothingColor.White;
        if (!icons.TryGetValue(piece.Id, out var icon) || icon == null)
            icons[piece.Id] = icon = BananaOutfitArt.Icon(piece.Source, source);
        if (icon != null) GameCompat.Set(definition, icon, "_icon", "Icon");
        BananacarMod.Log.Msg($"Registered {piece.Id}.");
    }

    private static AvatarObject BuildAvatarObject(Piece piece, AvatarObject source)
    {
        if (source == null) throw new InvalidOperationException($"The game's {piece.Source} has no avatar object.");
        if (holder == null)
        {
            // Inactive, so the copies never render or awake where they are.
            holder = new GameObject("Bananacar_Outfit");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
        }
        var copy = Object.Instantiate(source.gameObject, holder.transform);
        copy.name = piece.Id;
        var avatarObject = copy.GetComponent<AvatarObject>()
            ?? throw new InvalidOperationException($"The copy of {piece.Source} has no avatar object.");
        avatarObject._id = piece.Id;
        GameCompat.SetText(avatarObject, piece.Name, "_name", "_localizedName");

        switch (piece.Source)
        {
            case "tshirt": DressShirt(avatarObject); break;
            case "cap": BananaOutfitArt.PaintCap(Renderers(copy)); break;
            default: BananaSneaker.Apply(Renderers(copy)); break;
        }
        return avatarObject;
    }

    private static SkinnedMeshRenderer[] Renderers(GameObject copy)
    {
        var found = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (found.Length == 0) throw new InvalidOperationException($"{copy.name} has no skinned mesh.");
        return found.ToArray();
    }

    // The shirt is painted onto the body, so it gets its own copy of the game's layer with the banana on it.
    private static void DressShirt(AvatarObject avatarObject)
    {
        var layers = avatarObject._layers;
        if (layers == null || layers.Count == 0) throw new InvalidOperationException("The T-shirt has no body layer.");
        var own = new Il2CppAvatarLayers();
        for (int i = 0; i < layers.Count; i++)
        {
            var layer = Object.Instantiate(layers[i]);
            layer.name = $"Bananacar_Shirt_{i}";
            layer.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            layer._texture = BananaOutfitArt.PaintShirt(layer._texture);
            own.Add(layer);
        }
        avatarObject._layers = own;
    }

    // Every shop that sells the game's original sells the banana one next to it.
    private static void Stock()
    {
        foreach (var piece in Pieces)
        {
            try
            {
                var item = S1API.Items.ItemManager.GetItemDefinition(piece.Id);
                if (item == null)
                {
                    BananacarMod.Log.Error($"{piece.Id} is not registered, so no shop sells it.");
                    continue;
                }
                int sold = 0;
                foreach (var shop in ShopManager.FindShopsByItem(piece.Source))
                {
                    if (shop.HasItem(piece.Id) || shop.AddItem(item)) sold++;
                    else BananacarMod.Log.Error($"{shop.Name} did not take {piece.Id}.");
                }
                if (sold == 0) BananacarMod.Log.Error($"No shop sells {piece.Source}, so {piece.Id} cannot be bought.");
                else BananacarMod.Log.Msg($"{piece.Id} is sold in {sold} shop(s).");
            }
            catch (Exception ex) { BananacarMod.Log.Error($"{piece.Id} could not be added to the shop. {ex}"); }
        }
    }
}
