[AI work guide](AI_WORK_GUIDE.md) | [Common development rules](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)
[한국어](README.ko.md) | [English](README.en.md)

# Force Raid Direction

A RimWorld 1.7 mod that controls the map edge or corner from which hostile raids enter. It supports weighted probability selection and ordered eight-direction priority selection. Each faction can inherit the global method or override it with its own weights or priority order.

- **Game version:** RimWorld 1.7
- **PackageId:** `TSA.ForceRaidDirection`
- **Required dependency:** Harmony (`brrainz.harmony`)
- **Project:** `Source/ForceRaidDirection.csproj`
- **Output DLL:** `Assemblies/ForceRaidDirection.dll`
- **Source:** [RimWorldLilly/Force-Raid-Direction](https://github.com/RimWorldLilly/Force-Raid-Direction)

> This guide describes the committed C# implementation. Actual results can depend on RimWorld 1.7 raid generation, terrain, arrival workers, and Harmony patch order. Documentation alone does not prove every in-game combination has been tested.

## 1. Processing overview

The mod loads its `ModSettings` and registers Harmony patches at startup. Normal hostile raids are adjusted immediately before the raid worker runs. Manhunter packs use a separate transpiler that constrains pawn entry-cell searches.

- **Normal raids:** the patch sets `IncidentParms.spawnCenter` and `spawnRotation`; vanilla arrival workers and later pawn placement still run.
- **Manhunters:** selected `RCellFinder.TryFindRandomPawnEntryCell` calls are replaced with searches that apply an edge-band predicate.

Normal raids can use a faction-specific selector. Manhunters have no faction argument in this path and therefore use the global selection method and global priority order.

## 2. Directions and map coordinates

Directions are relative to the current combat map, not the world map.

| Direction | Enum | Map location | Typical facing |
|---|---|---|---|
| Left | `EdgeDir.Left` | West edge | East |
| Right | `EdgeDir.Right` | East edge | West |
| Top | `EdgeDir.Top` | North edge | South |
| Bottom | `EdgeDir.Bottom` | South edge | North |
| Left-Top | `EdgeDir.LeftTop` | Northwest corner | Toward map center |
| Right-Top | `EdgeDir.RightTop` | Northeast corner | Toward map center |
| Left-Bottom | `EdgeDir.LeftBottom` | Southwest corner | Toward map center |
| Right-Bottom | `EdgeDir.RightBottom` | Southeast corner | Toward map center |

Cardinal directions use fixed rotations. Diagonal rotations point from the spawn cell toward `map.Center`.

## 3. Direction selection

### 3.1 Probability mode

Each direction has an integer weight from 0 to 100. The sum does not need to equal 100. The raw selection share is its weight divided by the sum of all eight weights. A random value from the total weight selects one interval.

The selector checks whether the chosen band appears usable and can redraw up to eight times. The feasibility check samples up to 220 random cells; it is not exhaustive. The UI percentage is therefore a raw weight share, not a guaranteed final spawn frequency. Terrain, fog, and available walkable cells can change the final distribution. If every weight is zero, defensive code restores a usable Left weight.

### 3.2 Priority mode

Priority mode checks directions in the exact order shown in the settings UI and selects the first sector containing a valid entry cell. The list supports drag-and-drop ordering, **Move to top priority**, and **Move to last priority**.

Unlike the legacy weighted bands, priority mode separates the four edge-center sectors from the four corner sectors so they do not overlap. Each corner consists of two L-shaped band pieces, and both are checked. This prevents an earlier cardinal direction from taking cells belonging to a diagonal corner priority.

For each sector, the entire band is scanned for non-fogged `Standable` cells first. If none exist, non-fogged `Walkable` cells are checked. Once a usable sector is found, a random eligible cell within it is selected. Lower-priority sectors are not checked after that.

If all eight sectors fail, the mod does not force a random direction; vanilla arrival resolution chooses the location. Manhunter searches try each global direction in order before falling back to the original vanilla entry-cell search.

### 3.3 Edge segmentation

The `Center span` setting determines the portion assigned to the center of each edge. The remainder is split between its two neighboring corner sectors. Priority mode uses this proportion to construct non-overlapping edge-center and corner sectors. The legacy weighted mode retains its existing band behavior.

## 4. Spawn-band width and cell checks

The `Band width` setting controls how far inward from the chosen edge or corner a raid may enter. The UI range is 2–24 tiles and the default is 8. The actual width is clamped to the map dimensions.

In legacy weighted mode, `BandLooksUsable` samples up to 220 random cells and checks `Walkable`. The final cell search tries up to 240 random cells for `Standable`, then up to 480 random cells for `Walkable`. These are bounded random searches, not exhaustive scans.

Priority mode exhaustively scans each non-overlapping sector. It prefers `Standable`, then `Walkable`, and uses reservoir sampling to choose a random eligible cell without allocating a large temporary list.

## 5. World settlement direction weights

The faction rules window includes **From village (8-dir)**. When pressed, it finds the nearest settlement owned by that faction relative to a reference map, derives directional components from world-tile vectors, and stores the resulting eight weights in that faction's rule.

This is a one-time calculation, not continuous settlement tracking. The current map is preferred; if unavailable, the first player home map is used. If no suitable faction settlement is found, the existing deterministic Left 100 fallback is stored.

Because it creates a faction-specific weight set, this shortcut explicitly selects the faction Probability method. Switching to Priority or Use global later does not erase the weights.

## 6. Normal hostile raid handling

The normal raid Prefix skips invalid targets, actual space-layer maps, and guarded caravan-clash maps. It resolves the raid faction if necessary, applies arrival-mode and strategy conversions, then resolves the faction selector:

- Missing or disabled faction rule: global method.
- **Use global:** global method.
- **Probability:** that faction's eight weights.
- **Priority:** that faction's own order.

When a valid cell is found, the patch sets `spawnCenter` and rotation. If priority mode cannot find a usable sector, vanilla spawn resolution remains in control. The chosen center is held in thread-local context while the raid worker runs; Postfix patches re-apply it after the vanilla `EdgeWalkIn` or `EdgeDrop` worker can overwrite it.

## 7. Manhunter packs

When `Apply to Manhunter packs` is enabled, a thread-local map context is registered. A targeted transpiler replaces calls to the four- and five-argument `RCellFinder.TryFindRandomPawnEntryCell` overloads in the relevant manhunter worker.

Probability mode uses global weights. Priority mode checks the global priority order sequentially. Faction-specific rules do not apply to manhunters. The five-argument overload preserves the worker's original extra validator. If all constrained searches fail, the original vanilla search is called.

## 8. Faction-specific rules and settings persistence

### 8.1 Faction selection modes

The Advanced Faction Rules window lists non-player factions whose Defs are not hidden. Each faction rule has an enable switch and three selection choices.

| Faction choice | Behavior |
|---|---|
| **Use global** | Inherits the global method. If global mode is Probability, the enabled faction rule's weights are used. If global mode is Priority, the global priority order is used. |
| **Probability** | Uses this faction's eight weights, regardless of the global method. |
| **Priority** | Uses this faction's own eight-direction order, regardless of the global method. |

One faction can therefore use Priority while global mode remains Probability, or use Probability while global mode remains Priority. Disabling a faction rule bypasses its overrides without deleting them; re-enabling it restores the stored selection choice, weights, and order.

### 8.2 Editing a faction priority order

When a faction rule is enabled and **Priority** is selected, its own eight-direction list appears. It supports drag-and-drop ordering, **Move to top priority**, and **Move to last priority**.

The first time a faction switches to Priority, its list is initialized from the current global order. Later changes to the global order do not overwrite the faction's custom list. Switching to Use global or Probability also preserves the local order for later use.

### 8.3 Other faction controls

- **Enable:** applies or bypasses the faction override without deleting stored values.
- **From village (8-dir):** calculates weights from the nearest owned settlement and switches that faction to Probability.
- **Distribute equally:** sets all faction weights to 50 and switches that faction to Probability.
- **Enable all / Disable all:** toggles rules for all listed factions after confirmation.
- **From village for all:** calculates weights for every faction using the same reference map.

### 8.4 Actual save location

Global settings and faction rules are stored in `ForceRaidDirectionSettings : ModSettings`. Global and faction priority lists use `Scribe_Collections.Look`; selection modes and weights use `Scribe_Values.Look`.

Faction rules are keyed by `Faction.GetUniqueLoadID()`. They are stored in the mod's `ModSettings`, not in a per-world `WorldComponent`. Older faction rules do not contain the new selection-mode field; its Scribe default is `InheritGlobalSelectionMode` (-1), preserving the previous faction-weight behavior when global mode is Probability.

## 9. Arrival conversions and other options

- **Convert center-drop raids to edge/corner drop pods:** changes selected center/random drop modes to EdgeDrop on non-space maps.
- **Convert multi-side arrivals to a single direction:** converts supported multi-side edge walk-in/drop variants to single-direction equivalents.
- **Convert “Stage, then attack” raids to “Attack immediately”:** changes that strategy to ImmediateAttack or a supported Smart variant when eligible. Unset strategies remain controlled by vanilla.
- **Apply to Manhunter packs:** controls the manhunter path.
- **Enable debug logging:** records diagnostics; it does not turn direction control on or off.

## 10. Special-map guards and compatibility

- Space-map detection uses RimWorld 1.7's `map.Tile.Valid && map.Tile.LayerDef.isSpace`, not guessed biome or parent-Def name fragments.
- The World Domination caravan-clash guard uses optional reflection and adds no hard dependency.
- Other raid or arrival mods can change the result through Harmony ordering or later spawn-position logic.
- Priority fallback is conservative: when every configured sector fails, vanilla determines the location rather than forcing a random edge.

## 11. Source files

| File | Responsibility |
|---|---|
| `Source/ModEntry.cs` | Mod initialization and global settings UI |
| `Source/ForceRaidDirectionSettings.cs` | Global/faction settings, mode resolution, Scribe persistence |
| `Source/AdvancedRulesWindow.cs` | Faction list, method selector, local priority editor, weights |
| `Source/Patch_RaidEnemy.cs` | Normal raid patches, arrival conversions, manhunter transpiler |
| `Source/SpawnBandUtility.cs` | Weighted bands, priority sectors, cell selection |
| `Source/WorldDirectionResolver.cs` | Nearest faction settlement direction |
| `Source/CornerWeaver.cs` | Convert four cardinal components into eight weights |
| `Source/SpaceMapGuard.cs` | Space-layer guard |
| `Source/CaravanClashGuard.cs` | Optional caravan-clash guard |

## 12. Build and development

- Use .NET SDK 10.
- Run `Build.bat` from the mod repository root.
- Project: `Source/ForceRaidDirection.csproj`; Release output: `Assemblies/ForceRaidDirection.dll`.
- References: RimWorld 1.7 root `Assembly-CSharp.dll`, `UnityStubs.dll`, and Harmony 3.0 / 1.7 `0Harmony.dll`.
- Use project-relative paths. Do not hardcode a personal drive letter or machine-specific absolute path.

### Change validation checklist

- Check direction names, map coordinates, and rotations.
- Check zero-weight and single-positive-weight cases.
- Check weighted bands and priority sectors against spawn-cell predicates.
- Confirm raid and manhunter fallbacks do not stop the original incident.
- Confirm old global settings and old faction rules load with legacy behavior.
- Test normal raids, drop pods, multi-side arrivals, strategy conversion, manhunters, faction-specific selectors, and guarded maps in RimWorld 1.7.

A documentation update is not proof of a successful build or in-game test. Do not report validation unless it was actually performed.
