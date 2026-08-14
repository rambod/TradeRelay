# Changelog

All notable changes are documented here. TradeRelay uses semantic versioning; milestone tags before `1.0.0` are development releases.

## [1.6.1] - 2026-08-15

### Fixed

- Made an explicit desktop OAuth Trade grant add `traderelay.trade` even when a client initially requested only the default Read & Plan scopes.
- Bound Live cancel-all and close-position approvals to the exact open-order set or position snapshot reviewed by the operator.
- Reconciled cancellation and protection outcomes truthfully instead of treating Bybit acknowledgement as a final state.
- Added deterministic close client-order IDs and one-query ambiguous-close recovery without blind retries.

### Added

- Added read-only `get_order_status` lookup by exactly one exchange or client order ID.
- Applied approved leverage and market slippage tolerance through the current Bybit write adapter, including hedge-position routing.
- Added stable safe mappings for current Bybit order, margin, leverage, protection, processing, and minimum-notional failures.
- Exposed MCP Trade authorization status in the Live readiness experience and exact target fingerprints in destructive approvals.

### Security

- Ambiguous close and unverified protection states emergency-disable new writes.
- Stale or changed destructive Live targets fail before a provider write lease can reach Bybit.

## [1.6.0] - 2026-07-25

### Fixed

- Made failed Live enablement visible and actionable instead of hiding the reason behind a confirmation overlay.
- Corrected approval feedback so Live plans no longer claim eligibility for a Demo execution flow.
- Removed overlapping headers, badges, date fields, form controls, and action groups at supported desktop sizes.
- Corrected environment-specific credential guidance after switching between Bybit Demo and Live.

### Changed

- Replaced the Live enablement modal with an inline readiness workflow covering account access, permissions, MCP, risk, audit, and reconciliation.
- Clarified that risk values are operator-configured maximums, not minimum trade requirements; a `$500` maximum does not prevent a valid `$50` order.
- Rebuilt Overview, Operations, Approvals, Activity, Connections, Risk, and Settings around wrapping actions, readable single-column forms, and adaptive list/detail layouts.
- Described TradeRelay consistently as a connector and safety adapter rather than a strategy or autonomous trading bot.

### Security

- Preserved exact-phrase Live confirmation, session-only enablement, OAuth Trade scope, centralized write gates, immutable approvals, mandatory pre-action auditing, and reconciliation.
- Added persistent readiness and decision explanations without weakening any write prerequisite.

## [1.5.0] - 2026-07-24

### Added

- Verified agent-client readiness states spanning configuration, authentication, pairing, MCP initialization, tool discovery, and a successful `get_system_status`.
- Transactional client installation and repair with ownership checks, post-install verification, bounded process output, safe rollback, and broken-CLI detection.
- Focused Overview and tabbed Connections surfaces with distinct exchange, client, and advanced compatibility workflows.

### Changed

- Codex and Claude Code are the production-supported client paths; Gemini CLI is explicitly experimental.
- Rebuilt the operator rail, context strip, status surfaces, client list, and action layout for clearer use at 1080×720 and 900×640.
- Simplified setup documentation around Install, Authenticate, Approve, and Verify.

### Security

- Bound OAuth codes, access grants, and refresh rotation to the exact MCP resource; added loopback Origin enforcement and hardened browser response headers.
- Restricted the legacy bearer token to Read & Plan. Trading tools require an OAuth grant with `traderelay.trade`.

## [1.4.1] - 2026-07-14

### Fixed

- Restored the approved Operations Rail with fixed pixel sizing, a compact icon mode, visible page selection, and accessible tooltips.
- Rebalanced the Overview workspace so status text, endpoints, safety controls, and buttons remain readable at both 1080×720 and 900×640.
- Standardized button, input, disabled, focus, typography, and panel geometry across the desktop shell.
- Added horizontal containment for the dense Operations position table at the minimum supported window size.

### Changed

- Reworked the README around installation, first run, exchange capabilities, and the safety boundary.

## [1.4.0] - 2026-07-13

### Added

- Live-only Binance USD-M Futures and KuCoin USDT Futures adapters for market data, account summaries, balances, positions, open orders, recent order/execution history, private-stream health, heartbeat renewal, and reconnect handling.
- Concurrent provider-session coordination, dynamic provider credential fields including KuCoin passphrase, selected-provider status, and Operations exchange filtering.
- Optional `exchange` routing across MCP market/account/history reads with stable multi-provider failure codes.

### Changed

