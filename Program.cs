using RupeeGuide.Models;
using RupeeGuide.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<StorageService>();
builder.Services.AddHttpClient<MarketDataService>();

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

// Market Status (IST + Office Hours awareness)
app.MapGet("/api/market/status", async (StorageService storage) =>
{
    var data = await storage.LoadAsync();
    return Results.Ok(MarketDataService.BuildMarketStatus(data.Settings));
});

// List all catalog + custom stocks with real technical analysis
app.MapGet("/api/stocks", async (StorageService storage, MarketDataService market, bool? refresh) =>
{
    var data = await storage.LoadAsync();
    var allSymbols = MarketDataService.Catalog.Select(c => c.Symbol)
        .Concat(data.CustomSymbols)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    var watchSet = new HashSet<string>(data.Watchlist, StringComparer.OrdinalIgnoreCase);

    var tasks = allSymbols.Select(async sym =>
    {
        var item = MarketDataService.ResolveItem(sym);
        var (bars, src) = await market.GetHistoryAsync(item, refresh == true);
        var (summary, _, _) = TechnicalAnalysisService.Analyze(item, bars, src, watchSet.Contains(item.Symbol));
        return summary;
    });

    var summaries = (await Task.WhenAll(tasks))
        .OrderByDescending(s => s.Score)
        .ToList();

    var overallSource = summaries.Any(s => s.Source == "live") ? "live" : "demo";
    return Results.Ok(new
    {
        source = overallSource,
        updatedAtIst = StorageService.NowIst().ToString("dd MMM, hh:mm tt"),
        stocks = summaries
    });
});

// Cash Budget Filter — find best stock(s) within ₹ budget with exact qty & sell timing
app.MapGet("/api/stocks/budget", async (double amount, bool? buyOnly, StorageService storage, MarketDataService market, bool? refresh) =>
{
    var budget = Math.Clamp(amount, 1, 10_000_000);
    var data = await storage.LoadAsync();
    var allSymbols = MarketDataService.Catalog.Select(c => c.Symbol)
        .Concat(data.CustomSymbols)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    var watchSet = new HashSet<string>(data.Watchlist, StringComparer.OrdinalIgnoreCase);

    var tasks = allSymbols.Select(async sym =>
    {
        var item = MarketDataService.ResolveItem(sym);
        var (bars, src) = await market.GetHistoryAsync(item, refresh == true);
        var (summary, _, _) = TechnicalAnalysisService.Analyze(item, bars, src, watchSet.Contains(item.Symbol));
        return summary;
    });

    var summaries = (await Task.WhenAll(tasks)).Where(s => s.Price > 0).ToList();
    var overallSource = summaries.Any(s => s.Source == "live") ? "live" : "demo";
    var minPrice = summaries.Count > 0 ? summaries.Min(s => s.Price) : 0;

    static int SignalPriority(string key) => key switch
    {
        "strong_buy" => 5,
        "accumulate" => 4,
        "hold" => 3,
        "trim" => 2,
        "avoid" => 1,
        _ => 0
    };

    var affordable = summaries
        .Where(s => s.Price <= budget)
        .Where(s => buyOnly != true || s.SignalKey is "strong_buy" or "accumulate")
        .Select(s =>
        {
            var qty = (int)Math.Floor(budget / s.Price);
            var cost = Math.Round(qty * s.Price, 2);
            var remaining = Math.Round(Math.Max(0, budget - cost), 2);
            var expProfit = Math.Round(qty * Math.Max(0, s.TargetPrice - s.Price), 2);
            var maxLoss = Math.Round(qty * Math.Max(0, s.Price - s.StopLoss), 2);
            var rankScore = SignalPriority(s.SignalKey) * 100.0 + s.Score * 1.4 + s.RiskReward * 8.0 + (s.AssetType == "ETF" ? 6.0 : 0.0);

            var reason = s.SignalKey switch
            {
                "strong_buy" => $"Top Buy Zone pick (Score {s.Score:+0;-0;0}, R:R 1:{s.RiskReward:0.##})",
                "accumulate" => $"Strongest Accumulate setup under ₹{budget:0.##} (R:R 1:{s.RiskReward:0.##})",
                "hold" => $"Best risk-adjusted option under ₹{budget:0.##} — consider buying dips near ₹{s.BuyLow:0.##}",
                _ => $"Most stable under ₹{budget:0.##}, though currently stretched — wait for pullback"
            };

            string? chargeWarning = cost < 500
                ? $"Heads-up: Selling delivery shares in India typically costs ~₹13–₹16 DP fee + GST per stock, which can reduce small profits on a ₹{cost:0.##} order. Best for learning or holding longer-term."
                : null;

            return new BudgetPickItem
            {
                Summary = s,
                Quantity = qty,
                Cost = cost,
                RemainingCash = remaining,
                ExpectedProfitRs = expProfit,
                MaxLossRs = maxLoss,
                RankScore = Math.Round(rankScore, 1),
                RankReason = reason,
                ChargeWarning = chargeWarning
            };
        })
        .OrderByDescending(p => p.RankScore)
        .ToList();

    var nearestAbove = summaries
        .Where(s => s.Price > budget)
        .OrderBy(s => s.Price)
        .Take(3)
        .ToList();

    return Results.Ok(new BudgetFilterResponse
    {
        Budget = budget,
        Source = overallSource,
        UpdatedAtIst = StorageService.NowIst().ToString("dd MMM, hh:mm tt"),
        MinPriceAvailable = minPrice,
        BestPick = affordable.FirstOrDefault(),
        Picks = affordable,
        NearestAbove = nearestAbove
    });
});

