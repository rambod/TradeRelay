using TradeRelay.Core.Models;
using TradeRelay.Providers.Bybit;
using Xunit;

namespace TradeRelay.Tests;

public sealed class BybitProductionMappingTests
{
    [Theory]
    [InlineData("10006", "RATE_LIMITED")]
    [InlineData("110001", "ORDER_NOT_FOUND")]
    [InlineData("110007", "INSUFFICIENT_MARGIN")]
    [InlineData("110013", "LEVERAGE_REJECTED")]
    [InlineData("110020", "ORDER_LIMIT_REACHED")]
    [InlineData("110057", "PROTECTION_REJECTED")]
    [InlineData("110072", "DUPLICATE_CLIENT_ORDER_ID")]
    [InlineData("110079", "ORDER_PROCESSING")]
    [InlineData("110094", "MINIMUM_NOTIONAL")]
    public void ProviderErrors_AreMappedToStableSafeCodes(string providerCode, string expectedCode)
    {
        ProviderException error = Assert.Throws<ProviderException>(() => BybitResult.Throw(providerCode));

        Assert.Equal(expectedCode, error.Code);
        Assert.DoesNotContain(providerCode, error.Message, StringComparison.Ordinal);
    }
}
