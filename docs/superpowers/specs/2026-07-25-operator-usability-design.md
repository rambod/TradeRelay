# TradeRelay 1.6.0 Operator Usability Design

## Goal

Make the existing safety model understandable and operable without weakening it. TradeRelay remains a connector and safety adapter: it does not choose trades, impose a minimum trade size, or become an autonomous trading bot.

## Live readiness and enablement

Live enablement moves from an opaque modal to an inline workflow on Overview.

- Show each prerequisite independently: Live Bybit account, trading permission, withdrawal safety, MCP state, audit health, risk validity, and account/reconciliation availability.
- Every failed prerequisite has a concise explanation and a direct route to Connections, Risk, or MCP controls.
- Show current risk settings as operator-configured maximums. “Maximum notional $500” must never read as a required or minimum order size.
- Keep the exact `ENABLE LIVE TRADING` phrase and session-only enablement.
- Keep the enable action disabled until readiness and phrase checks pass, while always explaining why.
- Show success or failure inside the workflow and keep it visible until the operator changes state.

## Approvals

- Separate prepared-plan approval from destructive Live-action confirmation with compact tabs.
- Explain that plans appear only after an MCP client calls `prepare_order`.
- Keep one selected item and preserve it across refreshes.
- Show approval results persistently near the action.
- Use environment-correct language; Live approvals must never claim they are eligible for Demo execution.
- Keep execution MCP-only.

## Responsive layout

- Preserve the fixed operator rail, collapsing it at narrow widths.
- Replace rigid page-header columns with wrapping action rows.
- Use one primary reading column for forms and settings, capped at a comfortable desktop width.
- Keep list/detail layouts only where the relationship is essential. Give lists a bounded width and let details consume the remaining space.
- Stack credential groups and destructive settings vertically so labels, dates, inputs, and buttons never overlap.
- Let action groups wrap instead of clipping.
- Use consistent 44-pixel controls, internal padding, focus states, and alignment from shared resources.

## Information architecture

- Overview: safety state, readiness, MCP controls, account posture, current configurable limits.
- Connections: Bybit connection first; read-only providers and agent clients remain separate tabs.
- Approvals: pending review and immutable results.
- Activity: filters/actions on dedicated wrapping rows; list/detail below.
- Settings: MCP, diagnostics, audit retention, and product information in one readable column.

## Safety invariants

- No write can bypass OAuth Trade scope, desktop session enablement, centralized gate, audit, approval policy, or reconciliation.
- Withdrawal-enabled keys remain rejected.
- Live close-position and cancel-all confirmations remain immutable and single-use.
- Failure feedback becomes more visible; no safety check is removed.

## Acceptance

- Live readiness explains every failed condition without hiding feedback behind an overlay.
- Configurable risk values are labeled as maximums, never mandatory trade sizes.
- Approval success/failure remains visible and uses the correct environment.
- No overlapping or clipped text, inputs, date fields, badges, or buttons at 1080×720 or 900×640.
- Keyboard focus and minimum target size remain visible and usable.
- Version metadata and release assets are `1.6.0`.
