#if DEBUG
using System.Globalization;
using Chassis.Api;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;
using GameConsole = Il2CppScheduleOne.Console;
using GameStringList = Il2CppSystem.Collections.Generic.List<string>;

namespace Bananacar.Debugging;

/// <summary>
/// Debug console commands under <c>bananacar &lt;subcommand&gt;</c>. Console, not hotkeys, so every check can be
/// scripted through the bridge. Entering, leaving and the first-person view stay with Chassis
/// (<c>chassis car enter</c>, <c>chassis exit</c>, <c>chassis view</c>), since they work for every vehicle.
///
/// Both Console.SubmitCommand overloads are patched (string and List&lt;string&gt;): depending on the caller either
/// one fires, and dispatch dedupes per frame and signature so a command never runs twice.
/// </summary>
internal static class DebugConsole
{
    internal const string Word = "bananacar";
    internal const string Usage = "bananacar help, bananacar spawn, bananacar probe 8 1 0";

    private static readonly List<string> Pending = new();
    private static int lastFrame = -1;
    private static string lastSig = "";

    internal static bool TryHandle(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        return Dispatch(raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
    }

    internal static bool TryHandle(GameStringList args)
    {
        if (args == null || args.Count == 0) return false;
        var parts = new string[args.Count];
        for (int i = 0; i < args.Count; i++) parts[i] = args[i];
        return Dispatch(parts);
    }

    private static bool Dispatch(string[] parts)
    {
        if (parts.Length == 0 || !string.Equals(parts[0], Word, StringComparison.OrdinalIgnoreCase)) return false;
        string sig = string.Join(" ", parts);
        if (Time.frameCount == lastFrame && sig == lastSig) return true;
        lastFrame = Time.frameCount;
        lastSig = sig;

        string sub = parts.Length > 1 ? parts[1].ToLowerInvariant() : "help";
        try
        {
            switch (sub)
            {
                case "help":
                    Say("bananacar info                    - registration, Jeremy's listing, the car you sit in");
                    Say("bananacar spawn [code] [metres]   - host: spawns a car ahead of you (default the Bananacar, 7 m)");
                    Say("bananacar probe [s] [gas] [steer] [flip] - drives the car you sit in and measures how smooth it looks;");
                    Say("                                    flip > 0 swaps the steering side every flip seconds (slalom)");
                    Say("bananacar vfx on|off               - switches the banana effects on every Bananacar");
                    Say("bananacar honk                    - honks the car you sit in or the nearest one (confetti check)");
                    Say("bananacar outfit on|body|off|worn|shops|store|storeend|closestore|light|cart|buy|money - wears the banana outfit; body/off shows or hides your avatar;");
                    Say("                                    shops lists who sells each piece");
                    Say("bananacar peel                    - plays the peel-out and exhaust on the car you sit in");
                    break;
                case "info":
                    Info();
                    break;
                case "spawn":
                    Spawn(parts.Length > 2 ? parts[2] : BananacarMod.Code, Arg(parts, 3, 7f));
                    break;
                case "probe":
                {
                    var car = Current();
                    if (car == null || !car.LocalPlayerIsDriver) { Say("probe: sit in the driver seat first ('chassis car enter')"); break; }
                    MelonLoader.MelonCoroutines.Start(JitterProbe.Run(car, Arg(parts, 2, 8f), Arg(parts, 3, 1f), Arg(parts, 4, 0f), Arg(parts, 5, 0f)));
                    Say("probe: started on " + car.vehicleCode);
                    break;
                }
                case "outfit":
                    Outfit(parts.Length > 2 ? parts[2].ToLowerInvariant() : "on");
                    break;
                case "vfx":
                    BananaVfx.Off = parts.Length > 2 && parts[2].Equals("off", StringComparison.OrdinalIgnoreCase);
                    Say("vfx: effects " + (BananaVfx.Off ? "off" : "on"));
                    break;
                case "honk":
                {
                    var car = Current() ?? Nearest();
                    if (car == null) { Say("honk: no vehicle within 15 m"); break; }
                    ChassisApi.Honk(car);
                    Say("honk: asked on " + car.vehicleCode);
                    break;
                }
                case "peel":
                {
                    var car = Current();
                    var vfx = car != null ? car.GetComponent<BananaVfx>() : null;
                    if (vfx == null) { Say("peel: sit in a Bananacar first"); break; }
                    vfx.DebugPeel();
                    Say("peel: played on " + car.vehicleCode);
                    break;
                }
                default:
                    Say("unknown '" + sub + "', try 'bananacar help'");
                    break;
            }
        }
        catch (Exception e)
        {
            BananacarMod.Log.Error("[Console] '" + sig + "' failed: " + e);
            Say("'" + sub + "' failed, see the log");
        }
        FlushToConsole();
        return true;
    }

    // The own avatar is hidden in first person; showing it lets the world camera photograph the clothes.
    private static void Outfit(string mode)
    {
        var player = Player.Local;
        if (player == null) { Say("outfit: no local player"); return; }
        if (mode == "shops")
        {
            foreach (var piece in BananaOutfit.Pieces)
                Say($"outfit: {piece.Id} sold by " + string.Join(", ",
                    S1API.Shops.ShopManager.FindShopsByItem(piece.Id).Select(shop => shop.Name)));
            return;
        }
        if (mode == "worn")
        {
            foreach (var slot in player.Clothing.ItemSlots.ToArray())
                if (slot.ItemInstance != null) Say("outfit: worn " + slot.ItemInstance.ID);
            return;
        }
        // A soft light from the camera's side for screenshots; "light" again removes it.
        if (mode == "light")
        {
            var old = GameObject.Find("Bananacar_PhotoLight");
            if (old != null) { UnityEngine.Object.Destroy(old); Say("outfit: photo light off"); return; }
            var lamp = new GameObject("Bananacar_PhotoLight").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = .9f;
            lamp.transform.rotation = Quaternion.Euler(35f, player.transform.eulerAngles.y + 160f, 0f);
            Say("outfit: photo light on");
            return;
        }
        // Added listings sit at the end of the list.
        if (mode == "storeend")
        {
            foreach (var scroll in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.ScrollRect>())
                scroll.verticalNormalizedPosition = 0f;
            Say("outfit: store scrolled to the end");
            return;
        }
        if (mode is "store" or "closestore")
        {
            var store = UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.UI.Shop.ShopInterface>(true)
                .FirstOrDefault(shop => shop.Listings.ToArray().Any(l => l.Item != null && l.Item.ID == BananaOutfit.Pieces[0].Id));
            if (store == null) { Say("outfit: no store sells the banana shirt"); return; }
            store.SetIsOpen(mode == "store");
            Say($"outfit: {store.ShopName} {(mode == "store" ? "opened" : "closed")}");
            return;
        }
        // Presses the open store's own buttons: each listing's "Add to Cart", then "Purchase".
        if (mode is "cart" or "buy")
        {
            var shop = UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.UI.Shop.ShopInterface>(true)
                .FirstOrDefault(s => s.IsOpen);
            if (shop == null) { Say("outfit: no store is open"); return; }
            if (mode == "cart")
            {
                foreach (var listing in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.UI.Shop.ListingUI>(true))
                {
                    if (listing.Listing?.Item == null || !listing.Listing.Item.ID.StartsWith("doodesch_bananacar")) continue;
                    listing.BuyButton.onClick.Invoke();
                    Say($"outfit: added {listing.Listing.Item.ID}, {listing.Listing.QuantityInCart} in cart");
                }
                return;
            }
            var button = shop.Cart.buyButton;
            if (!button.interactable) { Say("outfit: Purchase is disabled: " + shop.Cart.ProblemText.text); return; }
            button.onClick.Invoke();
            Say("outfit: pressed Purchase");
            return;
        }
        if (mode == "money")
        {
            var money = NetworkSingleton<Il2CppScheduleOne.Money.MoneyManager>.Instance;
            Say("outfit: money " + (money.cashBalance + money.onlineBalance).ToString("F0", CultureInfo.InvariantCulture));
            foreach (var slot in PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance.hotbarSlots.ToArray())
                if (slot.ItemInstance != null) Say($"outfit: holds {slot.ItemInstance.ID} x{slot.Quantity}");
            return;
        }
        // The save's vest and glasses would cover the shirt.
        if (mode == "on")
            foreach (var slot in player.Clothing.ItemSlots.ToArray())
                if (slot.ItemInstance != null && !slot.ItemInstance.ID.StartsWith("doodesch_bananacar")) slot.ClearStoredInstance();
        if (mode == "on")
            foreach (var piece in BananaOutfit.Pieces)
            {
                var item = Il2CppScheduleOne.Registry.GetItem(piece.Id);
                var definition = item?.TryCast<Il2CppScheduleOne.Clothing.ClothingDefinition>();
                if (definition == null) { Say($"outfit: {piece.Id} is not registered"); continue; }
                player.Clothing.InsertClothingItem(new Il2CppScheduleOne.Clothing.ClothingInstance(definition, 1,
                    Il2CppScheduleOne.Clothing.EClothingColor.White));
                Say("outfit: wearing " + piece.Id);
            }
        player.SetThirdPersonMeshesVisibility(mode != "off");
        Say("outfit: avatar " + (mode != "off" ? "shown" : "hidden"));
    }

    private static void Info()
    {
        var manager = NetworkSingleton<VehicleManager>.InstanceExists ? NetworkSingleton<VehicleManager>.Instance : null;
        var prefab = manager != null ? manager.GetVehiclePrefab(BananacarMod.Code) : null;
        Say("info: prefab " + (prefab != null ? "registered" : "missing") + ", Jeremy listing " + (BananacarMod.Listed ? "added" : "not yet"));
        var car = Current() ?? Nearest();
        if (car == null) { Say("info: no vehicle within 15 m"); return; }
        var rb = car.GetComponent<Rigidbody>();
        Say("info: " + car.vehicleCode + " at " + car.transform.position.ToString("F1") + " speed " + car.Speed_Kmh.ToString("F1", CultureInfo.InvariantCulture)
            + " km/h, interpolation " + (rb != null ? rb.interpolation.ToString() : "no body") + ", kinematic " + (rb != null && rb.isKinematic)
            + ", Chassis profile " + (ChassisApi.For(car)?.Code ?? "none") + ", first person " + ChassisApi.FirstPersonActive);
        foreach (var collider in car.GetComponentsInChildren<Collider>(true))
        {
            if (collider == null || collider.TryCast<WheelCollider>() != null) continue;
            var bounds = collider.bounds;
            Say("info: collider " + collider.name + " (" + collider.GetIl2CppType().Name + ") layer " + LayerMask.LayerToName(collider.gameObject.layer)
                + (collider.isTrigger ? " trigger" : "") + (collider.enabled && collider.gameObject.activeInHierarchy ? "" : " off")
                + " centre " + car.transform.InverseTransformPoint(bounds.center).ToString("F2") + " size " + bounds.size.ToString("F2"));
        }
        foreach (var wheel in car.GetComponentsInChildren<Wheel>(true))
        {
            var collider = wheel.wheelCollider;
            if (collider == null) continue;
            Say("info: wheel " + wheel.name + " at " + car.transform.InverseTransformPoint(collider.transform.TransformPoint(collider.center)).ToString("F2")
                + " spring " + collider.suspensionSpring.spring.ToString("F0", CultureInfo.InvariantCulture)
                + " damper " + collider.suspensionSpring.damper.ToString("F0", CultureInfo.InvariantCulture)
                + " side stiffness " + collider.sidewaysFriction.stiffness.ToString("F2", CultureInfo.InvariantCulture));
        }
    }

    private static void Spawn(string code, float metres)
    {
        if (!Il2CppFishNet.InstanceFinder.IsServer) { Say("spawn: only the host spawns vehicles"); return; }
        var player = Player.Local;
        if (player == null) { Say("spawn: no local player"); return; }
        var forward = player.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude < .01f ? Vector3.forward : forward.normalized;
        var at = player.transform.position + forward * metres + Vector3.up * .5f;
        var made = NetworkSingleton<VehicleManager>.Instance.SpawnAndReturnVehicle(code, at, Quaternion.LookRotation(forward), true);
        Say(made != null ? "spawn: " + code + " at " + at.ToString("F1") : "spawn: '" + code + "' was not spawned (unknown code?)");
    }

    internal static LandVehicle Current()
    {
        var player = Player.Local;
        return player != null ? player.CurrentVehicle?.GetComponent<LandVehicle>() : null;
    }

    private static LandVehicle Nearest()
    {
        var player = Player.Local;
        if (player == null || !NetworkSingleton<VehicleManager>.InstanceExists) return null;
        LandVehicle best = null;
        float bestDistance = 15f * 15f;
        foreach (var car in NetworkSingleton<VehicleManager>.Instance.AllVehicles)
        {
            if (car == null) continue;
            float distance = (car.transform.position - player.transform.position).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = car;
        }
        return best;
    }

    private static float Arg(string[] parts, int index, float fallback) =>
        parts.Length > index && float.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;

    internal static void Say(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        BananacarMod.Log.Msg(line);
        Pending.Add("[Bananacar] " + line);
    }

    internal static void FlushToConsole()
    {
        foreach (var line in Pending)
        {
            try { GameConsole.Log(line); }
            catch (Exception e) { BananacarMod.Log.Warning("[Console] could not echo into the game console: " + e.Message); }
        }
        Pending.Clear();
    }

    /// <summary>
    /// Adds the word to <c>Console.Commands</c> so the in-game command list and autocomplete show it. Dispatch stays
    /// with the SubmitCommand prefixes; the private command dictionary is left alone so nothing runs twice.
    /// </summary>
    internal static void EnsureRegistered()
    {
        if (registered) return;
        try
        {
            var list = GameConsole.Commands;
            if (list == null) return;
            registered = true;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && string.Equals(list[i].CommandWord, Word, StringComparison.OrdinalIgnoreCase)) return;
            if (!ClassInjector.IsTypeRegisteredInIl2Cpp<BananacarCommand>()) ClassInjector.RegisterTypeInIl2Cpp<BananacarCommand>();
            list.Add(new BananacarCommand());
            BananacarMod.Log.Msg("[Console] registered 'bananacar' for the command list and autocomplete.");
        }
        catch (Exception e)
        {
            BananacarMod.Log.Warning("[Console] could not register the command (it still works, without autocomplete): " + e.Message);
        }
    }

