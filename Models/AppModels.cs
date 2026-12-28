namespace RupeeGuide.Models;

public sealed class PriceBar
{
    public string Date { get; set; } = "";
    public double Open { get; set; }
    public double High { get; set; }
    public double Low { get; set; }
    public double Close { get; set; }
    public long Volume { get; set; }
}

public sealed class StockCatalogItem
{
    public string Symbol { get; set; } = "";
    public string Ticker { get; set; } = "";
    public string Name { get; set; } = "";
    public string Sector { get; set; } = "";
    public string AssetType { get; set; } = "Stock"; // Stock | ETF
    public string RiskTag { get; set; } = "Medium";  // Low | Medium | High
    public double DemoBasePrice { get; set; }
    public double DemoDrift { get; set; }
    public double DemoVolatility { get; set; }
    public int DemoSeed { get; set; }
}

public sealed class StockSummary
{
    public string Symbol { get; set; } = "";
    public string Ticker { get; set; } = "";
    public string Name { get; set; } = "";
    public string Sector { get; set; } = "";
    public string AssetType { get; set; } = "Stock";
    public string RiskTag { get; set; } = "Medium";
    public double Price { get; set; }
    public double PreviousClose { get; set; }
    public double Change { get; set; }
    public double ChangePercent { get; set; }
    public double HighDay { get; set; }
    public double LowDay { get; set; }
    public double WeekHigh { get; set; }
    public double WeekLow { get; set; }
    public double WeekStartPrice { get; set; }
    public double WeekChange { get; set; }
    public double WeekChangePercent { get; set; }
    public double MonthHigh { get; set; }
    public double MonthLow { get; set; }
    public double MonthStartPrice { get; set; }
    public double MonthChange { get; set; }
    public double MonthChangePercent { get; set; }
    public double Sma20 { get; set; }
    public double Sma50 { get; set; }
    public double Rsi14 { get; set; }
    public double Macd { get; set; }
    public double MacdSignal { get; set; }
    public double Atr14 { get; set; }
    public double Support { get; set; }
    public double Resistance { get; set; }
    public double BuyLow { get; set; }
    public double BuyHigh { get; set; }
    public double TargetPrice { get; set; }
    public double StopLoss { get; set; }
    public double RiskReward { get; set; }
    public double UpsidePercent { get; set; }
    public double DownsidePercent { get; set; }
    public int EstimatedDaysMin { get; set; }
    public int EstimatedDaysMax { get; set; }
    public string HoldWindow { get; set; } = "";
    public string SellTimingTitle { get; set; } = "";
    public string SellTimingAdvice { get; set; } = "";
    public string MarketExitWindow { get; set; } = "GTT Sell • 9:15 AM – 3:30 PM IST";
    public int Score { get; set; }
    public string Signal { get; set; } = "HOLD / WAIT";
    public string SignalKey { get; set; } = "hold"; // strong_buy | accumulate | hold | trim | avoid
    public string Trend { get; set; } = "Sideways";
    public List<string> Reasons { get; set; } = [];
    public List<double> Sparkline { get; set; } = [];
    public string Source { get; set; } = "demo"; // live | demo
    public DateTimeOffset UpdatedAtIst { get; set; }
    public bool InWatchlist { get; set; }
}

public sealed class StockDetailResponse
{
    public StockSummary Summary { get; set; } = new();
    public List<PriceBar> Bars { get; set; } = [];
    public List<double?> Sma20Series { get; set; } = [];
    public List<double?> Sma50Series { get; set; } = [];
    public string OfficeGuideTitle { get; set; } = "";
    public List<string> BrokerSteps { get; set; } = [];
    public string CopyOrderText { get; set; } = "";
}

