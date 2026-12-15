# Orders

Simultaneous orders, in the spirit of Frozen Synapse. The tower freezes. Every archer
plans two seconds of moves with a ghost of themselves, alone against the frozen world.
Then the world restarts and every archer carries out their orders at the same time -
exactly as planned, whatever the others did. Guess where they will be, not where they
are.

A mod for **FortRise 5** (>= 5.3.3).

## Installation

1. Install FortRise 5 and start the game through `FortRise.exe`.
2. Copy `release/Ebe1.Orders` into `<TowerFall>/FortRise/Mods/`.

Settings are under **Options > Mods > Orders**. Log lines go to
`<TowerFall>/FortRise/Logs/`.

## Usage

Tick the **Orders** variant in the `EBE1 MODS` column of the versus variants screen,
or turn on "Variant activated even when variant is not selected". It applies to every
versus mode, not to Quest, Dark World or Trials.

## The cycle

1. **PLAN YOUR MOVES** - the tower freezes: archers, arrows, platforms, everything.
2. **PLAN** - each archer gets a see-through ghost and plays it live, with their own
   controller, for two seconds. Run, jump, dodge, shoot: the ghost's arrows fly too,
   so you see where the shot goes. The ghost meets only the walls and floors - it
   picks nothing up, hits nobody and cannot die. Everyone plans at the same time, on
   the same screen: you can watch the others plan, and change yours.
3. **GO!** - the ghosts vanish; their paths stay drawn as dotted lines, with a cross
   where each one ends.
4. **Action** - the world restarts and every archer replays exactly what their ghost
   did, button for button, for two seconds. The planned paths fade out while it
   happens, so you can compare plan and reality. Then back to 1.

When the round is won, the orders stop and the end of the round plays normally.

**Bots play live.** A bot (LoaderAI / Kepler) has no ghost: it stays frozen during
the plan and plays in real time during the action.

## Settings

Every setting is also reachable from the variants screen: highlight the **Orders**
box and press the left upper shoulder (`Alt2`).

| Setting | Effect |
|---------|--------|
| Variant activated even when variant is not selected | orders in every match |
| Order length (seconds) | how much each plan covers, 1 to 4 (default 2) |
| Plan speed (%) | the ghost plays in slow motion for precise planning: at 50 %, two seconds of orders take four to plan (default 100) |
| Show planned paths | the dotted paths and end crosses |
