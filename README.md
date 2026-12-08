# TCA Autopilot

A BepInEx 5 plugin that adds a native-feeling autopilot to **Tiny Combat Arena**.

The autopilot reuses the game's own AI flight-control laws through a dedicated
`UniPilot` instance. It does not replace the flight model and does not touch
weapons, sensors, gear, flaps, brakes, nozzle, or engine state.

## Preview

![TCA Autopilot setup panel preview](docs/preview.png)

## Requirements

- Tiny Combat Arena `0.17.2.3`
- BepInEx `5.4.23.6` x64
- On Linux/Proton, the Steam launch option

  ```text
  WINEDLLOVERRIDES="winhttp=n,b" %command%
  ```

## Installation

1. Build or download `tca-autopilot.dll`.
2. Place it in `BepInEx/plugins/`.
3. Start the game. BepInEx creates `BepInEx/config/tca-autopilot.cfg`.
4. Adjust keys, limits, and HUD placement in that config file if desired.

## Features

- **HDG hold** - holds the selected heading, altitude, and speed.
- **NAV direct-to** - flies to the locked radar target, or to a friendly
  airfield when nothing is locked.
- **ORBIT** - circles the current position at the selected altitude and speed.
- **Native HUD annunciator** - a cloned TCA HUD text element shows mode,
  setpoints, and nav distance.
- **Setup panel** - a paused, mouse-only in-game panel for engaging the
  autopilot and adjusting mode/setpoints. Hover a `HDG/ALT/SPD +/-` button and
  use the mouse wheel to change that axis's step size (`1/5/10/100/1000`).
- **Cockpit messages** - engage, disengage, mode changes, and destination
  selection are reported through the normal flight-message system.
- **Safety disengages** - pilot stick input, ground contact, landing
  configuration, stall, overspeed, low altitude, aircraft loss, or an internal
  error hands control straight back to the player.

Out of scope for v0.1.1: route editing, approach/autoland, weapons or sensor
automation, mouse-director mode, and independent PID control laws.

## Default keys

| Key | Action |
| --- | --- |
| `F6` | Toggle the autopilot on or off |
| `F7` | Cycle HDG -> NAV -> ORBIT |
| `F8` | Sync setpoints to current heading, altitude, and speed |
| `[` / `]` | Heading -/+ step |
| `PageUp` / `PageDown` | Altitude +/- step |
| `Home` / `End` | Speed +/- step |
| `F9` | Direct-to: locked radar target, otherwise nearest friendly airfield |
| `F10` | Next friendly airfield |
| `F11` | Open/close the paused mouse-only setup panel |

All keys are configurable in `BepInEx/config/tca-autopilot.cfg`. In the setup
panel, mouse-wheel scrolling over a `HDG/ALT/SPD +/-` button changes that step
size (`1/5/10/100/1000`).

## Modes

### HDG

Holds a heading 8 km ahead of the aircraft at the selected altitude. The native
control law handles pitch, roll, yaw, turns, and terrain avoidance.

### NAV

Flies direct to a destination at the selected altitude. Pressing `F9` prefers
the locked radar target; otherwise it selects the nearest friendly airfield.
When the destination is reached, the autopilot switches to a holding orbit and
shows `NAV HOLD`.

If the destination is destroyed or disappears, the autopilot reverts to HDG and
keeps flying.

### ORBIT

Orbits the current position at the selected altitude and speed.

## Engaging

The autopilot refuses to engage when:

- there is no player aircraft;
- the aircraft is on the ground or below `MinEngageAglFt`;
- the landing gear is down close to the ground, or the aircraft is in a landing
  configuration;
- the engine is off;
- the aircraft is too slow, stalled, or overspeed;
- input is blocked by a menu or the game is paused;
- the native control-law bridge is unavailable.

## HUD placement

The annunciator is cloned from an existing TCA HUD text element (normally the
brake/gear/flaps status text). If it overlaps another element in your HUD
layout, adjust:

```ini
[Hud]
OffsetX = 0
OffsetY = -28
FontScale = 1
```

Set `UseNativeHud = false` to use cockpit messages only.

## Configuration reference

```ini
[General]
Enabled = true
DefaultMode = Heading
UseNativeHud = true
UseIndicatedSpeed = true
AutoThrottle = false
AllowAfterburner = false
VerboseLogging = false

[Keys]
Toggle = F6
CycleMode = F7
Sync = F8
HeadingLeft = LeftBracket
HeadingRight = RightBracket
AltitudeUp = PageUp
AltitudeDown = PageDown
SpeedUp = Home
SpeedDown = End
DirectTo = F9
NextAirfield = F10
SetupPanel = F11

[Autopilot]
HeadingStepDeg = 1
AltitudeStepFt = 1000
SpeedStepKt = 10
HeadingLerpRate = 1
SpeedLerpRate = 0.5
MaxPitchPower = 0.8
MaxRollPower = 0.6
LowSpeedYawBoost = 3.6
NavCaptureRadiusM = 2000

[Hud]
OffsetX = 0
OffsetY = -28
FontScale = 1

[Safety]
MinEngageAglFt = 300
DisengageOnPilotInput = true
PilotInputDeadzone = 0.15
StallMarginKt = 20
MinAltitudeFt = 100
MaxAltitudeFt = 60000
MinSpeedKt = 120
MaxSpeedKt = 700
OverspeedMarginKt = 50
```

`HeadingStepDeg`, `AltitudeStepFt`, and `SpeedStepKt` control how much each key
press (or setup-panel `+/-` click) changes the setpoint. The setup panel can
also change these step values by mouse-wheel scrolling over the corresponding
button (`1/5/10/100/1000`).

`NavCaptureRadiusM` is the horizontal distance at which a NAV destination is
treated as reached.

## Building from source

The project builds against the installed game assemblies. `TCA_DIR` defaults to
the common Steam library path used by the other TCA mods in this repository
family.

```bash
./deploy.sh
```

Or manually:

```bash
export TCA_DIR="/path/to/TinyCombatArena"
export PATH="$HOME/.dotnet:$PATH"
dotnet build -c Release tca-autopilot/tca-autopilot/tca-autopilot.csproj
```

The output is `tca-autopilot/tca-autopilot/bin/Release/net472/tca-autopilot.dll`.

## Notes and limitations

- The plugin is pinned to TCA `0.17.2.3`. It calls private `UniPilot` methods
  through reflection. A future game update may rename them; the plugin detects
  that at startup and refuses to engage instead of throwing every frame.
- The HUD widget is a runtime clone of a native HUD text element. It follows
  HUD color and night-mode changes, but its position may need tuning with
  `OffsetX` / `OffsetY`.
- Extreme time acceleration can reduce autopilot precision. The controller
  caps its catch-up steps per frame so it cannot spiral.
- The keyboard interface remains the v0.1 baseline. v0.1.1 adds a paused,
  mouse-only setup panel; an optional mouse-director mode is still planned.

## Changelog

### 0.1.1

- Added a paused, mouse-only setup panel (default `F11`) with native TCA
  HUD-style styling and HUD settings mapping.
- Added mouse-wheel adjustment for HDG/ALT/SPD step sizes in the setup panel
  (`1/5/10/100/1000`).
- Added speed-sensitive turn blending (more yaw / less roll at low speed).
- Added optional auto-throttle (disabled by default).

### 0.1.0

- Initial release.
- HDG, NAV, and ORBIT modes.
- Native HUD annunciator and flight messages.
- Safety disengages and reflection validation.
