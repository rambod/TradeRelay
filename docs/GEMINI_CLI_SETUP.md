# Gemini CLI MCP and Skill Setup (Experimental)

Gemini CLI support is experimental in TradeRelay 1.6.0. Codex and Claude Code are the production-supported agent clients.

## Preferred direct installation

1. Start TradeRelay and its MCP server.
2. Open **Connections → Agent clients** and select **Gemini CLI**.
3. Review the exact user-scoped HTTP MCP and skill-install commands plus the target paths.
4. Confirm and select **Install / Repair**.
5. Start Gemini CLI, run `/mcp auth traderelay`, and approve its OAuth pairing in TradeRelay. New clients receive Read & Plan; Trade requires explicit desktop approval.

TradeRelay uses Gemini CLI's supported `mcp add --transport http --scope user` and `skills install` mechanisms. It never passes credentials or tokens in arguments, never silently rewrites unknown configuration, and stops on conflicting `traderelay` entries.

If the installed CLI lacks the required command, TradeRelay reports the integration as experimental or broken and shows manual recovery guidance. Upgrade Gemini CLI and use Repair after reviewing the preview again. Do not treat configuration alone as readiness.

The canonical `traderelay-operator` skill requires status-first inspection, explicit exchange/environment selection, desktop approvals, no automatic Live enablement, no blind retry after ambiguous submission, and post-write reconciliation.
