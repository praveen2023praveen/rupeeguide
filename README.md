# RupeeGuide — Personal Stock Guide Mobile App (India)

A mobile-first installable Progressive Web App (PWA) built for **Indian stock market investors working 9:00 AM – 7:00 PM**. It removes the need to watch live charts during office hours by giving you a calm **10-minute after-7 PM guide**.

## What's Included
- **Home (Personal Guide):** Live IST clock, Office Hours / Evening Review status banner, Top Buy/Accumulate ideas matching your risk profile, and a daily 10-minute checklist.
- **Signals (Smart Scanner):** 16 curated NSE stocks & ETFs (plus add ANY NSE ticker like `TATAPOWER` or `WIPRO`) with real rule-based technical calculations:
  - SMA 20 & SMA 50 trend analysis
  - RSI (14) oversold/value/overbought zones
  - MACD momentum & 60-day Support/Resistance
  - ATR-based **Buy Zone**, **Target Price**, **Stop-Loss**, and **Risk:Reward ratio**
  - Interactive SVG Price Chart with Buy Zone, Target, Stop-Loss, SMA-20, and SMA-50 overlays
  - **Position Size Calculator** (₹ budget → exact share qty, max risk, potential reward)
  - **Broker-specific GTT / AMO order steps** (Zerodha, Groww, Dhan, Angel One) with 1-tap copy
- **Alerts (Price Guard):** Create Buy-Below / Target-Above alerts, check alerts in one tap, and enable browser notifications.
- **Planner (SIP + Holdings):** Interactive Monthly SIP wealth calculator (with annual step-up & SVG compound growth chart), Risk-based Core/Satellite mix, and Holdings / GTT P&L tracker.
- **Guide (Settings & Safety):** Customize Name, Monthly Budget (₹), Office Hours, Risk Profile, Broker, and follow the India Safety Checklist.

## Live Data vs Offline Demo
- When internet access is available, the backend fetches daily NSE price history from Yahoo Finance (`*.NS`).
- If offline or blocked, it automatically falls back to realistic deterministic sample data and displays a clear **`DEMO DATA`** badge so every screen still works smoothly.

## How to Run Locally (Windows)
1. Open a terminal inside this folder:
   ```powershell
   dotnet run --urls "http://localhost:5180"
   ```
2. Open **`http://localhost:5180`** in Chrome or Edge.

## How to Use & Install on Your Phone (Same Wi-Fi)
1. Run on all network interfaces:
   ```powershell
   dotnet run --urls "http://0.0.0.0:5180"
   ```
2. Find your PC's Wi-Fi IPv4 address using `ipconfig` (e.g., `192.168.1.25`).
3. On your phone browser, open `http://192.168.1.25:5180`.
   - **Android Chrome:** Menu (⋮) → **Install app / Add to Home screen**
   - **iPhone Safari:** Share icon → **Add to Home Screen**

*(Note: For full HTTPS push notifications outside your home Wi-Fi, host the app on a free/low-cost cloud service like Azure App Service, Render, or Fly.io with HTTPS.)*

## Disclaimer
RupeeGuide is an **educational & personal workflow tool**, not a SEBI-registered investment advisory service. Always verify paid advisory apps on [sebi.gov.in](https://www.sebi.gov.in), keep Intraday/F&O disabled if you work full-time, and use stop-losses.
