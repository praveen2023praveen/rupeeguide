import { renderSparkline, renderDetailChart, renderSipChart } from './charts.js?v=6';

const state = {
  tab: 'home',
  market: null,
  stocks: [],
  dataSource: 'demo',
  settings: null,
  alerts: [],
  holdings: { totalInvested: 0, totalCurrent: 0, totalPnl: 0, totalPnlPercent: 0, items: [] },
  filter: 'all',
  search: '',
  stockView: 'cards', // 'cards' | 'table'
  chartRange: '1m',   // '1w' | '1m' | '3m'
  activeDetail: null,
  cashAmount: 100,
  cashInputText: '100',
  budgetResult: null,
  budgetLoading: false,
  showAllUnderBudget: false,
  sip: { monthly: 5000, stepUp: 10, rate: 12, years: 10 },
  deferredInstallPrompt: null
};

const SIGNAL_TEXT = {
  strong_buy: 'Good to Buy Now',
  accumulate: 'Okay to Buy Slowly',
  hold: 'Wait — Not Right Time',
  trim: 'Too Expensive — Wait',
  avoid: 'Skip for Now'
};

const fmtINR = (n, d = 0) =>
  '₹' + Number(n || 0).toLocaleString('en-IN', { minimumFractionDigits: d, maximumFractionDigits: d });

const fmtPrice = (n) => {
  const num = Number(n || 0);
  return '₹' + num.toLocaleString('en-IN', { minimumFractionDigits: num < 200 ? 2 : 0, maximumFractionDigits: 2 });
};

const fmtSmart = (n) => {
  const num = Number(n || 0);
  return fmtINR(num, Math.abs(num) > 0 && Math.abs(num) < 200 ? 2 : 0);
};

const labelFor = (key) => SIGNAL_TEXT[key] || 'Wait';
const typeWord = (t) => (t === 'ETF' ? 'Safe Basket Fund' : 'Company Share');
const riskWord = (r) => (r === 'Low' ? 'Low Risk' : r === 'High' ? 'High Risk' : 'Medium Risk');

const esc = (str) => String(str ?? '').replace(/[&<>"']/g, (c) => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
}[c]));

function toast(msg) {
  const el = document.getElementById('toast');
  el.textContent = msg;
  el.classList.remove('hidden');
  clearTimeout(window.__toastTimer);
  window.__toastTimer = setTimeout(() => el.classList.add('hidden'), 2800);
}

async function api(path, options = {}) {
  const res = await fetch(path, {
    headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
    ...options
  });
  if (!res.ok) {
    let errText = `Could not finish (${res.status})`;
    try {
      const body = await res.json();
      if (body.error) errText = body.error;
    } catch {}
    throw new Error(errText);
  }
  return res.json();
}

async function loadAll(forceRefresh = false) {
  const refreshBtn = document.getElementById('refreshBtn');
  refreshBtn.classList.add('spinning');
  try {
    const [market, stockPayload, settingsPayload, alerts, holdings] = await Promise.all([
      api('/api/market/status'),
      api(`/api/stocks${forceRefresh ? '?refresh=true' : ''}`),
      api('/api/settings'),
      api('/api/alerts'),
      api('/api/holdings')
    ]);
    state.market = market;
    state.stocks = stockPayload.stocks || [];
    state.dataSource = stockPayload.source || 'demo';
    const isFirst = !state.settings;
    state.settings = settingsPayload.settings;
    state.alerts = alerts || [];
    state.holdings = holdings;
    if (isFirst) state.sip.monthly = Math.min(state.settings.monthlyBudget || 5000, 10000);

    // Preload the instant ₹100 answer on Home so the user immediately sees the full 1-2-3 flow!
    await fetchBudget(state.cashAmount, false);
    updateChrome();
    render();
    if (forceRefresh) {
      toast(state.dataSource === 'live' ? 'Updated with latest NSE prices!' : 'No internet: showing sample prices.');
    }
  } catch (err) {
    toast(err.message || 'Could not reach server');
    document.getElementById('mainContent').innerHTML = `
      <div class="empty-state">
        Could not connect right now.<br><br>
        <button class="btn btn-brand btn-sm" id="retryBtn">Try Again</button>
      </div>`;
    document.getElementById('retryBtn')?.addEventListener('click', () => loadAll(true));
  } finally {
    refreshBtn.classList.remove('spinning');
  }
}

async function fetchBudget(amount, rerender = true) {
  const num = Number(amount);
  if (!num || num <= 0) return;
  state.cashAmount = num;
  state.cashInputText = String(num);
  state.showAllUnderBudget = false;
  if (rerender) {
    state.budgetLoading = true;
    render();
  }
  try {
    state.budgetResult = await api(`/api/stocks/budget?amount=${encodeURIComponent(num)}&buyOnly=false`);
  } catch (e) {
    toast(e.message || 'Could not check budget');
  } finally {
    state.budgetLoading = false;
    if (rerender) render();
  }
}

function updateChrome() {
  const clock = document.getElementById('topClock');
  if (state.market) {
    const mkt = state.market.isMarketOpen ? 'Market Open' : 'Market Closed';
    clock.textContent = `${state.market.istTime} • ${mkt}`;
  }
  const pill = document.getElementById('dataSourcePill');
  pill.classList.remove('live', 'demo');
  if (state.dataSource === 'live') {
    pill.textContent = '● Live Prices';
    pill.classList.add('live');
  } else {
    pill.textContent = '● Sample Prices';
    pill.classList.add('demo');
  }
  const hitCount = state.alerts.filter(a => a.isTriggered).length;
  const badge = document.getElementById('alertBadge');
  if (hitCount > 0) {
    badge.textContent = String(hitCount);
    badge.classList.remove('hidden');
  } else {
    badge.classList.add('hidden');
  }
}

function render() {
  document.querySelectorAll('.nav-btn').forEach(btn => {
    btn.classList.toggle('active', btn.dataset.tab === state.tab);
  });
  const main = document.getElementById('mainContent');
  if (state.tab === 'home') main.innerHTML = renderHome();
  else if (state.tab === 'stocks') main.innerHTML = renderAllStocks();
  else if (state.tab === 'alerts') main.innerHTML = renderAlerts();
  else if (state.tab === 'savings') main.innerHTML = renderSavings();
  else if (state.tab === 'help') main.innerHTML = renderHelp();
  bindEvents();
}

