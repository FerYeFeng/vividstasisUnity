# Evan Effects and Song Search

Changes are in the Unity project and serialized scenes. No game, Unity editor,
player, or Steam process was started.

Evaniscentia:

- Imported the missing original hue, edge detection, posterisation, colour balance,
  and zoom blur shaders. Added resource materials to retain them in builds.
- Converted the original hue matrix operations and edge shader's pixel-coordinate
  vertex inputs, and preserved fullscreen sampling and colour inputs.
- Included the original zoom blur noise sprite in the external sprite manifest.
- Restored descending layer order for background contrast, particle glow and
  zoom blur; these layers affect drawings below their original depth.
- Kept `FX_underwater` distortion independent of the common `FX_chroma` chart mod.
- Verified all four difficulties: 316 chart events each, three fullscreen shader
  modes, original extra event ID registration, and background filter selection.
  1,298 assertions passed.
- All 12 relevant shader vertex and fragment entry points compiled using the
  Windows Direct3D compiler with a minimal Unity vertex transform stub.
  This does not replace Unity ShaderLab compilation or visual gameplay testing.

Song search:

- Search icon in the selection footer opens a bitmap-font input across all
  202 catalog songs. The existing chapter index is preserved.
- Matches title, artist, ID and alternate chart titles/artists; multiple words
  must all match. Empty query lists all songs.
- Added clear/close controls, no-results state, native IME handling and
  `/` / Ctrl+F shortcuts. Enter leaves input focus; Esc closes the search.
- Reduced the song viewport by 18 units while open to prevent overlap.
- Authored and checked ten component references in each of eight scenes.
  613 search assertions passed, including Chinese and Japanese matching.

Existing results, Worldcross, audio timing, press indicators, perspective framing
and empty UI text checks passed. Runtime C# and editor C# compiled offline.
Live visual appearance and mouse/IME interactions remain unverified under the
no-launch constraint. The previously built player was not rebuilt.

Tilemap loading:

- Unity can create an empty nested tilemap record for JSON layers that omit the
  field. This made ordinary layers such as `Textbox_Text` and `FX_glow` throw
  before gameplay could start.
- The layer loader now ignores omitted/empty records for ordinary layers.
  Original map imports carry an explicit `tilemapLayer` flag; declared maps and
  populated legacy records still go through strict structural validation.
- Regression coverage includes every imported gameplay layer, empty nested
  record variants, invalid declared maps and all 188 actual Betweenspace maps.
