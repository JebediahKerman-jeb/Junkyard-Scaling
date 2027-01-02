# Junkyard Scaling

**Version 1.2.6**

Junkyard Scaling is a KSP 2 Redux mod for resizing parts in the VAB. Scale a single part or an entire craft, then build larger or smaller vehicles with scaled resources and supported part properties.

## Requirements

- Kerbal Space Program 2
- KSP 2 Redux
- SpaceWarp 2

## Install

1. Download and extract the release.
2. Copy the included `JunkyardScaling` folder into your KSP 2 `mods` folder.
3. Check that `JunkyardScaling.dll` and `swinfo.json` are inside `mods/JunkyardScaling`.
4. Start the game.

## Use

- In the VAB, press **J** or select the Junkyard Scaling app bar button to open the panel.
- With the panel open, right-click a part to select it.
- Choose **Part** to scale the selected part or **Assembly** to scale the craft.
- **Scale all attached parts** also scales attached descendants. Its on/off setting is saved between sessions.
- Advanced Settings includes size limits, the VAB size-limit override, hiding VAB scenery, and experimental flight render distance.

The configurable part-size range is **0.1 m to 25,000,000 m**. The upper range is experimental; very large parts can exceed KSP 2 or Unity rendering and physics limits.

## Known limitation

Generated fairing shells are not compatible with scaling yet. Their bases may change size while the generated panels remain stock-sized or become misaligned.

## Camera settings and uninstalling

Flight render distance adjusts camera zoom dynamically for scaled craft and restores the active zoom settings when disabled or when camera state resets. Redux may save an adjusted `maxDistance` value in its camera tweakables, so uninstalling may not restore the original value automatically.

If zoom remains unusually far out after uninstall:

1. Close the game and remove `JunkyardScaling` from the `mods` folder.
2. Open `%USERPROFILE%\AppData\LocalLow\Intercept Games\Kerbal Space Program 2\Global`.
3. Back up the camera tweakables JSON files, then remove only the file with an unusually large `maxDistance` value. Redux recreates its defaults on the next launch.

Do not delete the entire `Global` folder.

## Changelog

### 1.2.6

- Fixed very large part scaling stopping when volume-scaled cost exceeded the game's 32-bit integer limit. Cost now caps at the supported maximum.
- Made resource-storage updates fail independently so a rejected capacity change does not block visual part scaling.

### 1.2.5

- Scaled mining resource rates for drills.
- Fixed scaled intake and mining rates being reset during craft startup.
- Prevented VAB size-slider refreshes from interrupting an active drag.
- Removed the experimental fairing radius adjustment; generated fairing shells remain unsupported.
- Removed temporary mine/converter diagnostic spam from the release build.

