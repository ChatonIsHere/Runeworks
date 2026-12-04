<p align="center"><img src="assets/badge-256.png" width="128" alt=""></p>

# Runeworks

An effects library for A Township Tale mods: rune circles, beams of light, lightning and elemental bursts. A server
mod calls `Fx.Play` and every nearby player's game draws it. Runeworks draws everything from code with the game's
own shaders, so it ships no asset bundles.

## Dependencies

None.

## Who installs what

- **The server** runs Runeworks.Server, next to any mod that uses it.
- **Every player** installs Runeworks.Client. Without it, nothing is drawn.

## Effects

| Name | What it is |
| --- | --- |
| `rune-circle` | A rune circle on the ground that follows the slope. It draws itself in from the middle, turns slowly and fades. Radius 1.6 m. |
| `rune-float` | A rune circle hovering above head height, spinning and bobbing. |
| `rune-ring` | Single runes orbiting at chest height. |
| `rune-halo` | A small spinning rune circle hovering over what it follows (a cue on a hand, a halo over a head). 16 cm across. |
| `sky-beam` | A wide, semi-transparent beam that comes down from the sky, lights the ground and sends out a shockwave. Under a roof or in a cave it starts at the ceiling. Seen from inside, it's a soft glow. |
| `ray` | A beam of light shot from the spot to `Target`; it flares where it lands. |
| `lightning` | A bolt from the sky (Mjolnir's). |
| `sparks` | A crackle of electricity at a point. |
| `arc` | A crackling bolt held from the point to `Target` (2 s, or `Duration`): a lightning wall along a path. |
| `shockwave` | A ring sweeping out across the ground. |
| `fire-burst`, `frost-burst`, `arcane-burst`, `holy-light`, `smoke-puff` | Elemental bursts. Frost lays a frost circle and holy raises a floating star. |
| `water-splash`, `poison-cloud`, `nature-bloom`, `earth-shards`, `wind-gust` | More elements: a splash with a ripple, a lingering green cloud, leaves and motes over a spiral circle, clods thrown from a cracking ring, and a gust blowing the way `Yaw` faces. |
| `marker` | A pulsing ring that follows a player (or stays on a spot), with a number 0-9 floating above them when `Pattern` is one. |
| `aura` | Motes rising and a soft light round a player, following them. |
| `seen` | A small diamond over what it follows, seen through walls and terrain (Heimdall's sight). Holds until stopped with a negative `Duration`. |
| `trail` | A line behind what it follows, the way it went, fading toward its oldest end (Ullr's hunt). 30 s unless told otherwise. |
| `beacon` | A light pillar 40 m tall with the place's name (`Pattern`) over it, seen through walls and terrain, for one player (show it in their own game). `Strength` 0.5 or more lights it, wider and brighter. A far one is drawn nearer and smaller, the same in view, with its name kept readable. 8 s unless told otherwise; for one far off give a long `Duration` and stop it (held effects are only drawn near the player). Hofund's destinations. |
| `tether` | A taut glowing line from what it follows (`FollowEntity`) to another entity, whose id is the `Pattern` (a player: their chest), pulsing along its length (Harpoon, Woodsman's Call). 6 s unless told otherwise; it ends early if either end is gone. |
| `bifrost-scorch` | A mark burnt into the ground where something powerful touched down: broken rings, nested loops and chevrons, lying on the ground's shape and stopping at ledges. Embers rise and its lines glow for the first few seconds, then it cools to char. Lasts 30 s, fading over the last 5. |
| `earth-crack` | Cracks split into the ground by a blow from above, running out from the spot and forking, glowing amber for a moment, on the ground's shape. Lasts 12 s, fading over the last 5 (Tremor). |
| `sky-dim` | The sky darkens for anyone within 80 m of the spot: a dark shell round their view, over the sky and far land, fading in and out. `Color` tints it, `Strength` (0-1, default 0.5) is how dark. 3 s unless told otherwise (an attunement's hush). |
| `bifrost-bridge` | A long bridge of rainbow glass (8 m by 120 m at scale 1, along the yaw) with unseen walls, drawn from above only (place it high and nobody below sees it). Players can stand on it; dropped items fall through. Holds until removed: place it with `Fx.Place`. |
| `bifrost` | The Bifrost as a column: a wide shaft of swirling rainbow, streaks rushing up it and rainbow motes drawn in from all round and swept up. 2.5 s by default. Pattern `down` is an arrival: streaks and motes pour down it and dust puffs out at the foot. |

Rune designs, passed as `Pattern`: `futhark` (the default), `heimdall`, `valknut`, `star6`, `star8`, `compass`,
`spiral` and `frost`. They are symmetrical, built from the 24 Elder Futhark runes, rings, stars and knots, and drawn
once when the game starts.

## For mod authors

Reference `Runeworks.Server.dll` (or `Runeworks.Client.dll`) with `Private="false"`, and add
`[assembly: MelonAdditionalDependencies("Runeworks.Server")]`.

```csharp
using Runeworks;

// Server: everyone within Fx.Range (250 m) sees it.
Fx.Play("rune-circle", feet, new FxOptions { Pattern = "valknut", Color = new Color(1f, 0.4f, 0.2f), Duration = 3f });
Fx.Play("sky-beam", feet, new FxOptions { Delay = 0.8f });
Fx.PlayFor(player, "holy-light", feet);   // only that player
bool open = Fx.HasSky(head);              // nothing solid overhead

// Client: draw locally.
Fx.Show("frost-burst", point);
Lightning.Strike(point);
```

`FxOptions` takes `Color` (default: the effect's own), `Scale`, `Duration` (0: the effect's own; negative: until
stopped), `Delay`, `Yaw`, `Pattern`, `Seed`, `Rainbow` (colours cycling round the beam, circles and shockwave),
`Silent`, `Target` (where a ray goes), `FollowPlayer` on the server and `Follow` (a Transform) on a client. A client
that doesn't know an effect ignores it, so older clients keep working when new effects are added.

```csharp
uint aura = Fx.Play("aura", player, new FxOptions { Duration = -1f });  // follows them until...
Fx.Stop(aura);
Fx.Place("mymod:camp", "rune-circle", spot, new FxOptions { Pattern = "compass" });  // stays, saved, shown to joiners
Fx.Unplace("mymod:camp");
```

Placed effects are saved in `UserData/Runeworks/placed.json` and sent to every player who joins. A client draws one
only within 90 m and puts it away beyond 140 m.

Effects play the game's own sounds: a shrine chime for rune circles, the light-beam impact for the beam, a splash,
rocks breaking and so on. A rover (headless) plays none.

### Burnt marks (`Decals`, client)

`Decals.ScorchSides(part, axis)` burns a woven triquetra knot onto the two opposite flat sides of a blocky part. `axis`
is a world direction that the marks' tops point away from (along a handle, toward the hand end, for a tool head). The
marks sit on the part's real surface. `Decals.Scorch(parent,
localPosition, localNormal, localUp, size)` places one mark anywhere. Each returns a `Decal`:
- `Glow(colour, level)` lights its lines (0 turns that off);
- `Remove()` takes it away;
- it also goes when the thing it's stuck to is destroyed.

The knot and the Bifrost mark are traditional or original designs drawn from geometry.

### Where things are (`Spot`)

Questions about a point, for effects and for other mods (both builds; players and items never count as solid):

| Call | Answer |
| --- | --- |
| `Spot.OpenSky(at)` | Nothing solid straight above (what lightning needs). |
| `Spot.Roof(at, out height)`, `Spot.Covered(at, within = 12)` | The first roof, ceiling or overhang above, and whether one is close (indoors, a cave, under a bridge). |
| `Spot.Ground(at, out y)`, `Spot.AboveGround(at)` | The ground below and how high above it the point is. |
| `Spot.WaterSurface(at, out y)`, `Spot.InWater(at)`, `Spot.Depth(at)` | Water at the spot (the game's Water layer: rivers, lakes), whether the point is under the surface (feet: wading; head: underwater) and how deep. |
| `Spot.CanSee(from, to)` | Nothing solid between two points. |
| `Spot.Area(at, out caveLayer)`, `Spot.InCave(at)` | "overworld", "forest" or "cave layer N". |
| `Spot.IsNight`, `Spot.TimeOfDay` | The game's clock (0-1 through the day). |
| `Spot.Solid(from, direction, length, out distance)` | The ray behind them all. |

Effects lie on water rather than the river bed. `runeworks spot <player>` prints every answer for where a player
stands.

Effects travel as entity message 106 on each player's own Player entity. Mjolnir uses 104 and Heimdall uses 105. A
client can't send one.

## Commands (server)

- `runeworks list`: the effects and designs.
- `runeworks play <player> <effect> [pattern] [scale] [seconds] [distance]`: plays the effect in front of a player,
  3 m away by default.
- `runeworks playat <x> <y> <z> <effect> [pattern] [scale] [seconds]`
- `runeworks follow <player> <effect> [pattern] [scale] [seconds] [rainbow]`: an effect that stays with a player;
  negative seconds holds until `runeworks stop <handle>`.
- `runeworks ray <from> <to>`: a ray from one player's head to another.
- `runeworks place <player> <name> <effect> [pattern] [scale] [rainbow]`, `runeworks unplace <name>`,
  `runeworks placed`: effects that stay where a player stands.
- `runeworks spot <player>`: sky, roof, ground, water, area and time where a player stands.
- `runeworks sky <player>`: whether the player stands under open sky.

## Settings (client)

`[Runeworks] Screenshots = true` in MelonPreferences.cfg saves pictures of every effect as it plays, to
`UserData/Runeworks/shots`. It's a debug setting for tuning effects. For videos, use Reel.

## Building

`dotnet build Runeworks.Client.csproj -c Release` and `Runeworks.Server.csproj`. `Local.props` names the game
installs (`GameDir`, `ClientGameDir`).

The build runs on GitHub Actions against [att-stubs](https://github.com/ChatonIsHere/att-stubs), and each push to main is released as `YY.M.N`.

Icon: <a href="https://www.flaticon.com/free-icons/runes" title="runes icons">Runes icons created by Magnific - Flaticon</a>
