# Character Change Checkpoint

Character Change now opens as a list overlay on the existing main-menu room,
matching the original o_cs flow. The full main-menu migration remains active.

## Source Implementation

- Imported all 26 entries directly from menuports.vsd, preserving names,
  subtype, border, description, sprite and save key in original order.
- Original 13 border frames, 7x17 equipped marker and original select sound.
- Original list coordinates, entry stagger, selected/unselected x positions,
  vertical selection movement and exit timing from o_cs and o_cs_button.
- Existing menu background and music stay active. Original main-menu button
  exit geometry and rating-box exit animation accompany the list.
- Equipment replaces the actual main-menu portrait at original .166 scale.
  Selected index and key persist in PlayerPrefs; default unlocks expose all.
- Keyboard wrap, clamped wheel navigation and mouse selection/equipment.
- English, Chinese and Japanese subtype text through the existing bitmap
  font fallback. Proper names are retained.
- Editable serialized overlay in all eight existing scenes, no OnGUI.

## Verification

- Runtime source and scene-authoring source compilation passed.
- Offline raster previews inspected for the first, middle and last portraits.
  These show list/portrait composition only; they are not runtime captures.
- Original-audio audit: 35 required and 35 installed files, no missing names.
- FMOD silent decoding passed for all 35 original files.
- All eight scene-reference checks passed; evidence is recorded in
  characters-scenes.json.

No original game, Unity editor or player was launched. Runtime input, visual
fidelity, mixed-language font sizing and physical audio latency are unverified.
The existing player executable has not been rebuilt.

## Rating Follow-Up

Rating state is now connected to existing score records, the six-page rating
window, profile display, Worldcross and course rating units. The original
leaderboard read flow and image export have been implemented, with live Steam
and Unity behavior still unverified. See rating-20261013.md for current evidence
and limits; the main-menu migration remains active.

Results now independently retain maximum normal score, EX score, EX percentage,
clear lamp and combo, as in o_2023results.Create. A lower normal score cannot
erase a better lamp or prevent a better EX record from being saved. Existing
autoplay, verification and abandoned-session exclusions remain in force.
