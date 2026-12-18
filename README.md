# Mage Tower

A third-person action prototype about a mage who blinks around and throws spells. Built in Unity 6 with URP and the Input System.

The focus so far has been on game feel and on code that is easy to extend: a short-range blink that has to feel instant, a camera that never snaps, and a spell system where new spells are assets, not code.

## What's in it

- **Movement**: `CharacterController` motor with acceleration, coyote time, a jump buffer and variable jump height.
- **Blink**: a ~0.1 s teleport with charges and a mana cost. The destination comes from a capsule cast, so it stops short of walls, climbs low ledges and follows ramps. A blink that can't happen costs nothing.
- **Camera**: orbit camera that follows a smoothed point, stretches its smoothing during the blink and pulls in on collision faster than it lets go. Every setting lives in a `CameraSettings` asset and most can be changed in game.
- **Spells**: data-driven. A `SpellDefinition` asset combines a delivery (projectile, beam, cone, channeled or not) with a list of effects (damage, knockback, burn, area burst, slow/freeze, difficult terrain). Upgrades plug in through `ISpellModifier`.
- **Spell crafting**: press Q, then pick three components (Fire, Wind, Arcane, Ice, Earth). Order matters: the first gives the form, the second the element and base damage, the third the special effect, so five components make 125 spells. Effects adapt to the form: difficult terrain is a circle under a projectile, a strip along a beam and an imprint of a cone.
- **Shield**: hold to raise a dome that blocks projectiles and beams from the front, paid with mana and its own health. Raise it just before a shot lands and it goes back where it came from. A practice turret fires at you to try it.
- **Enemies**: casters that patrol, chase, keep their distance and fire spell assets, always with a visible warning before the shot. The decisions live in a plain C# state machine (`EnemyBrain`) that the tests drive directly. Turrets are the same enemy with movement off. Enemies move on a NavMesh, and spells never hurt allies of their caster.
- **Arena**: a round arena with cover, three waves and a victory screen. Dying retries the current wave.
- **Levels**: a `MageConfig` asset per scene sets health, mana, movement, blink and spells, and can be carried from one scene to the next.
- **UI**: uGUI HUD (health, mana, blink charges, crosshair, active spell) and a main menu with options.

## Controls

| Action | Keyboard / mouse | Gamepad |
| --- | --- | --- |
| Move | WASD / arrows | Left stick |
| Look | Mouse | Right stick |
| Jump | Space | South |
| Blink | Left Shift / right click | East / RB |
| Shield (hold) | E | LT |
| Cast | Left click | RT |
| Craft spell | Q, then 1-5 three times | LB, then d-pad / Y three times |
| Pick spell | 1-4 | D-pad left/right |
| Camera options | Tab / F1 | Start |
| Release cursor | Escape | |

## Getting started

1. Install Git LFS (the mage model is stored with it), then clone the repo.
2. Open the project with Unity **6000.6.11f1**.
3. Run **Mage Tower > Create Prototype Scene** and press Play. **Mage Tower > Create Arena Scene** builds the wave arena. **Mage Tower > Create Main Menu Scene** and **Mage Tower > Add Game Scenes to Build Profiles** set up a playable build.

The editor tools generate scenes, prefabs and default spell assets once. After that the assets are the source of truth and the generator never overwrites them without asking.

## Tests

Open **Window > General > Test Runner**:

- **EditMode**: health and mana pools, level configs, the player locator, spell damage, stats and allegiance, spell crafting, slows and difficult terrain shapes, the enemy state machine and wave progress.
- **PlayMode**: the blink against walls and ledges, the motor, projectiles against thin walls at large time steps, the shield (blocking, parry, breaking), and enemies that warn before firing, need line of sight and shoot past allies.

`.github/workflows/tests.yml` runs both suites on GitHub Actions with [GameCI](https://game.ci). It needs a Unity license in the repository secrets, so for now it only runs by hand (Actions > Tests > Run workflow).

## Project layout

```
Assets/_Project/
  Scripts/    runtime code (MageTower.Runtime)
  Editor/     scene/prefab generators and import settings (MageTower.Editor)
  Tests/      EditMode and PlayMode tests
  Spells/     spell assets
  Prefabs/    mage, camera, HUD, targets, spells, enemies
  Art/Mage/   mage model and animator
Tools/Blender/  script that builds the mage model
```

Code, assets and object names are in English; the text the player sees in game is in Spanish.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for how the pieces fit together.
