# Original Transition Sources

This pass replaces the invented black LOADING screen with a source-based port
of the ordinary song-entry transition. It does not complete all cinematics.

Source folder:
`E:/Documents/Codex/2026-10-12/ban/work/gml-all/CodeEntries`

| Source event | Ported behavior |
| --- | --- |
| gml_GlobalScript_start_song.gml | Start sound, white flash, ordinary transition invocation |
| gml_Object_o_transitionsong_Create_0.gml | Background growth, alarm, departure callbacks |
| gml_Object_o_transitionsong_Alarm_0.gml | Eight staggered drapes, eight text groups, jacket motion, four-second hold |
| gml_GlobalScript_TGMX_0_MainTweens.gml, TweenMore | Jacket horizontal tween starts after its one-second entrance |
| gml_Object_o_transitionletter_Draw_64.gml | Thirteen outline copies, white foreground, original fonts |
| gml_Object_o_transitionjacket_Draw_64.gml | Original 104px frame, 100px jacket inset at (2,2) |
| gml_Object_cc_Create_0.gml | Count-in depends on first note; SEKAISEN/eachother use four seconds |
| gml_Object_cc_Step_1.gml | One-second rotating/scaling diamond before results |
| gml_Object_o_transition_diamond_Alarm_0.gml and Step_0 | Room swap followed by original alpha fade |
| gml_Object_o_2023results_Step_0.gml | One-second diamond enlargement on return |

Original assets are extracted read-only from the installed data.win.
The transition Canvas, drapes, text components, audio and jacket are serialized
in the Unity scenes. No OnGUI is used.

## Verification Limits

The independent UnityAudit project checks serialized references, source tween
positions, ten offscreen keyframes, selection second-click entry, gameplay,
pause/resume and results return. These are not original-game screenshot
comparisons. The original executable was not launched during this pass.

Still unported: special six-drape overrides and their story callers, obscured
and animated jackets, course-progress text, level reveal, boot cinematics,
story choreography, scene-specific menu transitions, and other room behavior.
The existing results screen content also remains a partial reconstruction.

## Main Menu And Credits

The ordinary main-menu mode transition now follows `o_menutrans` Create,
Other_10, Alarm_0 and Alarm_1: source corner sprites/coordinates, diamond frames,
rotation, scale, background alpha, one-second room swap and departure sound.
The menu entrance follows `o_newmenu`, `o_newmainbutton`, the character diamond
objects and `o_ratingBox`; source unlock and visibility conditions are imported.

Ordinary credits execute the extracted `make_credits` and `get_ver_num` scripts.
Text and sprite appearance follow `o_credits_text`, `o_credits_letter` and
`o_credits_sprite`; scrolling follows the original medley duration. Their return
uses the source diamond transition. The independent Unity test checks the
main-menu/credits/selection/gameplay/results round trip and captures the Canvas.
This does not verify ending credit choreography, background particles, boot
cinematics or unported menu destinations against the original executable.