const fmtPct = (n) => {
  const num = Number(n || 0);
  return `${num >= 0 ? '▲ +' : '▼ '}${num.toFixed(1)}%`;
};

/* Clean 3-row Today / 1 Week / 1 Month Low–High table used everywhere */
function renderPeriodTable(s) {
  return `
    <div class="hl-box">
      <table class="hl-table" aria-label="Price low and high for today, last week, and last month">
        <thead>
          <tr>
            <th>Period</th>
            <th class="num">Low</th>
            <th class="num">High</th>
            <th class="num">Change</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td class="period">Today (Now)</td>
            <td class="num">${fmtPrice(s.lowDay)}</td>
            <td class="num">${fmtPrice(s.highDay)}</td>
            <td class="num ${s.changePercent >= 0 ? 'pos' : 'neg'}"><strong>${fmtPct(s.changePercent)}</strong></td>
          </tr>
          <tr>
            <td class="period">Last 1 Week</td>
            <td class="num">${fmtPrice(s.weekLow || s.lowDay)}</td>
            <td class="num">${fmtPrice(s.weekHigh || s.highDay)}</td>
            <td class="num ${(s.weekChangePercent ?? 0) >= 0 ? 'pos' : 'neg'}"><strong>${fmtPct(s.weekChangePercent ?? 0)}</strong></td>
          </tr>
          <tr>
            <td class="period">Last 1 Month</td>
            <td class="num">${fmtPrice(s.monthLow || s.lowDay)}</td>
            <td class="num">${fmtPrice(s.monthHigh || s.highDay)}</td>
            <td class="num ${(s.monthChangePercent ?? 0) >= 0 ? 'pos' : 'neg'}"><strong>${fmtPct(s.monthChangePercent ?? 0)}</strong></td>
          </tr>
        </tbody>
      </table>
    </div>
  `;
}

function renderCompareTable(list) {
  return `
    <div class="compare-wrap">
      <table class="compare-table" aria-label="Compare all stocks low and high prices">
        <thead>
          <tr>
            <th>Stock</th>
            <th class="num">Now</th>
            <th class="num">Today (L–H)</th>
            <th class="num">1 Week (L–H)</th>
            <th class="num">1 Month (L–H)</th>
          </tr>
        </thead>
        <tbody>
          ${list.map(s => `
            <tr data-open-symbol="${esc(s.symbol)}">
              <td>
                <div class="cmp-stock">${esc(s.ticker)}</div>
                <div class="cmp-sub">${esc(labelFor(s.signalKey))}</div>
              </td>
              <td class="num">
                <span class="cmp-range">${fmtPrice(s.price)}</span>
                <span class="cmp-chg ${s.changePercent >= 0 ? 'pos' : 'neg'}">${fmtPct(s.changePercent)}</span>
              </td>
              <td class="num">
                <span class="cmp-range">${fmtPrice(s.lowDay)}–${fmtPrice(s.highDay)}</span>
              </td>
              <td class="num">
                <span class="cmp-range">${fmtPrice(s.weekLow)}–${fmtPrice(s.weekHigh)}</span>
                <span class="cmp-chg ${s.weekChangePercent >= 0 ? 'pos' : 'neg'}">${fmtPct(s.weekChangePercent)}</span>
              </td>
              <td class="num">
                <span class="cmp-range">${fmtPrice(s.monthLow)}–${fmtPrice(s.monthHigh)}</span>
                <span class="cmp-chg ${s.monthChangePercent >= 0 ? 'pos' : 'neg'}">${fmtPct(s.monthChangePercent)}</span>
              </td>
            </tr>
          `).join('')}
        </tbody>
      </table>
    </div>
    <div class="muted" style="font-size:12px;text-align:center;">Tip: Tap any row to open the 1-Week / 1-Month / 3-Month chart. On mobile, swipe the table left/right.</div>
  `;
}

/* Visual Horizontal Price Bar — lets a complete beginner see Stop vs Today vs Profit Goal in 1 second */
function renderPriceLadder(s) {
  const lo = Number(s.stopLoss || 0);
  const hi = Number(s.targetPrice || s.price * 1.1);
  const span = Math.max(hi - lo, 0.01);
  const pct = Math.max(4, Math.min(96, ((Number(s.price) - lo) / span) * 100));

  return `
    <div class="ladder-box">
      <div class="ladder-title">Simple Price Guide (Where the price is right now)</div>
      <div class="ladder-track">
        <span class="ladder-dot stop" title="Safety Stop"></span>
        <span class="ladder-dot now" style="left:${pct.toFixed(1)}%;" title="Today's Price"></span>
        <span class="ladder-dot goal" title="Sell Goal"></span>
      </div>
      <div class="ladder-labels">
        <div class="ladder-col stop">
          Safety Stop
          <strong>${fmtPrice(s.stopLoss)}</strong>
          -${s.downsidePercent.toFixed(1)}%
        </div>
        <div class="ladder-col center">
          Today
          <strong>${fmtPrice(s.price)}</strong>
          Current price
        </div>
        <div class="ladder-col right goal">
          Sell for Profit
          <strong>${fmtPrice(s.targetPrice)}</strong>
          +${s.upsidePercent.toFixed(1)}%
        </div>
      </div>
    </div>
  `;
}

