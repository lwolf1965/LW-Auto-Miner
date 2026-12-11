# LW Auto Miner: developer details

Back to the [README](../README.md). User manual: [English](MANUAL.md), [Русский](MANUAL.ru.md).

This file is the detailed description of how the flight works, kept from the test builds. It is for people who read the
code or the logs; the manual is for players. Some parts say "not tested in game yet": those were written before the
test and may be out of date. The code and the flight log are the truth.

## Current test: fly to the ore, drill, come home, dock, wait to be unloaded, again
Any tagged miner (`[M1]`, `[M2]` ...), each tag on one grid only; several can fly at once (see Several miners). A full
cycle of one; the status shows what the miner is doing:

1. `Undocking`: first, thrusters that are only switched off (a miner may park with them off) are switched on and
   left on; the unlock waits until all six directions give thrust (max 5 s, else
   `Stopped: thrusters did not start, docked`). The Start check counts a switched-off thruster as thrust on its axis
   (new, not tested in game); a damaged one does not count. A saved flight flown home is not switched on.
   Then disconnect, then stay at the connector until the antenna link to home has been on for 5 s (a docked
   miner may be what powers its home). If the link is off for 2 s, it shows `Docking`, connects again and the flight
   ends: `Stopped: home has no power, docked`, or after 15 s without a catch `Stopped: home has no power, not docked`.
   The plugin sees only the link, so an antenna that is off or out of reach gives the same text. This runs before
   every trip. With no link while docked, Start is greyed out: `Not ready: no antenna link`.
   Nothing steers in this wait. If the unlocked miner gets faster than 0.3 m/s against the mother ship, it connects
   again and the flight ends: `Stopped: cannot hold position, docked` or `..., not docked` (new, not tested in game).
   Then move 20 m straight out (away from its connector), up to 2 m/s. If 5 s after the
   disconnect it is still within 0.5 m of the docked point, it shows `Docking`, connects again and the flight ends:
   `Stopped: not moving after undock, docked`, or after 15 s without a catch `Stopped: not moving after undock, not docked`.
2. `Turning`: turn on the spot until the nose points at the picked ore marker
   (see Ore dropdown below).
3. `Moving 40 / 120 m`: fly nose first towards the marker, up to 10 m/s.
4. `Braking`. It stops 10 m before the first rock the rays find (measured from the front of the ship box), or at
   the marker if they find none. A marker is not proof of ore. No rock seen: it goes home.
5. `Drilling 3/52 m`: on along the same line to the **far side of the ore box** (the box as it was at Start).
   While the asteroid data shows no ore in the space of the remove cuts, now and 2 m ahead, the drills **remove**
   in a straight line, up to 1 m/s. While it shows ore (any ore; no data counts as ore) they **collect** with the
   **nose circle**: the nose goes round at 10 degrees from the drill line, 12 s per turn, creeping at up to
   0.15 m/s (a straight collect cut can be smaller than the ship). Ore is seen as far as the remove cuts reach, so
   collect **starts straight**, at up to 1 m/s, while there is nothing at all in the path of the collect cuts
   (asteroid data) and of the ship (data and rays), looked 12 m ahead. It slows down and starts the circle 1 m before
   the first thing; it does not go straight again until collect starts anew. Not tested in game yet; the log has
   `REACH` lines and `material ahead` in the `CARGO` lines. After one full turn without ore ahead the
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
of the stretch. A stretch that begins turned may turn 3 degrees more than that. The flight home is the exception:
it turns to the docked rotation while it flies.

**Ore dropdown:** it lists **every ore marker** the detectors see, grouped by ore, the best trip first:
`Copper · 168 m · ~1 700 t` = ore, distance from the miner, predicted ore (below). Which detector found it is not
shown (the log has it); a deposit both the miner and the mother ship see (the same ore, markers 5 m apart or less) is
listed once. The dropdown has a fixed width. Start flies to the picked marker; it is refused
(log only) if no marker of that ore is within 10 m of it any more. During a flight the dropdown shows the marker being
mined, else the marker you picked last for that miner (kept until the game closes), else the first one.
While the list is open it does not update. During a flight it stays readable but cannot be opened (not tested in
game yet). It is greyed when no ore is detected. The ore names are the game's own, as
on the HUD markers (the flight log keeps the definition names). The log has `ORELIST` lines at each Start.
**The tonnage** is the ore predicted in the marker's box, two digits:
* It is a rough figure for orientation, for the game as it is (vanilla): ore cells (1 m) in the box times a cargo mass per cell. Mods
  that change drills, containers or the ore flow give other masses; they are not supported in this figure. Measured per ore (3 Dec: iron 357 kg,
  silicon 194, gold 176, nickel 37, magnesium 39 unchecked); every other ore uses 188 kg. The list is grouped by ore,
  the best trip (tonnes up to the cargo limit, per distance) first. It is all ore in the box, not what a miner
  can collect, and two boxes of one ore that overlap count the shared cells twice.
