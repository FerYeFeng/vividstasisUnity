Original narrative execution groundwork, 2026-10-14

Sources:
- Original decompiled GameMaker code from data.win, read without launching the game.
- Original Flowchart nodes.json supplies all 76 ss_ narrative entry functions.
- import_story_source.py follows global-function and object dependencies, including
  parent objects. It preserves source hashes and reports every compilation failure.
- Story/scripts.json currently contains 301 global scripts, 128 objects and
  288794 AST nodes. All 76 entries resolve and all included sources compile.

Implemented:
- Story-only compilation of constructor static methods as instance-visible methods.
  Existing effect compilation retains its default static-declaration behavior.
- Constructor parsing before subsequent fluent calls, including new TextDrawer().
- Member calls bind unbound GML functions to their actual object receiver.
  Explicitly bound methods preserve their original receiver.
- Nested string interpolation evaluates full expressions. Original escaped color
  braces survive interpolation without being interpreted as variable references.
- Null-coalescing expressions/assignments and inherited constructor calls.
- string_char_at, string_trim, delta_time/current_time and randomise support.
- Opt-in original Begin Step / Alarm / timer / Step / End Step event scheduling.
- Game/global-root frame/second timers, start/stop/pause/resume/destroy, and call_later.
  Custom timer parent hierarchies and timer query APIs remain unsupported.
- Original animation curve resource/channel lookup and sampled Bezier evaluation.
- Original top-level easing function aliases, arcsin/arccos and is_nan.
- Function/array identity comparisons and actual instance id tween targets.

Offline evidence:
- Entire current runtime C# source compiles.
- Five compiler regression checks pass.
- Thirty-nine original narrative execution checks pass.
- Original TextDrawer, TextDrawerVariables and portrait source execution is tested,
  retaining colors, jitter spans, reset markup, backticks, wrapping and line counts.
- Original textbox handler Create, User Event 0 and Step source is tested for its
  20ms reveal interval, story pause, timer destruction and two-confirm behavior.
- Original pause Alarm 1 source enables input at frame 35.
- Tests also cover receiver ownership, explicit bindings, inherited constructors,
  nested interpolation, null fallback side effects and text animation delta time.
- All 301 global scripts initialize with no unresolved calls in the offline test.
- First episode source executes through 180 frames to "The Tanegashima Precinct."
  Its textbox tween reaches y=142, derived from the original line-count formula
  162 - clamp(linecount, 2, 10) * 10; startup reports no unresolved calls.
- Original story art/audio extraction covers 505 sprite sets, 997 frames and
  78 sounds. Extraction alone does not verify their rendered or audible behavior.

Limits:
- Global initialization and the first episode startup are checked, but the other
  episodes and later choices are not executed by this test. Compiling every source
  does not establish complete native-call coverage.
- Timers have been checked at explicit simulation steps. Long frame stalls,
  source expiry options and original engine timer ordering need further validation.
- No narrative room/controller or serialized narrative scene has been connected
  to RhythmApp yet. Flowchart story activation remains pending.
- Animation curve interpolation has not been compared against the original engine.
- Original narrative video extraction, renderer integration, save handling, memory
  bank, pause/exit routing and special-room transitions remain outstanding.
- No Unity editor, original game or player was launched. No runtime visuals,
  GPU rendering, live input, audio output or player build has been verified.
- The full main-menu feature migration remains incomplete.
