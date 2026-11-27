# Tamasatchi Source Integration

The homepage `scene_tamasatchi` entry now uses the original room session and
transitively compiled `o_tamasatchi_master` events. This is source integration
with offline verification, not a claim of live visual/audio equivalence.

## Behavior

- Original shop, cooldowns, item consumption, class selection, rename, Satchapon,
  trials, boss phases, rewards, ascension and return transition execute through
  the original scripts. Original art and referenced embedded audio were exported.
- All-content unlock opens the original class-level gates through documented AST
  conditions; saved level, balance, ladder progress and other earned stats are
  not inflated to simulate unlocks.
- Mouse/wheel support selects original menu entries and confirms the selected
  entry on a second click; holding inside the original Satchapon window supplies
  held confirmation. Gaps, blank areas and inactive/animating states are ignored.
- The original calendar-based `unix_timestamp` function now runs, including its
  explicit date argument. A previous host override ignored that argument and
  incorrectly made initial cooldown timestamps current.
- Calendar natives support deterministic clocks for offline tests without Steam.
  `room_speed` now resolves to the original configured game FPS, restoring timed
  alarms such as the original delayed rename save.
- Original Soundscan currency caps are initialized before Tamasatchi purchases.
- Score upload requests retain a local best; remote leaderboard upload is NOT
  implemented or claimed successful by this adapter.

## Verification

The final full story suite on October 14, 2026 passed 11753 assertions across
narrative, Neutron Hexima, Soundscan and Tamasatchi. Tamasatchi checks include:

- Initial level/class/save, initial timestamps and explicit 2020 timestamp.
- Three two-ticket purchases, correct balance, cooldown and rejected fourth buy.
- Powersave consumption, level persistence and unlocked Storyteller class.
- Rename text input and original five-second Alarm0 persistence; reopen restore.
- Mouse hold spending exactly one ticket and granting an original random item.
- Trial action selection, attack, victory progression and failure non-progression.
- Final-boss phase music delay, key reward, ascension and ladder reset.
- Original exit transition, all seven Draw modes, exported sprite frames/sounds,
  no null display text and no missing native calls.

No game/Unity/Steam was launched for these checks. Actual rendered pacing/audio,
live input and translated Tamasatchi text still need verification/completion.