function renderBestAnswer(pick, budget) {
  const s = pick.summary;
  const isPos = s.changePercent >= 0;
  const shareWord = pick.quantity === 1 ? 'share' : 'shares';

  return `
    <section class="answer-card">
      <div class="answer-top">
        <div>
          <span class="answer-eyebrow">Step 2 &amp; 3 • Best Stock for ${fmtINR(budget)}</span>
          <div class="answer-stock">${esc(s.ticker)}</div>
          <div class="answer-company">${esc(s.name)} • ${esc(typeWord(s.assetType))}</div>
        </div>
        <div class="answer-price-box">
          <div class="answer-price">${fmtPrice(s.price)}</div>
          <div class="stock-change ${isPos ? 'pos' : 'neg'}">${isPos ? '▲ +' : '▼ '}${s.changePercent.toFixed(2)}% today</div>
        </div>
      </div>

      <div style="display:flex;flex-wrap:wrap;gap:8px;align-items:center;">
        <span class="badge badge-${esc(s.signalKey)}">${esc(labelFor(s.signalKey))}</span>
        <span class="mini-tag">${esc(riskWord(s.riskTag))}</span>
      </div>

      ${renderPriceLadder(s)}

      ${renderPeriodTable(s)}

      <div class="action-rows">
        <div class="action-row buy">
          <span class="action-icon">1</span>
          <div>
            <div class="action-label">What to Buy</div>
            <div class="action-main">Buy ${pick.quantity} ${shareWord} for ${fmtSmart(pick.cost)}</div>
            <div class="action-sub">You still keep <strong>${fmtSmart(pick.remainingCash)}</strong> in cash</div>
          </div>
        </div>

        <div class="action-row sell">
          <span class="action-icon">2</span>
          <div>
            <div class="action-label">When to Sell for Profit</div>
            <div class="action-main">Sell at <span class="pos">${fmtPrice(s.targetPrice)}</span> (profit ~${fmtSmart(pick.expectedProfitRs)})</div>
            <div class="action-sub">Usually takes about <strong>${esc(s.holdWindow || '2–4 weeks')}</strong> (estimate, not guaranteed)</div>
          </div>
        </div>

        <div class="action-row stop">
          <span class="action-icon">3</span>
          <div>
            <div class="action-label">When to Sell to Stay Safe</div>
            <div class="action-main">If price falls to <span class="neg">${fmtPrice(s.stopLoss)}</span>, sell</div>
            <div class="action-sub">This protects you so max loss stays near <strong>${fmtSmart(pick.maxLossRs)}</strong></div>
          </div>
        </div>
      </div>

      <div class="note-box blue">
        <strong>Do I have to watch the screen all day?</strong> No. In your broker app (like Groww or Zerodha), set an automatic sell price. The market handles it between 9:15 AM and 3:30 PM.
      </div>

      ${pick.cost < 500 ? `
        <div class="note-box amber">
          <strong>Small Budget Fee Note:</strong> Selling any share in India usually has a flat <strong>₹13–₹16 fee</strong>. On a ${fmtSmart(pick.cost)} order, that fee can eat a small profit — so small amounts are best for learning or holding longer!
        </div>
      ` : ''}

      <div class="btn-row">
        <button class="btn btn-brand" data-open-symbol="${esc(s.symbol)}">Show Chart &amp; How to Buy</button>
        <button class="btn btn-outline" id="remindSellBtn" data-symbol="${esc(s.symbol)}">Remind Me to Sell</button>
      </div>
    </section>
  `;
}

function renderSimpleCard(s, extraCashPick = null) {
  const isPos = s.changePercent >= 0;
  return `
    <article class="stock-card" data-symbol="${esc(s.symbol)}">
      <div class="stock-row">
        <div>
          <div class="stock-title">
            ${esc(s.ticker)}
            <span class="mini-tag">${esc(riskWord(s.riskTag))}</span>
          </div>
          <div class="stock-sub">${esc(s.name)}</div>
        </div>
        <div class="stock-price-col">
          <div class="stock-price">${fmtPrice(s.price)}</div>
          <div class="stock-change ${isPos ? 'pos' : 'neg'}">${isPos ? '▲ +' : '▼ '}${s.changePercent.toFixed(2)}%</div>
        </div>
      </div>

      <div style="display:flex;justify-content:space-between;align-items:center;margin-top:11px;gap:10px;">
        <span class="badge badge-${esc(s.signalKey)}">${esc(labelFor(s.signalKey))}</span>
        ${renderSparkline(s.sparkline, isPos)}
      </div>

      ${renderPeriodTable(s)}

      <div class="stock-footer">
        ${extraCashPick
          ? `<span>Buy <strong>${extraCashPick.quantity}</strong> (${fmtSmart(extraCashPick.cost)}) • Sell at <strong class="pos">${fmtPrice(s.targetPrice)}</strong></span>`
          : `<span>Sell goal: <strong class="pos">${fmtPrice(s.targetPrice)}</strong> • Stop: <strong class="neg">${fmtPrice(s.stopLoss)}</strong></span>`}
        <span class="stock-footer-link">Details →</span>
      </div>
    </article>
  `;
}

