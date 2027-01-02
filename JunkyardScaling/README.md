# Junkyard Scaling

**Version 1.2.0**

Junkyard Scaling is a Kerbal Space Program 2 Redux mod that resizes individual parts or an entire craft in the VAB. It can also scale resources, mass, thrust, and other supported part properties.

## Requirements

- Kerbal Space Program 2
- KSP 2 Redux
- SpaceWarp 2

## Install

1. Download and extract the release.
2. Copy the included `JunkyardScaling` folder into the `mods` folder used by SpaceWarp.
3. Confirm `JunkyardScaling.dll` and `swinfo.json` are inside `mods/JunkyardScaling`.
4. Start the game.

## Use

- In the VAB, press **J** or select the Junkyard Scaling app bar button to open the panel.
- With the panel open, **right-click** a part to select it. Left-click remains available for normal building.
- Choose **Part** to scale the selected part or **Assembly** to scale the craft.
- **Scale all attached parts** scales the selected part and attached descendants together. The setting is saved between sessions.
- Enable **Extend Flight Render Distance** under Advanced Settings for scale-aware flight zoom and distant rendering. Zoom uses the largest scaled part and is capped at 50,000 km. The extended far-clip rendering activates outside atmospheres to preserve atmosphere visuals.

## Uninstall

The flight zoom range changes dynamically as scaled parts load and is restored when the extension is disabled or the camera state resets. Redux may save an adjusted `maxDistance` in its camera tweakables, so uninstalling may not restore the original camera values automatically.

If zoom remains unusually far out after uninstall:

1. Close the game and remove the `JunkyardScaling` folder from SpaceWarp's `mods` directory.
2. Open `%USERPROFILE%\AppData\LocalLow\Intercept Games\Kerbal Space Program 2\Global`.
3. Find the camera tweakables JSON files with unusually large `maxDistance` values. Back up any file you are unsure about.
4. Delete only the affected camera tweakables JSON files. Redux recreates their defaults the next time it starts.

Do not delete the entire `Global` folder.

## Scale limits

The configurable part-size range is **0.1 m to 25,000,000 m**. The maximum is experimental; very large parts can exceed KSP 2 or Unity rendering and physics limits.

## Known limitation

Generated fairing shells do not consistently resize with their bases.

## Changelog

### 1.2.0

- Added **Scale all attached parts**, with a saved on/off preference.
- Flight zoom now follows the largest scaled part, with a 50,000 km safety limit.
- Camera render hooks skip clip and culling work while extended rendering is disabled.
- Added camera tweakable cleanup guidance for uninstalling.