- Lifecycle baseline, private-stream observation, reconnect reconciliation, and scheduled 30-second reconciliation now operate across all connected provider sessions.

### Security

- Binance and KuCoin advertise no write capability. Every provider trading method and every explicit non-Bybit MCP write returns `CAPABILITY_NOT_SUPPORTED` before acquiring a write lease or invoking a provider.

## [1.3.0] - 2026-07-13

### Added

- Loopback MCP OAuth discovery, dynamic client registration, Authorization Code with PKCE-S256, exact redirect/state validation, rotating refresh credentials, revocation, and `traderelay.read`, `traderelay.plan`, and `traderelay.trade` scope enforcement.
- Agent Clients workspace for Codex, Claude Code, and Gemini CLI detection, command/target preview, installation, repair, re-pairing, revocation, and ownership-safe uninstall.
- Canonical `traderelay-operator` Agent Skill with status-first inspection, explicit exchange/environment selection, desktop approval boundaries, and post-write reconciliation.

### Changed

- New installations prefer OAuth Read & Plan pairing. Trade scope requires explicit desktop approval; the legacy session bearer token remains under Advanced compatibility.

### Security

- Client installers use argument arrays, never pass secrets through process arguments or logs, refuse conflicting entries, and remove only TradeRelay-owned skill files.

## [1.2.0] - 2026-07-13

### Added

- Operations workspace with Positions, Orders, Fills, and Protection views; explicit Long/Short labels; exposure, PnL, leverage, liquidation distance, coverage, and reconciliation status.
- Exchange-neutral history contracts and Bybit order/execution history mapping.
- Versioned lifecycle events, REST baseline capture, private-stream observation, change-only reconciliation, and 30-second reconciliation checks.
- Read-only MCP tools for exchanges, order history, execution history, observed position history, and grouped safe runtime errors.
- Error Center grouped by safe code/category/provider/action/exception type with counts, timestamps, correlation IDs, and recovery guidance.

### Changed

- Audit loading accepts legacy and schema-v2 events, supports bounded historical paging, and retains daily files until exact-phrase operator deletion.
- Audit deletion can be date-scoped or complete and records a new safe purge event after deletion.

### Security

- Pre-action audit health remains a mandatory write-gate condition; runtime errors continue excluding raw messages, stacks, authenticated payloads, and secrets.

## [1.1.0] - 2026-07-13

### Added

- Responsive Operations Rail with persistent exchange, environment, service-health, audit-health, and trading-state context.
- Provider-neutral exchange IDs, profile keys, capabilities, credential-field descriptors, registry, and session-coordinator foundation.
- Redacted multi-field credential sets and protected payload storage ready for passphrase-based providers.

### Changed

- Moved credential and agent setup into Connections and repositioned Demo as an onboarding environment rather than the product identity.
- Migrated legacy Bybit settings to provider profiles while retaining existing protected `bybit:demo` and `bybit:live` identifiers.

### Security

- Preserved the single Bybit write path and its existing startup disable, gate, approval, audit, lease, and reconciliation controls.

## [1.0.0] - 2026-07-13

### Added

- Production Settings page with MCP port validation, automatic startup, token rotation, folder actions, and sanitized diagnostics export.
- Shared sensitive-data redaction, serialized daily safe logs, bounded error memory, and atomic non-secret diagnostics.
- Reproducible icons, portable packages for six operating-system/architecture targets, checksums, dependency and release manifests, signing hooks, native smoke tests, and provenance attestations.
- Locked restores, cross-platform CI, CodeQL, dependency review, Dependabot, Demo-only integration workflow, open-source policy files, and complete operator/developer documentation.

### Security

- Preserved session-disabled trading startup, centralized write gates, immutable approvals, Live confirmation boundaries, audit requirements, reconciliation, and the prohibition on automated Live writes.

## [0.6.0] - 2026-07-12

- Added guarded Bybit Live trading safety, connection-bound plans, market-drift checks, atomic write leases, and short-lived destructive-action confirmations.

## [0.5.0] - 2026-07-11

- Added explicitly enabled Bybit Demo execution, reconciliation, cancellation/close/stop actions, and append-only Activity auditing.

## [0.4.0] - 2026-07-11

- Added risk calculation, immutable prepared simulations, expiration, and desktop approvals.

## [0.3.0] - 2026-07-10

- Added protected credential management and Bybit read-only market/account connectivity.

## [0.2.0] - 2026-07-10

- Added the local authenticated MCP host and desktop control panel.

## [0.1.0] - 2026-07-09

- Added the initial solution and corrected the desktop project naming.