function renderHome() {
  const presets = [100, 200, 500, 1000, 2500, 5000];
  const br = state.budgetResult;
  const best = br?.bestPick || null;
  const others = best ? (br?.picks || []).filter(p => p.summary.symbol !== best.summary.symbol) : [];

  let resultSection = '';
  if (state.budgetLoading) {
    resultSection = `<div class="card loading-state" style="padding:36px 20px;"><div class="spinner"></div><p>Checking today's prices for ${fmtINR(state.cashAmount)}...</p></div>`;
  } else if (best) {
    resultSection = `
      ${renderBestAnswer(best, state.cashAmount)}

      ${others.length > 0 ? `
        <div class="section-head">
          <div>
            <h3>Other stocks under ${fmtINR(state.cashAmount)} (${others.length})</h3>
            <div class="section-sub">Ranked from best choice to lowest</div>
          </div>
          <button class="link-btn" id="toggleOthersBtn">${state.showAllUnderBudget ? 'Hide' : 'Show all'}</button>
        </div>
        ${state.showAllUnderBudget ? `
          <div class="stock-list">
            ${others.map(p => renderSimpleCard(p.summary, p)).join('')}
          </div>
        ` : ''}
      ` : ''}
    `;
  } else if (br) {
    resultSection = `
      <div class="empty-state">
        No stock is available for <strong>${fmtINR(state.cashAmount)}</strong>.<br/>
        Lowest live stock price right now is <strong>${fmtPrice(br.minPriceAvailable)}</strong>.
      </div>
      ${br.nearestAbove?.length ? `
        <div class="section-head"><h3>Closest stocks you can try</h3></div>
        <div class="stock-list">${br.nearestAbove.map(s => renderSimpleCard(s)).join('')}</div>
      ` : ''}
    `;
  }

  return `
    <!-- Visual 3-Step Flow -->
    <div class="flow-strip" aria-label="How this app works">
      <div class="flow-pill active">
        <span class="flow-pill-num">1</span>
        <span class="flow-pill-label">Enter Money</span>
      </div>
      <div class="flow-pill ${best ? 'active' : ''}">
        <span class="flow-pill-num">2</span>
        <span class="flow-pill-label">Best Stock</span>
      </div>
      <div class="flow-pill ${best ? 'active' : ''}">
        <span class="flow-pill-num">3</span>
        <span class="flow-pill-label">When to Sell</span>
      </div>
    </div>

    <!-- Step 1: Enter Money -->
    <section class="ask-card">
      <span class="ask-eyebrow">Step 1 of 3</span>
      <h1 class="ask-title">How much money do you have?</h1>
      <p class="ask-sub">Type any amount (like ₹100 or ₹500). We instantly show the best stock and when to sell it.</p>

      <div class="money-row">
        <div class="money-wrap">
          <span class="money-symbol">₹</span>
          <input class="money-input" type="number" id="cashBudgetInput" min="1" step="10" value="${esc(state.cashInputText)}" placeholder="100" aria-label="Cash budget in rupees" />
        </div>
        <button class="btn btn-brand" id="applyCashBtn" style="min-height:54px;padding:0 24px;white-space:nowrap;">Show Best Stock</button>
      </div>

      <div class="preset-row">
        ${presets.map(amt => `
          <button class="preset-chip ${Number(state.cashAmount) === amt ? 'active' : ''}" data-cash-preset="${amt}">${fmtINR(amt)}</button>
        `).join('')}
      </div>
    </section>

    ${state.dataSource === 'demo' ? `
      <div class="note-box amber">
        <strong>Offline Mode:</strong> Live internet data could not be reached, so sample prices are shown. Tap the refresh icon at the top when online.
      </div>
    ` : ''}

    <!-- Step 2 & 3: Instant Answer Right Here -->
    ${resultSection}

    <!-- Friendly 30-second Beginner Guide -->
    <details class="guide-box">
      <summary>New to stocks? Read this 30-second guide</summary>
      <div class="guide-items">
        <div class="guide-item">
          <strong>What is a stock (share)?</strong>
          <p>A tiny piece of a real company (like Tata Steel, Wipro, or SBI). When the company does well, the share price can rise.</p>
        </div>
        <div class="guide-item">
          <strong>How do I earn profit?</strong>
          <p>Buy a share at a lower price and sell it later at a higher price (the "Sell for Profit" price shown above).</p>
        </div>
        <div class="guide-item">
          <strong>What is a Safety Stop?</strong>
          <p>A protection price. If the stock falls instead of rising, selling here keeps your loss small.</p>
        </div>
        <div class="guide-item">
          <strong>Where do I actually buy it?</strong>
          <p>Use any trusted SEBI-registered Indian app like Groww, Zerodha, Dhan, or Angel One. Always choose <strong>Delivery</strong> (not Intraday).</p>
        </div>
      </div>
    </details>
  `;
}

function renderAllStocks() {
  const q = state.search.trim().toLowerCase();
  const list = state.stocks.filter(s => {
    if (q && !`${s.ticker} ${s.name} ${s.sector}`.toLowerCase().includes(q)) return false;
    if (state.filter === 'buy') return s.signalKey === 'strong_buy' || s.signalKey === 'accumulate';
    if (state.filter === 'under100') return s.price <= 100;
    if (state.filter === 'under500') return s.price <= 500;
    if (state.filter === 'etf') return s.assetType === 'ETF';
    return true;
  });

  const filters = [
    ['all', `All (${state.stocks.length})`],
    ['buy', 'Good to Buy'],
    ['under100', 'Under ₹100'],
    ['under500', 'Under ₹500'],
    ['etf', 'Safer ETFs']
  ];

  return `
    <div class="item-row" style="flex-wrap:wrap;align-items:flex-end;">
      <div>
        <h2 style="font-size:21px;font-weight:800;">All Stocks — Price History</h2>
        <p class="muted" style="font-size:13.5px;">See Now, 1-Week &amp; 1-Month Low and High for every stock.</p>
      </div>
      <div class="seg-control" role="group" aria-label="View mode">
        <button class="seg-btn ${state.stockView === 'cards' ? 'active' : ''}" data-view="cards">Cards</button>
        <button class="seg-btn ${state.stockView === 'table' ? 'active' : ''}" data-view="table">Compare All</button>
      </div>
    </div>

    <div class="search-row">
      <input class="input" id="stockSearch" placeholder="Search stock (e.g. Wipro, SBI)" value="${esc(state.search)}" />
      <button class="btn btn-dark btn-sm" id="addCustomTickerBtn" style="min-height:46px;white-space:nowrap;">+ Add</button>
    </div>

    <div class="chips">
      ${filters.map(([key, label]) => `
        <button class="chip ${state.filter === key ? 'active' : ''}" data-filter="${key}">${label}</button>
      `).join('')}
    </div>

    ${list.length === 0
      ? `<div class="empty-state">No stocks match that filter.</div>`
      : (state.stockView === 'table'
          ? renderCompareTable(list)
          : `<div class="stock-list">${list.map(s => renderSimpleCard(s)).join('')}</div>`)}
  `;
}

