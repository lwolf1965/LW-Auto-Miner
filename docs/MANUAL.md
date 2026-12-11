# LW Auto Miner: user manual

Русская версия: [MANUAL.ru.md](MANUAL.ru.md)

LW Auto Miner (Space Engineers 2, Pulsar client plugin) flies a tagged miner ship from its registration grid (the ship or base it is docked on) to an ore marker,
drills, comes home, docks and waits to be unloaded. Then it can fly the next trip. It mines. It does not unload:
unloading stays with you or with LW Cargo Manager.

> **The miner is a working machine. It does not stop for players. Keep out of its way.**
> Alpha: use a test world first. The miner starts docked in open space, not inside a hangar.

## 1. Setup
1. Tag each miner `[M1]`, `[M2]` ... in its grid name. Dock it on its home: a base or a ship (with more than one
   connector locked, the first one counts). The home needs no tag. The grid and the connector that the miner is docked on
   are its home; the plugin keeps them in the miner's own settings, one file per world (`LwAutoMiner\Worlds` in the game's user-data folder, written whenever the game saves the world), not in a flight.
   Dock the miner on another grid or connector, by hand, and that is its new home. Several homes are fine.
   Docking on a grid that is not yours changes nothing.
   **The home grid's name must be unique** among your grids. The game gives every grid a new id at each start, so after
   a load the plugin finds the home again by its grid name and connector name. If two of your grids share a name, rename one.
2. A miner that was never docked has no home; its dialog offers to assign one, as before.
3. The miner needs, working, on its own grid: an **antenna** (kept on; the home needs one too), an **ore detector**,
   a **gyroscope**, a **cockpit or flight controls**, **drills**, and **thrusters in all six directions**. A thruster that is
   only switched off counts: the plugin switches thrusters on at undock.
4. Power: the miner's own batteries, reactors and so on must cover what it needs to fly (the thrusters of the stronger side
   per axis plus the other consumers). A docked miner does not count the base's power.
5. Hydrogen: if the miner has hydrogen tanks, they must be at least **30 % full**. No tanks, no check.
6. Nobody may sit in the miner's cockpit, and mouse-aim steering must be off.
7. Optional: a light block with `[AM STAT]` in its name shows what the miner does (white, blue, purple, green, orange,
   yellow, red; off when done).
8. Only grids **you own** are used (the block owner, or the grid owner when the block has none, is you). A tagged miner or
   home of another player is ignored: the log says `carries a tag but is not yours`. On a world you host, guests get no
   warning that an empty miner flies near them. Tell them. The plugin works only in a single-player world or a world you host;
   on someone else's server it does nothing.

## 2. Using it
Open the miner dialog with **Alt+Insert**. Each tagged miner has a card: **Miner**, **Resources**, **Cargo**, **Ore**,
**Drills**, and the buttons **Start**, **Dock**, **Stop**. **Dock all** and **Stop all** are at the bottom.

