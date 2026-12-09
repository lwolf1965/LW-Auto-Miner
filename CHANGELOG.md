# Changelog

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
