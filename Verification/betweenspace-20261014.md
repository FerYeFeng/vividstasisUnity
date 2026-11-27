# Betweenspace Map Foundation

Status: map data and tilemap runtime implemented; homepage entry and original
exploration room scripts are NOT yet connected. This is not a completed playable
Betweenspace port. The full homepage objective remains incomplete.

## Original Data

- Converted all 79 `rpg_*` rooms, preserving 188 tilemap layers and 835629 cells.
- Preserved room sizes, layer names/depths/offsets/visibility, original collision
  values, animation frame lookup tables and microsecond frame durations.
- Exported the three original source sheets from `data.win`, without launching
  the game: `sp_c0_starpass`, `sp_c0_ts_sewer`, `sp_collision_map`.
- Source metadata and movement-script SHA256 values are recorded separately in
  `betweenspace-maps.json`. No save progress or earned gems were fabricated.

## Runtime

- Added `layer_tilemap_get_id` and `tilemap_get`, the two tilemap calls used by
  the original extracted game scripts. Invalid handles/out-of-bounds cells return
  -1; tile 0 remains the original empty/floor value.
- Added layer-owned tile drawing with original depth/visibility/offsets and
  animation lookup tables. Empty cells produce no draw commands.
- Source-sheet columns are calculated from source sprite dimensions, NOT from
  the repacked GameMaker atlas column count. The source starpass/sewer sheets
  have 8 columns, unlike the original packed atlas's 11/13 columns.
- Added world-coordinate viewport culling. The default viewport is 320x180;
  camera integration must update this viewport when the original camera moves.
- All original exploration tile values fit their untransformed tile-index range.
  Import verification explicitly rejects unsupported transformed tile data;
  arbitrary transformed GameMaker tilemaps are not claimed supported.
- Shared room-layer conversion preserves the existing narrative layer output.

## Verification

`Tools/check_betweenspace_offline.ps1` passed:

- Three Python checks compare every imported room/layer/cell and animation table
  directly with original metadata; compare existing story-layer conversion;
  and verify the tileset export manifest.
- 1086943 C# assertions cover native lookup for every cell, invalid coordinates,
  source sprite PNG availability, every drawn tile's UV/world position, hidden
  layers, original depths, animation boundaries and viewport edges/offsets.
- The movement fixture is the original `can_move_to_tile` script, not a rewritten
  movement rule. All 441 old/new collision-level pairs are exercised, plus the
  hub's floor/wall/self/out-of-bounds/controller/entity-block cases.
- Entity intersection is supplied as a controlled test callback. Original
  `instance_position` collision geometry has NOT yet been implemented/verified.

Full story regression passed after the shared layer-converter extraction:
76 entries, 202 objects, 441 global scripts, 400192 AST nodes, zero compile
failures; 64 text execution checks and 11753 original-room assertions.

No Unity editor, game player or Steam session was launched. GPU presentation,
camera following, NPC interactions, room transitions, gem collection, portals,
song launches/return state and Betweenspace localization remain to integrate and
verify. Existing player builds were not rebuilt.
