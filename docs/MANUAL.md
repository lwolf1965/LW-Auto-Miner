# LW Auto Miner: user manual

Русская версия: [MANUAL.ru.md](MANUAL.ru.md)

LW Auto Miner (Space Engineers 2, Pulsar client plugin) flies a tagged miner ship from its mother ship to an ore marker,
drills, comes home, docks and waits to be unloaded. Then it can fly the next trip. It mines. It does not unload:
unloading stays in LW Cargo Manager.

> **The miner is a working machine. It does not stop for players. Keep out of its way.**
> Alpha: use a test world first. The miner starts docked in open space, not inside a hangar.

## 1. Setup
1. Put `[Big dady]` or `[I a Mama]` in the mother ship's grid name, or in a block name. Several mother ships are fine.
2. Tag each miner `[M1]`, `[M2]` ... in its grid name. A tag is used once per mother ship. Dock the miner with **one** connector.
3. The miner needs, working, on its own grid: an **antenna** (kept on; the mother ship needs one too), an **ore detector**,
   a **gyroscope**, a **cockpit or flight controls**, **drills**, and **thrusters in all six directions**. A thruster that is
   only switched off counts: the plugin switches thrusters on at undock.
4. Power: the miner's own batteries, reactors and so on must cover what it needs to fly (the thrusters of the stronger side
   per axis plus the other consumers). A docked miner does not count the base's power.
5. Hydrogen: if the miner has hydrogen tanks, they must be at least **30 % full**. No tanks, no check.
6. Nobody may sit in the miner's cockpit, and mouse-aim steering must be off.

## 2. Using it
Open the miner dialog with **Alt+Insert**. Each tagged miner has a row: **Miner**, **Resources**, **Cargo**, **Ore**,
and the buttons **Start**, **Dock**, **Stop**. **Dock all** and **Stop all** are at the bottom.

* **Ore list:** every ore marker the detectors see, grouped by ore; inside an ore the best trip is first. The row shows the
  ore, the distance and the predicted tonnage: `IronOre · 120 m · ~250 t`. `… t` = not counted yet, `? t` = cannot be read.
  Better means more tonnes (capped at the miner's cargo limit) for less distance. You choose; the list is only a guide.
* **Start** flies to the picked marker. If Start is grey or the status says `Not ready: ...`, the text tells why (see 4).
* **Next trips:** after unloading, the miner goes to the **biggest marker of the same ore** that is not a leftover, until none is left.
* **Dock** brings the miner home now. **Stop** stops it where it is. **Stop-all key** (default F3) stops every miner at once.
* **Tooltip:** hover the miner's name for mass, cargo limit, thrust per direction, engines, power, drills and link.

## 3. What a trip does
Undock, fly out 20 m, turn to the marker, fly to the rock, drill along a straight line to the far side of the ore box
(it removes rock and collects ore; in ore it circles its nose), come back out, fly home, line up, dock, wait for unloading.
A flight ends with `Done, docked`. If something goes wrong it stops with `Stopped: <reason>`.

A miner that is flying home after the world was saved and loaded again can be resumed with **Dock**.

## 4. Why it will not start
`Not ready:` followed by one of: two grids with the tag, no mother ship tag, more than one connector locked, not docked on the
mother ship, no antenna, no ore detector, no antenna link, someone in the cockpit, mouse-aim steering active, no flight
controls, no working gyroscope, connector or drill direction unclear, no thrust (with the direction), drills point another way,
power too low (`power 1600/4185 kW`), **hydrogen too low (`Fill the hydrogen tanks first (12% of 30%)`)**, no ore detected, ore too steep.
`Unload waiting` means the cargo is over the safe maximum: unload it first.

## 5. Settings
Pulsar's settings button of the plugin. Saved in `Config.xml` in the plugin data folder when the window closes.

| Setting | Default | Range |
|---|---|---|
| Minimum ore cells (lines and list) | 30 | 1 to 500 |
| Line spacing, % of drill area | 90 | 50 to 90 |
| Stop-all key | F3 | one key (right click restores F3) |

A running flight keeps its line settings. Press **Stop** and **Start** to use new ones.

## 6. Good to know
* **All tonnages are approximate.** The plugin counts ore cells in the marker's box and multiplies by a measured mass per cell
  (it differs by ore: iron about 357 kg, silicon 194, gold 176, nickel 37, magnesium 39; other ores use a default).
  It is enough to decide what to drill, not to plan to the tonne.
* **Hydrogen tanks:** a tank in `Auto` mode gives and takes hydrogen. A docked miner with full tanks next to a mother ship with
  space can lose its hydrogen to the mother ship. Put the miner's tanks in `Charge` mode while docked (the plugin does not
  change tank modes). Thrusters can be left off while docked: the plugin switches them on at undock.
* **Two miners** do not work in ore boxes that overlap, and one waits for the other on the way (`TRAFFIC` in the log).
* **The plugin language follows the game language** (Russian for `ru-*`, English otherwise).

## 7. Logs
`%AppData%\Pulsar\Modern\Data\LwAutoMiner\`: `LwAutoMiner-flight.log` (flights; the first line of a flight shows
`DLL written <time>`), `LwAutoMiner-probe.log`, `LwAutoMiner-mother.log`, `LwAutoMiner-manual-*.log` (manual mining recordings).
When you report a problem, attach the end of `LwAutoMiner-flight.log`.

## 8. Not done yet
Planet mining has had few tests. The miner mines one straight line per trip, not a whole deposit. Mining all of one ore is not in scope.