function renderAlerts() {
  const triggered = state.alerts.filter(a => a.isTriggered);
  const active = state.alerts.filter(a => !a.isTriggered);
  const notifState = ('Notification' in window) ? Notification.permission : 'unsupported';

  return `
    <div>
      <h2 style="font-size:21px;font-weight:800;">Price Alerts</h2>
      <p class="muted" style="font-size:13.5px;">Save a target price so you don't need to keep checking every hour.</p>
    </div>

    <div class="card">
      <div class="btn-row">
        <button class="btn btn-brand" id="openNewAlertBtn">+ Add Alert</button>
        <button class="btn btn-outline" id="checkAlertsBtn">Check Now</button>
      </div>
      <div style="margin-top:10px;">
        <button class="btn btn-outline btn-sm btn-full" id="enableNotifBtn">
          ${notifState === 'granted' ? '✓ Phone Notifications are ON' : 'Turn On Phone Notifications'}
        </button>
      </div>
    </div>

    ${triggered.length > 0 ? `
      <div class="section-head"><h3>Price Reached! (${triggered.length})</h3></div>
      ${triggered.map(a => `
        <div class="item-card triggered">
          <div class="item-row">
            <strong>${esc(a.ticker)} reached ${fmtPrice(a.triggeredPrice)}</strong>
            <button class="icon-btn" style="width:32px;height:32px;" data-del-alert="${esc(a.id)}">✕</button>
          </div>
          <div class="pos" style="font-size:13px;">Your alert: ${a.condition === 'below' ? 'Buy below' : 'Sell above'} ${fmtPrice(a.targetPrice)}</div>
          <button class="btn btn-outline btn-sm" data-open-symbol="${esc(a.symbol)}">Open Stock Plan</button>
        </div>
      `).join('')}
    ` : ''}

    <div class="section-head"><h3>Waiting (${active.length})</h3></div>
    ${active.length > 0 ? active.map(a => `
      <div class="item-card">
        <div class="item-row">
          <div>
            <strong>${esc(a.ticker)}</strong>
            <span class="mini-tag" style="margin-left:6px;">${a.condition === 'below' ? 'Buy below' : 'Sell above'} ${fmtPrice(a.targetPrice)}</span>
          </div>
          <button class="icon-btn" style="width:32px;height:32px;" data-del-alert="${esc(a.id)}">✕</button>
        </div>
        <div class="muted" style="font-size:13px;">${esc(a.name)}${a.note ? ' • ' + esc(a.note) : ''}</div>
      </div>
    `).join('') : `<div class="empty-state">No alerts saved yet. Tap <strong>+ Add Alert</strong> above.</div>`}
  `;
}

function computeSip() {
  const { monthly, stepUp, rate, years } = state.sip;
  const r = rate / 100 / 12;
  let balance = 0;
  let invested = 0;
  let cur = monthly;
  const rows = [];
  for (let y = 1; y <= years; y++) {
    for (let m = 0; m < 12; m++) {
      balance = (balance + cur) * (1 + r);
      invested += cur;
    }
    rows.push({ year: y, invested: Math.round(invested), total: Math.round(balance) });
    cur *= (1 + stepUp / 100);
  }
  return { invested: Math.round(invested), total: Math.round(balance), gain: Math.round(balance - invested), rows };
}

function renderSavings() {
  const proj = computeSip();
  return `
    <div>
      <h2 style="font-size:21px;font-weight:800;">Monthly Savings Plan</h2>
      <p class="muted" style="font-size:13.5px;">See how small monthly savings grow over time.</p>
    </div>

    <div class="card">
      <div class="kpi-grid" style="margin-bottom:14px;">
        <div class="kpi-card" style="background:var(--brand-light);border-color:var(--brand-border);box-shadow:none;">
          <div class="kpi-label">Future Value (${state.sip.years} yrs)</div>
          <div class="kpi-val pos">${fmtINR(proj.total)}</div>
          <div class="kpi-sub">Profit: +${fmtINR(proj.gain)}</div>
        </div>
        <div class="kpi-card" style="background:var(--surface-soft);box-shadow:none;">
          <div class="kpi-label">You Put In</div>
          <div class="kpi-val">${fmtINR(proj.invested)}</div>
          <div class="kpi-sub">${fmtINR(state.sip.monthly)} / month</div>
        </div>
      </div>

      <div class="chart-box" style="margin-bottom:14px;">${renderSipChart(proj.rows)}</div>

      <div class="form-group" style="margin-bottom:12px;">
        <label>Monthly Savings: <strong>${fmtINR(state.sip.monthly)}</strong></label>
        <input type="range" min="500" max="50000" step="500" id="sipMonthly" value="${state.sip.monthly}" />
      </div>
      <div class="form-grid">
        <div class="form-group">
          <label>Years: <strong>${state.sip.years}</strong></label>
          <input type="range" min="1" max="30" step="1" id="sipYears" value="${state.sip.years}" />
        </div>
        <div class="form-group">
          <label>Est. Return: <strong>${state.sip.rate}%/yr</strong></label>
          <input type="range" min="6" max="18" step="0.5" id="sipRate" value="${state.sip.rate}" />
        </div>
      </div>
    </div>

    <div class="section-head">
      <h3>My Bought Stocks</h3>
      <button class="btn btn-brand btn-sm" id="openNewHoldingBtn">+ Add</button>
    </div>
    ${state.holdings.items.length > 0 ? state.holdings.items.map(h => `
      <div class="item-card">
        <div class="item-row">
          <strong>${esc(h.ticker)} <span class="mini-tag">${h.quantity} share${h.quantity === 1 ? '' : 's'}</span></strong>
          <button class="icon-btn" style="width:32px;height:32px;" data-del-holding="${esc(h.id)}">✕</button>
        </div>
        <div class="item-row" style="font-size:13.5px;">
          <span class="muted">Bought ${fmtPrice(h.avgBuyPrice)} → Now ${fmtPrice(h.currentPrice)}</span>
          <strong class="${h.pnl >= 0 ? 'pos' : 'neg'}">${h.pnl >= 0 ? '+' : ''}${fmtINR(h.pnl)}</strong>
        </div>
      </div>
    `).join('') : `<div class="empty-state">No bought stocks recorded yet. Tap <strong>+ Add</strong> to track your profit/loss.</div>`}
  `;
}

