using DooDesch.Localization;
using Chassis.Api;
using DooDesch.Compat;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.NPCs.CharacterClasses;
using Il2CppScheduleOne.Vehicles;
using MelonLoader;
using UnityEngine;
using ChoiceList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Dialogue.DialogueChoiceData>;
using NetworkObject = Il2CppFishNet.Object.NetworkObject;
using Object = UnityEngine.Object;

[assembly: MelonInfo(typeof(Bananacar.BananacarMod), "Bananacar", DooDesch.ModVersion.Current, "DooDesch", "https://github.com/DooDesch-Mods/ScheduleOne-Bananacar")]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: MelonAdditionalDependencies("Chassis", "S1API")]

namespace Bananacar;

public sealed class BananacarMod : MelonMod
{
    internal const string Code = "doodesch_bananacar";
    internal const string Horn = "bananacar_squeak";
    private const string DonorCode = "hounddog";
    private const string ChoiceId = "doodesch_bananacar_dealer";
    private static LandVehicle prefab;
    private static bool reportedMissingLink;
    private static bool reportedListing;
    internal static MelonLogger.Instance Log { get; private set; }
    internal static bool Listed => reportedListing;

    public override void OnInitializeMelon()
    {
        Log = LoggerInstance;
        Log.Msg("Bananacar idea by Estonia.");
        BananaVfx.Install(HarmonyInstance);
        BananaOutfit.Install();
    }

#if DEBUG
    public override void OnUpdate() => Debugging.DebugConsole.EnsureRegistered();
#endif

    // The released S1API has no custom vehicle type registry (proposed in ifBars/S1API#409; this patch goes once
    // that ships). It runs before the save loads vehicles.
    [HarmonyPatch(typeof(VehicleManager), nameof(VehicleManager.Awake))]
    private static class VehicleRegistration
    {
        private static void Postfix(VehicleManager __instance)
        {
            try
            {
                var existing = __instance.GetVehiclePrefab(Code);
                if (existing != null)
                {
                    if (existing != prefab) Log.Error($"Vehicle code {Code} is in use. Bananacar registration skipped.");
                    return;
                }

                var spawnables = InstanceFinder.NetworkManager?.SpawnablePrefabs;
                if (spawnables == null) throw new InvalidOperationException("FishNet spawnable prefabs are unavailable.");

                if (prefab == null) prefab = BuildPrefab(__instance);
                var networkObject = prefab.GetComponent<NetworkObject>();
                int count = spawnables.GetObjectCount();
                bool registered = false;
                for (int i = 0; i < count; i++)
                {
                    if (spawnables.GetObject(true, i) != networkObject) continue;
                    registered = true;
                    break;
                }
                if (!registered) spawnables.AddObject(networkObject);

                __instance.VehiclePrefabs.Add(prefab);
                Log.Msg($"Registered {Code} with FishNet prefab ID {networkObject.PrefabId}.");
            }
            catch (Exception ex)
            {
                Log.Error($"Registration failed for {Code}. Bananacar is unavailable. {ex}");
            }
        }
    }

    private static LandVehicle BuildPrefab(VehicleManager manager)
    {
        var donor = manager.GetVehiclePrefab(DonorCode);
        if (donor == null) throw new InvalidOperationException($"Missing donor prefab {DonorCode}.");

        var staging = new GameObject("BananacarStaging");
        staging.SetActive(false);
        GameObject clone = null;
        try
        {
            clone = Object.Instantiate(donor.gameObject, staging.transform, false);
            clone.SetActive(false);
            clone.transform.SetParent(null, false);
            clone.name = "Bananacar";
            var car = clone.GetComponent<LandVehicle>();
            if (clone.GetComponent<NetworkObject>() == null)
                throw new InvalidOperationException("The donor clone has no FishNet NetworkObject.");

            car.vehicleCode = Code;
            // 0.4.7 has the string field vehicleName, 0.4.8 a LocalizedString behind the VehicleName getter.
            if (!GameCompat.SetVehicleName(car, "Bananacar"))
                Log.Warning("Could not set the Bananacar's display name; the game's default name shows.");
            car.vehiclePrice = 4999f;
            car.TopSpeed = Mathf.Min(car.TopSpeed, 18f);
            BananaHandling.Fit(car);
            var profile = BananaBody.Fit(car);
            BananaVfx.Attach(clone);
            ChassisApi.RegisterSound(Horn, MakeHorn());
            ChassisApi.SetPaintTargets(Code, PaintPeel);
            ChassisApi.Register(profile);

            Object.DontDestroyOnLoad(clone);
            return car;
        }
        catch
        {
            if (clone != null) Object.Destroy(clone);
            throw;
        }
        finally
        {
            Object.Destroy(staging);
        }
    }

