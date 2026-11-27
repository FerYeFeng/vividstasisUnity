# Worldcross Request Lifecycle

## Implemented

- Back cancels a pending lobby search, creation or join.
- Cancellation, timeout and disconnect retain the native request handle for late completion.
- A late successful creation or join is left without entering the Worldcross page.
- Lobby entry uses the matching API call result; uncorrelated LobbyEnter notifications cannot
  revive a cancelled request.
- Cleanup preserves the current lobby and a lobby targeted by a newer join.
- A failed native join call now reports an error instead of returning silently.
- Disconnect during a pending request reports the connection loss even before joining a lobby.

## Verified

`Tools/check_results_worldcross_offline.ps1` passed on October 14, 2026:

- 20 request lifecycle assertions using injected call-result and leave handlers.
- 86 existing protocol/state assertions.
- 30 existing Worldcross presentation assertions.
- Native callback layouts, 37 signatures and native exports.
- Serialized Worldcross scene bindings and original sprite sets.
- Existing results, gameplay effects and UI text checks.

The request tests cover late successful create/join, failed/missing native results, cancelled
search, mismatched callback types, duplicate callbacks, active-lobby protection and retry
protection. They do not initialize Steam or launch either game.

## Outstanding

Actual two-client Steam interoperability and window-level cancellation are not proven by
these offline checks. Remaining homepage destinations are still incomplete; this report
does not claim the homepage migration is finished.
