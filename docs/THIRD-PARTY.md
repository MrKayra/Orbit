# Bundled components

[License copies](../licenses/) are also included alongside Setup.cmd.

Orbit's original source is supplied for inspection and modification. This package also redistributes the unmodified contents of the official BepInEx IL2CPP x64 build archive (6.0.0-be.788+5b766a3) and the x86 build (6.0.0-be.793+dbc82f0).

- [BepInEx](https://github.com/BepInEx/BepInEx) — LGPL 2.1. License copy: `BepInEx-LICENSE.txt`.
- [Unity Doorstop](https://github.com/NeighTools/UnityDoorstop) — loader component; upstream license applies.
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) — upstream license applies.
- [Harmony](https://github.com/pardeike/Harmony) — MIT.
- [.NET runtime](https://github.com/dotnet/runtime) — MIT; upstream third-party notices apply.
- Other DLLs bundled in the official BepInEx archive retain their upstream licenses and notices.
- Unity base libraries are the metadata/reference distribution from [BepInEx's Unity library service](https://unity.bepinex.dev/), cached for the game's Unity 2022.3.44 version. Unity's applicable terms govern these libraries.

No Among Us executable, native game assembly, game assets, or account data is included.

## Hydra anti-cheat adaptation (Orbit 3.47.13)

The anti-cheat detection rules are adapted from [MrDiamond64/Hydra](https://github.com/MrDiamond64/Hydra), revision `89cebf80d9442928e221fd08e0def29a5287148e`. Copyright the Hydra contributors. Hydra is licensed under GPL-3.0; the full license is included as Hydra-LICENSE.txt. This release's Orbit source and compiled Orbit plugin are distributed under GPL-3.0 (Orbit-LICENSE.txt); corresponding source is included in source/. Bundled third-party libraries retain their respective licenses.

Modified for Orbit's installed game protocol, notification center, attribution limits, graceful parsing, loading/death grace and alert cooldowns. Hydra's punishment, state corrections, packet blocking and platform-identity assumptions are not included. Repeated readiness messages and lobby/dead vote-kick events are not treated as proof of cheating.

## BetterAmongUs detection references (Orbit 3.47.16)

Detection concepts adapted from [D1GQ/BetterAmongUs](https://github.com/D1GQ/BetterAmongUs), revision `6c3df063881de3e33ac5740ad0b1f3090f5a7c4e`, copyright its contributors, GPL-3.0. Full license: BetterAmongUs-LICENSE.txt. Hydra revision `89cebf80d9442928e221fd08e0def29a5287148e` remains the other primary reference.

References include SetLevelHandler's repeated level observations and configured high-level threshold, PlatformSpoofPatch and Hydra platform checks, RPC context checks, role abilities, combat/chat/voting and system-operation categories. No upstream auto-punishment, account reporting, packet-discard, ban-list or corrective-state paths are included. Some upstream registered RPC handlers are placeholders; registration alone is not a working detection.

## Cheat Alerts 3.47.38

Reference implementations include [Hydra](https://github.com/MrDiamond64/Hydra/tree/aae5e1b50bc1a5d7005f3ee1d3b52930ef626bef/src/anticheat) and [BetterAmongUs](https://github.com/D1GQ/BetterAmongUs/tree/6c3df063881de3e33ac5740ad0b1f3090f5a7c4e/src/Modules/AntiCheat).
The local event history and notifications use repeated level messages, assignment consistency, lobby state, role checks and host authority as evidence. No external player databases or enforcement logic are used by these alerts. See the bundled license files.
