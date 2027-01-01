# Junkyard Scaling

**Version 1.1.6**

Junkyard Scaling is a KSP 2 Redux mod for resizing individual parts or an entire craft in the VAB. It can also scale resources, dry mass, thrust, decoupler impulse, aerodynamic lift, and other supported part properties.

## Requirements

- Kerbal Space Program 2
- KSP 2 Redux
- SpaceWarp 2

## Install

1. Download and extract the release.
2. Copy the included `JunkyardScaling` folder into the `mods` folder used by SpaceWarp.
3. Make sure `JunkyardScaling.dll` and `swinfo.json` are inside `mods/JunkyardScaling`.
4. Start the game.

## Use

- In the VAB, press **J** or select the Junkyard Scaling app bar button to open the menu.
- With the menu open, **right-click** a part to select it for scaling. Left-click still works normally for building.
- Choose **Part** to resize the selected part, or **Assembly** to resize the craft.
- Use the size controls to enter a size or make step changes. Additional limits and options are under Advanced Settings.

What if you typed **MOAR**?

## Scale limits

The hard part-size range is **0.1 m to 25,000,000 m**. The 25,000,000 m ceiling is experimental and has no practical use in normal play. KSP 2 and Unity can clip, cull, or struggle with parts far below that size.

The flight camera can extend part rendering range up to **50,000 km** when the camera is outside an atmosphere. This limit controls camera visibility; it does not change the part-size limit.

## Known limitation

Generated fairing shells do not consistently resize with their bases.

## Changelog

### 1.1.6

- Added atmosphere-aware distant rendering, extending the camera range above the atmosphere while keeping the normal range near the surface.
- Increased the extended rendering cap to 50,000 km.
- Clear destroyed parts from the scaled-part camera registry so obsolete scale data does not keep the render range elevated.
- Retained the part and assembly scaling, resources, mass, thrust, markers, and gizmo improvements from 1.1.0.

### 1.1.0

- Fixed the offset gizmo size on scaled parts.
- CoM, CoP, and CoT markers now follow craft scaling, including changes made in Part mode.
- Aerodynamic lift and control authority use area-based scaling.
- Updated scale limits and advanced settings. The 25,000,000 m hard ceiling remains experimental.

