using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using TradeRelay.Desktop.Services;
using TradeRelay.Core.Models;

namespace TradeRelay.Desktop.Security;

internal sealed class McpSecurityMiddleware(
    RequestDelegate next,
    LocalMcpTokenService tokenService,
    OAuthPairingService oauth,
    AgentClientReadinessService readiness)
{
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPAddress? remoteAddress = context.Connection.RemoteIpAddress;
        if (remoteAddress is null || !IPAddress.IsLoopback(remoteAddress))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (!IsAllowedOrigin(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (!context.Request.Path.StartsWithSegments("/mcp"))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        (string requiredScope, string? protocolMethod, string? toolName) =
            await InspectRequestAsync(context.Request, context.RequestAborted).ConfigureAwait(false);

        if (!TryGetBearerToken(context.Request.Headers.Authorization, out string? bearerToken))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.WWWAuthenticate = Challenge(context);
            return;
        }

        OAuthClientSnapshot? client = null;
        bool legacyBearer = tokenService.IsValid(bearerToken);
        if (legacyBearer && requiredScope == TradeRelayScopes.Trade)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.Headers.WWWAuthenticate = InsufficientScope(requiredScope);
            return;
        }

        if (!legacyBearer)
        {
            string resource = Resource(context.Request);
            if (!oauth.ValidateAccessToken(bearerToken!, requiredScope, resource, out client))
            {
                bool validForRead = oauth.ValidateAccessToken(
                    bearerToken!,
                    TradeRelayScopes.Read,
                    resource,
                    out _);
                context.Response.StatusCode = validForRead
                    ? StatusCodes.Status403Forbidden
                    : StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = validForRead
                    ? InsufficientScope(requiredScope)
                    : Challenge(context);
                return;
            }
            context.Items["TradeRelay.OAuthClient"] = client;
            context.Items["TradeRelay.Scope"] = requiredScope;
        }

        await next(context).ConfigureAwait(false);

        if (client is not null && context.Response.StatusCode < StatusCodes.Status400BadRequest)
        {
            if (string.Equals(protocolMethod, "initialize", StringComparison.Ordinal))
            {
                readiness.MarkInitialized(client.ClientId);
            }
            else if (string.Equals(protocolMethod, "tools/list", StringComparison.Ordinal))
            {
                readiness.MarkToolsDiscovered(client.ClientId);
            }
            else if (string.Equals(protocolMethod, "tools/call", StringComparison.Ordinal) &&
                     string.Equals(toolName, "get_system_status", StringComparison.Ordinal))
            {
                readiness.MarkSystemStatusVerified(client.ClientId);
            }
        }
    }

    private static async Task<(string Scope, string? Method, string? Tool)> InspectRequestAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ContentType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
        {
            return (TradeRelayScopes.Read, null, null);
        }
        request.EnableBuffering();
        try
        {
            using JsonDocument document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                string required = TradeRelayScopes.Read;
                string? method = null;
                string? tool = null;
                foreach (JsonElement requestElement in document.RootElement.EnumerateArray())
                {
                    (method, tool) = RequestIdentity(requestElement);
                    string candidate = ScopeForRequest(requestElement);
                    if (candidate == TradeRelayScopes.Trade) return (candidate, method, tool);
                    if (candidate == TradeRelayScopes.Plan) required = candidate;
                }
                return (required, method, tool);
            }
            (string? protocolMethod, string? toolName) = RequestIdentity(document.RootElement);
            return (ScopeForRequest(document.RootElement), protocolMethod, toolName);
        }
        catch (JsonException) { return (TradeRelayScopes.Read, null, null); }
        finally { request.Body.Position = 0; }
    }

    private static string ScopeForRequest(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object || !request.TryGetProperty("method", out JsonElement method) || method.GetString() != "tools/call" || !request.TryGetProperty("params", out JsonElement parameters) || !parameters.TryGetProperty("name", out JsonElement nameElement)) return TradeRelayScopes.Read;
        string? name = nameElement.GetString();
        if (name is "execute_prepared_order" or "cancel_order" or "cancel_all_orders" or "close_position" or "set_trading_stop") return TradeRelayScopes.Trade;
        if (name is "calculate_position_size" or "validate_order" or "prepare_order") return TradeRelayScopes.Plan;
        return TradeRelayScopes.Read;
    }

    private static (string? Method, string? Tool) RequestIdentity(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object ||
            !request.TryGetProperty("method", out JsonElement method))
        {
            return (null, null);
        }

        string? protocolMethod = method.GetString();
        if (protocolMethod != "tools/call" ||
            !request.TryGetProperty("params", out JsonElement parameters) ||
            !parameters.TryGetProperty("name", out JsonElement name))
        {
            return (protocolMethod, null);
        }

        return (protocolMethod, name.GetString());
    }

    private static bool TryGetBearerToken(StringValues values, out string? token)
    {
        token = null;

        if (values.Count != 1 ||
            !AuthenticationHeaderValue.TryParse(values[0], out AuthenticationHeaderValue? header) ||
            !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(header.Parameter))
        {
            return false;
        }

        token = header.Parameter;
        return true;
    }

    private static bool IsAllowedOrigin(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Origin", out StringValues values) ||
            StringValues.IsNullOrEmpty(values))
        {
            return true;
        }

        if (values.Count != 1 ||
            !Uri.TryCreate(values[0], UriKind.Absolute, out Uri? origin) ||
            origin.Scheme != Uri.UriSchemeHttp ||
            !IPAddressIsLoopback(origin.Host))
        {
            return false;
        }

        int requestPort = request.Host.Port ?? 80;
        return origin.Port == requestPort;
    }

    private static bool IPAddressIsLoopback(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
        IPAddress.TryParse(host, out IPAddress? address) && IPAddress.IsLoopback(address);

    private static string Resource(HttpRequest request) =>
        $"{request.Scheme}://{request.Host}/mcp";

    private static string Challenge(HttpContext context) => context.Request.Host.HasValue
        ? $"Bearer realm=\"TradeRelay\", resource_metadata=\"{context.Request.Scheme}://{context.Request.Host}/.well-known/oauth-protected-resource/mcp\""
        : "Bearer realm=\"TradeRelay\"";

    private static string InsufficientScope(string requiredScope) =>
        $"Bearer realm=\"TradeRelay\", error=\"insufficient_scope\", scope=\"{requiredScope}\"";
}
