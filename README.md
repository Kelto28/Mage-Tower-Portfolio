# Mage Tower

A third-person action prototype about a mage who blinks around and throws spells. Built in Unity 6 with URP and the Input System.

The focus so far has been on game feel and on code that is easy to extend: a short-range blink that has to feel instant, a camera that never snaps, and a spell system where new spells are assets, not code.

## What's in it

- **Movement**: `CharacterController` motor with acceleration, coyote time, a jump buffer and variable jump height.
- **Blink**: a ~0.1 s teleport with charges and a mana cost. The destination comes from a capsule cast, so it stops short of walls, climbs low ledges and follows ramps. A blink that can't happen costs nothing.
- **Camera**: orbit camera that follows a smoothed point, stretches its smoothing during the blink and pulls in on collision faster than it lets go. Every setting lives in a `CameraSettings` asset and most can be changed in game.
- **Spells**: data-driven. A `SpellDefinition` asset combines a delivery (projectile, beam, channeled beam) with a list of effects (damage, knockback). Upgrades plug in through `ISpellModifier`.
- **Levels**: a `MageConfig` asset per scene sets health, mana, movement, blink and spells, and can be carried from one scene to the next.
- **UI**: uGUI HUD (health, mana, blink charges, crosshair, active spell) and a main menu with options.

## Controls

| Action | Keyboard / mouse | Gamepad |
| --- | --- | --- |
| Move | WASD / arrows | Left stick |
| Look | Mouse | Right stick |
| Jump | Space | South |
| Blink | Left Shift / right click | East / RB |
| Cast | Left click | RT |
| Pick spell | 1-4 | D-pad left/right |
| Camera options | Tab / F1 | Start |
| Release cursor | Escape | |

## Getting started

1. Install Git LFS (the mage model is stored with it), then clone the repo.
2. Open the project with Unity **6000.6.11f1**.
3. Run **Mage Tower > Create Prototype Scene** and press Play. **Mage Tower > Create Main Menu Scene** and **Mage Tower > Add Game Scenes to Build Profiles** set up a playable build.

The editor tools generate scenes, prefabs and default spell assets once. After that the assets are the source of truth and the generator never overwrites them without asking.

## Tests

Open **Window > General > Test Runner**:

- **EditMode**: health and mana pools, level configs, the player locator, spell damage and stats.
- **PlayMode**: the blink against walls and ledges, the motor, and projectiles against thin walls at large time steps.

`.github/workflows/tests.yml` runs both suites on GitHub Actions with [GameCI](https://game.ci). It needs a Unity license in the repository secrets, so for now it only runs by hand (Actions > Tests > Run workflow).

## Project layout

```
Assets/_Project/
  Scripts/    runtime code (MageTower.Runtime)
  Editor/     scene/prefab generators and import settings (MageTower.Editor)
  Tests/      EditMode and PlayMode tests
  Hechizos/   spell assets
  Prefabs/    mage, camera, HUD, targets, spells
  Art/Mago/   mage model and animator
Tools/Blender/  script that builds the mage model
```

Asset and GameObject names are in Spanish; the code is in English.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for how the pieces fit together.
