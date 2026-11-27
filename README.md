# vivid/stasis Unity

Unity 6000.0.71f1. The project and its Windows build are self-contained.

## Open And Play

Open this folder in Unity Hub, then open `Assets/Scenes/Main.unity` and press Play.
The compiled player is `Build/VividStasisUnity.exe`.

- `Main.unity`: starts at the main menu, with selection, gameplay and credits connected.
- `MainMenu.unity`: the editable original main-menu surface.
- `Credits.unity`: the editable ordinary credits surface.
- `Gameplay.unity`: the gameplay surface visible in the editor.
- `SongSelect.unity`: the selection surface visible in the editor.

All Canvas objects, UI controls, song rows, audio sources and 256 pooled note
objects are serialized in these scenes. Runtime code binds controls and updates
their values. There is no OnGUI or immediate-mode interface.

## Controls

- D / F / J / K: four lanes; change keys in OPTIONS.
- Up / Down: select song.
- Left / Right: change difficulty.
- Enter: start the selected chart.
- Escape: pause/resume or leave confirmation.
- R: retry during gameplay.
- Click the selected song again: start its chart.

OPTIONS includes scroll speed, timing offset, volume, autoplay and mirror.
Positive timing offset delays note judgement relative to the music.
Autoplay never saves a score. Manual best scores are saved locally.

## Imported Content And Fidelity

The local installed game supplied 202 songs and 697 Opening/Middle/Finale/Encore
charts, music, previews, jackets, original UI sprites and bitmap fonts.
The original 320 x 180 coordinate system is retained; artwork and UI use point
filtering without non-power-of-two rescaling.

Gameplay supports chips, holds with BPM-dependent scoring ticks, normal and
timing bumpers, mines, mirror, DSP-scheduled audio, judgement windows and the
1,010,000 maximum score. The original seven logical note queues share four keys.

This remains an incomplete port. The original has 232 room definitions;
`Verification/scene-coverage.md` records each room and its implementation status.
Story progression, chapter navigation, shop/unlocks, other modes and multiplayer
still require migration. Gameplay scripted effects are partially supported.

The ordinary song-entry transition now uses extracted original curtains, fonts,
jacket frame and sound, with the coordinates and tween timing from
`o_transitionsong`. Result entry and return use the original diamond transition.
Special story transitions, movie sequences and the level reveal are not yet
complete. See `Verification/original-transition-source.md`.

The main menu now uses original buttons, portrait, rating sprites, music,
background heat distortion, unlock conditions and entrance timing. Rhythm Play
and Credits navigate through the original menu transition. Other mode entries
remain visible with their source conditions, but their destinations are still
unported. System Options currently opens the existing temporary settings surface.

Ordinary credits execute the original `make_credits` script and display its
names, roles, headings and song list using the original fonts and music.
Per-letter entrance, departure, outlines and color oscillation follow the source.
Background particles, ending variants and their story callbacks remain unported.

## Verification

`Verification/core.txt` records the exhaustive chart simulation.
`Build/Verification/live-frames.json` records the latest built player's verification.
Images in that folder are rendered offscreen from the actual serialized Canvas.
The latest runtime test checks source menu gates, hover selection, credits
entry/return, second-click song entry, loaded music, pause/resume and results
return. It advances the
remaining chart simulation to reach results; it is not a full realtime song run.

To rebuild the scenes, use `VividStasis > Rebuild Original Scenes`.
This regenerates the five scene files; edit them directly for normal work.
`ProjectBuild.Configure` regenerates scenes, runs chart verification and builds
the Windows player.

`Tools/import_library.py --source <installed-game-folder>` reimports music and
charts from the local GameMaker resource and its external audio groups.
The original installation is read-only.
