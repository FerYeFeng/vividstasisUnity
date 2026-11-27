# Worldcross Port Checkpoint

The overall main-menu migration is still in progress. This checkpoint covers the
Worldcross implementation in the Unity source project. It does not claim that
the remaining main-menu destinations are implemented.

## Implemented

- Original Worldcross landing menu and host/guest lobby menus.
- Steam public lobbies with eight members, six-character codes, clipboard input,
  member avatars, readiness and original binary lobby-chat packets.
- Host song selection, shadow selection, fixed-difficulty ready confirmation,
  three-second countdown, cancellation and original song transitions.
- Original lobby sprites and five visible background layers, including the
  original heat-haze shader and room parameters.
- Two FMOD music streams scheduled together, with the original 500 ms crossfade;
  original ready, unready and countdown sounds.
- Twelve stickers, original tray and member animation geometry.
- In-game score differences, final-score waiting, winner selection, results and
  return to the lobby. Abandoned plays do not write full-combo records.
- English, simplified Chinese and Japanese labels with the existing bitmap-font
  fallback, plus mouse and wheel controls.
- Serialized uGUI in all eight scenes. A standalone editable Worldcross.unity
  scene is included. No application OnGUI UI was added.
- Correct original grade thresholds from gml_GlobalScript_grade_shit.gml.
- Guards against one key press activating both sides of a page transition.

## Offline Verification

- Runtime C# compilation: passed.
- Scene-authoring C# compilation: passed.
- Worldcross protocol/state: 86 assertions passed.
- Steam x64 callback layouts and 33 native signatures: passed.
- All 33 required native exports exist in the installed original steam_api64.dll.
- Eight scenes: 995 authored objects each; all checked bindings resolve.
- Sixteen sprite sets and all frame files are present.
- Grade thresholds: all original boundaries and immediately preceding scores pass.
- Press effects: all four lanes, mirror, release/repress, Aleph and inherited 00
  proxy regression checks passed using the current source.
- FMOD silent-output verification passed, including native decoding of the new
  Worldcross music and sounds. This does not measure physical output latency.

No original game, Unity editor or player was launched. Steam was not initialized
by verification, and no real lobby was created or joined. Runtime visuals,
audio-device latency and original-client interoperability remain unverified.
The existing player EXE was not rebuilt with these scene changes.

## Entry Points

- Assets/Scripts/OriginalWorldcross.cs
- Assets/Scripts/WorldcrossState.cs
- Assets/Scripts/WorldcrossSteam.cs
- Assets/Scripts/WorldcrossBackground.cs
- Assets/Editor/WorldcrossAuthoring.cs
- Tools/author_worldcross.py
- Tools/verify_worldcross_scenes.py
- Tools/verify_worldcross.cs
- Tools/verify_worldcross_interop.cs
- Assets/StreamingAssets/Worldcross/layout.json
- Assets/Scenes/Worldcross.unity

The original obj_multiplayer_lobby and packet scripts in the local GML export
are the behavior references. The unrelated Worldcross maintenance room was not
used as a substitute for multiplayer.
