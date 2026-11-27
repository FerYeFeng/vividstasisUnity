Node Flowchart groundwork, 2026-10-13

Original references:
- vividstasis/node.vsd and data.win.
- gml_GlobalScript_load_event_nodes, create_story_events.
- o_eventline Create, Step and Other_10; o_eventline_drawer Draw.
- OriginalScenes/rooms.json, scene_eventline.

Implemented:
- 283 original table rows retain all 20 source fields, including seven duplicate-id variants.
- Runtime resolution preserves later available variants and original first-variant fallback.
- 276 contiguous explicit node ids, original chapter grid origins and camera offsets.
- Original row/column navigation, explicit overrides and -1 direction blocking.
- Availability is checked after selecting the nearest target; locked nodes are not skipped.
- Fractional story thresholds remain floats, including 25.05, 25.1 and 25.7.
- Original chapter fast-travel thresholds, HUD frame rules and five music thresholds.
- 78 original episode descriptions; dynamic player-name text retains a placeholder.
- 27 original sprite sets, 73 frames, five BGM files and puzzle cue extracted.
- Original scene metadata preserved, including background layer filter properties.
- Profile completion now uses 276 explicit node slots, not 283 source rows.
  Free node ids use resolved node ids instead of CSV row positions.

Verification:
- Flowchart state and verifier C# compilation passed.
- 27 data/navigation assertions passed under standalone Mono.
- All 73 extracted frames match original width/height metadata.
- Source table SHA-256 and original room creation-code reference verified.
- Profile source/geometry/serialized-reference checks passed for eight scenes.
- No Unity editor, original game or Unity player was launched.

Remaining:
- Editable uGUI graph scene, scrolling heat-distortion background and original transitions.
- Node warning and information animations, mouse/wheel controls.
- Song confirmation/gameplay return routing.
- Original story execution and room destinations.
- Main-menu integration and runtime visual/input validation.

This is verified graph data/navigation groundwork, not a completed Node Flowchart page
or proof that the full main-menu migration is complete.
