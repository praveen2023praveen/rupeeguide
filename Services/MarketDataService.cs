using System.Collections.Concurrent;
using System.Text.Json;
using RupeeGuide.Models;

namespace RupeeGuide.Services;

public sealed class MarketDataService
{
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    private sealed record CacheEntry(List<PriceBar> Bars, string Source, DateTimeOffset ExpiresAt);

    public static readonly List<StockCatalogItem> Catalog =
    [
        new() { Symbol = "NIFTYBEES.NS", Ticker = "NIFTYBEES", Name = "Nippon India Nifty 50 BeES", Sector = "Index ETF", AssetType = "ETF", RiskTag = "Low", DemoBasePrice = 262, DemoDrift = 0.0007, DemoVolatility = 0.009, DemoSeed = 101 },
        new() { Symbol = "GOLDBEES.NS", Ticker = "GOLDBEES", Name = "Nippon India Gold BeES", Sector = "Gold ETF", AssetType = "ETF", RiskTag = "Low", DemoBasePrice = 69.5, DemoDrift = 0.0006, DemoVolatility = 0.008, DemoSeed = 102 },
        new() { Symbol = "JUNIORBEES.NS", Ticker = "JUNIORBEES", Name = "Nifty Next 50 BeES ETF", Sector = "Index ETF", AssetType = "ETF", RiskTag = "Low", DemoBasePrice = 710, DemoDrift = 0.0008, DemoVolatility = 0.011, DemoSeed = 103 },
        new() { Symbol = "HDFCBANK.NS", Ticker = "HDFCBANK", Name = "HDFC Bank Ltd", Sector = "Banking", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 1715, DemoDrift = 0.0005, DemoVolatility = 0.014, DemoSeed = 104 },
        new() { Symbol = "ICICIBANK.NS", Ticker = "ICICIBANK", Name = "ICICI Bank Ltd", Sector = "Banking", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 1285, DemoDrift = 0.0008, DemoVolatility = 0.015, DemoSeed = 105 },
        new() { Symbol = "SBIN.NS", Ticker = "SBIN", Name = "State Bank of India", Sector = "Banking", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 812, DemoDrift = 0.0006, DemoVolatility = 0.018, DemoSeed = 106 },
        new() { Symbol = "TCS.NS", Ticker = "TCS", Name = "Tata Consultancy Services", Sector = "IT", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 3980, DemoDrift = 0.0004, DemoVolatility = 0.014, DemoSeed = 107 },
        new() { Symbol = "INFY.NS", Ticker = "INFY", Name = "Infosys Ltd", Sector = "IT", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 1835, DemoDrift = 0.0005, DemoVolatility = 0.016, DemoSeed = 108 },
        new() { Symbol = "RELIANCE.NS", Ticker = "RELIANCE", Name = "Reliance Industries Ltd", Sector = "Energy", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 1290, DemoDrift = 0.0004, DemoVolatility = 0.015, DemoSeed = 109 },
        new() { Symbol = "ITC.NS", Ticker = "ITC", Name = "ITC Ltd", Sector = "FMCG", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 472, DemoDrift = 0.0003, DemoVolatility = 0.012, DemoSeed = 110 },
        new() { Symbol = "HINDUNILVR.NS", Ticker = "HINDUNILVR", Name = "Hindustan Unilever Ltd", Sector = "FMCG", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 2410, DemoDrift = 0.0002, DemoVolatility = 0.012, DemoSeed = 111 },
        new() { Symbol = "SUNPHARMA.NS", Ticker = "SUNPHARMA", Name = "Sun Pharmaceutical", Sector = "Pharma", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 1810, DemoDrift = 0.0009, DemoVolatility = 0.016, DemoSeed = 112 },
        new() { Symbol = "MARUTI.NS", Ticker = "MARUTI", Name = "Maruti Suzuki India", Sector = "Auto", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 11850, DemoDrift = 0.0005, DemoVolatility = 0.017, DemoSeed = 113 },
        new() { Symbol = "LT.NS", Ticker = "LT", Name = "Larsen & Toubro Ltd", Sector = "Infra", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 3560, DemoDrift = 0.0007, DemoVolatility = 0.017, DemoSeed = 114 },
        new() { Symbol = "BHARTIARTL.NS", Ticker = "BHARTIARTL", Name = "Bharti Airtel Ltd", Sector = "Telecom", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 1620, DemoDrift = 0.0010, DemoVolatility = 0.016, DemoSeed = 115 },
        new() { Symbol = "BAJFINANCE.NS", Ticker = "BAJFINANCE", Name = "Bajaj Finance Ltd", Sector = "Finance", AssetType = "Stock", RiskTag = "High", DemoBasePrice = 7120, DemoDrift = 0.0006, DemoVolatility = 0.022, DemoSeed = 116 },
        // Affordable liquid NSE ETFs & blue-chip/PSU stocks for small cash budgets (₹100, ₹200, ₹500+)
        new() { Symbol = "ITBEES.NS", Ticker = "ITBEES", Name = "Nippon India ETF Nifty IT", Sector = "IT ETF", AssetType = "ETF", RiskTag = "Low", DemoBasePrice = 35, DemoDrift = 0.0006, DemoVolatility = 0.013, DemoSeed = 117 },
        new() { Symbol = "SJVN.NS", Ticker = "SJVN", Name = "SJVN Ltd", Sector = "Power", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 60, DemoDrift = 0.0005, DemoVolatility = 0.020, DemoSeed = 118 },
        new() { Symbol = "IRFC.NS", Ticker = "IRFC", Name = "Indian Railway Finance Corp", Sector = "Finance", AssetType = "Stock", RiskTag = "High", DemoBasePrice = 77, DemoDrift = 0.0007, DemoVolatility = 0.022, DemoSeed = 119 },
        new() { Symbol = "NHPC.NS", Ticker = "NHPC", Name = "NHPC Ltd", Sector = "Power", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 77, DemoDrift = 0.0005, DemoVolatility = 0.019, DemoSeed = 120 },
        new() { Symbol = "IDFCFIRSTB.NS", Ticker = "IDFCFIRSTB", Name = "IDFC First Bank Ltd", Sector = "Banking", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 81, DemoDrift = 0.0006, DemoVolatility = 0.018, DemoSeed = 121 },
        new() { Symbol = "CPSEETF.NS", Ticker = "CPSEETF", Name = "CPSE ETF (PSU Basket)", Sector = "Index ETF", AssetType = "ETF", RiskTag = "Low", DemoBasePrice = 91, DemoDrift = 0.0006, DemoVolatility = 0.013, DemoSeed = 122 },
        new() { Symbol = "PSUBNKBEES.NS", Ticker = "PSUBNKBEES", Name = "Nippon India PSU Bank BeES", Sector = "Bank ETF", AssetType = "ETF", RiskTag = "Medium", DemoBasePrice = 103, DemoDrift = 0.0006, DemoVolatility = 0.015, DemoSeed = 123 },
        new() { Symbol = "CANBK.NS", Ticker = "CANBK", Name = "Canara Bank", Sector = "Banking", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 124, DemoDrift = 0.0006, DemoVolatility = 0.018, DemoSeed = 124 },
        new() { Symbol = "SILVERBEES.NS", Ticker = "SILVERBEES", Name = "Nippon India Silver BeES", Sector = "Silver ETF", AssetType = "ETF", RiskTag = "Medium", DemoBasePrice = 139, DemoDrift = 0.0006, DemoVolatility = 0.015, DemoSeed = 125 },
        new() { Symbol = "IOC.NS", Ticker = "IOC", Name = "Indian Oil Corporation", Sector = "Energy", AssetType = "Stock", RiskTag = "Medium", DemoBasePrice = 147, DemoDrift = 0.0004, DemoVolatility = 0.016, DemoSeed = 126 },
        new() { Symbol = "TATASTEEL.NS", Ticker = "TATASTEEL", Name = "Tata Steel Ltd", Sector = "Metals", AssetType = "Stock", RiskTag = "High", DemoBasePrice = 159, DemoDrift = 0.0005, DemoVolatility = 0.020, DemoSeed = 127 },
        new() { Symbol = "WIPRO.NS", Ticker = "WIPRO", Name = "Wipro Ltd", Sector = "IT", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 183, DemoDrift = 0.0004, DemoVolatility = 0.015, DemoSeed = 128 },
        new() { Symbol = "POWERGRID.NS", Ticker = "POWERGRID", Name = "Power Grid Corp of India", Sector = "Power", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 270, DemoDrift = 0.0005, DemoVolatility = 0.014, DemoSeed = 129 },
        new() { Symbol = "NTPC.NS", Ticker = "NTPC", Name = "NTPC Ltd", Sector = "Power", AssetType = "Stock", RiskTag = "Low", DemoBasePrice = 319, DemoDrift = 0.0006, DemoVolatility = 0.015, DemoSeed = 130 }
    ];

