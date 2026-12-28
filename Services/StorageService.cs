using System.Text.Json;
using RupeeGuide.Models;

namespace RupeeGuide.Services;

public sealed class StorageService
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public StorageService(IWebHostEnvironment env)
    {
        var dataDir = Path.Combine(env.ContentRootPath, "data");
        Directory.CreateDirectory(dataDir);
        _filePath = Path.Combine(dataDir, "app-data.json");
    }

    public static string NormalizeSymbol(string raw)
    {
        var sym = (raw ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(sym)) return "";
        if (!sym.Contains('.')) sym += ".NS";
        return sym;
    }

    public static DateTimeOffset NowIst()
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
        }
        catch
        {
            return DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5));
        }
    }

    public async Task<AppDataStore> LoadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (!File.Exists(_filePath))
            {
                var seeded = CreateDefaultData();
                await SaveInternalAsync(seeded);
                return seeded;
            }

            var json = await File.ReadAllTextAsync(_filePath);
            var data = JsonSerializer.Deserialize<AppDataStore>(json, JsonOptions);
            if (data is null)
            {
                data = CreateDefaultData();
                await SaveInternalAsync(data);
            }
            EnsureChecklistDate(data);
            return data;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<T> UpdateAsync<T>(Func<AppDataStore, T> mutator)
    {
        await _lock.WaitAsync();
        try
        {
            AppDataStore data;
            if (File.Exists(_filePath))
            {
                var json = await File.ReadAllTextAsync(_filePath);
                data = JsonSerializer.Deserialize<AppDataStore>(json, JsonOptions) ?? CreateDefaultData();
            }
            else
            {
                data = CreateDefaultData();
            }

            EnsureChecklistDate(data);
            var result = mutator(data);
            await SaveInternalAsync(data);
            return result;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SaveInternalAsync(AppDataStore data)
    {
        var tempPath = _filePath + ".tmp";
        var json = JsonSerializer.Serialize(data, JsonOptions);
        await File.WriteAllTextAsync(tempPath, json);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    private static void EnsureChecklistDate(AppDataStore data)
    {
        var today = NowIst().ToString("yyyy-MM-dd");
        if (data.Checklist.DateKey != today)
        {
            data.Checklist = new ChecklistState
            {
                DateKey = today,
                Completed = new Dictionary<string, bool>()
            };
        }
    }

    private static AppDataStore CreateDefaultData()
    {
        var today = NowIst().ToString("yyyy-MM-dd");
        return new AppDataStore
        {
            Settings = new UserSettings(),
            Watchlist = ["NIFTYBEES.NS", "GOLDBEES.NS", "HDFCBANK.NS", "TCS.NS", "RELIANCE.NS"],
            Alerts =
            [
                new PriceAlert
                {
                    Id = "seed1",
                    Symbol = "NIFTYBEES.NS",
                    Ticker = "NIFTYBEES",
                    Name = "Nippon India Nifty 50 BeES",
                    Condition = "below",
                    TargetPrice = 255,
                    Note = "Monthly SIP dip buy zone",
                    CreatedAtIst = NowIst().ToString("dd MMM, hh:mm tt")
                },
                new PriceAlert
                {
                    Id = "seed2",
                    Symbol = "HDFCBANK.NS",
                    Ticker = "HDFCBANK",
                    Name = "HDFC Bank Ltd",
                    Condition = "below",
                    TargetPrice = 1660,
                    Note = "Check support & place GTT order after 7 PM",
                    CreatedAtIst = NowIst().ToString("dd MMM, hh:mm tt")
                }
            ],
            Holdings =
            [
                new HoldingItem
                {
                    Id = "hold1",
                    Symbol = "NIFTYBEES.NS",
                    Ticker = "NIFTYBEES",
                    Name = "Nippon India Nifty 50 BeES",
                    Quantity = 20,
                    AvgBuyPrice = 252.50,
                    TargetPrice = 295,
                    StopLoss = 230,
                    GttPlaced = true,
                    Note = "Core long-term SIP ETF (sample)",
                    AddedAtIst = today
                }
            ],
            Checklist = new ChecklistState { DateKey = today }
        };
    }
}
