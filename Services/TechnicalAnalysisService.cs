using RupeeGuide.Models;

namespace RupeeGuide.Services;

public static class TechnicalAnalysisService
{
    public static (StockSummary Summary, List<double?> Sma20Series, List<double?> Sma50Series) Analyze(
        StockCatalogItem item,
        List<PriceBar> bars,
        string source,
        bool inWatchlist)
    {
        if (bars.Count < 2)
        {
            return (new StockSummary
            {
                Symbol = item.Symbol,
                Ticker = item.Ticker,
                Name = item.Name,
                Sector = item.Sector,
                AssetType = item.AssetType,
                RiskTag = item.RiskTag,
                Source = source,
                InWatchlist = inWatchlist,
                UpdatedAtIst = StorageService.NowIst()
            }, [], []);
        }

        var closes = bars.Select(b => b.Close).ToList();
        var latest = bars[^1];
        var prev = bars[^2];
        var price = Math.Round(latest.Close, 2);
        var prevClose = Math.Round(prev.Close, 2);
        var change = Math.Round(price - prevClose, 2);
        var changePct = prevClose > 0 ? Math.Round(change / prevClose * 100.0, 2) : 0;

        // Calculate real 1-Week (last 7 calendar days) and 1-Month (last 30 calendar days) High/Low/Change
        var latestDate = DateTime.TryParse(latest.Date, out var parsedLatest) ? parsedLatest.Date : DateTime.UtcNow.Date;
        var weekStats = ComputePeriodStats(bars, latestDate.AddDays(-7), 5, price);
        var monthStats = ComputePeriodStats(bars, latestDate.AddDays(-30), 22, price);

        var sma20Series = ComputeSma(closes, 20);
        var sma50Series = ComputeSma(closes, 50);
        var sma20 = sma20Series[^1] ?? price;
        var sma50 = sma50Series[^1] ?? sma20;
        var rsi14 = ComputeRsi(closes, 14);
        var (macd, macdSignal) = ComputeMacd(closes);
        var atr14 = ComputeAtr(bars, 14);

        var lookback = Math.Min(60, bars.Count);
        var recentBars = bars.Skip(bars.Count - lookback).ToList();
        var support = Math.Round(recentBars.Min(b => b.Low), 2);
        var resistance = Math.Round(recentBars.Max(b => b.High), 2);

        // Compute deterministic technical score (-100 to +100)
        int score = 0;
        var reasons = new List<string>();

        if (price > sma20 && sma20 > sma50)
        {
            score += 25;
            reasons.Add($"Uptrend intact: Price (₹{price:0.##}) is above SMA-20 (₹{sma20:0.##}) and SMA-50 (₹{sma50:0.##}).");
        }
        else if (price > sma50 && price <= sma20)
        {
            score += 18;
            reasons.Add($"Healthy pullback: Price dipped near SMA-20 (₹{sma20:0.##}) while staying above SMA-50 (₹{sma50:0.##}).");
        }
        else if (price < sma20 && sma20 < sma50)
        {
            score -= 22;
            reasons.Add($"Downtrend caution: Price is below both SMA-20 (₹{sma20:0.##}) and SMA-50 (₹{sma50:0.##}).");
        }
        else
        {
            score += 5;
            reasons.Add($"Sideways trend: Price is trading between SMA-20 (₹{sma20:0.##}) and SMA-50 (₹{sma50:0.##}).");
        }

        if (rsi14 <= 32)
        {
            score += 32;
            reasons.Add($"RSI(14) is {rsi14:0.0} (Oversold zone) — selling pressure may be cooling off.");
        }
        else if (rsi14 <= 45)
        {
            score += 18;
            reasons.Add($"RSI(14) is {rsi14:0.0} (Value zone) — comfortable entry momentum without overpaying.");
        }
        else if (rsi14 <= 62)
        {
            score += 5;
            reasons.Add($"RSI(14) is {rsi14:0.0} (Neutral) — balanced buyers and sellers.");
        }
        else if (rsi14 <= 72)
        {
            score -= 18;
            reasons.Add($"RSI(14) is {rsi14:0.0} (Getting stretched) — avoid chasing green candles.");
        }
        else
        {
            score -= 38;
            reasons.Add($"RSI(14) is {rsi14:0.0} (Overbought) — higher risk of short-term pullback.");
        }

        if (macd > macdSignal)
        {
            score += 12;
            reasons.Add("MACD momentum is positive (MACD above signal line).");
        }
        else
        {
            score -= 10;
            reasons.Add("MACD momentum is cooling (MACD below signal line) — use GTT buy limit instead of market order.");
        }

        var range = Math.Max(resistance - support, price * 0.02);
        var posInRange = (price - support) / range; // 0 = near support, 1 = near resistance
        if (posInRange <= 0.28)
        {
            score += 20;
            reasons.Add($"Trading near 60-day support (₹{support:0.##}) — favorable risk-reward entry area.");
        }
        else if (posInRange >= 0.85)
        {
            score -= 20;
            reasons.Add($"Trading near 60-day resistance (₹{resistance:0.##}) — watch for breakout or profit booking.");
        }

        if (item.AssetType == "ETF" && score >= -10)
        {
            score += 8;
            reasons.Add("Diversified ETF — suitable for low-stress automated SIPs for busy 9–7 professionals.");
        }

        score = Math.Clamp(score, -100, 100);

        var (signal, signalKey) = score switch
        {
            >= 42 => ("STRONG BUY ZONE", "strong_buy"),
            >= 15 => ("ACCUMULATE", "accumulate"),
            > -15 => ("HOLD / WAIT", "hold"),
            > -42 => ("WATCH / TRIM", "trim"),
            _ => ("AVOID / OVERBOUGHT", "avoid")
        };

        var trend = (price > sma20 && sma20 >= sma50) ? "Uptrend"
            : (price < sma20 && sma20 <= sma50) ? "Downtrend"
            : "Sideways";

        // Practical ATR-based Buy Zone / Stop-Loss / Target for swing or staggered entry
        var effectiveAtr = atr14 > 0 ? atr14 : price * 0.02;
        var buyHigh = signalKey is "strong_buy" or "accumulate"
            ? Math.Round(price, 2)
            : Math.Round(Math.Max(support, Math.Min(sma20, price - 0.6 * effectiveAtr)), 2);
        var buyLow = Math.Round(Math.Max(support * 0.985, buyHigh - 1.1 * effectiveAtr), 2);
        if (buyLow >= buyHigh) buyLow = Math.Round(buyHigh * 0.975, 2);

        var midEntry = (buyLow + buyHigh) / 2.0;
        var stopLoss = Math.Round(Math.Max(1, midEntry - (item.AssetType == "ETF" ? 3.2 : 2.2) * effectiveAtr), 2);
        var risk = Math.Max(midEntry - stopLoss, midEntry * 0.02);
        var targetPrice = Math.Round(midEntry + Math.Max(risk * 2.1, resistance > midEntry * 1.03 ? (resistance - midEntry) : risk * 2.2), 2);
        var reward = Math.Max(0, targetPrice - midEntry);
        var riskReward = risk > 0 ? Math.Round(reward / risk, 2) : 2.0;

        // Calculate realistic exit timing / holding window based on daily ATR volatility and signal
        var upsidePct = price > 0 ? Math.Round(Math.Max(0, (targetPrice - price) / price * 100.0), 1) : 0;
        var downsidePct = price > 0 ? Math.Round(Math.Max(0, (price - stopLoss) / price * 100.0), 1) : 0;
        var distToTarget = Math.Max(0, targetPrice - price);
        var estDaysMin = Math.Clamp((int)Math.Ceiling(distToTarget / Math.Max(0.15, effectiveAtr * 0.65)), item.AssetType == "ETF" ? 10 : 4, 90);
        var estDaysMax = Math.Clamp((int)Math.Ceiling(distToTarget / Math.Max(0.15, effectiveAtr * 0.30)), estDaysMin + (item.AssetType == "ETF" ? 10 : 5), 180);

        var (holdWindow, sellTimingTitle, sellTimingAdvice) = BuildSellTiming(
            item.AssetType, signalKey, price, targetPrice, stopLoss, resistance, upsidePct, downsidePct, estDaysMin, estDaysMax);

        var sparkCount = Math.Min(30, closes.Count);
        var sparkline = closes.Skip(closes.Count - sparkCount).Select(c => Math.Round(c, 2)).ToList();

        return (new StockSummary
        {
            Symbol = item.Symbol,
            Ticker = item.Ticker,
            Name = item.Name,
            Sector = item.Sector,
            AssetType = item.AssetType,
            RiskTag = item.RiskTag,
            Price = price,
            PreviousClose = prevClose,
            Change = change,
            ChangePercent = changePct,
            HighDay = Math.Round(latest.High, 2),
            LowDay = Math.Round(latest.Low, 2),
            WeekHigh = weekStats.High,
            WeekLow = weekStats.Low,
            WeekStartPrice = weekStats.RefPrice,
            WeekChange = weekStats.Change,
            WeekChangePercent = weekStats.ChangePercent,
            MonthHigh = monthStats.High,
            MonthLow = monthStats.Low,
            MonthStartPrice = monthStats.RefPrice,
            MonthChange = monthStats.Change,
            MonthChangePercent = monthStats.ChangePercent,
            Sma20 = Math.Round(sma20, 2),
            Sma50 = Math.Round(sma50, 2),
            Rsi14 = Math.Round(rsi14, 1),
            Macd = Math.Round(macd, 2),
            MacdSignal = Math.Round(macdSignal, 2),
            Atr14 = Math.Round(effectiveAtr, 2),
            Support = support,
            Resistance = resistance,
            BuyLow = buyLow,
            BuyHigh = buyHigh,
            TargetPrice = targetPrice,
            StopLoss = stopLoss,
            RiskReward = riskReward,
            UpsidePercent = upsidePct,
            DownsidePercent = downsidePct,
            EstimatedDaysMin = estDaysMin,
            EstimatedDaysMax = estDaysMax,
            HoldWindow = holdWindow,
            SellTimingTitle = sellTimingTitle,
            SellTimingAdvice = sellTimingAdvice,
            MarketExitWindow = "GTT Sell • 9:15 AM – 3:30 PM IST",
            Score = score,
            Signal = signal,
            SignalKey = signalKey,
            Trend = trend,
            Reasons = reasons.Take(4).ToList(),
            Sparkline = sparkline,
            Source = source,
            UpdatedAtIst = StorageService.NowIst(),
            InWatchlist = inWatchlist
        }, sma20Series, sma50Series);
    }