    private static IEnumerable<PaintTarget> PaintPeel(LandVehicle car)
    {
        foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.name is not ("Peel" or "CargoPeel")) continue;
            yield return new PaintTarget(renderer, 0);
            yield return new PaintTarget(renderer, 1, secondary: true);
        }
    }

    private static AudioClip MakeHorn()
    {
        const int rate = 22050;
        const int pulse = rate / 6;
        const int gap = rate / 15;
        var samples = new float[pulse * 2 + gap];
        for (int note = 0; note < 2; note++)
        {
            float phase = 0f;
            for (int i = 0; i < pulse; i++)
            {
                float t = (float)i / (pulse - 1);
                float frequency = (note == 0 ? 420f : 630f) + 360f * t - 420f * t * t;
                phase += 2f * Mathf.PI * frequency / rate;
                float envelope = Mathf.Min(t * 18f, 1f) * (1f - t);
                samples[note * (pulse + gap) + i] = 0.53f * envelope *
                    (Mathf.Sin(phase) + 0.28f * Mathf.Sin(phase * 3f) + 0.13f * Mathf.Sin(phase * 5f));
            }
        }
        var clip = AudioClip.Create(Horn, samples.Length, 1, rate, false);
        if (clip == null || !clip.SetData(samples, 0))
            throw new InvalidOperationException("Could not initialise the Bananacar horn clip.");
        return clip;
    }

    // Adds the Bananacar to Jeremy's "view more options" list. The released S1API cannot add NPC dialogue choices
    // (proposed in ifBars/S1API#407; this patch goes once that ships).
    [HarmonyPatch(typeof(ControlledDialogueHandler), nameof(ControlledDialogueHandler.ModifyChoiceList))]
    private static class Dealership
    {
        private static void Postfix(ControlledDialogueHandler __instance, ref ChoiceList existingChoices)
        {
            try
            {
                var salesman = __instance.TryCast<DialogueHandler_VehicleSalesman>();
                if (salesman == null || existingChoices == null || prefab == null) return;
                var manager = NetworkSingleton<VehicleManager>.Instance;
                var registered = manager?.GetVehiclePrefab(Code);
                if (registered == null || registered.Pointer != prefab.Pointer) return;

                int anchor = -1;
                for (int i = 0; i < existingChoices.Count; i++)
                {
                    var choice = existingChoices[i];
                    if (choice == null) continue;
                    if (string.Equals(choice.ChoiceLabel, Code, StringComparison.OrdinalIgnoreCase)) return;
                    if (string.Equals(choice.ChoiceLabel, "cheetah", StringComparison.OrdinalIgnoreCase)) anchor = i;
                }
                if (anchor < 0) return;

                var baseChoice = existingChoices[anchor];
                var link = DialogueHandler.ActiveDialogue?.GetLink(baseChoice.Guid);
                if (link == null || salesman.Salesman == null || salesman.Salesman.Listings == null)
                {
                    if (!reportedMissingLink)
                        Log.Error($"Jeremy's listing data or Cheetah dialogue link is missing. {Code} is unavailable at the dealership.");
                    reportedMissingLink = true;
                    return;
                }
                reportedMissingLink = false;

                var listings = salesman.Salesman.Listings;
                bool hasListing = false;
                for (int i = 0; i < listings.Count; i++)
                {
                    if (!string.Equals(listings[i]?.vehicleCode, Code, StringComparison.OrdinalIgnoreCase)) continue;
                    hasListing = true;
                    break;
                }
                if (!hasListing) listings.Add(new Jeremy.DealershipListing { vehicleCode = Code });

                // CreateTempLink (0.4.7) became CreateRuntimeLink with node labels (0.4.8); the link list itself is
                // the same in both, so the link is added to it directly.
                salesman.tempLinks.Add(new NodeLinkData
                {
                    BaseDialogueOrBranchNodeGuid = link.BaseDialogueOrBranchNodeGuid,
                    BaseChoiceOrOptionGUID = ChoiceId,
                    TargetNodeGuid = link.TargetNodeGuid,
                });
                existingChoices.Insert(anchor + 1, new DialogueChoiceData
                {
                    Guid = ChoiceId,
                    ChoiceLabel = Code,
                    ChoiceText = L10n.T("The Bananacar (<PRICE>)"),
                    ShowWorldspaceDialogue = baseChoice.ShowWorldspaceDialogue,
                });
                if (!reportedListing) Log.Msg($"Jeremy offers {Code} for $4,999.");
                reportedListing = true;
            }
            catch (Exception ex)
            {
                Log.Error($"Could not offer {Code} in Jeremy's dialogue. {ex}");
            }
        }
    }
}
