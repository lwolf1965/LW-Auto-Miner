# LW Auto Miner (test build 0.1.0.3)

Test build only. **It now controls a ship and its drills.** Use a creative test world. It does not search for ore yet,
and it does not yet mine all the ore in the box (one straight line only).

> **WARNING: the miner is a working machine. It does NOT stop for players. Be careful, you can be killed.**
**Alpha:** the miner starts docked in open space, not inside a hangar.

## Current test: fly to the ore, drill, come home, dock, wait to be unloaded, again
Only miner `[M1]`. A full cycle; the status shows what the miner is doing:

1. `Undocking`: disconnect and move 20 m straight out (away from its connector), up to 2 m/s.
2. `Turning`: turn on the spot until the nose points at the nearest marker of the chosen ore
   (see Ore markers below).
3. `Moving 40 / 120 m`: fly nose first towards the marker, up to 10 m/s.
4. `Braking`. It stops 10 m before the first rock the rays find (measured from the front of the ship box), or at
   the marker if they find none. A marker is not proof of ore. No rock seen: it goes home.
5. `Drilling 3/52 m`: on along the same line to the **far side of the ore box** (the box as it was at Start).
   While the asteroid data shows no ore in the space of the remove cuts, now and 2 m ahead, the drills **remove**
   in a straight line, up to 1 m/s. While it shows ore (any ore; no data counts as ore) they **collect** with the
   **nose circle**: the nose goes round at 10 degrees from the drill line, 12 s per turn, creeping at up to
   0.15 m/s (a straight collect cut of 1.7 m is smaller than the ship). After one full turn without ore ahead the
   ship turns straight and removes again. Drilling ends when the front of the collect cut reaches the far side, or
   at the cargo maximum.
   **Contact limit:** in a straight remove stretch, 0.3 m off the line or 3 degrees turned brakes the ship and
   counts as stuck. In a circle the limits are 1 m and 25 degrees.
   **Stuck** (a contact limit, or no 0.1 m further in 3 s in remove, in one turn in a circle). The status stays
   `Drilling` all the time.
   1. **Nose circle**, once per spot: drills off, back 2 m, then creep forward at up to 0.15 m/s while the nose goes
      round at 10 degrees from the drill line, 12 s per turn. It collects if ore was ahead at the stall, else removes.
      It ends 3 m past the stuck spot, or after one turn without 0.1 m more. Then it turns straight and drills on.
   2. **Back off and remove** (last resort), up to 3 times at the spot: back 2 m, forward in remove mode up to 3 m
      past the stuck spot, ore or not.
   3. Then it goes back. A stall less than 1 m beyond the first one is the same spot.

   Each back-off first moves off a tight side if there is one. In a circle there is no obstacle ray check.

**Getting free on the way back** (every back-off, and the way back to the drill start). When the ship is blocked (no
0.1 m in 3 s, or a contact limit) it tries in turn, going on backwards after each:
1. **Centre:** if rays show less than 0.3 m of room on one side and at least 0.3 m more opposite, it moves off that
   side, at most 0.5 m. The drill line moves with it (at most 1 m in all).
2. **Wiggle** down, then up, left, right: a full push to that side (up to 1 s or 0.3 m/s), a full push back (up to
   1.5 s or 0.5 m/s), stop. The gyroscopes are told only not to turn, so rock may turn the ship. Turned 25 degrees or
   far off the line ends the pushing. No obstacle rays during a wiggle. After it the ship holds the rotation it has.

A metre of progress back starts the list again. If all fail, a back-off goes on with its escape from where the ship
is; the way back to the drill start stops with `Stopped: back out blocked`.

**Room sensing:** thin rays that count only rock, from inside the ship, 3 along by 3 across on each of the four sides,
up to 3 m beyond the ship box. Something thin can pass between them, and the real ship may be smaller than its box.
The log has `ROOM` lines at each try and a `ROOMNOW` line every second at the rock (rays, and for study the asteroid
data, which the flight does not use).

**Ray scan (log only):** when stuck, and at each block on the way back, `SCAN` lines: rays back over the whole
cross-section (about 0.5 m apart) and 9 by 5 rays on each of the four sides, edges included, with the time taken. On
the fast way back, `BACKRAYS` every second: the middle and the four corners, looking the way the ship backs. The
flight does not use any of these.

**Heading hold:** every straight stretch holds its heading with the gyroscopes while it flies, so a bump that
turned the ship is turned back. In rock the heading is the drill start rotation; elsewhere the rotation at the start
of the stretch. A stretch that begins turned may turn 3 degrees more than that.

**Ore dropdown:** it shows the ore being mined during a flight, else the ore you picked last for that miner (kept
until the game closes). If that ore is not detected, or you never picked one, it shows the first one. The names are
the game's own, as on the HUD markers (the flight log keeps the definition names). It is greyed during a flight and
when no ore is detected.

