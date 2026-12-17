# Read runtime-immutable LevelData directly in Logic

To avoid maintaining a parallel set of pure-C# DTO structs (`LevelDefinition`, `BlockDefinition`, `GateDefinition`, `CellCoord`) and mapping code (`ToDefinition()`) under a tight delivery timeline, headless Logic classes (`BoardState`, `LevelValidator`, `LevelSolver`) read the runtime-immutable `LevelData` `ScriptableObject` and `UnityEngine.Vector2Int` directly. Logic remains strictly decoupled from `MonoBehaviour`, `GameObject`, `Transform`, `Physics`, `Time`, `Input`, and scene/rendering APIs—preserving deterministic, headless simulation and EditMode testability—while accepting `UnityEngine.CoreModule` solely for read-only config and integer coordinate value types.

## Considered Options

- **`LevelData.ToDefinition()` mapping into `noEngineReferences` pure-C# DTOs**: Rejected for this project because duplicating every config struct and maintaining a conversion adapter adds boilerplate with no practical gain when EditMode tests and the Editor solver already run inside Unity.
- **Pure-C# `ILevelData` interface wrapping `LevelData`**: Rejected because it still requires custom coordinate structs and wrapper allocations to hide `Vector2Int`.

## Consequences

- `LevelData` keeps all serialized fields `[SerializeField] private` with read-only public properties, so runtime code can never mutate an asset; the Custom Inspector mutates fields only via `SerializedObject` / `SerializedProperty` (preserving native Undo/Redo).
- EditMode unit tests construct lightweight synthetic **Levels** via an `internal static LevelData CreateForTest(...)` factory exposed with `[InternalsVisibleTo]`, without opening public runtime setters.
- The Logic assembly cannot enable `noEngineReferences: true` because it references `UnityEngine.CoreModule` for `ScriptableObject` and `Vector2Int`; strict Logic/Visual separation is enforced by keeping all scene, physics, input, and rendering code out of Logic classes.