* Markers are counted while the dialog is open, one each 0.5 s, and again after 60 s. `… t`: not counted yet.
  `? t`: not read (nothing found in a box with a size, a body too big to read, or an error). An open list does not
  update: open it again.
* Markers counted with fewer ore cells than the **minimum ore cells** setting, and markers with a box of no size, are
  not listed. A marker without a count is never hidden. A next trip skips them too: it counts the free markers of
  the same ore at that moment, nearest to the last trip's marker first, and takes the first that is not such a
  leftover (one it cannot read counts as good). Only leftovers: `Done, docked: no ore detected`.
* Every count is logged (`ORECOUNT`). One far read matched the near one (nickel, 358 m, 30 Nov).

**The tooltip on the miner name** (the name is underlined; hover only; first seen in game 30 Nov). Read only. Solid background;
as wide as its content.
* **Problems**, red, only when there are some: no antenna, no ore detector, drill direction unclear, no thrust in a
  direction. In gravity with air, thrust down may be weak or missing: it is not a problem.
* **Mass and cargo:** ship mass (without cargo; batteries, reactors and so on are in it), full mass (ship + cargo),
  cargo limit (as in the Cargo column), storage space.
* **Thrust along drills:** kN per direction, `weakest` marked. In gravity with air, weak or missing thrust down
  is shown in yellow and never as the weakest. Ahead is where the drills look; up, down, left and
  right are those of the drill lines. Left out while the drill direction is unclear.
* **The tonnes beside it follow the gravity at the ship now.** In space (below 0.01 g): the cargo limit that direction
  alone would give, without the storage space. In gravity: the total mass that direction can just hold (thrust /
  gravity, no margin), red when below the full mass. The ship's tilt against gravity is not looked at.
* **Engines and power:** working / all thrusters, electric and hydrogen apart (by what they burn), gyroscopes,
  batteries, hydrogen, other blocks that can give power (by name, working or not), what the grid draws now.
* **Mining:** working / all drills, the drill area (as the line search measures it), the ore detector's range (the
  largest). **Link:** antenna `present` / `not found` (a block is there, working or not), the mother ship's name.
* **Flight power** (in Engines and power): `<need> of <supply> kW`, red when the miner's own power is short, see
  Start checks.
* A value that cannot be read is left out. It is read at most once a second. The flight log gets a `TOOLTIP` block
  per miner the first time, and again when its problems or the gravity change.

**Drills down (atmosphere miner)** (new, not tested in game yet). Each miner card has a dropdown `Drills: Front` /
`Drills: Down`. Set it before Start (greyed during a flight). An unset miner has `Front`. It is kept in the plugin's
settings file **by grid name**: miners with the same name share it, and a renamed miner is `Front` again.
* Front, Down and Up are seen from **gravity** (Lone 2 Dec): drills within 45 degrees of gravity are Down, within
  45 degrees of the opposite way Up, anything else Front; in space always Front. Where the cabin looks does not
  matter. A setting that does not match: `Not ready: drills point <Front|Down|Up>`. `Down` also needs a cockpit or
  seat (level flight turns it towards the marker), else `Not ready: drill direction unclear`.
* **Level flight is used only with `Down` and in gravity.** In space a `Down` miner flies as every other one, drills
  first.
* Out (`Turning`): after leaving the dock it turns to level, cockpit towards the marker; climbs to **100 m over the
  higher of the dock point and the ore marker**; flies level to above the marker (`Moving 40 / 120 m`); then goes
  straight down, stops 10 m before rock and drills **straight down**. Circle, escapes and the way back up are those
  of every miner; they work along the drill line. Later trips go level to above the save point and down to it. The
  collect circle is the same 10 degrees; ore left in the ground can stop it.
* Home: backs out upwards, `Find way home` (the ray check looks only along the climb), climbs, turns the cockpit
  towards home, flies level to above the point out from the dock, then comes down to it, turning to the docked
  rotation, and docks as before. 30 m or less from that point, level: the old straight way.
