# Architecture

The runtime code is a single assembly, `MageTower.Runtime`, split into folders by feature. A few rules hold everywhere:

- **Gameplay doesn't know about presentation.** Components like `Health`, `BlinkAbility` and `SpellCaster` raise C# events. The HUD, the camera, `BlinkFeedback` and `MageAnimationDriver` listen or read state, and never change the game.
- **Tuning lives in data.** Camera settings, spells and per-level mage setups are ScriptableObjects, so designers change them without touching code.
- **Prefabs don't reference each other.** The camera, HUD and menus find the player through `PlayerLocator` and the camera through `Camera.main`, so any prefab can be dropped into any scene.
- **Input goes through an interface.** Gameplay reads `IPlayerInput`; `PlayerInputReader` is the real implementation and tests use a fake.

## Overview

```mermaid
flowchart LR
    subgraph Input
        PIR[PlayerInputReader] -.implements.-> IPI[[IPlayerInput]]
    end

    subgraph Mage
        Motor[MageMotor]
        Blink[BlinkAbility]
        Caster[SpellCaster]
        HP[Health]
        MP[Mana]
    end

    IPI --> Motor
    IPI --> Blink
    IPI --> Caster
    Blink -- BeginExternalMotion --> Motor
    Blink -- TryConsume --> MP
    Caster -- TryConsume --> MP

    subgraph Spells
        Def[SpellDefinition]
        Del[SpellDelivery]
        Eff[SpellEffect]
    end

    Caster --> Def
    Def --> Del
    Def --> Eff
    Eff -- IDamageable --> HP

    subgraph Presentation
        Cam[ThirdPersonCamera]
        HUD[PlayerHud / SpellHud]
        FX[BlinkFeedback]
    end

    Blink -. BlinkStarted/Ended .-> Cam
    Blink -. events .-> FX
    HP -. Changed .-> HUD
    MP -. Changed .-> HUD
    Caster -. SpellCast .-> HUD

    subgraph Levels
        Setup[LevelSetup]
        Config[MageConfig]
        Loader[LevelLoader]
    end

    Loader -- pending config --> Setup
    Setup -- ApplyTo --> Mage
    Config --> Setup
```

Solid arrows are calls; dotted arrows are events or reads.

## Player

`MageMotor` owns the `CharacterController`. It reads movement and jump from `IPlayerInput` relative to the camera. Abilities that need to move the mage themselves call `BeginExternalMotion`, set the position each frame, and hand back an exit velocity with `EndExternalMotion`, so momentum carries through.

