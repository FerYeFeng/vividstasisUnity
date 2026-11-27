Results and chart UI events, 2026-10-14

Sources:
- Installed original data.win and extracted GML, read without launching the game.
- scene_results_2023 room metadata; o_2023results and its panel objects.
- cc Draw 0 for controller UI visibility, and obj_distortedfate_gimmick Create 0
  for the original extra-mod registration order.
- All four original collab_7boss / LORELEI charts.

Implemented:
- Replaced the obsolete resultsNewObjects page with original modern result panel
  sprites, bitmap fonts, coordinates, judgement displays and grade colors.
- Separate song title and artist, chart-specific jacket/difficulty, player header,
  previous record, EX metrics, detailed timing categories and course life bar.
- Original score easing, music lead-in / scheduled loop, completion cue and flash.
- Shift toggles detailed judgements; Tab toggles advanced statistics.
  Both panel toggles also accept mouse clicks.
- Original background sprite, scrolling heat-haze event lines and diamond dust.
- Basic source-derived result earnings and existing profile balance persistence.
- Serialized ControllerHud CanvasGroup receives original mod_uialpha after script
  drawing. Score, EX, song/artist gradients, difficulty, overlays and counters
  inherit its alpha; the gameplay field remains separately rendered.
- Original judgement/combo scripts retain their own fade_in_track visibility.
- Corrected missing difficulty text outlines, six-digit low-score formatting,
  natural title-icon size and title medal lookup. Course result page changes
  preserve the music/cue clock and use a separate one-second score tween.
- Overall course grade uses the complete course length as its denominator.
  Advanced course rating statistics sum the individual original track ratings.
- Corrected event-line crop orientation with the tile shader rather than a
  bottom-left Graphics.Blit crop. Preload both result clips before scheduling
  the loop and starting the score/cue clock.
- Added original multiplayer score/winner panel, Ctrl and mouse toggling, result
  member scrolling, and compact Chinese/Japanese result labels.
- Preserve jackets for unknown/SHATTER difficulty panels; hide them only when
  displaying member results or the overall course page without a song.
- Round multiplayer scores before comma formatting, as original format_score
  does, and apply accessibility currency caps before final reward rounding.

Offline verification:
- All runtime and editor C# sources compiled.
- 80 assertions passed for grade boundaries, score easing, early/late judgement
  snapshots, basic earnings and LORELEI chart visibility.
- Each of OPENING, MIDDLE, FINALE and ENCORE contains five original UI events.
  Each passed hide, restore, intermediate alpha and resolved-call assertions.
- The check registers extra mods using the runtime's actual addExtraMod native,
  starting at ID 129, rather than assigning a guessed UI event ID.
- All eight serialized scenes passed result references, outline components,
  particle pool and controller-HUD ancestry checks; results-scene-checks.json
  records the checked scene hashes.
- results-preview/normal.png and detailed.png are composed layout previews with
  illustrative values, not live game captures or saved player records.

Limits:
- No original game, Unity editor or player was launched during these checks.
- GPU heat-haze output, rendered CanvasGroup fades, live input and audio output
  have not been verified by running the project.
- Daily earnings boosts, Soundscan/Worldcross special earnings and special-mode
  result variants still need their complete original rules.
- This work does not establish full game fidelity or complete the main-menu
  migration goal.