public sealed class MarketStatusResponse
{
    public string IstTime { get; set; } = "";
    public string IstDate { get; set; } = "";
    public string Session { get; set; } = "";       // PRE_MARKET | OPEN | CLOSED_EVENING | WEEKEND
    public string Badge { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Guidance { get; set; } = "";
    public bool IsMarketOpen { get; set; }
    public bool IsOfficeHours { get; set; }
    public bool IsEveningReviewWindow { get; set; }
    public string NextMilestoneLabel { get; set; } = "";
    public int NextMilestoneMinutes { get; set; }
}

public sealed class UserSettings
{
    public string Name { get; set; } = "Investor";
    public double MonthlyBudget { get; set; } = 10000;
    public string OfficeStart { get; set; } = "09:00";
    public string OfficeEnd { get; set; } = "19:00";
    public string RiskProfile { get; set; } = "Medium"; // Low | Medium | High
    public string PreferredBroker { get; set; } = "Zerodha"; // Zerodha | Groww | Dhan | Angel One
    public bool SafeModeOnly { get; set; } = true;
}

public sealed class PriceAlert
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Symbol { get; set; } = "";
    public string Ticker { get; set; } = "";
    public string Name { get; set; } = "";
    public string Condition { get; set; } = "below"; // below | above
    public double TargetPrice { get; set; }
    public string Note { get; set; } = "";
    public bool IsTriggered { get; set; }
    public double? TriggeredPrice { get; set; }
    public string? TriggeredAtIst { get; set; }
    public string CreatedAtIst { get; set; } = "";
}

public sealed class HoldingItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Symbol { get; set; } = "";
    public string Ticker { get; set; } = "";
    public string Name { get; set; } = "";
    public double Quantity { get; set; }
    public double AvgBuyPrice { get; set; }
    public double? TargetPrice { get; set; }
    public double? StopLoss { get; set; }
    public bool GttPlaced { get; set; }
    public string Note { get; set; } = "";
    public string AddedAtIst { get; set; } = "";
}

public sealed class ChecklistState
{
    public string DateKey { get; set; } = "";
    public Dictionary<string, bool> Completed { get; set; } = new();
}

public sealed class AppDataStore
{
    public UserSettings Settings { get; set; } = new();
    public List<string> Watchlist { get; set; } = ["NIFTYBEES.NS", "HDFCBANK.NS", "TCS.NS", "RELIANCE.NS", "GOLDBEES.NS"];
    public List<PriceAlert> Alerts { get; set; } = [];
    public List<HoldingItem> Holdings { get; set; } = [];
    public ChecklistState Checklist { get; set; } = new();
    public List<string> CustomSymbols { get; set; } = [];
}

public sealed class CreateWatchlistRequest
{
    public string Symbol { get; set; } = "";
}

public sealed class CreateAlertRequest
{
    public string Symbol { get; set; } = "";
    public string Condition { get; set; } = "below";
    public double TargetPrice { get; set; }
    public string Note { get; set; } = "";
}

public sealed class CreateHoldingRequest
{
    public string Symbol { get; set; } = "";
    public double Quantity { get; set; }
    public double AvgBuyPrice { get; set; }
    public double? TargetPrice { get; set; }
    public double? StopLoss { get; set; }
    public bool GttPlaced { get; set; }
    public string Note { get; set; } = "";
}

public sealed class UpdateChecklistRequest
{
    public string ItemId { get; set; } = "";
    public bool Done { get; set; }
}

public sealed class BudgetPickItem
{
    public StockSummary Summary { get; set; } = new();
    public int Quantity { get; set; }
    public double Cost { get; set; }
    public double RemainingCash { get; set; }
    public double ExpectedProfitRs { get; set; }
    public double MaxLossRs { get; set; }
    public double RankScore { get; set; }
    public string RankReason { get; set; } = "";
    public string? ChargeWarning { get; set; }
}

public sealed class BudgetFilterResponse
{
    public double Budget { get; set; }
    public string Source { get; set; } = "demo";
    public string UpdatedAtIst { get; set; } = "";
    public double MinPriceAvailable { get; set; }
    public BudgetPickItem? BestPick { get; set; }
    public List<BudgetPickItem> Picks { get; set; } = [];
    public List<StockSummary> NearestAbove { get; set; } = [];
}