    public static (string Title, List<string> Steps, string CopyText) BuildBrokerGuide(
        StockSummary s,
        string broker)
    {
        var brokerName = string.IsNullOrWhiteSpace(broker) ? "Zerodha" : broker;
        var entryPrice = Math.Round((s.BuyLow + s.BuyHigh) / 2.0, 2);

        var title = $"{brokerName} After-7 PM GTT Order Guide";
        var steps = brokerName switch
        {
            "Groww" => new List<string>
            {
                $"Open Groww after 7:00 PM and search '{s.Ticker}' (NSE).",
                "Tap Buy → select 'Delivery' (never Intraday during office hours).",
                $"Tap the order menu → choose 'GTT Order' and set Trigger Price at ₹{entryPrice:0.##}.",
                "Confirm the order. Once filled, immediately set a Sell GTT or Alert for Target and Stop-Loss."
            },
            "Dhan" => new List<string>
            {
                $"Open Dhan after 7:00 PM and select '{s.Ticker}' on NSE.",
                "Choose 'Forever Order' (Dhan's GTT) → 'Buy' with Delivery / CNC.",
                $"Set Entry Trigger ₹{entryPrice:0.##}. After execution, place a Forever OCO order with Target ₹{s.TargetPrice:0.##} and Stop-Loss ₹{s.StopLoss:0.##}.",
                "You can ignore the app safely during 9:15 AM – 3:30 PM office hours."
            },
            "Angel One" => new List<string>
            {
                $"Open Angel One after 7:00 PM and open '{s.Ticker}' (NSE).",
                "Tap 'Buy' → switch to 'Create GTT' under Delivery.",
                $"Enter Trigger Price ₹{entryPrice:0.##} and confirm (keep quantity within your risk budget).",
                $"After buying, create a Sell GTT/Stop-Loss at ₹{s.StopLoss:0.##} and note target ₹{s.TargetPrice:0.##}."
            },
            _ => new List<string>
            {
                $"Open Zerodha Kite after 7:00 PM and search '{s.Ticker}' (NSE).",
                "Tap 'Create GTT' → select 'Single' → 'Buy' → 'CNC' (Delivery, never MIS).",
                $"Set Trigger Price ₹{entryPrice:0.##} and Limit Price ₹{Math.Round(entryPrice * 1.003, 2):0.##}.",
                $"Once bought, place an 'OCO' Sell GTT with Stop-Loss ₹{s.StopLoss:0.##} and Target ₹{s.TargetPrice:0.##}."
            }
        };

        var copyText =
            $"RupeeGuide Order Plan ({s.Ticker} - NSE)\n" +
            $"Signal: {s.Signal} | Current: ₹{s.Price:0.##}\n" +
            $"Buy Zone: ₹{s.BuyLow:0.##} – ₹{s.BuyHigh:0.##} (GTT Trigger: ₹{entryPrice:0.##})\n" +
            $"Target: ₹{s.TargetPrice:0.##} | Stop-Loss: ₹{s.StopLoss:0.##} | R:R 1:{s.RiskReward:0.##}\n" +
            $"Order Type: Delivery / CNC only (No Intraday)";

        return (title, steps, copyText);
    }

