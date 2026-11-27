# Soundscan Migration

## Original Sources

`Tools/import_soundscan.py` parses the original GML constructors through the existing
GML AST parser. The resulting `Assets/StreamingAssets/Soundscan/soundscan.json` contains:

- 21 map definitions; the original menu lists 18 regular maps in its defined order.
- 178 rewards, retaining title keys as well as numeric amounts.
- 70 gates, including grade/difficulty/decrypt requirements and infinite bypass costs.
- 31 challenge definitions and their original descriptions.
- Boost/path/difficulty/challenge multipliers.
- 59 legacy reward substitutions.

The importer follows the actual ss_map constructor: maximum EP comes from the final reward,
not the fourth constructor argument. It does not execute the original game.

## Implemented Rules

`SoundscanState.cs` implements gate-capped progress, overflow reserve, successful gate clearing,
grade/gameplay failure, paid bypass, crossed-reward reporting, original EP calculation and
the path/ticket/medal multipliers. Failure and arcade sentinels follow the original results
controller. Rules are independent of scene rendering and persistent storage.

## Verification

The offline suite passed 317 Soundscan assertions on October 14, 2026. Coverage includes
map order/maxima and all reward thresholds/types/amounts against the existing independent
profile extraction, gate metadata, title rewards, EP overflow, grade rejection, release
of reserved EP, paid/infinite bypass, reward deduplication, failure sentinels, and rounding.
The full existing results/Worldcross/gameplay/UI checks also passed.

## Original Room Runtime Progress

The imported original `scene_soundscan` room now executes the map menu, normal route
generation/save/checksum, confirmation, Void song/challenge selection and Arcade difficulty
selection/first-stage generation. These execute through OriginalRoomSession and the authored
narrative renderer; production homepage routing still uses OriginalSoundscan.

OriginalSelectionBridge connects the original song-select objects to the existing catalog,
checksum-verified chart statistics, audio/preview paths, chapter packs, saved filters,
favorites and scores. Original GetSongStats calculates the displays from imported raw
statistics and actual song durations. Parse results are copied to preserve original
per-call mutation behavior without corrupting the cached statistics.

Runtime fixes retain original enums before top-level calls, bind instance callbacks to their
owners, support inherited method calls, shuffle Arcade challenges, maintain shared text input,
and preserve wheel/release events until the 60Hz room logic consumes them.

Drawing now supports scaled/cropped jackets, surface crops, RGB/alpha write masks, HSV values,
font-measured wrapping, vertical alignment and explicit line spacing. Original draw scripts
are exercised offline. Thirteen referenced narrative shaders are imported, including the
two filters referenced only by original Soundscan room-layer metadata. Menu background
filters now process the original depth ranges in order and retain their source palette
parameters, including runtime vector arrays. Unity GPU output remains unverified.

All-content unlock explicitly exposes Void and the fifth Arcade difficulty. The importer
records four narrow overrides with original source hashes: Void access, Arcade difficulty
access, retaining the Void entry while navigating, and showing its map card before a clear.
EP, tickets and clear records retain original values and progression logic.

## Verification Limits And Outstanding Work

The October 14 offline checks passed 367 room assertions and 44 text/drawing assertions,
including Arcade re-entry without regenerating routes or consuming an additional ticket.
Full runtime source compilation passed after the background filter ordering repair.
The shared results/Worldcross suite passed after the runtime, crop, text and color-mask
changes and before the final background-filter change. Tests execute draw commands; they do not render Unity
GPU output, play audio or simulate mouse clicks in a running player.

Soundscan's production homepage route, challenge gameplay, timing/playback-rate integration,
failure/results return, and EP/reward animation still need integration. Mouse hit targets,
all remaining exchanges/upgrades, Arcade stages 2-10, Vice and the complete Void/gate loop
need stronger verification. Existing copied UI blocker callbacks remain in RhythmApp.

Story later-episode translations, video playback, NEUTRON:HEXIMA postclear, Betweenspace,
Tamasatchi and other homepage destinations remain incomplete. Actual Worldcross two-client
interoperability is unproven. This checkpoint does not complete the homepage objective.
