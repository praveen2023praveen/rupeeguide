// Beginner-friendly light-theme SVG charts for RupeeGuide

function fmtShortDate(iso) {
  if (!iso) return '';
  const d = new Date(iso + 'T00:00:00');
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleDateString('en-IN', { day: 'numeric', month: 'short' });
}

function fmtRs(val) {
  const n = Number(val || 0);
  return '₹' + n.toLocaleString('en-IN', { minimumFractionDigits: n < 200 ? 2 : 0, maximumFractionDigits: 2 });
}

export function renderSparkline(values, isPositive = true, width = 88, height = 30) {
  if (!Array.isArray(values) || values.length < 2) return '';
  const min = Math.min(...values);
  const max = Math.max(...values);
  const range = Math.max(max - min, 0.01);
  const pad = 3;
  const pts = values.map((v, i) => {
    const x = pad + (i / (values.length - 1)) * (width - pad * 2);
    const y = height - pad - ((v - min) / range) * (height - pad * 2);
    return `${x.toFixed(1)},${y.toFixed(1)}`;
  });

  const color = isPositive ? '#059669' : '#dc2626';
  const fillId = `sp_${Math.random().toString(36).slice(2, 8)}`;
  const areaPts = `${pts[0].split(',')[0]},${height} ${pts.join(' ')} ${pts[pts.length - 1].split(',')[0]},${height}`;

  return `
    <svg viewBox="0 0 ${width} ${height}" width="${width}" height="${height}" aria-hidden="true">
      <defs>
        <linearGradient id="${fillId}" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="${color}" stop-opacity="0.20"/>
          <stop offset="100%" stop-color="${color}" stop-opacity="0"/>
        </linearGradient>
      </defs>
      <polygon points="${areaPts}" fill="url(#${fillId})"/>
      <polyline points="${pts.join(' ')}" fill="none" stroke="${color}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>
    </svg>`;
}