    private static (string HoldWindow, string Title, string Advice) BuildSellTiming(
        string assetType,
        string signalKey,
        double price,
        double targetPrice,
        double stopLoss,
        double resistance,
        double upsidePct,
        double downsidePct,
        int daysMin,
        int daysMax)
    {
        string FormatDuration(int minD, int maxD)
        {
            if (maxD <= 14) return $"{minD}–{maxD} trading days";
            var wMin = Math.Max(1, (int)Math.Round(minD / 5.0));
            var wMax = Math.Max(wMin + 1, (int)Math.Round(maxD / 5.0));
            if (wMax <= 10) return $"~{wMin}–{wMax} weeks";
            var mMin = Math.Max(1, (int)Math.Round(wMin / 4.0));
            var mMax = Math.Max(mMin + 1, (int)Math.Round(wMax / 4.0));
            return $"~{mMin}–{mMax} months";
        }

        var durationLabel = FormatDuration(daysMin, daysMax);

        if (signalKey is "avoid" or "trim")
        {
            return (
                "Consider Profit Booking",
                $"Stretched near ₹{resistance:0.##} — avoid chasing",
                $"Price looks overbought or close to resistance (₹{resistance:0.##}). If you already hold it, consider booking partial profit or placing a tight trailing Stop-Loss at ₹{stopLoss:0.##}. Place GTT after 7 PM so it executes calmly between 9:15 AM – 3:30 PM IST."
            );
        }

        if (targetPrice <= price * 1.008)
        {
            return (
                "Target Zone Reached",
                $"Near target ₹{targetPrice:0.##} — book or trail SL",
                $"The price is already close to its target level (₹{targetPrice:0.##}). Existing holders can book profit or trail Stop-Loss higher to protect gains."
            );
        }

        if (signalKey is "hold")
        {
            return (
                $"{durationLabel} (after entry)",
                $"Wait for dip, then sell at ₹{targetPrice:0.##}",
                $"Not the best moment to rush in at ₹{price:0.##}. Once you enter near the buy zone, aim to sell at ₹{targetPrice:0.##} (+{upsidePct:0.0}%) or protect downside with Stop-Loss at ₹{stopLoss:0.##} (-{downsidePct:0.0}%)."
            );
        }

        var style = assetType == "ETF" ? "low-stress positional/SIP hold" : "swing hold";
        return (
            durationLabel,
            $"Sell at ₹{targetPrice:0.##} (+{upsidePct:0.0}%) or SL ₹{stopLoss:0.##}",
            $"Estimated {style} window: {durationLabel} (based on recent daily volatility, not a guaranteed date). Set an OCO GTT Sell order after 7 PM — auto-sell at Target ₹{targetPrice:0.##} or cut risk at Stop-Loss ₹{stopLoss:0.##} (-{downsidePct:0.0}%) during NSE hours (9:15 AM – 3:30 PM IST)."
        );
    }

