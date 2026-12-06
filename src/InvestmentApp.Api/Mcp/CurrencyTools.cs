using System.ComponentModel;
using InvestmentApp.Application.Currency.Queries.ConvertCurrency;
using InvestmentApp.Application.Currency.Queries.GetExchangeRates;
using MediatR;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>Tỷ giá và quy đổi tiền tệ (chỉ đọc, dữ liệu công khai). Cùng query với CurrencyController.</summary>
[McpServerToolType]
public static class CurrencyTools
{
    [McpServerTool(Name = "get_exchange_rates", ReadOnly = true)]
    [Description("Tỷ giá của mọi đồng tiền so với một đồng tiền gốc. Bỏ trống baseCurrency = USD.")]
    public static async Task<ExchangeRatesResult> GetExchangeRates(
        IMediator mediator, CancellationToken ct,
        [Description("Mã đồng tiền gốc, ví dụ USD (tuỳ chọn, mặc định USD).")] string? baseCurrency = null)
    {
        var b = string.IsNullOrWhiteSpace(baseCurrency) ? "USD" : baseCurrency.Trim();
        var rates = await mediator.Send(new GetExchangeRatesQuery(b), ct);
        return new ExchangeRatesResult(b.ToUpperInvariant(), rates);
    }

    [McpServerTool(Name = "convert_currency", ReadOnly = true)]
    [Description("Quy đổi một số tiền từ đồng tiền này sang đồng tiền khác theo tỷ giá hiện tại. amount phải lớn hơn 0.")]
    public static async Task<ConvertCurrencyResult> ConvertCurrency(
        [Description("Số tiền cần đổi, lớn hơn 0.")] decimal amount,
        [Description("Đồng tiền nguồn, ví dụ USD.")] string from,
        [Description("Đồng tiền đích, ví dụ VND.")] string to,
        IMediator mediator, CancellationToken ct)
    {
        if (amount <= 0) throw new ArgumentException("amount phải lớn hơn 0.", nameof(amount));
        return await mediator.Send(new ConvertCurrencyQuery(amount, from, to), ct);
    }
}

public record ExchangeRatesResult(string BaseCurrency, Dictionary<string, decimal> Rates);
