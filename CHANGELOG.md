# Changelog

## 0.1.2.0 - in work
* The flight has a job (mining or returning) with a reason; saved in the flight records.
* The way home no longer keeps a corner for every side step of a new line.
* Way home blocked, or no way back out of a tunnel: the miner stops at once with "blocked, pilot interaction required" (no waiting).
* The state TunnelEntry is now TunnelFlight; old saved flights are still read.
* A move to another line that is blocked by rock beside the ship now backs out along the line (up to 40 m) until there is room to move across; the way back from a line does the same.
* Way home blocked by rock and no saved corner is free: the miner backs off up to 300 m in free space (along its line, away from the rock, or any axis) and looks for a way round, a corner or two, before it stops (the mother ship's box is in the way too). The corners of the way out are kept where the miner flew, not where the mother ship was, when she moves.

## 0.1.1.0 - first alpha release
* Flight: undock, fly to an ore marker, drill, come home, dock, wait for unloading, next trip.
* New parallel lines after a line is used up; return by waypoints only where the way bends.
* Drills `Front` or `Down` (level flight for atmosphere miners).
* Several miners at once: one deposit, one miner; waiting for room in the dock and at the way home.
* Ore list with a rough tonnage; tooltip with mass, thrust, power and link; status lights.
* 14 languages, following the game language. English and Russian are reviewed, the others are not yet.
* `Diagnostics` switch in `Config.xml`: the study tools (reports, recorder, probes) are off by default.
* Flight and probe logs roll at about 30 million characters.
* Self-check of the drill reflection at load.
* Docs in English and Russian. MIT license.
* Docking: the last stretch goes the right way when the ship ends beyond the dock point.
* After a world load, a ship the game has no place for yet waits instead of stopping the flight control.
