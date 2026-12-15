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

## Levels

Each scene has a `LevelSetup` that finds or spawns the mage and applies a `MageConfig`. `LevelLoader` loads scenes with an optional config for the next one, and `MageConfig.CaptureFrom` snapshots the mage so health and mana carry over through a portal. Every block of a config has an apply toggle, so a level only overrides what it cares about.

## Editor tools

`MageTower.Editor` holds generators for the prototype scene, the main menu, prefabs and default spell assets. They run once; after that the generated assets are edited by hand and the tools ask before overwriting anything.

## Tests

`MageTower.Tests.EditMode` covers the pure logic (pools, configs, spell damage). `MageTower.Tests.PlayMode` builds small worlds in code with `TestWorld` and drives the mage with `FakePlayerInput` to check the blink, the motor and projectiles against real physics.
