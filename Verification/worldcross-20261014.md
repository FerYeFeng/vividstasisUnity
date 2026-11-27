Worldcross visual and interaction repairs, 2026-10-14

Source references:
- Original scene_multiplayer_lobby background layer metadata, obj_multiplayer_lobby
  Create / Step / Draw / Draw GUI events, and SendStickerPacket.
- Original o_st_handle avatar requests and image-loaded handling.
- Installed steam_api64.dll export table, inspected without loading the DLL.

Changes:
- Corrected pattern-layer heat-haze speed 1 to 0.042; speed 2 remains 0.025.
  Original five background sprites, depth order, tile geometry, alpha, scroll
  directions and per-layer heat-haze settings remain in use.
- Restored the member scroll parent's initial +25 Unity offset. Members and their
  avatars now use the original y=25 baseline rather than being pushed down to 50.
- Corrected the one-pixel draw_text_o offset for menu, member and heading text.
- Request full Steam user information for new members; recheck avatars when
  persona information arrives, handle asynchronously loaded images and changed
  or removed avatars, and avoid decoding the same image repeatedly.
- Preserve RGBA channels and alpha while converting top-to-bottom Steam image
  rows into Unity texture row order; remove departed-member textures.
- Restore original outgoing sticker EaseInExpo, incoming EaseOutExpo / OutBack,
  and the finite 750ms sticker tray animation, including mid-animation reversal.
- Clicking ready-option rows or their arrows synchronizes keyboard focus.
  Sticker clicks are blocked during song selection or ready confirmation.
- Worldcross results now show the original member scores / winner panel by
  default; Ctrl or clicking its panel switches to the jacket. Arrow keys and
  wheel support scrolling the result members.
- New result labels have Chinese/Japanese translations and use the existing
  block-style language font with height fitting in compact rows.
- Member names, class and rating share the original ready-state text color;
  scores and flags remain white. Lobby/result scores use original integer
  rounding before comma grouping.
- Keep word wrapping and explicit newlines for song titles, and additionally
  wrap long words/CJK text without breaking surrogate pairs or combining marks.
- The existing code-entry box now supports mouse submission through a serialized
  transparent Button. Keyboard confirmation uses the same submission handler.

Evidence:
- Full runtime and editor sources compile offline.
- 86 protocol/state assertions and 30 presentation/animation/avatar assertions
  pass. All 37 Steam native signatures and installed export names are checked.
- Both Worldcross and results scene checks pass in all eight scenes.
- All eight scenes contain the assigned code-submit button under the entry box,
  with keyboard navigation disabled and a valid target graphic.
- Original hold sound, press/release/mirror, Aleph and inherited 00 checks pass
  using the current compiled runtime.
- background-reference contains software reference images at 0, 2 and 7 seconds,
  generated from original room parameters and source textures. These checks
  establish nonblank reference output and movement, not Unity GPU behavior.

Limitations:
- No original game, Unity editor or player was launched.
- Steam was not initialized; no real lobby was created/joined, and live avatar
  callback timing or original-client interoperability has not been verified.
- GPU filter output, actual UI input, audio output and playback pacing still
  require a permitted runtime session. The existing player executable is not
  rebuilt by these offline checks.
- The full main-menu migration remains active. Narrative scene integration and
  special destinations such as Soundscan / Betweenspace / Tamasatchi still need
  their original room logic; this checkpoint does not claim those are complete.
