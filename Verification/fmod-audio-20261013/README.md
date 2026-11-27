FMOD migration, 2026-10-13

All music, previews, menu cues, transitions and hit sounds use the supplied FMOD 2.02.35 package.
Music loads as asynchronous native OGG streams. Short original sounds are decoded before gameplay.
Gameplay scheduling and the smooth chart timeline read the FMOD mixer clock.
Configuration: 48000 Hz stereo, 128 sample mixer blocks, four buffers.
Existing scene audio components retain serialized asset references and volume values; they do not play audio.
Unity audio is disabled in the project settings. Existing player binaries retain their baked settings,
but their playback calls now use FMOD.

Verified without opening the game or Unity, using FMOD NOSOUND_NRT:
- Native library/API version match and requested mixer configuration.
- Native asynchronous OGG loading and sample counts.
- Scheduled music stays at sample zero before its DSP start.
- Music sample position follows the FMOD clock.
- Pause/resume, seek and pitch.
- Independent overlapping preloaded hit voices and group volume.
- All 35 original menu, transition, credits, Worldcross, course, shop, character and hit audio files decode.
- All 35 required original audio names, including serialized AudioClip references,
  have nonempty files in OriginalAudio (Tools/verify_original_audio.py).
- Previously omitted sfx_songsel_select, sfx_songsel_diff and sfx_songsel_sweep were
  extracted from data.win. Worldcross export now includes every sfx_songsel_ sound.

Physical device/output latency, audible quality and runtime visuals have not been tested.
The current source project passes runtime and scene-authoring C# compilation.
The silent verification executable was recompiled from the current FmodAudioCore.cs.
The shop update was also checked with VerifyFmodCurrent.exe, compiled from current
runtime sources. The scene binding checks include the standalone course and shop scenes.
The existing Windows player has not been rebuilt for the latest Worldcross source
and scene changes; these checks certify the source project and silent audio test,
not the current player EXE.

FMOD teardown verification:
- ExitingPlayMode, beforeAssemblyReload and editor quitting invoke shutdown.
- Driver destruction and application quitting invoke shutdown only for their owned system.
- Shutdown clears source handles and the sound cache, stops the master group,
  releases owned groups and clips, closes and releases the native system.
- Current audio sources compiled successfully with UNITY_EDITOR enabled.
- VerifyFmodShutdown.exe passed 12 silent shutdown/reinitialization cycles,
  repeated cleanup, cache/handle cleanup and stale driver ownership checks.
- Verification never calls native APIs through copied handles after system release;
  those copies point to freed memory and are unsafe to query.
- Editor Play/Stop interaction was not run; Unity and the game were not launched.