    public MarketDataService(HttpClient http)
    {
        _http = http;
        _http.Timeout = TimeSpan.FromSeconds(6);
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        }
    }

    public static StockCatalogItem ResolveItem(string rawSymbol)
    {
        var sym = StorageService.NormalizeSymbol(rawSymbol);
        var known = Catalog.FirstOrDefault(c => c.Symbol.Equals(sym, StringComparison.OrdinalIgnoreCase));
        if (known is not null) return known;

        var ticker = sym.Split('.')[0];
        return new StockCatalogItem
        {
            Symbol = sym,
            Ticker = ticker,
            Name = $"{ticker} (NSE)",
            Sector = "Custom",
            AssetType = ticker.Contains("BEES") || ticker.Contains("ETF") ? "ETF" : "Stock",
            RiskTag = "Medium",
            DemoBasePrice = 500 + (Math.Abs(sym.GetHashCode()) % 2500),
            DemoDrift = 0.0004,
            DemoVolatility = 0.018,
            DemoSeed = Math.Abs(sym.GetHashCode()) % 10000
        };
    }

    public async Task<(List<PriceBar> Bars, string Source)> GetHistoryAsync(StockCatalogItem item, bool forceRefresh = false)
    {
        if (!forceRefresh && _cache.TryGetValue(item.Symbol, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return (cached.Bars, cached.Source);
        }

        try
        {
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(item.Symbol)}?range=6mo&interval=1d";
            using var resp = await _http.GetAsync(url);
            if (resp.IsSuccessStatusCode)
            {
                await using var stream = await resp.Content.ReadAsStreamAsync();
                var bars = ParseYahooBars(stream);
                if (bars.Count >= 15)
                {
                    _cache[item.Symbol] = new CacheEntry(bars, "live", DateTimeOffset.UtcNow.Add(CacheTtl));
                    return (bars, "live");
                }
            }
        }
        catch
        {
            // Fall through gracefully to offline demo bars
        }

        var demoBars = GenerateDemoBars(item);
        _cache[item.Symbol] = new CacheEntry(demoBars, "demo", DateTimeOffset.UtcNow.AddMinutes(5));
        return (demoBars, "demo");
    }

    private static List<PriceBar> ParseYahooBars(Stream jsonStream)
    {
        var bars = new List<PriceBar>();
        using var doc = JsonDocument.Parse(jsonStream);
        if (!doc.RootElement.TryGetProperty("chart", out var chart)) return bars;
        if (!chart.TryGetProperty("result", out var results) || results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0)
            return bars;

        var first = results[0];
        if (!first.TryGetProperty("timestamp", out var timestamps) || timestamps.ValueKind != JsonValueKind.Array)
            return bars;
        if (!first.TryGetProperty("indicators", out var indicators) ||
            !indicators.TryGetProperty("quote", out var quotes) ||
            quotes.ValueKind != JsonValueKind.Array || quotes.GetArrayLength() == 0)
            return bars;

        var q = quotes[0];
        var opens = q.GetProperty("open");
        var highs = q.GetProperty("high");
        var lows = q.GetProperty("low");
        var closes = q.GetProperty("close");
        var volumes = q.TryGetProperty("volume", out var vProp) ? vProp : default;

        var len = timestamps.GetArrayLength();
        for (int i = 0; i < len; i++)
        {
            if (closes[i].ValueKind != JsonValueKind.Number) continue;
            var close = closes[i].GetDouble();
            var open = opens[i].ValueKind == JsonValueKind.Number ? opens[i].GetDouble() : close;
            var high = highs[i].ValueKind == JsonValueKind.Number ? highs[i].GetDouble() : Math.Max(open, close);
            var low = lows[i].ValueKind == JsonValueKind.Number ? lows[i].GetDouble() : Math.Min(open, close);
            var vol = volumes.ValueKind == JsonValueKind.Array && volumes[i].ValueKind == JsonValueKind.Number
                ? volumes[i].GetInt64()
                : 0L;

            var ts = timestamps[i].GetInt64();
            var dt = DateTimeOffset.FromUnixTimeSeconds(ts).ToOffset(TimeSpan.FromHours(5.5));
            bars.Add(new PriceBar
            {
                Date = dt.ToString("yyyy-MM-dd"),
                Open = Math.Round(open, 2),
                High = Math.Round(high, 2),
                Low = Math.Round(low, 2),
                Close = Math.Round(close, 2),
                Volume = vol
            });
        }
        return bars;
    }

    private static List<PriceBar> GenerateDemoBars(StockCatalogItem item)
    {
        var rng = new Random(item.DemoSeed);
        var bars = new List<PriceBar>();
        var todayIst = StorageService.NowIst().Date;
        var tradingDays = new List<DateTime>();
        var cursor = todayIst;
        while (tradingDays.Count < 130)
        {
            if (cursor.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                tradingDays.Add(cursor);
            cursor = cursor.AddDays(-1);
        }
        tradingDays.Reverse();

        // Add subtle wave shape so different stocks naturally demonstrate Buy/Accumulate/Hold/Trim/Avoid signals
        double price = item.DemoBasePrice * 0.94;
        int phase = item.DemoSeed % 4;
        for (int i = 0; i < tradingDays.Count; i++)
        {
            double wave = Math.Sin((i / 18.0) + phase * 1.45) * item.DemoVolatility * 0.55;
            double tailBias = 0;
            if (i > tradingDays.Count - 22)
            {
                tailBias = (item.DemoSeed % 5) switch
                {
                    0 => -0.0045, // creates oversold / strong buy zone
                    1 => -0.0020, // accumulate pullback
                    2 => 0.0018,  // steady uptrend
                    3 => 0.0058,  // stretched / overbought watch
                    _ => 0.0002   // sideways hold
                };
            }

            double shock = (rng.NextDouble() - 0.5) * 2.0 * item.DemoVolatility;
            double open = price;
            double ret = item.DemoDrift + wave + tailBias + shock;
            double close = Math.Max(10, open * (1.0 + ret));
            double span = Math.Abs(close - open) + open * (0.004 + rng.NextDouble() * 0.011);
            double high = Math.Max(open, close) + span * rng.NextDouble() * 0.65;
            double low = Math.Max(5, Math.Min(open, close) - span * rng.NextDouble() * 0.65);

            bars.Add(new PriceBar
            {
                Date = tradingDays[i].ToString("yyyy-MM-dd"),
                Open = Math.Round(open, 2),
                High = Math.Round(high, 2),
                Low = Math.Round(low, 2),
                Close = Math.Round(close, 2),
                Volume = (long)(250_000 + rng.NextDouble() * 4_500_000)
            });

            price = close;
        }
        return bars;
    }

    public static MarketStatusResponse BuildMarketStatus(UserSettings settings)
    {
        var now = StorageService.NowIst();
        var tod = now.TimeOfDay;
        var isWeekend = now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        var marketOpen = new TimeSpan(9, 15, 0);
        var marketClose = new TimeSpan(15, 30, 0);

        var officeStart = TimeSpan.TryParse(settings.OfficeStart, out var os) ? os : new TimeSpan(9, 0, 0);
        var officeEnd = TimeSpan.TryParse(settings.OfficeEnd, out var oe) ? oe : new TimeSpan(19, 0, 0);
        var isOfficeHours = !isWeekend && tod >= officeStart && tod < officeEnd;

        string session, badge, headline, guidance, nextLabel;
        int nextMinutes;
        bool isMarketOpen = false, isEvening = false;

        if (isWeekend)
        {
            session = "WEEKEND";
            badge = "WEEKEND PLANNER";
            headline = "Market Closed — Perfect Time to Plan";
            guidance = "Review your watchlist calmly, set GTT/AMO orders for Monday, and check your monthly SIP goals.";
            var daysUntilMonday = now.DayOfWeek == DayOfWeek.Saturday ? 2 : 1;
            var nextOpen = now.Date.AddDays(daysUntilMonday).Add(marketOpen);
            nextLabel = "Monday Open";
            nextMinutes = Math.Max(0, (int)(nextOpen - now.DateTime).TotalMinutes);
            isEvening = true;
        }
        else if (tod < marketOpen)
        {
            session = "PRE_MARKET";
            badge = "PRE-MARKET";
            headline = "NSE Opens at 9:15 AM IST";
            guidance = "If you work from 9 AM, verify your pre-set GTT orders now and focus on office work once your shift starts.";
            nextLabel = "Market Open";
            nextMinutes = Math.Max(0, (int)(marketOpen - tod).TotalMinutes);
        }
        else if (tod >= marketOpen && tod < marketClose)
        {
            session = "OPEN";
            isMarketOpen = true;
            badge = isOfficeHours ? "OFFICE MODE • MARKET LIVE" : "MARKET LIVE";
            headline = isOfficeHours ? "Focus on Work — Alerts Watch for You" : "NSE Live Session (9:15 – 3:30)";
            guidance = isOfficeHours
                ? $"Don't stare at charts during office hours ({settings.OfficeStart}–{settings.OfficeEnd}). Check RupeeGuide after {settings.OfficeEnd} to plan tomorrow's GTT orders."
                : "Avoid chasing sudden spikes. Stick to pre-planned limit or GTT orders with stop-loss.";
            nextLabel = isOfficeHours ? "Evening Review" : "Market Close";
            var target = isOfficeHours ? officeEnd : marketClose;
            nextMinutes = Math.Max(0, (int)(target - tod).TotalMinutes);
        }
        else if (tod < officeEnd)
        {
            session = "CLOSED_OFFICE";
            badge = "MARKET CLOSED • STILL AT WORK";
            headline = "NSE Closed — Evening Plan Ready Soon";
            guidance = $"Daily candles are finalized! Finish office work first, then open your 10-minute guide after {settings.OfficeEnd}.";
            nextLabel = "Evening Review";
            nextMinutes = Math.Max(0, (int)(officeEnd - tod).TotalMinutes);
        }
        else
        {
            session = "CLOSED_EVENING";
            badge = "EVENING REVIEW OPEN";
            headline = "Your 10-Min After-Work Guide is Ready";
            guidance = "Market is closed & calm. Review signals, check triggered alerts, and place GTT/AMO Delivery orders for tomorrow.";
            isEvening = true;
            var tomorrowOpen = now.Date.AddDays(now.DayOfWeek == DayOfWeek.Friday ? 3 : 1).Add(marketOpen);
            nextLabel = "Next Market Open";
            nextMinutes = Math.Max(0, (int)(tomorrowOpen - now.DateTime).TotalMinutes);
        }

        return new MarketStatusResponse
        {
            IstTime = now.ToString("hh:mm tt"),
            IstDate = now.ToString("ddd, dd MMM yyyy"),
            Session = session,
            Badge = badge,
            Headline = headline,
            Guidance = guidance,
            IsMarketOpen = isMarketOpen,
            IsOfficeHours = isOfficeHours,
            IsEveningReviewWindow = isEvening,
            NextMilestoneLabel = nextLabel,
            NextMilestoneMinutes = nextMinutes
        };
    }
}