// Stock Detail with chart series & broker-specific GTT guide
app.MapGet("/api/stocks/{symbol}", async (string symbol, StorageService storage, MarketDataService market, bool? refresh) =>
{
    var sym = StorageService.NormalizeSymbol(symbol);
    var data = await storage.LoadAsync();
    var item = MarketDataService.ResolveItem(sym);
    var (bars, src) = await market.GetHistoryAsync(item, refresh == true);
    var inWatch = data.Watchlist.Contains(item.Symbol, StringComparer.OrdinalIgnoreCase);
    var (summary, sma20, sma50) = TechnicalAnalysisService.Analyze(item, bars, src, inWatch);
    var (guideTitle, steps, copyText) = TechnicalAnalysisService.BuildBrokerGuide(summary, data.Settings.PreferredBroker);

    return Results.Ok(new StockDetailResponse
    {
        Summary = summary,
        Bars = bars,
        Sma20Series = sma20,
        Sma50Series = sma50,
        OfficeGuideTitle = guideTitle,
        BrokerSteps = steps,
        CopyOrderText = copyText
    });
});

// Watchlist CRUD
app.MapGet("/api/watchlist", async (StorageService storage) =>
{
    var data = await storage.LoadAsync();
    return Results.Ok(data.Watchlist);
});

app.MapPost("/api/watchlist", async (CreateWatchlistRequest req, StorageService storage) =>
{
    var sym = StorageService.NormalizeSymbol(req.Symbol);
    if (string.IsNullOrWhiteSpace(sym)) return Results.BadRequest(new { error = "Valid NSE symbol required." });

    var list = await storage.UpdateAsync(data =>
    {
        if (!data.Watchlist.Contains(sym, StringComparer.OrdinalIgnoreCase))
            data.Watchlist.Add(sym);

        var isCatalog = MarketDataService.Catalog.Any(c => c.Symbol.Equals(sym, StringComparison.OrdinalIgnoreCase));
        if (!isCatalog && !data.CustomSymbols.Contains(sym, StringComparer.OrdinalIgnoreCase))
            data.CustomSymbols.Add(sym);

        return data.Watchlist;
    });

    return Results.Ok(new { symbol = sym, watchlist = list });
});

app.MapDelete("/api/watchlist/{symbol}", async (string symbol, StorageService storage) =>
{
    var sym = StorageService.NormalizeSymbol(symbol);
    var list = await storage.UpdateAsync(data =>
    {
        data.Watchlist.RemoveAll(s => s.Equals(sym, StringComparison.OrdinalIgnoreCase));
        return data.Watchlist;
    });
    return Results.Ok(new { watchlist = list });
});

// Price Alerts CRUD & Live Check
app.MapGet("/api/alerts", async (StorageService storage) =>
{
    var data = await storage.LoadAsync();
    return Results.Ok(data.Alerts);
});

