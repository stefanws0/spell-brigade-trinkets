# Spell Brigade: Trinkets

A BepInEx 6 (IL2CPP) mod for The Spell Brigade that adds seven timed-buff and bonus pickups. The player-facing description is in [thunderstore/README.md](thunderstore/README.md).

## How it works

- **Host decides** (`Game/HostDirector.cs`): watches elite kills without patching (`Game/EliteWatcher.cs` reads `Enemy.AllEnemies`), spawns map trinkets on the game's own free-spot grid (`PickupSpawner.mapPositionProvider`), and notices when any wizard walks over an orb.
- **Effects** (`Game/Effects.cs`): timed buffs go through the game's `BuffApplier.ApplyStatBuff` / `ApplyInvincibilityBuff` (the networked path the game's "super pickups" use). The game can't extend a running buff, so extra time is applied as a chain of pieces (`Core/BuffLedger.cs`). Lucky Clover adds a `Rerolls` stat modifier on the picker's machine, and Gold Pouch calls `LocalPlayer.AddGold` on every machine.
- **Sync** (`Game/Net.cs`): one Netcode named message, host to clients, plain text (`Core/Messages.cs`). The orb list is resent every 2 s.
- **Look**: orbs are camera-facing sprites (`Game/OrbRenderer.cs`, art in `Assets/`, drawn by `tools/make_trinket_icons.py`), the HUD is its own canvas (`Game/BuffHud.cs`), and the glow is a ground sprite (`Game/WizardGlow.cs`). No Harmony patches.

## Build

```
dotnet build src/SpellBrigadeTrinkets -c Release            # needs the game's BepInEx interop, see GamePaths.props.user.example
dotnet build src/SpellBrigadeTrinkets -c Release -t:Package # dist/SpellBrigadeTrinkets-<version>.zip
dotnet test tests/SpellBrigadeTrinkets.Tests                # pure logic, no game needed
```
