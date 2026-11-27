# Lane Presentation Verification

## Current Behavior

- Song selection has a serialized P / System Options button.
- System Options > Gameplay > Tilted Lane Settings opens the lane category.
- Orthogonal and tilted scroll speeds have independent saved values.
- Tilt now applies to the track, notes, holds, lane press effects, hit effects and combo.
- The angle is 40 degrees. Score, judgement, gauge, time and song information remain upright.
- Combo and judgement retain 40% opacity in tilted mode.
- Perspective is fitted to preserve the track's usable height rather than compressing the whole screen.
- The tilted track now uses an authored perspective camera (50-degree vertical field of view)
  and a world-space canvas. The track and combo no longer use an orthographic projection
  or the previous image-warp shader. Background and upright HUD retain their separate pass.

## Offline Verification On October 14

Runtime and editor scripts compile after the perspective-camera change.
All eight authored scenes reference a disabled, manually rendered perspective track camera.
452 projection assertions verify judgement-line placement, full-height framing, monotonic
projection and stronger apparent scale near the judgement line.
These checks do not establish GPU rendering or visual quality; updated runtime captures remain pending.

## Verified Runtime Evidence

The Unity editor runtime check passed on October 14 at 13:11. It checked the selection settings
button, the Gameplay category entry, independent speeds of 5.4 and 8.2, gameplay entry in both
modes, upright HUD composition and 40% combo opacity. Captures are under `lane-presentation/`.
The check waits for the original song transition to finish before capturing gameplay.

Those captures show the intermediate 70-degree version with upright combo. The subsequent
user-requested 40-degree angle and combo following the track were implemented after that
capture. Their visual verification is still pending: the user stopped Computer Use with
the physical Escape key. The runtime verifier now checks the updated requirements,
including use of the perspective camera.

## Results Repair

Generated RawImage UV rectangles lacked `serializedVersion: 2`. Unity consequently sampled
a corner texel, producing black result sprites and a flat background. The repair adds the
Rect schema version across the authored scenes and fixes the shared scene author.
The actual GPU result capture passed and shows jacket art, white judgement labels, original
category strips and the distorted background.

## Remaining Scope

This does not establish live Steam multiplayer interoperability or complete migration of
the remaining homepage destinations. Those remain part of the active project goal.
