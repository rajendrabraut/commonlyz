// MarketDesk engine checks. Run: node --test tests/MarketDesk
import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';

const OT = createRequire(import.meta.url)('../../src/Modules/Commonlyz.Modules.MarketDesk/wwwroot/terminal/engine.js');
const desk = () => new OT.LocalBackend({ autoTick: false, minutes: 3000 });
const quoteOf = async (be, id) => (await be.instruments()).find((i) => i.id === id);

test('a market buy fills at the ask and a market sell at the bid', async () => {
  for (const [side, price] of [['LONG', 'ask'], ['SHORT', 'bid']]) {
    const be = desk(), quote = await quoteOf(be, 1);
    assert.ok(quote.ask > quote.bid);
    await be.placeOrder({ symbol: 1, side, kind: 'MARKET', qty: 0.01 });
    assert.equal((await be.account()).positions[0].entry, quote[price]);
  }
});

test('closing pays the other side of the spread, so an instant round trip loses money', async () => {
  for (const [side, price] of [['LONG', 'bid'], ['SHORT', 'ask']]) {
    const be = desk(), quote = await quoteOf(be, 2);
    await be.placeOrder({ symbol: 2, side, kind: 'MARKET', qty: 1 });
    await be.closePosition((await be.account()).positions[0].id);
    const { closed, account } = await be.account();
    assert.equal(closed[0].exit, quote[price]);
    assert.ok(closed[0].pnl < 0);
    assert.ok(Math.abs(account.balance - (100000 + closed[0].pnl - account.fees)) < 0.01);
  }
});

test('bad quantities and off-grid prices are refused', async () => {
  const be = desk();
  for (const qty of [0, -1, NaN, Infinity, 'x', undefined, 1e12]) await assert.rejects(be.placeOrder({ symbol: 1, side: 'LONG', kind: 'MARKET', qty }));
  await assert.rejects(be.placeOrder({ symbol: 1, side: 'LONG', kind: 'LIMIT', qty: 0.01, price: 100.05 }));
  await assert.rejects(be.placeOrder({ symbol: 99, side: 'LONG', kind: 'MARKET', qty: 1 }));
  assert.equal((await be.account()).positions.length, 0);
});

const DEFAULTS = { sma: { on: true, p: 20, name: 'SMA' }, bb: { on: false, p: 20, k: 2, name: 'BB' } };

test('saved indicator settings keep only known, in-range values', () => {
  const got = OT.restoreIndicators(DEFAULTS, { sma: { on: 'yes', p: 1e9, name: '<img src=x onerror=1>' }, bb: { on: true, p: 14.6, k: 'x' }, evil: { on: true } });
  assert.deepEqual(got, { sma: { on: true, p: 500, name: 'SMA' }, bb: { on: true, p: 15, k: 2, name: 'BB' } });
  for (const junk of [null, 5, 'x', [], { sma: null }]) assert.deepEqual(OT.restoreIndicators(DEFAULTS, junk), DEFAULTS);
});

test('saved drawings are checked, and never bring back an old alert', () => {
  const line = { id: 1, type: 'trend', a: { t: 1, p: 2 }, b: { t: 3, p: 4 }, color: 'red;background:url(x)', alertId: 7, extra: 1 };
  const got = OT.restoreDrawings({ 1: [line, null, { ...line, type: 'script' }, { ...line, b: null }, { ...line, a: { t: 'x', p: 1 } }], 77: [line] });
  assert.deepEqual(got[1], [{ id: 1, type: 'trend', a: { t: 1, p: 2 }, b: { t: 3, p: 4 }, color: '#f59e0b', alertId: null }]);
  assert.equal(got[77], undefined);
  for (const junk of [null, 5, 'x', { 1: 'x' }]) assert.deepEqual(OT.restoreDrawings(junk)[1], []);
});

