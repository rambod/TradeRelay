using CryptoExchange.Net.Objects;
using System.Diagnostics;
using TradeRelay.Core.Models;

namespace TradeRelay.Providers.Bybit;

internal static class BybitResult
{
    public static T Require<T>(HttpResult<T> result) where T : notnull
    {
        if (result.Success && result.Data is not null) return result.Data;
        Throw(result.Error?.Code?.ToString());
        throw new UnreachableException();
    }

    public static void Throw(string? providerCode)
    {
        string code = providerCode switch
        {
            "10003" or "10004" or "10005" or "10007" or "10010" => "CREDENTIALS_INVALID",
            "10006" => "RATE_LIMITED",
            "10014" or "110072" => "DUPLICATE_CLIENT_ORDER_ID",
            "10001" or "10029" or "110003" or "110017" or "110019" or "110022" or "110108" or "110109" => "INVALID_INPUT",
            "110001" => "ORDER_NOT_FOUND",
            "110004" or "110006" or "110007" or "110012" or "110014" or "110044" or "110045" or "110051" or "110052" or "110053" => "INSUFFICIENT_MARGIN",
            "110008" or "110010" => "ORDER_ALREADY_FINAL",
            "110009" or "110020" => "ORDER_LIMIT_REACHED",
            "110021" => "POSITION_LIMIT_REACHED",
            "110013" or "110036" or "110038" or "110086" or "110087" or "110090" => "LEVERAGE_REJECTED",
            "110023" => "REDUCE_ONLY_RESTRICTION",
            "110034" => "POSITION_NOT_FOUND",
            "110040" or "110046" => "LIQUIDATION_RISK",
            "110057" or "110058" or "110059" or "110060" => "PROTECTION_REJECTED",
            "110066" or "110124" => "TRADING_RESTRICTED",
            "110074" => "SYMBOL_UNAVAILABLE",
            "110079" => "ORDER_PROCESSING",
            "110094" => "MINIMUM_NOTIONAL",
            "110123" or "110125" => "TRADING_TERMS_REQUIRED",
            _ => "PROVIDER_UNAVAILABLE"
        };
        string message = code switch
        {
            "CREDENTIALS_INVALID" => "Bybit rejected the API credentials.",
            "RATE_LIMITED" => "Bybit rate-limited the request. Try again later.",
            "INVALID_INPUT" => "Bybit rejected one or more normalized order parameters.",
            "ORDER_NOT_FOUND" => "Bybit could not find the requested order.",
            "INSUFFICIENT_MARGIN" => "The Bybit account has insufficient available margin for this action.",
            "ORDER_ALREADY_FINAL" => "The Bybit order is already filled or cancelled. Query its current status.",
            "ORDER_LIMIT_REACHED" => "The Bybit account or symbol has reached an active-order limit.",
            "POSITION_LIMIT_REACHED" => "Bybit rejected the action because it would exceed a position or open-interest limit.",
            "LEVERAGE_REJECTED" => "Bybit rejected the requested leverage for the account's current margin or risk tier.",
            "REDUCE_ONLY_RESTRICTION" => "Bybit currently permits only exposure-reducing actions for this contract.",
            "POSITION_NOT_FOUND" => "Bybit returned no open position for this action.",
            "LIQUIDATION_RISK" => "Bybit rejected the action because it could trigger liquidation.",
            "PROTECTION_REJECTED" => "Bybit rejected the requested stop-loss or take-profit state.",
            "TRADING_RESTRICTED" => "Bybit currently restricts trading for this account or contract.",
            "SYMBOL_UNAVAILABLE" => "The selected Bybit contract is not currently available for trading.",
            "DUPLICATE_CLIENT_ORDER_ID" => "Bybit already has an order with this TradeRelay client order ID.",
            "ORDER_PROCESSING" => "Bybit is still processing this order. Verify its status before another action.",
            "MINIMUM_NOTIONAL" => "The normalized order notional is below Bybit's current minimum.",
            "TRADING_TERMS_REQUIRED" => "Bybit requires the account operator to accept the applicable trading terms before using this contract.",
            _ => "Bybit could not complete the request."
        };
        throw new ProviderException(code, message);
    }
}