    private static List<double?> ComputeSma(List<double> values, int period)
    {
        var result = new List<double?>(values.Count);
        double sum = 0;
        for (int i = 0; i < values.Count; i++)
        {
            sum += values[i];
            if (i >= period) sum -= values[i - period];
            result.Add(i >= period - 1 ? Math.Round(sum / period, 2) : null);
        }
        return result;
    }

    private static List<double> ComputeEma(List<double> values, int period)
    {
        var ema = new List<double>(values.Count);
        if (values.Count == 0) return ema;
        double k = 2.0 / (period + 1);
        double prev = values[0];
        ema.Add(prev);
        for (int i = 1; i < values.Count; i++)
        {
            prev = values[i] * k + prev * (1 - k);
            ema.Add(prev);
        }
        return ema;
    }

    private static (double Macd, double Signal) ComputeMacd(List<double> closes)
    {
        if (closes.Count < 26) return (0, 0);
        var ema12 = ComputeEma(closes, 12);
        var ema26 = ComputeEma(closes, 26);
        var macdLine = new List<double>(closes.Count);
        for (int i = 0; i < closes.Count; i++) macdLine.Add(ema12[i] - ema26[i]);
        var signalLine = ComputeEma(macdLine, 9);
        return (macdLine[^1], signalLine[^1]);
    }

