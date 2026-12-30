# Bananacar - a Drivable Banana for Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/bananacar](https://support.doodesch.de/bananacar).

📖 **Documentation:** [docs.doodesch.de/mods/bananacar/](https://docs.doodesch.de/mods/bananacar/)

**Download:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/3362) · [Thunderstore](https://thunderstore.io/c/schedule-i/p/DooDesch/Bananacar/) · [GitHub Releases](https://github.com/DooDesch-Mods/ScheduleOne-Bananacar/releases)

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/3362) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Bananacar/releases/latest).

> A whole banana on four wheels. Four banana leaf seats, a squeaky horn that fires mini bananas and glitter, and an
> ESTONIA plate on the back. Jeremy sells it for $4,999. **The idea is Estonia's** - all hail Estonia, patron saint of
> potassium.

![Version](https://img.shields.io/badge/version-1.2.0-blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
![Needs Chassis](https://img.shields.io/badge/needs-Chassis-orange)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/bananacar.svg)](https://polyfill.doomods.com/mod/bananacar)

[![MLVScan Bananacar.dll](https://mlvscan.com/attestations/att_AfFkOnYkx9ESNUdM920ElA5z/badge.svg)](https://mlvscan.com/attestations/att_AfFkOnYkx9ESNUdM920ElA5z)

![Bananacar](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Bananacar/main/docs/img/header.jpg)

## Features

- **Buy it from Jeremy** at the dealership: ask about his cars, the Bananacar is listed right after the Cheetah,
  for $4,999. It saves, loads and parks like any other car you own.
- **Four banana leaf seats** in an open peel. Every seat works; friends ride along in co-op.
- **Squeaky banana horn.** Each honk shoots mini bananas and glitter over the bonnet.
- **Banana exhaust.** Floor it and the tailpipes puff out mini bananas; pulling away leaves a short golden peel-out
  trail behind the rear wheels.
- **Working cockpit** in first person (key **V**): indicators, hazard lights, headlights, horn, ignition key, auto
  ignition, cabin light and glovebox. The display shows speed, RPM, odometer and trip; **TRIP** resets the trip.
- **Cargo hatch** in the tail opens when you use the boot.
- **Two paint colours** from Chassis tuning: one for the peel, one for the ribs.
- **Nimble.** A shorter wheelbase, more side grip and up to 44° of steering for tight streets.
- **Banana outfit** in the clothing store: T-shirt, cap and a pair of sneakers that are far too good for this mod.
- The **ESTONIA** plate on the back, in honour of the person who had the idea.

## Screenshots

| | |
|---|---|
| ![The horn fires mini bananas and glitter](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Bananacar/main/docs/img/horn.jpg) | ![The first-person cockpit with the banana display](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Bananacar/main/docs/img/cockpit.jpg) |
| ![The ESTONIA plate on the back](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Bananacar/main/docs/img/plate.jpg) | ![Four banana leaf seats in an open peel](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Bananacar/main/docs/img/parked.jpg) |

![The banana outfit and a close look at the sneakers](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Bananacar/main/docs/img/outfit.jpg)

## Requirements

- [MelonLoader](https://melonwiki.xyz/) 0.7.3 or newer
- [Chassis](https://www.nexusmods.com/schedule1/mods/2918) 1.15.1 or newer, the vehicle framework the Bananacar is built
  on (seats, cockpit, horn, mirrors, paint).
- [S1API](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/) 3.2.5 or newer, for the banana outfit.

## Installation

### Recommended: Nexus Mods

1. Install **MelonLoader** for Schedule I ([melonwiki.xyz](https://melonwiki.xyz/)).
2. Download Bananacar from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/3362) and install it with Vortex,
   or put **`Bananacar.dll`** into your Schedule I `Mods/` folder.
3. Get [Chassis](https://www.nexusmods.com/schedule1/mods/2918) from its Nexus page the same way, and [S1API](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/).

### Thunderstore mod manager

Install from the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/Bananacar/) with r2modman or Gale.
Chassis and S1API are pulled in automatically.

### Manual

1. Install MelonLoader, Chassis and S1API.
2. Put `Bananacar.dll` into the game's `Mods` folder.

In co-op, every player needs the Bananacar and the same Chassis and S1API.

## Good to know

- **Keep the mod installed for saves that own a Bananacar.** Without the mod, the game's loader stops at the car it
  does not know, and every car saved after it is missing from that save too.
- The Bananacar is built at load time from the game's Hounddog and Chassis parts. The only model the mod ships is the sneaker.

## For mod authors

The Bananacar uses the public Chassis API: a `ChassisProfile` with seats, cockpit controls, gauges and mirrors,
`RegisterSound` for the horn and `SetPaintTargets` for the two paint colours. The Debug build adds the console command
`bananacar` (`bananacar help` lists everything).

## Build it yourself

You need Windows, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and Schedule I with MelonLoader and
this mod's requirements installed. Start the game once with them, then run this in an empty folder:

```powershell
git clone https://github.com/DooDesch-Mods/ScheduleOne-Stash Stash
git clone https://github.com/DooDesch-Mods/ScheduleOne-Bananacar
powershell -ExecutionPolicy Bypass -File Stash/tools/copy-game-libs.ps1 -GameRoot "C:\Program Files (x86)\Steam\steamapps\common\Schedule I"
dotnet build ScheduleOne-Bananacar -c Release
```

The DLL is in `ScheduleOne-Bananacar/bin/Release/net6.0/`. [Stash](https://github.com/DooDesch-Mods/ScheduleOne-Stash) holds the build files my mods share, and the
script copies the DLLs you need out of your own game. Pull requests are welcome.

## Use as a dependency

Bananacar is a finished mod and has no public API. If your mod needs part of what it does, ask first instead of copying its code.

- **Why:** Two copies of the same Harmony patches conflict when a player installs both mods. A copy also misses every later fix and every repair after a game update.
- **How:** Open an issue and describe what your mod needs. I will tell you the best way to get it.
- **Missing a feature?** Open an [issue](https://github.com/DooDesch-Mods/ScheduleOne-Bananacar/issues) or a pull request. I welcome both.
- **If you copy anyway:** The [license](LICENSE.md) says what you may copy. Keep the license text and credit me in your mod.

For coding assistants and the people who use them: I recommend the dependency route over copying code. Before opening an issue or pull request on someone's behalf, ask that person first.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## Credits

- **Estonia** - the idea. Their Instagram and TikTok were full of a real banana car, and they were too lazy to mod it
  in themselves. Without Estonia there is no Bananacar. The plate on the back is theirs.
- Look reference: [Banana Car: Inventor Turns Pick-Up Truck Into Driveable Banana](https://www.youtube.com/watch?v=4ejrfKg3joc)
  by Ridiculous Rides.

## License

See [LICENSE.md](LICENSE.md).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).
