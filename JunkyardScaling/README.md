# Junkyard Scaling

**Version 1.1.0**

Junkyard Scaling is a KSP 2 Redux mod that resizes individual parts or an entire craft in the VAB. It can also scale resources, dry mass, thrust, decoupler impulse, aerodynamic lift and other supported part properties.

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
- Choose **Part** to resize the selected part, or **Assembly** to resize the entire craft.
- Use the size controls to enter a size or make step changes. Additional limits and options are under Advanced Settings.

What if you typed **MOAR** into the scale box?

## Scale limits

The hard size range is **0.1 m to 25,000,000 m**. The 25,000,000 m ceiling is experimental and has no practical use in normal play. KSP 2 and Unity can clip, cull, or struggle with parts far below that size, performance and rendering are not guaranteed at extreme scales. (I will NOT take responsibility for any PCs hunting you down after you use that scale)

## Known limitations

- Parts can still disappear at extreme camera distances. Attempts at fixing this have been made, but they resulted in either Kerbin's atmosphere disappearing or camera clipping consuming Kerbin.
- Fairings still don't work

## Changelog for v1.1.0

- CoM, CoP, CoT markers, and the part offset/rotate gizmo now follow craft scaling.
- Added MOAR part module support, for example solar panel EC generation, light cast distance, better thrust scaling...
- Updated scale limits. The 25,000,000 m hard ceiling remains experimental.
- Removed legacy buttons from Junkyard Scaling UI.
- Added an option to disable the VAB from rendering and remove camera constraints.
- Multiple bugfixes. However, I can guarantee that some remain....  