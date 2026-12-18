// Aurelion Twin engine v1
// A copy of the campaign world that runs on its own, started from the live server's TwinFeed snapshot (+ terrain and Studio rules).
// Runs in node (the lab) and in the browser (the 3D mirror's lab mode). Read-only towards the server: it never sends anything back.
//
//   const twin = new Twin(snapshot, terrain, rulesLive, { seed: 1 });
//   twin.run(hours, { frameEvery: 1 });   // or twin.step(dtHours) yourself
//   twin.events   -> same shape as TwinFeed events (battle-start/end, siege-start/end, owner, village, war, peace, army, army-end)
//   twin.stats()  -> counts for comparing with the real server
//
// What is modelled (version 1): movement on the real terrain (sea and lakes blocked, mountains/forest/river slow),
// villagers, caravans, bandits around hideouts, looters, lord parties (bandit hunting, enemy hunting, recruiting, raiding),
// armies and sieges with assault, auto-resolve battles from troop count, mix and tier, respawns, war and peace,
// and these Studio rules: mapSpeed, looters, world-limits (bandits per hideout, caravans), noPlayerFiefs, offlineShield.
// Not modelled yet (listed in twin.notModelled): economy, hero births/deaths/marriage, elections, player behaviour.
(function (root) {
'use strict';

// ---------------------------------------------------------------- helpers
function rng(seed) { let a = seed >>> 0 || 1; return function () { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const dist = (ax, ay, bx, by) => Math.hypot(ax - bx, ay - by);
const clamp = (v, a, b) => v < a ? a : v > b ? b : v;
function b64(s) {
  if (typeof Buffer !== 'undefined') { const b = Buffer.from(s, 'base64'); return new Uint8Array(b.buffer, b.byteOffset, b.length); }
  const bin = atob(s), u = new Uint8Array(bin.length); for (let i = 0; i < bin.length; i++) u[i] = bin.charCodeAt(i); return u;
}

// min-heap on (key float, value int) for Dijkstra
class Heap {
  constructor(n) { this.k = new Float32Array(n); this.v = new Int32Array(n); this.n = 0; }
  push(key, val) {
    if (this.n >= this.k.length) { const k = new Float32Array(this.k.length * 2), v = new Int32Array(this.v.length * 2); k.set(this.k); v.set(this.v); this.k = k; this.v = v; }
    let i = this.n++; const K = this.k, V = this.v;
    while (i > 0) { const p = (i - 1) >> 1; if (K[p] <= key) break; K[i] = K[p]; V[i] = V[p]; i = p; }
    K[i] = key; V[i] = val;
  }
  pop() {
    const K = this.k, V = this.v, top = V[0]; this.topKey = K[0]; const n = --this.n; if (n === 0) return top;
    const key = K[n], val = V[n]; let i = 0;
    for (;;) { let c = 2 * i + 1; if (c >= n) break; if (c + 1 < n && K[c + 1] < K[c]) c++; if (K[c] >= key) break; K[i] = K[c]; V[i] = V[c]; i = c; }
    K[i] = key; V[i] = val; return top;
  }
}

// ---------------------------------------------------------------- terrain grid: speed factor per cell (0 = blocked)
const TERRAIN_SPEED = [[/open.?sea|coast|sea|ocean|lake|^water$|deep/i, 0], [/fording|bridge/i, .8], [/river|shallow/i, .3], [/mountain/i, .55], [/canyon/i, .65],
  [/snow/i, .6], [/forest/i, .75], [/swamp/i, .6], [/dune/i, .7], [/desert/i, .85], [/steppe|plain|rural|beach/i, 1], [/invalid/i, .5]];
function speedOf(name) { for (const [r, f] of TERRAIN_SPEED) if (r.test(name || '')) return f; return .9; }

class Grid {
  constructor(terrain, bounds) {
    if (terrain && terrain.types) {
      this.w = terrain.w; this.h = terrain.h; this.step = terrain.step; this.x0 = terrain.minX; this.y0 = terrain.minY;
      const tt = b64(terrain.types); this.speed = new Float32Array(this.w * this.h); this.type = tt;
      const f = {}; for (const k in terrain.names) f[k] = speedOf(terrain.names[k]);
      for (let i = 0; i < tt.length; i++) this.speed[i] = tt[i] === 255 ? 0 : (f[tt[i]] != null ? f[tt[i]] : .9);
      this.names = terrain.names; this.real = true;
    } else {   // no terrain yet: an open field over the map bounds
      this.step = 2; this.x0 = bounds.x0; this.y0 = bounds.y0; this.w = Math.ceil((bounds.x1 - bounds.x0) / 2); this.h = Math.ceil((bounds.y1 - bounds.y0) / 2);
      this.speed = new Float32Array(this.w * this.h).fill(1); this.type = null; this.names = {}; this.real = false;
    }
    // routing grid: half the resolution (2x2 cells), so every settlement's travel field fits in memory (Uint16 each)
    this.cw = Math.ceil(this.w / 2); this.chh = Math.ceil(this.h / 2); this.cs = new Float32Array(this.cw * this.chh);
    for (let j = 0; j < this.chh; j++) for (let i = 0; i < this.cw; i++) {
      let sum = 0, n = 0;
      for (let b = 0; b < 2; b++) for (let a = 0; a < 2; a++) { const x = 2 * i + a, y = 2 * j + b; if (x < this.w && y < this.h) { const v = this.speed[y * this.w + x]; if (v > 0) { sum += v; n++; } } }
      this.cs[j * this.cw + i] = n >= 2 ? sum / n : 0;
    }
    this.flows = new Map(); this.heap = new Heap(1 << 16); this.work = new Float32Array(this.cw * this.chh);
    this.dx = [1, -1, 0, 0, 1, 1, -1, -1]; this.dy = [0, 0, 1, -1, 1, -1, 1, -1]; this.dl = [1, 1, 1, 1, Math.SQRT2, Math.SQRT2, Math.SQRT2, Math.SQRT2];
  }
  cell(x, y) { const i = Math.floor((x - this.x0) / this.step), j = Math.floor((y - this.y0) / this.step); return (i < 0 || j < 0 || i >= this.w || j >= this.h) ? -1 : j * this.w + i; }
  cx(c) { return this.x0 + (c % this.w + .5) * this.step; }
  cy(c) { return this.y0 + (Math.floor(c / this.w) + .5) * this.step; }
  speedAt(x, y) { const c = this.cell(x, y); return c < 0 ? 0 : this.speed[c]; }
  // nearest passable cell (settlement gates can sit on the edge of a blocked cell)
  passableNear(c) {
    if (c >= 0 && this.speed[c] > 0) return c;
    if (c < 0) return -1;
    const i0 = c % this.w, j0 = Math.floor(c / this.w);
    for (let r = 1; r < 8; r++) for (let dj = -r; dj <= r; dj++) for (let di = -r; di <= r; di++) {
      if (Math.max(Math.abs(di), Math.abs(dj)) !== r) continue;
      const i = i0 + di, j = j0 + dj; if (i < 0 || j < 0 || i >= this.w || j >= this.h) continue;
      const k = j * this.w + i; if (this.speed[k] > 0) return k;
    }
    return -1;
  }
  // travel-time field to a target point on the routing grid (Dijkstra once per target, kept as Uint16 x10; 65535 = unreachable)
  ccell(x, y) { const i = Math.floor((x - this.x0) / (this.step * 2)), j = Math.floor((y - this.y0) / (this.step * 2)); return (i < 0 || j < 0 || i >= this.cw || j >= this.chh) ? -1 : j * this.cw + i; }
  cpass(c) {
    if (c >= 0 && this.cs[c] > 0) return c; if (c < 0) return -1;
    const W = this.cw, i0 = c % W, j0 = (c - i0) / W;
    for (let r = 1; r < 6; r++) for (let dj = -r; dj <= r; dj++) for (let di = -r; di <= r; di++) {
      if (Math.max(Math.abs(di), Math.abs(dj)) !== r) continue; const i = i0 + di, j = j0 + dj;
      if (i < 0 || j < 0 || i >= W || j >= this.chh) continue; const k = j * W + i; if (this.cs[k] > 0) return k;
    }
    return -1;
  }
  flow(key, tx, ty) {
    let f = this.flows.get(key); if (f !== undefined) return f;
    const W = this.cw, H = this.chh, S = this.cs, d = this.work, hp = this.heap; d.fill(Infinity); hp.n = 0;
    const t = this.cpass(this.ccell(tx, ty)); if (t < 0) { this.flows.set(key, null); return null; }
    d[t] = 0; hp.push(0, t);
    while (hp.n) {
      const c = hp.pop(), dc = hp.topKey; if (dc > d[c]) continue;
      const i = c % W, j = (c - i) / W, sc = S[c];
      for (let k = 0; k < 8; k++) {
        const ni = i + this.dx[k], nj = j + this.dy[k]; if (ni < 0 || nj < 0 || ni >= W || nj >= H) continue;
        const n = nj * W + ni, sn = S[n]; if (sn <= 0) continue;
        if (k >= 4 && (S[j * W + ni] <= 0 || S[nj * W + i] <= 0)) continue;   // no corner cutting past blocked cells
        const nd = Math.fround(dc + this.dl[k] * 2 / (sc + sn)); if (nd < d[n]) { d[n] = nd; hp.push(nd, n); }   // fround: compare at the stored precision
      }
    }
    f = new Uint16Array(W * H); for (let i = 0; i < f.length; i++) f[i] = isFinite(d[i]) ? Math.min(65534, Math.round(d[i] * 10)) : 65535;
    this.flows.set(key, f); return f;
  }
  // next waypoint towards the field's target from (x, y); null when there or unreachable
  nextOnFlow(f, x, y) {
    const c = this.cpass(this.ccell(x, y)); if (c < 0 || f[c] === 65535) return null;
    const W = this.cw, i = c % W, j = (c - i) / W; let best = c, bd = f[c];
    for (let k = 0; k < 8; k++) { const ni = i + this.dx[k], nj = j + this.dy[k]; if (ni < 0 || nj < 0 || ni >= W || nj >= this.chh) continue; const n = nj * W + ni; if (f[n] < bd) { bd = f[n]; best = n; } }
    if (best === c) return null;
    const bi = best % W, bj = (best - bi) / W; return [this.x0 + (bi + .5) * this.step * 2, this.y0 + (bj + .5) * this.step * 2];
  }
  // straight walk check (for short chases and roaming)
  clearLine(ax, ay, bx, by) {
    const n = Math.ceil(dist(ax, ay, bx, by) / (this.step * .7));
    for (let s = 1; s <= n; s++) { const t = s / n; if (this.speedAt(ax + (bx - ax) * t, ay + (by - ay) * t) <= 0) return false; }
    return true;
  }
}

// ---------------------------------------------------------------- the twin
const BANDIT_DEFAULT = /looter|bandit|raider|deserter|sea_raider/i;
const BASE_SPEED = { lord: 5.0, caravan: 4.6, villager: 4.1, bandit: 4.6, patrol: 5.0, custom: 4.5, other: 4.5 };   // native-like, before Studio mapSpeed
const BASE_TIER = { lord: 3.0, caravan: 2.6, villager: 1.0, bandit: 1.6, patrol: 2.8, custom: 2.0, other: 2.0 };

class Twin {
  constructor(snap, terrain, rulesLive, opt) {
    opt = opt || {};
    this.version = 1;
    this.r = rng(opt.seed || 1); this.seed = opt.seed || 1;
    this.h0 = snap.h || 0; this.h = this.h0; this.seq = 0; this.events = []; this.frames = []; this.nextBattle = 1; this.nextArmy = 1; this.nextParty = 1;
    this.rules = (rulesLive && rulesLive.rules) || {}; this.master = !rulesLive || rulesLive.enabled !== false;
    this.limits = Object.assign({ banditPartiesAroundEachHideout: 2, aiCaravansPerOwner: 1, maxLooterParties: 190, aiKingdomClanMaxParties: 2 }, opt.worldLimits || {});
    this.notModelled = ['economy (gold, trade, wages, prosperity growth)', 'hero births, deaths, marriages', 'elections and succession', 'what real players do', 'battles fought in 3D (the twin uses auto-resolve)'];
    this.tune = Object.assign({ sight: 32, banditSight: 18, huntBandits: .9, raidChance: .012, armyChance: .04, armyRatio: .9, fortDefense: 3.0, assaultRatio: 2.0, borderPatrol: .5, siegeHours: [20, 60], warPerDay: .004, peacePerDay: .01, recruitPerHour: 1.4, respawnHours: [24, 72] }, opt.tune || {});
    const xs = snap.settlements.map(s => s.x), ys = snap.settlements.map(s => s.y);
    this.bounds = snap.mapMaxX ? { x0: snap.mapMinX, y0: snap.mapMinY, x1: snap.mapMaxX, y1: snap.mapMaxY } : { x0: Math.min(...xs) - 30, y0: Math.min(...ys) - 30, x1: Math.max(...xs) + 30, y1: Math.max(...ys) + 30 };
    this.grid = new Grid(terrain, this.bounds);

    // world
    this.K = {}; for (const k of snap.kingdoms) this.K[k.id] = { id: k.id, name: k.name, dead: !!k.eliminated, wars: new Set(k.wars || []), allies: new Set(k.allies || []), color: k.color, armies: [] };
    this.C = {}; for (const c of snap.clans) this.C[c.id] = { id: c.id, name: c.name, kingdom: c.kingdom || '', minor: !!c.minor, player: !!c.player, tier: c.tier || 0, merc: !!c.merc, dead: !!c.eliminated, color: c.color };
    // wars of clans outside kingdoms (from the feed; older feeds: pairs learned from real battles, opt.knownWars)
    this.CW = new Map(); const addW = (a, b) => { if (!a || !b || a === b) return; if (!this.CW.has(a)) this.CW.set(a, new Set()); if (!this.CW.has(b)) this.CW.set(b, new Set()); this.CW.get(a).add(b); this.CW.get(b).add(a); };
    for (const c of snap.clans) (c.wars || []).forEach(w => addW(c.id, w));
    this.clanWarsFrom = snap.clans.some(c => c.wars) ? 'feed' : (opt.knownWars ? 'learned from real battles' : 'none');
    if (!snap.clans.some(c => c.wars) && opt.knownWars) opt.knownWars.forEach(([a, b]) => addW(a, b));
    this.S = {}; this.SL = [];
    for (const s of snap.settlements) { if (s.x == null) continue; const o = Object.assign({}, s); o.gx = s.gx != null ? s.gx : s.x; o.gy = s.gy != null ? s.gy : s.y; o.state = s.state || 'Normal'; o.siegeBy = null; o.stateUntil = 0; this.S[s.id] = o; this.SL.push(o); }
    this.towns = this.SL.filter(s => s.type === 'town'); this.forts = this.SL.filter(s => s.type === 'town' || s.type === 'castle');
    this.villages = this.SL.filter(s => s.type === 'village'); this.hideouts = this.SL.filter(s => s.type === 'hideout');
    this.online = new Set((snap.online || []).map(o => o.hero));
    this.banditFactions = new Set();
    for (const p of snap.parties) if (p.kind === 'bandit') this.banditFactions.add(p.faction);
    this.P = new Map();
    for (const p of snap.parties) { if (p.x == null) continue; this.addParty(p); }
    this.banditSeed = {}; for (const p of this.P.values()) if (p.kind === 'bandit') (this.banditSeed[p.faction] = this.banditSeed[p.faction] || []).push({ x: p.x, y: p.y, men: p.men, tier: p.tier, name: p.name, home: p.home });
    this.lootersTarget = Math.min(this.ruleOn('looters') ? (this.rules.looters.maxParties || 220) : this.limits.maxLooterParties, Math.max(20, this.countFaction('looters')));   // the server's count already holds the looters rule
    this.respawns = [];
    for (const k in this.K) for (const w of this.K[k].wars) if (this.K[w]) this.K[w].wars.add(k);
    // armies present in the snapshot
    const byArmy = {}; for (const p of this.P.values()) if (p.army) (byArmy[p.army] = byArmy[p.army] || []).push(p);
    for (const lid in byArmy) { const lead = this.P.get(lid); if (lead) this.makeArmy(lead, byArmy[lid].filter(x => x !== lead), true); }
  }

  // ---------------- rules
  ruleOn(k) { return this.master && this.rules[k] && this.rules[k].on; }
  speedOf(p) {
    let s = p.speed != null && p.speed > 0 ? p.speed : null;   // the server's own number already holds every model and rule
    if (s == null) {
      s = BASE_SPEED[p.kind] || 4.5;
      s *= 1 - clamp((p.men - 20) / 600, 0, .25);   // big parties are slower
      if (this.ruleOn('mapSpeed')) { const r = this.rules.mapSpeed; s = s * (r.percent != null ? r.percent : 100) / 100 + (r.flat || 0); }
    }
    return s;
  }

  // ---------------- parties
  addParty(src) {
    const p = Object.assign({}, src);
    p.id = p.id || ('twin_' + (this.nextParty++)); p.men = p.men || 0;
    p.tier = p.tier || BASE_TIER[p.kind] || 2; p.alive = true; p.busyUntil = 0; p.task = null; p.tx = null; p.ty = null; p.flowKey = null; p.waitUntil = 0; p.armyRef = null; p.battle = null;
    p.cap = p.kind === 'lord' ? Math.max(p.men, 60 + 25 * ((this.C[p.clan] || {}).tier || 2)) : p.men;
    p.home = this.homeOf(p); p.inS = p.in ? this.S[p.in] : null;
    if (p.inS) { p.x = p.inS.gx; p.y = p.inS.gy; }
    p.thinkAt = this.h + this.r() * 1.0;
    this.P.set(p.id, p); return p;
  }
  homeOf(p) {
    const near = (list) => { let b = null, bd = 1e9; for (const s of list) { const d = dist(s.x, s.y, p.x, p.y); if (d < bd) { bd = d; b = s; } } return b; };
    if (p.kind === 'bandit') return near(this.hideouts.filter(h => true));
    if (p.kind === 'villager') return near(this.villages.filter(v => v.kingdom === p.faction)) || near(this.villages);
    if (p.kind === 'caravan' || p.kind === 'patrol') return near(this.towns.filter(t => t.kingdom === p.faction)) || near(this.towns);
    if (p.kind === 'lord') return near(this.forts.filter(t => t.kingdom === p.faction)) || near(this.towns);
    return near(this.towns);
  }
  countFaction(f) { let n = 0; for (const p of this.P.values()) if (p.alive && p.faction === f) n++; return n; }
  isBandit(f) { return this.banditFactions.has(f) || BANDIT_DEFAULT.test(f || ''); }
  hostile(a, b) {
    if (a === b) return false;
    const ba = this.isBandit(a), bb = this.isBandit(b);
    if (ba || bb) return ba !== bb;
    const ka = this.K[a], kb = this.K[b];
    if (ka && kb) return ka.wars.has(b);
    const w = this.CW.get(a); return !!(w && w.has(b));
  }
  power(p) {
    if (!p.alive || p.men <= 0) return 0;
    const tierF = 1 + .32 * (clamp(p.tier, 1, 6) - 1);
    let mix = 1; if (p.inf != null && p.men > 0) mix = (p.inf * 1 + (p.rng || 0) * 1.1 + (p.cav || 0) * 1.35 + (p.heroes || 0) * 3) / Math.max(1, p.men);
    return p.men * tierF * mix;
  }
  shielded(p) {   // offlineShield: offline players' parties are left alone by the AI
    if (!this.ruleOn('offlineShield')) return false;
    const c = this.C[p.clan]; return !!(c && c.player && !this.online.has(p.leader));
  }

  // ---------------- events (TwinFeed shape)
  emit(type, d) { d.type = type; d.h = Math.round(this.h * 100) / 100; d.seq = ++this.seq; d.twin = 1; this.events.push(d); return d; }

  // ---------------- main loop
  run(hours, o) {
    o = o || {}; const dt = o.dt || .25, fe = o.frameEvery || 0; let nextFrame = this.h;
    const end = this.h + hours;
    while (this.h < end - 1e-9) {
      this.step(Math.min(dt, end - this.h));
      if (fe && this.h >= nextFrame - 1e-9) { this.frame(); nextFrame += fe; }
    }
    return this;
  }
  step(dt) {
    this.h += dt;
    for (const p of this.P.values()) {
      if (!p.alive || p.battle) continue;
      if (this.h >= p.thinkAt) { this.think(p); p.thinkAt = this.h + .75 + this.r() * .5; }
      this.move(p, dt);
    }
    this.contacts();
    this.battlesTick();
    this.siegesTick(dt);
    this.villagesTick();
    this.spawnTick(dt);
    if (Math.floor(this.h / 24) !== Math.floor((this.h - dt) / 24)) this.dailyTick();
  }

  // ---------------- decisions
  goTo(p, s, task) { p.task = task; p.dest = s; p.tx = s.gx; p.ty = s.gy; this.flowTo(p, s); p.inS = null; }
  flowTo(p, s) { p.flowKey = 's:' + s.id; p.flx = s.gx; p.fly = s.gy; }
  goPoint(p, x, y, task) { p.task = task; p.dest = null; p.tx = x; p.ty = y; p.flowKey = null; p.inS = null; }
  chase(p, q) { p.task = 'chase'; p.prey = q; p.dest = null; p.tx = q.x; p.ty = q.y; p.flowKey = null; p.inS = null; }
  nearestHostile(p, radius, test) {
    let best = null, bd = radius;
    for (const q of this.P.values()) {
      if (!q.alive || q === p || q.inS || q.battle || !this.hostile(p.faction, q.faction)) continue;
      const d = dist(p.x, p.y, q.x, q.y); if (d >= bd) continue;
      if (test && !test(q)) continue; bd = d; best = q;
    }
    return best;
  }
  think(p) {
    if (this.h < p.waitUntil) return;
    if (p.armyRef && p.armyRef.lead !== p) { const L = p.armyRef.lead; if (L && L.alive) { if (dist(p.x, p.y, L.x, L.y) > 1.5) this.goPoint(p, L.x, L.y, 'follow'); else p.task = 'follow'; return; } p.armyRef = null; }
    const k = p.kind;
    if (k === 'villager') return this.thinkVillager(p);
    if (k === 'caravan') return this.thinkCaravan(p);
    if (k === 'bandit') return this.thinkBandit(p);
    if (k === 'lord') return this.thinkLord(p);
    if (k === 'patrol') return this.thinkPatrol(p);
    if (!p.task && p.home) this.goTo(p, p.home, 'home');
  }
  arrived(p) { return p.tx == null || dist(p.x, p.y, p.tx, p.ty) < .8; }
  enter(p, s, hours) { p.inS = s; p.x = s.gx; p.y = s.gy; p.waitUntil = this.h + hours; p.task = null; p.tx = null; }
  thinkVillager(p) {
    const v = p.home; if (!v) return;
    const town = this.S[v.bound] || this.towns[0];
    if (p.task === 'toTown' && this.arrived(p)) { this.enter(p, town, 2 + this.r() * 3); p.next = 'home'; return; }
    if (p.task === 'home' && this.arrived(p)) { this.enter(p, v, 8 + this.r() * 10); p.next = 'toTown'; return; }
    if (!p.task) { if (p.next === 'home') this.goTo(p, v, 'home'); else this.goTo(p, town, 'toTown'); }
  }
  thinkCaravan(p) {
    if (p.task === 'trade' && this.arrived(p)) { this.enter(p, p.dest, 4 + this.r() * 6); return; }
    if (!p.task) {
      const ok = this.towns.filter(t => t !== p.inS && !this.hostile(p.faction, t.kingdom) && dist(t.x, t.y, p.x, p.y) < 260);
      if (ok.length) this.goTo(p, ok[Math.floor(this.r() * ok.length)], 'trade');
    }
  }
  thinkBandit(p) {
    const hide = p.home;
    if (p.task === 'chase') { const q = p.prey; if (!q || !q.alive || q.inS || (hide && dist(q.x, q.y, hide.x, hide.y) > 40)) p.task = null; else { p.tx = q.x; p.ty = q.y; return; } }
    const prey = this.nearestHostile(p, this.tune.banditSight, q => !this.shielded(q) && this.power(q) < this.power(p) * .8 && (!hide || dist(q.x, q.y, hide.x, hide.y) < 35));
    if (prey) return this.chase(p, prey);
    if (!p.task || this.arrived(p)) {
      const cx = hide ? hide.x : p.x, cy = hide ? hide.y : p.y;
      for (let t = 0; t < 6; t++) { const a = this.r() * 6.283, r = 4 + this.r() * 22, x = cx + Math.cos(a) * r, y = cy + Math.sin(a) * r; if (this.grid.speedAt(x, y) > 0 && this.grid.clearLine(p.x, p.y, x, y)) return this.goPoint(p, x, y, 'roam'); }
      if (hide) this.goTo(p, hide, 'roam');
    }
  }
  thinkPatrol(p) {
    const t = p.home; if (!t) return;
    const prey = this.nearestHostile(p, this.tune.sight, q => this.power(q) < this.power(p) * .9);
    if (prey) return this.chase(p, prey);
    if (!p.task || this.arrived(p)) { const a = this.r() * 6.283, r = 5 + this.r() * 15, x = t.x + Math.cos(a) * r, y = t.y + Math.sin(a) * r; if (this.grid.speedAt(x, y) > 0) this.goPoint(p, x, y, 'patrol'); }
  }
  thinkLord(p) {
    if (this.shielded(p)) return;   // offline player: stays where he is
    const K = this.K[p.faction], cw = this.CW.get(p.faction), atWar = (K && K.wars.size > 0) || !!(cw && [...cw].some(f => !this.isBandit(f)));   // clans outside kingdoms have their own wars
    if (p.armyRef && p.armyRef.lead === p) return this.thinkArmy(p);
    // weak: go recruit at home
    if (p.men < p.cap * .35 && p.task !== 'recruit') { const h = this.nearestOwnFort(p); if (h) return this.goTo(p, h, 'recruit'); }
    if (p.task === 'recruit') { if (this.arrived(p) && p.dest) this.enter(p, p.dest, 6 + this.r() * 10); return; }
    if (p.task === 'chase') { const q = p.prey; if (!q || !q.alive || q.inS || dist(p.x, p.y, q.x, q.y) > this.tune.sight * 1.6) p.task = null; else { p.tx = q.x; p.ty = q.y; return; } }
    if (p.task === 'raid') { if (p.dest && p.dest.state !== 'Normal') p.task = null; else if (this.arrived(p) && p.dest) { this.startRaid(p, p.dest); return; } else return; }
    if (p.task === 'defend') { if (!p.dest || !p.dest.siegeBy) p.task = null; else return; }
    // defend own besieged fort nearby
    if (atWar) for (const s of this.forts) if (s.siegeBy && s.kingdom === p.faction && dist(s.x, s.y, p.x, p.y) < 70) { this.goTo(p, s, 'defend'); return; }
    // enemies first, bandits next
    const pw = this.power(p);
    const foe = atWar ? this.nearestHostile(p, this.tune.sight, q => !this.isBandit(q.faction) && !this.shielded(q) && this.power(q) < pw * .85) : null;
    if (foe) return this.chase(p, foe);
    if (this.r() < this.tune.huntBandits) { const b = this.nearestHostile(p, this.tune.sight, q => this.isBandit(q.faction) && this.power(q) < pw * .9); if (b) return this.chase(p, b); }
    if (atWar && K && this.r() < this.tune.raidChance) {
      let best = null, bd = 60;
      for (const v of this.villages) if (v.state === 'Normal' && K.wars.has(v.kingdom)) { const d = dist(v.x, v.y, p.x, p.y); if (d < bd) { bd = d; best = v; } }
      if (best) return this.goTo(p, best, 'raid');
    }
    if (!p.task || this.arrived(p)) {   // patrol around the kingdom's forts
      let own = this.forts.filter(s => s.kingdom === p.faction);
      if (atWar && own.length && this.r() < this.tune.borderPatrol) own = this.borderForts(p.faction);   // at war: the forts that face the enemy
      const s = own.length ? own[Math.floor(this.r() * own.length)] : p.home;
      if (s) { const a = this.r() * 6.283, r = 4 + this.r() * 14, x = s.x + Math.cos(a) * r, y = s.y + Math.sin(a) * r; if (this.grid.speedAt(x, y) > 0) { p.task = 'patrol'; p.tx = x; p.ty = y; this.flowTo(p, s); p.dest = null; p.inS = null; } }
    }
  }
  borderForts(k) {   // own forts closest to an enemy fort (cached per day)
    const day = Math.floor(this.h / 24), key = k + ':' + day; this._bf = this._bf || {};
    if (this._bf[key]) return this._bf[key];
    const K = this.K[k], own = this.forts.filter(s => s.kingdom === k), foe = this.forts.filter(s => K && K.wars.has(s.kingdom));
    const scored = own.map(s => [s, Math.min(1e9, ...foe.map(f => dist(s.x, s.y, f.x, f.y)))]).sort((a, b) => a[1] - b[1]);
    return (this._bf[key] = scored.slice(0, Math.max(2, Math.ceil(scored.length / 3))).map(x => x[0]));
  }
  nearestOwnFort(p) { let b = null, bd = 1e9; for (const s of this.forts) if (s.kingdom === p.faction && !s.siegeBy) { const d = dist(s.x, s.y, p.x, p.y); if (d < bd) { bd = d; b = s; } } return b; }

  // ---------------- armies and sieges
  makeArmy(lead, members, quiet) {
    const a = { id: 'twin_army_' + (this.nextArmy++), lead, members: members.slice(), target: null, kingdom: lead.faction, since: this.h };
    lead.armyRef = a; members.forEach(m => { m.armyRef = a; });
    if (this.K[lead.faction]) this.K[lead.faction].armies.push(a);
    if (!quiet) this.emit('army', { id: a.id, kingdom: a.kingdom, leader: lead.leader || lead.id, parties: 1 + members.length });
    return a;
  }
  disband(a) {
    if (!a || a.ended) return; a.ended = true;
    [a.lead, ...a.members].forEach(m => { if (m && m.armyRef === a) { m.armyRef = null; m.task = null; } });
    const K = this.K[a.kingdom]; if (K) K.armies = K.armies.filter(x => x !== a);
    this.emit('army-end', { id: a.id });
  }
  armyPower(a) { return [a.lead, ...a.members].reduce((s, m) => s + (m.alive && m.armyRef === a ? this.power(m) : 0), 0); }
  fortPower(s) { return ((s.garrison || 0) + (s.militia || 0) * .6) * this.tune.fortDefense * (1 + .25 * (s.wall || 1)); }
  thinkArmy(p) {
    const a = p.armyRef;
    a.members = a.members.filter(m => m.alive && m.armyRef === a);
    if (this.h - a.since > 240 || (!a.members.length && this.h - a.since > 24)) return this.disband(a);
    if (a.target && a.target.kingdom === p.faction) a.target = null;   // already ours
    if (a.siege) return;   // sieging: siegesTick decides
    if (!a.target) {
      const K = this.K[p.faction]; if (!K || !K.wars.size) return this.disband(a);
      const ap = this.armyPower(a); let best = null, bs = -1;
      for (const s of this.forts) {
        if (!K.wars.has(s.kingdom) || s.siegeBy) continue;
        const d = dist(s.x, s.y, p.x, p.y); if (d > 180) continue;
        const ratio = ap / Math.max(1, this.fortPower(s)); if (ratio < this.tune.armyRatio) continue;
        const score = ratio / (1 + d / 60); if (score > bs) { bs = score; best = s; }
      }
      if (!best) { if (this.h - a.since > 48) this.disband(a); return; }
      a.target = best; this.goTo(p, best, 'siege');
      return;
    }
    if (this.arrived(p) || dist(p.x, p.y, a.target.x, a.target.y) < 2) this.startSiege(a, a.target);
  }
  startSiege(a, s) {
    if (s.siegeBy) return;
    a.siege = { s, until: this.h + this.tune.siegeHours[0] + this.r() * (this.tune.siegeHours[1] - this.tune.siegeHours[0]) * (s.wall || 1) / 2 };
    s.siegeBy = a; a.lead.task = 'siege'; a.lead.tx = null;
    this.emit('siege-start', { s: s.id, name: s.name, besieger: a.lead.leader || a.lead.id, kingdom: a.kingdom });
  }
  siegesTick() {
    for (const s of this.forts) {
      const a = s.siegeBy; if (!a) continue;
      if (a.ended || !a.lead.alive) { this.endSiege(s, null); continue; }
      // a relief force: defenders that reached the fort fight the besiegers
      for (const q of this.P.values()) if (q.alive && q.task === 'defend' && q.dest === s && !q.battle && dist(q.x, q.y, s.gx, s.gy) < 2.5) { if (this.power(q) >= this.armyPower(a) * .7) { this.startBattle(q, a.lead, 'siege-outside'); break; } q.task = null; }   // too weak to break the siege: it goes back to its own business
      if (this.h >= a.siege.until && !a.lead.battle) {
        const ap = this.armyPower(a), dp = this.fortPower(s);
        if (ap < dp * this.tune.assaultRatio) { this.endSiege(s, a); this.disband(a); continue; }   // not strong enough to storm the walls: the siege is lifted
        const win = this.r() < ap * ap / (ap * ap + dp * dp);
        const fake = { id: 'garrison:' + s.id, faction: s.kingdom, men: s.garrison || 0, leader: '' };
        const b = this.emit('battle-start', { id: this.nextBattle++, kind: 'assault', x: s.x, y: s.y, s: s.id, att: { faction: a.kingdom, leader: a.lead.leader || '', troops: [a.lead, ...a.members].reduce((n, m) => n + m.men, 0) }, def: { faction: s.kingdom, leader: '', troops: (s.garrison || 0) + Math.round(s.militia || 0) } });
        this.emit('battle-end', { id: b.id, kind: 'assault', s: s.id, winner: win ? 'attacker' : 'defender' });
        const ratio = Math.min(1, dp / Math.max(1, ap));
        [a.lead, ...a.members].forEach(m => { if (m.alive) m.men = Math.max(1, Math.round(m.men * (1 - (win ? .25 : .55) * ratio))); });
        if (win) { s.garrison = Math.round((s.garrison || 0) * .1); s.militia = Math.round((s.militia || 0) * .3); this.changeOwner(s, a); }
        else s.garrison = Math.max(5, Math.round((s.garrison || 0) * (1 - .5 * Math.min(1, ap / Math.max(1, dp)))));
        this.endSiege(s, a); this.disband(a);
      }
    }
  }
  endSiege(s, a) { if (!s.siegeBy) return; this.emit('siege-end', { s: s.id, name: s.name, owner: s.owner, kingdom: s.kingdom }); if (s.siegeBy.siege) s.siegeBy.siege = null; s.siegeBy = null; }
  changeOwner(s, a) {
    let clan = a.lead.clan; const c = this.C[clan];
    if (c && c.player && this.ruleOn('noPlayerFiefs')) {   // players' clans never get fiefs: the kingdom gives it to an AI clan
      const ai = Object.values(this.C).filter(x => x.kingdom === a.kingdom && !x.player && !x.dead && !x.minor);
      clan = ai.length ? ai[Math.floor(this.r() * ai.length)].id : clan;
    }
    const from = s.owner; s.owner = clan; s.kingdom = a.kingdom;
    for (const v of this.villages) if (v.bound === s.id) { v.owner = clan; v.kingdom = a.kingdom; }
    this.emit('owner', { s: s.id, name: s.name, from, to: clan, kingdom: a.kingdom });
  }

  // ---------------- raids and villages
  startRaid(p, v) {
    if (v.state !== 'Normal') { p.task = null; return; }
    v.state = 'BeingRaided'; v.raider = p; v.stateUntil = this.h + 5 + this.r() * 4; p.waitUntil = v.stateUntil; p.task = 'raiding';
    this.emit('village', { s: v.id, name: v.name, from: 'Normal', to: 'BeingRaided' });
    const b = this.emit('battle-start', { id: this.nextBattle++, kind: 'raid', x: v.x, y: v.y, s: v.id, att: { faction: p.faction, leader: p.leader || '', troops: p.men }, def: { faction: v.kingdom, leader: '', troops: Math.round(v.militia || 10) } });
    this.emit('battle-end', { id: b.id, kind: 'raid', winner: 'attacker' });
  }
  villagesTick() {
    for (const v of this.villages) {
      if (v.state === 'BeingRaided' && (this.h >= v.stateUntil || !v.raider || !v.raider.alive)) {
        const done = this.h >= v.stateUntil && v.raider && v.raider.alive;
        const to = done ? 'Looted' : 'Normal';
        this.emit('village', { s: v.id, name: v.name, from: 'BeingRaided', to }); v.state = to; v.stateUntil = this.h + 48 + this.r() * 48;
        if (v.raider) { v.raider.task = null; v.raider = null; }
      } else if (v.state === 'Looted' && this.h >= v.stateUntil) { this.emit('village', { s: v.id, name: v.name, from: 'Looted', to: 'Normal' }); v.state = 'Normal'; }
    }
  }

  // ---------------- movement
  move(p, dt) {
    if (p.inS) {   // inside a settlement: recruit if it is a lord at home
      if (p.kind === 'lord' && p.inS.kingdom === p.faction && p.men < p.cap) p.men = Math.min(p.cap, p.men + this.tune.recruitPerHour * dt * (1 + (p.inS.type === 'town' ? .5 : 0)));
      if (this.h >= p.waitUntil) { p.inS = null; }
      return;
    }
    if (p.tx == null || this.h < p.waitUntil) return;
    const sp = this.speedOf(p);
    let budget = sp * dt;
    for (let guard = 0; guard < 8 && budget > 1e-6; guard++) {
      let wx = p.tx, wy = p.ty;
      const d = dist(p.x, p.y, wx, wy); if (d < .05) break;
      if (d > this.grid.step * 4 || (p.flowKey && !this.grid.clearLine(p.x, p.y, wx, wy))) {
        let f = null;
        if (p.flowKey) f = this.grid.flow(p.flowKey, p.flx, p.fly);
        if (f) { const n = this.grid.nextOnFlow(f, p.x, p.y); if (n) { wx = n[0]; wy = n[1]; } }
        else if (!this.grid.clearLine(p.x, p.y, wx, wy)) {   // no field: go round through the nearest settlement's field
          const near = this.nearestSettlementTo(wx, wy); if (near && p.flowKey !== 's:' + near.id) { this.flowTo(p, near); continue; }
          p.task = null; p.tx = null; return;
        }
      }
      const terr = Math.max(.25, this.grid.speedAt(p.x, p.y) || .25);
      const dd = dist(p.x, p.y, wx, wy), go = Math.min(dd, budget * terr);
      if (dd > 0) { p.x += (wx - p.x) / dd * go; p.y += (wy - p.y) / dd * go; }
      budget -= go / terr;
      if (go < dd) break;
    }
    if (p.task === 'patrol' && p.flowKey && dist(p.x, p.y, p.tx, p.ty) < 12) p.flowKey = null;   // near the patrol point: walk straight
  }
  nearestSettlementTo(x, y) { let b = null, bd = 1e9; for (const s of this.SL) { const d = dist(s.x, s.y, x, y); if (d < bd) { bd = d; b = s; } } return b; }

  // ---------------- contacts and battles
  contacts() {
    for (const p of this.P.values()) {
      if (!p.alive || p.battle || p.task !== 'chase') continue;
      const q = p.prey; if (!q || !q.alive || q.battle || q.inS) { if (q && q.battle && dist(p.x, p.y, q.x, q.y) < 1.5) this.joinBattle(p, q.battle); else p.task = null; continue; }
      if (dist(p.x, p.y, q.x, q.y) < 1.0) this.startBattle(p, q, 'field');
    }
  }
  startBattle(att, def, kind) {
    const b = { id: this.nextBattle++, kind, x: (att.x + def.x) / 2, y: (att.y + def.y) / 2, A: [att], D: [def], end: this.h + .5 + this.r() * 1.5 };
    att.battle = b; def.battle = b; att.tx = null; def.tx = null;
    // friends close by join (both sides)
    for (const q of this.P.values()) {
      if (!q.alive || q.battle || q.inS || dist(q.x, q.y, b.x, b.y) > 3) continue;
      if (q.armyRef && (q.armyRef === att.armyRef || q.armyRef === def.armyRef)) { (q.armyRef === att.armyRef ? b.A : b.D).push(q); q.battle = b; continue; }
      if (q.kind !== 'lord' || this.shielded(q)) continue;
      if (q.faction === att.faction || (!this.hostile(q.faction, att.faction) && this.hostile(q.faction, def.faction))) { b.A.push(q); q.battle = b; }
      else if (q.faction === def.faction || (!this.hostile(q.faction, def.faction) && this.hostile(q.faction, att.faction))) { b.D.push(q); q.battle = b; }
    }
    (this.battles = this.battles || []).push(b);
    const side = L => ({ faction: L[0].faction, leader: L[0].leader || '', troops: L.reduce((n, m) => n + Math.round(m.men), 0) });
    this.emit('battle-start', { id: b.id, kind, x: Math.round(b.x * 10) / 10, y: Math.round(b.y * 10) / 10, s: '', att: side(b.A), def: side(b.D) });
    return b;
  }
  joinBattle(p, b) { if (b.A.includes(p) || b.D.includes(p)) return; (this.hostile(p.faction, b.D[0].faction) ? b.A : b.D).push(p); p.battle = b; p.task = null; }
  battlesTick() {
    if (!this.battles || !this.battles.length) return;
    const keep = [];
    for (const b of this.battles) {
      if (this.h < b.end) { keep.push(b); continue; }
      const pa = b.A.reduce((s, m) => s + this.power(m), 0), pd = b.D.reduce((s, m) => s + this.power(m), 0);
      const win = this.r() < (pa * pa) / Math.max(1e-6, pa * pa + pd * pd);
      const [W, L, pw, pl] = win ? [b.A, b.D, pa, pd] : [b.D, b.A, pd, pa];
      const r = pl / Math.max(1, pw);
      W.forEach(m => { m.men = Math.max(1, Math.round(m.men * (1 - clamp(.08 + .35 * r * r, .03, .6) * (.8 + .4 * this.r())))); m.battle = null; m.task = null; });
      L.forEach(m => { m.battle = null; this.lose(m, clamp(.55 + .4 * (1 - r), .5, 1)); });
      this.emit('battle-end', { id: b.id, kind: b.kind, s: '', winner: win ? 'attacker' : 'defender' });
    }
    this.battles = keep;
  }
  lose(m, share) {
    m.men = Math.round(m.men * (1 - share));
    if (m.kind === 'lord') {
      if (m.men < 8 || this.r() < .45) { this.removeParty(m, true); return; }   // the lord is taken; the party breaks up
      const h = this.nearestOwnFort(m); if (h) this.goTo(m, h, 'recruit');
    } else if (m.men < 4 || m.kind !== 'caravan' || this.r() < .6) this.removeParty(m, true);
  }
  removeParty(m, respawn) {
    if (!m.alive) return; m.alive = false; m.men = 0;
    if (m.armyRef) { const a = m.armyRef; if (a.lead === m) this.disband(a); else a.members = a.members.filter(x => x !== m); }
    if (respawn && m.kind !== 'bandit') this.respawns.push({ at: this.h + this.tune.respawnHours[0] + this.r() * (this.tune.respawnHours[1] - this.tune.respawnHours[0]), src: m });
  }

  // ---------------- spawning (Studio looters rule + world limits)
  spawnTick(dt) {
    // respawned lords, caravans, villagers
    if (this.respawns.length) {
      const due = this.respawns.filter(r => this.h >= r.at); this.respawns = this.respawns.filter(r => this.h < r.at);
      for (const r of due) {
        const s = r.src, at = s.kind === 'lord' ? (this.nearestOwnFort(s) || s.home) : s.home; if (!at) continue;
        const men = s.kind === 'lord' ? 20 + Math.round(this.r() * 15) : s.kind === 'villager' ? 8 + Math.round(this.r() * 10) : 25 + Math.round(this.r() * 15);
        const n = this.addParty({ id: s.id + '_' + (this.nextParty++), name: s.name, kind: s.kind, x: at.gx, y: at.gy, men, faction: at.kingdom || s.faction, clan: s.clan, leader: s.leader, in: at.id, inf: undefined });
        n.home = s.home; n.waitUntil = this.h + 2;
      }
    }
    // bandits (not looters): each faction drifts back to its count in the snapshot, reappearing where its parties were
    {
      const have = {}; for (const p of this.P.values()) if (p.alive && p.kind === 'bandit') have[p.faction] = (have[p.faction] || 0) + 1;
      for (const f in this.banditSeed) {
        if (f === 'looters') continue;
        const seed = this.banditSeed[f], miss = seed.length - (have[f] || 0); if (miss <= 0 || this.r() > dt * miss * .25) continue;
        const o = seed[Math.floor(this.r() * seed.length)], a = this.r() * 6.283, x = o.x + Math.cos(a) * 4, y = o.y + Math.sin(a) * 4;
        if (this.grid.speedAt(x, y) <= 0) continue;
        const p = this.addParty({ name: o.name, kind: 'bandit', x, y, men: Math.max(6, Math.round(o.men * (.6 + .5 * this.r()))), faction: f, clan: f, leader: '', tier: o.tier });
        p.home = o.home || p.home;
      }
    }
    // looters: back up to the target count, bigger and faster with the Studio looters rule
    const lr = this.ruleOn('looters') ? this.rules.looters : null;
    const spawnRate = (lr ? (lr.spawnPercent || 100) / 100 : 1) * .5;
    const have = this.countFaction('looters');
    if (have < this.lootersTarget && this.r() < spawnRate * dt * (this.lootersTarget - have) / 10) {
      const v = this.villages[Math.floor(this.r() * this.villages.length)];
      const a = this.r() * 6.283, r = 6 + this.r() * 18, x = v.x + Math.cos(a) * r, y = v.y + Math.sin(a) * r;
      if (this.grid.speedAt(x, y) > 0) {
        const size = Math.round((4 + this.r() * 8) * (lr ? (lr.sizePercent || 100) / 100 : 1));
        const p = this.addParty({ name: 'Looters', kind: 'bandit', x, y, men: size, faction: 'looters', clan: 'looters', leader: '', tier: 1 });
        p.home = { id: 'wild', x: v.x, y: v.y, gx: v.x, gy: v.y };
      }
    }
  }
  hideoutFaction(h) { if (!h._f) { let best = null, bd = 1e9; for (const p of this.P.values()) if (p.kind === 'bandit' && p.faction !== 'looters') { const d = dist(p.x, p.y, h.x, h.y); if (d < bd) { bd = d; best = p.faction; } } h._f = best; } return h._f; }
  factionName(f) { const c = this.C[f]; return c ? c.name : f; }

  // ---------------- daily: armies, war and peace, garrisons
  dailyTick() {
    for (const k in this.K) {
      const K = this.K[k]; if (K.dead || !K.wars.size) continue;
      if (K.armies.length >= 2 || this.r() > this.tune.armyChance * 4) continue;
      const lords = [...this.P.values()].filter(p => p.alive && p.kind === 'lord' && p.faction === k && !p.armyRef && !p.battle && !this.shielded(p) && p.men > p.cap * .4);
      if (lords.length < 3) continue;
      lords.sort((a, b) => this.power(b) - this.power(a));
      const lead = lords[0], mem = lords.slice(1).filter(m => dist(m.x, m.y, lead.x, lead.y) < 130).slice(0, 2 + Math.floor(this.r() * 4));
      if (mem.length >= 2) this.makeArmy(lead, mem, false);
    }
    const ids = Object.keys(this.K).filter(k => !this.K[k].dead);
    for (let i = 0; i < ids.length; i++) for (let j = i + 1; j < ids.length; j++) {
      const A = this.K[ids[i]], B = this.K[ids[j]];
      if (A.wars.has(B.id)) { if (this.r() < this.tune.peacePerDay) { A.wars.delete(B.id); B.wars.delete(A.id); this.emit('peace', { a: A.id, b: B.id }); } }
      else if (!A.allies.has(B.id) && this.r() < this.tune.warPerDay) { A.wars.add(B.id); B.wars.add(A.id); this.emit('war', { a: A.id, b: B.id }); }
    }
    for (const s of this.forts) if (!s.siegeBy) s.garrison = Math.min((s.garrison || 0) + 2, s.type === 'town' ? 450 : 250);   // garrisons refill slowly
  }

  // ---------------- output
  frame() {
    const ps = [];
    for (const p of this.P.values()) if (p.alive) ps.push([p.id, Math.round(p.x * 10) / 10, Math.round(p.y * 10) / 10, Math.round(p.men), p.inS ? p.inS.id : '']);
    this.frames.push({ h: Math.round(this.h * 100) / 100, parties: ps, owners: this.forts.map(s => s.kingdom) });
  }
  partyList() { return [...this.P.values()].map(p => ({ id: p.id, name: p.name, kind: p.kind, faction: p.faction, clan: p.clan, leader: p.leader })); }
  stats() {
    const per100 = 100 / Math.max(1e-6, this.h - this.h0), c = {};
    const cat = f => this.K[f] ? 'K' : this.isBandit(f) ? 'B' : 'M';
    let bs = 0, aw = 0, ends = 0;
    for (const e of this.events) {
      c[e.type] = (c[e.type] || 0) + 1;
      if (e.type === 'battle-start') { bs++; const k = cat(e.att.faction) + '-' + cat(e.def.faction); c['battle ' + k] = (c['battle ' + k] || 0) + 1; c['kind ' + e.kind] = (c['kind ' + e.kind] || 0) + 1; }
      if (e.type === 'battle-end') { ends++; if (e.winner === 'attacker') aw++; }
      if (e.type === 'village' && e.to === 'BeingRaided') c.raids = (c.raids || 0) + 1;
    }
    const rate = {}; for (const k in c) rate[k] = Math.round(c[k] * per100 * 10) / 10;
    const alive = [...this.P.values()].filter(p => p.alive);
    const byKind = {}; alive.forEach(p => byKind[p.kind] = (byKind[p.kind] || 0) + 1);
    const fiefs = {}; this.forts.forEach(s => fiefs[s.kingdom] = (fiefs[s.kingdom] || 0) + 1);
    return { hours: Math.round((this.h - this.h0) * 10) / 10, per100h: rate, attackerWins: ends ? Math.round(aw / ends * 1000) / 10 : null, parties: byKind, looters: this.countFaction('looters'), fiefs, wars: Object.values(this.K).filter(k => !k.dead).map(k => k.id + ':' + [...k.wars].join('/')) };
  }
}

// real-server events -> the same rates, for comparing
function realStats(events, snap) {
  const K = new Set((snap.kingdoms || []).map(k => k.id)), bandits = new Set((snap.parties || []).filter(p => p.kind === 'bandit').map(p => p.faction));
  const cat = f => K.has(f) ? 'K' : (bandits.has(f) || BANDIT_DEFAULT.test(f || '')) ? 'B' : 'M';
  // hours covered: sum of the stretches between feed starts (server restarts are gaps)
  let hours = 0, last = null; const c = {}; let aw = 0, ends = 0;
  for (const e of events) {
    if (e.type === 'start') { last = e.h; continue; }
    if (last != null && e.h > last) { hours += e.h - last; } last = e.h;
    c[e.type] = (c[e.type] || 0) + 1;
    if (e.type === 'battle-start') { const k = cat(e.att.faction) + '-' + cat(e.def.faction); c['battle ' + k] = (c['battle ' + k] || 0) + 1; c['kind ' + e.kind] = (c['kind ' + e.kind] || 0) + 1; }
    if (e.type === 'battle-end') { ends++; if (e.winner === 'attacker') aw++; }
    if (e.type === 'village' && e.to === 'BeingRaided') c.raids = (c.raids || 0) + 1;
  }
  const rate = {}; for (const k in c) rate[k] = Math.round(c[k] * 100 / Math.max(1e-6, hours) * 10) / 10;
  return { hours: Math.round(hours * 10) / 10, per100h: rate, attackerWins: ends ? Math.round(aw / ends * 1000) / 10 : null };
}

const api = { Twin, Grid, realStats, version: 1 };
if (typeof module !== 'undefined' && module.exports) module.exports = api; else root.AurelionTwin = api;
})(typeof globalThis !== 'undefined' ? globalThis : this);
