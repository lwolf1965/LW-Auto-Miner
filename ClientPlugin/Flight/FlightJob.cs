namespace ClientPlugin.Flight;

/// <summary>What the miner does: it mines, or it goes home. The way home is one job whatever the reason.</summary>
internal enum FlightJob { Mining, Returning }

/// <summary>Why the miner goes home.</summary>
internal enum JobReason { None, Recalled, CargoFull, EndOfBox, NoMoreOre, NoRock, NoNewLine, GaveUp }
