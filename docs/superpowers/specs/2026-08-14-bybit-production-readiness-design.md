# Bybit Production Readiness Design

## Outcome

TradeRelay must provide a complete, truthful Bybit Live workflow for MCP agents: inspect status, prepare an immutable order, obtain the required human approval, enable the session from Desktop, submit once, reconcile, query status, cancel, close reduce-only, and verify protection. Safety controls remain fail-closed and never become hidden bypasses.

## Write-path hardening

- Add a direct read-only order-status MCP tool accepting exactly one exchange or client order identifier.
- Permit single cancellation by exchange or client order identifier and reconcile the final state instead of treating REST acknowledgement as completion.
- Bind Live cancel-all confirmation to the exact sorted open-order set and Live close confirmation to the exact current position snapshot. Any changed target requires a new approval.
- Generate deterministic close client-order identifiers before submission. On an ambiguous response, query by that identifier once and never blindly resubmit.
- Apply the approved leverage through the Bybit position API before a prepared submission and carry the current position index for hedge-mode accounts.
- Apply the immutable Live market-deviation tolerance as Bybit's server-side market-order slippage cap.
- Verify trading-stop state after acknowledgement. Unknown protection state emergency-disables new writes.
- Map Bybit failure codes to stable, non-secret operator codes and messages.
- Make an explicit Desktop Trade-scope grant actually add the Trade scope during OAuth pairing.

## Operator experience

- Keep the Operations Rail and persistent environment/trading state.
- Present Live readiness as a compact ordered checklist: exchange connection, trading permission, MCP, Trade-authorized agent, risk limits, audit, reconciliation.
- Explain that risk limits are operator-owned ceilings, not a required $500 order size.
- Make all forms structurally responsive at 1080×720 and 900×640: scroll the content region, stack multi-column sections at compact width, prevent badge/header overlap, and preserve 44×44 targets.
- Use cyan only for focus/primary action, red for genuine Live/destructive state, and text labels for every status.

## Failure behavior

- REST acknowledgements are provisional.
- Ambiguous placement or close never retries automatically.
- Cancellation may return `CANCELLATION_PENDING` when Bybit has accepted the request but the order remains active.
- Protection may return `PROTECTION_STATE_UNKNOWN`; this blocks later writes until the operator reconnects and verifies state.
- Existing orders and positions are never modified merely because MCP or trading enablement is stopped.

## Verification

- Contract and unit tests cover OAuth scope grant, identifier validation, leverage/slippage mapping, target-bound confirmation, ambiguous close, cancellation reconciliation, and stop verification.
- Integration tests invoke production MCP tools over loopback using fake providers and prove denied or stale actions never invoke a write.
- Release validation includes locked restore, Release build/test, formatter verification, secret/write-path scans, and visual smoke checks at both supported window sizes.
