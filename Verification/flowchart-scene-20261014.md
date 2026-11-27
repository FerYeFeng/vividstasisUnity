Node Flowchart scene and routing, 2026-10-14

Implemented in the current source project:
- Original scene_eventline main-menu entry now opens the Flowchart view through its existing menu transition.
- 276 editable node buttons and sprite images, 265 prerequisite edges, seven original chapter backdrops.
- Graph clipping to the original 320x180 viewport, with the existing transition layers above it.
- Original chapter grid positions, saved selection, ten-frame OutCubic camera movement.
- Original animated cursor (3fps), enabled and pressed node frames.
- Original 300x64 information bubble, 180-degree backing rotation for information above the node,
  episode metadata, colors, line positions, ten-frame OutSine fade and OutQuad translation.
- Original ten-frame chapter HUD asset selection and battery readout.
- Original scrolling tiled background (-2 pixels/frame on both axes), layer tint and heat shader parameters:
  scales 15/15, speeds .1/.1, distortion 9/0, chroma 1.25, camera-offset scale 0.
- Five original progress-dependent background tracks, FMOD playback and one-second volume ramp.
- Original warning images, half-second entry/dismissal fades and delayed dismissal availability.
  Controls resume during dismissal. Chapter-seven room routing at story progress 28 bypasses its story warning.
- Keyboard directions, chapter keys 1-7/A, saved node restoration.
- Mouse node selection; clicking the selected node activates it.
- Mouse chapter selector opened from the existing HUD chapter area, mouse back control.
- Wheel moves up/down; Shift+wheel moves left/right.
- Cursor and camera sampling happen in LateUpdate after input.
- Original song-confirmation layout, difficulty selection, six gameplay options,
  original one-second fade and cancellation fade.
- Song launch, load failure, pause exit and results return route back to the Flowchart.
- Story and special-room requests preserve original destination and episode ids.
- Generic story/song/prologue labels translated to Chinese/Japanese through existing bitmap-font handling.

Verified without launching Unity or either game:
- Current runtime C# source and editor scene-authoring C# source compiled successfully.
- 31 original node data, navigation, progress, route and warning assertions passed.
- Eight current scenes contain all generated references and unique object ids.
  Flowchart roots precede all three transition layers.
- Every original song-node chart id resolves to an existing imported song.
- Background parameter values were compared with original scene metadata.
- Ten offline raster previews cover the prologue, multiple chapters, information above/below nodes,
  a song node, and two different heat-filter times. These are not runtime screenshots.
- Native FMOD silent verification decoded the current OriginalAudio folder, including the new Flowchart music,
  and passed twelve shutdown/reinitialization cycles.

Still incomplete:
- Original story execution, narrative transitions and dialogue localization.
- Special destination rooms, including rpg_unitynexus and other story-related rooms.
  With no destination handler registered, the view reports the pending destination and stays in the graph.
  No substitute story page or fabricated progress is created.
- The chapter HUD text is still part of the original English bitmap art.
- Actual Unity GPU shader rendering, pointer/keyboard interactions, audio device output and runtime performance
  remain unverified because the user instructed that the game and Unity must not be launched.
- Other main-menu destinations remain within the active full-migration goal.

The Flowchart browsing and song-routing source is implemented; this does not certify that the complete
Node Flowchart narrative flow or the entire main-menu migration is finished.
