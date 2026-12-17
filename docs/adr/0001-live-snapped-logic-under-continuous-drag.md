# Live-snapped discrete logic under continuous drag

To combine *Block Out!*'s smooth, continuous dragging with a 100% deterministic, Unity-free simulation and automated solver, the visual **Block** moves continuously toward the pointer in `Update` via a pure math **Cell**-based axis-separated sweep directly against the logical **Board**'s integer occupancy (`Walls` and idle **Blocks**), while continuously feeding its rounded anchor (`RoundToInt`) into the logical **Board**. Logic updates the dragged **Block**'s integer position whenever the rounded anchor enters a valid, reachable unoccupied placement and immediately evaluates **Gate** exits on that snapped state, so releasing the pointer only visually eases to Logic's already-valid anchor.

## Considered Options

- **Pure physics source of truth (boxcast gates & collider-owned state)**: Rejected because float physics state couples rules to Unity, breaks fast pure-C# solver search, and introduces subtle corner-overlap / gate-hitbox discrepancies.
- **Unity Physics (`Rigidbody` + compound `BoxCollider`s) for visual drag sliding**: Rejected because `FixedUpdate` causes frame-rate stutter on WebGL, compound colliders snag on flush seams between adjacent idle **Blocks**, and dynamic colliders add unnecessary sync overhead when the **Board** already owns exact integer occupancy.
- **Commit to Logic only on pointer release**: Rejected because *Block Out!* triggers **Gate** exits mid-drag the instant a **Block** crosses the `0.5` **Cell** midline into **Gate** alignment (both toward and sideways), which falls out naturally when Logic tracks the live snapped anchor.

## Consequences

- Only one **Block** may be dragged at a time so all idle **Blocks** remain stationary at exact integer **Cells**, letting the pure math drag sweep query the logical **Board** directly with zero Physics collider synchronization.
- The dragged **Block** uses a `~0.80`-**Cell** collision box against full `1.0`-**Cell** obstacles (`±10%` passive corridor wiggle, mathematically immune to diagonal corner-squeezing) with speed-capped `≤ 0.25`-**Cell** sub-stepping to prevent tunneling or skipping **Gates**; Logic independently guards transitions by checking occupancy and reachability.
- **Gate** exit checks run only for the actively dragged **Block** once drag engages (past the screen-space drag threshold), so pre-aligned or newly unblocked idle **Blocks** never spontaneously exit.
