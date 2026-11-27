# Narrative migration

The flowchart destinations `scene_story ss_c1_e1_1` and `scene_opening_story`,
and the main menu destination `scene_neutronhexima`, use original room entry
scripts and the original coroutine, textbox, portrait and pause objects.
All eight authored Unity scenes contain the narrative controller, its
EffectDirector reference and eight audio sources.

Room transitions exclude old coroutine internals when carrying scalar globals.
This prevents the previous room's clock from delaying the new room's dialogue.
RhythmApp restores the narrative reference from the authored controller when
the SceneBindings reference is empty.
Flowchart activation and room entry now repeat that reference recovery and
initialize the narrative controller before checking room support. Initialization
is idempotent so this does not discard the current room session or its carried
globals. Story destinations with missing authored bindings or room data report
that specific problem instead of the unrelated migration warning.

English, Simplified Chinese and Japanese narrative text use a dedicated
translation catalog. Chinese batches now cover the mainline dialogue from
`ss_c1_e1_1` through `ss_c1_e7b_1`, including both Episode 6 and Episode 7
branches, and the original location/date/time labels. Japanese coverage remains
limited to the earlier opening segment and system/pause prompts.
The October 14 continuation adds all twelve `ss_c2_e8_*` through
`ss_c2_e12_*` batches and all nine `ss_c1_e17_*` / `ss_c1_e18_*` batches:
the ferry, hotel, balcony conversation, Tokyo arrival and city exploration.
These are original file identifiers; several `ss_c2_` source files declare
`ss_c1_` functions. The runtime translates the original text rather than
depending on matching the file name to the function name.
The Chinese coverage inventory is now derived from all 162 original `ss_`
source scripts, including unimported hidden/Encore material, rather than only
the currently reachable room library. It finds 4,695 distinct dialogue/name/
location/date/time literals; 2,526 have authored Chinese values.
This is not complete Chinese localization. Later episodes, side stories,
hidden/Encore content and remaining prologue text still require translation.
The inventory covers the named literal sinks and does not certify every
dynamic choice, external text asset or string expression in the entire game.

`Tools/extract_story_localization.py` produces the source manifest and
`Verification/narrative-translation-coverage.json`. Chinese batches under
`Assets/StreamingAssets/Story/Translations` are bound to their original source
hash and line count. Merge validation rejects stale, empty or conflicting
translations; the existing Japanese values are retained.

The imported original TextDrawer now wraps measured Unicode text, retaining
effect/color markers, Latin words and Chinese punctuation. Normal dialogue is
limited to ten lines per page and fullscreen dialogue to thirteen.
Confirm reveals the current page, then advances through remaining pages, and
only the final page completes the original coroutine wait. Automatic waits
also consume every page. Fullscreen history only draws the latest messages
that fit its original viewport. The English layout is unchanged when it fits.
Narrative measuring and rendering both use the same language pixel font,
including Latin runs next to Chinese effect spans.

The persistent gameplay particle groups are now updated and drawn only when
GameplayContext is true. OriginalRoomSession uses false, so gameplay diamonds
and hit particles do not leak into story rooms. Original story-owned particles
and transitions remain executable.
The follow-up isolation regression also seeds gameplay diamonds before switching
the same runtime to narrative presentation, checks that none are drawn, verifies
an explicitly created story particle still draws, and restores gameplay particles
after switching back. The offline suite passes 10,589 room assertions and 64 text
execution checks. No game or Unity editor was launched for this verification.

The latest offline suite passes source/runtime compilation, five compiler
tests, 64 original text execution checks and more than 10,000 room/localization assertions.
Coverage includes no-space Chinese wrapping, rich text, page confirmation,
automatic waits, fullscreen history bounds, pause, actual translated Episode 1
continuation, the actual Episode 8 source-file/function alias, no gameplay
diamonds in both rooms, pixel glyph availability, and measured width/height for every
authored Chinese value. The shared results/Worldcross/press/hold/tilt regression
suite also passes. These are file/offline checks; GPU rendering was not run.

Offline verification covers initial dialogue, dialogue advance, pause animation,
pause exit, repeated room entry, prologue audio/text, Neutron Hexima gate/tier
selection and its original song/gauge request, Chinese/Japanese dialogue and
pause labels. Source/runtime compilation and the existing results, Worldcross,
Soundscan rules, hold sound, press effect and perspective regression checks pass.
The managed reference audit passes for all eight scenes.

No game, Steam or Unity Play Mode was launched for these checks.
GPU appearance, video playback and complete later-episode execution remain
unverified. This report does not certify a complete game migration.

The subsequent October 14 batches cover Episodes 19 through 24 and all three
Episode 25 scripts, including the cemetery visit. Chinese now covers 2,526 of
4,695 unique literals; later mainline, hidden and Encore text remains unfinished.
Runtime checks load Episodes 19, 21, 24 and 25, check their translated textbox
pages and reject gameplay background/hit particle draw commands in those rooms.
Episode 21 also completes its original texture-loading transition offline.

The October 14 flowchart entry repair passed full runtime source compilation,
five source compiler tests, 39 text execution checks and 327 room assertions.
The room suite executes the `ss_c1_e1_1` destination using the imported flowchart
node, including its original dialogue, advancement, pause/exit, re-entry and
Chinese/Japanese localization. These offline checks do not simulate a Unity
button click or certify the live editor's currently loaded scene.

The follow-up repair on October 14 makes story/prologue routing explicit before
the generic unmigrated-room fallback. FlowchartNode.RoomEntry supplies the same
room and episode arguments used by RhythmApp and the offline room test.
Full source compilation, five compiler tests, 44 text checks and 448 room
assertions pass, including every unlocked story node's imported function.
The existing Build/vivid-stasis Unity_Data/Managed/Assembly-CSharp.dll was last
written October 13 at 21:57:15 local time; that executable predates this repair.
Its managed assembly contains neither OriginalNarrative nor OriginalRoomSession.
All eight authored scene binding audits pass with zero reference type mismatches.
No player build was generated and neither Unity nor a game was launched.
