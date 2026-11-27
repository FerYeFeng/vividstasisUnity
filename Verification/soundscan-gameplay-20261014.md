# Soundscan Gameplay Connection

The narrative-song startup path now invokes SoundscanGameplay.Initialize after
restoring original globals and before creating the original challenge gauge.
This lets original forced gauge styles take effect before gauge Create executes.
Non-Soundscan narrative songs retain their gauge and default timing behavior.

PlaySession accepts validated per-session original timing windows in milliseconds,
converts them to seconds and uses them for input judgments, passive misses, hold
heads/ticks/tails and mines. Default sessions retain their previous windows.

The original 31-challenge offline loop now calls the same gameplay adapter as
RhythmApp. Each challenge additionally checks actual PlaySession input judgment,
early input rejection, passive expiry, hold-tick expiry and mine expiry.
The song clock integrates rate changes without position discontinuities, supports
rate-scaled count-in, pause/resume and seeks, and uses the existing smoothed DSP
clock. The dedicated timeline suite passes 4,872 assertions. Original source
controls fixed and combo/progress-dependent rates and random scroll/wave deadlines.
Challenge 24 reverses input lanes with XOR composition against the user's mirror
option, rather than changing note positions. Random challenges do not retrigger
before the original five-to-ten-second deadline.

OriginalSongLaunch now maps soundscan/betweenspace/course options to their actual
global flags, resets absent flags to original false defaults, preserves explicit
results/gauge options and applies set_next_room's clear -> fail -> quit inheritance.
The ordinary default return room is scene_songselect_old. RhythmApp uses this
helper both for launch and return routing; tests consume actual original route
and Void confirmation options instead of manually setting in_soundscan.

The importer also extracts Soundscan's exact reward branch from
gml_Object_o_2023results_Create_0 into unity_soundscan_results (no ordinary currency
branch). SoundscanGameplay.Complete supplies actual PlaySession score and split
judgments. Offline checks cover base/path/boost/medal exploration points, failure
signs, Arcade base points and failure sentinel, grade-gate success/failure, reserve
transfer and gate persistence. A route confirmation -> reward -> scene_soundscan
round trip executes original progress saving and rejects duplicated rewards on
reopening the map. RhythmApp now invokes this adapter through OriginalSongAttempt
on the retained original room runtime. Every attempt settles once; quit does not
award EP, and an already failed result cannot be converted into a clear by opening
or leaving the results screen. Score, difficulty, song ID and actual gauge HP are
transferred before returning to the original room. Both ordinary and Arcade
original failure-result destinations enter this lifecycle.

The Arcade continuation regression executes stage 1 result settlement and return,
checks stage 2, inherited HP, run AP and completed-stage history, then reopens the
same run to reject duplicate advancement. The original encoded save preserves
completed-stage song ID, difficulty and score. This exposed missing string_digits
and string_split natives and an out-of-range string_copy exception; all three
host contracts are now implemented, with independent boundary tests. The original
Arcade serialization source and its checksum format are unchanged. The current
regression continues through all ten stages, charges original heal/reroll costs,
enters the original reward selection, claims medals exactly once, unlocks Vice,
starts a new run and checks failure without stage advancement or clear rewards.
The original file_delete native now delegates to a host operation restricted to
plain filenames under persistentDataPath. Both clear and failed runs delete their
current progress key and request deletion of their original legacy save filename.

Arcade pointer input follows the original animated 320x180 drawing coordinates
for difficulty, Vice, paths, heal, reroll, unlock popups and all five reward icons.
A first click selects a different option; a second click confirms through the
original action. Blank areas and inactive foregrounds cannot trigger generic
confirmation. Wheel navigation uses each menu's original vertical/horizontal
actions; simultaneous clicking takes precedence over wheel movement.
The real-script reward regression now checks all five rewards at all eight Vice
levels, original multipliers and rounding, currency caps, persistence, next-Vice
unlock and no duplicate settlement. The fixture respects the original capacity
recalculation after every claim rather than assuming unlimited currency.

OriginalSoundscanInput adds pointer and wheel selection for the scrolling map
list, ticket exchange and medal allocation/respec pages. Hit regions track the
original moving origins and reject artwork gaps and hidden Void rows. Foreground
panels own pointer input while opening/closing. Original scripts still execute
purchases and save mutations. Real-script tests navigate to the shop by wheel,
buy three Boost Tickets for 1200 points, reject blank-area spending, allocate an
Extra Tickets medal, pay the original initial 1500-point respec cost and return
the freed medals to the map list. Keyboard and right-click cancel remain intact.

Regular-route pointer input now follows the moving route origins, fixed gate
difficulty restrictions, finite bypass costs and original reroll action. The
foreground original confirmation takes input before the dormant Arcade map.
Its option callbacks still create and clean up the scroll-speed preview; changes
persist original Note Sounds and Boost settings, and BEGIN SONG charges the
selected ticket count through the original script. Popup click locks prevent a
closing reward from being claimed repeatedly while allowing the next message.

Void pointer input preserves the original song -> challenge -> options flow.
Hit regions use actual sprite dimensions and animated object positions. A first
click selects a different song/challenge; repeating the click confirms it. The
original change_song function updates song information and preview audio.
Inactive transitions, hidden songs, sprite gaps and blank confirmation artwork
consume clicks without opening gameplay. The original wheel behavior preserves
song-list boundary handling; outside-viewport and simultaneous click/wheel events
are isolated. In confirmations, wheel over a value changes it, while wheel over
the title or outside the options panel navigates rows and exposes the cropped
BEGIN SONG row in Void's original 104-pixel panel. Real-script regressions execute
mouse entry into challenges, challenge selection, option scrolling and song launch
with the chosen challenge ID. The Void fixture uses original sprite metadata
rather than the earlier blanket 320x180 test dimensions.

Soundscan results use frame 2 of the authored original earnings window, original
label positions/alignments and green colors, and boost icon frames 4/5. Arcade
displays its base AP only and uses the extracted arcade_results_loop audio.
Ordinary result layout is restored on each Show to prevent cross-mode leakage.
These are serialized/source and compilation checks, not live-rendering evidence.

The homepage scene_soundscan action now enters OriginalRoomScreen, not the old
OriginalSoundscan placeholder. Narrative input samples the original Tab action
for healing and W/E/S/D/F3 actions instead of the incorrect F5/F6 mapping.

Latest source/runtime compilation and all five compiler tests pass: 76 entries,
201 objects, 441 globals, 393,580 AST nodes and zero source compilation failures.
The room suite passes 11,599 assertions and the narrative text suite passes 64.
The shared results/Worldcross suite also passes, including 86 protocol/state,
20 request lifecycle and 30 presentation checks, plus existing hold, press,
perspective, Soundscan data and serialized scene checks.

The audio inventory passes with 37 required names, 167 installed assets and no
missing required asset. Eight serialized scene result bindings pass verification.

This is not evidence that every homepage function is complete. Remaining checks
include gameplay rules for all Vice variants, remaining auxiliary menu interactions,
live visual/audio fidelity, other homepage rooms,
and actual two-client Worldcross interoperability. Story Chinese localization is
still partial (2,526 of 4,695 unique literals).
No game, Unity editor, Steam or player was launched. Live rendering,
audio and Steam interoperability remain unverified. The full homepage goal is
still incomplete.
