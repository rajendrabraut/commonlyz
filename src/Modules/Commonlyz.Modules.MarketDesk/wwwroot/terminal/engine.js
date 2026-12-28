/*
 * MarketDesk engine: simulated markets, indicators, alerts, replay and a paper account, all in the browser.
 * Adapted from OpenTick, commit 5ca2a77 (https://github.com/RitOnchain/opentick).
 * MIT License, Copyright (c) 2026 RitOnchain. Full text: LICENSE.txt in this folder.
 */
(function (root) {
  'use strict';

  const SCALE = 1000000;
  const INITIAL_EQUITY_MICRO = 100000000000;
  const FEE_BPS = 4;
  const LEVERAGE = 10;
  const HISTORY_LIMIT = 500;
  // The same limits as the Rattle engine and server.
  const MAX_PENDING_ORDERS = 200, MAX_POSITIONS = 200, MAX_ALERTS = 200, MAINTENANCE_DIVISOR = 2;
  const MAX_INPUT_VALUE = 1e9;
  const TF_SECS = { '1m': 60, '5m': 300, '15m': 900, '30m': 1800, '1h': 3600, '4h': 14400, '1d': 86400, '1w': 604800 };

  // ---------- series ----------
  function resample(src, step) {
    const out = [];
    for (let i = 0; i < src.length; i++) {
      const c = src[i];
      const bucket = Math.floor(c.t / step) * step;
      const last = out[out.length - 1];
      if (last && last.t === bucket) {
        if (c.h > last.h) last.h = c.h;
        if (c.l < last.l) last.l = c.l;
        last.c = c.c;
        last.v += c.v;
      } else {
        out.push({ t: bucket, o: c.o, h: c.h, l: c.l, c: c.c, v: c.v });
      }
    }
    return out;
  }

  function findBarIndex(bars, t) {
    let lo = 0, hi = bars.length;
    if (hi === 0) return -1;
    while (lo < hi) {
      const mid = (lo + hi) >> 1;
      if (bars[mid].t <= t) lo = mid + 1; else hi = mid;
    }
    return lo - 1;
  }

  // ---------- indicators ----------
  const P = (t, v) => ({ t, v });
  function sma(c, p) {
    const n = c.length, out = [];
    if (p <= 0 || n < p) return out;
    let s = 0, i = 0;
    for (; i < p; i++) s += c[i].c;
    out.push(P(c[p - 1].t, s / p));
    for (; i < n; i++) { s += c[i].c - c[i - p].c; out.push(P(c[i].t, s / p)); }
    return out;
  }
  function ema(c, p) {
    const n = c.length, out = [];
    if (p <= 0 || n < p) return out;
    let s = 0, i = 0;
    for (; i < p; i++) s += c[i].c;
    const k = 2 / (p + 1);
    let prev = s / p;
    out.push(P(c[p - 1].t, prev));
    for (; i < n; i++) { prev = (c[i].c - prev) * k + prev; out.push(P(c[i].t, prev)); }
    return out;
  }
  function rsiValue(g, l) { return l === 0 ? (g === 0 ? 50 : 100) : 100 - 100 / (1 + g / l); }
  function rsi(c, p) {
    const n = c.length, out = [];
    if (p <= 0 || n <= p) return out;
    let gs = 0, ls = 0, i = 1;
    for (; i <= p; i++) { const d = c[i].c - c[i - 1].c; if (d > 0) gs += d; else ls -= d; }
    let ag = gs / p, al = ls / p;
    out.push(P(c[p].t, rsiValue(ag, al)));
    for (; i < n; i++) {
      const d = c[i].c - c[i - 1].c;
      ag = (ag * (p - 1) + (d > 0 ? d : 0)) / p;
      al = (al * (p - 1) + (d < 0 ? -d : 0)) / p;
      out.push(P(c[i].t, rsiValue(ag, al)));
    }
    return out;
  }
  function macd(c, f, s, sig) {
    const res = { macd: [], signal: [], hist: [] };
    if (f <= 0 || s <= f || sig <= 0) return res;
    const fast = ema(c, f), slow = ema(c, s), off = s - f;
    for (let i = 0; i < slow.length && i + off < fast.length; i++) res.macd.push(P(slow[i].t, fast[i + off].v - slow[i].v));
    const m = res.macd;
    if (m.length >= sig) {
      let sum = 0, j = 0;
      for (; j < sig; j++) sum += m[j].v;
      const k = 2 / (sig + 1);
      let prev = sum / sig;
      res.signal.push(P(m[sig - 1].t, prev));
      res.hist.push(P(m[sig - 1].t, m[sig - 1].v - prev));
      for (; j < m.length; j++) {
        prev = (m[j].v - prev) * k + prev;
        res.signal.push(P(m[j].t, prev));
        res.hist.push(P(m[j].t, m[j].v - prev));
      }
    }
    return res;
  }
  function bollinger(c, p, k) {
    const n = c.length, r = { upper: [], middle: [], lower: [] };
    if (p <= 0 || n < p) return r;
    for (let i = p - 1; i < n; i++) {
      let s = 0;
      for (let j = 0; j < p; j++) s += c[i - j].c;
      const mean = s / p;
      let vs = 0;
      for (let j = 0; j < p; j++) { const d = c[i - j].c - mean; vs += d * d; }
      const sd = Math.sqrt(vs / p), t = c[i].t;
      r.middle.push(P(t, mean)); r.upper.push(P(t, mean + k * sd)); r.lower.push(P(t, mean - k * sd));
    }
    return r;
  }
  function trueRange(c, pc) {
    const a = c.h - c.l, b = Math.abs(c.h - pc), d = Math.abs(c.l - pc);
    return a >= b && a >= d ? a : (b >= d ? b : d);
  }
  function atr(c, p) {
    const n = c.length, out = [];
    if (p <= 0 || n <= p) return out;
    let s = 0, i = 1;
    for (; i <= p; i++) s += trueRange(c[i], c[i - 1].c);
    let prev = s / p;
    out.push(P(c[p].t, prev));
    for (; i < n; i++) { prev = (prev * (p - 1) + trueRange(c[i], c[i - 1].c)) / p; out.push(P(c[i].t, prev)); }
    return out;
  }
  function stochastic(c, kp, dp) {
    const n = c.length, r = { k: [], d: [] };
    if (kp <= 0 || dp <= 0 || n < kp) return r;
    for (let i = kp - 1; i < n; i++) {
      let hi = c[i].h, lo = c[i].l;
      for (let j = 1; j < kp; j++) { const x = c[i - j]; if (x.h > hi) hi = x.h; if (x.l < lo) lo = x.l; }
      const span = hi - lo;
      r.k.push(P(c[i].t, span <= 1e-12 ? 50 : ((c[i].c - lo) / span) * 100));
    }
    if (r.k.length >= dp) {
      let s = 0, m = 0;
      for (; m < dp; m++) s += r.k[m].v;
      r.d.push(P(r.k[dp - 1].t, s / dp));
      for (; m < r.k.length; m++) { s += r.k[m].v - r.k[m - dp].v; r.d.push(P(r.k[m].t, s / dp)); }
    }
    return r;
  }
  function vwap(c, session) {
    const out = [];
    let pv = 0, vol = 0, sess = 0;
    for (let i = 0; i < c.length; i++) {
      const x = c[i];
      if (session > 0) {
        const s = Math.floor(x.t / session);
        if (i === 0 || s !== sess) { pv = 0; vol = 0; sess = s; }
      }
      const typ = (x.h + x.l + x.c) / 3;
      pv += typ * x.v; vol += x.v;
      out.push(P(x.t, vol > 0 ? pv / vol : typ));
    }
    return out;
  }

  // ---------- money ----------
  const big = BigInt;
  const notional = (price, qty) => Number((big(price) * big(qty)) / big(SCALE));
  const pnlMicro = (side, entry, mark, qty) => Number((big(side === 'LONG' ? mark - entry : entry - mark) * big(qty)) / big(SCALE));
  const feeMicro = (n) => Number((big(n) * big(FEE_BPS)) / 10000n);
  const toMicro = (v) => Math.round(v * SCALE);
  const fromMicro = (v) => v / SCALE;

  const ERR = {
    InvalidQuantity: 'Quantity must be greater than zero',
    InvalidPrice: 'Price, stop loss or take profit is on the wrong side of the market',
    InsufficientMargin: 'Not enough free margin',
    OrderNotFound: 'Order not found',
    PositionNotFound: 'Position not found',
    NoMarketPrice: 'No market price yet for this symbol',
    TooManyOrders: 'Too many pending orders (the limit is 200)',
    TooManyPositions: 'Too many open positions (the limit is 200)',
  };
  class EngineError extends Error {}

  function protectiveOk(side, ref, sl, tp) {
    if (sl < 0 || tp < 0) return false;
    return side === 'LONG' ? (sl === 0 || sl < ref) && (tp === 0 || tp > ref)
                           : (sl === 0 || sl > ref) && (tp === 0 || tp < ref);
  }
  const limitReached = (side, lim, p) => side === 'LONG' ? p <= lim : p >= lim;
  // Opening a long or closing a short buys at the ask; opening a short or closing a long sells at the bid.
  const openAt = (side, last, quote) => quote ? (side === 'LONG' ? quote.ask : quote.bid) : last;
  const closeAt = (side, last, quote) => quote ? (side === 'LONG' ? quote.bid : quote.ask) : last;
  const stopReached = (side, stop, p) => side === 'LONG' ? p >= stop : p <= stop;
  const pushBounded = (list, x) => { if (list.length >= HISTORY_LIMIT) list.shift(); list.push(x); };

  class PaperEngine {
    constructor() { this.lastPrices = new Map(); this.nextId = 1; this.rejectedTotal = 0; this.reset(); }
    reset() {
      this.balance = INITIAL_EQUITY_MICRO; this.realized = 0; this.fees = 0;
      this.orders = []; this.positions = []; this.fills = []; this.closed = [];
      // Pending orders that could not be filled when their price came (not enough margin then).
      this.rejected = [];
    }
    allocId() { return this.nextId++; }
    lastPrice(sym) { return this.lastPrices.get(sym); }
    setLastPrice(sym, p) { this.lastPrices.set(sym, p); }
    snapshot() {
      let margin = 0, unreal = 0;
      for (const p of this.positions) { margin += p.margin; unreal += p.pnl; }
      for (const o of this.orders) margin += o.reserved;
      const equity = this.balance + unreal;
      return { balance: this.balance, equity, marginUsed: margin, freeMargin: Math.max(0, equity - margin),
               realizedPnl: this.realized, unrealizedPnl: unreal, fees: this.fees };
    }
    placeOrder(sym, side, kind, qty, limit, stop, sl, tp, now, quote) {
      if (!(qty > 0)) throw new EngineError(ERR.InvalidQuantity);
      if (this.positions.length >= MAX_POSITIONS) throw new EngineError(ERR.TooManyPositions);
      const last = this.lastPrice(sym);
      if (!(last > 0)) throw new EngineError(ERR.NoMarketPrice);
      const market = openAt(side, last, quote);
      if ((kind === 'LIMIT' || kind === 'STOP_LIMIT') && !(limit > 0)) throw new EngineError(ERR.InvalidPrice);
      if ((kind === 'STOP' || kind === 'STOP_LIMIT') && !(stop > 0)) throw new EngineError(ERR.InvalidPrice);
      // Stop and Stop-Limit orders whose stop the market has already reached.
      const stopHit = (kind === 'STOP' || kind === 'STOP_LIMIT') && stopReached(side, stop, market);
      const fillsNow = kind === 'MARKET' || (kind === 'LIMIT' && limitReached(side, limit, market))
        || (kind === 'STOP' && stopHit) || (kind === 'STOP_LIMIT' && stopHit && limitReached(side, limit, market));
      // Check the price the order will really fill at: the market's when it fills now, its own when it waits.
      const ref = fillsNow ? market : kind === 'STOP' ? stop : limit;
      if (!protectiveOk(side, ref, sl, tp)) throw new EngineError(ERR.InvalidPrice);
      const req = Math.trunc(notional(ref, qty) / LEVERAGE);
      if (req + feeMicro(notional(ref, qty)) > this.snapshot().freeMargin) throw new EngineError(ERR.InsufficientMargin);
      if (!fillsNow && this.orders.length >= MAX_PENDING_ORDERS) throw new EngineError(ERR.TooManyOrders);
      // A Stop-Limit keeps its kind; `triggered` says its stop has been hit.
      const order = { id: this.allocId(), symbolId: sym, side, kind, status: 'PENDING', triggered: kind === 'STOP_LIMIT' && stopHit,
                      qty, limit, stop, sl, tp, reserved: req, createdMs: now };
      if (fillsNow) { order.status = 'FILLED'; order.reserved = 0; this.executeFill(order, market, now); }
      else this.orders.push(order);
      return order;
    }
    executeFill(order, price, now) {
      const n = notional(price, order.qty), fee = feeMicro(n);
      this.balance -= fee; this.fees += fee;
      pushBounded(this.fills, { id: this.allocId(), orderId: order.id, symbolId: order.symbolId, side: order.side, qty: order.qty, price, fee, ms: now });
      this.positions.push({ id: this.allocId(), symbolId: order.symbolId, side: order.side, qty: order.qty, entry: price, mark: price,
                            sl: order.sl, tp: order.tp, margin: Math.trunc(n / LEVERAGE), pnl: 0, openedMs: now });
    }
    closePosition(id, qty, now, reason = 'MANUAL', quote = null) {
      if (qty < 0) throw new EngineError(ERR.InvalidQuantity);
      const idx = this.positions.findIndex((p) => p.id === id);
      if (idx < 0) throw new EngineError(ERR.PositionNotFound);
      const pos = this.positions[idx];
      const exit = closeAt(pos.side, this.lastPrice(pos.symbolId) ?? pos.mark, quote);
      const cq = qty === 0 || qty >= pos.qty ? pos.qty : qty;
      const pnl = pnlMicro(pos.side, pos.entry, exit, cq);
      const fee = feeMicro(notional(exit, cq));
      this.balance += pnl - fee; this.realized += pnl; this.fees += fee;
      if (cq === pos.qty) this.positions.splice(idx, 1);
      else {
        const rem = pos.qty - cq;
        this.positions[idx] = { ...pos, qty: rem, margin: Number((big(pos.margin) * big(rem)) / big(pos.qty)), pnl: pnlMicro(pos.side, pos.entry, exit, rem) };
      }
      pushBounded(this.fills, { id: this.allocId(), orderId: 0, symbolId: pos.symbolId, side: pos.side === 'LONG' ? 'SHORT' : 'LONG', qty: cq, price: exit, fee, ms: now });
      const closed = { id: pos.id, symbolId: pos.symbolId, side: pos.side, qty: cq, entry: pos.entry, exit, pnl, fee, reason,
                       partial: cq < pos.qty, remaining: pos.qty - cq, ms: now };
      pushBounded(this.closed, closed);
      return closed;
    }
    modifyPosition(id, sl, tp) {
      const p = this.positions.find((x) => x.id === id);
      if (!p) throw new EngineError(ERR.PositionNotFound);
      if (!protectiveOk(p.side, p.mark, sl, tp)) throw new EngineError(ERR.InvalidPrice);
      p.sl = sl; p.tp = tp;
    }
    cancelOrder(id) {
      const i = this.orders.findIndex((o) => o.id === id);
      if (i < 0) throw new EngineError(ERR.OrderNotFound);
      const o = this.orders.splice(i, 1)[0]; o.status = 'CANCELLED'; return o;
    }
    maintenanceMargin() {
      let used = 0;
      for (const p of this.positions) used += p.margin;
      return Math.trunc(used / MAINTENANCE_DIVISOR);
    }
    mark(sym, price, now, quote = null) {
      this.setLastPrice(sym, price);
      // 0. Value this symbol's positions at the new price first, so the margin check for
      //    fills below sees the account as it stands at this price.
      for (const p of this.positions) if (p.symbolId === sym) { p.mark = price; p.pnl = pnlMicro(p.side, p.entry, price, p.qty); }
      // 1. Pending orders. A Stop-Limit whose stop is hit is marked triggered and rests as a limit.
      for (let i = 0; i < this.orders.length;) {
        const o = this.orders[i];
        if (o.symbolId !== sym) { i++; continue; }
        const at = openAt(o.side, price, quote);
        if (o.kind === 'STOP_LIMIT' && !o.triggered && stopReached(o.side, o.stop, at)) o.triggered = true;
        const trig = o.kind === 'LIMIT' ? limitReached(o.side, o.limit, at)
          : o.kind === 'STOP' ? stopReached(o.side, o.stop, at)
          : o.kind === 'STOP_LIMIT' ? o.triggered && limitReached(o.side, o.limit, at) : false;
        if (trig) {
          this.orders.splice(i, 1); o.reserved = 0;
          // The reservation is released; check the margin the fill needs at this price.
          const n = notional(at, o.qty), needed = Math.trunc(n / LEVERAGE) + feeMicro(n);
          if (needed > this.snapshot().freeMargin || this.positions.length >= MAX_POSITIONS) {
            o.status = 'REJECTED'; pushBounded(this.rejected, o); this.rejectedTotal++;
          } else { o.status = 'FILLED'; this.executeFill(o, at, now); }
          continue;
        }
        i++;
      }
      const toClose = [];
      for (const p of this.positions) {
        if (p.symbolId !== sym) continue;
        p.mark = price; p.pnl = pnlMicro(p.side, p.entry, price, p.qty);
        const exit = closeAt(p.side, price, quote);
        const hitSl = p.sl > 0 && (p.side === 'LONG' ? exit <= p.sl : exit >= p.sl);
        const hitTp = p.tp > 0 && (p.side === 'LONG' ? exit >= p.tp : exit <= p.tp);
        if (hitSl) toClose.push([p.id, 'STOP_LOSS']); else if (hitTp) toClose.push([p.id, 'TAKE_PROFIT']);
      }
      const closed = toClose.map(([id, r]) => this.closePosition(id, 0, now, r, quote));
      // 3. Liquidation: while equity is below the maintenance margin, close the biggest loser.
      for (let rounds = 0; this.positions.length && rounds <= MAX_POSITIONS; rounds++) {
        const maint = this.maintenanceMargin();
        if (maint <= 0 || this.snapshot().equity >= maint) break;
        let worst = this.positions[0];
        for (const p of this.positions) if (p.pnl < worst.pnl) worst = p;
        closed.push(this.closePosition(worst.id, 0, now, 'LIQUIDATION', worst.symbolId === sym ? quote : null));
      }
      return closed;
    }
  }

  // ---------- dom ----------
  function levelSize(i, seed) {
    let x = seed ^ (big(i + 1) * 0x9E3779B97F4A7C15n & 0xFFFFFFFFFFFFFFFFn);
    x ^= x >> 31n; x = (x * 0xBF58476D1CE4E5B9n) & 0xFFFFFFFFFFFFFFFFn; x ^= x >> 29n;
    return (i + 1) * 120000 + Number(x % 900000n);
  }
  function syntheticBook(sym, midMicro, tickMicro, levels) {
    const tick = tickMicro > 0 ? tickMicro : 1;
    const mid = Math.trunc(midMicro / tick) * tick;
    const seed = (big(mid) ^ (big(sym) << 40n)) & 0xFFFFFFFFFFFFFFFFn;
    const seed2 = seed ^ 0x5555555555555555n;
    const bids = [], asks = [];
    let cb = 0, ca = 0;
    for (let i = 0; i < levels; i++) {
      const bs = levelSize(i, seed), as = levelSize(i, seed2);
      cb += bs; ca += as;
      const bp = mid - i * tick;
      bids.push({ p: fromMicro(bp > 0 ? bp : tick), s: fromMicro(bs), c: fromMicro(cb) });
      asks.push({ p: fromMicro(mid + tick + i * tick), s: fromMicro(as), c: fromMicro(ca) });
    }
    const spread = bids.length && asks.length ? asks[0].p - bids[0].p : 0;
    const imbalance = cb + ca > 0 ? (cb - ca) / (cb + ca) : 0;
    return { bids, asks, spread, imbalance };
  }

  // ---------- geometry (alerts) ----------
  const ALERT_COOLDOWN_SEC = 30;
  function linePriceAt(a, t) {
    if (!a.enabled) return null;
    if (a.kind === 'horizontal') return a.p1;
    if (a.t2 === a.t1) return null;
    const lo = Math.min(a.t1, a.t2), hi = Math.max(a.t1, a.t2);
    const inside = a.kind === 'trendline' ? t >= lo && t <= hi : a.kind === 'ray' ? (a.t2 >= a.t1 ? t >= a.t1 : t <= a.t1) : true;
    if (!inside) return null;
    return a.p1 + ((a.p2 - a.p1) / (a.t2 - a.t1)) * (t - a.t1);
  }
  function evaluateAlerts(lines, sym, prev, price, now) {
    const fired = [];
    for (const a of lines) {
      if (a.symbolId !== sym) continue;
      const lp = linePriceAt(a, now);
      if (lp === null) continue;
      const crossed = (prev < lp) !== (price < lp);
      const cooled = a.last === 0 || (now >= a.last && now - a.last >= ALERT_COOLDOWN_SEC);
      if (crossed && cooled) { a.last = now; fired.push({ alertId: a.id, symbolId: sym, linePrice: lp, price, label: a.label, t: now }); }
    }
    return fired;
  }

  // ---------- replay ----------
  class Replay {
    constructor(len) { this.state = 'off'; this.len = len; this.cursor = Math.max(0, len - 1); this.speed = 1; this.tf = '1m'; }
    start(i) { this.state = 'paused'; this.seek(i); }
    stop() { this.state = 'off'; this.cursor = Math.max(0, this.len - 1); }
    play() { if (this.state !== 'off') this.state = 'playing'; }
    pause() { if (this.state !== 'off') this.state = 'paused'; }
    setSpeed(s) { if ([1, 2, 5, 10].includes(s)) this.speed = s; }
    seek(i) { this.cursor = this.len === 0 ? 0 : Math.min(Math.max(0, i), this.len - 1); }
    step() {
      if (this.state === 'off' || this.len === 0) return;
      const target = this.cursor + this.speed;
      if (target >= this.len - 1) { this.cursor = this.len - 1; this.state = 'paused'; } else this.cursor = target;
    }
    tick() { if (this.state === 'playing') this.step(); }
  }

  // ---------- adapters (seed data) ----------
  const MASK = 0xFFFFFFFFFFFFFFFFn;
  function makeRng(seed) {
    let x = seed & MASK;
    return function () {
      x ^= x >> 12n; x ^= (x << 25n) & MASK; x ^= x >> 27n;
      const mixed = (x * 0x2545F4914F6CDD1Dn) & MASK;
      return Number(mixed >> 11n) / 9007199254740992;
    };
  }
  const BASE = { 1: 96500, 2: 3420, 3: 218.5, 4: 2.45 };
  const MVOL = { 1: 0.00055, 2: 0.0007, 3: 0.00095, 4: 0.00105 };
  const TICK_MS = 500;
  const VSCALE = { 1: 14, 2: 160, 3: 2400, 4: 180000 };
  // Every simulated price is a function of the clock, so a reload shows the same past and saved drawings stay
  // on their candles. Days follow a random path that leans back towards BASE; minutes connect one day to the next.
  const EPOCH_DAY = 19723;   // 2024-01-01
  const DAY = 86400, DAY_MINUTES = 1440;
  const seedFor = (sym, salt, n = 0) => (0xA17C4A279E3779B9n ^ (big(sym) << 32n) ^ (big(salt) << 40n) ^ ((big(n) + 1n) * 0x9E3779B97F4A7C15n)) & MASK;
  const dayPaths = new Map();
  function dayOpen(sym, day) {
    if (!dayPaths.has(sym)) dayPaths.set(sym, { rng: makeRng(seedFor(sym, 1)), x: [0] });
    const path = dayPaths.get(sym), i = Math.max(0, day - EPOCH_DAY);
    while (path.x.length <= i) path.x.push(path.x[path.x.length - 1] * 0.985 + (path.rng() - 0.5) * 2 * MVOL[sym] * 38);
    return BASE[sym] * Math.exp(path.x[i]);
  }
  function withWicks(rng, t, o, c, vol, volume) {
    const span = o * vol * 0.8;
    return { t, o, h: Math.max(o, c) + rng() * span, l: Math.min(o, c) - rng() * span, c, v: volume * (0.3 + rng() * 1.7) };
  }
  const dayCache = new Map();
  function dayMinutes(sym, day) {
    const key = `${sym}:${day}`, cached = dayCache.get(key);
    if (cached) return cached;
    const rng = makeRng(seedFor(sym, 2, day)), start = dayOpen(sym, day), sum = [0];
    for (let i = 0; i < DAY_MINUTES; i++) sum.push(sum[i] + (rng() - 0.5) * 2 * MVOL[sym]);
    const pull = (Math.log(dayOpen(sym, day + 1) / start) - sum[DAY_MINUTES]) / DAY_MINUTES;
    const priceAt = (i) => start * Math.exp(sum[i] + pull * i);
    const bars = Array.from({ length: DAY_MINUTES }, (_, i) => withWicks(rng, day * DAY + i * 60, priceAt(i), priceAt(i + 1), MVOL[sym], VSCALE[sym]));
    if (dayCache.size >= 8) dayCache.delete(dayCache.keys().next().value);
    dayCache.set(key, bars);
    return bars;
  }
  const minuteBar = (sym, t) => dayMinutes(sym, Math.floor(t / DAY))[(t % DAY) / 60];
  // The price inside a minute: from the open through both extremes to the close, with a little noise.
  function priceDuring(bar, sym, tMs) {
    const f = Math.min(1, Math.max(0, (tMs / 1000 - bar.t) / 60));
    const path = bar.c >= bar.o ? [bar.o, bar.l, bar.h, bar.c] : [bar.o, bar.h, bar.l, bar.c], stops = [0, 0.3, 0.7, 1];
    const i = f < 0.3 ? 0 : f < 0.7 ? 1 : 2;
    const noise = (makeRng(seedFor(sym, 3, Math.floor(tMs / TICK_MS)))() - 0.5) * (bar.h - bar.l) * 0.2 * Math.min(1, f * 10, (1 - f) * 10);
    const p = path[i] + (path[i + 1] - path[i]) * (f - stops[i]) / (stops[i + 1] - stops[i]) + noise;
    return Math.min(bar.h, Math.max(bar.l, p));
  }
  const INSTRUMENTS = [
    { id: 1, symbol: 'BTCUSD', base: 'BTC', quote: 'USD', tick: 0.1, maxLeverage: 20 },
    { id: 2, symbol: 'ETHUSD', base: 'ETH', quote: 'USD', tick: 0.01, maxLeverage: 20 },
    { id: 3, symbol: 'SOLUSD', base: 'SOL', quote: 'USD', tick: 0.01, maxLeverage: 10 },
    { id: 4, symbol: 'XRPUSD', base: 'XRP', quote: 'USD', tick: 0.0001, maxLeverage: 10 },
  ];
  // Finished one-minute candles, the last one starting at endSec's minute.
  function minuteHistory(sym, minutes, endSec) {
    const end = Math.floor(endSec / 60) * 60;
    return Array.from({ length: minutes }, (_, i) => minuteBar(sym, end - (minutes - 1 - i) * 60));
  }
  // Daily candles for the days before the one that holds firstMinuteSec.
  function dailyHistory(sym, days, firstMinuteSec) {
    const first = Math.floor(firstMinuteSec / DAY) - days;
    return Array.from({ length: days }, (_, i) =>
      withWicks(makeRng(seedFor(sym, 4, first + i)), (first + i) * DAY, dayOpen(sym, first + i), dayOpen(sym, first + i + 1), MVOL[sym] * 38, VSCALE[sym] * DAY_MINUTES));
  }

  // ---------- the local backend: same API as the server ----------
  const HISTORY_MINUTES = 30 * 1440;
  const DAILY_DAYS = 700;

  // ---------- request checks shared by the in-browser backends (the same rules as the server) ----------
  const KINDS = ['MARKET', 'LIMIT', 'STOP', 'STOP_LIMIT'];
  // An amount from a request: 0 when absent; otherwise a finite number from 0 to 1e9.
  function amount(key, v) {
    if (v === undefined || v === null || v === '') return 0;
    const n = Number(v);
    if (!Number.isFinite(n)) throw new EngineError(`Parameter '${key}' must be a number`);
    if (n < 0 || n > MAX_INPUT_VALUE) throw new EngineError(`Parameter '${key}' must be a number from 0 to 1000000000`);
    return n;
  }
  function parseSide(v) {
    if (v === undefined || v === null || v === '') throw new EngineError("Parameter 'side' is required (LONG or SHORT)");
    const u = String(v).toUpperCase();
    if (u === 'LONG' || u === 'BUY') return 'LONG';
    if (u === 'SHORT' || u === 'SELL') return 'SHORT';
    throw new EngineError("Parameter 'side' must be LONG, SHORT, BUY or SELL");
  }
  // A price in micro-units (0 means not set) must sit on the instrument's tick grid.
  const onTick = (pMicro, tickMicro) => pMicro === 0 || !(tickMicro > 0) || pMicro % tickMicro === 0;
  const tickError = (tick) => `Prices must be multiples of the tick size ${tick}`;
  const orderOut = (o) => ({ id: o.id, symbolId: o.symbolId, side: o.side, kind: o.kind, status: o.status, triggered: !!o.triggered,
    qty: fromMicro(o.qty), limit: fromMicro(o.limit), stop: fromMicro(o.stop), sl: fromMicro(o.sl), tp: fromMicro(o.tp),
    reserved: fromMicro(o.reserved), createdMs: o.createdMs });
  const closedOut = (c) => ({ ...c, qty: fromMicro(c.qty), entry: fromMicro(c.entry), exit: fromMicro(c.exit), pnl: fromMicro(c.pnl),
    fee: fromMicro(c.fee), remaining: fromMicro(c.remaining || 0), partial: !!c.partial });

  class LocalBackend {
    constructor(opts = {}) {
      this.kind = 'local';
      const now = opts.nowSec ?? Math.floor(Date.now() / 1000);
      this.engine = new PaperEngine();
      this.markets = INSTRUMENTS.map((inst) => {
        const minutes = minuteHistory(inst.id, opts.minutes ?? HISTORY_MINUTES, now - 60);
        const m = { inst, minutes, dailyOld: dailyHistory(inst.id, DAILY_DAYS, minutes[0].t), last: 0, replay: new Replay(minutes.length), replayTime: 0 };
        m.last = this.advance(m, now * 1000);
        this.engine.setLastPrice(inst.id, toMicro(m.last));
        return m;
      });
      this.alerts = []; this.nextAlertId = 1; this.events = []; this.seq = 1; this.listeners = []; this.seenRejected = 0;
      if (opts.autoTick !== false) this.timer = setInterval(() => this.tick(Date.now()), TICK_MS);
    }
    market(sym) { const m = this.markets.find((x) => x.inst.id === sym); if (!m) throw new EngineError('Unknown symbol'); return m; }
    barsFor(m, tf, cutoff) {
      const all = m.minutes;
      const vis = cutoff == null ? all.length : findBarIndex(all, cutoff) + 1;
      const mins = vis === all.length ? all : all.slice(0, vis);
      if (tf === '1m') return mins.map((b) => ({ ...b }));
      const daily = () => m.dailyOld.filter((b) => cutoff == null || b.t <= cutoff).map((b) => ({ ...b })).concat(resample(mins, 86400));
      if (tf === '1d') return daily();
      if (tf === '1w') return resample(daily(), 604800);
      return resample(mins, TF_SECS[tf]);
    }
    replayCutoff(m) {
      if (m.replay.state === 'off') return null;
      const bars = this.barsFor(m, m.replay.tf, null);
      if (!bars.length) return null;
      return bars[Math.min(m.replay.cursor, bars.length - 1)].t + TF_SECS[m.replay.tf] - 1;
    }
    quote(m) {
      const b = syntheticBook(m.inst.id, toMicro(m.last), toMicro(m.inst.tick), 1);
      return { bid: b.bids[0].p, ask: b.asks[0].p };
    }
    microQuote(m) { const q = this.quote(m); return { bid: toMicro(q.bid), ask: toMicro(q.ask) }; }
    change24h(m) {
      const bars = m.minutes, now = bars[bars.length - 1].t, i = findBarIndex(bars, now - 86400);
      return i < 0 ? 0 : ((m.last - bars[i].c) / bars[i].c) * 100;
    }
    async instruments() {
      return this.markets.map((m) => ({ ...m.inst, last: m.last, ...this.quote(m), change24h: this.change24h(m) }));
    }
    async candles(q) {
      const m = this.market(q.symbol);
      const tf = TF_SECS[q.tf] ? q.tf : '1m';
      const limit = Math.min(5000, Math.max(10, q.limit || 500));
      // Indicators see the shown bars plus 1,500 earlier ones: enough for EMAs to settle
      // and for VWAP to start at its session, without scanning all 30 days each refresh.
      const bars = this.barsFor(m, tf, this.replayCutoff(m)).slice(-(limit + 1500));
      const shown = bars.slice(-limit);
      const from = shown.length ? shown[0].t : 0;
      const cut = (pts) => pts.filter((p) => p.t >= from && isFinite(p.v));
      const per = (v, d) => Math.min(500, Math.max(1, v || d));
      const bb = bollinger(bars, per(q.bb, 20), q.bbk > 0 && q.bbk <= 10 ? q.bbk : 2);
      const md = macd(bars, 12, 26, 9);
      const st = stochastic(bars, per(q.stochk, 14), per(q.stochd, 3));
      return {
        symbolId: q.symbol, tf, replay: m.replay.state, candles: shown,
        sma: cut(sma(bars, per(q.sma, 20))), ema: cut(ema(bars, per(q.ema, 50))),
        bbUpper: cut(bb.upper), bbMiddle: cut(bb.middle), bbLower: cut(bb.lower),
        vwap: cut(vwap(bars, tf === '1d' || tf === '1w' ? 0 : 86400)), rsi: cut(rsi(bars, per(q.rsi, 14))),
        macd: cut(md.macd), macdSignal: cut(md.signal), macdHist: cut(md.hist),
        atr: cut(atr(bars, per(q.atr, 14))), stochK: cut(st.k), stochD: cut(st.d),
      };
    }
    async dom(sym, levels = 12) { const m = this.market(sym); return syntheticBook(sym, toMicro(m.last), toMicro(m.inst.tick), Math.min(50, Math.max(1, levels))); }
    async account() {
      const e = this.engine, s = e.snapshot();
      const M = fromMicro;
      return {
        account: { balance: M(s.balance), equity: M(s.equity), marginUsed: M(s.marginUsed), freeMargin: M(s.freeMargin),
                   unrealizedPnl: M(s.unrealizedPnl), realizedPnl: M(s.realizedPnl), fees: M(s.fees) },
        positions: e.positions.map((p) => ({ id: p.id, symbolId: p.symbolId, side: p.side, qty: M(p.qty), entry: M(p.entry), mark: M(p.mark),
                                             sl: M(p.sl), tp: M(p.tp), margin: M(p.margin), pnl: M(p.pnl), openedMs: p.openedMs })),
        orders: e.orders.map(orderOut),
        fills: e.fills.slice(-100).reverse().map((f) => ({ ...f, qty: M(f.qty), price: M(f.price), fee: M(f.fee) })),
        closed: e.closed.slice(-100).reverse().map(closedOut),
        rejected: e.rejected.slice(-100).reverse().map(orderOut),
      };
    }
    async placeOrder(q) {
      const m = this.market(q.symbol);
      const side = parseSide(q.side);
      const kind = String(q.kind || 'MARKET').toUpperCase();
      if (!KINDS.includes(kind)) throw new EngineError("Parameter 'kind' must be MARKET, LIMIT, STOP or STOP_LIMIT");
      if (q.qty === undefined || q.qty === null || q.qty === '') throw new EngineError("Parameter 'qty' is required");
      const qty = toMicro(amount('qty', q.qty));
      if (!(qty > 0)) throw new EngineError(ERR.InvalidQuantity);
      const [price, stop, sl, tp] = ['price', 'stop', 'sl', 'tp'].map((k) => toMicro(amount(k, q[k])));
      const tick = toMicro(m.inst.tick);
      if (![price, stop, sl, tp].every((p) => onTick(p, tick))) throw new EngineError(tickError(m.inst.tick));
      const o = this.engine.placeOrder(q.symbol, side, kind, qty, price, stop, sl, tp, Date.now(), this.microQuote(m));
      return { ok: true, orderId: o.id, filled: o.status === 'FILLED' };
    }
    async cancelOrder(id) { this.engine.cancelOrder(id); return { ok: true }; }
    // No qty closes the whole position; a qty must be a positive amount.
    async closePosition(id, qty) {
      let q = 0;
      if (qty !== undefined && qty !== null) {
        q = toMicro(amount('qty', qty));
        if (!(q > 0)) throw new EngineError("Parameter 'qty' must be greater than zero; leave it out to close the whole position");
      }
      const pos = this.engine.positions.find((x) => x.id === id);
      const c = this.engine.closePosition(id, q, Date.now(), 'MANUAL', pos ? this.microQuote(this.market(pos.symbolId)) : null);
      return { ok: true, realizedPnl: fromMicro(c.pnl), fee: fromMicro(c.fee), partial: c.partial };
    }
    async modifyPosition(id, sl, tp) {
      const slM = toMicro(amount('sl', sl)), tpM = toMicro(amount('tp', tp));
      const p = this.engine.positions.find((x) => x.id === id);
      if (p) { const inst = this.market(p.symbolId).inst; if (!onTick(slM, toMicro(inst.tick)) || !onTick(tpM, toMicro(inst.tick))) throw new EngineError(tickError(inst.tick)); }
      this.engine.modifyPosition(id, slM, tpM); return { ok: true };
    }
    async resetAccount() { this.engine.reset(); this.seenRejected = this.engine.rejectedTotal; return { ok: true }; }
    async alertsList(sym) { return this.alerts.filter((a) => !sym || a.symbolId === sym).map(({ last, ...a }) => a); }
    async createAlert(q) {
      this.market(q.symbol);
      if (!(amount('p1', q.p1) > 0)) throw new EngineError("Parameter 'p1' must be a positive price");
      if (q.p2 !== undefined && q.p2 !== null && !(amount('p2', q.p2) > 0)) throw new EngineError("Parameter 'p2' must be a positive price");
      if (this.alerts.length >= MAX_ALERTS) throw new EngineError('Too many alerts (the limit is 200); delete some first');
      const kind = ['trendline', 'ray', 'extended'].includes(q.kind) ? q.kind : 'horizontal';
      if (kind !== 'horizontal' && q.t1 === q.t2) throw new EngineError('A sloped alert needs two different times');
      const label = String(q.label || '').slice(0, 80);
      const a = { id: this.nextAlertId++, symbolId: q.symbol, kind, t1: q.t1 || 0, p1: q.p1, t2: q.t2 || 0, p2: q.p2 ?? q.p1, enabled: true, label, last: 0 };
      this.alerts.push(a);
      const { last, ...out } = a;
      return { ok: true, alert: out };
    }
    async deleteAlert(id) {
      const i = this.alerts.findIndex((a) => a.id === id);
      if (i < 0) throw new EngineError('Alert not found');
      this.alerts.splice(i, 1); return { ok: true };
    }
    replayJson(m) {
      const bars = this.barsFor(m, m.replay.tf, null);
      return { ok: true, state: m.replay.state, tf: m.replay.tf, cursor: m.replay.cursor, len: bars.length, speed: m.replay.speed,
               time: bars[m.replay.cursor] ? bars[m.replay.cursor].t : 0, chartOnly: true };
    }
    // Records the time of the replay's current bar after a replay request moved the cursor.
    rememberReplayTime(m) {
      const bars = this.barsFor(m, m.replay.tf, null);
      if (bars.length) m.replayTime = bars[Math.min(m.replay.cursor, bars.length - 1)].t;
    }
    // Moves a running replay one clock tick. The history may have grown, been trimmed or
    // been refreshed since the last tick, so the length is set again and the cursor found
    // again from the time of the bar it was on (the first remaining bar if that one is gone).
    advanceReplay(m) {
      const r = m.replay;
      if (r.state === 'off') return;
      const bars = this.barsFor(m, r.tf, null);
      r.len = bars.length;
      r.seek(Math.max(0, findBarIndex(bars, m.replayTime)));
      r.tick();
      if (bars.length) m.replayTime = bars[Math.min(r.cursor, bars.length - 1)].t;
    }
    async replay(sym) { return this.replayJson(this.market(sym)); }
    async replayAction(q) {
      const m = this.market(q.symbol), r = m.replay;
      switch (q.action) {
        case 'start': {
          const tf = TF_SECS[q.tf] ? q.tf : '1m';
          const len = this.barsFor(m, tf, null).length;
          r.tf = tf; r.len = len; r.start(q.index ?? Math.max(0, len - 100)); break;
        }
        case 'play': r.play(); break;
        case 'pause': r.pause(); break;
        case 'step': if (r.state === 'playing') r.pause(); r.step(); break;
        case 'speed': r.setSpeed(q.value); break;
        case 'seek': r.seek(q.index || 0); break;
        case 'stop': r.len = this.barsFor(m, r.tf, null).length; r.stop(); break;
        default: throw new EngineError('Unknown replay action');
      }
      this.rememberReplayTime(m);
      return this.replayJson(m);
    }
    pushEvent(e) { this.events.push({ seq: this.seq++, ...e }); if (this.events.length > 200) this.events.shift(); }
    // Brings the market's candles up to tMs and returns the price then. Minutes missed while the tab or the PC
    // slept are filled in with their finished candles.
    advance(m, tMs) {
      const sym = m.inst.id, t = Math.floor(tMs / 60000) * 60, bars = m.minutes;
      let bar = bars[bars.length - 1];
      if (t < bar.t) return m.last;   // the clock was set back: hold the price until it catches up
      const full = minuteBar(sym, t);
      if (t > bar.t) {
        bars.pop();
        for (let missed = bar.t; missed < t; missed += 60) bars.push(minuteBar(sym, missed));
        bar = { t, o: full.o, h: full.o, l: full.o, c: full.o, v: 0 };
        bars.push(bar);
        for (let s = t * 1000; s < tMs; s += TICK_MS) { const p = priceDuring(full, sym, s); bar.h = Math.max(bar.h, p); bar.l = Math.min(bar.l, p); }
      }
      const price = priceDuring(full, sym, tMs);
      bar.c = price; bar.h = Math.max(bar.h, price); bar.l = Math.min(bar.l, price); bar.v = full.v * Math.min(1, (tMs / 1000 - t) / 60);
      this.trim(m);
      return price;
    }
    // Keeps about 30 days of minutes; older ones become daily candles.
    trim(m) {
      if (m.minutes.length <= HISTORY_MINUTES + DAY_MINUTES) return;
      const boundary = (Math.floor(m.minutes[0].t / DAY) + 1) * DAY;
      const cut = m.minutes.findIndex((b) => b.t >= boundary);
      if (cut > 0) { m.dailyOld.push(...resample(m.minutes.slice(0, cut), DAY)); m.minutes = m.minutes.slice(cut); }
    }
    tick(tMs) {
      const tSec = Math.floor(tMs / 1000);
      const newEvents = [];
      for (const m of this.markets) {
        const id = m.inst.id, prev = m.last, price = this.advance(m, tMs);
        m.last = price;
        for (const c of this.engine.mark(id, toMicro(price), tMs, this.microQuote(m))) {
          const e = { type: 'close', position: closedOut(c) };
          this.pushEvent(e); newEvents.push(e);
        }
        for (const f of evaluateAlerts(this.alerts, id, prev, price, tSec)) { const e = { type: 'alert', ...f }; this.pushEvent(e); newEvents.push(e); }
        this.advanceReplay(m);
      }
      // Pending orders the engine rejected at fill time.
      const eng = this.engine;
      if (eng.rejectedTotal > this.seenRejected) {
        for (const o of eng.rejected.slice(-(eng.rejectedTotal - this.seenRejected))) {
          const e = { type: 'rejected', order: orderOut(o) }; this.pushEvent(e); newEvents.push(e);
        }
        this.seenRejected = eng.rejectedTotal;
      }
      const s = this.engine.snapshot();
      const payload = {
        t: tMs,
        quotes: this.markets.map((m) => ({ id: m.inst.id, last: m.last, ...this.quote(m), change24h: this.change24h(m), replay: m.replay.state })),
        account: { balance: fromMicro(s.balance), equity: fromMicro(s.equity), marginUsed: fromMicro(s.marginUsed), freeMargin: fromMicro(s.freeMargin),
                   unrealizedPnl: fromMicro(s.unrealizedPnl), realizedPnl: fromMicro(s.realizedPnl), fees: fromMicro(s.fees) },
        events: newEvents,
      };
      for (const l of this.listeners) l(payload);
    }
    subscribe(cb) { this.listeners.push(cb); return () => { this.listeners = this.listeners.filter((x) => x !== cb); }; }
  }


  // ---------- saved settings ----------
  // Browser storage can be edited or left over from another version, so nothing in it is trusted:
  // only known indicators, tools and finite numbers come back.
  const PERIOD_LIMITS = { p: [1, 500], k: [0.5, 5], d: [1, 50] };
  function restoreIndicators(defaults, saved) {
    const out = {};
    for (const [key, def] of Object.entries(defaults)) {
      const got = saved && typeof saved === 'object' && Object.hasOwn(saved, key) && saved[key] ? saved[key] : {};
      out[key] = { ...def, on: typeof got.on === 'boolean' ? got.on : def.on };
      for (const [field, [min, max]] of Object.entries(PERIOD_LIMITS))
        if (def[field] !== undefined && Number.isFinite(got[field])) out[key][field] = Math.min(max, Math.max(min, field === 'k' ? got[field] : Math.round(got[field])));
    }
    return out;
  }
  const ONE_POINT = ['hline', 'vline', 'text'], TWO_POINT = ['trend', 'ray', 'ext', 'rect', 'fib'], FOUR_POINT = ['long', 'short'];
  const MAX_DRAWINGS = 500;
  const point = (p) => (p && Number.isFinite(p.t) && Number.isFinite(p.p) ? { t: p.t, p: p.p } : null);
  function restoreDrawings(saved) {
    const out = {};
    for (const { id: symbol } of INSTRUMENTS) {
      const list = saved && Array.isArray(saved[symbol]) ? saved[symbol].slice(0, MAX_DRAWINGS) : [];
      out[symbol] = list.flatMap((d) => {
        const need = !d ? null : ONE_POINT.includes(d.type) ? ['a'] : TWO_POINT.includes(d.type) ? ['a', 'b'] : FOUR_POINT.includes(d.type) ? ['a', 'b', 'sl', 'tp'] : null;
        if (!need || !Number.isFinite(d.id)) return [];
        const pts = Object.fromEntries(need.map((k) => [k, point(d[k])]));
        if (Object.values(pts).includes(null)) return [];
        // Alerts live only as long as the page, so a restored line never keeps an old alert id.
        const dw = { id: d.id, type: d.type, ...pts, color: typeof d.color === 'string' && /^#[0-9a-f]{6}$/i.test(d.color) ? d.color : '#f59e0b', alertId: null };
        if (d.type === 'text') dw.text = typeof d.text === 'string' ? d.text.slice(0, 120) : '';
        return [dw];
      });
    }
    return out;
  }

  const OT = {
    SCALE, TF_SECS, INSTRUMENTS, resample, findBarIndex, sma, ema, rsi, macd, bollinger, atr, stochastic, vwap,
    notional, pnlMicro, feeMicro, toMicro, fromMicro, PaperEngine, EngineError, syntheticBook, linePriceAt, evaluateAlerts,
    Replay, minuteHistory, dailyHistory, LocalBackend, restoreIndicators, restoreDrawings,
  };
  if (typeof module !== 'undefined' && module.exports) module.exports = OT;
  else root.OT = OT;
})(typeof window !== 'undefined' ? window : globalThis);