app.MapPost("/api/alerts", async (CreateAlertRequest req, StorageService storage) =>
{
    var sym = StorageService.NormalizeSymbol(req.Symbol);
    if (string.IsNullOrWhiteSpace(sym) || req.TargetPrice <= 0)
        return Results.BadRequest(new { error = "Symbol and positive target price are required." });

    var condition = req.Condition?.ToLowerInvariant() == "above" ? "above" : "below";
    var item = MarketDataService.ResolveItem(sym);

    var alert = new PriceAlert
    {
        Symbol = item.Symbol,
        Ticker = item.Ticker,
        Name = item.Name,
        Condition = condition,
        TargetPrice = Math.Round(req.TargetPrice, 2),
        Note = (req.Note ?? "").Trim(),
        CreatedAtIst = StorageService.NowIst().ToString("dd MMM, hh:mm tt")
    };

    await storage.UpdateAsync(data =>
    {
        data.Alerts.Insert(0, alert);
        var isCatalog = MarketDataService.Catalog.Any(c => c.Symbol.Equals(item.Symbol, StringComparison.OrdinalIgnoreCase));
        if (!isCatalog && !data.CustomSymbols.Contains(item.Symbol, StringComparer.OrdinalIgnoreCase))
            data.CustomSymbols.Add(item.Symbol);
        return true;
    });

    return Results.Ok(alert);
});