* **Ore list:** every ore marker the detectors see, grouped by ore; inside an ore the best trip is first. The row shows the
  ore, the distance and the predicted tonnage: `Iron · 120 m · ~250 t`. `… t` = not counted yet, `? t` = cannot be read.
  Better means more tonnes (capped at the miner's cargo limit) for less distance. You choose; the list is only a guide.
  The ore names are the game's own.
* **Drills:** `Front` (the default) or `Down`. `Down` is for a miner in gravity whose drills point down: it flies level to
  above the ore and goes straight down. Set it before Start. It is saved by grid name. If it does not match where the
  drills really look, Start says `Not ready: drills point ...`.
* **Start** flies to the picked marker. If Start is grey or the status says `Not ready: ...`, the text tells why (see 5).
* **Next trips:** after unloading, the miner goes to the **marker of the same ore nearest to the last one** that is not a
  leftover, until none is left.
* **Dock** brings the miner home now. **Stop** stops it where it is. **Stop-all key** (default F3) stops every miner at once.
* **Tooltip:** hover the miner's name for mass, cargo limit, thrust per direction, engines, power, drills and link.
  Problems are in red.

## 3. What a trip does
Undock, fly out 20 m, turn to the marker, fly to the rock, drill along a straight line to the far side of the ore box
(it removes rock and collects ore; in ore it circles its nose), come back out, fly home, line up, dock, wait for unloading.
When a line is used up and the cargo has room, it moves to a new parallel line where the most ore is left. When the cargo is
full or no good line is left, it goes home. A flight ends with `Done, docked`. If something goes wrong it stops with
`Stopped: <reason>`.

On the way it checks for obstacles with thin rays. A grid in the way stops the flight; players and loose items do not.
If the miner gets stuck in rock it tries to free itself (nose circle, back-off, wiggle). If that fails it goes back
and stops with `Stopped: stuck in rock`.

A miner that is flying home after the world was saved and loaded again can be resumed with **Dock**.

## 4. Several miners
One deposit, one miner: an ore marker that another flight works on, or whose box overlaps that flight's box, is shown in an
orange row and cannot be started. A miner waits (`Waiting for <miner>`) in the dock before take-off and before it flies
home when another miner is in its way. If two wait for each other for 60 s, both stop (`Stopped: waiting for ...`).

## 5. Why it will not start
`Not ready:` followed by one of: two grids with the tag, more than one connector locked, not docked on the
home, no antenna, no ore detector, no antenna link, someone in the cockpit, mouse-aim steering active, no flight
controls, no working gyroscope, connector or drill direction unclear, no thrust (with the direction), drills point another way,
power too low (`power 1600/4185 kW`), **hydrogen too low (`Fill the hydrogen tanks first (12% of 30%)`)**, no ore detected, ore too steep.
`Unload waiting` means the cargo is over the safe maximum: unload it first.

## 6. Settings
Pulsar's settings button of the plugin. Saved in `Config.xml` in the plugin data folder when the window closes.

| Setting | Default | Range |
|---|---|---|
| Minimum ore cells (lines and list) | 30 | 1 to 500 |
| Line spacing, % of drill area | 90 | 50 to 90 |
| Stop-all key | F3 | one key (right click restores F3) |

A running flight keeps its line settings. Press **Stop** and **Start** to use new ones.


## 7. Good to know
* **Language:** the plugin follows the game language. It has 14: English, Czech, German, Spanish, French, Italian, Japanese,
  Korean, Polish, Portuguese (Brazil), Russian, Turkish, Chinese (Simplified) and Chinese (Traditional). Any other language
  shows English. English and Russian are the reviewed ones; the others are not checked by native speakers yet.
* **All tonnages are approximate.** The plugin counts ore cells in the marker's box and multiplies by a measured mass per cell
  (it differs by ore: iron about 357 kg, silicon 194, gold 176, nickel 37, magnesium 39; other ores use a default).
  It is enough to decide what to drill, not to plan to the tonne. The figures are for the game as it is (vanilla): they give the
  size of a deposit to choose by. Mods that change drills, containers or the ore flow give other numbers, and there are too many
  combinations to support; the tonnage of a modded game is for orientation only.
* **Hydrogen tanks:** a tank in `Auto` mode gives and takes hydrogen. A docked miner with full tanks next to a registration grid with
  space can lose its hydrogen to it. Put the miner's tanks in `Charge` mode while docked (the plugin does not
  change tank modes). Thrusters can be left off while docked: the plugin switches them on at undock.
* **The registration grid** should stand still while a miner docks. A miner on its way home waits in `Find way home` until it stops.
* **World save:** a flight holds still while the world saves and goes on after it.

## 8. Logs
`%AppData%\Pulsar\Modern\Data\LwAutoMiner\`: `LwAutoMiner-flight.log` (flights; the first line of a flight shows
`DLL written <time>`). A log file is closed at about 30 MB: the old one is kept as `.previous` and a new one starts.
When you report a problem, attach the end of `LwAutoMiner-flight.log`.

## 9. Known limits (alpha)
* Planet mining has had few tests. The miner does not search for ore itself: you pick a marker the detectors show.
* The plugin reads some drill data by reflection. If a game update changes it, the log at load says so.
* Harmony patches stay until the game closes.
* The terrain is not read: a hill higher than the cruise height of a `Down` miner stops the flight.
* Not tested with other players in the world yet.
* The ore detectors of tagged ships keep scanning while the world is loaded, also when no flight runs.
* Known bugs, and what to do about each: [KNOWN_BUGS.md](KNOWN_BUGS.md).