    private static bool registered;
}

/// <summary>The console list entry; the SubmitCommand prefix normally handles the word before dispatch gets here.</summary>
internal sealed class BananacarCommand : GameConsole.ConsoleCommand
{
    public BananacarCommand(IntPtr ptr) : base(ptr) { }

    public BananacarCommand() : base(ClassInjector.DerivedConstructorPointer<BananacarCommand>())
    {
        ClassInjector.DerivedConstructorBody(this);
    }

    public override string CommandWord => DebugConsole.Word;
    public override string CommandDescription => "Bananacar: spawn, honk and measure the banana. 'bananacar help' lists everything.";
    public override string ExampleUsage => DebugConsole.Usage;

    public override void Execute(GameStringList args)
    {
        try
        {
            string line = DebugConsole.Word;
            if (args != null) for (int i = 0; i < args.Count; i++) line += " " + args[i];
            DebugConsole.TryHandle(line);
        }
        catch (Exception e) { BananacarMod.Log.Warning("[Console] bananacar failed: " + e.Message); }
    }
}

[HarmonyPatch(typeof(GameConsole), nameof(GameConsole.SubmitCommand), new[] { typeof(string) })]
internal static class ConsoleSubmitStringPatch
{
    private static bool Prefix(string args)
    {
        try { return !DebugConsole.TryHandle(args); }
        catch (Exception e) { BananacarMod.Log.Error("[Console] dispatch failed: " + e); return true; }
    }
}

[HarmonyPatch(typeof(GameConsole), nameof(GameConsole.SubmitCommand), new[] { typeof(GameStringList) })]
internal static class ConsoleSubmitListPatch
{
    private static bool Prefix(GameStringList args)
    {
        try { return !DebugConsole.TryHandle(args); }
        catch (Exception e) { BananacarMod.Log.Error("[Console] dispatch failed: " + e); return true; }
    }
}
#endif