function renderHelp() {
  const s = state.settings;
  return `
    <div>
      <h2 style="font-size:21px;font-weight:800;">Help &amp; Settings</h2>
      <p class="muted" style="font-size:13.5px;">Simple rules for beginners and your app preferences.</p>
    </div>

    <div class="card">
      <h3 style="font-size:16px;margin-bottom:10px;">4 Golden Safety Rules</h3>
      <ol class="step-list">
        <li><span><strong>Start small &amp; learn:</strong> Try small amounts first and never invest money you need for rent or bills.</span></li>
        <li><span><strong>Always choose "Delivery":</strong> Keep Intraday and F&amp;O turned OFF inside your broker app.</span></li>
        <li><span><strong>Ignore WhatsApp/Telegram tips:</strong> Never share your OTP, PIN, or broker login with anyone.</span></li>
        <li><span><strong>Know the sell fee:</strong> Selling shares usually charges ~₹13–₹16 flat DP fee, so very small orders (₹50–₹200) are best held longer.</span></li>
      </ol>
    </div>

    <div class="card">
      <h3 style="font-size:16px;margin-bottom:12px;">Your Preferences</h3>
      <form id="settingsForm" style="display:flex;flex-direction:column;gap:12px;">
        <div class="form-group">
          <label>Your Name</label>
          <input class="input" id="setName" value="${esc(s.name)}" required />
        </div>
        <div class="form-grid">
          <div class="form-group">
            <label>Risk Comfort</label>
            <select class="select" id="setRisk">
              <option value="Low" ${s.riskProfile === 'Low' ? 'selected' : ''}>Low (Safer)</option>
              <option value="Medium" ${s.riskProfile === 'Medium' ? 'selected' : ''}>Medium</option>
              <option value="High" ${s.riskProfile === 'High' ? 'selected' : ''}>High</option>
            </select>
          </div>
          <div class="form-group">
            <label>Broker App</label>
            <select class="select" id="setBroker">
              ${['Zerodha', 'Groww', 'Dhan', 'Angel One'].map(b => `<option ${s.preferredBroker === b ? 'selected' : ''}>${b}</option>`).join('')}
            </select>
          </div>
        </div>
        <button type="submit" class="btn btn-brand btn-full">Save Settings</button>
      </form>
    </div>

    <div class="note-box">
      <strong>Disclaimer:</strong> Stock prices are real daily NSE prices (via Yahoo Finance). Buy/sell levels are calculated automatically from recent price trends — this is an educational tool, not SEBI-registered investment advice.
    </div>
  `;
}

function bindEvents() {
  document.querySelectorAll('.stock-card').forEach(el => {
    el.addEventListener('click', () => openStockDetail(el.dataset.symbol));
  });
  document.querySelectorAll('[data-open-symbol]').forEach(el => {
    el.addEventListener('click', () => openStockDetail(el.dataset.openSymbol));
  });

  // Home Step 1 Budget controls
  document.getElementById('applyCashBtn')?.addEventListener('click', () => {
    const val = Number(document.getElementById('cashBudgetInput')?.value);
    if (!val || val <= 0) return toast('Please enter a number like 100 or 500');
    fetchBudget(val, true);
  });
  document.getElementById('cashBudgetInput')?.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      const val = Number(e.target.value);
      if (!val || val <= 0) return toast('Please enter a number like 100 or 500');
      fetchBudget(val, true);
    }
  });
  document.getElementById('cashBudgetInput')?.addEventListener('input', (e) => {
    state.cashInputText = e.target.value;
  });
  document.querySelectorAll('[data-cash-preset]').forEach(btn => {
    btn.addEventListener('click', () => fetchBudget(Number(btn.dataset.cashPreset), true));
  });
  document.getElementById('toggleOthersBtn')?.addEventListener('click', () => {
    state.showAllUnderBudget = !state.showAllUnderBudget;
    render();
  });
  document.getElementById('remindSellBtn')?.addEventListener('click', () => {
    const sym = document.getElementById('remindSellBtn')?.dataset.symbol;
    const stock = state.stocks.find(s => s.symbol === sym) || state.budgetResult?.bestPick?.summary;
    if (stock) openAlertModal(stock, 'sell');
  });

  // All Stocks screen
  const searchEl = document.getElementById('stockSearch');
  if (searchEl) {
    searchEl.addEventListener('input', (e) => {
      state.search = e.target.value;
      render();
      const nf = document.getElementById('stockSearch');
      nf.focus();
      nf.setSelectionRange(nf.value.length, nf.value.length);
    });
  }
  document.querySelectorAll('[data-filter]').forEach(btn => {
    btn.addEventListener('click', () => {
      state.filter = btn.dataset.filter;
      render();
    });
  });
  document.querySelectorAll('[data-view]').forEach(btn => {
    btn.addEventListener('click', () => {
      state.stockView = btn.dataset.view;
      render();
    });
  });
  document.getElementById('addCustomTickerBtn')?.addEventListener('click', async () => {
    const raw = (state.search || '').trim();
    if (!raw) return toast('Type a stock symbol first (e.g. WIPRO)');
    try {
      await api('/api/watchlist', { method: 'POST', body: JSON.stringify({ symbol: raw }) });
      state.search = '';
      toast(`Added ${raw.toUpperCase()}!`);
      await loadAll(true);
    } catch (e) { toast(e.message); }
  });

  // Alerts screen
  document.getElementById('openNewAlertBtn')?.addEventListener('click', () => openAlertModal());
  document.getElementById('checkAlertsBtn')?.addEventListener('click', async () => {
    try {
      const res = await api('/api/alerts/check', { method: 'POST' });
      state.alerts = res.alerts || [];
      updateChrome();
      render();
      toast(res.newlyTriggered?.length > 0 ? `${res.newlyTriggered.length} alert(s) reached!` : 'Checked — no alerts hit yet.');
    } catch (e) { toast(e.message); }
  });
  document.getElementById('enableNotifBtn')?.addEventListener('click', async () => {
    if (!('Notification' in window)) return toast('Notifications are not supported here.');
    const perm = await Notification.requestPermission();
    render();
    toast(perm === 'granted' ? 'Notifications turned ON!' : 'Notifications blocked in browser.');
  });
  document.querySelectorAll('[data-del-alert]').forEach(btn => {
    btn.addEventListener('click', async () => {
      await api(`/api/alerts/${btn.dataset.delAlert}`, { method: 'DELETE' });
      state.alerts = state.alerts.filter(a => a.id !== btn.dataset.delAlert);
      updateChrome();
      render();
      toast('Alert removed');
    });
  });

  // Savings screen
  ['sipMonthly', 'sipYears', 'sipRate'].forEach(id => {
    const el = document.getElementById(id);
    if (!el) return;
    el.addEventListener('input', () => {
      state.sip.monthly = Number(document.getElementById('sipMonthly').value);
      state.sip.years = Number(document.getElementById('sipYears').value);
      state.sip.rate = Number(document.getElementById('sipRate').value);
      render();
    });
  });
  document.getElementById('openNewHoldingBtn')?.addEventListener('click', () => openHoldingModal());
  document.querySelectorAll('[data-del-holding]').forEach(btn => {
    btn.addEventListener('click', async () => {
      await api(`/api/holdings/${btn.dataset.delHolding}`, { method: 'DELETE' });
      await loadAll(false);
      toast('Stock removed');
    });
  });

  // Help / Settings screen
  document.getElementById('settingsForm')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api('/api/settings', {
        method: 'PUT',
        body: JSON.stringify({
          name: document.getElementById('setName').value.trim(),
          monthlyBudget: state.settings.monthlyBudget,
          officeStart: state.settings.officeStart,
          officeEnd: state.settings.officeEnd,
          riskProfile: document.getElementById('setRisk').value,
          preferredBroker: document.getElementById('setBroker').value,
          safeModeOnly: state.settings.safeModeOnly
        })
      });
      toast('Settings saved!');
      await loadAll(false);
    } catch (err) { toast(err.message); }
  });
}

