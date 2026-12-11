# Known bugs

Status of **LW Auto Miner 0.1.1.0 (alpha)**. These problems are known. They are not fixed in this version.
Other limits of the alpha are in the [README](../README.md#known-limits-alpha).
If a miner is stuck, fly it to its dock by hand.

## 1. The straight way home can be blocked by the asteroid
After the last line the miner turns at the first save point and flies straight to the dock. If the asteroid surface is
close to the turn, the flight stops with `Stopped: obstacle - terrain or object`.
* The miner stays where it is. Fly it out of the rock and dock it by hand.
* Pressing **Dock** later can start the way home again. It is blocked again if the rock is still there.

## 2. After a blocked way home the miner can fly a long zig-zag
When the straight way home is blocked, the miner goes back through its saved waypoints. The list also holds the side
steps between drill lines, so the miner flies all of them backwards: many 90 and 180 degree turns, legs of 7 to 40 m,
several minutes. It is slow and looks strange. It is harmless: the ship does not touch anything. If the registration grid
moves in the meantime, the way is checked again and the miner flies home straight.

## 3. A miner beside the first line can push into rock
This happens after a world load or a stop, when the miner stands at the start of a side line and the way sideways to
the first save point is blocked by rock. The miner pushes sideways with full thrust and ends with
`Stopped: time limit` or `Stopped: off the line`. If the same stop happens again at the same spot it waits for the pilot.
* Fly the miner into free space and dock it by hand.

## 4. The status text depends on how it was blocked
The same situation (the miner cannot move) shows different texts: `off the line`, `time limit`,
`obstacle - terrain or object`. A single text is planned.

## 5. The game's connector sometimes does not lock (game problem)
The miner stands at the dock point, 0.03 to 0.05 m off and turned 0.04 degrees, and asks the game's connector pull.
The game does not connect, and the flight ends with `Stopped: docking failed` after about 13 s.
* Seen with M1 (the connector turned 4.7 degrees, the pull showed `Paired, Aligning` and then dropped) and with M5
  (the pull stayed `Idle` for 13 s, in all 3 tries; the position was the same each time).
* The game log shows no error. The plugin has done its part: the ship is at the dock point.
* Press **Dock** again. M1 docked at once on the next try. If it does not lock, dock the miner by hand.

## 6. After a world load a miner that was in the rock goes home by itself
The miner flies back to the start of its line. If it stops again for the same reason within 1 m of the last stop, or
cannot dock in 3 tries, it waits for the pilot. A pilot who sits in the miner or leaves it starts the tries again.

## 7. A move between two saved waypoints can cross rock
The saved waypoints of the way out are thinned (straight ones dropped) and the rock between the rest is not checked.
Seen on 9 Dec (M5): on the way home the second of 14 waypoints was a 41.6 m move with rock at 10.2 m, and the flight
stopped with `Stopped: obstacle - terrain or object`.
* The miner stays where it is. Fly it out of the rock and dock it by hand. **Dock** again leads to the same waypoint.
* A fix is planned: every move between saved waypoints is to be checked and planned round.

## 8. A miner can come home with the hold half full
If less than 200 kg comes in for 30 s while the hold is at least half full, the plugin calls the hold full. In thin ore,
or when the miner is stuck and circling, this happens too early. Seen on 9 Dec: M1 came home with 42.6 t of 78 t.
* Nothing is lost. The miner unloads and goes again.
* A fix is planned: the share of the cargo limit is to rise.

## 9. A miner in thin ore can repeat stuck and back-off cycles
Seen on 9 Dec (M1): four times in about eight minutes the miner got stuck, backed off and circled its nose again.
It got out each time, but slowly. The cause is not found yet.

## 10. Other players
* The plugin uses only grids you own. A guest's tagged grid is ignored. This has not been tested with other players yet.
* The miner does not stop for players. Guests get no warning that an empty miner flies near them.
* The ore detectors of tagged ships keep scanning while the world is loaded, also when no flight runs.

## 11. Saved flights of a newer version are not read
The flights file of a world (`LwAutoMiner\Worlds\<save id>.flights.json`) of a newer version can hold a flight state that an older version does not know. The older version
leaves the file unchanged, loads no saved flights and logs `SAVE file ... is not used and not changed`. Going back to the
newer version reads the file again. Do not switch versions with flights waiting to be resumed.

## 12. Loading an older save drops the way home and the drill data
The flight records are written with each world save, with the world's game time. A save that is more than a minute older
than its file keeps only the newest record of each miner with its dock; the way and the drill data are dropped. A miner
outside goes home from where it is, with a new way search, also if it was in a tunnel.

## 13. Mods that change the game's rules
The plugin is tested with the game as it is. Mods that change how mining or cargo works can break its numbers:
- A mod that multiplies the ore flow or the size of the containers can fill the hold faster than the cargo is looked at. The
  miner now stops early when the cargo grows fast (the log says `CARGO growing ... stopping early`), but a very large
  flow can still pass the limit by some tonnes. A ship over its limit may not start or hold its line.
- A mod that makes a miner collect stone or other items, with a converter on board, changes the mass during the flight and
  the ore it brings home. The mass is read every step, but the mined amounts in the results count ore items only, so
  converted ore is counted as mined. Tonnage figures from such a ship are not reliable.
- The tonnage figures (the list and the mined amounts) are for the game as it is, for orientation of the size of a deposit.
  Modded drills or containers give other numbers per trip, and the plugin also learns the mass per ore cell from every trip,
  so a modded trip changes the later figures. Mods are not supported in the tonnage; there are too many combinations.

## Report a bug
See [Bug reports](../README.md#bug-reports) in the README. Please add the end of `LwAutoMiner-flight.log`.