**Dialog:** with no tagged miner it says `No tagged miners found`. Columns grow with their widest text. The status is yellow while the miner waits (`Find way home`,
`Unload waiting`) and red after a failed flight. **Dock** and **Dock all** are greyed with no flight, or after a Dock
press. **Stop** and **Stop all** are greyed with no flight.
6. `Backing out 8/52 m`: drills off, backwards to the saved drill start point, then turn back to the saved
   rotation (roll included). First slowly (0.5 m/s) to where collecting first began. There the miner turns to the
   drill start rotation (at most 10 s). If it is then at most 0.2 m off the line and turned at most 0.5 deg, it backs
   at up to 5 m/s; if only the line is missed, it first backs 4 m further to get onto it. Shorter than 10 m, not
   lined up, or blocked or at a limit on the fast part: slowly the rest of the way. Without collecting, it lines up
   where it is.

**Find way home** (yellow light), once the miner is back at the drill start point, or when Dock or "no rock" sends
it home before drilling: it stays where it is until it has the game's antenna link to the mother ship and she has been
slower than 0.1 m/s for 5 s. Status `Find way home`, or `Find way home: no signal` / `Find way home: mother moving`.
It keeps checking. Then it looks along the straight way to the point out from the dock: something in the way stops the
flight there (`Stopped: obstacle - <name>`). The mother ship may move or turn from Start until here (leaving, flying
out, drilling, backing out and this wait); the way home goes to the dock where she is then. If she moves faster than
0.1 m/s on the way home (steps 7 to 10, not yet connected), the miner goes back to `Find way home`: it waits until she
has stopped and starts the way home again, with a new look along the way. The connector pull is switched off (as
whenever a flight ends, except when the world closes). The log
has `WAYHOME` lines with how far the dock moved. Starting again close to her (line-up, docking) is not tested in game:
the look along the way and the turn may see her as an obstacle or come too close.

**The way home** (orange light):
7. `Turning`: nose to the point 20 m straight out from the dock (the end of the way out).
8. `Returning 70 / 400 m`: nose first to that point, up to 10 m/s. Rock or a grid in the way stops the flight.
9. `Turning`: to the rotation the miner had when docked.
10. `Docking`: first a line-up (short moves sideways, until the connector is 0.1 m or less off the dock line, at most
    2 rounds), then straight into the dock at up to 0.5 m/s. From 1 m before the dock point it asks the connector to
    connect on every step. At the dock point without a connection: after 2 s it also asks the game's own connector
    pull (parking magnet). No connection after 15 s: `Stopped: docking failed`, it holds there.

The docked place is remembered relative to the mother ship at the start of each trip.