async function openStockDetail(symbol) {
  const backdrop = document.getElementById('sheetBackdrop');
  const title = document.getElementById('sheetTitle');
  const subtitle = document.getElementById('sheetSubtitle');
  const body = document.getElementById('sheetBody');
  backdrop.classList.remove('hidden');
  title.textContent = symbol.replace('.NS', '');
  subtitle.textContent = 'Loading simple guide...';
  body.innerHTML = `<div class="loading-state"><div class="spinner"></div></div>`;

  try {
    const detail = await api(`/api/stocks/${encodeURIComponent(symbol)}`);
    state.activeDetail = detail;
    const s = detail.summary;
    const isPos = s.changePercent >= 0;
    const defBudget = state.cashAmount >= s.price ? state.cashAmount : Math.ceil(s.price / 10) * 10;

    title.textContent = `${s.ticker} • ${fmtPrice(s.price)}`;
    subtitle.innerHTML = `${esc(s.name)} • <span class="${isPos ? 'pos' : 'neg'}">${isPos ? '▲ +' : '▼ '}${s.changePercent.toFixed(2)}% today</span>`;

    const renderChartSection = () => `
      <div class="chart-toolbar">
        <div style="font-size:14.5px;font-weight:800;color:var(--ink);">Price Chart</div>
        <div class="seg-control" role="group" aria-label="Chart range">
          <button class="seg-btn ${state.chartRange === '1w' ? 'active' : ''}" data-range="1w">1 Week</button>
          <button class="seg-btn ${state.chartRange === '1m' ? 'active' : ''}" data-range="1m">1 Month</button>
          <button class="seg-btn ${state.chartRange === '3m' ? 'active' : ''}" data-range="3m">3 Months</button>
        </div>
      </div>
      ${renderDetailChart(detail.bars, detail.sma20Series, detail.sma50Series, s, state.chartRange)}
    `;

    const wireRangeButtons = () => {
      document.querySelectorAll('[data-range]').forEach(btn => {
        btn.addEventListener('click', () => {
          state.chartRange = btn.dataset.range;
          const chartBox = document.getElementById('detailChartBox');
          if (chartBox) {
            chartBox.innerHTML = renderChartSection();
            wireRangeButtons();
          }
        });
      });
    };

    const calcHtml = (amt) => {
      const qty = Math.floor(amt / s.price);
      if (qty <= 0) {
        return `<div class="note-box amber" style="margin-top:10px;">Add <strong>${fmtINR(Math.ceil(s.price - amt))}</strong> more to buy 1 share (${fmtPrice(s.price)}).</div>`;
      }
      const cost = qty * s.price;
      const profit = qty * Math.max(0, s.targetPrice - s.price);
      const loss = qty * Math.max(0, s.price - s.stopLoss);
      return `
        <div class="metric-grid" style="margin-top:10px;">
          <div class="metric-box"><span>Shares</span><strong>${qty}</strong></div>
          <div class="metric-box"><span>Est. Profit</span><strong class="pos">+${fmtSmart(profit)}</strong></div>
          <div class="metric-box"><span>Max Risk</span><strong class="neg">-${fmtSmart(loss)}</strong></div>
        </div>
        <div class="muted" style="font-size:12.5px;margin-top:7px;">Cost: <strong>${fmtSmart(cost)}</strong> • Left over: <strong>${fmtSmart(Math.max(0, amt - cost))}</strong></div>`;
    };

    body.innerHTML = `
      <div style="display:flex;gap:8px;flex-wrap:wrap;">
        <span class="badge badge-${esc(s.signalKey)}">${esc(labelFor(s.signalKey))}</span>
        <span class="mini-tag">${esc(riskWord(s.riskTag))}</span>
        <span class="mini-tag">${esc(typeWord(s.assetType))}</span>
      </div>

      ${renderPriceLadder(s)}

      <div>
        <div style="font-size:14.5px;font-weight:800;color:var(--ink);margin-bottom:4px;">Price High &amp; Low Summary</div>
        ${renderPeriodTable(s)}
      </div>

      <div class="chart-box" id="detailChartBox">
        ${renderChartSection()}
      </div>

      <div class="card" style="background:var(--surface-soft);box-shadow:none;padding:15px;">
        <div style="font-size:14.5px;font-weight:800;margin-bottom:8px;">Check with your budget</div>
        <div class="money-wrap">
          <span class="money-symbol" style="font-size:18px;">₹</span>
          <input class="money-input" type="number" id="posBudget" min="10" step="10" value="${defBudget}" style="height:46px;font-size:17px;" />
        </div>
        <div id="posCalcResult">${calcHtml(defBudget)}</div>
      </div>

      <div>
        <div class="item-row" style="margin-bottom:8px;">
          <h3 style="font-size:15.5px;">How to buy in ${esc(state.settings.preferredBroker)}</h3>
          <button class="btn btn-outline btn-sm" id="copyPlanBtn">Copy Steps</button>
        </div>
        <ol class="step-list">
          ${detail.brokerSteps.map(st => `<li><span>${esc(st)}</span></li>`).join('')}
        </ol>
      </div>

      <div class="btn-row">
        <button class="btn btn-outline" id="sheetAlertBtn">Remind Me to Sell</button>
        <button class="btn btn-brand" id="sheetHoldingBtn">+ Save to My Stocks</button>
      </div>
    `;

    wireRangeButtons();
    document.getElementById('posBudget').addEventListener('input', (e) => {
      document.getElementById('posCalcResult').innerHTML = calcHtml(Math.max(1, Number(e.target.value) || 0));
    });
    document.getElementById('copyPlanBtn').addEventListener('click', async () => {
      try {
        await navigator.clipboard.writeText(detail.copyOrderText);
        toast('Steps copied!');
      } catch { toast('Could not copy automatically.'); }
    });
    document.getElementById('sheetAlertBtn').addEventListener('click', () => openAlertModal(s, 'sell'));
    document.getElementById('sheetHoldingBtn').addEventListener('click', () => openHoldingModal(s));
  } catch (e) {
    body.innerHTML = `<div class="empty-state">${esc(e.message)}</div>`;
  }
}

