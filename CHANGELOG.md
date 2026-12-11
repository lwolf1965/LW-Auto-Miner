# Changelog

## 0.1.2.0 - in work
* The flight has a job (mining or returning) with a reason; saved in the flight records.
* The way home no longer keeps a corner for every side step of a new line.
* Way home blocked, or no way back out of a tunnel: the miner stops at once with "blocked, pilot interaction required" (no waiting).
* The state TunnelEntry is now TunnelFlight; old saved flights are still read.
* A move to another line that is blocked by rock beside the ship now backs out along the line (up to 40 m) until there is room to move across; the way back from a line does the same.
* Way home blocked by rock and no saved corner is free: the miner backs off up to 300 m in free space (along its line, away from the rock, or any axis) and looks for a way round, a corner or two, before it stops (the registration grid's box is in the way too). The corners found (and the saved corners of the way out) are flown one straight move after the other with the rotation held: a miner with its drills in the rock cannot turn 180 degrees on the spot (M1 and M5, 9 Dec); the way home goes on from the last corner.
* Drilling start: the asteroid bodies are also looked for along the whole drill line (rays 80 m only found the near ones), so ore in a body farther in is seen and the line is not ended at once as "no ore" (M1 and M5, 9 Dec: 0 cells, 4 s). The corners of the way out are kept where the miner flew, not where the registration grid was, when it moves.
* Way home: the whole way is planned before the flight, also when the way is clear or the saved corners are free: the move from the last corner to home is checked against the asteroid data and the registration grid's box (it may have moved, 9 Dec: M1 flew the detour into the rock beside it), going over the detour waypoints round it and backing off in free space where a move is blocked.
* The corners the miner flies back through (saved ones and the ones found round the rock; near the registration grid they are planned again) become its way out, so a stop and a Dock press go on from them.
* No tag on the home any more: the grid a miner docks on needs no `[Base ...]` or `[Mother ...]` name. The registration grid (home) of a miner is the grid and connector it is docked on; docking on another grid or connector makes that the new home, and it is remembered by the grid id. The refusal "no mother ship tag" is gone (the text is now "no registration grid"). Miner tags `[M1]` stay.
* Departure from a dock with rock ahead (M1, 9 Dec: rock 21 m above the pad): the leg out of the dock stops short of the rock, with room to turn, instead of stopping the flight.
* Short legs near rock: the obstacle rays of a turning leg look only 1.5 m past its end, so a short move home beside the rock is not stopped by rock beyond it.
* A restored flight that goes home by itself (no drill run) finds the asteroid bodies itself and plans its way home like any other.
* Miner dialog: a click on the miner's name opens its own window with all its data and its settings, Apply and Cancel. The drills side and the line spacing (own value, or the plugin's) are settings of the miner, kept in `LwAutoMiner-miner-settings.json`; the drills dropdown left the ore dialog. Locked during a flight. Texts in all 14 languages.
* Registration grid: the dock point is reached over a point on the dock line when it lies inside the grid's box (a connector in a recess or on the far side): the way goes round the box to that point and the last move runs along the dock line. Log line `DETOUR home: the dock point is inside her box`.
* Cargo stall: a hold is called full when little ore comes in only above 0.9 of the load limit (it was half), so a thin deposit or a stuck miner no longer sends a half-empty miner home.
* A grid is used only when every block the plugin could switch is yours; before, the owner of the first block decided (PluginHub re-review note).
* Another miner in the way of a leg now makes the miner stand and wait until it is gone, also on the last move into the dock (two miners coming home together); before, only the straight legs waited and the last move ended the flight with "obstacle". The heading is held while it waits, and the time does not count for the leg. After 180 s it stops as with any obstacle.
* The look along the way home (the check of saved corners and of the planned moves) now looks from the same faces the flight does; a slanted way looked from one face only, so a way found clear could stop the flight later.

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
* Fix (PluginHub review): the plugin compiles through Pulsar's compiler. The drill data and the mining probe no longer name `DictionaryReader` (CS0433).
* Fix (PluginHub review): only grids owned by the local player are miners or homes. A guest's tagged grid on a hosted world is ignored.
* Docs: known bugs and limits updated (other players, saved flights, way home, half-full hold).