app.MapDelete("/api/alerts/{id}", async (string id, StorageService storage) =>
{
    await storage.UpdateAsync(data => data.Alerts.RemoveAll(a => a.Id == id));
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/alerts/check", async (StorageService storage, MarketDataService market) =>
{
    var data = await storage.LoadAsync();
    var symbols = data.Alerts.Where(a => !a.IsTriggered).Select(a => a.Symbol).Distinct().ToList();
    var latestPrices = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

    foreach (var sym in symbols)
    {
        var item = MarketDataService.ResolveItem(sym);
        var (bars, _) = await market.GetHistoryAsync(item);
        if (bars.Count > 0) latestPrices[sym] = bars[^1].Close;
    }

    var newlyTriggered = await storage.UpdateAsync(store =>
    {
        var hit = new List<PriceAlert>();
        var stamp = StorageService.NowIst().ToString("dd MMM, hh:mm tt");
        foreach (var alert in store.Alerts.Where(a => !a.IsTriggered))
        {
            if (!latestPrices.TryGetValue(alert.Symbol, out var price)) continue;
            var matches = (alert.Condition == "below" && price <= alert.TargetPrice)
                || (alert.Condition == "above" && price >= alert.TargetPrice);

            if (matches)
            {
                alert.IsTriggered = true;
                alert.TriggeredPrice = Math.Round(price, 2);
                alert.TriggeredAtIst = stamp;
                hit.Add(alert);
            }
        }
        return hit;
    });

    var updated = await storage.LoadAsync();
    return Results.Ok(new { newlyTriggered, alerts = updated.Alerts });
});

// Holdings / Active GTT Portfolio Tracker
app.MapGet("/api/holdings", async (StorageService storage, MarketDataService market) =>
{
    var data = await storage.LoadAsync();
    var enriched = new List<object>();
    double totalInvested = 0;
    double totalCurrent = 0;

    foreach (var h in data.Holdings)
    {
        var item = MarketDataService.ResolveItem(h.Symbol);
        var (bars, src) = await market.GetHistoryAsync(item);
        var currentPrice = bars.Count > 0 ? Math.Round(bars[^1].Close, 2) : h.AvgBuyPrice;
        var invested = h.Quantity * h.AvgBuyPrice;
        var currentValue = h.Quantity * currentPrice;
        var pnl = currentValue - invested;
        var pnlPct = invested > 0 ? pnl / invested * 100.0 : 0;

        totalInvested += invested;
        totalCurrent += currentValue;

        string status = "ON TRACK";
        if (h.StopLoss.HasValue && currentPrice <= h.StopLoss.Value) status = "STOP-LOSS HIT";
        else if (h.TargetPrice.HasValue && currentPrice >= h.TargetPrice.Value) status = "TARGET HIT";

        enriched.Add(new
        {
            h.Id,
            h.Symbol,
            h.Ticker,
            h.Name,
            h.Quantity,
            h.AvgBuyPrice,
            CurrentPrice = currentPrice,
            Invested = Math.Round(invested, 2),
            CurrentValue = Math.Round(currentValue, 2),
            Pnl = Math.Round(pnl, 2),
            PnlPercent = Math.Round(pnlPct, 2),
            h.TargetPrice,
            h.StopLoss,
            h.GttPlaced,
            h.Note,
            h.AddedAtIst,
            Status = status,
            Source = src
        });
    }

    var totalPnl = totalCurrent - totalInvested;
    var totalPnlPct = totalInvested > 0 ? totalPnl / totalInvested * 100.0 : 0;

    return Results.Ok(new
    {
        totalInvested = Math.Round(totalInvested, 2),
        totalCurrent = Math.Round(totalCurrent, 2),
        totalPnl = Math.Round(totalPnl, 2),
        totalPnlPercent = Math.Round(totalPnlPct, 2),
        items = enriched
    });
});

app.MapPost("/api/holdings", async (CreateHoldingRequest req, StorageService storage) =>
{
    var sym = StorageService.NormalizeSymbol(req.Symbol);
    if (string.IsNullOrWhiteSpace(sym) || req.Quantity <= 0 || req.AvgBuyPrice <= 0)
        return Results.BadRequest(new { error = "Valid symbol, quantity, and buy price are required." });

    var item = MarketDataService.ResolveItem(sym);
    var holding = new HoldingItem
    {
        Symbol = item.Symbol,
        Ticker = item.Ticker,
        Name = item.Name,
        Quantity = Math.Round(req.Quantity, 4),
        AvgBuyPrice = Math.Round(req.AvgBuyPrice, 2),
        TargetPrice = req.TargetPrice.HasValue && req.TargetPrice > 0 ? Math.Round(req.TargetPrice.Value, 2) : null,
        StopLoss = req.StopLoss.HasValue && req.StopLoss > 0 ? Math.Round(req.StopLoss.Value, 2) : null,
        GttPlaced = req.GttPlaced,
        Note = (req.Note ?? "").Trim(),
        AddedAtIst = StorageService.NowIst().ToString("yyyy-MM-dd")
    };

    await storage.UpdateAsync(data =>
    {
        data.Holdings.Insert(0, holding);
        return true;
    });
    return Results.Ok(holding);
});

app.MapDelete("/api/holdings/{id}", async (string id, StorageService storage) =>
{
    await storage.UpdateAsync(data => data.Holdings.RemoveAll(h => h.Id == id));
    return Results.Ok(new { ok = true });
});

// Settings & Daily Evening Checklist
app.MapGet("/api/settings", async (StorageService storage) =>
{
    var data = await storage.LoadAsync();
    return Results.Ok(new { settings = data.Settings, checklist = data.Checklist });
});

app.MapPut("/api/settings", async (UserSettings incoming, StorageService storage) =>
{
    var saved = await storage.UpdateAsync(data =>
    {
        data.Settings.Name = string.IsNullOrWhiteSpace(incoming.Name) ? "Investor" : incoming.Name.Trim();
        data.Settings.MonthlyBudget = Math.Clamp(incoming.MonthlyBudget, 500, 10_000_000);
        data.Settings.OfficeStart = string.IsNullOrWhiteSpace(incoming.OfficeStart) ? "09:00" : incoming.OfficeStart;
        data.Settings.OfficeEnd = string.IsNullOrWhiteSpace(incoming.OfficeEnd) ? "19:00" : incoming.OfficeEnd;
        data.Settings.RiskProfile = incoming.RiskProfile is "Low" or "Medium" or "High" ? incoming.RiskProfile : "Medium";
        data.Settings.PreferredBroker = incoming.PreferredBroker is "Zerodha" or "Groww" or "Dhan" or "Angel One"
            ? incoming.PreferredBroker : "Zerodha";
        data.Settings.SafeModeOnly = incoming.SafeModeOnly;
        return data.Settings;
    });
    return Results.Ok(saved);
});

app.MapPost("/api/checklist", async (UpdateChecklistRequest req, StorageService storage) =>
{
    if (string.IsNullOrWhiteSpace(req.ItemId)) return Results.BadRequest();
    var state = await storage.UpdateAsync(data =>
    {
        data.Checklist.Completed[req.ItemId] = req.Done;
        return data.Checklist;
    });
    return Results.Ok(state);
});

// SPA fallback
app.MapFallbackToFile("index.html");

app.Run();