* It never flies down before it is above the goal. **The terrain is not read:** a hill higher than the cruise height
  stops the flight (`Stopped: obstacle - <name>`), rock too.
* The `ore too steep` check is not made for level flight. (Before this it refused every ore for a miner with its drills
  down: such a miner usually has no thrust ahead along its drills.)
* The log has `DRILLSETTING` at Start (setting, level flight or not, cockpit) and `LEVEL` lines (turn, climb, level
  flight, down).

**Several miners** (not tested in game yet; the first, simplest version):
* **One deposit, one miner.** An ore marker that another flight works on, or one whose deposit box overlaps that
  flight's box (any ore), is shown in an orange row (no text) and Start is greyed for it. It is free again when that flight
  ends. A next trip takes only free markers. The box check is on purpose on the careful side: drill lines must not
  cross.
* **Waiting for room.** A miner looks at the other flying miners at two places only: **in the dock before take-off**
  (also before a next trip) and at **Find way home** before it flies back. Its whole planned way must keep clear of
  where they are, of the rest of their planned ways and of the deposit boxes they fly to or work in. Needed distance:
  both ship radii (half the diagonal of the ship box) + 2 m. Until then: `Waiting for <miner name>` (yellow). A flying
  miner holds only the part of its way that is still ahead. A miner in its dock holds nothing. So one that leaves
  from, or flies home to, the dock next door can make another one wait.
* **Two that wait for each other** (or a ring of more) for 60 s both stop where they are:
  `Stopped: waiting for <miner name>, which waits too` (red). You take over.
* Dock pressed while it still waits in the dock ends that flight there (`Done, docked`).
* A miner **without a flight** (stopped, aborted, parked, or flown by you) holds nothing. If it is in a way, that is
  your job: the obstacle rays still stop a flight in front of it.
* Between those two places nothing is checked against the other miners except the obstacle rays.
* Stop and Dock work per miner; Stop all, Dock all and the stop-all key work on all. Dock all also brings home
  every miner that a loaded world left outside.
* The log has `TRAFFIC` lines: who is waited for, and the distance to each flying miner with the distance needed.

**Dialog:** with no tagged miner it says `No tagged miners found`. Columns grow with their widest text. Each miner is a card in a list with a
scroll bar. A miner's name and status are green while it works, yellow while it waits (`Find way home`,
`Unload waiting`), red when it is not ready or its flight was aborted (also by **Stop**, **Stop all** or the stop-all key), else
white. Colours, cards and sizes are those of LW
Build Planner. **Dock** is greyed when that miner has no flight, or after a Dock press; **Stop** when it has no
flight. **Dock all** and **Stop all** are greyed when they would change nothing. Someone in the miner's cockpit does not stop or refuse a flight: in survival the player may sit
there to recharge while the miner works. The controls go back to him when the flight ends.
6. `Backing out 8/52 m`: drills off, backwards to the saved drill start point, then turn back to the saved
   rotation (roll included). First at up to 1 m/s to where collecting first began (0.5 m/s
   after it was blocked once). There the miner turns to the
   drill start rotation (at most 10 s). If it is then at most 0.2 m off the line and turned at most 0.5 deg, it backs
   at up to 10 m/s, planning with at most 0.5 m/s2 (a heavy ship less); if only the line is missed, it first backs 4 m
   further to get onto it. Shorter than 10 m, not
   lined up, or blocked or at a limit on the fast part: slowly the rest of the way. Without collecting, it lines up
   where it is.

**Find way home** (yellow light), once the miner is back at the drill start point, or when Dock or "no rock" sends
it home before drilling: it stays where it is until it has the game's antenna link to the mother ship, she has been
slower than 0.1 m/s for 5 s and no other miner is in the way home (see Several miners). The link needs an antenna on the miner and one on the mother ship (see Setup).
Status `Find way home`, or `Find way home: no signal` / `Find way home: mother moving`.
It keeps checking. Then it looks along the straight way to the point out from the dock: something in the way stops the
flight there (`Stopped: obstacle - <name>`). The mother ship may move or turn from Start until here (leaving, flying
out, drilling, backing out and this wait); the way home goes to the dock where she is then. If she moves faster than
0.1 m/s on the way home (steps 7 to 9, not yet connected), the miner goes back to `Find way home`: it waits until she
has stopped and starts the way home again, with a new look along the way. The connector pull is switched off (as
whenever a flight ends, except when the world closes). The log
has `WAYHOME` lines with how far the dock moved. Starting again close to her (line-up, docking) is not tested in game:
the look along the way and the turn may see her as an obstacle or come too close.

