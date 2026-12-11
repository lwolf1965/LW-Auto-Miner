# LW Auto Miner

Русская версия: [README.ru.md](README.ru.md)

A client plugin for **Space Engineers 2** (Pulsar). It flies a tagged **miner ship** from its registration grid (the ship or base it is docked on) to an
ore marker, drills, comes home, docks and waits to be unloaded. Then it flies the next trip.
It mines. It does not unload: unloading stays with you or with LW Cargo Manager.

> **ALPHA. The miner is a working machine. It does not stop for players. Keep out of its way.**
> Use a test world first. The miner starts docked in open space, not inside a hangar.

## What it does
* Finds the ore markers your detectors see and lists them, best trip first, with a rough tonnage.
* Flies out, drills along a line through the ore box (removes rock, collects ore), comes back, docks.
* After a line is used up it moves to a new parallel line, until the cargo is full or no ore is left.
* Works in space and on planets. Miners with their drills pointing down are supported (**Drills: Down**).
* Several miners can work at once. One deposit, one miner.
* Status lights, a tooltip with mass, thrust and power, a stop-all key.
* The plugin speaks **14 languages** and follows the game language.

## Install
1. In the game, open Pulsar's plugin list and enable **LW Auto Miner**.
2. Restart the game.

## Quick start
1. Name the miner `[M1]`. Dock it on a ship or base: that grid is its registration grid (its home). No tag is needed on the home. Only grids you own are used; docking on a grid you do not own changes nothing. With more than one connector locked, the first one is used.
2. To change its home, dock it on another grid or connector. The home is kept in the miner's own settings, not in a flight. The home grid's **name must be unique** among your grids: the game gives a grid a new id at every start, so after a load the plugin finds the home again by its grid name and connector name. If two of your grids have the same name, rename one.
3. The miner needs working antenna, ore detector, gyroscope, cockpit, drills and thrusters in all six directions.
4. Press **Alt+Insert**, pick the ore, press **Start**. **F3** stops every miner at once.

Full guide: [docs/MANUAL.md](docs/MANUAL.md) (English), [docs/MANUAL.ru.md](docs/MANUAL.ru.md) (Русский).

## Languages
English, Čeština, Deutsch, Español, Français, Italiano, 日本語, 한국어, Polski, Português (Brasil), Русский, Türkçe,
简体中文, 繁體中文. English and Russian are the main ones. The other texts were written with the help of Claude and have not
been checked by native speakers yet: corrections are welcome.

## Known limits (alpha)
* Planet mining has had few tests. Asteroids and moons are tested more.
* The plugin reads some drill data by reflection. A game update can break that; the plugin logs it at load.
* Harmony patches stay in memory until the game closes (there is no unpatch on unload).
* Starting very close to the registration grid's hull, and docking after a long flight, are tested little.
* Texts in languages other than English and Russian are not reviewed by native speakers.
* It works only in a single-player world or a world you host (the game's in-process server). On someone else's server it does nothing.
* On a hosted world it uses only grids owned by the host player (a tagged grid of a guest is ignored). It has not been tested with other players yet. It does not stop for players: guests get no warning that an empty miner is flying near them.
* The ore detectors of tagged ships keep scanning while the world is loaded, also when no flight runs.
* More known problems, with what to do about them: [docs/KNOWN_BUGS.md](docs/KNOWN_BUGS.md).

## Bug reports
Open an issue on GitHub and attach the end of `LwAutoMiner-flight.log` from
`%AppData%\Pulsar\Modern\Data\LwAutoMiner\`. Say what the status showed and what you expected.

## Build and tests
`dotnet build LwAutoMiner.sln -c Release` and `dotnet run --project tests`. `Game2` must point at the game's folder.
Developer notes of the test builds: [docs/DETAILS.md](docs/DETAILS.md).

## License
MIT, see [LICENSE](LICENSE). Not affiliated with Keen Software House. Space Engineers is their trademark.