test('an order that fills at once is checked against the price it fills at', async () => {
  // Priced far from the market, these look almost free but would fill at the full market price.
  await assert.rejects(desk().placeOrder({ symbol: 1, side: 'SHORT', kind: 'LIMIT', qty: 100000, price: 0.1 }), /margin/i);
  await assert.rejects(desk().placeOrder({ symbol: 1, side: 'LONG', kind: 'STOP', qty: 100000, stop: 0.1 }), /margin/i);
  // This stop loss is fine for the typed limit, but already hit at the market price.
  const be = desk(), { ask } = await quoteOf(be, 1), limit = Math.round(ask * 2);
  await assert.rejects(be.placeOrder({ symbol: 1, side: 'LONG', kind: 'LIMIT', qty: 0.01, price: limit, sl: limit - 1000 }));
  assert.equal((await be.account()).positions.length, 0);
});

test('limits, stops and protective exits pay the spread too', async () => {
  for (const [side, open, close] of [['LONG', 'ask', 'bid'], ['SHORT', 'bid', 'ask']]) {
    const be = desk(), quote = await quoteOf(be, 1);
    await be.placeOrder({ symbol: 1, side, kind: 'LIMIT', qty: 0.01, price: Math.round(quote.last * (side === 'LONG' ? 1.1 : 0.9)) });
    assert.equal((await be.account()).positions[0].entry, quote[open]);
  }
  const e = new OT.PaperEngine(), q = (last) => ({ bid: last - 5, ask: last + 5 });
  e.setLastPrice(1, 100000000);
  e.placeOrder(1, 'LONG', 'LIMIT', 1000000, 90000000, 0, 0, 0, 0, q(100000000));
  e.mark(1, 90000000, 1, q(90000000));
  assert.equal(e.positions.length, 0, 'the ask is still above the limit');
  e.mark(1, 89999990, 2, q(89999990));
  assert.equal(e.positions[0].entry, 89999995);
  e.modifyPosition(e.positions[0].id, 80000000, 0);
  const [closed] = e.mark(1, 80000003, 3, q(80000003));
  assert.equal(closed.reason, 'STOP_LOSS');
  assert.equal(closed.exit, 79999998);
});

test('candles belong to the clock: a reload keeps the past, and a later visit has a new market', async () => {
  const at = Date.UTC(2026, 11, 28, 10, 30, 20) / 1000, open = (nowSec) => new OT.LocalBackend({ autoTick: false, minutes: 3000, nowSec });
  const candles = async (be) => (await be.candles({ symbol: 1, tf: '1m', limit: 1000 })).candles;
  const first = await candles(open(at)), later = await candles(open(at + 7200));
  const shared = later.filter((b) => b.t < first.at(-1).t && b.t >= first[0].t);
  assert.ok(shared.length > 800);
  for (const b of shared) assert.deepEqual(b, first.find((x) => x.t === b.t));
  assert.notDeepEqual(later.slice(-100).map((b) => b.c), first.slice(-100).map((b) => b.c));
  for (const [i, b] of first.entries()) {
    assert.ok(b.l > 0 && b.l <= Math.min(b.o, b.c) && b.h >= Math.max(b.o, b.c));
    if (i) assert.equal(b.t - first[i - 1].t, 60);
  }
});

test('a running page ends up with the same candles as a fresh one, also after the PC slept', async () => {
  const at = Date.UTC(2026, 11, 28, 23, 58, 40) / 1000, be = new OT.LocalBackend({ autoTick: false, minutes: 3000, nowSec: at });
  for (let s = 0; s < 90; s++) be.tick((at + s) * 1000);
  be.tick((at + 3600) * 1000);
  const fresh = new OT.LocalBackend({ autoTick: false, minutes: 3000, nowSec: at + 3600 });
  const last = async (b) => (await b.candles({ symbol: 2, tf: '1m', limit: 200 })).candles;
  assert.deepEqual((await last(be)).slice(0, -1), (await last(fresh)).slice(0, -1));
  assert.equal((await quoteOf(be, 2)).last, (await quoteOf(fresh, 2)).last);
});

test('a drawing with odd text or colour values cannot stop the page from starting', () => {
  const note = { id: 1, type: 'text', a: { t: 1, p: 1 } };
  const got = OT.restoreDrawings({ 1: [{ ...note, text: { toString: null } }, { ...note, text: 'hi', color: { toString: null } }] })[1];
  assert.deepEqual(got.map((d) => [d.text, d.color]), [['', '#f59e0b'], ['hi', '#f59e0b']]);
});
