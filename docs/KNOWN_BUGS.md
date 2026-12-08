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
several minutes. It is slow and looks strange. It is harmless: the ship does not touch anything. If the mother ship
moves in the meantime, the way is checked again and the miner flies home straight.

## 3. A miner beside the first line can push into rock
This happens after a world load or a stop, when the miner stands at the start of a side line and the way sideways to
the first save point is blocked by rock. The miner pushes sideways with full thrust and ends with
`Stopped: time limit` or `Stopped: off the line`. After 3 tries it waits for the pilot.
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

## 6. After a world load a miner that was in the rock goes home by itself, 3 tries
The miner flies back to the start of its line. If it cannot dock in 3 tries, it waits for the pilot.

## Report a bug
See [Bug reports](../README.md#bug-reports) in the README. Please add the end of `LwAutoMiner-flight.log`.
