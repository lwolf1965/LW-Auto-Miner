# LW Auto Miner (test build 0.1.0.3)

Test build only. **It now controls a ship.** Use a creative test world. It does not drill, return or redock yet.
**Alpha:** the miner starts docked in open space, not inside a hangar.

## Current test: fly to the ore
Only miner `[M1]`. One cycle, and the status counts its steps:

1. `1/4` disconnect and move 20 m straight out (away from its connector), up to 2 m/s.
2. `2/4` turn on the spot until the nose points at the nearest marker of the chosen ore
   (see Ore markers below).
3. `3/4` fly nose first towards the marker, up to 10 m/s.
4. `4/4` brake and hold (`Done, holding`). It stops 10 m before the first rock the rays find (measured from the front
   of the ship box), or at the marker if they find none. A marker is not proof of ore.

**Ore markers** come from the miner's own detectors and from the mother ship's detectors that are shared: block
working, broadcast on, and an antenna on the mother ship (the rule the game code uses for the player's HUD; it has no
antenna range check). The plugin switches scanning on for those detectors. The flight log's `START` line shows the
`source` detector, and the probe log marks each ore `[miner]` or `[mother]`. Not tested in game yet.

**Nose** = where the drills look (not the ship grid's own forward). The plugin takes it from the point where the game
places each drill's cut. No drills, or drills looking different ways: Start is greyed out,
`Not ready: drill direction unclear`. The flight log (`nose=`, `DRILL` lines) and the probe log (`drill reach`) show
what was read. Not tested in game yet.

* **Alt+Insert** opens the dialog. Pick the ore, press **Start**.
* **F3** stops the flight at once (also with the dialog open - not tested yet). The key is set in `KeySettings.cs`.
  Entering the miner's cockpit also stops it.
* Obstacle check: 9 thin rays from the leading face of the ship box. Something thin or off to the side can be missed.
  A grid or any object that is not rock stops the flight: `Stopped: obstacle - <name>`. Rock does too in step 1;
  in step 3 it moves the stop point. Step 1 ignores the mother ship, step 3 does not. The turn has no obstacle check.
* A straight stretch starts with a very short full-thrust push (the game drops very small speeds), then steers
  sideways back to the line with the side thrusters. If the stop point suddenly moves close, the input goes to zero
  and the dampeners brake hard.
* The scenario numbers are in `MiningScenario.cs`, the limits in `FlightMath.cs`.
* The probe log has a read-only `NAV` block per miner: place relative to the mother ship, mother connectors,
  detected ores (distance and direction) and the antenna link, with thin rock rays to each ore.
* A heavy miner speeds up and brakes more gently (planned from its weight and thrust), and gets a longer time limit.
  The flight log's `LOAD` lines show weight, thrust in six directions and the safe maximum cargo: 90% of the weight
  that can start at any angle, minus the ship weight (total weight minus cargo weight).
  The dialog's Cargo column shows cargo now / maximum in tonnes (a dash if the maximum cannot be worked out).
  The maximum is the smaller of that safe thrust limit and the storage space: drills, containers, cockpit and connectors.
  Weight in other inventories (batteries and so on) counts as cargo now, but not as storage space.
  The probe log marks each inventory with `storageSpace=True/False`.
* **Cargo over the maximum:** the cargo numbers turn red, Start is greyed out and the status is `Unload waiting`.
  The plugin does not unload (the player or a cargo mod does). The check is only made before the start. If the maximum cannot be worked out, the start is not refused for cargo.
* **No thrust in any of the six directions** (broken ship): Start is greyed out, status `Not ready: no thrust <direction>`.
  The first missing one is named, in this order: forward, back, left, right, up, down. Checked only before the start.
* A stop sets ship input to zero. Dampeners stay on.
* **Look at the way out and the way to the ore yourself first.**

Automatic stops on straight stretches: 0.3 m off the line, rotated 3 degrees, too fast (2.5 m/s in step 1,
12 m/s in step 3), wrong direction. In the turn: the angle left grows by 15 degrees, 10 m drift, 60 s.
Always: mother ship faster than 0.1 m/s, time limit, someone in the cockpit, dampeners off, no working gyroscope,
any error. Quitting or saving during a flight is not tested.

## Tests
In the `tests` folder: `dotnet run`. The game does not start, but `Game2` must be set (as for the build).
They cover the rules and maths: nose from the drills, name tags, ore names, load limits, flight limits and
controller, scenario numbers and texts. Anything that reads or moves a real ship is **not** covered: only the game can test that.

## Load it
1. Close the game (it locks the DLL).
2. Build the project. `Directory.Build.props.user` has `Pulsar` set, so the build copies `LwAutoMiner.dll` to
   `%AppData%\Pulsar\Modern\Local\`.
3. Start the game. The log shows the version and when the DLL was written.

## Setup
1. Creative test world, single player.
2. Put `[Big dady]` or `[I a Mama]` in the mother ship's grid name, or in the name of one of its blocks.
3. Tag the miner `[M1]` (others `[M2]` ...) the same way. Dock it on the mother ship with one connector.

## Logs
In `%AppData%\Pulsar\Modern\Data\LwAutoMiner\`:
* `LwAutoMiner-flight.log` - flight events and 10 position samples a second
  (the previous game run is kept as `LwAutoMiner-flight.previous.log`).
* `LwAutoMiner-probe.log` - the read-only probe reports, as before.