**The way home** (orange light):
7. `Returning 70 / 400 m`: to the point 20 m straight out from the dock, up to 10 m/s. On the way it turns to the
   rotation it had when docked (at most 0.3 rad/s), so there is no turn on the spot before it starts or when it
   arrives. This leg is flown by the **centre of mass**, the point the ship turns around. All six thrust directions
   are used as the ship turns, and the planned acceleration is that of the weakest one. Rock or a grid in the way
   stops the flight; the rays look from the faces of the ship box that lead at that moment. It also stops 1 m off
   the line.
8. `Turning`: a check of the docked rotation, about 1 s. After a way shorter than 3 m, or a Dock press on the way
   out of the dock, the whole turn happens here.
9. `Docking`: first a line-up (short moves sideways, until the connector is 0.1 m or less off the dock line, at most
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
  same deposit: the marker of that ore nearest to the one of the last trip. If that deposit is not detected any more,
  this is the closest other marker of the same ore. Markers used by another miner and leftovers (under the minimum
  ore cells, see Ore dropdown) are left out. No marker:
  `Done, docked`. If it is unloaded and the next trip cannot start, the status says
  why: `Unload waiting: <reason>`, and it keeps waiting. While it waits you may use the cockpit and the mother ship may
  move. If the miner is undocked while waiting, the flight is over.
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
red, `Stopped: stop button`. The flight cannot be resumed.
The **stop-all key** (**F3** unless changed in the settings) is the emergency stop of all miners: the same, with
`Stopped: emergency stop (F3)`.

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
DrillCollect, GapTravel, Stuck, BackOff, NoseCircle, ReturnToStart, Align, FindWayHome, FlyHome, HomeAlign,
LineUp, Dock, WaitUnload, Done, Redock. `Transitions` holds the order.
DrillRemove flies a straight `DrillStretch`; DrillCollect and the escape NoseCircle fly the circle (`CircleDrive`).
Stuck only picks
the escape (`EscapeMethod`) or gives up; every escape goes through BackOff.

**Texts and languages:** every word the player sees is in `Localization`: `UiTexts` is the list and holds the shared
formatting (`NumberStyle`: thousands and decimal marks, per language). Each language is one subclass
(`EnglishTexts`, `RussianTexts`, `GermanTexts` ...: 14 in all, listed in `UiTexts.All`); the compiler refuses a language
while a text is missing. `UiTexts.For(culture)` picks the language from the game's culture name; an unknown one gives
English. Ore names come from the game in its language. Only English and Russian are reviewed; the others were written
with Claude. The flight log writes the same status texts as the dialog, in the game language.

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
| ReturnToStart, Align, FlyHome, HomeAlign, LineUp, Dock, Redock | orange |
| FindWayHome, WaitUnload, Undock while it waits for another miner | yellow |
| Done | light off |
| Pilot in control (someone in a cockpit, no flight running) | white; off when he leaves |
| Aborted: the miner could not go on, Stop, Stop all or emergency stop | red |

The last look stays on the block until the next change. The plugin changes the block's colour and on/off switch and
does not put your old settings back; brightness is not changed. Not tested in game yet. The log has `LIGHT` lines.

**World save:** the flight is not ended. Drills off, input zero, dampeners hold; after the save it goes on in the same
state (`HOLD` and `CONTINUE` in the log). Not tested in game yet.

**Homes.** A miner's home is the registration grid it is docked on (the first locked connector counts, and only a grid
you own; docking on another grid changes nothing). The grid name, grid id and connector name are kept in the miner's own
settings and change only when the miner docks on another grid or connector, never by a flight. No tag is needed on the
grid. It flies from there and returns there, however many registration grids there are. A miner that is not docked has
the home of its running flight, else the stored home (the grid id changes at every game start, so it is found by grid
name and connector name: **the home grid's name must be unique** among your grids), else the one it had before in this
world, else the one in a saved flight that fits it. Without any, it has no home and waits; the dialog offers to assign
one. The dialog lists
only the miners of one home: the one nearest to you (of the homes that have miners; the distance is from your
character, or from what you control). If your place cannot be read, all are listed. Miners that are not listed go
on flying. Dock all, Stop all and the stop-all key act on the miners of all homes. The flight log says
`[Mn] HOME '<name>'` at Start and `ROWS nearest home` when the listed home changes. Log lines start with the tag
only; the `key=` in the `HOME` line tells two miners with one tag apart.

**Ore markers** come from the miner's own detectors and from its home's detectors that are shared: block
working, broadcast on, and an antenna on the mother ship (the rule the game code uses for the player's HUD; it has no
antenna range check). The plugin switches scanning on for those detectors. The flight log's `START` line shows the
`source` detector, and the probe log marks each ore `[miner]` or `[mother]`. Not tested in game yet.

**Nose** = where the drills look (not the ship grid's own forward). The plugin takes it from the point where the game
places each drill's cut. No drills, or drills looking different ways: Start is greyed out,
`Not ready: drill direction unclear`. The flight log (`nose=`, `DRILL` lines) and the probe log (`drill reach`) show
what was read. Not tested in game yet.

* **Alt+Insert** opens the dialog. Pick the ore, press **Start**.
* The **stop-all key** (**F3**) stops the flight at once, where it is (also with the dialog open - not tested yet).
  Entering the miner's cockpit also stops it (except in `Unload waiting`).
* **Players** never stop the miner, on any part of the flight. The log gets a `PLAYER` line.
* **Loose items** never stop it. Where it flies faster than 5 m/s and the rays see a loose item, it slows to 5 m/s
  until 8 m past it. The rays are thin: a small item can be missed (`LOOSE` lines).
* Obstacle check: 9 thin rays from the leading face of the ship box. Something thin or off to the side can be missed.
  A grid or any object that is not rock stops the flight: `Stopped: obstacle - <name>`. Rock does too while undocking;
  in the approach it moves the stop point; drilling and backing out ignore it. Undocking, line-up and docking ignore the mother ship's main grid; the approach and the way home do not. The turn has no obstacle check.
* **In gravity** the plugin steers as the game moves a ship with the dampeners on: input against the hold (down, on a
  level ship) holds the ship less, and is much stronger than the thrusters alone; input along it gives only the thrust
  left over.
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
  In gravity a full ship also keeps 20% of its lift spare: ship + cargo at most 80% of what the thrusters against
  gravity can hold (the `LOAD gravity` line). The thrusters counted are those of the grid direction nearest to up.
  The maximum is the smallest of these thrust limits and the storage space: drills, containers, cockpit and connectors.
  Only what these blocks hold is cargo. What other blocks hold (batteries, reactors, fuel cells and so on) is part of
  the ship's weight.
  The probe log marks each inventory with `storageSpace=True/False`.
* **Cargo over the maximum:** the cargo numbers turn red, Start is greyed out and the status is `Unload waiting`.
  The plugin does not unload (the player or a cargo mod does). A new start is checked before it begins; while drilling, the drills stop at the maximum. If the maximum cannot be worked out, the start is not refused for cargo.
* **No thrust in any of the six directions** (broken ship): Start is greyed out, status `Not ready: no thrust <direction>`.
  In gravity with air at the ship (not in space, not on a moon without air) thrust down is not needed.
* **No antenna / no ore detector** (new, not tested in game): the miner needs its own antenna and its own ore detector,
  both **working** (a switched-off or damaged one counts as missing). Start is greyed out, status
  `Not ready: no antenna` or `Not ready: no ore detector`. The mother ship's shared detector does not replace the
  miner's own. Checked after "not docked" and before the antenna link check. The tooltip's `No antenna` /
  `No ore detector` problems use the same rule. `Power draw` in the tooltip is now what the miner's own blocks draw (it
  was the whole docked network, the mother ship included); the log's `TOOLTIP` line has `gridConsumed=` for the old
  number.
* **Low power** (new, not tested in game): Start is greyed out, status `Not ready: power <supply>/<need> kW`. Docked,
  the base powers the miner, so only the miner's own batteries and other power blocks count. A working thruster draws
  its full rating however little thrust it gives, and in gravity three thrust directions work at once: the need is the
  larger way of each of the three axes, plus all other blocks except batteries. No spare is added. It is checked
  before every trip, not when a saved flight is flown home. Checked against atmospheric miners only. The flight log
  has a `POWERCHECK` line at each Start press.
* **Ore too steep** (in gravity): after Start, status `Not ready: ore too steep` and no flight. The way from the end of
  the departure to the ore is steeper than the thrusters ahead and back can hold with the ship full, 20% spare. The
  flight log's `ROUTE` line has the angles. Another ore can be picked.
  The first missing one is named, in this order: forward, back, left, right, up, down. Checked only before the start.
* A stop sets ship input to zero. Dampeners stay on.
* **Look at the way out and the way to the ore yourself first.**

Automatic stops on straight stretches: 0.3 m off the line, rotated 3 degrees, too fast (2.5 m/s while undocking,
12 m/s in the approach, 3 m/s while drilling and backing out, 11.5 m/s on the fast way back), wrong direction. These also apply in rock; one of
them stops and holds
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

## Yield probe (log only)
`YIELD` lines in the flight log, for every drill, also in manual mining. It changes nothing in the game.
* `YIELD MATERIAL`: each ore and rock: yield item, yield amount, mass per unit, drill time. Written at the first drill tick.
* `YIELD DRILL`: each drill kind: time modifiers, cut shapes, auto conversions.
* `YIELD STEP`: the first 12 mining steps of each drill: counted voxels, game ticks since the step before, cut movement.
* `YIELD WINDOW` (5 s) and `YIELD RUN` (since the run began; 60 s without drilling ends it): counted voxels
  (collect and remove apart), step time, cut speed, kg by the game's formula, storage kg and `gain/formula`.
  1.00 means the formula explains all the cargo. Do not unload or move items during a run.

## Tests
In the `tests` folder: `dotnet run`. The game does not start, but `Game2` must be set (as for the build).
They cover the English screen texts word for word (`ScreenTextTests`), the languages (`LocaleTests`), the rules and maths: nose from the drills, name tags, ore names, load limits, flight limits and
controller, scenario numbers and texts, the state order, the stuck/escape counting, the ore names and the swept cut shape, the nose circle maths, the docked place and turns up to a half turn,
the recorder's box distance and start/end rule. Anything that reads or moves a real ship is **not** covered: only the game can test that.

## Load it
1. Close the game (it locks the DLL).
2. Build the project. `Directory.Build.props.user` has `Pulsar` set, so the build copies `LwAutoMiner.dll` to
   `%AppData%\Pulsar\Modern\Local\`.
3. Start the game. The log shows the version and when the DLL was written.

## Settings
Pulsar's settings button of the plugin opens `LW Auto Miner settings`. The settings are the same for all miners, are
saved to `Config.xml` in the plugin's data folder (see Logs) when the window closes, and are in the flight log
(`SETTINGS` lines). **Not tested in game yet.**

| Setting | Default | Range | Used |
|---|---|---|---|
| Minimum ore cells (lines and list) | 30 | 1 to 500 | list: at once; flights: those started after the change |
| Line spacing, % of drill area | 90 | 50 to 90 | by flights started after the change |
| Stop-all key | F3 | one key, with Ctrl, Alt or Shift if wanted | at once |

* **Minimum ore cells (lines and list):** a line with fewer ore cells in reach is not drilled; a marker with fewer
  ore cells is a leftover: not in the dropdown, and no next trip goes to it.
* **Line spacing:** how far a new line is from its neighbour: this share of the drilling area's width to the sides and
  of its height up and down. Smaller values overlap more.
* **Stop-all key:** click the button, then press the key. A right click brings back F3, so there is always a key.
  Choose a key you do not use for anything else: every press stops the miners.
* A running flight keeps its line settings for all its trips. Press **Stop** and **Start** to use new ones.

## Setup
1. Creative test world, single player.
2. Tag each miner `[M1]`, `[M2]` ... in its grid name, or in the name of one of its blocks. Dock it on its
   registration grid (a ship or a base) with one connector. The registration grid needs no tag: the grid and the
   connector the miner is docked on are its home. A tag is used once per registration grid; miners of another one may
   have it too. There may be several registration grids. See Homes.
3. **Antenna:** put an antenna on the miner and keep it switched on. The registration grid needs one too, and the miner
   must stay in range. Without the link the miner can fly out and mine, but on the way back it keeps waiting in
   `Find way home: no signal`. Start does not check this yet. Seen in game on 29 Nov: after an antenna was added to
   the waiting miner, the link was found and the flight went on to the way home.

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
  box, where it lies around the drill line, and the cargo mass then. Both are read only. Not tested in game yet.
* `LwAutoMiner-manual-*.log` - manual mining recordings.