/* Super-simple single-line beginner chart with range switch (1w | 1m | 3m) */
export function renderDetailChart(bars, sma20, sma50, summary, rangeKey = '1m') {
  if (!bars || bars.length < 2) return '<div class="muted">Not enough price history yet.</div>';

  const latestRaw = bars[bars.length - 1];
  const latestIso = latestRaw.date || latestRaw.Date || '';
  const latestDt = latestIso ? new Date(latestIso + 'T00:00:00') : null;

  let sliceBars = bars;
  let periodLabel = 'past 3 months';
  if (rangeKey === '1w') {
    periodLabel = 'past 1 week';
    if (latestDt && !Number.isNaN(latestDt.getTime())) {
      const cut = new Date(latestDt);
      cut.setDate(cut.getDate() - 7);
      const filtered = bars.filter(b => new Date((b.date || b.Date) + 'T00:00:00') >= cut);
      sliceBars = filtered.length >= 2 ? filtered : bars.slice(-6);
    } else {
      sliceBars = bars.slice(-6);
    }
  } else if (rangeKey === '1m') {
    periodLabel = 'past 1 month';
    if (latestDt && !Number.isNaN(latestDt.getTime())) {
      const cut = new Date(latestDt);
      cut.setDate(cut.getDate() - 30);
      const filtered = bars.filter(b => new Date((b.date || b.Date) + 'T00:00:00') >= cut);
      sliceBars = filtered.length >= 4 ? filtered : bars.slice(-22);
    } else {
      sliceBars = bars.slice(-22);
    }
  } else {
    periodLabel = 'past 3 months';
    sliceBars = bars.slice(-Math.min(90, bars.length));
  }

  const closes = sliceBars.map(b => Number(b.close ?? b.Close ?? 0));
  const lows = sliceBars.map(b => Number(b.low ?? b.Low ?? b.close ?? b.Close ?? 0));
  const highs = sliceBars.map(b => Number(b.high ?? b.High ?? b.close ?? b.Close ?? 0));

  const minLow = Math.min(...lows);
  const maxHigh = Math.max(...highs);
  const minClose = Math.min(...closes);
  const maxClose = Math.max(...closes);
  const minIdx = lows.indexOf(minLow);
  const maxIdx = highs.indexOf(maxHigh);
  const latestClose = closes[closes.length - 1];

  // Use bar right before slice as reference price so % change matches the summary table!
  const startBarIdx = Math.max(0, bars.length - sliceBars.length - 1);
  const refClose = bars.length > sliceBars.length
    ? Number(bars[startBarIdx].close ?? bars[startBarIdx].Close ?? closes[0])
    : Number(sliceBars[0].open ?? sliceBars[0].Open ?? closes[0]);

  const diffFromStart = latestClose - refClose;
  const pctFromStart = refClose > 0 ? (diffFromStart / refClose) * 100 : 0;
  const moveWord = diffFromStart >= 0
    ? `went up by <strong style="color:#047857;">+${pctFromStart.toFixed(1)}%</strong>`
    : `went down by <strong style="color:#b91c1c;">${pctFromStart.toFixed(1)}%</strong>`;

  const width = 460;
  const height = 228;
  const padL = 12;
  const padR = 68;
  const padT = 26;
  const padB = 30;

  // On 1w / 1m zoom closely to actual price range so ups & downs are very clear; show target/SL bands if visible
  const showBands = rangeKey === '3m' && !!summary;
  const allVals = showBands
    ? [...closes, minLow, maxHigh, Number(summary.targetPrice), Number(summary.stopLoss)]
    : [...closes, minLow, maxHigh];

  const rawMin = Math.min(...allVals.filter(Number.isFinite));
  const rawMax = Math.max(...allVals.filter(Number.isFinite));
  const margin = (rawMax - rawMin) * 0.16 || 1;
  const lo = rawMin - margin;
  const hi = rawMax + margin;
  const span = Math.max(hi - lo, 0.01);

  const plotW = width - padL - padR;
  const plotH = height - padT - padB;
  const xOf = (i) => padL + (i / Math.max(1, sliceBars.length - 1)) * plotW;
  const yOf = (v) => padT + (1 - (v - lo) / span) * plotH;

  const pts = closes.map((v, i) => `${xOf(i).toFixed(1)},${yOf(v).toFixed(1)}`);
  const areaPts = `${xOf(0).toFixed(1)},${padT + plotH} ${pts.join(' ')} ${xOf(sliceBars.length - 1).toFixed(1)},${padT + plotH}`;

  const yTarget = summary ? yOf(Number(summary.targetPrice)) : 0;
  const yStop = summary ? yOf(Number(summary.stopLoss)) : 0;
  const lastX = xOf(sliceBars.length - 1);
  const lastY = yOf(latestClose);

  const minX = xOf(minIdx);
  const minY = yOf(Math.min(closes[minIdx], minLow));
  const maxX = xOf(maxIdx);
  const maxY = yOf(Math.max(closes[maxIdx], maxHigh));

  const firstDate = fmtShortDate(sliceBars[0].date || sliceBars[0].Date || '');
  const midIdx = Math.floor(sliceBars.length / 2);
  const midDate = fmtShortDate(sliceBars[midIdx].date || sliceBars[midIdx].Date || '');

  const upPct = summary?.upsidePercent != null ? ` (+${Number(summary.upsidePercent).toFixed(1)}%)` : '';
  const dnPct = summary?.downsidePercent != null ? ` (-${Number(summary.downsidePercent).toFixed(1)}%)` : '';

  const goalLabelText = summary ? `Sell for Profit: ${fmtRs(summary.targetPrice)}${upPct}` : '';
  const stopLabelText = summary ? `Safety Stop: ${fmtRs(summary.stopLoss)}${dnPct}` : '';

  const targetInView = summary && yTarget >= padT - 4 && yTarget <= padT + plotH + 4;
  const stopInView = summary && yStop >= padT - 4 && yStop <= padT + plotH + 4;

  const alignFor = (x) => (x < padL + 52 ? 'start' : x > padL + plotW - 52 ? 'end' : 'middle');
  const lineColor = diffFromStart >= 0 ? '#059669' : '#0f172a';
  const fillTopColor = diffFromStart >= 0 ? '#059669' : '#64748b';

  return `
    <div style="margin-bottom:10px;">
      <div style="font-size:13.5px;color:#334155;line-height:1.45;">
        In the <strong>${periodLabel}</strong>, this stock ${moveWord}.
        Lowest was <strong style="color:#b91c1c;">${fmtRs(minLow)}</strong> and highest was <strong style="color:#047857;">${fmtRs(maxHigh)}</strong>.
        Now it is <strong>${fmtRs(latestClose)}</strong>.
      </div>
    </div>

    <svg viewBox="0 0 ${width} ${height}" style="width:100%;height:auto;display:block;background:#ffffff;border-radius:12px;border:1px solid #e5e7eb;" role="img" aria-label="Simple stock price chart for ${periodLabel}">
      <defs>
        <linearGradient id="simplePriceFill" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="${fillTopColor}" stop-opacity="0.16"/>
          <stop offset="100%" stop-color="${fillTopColor}" stop-opacity="0.01"/>
        </linearGradient>
      </defs>

      <!-- Gentle horizontal price guides -->
      ${[0, 0.5, 1].map(t => {
        const y = padT + t * plotH;
        const val = hi - t * span;
        return `
          <line x1="${padL}" y1="${y.toFixed(1)}" x2="${padL + plotW}" y2="${y.toFixed(1)}" stroke="#f1f5f9" stroke-width="1"/>
          <text x="${padL + plotW + 8}" y="${(y + 4).toFixed(1)}" fill="#64748b" font-size="10.5" font-weight="600">${fmtRs(Math.round(val))}</text>
        `;
      }).join('')}

      <!-- Safe green & red dashed target bands (when in view) -->
      ${targetInView ? `
        <line x1="${padL}" y1="${yTarget.toFixed(1)}" x2="${padL + plotW}" y2="${yTarget.toFixed(1)}" stroke="#059669" stroke-dasharray="6 4" stroke-width="1.5"/>
        <g transform="translate(${padL + 4}, ${Math.max(4, yTarget - 20).toFixed(1)})">
          <rect width="${Math.round(goalLabelText.length * 5.6 + 18)}" height="18" rx="9" fill="#ecfdf5" stroke="#a7f3d0" stroke-width="1"/>
          <text x="9" y="12.5" fill="#047857" font-size="9.5" font-weight="700">${goalLabelText}</text>
        </g>
      ` : ''}
      ${stopInView ? `
        <line x1="${padL}" y1="${yStop.toFixed(1)}" x2="${padL + plotW}" y2="${yStop.toFixed(1)}" stroke="#dc2626" stroke-dasharray="6 4" stroke-width="1.5"/>
        <g transform="translate(${padL + 4}, ${Math.min(height - padB - 4, yStop + 5).toFixed(1)})">
          <rect width="${Math.round(stopLabelText.length * 5.6 + 18)}" height="18" rx="9" fill="#fef2f2" stroke="#fecaca" stroke-width="1"/>
          <text x="9" y="12.5" fill="#b91c1c" font-size="9.5" font-weight="700">${stopLabelText}</text>
        </g>
      ` : ''}

      <!-- ONE clean price line -->
      <polygon points="${areaPts}" fill="url(#simplePriceFill)"/>
      <polyline points="${pts.join(' ')}" fill="none" stroke="${lineColor}" stroke-width="2.5" stroke-linejoin="round" stroke-linecap="round"/>

      <!-- Daily dots on 1-Week / 1-Month views so individual days are easy to see -->
      ${rangeKey === '1w' ? closes.map((v, i) => `
        <circle cx="${xOf(i).toFixed(1)}" cy="${yOf(v).toFixed(1)}" r="3.8" fill="#ffffff" stroke="${lineColor}" stroke-width="2"/>
      `).join('') : ''}

      <!-- Highest & Lowest markers -->
      <circle cx="${maxX.toFixed(1)}" cy="${yOf(closes[maxIdx]).toFixed(1)}" r="3.5" fill="#047857"/>
      <text x="${maxX.toFixed(1)}" y="${Math.max(12, yOf(closes[maxIdx]) - 8).toFixed(1)}" text-anchor="${alignFor(maxX)}" fill="#047857" font-size="9.5" font-weight="700">High ${fmtRs(maxHigh)}</text>

      <circle cx="${minX.toFixed(1)}" cy="${yOf(closes[minIdx]).toFixed(1)}" r="3.5" fill="#b91c1c"/>
      <text x="${minX.toFixed(1)}" y="${Math.min(height - padB + 4, yOf(closes[minIdx]) + 14).toFixed(1)}" text-anchor="${alignFor(minX)}" fill="#b91c1c" font-size="9.5" font-weight="700">Low ${fmtRs(minLow)}</text>

      <!-- Today dot + price pill -->
      <circle cx="${lastX.toFixed(1)}" cy="${lastY.toFixed(1)}" r="6" fill="#059669" stroke="#ffffff" stroke-width="2.5"/>
      <g transform="translate(${padL + plotW + 6}, ${Math.max(4, Math.min(height - 24, lastY - 9)).toFixed(1)})">
        <rect width="58" height="19" rx="6" fill="#0f172a"/>
        <text x="29" y="13" text-anchor="middle" fill="#ffffff" font-size="9.5" font-weight="700">${fmtRs(latestClose)}</text>
      </g>

      <!-- Friendly date labels -->
      <text x="${padL}" y="${height - 9}" fill="#64748b" font-size="10" font-weight="600">${firstDate}</text>
      <text x="${(padL + plotW / 2).toFixed(1)}" y="${height - 9}" text-anchor="middle" fill="#64748b" font-size="10" font-weight="600">${midDate}</text>
      <text x="${padL + plotW}" y="${height - 9}" text-anchor="end" fill="#047857" font-size="10" font-weight="700">Today</text>
    </svg>

    <div class="legend-row" style="margin-top:10px;">
      <span><i class="legend-dot" style="background:${lineColor}"></i>Daily price (${periodLabel})</span>
      <span><i class="legend-dot" style="background:#047857"></i>Highest</span>
      <span><i class="legend-dot" style="background:#b91c1c"></i>Lowest</span>
      ${showBands ? `<span><i class="legend-dot" style="background:#059669"></i>Sell Goal / Red = Safety Stop</span>` : ''}
    </div>`;
}

