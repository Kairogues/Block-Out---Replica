# Block Out! Replica

The core puzzle domain for a *Block Out!*-style color-sorting sliding-block game, defining the deterministic board state, pieces, exits, and win/lose lifecycle.

## Language

**Board**:
The bounded 2D playfield of **Cells** and boundary **Gates** for a single **Level**.
_Avoid_: Grid, map, stage, arena

**Cell**:
A single unit position on the **Board**, either open playable space or a **Wall**.
_Avoid_: Tile, slot, square

**Wall**:
An immovable, impassable **Cell** that no **Block** can occupy or pass through.
_Avoid_: Obstacle, barrier, void

**Block**:
A movable, non-rotating colored polyomino occupying one or more contiguous open **Cells** on the **Board**.
_Avoid_: Piece, shape, polyomino

**Frozen Block**:
A **Block** encased in ice with a countdown number that cannot move until that many other **Blocks** have exited through **Gates**, at which point it thaws into a normal **Block**.
_Avoid_: Ice block, countdown block, locked block

**Color**:
The categorical identity that matches a **Block** to its valid **Gate**(s).
_Avoid_: Team, type, group

**Gate**:
A colored opening along a **Board** boundary through which matching **Blocks** leave play.
_Avoid_: Exit, door, shredder, portal

**Level**:
A self-contained puzzle combining a **Board** layout, initial **Blocks**, **Gates**, and a **Timer** duration.
_Avoid_: Stage, puzzle

**Timer**:
The per-**Level** countdown that starts on the first player drag and ends the **Level** in a loss if it expires while any **Block** remains.
_Avoid_: Clock, countdown

**Move**:
One continuous drag of a single **Block** across connected open **Cells** to a new resting position or out through a **Gate**.
_Avoid_: Step, turn, drag, action
