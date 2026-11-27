# Original Fidelity Status

The goal is still active. Passing the checks below does not establish complete
visual or interaction equivalence with the original game.

Authoritative source: the installed game's data.win, extracted GML in
E:/Documents/Codex/2026-10-12/ban/work/gml-all/CodeEntries, and exported room
metadata in that workspace's work/fidelity directory.

Implemented in this pass:

- Original background diamond sprites and grouped spawning.
- Original five-pass glow radii and screen blending; normal, additive, screen,
  and subtract blend factors corrected.
- Original room contrast, colourise, underwater, and film shader sources imported.
- GLSL scalar-vector constructors and vector-matrix multiplication corrected.
- Selection rows centered at y=90 with time-based interpolation.
- Full-height song viewport, original header/difficulty coordinates, 100px jacket.
- Wheel selection, held-arrow repeat, Home/End, and page navigation.
- Difficulty-specific row titles and artwork.
- Favourite toggle and saved clear lamps.
- A second click on the selected row starts gameplay directly.

Verification:

- Independent UnityAudit project; the user's original game was not launched.
- VerifyRendering checks all imported shader passes and GPU screen-blend pixels.
- CodexFrameProbe captures selection, gameplay source/post, and enabled filters;
  measures frame/timeline cadence and checks pause/resume.
- VerifyEffects and CodexAudit cover all four Pygmalion charts and Acolyte OPENING.
- These checks do not compare against screenshots produced by the original game.

Remaining work:

- Original pack data, sort menu and difficulty ranges, search presentation,
  rating/class header, currency, origin navigation, and selection tooltips.
- All four animated stat pages with original chart-stat calculations and rating.
- Original pause/settings/results layouts and complete interaction rules.
- Special selection/story transitions, movie sequences, level reveal and
  non-default drapes. Ordinary entry and result diamonds are now source-based;
  see original-transition-source.md for implementation and verification limits.
- Animated jacket frames and remaining source UI sprites/fonts.
- General filter execution at every original layer depth in all special rooms.
  The current background stage handles the ordinary glow/Effect_1 arrangement;
  final source filters run before proxy composition.
- Correct sampler filtering, alpha write masks, numeric blend-factor literals,
  and remaining shader semantics need a wider source/render audit.
- Wider song, aspect-ratio, and performance coverage.

The three rebuilt scenes and OriginalArt/material assets have been synchronized
to the primary project after the rendering and interaction checks passed.
The primary Assets and PackageCache resolve every scene/OriginalArt GUID.
Previous scenes and OriginalArt are preserved in fidelity-scene-backup-20261013.
The last runtime sample measured 217.9 FPS and 217.9 playfield-clock updates/sec
at 640x480, with no runtime errors. Shader compile and GPU blend checks passed.
This is evidence for this sample and the checked effects, not for all songs.

Scope audit on October 13:

- All 232 original room definitions exported to
  Assets/StreamingAssets/OriginalScenes/rooms.json.
- scene-coverage.md/json explicitly records 206 not-ported rooms and 26 partial
  rooms. Exporting metadata does not create playable Unity scenes.
- Full migration includes boot/main menu, story, RPG rooms, chapter navigation,
  shop, courses, Soundscan, profiles, multiplayer and other modes.
- Ordinary song-entry curtains, staggered outlined letters, jacket tween chain
  and original sound now replace the fabricated black loading screen.
- Result entry/return diamonds use the original source timings and transforms.
- Independent runtime check: second-click entry, pause/resume, source simulation
  advanced in 1/60-second steps to chart end, result diamond and selection return
  passed with no errors. Measured 224.4 FPS and 224.4 playfield updates/sec.
  See transition-runtime.json. The stepped end test is not a full realtime
  playback or a screenshot comparison with the original executable.
- Main, Gameplay and SongSelect scenes synchronized after the checks; all scene
  and OriginalArt GUID references resolve. Previous files and changed asset
  metadata are retained in transition-scene-backup-20261013-110759.

Main menu and ordinary credits pass on October 13:

- Main/MainMenu/Credits/Gameplay/SongSelect scenes now contain serialized menu,
  transition and credits Canvas objects. Their 1,568 dependency assets resolve.
  Changed files were backed up under menu-credits-backup-20261013-115706.
- Main-menu definitions, visibility/unlock conditions, original assets, portrait,
  rating fonts and heat distortion were imported from source. Rhythm Play and
  ordinary Credits are connected; other mode destinations remain unported.
- Original o_menutrans corners, diamond, one-second room change and departure
  tweens replace the previous missing mode transition.
- Ordinary credits execute original make_credits/get_ver_num: 592 expanded
  entries for the tested profile, original medley and per-letter animation.
  Rendering a zero-scale credit heading is skipped for that invisible instant
  to avoid Unity batch-sorting warnings.
- Main-menu hover/keyboard selection, locked Course gate, credits entry/return,
  Rhythm Play entry, Pygmalion Encore second-click start, pause/resume and results
  return passed. Latest independent sample: 227.9 FPS and 227.9 playfield updates
  per second at 640x480; no runtime errors or oversized-transform warnings.
  See menu-credits-runtime.json and the main-menu/credits screenshots.
- Coverage is now 28 partial rooms and 204 not-ported rooms out of 232.
  No room is classified as fully ported. Credits particles/ending variants,
  finale menu, full profile state, original system options and all boot/story
  cinematics still need work. The settings surface remains temporary.
- The Windows player was rebuilt and supplied with the complete 202-song,
  697-chart library. A hidden-window player run passed the same round trip:
  230.6 FPS and 230.6 playfield updates per second at 640x360, no runtime errors.
  See menu-credits-player-runtime.json. The previous player is preserved in the
  same menu-credits backup directory.