    private static double ComputeRsi(List<double> closes, int period)
    {
        if (closes.Count <= period) return 50;
        double avgGain = 0, avgLoss = 0;
        for (int i = 1; i <= period; i++)
        {
            var diff = closes[i] - closes[i - 1];
            if (diff >= 0) avgGain += diff;
            else avgLoss += -diff;
        }
        avgGain /= period;
        avgLoss /= period;

        for (int i = period + 1; i < closes.Count; i++)
        {
            var diff = closes[i] - closes[i - 1];
            var gain = diff >= 0 ? diff : 0;
            var loss = diff < 0 ? -diff : 0;
            avgGain = ((avgGain * (period - 1)) + gain) / period;
            avgLoss = ((avgLoss * (period - 1)) + loss) / period;
        }

        if (avgLoss <= 0.00001) return 100;
        var rs = avgGain / avgLoss;
        return 100.0 - (100.0 / (1.0 + rs));
    }

    private static double ComputeAtr(List<PriceBar> bars, int period)
    {
        if (bars.Count <= 1) return 0;
        var trs = new List<double>();
        for (int i = 1; i < bars.Count; i++)
        {
            var h = bars[i].High;
            var l = bars[i].Low;
            var pc = bars[i - 1].Close;
            var tr = Math.Max(h - l, Math.Max(Math.Abs(h - pc), Math.Abs(l - pc)));
            trs.Add(tr);
        }
        var take = Math.Min(period, trs.Count);
        return trs.Skip(trs.Count - take).Average();
    }

    private static (double High, double Low, double RefPrice, double Change, double ChangePercent) ComputePeriodStats(
        List<PriceBar> bars,
        DateTime cutoffDate,
        int fallbackCount,
        double currentPrice)
    {
        int startIdx = bars.FindIndex(b => DateTime.TryParse(b.Date, out var d) && d.Date >= cutoffDate);
        if (startIdx < 0 || bars.Count - startIdx < 2)
        {
            startIdx = Math.Max(0, bars.Count - fallbackCount);
        }

        var window = bars.Skip(startIdx).ToList();
        var high = Math.Round(window.Max(b => b.High), 2);
        var low = Math.Round(window.Min(b => b.Low), 2);
        var refPrice = startIdx > 0 ? Math.Round(bars[startIdx - 1].Close, 2) : Math.Round(window[0].Open, 2);
        var change = Math.Round(currentPrice - refPrice, 2);
        var pct = refPrice > 0 ? Math.Round(change / refPrice * 100.0, 2) : 0;
        return (high, low, refPrice, change, pct);
    }
}