`BlinkAbility` is the main user of that API. It resolves a destination before committing to anything (capsule cast, ledge assist, ground snap, back-off if it doesn't fit), and only then spends mana and a charge. A blink that fails costs nothing.

## Stats

`ResourcePool` is the base for `Health` and `Mana`: a clamped value with delayed regeneration and a `Changed` event. `Health` adds invulnerability frames, death and revive, and implements `IDamageable` and `IHealable`. Spells and damage zones talk to those interfaces, not to `Health` directly, so anything with health (the mage, the training dummy) can be hit the same way.

## Spells

A spell is an asset, not a class:

```mermaid
flowchart TD
    Def[SpellDefinition<br/>cost, cooldown, mode] --> Del[SpellDelivery<br/>how it travels]
    Def --> Eff[SpellEffect list<br/>what it does on hit]
    Del --> P[ProjectileDelivery]
    Del --> B[BeamDelivery]
    B --> Shape[BeamPathShaper<br/>optional beam shape]
    Eff --> D[DamageEffect]
    Eff --> K[KnockbackEffect]
```

`SpellCaster` handles slots, cooldowns and mana, aims from the center of the screen and builds a `SpellCastContext`. `SpellStats` carries per-cast multipliers; any component on the mage that implements `ISpellModifier` gets to adjust them before the cast, which is how upgrades and items would plug in.

Deliveries decide how the spell reaches its target and call `ApplyEffects` with a `SpellHitContext`. Projectiles move with a sphere cast each frame so they can't tunnel through thin walls. Beams sweep a sphere along their path and can pierce entities. A channeled spell returns a `SpellChannel` that `SpellCaster` keeps alive while the button is held, charging mana per second.

Adding a spell type means one new subclass of `SpellDelivery` or `SpellEffect` with a `CreateAssetMenu` attribute.

### Crafting

Crafted spells are built at runtime from the same pieces. A `SpellComponent` asset has one trait per slot: a form (a template `SpellDefinition` with the delivery, cast mode and costs), an element (damage type and base damage) and a special effect (extra `SpellEffect`s plus mana and cooldown). `SpellForge.Craft(form, element, effect)` copies the form's template, gives it the element's color and damage type, and adds a damage effect of `base × form multiplier × effect multiplier` followed by the special effects. `SpellCrafter` reads the craft key and three picks, and hands the result to `SpellCaster.AddCraftedSpell`, which keeps the newest spells in the first slots. The damage type travels with every hit, so enemies or the environment can react to it later.

Besides per-hit effects, a delivery reports the shape the spell covered as a `SpellFootprint` (a point for a projectile impact, a line from the mage to where a beam stopped, a cone) through `SpellEffect.ApplyFootprint`. Effects that care about area use it: `DifficultTerrainEffect` turns the footprint into a `DifficultTerrainZone` (disc, strip or sector) that slows everything standing on it, the caster included. Slows go through `MovementStatus`, one per mover, where the strongest active entry wins; `MageMotor` multiplies its speed by it and `SlowEffect` (chains, freeze) adds entries. Terrain that raises geometry (earth walls) would be another effect reading the same footprint.

### Blocking

The shield is not a collider. A collider on the mage would push the character controller, catch hits from every side and need layer rules to let the mage's own spells out. Instead, an `ISpellBlocker` registers with `SpellBlockers` while it is up, and projectiles and beams ask it for the closest blocker along each step before trusting their physics hit. `SpellShield` answers with a sphere-cap test (only its front arc counts), skips spells cast by its owner, and either absorbs the spell (no effects apply) or reflects a projectile by handing it a new `SpellCastContext` with the mage as caster. Any future barrier or enemy shield plugs into the same interface.

## Enemies

```mermaid
flowchart LR
    Sense[Enemy<br/>line of sight, distance] -->|EnemyPerception| Brain[EnemyBrain<br/>plain C# state machine]
    Brain -->|state| Move[Enemy<br/>NavMeshAgent movement]
    Brain -->|FireRequested| Cast[EnemySpellCaster<br/>spell asset from the staff gem]
    Brain -->|IsWindingUp| Fx[EnemyFeedback<br/>warning glow, flash, death]
```

`EnemyBrain` holds the states (Idle, Patrol, Chase, Attack, Stagger, Dead) and the attack cycle: a warning (windup) before every shot, then a cooldown. It knows nothing about Unity objects, so the EditMode tests feed it perceptions frame by frame. `Enemy` senses the world, moves with an optional `NavMeshAgent` (without one it's a turret) and fires through `EnemySpellCaster`, which builds a `SpellCastContext` with the enemy as `CasterRoot` and no `SpellCaster`. Enemies fire the same spell assets as the mage.

`Allegiance` puts objects on a team. Projectiles fly through allies of their caster and `DamageEffect` never hurts them, so enemies don't shoot each other. Objects without one are neutral, except the player, found by tag.

`WaveDirector` runs the arena: countdown, spawns at the points farthest from the mage, waits for the wave to be cleared, and declares victory after the last one. If the mage dies, that wave's enemies and shots are removed and the wave starts again once the mage respawns. `WaveProgress` holds the bookkeeping as plain C#. `ArenaHud` shows it and the victory screen.

## Levels

Each scene has a `LevelSetup` that finds or spawns the mage and applies a `MageConfig`. `LevelLoader` loads scenes with an optional config for the next one, and `MageConfig.CaptureFrom` snapshots the mage so health and mana carry over through a portal. Every block of a config has an apply toggle, so a level only overrides what it cares about.

## Editor tools

`MageTower.Editor` holds generators for the prototype scene, the arena (with a baked NavMesh), the main menu, prefabs and default spell and enemy assets. They run once; after that the generated assets are edited by hand and the tools ask before overwriting anything.

## Tests

`MageTower.Tests.EditMode` covers the pure logic (pools, configs, spell damage). `MageTower.Tests.PlayMode` builds small worlds in code with `TestWorld` and drives the mage with `FakePlayerInput` to check the blink, the motor and projectiles against real physics.