**TEST RULE, on now, to be removed later:** after any normal trip (the miner drilled, no Dock press, not stuck) the next
trip starts when at least 10 t are free (maximum minus cargo, in the dialog's tonnes) and the cargo has not changed
for 10 s, also with ore still on board. It replaces the first two points below. It may leave before unloading has begun
if there is already room.

**After docking:**
* The trip ended because the **cargo was full**: `Unload waiting` (yellow). The plugin does not unload (you, or LW
  Cargo Manager). When drills, containers, cockpit and connectors hold no ore or stone for 3 s, the next trip starts:
  same ore, nearest marker. No marker: `Done, docked`. If it is unloaded and the next trip cannot start, the status says
  why: `Unload waiting: <reason>`, and it keeps waiting. While it waits you may use the cockpit and the mother ship may
  move; it does not start while someone is in the cockpit. If the miner is undocked while waiting, the flight is over.
* The trip ended for **any other reason** (end of the drill line): `Done, docked`, light off. If nothing could be
  mined, the status says why: `Done, docked: no rock at the marker`, or `Done, docked: no ore detected` when there is
  no ore for the next trip.
* It was **stuck**: it comes home, docks, then `Stopped: stuck in rock 8/52 m` or `stuck in ore` (red). `ore` means
  the asteroid data had ore ahead of the cuts at the last stall. The numbers say how far it got.
* `Stopped: back out blocked` - every way to get free on the way back to the drill start point failed: it holds where
  it is.

**Dock and Dock all** call the miner home: it cuts short what it is doing, comes back, docks and ends with
`Done, docked`, with no next trip. On the way home a Dock press cancels the next trip. In `Unload waiting` it ends at
once. Before you fly the mother ship away, wait until the miners are docked: while she moves, a miner on the way home
waits in `Find way home`.
**Stop and Stop all** end the flight at once: drills off, input zero, dampeners on. The miner stays where it is, light
off, `Stopped: stop button`. The flight cannot be resumed.
**F3** is the emergency stop of all miners: the same, with `Stopped: emergency stop (F3)`.

**Known risk in the second trip:** it flies the same way to the same ore. If the first rock is now deep inside the
first trip's tunnel, the approach ends inside the tunnel, and the turn for home may hit the walls.

**Gap (open space between two rocks).** While drilling or in the nose circle: nothing solid in the path of the ship
box (0.5 m added at each side) within 12 m ahead of it, in the asteroid data AND on the rays, on 2 looks 0.5 s
apart. Data that cannot be read never counts as open, and a shorter gap is drilled through. Then the drills go off
and the miner travels (`Moving a / b m`, white light): the first 9 m at up to 1 m/s, so the whole ship is out of
the tunnel, then up to 10 m/s. It stops 10 m before the next rock (data or rays) and drills again. No more rock up
to the end of the drill plan: it goes back (until the search for the next ore exists). No progress for 3 s: the same
stuck handling as in drilling.

Distances in drilling, gap travel and backing out are from the drill start point. This version is
**not tested in game yet**.
While drilling, in gap travel and on the way back the rays ignore rock for stopping; a grid or other object still
stops the flight. If rock brings the ship to a
stand, the short start push is repeated (normal control is too gentle to start from rest). The drills are switched
with the same soft activation the game's cockpit drill tool uses; every way a flight ends switches off the drills it
switched on. The ore check reads the world's own asteroid data (read only), which is finer than what the ore
detectors show the player. The flight log has `STATE`, `DRILL PLAN`, `DRILL START POSE`, `DRILL mode`, `GAP`, `STUCK`,
`CIRCLE`, `ESCAPE`, `BACK`, `ROOM`, `ROOMNOW`, `CENTRE`, `WIGGLE`, `ALIGN`, `RETURNED`, `RECALL`, `WAYHOME`, `HOME`, `DOCK`, `WAIT` and `TRIP` lines.

**Code:** the flight is a state machine (`Flight/States`): Undock, Depart, Turn, Approach, DrillRemove,
DrillCollect, GapTravel, Stuck, BackOff, NoseCircle, ReturnToStart, Align, FindWayHome, HomeTurn, FlyHome, HomeAlign,
LineUp, Dock, WaitUnload, Done. `Transitions` holds the order.
DrillRemove flies a straight `DrillStretch`; DrillCollect and the escape NoseCircle fly the circle (`CircleDrive`).
Stuck only picks
the escape (`EscapeMethod`) or gives up; every escape goes through BackOff.

**Texts and languages:** every word the player sees is in `Localization`: `UiTexts` is the list, `EnglishTexts` the
only language so far. A new language is one new subclass; the compiler refuses it while a text is missing.
Ore names come from the game in its language. Still open: choosing the plugin's language in game, and the flight log,
which writes the same status texts.

**Cost lines:** at the end of each flight a `COST` line in the flight log shows how long the ship scan and the
dialog rows took on the game thread during the flight (count, average, longest, total).

**Status lights:** every light block of the miner with `[AM STAT]` in its name shows the state. The colour is a
property of the state and is written only when the look changes.

| State | Light |
|---|---|
| Undock, Depart, Turn, GapTravel | white |
| Approach | blue |
| DrillRemove | purple |
| DrillCollect | green |
| BackOff | magenta |
| NoseCircle | cyan |
| ReturnToStart, Align, HomeTurn, FlyHome, HomeAlign, LineUp, Dock | orange |
| FindWayHome, WaitUnload | yellow |
| Done, Stop, or emergency stop (F3) | light off |
| Failed: the miner could not go on and the operation was aborted | red |

The last look stays on the block until the next change. The plugin changes the block's colour and on/off switch and
does not put your old settings back; brightness is not changed. Not tested in game yet. The log has `LIGHT` lines.

**World save:** the flight is not ended. Drills off, input zero, dampeners hold; after the save it goes on in the same
state (`HOLD` and `CONTINUE` in the log). Not tested in game yet.

**Ore markers** come from the miner's own detectors and from the mother ship's detectors that are shared: block
working, broadcast on, and an antenna on the mother ship (the rule the game code uses for the player's HUD; it has no
antenna range check). The plugin switches scanning on for those detectors. The flight log's `START` line shows the
`source` detector, and the probe log marks each ore `[miner]` or `[mother]`. Not tested in game yet.

**Nose** = where the drills look (not the ship grid's own forward). The plugin takes it from the point where the game
places each drill's cut. No drills, or drills looking different ways: Start is greyed out,
`Not ready: drill direction unclear`. The flight log (`nose=`, `DRILL` lines) and the probe log (`drill reach`) show
what was read. Not tested in game yet.

* **Alt+Insert** opens the dialog. Pick the ore, press **Start**.
* **F3** stops the flight at once, where it is (also with the dialog open - not tested yet). The key is set in `KeySettings.cs`.
  Entering the miner's cockpit also stops it (except in `Unload waiting`).
* **Players** never stop the miner, on any part of the flight. The log gets a `PLAYER` line.
* **Loose items** never stop it. Where it flies faster than 5 m/s and the rays see a loose item, it slows to 5 m/s
  until 8 m past it. The rays are thin: a small item can be missed (`LOOSE` lines).
* Obstacle check: 9 thin rays from the leading face of the ship box. Something thin or off to the side can be missed.
  A grid or any object that is not rock stops the flight: `Stopped: obstacle - <name>`. Rock does too while undocking;
  in the approach it moves the stop point; drilling and backing out ignore it. Undocking, line-up and docking ignore the mother ship's main grid; the approach and the way home do not. The turn has no obstacle check.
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
  The plugin does not unload (the player or a cargo mod does). A new start is checked before it begins; while drilling, the drills stop at the maximum. If the maximum cannot be worked out, the start is not refused for cargo.
* **No thrust in any of the six directions** (broken ship): Start is greyed out, status `Not ready: no thrust <direction>`.
  The first missing one is named, in this order: forward, back, left, right, up, down. Checked only before the start.
* A stop sets ship input to zero. Dampeners stay on.
* **Look at the way out and the way to the ore yourself first.**

Automatic stops on straight stretches: 0.3 m off the line, rotated 3 degrees, too fast (2.5 m/s while undocking,
12 m/s in the approach, 3 m/s while drilling and backing out), wrong direction. These also apply in rock; one of them stops and holds
without backing out (except the contact limits while drilling forward and on the way back, see above). Drilling has a 300 s time limit; backing out has at least that, more for a long way back. In the turn: the angle left grows by 15 degrees, 10 m drift, 60 s.
The mother ship's speed never stops a flight (see `Find way home`). Start does not look at her speed.
Always, except in `Unload waiting`: time limit, someone in the cockpit, dampeners
off, no working gyroscope, any error. Quitting during a flight is not tested.

## Manual mining recorder (read-only)
No key or button. It records a tagged miner while someone sits in its seat, one of its drills is on or the plugin is
drilling or backing out, and ends 10 seconds after all of that stops. Each recording is its own file, `LwAutoMiner-manual-<date>-<time>-M1.log`, in the log
folder below. It is never deleted by the plugin. It holds: both cuts of every drill (also in the probe log as
`drill #`), 10 samples a second (pose, speeds, inputs, drill mode and touched materials), events (drill mode,
first contact with rock as the entry point and angle, dampeners, blocks), and once a second mass, cargo and the
nearest box of each detected ore.

Experiments (proof of concept: collect data now, decide later). Not tested in game yet.
* `EYE` - 100 rays per sample, 1000 in a full round (about a second), up to 80 m, in directions fixed to the ship:
  distance to the first hit and, for rock, the material number (`EVENT material number` lines give the names).
* `...-map.log` - a second file: the asteroid data around the ship (about 64 m cube, 1 m cells), at most every
  5 seconds. One asteroid can be several voxel bodies: each one the rays have hit gets its own snapshot (`body=`).
* `CHECK` - while a drill is on: materials the drill reports under its cut, and materials the asteroid data has in
  the same sphere. This shows whether the data reading can be trusted.
* `BOX` - every ore detector box that appears or disappears.
* `SLOW items`, `SLOW centre of mass` - amount of each item on board, and the real centre of mass.
* `COST` - time each experiment takes. One that fails 3 times is switched off; the others go on.

## Tests
In the `tests` folder: `dotnet run`. The game does not start, but `Game2` must be set (as for the build).
They cover the English screen texts word for word (`ScreenTextTests`), the rules and maths: nose from the drills, name tags, ore names, load limits, flight limits and
controller, scenario numbers and texts, the state order, the stuck/escape counting, the ore names and the swept cut shape, the nose circle maths, the docked place and turns up to a half turn,
the recorder's box distance and start/end rule. Anything that reads or moves a real ship is **not** covered: only the game can test that.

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
* `LwAutoMiner-mother.log` - each mother ship once a second, also without a flight: place, direction, speed against
  real movement (`SPEED-BUT-NOT-MOVING`), parking state, pilot input. `HOLDS` blocks (on change and once a minute)
  show its brake blocks (a connector set to be used for parking counts as one), what they are locked to, and the bodies
  joined to it, followed from body to body. The previous game run is kept as `LwAutoMiner-mother.previous.log`.
  The flight log also has `ORELEFT` lines (at drill start and at return): the ore in the asteroid data inside the ore
  box, and where it lies around the drill line. Both are read only. Not tested in game yet.
* `LwAutoMiner-manual-*.log` - manual mining recordings.