export function renderSipChart(yearlyRows) {
  if (!yearlyRows || yearlyRows.length === 0) return '';
  const width = 400;
  const height = 152;
  const padL = 8;
  const padR = 8;
  const padT = 12;
  const padB = 24;
  const maxTotal = Math.max(...yearlyRows.map(r => r.total), 1);
  const barGap = 5;
  const bw = Math.max(6, (width - padL - padR - barGap * (yearlyRows.length - 1)) / yearlyRows.length);

  return `
    <svg viewBox="0 0 ${width} ${height}" style="width:100%;height:auto;display:block;">
      ${yearlyRows.map((r, i) => {
        const x = padL + i * (bw + barGap);
        const totalH = (r.total / maxTotal) * (height - padT - padB);
        const invH = (r.invested / maxTotal) * (height - padT - padB);
        const yTotal = height - padB - totalH;
        const yInv = height - padB - invH;
        const showLabel = yearlyRows.length <= 12 || i === 0 || i === yearlyRows.length - 1 || (i + 1) % 5 === 0;
        return `
          <rect x="${x.toFixed(1)}" y="${yTotal.toFixed(1)}" width="${bw.toFixed(1)}" height="${totalH.toFixed(1)}" rx="4" fill="#10b981"/>
          <rect x="${x.toFixed(1)}" y="${yInv.toFixed(1)}" width="${bw.toFixed(1)}" height="${invH.toFixed(1)}" rx="4" fill="#334155"/>
          ${showLabel ? `<text x="${(x + bw / 2).toFixed(1)}" y="${height - 6}" text-anchor="middle" fill="#64748b" font-size="9.5">Y${r.year}</text>` : ''}
        `;
      }).join('')}
    </svg>
    <div class="legend-row">
      <span><i class="legend-dot" style="background:#334155"></i>Money you put in</span>
      <span><i class="legend-dot" style="background:#10b981"></i>Extra profit earned</span>
    </div>`;
}