function openAlertModal(stock = null, mode = 'buy') {
  const modal = document.getElementById('modalBackdrop');
  document.getElementById('modalTitle').textContent = mode === 'sell' ? 'Remind Me to Sell' : 'Add Price Alert';
  const defaultSym = stock ? stock.symbol : (state.stocks[0]?.symbol || 'SJVN.NS');
  const defaultPrice = stock ? (mode === 'sell' ? stock.targetPrice : stock.buyHigh) : 0;

  document.getElementById('modalBody').innerHTML = `
    <form id="newAlertForm" style="display:flex;flex-direction:column;gap:12px;">
      <div class="form-group">
        <label>Stock Symbol</label>
        <input class="input" id="alSymbol" value="${esc(defaultSym)}" required />
      </div>
      <div class="form-grid">
        <div class="form-group">
          <label>When</label>
          <select class="select" id="alCond">
            <option value="below" ${mode === 'buy' ? 'selected' : ''}>Drops below</option>
            <option value="above" ${mode === 'sell' ? 'selected' : ''}>Goes above</option>
          </select>
        </div>
        <div class="form-group">
          <label>Price (₹)</label>
          <input class="input" type="number" step="0.05" id="alPrice" value="${defaultPrice || ''}" required />
        </div>
      </div>
      <div class="form-group">
        <label>Note (Optional)</label>
        <input class="input" id="alNote" value="${mode === 'sell' ? 'Sell goal reached' : ''}" placeholder="e.g. Check after work" />
      </div>
      <button type="submit" class="btn btn-brand btn-full">Save Alert</button>
    </form>
  `;
  modal.classList.remove('hidden');

  document.getElementById('newAlertForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api('/api/alerts', {
        method: 'POST',
        body: JSON.stringify({
          symbol: document.getElementById('alSymbol').value.trim(),
          condition: document.getElementById('alCond').value,
          targetPrice: Number(document.getElementById('alPrice').value),
          note: document.getElementById('alNote').value.trim()
        })
      });
      modal.classList.add('hidden');
      toast('Alert saved!');
      await loadAll(false);
    } catch (err) { toast(err.message); }
  });
}

function openHoldingModal(stock = null) {
  const modal = document.getElementById('modalBackdrop');
  document.getElementById('modalTitle').textContent = 'Save Bought Stock';
  document.getElementById('modalBody').innerHTML = `
    <form id="newHoldingForm" style="display:flex;flex-direction:column;gap:12px;">
      <div class="form-group">
        <label>Stock Symbol</label>
        <input class="input" id="hlSymbol" value="${esc(stock ? stock.symbol : '')}" placeholder="e.g. SJVN.NS" required />
      </div>
      <div class="form-grid">
        <div class="form-group">
          <label>Shares</label>
          <input class="input" type="number" min="1" step="1" id="hlQty" value="1" required />
        </div>
        <div class="form-group">
          <label>Bought Price (₹)</label>
          <input class="input" type="number" step="0.05" id="hlPrice" value="${stock ? stock.price : ''}" required />
        </div>
      </div>
      <button type="submit" class="btn btn-brand btn-full">Save</button>
    </form>
  `;
  modal.classList.remove('hidden');

  document.getElementById('newHoldingForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api('/api/holdings', {
        method: 'POST',
        body: JSON.stringify({
          symbol: document.getElementById('hlSymbol').value.trim(),
          quantity: Number(document.getElementById('hlQty').value),
          avgBuyPrice: Number(document.getElementById('hlPrice').value),
          targetPrice: stock?.targetPrice || null,
          stopLoss: stock?.stopLoss || null,
          gttPlaced: true
        })
      });
      modal.classList.add('hidden');
      toast('Saved to My Stocks!');
      await loadAll(false);
    } catch (err) { toast(err.message); }
  });
}

// Global Navigation
document.querySelectorAll('.nav-btn').forEach(btn => {
  btn.addEventListener('click', () => {
    state.tab = btn.dataset.tab;
    render();
    window.scrollTo({ top: 0, behavior: 'instant' });
  });
});

document.getElementById('refreshBtn').addEventListener('click', () => loadAll(true));
document.getElementById('closeSheetBtn').addEventListener('click', () => document.getElementById('sheetBackdrop').classList.add('hidden'));
document.getElementById('sheetBackdrop').addEventListener('click', (e) => {
  if (e.target.id === 'sheetBackdrop') e.target.classList.add('hidden');
});
document.getElementById('closeModalBtn').addEventListener('click', () => document.getElementById('modalBackdrop').classList.add('hidden'));
document.getElementById('modalBackdrop').addEventListener('click', (e) => {
  if (e.target.id === 'modalBackdrop') e.target.classList.add('hidden');
});

if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('/sw.js').then((reg) => {
    reg.update();
    if (reg.waiting) reg.waiting.postMessage({ type: 'SKIP_WAITING' });
  }).catch(() => {});
  let refreshedOnce = false;
  navigator.serviceWorker.addEventListener('controllerchange', () => {
    if (!refreshedOnce) {
      refreshedOnce = true;
      window.location.reload();
    }
  });
}

loadAll(false);
setInterval(async () => {
  try {
    state.market = await api('/api/market/status');
    updateChrome();
  } catch {}
}, 60000);
