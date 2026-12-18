import { $ as e, $t as t, A as n, At as r, B as i, Bt as a, C as o, Ct as s, D as c, Dt as l, E as u, Et as d, F as f, Ft as p, G as m, Gt as h, H as g, Ht as _, I as v, It as y, J as b, Jt as x, K as S, Kt as C, L as w, Lt as T, M as E, Mt as D, N as O, Nt as ee, O as te, Ot as ne, P as re, Pt as ie, Q as ae, Qt as oe, R as se, Rt as k, S as A, St as ce, T as le, Tt as j, U as M, Ut as N, V as ue, Vt as de, W as fe, Wt as pe, X as me, Xt as he, Y as ge, Yt as _e, Z as ve, Zt as P, _t as ye, a as be, at as xe, b as Se, bt as Ce, c as we, ct as Te, d as Ee, dt as De, en as Oe, et as ke, f as Ae, ft as je, g as Me, gt as Ne, h as Pe, ht as Fe, i as Ie, it as Le, j as Re, jt as ze, k as Be, kt as Ve, l as He, lt as Ue, m as We, mt as Ge, n as Ke, nn as qe, nt as Je, o as Ye, ot as Xe, p as Ze, pt as Qe, q as $e, qt as et, r as tt, rn as nt, rt, s as it, st as at, t as ot, tn as st, tt as ct, u as lt, ut, v as dt, vt as ft, w as pt, wt as mt, x as ht, xt as gt, y as _t, yt as vt, z as yt, zt as bt } from "./logReport-Biw6-gzG.js";
import { BrowserWindow as xt, Menu as St, Tray as Ct, app as F, dialog as wt, ipcMain as I, nativeImage as Tt, nativeTheme as Et, screen as Dt, shell as Ot } from "electron";
import { access as kt, constants as At, copyFile as jt, cp as Mt, link as Nt, lstat as L, mkdir as R, open as Pt, readFile as z, readdir as B, readlink as Ft, realpath as It, rename as V, rm as H, stat as U, unlink as Lt, writeFile as Rt } from "node:fs/promises";
import W from "node:path";
import { fileURLToPath as zt } from "node:url";
import { EventEmitter as Bt } from "node:events";
import { execFile as Vt, spawn as Ht } from "node:child_process";
import { createHash as Ut, randomBytes as Wt, randomUUID as Gt } from "node:crypto";
import { cpus as Kt, freemem as qt, homedir as Jt, hostname as Yt, networkInterfaces as Xt, totalmem as Zt, userInfo as Qt } from "node:os";
import { createInterface as $t } from "node:readline";
import en, { createSocket as tn } from "node:dgram";
import { createReadStream as nn } from "node:fs";
import { inflateRawSync as rn } from "node:zlib";
import an from "node:vm";
import on from "node:http";
import { Readable as sn } from "node:stream";
//#region \0rolldown/runtime.js
var cn = (e, t) => () => (t || (e((t = { exports: {} }).exports, t), e = null), t.exports);
//#endregion
//#region shared/configSchema.ts
function ln(e) {
	return typeof e == "string";
}
function un(e) {
	return typeof e == "number" && Number.isFinite(e);
}
function dn(e) {
	return typeof e == "boolean";
}
function fn(e) {
	if (typeof e != "string" || e.trim() === "") return e;
	let t = Number(e);
	return Number.isFinite(t) ? t : e;
}
function pn(e) {
	return Object.keys(e);
}
function mn(e, t) {
	if (Object.hasOwn(e, t)) return t;
	let n = t.toLowerCase();
	return Object.keys(e).find((e) => e.toLowerCase() === n);
}
function hn(e, t) {
	let n = {
		values: {},
		unreadable: []
	};
	if (!x(t)) return n;
	for (let r of pn(e)) {
		let i = mn(t, r);
		if (i === void 0) continue;
		let a = e[r], o = a.fromFile ? a.fromFile(t[i]) : t[i];
		a.isValid(o) ? n.values[r] = o : n.unreadable.push(r);
	}
	return n;
}
function gn(e, t, n) {
	let r = {};
	for (let i of pn(e)) n[i] !== void 0 && n[i] !== t[i] && (r[i] = n[i]);
	return r;
}
function _n(e, t, n, r = N) {
	if (!x(t)) throw Error(r("errors.payloadObject", { label: n }));
	let i = new Set(pn(e)), a = Object.keys(t).filter((e) => !i.has(e));
	if (a.length > 0) throw Error(r("errors.unknownSettings", {
		label: n,
		fields: a.join(", ")
	}));
	let o = pn(e).filter((e) => Object.hasOwn(t, e)), s = o.filter((n) => !e[n].isValid(t[n]));
	if (s.length > 0) throw Error(r("errors.invalidTypes", {
		label: n,
		fields: s.join(", ")
	}));
	return Object.fromEntries(o.map((e) => [e, t[e]]));
}
//#endregion
//#region shared/saves.ts
var vn = 1048576;
function yn(e) {
	if (e.length < 4) return null;
	let t = new DataView(e.buffer, e.byteOffset, 4).getInt32(0, !0);
	return t >= 2 && t <= vn ? t : null;
}
function bn(e) {
	return typeof e == "number" && Number.isFinite(e) ? String(e) : typeof e == "string" && e.trim() ? e.trim() : null;
}
function xn(e) {
	if (e === null) return null;
	let t = Number(e.replace(",", "."));
	return Number.isFinite(t) ? Math.max(1, Math.floor(t)) : null;
}
function Sn(e) {
	let t;
	try {
		t = JSON.parse(e)?.List;
	} catch {
		return null;
	}
	if (typeof t != "object" || !t) return null;
	let n = t, r = typeof n.Modules == "string" ? n.Modules.split(";").map((e) => e.trim()).filter((e) => e) : null, i = bn(n.MainHeroLevel), a = i === null ? NaN : Number(i);
	return {
		modules: r,
		character: bn(n.CharacterName),
		level: Number.isInteger(a) && a >= 0 ? a : null,
		day: xn(bn(n.DayLong))
	};
}
function Cn(e, t) {
	return e.running || e.restarting ? e.saveName || t || null : e.externalServer && t || null;
}
function wn(e, t) {
	return e.toLowerCase() === t.toLowerCase();
}
function Tn(e, t, n) {
	return n === "win32" ? wn(e, t) : e === t;
}
function En(e, t) {
	return e.find((e) => e === t) ?? e.find((e) => wn(e, t)) ?? null;
}
function Dn(e, t = N) {
	let n = e.trim();
	return n ? n.toLowerCase().endsWith(".sav") ? t("saveName.sav") : n.toLowerCase().endsWith(".json") ? t("saveName.extension") : n === "." || n === ".." ? t("saveName.invalid") : /[<>:"/\\|?*]/.test(n) ? t("saveName.characters") : n.endsWith(".") || n.endsWith(" ") ? t("saveName.trailing") : /^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$/i.test(n) ? t("saveName.windows") : n.toLowerCase() === "default_new_game" ? t("saveName.blankReserved", { name: "default_new_game" }) : n.toLowerCase() === "default_new_game_warsails" ? t("saveName.warSailsReserved", { name: "default_new_game_warsails" }) : /\.backup[12]$/i.test(n) ? t("saveName.backupReserved") : null : t("saveName.required");
}
var On = /^(\d{4})(\d{2})(\d{2})-(\d{2})(\d{2})(\d{2})(?:-(\d+))?-(manual|auto|fixes|replaced|deleted|interrupted)\.sav$/i;
function kn(e) {
	let t = On.exec(e);
	if (!t) return null;
	let [n, r, i, a, o, s] = t.slice(1, 7).map(Number);
	return {
		createdAt: new Date(n, r - 1, i, a, o, s),
		kind: t[8].toLowerCase()
	};
}
function An(e, t, n = 1) {
	let r = (e) => String(e).padStart(2, "0");
	return `${`${e.getFullYear()}${r(e.getMonth() + 1)}${r(e.getDate())}-${r(e.getHours())}${r(e.getMinutes())}${r(e.getSeconds())}`}${n > 1 ? `-${n}` : ""}-${t}.sav`;
}
function jn(e) {
	let t = /^(.+)-(\d{4})(\d{2})(\d{2})-(\d{2})(\d{2})(\d{2})(?:-\d+)?(\.before-cut-save)?\.(?:sav|json)$/i.exec(e);
	if (!t) return null;
	let [n, r, i, a, o, s] = t.slice(2, 8).map(Number);
	return {
		save: t[1],
		createdAt: new Date(n, r - 1, i, a, o, s),
		beforeCut: t[8] !== void 0
	};
}
var Mn = {
	saveName: "saveauto1",
	autosaveMinutes: 5,
	password: "",
	port: 4200,
	logFile: !0,
	steam: !0,
	traceTick: !1,
	tracePublish: !1,
	traceBandits: !1,
	skipLateAi: !1,
	replayHero: !1,
	terrain: !1,
	scene: "",
	mode: ""
}, Nn = {
	isValid: un,
	fromFile: fn
}, Pn = {
	saveName: { isValid: ln },
	autosaveMinutes: Nn,
	password: { isValid: ln },
	port: Nn,
	logFile: { isValid: dn },
	steam: { isValid: dn },
	traceTick: { isValid: dn },
	tracePublish: { isValid: dn },
	traceBandits: { isValid: dn },
	skipLateAi: { isValid: dn },
	replayHero: { isValid: dn },
	terrain: { isValid: dn },
	scene: { isValid: ln },
	mode: { isValid: ln }
};
function Fn(e, t = N) {
	let n = {}, r = Dn(e.saveName, t);
	return r && (n.saveName = r), (!Number.isInteger(e.autosaveMinutes) || e.autosaveMinutes < 0) && (n.autosaveMinutes = t("serverConfig.autosaveInvalid")), e.password.length > 128 && (n.password = t("serverConfig.passwordTooLong")), (!Number.isInteger(e.port) || e.port < 1 || e.port > 65535) && (n.port = t("serverConfig.portInvalid")), n;
}
//#endregion
//#region electron/main/services/languageService.ts
var In = N;
function Ln(e) {
	return pe(e) ? (In = C(e), !0) : !1;
}
var G = (e, t) => In(e, t), Rn = "﻿";
async function zn(e) {
	try {
		return await z(e, "utf8");
	} catch (t) {
		if (!x(t) || t.code !== "ENOENT") throw t;
		return await Un(e) ? await z(e, "utf8") : null;
	}
}
var Bn = /* @__PURE__ */ new Map();
function Vn(e, t) {
	let n = process.platform === "win32" ? W.resolve(e).toLowerCase() : W.resolve(e), r = (Bn.get(n) ?? Promise.resolve()).then(t, t);
	return Bn.set(n, r.catch(() => void 0)), r;
}
function Hn(e, t) {
	return x(e) && e.code === t;
}
function Un(e) {
	return Vn(e, async () => {
		let t = W.dirname(e), n = await B(t).catch((e) => {
			if (Hn(e, "ENOENT")) return [];
			throw e;
		});
		if (n.includes(W.basename(e))) return !0;
		let r = rr(W.basename(e), n);
		if (r === null) return !1;
		let i = `${e}.${process.pid}.${Date.now()}.restore`;
		try {
			await jt(W.join(t, r), i), await Nt(i, e).catch(async (t) => {
				Hn(t, "EEXIST") || await U(e).then(() => !0, () => !1) || await V(i, e);
			});
		} finally {
			await Lt(i).catch(() => void 0);
		}
		return !0;
	});
}
async function Wn(e) {
	let t = W.dirname(e), n = await B(t).catch(() => []), r = n.filter((t) => t.startsWith(`${W.basename(e)}.`) && /^\d+\.\d+\.restore$/.test(t.slice(W.basename(e).length + 1)));
	for (let i of [...ir(W.basename(e), n), ...r]) await Lt(W.join(t, i)).catch(() => void 0);
}
function Gn(e) {
	return e.startsWith(Rn) ? e.slice(1) : e;
}
function Kn(e, t) {
	let { root: n, problem: r } = he(Gn(e));
	if (!r) return n;
	throw Error("notObject" in r ? G("errors.jsonObject", { file: t }) : G("errors.jsonParse", {
		file: t,
		...r
	}));
}
async function qn(e) {
	let t = await zn(e);
	if (t === null) return null;
	let n = Gn(t);
	return {
		text: n,
		...he(n)
	};
}
async function Jn(e) {
	let t = await qn(e);
	return t ? Kn(t.text, e) : null;
}
function Yn(e, t) {
	let n = Gn(e), r = qe(n, [], { allowTrailingComma: !0 });
	for (let e of t) {
		if (r?.type !== "object") return;
		let t = Object.create(null);
		for (let e of r.children ?? []) {
			let n = e.children?.[0]?.value;
			typeof n == "string" && (t[n] = e.children?.[1]);
		}
		let n = mn(t, e);
		r = n === void 0 ? void 0 : t[n];
	}
	return r?.type === "number" ? n.slice(r.offset, r.offset + r.length) : void 0;
}
function Xn(e, t) {
	let n = [], r = e, i = !0;
	for (let e of t) {
		let t = typeof e == "string" && x(r) ? mn(r, e) : void 0;
		n.push(t ?? e), i &&= t !== void 0, r = t === void 0 ? void 0 : r[t];
	}
	return {
		path: n,
		exists: i
	};
}
function Zn(e) {
	return {
		bom: e.startsWith(Rn) ? Rn : "",
		eol: e.includes("\r\n") ? "\r\n" : "\n"
	};
}
function Qn(e, n, r) {
	let i = qe(e, [], { allowTrailingComma: !0 }), a = i ? t(i, n)?.parent : void 0;
	if (!a) return e;
	let o = a.parent?.children?.at(-1) === a, s = Math.max(e.lastIndexOf("\n", a.offset - 1), e.lastIndexOf("\r", a.offset - 1)) + 1, c = e.slice(a.offset + a.length), l = RegExp(`^[ \\t]*,${o ? "?" : ""}[ \\t]*(?://[^\\r\\n]*)?(?:\\r\\n|\\n|$)`).exec(c);
	return e.slice(s, a.offset).trim() === "" && l ? e.slice(0, s) + c.slice(l[0].length) : P(e, Oe(e, n, void 0, { formattingOptions: r }));
}
async function $n(e, t) {
	let n = await Jn(e), r = n ? mn(n, "modules") : void 0;
	if (n && r !== void 0 && mt(n[r])) throw Error(G("mods.fullOrder"));
	await er(e, [{
		path: ["modules"],
		value: t
	}]);
}
async function er(e, t) {
	let n = await zn(e);
	if (n === null) throw Error(G("common.configNotCreated", { file: W.basename(e) }));
	let r = Kn(n, e), { bom: i, eol: a } = Zn(n), o = {
		insertSpaces: !0,
		tabSize: 2,
		eol: a
	}, s = t.reduce((e, t) => {
		let n = Xn(r, t.path);
		return t.value === void 0 ? n.exists ? Qn(e, n.path, o) : e : P(e, Oe(e, n.path, t.value, { formattingOptions: o }));
	}, n.slice(i.length));
	if (he(s).problem) throw Error(G("errors.editUnparsable", { file: W.basename(e) }));
	await ar(e, i + s);
}
async function tr(e, t, n) {
	let r = await zn(e);
	if (r === null) throw Error(G("common.configNotCreated", { file: W.basename(e) }));
	if (Kn(t, e), await nr(e) !== n) throw Error(G("modConfig.rawConflict"));
	let { bom: i, eol: a } = Zn(r);
	await ar(e, i + Gn(t).replace(/\r\n?/g, "\n").replace(/\n/g, a));
}
async function nr(e) {
	try {
		return (await U(e)).mtime.toISOString();
	} catch {
		return null;
	}
}
function rr(e, t) {
	let n = null;
	for (let r of ir(e, t)) {
		let e = Number(r.slice(0, -4).split(".").pop());
		(!n || e > n.time) && (n = {
			name: r,
			time: e
		});
	}
	return n?.name ?? null;
}
function ir(e, t) {
	return t.filter((t) => t.startsWith(`${e}.`) && t.endsWith(".bak") && /^\d+\.\d+$/.test(t.slice(e.length + 1, -4)));
}
function ar(e, t, n = {
	rename: V,
	platform: process.platform
}) {
	return Vn(e, () => or(e, t, n));
}
async function or(e, t, n) {
	let r = `${e}.${process.pid}.${Date.now()}.tmp`;
	await Rt(r, t, "utf8");
	let i = await Pt(r, "r+");
	try {
		await i.sync();
	} finally {
		await i.close();
	}
	try {
		await n.rename(r, e);
	} catch (t) {
		if (n.platform !== "win32") throw await Lt(r).catch(() => void 0), t;
		let i = `${e}.${process.pid}.${Date.now()}.bak`, a = await n.rename(e, i).then(() => !0, () => !1);
		try {
			await n.rename(r, e);
		} catch (t) {
			throw a && await n.rename(i, e).catch(() => void 0), await Lt(r).catch(() => void 0), t;
		}
		a && await Lt(i).catch(() => void 0);
	}
	await Wn(e);
}
//#endregion
//#region electron/main/services/dataDirectoryService.ts
var sr = "Mount and Blade II Bannerlord", cr = "CoopData", lr = "DedicatedServer", ur = "mod-config.json";
function K() {
	let e = process.env.BANNERLORD_USER_DIR?.trim();
	return e ? W.resolve(e) : W.join(dr(), lr);
}
function dr() {
	return W.join(F.getPath("documents"), sr, cr);
}
async function fr() {
	let e = process.env.COOP_DATA_DIR;
	if (e?.trim()) return e;
	let t = K();
	return await Un(W.join(t, ur)).catch(() => !1), await U(W.join(t, ur)).then((e) => e.isFile(), () => !1) ? t : dr();
}
//#endregion
//#region electron/main/services/serverConfigTemplate.ts
var pr = "{\n  // Bannerlord Coop dedicated server configuration — the single source of\n  // server settings. Comments and trailing commas are allowed in this file.\n  //\n  // This file lives IN the server's data folder, beside its saves and logs —\n  // created here on the first run, and never touched by a server reinstall or\n  // update. The folder itself is picked by the launcher's --data-dir parameter;\n  // unset, it is the Coop mod's folder inside Bannerlord's own user data:\n  //   Windows  Documents\\Mount and Blade II Bannerlord\\CoopData\\DedicatedServer\n  //   Linux    $HOME/Mount and Blade II Bannerlord/CoopData/DedicatedServer\n  // deliberately OUTSIDE the server's install folder, so re-downloading,\n  // re-unzipping or re-syncing the server can never take a world or a setting\n  // with it. The boot banner prints the paths in use (\"data :\" / \"conf :\").\n\n  // Save to host, from \"Game Saves\" in this folder (no .sav extension). If it\n  // does not exist, a fresh world is created from default_new_game.sav and\n  // saved under this name. Two previous generations are retained beside it as\n  // <saveName>.backup1 and <saveName>.backup2, including the paired JSON files.\n  \"saveName\": \"saveauto1\",\n\n  // Minutes between world autosaves; 0 disables autosaving.\n  \"autosaveMinutes\": 5,\n\n  // Connection password (up to 128 characters). Joining players are prompted\n  // for it; wrong or missing answers are rejected. Empty = no password.\n  \"password\": \"\",\n\n  // UDP port coop clients connect to (1-65535). Joining players must use this\n  // same port in the connect menu. Forward it if you use direct connect. Steam\n  // joins still advertise this port. Default 4200.\n  \"port\": 4200,\n\n  // Write everything the server prints to logs\\coop-server-*.log in this\n  // folder (one file per launch, newest 10 kept). false = console only.\n  \"logFile\": true,\n\n  // Advertise this server on Steam (public lobby, Steam friend joins, traffic\n  // relayed over Steam - no port forwarding needed) when a logged-in Steam\n  // client is running on this machine. false = direct connect on the configured\n  // UDP port (default 4200) only.\n  \"steam\": true,\n\n  // Extra modules loaded after Coop, in this order; each is a folder in\n  // engine\\Modules. The server ships two Coodsz modules that are always on:\n  // server tools (console commands and host rules) and Save Rescue (repairs\n  // known broken save data on every start). The launcher loads both on every\n  // start, listed or not, and skips one whose folder is missing or broken.\n  // Ids that start with DedicatedServer. load after the server's own module.\n  \"modules\": [\"DedicatedServer.CoodszTools\", \"DedicatedServer.CoopSaveRescue\"],\n\n  // GAMEPLAY settings (campaign difficulty, world aging) live in\n  // mod-config.json one level up, in the CoopData folder itself — one gameplay\n  // config shared with player-hosted co-op sessions on this account, created on\n  // the first boot and owned by the Coop mod. This file only configures the\n  // server process.\n\n  // Emit campaign tick breadcrumbs. This is verbose; enable it only when asked\n  // to capture tick-path evidence for a bug report.\n  \"traceTick\": false,\n\n  // Bracket every subscriber publish invocation. A ticking campaign can emit\n  // thousands of lines per minute; enable it only for a publish-path failure.\n  \"tracePublish\": false,\n\n  // Emit one bandit-party AI sample per campaign pulse. Enable it only when\n  // asked to capture bandit movement or settlement diagnostics.\n  \"traceBandits\": false,\n}\n", mr = "{\n  // Managed Linux hosts are direct-connect only until Linux Steam discovery is\n  // deliberately implemented and validated. The control plane copies this file\n  // into the persistent data directory only when no operator config exists.\n  \"saveName\": \"saveauto1\",\n  \"autosaveMinutes\": 5,\n  \"password\": \"\",\n  \"logFile\": true,\n  \"steam\": false,\n  \"traceTick\": false,\n  \"tracePublish\": false,\n  \"traceBandits\": false,\n}\n";
async function hr(e, t) {
	await Un(e) || (await R(W.dirname(e), { recursive: !0 }), await Rt(e, t === "linux" ? mr : pr, {
		encoding: "utf8",
		flag: "wx"
	}).catch((e) => {
		if (e.code !== "EEXIST") throw e;
	}));
}
//#endregion
//#region electron/main/services/serverConfigService.ts
var gr = "server-config.json";
function _r() {
	return W.join(K(), gr);
}
function vr(e) {
	let { values: t, unreadable: n } = hn(Pn, e);
	return {
		config: {
			...Mn,
			...t
		},
		stored: t,
		unreadable: n
	};
}
async function yr() {
	let e = _r(), t = K(), n = await Jn(e);
	if (!n) return {
		exists: !1,
		configPath: e,
		dataDirectory: t
	};
	let r = vr(n);
	return {
		exists: !0,
		...r,
		errors: Fn(r.config, G),
		configPath: e,
		dataDirectory: t,
		modifiedAt: await nr(e)
	};
}
async function br(e) {
	let t = _n(Pn, e, G("errors.serverConfigLabel"), G), n = t.saveName === void 0 ? t : {
		...t,
		saveName: t.saveName.trim()
	}, r = _r();
	await Sr();
	let i = await Jn(r);
	if (!i) throw Error(G("common.configNotCreated", { file: gr }));
	let a = vr(i), o = Object.fromEntries(Object.entries(Fn({
		...a.config,
		...n
	}, G)).filter(([e]) => Object.hasOwn(n, e)));
	if (Object.keys(o).length > 0) throw Error(G("serverConfig.validationErrors", { errors: Object.values(o).join(" ") }));
	let s = gn(Pn, a.stored, n), c = pn(Pn).filter((e) => s[e] !== void 0);
	return c.length > 0 && await er(r, c.map((e) => ({
		path: [e],
		value: s[e]
	}))), {
		...vr(await Jn(r) ?? {}),
		configPath: r,
		modifiedAt: await nr(r) ?? (/* @__PURE__ */ new Date()).toISOString()
	};
}
function xr() {
	return K();
}
async function Sr(e = process.platform) {
	await hr(_r(), e);
}
async function Cr(e) {
	await Sr(), await er(_r(), [{
		path: ["saveName"],
		value: e
	}]);
}
async function wr() {
	let e = await Jn(_r());
	if (!e) return null;
	let t = mn(e, "modules");
	return Fe(t === void 0 ? void 0 : e[t]);
}
async function Tr() {
	let e = await Jn(_r());
	if (!e) return null;
	let t = mn(e, "modules");
	return ie(t === void 0 ? void 0 : e[t]);
}
async function Er(e) {
	await $n(_r(), e);
}
//#endregion
//#region shared/setups.ts
var Dr = [
	"EU",
	"NA",
	"AS",
	"OC",
	"SA",
	"AF"
], Or = {
	min: 1,
	max: 168
}, kr = 253, Ar = {
	region: "EU",
	serverAddress: "",
	autoRestart: !1,
	autoRestartHours: 6,
	campaignMap: "",
	locked: !1,
	restartOnCrash: !1
};
function jr(e) {
	return typeof e == "string" && Dr.includes(e);
}
function Mr(e) {
	return typeof e == "number" && Number.isInteger(e) && e >= Or.min && e <= Or.max;
}
function Nr(e) {
	if (typeof e != "string" || e !== e.trim() || e.length > kr || /[\s\p{Cc}/\\]/u.test(e)) return "serverConfig.addressInvalid";
	if (e.startsWith("[") || e.endsWith("]")) {
		let t = /^\[(.*)\]$/.exec(e)?.[1];
		return t !== void 0 && Pr(t) ? null : /^\[.*\]:/.test(e) ? "serverConfig.addressPort" : "serverConfig.addressInvalid";
	}
	return e.includes(":") ? "serverConfig.addressPort" : null;
}
function Pr(e) {
	let t = e.split("::");
	if (t.length > 2) return !1;
	let n = (e) => e ? e.split(":") : [], r = n(t[0]), i = n(t[1]), a = t.length === 2 ? i : r, o = a.at(-1) ?? "", s = o.includes(".") && o.split(".").length === 4 && o.split(".").every((e) => /^(0|[1-9]\d{0,2})$/.test(e) && Number(e) <= 255);
	if (s && a.pop(), ![...r, ...i].every((e) => /^[0-9A-Fa-f]{1,4}$/.test(e))) return !1;
	let c = r.length + i.length + (s ? 2 : 0);
	return t.length === 2 ? c <= 7 : c === 8;
}
function Fr(e) {
	return Nr(e) === null;
}
function Ir(e) {
	if (!x(e)) return null;
	let { region: t, serverAddress: n, autoRestart: r, autoRestartHours: i } = e;
	return !jr(t) || !Fr(n) || typeof r != "boolean" || !Mr(i) ? null : {
		region: t,
		serverAddress: n,
		autoRestart: r,
		autoRestartHours: i
	};
}
function Lr(e) {
	return [
		"--pipe-input",
		...e.acceptEula ? ["--accept-eula"] : [],
		"--data-dir",
		e.dataDirectory,
		"--region",
		e.region
	];
}
var Rr = [
	"saveName",
	"autosaveMinutes",
	"password",
	"port",
	"steam",
	"logFile"
];
function zr(e) {
	return e.running || e.stopping || e.restarting || e.externalServer;
}
function Br(e, t) {
	return [...e].slice(0, Math.max(0, t)).join("");
}
function Vr(e, t = "") {
	return `${Br(e, 64 - [...t].length).trim()}${t}`;
}
function Hr(e, t) {
	return {
		saveName: e.saveName,
		autosaveMinutes: e.autosaveMinutes,
		password: e.password,
		port: e.port,
		steam: e.steam,
		logFile: e.logFile,
		modules: t
	};
}
function Ur(e, t) {
	return e.trim().toLowerCase() === t.trim().toLowerCase();
}
function Wr(e) {
	let { values: t } = hn(Pn, e ?? {}), n = e ? mn(e, "modules") : void 0;
	return Hr({
		...Mn,
		...t
	}, Fe(n === void 0 ? void 0 : e?.[n]));
}
function Gr(e, t) {
	let n = Vr(e);
	for (let r = 2; t.some((e) => Ur(e.name, n)); r++) n = Vr(e, ` ${r}`);
	return n;
}
function Kr(e, t, n) {
	let r = Vr([...e].filter((e) => e >= " " && !"<>:\"/\\|?*".includes(e)).join("")).replace(/[. ]+$/, "") || "setup", i = Dn(r) === null ? r : Vr(r, " save"), a = [...t.map((e) => e.saveName), ...n], o = i;
	for (let e = 2; a.some((e) => Ur(e, o)); e++) o = Vr(i, ` ${e}`);
	return o;
}
function qr(e, t, n, r = N) {
	let i = e.trim();
	return i ? /\p{Cc}/u.test(i) ? r("setups.nameCharacters") : [...i].length > 64 ? r("setups.nameTooLong", { max: 64 }) : t.some((e) => e.name !== n && Ur(e.name, i)) ? r("setups.nameTaken", { name: i }) : null : r("setups.nameEmpty");
}
function Jr(e, t = N) {
	let n = t("setups.defaultName");
	return {
		active: n,
		setups: [{
			name: n,
			...Wr(e),
			...Ar
		}]
	};
}
function Yr(e) {
	if (!x(e) || typeof e.name != "string" || !e.name.trim()) return null;
	let t = (t, n) => typeof e[t] == typeof n ? e[t] : n;
	return {
		...Object.fromEntries(Rr.map((t) => [t, Pn[t].isValid(e[t]) ? e[t] : Mn[t]])),
		modules: Fe(e.modules),
		name: e.name.trim(),
		region: jr(e.region) ? e.region : Ar.region,
		serverAddress: Fr(e.serverAddress) ? e.serverAddress : Ar.serverAddress,
		autoRestart: t("autoRestart", Ar.autoRestart),
		autoRestartHours: Mr(e.autoRestartHours) ? e.autoRestartHours : Ar.autoRestartHours,
		campaignMap: t("campaignMap", Ar.campaignMap),
		locked: t("locked", Ar.locked),
		restartOnCrash: t("restartOnCrash", Ar.restartOnCrash)
	};
}
function Xr(e) {
	if (!x(e) || !Array.isArray(e.setups)) return {
		setups: null,
		complete: !1
	};
	let t = [];
	for (let n of e.setups) {
		let e = Yr(n);
		e && !t.some((t) => Ur(t.name, e.name)) && t.push(e);
	}
	return t.length === 0 ? {
		setups: null,
		complete: !1
	} : {
		setups: {
			active: (t.find((t) => typeof e.active == "string" && Ur(t.name, e.active)) ?? t[0]).name,
			setups: t
		},
		complete: t.length === e.setups.length
	};
}
function Zr(e) {
	if (e === null) return {
		enabled: !1,
		hours: 0
	};
	let t;
	try {
		t = Xr(JSON.parse(e)).setups;
	} catch {
		return null;
	}
	if (!t) return null;
	let n = $r(t);
	return {
		enabled: n.autoRestart,
		hours: n.autoRestartHours
	};
}
function Qr(e) {
	if (e === null) return null;
	try {
		return Xr(JSON.parse(e)).setups?.active ?? null;
	} catch {
		return null;
	}
}
function $r(e) {
	return e.setups.find((t) => t.name === e.active) ?? e.setups[0];
}
function ei(e, t) {
	let n = $r(e), r = Wr(t), i = new Set(hn(Pn, t).unreadable), a = Object.fromEntries(Rr.filter((e) => i.has(e)).map((e) => [e, n[e]])), o = mn(t, "modules");
	return o !== void 0 && !Array.isArray(t[o]) && (r.modules = n.modules), {
		active: n.name,
		setups: e.setups.map((e) => e === n ? {
			...e,
			...r,
			...a
		} : e)
	};
}
function ti(e, t) {
	let { values: n, unreadable: r } = hn(Pn, t), i = {
		...Mn,
		...n
	};
	for (let e of r) delete i[e];
	let a = gn(Pn, i, Hr({
		...Mn,
		...e
	}, e.modules)), o = Object.entries(a).map(([e, t]) => ({
		path: [e],
		value: t
	})), s = mn(t, "modules"), c = s === void 0 ? void 0 : t[s], l = Wr(t).modules, u = c !== void 0 && !Array.isArray(c), d = Array.isArray(c) && c.some((e) => typeof e != "string");
	return (u || d || l.length !== e.modules.length || l.some((t, n) => t !== e.modules[n])) && o.push({
		path: ["modules"],
		value: e.modules
	}), o;
}
function ni(e, t) {
	let n = mn(e, "modules");
	if (n !== void 0 && mt(e[n])) throw Error(t("mods.fullOrder"));
}
function ri(e, t, n, r = N) {
	let i = e.setups.find((e) => Ur(e.name, t));
	if (!i) throw Error(r("setups.notFound", { name: t }));
	return i.name === e.active ? {
		setups: e,
		edits: []
	} : (ni(n, r), {
		setups: {
			...ei(e, n),
			active: i.name
		},
		edits: ti(i, n)
	});
}
function ii(e, t, n) {
	return {
		setups: {
			active: t.name,
			setups: [...e.setups, t]
		},
		edits: ti(t, n)
	};
}
function ai(e, t, n, r = N) {
	ni(t, r);
	let i = ei(e, t), a = Gr(r("setups.newName"), i.setups), o = Kr(a, i.setups, n);
	return ii(i, {
		name: a,
		...Hr({
			...Mn,
			saveName: o
		}, []),
		...Ar
	}, t);
}
function oi(e, t, n, r = N) {
	ni(t, r);
	let i = ei(e, t), a = $r(i), o = 64 - [...r("setups.copyName", { name: "" })].length, s = Gr(r("setups.copyName", { name: Br(a.name, o).trim() }), i.setups), c = Kr(s, i.setups, n);
	return ii(i, {
		...a,
		modules: [...a.modules],
		name: s,
		saveName: c,
		campaignMap: "",
		locked: !1
	}, t);
}
function si(e, t, n = N) {
	let r = $r(e);
	if (r.locked) throw Error(n("setups.locked"));
	let i = qr(t, e.setups, r.name, n);
	if (i) throw Error(i);
	let a = {
		...r,
		name: t.trim()
	};
	return {
		active: a.name,
		setups: e.setups.map((e) => e === r ? a : e)
	};
}
function ci(e, t, n = N) {
	return t ? n("setups.serverRunning") : e.setups.length < 2 ? n("setups.keepOne") : $r(e).locked ? n("setups.locked") : null;
}
function li(e, t, n = N) {
	let r = ci(e, !1, n);
	if (r) throw Error(r);
	ni(t, n);
	let i = $r(e), a = e.setups.filter((e) => e !== i);
	return {
		setups: {
			active: a[0].name,
			setups: a
		},
		edits: ti(a[0], t)
	};
}
//#endregion
//#region electron/main/services/setupsStore.ts
function ui() {
	let e = Promise.resolve();
	return (t) => {
		let n = e.then(t, t);
		return e = n.catch(() => void 0), n;
	};
}
function di(e) {
	if (!Array.isArray(e)) return null;
	let t = [];
	for (let n of e) {
		if (!x(n) || !Array.isArray(n.path) || n.path.length !== 1 || typeof n.path[0] != "string") return null;
		t.push({
			path: [n.path[0]],
			value: n.value
		});
	}
	return t;
}
function fi(e) {
	if (!x(e)) return null;
	let t = Xr(e.previous).setups, n = di(e.restore), r = di(e.edits);
	return t && n && r ? {
		previous: t,
		restore: n,
		edits: r
	} : null;
}
function pi(e, t) {
	let n = (e, t) => JSON.stringify(e) === JSON.stringify(t);
	return e.restore.filter(({ path: [r] }) => {
		let i = e.edits.find((e) => e.path[0] === r);
		return i !== void 0 && n(t[mn(t, r) ?? r], i.value);
	});
}
var mi = class extends Error {}, hi = class extends Error {
	constructor(e) {
		super(e instanceof Error ? e.message : String(e), { cause: e });
	}
};
async function gi(e) {
	return e.catch((e) => {
		throw new hi(e);
	});
}
function _i(e, t) {
	return `${JSON.stringify({
		active: e.active,
		setups: e.setups,
		...t ? { pending: t } : {}
	}, null, 2)}\n`;
}
function vi(e, t) {
	return Tn(e, t, process.platform);
}
function yi(e, t) {
	if (typeof e != "string") throw Error(t("errors.setupName"));
	return e;
}
function bi(e, t, n, r = N) {
	let i;
	function a() {
		return i ? { notice: i } : {};
	}
	async function o(t, n) {
		let r = await e.readConfig().catch(() => null);
		return r && ti($r(t), r).length === 0 ? t : n?.previous ?? t;
	}
	async function s(t, n) {
		let i = await e.readConfig();
		if (t && i && ti($r(t), i).length === 0) return t;
		if (!n) throw Error(r("setups.unreadable", { file: e.setupsPath }));
		let a = i ? pi(n, i) : [];
		return a.length > 0 && await gi(e.editConfig(a)), n.previous;
	}
	async function c() {
		let t = await e.readSetups(), a = null;
		if (t !== null) {
			let i;
			try {
				i = JSON.parse(t);
			} catch (t) {
				throw new mi(r("setups.unreadable", { file: e.setupsPath }), { cause: t });
			}
			if (a = Xr(i), x(i) && i.pending !== void 0) {
				if (await n()) {
					if (!a.setups) throw Error(r("setups.unreadable", { file: e.setupsPath }));
					return {
						snapshot: {
							...await o(a.setups, fi(i.pending)),
							setupsPath: e.setupsPath
						},
						text: t,
						pending: !0
					};
				}
				let c = await s(a.setups, fi(i.pending)), l = _i(c);
				return await gi(e.writeSetups(l)), {
					snapshot: {
						...c,
						setupsPath: e.setupsPath,
						recovered: !0
					},
					text: l,
					pending: !1
				};
			}
			if (a.setups && a.complete) return {
				snapshot: {
					...a.setups,
					setupsPath: e.setupsPath
				},
				text: t,
				pending: !1
			};
		}
		let c = t === null ? null : await e.backupSetups(), l = a?.setups ?? Jr(await e.readConfig(), r), u = _i(l);
		return await e.writeSetups(u), c && (i = r("setups.backedUp", { file: c })), {
			snapshot: {
				...l,
				setupsPath: e.setupsPath
			},
			text: u,
			pending: !1
		};
	}
	function l(e, t) {
		if (yi(t, r) !== e.active) throw Error(r("setups.activeChanged", { name: e.active }));
		return e;
	}
	function u(t) {
		return {
			...t,
			setupsPath: e.setupsPath,
			...a()
		};
	}
	function d(i) {
		return t(async () => {
			if (await n()) throw Error(r("setups.serverRunning"));
			let { snapshot: t, text: a, pending: o } = await c();
			if (o) throw Error(r("setups.serverRunning"));
			let s = await e.readConfig();
			if (!s) throw Error(r("common.configNotCreated", { file: "server-config.json" }));
			let l = {
				active: t.active,
				setups: t.setups
			}, d = await i(l, s);
			if (d.edits.length > 0) {
				let t = d.edits.map(({ path: [e] }) => ({
					path: [e],
					value: s[mn(s, e) ?? e]
				}));
				await e.writeSetups(_i(d.setups, {
					previous: l,
					restore: t,
					edits: d.edits
				}));
				try {
					await e.editConfig(d.edits);
				} catch (t) {
					throw await e.writeSetups(a).catch(() => void 0), t;
				}
			}
			return await e.writeSetups(_i(d.setups)), u(d.setups);
		});
	}
	return {
		load: () => t(async () => ({
			...(await c()).snapshot,
			...a()
		})),
		acknowledgeNotice: (e) => {
			e === i && (i = void 0);
		},
		withSettledSetups: (e) => t(async () => {
			if (await c().then((e) => e.pending, (e) => {
				if (e instanceof mi) return !1;
				throw e instanceof hi ? Error(r("setups.pendingChange"), { cause: e }) : e;
			})) throw Error(r("setups.pendingChange"));
			return e();
		}),
		readSettled: (e) => t(async () => (await c().catch(() => void 0), e())),
		switchTo: (e) => d((t, n) => ri(t, yi(e, r), n, r)),
		create: () => d(async (t, n) => ai(t, n, await e.listSaves(), r)),
		duplicate: (t) => d(async (n, i) => oi(l(n, t), i, await e.listSaves(), r)),
		delete: (e) => d((t, n) => li(l(t, e), n, r)),
		rename: (i, a) => t(async () => {
			if (await n()) throw Error(r("setups.serverRunning"));
			let { snapshot: t, pending: o } = await c();
			if (o) throw Error(r("setups.serverRunning"));
			let s = si(l(t, a), yi(i, r), r);
			return await e.writeSetups(_i(s)), u(s);
		}),
		setRestartOnCrash: (n, i) => t(async () => {
			if (typeof n != "boolean") throw Error(r("errors.restartOnCrash"));
			let { snapshot: t, pending: a } = await c();
			if (a) throw Error(r("setups.pendingChange"));
			let o = l(t, i), s = {
				active: o.active,
				setups: o.setups.map((e) => e.name === o.active ? {
					...e,
					restartOnCrash: n
				} : e)
			};
			return await e.writeSetups(_i(s)), u(s);
		}),
		setManagerValues: (n, i) => t(async () => {
			let t = Ir(n);
			if (!t) throw Error(r("errors.setupValues"));
			let { snapshot: a, pending: o } = await c();
			if (o) throw Error(r("setups.pendingChange"));
			let s = l(a, i), d = {
				active: s.active,
				setups: s.setups.map((e) => e.name === s.active ? {
					...e,
					...t
				} : e)
			};
			return await e.writeSetups(_i(d)), u(d);
		}),
		renameSave: (n) => t(async () => {
			let { snapshot: t, pending: i } = await c(), a, o = await n(async (n, o) => {
				if (!t.setups.some((e) => vi(e.saveName, n))) return;
				let s = r("setups.saveRenameKept", { name: n });
				if (i) {
					a = s;
					return;
				}
				let c = t.setups.map((e) => vi(e.saveName, n) ? {
					...e,
					saveName: o
				} : e);
				await e.writeSetups(_i({
					active: t.active,
					setups: c
				})).catch(() => {
					a = s;
				});
			});
			return a ? {
				result: o,
				notice: a
			} : { result: o };
		})
	};
}
//#endregion
//#region electron/main/services/steamBansFile.ts
var xi = ui(), Si = "Win64_Shipping_Server", Ci = "TaleWorlds.Starter.DotNetCore.dll", wi = (e) => U(e).then((e) => e.isDirectory(), () => !1), Ti = (e) => U(e).then((e) => e.isFile(), () => !1), Ei = (e) => U(e).then((e) => e.mtimeMs, () => null);
async function Di(e) {
	let t = await wi(W.join(e, "engine", "bin", Si)) ? W.join(e, "engine") : e, n = W.join(t, "bin", Si);
	return !await Ti(W.join(n, Ci)) && await Ti(W.join(e, Ci)) ? e : n;
}
function Oi(e, t, n) {
	let r = e?.trim(), i = n ?? process.cwd();
	return r ? W.resolve(i, r) : W.resolve(i, t, A);
}
function ki(e) {
	return xi(async () => Ii(await Fi(e)));
}
function Ai(e) {
	return e[0] === 255 && e[1] === 254 ? {
		text: e.subarray(2).toString("utf16le"),
		encoding: "utf16le",
		bom: !0
	} : e[0] === 254 && e[1] === 255 ? {
		text: Buffer.from(e.subarray(2)).swap16().toString("utf16le"),
		encoding: "utf16be",
		bom: !0
	} : e[0] === 239 && e[1] === 187 && e[2] === 191 ? {
		text: e.subarray(3).toString("utf8"),
		encoding: "utf8",
		bom: !0
	} : {
		text: e.toString("utf8"),
		encoding: "utf8",
		bom: !1
	};
}
function ji(e, t, n) {
	if (t === "utf8") return Buffer.from((n ? "﻿" : "") + e, "utf8");
	let r = Buffer.from("﻿" + e, "utf16le");
	return t === "utf16be" ? r.swap16() : r;
}
function Mi(e) {
	let t = !1, n = 1;
	for (let r = 0; r < e.length; r++) {
		let i = e[r];
		if (i === "\n" && n++, t) {
			i === "\\" ? r++ : i === "\"" && (t = !1);
			continue;
		}
		if (i === "\"") t = !0;
		else if (i >= "0" && i <= "9") {
			let t = /^\d+/.exec(e.slice(r))?.[0] ?? "", i = /[.eE]$|[eE][+-]$/.test(e.slice(Math.max(0, r - 2), r));
			if (t.length >= 16 && !i) return n;
			r += t.length - 1;
		}
	}
	return null;
}
async function Ni(e) {
	let t = await Ei(e), n;
	try {
		n = await z(e);
	} catch (r) {
		if (!x(r) || r.code !== "ENOENT") throw r;
		if (!await Un(e)) return null;
		t = await Ei(e), n = await z(e);
	}
	return {
		...Ai(n),
		modified: t
	};
}
function Pi(e, t, n) {
	let r = x(n) && typeof n.code == "string" ? n.code : n instanceof Error ? n.name : "unknown";
	console.warn(`[Players] ${e} ${t}: ${r}`);
}
async function Fi(e) {
	let t = W.basename(e), n;
	try {
		n = await Ni(e);
	} catch (e) {
		return Pi("could not read", t, e), {
			root: null,
			raw: null,
			problem: {
				key: "players.bansUnreadable",
				file: t
			}
		};
	}
	if (n === null) return {
		root: null,
		raw: null,
		problem: null
	};
	let r;
	try {
		r = JSON.parse(n.text);
	} catch {
		return {
			root: null,
			raw: n,
			problem: {
				key: he(n.text).problem ? "players.bansBroken" : "players.bansLenient",
				file: t
			}
		};
	}
	if (!x(r)) return {
		root: null,
		raw: n,
		problem: {
			key: "players.bansBroken",
			file: t
		}
	};
	let i = Mi(n.text);
	return i === null ? {
		root: r,
		raw: n,
		problem: null
	} : {
		root: r,
		raw: n,
		problem: {
			key: "players.bansUnquoted",
			file: t,
			line: i
		}
	};
}
function Ii(e) {
	return {
		bans: E(e.root),
		problem: e.problem
	};
}
function Li(e, t) {
	return xi(async () => {
		let n = W.basename(e);
		for (let r = 0;; r++) {
			let i = await Fi(e);
			if (i.problem) throw Error(G(i.problem.key, {
				file: i.problem.file,
				line: i.problem.line ?? ""
			}));
			let a = t(i.root);
			if (a === null) throw Error(G("players.bansShape", { file: n }));
			if (i.root === null ? Object.keys(a).length === 0 : JSON.stringify(a) === JSON.stringify(i.root)) return Ii(i);
			if (await Ei(e) !== (i.raw?.modified ?? null)) {
				if (r === 0) continue;
				throw Error(G("players.bansChanged", { file: n }));
			}
			let o = i.raw?.text.includes("\r\n") ? "\r\n" : "\n", s = JSON.stringify(a, null, 2).replace(/\n/g, o) + o;
			try {
				await R(W.dirname(e), { recursive: !0 }), await ar(e, ji(s, i.raw?.encoding ?? "utf8", i.raw?.bom ?? !1));
			} catch (e) {
				throw Pi("could not save", n, e), Error(G("players.bansWriteFailed", { file: n }), { cause: e });
			}
			return Ii(await Fi(e));
		}
	});
}
//#endregion
//#region electron/main/services/playerTracker.ts
var Ri = class {
	currentPlayers = [];
	seenPlayers = [];
	unknownStates = /* @__PURE__ */ new Set();
	runBanFile = null;
	warn;
	constructor(e = (e) => console.warn(e)) {
		this.warn = e;
	}
	start(e) {
		this.currentPlayers = [], this.seenPlayers = [], this.unknownStates.clear(), this.runBanFile = e;
	}
	stop() {
		this.currentPlayers = [], this.runBanFile = null;
	}
	update(e, t) {
		this.currentPlayers = re(e, this.currentPlayers, t), this.seenPlayers = f(this.seenPlayers, this.currentPlayers);
		for (let { state: e } of this.currentPlayers) le(e) || this.unknownStates.has(e) || (this.unknownStates.add(e), this.warn(`[Players] unknown player state "${e}", shown as Connecting`));
		return this.currentPlayers.map(Re);
	}
	get current() {
		return this.currentPlayers;
	}
	get seen() {
		return this.seenPlayers;
	}
	get banFile() {
		return this.runBanFile;
	}
}, zi = "BannerlordCoopServer.exe";
async function Bi() {
	let e = F.isPackaged ? W.join(W.dirname(F.getPath("exe")), zi) : W.resolve(F.getAppPath(), "..", "..", ".stage-win", zi);
	try {
		if ((await U(e)).isFile()) return e;
	} catch {}
	throw F.isPackaged ? Error(G("server.launcherMissing", { path: e })) : Error(G("server.devLauncherMissing", { path: e }));
}
//#endregion
//#region shared/compatList.ts
var Vi = "https://raw.githubusercontent.com/Coodsz/Coodsz-Coop-and-Friends/main/compat-list/mods.json", Hi = "https://github.com/Coodsz/Coodsz-Coop-and-Friends/blob/main/MODS.md";
function Ui(e, t, n, r, i) {
	let a = e.trim();
	return `https://github.com/Coodsz/Coodsz-Coop-and-Friends/issues/new?${[
		["template", "mod-compat.yml"],
		["title", `[Mod] ${a}`],
		["mod_id", a],
		["mod_name", t.trim() || a],
		["mod_version", n.trim()],
		["coop_version", r.trim()],
		["game_version", i.trim()]
	].map(([e, t]) => `${e}=${encodeURIComponent(t)}`).join("&")}`;
}
function Wi(e) {
	return [...e].filter((e) => /[\p{L}\p{N}]/u.test(e)).join("").toLowerCase();
}
var Gi = [
	"Unknown",
	"Works",
	"Broken",
	"ClientOnly"
];
function Ki(e) {
	let t = Array.isArray(e) ? e : e && typeof e == "object" && Array.isArray(e.mods) ? e.mods : [], n = [];
	for (let e of t) {
		if (!e || typeof e != "object") continue;
		let t = e;
		if (typeof t.id != "string" || !t.id.trim()) continue;
		let r = Gi.find((e) => e.toLowerCase() === String(t.status ?? "").toLowerCase()) ?? "Unknown", i = qi(t.workshop), a = qi(t.nexus);
		n.push({
			id: t.id,
			name: typeof t.name == "string" ? t.name : "",
			status: r,
			idGuess: t.idGuess === !0,
			...typeof t.category == "string" ? { category: t.category } : {},
			...typeof t.note == "string" && t.note.trim() ? { note: t.note.trim() } : {},
			...i ? { workshop: i } : {},
			...a ? { nexus: a } : {}
		});
	}
	return n;
}
function qi(e) {
	let t = typeof e == "number" && Number.isSafeInteger(e) ? String(e) : typeof e == "string" ? e.trim() : "";
	return /^[1-9]\d{0,19}$/.test(t) ? t : null;
}
function Ji(e) {
	try {
		let t = [], n = st(e, t, { allowTrailingComma: !0 });
		return t.length === 0 ? Ki(n) : [];
	} catch {
		return [];
	}
}
function Yi(e, t) {
	let n = Wi(t);
	if (!n) return null;
	let r = null;
	for (let t of e) Wi(t.id) === n && (r = t);
	if (r) return r;
	for (let t of e) t.idGuess && Wi(t.name || t.id) === n && (r = t);
	return r;
}
//#endregion
//#region shared/outsideLinks.ts
var Xi = /* @__PURE__ */ new Set([
	"https://github.com/Bannerlord-Coop-Team",
	"https://discord.com/invite/bannerlordcoop",
	"https://bannerlordcoop.com",
	"https://bannerlordcoop.com/cheats"
]), Zi = "https://steamcommunity.com/sharedfiles/filedetails/?id=", Qi = "https://www.nexusmods.com/mountandblade2bannerlord/mods/", $i = /^[1-9]\d{0,19}$/;
function ea(e) {
	return typeof e?.id != "string" || !$i.test(e.id) ? null : e.site === "steam" ? Zi + e.id : e.site === "nexus" ? Qi + e.id : null;
}
function ta(e, t) {
	try {
		let n = new URL(e), r = new URL(t);
		return n.protocol === r.protocol && n.host === r.host && n.pathname === r.pathname;
	} catch {
		return !1;
	}
}
function na(e) {
	if (typeof e != "string") return !1;
	if (Xi.has(e)) return !0;
	let t = e.startsWith(Zi) ? e.slice(55) : e.startsWith(Qi) ? e.slice(56) : null;
	return t !== null && $i.test(t);
}
function ra(e) {
	if (k(e.id, "MoreNationsRemastered")) return "More Nations Remastered Map";
	let t = e.name.trim() || e.id;
	return / map$/i.test(t) ? t : `${t} Map`;
}
function ia(e) {
	return e.filter((e) => e.campaignMap && !e.alwaysLoaded && !e.installError && !r(e.id) && !k(e.id, "SandBox") && !Ve(e.id)).map((e) => ({
		id: e.id,
		label: ra(e)
	})).sort((e, t) => e.label.localeCompare(t.label));
}
function aa(e, t) {
	let n = ia(t).map((e) => e.id).filter((t) => e.some((e) => k(e, t))), r = (e) => n.some((n) => !k(n, e) && (Ce(t, n)?.requirements ?? []).some((t) => !t.optional && k(t.id, e)));
	return n.find((e) => !r(e)) ?? n[0] ?? "";
}
function oa(e, t) {
	return aa(e, t);
}
//#endregion
//#region node_modules/.pnpm/@xmldom+xmldom@0.9.12/node_modules/@xmldom/xmldom/lib/conventions.js
var sa = /* @__PURE__ */ cn(((e) => {
	function t(e, t, n) {
		if (n === void 0 && (n = Array.prototype), e && typeof n.find == "function") return n.find.call(e, t);
		for (var i = 0; i < e.length; i++) if (r(e, i)) {
			var a = e[i];
			if (t.call(void 0, a, i, e)) return a;
		}
	}
	function n(e, t) {
		return t === void 0 && (t = Object), t && typeof t.getOwnPropertyDescriptors == "function" && (e = t.create(null, t.getOwnPropertyDescriptors(e))), t && typeof t.freeze == "function" ? t.freeze(e) : e;
	}
	function r(e, t) {
		return Object.prototype.hasOwnProperty.call(e, t);
	}
	function i(e, t) {
		if (typeof e != "object" || !e) throw TypeError("target is not an object");
		for (var n in t) r(t, n) && (e[n] = t[n]);
		return e;
	}
	var a = n({
		allowfullscreen: !0,
		async: !0,
		autofocus: !0,
		autoplay: !0,
		checked: !0,
		controls: !0,
		default: !0,
		defer: !0,
		disabled: !0,
		formnovalidate: !0,
		hidden: !0,
		ismap: !0,
		itemscope: !0,
		loop: !0,
		multiple: !0,
		muted: !0,
		nomodule: !0,
		novalidate: !0,
		open: !0,
		playsinline: !0,
		readonly: !0,
		required: !0,
		reversed: !0,
		selected: !0
	});
	function o(e) {
		return r(a, e.toLowerCase());
	}
	var s = n({
		area: !0,
		base: !0,
		br: !0,
		col: !0,
		embed: !0,
		hr: !0,
		img: !0,
		input: !0,
		link: !0,
		meta: !0,
		param: !0,
		source: !0,
		track: !0,
		wbr: !0
	});
	function c(e) {
		return r(s, e.toLowerCase());
	}
	var l = n({
		script: !1,
		style: !1,
		textarea: !0,
		title: !0
	});
	function u(e) {
		var t = e.toLowerCase();
		return r(l, t) && !l[t];
	}
	function d(e) {
		var t = e.toLowerCase();
		return r(l, t) && l[t];
	}
	function f(e) {
		return e === m.HTML;
	}
	function p(e) {
		return f(e) || e === m.XML_XHTML_APPLICATION;
	}
	var m = n({
		HTML: "text/html",
		XML_APPLICATION: "application/xml",
		XML_TEXT: "text/xml",
		XML_XHTML_APPLICATION: "application/xhtml+xml",
		XML_SVG_IMAGE: "image/svg+xml"
	}), h = Object.keys(m).map(function(e) {
		return m[e];
	});
	function g(e) {
		return h.indexOf(e) > -1;
	}
	var _ = n({
		HTML: "http://www.w3.org/1999/xhtml",
		SVG: "http://www.w3.org/2000/svg",
		XML: "http://www.w3.org/XML/1998/namespace",
		XMLNS: "http://www.w3.org/2000/xmlns/"
	});
	e.assign = i, e.find = t, e.freeze = n, e.HTML_BOOLEAN_ATTRIBUTES = a, e.HTML_RAW_TEXT_ELEMENTS = l, e.HTML_VOID_ELEMENTS = s, e.hasDefaultHTMLNamespace = p, e.hasOwn = r, e.isHTMLBooleanAttribute = o, e.isHTMLRawTextElement = u, e.isHTMLEscapableRawTextElement = d, e.isHTMLMimeType = f, e.isHTMLVoidElement = c, e.isValidMimeType = g, e.MIME_TYPE = m, e.NAMESPACE = _;
})), ca = /* @__PURE__ */ cn(((e) => {
	var t = sa();
	function n(e, t) {
		e.prototype = Object.create(Error.prototype, {
			constructor: { value: e },
			name: {
				value: e.name,
				enumerable: !0,
				writable: t
			}
		});
	}
	var r = t.freeze({
		Error: "Error",
		IndexSizeError: "IndexSizeError",
		DomstringSizeError: "DomstringSizeError",
		HierarchyRequestError: "HierarchyRequestError",
		WrongDocumentError: "WrongDocumentError",
		InvalidCharacterError: "InvalidCharacterError",
		NoDataAllowedError: "NoDataAllowedError",
		NoModificationAllowedError: "NoModificationAllowedError",
		NotFoundError: "NotFoundError",
		NotSupportedError: "NotSupportedError",
		InUseAttributeError: "InUseAttributeError",
		InvalidStateError: "InvalidStateError",
		SyntaxError: "SyntaxError",
		InvalidModificationError: "InvalidModificationError",
		NamespaceError: "NamespaceError",
		InvalidAccessError: "InvalidAccessError",
		ValidationError: "ValidationError",
		TypeMismatchError: "TypeMismatchError",
		SecurityError: "SecurityError",
		NetworkError: "NetworkError",
		AbortError: "AbortError",
		URLMismatchError: "URLMismatchError",
		QuotaExceededError: "QuotaExceededError",
		TimeoutError: "TimeoutError",
		InvalidNodeTypeError: "InvalidNodeTypeError",
		DataCloneError: "DataCloneError",
		EncodingError: "EncodingError",
		NotReadableError: "NotReadableError",
		UnknownError: "UnknownError",
		ConstraintError: "ConstraintError",
		DataError: "DataError",
		TransactionInactiveError: "TransactionInactiveError",
		ReadOnlyError: "ReadOnlyError",
		VersionError: "VersionError",
		OperationError: "OperationError",
		NotAllowedError: "NotAllowedError",
		OptOutError: "OptOutError"
	}), i = Object.keys(r);
	function a(e) {
		return typeof e == "number" && e >= 1 && e <= 25;
	}
	function o(e) {
		return typeof e == "string" && e.substring(e.length - r.Error.length) === r.Error;
	}
	function s(e, t) {
		a(e) ? (this.name = i[e], this.message = t || "") : (this.message = e, this.name = o(t) ? t : r.Error), Error.captureStackTrace && Error.captureStackTrace(this, s);
	}
	n(s, !0), Object.defineProperties(s.prototype, { code: {
		enumerable: !0,
		get: function() {
			var e = i.indexOf(this.name);
			return a(e) ? e : 0;
		}
	} });
	for (var c = {
		INDEX_SIZE_ERR: 1,
		DOMSTRING_SIZE_ERR: 2,
		HIERARCHY_REQUEST_ERR: 3,
		WRONG_DOCUMENT_ERR: 4,
		INVALID_CHARACTER_ERR: 5,
		NO_DATA_ALLOWED_ERR: 6,
		NO_MODIFICATION_ALLOWED_ERR: 7,
		NOT_FOUND_ERR: 8,
		NOT_SUPPORTED_ERR: 9,
		INUSE_ATTRIBUTE_ERR: 10,
		INVALID_STATE_ERR: 11,
		SYNTAX_ERR: 12,
		INVALID_MODIFICATION_ERR: 13,
		NAMESPACE_ERR: 14,
		INVALID_ACCESS_ERR: 15,
		VALIDATION_ERR: 16,
		TYPE_MISMATCH_ERR: 17,
		SECURITY_ERR: 18,
		NETWORK_ERR: 19,
		ABORT_ERR: 20,
		URL_MISMATCH_ERR: 21,
		QUOTA_EXCEEDED_ERR: 22,
		TIMEOUT_ERR: 23,
		INVALID_NODE_TYPE_ERR: 24,
		DATA_CLONE_ERR: 25
	}, l = Object.entries(c), u = 0; u < l.length; u++) {
		var d = l[u][0];
		s[d] = l[u][1];
	}
	function f(e, t, n) {
		this.message = e, this.locator = t, this.cause = n, Error.captureStackTrace && Error.captureStackTrace(this, f);
	}
	n(f), e.DOMException = s, e.DOMExceptionName = r, e.ExceptionCode = c, e.ParseError = f;
})), la = /* @__PURE__ */ cn(((e) => {
	function t(e) {
		try {
			typeof e != "function" && (e = RegExp);
			var t = new e("𝌆", "u").exec("𝌆");
			return !!t && t[0].length === 2;
		} catch {}
		return !1;
	}
	var n = t();
	function r(e) {
		if (e.source[0] !== "[") throw Error(e + " can not be used with chars");
		return e.source.slice(1, e.source.lastIndexOf("]"));
	}
	function i(e, t) {
		if (e.source[0] !== "[") throw Error("/" + e.source + "/ can not be used with chars_without");
		if (!t || typeof t != "string") throw Error(JSON.stringify(t) + " is not a valid search");
		if (e.source.indexOf(t) === -1) throw Error("\"" + t + "\" is not is /" + e.source + "/");
		if (t === "-" && e.source.indexOf(t) !== 1) throw Error("\"" + t + "\" is not at the first postion of /" + e.source + "/");
		return new RegExp(e.source.replace(t, ""), n ? "u" : "");
	}
	function a(e) {
		var t = this;
		return new RegExp(Array.prototype.slice.call(arguments).map(function(e) {
			var n = typeof e == "string";
			if (n && t === void 0 && e === "|") throw Error("use regg instead of reg to wrap expressions with `|`!");
			return n ? e : e.source;
		}).join(""), n ? "u" : "");
	}
	function o(e) {
		if (arguments.length === 0) throw Error("no parameters provided");
		return a.apply(o, ["(?:"].concat(Array.prototype.slice.call(arguments), [")"]));
	}
	var s = "�", c = /[-\x09\x0A\x0D\x20-\x2C\x2E-\uD7FF\uE000-\uFFFD]/;
	n && (c = a("[", r(c), "\\u{10000}-\\u{10FFFF}", "]"));
	var l = RegExp("[^" + r(c) + "]", n ? "u" : ""), u = /[\x20\x09\x0D\x0A]/, d = r(u), f = a(u, "+"), p = a(u, "*"), m = /[:_a-zA-Z\xC0-\xD6\xD8-\xF6\xF8-\u02FF\u0370-\u1FFF\u200C-\u200D\u2070-\u218F\u2C00-\u2FEF\u3001-\uD7FF\uF900-\uFDCF\uFDF0-\uFFFD]/;
	n && (m = a("[", r(m), "\\u{10000}-\\u{10FFFF}", "]"));
	var h = a("[", r(m), r(/[-.0-9\xB7]/), r(/[\u0300-\u036F\u203F-\u2040]/), "]"), g = a(m, h, "*"), _ = a("^", g, "$"), v = a(h, "+"), y = o(a("&", g, ";"), "|", o(/&#[0-9]+;|&#x[0-9a-fA-F]+;/)), b = a("%", g, ";"), x = o(a("\"", o(/[^%&"]/, "|", b, "|", y), "*", "\""), "|", a("'", o(/[^%&']/, "|", b, "|", y), "*", "'")), S = o("\"", o(/[^<&"]/, "|", y), "*", "\"", "|", "'", o(/[^<&']/, "|", y), "*", "'"), C = a(i(m, ":"), i(h, ":"), "*"), w = a("^", C, "$"), T = a(C, o(":", C), "?"), E = a("^", T, "$"), D = a("(", T, ")"), O = o(/"[^"]*"|'[^']*'/), ee = a(/^<\?/, "(", g, ")", o(f, "(?!", u, ")(", c, "*?)"), "?", /\?>/), te = /[\x20\x0D\x0Aa-zA-Z0-9-'()+,./:=?;!*#@$_%]/, ne = o("\"", te, "*\"", "|", "'", i(te, "'"), "*'"), re = "<!--", ie = "-->", ae = a(re, o(i(c, "-"), "|", a("-", i(c, "-"))), "*", ie), oe = "#PCDATA", se = o("EMPTY", "|", "ANY", "|", o(a(/\(/, p, oe, o(p, /\|/, p, T), "*", p, /\)\*/), "|", a(/\(/, p, oe, p, /\)/)), "|", a(/\([^>]+\)/, /[?*+]?/)), k = a("<!ELEMENT", f, o(T, "|", b), f, o(se, "|", b), p, ">"), A = a("<!ATTLIST", f, g, o(f, g, f, o(/CDATA|ID|IDREF|IDREFS|ENTITY|ENTITIES|NMTOKEN|NMTOKENS/, "|", o(a("NOTATION", f, /\(/, p, g, o(p, /\|/, p, g), "*", p, /\)/), "|", a(/\(/, p, v, o(p, /\|/, p, v), "*", p, /\)/))), f, o(/#REQUIRED|#IMPLIED/, "|", o(o("#FIXED", f), "?", S))), "*", p, ">"), ce = "about:legacy-compat", le = o("\"" + ce + "\"", "|", "'" + ce + "'"), j = "SYSTEM", M = "PUBLIC", N = o(o(j, f, O), "|", o(M, f, ne, f, O)), ue = a("^", o(o(j, f, "(?<SystemLiteralOnly>", O, ")"), "|", o(M, f, "(?<PubidLiteral>", ne, ")", f, "(?<SystemLiteral>", O, ")"))), de = a("^", ne, "$"), fe = a("^", O, "$"), pe = o(x, "|", o(N, o(f, "NDATA", f, g), "?")), me = "<!ENTITY", he = o(a(me, f, g, f, pe, p, ">"), "|", a(me, f, "%", f, g, f, o(x, "|", N), p, ">")), ge = a("<!NOTATION", f, g, f, o(N, "|", a(M, f, ne)), p, ">"), _e = a(p, "=", p), ve = /1[.]\d+/, P = a(f, "version", _e, o("'", ve, "'", "|", "\"", ve, "\"")), ye = /[A-Za-z][-A-Za-z0-9._]*/, be = a(/^<\?xml/, P, o(f, "encoding", _e, o("\"", ye, "\"", "|", "'", ye, "'")), "?", o(f, "standalone", _e, o("'", o("yes", "|", "no"), "'", "|", "\"", o("yes", "|", "no"), "\"")), "?", p, /\?>/), xe = "<!DOCTYPE", Se = "<![CDATA[", Ce = "]]>", we = a(/<!\[CDATA\[/, a(c, "*?", /\]\]>/));
	e.chars = r, e.chars_without = i, e.detectUnicodeSupport = t, e.reg = a, e.regg = o, e.ABOUT_LEGACY_COMPAT = ce, e.ABOUT_LEGACY_COMPAT_SystemLiteral = le, e.AttlistDecl = A, e.CDATA_START = Se, e.CDATA_END = Ce, e.CDSect = we, e.Char = c, e.Comment = ae, e.COMMENT_START = re, e.COMMENT_END = ie, e.DOCTYPE_DECL_START = xe, e.elementdecl = k, e.EntityDecl = he, e.EntityValue = x, e.ExternalID = N, e.ExternalID_match = ue, e.Name = g, e.Name_exact = _, e.NCName_exact = w, e.NotationDecl = ge, e.Reference = y, e.PEReference = b, e.PI = ee, e.PUBLIC = M, e.PubidLiteral = ne, e.PubidLiteral_match = de, e.QName = T, e.QName_exact = E, e.QName_group = D, e.S = f, e.SChar_s = d, e.S_OPT = p, e.SYSTEM = j, e.SystemLiteral = O, e.SystemLiteral_match = fe, e.InvalidChar = l, e.UNICODE_REPLACEMENT_CHARACTER = s, e.UNICODE_SUPPORT = n, e.XMLDecl = be;
})), ua = /* @__PURE__ */ cn(((e) => {
	var t = sa(), n = t.find, r = t.hasDefaultHTMLNamespace, i = t.hasOwn, a = t.isHTMLMimeType, o = t.isHTMLRawTextElement, s = t.isHTMLVoidElement, c = t.MIME_TYPE, l = t.NAMESPACE, u = Symbol(), d = ca(), f = d.DOMException, p = d.DOMExceptionName, m = la();
	function h(e) {
		if (e !== u) throw TypeError("Illegal constructor");
	}
	function g(e) {
		return e !== "";
	}
	function _(e) {
		return e ? e.split(/[\t\n\f\r ]+/).filter(g) : [];
	}
	function v(e, t) {
		return i(e, t) || (e[t] = !0), e;
	}
	function y(e) {
		if (!e) return [];
		var t = _(e);
		return Object.keys(t.reduce(v, {}));
	}
	function b(e) {
		return function(t) {
			return e && e.indexOf(t) !== -1;
		};
	}
	function x(e) {
		if (!m.QName_exact.test(e)) throw new f(f.INVALID_CHARACTER_ERR, "invalid character in qualified name \"" + e + "\"");
	}
	function S(e, n) {
		x(n), e ||= null;
		var r = null, i = n;
		if (n.indexOf(":") >= 0) {
			var a = n.split(":");
			r = a[0], i = a[1];
		}
		if (r !== null && e === null) throw new f(f.NAMESPACE_ERR, "prefix is non-null and namespace is null");
		if (r === "xml" && e !== t.NAMESPACE.XML) throw new f(f.NAMESPACE_ERR, "prefix is \"xml\" and namespace is not the XML namespace");
		if ((r === "xmlns" || n === "xmlns") && e !== t.NAMESPACE.XMLNS) throw new f(f.NAMESPACE_ERR, "either qualifiedName or prefix is \"xmlns\" and namespace is not the XMLNS namespace");
		if (e === t.NAMESPACE.XMLNS && r !== "xmlns" && n !== "xmlns") throw new f(f.NAMESPACE_ERR, "namespace is the XMLNS namespace and neither qualifiedName nor prefix is \"xmlns\"");
		return [
			e,
			r,
			i
		];
	}
	function C(e, t) {
		for (var n in e) i(e, n) && (t[n] = e[n]);
	}
	function w(e, t) {
		var n = e.prototype;
		if (!(n instanceof t)) {
			function r() {}
			r.prototype = t.prototype, r = new r(), C(n, r), e.prototype = n = r;
		}
		n.constructor != e && (typeof e != "function" && console.error("unknown Class:" + e), n.constructor = e);
	}
	var T = {}, E = T.ELEMENT_NODE = 1, D = T.ATTRIBUTE_NODE = 2, O = T.TEXT_NODE = 3, ee = T.CDATA_SECTION_NODE = 4, te = T.ENTITY_REFERENCE_NODE = 5, ne = T.ENTITY_NODE = 6, re = T.PROCESSING_INSTRUCTION_NODE = 7, ie = T.COMMENT_NODE = 8, ae = T.DOCUMENT_NODE = 9, oe = T.DOCUMENT_TYPE_NODE = 10, se = T.DOCUMENT_FRAGMENT_NODE = 11, k = T.NOTATION_NODE = 12, A = t.freeze({
		DOCUMENT_POSITION_DISCONNECTED: 1,
		DOCUMENT_POSITION_PRECEDING: 2,
		DOCUMENT_POSITION_FOLLOWING: 4,
		DOCUMENT_POSITION_CONTAINS: 8,
		DOCUMENT_POSITION_CONTAINED_BY: 16,
		DOCUMENT_POSITION_IMPLEMENTATION_SPECIFIC: 32
	});
	function ce(e, t) {
		if (t.length < e.length) return ce(t, e);
		var n = null;
		for (var r in e) {
			if (e[r] !== t[r]) return n;
			n = e[r];
		}
		return n;
	}
	function le(e) {
		return e.guid ||= Math.random(), e.guid;
	}
	function j() {}
	j.prototype = {
		length: 0,
		item: function(e) {
			return e >= 0 && e < this.length ? this[e] : null;
		},
		toString: function(e) {
			for (var t = typeof e == "function" ? {
				requireWellFormed: !1,
				splitCDATASections: !0,
				nodeFilter: e
			} : e ? {
				requireWellFormed: !!e.requireWellFormed,
				splitCDATASections: e.splitCDATASections !== !1,
				nodeFilter: e.nodeFilter || null
			} : {
				requireWellFormed: !1,
				splitCDATASections: !0,
				nodeFilter: null
			}, n = [], r = 0; r < this.length; r++) et(this[r], n, null, t);
			return n.join("");
		},
		filter: function(e) {
			return Array.prototype.filter.call(this, e);
		},
		indexOf: function(e) {
			return Array.prototype.indexOf.call(this, e);
		}
	}, j.prototype[Symbol.iterator] = function() {
		var e = this, t = 0;
		return {
			next: function() {
				return t < e.length ? {
					value: e[t++],
					done: !1
				} : { done: !0 };
			},
			return: function() {
				return { done: !0 };
			}
		};
	};
	function M(e, t) {
		this._node = e, this._refresh = t, N(this);
	}
	function N(e) {
		var t = e._node._inc || e._node.ownerDocument._inc;
		if (e._inc !== t) {
			var n = e._refresh(e._node);
			if (rt(e, "length", n.length), !e.$$length || n.length < e.$$length) for (var r = n.length; r in e; r++) i(e, r) && delete e[r];
			C(n, e), e._inc = t;
		}
	}
	M.prototype.item = function(e) {
		return N(this), this[e] || null;
	}, w(M, j);
	function ue() {
		this._nsIndex = Object.create(null), this._noNsIndex = Object.create(null);
	}
	function de(e, t) {
		for (var n = 0; n < e.length;) {
			if (e[n] === t) return n;
			n++;
		}
	}
	function fe(e, t, n) {
		if (!t) return e._noNsIndex;
		var r = e._nsIndex[t];
		return !r && n && (r = e._nsIndex[t] = Object.create(null)), r;
	}
	function pe(e, t, n) {
		var r = fe(e, t, !1);
		return r && r[n] || null;
	}
	function me(e, t) {
		fe(e, t.namespaceURI, !0)[t.localName] = t;
	}
	function he(e, t) {
		var n = fe(e, t.namespaceURI, !1);
		n && delete n[t.localName];
	}
	function ge(e, t, n, r) {
		if (r ? t[de(t, r)] = n : (t[t.length] = n, t.length++), me(t, n), e) {
			n.ownerElement = e;
			var i = e.ownerDocument;
			i && (r && we(i, e, r), Ce(i, e, n));
		}
	}
	function _e(e, t, n) {
		var r = de(t, n);
		if (r >= 0) {
			for (var i = t.length - 1; r <= i;) t[r] = t[++r];
			if (t.length = i, he(t, n), e) {
				var a = e.ownerDocument;
				a && we(a, e, n), n.ownerElement = null;
			}
		}
	}
	ue.prototype = {
		length: 0,
		item: j.prototype.item,
		getNamedItem: function(e) {
			this._ownerElement && this._ownerElement._isInHTMLDocumentAndNamespace() && (e = e.toLowerCase());
			for (var t = 0; t < this.length;) {
				var n = this[t];
				if (n.nodeName === e) return n;
				t++;
			}
			return null;
		},
		setNamedItem: function(e) {
			var t = e.ownerElement;
			if (t && t !== this._ownerElement) throw new f(f.INUSE_ATTRIBUTE_ERR);
			var n = pe(this, e.namespaceURI, e.localName);
			return n === e ? e : (ge(this._ownerElement, this, e, n), n);
		},
		setNamedItemNS: function(e) {
			return this.setNamedItem(e);
		},
		removeNamedItem: function(e) {
			var t = this.getNamedItem(e);
			if (!t) throw new f(f.NOT_FOUND_ERR, e);
			return _e(this._ownerElement, this, t), t;
		},
		removeNamedItemNS: function(e, t) {
			var n = this.getNamedItemNS(e, t);
			if (!n) throw new f(f.NOT_FOUND_ERR, e ? e + " : " + t : t);
			return _e(this._ownerElement, this, n), n;
		},
		getNamedItemNS: function(e, t) {
			e ||= null;
			for (var n = 0; n < this.length;) {
				var r = this[n];
				if (r.localName === t && r.namespaceURI === e) return r;
				n++;
			}
			return null;
		}
	}, ue.prototype[Symbol.iterator] = function() {
		var e = this, t = 0;
		return {
			next: function() {
				return t < e.length ? {
					value: e[t++],
					done: !1
				} : { done: !0 };
			},
			return: function() {
				return { done: !0 };
			}
		};
	};
	function ve() {}
	ve.prototype = {
		hasFeature: function(e, t) {
			return !0;
		},
		createDocument: function(e, t, n) {
			var r = c.XML_APPLICATION;
			e === l.HTML ? r = c.XML_XHTML_APPLICATION : e === l.SVG && (r = c.XML_SVG_IMAGE);
			var i = new Se(u, { contentType: r });
			if (i.implementation = this, i.childNodes = new j(), i.doctype = n || null, n && i.appendChild(n), t) {
				var a = i.createElementNS(e, t);
				i.appendChild(a);
			}
			return i;
		},
		createDocumentType: function(e, t, n, r) {
			x(e);
			var i = new We(u);
			return i.name = e, i.nodeName = e, i.publicId = t || "", i.systemId = n || "", i.internalSubset = r || "", i.childNodes = new j(), i;
		},
		createHTMLDocument: function(e) {
			var t = new Se(u, { contentType: c.HTML });
			if (t.implementation = this, t.childNodes = new j(), e !== !1) {
				t.doctype = this.createDocumentType("html"), t.doctype.ownerDocument = t, t.appendChild(t.doctype);
				var n = t.createElement("html");
				t.appendChild(n);
				var r = t.createElement("head");
				if (n.appendChild(r), typeof e == "string") {
					var i = t.createElement("title");
					i.appendChild(t.createTextNode(e)), r.appendChild(i);
				}
				n.appendChild(t.createElement("body"));
			}
			return t;
		}
	};
	function P(e) {
		h(e);
	}
	P.prototype = {
		firstChild: null,
		lastChild: null,
		previousSibling: null,
		nextSibling: null,
		parentNode: null,
		get parentElement() {
			return this.parentNode && this.parentNode.nodeType === this.ELEMENT_NODE ? this.parentNode : null;
		},
		childNodes: null,
		ownerDocument: null,
		nodeValue: null,
		namespaceURI: null,
		prefix: null,
		localName: null,
		baseURI: "about:blank",
		get isConnected() {
			var e = this.getRootNode();
			return e && e.nodeType === e.DOCUMENT_NODE;
		},
		contains: function(e) {
			if (!e) return !1;
			var t = e;
			do {
				if (this === t) return !0;
				t = t.parentNode;
			} while (t);
			return !1;
		},
		getRootNode: function(e) {
			var t = this;
			do {
				if (!t.parentNode) return t;
				t = t.parentNode;
			} while (t);
		},
		isEqualNode: function(e) {
			if (!e) return !1;
			for (var t = [{
				node: this,
				other: e
			}]; t.length > 0;) {
				var n = t.pop(), r = n.node, i = n.other;
				if (r.nodeType !== i.nodeType) return !1;
				switch (r.nodeType) {
					case r.DOCUMENT_TYPE_NODE:
						if (r.name !== i.name || r.publicId !== i.publicId || r.systemId !== i.systemId) return !1;
						break;
					case r.ELEMENT_NODE:
						if (r.namespaceURI !== i.namespaceURI || r.prefix !== i.prefix || r.localName !== i.localName || r.attributes.length !== i.attributes.length) return !1;
						for (var a = 0; a < r.attributes.length; a++) {
							var o = r.attributes.item(a), s = i.getAttributeNodeNS(o.namespaceURI, o.localName);
							if (!s) return !1;
							t.push({
								node: o,
								other: s
							});
						}
						break;
					case r.ATTRIBUTE_NODE:
						if (r.namespaceURI !== i.namespaceURI || r.localName !== i.localName || r.value !== i.value) return !1;
						break;
					case r.PROCESSING_INSTRUCTION_NODE:
						if (r.target !== i.target || r.data !== i.data) return !1;
						break;
					case r.TEXT_NODE:
					case r.CDATA_SECTION_NODE:
					case r.COMMENT_NODE: if (r.data !== i.data) return !1;
				}
				if (r.childNodes.length !== i.childNodes.length) return !1;
				for (var a = r.childNodes.length - 1; a >= 0; a--) t.push({
					node: r.childNodes[a],
					other: i.childNodes[a]
				});
			}
			return !0;
		},
		isSameNode: function(e) {
			return this === e;
		},
		insertBefore: function(e, t) {
			return Le(this, e, t);
		},
		replaceChild: function(e, t) {
			Le(this, e, t, Ie), t && this.removeChild(t);
		},
		removeChild: function(e) {
			return Ee(this, e);
		},
		appendChild: function(e) {
			return this.insertBefore(e, null);
		},
		hasChildNodes: function() {
			return this.firstChild != null;
		},
		cloneNode: function(e) {
			return nt(this.ownerDocument || this, this, e);
		},
		normalize: function() {
			xe(this, null, { enter: function(e) {
				for (var t = e.firstChild; t;) {
					var n = t.nextSibling;
					if (n !== null && n.nodeType === O && t.nodeType === O) {
						for (var r = [], i = n; i !== null && i.nodeType === O;) r.push(i.data), i = i.nextSibling;
						for (var a = t.nextSibling; a !== i;) {
							var o = a.nextSibling;
							a.parentNode = null, a.previousSibling = null, a.nextSibling = null, a = o;
						}
						t.nextSibling = i, i === null ? e.lastChild = t : i.previousSibling = t, t.appendData(r.join("")), Te(e.ownerDocument, e), t = i;
					} else t = n;
				}
				return !0;
			} });
		},
		isSupported: function(e, t) {
			return this.ownerDocument.implementation.hasFeature(e, t);
		},
		lookupPrefix: function(e) {
			for (var t = this; t;) {
				var n = t._nsMap;
				if (n) {
					for (var r in n) if (i(n, r) && n[r] === e) return r;
				}
				t = t.nodeType == D ? t.ownerDocument : t.parentNode;
			}
			return null;
		},
		lookupNamespaceURI: function(e) {
			for (var t = this; t;) {
				var n = t._nsMap;
				if (n && i(n, e)) return n[e];
				t = t.nodeType == D ? t.ownerDocument : t.parentNode;
			}
			return null;
		},
		isDefaultNamespace: function(e) {
			return this.lookupPrefix(e) == null;
		},
		compareDocumentPosition: function(e) {
			if (this === e) return 0;
			var t = e, n = this, r = null, i = null;
			if (t instanceof ze && (r = t, t = r.ownerElement), n instanceof ze && (i = n, n = i.ownerElement, r && t && n === t)) for (var a = 0, o; o = n.attributes[a]; a++) {
				if (o === r) return A.DOCUMENT_POSITION_IMPLEMENTATION_SPECIFIC + A.DOCUMENT_POSITION_PRECEDING;
				if (o === i) return A.DOCUMENT_POSITION_IMPLEMENTATION_SPECIFIC + A.DOCUMENT_POSITION_FOLLOWING;
			}
			if (!t || !n || n.ownerDocument !== t.ownerDocument) return A.DOCUMENT_POSITION_DISCONNECTED + A.DOCUMENT_POSITION_IMPLEMENTATION_SPECIFIC + (le(n.ownerDocument) > le(t.ownerDocument) ? A.DOCUMENT_POSITION_FOLLOWING : A.DOCUMENT_POSITION_PRECEDING);
			if (i && t === n) return A.DOCUMENT_POSITION_CONTAINS + A.DOCUMENT_POSITION_PRECEDING;
			if (r && t === n) return A.DOCUMENT_POSITION_CONTAINED_BY + A.DOCUMENT_POSITION_FOLLOWING;
			for (var s = [], c = t.parentNode; c;) {
				if (!i && c === n) return A.DOCUMENT_POSITION_CONTAINED_BY + A.DOCUMENT_POSITION_FOLLOWING;
				s.push(c), c = c.parentNode;
			}
			s.reverse();
			for (var l = [], u = n.parentNode; u;) {
				if (!r && u === t) return A.DOCUMENT_POSITION_CONTAINS + A.DOCUMENT_POSITION_PRECEDING;
				l.push(u), u = u.parentNode;
			}
			l.reverse();
			var d = ce(s, l);
			for (var f in d.childNodes) {
				var p = d.childNodes[f];
				if (p === n) return A.DOCUMENT_POSITION_FOLLOWING;
				if (p === t) return A.DOCUMENT_POSITION_PRECEDING;
				if (l.indexOf(p) >= 0) return A.DOCUMENT_POSITION_FOLLOWING;
				if (s.indexOf(p) >= 0) return A.DOCUMENT_POSITION_PRECEDING;
			}
			return 0;
		}
	};
	function ye(e) {
		return e == "<" && "&lt;" || e == ">" && "&gt;" || e == "&" && "&amp;" || e == "\"" && "&quot;" || "&#" + e.charCodeAt() + ";";
	}
	C(T, P), C(T, P.prototype), C(A, P), C(A, P.prototype);
	function be(e, t) {
		xe(e, null, { enter: function(e) {
			return !t(e) || xe.STOP;
		} });
	}
	function xe(e, t, n) {
		for (var r = [{
			node: e,
			context: t,
			phase: xe.ENTER
		}]; r.length > 0;) {
			var i = r.pop();
			if (i.phase === xe.ENTER) {
				var a = n.enter(i.node, i.context);
				if (a === xe.STOP) return xe.STOP;
				if (r.push({
					node: i.node,
					context: a,
					phase: xe.EXIT
				}), a == null) continue;
				for (var o = i.node.lastChild; o;) r.push({
					node: o,
					context: a,
					phase: xe.ENTER
				}), o = o.previousSibling;
			} else n.exit && n.exit(i.node, i.context);
		}
	}
	xe.STOP = Symbol("walkDOM.STOP"), xe.ENTER = 0, xe.EXIT = 1;
	function Se(e, t) {
		h(e);
		var n = t || {};
		this.ownerDocument = this, this.contentType = n.contentType || c.XML_APPLICATION, this.type = a(this.contentType) ? "html" : "xml";
	}
	function Ce(e, t, n) {
		e && e._inc++, n.namespaceURI === l.XMLNS && (t._nsMap[n.prefix ? n.localName : ""] = n.value);
	}
	function we(e, t, n, r) {
		e && e._inc++, n.namespaceURI === l.XMLNS && delete t._nsMap[n.prefix ? n.localName : ""];
	}
	function Te(e, t, n) {
		if (e && e._inc) {
			e._inc++;
			var r = t.childNodes;
			if (n && !n.nextSibling) r[r.length++] = n;
			else {
				for (var i = t.firstChild, a = 0; i;) r[a++] = i, i = i.nextSibling;
				r.length = a, delete r[r.length];
			}
		}
	}
	function Ee(e, t) {
		if (e !== t.parentNode) throw new f(f.NOT_FOUND_ERR, "child's parent is not parent");
		var n = t.previousSibling, r = t.nextSibling;
		return n ? n.nextSibling = r : e.firstChild = r, r ? r.previousSibling = n : e.lastChild = n, Te(e.ownerDocument, e), t.parentNode = null, t.previousSibling = null, t.nextSibling = null, t;
	}
	function De(e) {
		return e && (e.nodeType === P.DOCUMENT_NODE || e.nodeType === P.DOCUMENT_FRAGMENT_NODE || e.nodeType === P.ELEMENT_NODE);
	}
	function Oe(e) {
		return e && (e.nodeType === P.CDATA_SECTION_NODE || e.nodeType === P.COMMENT_NODE || e.nodeType === P.DOCUMENT_FRAGMENT_NODE || e.nodeType === P.DOCUMENT_TYPE_NODE || e.nodeType === P.ELEMENT_NODE || e.nodeType === P.PROCESSING_INSTRUCTION_NODE || e.nodeType === P.TEXT_NODE);
	}
	function ke(e) {
		return e && e.nodeType === P.DOCUMENT_TYPE_NODE;
	}
	function Ae(e) {
		return e && e.nodeType === P.ELEMENT_NODE;
	}
	function je(e) {
		return e && e.nodeType === P.TEXT_NODE;
	}
	function Me(e, t) {
		var r = e.childNodes || [];
		if (n(r, Ae) || ke(t)) return !1;
		var i = n(r, ke);
		return !(t && i && r.indexOf(i) > r.indexOf(t));
	}
	function Ne(e, t) {
		var r = e.childNodes || [];
		function i(e) {
			return Ae(e) && e !== t;
		}
		if (n(r, i)) return !1;
		var a = n(r, ke);
		return !(t && a && r.indexOf(a) > r.indexOf(t));
	}
	function Pe(e, t, n) {
		if (!De(e)) throw new f(f.HIERARCHY_REQUEST_ERR, "Unexpected parent node type " + e.nodeType);
		if (n && n.parentNode !== e) throw new f(f.NOT_FOUND_ERR, "child not in parent");
		if (!Oe(t) || ke(t) && e.nodeType !== P.DOCUMENT_NODE) throw new f(f.HIERARCHY_REQUEST_ERR, "Unexpected node type " + t.nodeType + " for parent node type " + e.nodeType);
	}
	function Fe(e, t, r) {
		var i = e.childNodes || [], a = t.childNodes || [];
		if (t.nodeType === P.DOCUMENT_FRAGMENT_NODE) {
			var o = a.filter(Ae);
			if (o.length > 1 || n(a, je)) throw new f(f.HIERARCHY_REQUEST_ERR, "More than one element or text in fragment");
			if (o.length === 1 && !Me(e, r)) throw new f(f.HIERARCHY_REQUEST_ERR, "Element in fragment can not be inserted before doctype");
		}
		if (Ae(t) && !Me(e, r)) throw new f(f.HIERARCHY_REQUEST_ERR, "Only one element can be added and only after doctype");
		if (ke(t)) {
			if (n(i, ke)) throw new f(f.HIERARCHY_REQUEST_ERR, "Only one doctype is allowed");
			var s = n(i, Ae);
			if (r && i.indexOf(s) < i.indexOf(r)) throw new f(f.HIERARCHY_REQUEST_ERR, "Doctype can only be inserted before an element");
			if (!r && s) throw new f(f.HIERARCHY_REQUEST_ERR, "Doctype can not be appended since element is present");
		}
	}
	function Ie(e, t, r) {
		var i = e.childNodes || [], a = t.childNodes || [];
		if (t.nodeType === P.DOCUMENT_FRAGMENT_NODE) {
			var o = a.filter(Ae);
			if (o.length > 1 || n(a, je)) throw new f(f.HIERARCHY_REQUEST_ERR, "More than one element or text in fragment");
			if (o.length === 1 && !Ne(e, r)) throw new f(f.HIERARCHY_REQUEST_ERR, "Element in fragment can not be inserted before doctype");
		}
		if (Ae(t) && !Ne(e, r)) throw new f(f.HIERARCHY_REQUEST_ERR, "Only one element can be added and only after doctype");
		if (ke(t)) {
			function e(e) {
				return ke(e) && e !== r;
			}
			if (n(i, e)) throw new f(f.HIERARCHY_REQUEST_ERR, "Only one doctype is allowed");
			var s = n(i, Ae);
			if (r && i.indexOf(s) < i.indexOf(r)) throw new f(f.HIERARCHY_REQUEST_ERR, "Doctype can only be inserted before an element");
		}
	}
	function Le(e, t, n, r) {
		Pe(e, t, n), e.nodeType === P.DOCUMENT_NODE && (r || Fe)(e, t, n);
		var i = t.parentNode;
		if (i && i.removeChild(t), t.nodeType === se) {
			var a = t.firstChild;
			if (a == null) return t;
			var o = t.lastChild;
		} else a = o = t;
		var s = n ? n.previousSibling : e.lastChild;
		a.previousSibling = s, o.nextSibling = n, s ? s.nextSibling = a : e.firstChild = a, n == null ? e.lastChild = o : n.previousSibling = o;
		do
			a.parentNode = e;
		while (a !== o && (a = a.nextSibling));
		return Te(e.ownerDocument || e, e, t), t.nodeType == se && (t.firstChild = t.lastChild = null), t;
	}
	Se.prototype = {
		implementation: null,
		nodeName: "#document",
		nodeType: ae,
		doctype: null,
		documentElement: null,
		_inc: 1,
		insertBefore: function(e, t) {
			if (e.nodeType === se) {
				for (var n = e.firstChild; n;) {
					var r = n.nextSibling;
					this.insertBefore(n, t), n = r;
				}
				return e;
			}
			return Le(this, e, t), e.ownerDocument = this, this.documentElement === null && e.nodeType === E && (this.documentElement = e), e;
		},
		removeChild: function(e) {
			var t = Ee(this, e);
			return t === this.documentElement && (this.documentElement = null), t;
		},
		replaceChild: function(e, t) {
			Le(this, e, t, Ie), e.ownerDocument = this, t && this.removeChild(t), Ae(e) && (this.documentElement = e);
		},
		importNode: function(e, t) {
			return tt(this, e, t);
		},
		getElementById: function(e) {
			var t = null;
			return be(this.documentElement, function(n) {
				if (n.nodeType == E && n.getAttribute("id") == e) return t = n, !0;
			}), t;
		},
		createElement: function(e) {
			var t = new Re(u);
			t.ownerDocument = this, this.type === "html" && (e = e.toLowerCase()), r(this.contentType) && (t.namespaceURI = l.HTML), t.nodeName = e, t.tagName = e, t.localName = e, t.childNodes = new j();
			var n = t.attributes = new ue();
			return n._ownerElement = t, t;
		},
		createDocumentFragment: function() {
			var e = new Je(u);
			return e.ownerDocument = this, e.childNodes = new j(), e;
		},
		createTextNode: function(e) {
			var t = new Ve(u);
			return t.ownerDocument = this, t.childNodes = new j(), t.appendData(e), t;
		},
		createComment: function(e) {
			var t = new He(u);
			return t.ownerDocument = this, t.childNodes = new j(), t.appendData(e), t;
		},
		createCDATASection: function(e) {
			if (e.indexOf("]]>") !== -1) throw new f(f.INVALID_CHARACTER_ERR, "data contains \"]]>\"");
			var t = new Ue(u);
			return t.ownerDocument = this, t.childNodes = new j(), t.appendData(e), t;
		},
		createProcessingInstruction: function(e, t) {
			var n = new Ye(u);
			return n.ownerDocument = this, n.childNodes = new j(), n.nodeName = n.target = e, n.nodeValue = n.data = t, n;
		},
		createAttribute: function(e) {
			if (!m.QName_exact.test(e)) throw new f(f.INVALID_CHARACTER_ERR, "invalid character in name \"" + e + "\"");
			return this.type === "html" && (e = e.toLowerCase()), this._createAttribute(e);
		},
		_createAttribute: function(e) {
			var t = new ze(u);
			return t.ownerDocument = this, t.childNodes = new j(), t.name = e, t.nodeName = e, t.localName = e, t.specified = !0, t;
		},
		createEntityReference: function(e) {
			if (!m.Name_exact.test(e)) throw new f(f.INVALID_CHARACTER_ERR, "not a valid xml name \"" + e + "\"");
			if (this.type === "html") throw new f("document is an html document", p.NotSupportedError);
			var t = new qe(u);
			return t.ownerDocument = this, t.childNodes = new j(), t.nodeName = e, t;
		},
		createElementNS: function(e, t) {
			var n = S(e, t), r = new Re(u), i = r.attributes = new ue();
			return r.childNodes = new j(), r.ownerDocument = this, r.nodeName = t, r.tagName = t, r.namespaceURI = n[0], r.prefix = n[1], r.localName = n[2], i._ownerElement = r, r;
		},
		createAttributeNS: function(e, t) {
			var n = S(e, t), r = new ze(u);
			return r.ownerDocument = this, r.childNodes = new j(), r.nodeName = t, r.name = t, r.specified = !0, r.namespaceURI = n[0], r.prefix = n[1], r.localName = n[2], r;
		}
	}, w(Se, P);
	function Re(e) {
		h(e), this._nsMap = Object.create(null);
	}
	Re.prototype = {
		nodeType: E,
		attributes: null,
		getQualifiedName: function() {
			return this.prefix ? this.prefix + ":" + this.localName : this.localName;
		},
		_isInHTMLDocumentAndNamespace: function() {
			return this.ownerDocument.type === "html" && this.namespaceURI === l.HTML;
		},
		hasAttributes: function() {
			return !!(this.attributes && this.attributes.length);
		},
		hasAttribute: function(e) {
			return !!this.getAttributeNode(e);
		},
		getAttribute: function(e) {
			var t = this.getAttributeNode(e);
			return t ? t.value : null;
		},
		getAttributeNode: function(e) {
			return this._isInHTMLDocumentAndNamespace() && (e = e.toLowerCase()), this.attributes.getNamedItem(e);
		},
		setAttribute: function(e, t) {
			this._isInHTMLDocumentAndNamespace() && (e = e.toLowerCase());
			var n = this.getAttributeNode(e);
			n ? n.value = n.nodeValue = "" + t : (n = this.ownerDocument._createAttribute(e), n.value = n.nodeValue = "" + t, this.setAttributeNode(n));
		},
		removeAttribute: function(e) {
			var t = this.getAttributeNode(e);
			t && this.removeAttributeNode(t);
		},
		setAttributeNode: function(e) {
			return this.attributes.setNamedItem(e);
		},
		setAttributeNodeNS: function(e) {
			return this.attributes.setNamedItemNS(e);
		},
		removeAttributeNode: function(e) {
			return this.attributes.removeNamedItem(e.nodeName);
		},
		removeAttributeNS: function(e, t) {
			var n = this.getAttributeNodeNS(e, t);
			n && this.removeAttributeNode(n);
		},
		hasAttributeNS: function(e, t) {
			return this.getAttributeNodeNS(e, t) != null;
		},
		getAttributeNS: function(e, t) {
			var n = this.getAttributeNodeNS(e, t);
			return n ? n.value : null;
		},
		setAttributeNS: function(e, t, n) {
			var r = S(e, t)[2], i = this.getAttributeNodeNS(e, r);
			i ? i.value = i.nodeValue = "" + n : (i = this.ownerDocument.createAttributeNS(e, t), i.value = i.nodeValue = "" + n, this.setAttributeNode(i));
		},
		getAttributeNodeNS: function(e, t) {
			return this.attributes.getNamedItemNS(e, t);
		},
		getElementsByClassName: function(e) {
			var t = y(e);
			return new M(this, function(n) {
				var r = [];
				return t.length > 0 && be(n, function(i) {
					if (i !== n && i.nodeType === E) {
						var a = i.getAttribute("class");
						if (a) {
							var o = e === a;
							if (!o) {
								var s = y(a);
								o = t.every(b(s));
							}
							o && r.push(i);
						}
					}
				}), r;
			});
		},
		getElementsByTagName: function(e) {
			var t = (this.nodeType === ae ? this : this.ownerDocument).type === "html", n = e.toLowerCase();
			return new M(this, function(r) {
				var i = [];
				return be(r, function(a) {
					a !== r && a.nodeType === E && (e === "*" || a.getQualifiedName() === (t && a.namespaceURI === l.HTML ? n : e)) && i.push(a);
				}), i;
			});
		},
		getElementsByTagNameNS: function(e, t) {
			return new M(this, function(n) {
				var r = [];
				return be(n, function(i) {
					i !== n && i.nodeType === E && (e === "*" || i.namespaceURI === e) && (t === "*" || i.localName == t) && r.push(i);
				}), r;
			});
		}
	}, Se.prototype.getElementsByClassName = Re.prototype.getElementsByClassName, Se.prototype.getElementsByTagName = Re.prototype.getElementsByTagName, Se.prototype.getElementsByTagNameNS = Re.prototype.getElementsByTagNameNS, w(Re, P);
	function ze(e) {
		h(e), this.namespaceURI = null, this.prefix = null, this.ownerElement = null;
	}
	ze.prototype.nodeType = D, w(ze, P);
	function Be(e) {
		h(e);
	}
	Be.prototype = {
		data: "",
		substringData: function(e, t) {
			return this.data.substring(e, e + t);
		},
		appendData: function(e) {
			e = this.data + e, this.nodeValue = this.data = e, this.length = e.length;
		},
		insertData: function(e, t) {
			this.replaceData(e, 0, t);
		},
		deleteData: function(e, t) {
			this.replaceData(e, t, "");
		},
		replaceData: function(e, t, n) {
			var r = this.data.substring(0, e), i = this.data.substring(e + t);
			n = r + n + i, this.nodeValue = this.data = n, this.length = n.length;
		}
	}, w(Be, P);
	function Ve(e) {
		h(e);
	}
	Ve.prototype = {
		nodeName: "#text",
		nodeType: O,
		splitText: function(e) {
			var t = this.data, n = t.substring(e);
			t = t.substring(0, e), this.data = this.nodeValue = t, this.length = t.length;
			var r = this.ownerDocument.createTextNode(n);
			return this.parentNode && this.parentNode.insertBefore(r, this.nextSibling), r;
		}
	}, w(Ve, Be);
	function He(e) {
		h(e);
	}
	He.prototype = {
		nodeName: "#comment",
		nodeType: ie
	}, w(He, Be);
	function Ue(e) {
		h(e);
	}
	Ue.prototype = {
		nodeName: "#cdata-section",
		nodeType: ee
	}, w(Ue, Ve);
	function We(e) {
		h(e);
	}
	We.prototype.nodeType = oe, w(We, P);
	function Ge(e) {
		h(e);
	}
	Ge.prototype.nodeType = k, w(Ge, P);
	function Ke(e) {
		h(e);
	}
	Ke.prototype.nodeType = ne, w(Ke, P);
	function qe(e) {
		h(e);
	}
	qe.prototype.nodeType = te, w(qe, P);
	function Je(e) {
		h(e);
	}
	Je.prototype.nodeName = "#document-fragment", Je.prototype.nodeType = se, w(Je, P);
	function Ye(e) {
		h(e);
	}
	Ye.prototype.nodeType = re, w(Ye, Be);
	function Xe() {}
	Xe.prototype.serializeToString = function(e, t) {
		return Ze.call(e, t);
	}, P.prototype.toString = Ze;
	function Ze(e) {
		var t = typeof e == "function" ? {
			requireWellFormed: !1,
			splitCDATASections: !0,
			nodeFilter: e
		} : e == null ? {
			requireWellFormed: !1,
			splitCDATASections: !0,
			nodeFilter: null
		} : {
			requireWellFormed: !!e.requireWellFormed,
			splitCDATASections: e.splitCDATASections !== !1,
			nodeFilter: e.nodeFilter || null
		}, n = [], r = this.nodeType === ae && this.documentElement || this, i = r.prefix, a = r.namespaceURI;
		if (a && i == null) {
			var i = r.lookupPrefix(a);
			if (i == null) var o = [{
				namespace: a,
				prefix: null
			}];
		}
		return et(this, n, o, t), n.join("");
	}
	function Qe(e, t, n) {
		var r = e.prefix || "", i = e.namespaceURI;
		if (!i || r === "xml" && i === l.XML || i === l.XMLNS) return !1;
		for (var a = n.length; a--;) {
			var o = n[a];
			if (o.prefix === r) return o.namespace !== i;
		}
		return !0;
	}
	function $e(e, t, n, r) {
		if (r && !m.QName_exact.test(t)) throw new f("The attribute name \"" + t + "\" is not a valid XML QName", p.InvalidStateError);
		e.push(" ", t, "=\"", n.replace(/[<>&"\t\n\r]/g, ye), "\"");
	}
	function et(e, t, n, r) {
		n ||= [];
		var i = r.nodeFilter, a = r.requireWellFormed, c = r.splitCDATASections, u = (e.nodeType === ae ? e : e.ownerDocument).type === "html";
		xe(e, { ns: n }, {
			enter: function(e, n) {
				var d = n.ns;
				if (i) {
					if (e = i(e), e) {
						if (typeof e == "string") return t.push(e), null;
					} else return null;
				}
				switch (e.nodeType) {
					case E:
						var h = e.attributes, g = h.length, _ = e.tagName, v = _;
						if (!u && !e.prefix && e.namespaceURI) {
							for (var y, b = 0; b < h.length; b++) if (h.item(b).name === "xmlns") {
								y = h.item(b).value;
								break;
							}
							if (!y) for (var x = d.length - 1; x >= 0; x--) {
								var S = d[x];
								if (S.prefix === "" && S.namespace === e.namespaceURI) {
									y = S.namespace;
									break;
								}
							}
							if (y !== e.namespaceURI) for (var x = d.length - 1; x >= 0; x--) {
								var S = d[x];
								if (S.namespace === e.namespaceURI) {
									S.prefix && (v = S.prefix + ":" + _);
									break;
								}
							}
						}
						if (a && !m.QName_exact.test(v)) throw new f("The element name \"" + v + "\" is not a valid XML QName", p.InvalidStateError);
						t.push("<", v);
						for (var C = d.slice(), w = 0; w < g; w++) {
							var T = h.item(w);
							T.prefix == "xmlns" ? C.push({
								prefix: T.localName,
								namespace: T.value
							}) : T.nodeName == "xmlns" && C.push({
								prefix: "",
								namespace: T.value
							});
						}
						for (var w = 0; w < g; w++) {
							var T = h.item(w);
							if (Qe(T, u, C)) {
								var ne = T.prefix || "", k = T.namespaceURI;
								$e(t, ne ? "xmlns:" + ne : "xmlns", k, a), C.push({
									prefix: ne,
									namespace: k
								});
							}
							var A = i ? i(T) : T;
							A && (typeof A == "string" ? t.push(A) : $e(t, A.name, A.value, a));
						}
						if (_ === v && Qe(e, u, C)) {
							var ce = e.prefix || "", k = e.namespaceURI;
							$e(t, ce ? "xmlns:" + ce : "xmlns", k, a), C.push({
								prefix: ce,
								namespace: k
							});
						}
						var le = !e.firstChild;
						if (le && (u || e.namespaceURI === l.HTML) && (le = s(_)), le) return t.push("/>"), null;
						if (t.push(">"), u && o(_)) {
							for (var j = e.firstChild; j;) j.data ? t.push(j.data) : et(j, t, C.slice(), r), j = j.nextSibling;
							return t.push("</", v, ">"), null;
						}
						return {
							ns: C,
							tag: v
						};
					case ae:
					case se:
						if (a && e.nodeType === ae && e.documentElement == null) throw new f("The Document has no documentElement", p.InvalidStateError);
						return { ns: d };
					case D: return $e(t, e.name, e.value, a), null;
					case O:
						if (a && m.InvalidChar.test(e.data)) throw new f("The Text node data contains characters outside the XML Char production", p.InvalidStateError);
						return t.push(e.data.replace(/[<&>]/g, ye)), null;
					case ee:
						if (a && e.data.indexOf("]]>") !== -1) throw new f("The CDATASection data contains \"]]>\"", p.InvalidStateError);
						return c ? t.push(m.CDATA_START, e.data.replace(/]]>/g, "]]]]><![CDATA[>"), m.CDATA_END) : t.push(m.CDATA_START, e.data, m.CDATA_END), null;
					case ie:
						if (a) {
							if (m.InvalidChar.test(e.data)) throw new f("The comment node data contains characters outside the XML Char production", p.InvalidStateError);
							if (e.data.indexOf("--") !== -1 || e.data[e.data.length - 1] === "-") throw new f("The comment node data contains \"--\" or ends with \"-\"", p.InvalidStateError);
						}
						return t.push(m.COMMENT_START, e.data, m.COMMENT_END), null;
					case oe:
						var M = e.publicId, N = e.systemId;
						if (a) {
							if (!m.Name_exact.test(e.name)) throw new f("The doctype name \"" + e.name + "\" is not a valid XML Name", p.InvalidStateError);
							if (M && !m.PubidLiteral_match.test(M)) throw new f("DocumentType publicId is not a valid PubidLiteral", p.InvalidStateError);
							if (N && N !== "." && !m.SystemLiteral_match.test(N)) throw new f("DocumentType systemId is not a valid SystemLiteral", p.InvalidStateError);
							if (e.internalSubset && e.internalSubset.indexOf("]>") !== -1) throw new f("DocumentType internalSubset contains \"]>\"", p.InvalidStateError);
						}
						return t.push(m.DOCTYPE_DECL_START, " ", e.name), M ? (t.push(" ", m.PUBLIC, " ", M), N && N !== "." && t.push(" ", N)) : N && N !== "." && t.push(" ", m.SYSTEM, " ", N), e.internalSubset && t.push(" [", e.internalSubset, "]"), t.push(">"), null;
					case re:
						if (a) {
							if (!m.NCName_exact.test(e.target) || e.target.toLowerCase() === "xml") throw new f("The processing instruction target \"" + e.target + "\" is not a valid XML NCName or is reserved", p.InvalidStateError);
							if (m.InvalidChar.test(e.data)) throw new f("The ProcessingInstruction data contains characters outside the XML Char production", p.InvalidStateError);
							if (e.data.indexOf("?>") !== -1) throw new f("The ProcessingInstruction data contains \"?>\"", p.InvalidStateError);
						}
						return t.push("<?", e.target, " ", e.data, "?>"), null;
					case te:
						if (a && !m.Name_exact.test(e.nodeName)) throw new f("The entity reference name \"" + e.nodeName + "\" is not a valid XML Name", p.InvalidStateError);
						return t.push("&", e.nodeName, ";"), null;
					default: return t.push("??", e.nodeName), null;
				}
			},
			exit: function(e, n) {
				n && n.tag && t.push("</", n.tag, ">");
			}
		});
	}
	function tt(e, t, n) {
		var r;
		return xe(t, null, { enter: function(t, i) {
			var a = t.cloneNode(!1);
			return a.ownerDocument = e, a.parentNode = null, i === null ? r = a : i.appendChild(a), t.nodeType === D || n ? a : null;
		} }), r;
	}
	function nt(e, t, n) {
		var r;
		return xe(t, null, { enter: function(t, a) {
			var o = new t.constructor(u);
			for (var s in t) if (i(t, s)) {
				var c = t[s];
				typeof c != "object" && c != o[s] && (o[s] = c);
			}
			t.childNodes && (o.childNodes = new j()), o.ownerDocument = e;
			var l = n;
			switch (o.nodeType) {
				case E:
					var d = t.attributes, f = o.attributes = new ue(), p = d.length;
					f._ownerElement = o;
					for (var m = 0; m < p; m++) o.setAttributeNode(nt(e, d.item(m), !0));
					break;
				case D: l = !0;
			}
			return a === null ? r = o : a.appendChild(o), l ? o : null;
		} }), r;
	}
	function rt(e, t, n) {
		e[t] = n;
	}
	function it(e) {
		for (var t = [], n = e.firstChild; n;) n.nodeType === E && t.push(n), n = n.nextSibling;
		return t;
	}
	try {
		Object.defineProperty && (Object.defineProperty(M.prototype, "length", { get: function() {
			return N(this), this.$$length;
		} }), Object.defineProperty(P.prototype, "textContent", {
			get: function() {
				if (this.nodeType === E || this.nodeType === se) {
					var e = [];
					return xe(this, null, { enter: function(t) {
						if (t.nodeType === E || t.nodeType === se) return !0;
						if (t.nodeType === re || t.nodeType === ie) return null;
						e.push(t.nodeValue);
					} }), e.join("");
				}
				return this.nodeValue;
			},
			set: function(e) {
				switch (this.nodeType) {
					case E:
					case se:
						for (; this.firstChild;) this.removeChild(this.firstChild);
						(e || String(e)) && this.appendChild(this.ownerDocument.createTextNode(e));
						break;
					default: this.data = e, this.value = e, this.nodeValue = e;
				}
			}
		}), Object.defineProperty(Be.prototype, "data", {
			get: function() {
				return this._data == null ? "" : this._data;
			},
			set: function(e) {
				this._data = e, this.length = typeof e == "string" ? e.length : 0;
			}
		}), Object.defineProperty(Be.prototype, "nodeValue", {
			get: function() {
				return this.data;
			},
			set: function(e) {
				this.data = e;
			},
			enumerable: !0,
			configurable: !0
		}), Object.defineProperty(Re.prototype, "children", { get: function() {
			return new M(this, it);
		} }), Object.defineProperty(Se.prototype, "children", { get: function() {
			return new M(this, it);
		} }), Object.defineProperty(Je.prototype, "children", { get: function() {
			return new M(this, it);
		} }), rt = function(e, t, n) {
			e["$$" + t] = n;
		});
	} catch {}
	e._updateLiveList = N, e.Attr = ze, e.CDATASection = Ue, e.CharacterData = Be, e.Comment = He, e.Document = Se, e.DocumentFragment = Je, e.DocumentType = We, e.DOMImplementation = ve, e.Element = Re, e.Entity = Ke, e.EntityReference = qe, e.LiveNodeList = M, e.NamedNodeMap = ue, e.Node = P, e.NodeList = j, e.Notation = Ge, e.Text = Ve, e.ProcessingInstruction = Ye, e.walkDOM = xe, e.XMLSerializer = Xe;
})), da = /* @__PURE__ */ cn(((e) => {
	var t = sa().freeze;
	e.XML_ENTITIES = t({
		amp: "&",
		apos: "'",
		gt: ">",
		lt: "<",
		quot: "\""
	}), e.HTML_ENTITIES = t({
		Aacute: "Á",
		aacute: "á",
		Abreve: "Ă",
		abreve: "ă",
		ac: "∾",
		acd: "∿",
		acE: "∾̳",
		Acirc: "Â",
		acirc: "â",
		acute: "´",
		Acy: "А",
		acy: "а",
		AElig: "Æ",
		aelig: "æ",
		af: "⁡",
		Afr: "𝔄",
		afr: "𝔞",
		Agrave: "À",
		agrave: "à",
		alefsym: "ℵ",
		aleph: "ℵ",
		Alpha: "Α",
		alpha: "α",
		Amacr: "Ā",
		amacr: "ā",
		amalg: "⨿",
		AMP: "&",
		amp: "&",
		And: "⩓",
		and: "∧",
		andand: "⩕",
		andd: "⩜",
		andslope: "⩘",
		andv: "⩚",
		ang: "∠",
		ange: "⦤",
		angle: "∠",
		angmsd: "∡",
		angmsdaa: "⦨",
		angmsdab: "⦩",
		angmsdac: "⦪",
		angmsdad: "⦫",
		angmsdae: "⦬",
		angmsdaf: "⦭",
		angmsdag: "⦮",
		angmsdah: "⦯",
		angrt: "∟",
		angrtvb: "⊾",
		angrtvbd: "⦝",
		angsph: "∢",
		angst: "Å",
		angzarr: "⍼",
		Aogon: "Ą",
		aogon: "ą",
		Aopf: "𝔸",
		aopf: "𝕒",
		ap: "≈",
		apacir: "⩯",
		apE: "⩰",
		ape: "≊",
		apid: "≋",
		apos: "'",
		ApplyFunction: "⁡",
		approx: "≈",
		approxeq: "≊",
		Aring: "Å",
		aring: "å",
		Ascr: "𝒜",
		ascr: "𝒶",
		Assign: "≔",
		ast: "*",
		asymp: "≈",
		asympeq: "≍",
		Atilde: "Ã",
		atilde: "ã",
		Auml: "Ä",
		auml: "ä",
		awconint: "∳",
		awint: "⨑",
		backcong: "≌",
		backepsilon: "϶",
		backprime: "‵",
		backsim: "∽",
		backsimeq: "⋍",
		Backslash: "∖",
		Barv: "⫧",
		barvee: "⊽",
		Barwed: "⌆",
		barwed: "⌅",
		barwedge: "⌅",
		bbrk: "⎵",
		bbrktbrk: "⎶",
		bcong: "≌",
		Bcy: "Б",
		bcy: "б",
		bdquo: "„",
		becaus: "∵",
		Because: "∵",
		because: "∵",
		bemptyv: "⦰",
		bepsi: "϶",
		bernou: "ℬ",
		Bernoullis: "ℬ",
		Beta: "Β",
		beta: "β",
		beth: "ℶ",
		between: "≬",
		Bfr: "𝔅",
		bfr: "𝔟",
		bigcap: "⋂",
		bigcirc: "◯",
		bigcup: "⋃",
		bigodot: "⨀",
		bigoplus: "⨁",
		bigotimes: "⨂",
		bigsqcup: "⨆",
		bigstar: "★",
		bigtriangledown: "▽",
		bigtriangleup: "△",
		biguplus: "⨄",
		bigvee: "⋁",
		bigwedge: "⋀",
		bkarow: "⤍",
		blacklozenge: "⧫",
		blacksquare: "▪",
		blacktriangle: "▴",
		blacktriangledown: "▾",
		blacktriangleleft: "◂",
		blacktriangleright: "▸",
		blank: "␣",
		blk12: "▒",
		blk14: "░",
		blk34: "▓",
		block: "█",
		bne: "=⃥",
		bnequiv: "≡⃥",
		bNot: "⫭",
		bnot: "⌐",
		Bopf: "𝔹",
		bopf: "𝕓",
		bot: "⊥",
		bottom: "⊥",
		bowtie: "⋈",
		boxbox: "⧉",
		boxDL: "╗",
		boxDl: "╖",
		boxdL: "╕",
		boxdl: "┐",
		boxDR: "╔",
		boxDr: "╓",
		boxdR: "╒",
		boxdr: "┌",
		boxH: "═",
		boxh: "─",
		boxHD: "╦",
		boxHd: "╤",
		boxhD: "╥",
		boxhd: "┬",
		boxHU: "╩",
		boxHu: "╧",
		boxhU: "╨",
		boxhu: "┴",
		boxminus: "⊟",
		boxplus: "⊞",
		boxtimes: "⊠",
		boxUL: "╝",
		boxUl: "╜",
		boxuL: "╛",
		boxul: "┘",
		boxUR: "╚",
		boxUr: "╙",
		boxuR: "╘",
		boxur: "└",
		boxV: "║",
		boxv: "│",
		boxVH: "╬",
		boxVh: "╫",
		boxvH: "╪",
		boxvh: "┼",
		boxVL: "╣",
		boxVl: "╢",
		boxvL: "╡",
		boxvl: "┤",
		boxVR: "╠",
		boxVr: "╟",
		boxvR: "╞",
		boxvr: "├",
		bprime: "‵",
		Breve: "˘",
		breve: "˘",
		brvbar: "¦",
		Bscr: "ℬ",
		bscr: "𝒷",
		bsemi: "⁏",
		bsim: "∽",
		bsime: "⋍",
		bsol: "\\",
		bsolb: "⧅",
		bsolhsub: "⟈",
		bull: "•",
		bullet: "•",
		bump: "≎",
		bumpE: "⪮",
		bumpe: "≏",
		Bumpeq: "≎",
		bumpeq: "≏",
		Cacute: "Ć",
		cacute: "ć",
		Cap: "⋒",
		cap: "∩",
		capand: "⩄",
		capbrcup: "⩉",
		capcap: "⩋",
		capcup: "⩇",
		capdot: "⩀",
		CapitalDifferentialD: "ⅅ",
		caps: "∩︀",
		caret: "⁁",
		caron: "ˇ",
		Cayleys: "ℭ",
		ccaps: "⩍",
		Ccaron: "Č",
		ccaron: "č",
		Ccedil: "Ç",
		ccedil: "ç",
		Ccirc: "Ĉ",
		ccirc: "ĉ",
		Cconint: "∰",
		ccups: "⩌",
		ccupssm: "⩐",
		Cdot: "Ċ",
		cdot: "ċ",
		cedil: "¸",
		Cedilla: "¸",
		cemptyv: "⦲",
		cent: "¢",
		CenterDot: "·",
		centerdot: "·",
		Cfr: "ℭ",
		cfr: "𝔠",
		CHcy: "Ч",
		chcy: "ч",
		check: "✓",
		checkmark: "✓",
		Chi: "Χ",
		chi: "χ",
		cir: "○",
		circ: "ˆ",
		circeq: "≗",
		circlearrowleft: "↺",
		circlearrowright: "↻",
		circledast: "⊛",
		circledcirc: "⊚",
		circleddash: "⊝",
		CircleDot: "⊙",
		circledR: "®",
		circledS: "Ⓢ",
		CircleMinus: "⊖",
		CirclePlus: "⊕",
		CircleTimes: "⊗",
		cirE: "⧃",
		cire: "≗",
		cirfnint: "⨐",
		cirmid: "⫯",
		cirscir: "⧂",
		ClockwiseContourIntegral: "∲",
		CloseCurlyDoubleQuote: "”",
		CloseCurlyQuote: "’",
		clubs: "♣",
		clubsuit: "♣",
		Colon: "∷",
		colon: ":",
		Colone: "⩴",
		colone: "≔",
		coloneq: "≔",
		comma: ",",
		commat: "@",
		comp: "∁",
		compfn: "∘",
		complement: "∁",
		complexes: "ℂ",
		cong: "≅",
		congdot: "⩭",
		Congruent: "≡",
		Conint: "∯",
		conint: "∮",
		ContourIntegral: "∮",
		Copf: "ℂ",
		copf: "𝕔",
		coprod: "∐",
		Coproduct: "∐",
		COPY: "©",
		copy: "©",
		copysr: "℗",
		CounterClockwiseContourIntegral: "∳",
		crarr: "↵",
		Cross: "⨯",
		cross: "✗",
		Cscr: "𝒞",
		cscr: "𝒸",
		csub: "⫏",
		csube: "⫑",
		csup: "⫐",
		csupe: "⫒",
		ctdot: "⋯",
		cudarrl: "⤸",
		cudarrr: "⤵",
		cuepr: "⋞",
		cuesc: "⋟",
		cularr: "↶",
		cularrp: "⤽",
		Cup: "⋓",
		cup: "∪",
		cupbrcap: "⩈",
		CupCap: "≍",
		cupcap: "⩆",
		cupcup: "⩊",
		cupdot: "⊍",
		cupor: "⩅",
		cups: "∪︀",
		curarr: "↷",
		curarrm: "⤼",
		curlyeqprec: "⋞",
		curlyeqsucc: "⋟",
		curlyvee: "⋎",
		curlywedge: "⋏",
		curren: "¤",
		curvearrowleft: "↶",
		curvearrowright: "↷",
		cuvee: "⋎",
		cuwed: "⋏",
		cwconint: "∲",
		cwint: "∱",
		cylcty: "⌭",
		Dagger: "‡",
		dagger: "†",
		daleth: "ℸ",
		Darr: "↡",
		dArr: "⇓",
		darr: "↓",
		dash: "‐",
		Dashv: "⫤",
		dashv: "⊣",
		dbkarow: "⤏",
		dblac: "˝",
		Dcaron: "Ď",
		dcaron: "ď",
		Dcy: "Д",
		dcy: "д",
		DD: "ⅅ",
		dd: "ⅆ",
		ddagger: "‡",
		ddarr: "⇊",
		DDotrahd: "⤑",
		ddotseq: "⩷",
		deg: "°",
		Del: "∇",
		Delta: "Δ",
		delta: "δ",
		demptyv: "⦱",
		dfisht: "⥿",
		Dfr: "𝔇",
		dfr: "𝔡",
		dHar: "⥥",
		dharl: "⇃",
		dharr: "⇂",
		DiacriticalAcute: "´",
		DiacriticalDot: "˙",
		DiacriticalDoubleAcute: "˝",
		DiacriticalGrave: "`",
		DiacriticalTilde: "˜",
		diam: "⋄",
		Diamond: "⋄",
		diamond: "⋄",
		diamondsuit: "♦",
		diams: "♦",
		die: "¨",
		DifferentialD: "ⅆ",
		digamma: "ϝ",
		disin: "⋲",
		div: "÷",
		divide: "÷",
		divideontimes: "⋇",
		divonx: "⋇",
		DJcy: "Ђ",
		djcy: "ђ",
		dlcorn: "⌞",
		dlcrop: "⌍",
		dollar: "$",
		Dopf: "𝔻",
		dopf: "𝕕",
		Dot: "¨",
		dot: "˙",
		DotDot: "⃜",
		doteq: "≐",
		doteqdot: "≑",
		DotEqual: "≐",
		dotminus: "∸",
		dotplus: "∔",
		dotsquare: "⊡",
		doublebarwedge: "⌆",
		DoubleContourIntegral: "∯",
		DoubleDot: "¨",
		DoubleDownArrow: "⇓",
		DoubleLeftArrow: "⇐",
		DoubleLeftRightArrow: "⇔",
		DoubleLeftTee: "⫤",
		DoubleLongLeftArrow: "⟸",
		DoubleLongLeftRightArrow: "⟺",
		DoubleLongRightArrow: "⟹",
		DoubleRightArrow: "⇒",
		DoubleRightTee: "⊨",
		DoubleUpArrow: "⇑",
		DoubleUpDownArrow: "⇕",
		DoubleVerticalBar: "∥",
		DownArrow: "↓",
		Downarrow: "⇓",
		downarrow: "↓",
		DownArrowBar: "⤓",
		DownArrowUpArrow: "⇵",
		DownBreve: "̑",
		downdownarrows: "⇊",
		downharpoonleft: "⇃",
		downharpoonright: "⇂",
		DownLeftRightVector: "⥐",
		DownLeftTeeVector: "⥞",
		DownLeftVector: "↽",
		DownLeftVectorBar: "⥖",
		DownRightTeeVector: "⥟",
		DownRightVector: "⇁",
		DownRightVectorBar: "⥗",
		DownTee: "⊤",
		DownTeeArrow: "↧",
		drbkarow: "⤐",
		drcorn: "⌟",
		drcrop: "⌌",
		Dscr: "𝒟",
		dscr: "𝒹",
		DScy: "Ѕ",
		dscy: "ѕ",
		dsol: "⧶",
		Dstrok: "Đ",
		dstrok: "đ",
		dtdot: "⋱",
		dtri: "▿",
		dtrif: "▾",
		duarr: "⇵",
		duhar: "⥯",
		dwangle: "⦦",
		DZcy: "Џ",
		dzcy: "џ",
		dzigrarr: "⟿",
		Eacute: "É",
		eacute: "é",
		easter: "⩮",
		Ecaron: "Ě",
		ecaron: "ě",
		ecir: "≖",
		Ecirc: "Ê",
		ecirc: "ê",
		ecolon: "≕",
		Ecy: "Э",
		ecy: "э",
		eDDot: "⩷",
		Edot: "Ė",
		eDot: "≑",
		edot: "ė",
		ee: "ⅇ",
		efDot: "≒",
		Efr: "𝔈",
		efr: "𝔢",
		eg: "⪚",
		Egrave: "È",
		egrave: "è",
		egs: "⪖",
		egsdot: "⪘",
		el: "⪙",
		Element: "∈",
		elinters: "⏧",
		ell: "ℓ",
		els: "⪕",
		elsdot: "⪗",
		Emacr: "Ē",
		emacr: "ē",
		empty: "∅",
		emptyset: "∅",
		EmptySmallSquare: "◻",
		emptyv: "∅",
		EmptyVerySmallSquare: "▫",
		emsp: " ",
		emsp13: " ",
		emsp14: " ",
		ENG: "Ŋ",
		eng: "ŋ",
		ensp: " ",
		Eogon: "Ę",
		eogon: "ę",
		Eopf: "𝔼",
		eopf: "𝕖",
		epar: "⋕",
		eparsl: "⧣",
		eplus: "⩱",
		epsi: "ε",
		Epsilon: "Ε",
		epsilon: "ε",
		epsiv: "ϵ",
		eqcirc: "≖",
		eqcolon: "≕",
		eqsim: "≂",
		eqslantgtr: "⪖",
		eqslantless: "⪕",
		Equal: "⩵",
		equals: "=",
		EqualTilde: "≂",
		equest: "≟",
		Equilibrium: "⇌",
		equiv: "≡",
		equivDD: "⩸",
		eqvparsl: "⧥",
		erarr: "⥱",
		erDot: "≓",
		Escr: "ℰ",
		escr: "ℯ",
		esdot: "≐",
		Esim: "⩳",
		esim: "≂",
		Eta: "Η",
		eta: "η",
		ETH: "Ð",
		eth: "ð",
		Euml: "Ë",
		euml: "ë",
		euro: "€",
		excl: "!",
		exist: "∃",
		Exists: "∃",
		expectation: "ℰ",
		ExponentialE: "ⅇ",
		exponentiale: "ⅇ",
		fallingdotseq: "≒",
		Fcy: "Ф",
		fcy: "ф",
		female: "♀",
		ffilig: "ﬃ",
		fflig: "ﬀ",
		ffllig: "ﬄ",
		Ffr: "𝔉",
		ffr: "𝔣",
		filig: "ﬁ",
		FilledSmallSquare: "◼",
		FilledVerySmallSquare: "▪",
		fjlig: "fj",
		flat: "♭",
		fllig: "ﬂ",
		fltns: "▱",
		fnof: "ƒ",
		Fopf: "𝔽",
		fopf: "𝕗",
		ForAll: "∀",
		forall: "∀",
		fork: "⋔",
		forkv: "⫙",
		Fouriertrf: "ℱ",
		fpartint: "⨍",
		frac12: "½",
		frac13: "⅓",
		frac14: "¼",
		frac15: "⅕",
		frac16: "⅙",
		frac18: "⅛",
		frac23: "⅔",
		frac25: "⅖",
		frac34: "¾",
		frac35: "⅗",
		frac38: "⅜",
		frac45: "⅘",
		frac56: "⅚",
		frac58: "⅝",
		frac78: "⅞",
		frasl: "⁄",
		frown: "⌢",
		Fscr: "ℱ",
		fscr: "𝒻",
		gacute: "ǵ",
		Gamma: "Γ",
		gamma: "γ",
		Gammad: "Ϝ",
		gammad: "ϝ",
		gap: "⪆",
		Gbreve: "Ğ",
		gbreve: "ğ",
		Gcedil: "Ģ",
		Gcirc: "Ĝ",
		gcirc: "ĝ",
		Gcy: "Г",
		gcy: "г",
		Gdot: "Ġ",
		gdot: "ġ",
		gE: "≧",
		ge: "≥",
		gEl: "⪌",
		gel: "⋛",
		geq: "≥",
		geqq: "≧",
		geqslant: "⩾",
		ges: "⩾",
		gescc: "⪩",
		gesdot: "⪀",
		gesdoto: "⪂",
		gesdotol: "⪄",
		gesl: "⋛︀",
		gesles: "⪔",
		Gfr: "𝔊",
		gfr: "𝔤",
		Gg: "⋙",
		gg: "≫",
		ggg: "⋙",
		gimel: "ℷ",
		GJcy: "Ѓ",
		gjcy: "ѓ",
		gl: "≷",
		gla: "⪥",
		glE: "⪒",
		glj: "⪤",
		gnap: "⪊",
		gnapprox: "⪊",
		gnE: "≩",
		gne: "⪈",
		gneq: "⪈",
		gneqq: "≩",
		gnsim: "⋧",
		Gopf: "𝔾",
		gopf: "𝕘",
		grave: "`",
		GreaterEqual: "≥",
		GreaterEqualLess: "⋛",
		GreaterFullEqual: "≧",
		GreaterGreater: "⪢",
		GreaterLess: "≷",
		GreaterSlantEqual: "⩾",
		GreaterTilde: "≳",
		Gscr: "𝒢",
		gscr: "ℊ",
		gsim: "≳",
		gsime: "⪎",
		gsiml: "⪐",
		Gt: "≫",
		GT: ">",
		gt: ">",
		gtcc: "⪧",
		gtcir: "⩺",
		gtdot: "⋗",
		gtlPar: "⦕",
		gtquest: "⩼",
		gtrapprox: "⪆",
		gtrarr: "⥸",
		gtrdot: "⋗",
		gtreqless: "⋛",
		gtreqqless: "⪌",
		gtrless: "≷",
		gtrsim: "≳",
		gvertneqq: "≩︀",
		gvnE: "≩︀",
		Hacek: "ˇ",
		hairsp: " ",
		half: "½",
		hamilt: "ℋ",
		HARDcy: "Ъ",
		hardcy: "ъ",
		hArr: "⇔",
		harr: "↔",
		harrcir: "⥈",
		harrw: "↭",
		Hat: "^",
		hbar: "ℏ",
		Hcirc: "Ĥ",
		hcirc: "ĥ",
		hearts: "♥",
		heartsuit: "♥",
		hellip: "…",
		hercon: "⊹",
		Hfr: "ℌ",
		hfr: "𝔥",
		HilbertSpace: "ℋ",
		hksearow: "⤥",
		hkswarow: "⤦",
		hoarr: "⇿",
		homtht: "∻",
		hookleftarrow: "↩",
		hookrightarrow: "↪",
		Hopf: "ℍ",
		hopf: "𝕙",
		horbar: "―",
		HorizontalLine: "─",
		Hscr: "ℋ",
		hscr: "𝒽",
		hslash: "ℏ",
		Hstrok: "Ħ",
		hstrok: "ħ",
		HumpDownHump: "≎",
		HumpEqual: "≏",
		hybull: "⁃",
		hyphen: "‐",
		Iacute: "Í",
		iacute: "í",
		ic: "⁣",
		Icirc: "Î",
		icirc: "î",
		Icy: "И",
		icy: "и",
		Idot: "İ",
		IEcy: "Е",
		iecy: "е",
		iexcl: "¡",
		iff: "⇔",
		Ifr: "ℑ",
		ifr: "𝔦",
		Igrave: "Ì",
		igrave: "ì",
		ii: "ⅈ",
		iiiint: "⨌",
		iiint: "∭",
		iinfin: "⧜",
		iiota: "℩",
		IJlig: "Ĳ",
		ijlig: "ĳ",
		Im: "ℑ",
		Imacr: "Ī",
		imacr: "ī",
		image: "ℑ",
		ImaginaryI: "ⅈ",
		imagline: "ℐ",
		imagpart: "ℑ",
		imath: "ı",
		imof: "⊷",
		imped: "Ƶ",
		Implies: "⇒",
		in: "∈",
		incare: "℅",
		infin: "∞",
		infintie: "⧝",
		inodot: "ı",
		Int: "∬",
		int: "∫",
		intcal: "⊺",
		integers: "ℤ",
		Integral: "∫",
		intercal: "⊺",
		Intersection: "⋂",
		intlarhk: "⨗",
		intprod: "⨼",
		InvisibleComma: "⁣",
		InvisibleTimes: "⁢",
		IOcy: "Ё",
		iocy: "ё",
		Iogon: "Į",
		iogon: "į",
		Iopf: "𝕀",
		iopf: "𝕚",
		Iota: "Ι",
		iota: "ι",
		iprod: "⨼",
		iquest: "¿",
		Iscr: "ℐ",
		iscr: "𝒾",
		isin: "∈",
		isindot: "⋵",
		isinE: "⋹",
		isins: "⋴",
		isinsv: "⋳",
		isinv: "∈",
		it: "⁢",
		Itilde: "Ĩ",
		itilde: "ĩ",
		Iukcy: "І",
		iukcy: "і",
		Iuml: "Ï",
		iuml: "ï",
		Jcirc: "Ĵ",
		jcirc: "ĵ",
		Jcy: "Й",
		jcy: "й",
		Jfr: "𝔍",
		jfr: "𝔧",
		jmath: "ȷ",
		Jopf: "𝕁",
		jopf: "𝕛",
		Jscr: "𝒥",
		jscr: "𝒿",
		Jsercy: "Ј",
		jsercy: "ј",
		Jukcy: "Є",
		jukcy: "є",
		Kappa: "Κ",
		kappa: "κ",
		kappav: "ϰ",
		Kcedil: "Ķ",
		kcedil: "ķ",
		Kcy: "К",
		kcy: "к",
		Kfr: "𝔎",
		kfr: "𝔨",
		kgreen: "ĸ",
		KHcy: "Х",
		khcy: "х",
		KJcy: "Ќ",
		kjcy: "ќ",
		Kopf: "𝕂",
		kopf: "𝕜",
		Kscr: "𝒦",
		kscr: "𝓀",
		lAarr: "⇚",
		Lacute: "Ĺ",
		lacute: "ĺ",
		laemptyv: "⦴",
		lagran: "ℒ",
		Lambda: "Λ",
		lambda: "λ",
		Lang: "⟪",
		lang: "⟨",
		langd: "⦑",
		langle: "⟨",
		lap: "⪅",
		Laplacetrf: "ℒ",
		laquo: "«",
		Larr: "↞",
		lArr: "⇐",
		larr: "←",
		larrb: "⇤",
		larrbfs: "⤟",
		larrfs: "⤝",
		larrhk: "↩",
		larrlp: "↫",
		larrpl: "⤹",
		larrsim: "⥳",
		larrtl: "↢",
		lat: "⪫",
		lAtail: "⤛",
		latail: "⤙",
		late: "⪭",
		lates: "⪭︀",
		lBarr: "⤎",
		lbarr: "⤌",
		lbbrk: "❲",
		lbrace: "{",
		lbrack: "[",
		lbrke: "⦋",
		lbrksld: "⦏",
		lbrkslu: "⦍",
		Lcaron: "Ľ",
		lcaron: "ľ",
		Lcedil: "Ļ",
		lcedil: "ļ",
		lceil: "⌈",
		lcub: "{",
		Lcy: "Л",
		lcy: "л",
		ldca: "⤶",
		ldquo: "“",
		ldquor: "„",
		ldrdhar: "⥧",
		ldrushar: "⥋",
		ldsh: "↲",
		lE: "≦",
		le: "≤",
		LeftAngleBracket: "⟨",
		LeftArrow: "←",
		Leftarrow: "⇐",
		leftarrow: "←",
		LeftArrowBar: "⇤",
		LeftArrowRightArrow: "⇆",
		leftarrowtail: "↢",
		LeftCeiling: "⌈",
		LeftDoubleBracket: "⟦",
		LeftDownTeeVector: "⥡",
		LeftDownVector: "⇃",
		LeftDownVectorBar: "⥙",
		LeftFloor: "⌊",
		leftharpoondown: "↽",
		leftharpoonup: "↼",
		leftleftarrows: "⇇",
		LeftRightArrow: "↔",
		Leftrightarrow: "⇔",
		leftrightarrow: "↔",
		leftrightarrows: "⇆",
		leftrightharpoons: "⇋",
		leftrightsquigarrow: "↭",
		LeftRightVector: "⥎",
		LeftTee: "⊣",
		LeftTeeArrow: "↤",
		LeftTeeVector: "⥚",
		leftthreetimes: "⋋",
		LeftTriangle: "⊲",
		LeftTriangleBar: "⧏",
		LeftTriangleEqual: "⊴",
		LeftUpDownVector: "⥑",
		LeftUpTeeVector: "⥠",
		LeftUpVector: "↿",
		LeftUpVectorBar: "⥘",
		LeftVector: "↼",
		LeftVectorBar: "⥒",
		lEg: "⪋",
		leg: "⋚",
		leq: "≤",
		leqq: "≦",
		leqslant: "⩽",
		les: "⩽",
		lescc: "⪨",
		lesdot: "⩿",
		lesdoto: "⪁",
		lesdotor: "⪃",
		lesg: "⋚︀",
		lesges: "⪓",
		lessapprox: "⪅",
		lessdot: "⋖",
		lesseqgtr: "⋚",
		lesseqqgtr: "⪋",
		LessEqualGreater: "⋚",
		LessFullEqual: "≦",
		LessGreater: "≶",
		lessgtr: "≶",
		LessLess: "⪡",
		lesssim: "≲",
		LessSlantEqual: "⩽",
		LessTilde: "≲",
		lfisht: "⥼",
		lfloor: "⌊",
		Lfr: "𝔏",
		lfr: "𝔩",
		lg: "≶",
		lgE: "⪑",
		lHar: "⥢",
		lhard: "↽",
		lharu: "↼",
		lharul: "⥪",
		lhblk: "▄",
		LJcy: "Љ",
		ljcy: "љ",
		Ll: "⋘",
		ll: "≪",
		llarr: "⇇",
		llcorner: "⌞",
		Lleftarrow: "⇚",
		llhard: "⥫",
		lltri: "◺",
		Lmidot: "Ŀ",
		lmidot: "ŀ",
		lmoust: "⎰",
		lmoustache: "⎰",
		lnap: "⪉",
		lnapprox: "⪉",
		lnE: "≨",
		lne: "⪇",
		lneq: "⪇",
		lneqq: "≨",
		lnsim: "⋦",
		loang: "⟬",
		loarr: "⇽",
		lobrk: "⟦",
		LongLeftArrow: "⟵",
		Longleftarrow: "⟸",
		longleftarrow: "⟵",
		LongLeftRightArrow: "⟷",
		Longleftrightarrow: "⟺",
		longleftrightarrow: "⟷",
		longmapsto: "⟼",
		LongRightArrow: "⟶",
		Longrightarrow: "⟹",
		longrightarrow: "⟶",
		looparrowleft: "↫",
		looparrowright: "↬",
		lopar: "⦅",
		Lopf: "𝕃",
		lopf: "𝕝",
		loplus: "⨭",
		lotimes: "⨴",
		lowast: "∗",
		lowbar: "_",
		LowerLeftArrow: "↙",
		LowerRightArrow: "↘",
		loz: "◊",
		lozenge: "◊",
		lozf: "⧫",
		lpar: "(",
		lparlt: "⦓",
		lrarr: "⇆",
		lrcorner: "⌟",
		lrhar: "⇋",
		lrhard: "⥭",
		lrm: "‎",
		lrtri: "⊿",
		lsaquo: "‹",
		Lscr: "ℒ",
		lscr: "𝓁",
		Lsh: "↰",
		lsh: "↰",
		lsim: "≲",
		lsime: "⪍",
		lsimg: "⪏",
		lsqb: "[",
		lsquo: "‘",
		lsquor: "‚",
		Lstrok: "Ł",
		lstrok: "ł",
		Lt: "≪",
		LT: "<",
		lt: "<",
		ltcc: "⪦",
		ltcir: "⩹",
		ltdot: "⋖",
		lthree: "⋋",
		ltimes: "⋉",
		ltlarr: "⥶",
		ltquest: "⩻",
		ltri: "◃",
		ltrie: "⊴",
		ltrif: "◂",
		ltrPar: "⦖",
		lurdshar: "⥊",
		luruhar: "⥦",
		lvertneqq: "≨︀",
		lvnE: "≨︀",
		macr: "¯",
		male: "♂",
		malt: "✠",
		maltese: "✠",
		Map: "⤅",
		map: "↦",
		mapsto: "↦",
		mapstodown: "↧",
		mapstoleft: "↤",
		mapstoup: "↥",
		marker: "▮",
		mcomma: "⨩",
		Mcy: "М",
		mcy: "м",
		mdash: "—",
		mDDot: "∺",
		measuredangle: "∡",
		MediumSpace: " ",
		Mellintrf: "ℳ",
		Mfr: "𝔐",
		mfr: "𝔪",
		mho: "℧",
		micro: "µ",
		mid: "∣",
		midast: "*",
		midcir: "⫰",
		middot: "·",
		minus: "−",
		minusb: "⊟",
		minusd: "∸",
		minusdu: "⨪",
		MinusPlus: "∓",
		mlcp: "⫛",
		mldr: "…",
		mnplus: "∓",
		models: "⊧",
		Mopf: "𝕄",
		mopf: "𝕞",
		mp: "∓",
		Mscr: "ℳ",
		mscr: "𝓂",
		mstpos: "∾",
		Mu: "Μ",
		mu: "μ",
		multimap: "⊸",
		mumap: "⊸",
		nabla: "∇",
		Nacute: "Ń",
		nacute: "ń",
		nang: "∠⃒",
		nap: "≉",
		napE: "⩰̸",
		napid: "≋̸",
		napos: "ŉ",
		napprox: "≉",
		natur: "♮",
		natural: "♮",
		naturals: "ℕ",
		nbsp: "\xA0",
		nbump: "≎̸",
		nbumpe: "≏̸",
		ncap: "⩃",
		Ncaron: "Ň",
		ncaron: "ň",
		Ncedil: "Ņ",
		ncedil: "ņ",
		ncong: "≇",
		ncongdot: "⩭̸",
		ncup: "⩂",
		Ncy: "Н",
		ncy: "н",
		ndash: "–",
		ne: "≠",
		nearhk: "⤤",
		neArr: "⇗",
		nearr: "↗",
		nearrow: "↗",
		nedot: "≐̸",
		NegativeMediumSpace: "​",
		NegativeThickSpace: "​",
		NegativeThinSpace: "​",
		NegativeVeryThinSpace: "​",
		nequiv: "≢",
		nesear: "⤨",
		nesim: "≂̸",
		NestedGreaterGreater: "≫",
		NestedLessLess: "≪",
		NewLine: "\n",
		nexist: "∄",
		nexists: "∄",
		Nfr: "𝔑",
		nfr: "𝔫",
		ngE: "≧̸",
		nge: "≱",
		ngeq: "≱",
		ngeqq: "≧̸",
		ngeqslant: "⩾̸",
		nges: "⩾̸",
		nGg: "⋙̸",
		ngsim: "≵",
		nGt: "≫⃒",
		ngt: "≯",
		ngtr: "≯",
		nGtv: "≫̸",
		nhArr: "⇎",
		nharr: "↮",
		nhpar: "⫲",
		ni: "∋",
		nis: "⋼",
		nisd: "⋺",
		niv: "∋",
		NJcy: "Њ",
		njcy: "њ",
		nlArr: "⇍",
		nlarr: "↚",
		nldr: "‥",
		nlE: "≦̸",
		nle: "≰",
		nLeftarrow: "⇍",
		nleftarrow: "↚",
		nLeftrightarrow: "⇎",
		nleftrightarrow: "↮",
		nleq: "≰",
		nleqq: "≦̸",
		nleqslant: "⩽̸",
		nles: "⩽̸",
		nless: "≮",
		nLl: "⋘̸",
		nlsim: "≴",
		nLt: "≪⃒",
		nlt: "≮",
		nltri: "⋪",
		nltrie: "⋬",
		nLtv: "≪̸",
		nmid: "∤",
		NoBreak: "⁠",
		NonBreakingSpace: "\xA0",
		Nopf: "ℕ",
		nopf: "𝕟",
		Not: "⫬",
		not: "¬",
		NotCongruent: "≢",
		NotCupCap: "≭",
		NotDoubleVerticalBar: "∦",
		NotElement: "∉",
		NotEqual: "≠",
		NotEqualTilde: "≂̸",
		NotExists: "∄",
		NotGreater: "≯",
		NotGreaterEqual: "≱",
		NotGreaterFullEqual: "≧̸",
		NotGreaterGreater: "≫̸",
		NotGreaterLess: "≹",
		NotGreaterSlantEqual: "⩾̸",
		NotGreaterTilde: "≵",
		NotHumpDownHump: "≎̸",
		NotHumpEqual: "≏̸",
		notin: "∉",
		notindot: "⋵̸",
		notinE: "⋹̸",
		notinva: "∉",
		notinvb: "⋷",
		notinvc: "⋶",
		NotLeftTriangle: "⋪",
		NotLeftTriangleBar: "⧏̸",
		NotLeftTriangleEqual: "⋬",
		NotLess: "≮",
		NotLessEqual: "≰",
		NotLessGreater: "≸",
		NotLessLess: "≪̸",
		NotLessSlantEqual: "⩽̸",
		NotLessTilde: "≴",
		NotNestedGreaterGreater: "⪢̸",
		NotNestedLessLess: "⪡̸",
		notni: "∌",
		notniva: "∌",
		notnivb: "⋾",
		notnivc: "⋽",
		NotPrecedes: "⊀",
		NotPrecedesEqual: "⪯̸",
		NotPrecedesSlantEqual: "⋠",
		NotReverseElement: "∌",
		NotRightTriangle: "⋫",
		NotRightTriangleBar: "⧐̸",
		NotRightTriangleEqual: "⋭",
		NotSquareSubset: "⊏̸",
		NotSquareSubsetEqual: "⋢",
		NotSquareSuperset: "⊐̸",
		NotSquareSupersetEqual: "⋣",
		NotSubset: "⊂⃒",
		NotSubsetEqual: "⊈",
		NotSucceeds: "⊁",
		NotSucceedsEqual: "⪰̸",
		NotSucceedsSlantEqual: "⋡",
		NotSucceedsTilde: "≿̸",
		NotSuperset: "⊃⃒",
		NotSupersetEqual: "⊉",
		NotTilde: "≁",
		NotTildeEqual: "≄",
		NotTildeFullEqual: "≇",
		NotTildeTilde: "≉",
		NotVerticalBar: "∤",
		npar: "∦",
		nparallel: "∦",
		nparsl: "⫽⃥",
		npart: "∂̸",
		npolint: "⨔",
		npr: "⊀",
		nprcue: "⋠",
		npre: "⪯̸",
		nprec: "⊀",
		npreceq: "⪯̸",
		nrArr: "⇏",
		nrarr: "↛",
		nrarrc: "⤳̸",
		nrarrw: "↝̸",
		nRightarrow: "⇏",
		nrightarrow: "↛",
		nrtri: "⋫",
		nrtrie: "⋭",
		nsc: "⊁",
		nsccue: "⋡",
		nsce: "⪰̸",
		Nscr: "𝒩",
		nscr: "𝓃",
		nshortmid: "∤",
		nshortparallel: "∦",
		nsim: "≁",
		nsime: "≄",
		nsimeq: "≄",
		nsmid: "∤",
		nspar: "∦",
		nsqsube: "⋢",
		nsqsupe: "⋣",
		nsub: "⊄",
		nsubE: "⫅̸",
		nsube: "⊈",
		nsubset: "⊂⃒",
		nsubseteq: "⊈",
		nsubseteqq: "⫅̸",
		nsucc: "⊁",
		nsucceq: "⪰̸",
		nsup: "⊅",
		nsupE: "⫆̸",
		nsupe: "⊉",
		nsupset: "⊃⃒",
		nsupseteq: "⊉",
		nsupseteqq: "⫆̸",
		ntgl: "≹",
		Ntilde: "Ñ",
		ntilde: "ñ",
		ntlg: "≸",
		ntriangleleft: "⋪",
		ntrianglelefteq: "⋬",
		ntriangleright: "⋫",
		ntrianglerighteq: "⋭",
		Nu: "Ν",
		nu: "ν",
		num: "#",
		numero: "№",
		numsp: " ",
		nvap: "≍⃒",
		nVDash: "⊯",
		nVdash: "⊮",
		nvDash: "⊭",
		nvdash: "⊬",
		nvge: "≥⃒",
		nvgt: ">⃒",
		nvHarr: "⤄",
		nvinfin: "⧞",
		nvlArr: "⤂",
		nvle: "≤⃒",
		nvlt: "<⃒",
		nvltrie: "⊴⃒",
		nvrArr: "⤃",
		nvrtrie: "⊵⃒",
		nvsim: "∼⃒",
		nwarhk: "⤣",
		nwArr: "⇖",
		nwarr: "↖",
		nwarrow: "↖",
		nwnear: "⤧",
		Oacute: "Ó",
		oacute: "ó",
		oast: "⊛",
		ocir: "⊚",
		Ocirc: "Ô",
		ocirc: "ô",
		Ocy: "О",
		ocy: "о",
		odash: "⊝",
		Odblac: "Ő",
		odblac: "ő",
		odiv: "⨸",
		odot: "⊙",
		odsold: "⦼",
		OElig: "Œ",
		oelig: "œ",
		ofcir: "⦿",
		Ofr: "𝔒",
		ofr: "𝔬",
		ogon: "˛",
		Ograve: "Ò",
		ograve: "ò",
		ogt: "⧁",
		ohbar: "⦵",
		ohm: "Ω",
		oint: "∮",
		olarr: "↺",
		olcir: "⦾",
		olcross: "⦻",
		oline: "‾",
		olt: "⧀",
		Omacr: "Ō",
		omacr: "ō",
		Omega: "Ω",
		omega: "ω",
		Omicron: "Ο",
		omicron: "ο",
		omid: "⦶",
		ominus: "⊖",
		Oopf: "𝕆",
		oopf: "𝕠",
		opar: "⦷",
		OpenCurlyDoubleQuote: "“",
		OpenCurlyQuote: "‘",
		operp: "⦹",
		oplus: "⊕",
		Or: "⩔",
		or: "∨",
		orarr: "↻",
		ord: "⩝",
		order: "ℴ",
		orderof: "ℴ",
		ordf: "ª",
		ordm: "º",
		origof: "⊶",
		oror: "⩖",
		orslope: "⩗",
		orv: "⩛",
		oS: "Ⓢ",
		Oscr: "𝒪",
		oscr: "ℴ",
		Oslash: "Ø",
		oslash: "ø",
		osol: "⊘",
		Otilde: "Õ",
		otilde: "õ",
		Otimes: "⨷",
		otimes: "⊗",
		otimesas: "⨶",
		Ouml: "Ö",
		ouml: "ö",
		ovbar: "⌽",
		OverBar: "‾",
		OverBrace: "⏞",
		OverBracket: "⎴",
		OverParenthesis: "⏜",
		par: "∥",
		para: "¶",
		parallel: "∥",
		parsim: "⫳",
		parsl: "⫽",
		part: "∂",
		PartialD: "∂",
		Pcy: "П",
		pcy: "п",
		percnt: "%",
		period: ".",
		permil: "‰",
		perp: "⊥",
		pertenk: "‱",
		Pfr: "𝔓",
		pfr: "𝔭",
		Phi: "Φ",
		phi: "φ",
		phiv: "ϕ",
		phmmat: "ℳ",
		phone: "☎",
		Pi: "Π",
		pi: "π",
		pitchfork: "⋔",
		piv: "ϖ",
		planck: "ℏ",
		planckh: "ℎ",
		plankv: "ℏ",
		plus: "+",
		plusacir: "⨣",
		plusb: "⊞",
		pluscir: "⨢",
		plusdo: "∔",
		plusdu: "⨥",
		pluse: "⩲",
		PlusMinus: "±",
		plusmn: "±",
		plussim: "⨦",
		plustwo: "⨧",
		pm: "±",
		Poincareplane: "ℌ",
		pointint: "⨕",
		Popf: "ℙ",
		popf: "𝕡",
		pound: "£",
		Pr: "⪻",
		pr: "≺",
		prap: "⪷",
		prcue: "≼",
		prE: "⪳",
		pre: "⪯",
		prec: "≺",
		precapprox: "⪷",
		preccurlyeq: "≼",
		Precedes: "≺",
		PrecedesEqual: "⪯",
		PrecedesSlantEqual: "≼",
		PrecedesTilde: "≾",
		preceq: "⪯",
		precnapprox: "⪹",
		precneqq: "⪵",
		precnsim: "⋨",
		precsim: "≾",
		Prime: "″",
		prime: "′",
		primes: "ℙ",
		prnap: "⪹",
		prnE: "⪵",
		prnsim: "⋨",
		prod: "∏",
		Product: "∏",
		profalar: "⌮",
		profline: "⌒",
		profsurf: "⌓",
		prop: "∝",
		Proportion: "∷",
		Proportional: "∝",
		propto: "∝",
		prsim: "≾",
		prurel: "⊰",
		Pscr: "𝒫",
		pscr: "𝓅",
		Psi: "Ψ",
		psi: "ψ",
		puncsp: " ",
		Qfr: "𝔔",
		qfr: "𝔮",
		qint: "⨌",
		Qopf: "ℚ",
		qopf: "𝕢",
		qprime: "⁗",
		Qscr: "𝒬",
		qscr: "𝓆",
		quaternions: "ℍ",
		quatint: "⨖",
		quest: "?",
		questeq: "≟",
		QUOT: "\"",
		quot: "\"",
		rAarr: "⇛",
		race: "∽̱",
		Racute: "Ŕ",
		racute: "ŕ",
		radic: "√",
		raemptyv: "⦳",
		Rang: "⟫",
		rang: "⟩",
		rangd: "⦒",
		range: "⦥",
		rangle: "⟩",
		raquo: "»",
		Rarr: "↠",
		rArr: "⇒",
		rarr: "→",
		rarrap: "⥵",
		rarrb: "⇥",
		rarrbfs: "⤠",
		rarrc: "⤳",
		rarrfs: "⤞",
		rarrhk: "↪",
		rarrlp: "↬",
		rarrpl: "⥅",
		rarrsim: "⥴",
		Rarrtl: "⤖",
		rarrtl: "↣",
		rarrw: "↝",
		rAtail: "⤜",
		ratail: "⤚",
		ratio: "∶",
		rationals: "ℚ",
		RBarr: "⤐",
		rBarr: "⤏",
		rbarr: "⤍",
		rbbrk: "❳",
		rbrace: "}",
		rbrack: "]",
		rbrke: "⦌",
		rbrksld: "⦎",
		rbrkslu: "⦐",
		Rcaron: "Ř",
		rcaron: "ř",
		Rcedil: "Ŗ",
		rcedil: "ŗ",
		rceil: "⌉",
		rcub: "}",
		Rcy: "Р",
		rcy: "р",
		rdca: "⤷",
		rdldhar: "⥩",
		rdquo: "”",
		rdquor: "”",
		rdsh: "↳",
		Re: "ℜ",
		real: "ℜ",
		realine: "ℛ",
		realpart: "ℜ",
		reals: "ℝ",
		rect: "▭",
		REG: "®",
		reg: "®",
		ReverseElement: "∋",
		ReverseEquilibrium: "⇋",
		ReverseUpEquilibrium: "⥯",
		rfisht: "⥽",
		rfloor: "⌋",
		Rfr: "ℜ",
		rfr: "𝔯",
		rHar: "⥤",
		rhard: "⇁",
		rharu: "⇀",
		rharul: "⥬",
		Rho: "Ρ",
		rho: "ρ",
		rhov: "ϱ",
		RightAngleBracket: "⟩",
		RightArrow: "→",
		Rightarrow: "⇒",
		rightarrow: "→",
		RightArrowBar: "⇥",
		RightArrowLeftArrow: "⇄",
		rightarrowtail: "↣",
		RightCeiling: "⌉",
		RightDoubleBracket: "⟧",
		RightDownTeeVector: "⥝",
		RightDownVector: "⇂",
		RightDownVectorBar: "⥕",
		RightFloor: "⌋",
		rightharpoondown: "⇁",
		rightharpoonup: "⇀",
		rightleftarrows: "⇄",
		rightleftharpoons: "⇌",
		rightrightarrows: "⇉",
		rightsquigarrow: "↝",
		RightTee: "⊢",
		RightTeeArrow: "↦",
		RightTeeVector: "⥛",
		rightthreetimes: "⋌",
		RightTriangle: "⊳",
		RightTriangleBar: "⧐",
		RightTriangleEqual: "⊵",
		RightUpDownVector: "⥏",
		RightUpTeeVector: "⥜",
		RightUpVector: "↾",
		RightUpVectorBar: "⥔",
		RightVector: "⇀",
		RightVectorBar: "⥓",
		ring: "˚",
		risingdotseq: "≓",
		rlarr: "⇄",
		rlhar: "⇌",
		rlm: "‏",
		rmoust: "⎱",
		rmoustache: "⎱",
		rnmid: "⫮",
		roang: "⟭",
		roarr: "⇾",
		robrk: "⟧",
		ropar: "⦆",
		Ropf: "ℝ",
		ropf: "𝕣",
		roplus: "⨮",
		rotimes: "⨵",
		RoundImplies: "⥰",
		rpar: ")",
		rpargt: "⦔",
		rppolint: "⨒",
		rrarr: "⇉",
		Rrightarrow: "⇛",
		rsaquo: "›",
		Rscr: "ℛ",
		rscr: "𝓇",
		Rsh: "↱",
		rsh: "↱",
		rsqb: "]",
		rsquo: "’",
		rsquor: "’",
		rthree: "⋌",
		rtimes: "⋊",
		rtri: "▹",
		rtrie: "⊵",
		rtrif: "▸",
		rtriltri: "⧎",
		RuleDelayed: "⧴",
		ruluhar: "⥨",
		rx: "℞",
		Sacute: "Ś",
		sacute: "ś",
		sbquo: "‚",
		Sc: "⪼",
		sc: "≻",
		scap: "⪸",
		Scaron: "Š",
		scaron: "š",
		sccue: "≽",
		scE: "⪴",
		sce: "⪰",
		Scedil: "Ş",
		scedil: "ş",
		Scirc: "Ŝ",
		scirc: "ŝ",
		scnap: "⪺",
		scnE: "⪶",
		scnsim: "⋩",
		scpolint: "⨓",
		scsim: "≿",
		Scy: "С",
		scy: "с",
		sdot: "⋅",
		sdotb: "⊡",
		sdote: "⩦",
		searhk: "⤥",
		seArr: "⇘",
		searr: "↘",
		searrow: "↘",
		sect: "§",
		semi: ";",
		seswar: "⤩",
		setminus: "∖",
		setmn: "∖",
		sext: "✶",
		Sfr: "𝔖",
		sfr: "𝔰",
		sfrown: "⌢",
		sharp: "♯",
		SHCHcy: "Щ",
		shchcy: "щ",
		SHcy: "Ш",
		shcy: "ш",
		ShortDownArrow: "↓",
		ShortLeftArrow: "←",
		shortmid: "∣",
		shortparallel: "∥",
		ShortRightArrow: "→",
		ShortUpArrow: "↑",
		shy: "­",
		Sigma: "Σ",
		sigma: "σ",
		sigmaf: "ς",
		sigmav: "ς",
		sim: "∼",
		simdot: "⩪",
		sime: "≃",
		simeq: "≃",
		simg: "⪞",
		simgE: "⪠",
		siml: "⪝",
		simlE: "⪟",
		simne: "≆",
		simplus: "⨤",
		simrarr: "⥲",
		slarr: "←",
		SmallCircle: "∘",
		smallsetminus: "∖",
		smashp: "⨳",
		smeparsl: "⧤",
		smid: "∣",
		smile: "⌣",
		smt: "⪪",
		smte: "⪬",
		smtes: "⪬︀",
		SOFTcy: "Ь",
		softcy: "ь",
		sol: "/",
		solb: "⧄",
		solbar: "⌿",
		Sopf: "𝕊",
		sopf: "𝕤",
		spades: "♠",
		spadesuit: "♠",
		spar: "∥",
		sqcap: "⊓",
		sqcaps: "⊓︀",
		sqcup: "⊔",
		sqcups: "⊔︀",
		Sqrt: "√",
		sqsub: "⊏",
		sqsube: "⊑",
		sqsubset: "⊏",
		sqsubseteq: "⊑",
		sqsup: "⊐",
		sqsupe: "⊒",
		sqsupset: "⊐",
		sqsupseteq: "⊒",
		squ: "□",
		Square: "□",
		square: "□",
		SquareIntersection: "⊓",
		SquareSubset: "⊏",
		SquareSubsetEqual: "⊑",
		SquareSuperset: "⊐",
		SquareSupersetEqual: "⊒",
		SquareUnion: "⊔",
		squarf: "▪",
		squf: "▪",
		srarr: "→",
		Sscr: "𝒮",
		sscr: "𝓈",
		ssetmn: "∖",
		ssmile: "⌣",
		sstarf: "⋆",
		Star: "⋆",
		star: "☆",
		starf: "★",
		straightepsilon: "ϵ",
		straightphi: "ϕ",
		strns: "¯",
		Sub: "⋐",
		sub: "⊂",
		subdot: "⪽",
		subE: "⫅",
		sube: "⊆",
		subedot: "⫃",
		submult: "⫁",
		subnE: "⫋",
		subne: "⊊",
		subplus: "⪿",
		subrarr: "⥹",
		Subset: "⋐",
		subset: "⊂",
		subseteq: "⊆",
		subseteqq: "⫅",
		SubsetEqual: "⊆",
		subsetneq: "⊊",
		subsetneqq: "⫋",
		subsim: "⫇",
		subsub: "⫕",
		subsup: "⫓",
		succ: "≻",
		succapprox: "⪸",
		succcurlyeq: "≽",
		Succeeds: "≻",
		SucceedsEqual: "⪰",
		SucceedsSlantEqual: "≽",
		SucceedsTilde: "≿",
		succeq: "⪰",
		succnapprox: "⪺",
		succneqq: "⪶",
		succnsim: "⋩",
		succsim: "≿",
		SuchThat: "∋",
		Sum: "∑",
		sum: "∑",
		sung: "♪",
		Sup: "⋑",
		sup: "⊃",
		sup1: "¹",
		sup2: "²",
		sup3: "³",
		supdot: "⪾",
		supdsub: "⫘",
		supE: "⫆",
		supe: "⊇",
		supedot: "⫄",
		Superset: "⊃",
		SupersetEqual: "⊇",
		suphsol: "⟉",
		suphsub: "⫗",
		suplarr: "⥻",
		supmult: "⫂",
		supnE: "⫌",
		supne: "⊋",
		supplus: "⫀",
		Supset: "⋑",
		supset: "⊃",
		supseteq: "⊇",
		supseteqq: "⫆",
		supsetneq: "⊋",
		supsetneqq: "⫌",
		supsim: "⫈",
		supsub: "⫔",
		supsup: "⫖",
		swarhk: "⤦",
		swArr: "⇙",
		swarr: "↙",
		swarrow: "↙",
		swnwar: "⤪",
		szlig: "ß",
		Tab: "	",
		target: "⌖",
		Tau: "Τ",
		tau: "τ",
		tbrk: "⎴",
		Tcaron: "Ť",
		tcaron: "ť",
		Tcedil: "Ţ",
		tcedil: "ţ",
		Tcy: "Т",
		tcy: "т",
		tdot: "⃛",
		telrec: "⌕",
		Tfr: "𝔗",
		tfr: "𝔱",
		there4: "∴",
		Therefore: "∴",
		therefore: "∴",
		Theta: "Θ",
		theta: "θ",
		thetasym: "ϑ",
		thetav: "ϑ",
		thickapprox: "≈",
		thicksim: "∼",
		ThickSpace: "  ",
		thinsp: " ",
		ThinSpace: " ",
		thkap: "≈",
		thksim: "∼",
		THORN: "Þ",
		thorn: "þ",
		Tilde: "∼",
		tilde: "˜",
		TildeEqual: "≃",
		TildeFullEqual: "≅",
		TildeTilde: "≈",
		times: "×",
		timesb: "⊠",
		timesbar: "⨱",
		timesd: "⨰",
		tint: "∭",
		toea: "⤨",
		top: "⊤",
		topbot: "⌶",
		topcir: "⫱",
		Topf: "𝕋",
		topf: "𝕥",
		topfork: "⫚",
		tosa: "⤩",
		tprime: "‴",
		TRADE: "™",
		trade: "™",
		triangle: "▵",
		triangledown: "▿",
		triangleleft: "◃",
		trianglelefteq: "⊴",
		triangleq: "≜",
		triangleright: "▹",
		trianglerighteq: "⊵",
		tridot: "◬",
		trie: "≜",
		triminus: "⨺",
		TripleDot: "⃛",
		triplus: "⨹",
		trisb: "⧍",
		tritime: "⨻",
		trpezium: "⏢",
		Tscr: "𝒯",
		tscr: "𝓉",
		TScy: "Ц",
		tscy: "ц",
		TSHcy: "Ћ",
		tshcy: "ћ",
		Tstrok: "Ŧ",
		tstrok: "ŧ",
		twixt: "≬",
		twoheadleftarrow: "↞",
		twoheadrightarrow: "↠",
		Uacute: "Ú",
		uacute: "ú",
		Uarr: "↟",
		uArr: "⇑",
		uarr: "↑",
		Uarrocir: "⥉",
		Ubrcy: "Ў",
		ubrcy: "ў",
		Ubreve: "Ŭ",
		ubreve: "ŭ",
		Ucirc: "Û",
		ucirc: "û",
		Ucy: "У",
		ucy: "у",
		udarr: "⇅",
		Udblac: "Ű",
		udblac: "ű",
		udhar: "⥮",
		ufisht: "⥾",
		Ufr: "𝔘",
		ufr: "𝔲",
		Ugrave: "Ù",
		ugrave: "ù",
		uHar: "⥣",
		uharl: "↿",
		uharr: "↾",
		uhblk: "▀",
		ulcorn: "⌜",
		ulcorner: "⌜",
		ulcrop: "⌏",
		ultri: "◸",
		Umacr: "Ū",
		umacr: "ū",
		uml: "¨",
		UnderBar: "_",
		UnderBrace: "⏟",
		UnderBracket: "⎵",
		UnderParenthesis: "⏝",
		Union: "⋃",
		UnionPlus: "⊎",
		Uogon: "Ų",
		uogon: "ų",
		Uopf: "𝕌",
		uopf: "𝕦",
		UpArrow: "↑",
		Uparrow: "⇑",
		uparrow: "↑",
		UpArrowBar: "⤒",
		UpArrowDownArrow: "⇅",
		UpDownArrow: "↕",
		Updownarrow: "⇕",
		updownarrow: "↕",
		UpEquilibrium: "⥮",
		upharpoonleft: "↿",
		upharpoonright: "↾",
		uplus: "⊎",
		UpperLeftArrow: "↖",
		UpperRightArrow: "↗",
		Upsi: "ϒ",
		upsi: "υ",
		upsih: "ϒ",
		Upsilon: "Υ",
		upsilon: "υ",
		UpTee: "⊥",
		UpTeeArrow: "↥",
		upuparrows: "⇈",
		urcorn: "⌝",
		urcorner: "⌝",
		urcrop: "⌎",
		Uring: "Ů",
		uring: "ů",
		urtri: "◹",
		Uscr: "𝒰",
		uscr: "𝓊",
		utdot: "⋰",
		Utilde: "Ũ",
		utilde: "ũ",
		utri: "▵",
		utrif: "▴",
		uuarr: "⇈",
		Uuml: "Ü",
		uuml: "ü",
		uwangle: "⦧",
		vangrt: "⦜",
		varepsilon: "ϵ",
		varkappa: "ϰ",
		varnothing: "∅",
		varphi: "ϕ",
		varpi: "ϖ",
		varpropto: "∝",
		vArr: "⇕",
		varr: "↕",
		varrho: "ϱ",
		varsigma: "ς",
		varsubsetneq: "⊊︀",
		varsubsetneqq: "⫋︀",
		varsupsetneq: "⊋︀",
		varsupsetneqq: "⫌︀",
		vartheta: "ϑ",
		vartriangleleft: "⊲",
		vartriangleright: "⊳",
		Vbar: "⫫",
		vBar: "⫨",
		vBarv: "⫩",
		Vcy: "В",
		vcy: "в",
		VDash: "⊫",
		Vdash: "⊩",
		vDash: "⊨",
		vdash: "⊢",
		Vdashl: "⫦",
		Vee: "⋁",
		vee: "∨",
		veebar: "⊻",
		veeeq: "≚",
		vellip: "⋮",
		Verbar: "‖",
		verbar: "|",
		Vert: "‖",
		vert: "|",
		VerticalBar: "∣",
		VerticalLine: "|",
		VerticalSeparator: "❘",
		VerticalTilde: "≀",
		VeryThinSpace: " ",
		Vfr: "𝔙",
		vfr: "𝔳",
		vltri: "⊲",
		vnsub: "⊂⃒",
		vnsup: "⊃⃒",
		Vopf: "𝕍",
		vopf: "𝕧",
		vprop: "∝",
		vrtri: "⊳",
		Vscr: "𝒱",
		vscr: "𝓋",
		vsubnE: "⫋︀",
		vsubne: "⊊︀",
		vsupnE: "⫌︀",
		vsupne: "⊋︀",
		Vvdash: "⊪",
		vzigzag: "⦚",
		Wcirc: "Ŵ",
		wcirc: "ŵ",
		wedbar: "⩟",
		Wedge: "⋀",
		wedge: "∧",
		wedgeq: "≙",
		weierp: "℘",
		Wfr: "𝔚",
		wfr: "𝔴",
		Wopf: "𝕎",
		wopf: "𝕨",
		wp: "℘",
		wr: "≀",
		wreath: "≀",
		Wscr: "𝒲",
		wscr: "𝓌",
		xcap: "⋂",
		xcirc: "◯",
		xcup: "⋃",
		xdtri: "▽",
		Xfr: "𝔛",
		xfr: "𝔵",
		xhArr: "⟺",
		xharr: "⟷",
		Xi: "Ξ",
		xi: "ξ",
		xlArr: "⟸",
		xlarr: "⟵",
		xmap: "⟼",
		xnis: "⋻",
		xodot: "⨀",
		Xopf: "𝕏",
		xopf: "𝕩",
		xoplus: "⨁",
		xotime: "⨂",
		xrArr: "⟹",
		xrarr: "⟶",
		Xscr: "𝒳",
		xscr: "𝓍",
		xsqcup: "⨆",
		xuplus: "⨄",
		xutri: "△",
		xvee: "⋁",
		xwedge: "⋀",
		Yacute: "Ý",
		yacute: "ý",
		YAcy: "Я",
		yacy: "я",
		Ycirc: "Ŷ",
		ycirc: "ŷ",
		Ycy: "Ы",
		ycy: "ы",
		yen: "¥",
		Yfr: "𝔜",
		yfr: "𝔶",
		YIcy: "Ї",
		yicy: "ї",
		Yopf: "𝕐",
		yopf: "𝕪",
		Yscr: "𝒴",
		yscr: "𝓎",
		YUcy: "Ю",
		yucy: "ю",
		Yuml: "Ÿ",
		yuml: "ÿ",
		Zacute: "Ź",
		zacute: "ź",
		Zcaron: "Ž",
		zcaron: "ž",
		Zcy: "З",
		zcy: "з",
		Zdot: "Ż",
		zdot: "ż",
		zeetrf: "ℨ",
		ZeroWidthSpace: "​",
		Zeta: "Ζ",
		zeta: "ζ",
		Zfr: "ℨ",
		zfr: "𝔷",
		ZHcy: "Ж",
		zhcy: "ж",
		zigrarr: "⇝",
		Zopf: "ℤ",
		zopf: "𝕫",
		Zscr: "𝒵",
		zscr: "𝓏",
		zwj: "‍",
		zwnj: "‌"
	}), e.entityMap = e.HTML_ENTITIES;
})), fa = /* @__PURE__ */ cn(((e) => {
	var t = sa(), n = la(), r = ca(), i = t.isHTMLEscapableRawTextElement, a = t.isHTMLMimeType, o = t.isHTMLRawTextElement, s = t.hasOwn, c = t.NAMESPACE, l = r.ParseError, u = r.DOMException, d = 0, f = 1, p = 2, m = 3, h = 4, g = 5, _ = 6, v = 7;
	function y() {}
	y.prototype = { parse: function(e, t, n) {
		var r = this.domBuilder;
		r.startDocument(), E(t, t = Object.create(null)), x(e, t, n, r, this.errorHandler), r.endDocument();
	} };
	var b = /&#?\w+;?/g;
	function x(e, r, i, o, c) {
		var d = a(o.mimeType);
		e.indexOf(n.UNICODE_REPLACEMENT_CHARACTER) >= 0 && c.warning("Unicode replacement character detected, source encoding issues?");
		function f(e) {
			if (e > 65535) {
				e -= 65536;
				var t = 55296 + (e >> 10), n = 56320 + (e & 1023);
				return String.fromCharCode(t, n);
			}
			return String.fromCharCode(e);
		}
		function p(e) {
			var t = e[e.length - 1] === ";" ? e : e + ";";
			if (!d && t !== e) return c.error("EntityRef: expecting ;"), e;
			var r = n.Reference.exec(t);
			if (!r || r[0].length !== t.length) return c.error("entity not matching Reference production: " + e), e;
			var a = t.slice(1, -1);
			return s(i, a) ? i[a] : a.charAt(0) === "#" ? f(parseInt(a.substring(1).replace("x", "0x"))) : (c.error("entity not found:" + e), e);
		}
		function m(t) {
			if (t > D) {
				var n = e.substring(D, t).replace(b, p);
				v && y(D), o.characters(n, 0, t - D), D = t;
			}
		}
		var h = 0, g = 0, _ = /\r\n?|\n|$/g, v = o.locator;
		function y(t, n) {
			for (; t >= g && (n = _.exec(e));) h = g, g = n.index + n[0].length, v.lineNumber++;
			v.columnNumber = t - h + 1;
		}
		for (var x = [{ currentNSMap: r }], E = [], D = 0;;) {
			try {
				var O = e.indexOf("<", D);
				if (O < 0) {
					if (!d && E.length > 0) return c.fatalError("unclosed xml tag(s): " + E.join(", "));
					if (!e.substring(D).match(/^\s*$/)) {
						var re = o.doc, ie = re.createTextNode(e.substring(D));
						if (re.documentElement) return c.error("Extra content at the end of the document");
						re.appendChild(ie), o.currentElement = ie;
					}
					return;
				}
				if (O > D) {
					var ae = e.substring(D, O);
					!d && E.length === 0 && (ae = ae.replace(new RegExp(n.S_OPT.source, "g"), ""), ae && c.error("Unexpected content outside root element: '" + ae + "'")), m(O);
				}
				switch (e.charAt(O + 1)) {
					case "/":
						var oe = e.indexOf(">", O + 2), se = e.substring(O + 2, oe > 0 ? oe : void 0);
						if (!se) return c.fatalError("end tag name missing");
						var k = n.reg("^", n.QName_group, n.S_OPT, "$"), A = oe > 0 && k.exec(se);
						if (!A) {
							var ce = oe > 0 && n.reg("^", n.QName_group).exec(se);
							if (d && ce) c.warning("end tag name contains invalid trailing characters: \"" + se + "\""), A = ce;
							else if (ce && new RegExp(k.source, k.flags + "m").test(se)) c.error("end tag name is followed by a line break and trailing content: \"" + se + "\""), A = ce;
							else return c.fatalError("end tag name contains invalid characters: \"" + se + "\"");
						}
						if (!o.currentElement && !o.doc.documentElement) return;
						var le = E[E.length - 1] || o.currentElement.tagName || o.doc.documentElement.tagName || "";
						if (le !== A[1]) {
							var j = A[1].toLowerCase();
							if (!d || le.toLowerCase() !== j) return c.fatalError("Opening and ending tag mismatch: \"" + le + "\" != \"" + se + "\"");
						}
						var M = x.pop();
						E.pop();
						var N = M.localNSMap;
						if (o.endElement(M.uri, M.localName, le), N) for (var ue in N) s(N, ue) && o.endPrefixMapping(ue);
						oe++;
						break;
					case "?":
						v && y(O), oe = te(e, O, o, c);
						break;
					case "!":
						v && y(O), oe = ee(e, O, o, c, d);
						break;
					default:
						v && y(O);
						var de = new ne(), fe = x[x.length - 1].currentNSMap, oe = C(e, O, de, fe, p, c, d), pe = de.length;
						if (de.closed || (d && t.isHTMLVoidElement(de.tagName) ? de.closed = !0 : E.push(de.tagName)), v && pe) {
							for (var me = S(v, {}), he = 0; he < pe; he++) {
								var ge = de[he];
								y(ge.offset), ge.locator = S(v, {});
							}
							o.locator = me, w(de, o, fe) && x.push(de), o.locator = v;
						} else w(de, o, fe) && x.push(de);
						d && !de.closed ? oe = T(e, oe, de.tagName, p, o) : oe++;
				}
			} catch (e) {
				if (e instanceof l) throw e;
				if (e instanceof u) return c.fatalError("Error constructing the DOM: " + e.name + ": " + e.message, e);
				c.error("element parse error: " + e), oe = -1;
			}
			oe > D ? D = oe : m(Math.max(O, D) + 1);
		}
	}
	function S(e, t) {
		return t.lineNumber = e.lineNumber, t.columnNumber = e.columnNumber, t;
	}
	function C(e, t, n, r, i, a, o) {
		function c(e, t, r) {
			if (s(n.attributeNames, e)) return a.fatalError("Attribute " + e + " redefined");
			if (!o && t.indexOf("<") >= 0) return a.fatalError("Unescaped '<' not allowed in attributes values");
			n.addValue(e, t.replace(/[\t\n\r]/g, " ").replace(b, i), r);
		}
		for (var l, u, y = ++t, x = d;;) {
			var S = e.charAt(y);
			if (x === d && S === "<") throw Error("unexpected < in tag name: " + e.slice(t, y));
			switch (S) {
				case "=":
					if (x === f) l = e.slice(t, y), x = m;
					else if (x === p) x = m;
					else throw Error("attribute equal must after attrName");
					break;
				case "'":
				case "\"":
					if (x === m || x === f) {
						if (x === f && (a.warning("attribute value must after \"=\""), l = e.slice(t, y)), t = y + 1, y = e.indexOf(S, t), y > 0) u = e.slice(t, y), c(l, u, t - 1), x = g;
						else throw Error("attribute value no end '" + S + "' match");
					} else if (x == h) u = e.slice(t, y), c(l, u, t), a.warning("attribute \"" + l + "\" missed start quot(" + S + ")!!"), t = y + 1, x = g;
					else throw Error("attribute value must after \"=\"");
					break;
				case "/":
					switch (x) {
						case d: n.setTagName(e.slice(t, y));
						case g:
						case _:
						case v: x = v, n.closed = !0;
						case h:
						case f: break;
						case p:
							n.closed = !0;
							break;
						default: throw Error("attribute invalid close char('/')");
					}
					break;
				case "": return a.error("unexpected end of input"), x == d && n.setTagName(e.slice(t, y)), y;
				case ">":
					switch (x) {
						case d: n.setTagName(e.slice(t, y));
						case g:
						case _:
						case v: break;
						case h:
						case f: u = e.slice(t, y), u.slice(-1) === "/" && (n.closed = !0, u = u.slice(0, -1));
						case p:
							x === p && (u = l), x == h ? (a.warning("attribute \"" + u + "\" missed quot(\")!"), c(l, u, t)) : (o || a.warning("attribute \"" + u + "\" missed value!! \"" + u + "\" instead!!"), c(u, u, t));
							break;
						case m: if (!o) return a.fatalError("AttValue: ' or \" expected");
					}
					return y;
				case "": S = " ";
				default: if (S <= " ") switch (x) {
					case d:
						n.setTagName(e.slice(t, y)), x = _;
						break;
					case f:
						l = e.slice(t, y), x = p;
						break;
					case h:
						var u = e.slice(t, y);
						a.warning("attribute \"" + u + "\" missed quot(\")!!"), c(l, u, t);
					case g: x = _;
				}
				else switch (x) {
					case p:
						o || a.warning("attribute \"" + l + "\" missed value!! \"" + l + "\" instead2!!"), c(l, l, t), t = y, x = f;
						break;
					case g: a.warning("attribute space is required\"" + l + "\"!!");
					case _:
						x = f, t = y;
						break;
					case m:
						x = h, t = y;
						break;
					case v: throw Error("elements closed character '/' and '>' must be connected to");
				}
			}
			y++;
		}
	}
	function w(e, t, n) {
		for (var r = e.tagName, i = null, a = e.length; a--;) {
			var o = e[a], l = o.qName, u = o.value, d = l.indexOf(":");
			if (d > 0) var f = o.prefix = l.slice(0, d), p = l.slice(d + 1), m = f === "xmlns" && p;
			else p = l, f = null, m = l === "xmlns" && "";
			o.localName = p, m !== !1 && (i ?? (i = Object.create(null), n = Object.create(n)), n[m] = i[m] = u, o.uri = c.XMLNS, t.startPrefixMapping(m, u));
		}
		for (var a = e.length; a--;) o = e[a], o.prefix && (o.prefix === "xml" && (o.uri = c.XML), o.prefix !== "xmlns" && (o.uri = n[o.prefix]));
		var d = r.indexOf(":");
		d > 0 ? (f = e.prefix = r.slice(0, d), p = e.localName = r.slice(d + 1)) : (f = null, p = e.localName = r);
		var h = e.uri = n[f || ""];
		if (t.startElement(h, p, r, e), e.closed) {
			if (t.endElement(h, p, r), i) for (f in i) s(i, f) && t.endPrefixMapping(f);
		} else return e.currentNSMap = n, e.localNSMap = i, !0;
	}
	function T(e, t, n, r, a) {
		var s = i(n);
		if (s || o(n)) {
			var c = RegExp("</" + n.replace(/[.*+?^${}()|[\]\\]/g, "\\$&") + ">", "ig");
			c.lastIndex = t;
			var l = c.exec(e), u = l ? l.index : -1;
			if (u < 0) return t + 1;
			var d = e.substring(t + 1, u);
			return s && (d = d.replace(b, r)), a.characters(d, 0, d.length), u;
		}
		return t + 1;
	}
	function E(e, t) {
		for (var n in e) s(e, n) && (t[n] = e[n]);
	}
	function D(e, t) {
		var r = t;
		function i(t) {
			return t ||= 0, e.charAt(r + t);
		}
		function a(e) {
			e ||= 1, r += e;
		}
		function o() {
			for (var t = 0; r < e.length;) {
				var n = i();
				if (n !== " " && n !== "\n" && n !== "	" && n !== "\r") return t;
				t++, a();
			}
			return -1;
		}
		function s() {
			return e.substring(r);
		}
		function c(t) {
			return e.substring(r, r + t.length) === t;
		}
		function l(t) {
			return e.substring(r, r + t.length).toUpperCase() === t.toUpperCase();
		}
		function u(e) {
			var t = n.reg("^", e).exec(s());
			return t ? (a(t[0].length), t[0]) : null;
		}
		return {
			char: i,
			getIndex: function() {
				return r;
			},
			getMatch: u,
			getSource: function() {
				return e;
			},
			skip: a,
			skipBlanks: o,
			substringFromIndex: s,
			substringStartsWith: c,
			substringStartsWithCaseInsensitive: l
		};
	}
	function O(e, t) {
		function r(e, t) {
			var r = n.PI.exec(e.substringFromIndex());
			return r ? r[1].toLowerCase() === "xml" ? t.fatalError("xml declaration is only allowed at the start of the document, but found at position " + e.getIndex()) : (e.skip(r[0].length), r[0]) : t.fatalError("processing instruction is not well-formed at position " + e.getIndex());
		}
		var i = e.getSource();
		if (e.char() === "[") {
			e.skip(1);
			for (var a = e.getIndex(); e.getIndex() < i.length;) {
				if (e.skipBlanks(), e.char() === "]") {
					var o = i.substring(a, e.getIndex());
					return e.skip(1), o;
				}
				var s = null;
				if (e.char() === "<" && e.char(1) === "!") switch (e.char(2)) {
					case "E":
						e.char(3) === "L" ? s = e.getMatch(n.elementdecl) : e.char(3) === "N" && (s = e.getMatch(n.EntityDecl));
						break;
					case "A":
						s = e.getMatch(n.AttlistDecl);
						break;
					case "N":
						s = e.getMatch(n.NotationDecl);
						break;
					case "-": s = e.getMatch(n.Comment);
				}
				else if (e.char() === "<" && e.char(1) === "?") s = r(e, t);
				else if (e.char() === "%") s = e.getMatch(n.PEReference);
				else return t.fatalError("Error detected in Markup declaration");
				if (!s) return t.fatalError("Error in internal subset at position " + e.getIndex());
			}
			return t.fatalError("doctype internal subset is not well-formed, missing ]");
		}
	}
	function ee(e, t, r, i, a) {
		var o = D(e, t);
		switch (a ? o.char(2).toUpperCase() : o.char(2)) {
			case "-":
				var s = o.getMatch(n.Comment);
				return s ? (r.comment(s, n.COMMENT_START.length, s.length - n.COMMENT_START.length - n.COMMENT_END.length), o.getIndex()) : i.fatalError("comment is not well-formed at position " + o.getIndex());
			case "[":
				var c = o.getMatch(n.CDSect);
				return c ? !a && !r.currentElement ? i.fatalError("CDATA outside of element") : (r.startCDATA(), r.characters(c, n.CDATA_START.length, c.length - n.CDATA_START.length - n.CDATA_END.length), r.endCDATA(), o.getIndex()) : i.fatalError("Invalid CDATA starting at position " + t);
			case "D":
				if (r.doc && r.doc.documentElement) return i.fatalError("Doctype not allowed inside or after documentElement at position " + o.getIndex());
				if (a ? !o.substringStartsWithCaseInsensitive(n.DOCTYPE_DECL_START) : !o.substringStartsWith(n.DOCTYPE_DECL_START)) return i.fatalError("Expected " + n.DOCTYPE_DECL_START + " at position " + o.getIndex());
				if (o.skip(n.DOCTYPE_DECL_START.length), o.skipBlanks() < 1) return i.fatalError("Expected whitespace after " + n.DOCTYPE_DECL_START + " at position " + o.getIndex());
				var l = {
					name: void 0,
					publicId: void 0,
					systemId: void 0,
					internalSubset: void 0
				};
				if (l.name = o.getMatch(n.Name), !l.name) return i.fatalError("doctype name missing or contains unexpected characters at position " + o.getIndex());
				if (a && l.name.toLowerCase() !== "html" && i.warning("Unexpected DOCTYPE in HTML document at position " + o.getIndex()), o.skipBlanks(), o.substringStartsWith(n.PUBLIC) || o.substringStartsWith(n.SYSTEM)) {
					var u = n.ExternalID_match.exec(o.substringFromIndex());
					if (!u) return i.fatalError("doctype external id is not well-formed at position " + o.getIndex());
					u.groups.SystemLiteralOnly === void 0 ? (l.systemId = u.groups.SystemLiteral, l.publicId = u.groups.PubidLiteral) : l.systemId = u.groups.SystemLiteralOnly, o.skip(u[0].length);
				} else if (a && o.substringStartsWithCaseInsensitive(n.SYSTEM)) {
					if (o.skip(n.SYSTEM.length), o.skipBlanks() < 1) return i.fatalError("Expected whitespace after " + n.SYSTEM + " at position " + o.getIndex());
					if (l.systemId = o.getMatch(n.ABOUT_LEGACY_COMPAT_SystemLiteral), !l.systemId) return i.fatalError("Expected " + n.ABOUT_LEGACY_COMPAT + " in single or double quotes after " + n.SYSTEM + " at position " + o.getIndex());
				}
				return a && l.systemId && !n.ABOUT_LEGACY_COMPAT_SystemLiteral.test(l.systemId) && i.warning("Unexpected doctype.systemId in HTML document at position " + o.getIndex()), a || (o.skipBlanks(), l.internalSubset = O(o, i)), o.skipBlanks(), o.char() === ">" ? (o.skip(1), r.startDTD(l.name, l.publicId, l.systemId, l.internalSubset), r.endDTD(), o.getIndex()) : i.fatalError("doctype not terminated with > at position " + o.getIndex());
			default: return i.fatalError("Not well-formed XML starting with \"<!\" at position " + t);
		}
	}
	function te(e, t, r, i) {
		var a = e.substring(t).match(n.PI);
		if (!a) return i.fatalError("Invalid processing instruction starting at position " + t);
		if (a[1].toLowerCase() === "xml") {
			if (t > 0) return i.fatalError("processing instruction at position " + t + " is an xml declaration which is only at the start of the document");
			if (!n.XMLDecl.test(e.substring(t))) return i.fatalError("xml declaration is not well-formed");
		}
		return r.processingInstruction(a[1], a[2]), t + a[0].length;
	}
	function ne() {
		this.attributeNames = Object.create(null);
	}
	ne.prototype = {
		setTagName: function(e) {
			if (!n.QName_exact.test(e)) throw Error("invalid tagName:" + e);
			this.tagName = e;
		},
		addValue: function(e, t, r) {
			if (!n.QName_exact.test(e)) throw Error("invalid attribute:" + e);
			this.attributeNames[e] = this.length, this[this.length++] = {
				qName: e,
				value: t,
				offset: r
			};
		},
		length: 0,
		getLocalName: function(e) {
			return this[e].localName;
		},
		getLocator: function(e) {
			return this[e].locator;
		},
		getQName: function(e) {
			return this[e].qName;
		},
		getURI: function(e) {
			return this[e].uri;
		},
		getValue: function(e) {
			return this[e].value;
		}
	}, e.XMLReader = y, e.parseUtils = D, e.parseDoctypeCommentOrCData = ee;
})), pa = /* @__PURE__ */ cn(((e) => {
	var t = sa(), n = ua(), r = ca(), i = da(), a = fa(), o = n.DOMImplementation, s = t.hasDefaultHTMLNamespace, c = t.isHTMLMimeType, l = t.isValidMimeType, u = t.MIME_TYPE, d = t.NAMESPACE, f = r.ParseError, p = a.XMLReader;
	function m(e) {
		return e.replace(/\r[\n\u0085]/g, "\n").replace(/[\r\u0085\u2028\u2029]/g, "\n");
	}
	function h(e) {
		if (e ||= {}, e.locator === void 0 && (e.locator = !0), this.assign = e.assign || t.assign, this.domHandler = e.domHandler || g, this.onError = e.onError || e.errorHandler, e.errorHandler && typeof e.errorHandler != "function") throw TypeError("errorHandler object is no longer supported, switch to onError!");
		e.errorHandler && e.errorHandler("warning", "The `errorHandler` option has been deprecated, use `onError` instead!", this), this.normalizeLineEndings = e.normalizeLineEndings || m, this.locator = !!e.locator, this.xmlns = this.assign(Object.create(null), e.xmlns);
	}
	h.prototype.parseFromString = function(e, n) {
		if (!l(n)) throw TypeError("DOMParser.parseFromString: the provided mimeType \"" + n + "\" is not valid.");
		var r = this.assign(Object.create(null), this.xmlns), a = i.XML_ENTITIES, o = r[""] || null;
		s(n) ? (a = i.HTML_ENTITIES, o = d.HTML) : n === u.XML_SVG_IMAGE && (o = d.SVG), r[""] = o, r.xml = r.xml || d.XML;
		var c = new this.domHandler({
			mimeType: n,
			defaultNamespace: o,
			onError: this.onError
		}), f = this.locator ? {} : void 0;
		this.locator && c.setDocumentLocator(f);
		var m = new p();
		return m.errorHandler = c, m.domBuilder = c, !t.isHTMLMimeType(n) && typeof e != "string" && m.errorHandler.fatalError("source is not a string"), m.parse(this.normalizeLineEndings(String(e)), r, a), c.doc.documentElement || m.errorHandler.fatalError("missing root element"), c.doc;
	};
	function g(e) {
		var t = e || {};
		this.mimeType = t.mimeType || u.XML_APPLICATION, this.defaultNamespace = t.defaultNamespace || null, this.cdata = !1, this.currentElement = void 0, this.doc = void 0, this.locator = void 0, this.onError = t.onError;
	}
	function _(e, t) {
		t.lineNumber = e.lineNumber, t.columnNumber = e.columnNumber;
	}
	g.prototype = {
		startDocument: function() {
			var e = new o();
			this.doc = c(this.mimeType) ? e.createHTMLDocument(!1) : e.createDocument(this.defaultNamespace, "");
		},
		startElement: function(e, t, n, r) {
			var i = this.doc, a = i.createElementNS(e, n || t), o = r.length;
			b(this, a), this.currentElement = a, this.locator && _(this.locator, a);
			for (var s = 0; s < o; s++) {
				var e = r.getURI(s), c = r.getValue(s), n = r.getQName(s), l = i.createAttributeNS(e, n);
				this.locator && _(r.getLocator(s), l), l.value = l.nodeValue = c, a.setAttributeNode(l);
			}
		},
		endElement: function(e, t, n) {
			this.currentElement = this.currentElement.parentNode;
		},
		startPrefixMapping: function(e, t) {},
		endPrefixMapping: function(e) {},
		processingInstruction: function(e, t) {
			var n = this.doc.createProcessingInstruction(e, t);
			this.locator && _(this.locator, n), b(this, n);
		},
		ignorableWhitespace: function(e, t, n) {},
		characters: function(e, t, n) {
			if (e = y.apply(this, arguments), e) {
				if (this.cdata) var r = this.doc.createCDATASection(e);
				else var r = this.doc.createTextNode(e);
				this.currentElement ? this.currentElement.appendChild(r) : /^\s*$/.test(e) && this.doc.appendChild(r), this.locator && _(this.locator, r);
			}
		},
		skippedEntity: function(e) {},
		endDocument: function() {
			this.doc.normalize();
		},
		setDocumentLocator: function(e) {
			e && (e.lineNumber = 0), this.locator = e;
		},
		comment: function(e, t, n) {
			e = y.apply(this, arguments);
			var r = this.doc.createComment(e);
			this.locator && _(this.locator, r), b(this, r);
		},
		startCDATA: function() {
			this.cdata = !0;
		},
		endCDATA: function() {
			this.cdata = !1;
		},
		startDTD: function(e, t, n, r) {
			var i = this.doc.implementation;
			if (i && i.createDocumentType) {
				var a = i.createDocumentType(e, t, n, r);
				this.locator && _(this.locator, a), b(this, a), this.doc.doctype = a;
			}
		},
		reportError: function(e, t) {
			if (typeof this.onError == "function") try {
				this.onError(e, t, this);
			} catch (n) {
				throw new f("Reporting " + e + " \"" + t + "\" caused " + n, this.locator);
			}
			else console.error("[xmldom " + e + "]	" + t, v(this.locator));
		},
		warning: function(e) {
			this.reportError("warning", e);
		},
		error: function(e) {
			this.reportError("error", e);
		},
		fatalError: function(e, t) {
			throw this.reportError("fatalError", e), new f(e, this.locator, t);
		}
	};
	function v(e) {
		if (e) return "\n@#[line:" + e.lineNumber + ",col:" + e.columnNumber + "]";
	}
	function y(e, t, n) {
		return typeof e == "string" ? e.substr(t, n) : e.length >= t + n || t ? new java.lang.String(e, t, n) + "" : e;
	}
	"endDTD,startEntity,endEntity,attributeDecl,elementDecl,externalEntityDecl,internalEntityDecl,resolveEntity,getExternalSubset,notationDecl,unparsedEntityDecl".replace(/\w+/g, function(e) {
		g.prototype[e] = function() {
			return null;
		};
	});
	function b(e, t) {
		e.currentElement ? e.currentElement.appendChild(t) : e.doc.appendChild(t);
	}
	function x(e) {
		if (e === "error") throw "onErrorStopParsing";
	}
	function S() {
		throw "onWarningStopParsing";
	}
	e.__DOMHandler = g, e.DOMParser = h, e.normalizeLineEndings = m, e.onErrorStopParsing = x, e.onWarningStopParsing = S;
})), ma = (/* @__PURE__ */ cn(((e) => {
	var t = sa();
	e.assign = t.assign, e.hasDefaultHTMLNamespace = t.hasDefaultHTMLNamespace, e.isHTMLMimeType = t.isHTMLMimeType, e.isValidMimeType = t.isValidMimeType, e.MIME_TYPE = t.MIME_TYPE, e.NAMESPACE = t.NAMESPACE;
	var n = ca();
	e.DOMException = n.DOMException, e.DOMExceptionName = n.DOMExceptionName, e.ExceptionCode = n.ExceptionCode, e.ParseError = n.ParseError;
	var r = ua();
	e.Attr = r.Attr, e.CDATASection = r.CDATASection, e.CharacterData = r.CharacterData, e.Comment = r.Comment, e.Document = r.Document, e.DocumentFragment = r.DocumentFragment, e.DocumentType = r.DocumentType, e.DOMImplementation = r.DOMImplementation, e.Element = r.Element, e.Entity = r.Entity, e.EntityReference = r.EntityReference, e.LiveNodeList = r.LiveNodeList, e.NamedNodeMap = r.NamedNodeMap, e.Node = r.Node, e.NodeList = r.NodeList, e.Notation = r.Notation, e.ProcessingInstruction = r.ProcessingInstruction, e.Text = r.Text, e.XMLSerializer = r.XMLSerializer;
	var i = pa();
	e.DOMParser = i.DOMParser, e.normalizeLineEndings = i.normalizeLineEndings, e.onErrorStopParsing = i.onErrorStopParsing, e.onWarningStopParsing = i.onWarningStopParsing;
})))();
async function ha(e) {
	let t = await L(e);
	if (!t.isFile()) throw Error(`${W.basename(e)} is not a plain file.`);
	if (t.size > 1048576) throw Error(`${W.basename(e)} is too big to be a module descriptor.`);
	return z(e, "utf8");
}
function ga(e, t) {
	let n = [];
	for (let r = e.firstChild; r; r = r.nextSibling) r.nodeType === r.ELEMENT_NODE && r.nodeName === t && n.push(r);
	return n;
}
function _a(e, t) {
	return ga(e, t)[0]?.getAttribute("value")?.trim() ?? "";
}
function va(e, t) {
	return e.getAttribute(t)?.trim() ?? "";
}
function ya(e) {
	let t = [];
	for (let n of ga(e, "DependedModules")) for (let e of ga(n, "DependedModule")) t.push({
		id: va(e, "Id"),
		version: va(e, "DependentVersion"),
		optional: va(e, "Optional").toLowerCase() === "true"
	});
	for (let n of ga(e, "DependedModuleMetadatas")) for (let e of ga(n, "DependedModuleMetadata")) {
		if (va(e, "incompatible").toLowerCase() === "true" || va(e, "order").toLowerCase() === "loadafterthis") continue;
		let n = {
			id: va(e, "id"),
			version: va(e, "version"),
			optional: va(e, "optional").toLowerCase() === "true"
		};
		va(e, "order").toLowerCase() !== "loadbeforethis" && (n.anyOrder = !0), t.push(n);
	}
	let n = [];
	for (let e of t.filter((e) => e.id)) {
		let t = n.find((t) => t.id.toLowerCase() === e.id.toLowerCase());
		if (!t) n.push(e);
		else {
			t.optional &&= e.optional;
			let n = ee(t.version), r = ee(e.version);
			(r && (!n || vt(r, n) > 0) || !n && !t.version) && (t.version = e.version), e.anyOrder || delete t.anyOrder;
		}
	}
	return n;
}
function ba(e) {
	let t = [];
	for (let n of ga(e, "ModulesToLoadAfterThis")) for (let e of ga(n, "Module")) t.push(va(e, "Id"));
	for (let n of ga(e, "DependedModuleMetadatas")) for (let e of ga(n, "DependedModuleMetadata")) va(e, "order").toLowerCase() === "loadafterthis" && va(e, "incompatible").toLowerCase() !== "true" && t.push(va(e, "id"));
	return t.filter((e, n) => e && t.findIndex((t) => t.toLowerCase() === e.toLowerCase()) === n);
}
function xa(e) {
	let t;
	try {
		t = new ma.DOMParser({ onError: ma.onErrorStopParsing }).parseFromString(e.replace(/^\uFEFF/, ""), "text/xml").documentElement;
	} catch {
		return null;
	}
	if (!t || t.nodeName !== "Module") return null;
	let n = _a(t, "Id");
	if (!n) return null;
	let r = Array.from(t.getElementsByTagName("Tag")).some((e) => e.getAttribute("key") === "DedicatedServerType" && e.getAttribute("value")?.trim().toLowerCase() === "none"), i = ba(t);
	return {
		id: n,
		name: _a(t, "Name") || n,
		version: _a(t, "Version"),
		noDedicatedServer: r,
		requirements: ya(t),
		...i.length > 0 ? { loadBefore: i } : {}
	};
}
function Sa(e) {
	let t;
	try {
		t = new ma.DOMParser({ onError: ma.onErrorStopParsing }).parseFromString(e.charCodeAt(0) === 65279 ? e.slice(1) : e, "text/xml").documentElement;
	} catch {
		return null;
	}
	return !t || t.nodeName !== "Module" ? null : ga(t, "SubModules").flatMap((e) => ga(e, "SubModule")).map((e) => _a(e, "DLLName")).filter((e) => e);
}
//#endregion
//#region electron/main/services/installedMods.ts
async function Ca(e, t) {
	return (await B(W.join(e, "bin", t)).catch(() => [])).some((e) => e.toLowerCase().endsWith(".dll"));
}
async function wa(e, t) {
	let n = (await B(e, { withFileTypes: !0 }).catch(() => [])).find((e) => (e.isDirectory() || e.isSymbolicLink()) && e.name.toLowerCase() === t.toLowerCase());
	return n ? W.join(e, n.name) : null;
}
async function Ta(e) {
	let t = await wa(e, "SceneObj");
	return t !== null && await wa(t, "Main_map") !== null;
}
async function Ea(e, t) {
	let n = W.join(e, t), r;
	try {
		r = await ha(W.join(n, "SubModule.xml"));
	} catch (e) {
		return e.code === "ENOENT" ? null : {
			id: t,
			folder: t,
			name: t,
			version: "",
			alwaysLoaded: !1,
			clientCodeOnly: !1,
			requirements: [],
			installError: {
				key: "requirement.unreadableDescriptor",
				params: { error: e.message }
			}
		};
	}
	let i = xa(r);
	if (!i) return {
		id: t,
		folder: t,
		name: t,
		version: "",
		alwaysLoaded: !1,
		clientCodeOnly: !1,
		requirements: [],
		installError: { key: "requirement.invalidDescriptor" }
	};
	let a = !i.noDedicatedServer && await Ca(n, "Win64_Shipping_Client") && !await Ca(n, "Win64_Shipping_Server"), o = gt(t, i.id), c = {
		id: i.id,
		folder: t,
		name: i.name,
		version: i.version,
		alwaysLoaded: s(i.id) && !o,
		clientCodeOnly: a,
		requirements: i.requirements,
		installError: o
	};
	return i.loadBefore && (c.loadBefore = i.loadBefore), await Ta(n) && (c.campaignMap = !0), c;
}
function Da(e) {
	return /^[A-Za-z0-9][A-Za-z0-9._ ()+'&!-]{0,99}$/.test(e) && !/[. ]$/.test(e) && !e.toLowerCase().endsWith(Oa) && !/^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)/i.test(e);
}
var Oa = ".adding", ka = ".coodsz-staging";
async function Aa(e) {
	return W.basename(e).toLowerCase().endsWith(Oa) && await L(W.join(e, ka)).then((e) => e.isFile(), () => !1);
}
async function ja(e, t) {
	let n = {
		added: [],
		skipped: []
	}, r = await B(t), i = /* @__PURE__ */ new Set();
	for (let e of r) await Aa(W.join(t, e)) ? await H(W.join(t, e), {
		recursive: !0,
		force: !0
	}).catch(() => void 0) : i.add(e.toLowerCase());
	let a = 0;
	for (let r of e) {
		let e = await B(r).catch(() => []), o = e.find((e) => e.toLowerCase() === "submodule.xml"), s = o ? xa(await ha(W.join(r, o)).catch(() => "")) : null, c = W.basename(r);
		if (!s) {
			n.skipped.push({
				folder: c,
				reason: "noDescriptor"
			});
			continue;
		}
		let l = s.id.trim();
		if (!Da(l)) {
			n.skipped.push({
				folder: c,
				reason: "badId",
				id: l
			});
			continue;
		}
		if (d(l) && !j(l)) {
			n.skipped.push({
				folder: c,
				reason: "official",
				id: l
			});
			continue;
		}
		if (i.has(l.toLowerCase()) || i.has(`${l}${Oa}`.toLowerCase()) || j(l)) {
			n.skipped.push({
				folder: c,
				reason: "installed",
				id: l
			});
			continue;
		}
		let u = W.join(t, l), f = `${u}${Oa}`, p = !1;
		try {
			await R(f), p = !0, await Rt(W.join(f, ka), "A Coodsz manager Add mods copy in progress.", "utf8");
			let t = async (e) => {
				let t = await L(e).then((e) => e.isSymbolicLink(), () => !1);
				return t && a++, !t;
			};
			for (let n of e) await Mt(W.join(r, n), W.join(f, n), {
				recursive: !0,
				errorOnExist: !0,
				force: !1,
				filter: t
			});
			if (o && o !== "SubModule.xml" && await V(W.join(f, o), W.join(f, "SubModule.xml")).catch(() => void 0), !await L(W.join(f, "SubModule.xml")).then((e) => e.isFile(), () => !1)) {
				await H(f, {
					recursive: !0,
					force: !0
				}).catch(() => void 0), n.skipped.push({
					folder: c,
					reason: "noDescriptor",
					id: l
				});
				continue;
			}
			await V(f, u), i.add(l.toLowerCase()), n.added.push(l), await H(W.join(u, ka), { force: !0 }).catch(() => void 0);
		} catch (e) {
			p && await H(f, {
				recursive: !0,
				force: !0
			}).catch(() => void 0), n.skipped.push({
				folder: c,
				reason: "failed",
				id: l,
				error: e instanceof Error ? e.message : String(e)
			});
		}
	}
	return a > 0 && (n.linksSkipped = a), n;
}
function Ma(e, t) {
	let n = (e) => {
		let t = /\d+(\.\d+){0,3}/.exec(e ?? "")?.[0];
		return t ? (t.includes(".") ? t : `${t}.0`).split(".").map(Number) : null;
	}, r = n(e), i = n(t);
	if (!r || !i) return !1;
	for (let e = 0; e < 4; e++) {
		let t = r[e] ?? -1, n = i[e] ?? -1;
		if (t !== n) return t > n;
	}
	return !1;
}
function Na(e, t) {
	let n = (e) => {
		let t = e.trim().replace(/^v/i, "").split(".");
		for (; t.length > 1 && t[t.length - 1] === "0";) t.pop();
		return t.join(".").toLowerCase();
	};
	return n(e) === n(t);
}
var Pa = ["improvedgarrisons", "settlementculturedrift"];
async function Fa(e, t, n) {
	return !Pa.includes(n.toLowerCase()) && await Ca(t, "Win64_Shipping_Server") && !await Ca(e, "Win64_Shipping_Server");
}
var Ia = [
	"bin",
	"sceneobj",
	"moduledata",
	"gui",
	"dsassetpackages",
	"prefabs",
	"assets"
], La = (e) => /\.coodsz-|\.before-fix/i.test(e) || e.toLowerCase() === "compiledprefabs.zip" || /\.(bak|old|backup|log|tmp)$/i.test(e);
async function Ra(e, t) {
	if (!await fo(e) || !await fo(t)) return [];
	let n = [], r = (e) => L(e).then((e) => e.isFile() ? e.size : null, () => null);
	try {
		let i = async (e, a) => {
			for (let o of await B(e, { withFileTypes: !0 })) {
				let s = [...a, o.name];
				if (o.isDirectory()) {
					(s.length > 1 || Ia.includes(o.name.toLowerCase())) && await i(W.join(e, o.name), s);
					continue;
				}
				if (!o.isFile() || s.length < 2 || La(o.name)) continue;
				let c = s[0].toLowerCase(), l = c === "sceneobj" || c === "bin" && o.name.toLowerCase().endsWith(".dll") ? await r(W.join(e, o.name)) : null, u = async (e) => {
					let t = await r(e);
					return t !== null && (l === null || t === l);
				};
				await u(W.join(t, ...s)) || c === "assets" && await u(W.join(t, "Assets.off", ...s.slice(1))) || n.push(s.join("\\"));
			}
		};
		await i(e, []);
	} catch {
		return [];
	}
	return n;
}
async function za(e, t, n, r, i, a) {
	let o = W.join(W.dirname(W.resolve(e)), "removed-mods");
	if (await R(o, { recursive: !0 }), !(await L(o)).isDirectory()) throw Error(`${o} is not a folder.`);
	let s = W.join(e, `${t}${Oa}`);
	await Aa(s) && await H(s, {
		recursive: !0,
		force: !0
	}), await R(s);
	try {
		await Rt(W.join(s, ka), "A Coodsz manager server copy refresh in progress.", "utf8");
		let e = async (e) => !await L(e).then((e) => e.isSymbolicLink(), () => !0), t = await B(n);
		for (let r of t) await Mt(W.join(n, r), W.join(s, r), {
			recursive: !0,
			errorOnExist: !0,
			force: !1,
			filter: e
		});
		let i = t.find((e) => e.toLowerCase() === "submodule.xml");
		if (i && i !== "SubModule.xml" && await V(W.join(s, i), W.join(s, "SubModule.xml")), !await L(W.join(s, "SubModule.xml")).then((e) => e.isFile(), () => !1)) throw Error(`${n} has no SubModule.xml.`);
		let a = t.find((e) => e.toLowerCase() === "assets");
		a && await fo(W.join(r, "Assets.off")) && await fo(W.join(s, a)) && await V(W.join(s, a), W.join(s, "Assets.off"));
	} catch (e) {
		throw await H(s, {
			recursive: !0,
			force: !0
		}).catch(() => void 0), e;
	}
	let c = (e) => String(e).padStart(2, "0"), l = `${a.getFullYear()}${c(a.getMonth() + 1)}${c(a.getDate())}-${c(a.getHours())}${c(a.getMinutes())}${c(a.getSeconds())}`, u = i.replace(/[^\p{L}\p{N}._-]/gu, "_") || "old", d = W.join(o, `${t}-${u}-${l}`);
	for (let e = 2; await L(d).then(() => !0, () => !1); e++) d = W.join(o, `${t}-${u}-${l}-${e}`);
	await V(r, d);
	try {
		await V(s, W.join(e, t));
	} catch (e) {
		throw await V(d, r).catch(() => void 0), await H(s, {
			recursive: !0,
			force: !0
		}).catch(() => void 0), e;
	}
	return await H(W.join(e, t, ka), { force: !0 }).catch(() => void 0), d;
}
var Ba = [
	"native",
	"sandbox",
	"sandboxcore",
	"storymode",
	"custombattle",
	"dedicatedserver.windows",
	"dedicatedserver.linux",
	"coop",
	"coopnightly"
], Va = ["bannerlord.mboptionscreen"];
function Ha(e, t = process.platform === "win32") {
	let n = W.resolve(e);
	return t ? n.toLowerCase() : n;
}
function Ua(e) {
	let t = e;
	return t?.source === "game" ? { source: "game" } : t?.source === "workshop" && typeof t.item == "string" && /^\d{2,20}$/.test(t.item) ? {
		source: "workshop",
		item: t.item
	} : null;
}
function Wa(e, t) {
	return Ka(Ga(e)[Ha(t)]);
}
function Ga(e) {
	let t = e?.servers;
	return t && typeof t == "object" && !Array.isArray(t) ? t : {};
}
function Ka(e) {
	let t = {};
	if (!e || typeof e != "object" || Array.isArray(e)) return t;
	for (let [n, r] of Object.entries(e)) {
		let e = Ua(r);
		e && n && (t[n.toLowerCase()] = e);
	}
	return t;
}
function qa(e, t, n, r) {
	let i = {};
	for (let [t, n] of Object.entries(Ga(e))) {
		let e = Ka(n);
		Object.keys(e).length > 0 && (i[t] = e);
	}
	let a = Ha(t), o = { ...i[a] };
	return r ? o[n.trim().toLowerCase()] = r : delete o[n.trim().toLowerCase()], Object.keys(o).length > 0 ? i[a] = o : delete i[a], { servers: i };
}
function Ja(e) {
	return e.source === "game" ? { source: "game" } : e.item && /^\d{2,20}$/.test(e.item) ? {
		source: "workshop",
		item: e.item
	} : null;
}
async function Ya(e, t) {
	let n = W.resolve(t), r = [], i = [...e.workshop.map((e) => ({
		root: e,
		source: "workshop"
	})), ...e.game.map((e) => ({
		root: e,
		source: "game"
	}))];
	for (let { root: e, source: t } of i) {
		let i = (await B(e, { withFileTypes: !0 }).catch(() => [])).filter((e) => e.isDirectory() && (t === "workshop" || !["engine", "mcmprofiles"].includes(e.name.toLowerCase())));
		for (let a of i) for (let i of await go(W.join(e, a.name))) {
			let e = W.relative(n, i);
			if (!e.startsWith("..") && !W.isAbsolute(e)) continue;
			let o = await _o(i), s = o?.id.trim();
			o && s && r.push({
				id: s,
				name: o.name.trim() || s,
				version: o.version,
				folder: i,
				source: t,
				item: t === "workshop" ? a.name : null
			});
		}
	}
	return r;
}
function Xa(e, t, n) {
	let r = e.filter((e) => t.source === "workshop" ? e.source === "workshop" && e.item === t.item : e.source === "game");
	return t.source !== "game" || r.length < 2 ? r : r.filter((e) => k(W.basename(e.folder), n));
}
function Za(e, t) {
	if (e.length !== 1 || !t || !Na(e[0].version, t)) return null;
	let n = e[0];
	return n.source === "game" ? { source: "game" } : n.item ? {
		source: "workshop",
		item: n.item
	} : null;
}
async function Qa(e, t, n, r, i, a, o = /* @__PURE__ */ new Date()) {
	let s = {
		updated: [],
		fromGame: [],
		failed: [],
		map: null,
		kept: [],
		adopted: {}
	}, c = { ...a }, l = await so(e), u = await Ya(n, e), d = (e, t) => {
		s.kept.some((t) => t.name === e) || s.kept.push({
			name: e,
			why: t
		});
	}, f = [...new Map(t.map((e) => [e.trim().toLowerCase(), e.trim()])).values()].filter((e) => e && !Ba.includes(e.toLowerCase())), p = async (t, n, r) => {
		let i = Ce(l, n);
		if (i) try {
			await za(e, i.id, r.folder, W.join(e, i.folder), i.version, o), t.push(`${r.name} ${i.version} -> ${r.version}`);
		} catch (e) {
			s.failed.push(`${r.name} (${e instanceof Error ? e.message : String(e)})`);
		}
	};
	for (let t of f) {
		let n = Ce(l, t);
		if (!n || n.installError) continue;
		let r = Va.includes(t.toLowerCase()), i = (e) => !!e.version && e.version.toLowerCase() !== n.version.toLowerCase() && (!r || Ma(e.version, n.version)), a = u.filter((e) => k(e.id, t)), o = c[t.toLowerCase()];
		if (!o) {
			let e = Za(a, n.version);
			e ? (c[t.toLowerCase()] = e, s.adopted[t.toLowerCase()] = e) : a.some((e) => (e.source === "workshop" || r) && i(e)) && d(n.name, "unknown");
			continue;
		}
		if (o.source === "game" && !r) continue;
		let f = Xa(a, o, t);
		if (f.length === 0 && o.source === "workshop" && d(n.name, "gone"), f.length > 1) {
			f.some(i) && d(n.name, "several");
			continue;
		}
		let m = f[0];
		m && i(m) && (r || !await Fa(m.folder, W.join(e, n.folder), t)) && (await p(o.source === "workshop" ? s.updated : s.fromGame, t, m), l = await so(e));
	}
	let m = r.trim();
	if (!m || Ba.includes(m.toLowerCase()) || i.has(m.toLowerCase())) return s;
	try {
		l = await so(e);
		let t = W.join(e, m), n = l.find((e) => k(e.folder, m));
		if (!n || !n.version || !await fo(t)) return s;
		let r = c[m.toLowerCase()], a = u.filter((e) => k(e.id, m) && Na(e.version, n.version)), f = r ? Xa(a, r, m) : a, p = async (e) => L(W.join(e, "SceneObj", "Main_map", "scene.xscene")).then((e) => e.isFile(), () => !1), h = null;
		for (let e of f) if (await p(e.folder)) {
			h = e;
			break;
		}
		if (!h && f.length > 0 && (s.map = {
			name: f[0].name,
			source: f[0].folder,
			missing: [],
			error: `${f[0].name} on this PC has no campaign map (SceneObj\\Main_map\\scene.xscene), so it was not copied in`
		}, i.add(m.toLowerCase())), !h || await Fa(h.folder, t, m)) return s;
		let g = await Ra(h.folder, t);
		if (g.length === 0) return s;
		if (!r || f.length > 1) return d(n.name, r ? "several" : "unknown"), s;
		s.map = {
			name: h.name,
			source: h.folder,
			missing: g
		};
		try {
			if (await za(e, m, h.folder, t, n.version, o), !await p(W.join(e, m))) throw Error(`${h.name} landed without its campaign map (SceneObj\\Main_map\\scene.xscene).`);
			let r = await Ra(h.folder, W.join(e, m));
			r.length > 0 && (s.map.still = r, i.add(m.toLowerCase()));
		} catch (e) {
			s.map.error = e instanceof Error ? e.message : String(e), i.add(m.toLowerCase());
		}
	} catch (e) {
		s.mapCheckError = e instanceof Error ? e.message : String(e);
	}
	return s;
}
function $a(e, t) {
	return {
		...e,
		kept: e.kept.filter((e) => {
			let n = `${e.why}:${e.name.toLowerCase()}`;
			return !t.has(n) && (t.add(n), !0);
		})
	};
}
function eo(e) {
	let t = (e) => e.slice(0, 3).join(", "), n = [];
	e.updated.length > 0 && n.push({
		build: (t) => t("launcherLine.modsUpdated", { mods: e.updated.join(", ") }),
		warning: !1
	}), e.fromGame.length > 0 && n.push({
		build: (t) => t("launcherLine.modsUpdatedFromGame", { mods: e.fromGame.join(", ") }),
		warning: !1
	});
	for (let t of e.failed) n.push({
		build: (e) => e("launcherLine.modNotUpdated", { mod: t }),
		warning: !0
	});
	let r = {
		unknown: "launcherLine.modOriginUnknown",
		several: "launcherLine.modOriginSeveral",
		gone: "launcherLine.modOriginGone"
	};
	for (let t of e.kept) n.push({
		build: (e) => e(r[t.why], { name: t.name }),
		warning: !0
	});
	let i = e.map;
	return i?.error ? n.push({
		build: (e) => e("launcherLine.mapRecopyFailed", {
			name: i.name,
			error: i.error?.trim().replace(/\.+$/, "") ?? ""
		}),
		warning: !0
	}) : i && (n.push({
		build: (e) => e("launcherLine.mapRecopied", {
			name: i.name,
			source: i.source,
			files: t(i.missing)
		}),
		warning: !1
	}), i.still && n.push({
		build: (e) => e("launcherLine.mapStillShort", {
			name: i.name,
			files: t(i.still ?? [])
		}),
		warning: !0
	})), e.mapCheckError && n.push({
		build: (t) => t("launcherLine.mapCheckFailed", { error: e.mapCheckError?.trim().replace(/\.+$/, "") ?? "" }),
		warning: !0
	}), n;
}
var to = {
	"0harmony.dll": "Bannerlord.Harmony",
	"mcmv5.dll": "Bannerlord.MBOptionScreen",
	"butterlib.dll": "Bannerlord.ButterLib",
	"uiextenderex.dll": "Bannerlord.UIExtenderEx"
}, no = (e) => new Promise((t, n) => {
	let r = Ut("sha256");
	nn(e).on("error", n).on("data", (e) => r.update(e)).on("end", () => t(r.digest("hex")));
});
async function ro(e, t) {
	let n = t.map((e) => e.trim()).filter((e) => e && !j(e)), r = (e, t) => k(W.basename(e), t) ? 2 : +!/playtest|kept|backup|-old/i.test(W.basename(e)), i = /* @__PURE__ */ new Map();
	for (let t of await B(e, { withFileTypes: !0 }).catch(() => [])) {
		if (!t.isDirectory()) continue;
		let a = W.join(e, t.name), o = (await _o(a))?.id.trim();
		if (!o || !Da(o) || !n.some((e) => k(e, o))) continue;
		let s = i.get(o.toLowerCase());
		(!s || r(a, o) > r(s.folder, o)) && i.set(o.toLowerCase(), {
			id: o,
			folder: a
		});
	}
	let a = /* @__PURE__ */ new Map();
	for (let { id: e, folder: t } of i.values()) {
		let n = /* @__PURE__ */ new Set();
		for (let r of ["Win64_Shipping_Server", "Win64_Shipping_Client"]) {
			let i = await B(W.join(t, "bin", r), { withFileTypes: !0 }).catch(() => []);
			for (let o of i.filter((e) => e.isFile() && e.name.toLowerCase().endsWith(".dll"))) {
				if (n.has(o.name.toLowerCase())) continue;
				n.add(o.name.toLowerCase());
				let i = o.name.toLowerCase(), s = a.get(i) ?? [];
				a.set(i, [...s, {
					module: e,
					relative: `bin\\${r}\\${o.name}`,
					hash: await no(W.join(t, "bin", r, o.name))
				}]);
			}
		}
	}
	let o = {
		clashes: [],
		keep: null
	};
	for (let [e, t] of [...a].sort(([e], [t]) => e.localeCompare(t))) {
		let n = t.find((e) => e.hash !== t[0].hash);
		if (!n) continue;
		let r = t[0];
		o.clashes.push({
			file: W.win32.basename(r.relative),
			first: {
				module: r.module,
				relative: r.relative
			},
			second: {
				module: n.module,
				relative: n.relative
			}
		});
		let i = to[e];
		if (!o.keep && i) {
			let e = k(r.module, i) ? n.module : k(n.module, i) ? r.module : null;
			e && (o.keep = {
				file: W.win32.basename(r.relative),
				owner: i,
				extra: e
			});
		}
		if (o.clashes.length === 4) break;
	}
	return o;
}
function io(e) {
	if (e.clashes.length === 0) return [];
	let t = e.keep;
	return [
		...e.clashes.map((e) => (t) => t("launcherLine.dllClash", {
			file: e.file,
			first: e.first.module,
			firstPath: e.first.relative,
			second: e.second.module,
			secondPath: e.second.relative
		})),
		t ? (e) => e("launcherLine.dllClashKeep", {
			file: t.file,
			owner: t.owner,
			extra: t.extra
		}) : (e) => e("launcherLine.dllClashKeepOne"),
		(e) => e("launcherLine.dllClashDont")
	];
}
var ao = class extends Error {
	folder;
	constructor(e) {
		super(`${e} is a link or leads outside the server's engine folder.`), this.folder = e;
	}
};
async function oo(e, t, n = /* @__PURE__ */ new Date()) {
	let r = W.resolve(e), i = W.dirname(r), a = W.join(i, "removed-mods"), o = (e, t) => process.platform === "win32" ? e.toLowerCase() === t.toLowerCase() : e === t, s = async (e, t) => {
		if (!(await L(e)).isDirectory() || !o(W.dirname(await It(e)), await It(t))) throw new ao(e);
	};
	if (!(await L(i)).isDirectory()) throw new ao(i);
	await s(r, i);
	let c = [];
	for (let e of await B(r, { withFileTypes: !0 })) {
		let n = W.join(r, e.name);
		(e.isDirectory() || e.isSymbolicLink()) && (e.isDirectory() && await Aa(n) || k((await _o(n))?.id.trim() ?? "", t.trim()) && (await s(n, r), c.push(n)));
	}
	if (c.length === 0) return [];
	await R(a, { recursive: !0 }), await s(a, i);
	let l = (e) => String(e).padStart(2, "0"), u = `${n.getFullYear()}${l(n.getMonth() + 1)}${l(n.getDate())}-${l(n.getHours())}${l(n.getMinutes())}${l(n.getSeconds())}`, d = [];
	for (let e of c) {
		let t = W.join(a, `${W.basename(e)}-${u}`);
		for (let n = 2; await L(t).then(() => !0, () => !1); n++) t = W.join(a, `${W.basename(e)}-${u}-${n}`);
		await V(e, t), d.push(t);
	}
	return d;
}
async function so(e) {
	let t = await B(e, { withFileTypes: !0 });
	return (await Promise.all(t.filter((e) => e.isDirectory() || e.isSymbolicLink()).map(async (t) => {
		let n = W.join(e, t.name);
		return await Aa(n) ? null : (await L(W.join(n, ka)).then((e) => e.isFile(), () => !1) && await H(W.join(n, ka), { force: !0 }).catch(() => void 0), Ea(e, t.name));
	}))).filter((e) => e !== null).sort((e, t) => e.name.localeCompare(t.name));
}
async function co(e, t, n) {
	let r = t ? await so(t).catch(() => []) : [];
	await n(D(e, r));
}
function lo(e) {
	return /^\s*SteamPath\s+REG_(?:EXPAND_)?SZ\s+(.+?)\s*$/im.exec(e)?.[1] ?? null;
}
function uo(e) {
	return [...e.matchAll(/"path"\s+"([^"]+)"/gi)].map((e) => e[1].replace(/\\\\/g, "\\"));
}
var fo = (e) => L(e).then((e) => e.isDirectory(), () => !1);
async function po(e, t = process.platform === "win32") {
	let n = [], r = async (e) => {
		let r = W.resolve(e);
		!n.some((e) => t ? e.toLowerCase() === r.toLowerCase() : e === r) && await fo(r) && n.push(r);
	};
	for (let t of e) {
		await r(t);
		let e = await z(W.join(t, "steamapps", "libraryfolders.vdf"), "utf8").catch(() => "");
		for (let t of uo(e)) await r(t);
	}
	return n;
}
async function mo(e) {
	let t = async (e) => await L(W.join(e, "bin", "Win64_Shipping_Client", "Bannerlord.exe")).then((e) => e.isFile(), () => !1) && await fo(W.join(e, "Modules")) ? W.join(e, "Modules") : null;
	for (let n of e) {
		let e = await t(W.join(n, "steamapps", "common", "Mount & Blade II Bannerlord"));
		if (e) return e;
		let r = await z(W.join(n, "steamapps", "appmanifest_261550.acf"), "utf8").catch(() => ""), i = /"installdir"\s+"([^"\\/]+)"/i.exec(r)?.[1], a = i && i !== "." && i !== ".." ? await t(W.join(n, "steamapps", "common", i)) : null;
		if (a) return a;
	}
	return null;
}
var ho = ["coopmarriage", "familyappearanceeditor"];
async function go(e, t = 0) {
	if (t > 3) return [];
	let n = await B(e, { withFileTypes: !0 }).catch(() => []);
	return n.some((e) => e.isFile() && e.name.toLowerCase() === "submodule.xml") ? [e] : (await Promise.all(n.filter((e) => e.isDirectory()).map((n) => go(W.join(e, n.name), t + 1)))).flat();
}
async function _o(e) {
	let t = (await B(e).catch(() => [])).find((e) => e.toLowerCase() === "submodule.xml");
	return t ? xa(await ha(W.join(e, t)).catch(() => "")) : null;
}
async function vo(e, t, n) {
	let i = /* @__PURE__ */ new Map(), a = n ? W.resolve(n) : null, o = [...e.workshop.map((e) => ({
		root: e,
		source: "workshop"
	})), ...e.game.map((e) => ({
		root: e,
		source: "game"
	}))];
	for (let { root: e, source: n } of o) {
		let o = (await B(e, { withFileTypes: !0 }).catch(() => [])).filter((e) => e.isDirectory() && (n === "workshop" || !["engine", "mcmprofiles"].includes(e.name.toLowerCase()))), s = await Promise.all(o.map(async (t) => Promise.all((await go(W.join(e, t.name))).map(async (e) => ({
			folder: e,
			item: t.name,
			descriptor: await _o(e)
		})))));
		for (let { folder: e, item: o, descriptor: c } of s.flat()) {
			if (!c) continue;
			let s = a ? W.relative(a, e) : "..";
			if (!s.startsWith("..") && !W.isAbsolute(s)) continue;
			let l = c.id.trim();
			if (!Da(l) || d(l) || r(l) || ho.includes(l.toLowerCase())) continue;
			let u = i.get(l.toLowerCase());
			(!u || (n === "workshop" ? u.source === "game" : u.source === "game" && k(W.basename(e), l) && !k(W.basename(u.folder), l))) && i.set(l.toLowerCase(), {
				id: l,
				name: c.name.trim() || l,
				version: c.version,
				source: n,
				onServer: Ce(t, l) !== void 0,
				overhaul: ne(l),
				folder: e,
				...n === "workshop" ? { item: o } : {}
			});
		}
	}
	return [...i.values()].sort((e, t) => e.name.localeCompare(t.name, void 0, { sensitivity: "base" }));
}
async function yo(e) {
	let t = /* @__PURE__ */ new Map(), n = async (e, t) => {
		let r = await B(e, { withFileTypes: !0 }).catch(() => []), i = r.filter((e) => e.isFile() && e.name.toLowerCase() === "submodule.xml").map((t) => W.join(e, t.name));
		if (i.length > 0 || t >= 4) return i;
		let a = await Promise.all(r.filter((e) => e.isDirectory()).map((r) => n(W.join(e, r.name), t + 1)));
		return [...i, ...a.flat()];
	};
	for (let r of e) for (let e of await B(r, { withFileTypes: !0 }).catch(() => [])) if (e.isDirectory() && /^\d{2,20}$/.test(e.name) && !/^0+$/.test(e.name)) for (let i of await n(W.join(r, e.name), 0)) {
		let n = xa(await ha(i).catch(() => ""))?.id;
		n && ![...t.keys()].some((e) => e.toLowerCase() === n.toLowerCase()) && t.set(n, e.name);
	}
	return t;
}
//#endregion
//#region shared/logReport.ts
var bo = "https://coodsz-mod-reports.coodsz.workers.dev/crash";
function xo(e) {
	try {
		let t = new URL(e.trim());
		return t.username || t.password ? !1 : t.protocol === "https:" || t.protocol === "http:" && ["127.0.0.1", "localhost"].includes(t.hostname);
	} catch {
		return !1;
	}
}
function So(e) {
	let t = e.trim();
	if (t === "" || xo(t)) return null;
	try {
		let e = new URL(t);
		if (e.username || e.password) return "credentials";
	} catch {}
	return "https";
}
function Co(e) {
	return xo(e) ? new URL(e.trim()).host : "";
}
function wo(e) {
	if (!xo(e)) return null;
	let t = new URL(e.trim());
	return !/\/crash\/?$/.test(t.pathname) || t.search || t.hash ? null : (t.pathname = t.pathname.replace(/\/crash\/?$/, "/report"), t.toString());
}
//#endregion
//#region electron/main/services/serverInfo.ts
async function To(e) {
	let t = await ha(W.join(e, "Native", "SubModule.xml")).catch(() => null);
	return (t === null ? null : xa(t)?.version) || null;
}
async function Eo(e) {
	let t = await z(W.join(e, "coop-pin.json"), "utf8").catch(() => null);
	if (t === null) return null;
	try {
		let e = JSON.parse(t.replace(/^\uFEFF/, ""));
		if (!x(e)) return null;
		let n = (e) => typeof e == "string" && e.trim() ? e.trim() : null, r = n(e.coopVersion);
		return r === null ? null : {
			version: r,
			id: n(e.coopId),
			name: n(e.coopName)
		};
	} catch {
		return null;
	}
}
function Do(e, t) {
	let n = `${e.replace(/^\uFEFF/, "")}\n\n--- ACCOMPANYING LICENSE.txt ---\n\n${t.replace(/^\uFEFF/, "")}`.replace(/\r\n?/g, "\n");
	return Ut("sha256").update(n, "utf8").digest("hex");
}
function Oo(e, t) {
	let n = /* @__PURE__ */ new Map();
	for (let t of e.replace(/^\uFEFF/, "").split(/\r\n|\r|\n/)) {
		let e = t.trim();
		if (!e || e.startsWith("#")) continue;
		let r = e.indexOf("=");
		if (r < 1) return !1;
		let i = e.slice(0, r).trim();
		if (i !== "eula" && i !== "eula-sha256" || n.has(i)) return !1;
		n.set(i, e.slice(r + 1).trim());
	}
	return n.get("eula") === "true" && n.get("eula-sha256") === t;
}
async function ko(e, t) {
	let n = (e) => z(e, "utf8").catch(() => null), [r, i, a] = await Promise.all([
		n(W.join(e, "eula.txt")),
		n(W.join(t, "EULA.md")),
		n(W.join(t, "LICENSE.txt"))
	]);
	return r !== null && i !== null && a !== null && Oo(r, Do(i, a));
}
function Ao(e) {
	return /[\\/]steamapps[\\/]workshop[\\/]content[\\/]/i.test(e);
}
//#endregion
//#region shared/theme.ts
var jo = [
	"coop",
	"vlandia",
	"sturgia",
	"battania",
	"aserai",
	"khuzait",
	"empire",
	"contrast"
], Mo = [
	"parchment",
	"vlandiancourt",
	"sturgiansnow",
	"aserainoon"
], No = [...jo, ...Mo], Po = {
	theme: "coop",
	colourBlindSafe: !1,
	followWindows: !1
}, Fo = {
	coop: "#070806",
	vlandia: "#0b0607",
	sturgia: "#080b0f",
	battania: "#060a07",
	aserai: "#0e0a06",
	khuzait: "#050b0b",
	empire: "#0a0610",
	contrast: "#000000",
	parchment: "#ece2cc",
	vlandiancourt: "#f1ece2",
	sturgiansnow: "#e6ecf1",
	aserainoon: "#f3e8d4"
};
function Io(e) {
	return typeof e == "string" && No.includes(e);
}
function Lo(e) {
	let t = typeof e == "object" && e && !Array.isArray(e) ? e : {};
	return {
		theme: Io(t.theme) ? t.theme : Po.theme,
		colourBlindSafe: typeof t.colourBlindSafe == "boolean" ? t.colourBlindSafe : Po.colourBlindSafe,
		followWindows: typeof t.followWindows == "boolean" ? t.followWindows : Po.followWindows
	};
}
function Ro(e, t) {
	return e.followWindows ? t ? "parchment" : "coop" : e.theme;
}
//#endregion
//#region electron/main/services/launcherSettingsFile.ts
var zo = {
	launchAtStartup: !1,
	minimizeToTray: !0,
	closeToTray: !1,
	rememberWindowSize: !0,
	launchBehavior: "dashboard",
	openRouterPort: !0,
	reportsUrl: bo,
	streamerMode: !1,
	appearance: Po
}, Bo = ui();
function Vo(e, t, n) {
	return typeof e[t] == "boolean" ? e[t] : n;
}
function Ho(e) {
	return typeof e == "string" ? e.trim() : bo;
}
function Uo(e) {
	if (!x(e)) return { ...zo };
	let t = e.launchBehavior === "last-page" ? "last-page" : "dashboard";
	return {
		launchAtStartup: Vo(e, "launchAtStartup", zo.launchAtStartup),
		minimizeToTray: Vo(e, "minimizeToTray", zo.minimizeToTray),
		closeToTray: Vo(e, "closeToTray", zo.closeToTray),
		rememberWindowSize: Vo(e, "rememberWindowSize", zo.rememberWindowSize),
		launchBehavior: t,
		openRouterPort: Vo(e, "openRouterPort", zo.openRouterPort),
		reportsUrl: Ho(e.reportsUrl),
		streamerMode: Vo(e, "streamerMode", zo.streamerMode),
		appearance: Lo(e.appearance)
	};
}
async function Wo(e) {
	try {
		let t = await z(e, "utf8").catch(async (t) => {
			if (x(t) && t.code === "ENOENT" && await Un(e)) return z(e, "utf8");
			throw t;
		});
		return Uo(JSON.parse(t));
	} catch (t) {
		if ((x(t) && typeof t.code == "string" ? t.code : "") !== "ENOENT") throw Error(G("errors.settingsRead", { file: e }), { cause: t });
		return { ...zo };
	}
}
function Go(e, t) {
	return Bo(async () => {
		let n = t(await Wo(e).catch(() => ({ ...zo })));
		return await R(W.dirname(e), { recursive: !0 }), await ar(e, `${JSON.stringify(n, null, 2)}\n`), n;
	});
}
//#endregion
//#region electron/main/services/settingsService.ts
var Ko = "launcher-settings.json", qo = "launcher-last-page.txt", Jo = "launcher-tray-notice.txt", Yo = /* @__PURE__ */ new Set([
	"dashboard",
	"saves",
	"cheats",
	"server-config",
	"mod-config",
	"mods",
	"players",
	"console",
	"logs",
	"map",
	"encyclopedia",
	"guides",
	"settings"
]);
function Xo() {
	return W.join(F.getPath("userData"), Ko);
}
async function Zo() {
	let e = Xo(), t = await Wo(e), n = await z(W.join(F.getPath("userData"), qo), "utf8").catch(() => "");
	return {
		settings: t,
		settingsPath: e,
		lastPage: Yo.has(n.trim()) ? n.trim() : null
	};
}
async function Qo(e) {
	if (typeof e != "string" || !Yo.has(e)) throw Error(G("errors.unknownPage"));
	await R(F.getPath("userData"), { recursive: !0 }), await Rt(W.join(F.getPath("userData"), qo), e, "utf8");
}
async function $o() {
	return z(W.join(F.getPath("userData"), Jo), "utf8").then(() => !0, () => !1);
}
async function es() {
	await R(F.getPath("userData"), { recursive: !0 }), await Rt(W.join(F.getPath("userData"), Jo), "shown", "utf8");
}
async function ts(e) {
	if (!x(e)) throw Error(G("errors.settingsPayload"));
	let t = await Go(Xo(), (t) => {
		let n = typeof e.reportsUrl == "string" && e.reportsUrl.trim() !== t.reportsUrl ? So(e.reportsUrl) : null;
		if (n) throw Error(G(n === "credentials" ? "hosting.reportsUrlCredentials" : "hosting.reportsUrlInvalid"));
		let r = Object.fromEntries(Object.entries(e).filter(([e, n]) => e in t && n !== void 0));
		return {
			...Uo({
				...t,
				...r
			}),
			appearance: t.appearance
		};
	});
	return F.isPackaged && F.setLoginItemSettings({ openAtLogin: t.launchAtStartup }), Zo();
}
async function ns(e) {
	if (!x(e)) throw Error(G("errors.settingsPayload"));
	let t = Lo(e);
	return await Go(Xo(), (e) => ({
		...e,
		appearance: t
	})), t;
}
async function rs(e) {
	if (typeof e != "boolean") throw Error(G("errors.settingsPayload"));
	return await Go(Xo(), (t) => ({
		...t,
		streamerMode: e
	})), e;
}
async function is() {
	return ts({
		...zo,
		streamerMode: void 0
	});
}
//#endregion
//#region electron/main/services/logReportService.ts
var as = 2e6, os = 6e4, ss = 65536, cs = W.join(W.dirname(zt(import.meta.url)), "logCleanWorker.js"), ls = null, us = 0;
async function ds() {
	let e = W.join(F.getPath("userData"), "report-install.txt"), t = (await z(e, "utf8").catch(() => "")).trim();
	if (/^[0-9a-f]{32}$/.test(t)) return t;
	let n = Wt(16).toString("hex");
	return await R(W.dirname(e), { recursive: !0 }), await Rt(e, n, "utf8"), n;
}
function fs() {
	let e = [Yt()];
	try {
		e.push(Qt().username);
	} catch {}
	return e;
}
async function ps(e) {
	let t = W.join(K(), "logs"), n = await B(t).catch(() => []), r = Pe(n, e).map((e) => ({
		name: e,
		file: W.join(t, e)
	})), i = r.find((e) => /^coop-server-/.test(e.name)), a = i ? await U(i.file).catch(() => null) : null;
	return {
		files: r,
		run: i && a ? dt(i.name, a.mtimeMs) : null
	};
}
async function ms(e) {
	let t = ++us, { settings: n } = await Zo(), r = await yr().catch(() => null), i = r?.exists ? [r.config.password] : [], a = await J().catch(() => null), [o, s] = a ? await Promise.all([so(a).catch(() => []), To(a).catch(() => null)]) : [[], null], c = it(o.find((e) => k(e.folder, "Coop"))), l = X.snapshot().state, u = X.lastExitCode(), d = typeof e == "string" && /^coop-server-\d{8}-\d{6}\.log$/.test(e) ? e : null, { files: f, run: p } = await ps(e === null ? null : d ?? void 0), m = f.find((e) => /^coop-server-/.test(e.name))?.name ?? null, h = d !== null && m === d, { logs: g, unreadable: _, notes: v } = await Ee(f, process.platform === "win32" ? _t() : null, as, p), y = [
		"Sent from the Bannerlord Coop dedicated server manager with Send your logs.",
		`Manager version: ${F.getVersion()}`,
		`Coop: ${c || "unknown"}`,
		`Bannerlord: ${s ?? "unknown"}`,
		...Me(d, m, u, l.running),
		..._.map((e) => `Could not read ${e}`),
		...v
	].join("\r\n"), b = await be(cs, {
		texts: [y, ...g.map((e) => e.text)],
		secrets: i,
		names: fs()
	});
	if (b === "timeout") throw Error(G("hosting.sendCleanTimeout"));
	if (b === "failed") throw Error(G("hosting.sendCleanFailed"));
	let [x, ...S] = b.texts, { entries: C, files: w } = We(x, g, S), T = tt({
		install: await ds(),
		reason: "logs",
		problem: null,
		toolVersion: F.getVersion(),
		coop: c,
		game: s ?? "",
		crashLine: b.crashLine,
		files: w
	}), E = n.reportsUrl.trim();
	return t === us && (ls = {
		id: t,
		url: E,
		summary: T,
		zip: Ie(C)
	}), {
		id: t,
		files: w,
		unreadable: _,
		toolVersion: T.toolVersion,
		coop: T.coop,
		game: T.game,
		exitCode: h ? "" : we(u),
		crashLine: T.crashLine,
		destination: Co(E),
		defaultDestination: E === bo,
		sample: S.map((e) => e.slice(-3e3)).join("\r\n...\r\n")
	};
}
async function hs(e, t) {
	if (!ls || ls.id !== e) return { status: "stale" };
	if (!xo(ls.url)) return { status: "off" };
	let n = typeof t == "string" && [
		"join",
		"desync",
		"lag",
		"other"
	].includes(t) ? t : null, r = {
		...ls.summary,
		problem: ls.summary.reason === "logs" ? n : null
	};
	try {
		let e = await fetch(ls.url, {
			method: "POST",
			body: ot(r, ls.zip),
			redirect: "error",
			signal: AbortSignal.timeout(os)
		}), t = Ae(e.status, await lt(e, ss));
		return t.status === "sent" && (ls = null), t;
	} catch {
		return { status: "failed" };
	}
}
//#endregion
//#region shared/mcmSettings.ts
var gs = ["Configs", "ModSettings"], _s = {
	fileBytes: 262144,
	entries: 500,
	totalBytes: 16777216,
	values: 512,
	ids: 256,
	textLength: 512,
	nameLength: 128
}, vs = "﻿";
function ys(e) {
	let t = e.startsWith(vs), n = t ? e.slice(1) : e, r = [], i = qe(n, r, {
		disallowComments: !0,
		allowTrailingComma: !1,
		allowEmptyContent: !1
	}), [a] = r;
	if (a) return { problem: {
		error: nt(a.error),
		..._e(n, a.offset)
	} };
	if (i?.type !== "object") return { problem: { notObject: !0 } };
	let o = [], s = /* @__PURE__ */ new Set();
	for (let e of i.children ?? []) {
		let [t, r] = e.children ?? [];
		if (!t || !r || typeof t.value != "string") continue;
		if (s.has(t.value)) return { problem: { twice: t.value } };
		s.add(t.value);
		let i = n.slice(r.offset, r.offset + r.length), a = r.type === "boolean" ? "bool" : r.type === "string" ? "text" : r.type === "number" ? /[.eE]/.test(i) ? "number" : "whole" : "other";
		o.push({
			name: t.value,
			kind: a,
			raw: i,
			text: r.type === "string" ? String(r.value) : i,
			offset: r.offset,
			length: r.length
		});
	}
	return {
		properties: o,
		bom: t
	};
}
function bs(e) {
	let t = e;
	for (; t.startsWith("{=");) {
		let e = t.indexOf("}");
		if (e < 0) break;
		t = t.slice(e + 1);
	}
	let n = [], r = "", i = [...t];
	return i.forEach((e, t) => {
		if (!/[\p{L}\p{Nd}]/u.test(e)) {
			r && n.push(r), r = "";
			return;
		}
		if (r && /\p{Lu}/u.test(e)) {
			let e = i[t - 1], a = /\p{Ll}/u.test(i[t + 1] ?? "");
			(/[\p{Ll}\p{Nd}]/u.test(e) || /\p{Lu}/u.test(e) && a) && (n.push(r), r = "");
		}
		r += e.toLowerCase();
	}), r && n.push(r), n;
}
var xs = /* @__PURE__ */ new Set([
	"hotkey",
	"hotkeys",
	"key",
	"keys",
	"keybind",
	"keybinds",
	"keybinding",
	"keybindings",
	"inputkey",
	"shortcut",
	"shortcuts",
	"ui",
	"gui",
	"hud",
	"interface",
	"sound",
	"sounds",
	"audio",
	"volume",
	"music",
	"camera",
	"cam",
	"zoom",
	"fov"
]), Ss = /* @__PURE__ */ new Set([
	"token",
	"tokens",
	"key",
	"keys",
	"apikey",
	"secret",
	"secrets",
	"password",
	"passwords",
	"passwd",
	"webhook",
	"webhooks",
	"url",
	"urls",
	"uri",
	"path",
	"paths",
	"folder",
	"folders",
	"file",
	"files",
	"filename",
	"dir",
	"dirs",
	"directory"
]);
function Cs(...e) {
	return e.some((e) => bs(e).some((e) => xs.has(e)));
}
function ws(e, ...t) {
	if (t.some((e) => bs(e).some((e) => Ss.has(e)))) return !0;
	let n = e.trim();
	return n.includes("://") || /[A-Za-z]:[\\/]/.test(n) || n.startsWith("/") || n.startsWith("\\");
}
function Ts(e) {
	return e.length > 0 && e.length <= _s.nameLength && !/[\t\r\n]/.test(e);
}
function Es(e) {
	return !Ts(e.name) || Cs(e.name) ? !1 : e.kind === "bool" ? !0 : e.kind === "whole" ? Number.isFinite(Number(e.raw)) : e.kind === "text" ? e.text.length <= _s.textLength && !ws(e.text, e.name) : e.kind === "number" && Number.isFinite(Number(e.raw));
}
function Ds(e, t, n = _s.values) {
	if (!Ts(e) || Cs(e)) return [];
	let r = [];
	for (let e of t) {
		if (r.length >= n) break;
		Es(e) && r.push(e);
	}
	return r;
}
var Os = [
	"ui",
	"graphics",
	"audio"
];
function ks(e, ...t) {
	let n = t.filter((e) => e.trim()), r = n.map((t) => Yi(e, t)).find((e) => e !== null) ?? n.map(Wi).filter(Boolean).map((t) => e.find((e) => Wi(e.name) === t)).find((e) => e !== void 0);
	return Os.includes(r?.category?.toLowerCase() ?? "");
}
function As(e) {
	let t = new Set(e.filter((e) => !e.looks).flatMap((e) => [e.id.toLowerCase(), e.folder.toLowerCase()]));
	return e.map((e) => ({
		...e,
		looks: e.looks && !t.has(e.id.toLowerCase()) && !t.has(e.folder.toLowerCase())
	}));
}
function js(e) {
	let t = [...e].filter((e) => e === " " || !/[\p{Cc}\p{Cf}\p{Cs}\p{Co}\p{Z}]/u.test(e)).join("");
	return t.length > 120 ? t.slice(0, 120) + "..." : t;
}
function Ms(e, t) {
	return js(e.toLowerCase() === t.toLowerCase() ? e : `${e} (${t})`);
}
var Ns = /^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)$/i;
function Ps(e) {
	return e.length > 0 && e.length <= 128 && e.trim() === e && !e.endsWith(".") && /^[A-Za-z0-9_\-. ]+$/.test(e) && !Ns.test(e.split(".")[0].trimEnd());
}
function Fs(e) {
	let t = Wi(e);
	return t.startsWith("bannerlord") && t.length > 10 ? t.slice(10) : t;
}
var Is = new Set([
	"Native",
	"SandBox",
	"SandBoxCore",
	"StoryMode",
	"CustomBattle",
	"BirthAndDeath",
	"Multiplayer",
	"NavalDLC"
].map(Fs));
function Ls(e) {
	return Is.has(Fs(e)) || Fs(e).startsWith("dedicatedserver");
}
var Rs = /^[+-]?\d{1,18}$/, zs = /^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$/;
function Bs(e, t) {
	if (e.kind === "bool") return typeof t == "boolean" ? String(t) : /^(true|false)$/i.test(t.trim()) ? t.trim().toLowerCase() : null;
	if (typeof t != "string") return null;
	if (e.kind === "whole") return Rs.test(t.trim()) ? BigInt(t.trim()).toString() : null;
	if (e.kind === "number") {
		let e = t.trim().replace(",", "."), n = Number(e);
		if (!zs.test(e) || !Number.isFinite(n)) return null;
		let r = String(n);
		return /[.eE]/.test(r) ? r : r + ".0";
	}
	return e.kind === "text" ? JSON.stringify(t) : null;
}
function Vs(e, t) {
	return e.kind === "whole" ? BigInt(e.raw) === BigInt(t) : e.kind === "number" ? Number(e.raw) === Number(t) : e.raw === t;
}
function Hs(e, t) {
	let n = ys(e);
	if ("problem" in n) return n;
	let r = new Map(n.properties.map((e) => [e.name, e])), i = [];
	for (let [e, n] of Object.entries(t)) {
		let t = r.get(e);
		if (!t) continue;
		if (t.kind === "text" && typeof n == "string") {
			if (n.length > _s.textLength) return { invalid: {
				name: e,
				needs: "textLong"
			} };
			if (ws(n, e)) return { invalid: {
				name: e,
				needs: "textPrivate"
			} };
		}
		let a = Bs(t, n);
		if (a === null) return { invalid: {
			name: e,
			needs: t.kind === "bool" ? "onOff" : t.kind === "whole" ? "whole" : t.kind === "number" ? "number" : t.kind === "text" ? "text" : "unknown"
		} };
		Vs(t, a) || i.push({
			offset: t.offset,
			length: t.length,
			raw: a
		});
	}
	let a = +!!n.bom, o = e;
	for (let e of i.sort((e, t) => t.offset - e.offset)) o = o.slice(0, a + e.offset) + e.raw + o.slice(a + e.offset + e.length);
	return { text: o };
}
function Us(e) {
	if (typeof e != "object" || !e) return null;
	let { path: t, changes: n } = e;
	if (typeof t != "string" || typeof n != "object" || !n || Array.isArray(n)) return null;
	let r = Object.entries(n);
	return r.length > _s.values || r.some(([, e]) => typeof e != "string" && typeof e != "boolean") ? null : {
		path: t,
		changes: Object.fromEntries(r)
	};
}
function Ws(e) {
	let t = e.split(/[\\/]/);
	return t.length < 2 || t.length > 4 || !t[t.length - 1].toLowerCase().endsWith(".json") ? null : t.every((e) => e.trim() !== "" && e !== "." && e !== ".." && !/[:\p{Cc}]/u.test(e)) ? t : null;
}
//#endregion
//#region shared/compatRecords.ts
var Gs = "https://raw.githubusercontent.com/PlueRyvius/ModderLords/main/src/ModderLords.Core/compat-db.json", Ks = [
	"Unknown",
	"Works",
	"NeedsRecipe",
	"Broken"
], qs = 2e6, Js = 5e3, Ys = 20, Xs = 40, Zs = 8e3, Qs = /^(?=.{1,64}$)[A-Za-z0-9][A-Za-z0-9._-]*(?: [A-Za-z0-9._-]+)*$/, $s = /[\p{Cc}\p{Cf}\p{Zl}\p{Zp}\p{Co}\p{Cn}]/u;
function ec(e, t) {
	let n = Object.keys(e).find((e) => e.toLowerCase() === t.toLowerCase());
	return n === void 0 || e[n] === null ? void 0 : e[n];
}
function tc(e, t) {
	if (typeof e != "string") return null;
	let n = e.trim();
	return n && n.length <= t && !$s.test(n) ? n : null;
}
function nc(e) {
	return typeof e == "number" ? Number.isInteger(e) && e >= 0 && e < Ks.length ? Ks[e] : "Unknown" : typeof e == "string" ? Ks.find((t) => t.toLowerCase() === e.trim().toLowerCase()) ?? "Unknown" : "Unknown";
}
function rc(e) {
	if (!e.trim() || e.length > qs) return null;
	let t;
	try {
		t = JSON.parse(e.replace(/^\s+/, ""));
	} catch {
		return null;
	}
	if (!t || typeof t != "object" || Array.isArray(t)) return null;
	let n = ec(t, "SchemaVersion");
	if (n !== void 0 && (typeof n != "number" || !Number.isInteger(n) || n > 1)) return null;
	let r = ec(t, "Records");
	if (!Array.isArray(r)) return null;
	let i = [];
	for (let e of r) {
		if (i.length >= Js) break;
		if (!e || typeof e != "object" || Array.isArray(e)) continue;
		let t = e, n = tc(ec(t, "Id"), 64);
		if (!n || !Qs.test(n) || i.some((e) => e.id.toLowerCase() === n.toLowerCase())) continue;
		let r = ec(t, "TestedVersions"), a = [];
		for (let e of Array.isArray(r) ? r : []) {
			let t = tc(e, Xs);
			t && a.length < Ys && !a.some((e) => e.toLowerCase() === t.toLowerCase()) && a.push(t);
		}
		i.push({
			id: n,
			verdict: nc(ec(t, "Verdict")),
			testedVersions: a,
			testedCoopVersion: tc(ec(t, "TestedCoopVersion"), Xs) ?? "",
			notes: tc(ec(t, "Notes"), Zs) ?? ""
		});
	}
	return i;
}
//#endregion
//#region electron/main/services/keptDownload.ts
function ic(e) {
	return e !== null && e.length > 0;
}
async function ac(e) {
	try {
		let t = await e.download(), n = e.parse(t);
		if (ic(n)) return await e.writeSaved(t).catch(() => void 0), {
			source: "online",
			items: n
		};
	} catch {}
	let t = e.parse(await e.readSaved().catch(() => ""));
	return ic(t) ? {
		source: "saved",
		items: t
	} : {
		source: "bundled",
		items: e.parse(await e.readBundled().catch(() => "")) ?? []
	};
}
//#endregion
//#region electron/main/services/compatListService.ts
var oc = 15e3, sc = 2097152;
async function cc(e) {
	for (let t of [
		W.join(process.resourcesPath, e),
		W.join(process.resourcesPath, "resources", e),
		W.join(F.getAppPath(), "resources", e)
	]) {
		let e = await z(t, "utf8").catch(() => "");
		if (e) return e;
	}
	return "";
}
async function lc(e) {
	let t = await fetch(e, {
		redirect: "error",
		signal: AbortSignal.timeout(oc)
	});
	if (!t.ok) throw Error(`HTTP ${t.status}`);
	return lt(t, sc);
}
function uc(e, t) {
	let n = W.join(F.getPath("userData"), e);
	return {
		download: () => lc(t),
		readSaved: () => z(n, "utf8"),
		writeSaved: async (e) => {
			await R(W.dirname(n), { recursive: !0 }), await ar(n, e);
		},
		readBundled: () => cc(e)
	};
}
var dc = null;
function fc() {
	return dc ??= (async () => {
		let [e, t] = await Promise.all([ac({
			...uc("compat-mods.json", Vi),
			parse: Ji
		}), ac({
			...uc("compat-records.json", Gs),
			parse: rc
		})]);
		return {
			source: e.source,
			entries: e.items,
			records: t.items
		};
	})(), dc;
}
//#endregion
//#region electron/main/services/mcmSettingsFile.ts
function pc(e) {
	return W.join(e, ...gs);
}
function mc(e) {
	return W.join(e, "Mount and Blade II Bannerlord", ...gs);
}
function hc(e) {
	return e.replace(/[\\/]+$/, "") + ".edited.json";
}
var gc = new TextDecoder("utf-8", {
	fatal: !0,
	ignoreBOM: !0
});
function _c(e, t) {
	return typeof e == "object" && !!e && e.code === t;
}
function vc(e) {
	return e.split("/").at(-1).slice(0, -5);
}
function yc(e, t) {
	let n = t.filter((e) => e.trim() && !Ls(e)).map(Fs).filter(Boolean), r = vc(e);
	return n.includes(Fs(e.split("/")[0])) || n.some((e) => Wi(r).startsWith(e) || Fs(r).startsWith(e));
}
function bc(e, t) {
	return W.join(e, "Global", ...t.split("/"));
}
async function xc(e) {
	let t = [], n = async (e, r) => {
		let i = await B(e, { withFileTypes: !0 }).catch((e) => {
			if (r.length > 0 || _c(e, "ENOENT")) return [];
			throw e;
		});
		for (let a of i) a.isSymbolicLink() || (a.isDirectory() && r.length < 3 ? await n(W.join(e, a.name), [...r, a.name]) : a.isFile() && r.length > 0 && a.name.toLowerCase().endsWith(".json") && t.push([...r, a.name].join("/")));
	}, r = W.join(e, "Global");
	return await L(r).then((e) => e.isSymbolicLink(), () => !1) ? [] : (await n(r, []), t.sort((e, t) => e.toLowerCase() < t.toLowerCase() ? -1 : +(e.toLowerCase() > t.toLowerCase())));
}
async function Sc(e) {
	let t = /* @__PURE__ */ new Map();
	for (let n of await xc(e)) t.has(vc(n)) || t.set(vc(n), n);
	return t;
}
function Cc(e, t) {
	let n = e.get(t);
	if (n) return n;
	let r = [...e].filter(([e]) => e.toLowerCase() === t.toLowerCase());
	return r.length === 1 ? r[0][1] : null;
}
var wc = 1048576;
async function Tc(e) {
	return (await U(e)).size > _s.fileBytes ? null : z(e);
}
async function Ec(e) {
	let t = hc(e);
	try {
		let e = await U(t).catch((e) => {
			if (_c(e, "ENOENT")) return null;
			throw e;
		});
		if (e === null) return /* @__PURE__ */ new Set();
		if (e.size > wc) throw Error("too big");
		let n = await z(t, "utf8"), r = JSON.parse(n.charCodeAt(0) === 65279 ? n.slice(1) : n);
		if (!Array.isArray(r) || r.some((e) => typeof e != "string" || e.length === 0)) throw Error("not a list");
		return new Set(r.map((e) => e.replace(/\\/g, "/").toLowerCase()));
	} catch {
		throw Error(G("modConfig.mcmListUnreadable", { file: t }));
	}
}
async function Dc(e, t, n = ar) {
	let r = hc(e);
	if (t.size === 0) {
		await Lt(r).catch((e) => {
			if (!_c(e, "ENOENT")) throw e;
		});
		return;
	}
	await R(W.dirname(r), { recursive: !0 }), await n(r, JSON.stringify([...t].sort(), null, 2) + "\n");
}
async function Oc(e, t, n, r = ar) {
	if (!await kc(e, t)) throw Error(G("modConfig.mcmSkipNotSettings", { file: js(W.relative(e, t)) }));
	await R(W.dirname(t), { recursive: !0 }), await r(t, n);
}
async function kc(e, t) {
	let n = W.resolve(e, "Global"), r = W.resolve(t);
	if (!r.toLowerCase().startsWith(n.toLowerCase() + W.sep)) return !1;
	let i = n;
	for (let e of ["", ...W.relative(n, r).split(W.sep)]) {
		i = e ? W.join(i, e) : i;
		let t = await L(i).catch((e) => {
			if (_c(e, "ENOENT")) return null;
			throw e;
		});
		if (t === null) return !0;
		if (t.isSymbolicLink()) return !1;
	}
	return !0;
}
async function Ac(e, t) {
	let n = Lc(t), r = n.join("/").toLowerCase(), i = (await xc(e)).find((e) => e.toLowerCase() === r);
	if (i === void 0) throw Error(G("modConfig.mcmGone", { file: js(n.join("/")) }));
	return i;
}
async function jc(e, t) {
	let n = async (e) => (await It(e).catch(() => W.resolve(e))).replace(/[\\/]+$/, "").toLowerCase(), [r, i] = [await n(e), await n(t)];
	return r === i || r.startsWith(i + W.sep);
}
function Mc(e, t) {
	return W.resolve(e).replace(/[\\/]+$/, "").toLowerCase() === W.resolve(t).replace(/[\\/]+$/, "").toLowerCase();
}
async function Nc(e, t, n) {
	if (Mc(e, t)) return 0;
	let r = await Sc(t).catch(() => /* @__PURE__ */ new Map());
	if (r.size === 0) return 0;
	let i = await Ec(e).catch(() => null), a = await Sc(e), o = new Set([...a.keys()].map((e) => e.toLowerCase())), s = 0;
	for (let [c, l] of r) if (yc(l, n)) try {
		let n = bc(t, l), r = a.get(c), u, d;
		if (r !== void 0) {
			if (i === null || i.has(r.toLowerCase())) continue;
			u = bc(e, r);
			let t = await Tc(n);
			if (t === null) continue;
			d = t;
			let a = await Tc(u);
			if (a !== null && d.equals(a)) continue;
		} else if (o.has(c.toLowerCase())) continue;
		else {
			u = bc(e, l);
			let t = await Tc(n);
			if (t === null) continue;
			d = t, o.add(c.toLowerCase());
		}
		await Oc(e, u, d), s++;
	} catch {}
	return s;
}
function Pc(e, t) {
	return e === null ? G("modConfig.mcmNotUtf8") : "twice" in e ? G("modConfig.mcmTwice", { name: js(e.twice) }) : "notObject" in e ? G("errors.jsonObject", { file: js(t) }) : G("errors.jsonParse", {
		file: js(t),
		...e
	});
}
async function Fc(e, t) {
	let n = await Tc(e);
	if (n === null) return { problem: G("modConfig.mcmTooBig") };
	let r;
	try {
		r = gc.decode(n);
	} catch {
		return { problem: G("modConfig.mcmBroken", { error: Pc(null, W.basename(e)) }) };
	}
	let i = ys(r);
	if ("problem" in i) return { problem: G("modConfig.mcmBroken", { error: Pc(i.problem, W.basename(e)) }) };
	let a = Ds(t, i.properties, _s.values + 1);
	return a.length > _s.values ? { problem: G("modConfig.mcmTooMany") } : {
		text: r,
		properties: i.properties,
		sent: a
	};
}
async function Ic(e, t, n) {
	let r = [];
	for (let i of await xc(e)) {
		if (!yc(i, n)) continue;
		let a = i.split("/"), o = vc(i), s = a[0], c = await Fc(bc(e, i), o).catch(() => null);
		c !== null && r.push({
			path: i,
			folder: s,
			id: o,
			label: Ms(s, o),
			looks: ks(t, o, s),
			values: "problem" in c ? [] : c.sent.map((e) => ({
				name: e.name,
				kind: e.kind,
				text: e.text
			})),
			hidden: "problem" in c ? 0 : c.properties.length - c.sent.length,
			problem: "problem" in c ? c.problem : null
		});
	}
	return As(r).sort((e, t) => e.label.localeCompare(t.label, "en", { sensitivity: "base" }));
}
function Lc(e) {
	let t = Ws(e);
	if (t === null) throw Error(G("errors.payloadObject", { label: "MCM" }));
	return t;
}
async function Rc(e, t, n, r = ar) {
	let i = await Ec(e), a = await Ac(e, t), o = bc(e, a), s = await Fc(o, vc(a));
	if ("problem" in s) throw Error(s.problem);
	let c = new Set(s.sent.map((e) => e.name)), l = Hs(s.text, Object.fromEntries(Object.entries(n).filter(([e]) => c.has(e))));
	if ("problem" in l) throw Error(G("modConfig.mcmBroken", { error: Pc(l.problem, W.basename(o)) }));
	if ("invalid" in l) {
		let { name: e, needs: t } = l.invalid;
		throw Error(G(t === "whole" ? "modConfig.mcmNeedsWhole" : t === "number" ? "modConfig.mcmNeedsNumber" : t === "textLong" ? "modConfig.mcmNeedsShorterText" : t === "textPrivate" ? "modConfig.mcmNeedsPlainText" : "modConfig.mcmNeedsValue", { name: js(e) }));
	}
	if (l.text === s.text) return !1;
	if (Buffer.byteLength(l.text, "utf8") > _s.fileBytes) throw Error(G("modConfig.mcmSaveTooBig"));
	let u = !i.has(a.toLowerCase());
	i.add(a.toLowerCase()), await Dc(e, i, r);
	try {
		await Oc(e, o, l.text, r);
	} catch (t) {
		throw u && (i.delete(a.toLowerCase()), await Dc(e, i, r).catch(() => void 0)), t;
	}
	return !0;
}
async function zc(e, t, n, r, i) {
	let a = await Ec(e), o = await Ac(e, n), s = bc(e, o), c = Cc(await Sc(t).catch(() => /* @__PURE__ */ new Map()), vc(o));
	if (c !== null) {
		let n = await Tc(bc(t, c));
		if (n === null) throw Error(G("modConfig.mcmTooBig"));
		await Oc(e, s, n);
	} else {
		if (!r) return "needsRemove";
		if (i) throw Error(G("modConfig.mcmStopFirst", { mod: Ms(o.split("/")[0], vc(o)) }));
		if (!await kc(e, s)) throw Error(G("modConfig.mcmGone", { file: js(o) }));
		await Lt(s).catch((e) => {
			if (!_c(e, "ENOENT")) throw e;
		});
	}
	return a.delete(o.toLowerCase()), await Dc(e, a), c === null ? "removed" : "restored";
}
async function Bc(e, t, n = /* @__PURE__ */ new Date()) {
	let r = await Sc(t).catch(() => /* @__PURE__ */ new Map());
	if (r.size === 0) throw Error(G("modConfig.mcmNoSinglePlayer"));
	let i = await xc(e), a = i.filter((e) => Cc(r, vc(e)) !== null), o = null;
	if (a.length > 0) {
		let t = (e) => String(e).padStart(2, "0");
		o = `${e.replace(/[\\/]+$/, "")}.backup-${n.getFullYear()}${t(n.getMonth() + 1)}${t(n.getDate())}-${t(n.getHours())}${t(n.getMinutes())}${t(n.getSeconds())}`;
		for (let t of i) {
			let n = await z(bc(e, t));
			await R(W.dirname(bc(o, t)), { recursive: !0 }), await Rt(bc(o, t), n, { flag: "wx" });
		}
	}
	let s = 0;
	for (let n of a) await zc(e, t, n, !1, !1) === "restored" && s++;
	return {
		restored: s,
		backup: o
	};
}
function Vc(e) {
	let t = -1;
	for (let n = e.length - 22; n >= Math.max(0, e.length - 22 - 65535); n--) if (e.readUInt32LE(n) === 101010256) {
		t = n;
		break;
	}
	if (t < 0) return null;
	let n = e.readUInt16LE(t + 10), r = e.readUInt32LE(t + 16);
	if (n === 65535 || r === 4294967295) return null;
	let i = [];
	for (let t = 0; t < n; t++) {
		if (r + 46 > e.length || e.readUInt32LE(r) !== 33639248) return null;
		let t = e.readUInt16LE(r + 8), n = e.readUInt16LE(r + 28);
		i.push({
			name: e.toString(t & 2048 ? "utf8" : "latin1", r + 46, r + 46 + n),
			flags: t,
			method: e.readUInt16LE(r + 10),
			compressedSize: e.readUInt32LE(r + 20),
			size: e.readUInt32LE(r + 24),
			localOffset: e.readUInt32LE(r + 42),
			external: e.readUInt32LE(r + 38)
		}), r += 46 + n + e.readUInt16LE(r + 30) + e.readUInt16LE(r + 32);
	}
	return i;
}
function Hc(e, t, n) {
	if (t.flags & 1 || t.localOffset + 30 > e.length || e.readUInt32LE(t.localOffset) !== 67324752) throw Error("unreadable");
	let r = t.localOffset + 30 + e.readUInt16LE(t.localOffset + 26) + e.readUInt16LE(t.localOffset + 28), i = e.subarray(r, r + t.compressedSize);
	if (i.length < t.compressedSize) throw Error("unreadable");
	if (t.method === 0) return i.subarray(0, n + 1);
	if (t.method !== 8) throw Error("unreadable");
	try {
		return rn(i, { maxOutputLength: n + 1 });
	} catch (e) {
		if (e instanceof RangeError) return Buffer.alloc(n + 1);
		throw e;
	}
}
var Uc = 67108864;
async function Wc(e, t, n, r) {
	let i = /* @__PURE__ */ new Map();
	for (let e of r) {
		let t = Fs(e);
		e.trim() && !Ls(e) && t && !i.has(t) && i.set(t, e.trim());
	}
	let a = W.resolve(t, "Global"), o = await Sc(t), s = /* @__PURE__ */ new Map();
	for (let e of await B(a, { withFileTypes: !0 }).catch(() => [])) e.isDirectory() && !s.has(Fs(e.name)) && s.set(Fs(e.name), e.name);
	let c = await Sc(n).catch(() => /* @__PURE__ */ new Map()), l = /* @__PURE__ */ new Set([...o.keys(), ...c.keys()]), u = await Ec(t), d = [], f = [], p = /* @__PURE__ */ new Map(), m = 0, h = 0, g = 0, _ = !1, v = !1, y = js(W.basename(e.replace(/[\\/]+$/, "")));
	if (await L(e).then((e) => e.isSymbolicLink(), () => !1)) return {
		added: 0,
		mods: [],
		skipped: [G("modConfig.mcmSkipNotSettings", { file: y })]
	};
	if (await jc(e, t) || await jc(t, e) || await jc(e, n) || await jc(n, e)) return {
		added: 0,
		mods: [],
		skipped: [G("modConfig.mcmSkipOwnFolder", { file: y })]
	};
	let b = (e, t) => [...t].some((t) => t !== e && t.toLowerCase() === e.toLowerCase()), x = async (e, t) => {
		let n = { skip: G("modConfig.mcmSkipNotSettings", { file: t }) };
		if (e.includes(":") || /^[\\/]/.test(e) || W.isAbsolute(e)) return n;
		let r = e.split(/[\\/]/).filter(Boolean);
		if (r.some((e) => e === "." || e === "..") || r.length < 3 || r.length > 6 || r.at(-3).toLowerCase() !== "global" || !r.at(-1).toLowerCase().endsWith(".json")) return n;
		let u = r.at(-2), d = r.at(-1).slice(0, -5);
		if (!Ps(u) || !Ps(d)) return n;
		let f = { skip: G("modConfig.mcmSkipTwin", { file: t }) };
		if (!o.has(d) && b(d, o.keys())) return f;
		let p, m = o.get(d);
		if (m !== void 0) p = m;
		else if (!l.has(d) && b(d, l)) return f;
		else {
			let e = Fs(u), n = i.get(e);
			if (n === void 0) return { skip: G("modConfig.mcmSkipNoMod", {
				file: t,
				mod: js(u)
			}) };
			let r = c.get(d), a = r !== void 0 && r.split("/").at(-2).toLowerCase() === u.toLowerCase() ? r.split("/").slice(0, -1).join("/") : null, o = [...i.keys()].filter((e) => Wi(d).startsWith(e) || Fs(d).startsWith(e)).sort((e, t) => t.length - e.length)[0];
			if (a !== null) p = `${a}/${d}.json`;
			else if (o === e) p = `${s.get(e) ?? (Ps(n) ? n : e)}/${d}.json`;
			else return { skip: G("modConfig.mcmSkipOtherMod", {
				file: t,
				mod: js(u)
			}) };
		}
		let h = W.resolve(a, ...p.split("/"));
		if (!h.toLowerCase().startsWith(a.toLowerCase() + W.sep)) return n;
		let g = (await B(W.dirname(h)).catch(() => [])).find((e) => e.toLowerCase() === W.basename(h).toLowerCase());
		return g !== void 0 && g !== W.basename(h) ? f : { relative: p };
	}, S = async (e, n) => {
		let r = js(e), i = await x(e, r);
		if ("skip" in i) {
			d.push(i.skip);
			return;
		}
		let a = vc(i.relative), o = p.get(a.toLowerCase());
		if (o !== void 0) {
			d.push(G(o === a ? "modConfig.mcmSkipSame" : "modConfig.mcmSkipTwin", { file: r }));
			return;
		}
		let s = !l.has(a);
		if (s && l.size + g >= _s.ids) {
			d.push(G("modConfig.mcmSkipFull", { file: r }));
			return;
		}
		let c;
		try {
			c = await n();
		} catch {
			d.push(G("modConfig.mcmSkipUnreadable", { file: r }));
			return;
		}
		if (c.length > _s.fileBytes) {
			d.push(G("modConfig.mcmSkipTooBig", { file: r }));
			return;
		}
		let b;
		try {
			b = ys(gc.decode(c));
		} catch {
			b = { problem: { notObject: !0 } };
		}
		if ("problem" in b) {
			d.push(G("modConfig.mcmSkipNotSettings", { file: r }));
			return;
		}
		if (Ds(a, b.properties, _s.values + 1).length > _s.values) {
			d.push(G("modConfig.mcmSkipTooBig", { file: r }));
			return;
		}
		if (h + c.length > _s.totalBytes) {
			d.push(G("modConfig.mcmSkipFull", { file: y })), _ = !0;
			return;
		}
		h += c.length;
		let S = !u.has(i.relative.toLowerCase());
		v = !0, u.add(i.relative.toLowerCase());
		try {
			await Dc(t, u);
		} catch (e) {
			throw S && u.delete(i.relative.toLowerCase()), e;
		}
		for (let e = 1;; e++) try {
			await Oc(t, bc(t, i.relative), c);
			break;
		} catch {
			if (e >= 3) {
				d.push(G("modConfig.mcmSkipUnreadable", { file: r })), S && u.delete(i.relative.toLowerCase());
				return;
			}
			await new Promise((e) => setTimeout(e, 150));
		}
		p.set(a.toLowerCase(), a), s && g++, f.push(Ms(i.relative.split("/")[0], a)), m++;
	};
	try {
		let t = await L(e).catch(() => null);
		if (t?.isFile() && e.toLowerCase().endsWith(".zip")) {
			let n = t.size <= Uc ? await z(e) : null, r = n === null ? null : Vc(n);
			if (n === null) d.push(G("modConfig.mcmSkipZipTooBig", { file: y }));
			else if (r === null) d.push(G("modConfig.mcmSkipUnreadable", { file: y }));
			else if (r.length > _s.entries) d.push(G("modConfig.mcmSkipFull", { file: y }));
			else for (let e of r) {
				if (_) break;
				if (!/[\\/]$/.test(e.name)) {
					if ((e.external >>> 16 & 61440) == 40960 || e.external & 1024) {
						d.push(G("modConfig.mcmSkipNotSettings", { file: js(e.name) }));
						continue;
					}
					await S(e.name, async () => Hc(n, e, _s.fileBytes));
				}
			}
		} else if (t?.isDirectory()) {
			let t = W.basename(e.replace(/[\\/]+$/, "")).toLowerCase() === "global", n = 0, r = [e];
			for (; r.length > 0 && !_;) {
				let i = r.pop(), a = await B(i, { withFileTypes: !0 }).catch(() => null);
				if (a === null) {
					d.push(G("modConfig.mcmSkipUnreadable", { file: js(W.relative(W.dirname(e), i)) }));
					continue;
				}
				for (let o of a) {
					if (_) break;
					let a = W.join(i, o.name), s = W.relative(e, a), c = t ? W.join("Global", s) : s;
					++n > _s.entries ? (d.push(G("modConfig.mcmSkipFull", { file: y })), _ = !0) : o.isSymbolicLink() ? d.push(G("modConfig.mcmSkipNotSettings", { file: js(c) })) : o.isDirectory() ? r.push(a) : o.isFile() && await S(c, async () => (await U(a)).size > _s.fileBytes ? Buffer.alloc(_s.fileBytes + 1) : z(a));
				}
			}
		} else d.push(G("modConfig.mcmSkipUnreadable", { file: y }));
	} finally {
		v && await Dc(t, u).catch(() => void 0);
	}
	return {
		added: m,
		mods: [...new Set(f)],
		skipped: d
	};
}
async function Gc(e) {
	return Ec(e).then(() => null, (e) => e instanceof Error ? e.message : String(e));
}
//#endregion
//#region shared/modConfigCatalog.ts
var Kc = [
	"VeryEasy",
	"Easy",
	"Realistic"
], qc = [
	"difficulty.veryEasy",
	"difficulty.easy",
	"difficulty.realistic"
];
function Jc(e, t) {
	return {
		key: e,
		section: "difficulty",
		kind: "Level",
		group: t,
		choices: Kc,
		choiceLabels: qc,
		label: `modConfig.${e}`,
		hint: `modConfig.${e}Text`
	};
}
function q(e, t, n, r, i = {}) {
	return {
		key: e,
		section: t,
		kind: n,
		group: r,
		label: `modConfig.${e}`,
		hint: `modConfig.${e}Text`,
		...i
	};
}
var Yc = {
	key: "wandererLimitScalesWithPlayers",
	value: !1
}, Xc = {
	key: "enableHeroExecutions",
	value: !0
}, Zc = [
	Jc("playerReceivedDamage", "difficulty"),
	Jc("playerTroopsReceivedDamage", "difficulty"),
	Jc("combatAIDifficulty", "difficulty"),
	Jc("recruitmentDifficulty", "difficulty"),
	Jc("playerMapMovementSpeed", "difficulty"),
	Jc("stealthAndDisguiseDifficulty", "difficulty"),
	Jc("persuasionSuccessChance", "difficulty"),
	Jc("clanMemberDeathChance", "lifeAndDeath"),
	Jc("battleDeath", "lifeAndDeath"),
	q("birthAndDeath", "difficulty", "Bool", "lifeAndDeath"),
	q("autoAllocateClanMemberPerks", "difficulty", "Bool", "lifeAndDeath", {
		label: "modConfig.autoPerks",
		hint: "modConfig.autoPerksText"
	}),
	q("enableHeroExecutions", "modOptions", "Bool", "lifeAndDeath"),
	q("enablePlayerClanMemberExecutions", "modOptions", "Bool", "lifeAndDeath", { needs: Xc }),
	q("enablePlayerExecutions", "modOptions", "Bool", "lifeAndDeath", { needs: Xc }),
	q("battleSize", "modOptions", "Int", "general", {
		min: 200,
		max: {
			coop: 1e3,
			limitless: 1e4
		}.coop,
		hardMax: !0,
		step: 50,
		slider: !0,
		hint: "modConfig.battleSizeRange"
	}),
	q("fastForwardEnabled", "modOptions", "Bool", "general"),
	q("autoPauseEnabled", "modOptions", "Bool", "general"),
	q("speedLimitWhilePlayersInBattle", "modOptions", "Bool", "general"),
	q("allowClientTimeControls", "modOptions", "Bool", "general", {
		label: "modConfig.clientTimeControls",
		hint: "modConfig.clientTimeControlsText",
		unsupportedNote: "modConfig.clientTimeControlsOld"
	}),
	q("clientsCanUseCheats", "modOptions", "Bool", "general"),
	q("playerWoundedBattleEntry", "modOptions", "Bool", "multiplayer"),
	q("showPlayerNameplates", "modOptions", "Bool", "multiplayer"),
	q("coopClansEnabled", "modOptions", "Bool", "multiplayer"),
	q("lordDefectionRetries", "modOptions", "Choice", "multiplayer", {
		choices: [
			"Vanilla",
			"NeverExpire",
			"AlwaysRetry"
		],
		choiceLabels: [
			"modConfig.choiceVanilla",
			"modConfig.choiceNeverExpire",
			"modConfig.choiceAlwaysRetry"
		]
	}),
	q("kingdomDecisionVoteTimeoutSeconds", "modOptions", "Int", "multiplayer", {
		min: 1,
		max: 3600
	}),
	q("goldFoodInfluenceChangeInSettlements", "modOptions", "Bool", "economy"),
	q("goldFoodInfluenceChangeForDisconnectedPlayers", "modOptions", "Bool", "economy"),
	q("goldFoodInfluenceChangeInBattles", "modOptions", "Choice", "economy", {
		choices: [
			"Disabled",
			"OneDayMax",
			"Enabled"
		],
		choiceLabels: [
			"common.disabled",
			"modConfig.choiceOneDayMax",
			"common.enabled"
		]
	}),
	q("wandererLimit", "modOptions", "Int", "other", {
		min: 0,
		max: 500,
		needs: Yc
	}),
	q("spawnRateWanderers", "modOptions", "Int", "other", {
		min: 0,
		max: 10
	}),
	q("playerKingdomClanTierRequired", "modOptions", "Int", "other", {
		min: 0,
		max: 6
	}),
	q("maximumLootersMultiplier", "modOptions", "Number", "other", {
		min: 0,
		max: 10,
		step: .1
	}),
	q("looterPartySizeMultiplier", "modOptions", "Number", "other", {
		min: 0,
		softMin: .1,
		max: 10,
		step: .1
	}),
	q("smithingStaminaRecoveryMultiplier", "modOptions", "Number", "other", {
		min: 0,
		softMin: .1,
		max: 5,
		step: .1
	}),
	q("playerBattleAiJoinWindowHours", "modOptions", "Int", "other", {
		min: 0,
		max: 168
	}),
	q("ensureUnaffiliatedWanderers", "modOptions", "Bool", "other"),
	q("wandererLimitScalesWithPlayers", "modOptions", "Bool", "other"),
	q("smithingStaminaRecoveryOutsideSettlements", "modOptions", "Bool", "other"),
	q("blockAiWarDeclarationsOnOfflinePlayers", "modOptions", "Bool", "other", { hidden: !0 }),
	q("postBattleAiAmnestySeconds", "modOptions", "Int", "other", {
		newer: !0,
		min: 0,
		max: 600
	}),
	q("clansAfterKingdomDestruction", "modOptions", "Choice", "other", {
		newer: !0,
		choices: ["Vanilla", "KeepClans"],
		choiceLabels: ["modConfig.choiceVanilla", "modConfig.choiceKeepClans"]
	}),
	q("preferredBattleHosts", "modOptions", "SteamIdList", "other", { newer: !0 }),
	q("voiceEnabled", "modOptions", "Bool", "voice"),
	q("mapFullVolumeDistance", "voice", "Number", "voice", {
		min: 0,
		max: 100,
		step: 1
	}),
	q("mapMaximumDistance", "voice", "Number", "voice", {
		min: 1,
		max: 100,
		step: 1
	}),
	q("sceneFullVolumeDistance", "voice", "Number", "voice", {
		min: 0,
		max: 200,
		step: 1
	}),
	q("sceneMaximumDistance", "voice", "Number", "voice", {
		min: 1,
		max: 200,
		step: 1
	}),
	q("warSails", "modOptions", "Bool", "warSails", { serverReads: !0 }),
	q("pvpBlockLeave", "modOptions", "Bool", "pvp"),
	q("pvpResponseTimerSeconds", "modOptions", "Int", "pvp", {
		min: 0,
		label: "modConfig.pvpTimer",
		hint: "modConfig.pvpTimerText"
	})
], Qc = [
	{
		id: "casual",
		level: "VeryEasy",
		heroExecutions: !1,
		woundedEntry: !0,
		colour: "#34d399"
	},
	{
		id: "standard",
		level: "Easy",
		heroExecutions: !1,
		woundedEntry: !0,
		colour: "#e2c27a"
	},
	{
		id: "hardcore",
		level: "Realistic",
		heroExecutions: !0,
		woundedEntry: !1,
		colour: "#f87171"
	}
];
function $c(e) {
	let t = Qc.find((t) => t.id === e);
	return {
		...Object.fromEntries(nl.map((e) => [e, t.level])),
		enableHeroExecutions: t.heroExecutions,
		enablePlayerClanMemberExecutions: !1,
		enablePlayerExecutions: !1,
		playerWoundedBattleEntry: t.woundedEntry
	};
}
function el(e) {
	return Qc.find((t) => Object.entries($c(t.id)).every(([t, n]) => e[t] === n))?.id ?? null;
}
function tl(e) {
	return Zc.find((t) => t.key === e);
}
var nl = Zc.filter((e) => e.kind === "Level").map((e) => e.key);
function rl(e, t) {
	switch (e.kind) {
		case "Level":
		case "Choice": {
			let n = e.choices ?? [];
			return typeof t == "number" ? Number.isInteger(t) ? n[t] : void 0 : typeof t == "string" ? /^\s*[-+]?\d+\s*$/.test(t) ? n[Number(t)] : n.find((e) => e.toLowerCase() === t.trim().toLowerCase()) : void 0;
		}
		case "Bool": {
			if (typeof t == "boolean") return t;
			if (typeof t == "number") return t !== 0;
			if (typeof t != "string") return;
			let e = t.trim().toLowerCase();
			return e === "true" || e !== "false" && void 0;
		}
		case "Int": {
			let e = typeof t == "string" && /^[\t\n\v\f\r ]*[+-]?\d+[\t\n\v\f\r ]*$/.test(t) ? Number(t.trim()) : t;
			return il(e) ? e : void 0;
		}
		case "Number": {
			let e = fn(t);
			return typeof e == "number" && Number.isFinite(e) ? e : void 0;
		}
		case "SteamIdList": return !Array.isArray(t) || !t.every((e) => e === null || typeof e == "string") ? void 0 : t.filter((e) => e !== null);
	}
}
var il = (e) => Number.isInteger(e) && e >= -2147483648 && e <= 2147483647;
function al(e, t) {
	switch (e.kind) {
		case "Level":
		case "Choice": return typeof t == "string" && (e.choices ?? []).includes(t);
		case "Bool": return typeof t == "boolean";
		case "Int": return il(t);
		case "Number": return typeof t == "number" && Number.isFinite(t);
		case "SteamIdList": return Array.isArray(t) && t.every((e) => typeof e == "string");
	}
}
//#endregion
//#region shared/modConfig.ts
var ol = [
	"difficulty",
	"modOptions",
	"voice"
];
function sl(e) {
	return e ? cl(e).values.warSails === !0 : !1;
}
function cl(e, t) {
	let n = {
		values: {},
		present: [],
		unreadable: [],
		unknown: []
	}, r = /* @__PURE__ */ new Set();
	for (let i of ol) {
		let a = mn(e, i);
		if (a === void 0) continue;
		r.add(a);
		let o = e[a];
		if (!x(o)) continue;
		let s = /* @__PURE__ */ new Set();
		for (let e of Zc.filter((e) => e.section === i)) {
			let r = mn(o, e.key);
			if (r === void 0) continue;
			s.add(r), n.present.push(e.key);
			let a = e.kind === "Int" && typeof o[r] == "number" ? t?.(i, e.key) : void 0, c = a !== void 0 && !/^-?\d+$/.test(a) ? void 0 : rl(e, o[r]);
			c === void 0 ? n.unreadable.push(e.key) : n.values[e.key] = c;
		}
		for (let e of Object.keys(o).filter((e) => !s.has(e))) n.unknown.push({
			section: a,
			key: e,
			value: o[e]
		});
	}
	for (let t of Object.keys(e).filter((e) => !r.has(e))) n.unknown.push({
		section: null,
		key: t,
		value: e[t]
	});
	return n;
}
function ll(e) {
	return e.allowClientTimeControls !== !1;
}
function ul(e) {
	let t = e.pvpResponseTimerSeconds;
	return {
		blockLeave: e.pvpBlockLeave === !0,
		timerSeconds: typeof t == "number" ? t : 0
	};
}
function dl(e, t) {
	let n = /* @__PURE__ */ new Map(), r = (e, t) => e[Object.keys(e).find((e) => e.toLowerCase() === t.toLowerCase()) ?? ""];
	try {
		let t = e.trim() ? JSON.parse(e.replace(/^\s+/, "")) : null, i = t && typeof t == "object" ? r(t, "players") : null;
		for (let e of Array.isArray(i) ? i : []) {
			if (!e || typeof e != "object") continue;
			let t = String(r(e, "controllerId") ?? "").trim(), i = String(r(e, "platformName") ?? "").trim();
			/^\d{17}$/.test(t) && i && n.set(t, {
				steamId: t,
				name: i,
				online: !1
			});
		}
	} catch {}
	for (let e of t) {
		let t = e.steamId?.trim() ?? "";
		/^\d{17}$/.test(t) && e.name.trim() && n.set(t, {
			steamId: t,
			name: e.name.trim(),
			online: !0
		});
	}
	return [...n.values()];
}
//#endregion
//#region shared/saveSettings.ts
var fl = Zc.filter((e) => e.key !== "warSails").map((e) => e.key), pl = new Set(fl);
function ml(e) {
	return Object.fromEntries(Object.entries(e).filter(([e, t]) => pl.has(e) && (t === null || al(tl(e), t))));
}
function hl(e) {
	if (!x(e) || !Array.isArray(e.saves)) return { saves: [] };
	let t = [];
	for (let n of e.saves) x(n) && typeof n.name == "string" && Dn(n.name) === null && x(n.values) && (t.some((e) => wn(e.name, n.name)) || t.push({
		name: n.name,
		values: ml(n.values)
	}));
	let n = e.lastApplied;
	return typeof n == "string" && Dn(n) === null ? {
		saves: t,
		lastApplied: n
	} : { saves: t };
}
function gl(e, t) {
	return t === void 0 ? { saves: e } : {
		saves: e,
		lastApplied: t
	};
}
function _l(e, t) {
	return t ? e.saves.find((e) => wn(e.name, t))?.values ?? null : null;
}
function vl(e, t) {
	return e.saves.filter((e) => !wn(e.name, t));
}
function yl(e, t, n) {
	return gl([...vl(e, t), {
		name: t,
		values: ml(n)
	}], e.lastApplied);
}
function bl(e, t) {
	return gl(vl(e, t), e.lastApplied !== void 0 && wn(e.lastApplied, t) ? void 0 : e.lastApplied);
}
function xl(e, t, n) {
	let r = _l(e, t), i = vl({ saves: vl(e, t) }, n), a = e.lastApplied === void 0 ? void 0 : wn(e.lastApplied, t) ? n : wn(e.lastApplied, n) ? void 0 : e.lastApplied;
	return gl(r ? [...i, {
		name: n,
		values: r
	}] : i, a);
}
function Sl(e, t, n) {
	let r = _l(e, t), i = vl(e, n), a = e.lastApplied !== void 0 && wn(e.lastApplied, n) ? void 0 : e.lastApplied;
	return gl(r ? [...i, {
		name: n,
		values: { ...r }
	}] : i, a);
}
function Cl(e, t, n) {
	let r = _l(e, t), i = Object.fromEntries(fl.map((e) => [e, null]));
	return r ? {
		...i,
		...ml(r)
	} : e.lastApplied === void 0 || wn(e.lastApplied, t) ? Dl(n) : i;
}
function wl(e, t, n) {
	return gl(yl(e, t, n).saves, t);
}
function Tl(e, t) {
	return e ?? (t ? ml(Dl(t)) : {});
}
function El(e, { set: t, reset: n }) {
	return ml({
		...e,
		...Object.fromEntries(n.map((e) => [e, null])),
		...t
	});
}
function Dl(e) {
	return Object.fromEntries(fl.filter((t) => !e.unreadable.includes(t)).map((t) => [t, e.present.includes(t) ? e.values[t] : null]));
}
function Ol({ set: e, reset: t }) {
	return {
		set: Object.fromEntries(Object.entries(e).filter(([e]) => !pl.has(e))),
		reset: t.filter((e) => !pl.has(e))
	};
}
function kl(e, t) {
	return JSON.stringify(e) === JSON.stringify(t);
}
function Al(e, t) {
	let n = {}, r = [];
	for (let [i, a] of Object.entries(ml(e))) a === null ? t.present.includes(i) && r.push(i) : (!t.present.includes(i) || !kl(t.values[i], a)) && (n[i] = a);
	return {
		set: n,
		reset: r
	};
}
function jl({ set: e, reset: t }) {
	return Object.keys(e).length + t.length;
}
function Ml(e, t) {
	if (!t) return e;
	let n = { ...e.values }, r = new Set(e.present);
	for (let [e, i] of Object.entries(t)) i === null ? (delete n[e], r.delete(e)) : (n[e] = i, r.add(e));
	return {
		...e,
		values: n,
		present: Zc.map((e) => e.key).filter((e) => r.has(e)),
		unreadable: e.unreadable.filter((e) => !Object.hasOwn(t, e))
	};
}
function Nl(e, t) {
	let n = t ? Ml({
		values: t.values,
		present: t.present,
		unreadable: [],
		unknown: []
	}, e).values : ml(e ?? {});
	return {
		kept: e !== null,
		preset: el(n),
		changes: e && t ? jl(Al(e, t)) : 0
	};
}
var Pl = new class {
	queue = Promise.resolve();
	file() {
		return W.join(F.getPath("userData"), "save-settings.json");
	}
	async read() {
		let e = await z(this.file(), "utf8").catch((e) => {
			if (e.code === "ENOENT") return "";
			throw e;
		});
		try {
			return hl(e ? JSON.parse(e) : null);
		} catch {
			return { saves: [] };
		}
	}
	change(e) {
		let t = this.queue.then(async () => {
			let t = await this.read(), n = e(t);
			JSON.stringify(n) !== JSON.stringify(t) && (await R(W.dirname(this.file()), { recursive: !0 }), await ar(this.file(), JSON.stringify(n, null, 2)));
		});
		return this.queue = t.catch(() => void 0), t;
	}
	async kept(e) {
		return await this.queue, _l(await this.read(), e);
	}
	async all() {
		return await this.queue, this.read();
	}
	started(e, t) {
		return this.change((n) => wl(n, e, t));
	}
	keep(e, t) {
		return this.change((n) => yl(n, e, t));
	}
	rename(e, t) {
		return this.change((n) => xl(n, e, t));
	}
	copy(e, t) {
		return this.change((n) => Sl(n, e, t));
	}
	forget(e) {
		return this.change((t) => bl(t, e));
	}
}();
//#endregion
//#region electron/main/services/modConfigSaveRequest.ts
function Fl(e) {
	let t = G("errors.modConfigLabel");
	if (!x(e) || !x(e.set) || !Array.isArray(e.reset)) throw Error(G("errors.payloadObject", { label: t }));
	let { set: n, reset: r } = e, i = [...Object.keys(n), ...r.map(String)].filter((e) => !tl(e));
	if (i.length > 0) throw Error(G("errors.unknownSettings", {
		label: t,
		fields: i.join(", ")
	}));
	let a = Object.keys(n).filter((e) => !al(tl(e), n[e]));
	if (a.length > 0) throw Error(G("errors.invalidTypes", {
		label: t,
		fields: a.join(", ")
	}));
	return {
		set: n,
		reset: r
	};
}
function Il(e, t, n) {
	let r = mn(e, "difficulty"), i = r === void 0 ? {} : e[r];
	return x(i) ? Zc.filter((e) => e.section === "difficulty" && n[e.key] !== void 0).filter((e) => mn(i, e.key) === void 0 && !Object.hasOwn(t, e.key)).map((e) => ({
		path: ["difficulty", e.key],
		value: n[e.key]
	})) : [];
}
function Ll(e, { set: t, reset: n }, r, i = {}) {
	let a = (e) => tl(e).section;
	for (let n of new Set(Object.keys(t).map(a))) {
		let t = mn(e, n);
		if (t !== void 0 && !x(e[t])) throw Error(G("modConfig.notObject", {
			section: n,
			file: r
		}));
	}
	let o = [...Object.entries(t).map(([e, t]) => ({
		path: [a(e), e],
		value: t
	})), ...n.filter((e) => !Object.hasOwn(t, e)).map((e) => ({
		path: [a(e), e],
		value: void 0
	}))];
	return o.length > 0 ? [...o, ...Il(e, t, i)] : o;
}
//#endregion
//#region shared/serverTools.ts
var Rl = "DedicatedServer.CoodszTools", zl = "coodsz-server-tools.json", Bl = "coodsz-server-tools.default.json", Vl = [
	"allowed",
	"notInFights",
	"hostOnly"
], Hl = {
	maxClans: "maxClansPerKingdom",
	countMercenaries: "countMercenaries",
	unstuck: "unstuck",
	pauseOnJoin: "pauseOnJoin",
	freezeOfflineXp: "freezeOfflineXp",
	alwaysProtect: "kingdomProtection"
}, Ul = {
	min: 0,
	max: 500
};
function Wl(e) {
	return Number.isFinite(e) ? Math.min(Ul.max, Math.max(Ul.min, Math.trunc(e))) : 0;
}
function Gl(e, t) {
	return typeof e == "boolean" ? e : typeof e == "string" && /^(true|false)$/i.test(e) ? e.toLowerCase() === "true" : t;
}
function Kl(e) {
	return typeof e == "number" ? Wl(e) : typeof e == "string" && /^-?\d+/.test(e) ? Wl(Number(/^-?\d+/.exec(e)[0])) : 0;
}
function ql(e) {
	let t = (t) => {
		let n = mn(e, Hl[t]);
		return n === void 0 ? void 0 : e[n];
	}, n = t("unstuck"), r = t("alwaysProtect");
	return {
		maxClans: Kl(t("maxClans")),
		countMercenaries: Gl(t("countMercenaries"), !1),
		unstuck: typeof n == "string" ? Vl.find((e) => e.toLowerCase() === n.toLowerCase()) ?? "allowed" : "allowed",
		pauseOnJoin: Gl(t("pauseOnJoin"), !0),
		freezeOfflineXp: Gl(t("freezeOfflineXp"), !0),
		alwaysProtect: typeof r == "string" && r.toLowerCase() === "always"
	};
}
function Jl(e) {
	let t = [];
	for (let n of Object.keys(Hl)) {
		let r = e[n];
		r !== void 0 && (n === "alwaysProtect" ? t.push({
			path: [Hl[n]],
			value: r === !0 ? "always" : void 0
		}) : n === "maxClans" ? t.push({
			path: [Hl[n]],
			value: Wl(Number(r))
		}) : n === "unstuck" ? t.push({
			path: [Hl[n]],
			value: Vl.includes(r) ? r : "allowed"
		}) : t.push({
			path: [Hl[n]],
			value: r === !0
		}));
	}
	return t;
}
function Yl(e) {
	if (!x(e)) return null;
	let t = {};
	for (let [n, r] of Object.entries(e)) if (n === "maxClans" && typeof r == "number" && Number.isFinite(r)) t.maxClans = Wl(r);
	else if (n === "unstuck" && Vl.includes(r)) t.unstuck = r;
	else if ((n === "countMercenaries" || n === "pauseOnJoin" || n === "freezeOfflineXp" || n === "alwaysProtect") && typeof r == "boolean") t[n] = r;
	else return null;
	return t;
}
//#endregion
//#region electron/main/services/serverToolsFile.ts
async function Xl(e, t) {
	let n = await Zl(e, Rl);
	return n === null ? null : {
		file: W.join(t, zl),
		defaults: W.join(n, Bl)
	};
}
async function Zl(e, t) {
	let n = W.join(e, t), r = await ha(W.join(n, "SubModule.xml")).catch(() => null), i = r === null ? null : Sa(r);
	if (r === null || i === null || i.length === 0 || xa(r)?.id.toLowerCase() !== t.toLowerCase()) return null;
	for (let e of i) if (!await U(W.join(n, "bin", "Win64_Shipping_Server", e)).then((e) => e.isFile(), () => !1)) return null;
	return n;
}
async function Ql(e) {
	return z(e, "utf8").catch(() => "{\r\n}\r\n");
}
async function $l(e, t) {
	let n = await qn(e);
	if (n?.root) return {
		settings: ql(n.root),
		problem: null
	};
	if (n?.problem) {
		let t = "notObject" in n.problem ? G("errors.jsonObject", { file: e }) : G("errors.jsonParse", {
			file: e,
			...n.problem
		});
		return {
			settings: ql({}),
			problem: t
		};
	}
	let r = await Ql(t);
	return {
		settings: ql(he(r.charCodeAt(0) === 65279 ? r.slice(1) : r).root ?? {}),
		problem: null
	};
}
var eu = 12, tu = 13, nu = 17;
function ru(e) {
	let t = RegExp(`"(${Object.values(Hl).join("|")})"`, "gi"), n = oe(e, !1), r = "", i = 0;
	for (let a = n.scan(); a !== nu; a = n.scan()) {
		if (a !== eu && a !== tu) continue;
		let o = n.getTokenOffset(), s = o + n.getTokenLength();
		r += e.slice(i, o) + e.slice(o, s).replace(t, "$1"), i = s;
	}
	return r + e.slice(i);
}
async function iu(e, t, n) {
	await qn(e) === null && (await R(W.dirname(e), { recursive: !0 }), await ar(e, await Ql(t)));
	let r = Jl(n);
	r.length > 0 && await er(e, r);
	let i = await z(e, "utf8"), a = ru(i);
	a !== i && await ar(e, a);
}
//#endregion
//#region electron/main/services/modConfigService.ts
var au = "mod-config.json", ou = "mod-config.default.json";
async function su() {
	return W.join(await fr(), au);
}
async function cu(e) {
	let t = await ha(W.join(e, "SubModule.xml")).catch(() => null);
	return (t === null ? null : xa(t)?.version) || null;
}
async function lu() {
	let e = await Bi().catch(() => null);
	if (!e) return {
		available: !1,
		path: null,
		reason: G("modConfig.noInstallation"),
		coopVersion: null
	};
	let t = W.join(W.dirname(e), "engine", "Modules", "Coop"), n = W.join(t, ou), r = await cu(t);
	try {
		let e = await Jn(n);
		if (!e) return {
			available: !1,
			path: n,
			reason: G("modConfig.templateMissing", { file: ou }),
			coopVersion: r
		};
		let { values: t, present: i, unknown: a } = cl(e);
		return {
			available: !0,
			path: n,
			values: t,
			keys: i,
			unknown: a,
			coopVersion: r
		};
	} catch (e) {
		return {
			available: !1,
			path: n,
			reason: e instanceof Error ? e.message : String(e),
			coopVersion: r
		};
	}
}
async function uu() {
	return sl(await Jn(await su()).catch(() => null));
}
function du(e) {
	return (t, n) => Yn(e, [t, n]);
}
async function fu() {
	let e = await su().then((e) => qn(e)).catch(() => void 0);
	return e === void 0 ? null : e === null ? {} : e.root ? cl(e.root, du(e.text)).values : null;
}
async function pu() {
	let e = await fu();
	return e && ll(e);
}
async function mu() {
	let e = await fu();
	return e && ul(e);
}
async function hu() {
	let e = await su(), t = W.dirname(e), n = await nr(e), r = await qn(e);
	return r ? {
		exists: !0,
		...r.root ? cl(r.root, du(r.text)) : {
			values: {},
			present: [],
			unreadable: [],
			unknown: []
		},
		problem: r.problem,
		raw: r.text,
		template: await lu(),
		configPath: e,
		dataDirectory: t,
		modifiedAt: n
	} : {
		exists: !1,
		configPath: e,
		dataDirectory: t
	};
}
async function gu() {
	let e = await hu();
	if (!e.exists) throw Error(G("common.configNotCreated", { file: au }));
	return e;
}
async function _u(e) {
	let t = Fl(e), n = await su(), r = await Jn(n);
	if (!r) throw Error(G("common.configNotCreated", { file: au }));
	let i = await lu(), a = Ll(r, t, au, i.available ? i.values : {});
	return a.length > 0 && await er(n, a), gu();
}
async function vu(e) {
	if (!x(e) || typeof e.text != "string" || typeof e.expectedModifiedAt != "string" && e.expectedModifiedAt !== null) throw Error(G("errors.payloadObject", { label: G("errors.modConfigLabel") }));
	return await tr(await su(), e.text, e.expectedModifiedAt), gu();
}
async function yu(e) {
	let t = await yr().catch(() => null), n = t?.exists ? t.config.saveName : "", r = typeof e == "string" && Dn(e) === null ? e.trim() : n;
	return !r || Dn(r) !== null ? null : {
		name: r,
		active: n !== "" && Tn(r, n, process.platform)
	};
}
async function bu() {
	let e = await hu();
	return e.exists && !e.problem ? e : null;
}
async function xu(e) {
	let t = await hu(), n = t.exists && !t.problem ? await yu(e) : null;
	if (!t.exists || !n) return t;
	let r = await Pl.kept(n.name);
	return {
		...Ml(t, r),
		forSave: {
			...n,
			kept: r !== null
		}
	};
}
async function Su(e, t) {
	let n = Fl(e), r = await yu(t);
	if (!r) return _u(n);
	let i = await bu(), a = El(Tl(await Pl.kept(r.name), i), n), o = Ol(n), s = r.active && i ? Al(a, i) : {
		set: {},
		reset: []
	}, c = {
		set: {
			...s.set,
			...o.set
		},
		reset: [...s.reset, ...o.reset]
	};
	return jl(c) > 0 && await _u(c), await Pl.keep(r.name, a), xu(r.name);
}
async function Cu(e) {
	let t = await vu(e), n = await yu();
	if (!n || t.problem) return t;
	await Pl.keep(n.name, Dl(t));
	let r = await xu(n.name);
	return r.exists ? r : t;
}
async function wu(e) {
	return typeof e != "string" || Dn(e) !== null ? null : Nl(await Pl.kept(e.trim()), await bu().catch(() => null));
}
async function Tu(e) {
	if (!e) return null;
	let t = await Pl.all(), n = await hu();
	if (!n.exists) return _l(t, e) ? "noFile" : null;
	if (n.problem) throw Error(G("saveSettings.brokenFile"));
	let r = Cl(t, e, n), i = Al(r, n);
	return jl(i) > 0 && await _u(i), await Pl.started(e, r), jl(i);
}
async function Eu() {
	return fr();
}
async function Du() {
	let e = await J().catch(() => null);
	return e ? Xl(e, K()) : null;
}
async function Ou() {
	let e = await Du();
	return e ? {
		available: !0,
		path: e.file,
		...await $l(e.file, e.defaults)
	} : { available: !1 };
}
async function ku(e) {
	let t = Yl(e);
	if (!t) throw Error(G("errors.payloadObject", { label: zl }));
	let n = await Du();
	if (!n) throw Error(G("modConfig.serverToolsLater"));
	return await iu(n.file, n.defaults, t), Ou();
}
async function Au() {
	let e = pc(K()), t = await Pu();
	await Nc(e, mc(F.getPath("documents")), t).catch(() => 0);
	let [n, r] = await Promise.all([fc().catch(() => null), J().catch(() => null)]);
	return {
		folder: e,
		syncModule: r !== null && await Zl(r, "DedicatedServer.CoodszSettingsHost") !== null,
		files: await Ic(e, n?.entries ?? [], t),
		listProblem: await Gc(e)
	};
}
async function ju(e) {
	let t = Us(e);
	if (!t) throw Error(G("errors.payloadObject", { label: "MCM" }));
	let n = await Rc(pc(K()), t.path, t.changes);
	return {
		snapshot: await Au(),
		saved: n
	};
}
async function Mu() {
	let e = await Bc(pc(K()), mc(F.getPath("documents")));
	return {
		snapshot: await Au(),
		...e
	};
}
async function Nu(e, t) {
	if (!x(e) || typeof e.path != "string" || typeof e.remove != "boolean") throw Error(G("errors.payloadObject", { label: "MCM" }));
	let n = await zc(pc(K()), mc(F.getPath("documents")), e.path, e.remove, t);
	return {
		snapshot: await Au(),
		outcome: n
	};
}
async function Pu() {
	let e = await J().catch(() => null);
	return [...e === null ? [] : (await B(e, { withFileTypes: !0 }).catch(() => [])).filter((e) => e.isDirectory()).map((e) => e.name), ...await wr().catch(() => null) ?? []];
}
async function Fu(e) {
	if (e !== "zip" && e !== "folder") throw Error(G("errors.payloadObject", { label: "MCM" }));
	let t = await wt.showOpenDialog(e === "zip" ? {
		title: G("modConfig.mcmImportZipTitle"),
		properties: ["openFile"],
		filters: [{
			name: "Zip",
			extensions: ["zip"]
		}]
	} : {
		title: G("modConfig.mcmImportFolderTitle"),
		properties: ["openDirectory"]
	});
	return t.canceled || t.filePaths.length !== 1 ? null : t.filePaths[0];
}
async function Iu(e) {
	return {
		...await Wc(e, pc(K()), mc(F.getPath("documents")), await Pu()),
		snapshot: await Au()
	};
}
async function Lu() {
	let e = await Ou().catch(() => null);
	return e?.available === !0 && e.problem === null && e.settings.pauseOnJoin;
}
//#endregion
//#region electron/main/services/modsService.ts
var Ru = 3e4, zu = 1048576;
async function Bu(e) {
	return U(e).then((e) => e.isDirectory(), () => !1);
}
async function J() {
	let e = W.dirname(await Bi());
	return await Bu(W.join(e, "engine", "bin", "Win64_Shipping_Server")) ? W.join(e, "engine", "Modules") : await Bu(W.join(e, "Modules")) ? W.join(e, "Modules") : W.resolve(e, "..", "..", "Modules");
}
function Vu(e) {
	return e instanceof Error ? e.message : String(e);
}
function Hu(e) {
	let { running: t, restarting: n, externalServer: r } = e();
	if (t || n || r) throw Error(G("mods.serverRunning"));
}
async function Uu() {
	let e = W.join(xr(), "server-config.json"), t = "", n = [], r = null;
	try {
		t = await J(), n = await so(t);
	} catch (e) {
		r = Vu(e);
	}
	let i = await Tr();
	return i === null ? {
		exists: !1,
		configPath: e,
		modulesDirectory: t
	} : {
		exists: !0,
		installed: n,
		enabled: i.enabled,
		...i.fullOrder ? { fullOrder: i.fullOrder } : {},
		warSails: await uu(),
		discoveryError: r,
		configPath: e,
		modulesDirectory: t
	};
}
async function Wu(e, t) {
	if (!Array.isArray(e) || !e.every((e) => typeof e == "string")) throw Error(G("errors.modList"));
	return Hu(t), await co(e, await J().catch(() => null), Er), Uu();
}
async function Gu(e) {
	let t = ye(e);
	return !t || !e.exists ? !1 : (await co(t, e.modulesDirectory, Er), !0);
}
async function Ku() {
	return process.platform === "win32" ? new Promise((e) => {
		Vt(W.join(process.env.SystemRoot ?? "C:\\Windows", "System32", "reg.exe"), [
			"query",
			"HKCU\\Software\\Valve\\Steam",
			"/v",
			"SteamPath"
		], {
			windowsHide: !0,
			timeout: 5e3
		}, (t, n) => e(t ? null : lo(n)));
	}) : null;
}
async function qu() {
	let e = await Bi().catch(() => ""), t = /^(.*)[\\/]steamapps[\\/]/i.exec(e)?.[1], n = await po([
		...[await Ku()].filter((e) => !!e),
		...t ? [t] : [],
		...process.platform === "win32" ? ["C:\\Program Files (x86)\\Steam"] : [W.join(Jt(), ".steam", "steam"), W.join(Jt(), ".local", "share", "Steam")]
	]), r = (await Promise.all(n.map(async (e) => {
		let t = W.join(e, "steamapps", "workshop", "content", "261550");
		return await Bu(t) ? t : null;
	}))).filter((e) => e !== null), i = await mo(n);
	return {
		workshop: r,
		game: i ? [i] : []
	};
}
async function Ju() {
	let e = await J().catch(() => null), t = e ? await so(e).catch(() => []) : [];
	return vo(await qu(), t, e);
}
async function Yu() {
	return (await Ju()).map((e) => ({
		id: e.id,
		name: e.name,
		version: e.version,
		source: e.source,
		onServer: e.onServer,
		overhaul: e.overhaul
	}));
}
var Xu = () => W.join(F.getPath("userData"), "mod-origins.json"), Zu = Promise.resolve();
async function Qu() {
	let e = await z(Xu(), "utf8").catch(() => "");
	try {
		return e ? JSON.parse(e) : null;
	} catch {
		return null;
	}
}
async function $u(e) {
	return await Zu, Wa(await Qu(), e);
}
function ed(e, t) {
	if (t.length === 0) return Promise.resolve();
	let n = Zu.then(async () => {
		let n = await Qu();
		for (let [r, i] of t) n = qa(n, e, r, i);
		await R(W.dirname(Xu()), { recursive: !0 }), await ar(Xu(), JSON.stringify(n, null, 2));
	});
	return Zu = n.catch(() => void 0), n.catch(() => void 0);
}
async function td(e, t) {
	if (!Array.isArray(e) || !e.every((e) => typeof e == "string")) throw Error(G("errors.modList"));
	Hu(t);
	let n = await J(), r = await Ju(), i = e.map((e) => ({
		id: e,
		mod: r.find((t) => k(t.id, e))
	}));
	Hu(t);
	let a = await ja(i.flatMap(({ mod: e }) => e && !e.onServer ? [e.folder] : []), n);
	for (let { id: e, mod: t } of i) t ? t.onServer && a.skipped.push({
		folder: e,
		reason: "installed",
		id: e
	}) : a.skipped.push({
		folder: e,
		reason: "noDescriptor",
		id: e
	});
	return await ed(n, a.added.map((e) => {
		let t = r.find((t) => k(t.id, e));
		return [e, t ? Ja(t) : null];
	})), a;
}
async function nd() {
	return Object.fromEntries(await yo((await qu()).workshop));
}
async function rd(e) {
	let t = e && typeof e == "object" ? ea(e) : null;
	if (!na(t)) throw Error(G("errors.urlNotAllowed"));
	await Ot.openExternal(t);
}
var id = /* @__PURE__ */ new Set(), ad = /* @__PURE__ */ new Set();
async function od(e) {
	if (!e.exists || e.discoveryError) return [];
	try {
		let t = e.fullOrder ? "" : oa(e.enabled, e.installed), n = await Qa(e.modulesDirectory, e.enabled, await qu(), t, id, await $u(e.modulesDirectory));
		return await ed(e.modulesDirectory, Object.entries(n.adopted)), eo($a(n, ad));
	} catch (e) {
		return [{
			build: (t) => t("launcherLine.modsRefreshFailed", { error: Vu(e).trim().replace(/\.+$/, "") }),
			warning: !0
		}];
	}
}
async function sd(e) {
	if (!e.exists || e.discoveryError) return [];
	let t = [
		...Qe,
		"DedicatedServer.Windows",
		"DedicatedServer.Linux",
		...de.map((e) => e.id),
		...e.warSails ? ["NavalDLC"] : [],
		...e.fullOrder ?? e.enabled
	];
	try {
		return io(await ro(e.modulesDirectory, t));
	} catch (e) {
		return [(t) => t("launcherLine.dllClashFailed", { error: Vu(e) })];
	}
}
async function cd(e, t) {
	if (typeof e != "string" || !e.trim()) throw Error(G("errors.requestInvalid", { request: "mod-delete" }));
	Hu(t);
	let n = await J(), r = Ce(await so(n), e);
	if (!r) throw Error(G("mods.deleteGone", { name: e }));
	if (!Ge(r.id)) throw Error(G("mods.deleteRefused", { name: r.name }));
	if ((await oo(n, r.id).catch((e) => {
		throw e instanceof ao ? Error(G("mods.deleteLinked", {
			name: r.name,
			folder: e.folder
		}), { cause: e }) : e;
	})).length === 0) throw Error(G("mods.deleteGone", { name: r.name }));
	await ed(n, [[r.id, null]]);
}
async function ld() {
	let { workshop: e, game: t } = await qu();
	return e[0] ?? t[0];
}
async function ud(e) {
	Hu(e);
	let t = await J(), n = await wt.showOpenDialog({
		title: G("mods.addTitle"),
		defaultPath: await ld(),
		properties: ["openDirectory", "multiSelections"]
	});
	if (n.canceled || n.filePaths.length === 0) return null;
	Hu(e);
	let r = n.filePaths.filter((e) => W.relative(t, e).startsWith("..") || W.isAbsolute(W.relative(t, e))), i = await ja(r, t);
	for (let e of n.filePaths.filter((e) => !r.includes(e))) i.skipped.push({
		folder: W.basename(e),
		reason: "installed"
	});
	return await ed(t, i.added.map((e) => [e, null])), i;
}
async function dd(e) {
	if (!Array.isArray(e) || !e.every((e) => typeof e == "string")) throw Error(G("errors.modList"));
	let t = await J(), n = await so(t).catch(() => []), r = await yo((await qu()).workshop), i = bt(e, n, t, r), o = await wt.showSaveDialog({
		title: G("mods.shareTitle"),
		defaultPath: W.join(F.getPath("desktop"), "coodsz-mod-list.json"),
		filters: [{
			name: G("mods.listFileType"),
			extensions: ["json"]
		}]
	});
	return o.canceled || !o.filePath ? !1 : (await Rt(o.filePath, a(i), "utf8"), !0);
}
async function fd() {
	let e = await wt.showOpenDialog({
		title: G("mods.importTitle"),
		defaultPath: F.getPath("desktop"),
		properties: ["openFile"],
		filters: [{
			name: G("mods.listFileType"),
			extensions: ["json"]
		}]
	});
	if (e.canceled || e.filePaths.length !== 1) return null;
	let t = e.filePaths[0];
	if ((await U(t)).size > zu) throw Error(G("mods.importNotList"));
	let n = p(await z(t, "utf8"));
	if (!n) throw Error(G("mods.importNotList"));
	return { entries: n };
}
async function pd() {
	await Ot.openExternal(Hi);
}
async function md(e) {
	let t = e;
	if (!t || typeof t.id != "string" || typeof t.name != "string" || typeof t.version != "string" || t.result !== void 0 && t.result !== "works" && t.result !== "broken") throw Error(G("errors.requestInvalid", { request: "mod-report" }));
	let n = await J().catch(() => null), [r, i] = n ? await Promise.all([so(n).catch(() => []), To(n).catch(() => null)]) : [[], null], a = it(r.find((e) => k(e.folder, "Coop"))), { settings: o } = await Zo(), s = wo(o.reportsUrl);
	if (!s) return await Ot.openExternal(Ui(t.id, t.name, t.version, a, i ?? "")), { status: "form" };
	if (!t.result) throw Error(G("errors.requestInvalid", { request: "mod-report" }));
	let c = await Tr().catch(() => null);
	if (c === null) throw Error(G("mods.reportNoList"));
	let l = Ke({
		install: await ds(),
		toolVersion: F.getVersion(),
		coop: a,
		game: i ?? "",
		id: t.id,
		name: t.name,
		version: t.version,
		result: t.result,
		mods: He(c.fullOrder ?? c.enabled, r)
	});
	if (!l) throw Error(G("errors.requestInvalid", { request: "mod-report" }));
	try {
		let e = await fetch(s, {
			method: "POST",
			headers: { "content-type": "application/json" },
			body: JSON.stringify(l),
			redirect: "error",
			signal: AbortSignal.timeout(Ru)
		});
		return e.status === 429 ? { status: "rateLimited" } : { status: e.ok ? "sent" : "refused" };
	} catch {
		return { status: "failed" };
	}
}
//#endregion
//#region shared/joinPause.ts
var hd = "Pause", gd = "Play_1x", _d = "Play_2x", vd = "coop.debug.get_time_mode", yd = "coop.debug.set_time_mode", bd = `${yd} ${hd}`, xd = 1e4;
function Sd(e) {
	return e.connection ? `${e.id}:${e.connection}` : String(e.id);
}
function Cd(e) {
	return te(e.state);
}
function wd(e) {
	let t = /\b(Pause|Play_1x|Play_2x)\b/i.exec(e ?? "");
	if (!t) return null;
	let n = t[1].toLowerCase();
	return n === "pause" ? hd : n === "play_2x" ? _d : gd;
}
function Td(e) {
	let t = /^\s*coop\.debug\.set_time_mode\s+(\S+)/i.exec(e ?? "");
	return t ? wd(t[1]) : null;
}
function Ed(e, t) {
	let n = wd(t.output);
	return t.succeeded && (n === null || n === Td(e));
}
var Dd = class {
	seenOnMap = /* @__PURE__ */ new Set();
	givenUp = /* @__PURE__ */ new Set();
	players = [];
	asking = !1;
	alreadyPaused = !1;
	since = 0;
	retryAt = 0;
	hostCommands = 0;
	hostCommandsAtAsk = 0;
	hostCommandsAtPause = 0;
	holding = !1;
	resumeMode = gd;
	hostChoice = null;
	waiting = [];
	gaveUp = !1;
	get resumeCommand() {
		return `${yd} ${this.resumeMode}`;
	}
	get hostCommandCount() {
		return this.hostCommands;
	}
	update(e, t, n) {
		return this.players = e, this.tick(t, n);
	}
	tick(e, t) {
		this.gaveUp = !1;
		let n = new Set(this.players.map(Sd));
		for (let e of [...this.seenOnMap]) n.has(e) || this.seenOnMap.delete(e);
		for (let e of [...this.givenUp]) n.has(e) || this.givenUp.delete(e);
		for (let e of this.players.filter(Cd)) this.seenOnMap.add(Sd(e));
		let r = [...n].filter((e) => !this.seenOnMap.has(e) && !this.givenUp.has(e));
		if (this.waiting = r, this.holding) {
			if (!t || r.length === 0) return this.release();
			if (e - this.since >= 18e4) {
				for (let e of r) this.givenUp.add(e);
				return this.gaveUp = !0, this.release();
			}
			return "none";
		}
		return r.length === 0 ? (this.alreadyPaused = !1, "none") : !t || this.asking || this.alreadyPaused || e < this.retryAt ? "none" : (this.asking = !0, this.hostCommandsAtAsk = this.hostCommands, "pause");
	}
	paused(e, t, n) {
		if (this.asking = !1, this.hostCommands !== this.hostCommandsAtAsk || !n || this.waiting.length === 0) return !1;
		let r = wd(e) ?? this.hostChoice ?? "Play_1x";
		return r === "Pause" ? (this.alreadyPaused = !0, !1) : (this.resumeMode = r, this.holding = !0, this.since = t, this.hostCommandsAtPause = this.hostCommands, !0);
	}
	pauseLanded() {
		return this.hostCommands === this.hostCommandsAtPause ? null : (this.holding = !1, this.hostChoice === null || this.hostChoice === "Pause" ? null : `${yd} ${this.hostChoice}`);
	}
	pauseFailed(e) {
		this.asking = !1, this.holding = !1, this.retryAt = e + xd;
	}
	pauseUnknown() {
		this.asking = !1;
	}
	hostSending(e) {
		Td(e) !== null && this.hostCommands++;
	}
	hostAccepted(e) {
		let t = Td(e);
		t !== null && (this.hostChoice = t, this.holding = !1, this.alreadyPaused = this.waiting.length > 0);
	}
	reset() {
		this.seenOnMap.clear(), this.givenUp.clear(), this.players = [], this.asking = !1, this.alreadyPaused = !1, this.holding = !1, this.retryAt = 0, this.since = 0, this.waiting = [], this.gaveUp = !1, this.resumeMode = gd, this.hostChoice = null, this.hostCommands = 0, this.hostCommandsAtAsk = 0, this.hostCommandsAtPause = 0;
	}
	release() {
		return this.holding = !1, "resume";
	}
};
//#endregion
//#region shared/moduleFault.ts
function Od(e) {
	return typeof e == "string" ? e.trim() : "";
}
function kd(e, t, n, r = N) {
	let { installed: i, enabled: a, warSails: o } = t;
	if (typeof e != "object" || !e || Array.isArray(e)) return null;
	let s = e, c = Od(s.module), l = c || Od(s.lastModuleAssembly), u = Od(s.assembly), d = Od(s.exception), f = /FileNotFound/.test(d) ? "fault.notFound" : /FileLoad|BadImageFormat/.test(d) ? "fault.notLoaded" : "fault.notFoundOrLoaded", p = u ? [r(f, { assembly: u })] : [];
	if (!l) return u ? `[launcher] ${[r("fault.stopped"), ...p].join(" ")}` : null;
	let m = Ce(i, l), h = m?.id ?? l, g = m?.name ?? l;
	if (!c) return `[launcher] ${[
		r("fault.stopped"),
		r("fault.lastMod", { name: g }),
		...p
	].join(" ")}`;
	let _ = [r(n ? "fault.whileLoading" : "fault.inMod", { name: g })];
	_.push(...T(a, i, o, r).filter((e) => k(e.modId, h)).map((e) => e.message)), _.push(...p);
	let v = a.map((e) => Ce(i, e)).filter((e) => e !== void 0 && !k(e.id, h) && e.requirements.some((e) => !e.optional && k(e.id, h)));
	return v.length > 0 && _.push(r("fault.dependents", { mods: v.map((e) => e.name).join(", ") })), `[launcher] ${_.join(" ")}`;
}
//#endregion
//#region shared/launcherLines.ts
var Ad = "[launcher] ";
function jd(e) {
	return {
		text: Ad + e(N),
		translated: Md((t) => Ad + e(t))
	};
}
function Md(e) {
	let t = {};
	for (let { code: n } of h) n !== "en" && (t[n] = e(C(n)));
	return t;
}
(/* @__PURE__ */ "launcherLine.autocomplete,launcherLine.freshSandbox,launcherLine.campaignLoad,launcherLine.readyWhen,launcherLine.exitedCode,launcherLine.scrollUp,launcherLine.notRunning,launcherLine.unreachable,launcherLine.forceKillEngine,launcherLine.stopping,launcherHint.accessViolation,launcherHint.checkDlls,launcherHint.smartAppControl,launcherHint.oneDrive,launcherHint.newSave,launcherHint.corruptSave,launcherHint.support,launcherHint.dotnet,launcherHint.checkException,launcherHint.generic,launcherHint.administrator,launcherHint.antivirus,launcherHint.trustedOnly,launcherHint.warSails,launcherHint.warSailsSwitch,launcherHint.warSailsOff,launcherHint.warSailsOn,launcherLine.unblocked,launcherLine.unblockFailed,launcherLine.startingEngine,launcherLine.startingDiagnostics,launcherLine.startingReady,launcherLine.startingHelp,launcherLine.fatalLaunch,launcherLine.tried,launcherLine.stoppingServer,launcherLine.stoppingServerCtrlC,launcherLine.engineExited,launcherLine.sessionLogAt,launcherLine.addTrace,launcherLine.coodszModuleSkipped".split(",")).map((e) => {
	let t = [], n = et[e].split(/(\{\w+\})/).map((e) => {
		let n = /^\{(\w+)\}$/.exec(e)?.[1];
		return n ? (t.push(n), "(.+?)") : e.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
	}).join("");
	return {
		key: e,
		names: t,
		pattern: RegExp(`^${n}$`)
	};
});
//#endregion
//#region electron/main/services/blankTemplate.ts
var Nd = "default_new_game.sav", Pd = "default_new_game_warsails.sav", Fd = [Nd, Pd];
function Id(e) {
	return e ? Pd : Nd;
}
function Ld(e) {
	return e ? G("saves.warSailsBlankUnavailable", { file: Pd }) : G("saves.blankUnavailable");
}
async function Rd(e) {
	try {
		return (await U(e)).isFile();
	} catch {
		return !1;
	}
}
async function zd(e, t) {
	for (let n of t) {
		let t = W.join(n, Id(e));
		if (await Rd(t)) return { path: t };
	}
	return { unavailableReason: Ld(e) };
}
async function Bd(e, t, n) {
	let r = await zd(e, t);
	if ("unavailableReason" in r) throw Error(r.unavailableReason);
	await jt(r.path, `${n}.partial`), await V(`${n}.partial`, n).catch(async (e) => {
		throw await H(`${n}.partial`, { force: !0 }), e;
	});
}
async function Vd(e, t, n) {
	let r = await zd(e, t);
	if ("unavailableReason" in r) return !1;
	try {
		let [e, t] = await Promise.all([U(r.path), U(n)]);
		if (e.size !== t.size) return !1;
		let [i, a] = await Promise.all([z(r.path), z(n)]);
		return i.equals(a);
	} catch {
		return !1;
	}
}
async function Hd(e, t, n) {
	return e === null || !await Rd(e) || await Vd(t, n, e);
}
//#endregion
//#region electron/main/services/saveHeaderFile.ts
async function Ud(e) {
	let t = await Pt(e, "r").catch(() => null);
	if (!t) return null;
	try {
		let e = /* @__PURE__ */ new Uint8Array(4), n = yn(e.subarray(0, (await t.read(e, 0, 4, 0)).bytesRead));
		if (n === null) return null;
		let r = new Uint8Array(n), { bytesRead: i } = await t.read(r, 0, n, 4);
		return i === n ? Sn(new TextDecoder().decode(r)) : null;
	} catch {
		return null;
	} finally {
		await t.close();
	}
}
async function Wd(e) {
	return (await Ud(e))?.modules ?? null;
}
//#endregion
//#region shared/rescueSave.ts
var Gd = "DedicatedServer.CoopSaveRescue", Kd = "COODSZ_SAVE_RESCUE", qd = "Rescue backups", Jd = 3e5, Yd = 7e4, Xd = 9e5, Zd = "[CoopSaveRescue] FIXED:", Qd = "[CoopSaveRescue] Report:", $d = /^\[CoopSaveRescue\] Ready in (\w+) mode/;
function ef(e) {
	let t = e.trimStart();
	return t.startsWith(Zd) && t.slice(23).trim() || null;
}
function tf(e) {
	return e.trimStart().startsWith(Qd);
}
function nf(e) {
	return $d.exec(e.trimStart())?.[1].toLowerCase() ?? null;
}
var rf = [
	"savename",
	"password",
	"mode",
	"devmoduleroot",
	"scene",
	"savepath"
], af = ["autosaveminutes", "port"], of = [
	"steam",
	"logfile",
	"tracetick",
	"tracepublish",
	"tracebandits",
	"skiplateai",
	"replayhero",
	"terrain"
];
function sf(e) {
	if (!/^-?\d+$/.test(e)) return !1;
	let t = Number(e);
	return t >= -2147483648 && t <= 2147483647;
}
function cf(e) {
	let t = [], n = e.charCodeAt(0) === 65279 ? e.slice(1) : e, r = qe(n, t, { allowTrailingComma: !0 });
	if (t.length > 0 || r?.type !== "object") return ["server-config.json"];
	let i = [];
	for (let e of r.children ?? []) {
		let [t, r] = e.children ?? [], a = typeof t?.value == "string" ? t.value : "", o = a.toLowerCase();
		if (!r) continue;
		let s = n.slice(r.offset, r.offset + r.length);
		(rf.includes(o) ? r.type === "string" || r.type === "null" : af.includes(o) ? r.type === "number" && sf(s) || r.type === "string" && sf(String(r.value)) : of.includes(o) ? r.type === "boolean" : o !== "modules" || r.type === "null" || r.type === "array" && (r.children ?? []).every((e) => e.type === "string" || e.type === "null")) || i.push(a);
	}
	return i;
}
function lf(e) {
	let t = /\[CoopSaveRescue\] Report: fixed (\d+) problem/.exec(e);
	return t ? Number(t[1]) : 0;
}
function uf(e, t) {
	let n = (e) => String(e).padStart(2, "0");
	return `${e}-${t.getFullYear()}${n(t.getMonth() + 1)}${n(t.getDate())}-${n(t.getHours())}${n(t.getMinutes())}${n(t.getSeconds())}`;
}
//#endregion
//#region electron/main/services/saveFiles.ts
var df = "Save Backups", ff = 10, pf = 30, mf = ".autosave-transaction";
async function hf(e) {
	return U(e).then((e) => e.isFile(), () => !1);
}
async function gf(e) {
	return U(e).then((e) => e.isDirectory(), () => !1);
}
async function _f(e) {
	return (await B(e, { withFileTypes: !0 }).catch((e) => {
		if (e.code === "ENOENT" || e.code === "ENOTDIR") return [];
		throw e;
	})).filter((e) => e.isFile()).map((e) => e.name);
}
async function vf(e, t) {
	return En((await _f(e.saves)).filter((e) => e.toLowerCase().endsWith(".sav")).map((e) => e.slice(0, -4)), t);
}
function yf(e, t) {
	return W.join(e.saves, `${t}${mf}`);
}
async function bf(e, t) {
	let n = await z(W.join(yf(e, t), "state"), "utf8").catch(() => null);
	return n === null ? null : n.split(":")[0].trim();
}
function xf(e, t) {
	let n = W.join(e.saves, t);
	return [
		`${n}.sav`,
		`${n}.json`,
		`${n}.backup1.sav`,
		`${n}.backup1.json`,
		`${n}.backup2.sav`,
		`${n}.backup2.json`
	];
}
async function Sf(e, t) {
	let n = (await B(e.backups, { withFileTypes: !0 }).catch(() => [])).filter((e) => e.isDirectory()).map((e) => e.name);
	return W.join(e.backups, En(n, t) ?? t);
}
async function Cf(e, t, n, r) {
	let i = await U(e).catch(() => null);
	if (!i?.isFile()) return null;
	let a = await Ud(e);
	return {
		id: t,
		kind: n,
		fileName: W.basename(e),
		createdAt: (r ?? i.mtime).toISOString(),
		sizeBytes: i.size,
		hasSessionData: await hf(`${e.slice(0, -4)}.json`),
		character: a?.character ?? null,
		day: a?.day ?? null
	};
}
async function wf(e) {
	return _f(e).catch((t) => (console.warn(`[saves] could not list ${e}: ${t instanceof Error ? t.message : String(t)}`), []));
}
async function Tf(e, t) {
	let n = [];
	for (let r of [1, 2]) n.push(await Cf(W.join(e.saves, `${t}.backup${r}.sav`), `coop/${r}`, "coop", null));
	let r = await Sf(e, t);
	for (let e of await wf(r)) {
		let t = kn(e);
		t && n.push(await Cf(W.join(r, e), `saved/${e}`, t.kind, t.createdAt));
	}
	let i = W.join(e.saves, qd);
	for (let e of await wf(i)) {
		let r = e.toLowerCase().endsWith(".sav") ? jn(e) : null;
		r && wn(r.save, t) && n.push(await Cf(W.join(i, e), `rescue/${e}`, r.beforeCut ? "rescue-cut" : "rescue", r.createdAt));
	}
	return n.filter((e) => e !== null).sort((e, t) => Date.parse(t.createdAt) - Date.parse(e.createdAt));
}
async function Ef(e, t, n) {
	return n.kind === "coop" ? W.join(e.saves, n.fileName) : n.kind === "rescue" || n.kind === "rescue-cut" ? W.join(e.saves, qd, n.fileName) : W.join(await Sf(e, t), n.fileName);
}
async function Df(e, t, n = !1) {
	let r = `${t}.${Gt().slice(0, 8)}.partial`;
	try {
		if (await jt(e, r), !n) {
			await V(r, t);
			return;
		}
		await Nt(r, t).catch(async (e) => {
			if (e.code === "EEXIST") throw e;
			await jt(r, t, At.COPYFILE_EXCL);
		}), await H(r, { force: !0 });
	} catch (e) {
		throw await H(r, { force: !0 }).catch(() => void 0), e;
	}
}
async function Of(e, t) {
	if (await Df(`${e}.sav`, `${t}.sav`, !0), await hf(`${e}.json`)) try {
		await Df(`${e}.json`, `${t}.json`, !0);
	} catch (e) {
		throw await H(`${t}.sav`, { force: !0 }).catch(() => void 0), e;
	}
}
async function kf(e, t, n, r, i) {
	let a = await Sf(e, t);
	await R(a, { recursive: !0 });
	let o = An(i, r), s = async (e) => await hf(W.join(a, e)) || await hf(W.join(a, `${e.slice(0, -4)}.json`));
	for (let e = 2; await s(o); e++) o = An(i, r, e);
	let c = W.join(a, o);
	await Df(`${n}.sav`, c), await hf(`${n}.json`) && await Df(`${n}.json`, `${c.slice(0, -4)}.json`).catch(async (e) => {
		throw await H(c, { force: !0 }).catch(() => void 0), e;
	});
	let l = await Cf(c, `saved/${o}`, r, kn(o)?.createdAt ?? i);
	if (!l) throw Error(G("saves.backupFailed", { name: t }));
	return l;
}
async function Af(e, t, n, r) {
	if (!await hf(W.join(e.saves, `${t}.sav`))) throw Error(G("saves.notFound", { name: t }));
	return kf(e, t, W.join(e.saves, t), n, r);
}
async function jf(e, t, n) {
	let r = yf(e, t);
	if (!await gf(r)) return;
	let i = W.join(r, "primary");
	await hf(`${i}.sav`) && await kf(e, t, i, "interrupted", n);
	let a = W.join(r, "backup1");
	await bf(e, t) === "committing" && await hf(`${a}.sav`) && await kf(e, t, a, "interrupted", n), await H(r, {
		recursive: !0,
		force: !0
	});
}
async function Mf(e, t, n, r) {
	let i = await hf(W.join(e.saves, `${t}.sav`)) ? await Af(e, t, n, r) : null;
	for (let r of [1, 2]) {
		let i = W.join(e.saves, `${t}.backup${r}`), a = await U(`${i}.sav`).catch(() => null);
		a?.isFile() && await kf(e, t, i, n, a.mtime);
	}
	return await jf(e, t, r), i;
}
async function Nf(e, t) {
	let [n, r] = await Promise.all([z(e).catch(() => null), z(t).catch(() => null)]);
	return n !== null && r !== null && n.equals(r);
}
async function Pf(e, t, n) {
	let r = W.join(await Sf(e, t), n.fileName), i = W.join(e.saves, t), a = await Df(r, `${i}.sav`).then(() => !0, () => Nf(r, `${i}.sav`)), o = `${r.slice(0, -4)}.json`, s = await hf(o) ? await Df(o, `${i}.json`).then(() => !0, () => Nf(o, `${i}.json`)) : await H(`${i}.json`, { force: !0 }).then(() => !0, () => !1);
	return a && s;
}
async function Ff(e, t, n) {
	if (await hf(W.join(e.saves, `${t}.sav`))) return;
	let r = W.join(e.saves, `${t}.json`);
	if (await hf(r)) {
		let i = await Sf(e, t);
		await R(i, { recursive: !0 });
		let a = An(n, "replaced"), o = async (e) => await hf(W.join(i, e)) || await hf(W.join(i, `${e.slice(0, -4)}.json`));
		for (let e = 2; await o(a); e++) a = An(n, "replaced", e);
		await Df(r, W.join(i, `${a.slice(0, -4)}.json`)), await H(r, { force: !0 });
	}
	for (let n of [1, 2]) {
		let r = W.join(e.saves, `${t}.backup${n}`), i = await U(`${r}.sav`).catch(() => null);
		i?.isFile() && (await kf(e, t, r, "replaced", i.mtime), await H(`${r}.sav`, { force: !0 }), await H(`${r}.json`, { force: !0 }));
	}
}
async function If(e, t, n, r, i) {
	let a = r instanceof Error ? r.message : String(r), o = i && await Pf(e, t, n).catch(() => !1);
	return Error(G(o ? "saves.replaceFailed" : "saves.replaceKept", {
		error: a,
		name: t
	}), { cause: r });
}
async function Lf(e, t, n) {
	let r = xf(e, t).map((t, r) => [t, xf(e, n)[r]]);
	r.push([yf(e, t), yf(e, n)]);
	let i = W.join(e.saves, qd);
	for (let e of await _f(i)) {
		let a = jn(e);
		a && wn(a.save, t) && r.push([W.join(i, e), W.join(i, `${n}${e.slice(a.save.length)}`)]);
	}
	let a = await Sf(e, t);
	if (!await gf(a)) return r;
	let o = await Sf(e, n);
	if (!await gf(o) || a === o) return r.push([a, W.join(e.backups, n)]), r;
	let s = await _f(o);
	for (let e of await _f(a)) s.includes(e) || r.push([W.join(a, e), W.join(o, e)]);
	return r;
}
var Rf = class {
	dirs;
	hosted;
	now;
	constructor(e, t, n = () => /* @__PURE__ */ new Date()) {
		this.dirs = e, this.hosted = t, this.now = n;
	}
	async assertFree(...e) {
		let t = await this.hosted();
		if (t && e.some((e) => wn(e, t))) throw Error(G("saves.hostedByServer", { name: t }));
	}
	async requireExisting(e) {
		let t = await vf(this.dirs, e);
		if (t === null) throw Error(G("saves.notFound", { name: e }));
		return t;
	}
	async prepareNew(e) {
		await jf(this.dirs, e, this.now()), await Ff(this.dirs, e, this.now());
	}
	async readyToCopy(e) {
		if (await bf(this.dirs, e) === null) return;
		let t = await this.hosted();
		throw Error(G(t && wn(t, e) ? "saves.transactionRunning" : "saves.transactionPending", { name: e }));
	}
	async backupNow(e, t = "manual") {
		let n = await this.requireExisting(e);
		await this.readyToCopy(n);
		let r = W.join(this.dirs.saves, `${n}.sav`), i = (await U(r)).mtimeMs, a = await Af(this.dirs, n, t, this.now()), o = await U(r).then((e) => e.mtimeMs, () => NaN);
		if (await bf(this.dirs, n) === null && o === i) return a;
		let s = W.join(await Sf(this.dirs, n), a.fileName);
		throw await H(s, { force: !0 }), await H(`${s.slice(0, -4)}.json`, { force: !0 }), Error(G("saves.backupChanged", { name: n }));
	}
	async autoBackup(e) {
		let t = await this.backupNow(e, "auto"), n = await Sf(this.dirs, e), r = this.now().getTime() - pf * 864e5, i = (await _f(n)).map((e) => ({
			file: e,
			parsed: kn(e)
		})).filter((e) => e.parsed?.kind === "auto").sort((e, t) => (t.parsed?.createdAt.getTime() ?? 0) - (e.parsed?.createdAt.getTime() ?? 0));
		for (let [e, { file: t, parsed: a }] of i.entries()) e < ff && (a?.createdAt.getTime() ?? 0) >= r || await H(W.join(n, t), { force: !0 }).then(() => !0, () => !1) && await H(W.join(n, `${t.slice(0, -4)}.json`), { force: !0 }).catch(() => void 0);
		return t;
	}
	async lastGood(e) {
		let t = await vf(this.dirs, e) ?? e, n = W.join(this.dirs.saves, `${t}.sav`), r = await U(n).then((e) => e.size, () => null);
		for (let e of await Tf(this.dirs, t)) if (r === null || e.sizeBytes !== r || !await Nf(await Ef(this.dirs, t, e), n)) return e;
		return null;
	}
	async checkRestorable(e, t) {
		let n = await vf(this.dirs, e) ?? e, r = (await Tf(this.dirs, n)).find((e) => e.id === t);
		if (!r) throw Error(G("saves.backupMissing", { name: n }));
		if (r.sizeBytes === 0 || await Ud(await Ef(this.dirs, n, r)) === null) throw Error(G("saves.backupUnreadable", { name: n }));
	}
	async restore(e, t) {
		let n = await vf(this.dirs, e) ?? e;
		await this.assertFree(n);
		let r = (await Tf(this.dirs, n)).find((e) => e.id === t);
		if (!r) throw Error(G("saves.backupMissing", { name: n }));
		let i = await Ef(this.dirs, n, r), a = `${i.slice(0, -4)}.json`, o = await hf(a), s = W.join(this.dirs.saves, n);
		await R(this.dirs.saves, { recursive: !0 });
		try {
			await jt(i, `${s}.sav.incoming`), o && await jt(a, `${s}.json.incoming`);
			let e = this.now(), t = await hf(`${s}.sav`) ? await Af(this.dirs, n, "replaced", e) : null;
			await Ff(this.dirs, n, e), await jf(this.dirs, n, e);
			try {
				o ? await V(`${s}.json.incoming`, `${s}.json`) : await H(`${s}.json`, { force: !0 }), await V(`${s}.sav.incoming`, `${s}.sav`);
			} catch (e) {
				throw t ? await If(this.dirs, n, t, e, !0) : (o && await H(`${s}.json`, { force: !0 }).catch(() => void 0), Error(G("saves.restoreFailed", {
					name: n,
					error: e instanceof Error ? e.message : String(e)
				}), { cause: e }));
			}
		} finally {
			await H(`${s}.sav.incoming`, { force: !0 }), await H(`${s}.json.incoming`, { force: !0 });
		}
		return r;
	}
	async clearTarget(e, t, n = null) {
		let r = await vf(this.dirs, e);
		if (r === null || r === n) return null;
		if (!t) throw Error(G("saves.exists", { name: r }));
		let i = await Mf(this.dirs, r, "replaced", this.now());
		try {
			for (let e of xf(this.dirs, r)) await H(e, { force: !0 });
		} catch (e) {
			throw i ? await If(this.dirs, r, i, e, !0) : e;
		}
		return i;
	}
	async placeAs(e, t, n) {
		let r = await vf(this.dirs, t);
		if (r !== null && !n) throw Error(G("saves.exists", { name: r }));
		let i = r ?? t, a = W.join(this.dirs.saves, i), o = `${e.slice(0, -4)}.json`, s = await hf(o);
		await R(this.dirs.saves, { recursive: !0 });
		try {
			await jt(e, `${a}.sav.incoming`), s && await jt(o, `${a}.json.incoming`);
			let t = null;
			try {
				t = await this.clearTarget(i, n), await jf(this.dirs, i, this.now()), await Ff(this.dirs, i, this.now()), await V(`${a}.sav.incoming`, `${a}.sav`), s && await V(`${a}.json.incoming`, `${a}.json`);
			} catch (e) {
				throw t ? (await H(`${a}.json`, { force: !0 }), await If(this.dirs, i, t, e, !0)) : e;
			}
		} finally {
			await H(`${a}.sav.incoming`, { force: !0 }), await H(`${a}.json.incoming`, { force: !0 });
		}
	}
	async duplicate(e, t, n) {
		let r = await this.requireExisting(e);
		if (wn(r, t)) throw Error(G("saves.exists", { name: r }));
		await this.assertFree(t), await this.readyToCopy(r), await this.placeAs(W.join(this.dirs.saves, `${r}.sav`), t, n);
	}
	async importSave(e, t, n) {
		if (W.extname(e).toLowerCase() !== ".sav") throw Error(G("saves.onlySav"));
		if (!await hf(e)) throw Error(G("saves.importMissing"));
		if (Bf(this.dirs.saves, e)) throw Error(G("saves.importServerSave"));
		await this.assertFree(t), await this.placeAs(e, t, n);
	}
	async rename(e, t, n, r) {
		let i = await this.requireExisting(e);
		if (await this.assertFree(i, t), i === t) return i;
		let a = await this.clearTarget(t, n, i);
		wn(t, i) || (await jf(this.dirs, t, this.now()), await Ff(this.dirs, t, this.now()));
		let o = [];
		try {
			for (let [e, n] of await Lf(this.dirs, i, t)) await U(e).then(() => !0, () => !1) && (await V(e, n), o.push([e, n]));
			await r(i, t);
		} catch (e) {
			let n = !0;
			for (let [e, t] of o.reverse()) await V(t, e).catch(() => {
				n = !1;
			});
			throw a ? await If(this.dirs, t, a, e, n) : e;
		}
		return i;
	}
	async delete(e) {
		let t = await this.requireExisting(e);
		await this.assertFree(t), await Mf(this.dirs, t, "deleted", this.now());
		for (let e of xf(this.dirs, t)) await H(e, { force: !0 });
	}
	async exportTo(e, t, n) {
		let r = await this.requireExisting(e);
		if (Vf(t, this.dirs.saves)) throw Error(G("saves.exportSameFolder"));
		await this.readyToCopy(r);
		let i = W.join(this.dirs.saves, r), a = [`${r}.sav`, `${r}.json`].map((e) => W.join(t, e));
		return !n && (await Promise.all(a.map(hf))).some(Boolean) ? "exists" : (await Df(`${i}.sav`, a[0], !n), await hf(`${i}.json`) ? await Df(`${i}.json`, a[1], !n) : n && await H(a[1], { force: !0 }), "done");
	}
}, zf = class {
	runs = /* @__PURE__ */ new Map();
	backup;
	failed;
	done;
	constructor(e, t, n) {
		this.backup = e, this.failed = t, this.done = n;
	}
	saved(e) {
		let t = e.toLowerCase(), n = this.runs.get(t);
		if (n) return n.again = !0, n.finished;
		let r = {
			again: !1,
			finished: Promise.resolve()
		};
		return this.runs.set(t, r), r.finished = this.run(e, t, r), r.finished;
	}
	async run(e, t, n) {
		try {
			do {
				n.again = !1;
				try {
					await this.backup(e), this.done(e);
				} catch (t) {
					n.again || this.failed(e, t);
				}
			} while (n.again);
		} catch {} finally {
			this.runs.delete(t);
		}
	}
};
function Bf(e, t) {
	let n = W.relative(W.resolve(e), W.resolve(t));
	return n !== "" && !n.startsWith("..") && !W.isAbsolute(n);
}
function Vf(e, t) {
	let [n, r] = [W.resolve(e), W.resolve(t)];
	return process.platform === "win32" ? n.toLowerCase() === r.toLowerCase() : n === r;
}
//#endregion
//#region electron/main/services/savesService.ts
var Hf = "Game Saves";
function Uf() {
	return W.join(K(), Hf);
}
function Wf() {
	return {
		saves: Uf(),
		backups: W.join(K(), df)
	};
}
async function Gf(e) {
	await R(Uf(), { recursive: !0 }), await Bd(await uu(), $f(), qf(e));
}
function Kf(e) {
	return new Rf(Wf(), async () => Cn(e(), await Zf()));
}
function qf(e) {
	return W.join(Uf(), `${e}.sav`);
}
function Jf(e) {
	if (typeof e != "string") throw Error(G("errors.saveNameType"));
	let t = Dn(e, G);
	if (t) throw Error(t);
	return e.trim();
}
function Yf(e) {
	return /\.backup[12]\.sav$/i.test(e);
}
async function Xf(e) {
	return U(e).then((e) => e.isFile(), () => !1);
}
async function Zf() {
	let e = await yr().catch(() => null);
	return e?.exists ? e.config.saveName : "";
}
async function Qf(e, t) {
	let n = qf(e), r = await U(n), i = await Ud(n);
	return {
		id: e,
		name: e,
		fileName: W.basename(n),
		createdAt: r.birthtime.toISOString(),
		updatedAt: r.mtime.toISOString(),
		sizeBytes: r.size,
		hasSessionData: await Xf(W.join(Uf(), `${e}.json`)),
		modules: i?.modules ?? null,
		character: i?.character ?? null,
		level: i?.level ?? null,
		day: i?.day ?? null,
		unstarted: await Vd(t, $f(), n),
		backups: await Tf(Wf(), e)
	};
}
function $f() {
	let e = F.getAppPath(), t = W.dirname(F.getPath("exe"));
	return [
		Uf(),
		W.join(t, "server-data", Hf),
		W.join(t, "engine", "bin", "Win64_Shipping_Server"),
		W.join(e, "server-data", Hf),
		W.resolve(e, "..", "..", "docker"),
		W.resolve(e, "..", "..", "..", "docker"),
		W.resolve(e, "..", "..", ".stage-win", "server-data", Hf),
		W.resolve(e, "..", "..", ".stage-win", "engine", "bin", "Win64_Shipping_Server")
	];
}
async function ep() {
	return (await B(Uf(), { withFileTypes: !0 }).catch((e) => {
		if (x(e) && e.code === "ENOENT") return [];
		throw e;
	})).filter((e) => e.isFile() && e.name.toLowerCase().endsWith(".sav")).map((e) => e.name.slice(0, -4));
}
async function tp() {
	let e = Uf();
	await R(e, { recursive: !0 });
	let t = (await B(e, { withFileTypes: !0 })).filter((e) => e.isFile() && e.name.toLowerCase().endsWith(".sav")).filter((e) => !Fd.includes(e.name.toLowerCase())).filter((e) => !Yf(e.name)).map((e) => e.name.slice(0, -4)), n = await uu(), r = await Promise.all(t.map((e) => Qf(e, n)));
	r.sort((e, t) => Date.parse(t.updatedAt) - Date.parse(e.updatedAt));
	let i = await Zf(), a = i && !t.includes(i) && Dn(i) === null ? await Tf(Wf(), i) : [];
	return {
		saves: r,
		activeSaveName: i,
		savesDirectory: e,
		blankTemplateUnavailableReason: await np(),
		activeBackups: a
	};
}
async function np() {
	let e = await zd(await uu(), $f());
	return "unavailableReason" in e ? e.unavailableReason : null;
}
async function rp() {
	let e = await Zf(), t = e ? qf(e) : null, n = await Hd(t, await uu(), $f()), r = t !== null && !await U(t).then((e) => e.isFile(), () => !1);
	return {
		saveName: e,
		modules: t ? await Wd(t) : null,
		newWorld: n,
		...r ? { noFile: r } : {}
	};
}
async function ip(e) {
	return {
		snapshot: await tp(),
		selectedSaveName: e
	};
}
async function ap(e, t) {
	let n = await Zf();
	n && Tn(n, e, process.platform) && await Cr(t);
}
async function op(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "create-save" }));
	let n = Jf(e.name), r = Kf(t);
	await r.assertFree(n);
	let i = await vf(r.dirs, n);
	if (i !== null) throw Error(G("saves.exists", { name: i }));
	return await R(Uf(), { recursive: !0 }), await r.prepareNew(n), await Bd(await uu(), $f(), qf(n)), ip(n);
}
async function sp() {
	let e = W.join(F.getPath("documents"), "Mount and Blade II Bannerlord", "Game Saves"), t = await U(e).then((t) => t.isDirectory() ? e : void 0, () => void 0), n = await wt.showOpenDialog({
		title: G("saves.importTitle"),
		defaultPath: t,
		properties: ["openFile"],
		filters: [{
			name: G("saves.fileType"),
			extensions: ["sav"]
		}]
	});
	return n.canceled || n.filePaths.length !== 1 ? null : n.filePaths[0];
}
async function cp(e, t) {
	if (!x(e) || typeof e.sourcePath != "string") throw Error(G("errors.requestInvalid", { request: "import-save" }));
	let n = Jf(e.name);
	return await Kf(t).importSave(e.sourcePath, n, e.replace === !0), ip(n);
}
async function lp(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "export-save" }));
	let n = Kf(t), r = await n.requireExisting(Jf(e.name)), i = typeof e.folder == "string" ? e.folder : null;
	if (i === null) {
		let e = await wt.showOpenDialog({
			title: G("common.exportTitle", { name: r }),
			properties: ["openDirectory", "createDirectory"]
		});
		if (e.canceled || e.filePaths.length !== 1) return { status: "cancelled" };
		i = e.filePaths[0];
	}
	return await n.exportTo(r, i, e.replace === !0) === "done" ? { status: "done" } : {
		status: "exists",
		folder: i
	};
}
async function up(e, t, n, r) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "rename-save" }));
	let i = Jf(e.newName), a = await Kf(t).rename(Jf(e.currentName), i, e.replace === !0, async (e, t) => {
		await r(e, t);
		try {
			await ap(e, t);
		} catch (n) {
			throw await r(t, e).catch(() => void 0), n;
		}
	});
	return a !== i && await n(a, i), ip(i);
}
async function dp(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "duplicate-save" }));
	let n = Jf(e.newName);
	return await Kf(t).duplicate(Jf(e.sourceName), n, e.replace === !0), ip(n);
}
async function fp(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "delete-save" }));
	return await Kf(t).delete(Jf(e.name)), ip(null);
}
async function pp(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "backup-save" }));
	let n = Jf(e.name);
	return await Kf(t).backupNow(n), ip(n);
}
async function mp(e, t) {
	await Kf(t).autoBackup(Jf(e));
}
async function hp(e, t) {
	await Kf(t).backupNow(Jf(e), "fixes");
}
async function gp(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "last-good-save" }));
	return (await Kf(t).lastGood(Jf(e.name)))?.id ?? null;
}
async function _p(e, t, n) {
	if (!x(e) || typeof e.backupId != "string") throw Error(G("errors.requestInvalid", { request: "last-good-save" }));
	return await Kf(t).checkRestorable(Jf(e.name), e.backupId), await n(), vp(e, t);
}
async function vp(e, t) {
	if (!x(e) || typeof e.backupId != "string") throw Error(G("errors.requestInvalid", { request: "restore-backup" }));
	let n = Jf(e.name);
	return await Kf(t).restore(n, e.backupId), ip(await vf(Wf(), n) ?? n);
}
async function yp(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "active-save" }));
	let n = await Kf(t).requireExisting(Jf(e.name));
	return await Cr(n), ip(n);
}
function bp() {
	return Uf();
}
//#endregion
//#region electron/main/services/setupsService.ts
var xp = "setups.json", Y = ui();
async function Sp(e) {
	return U(e).then(() => !0, () => !1);
}
function Cp() {
	let e = W.join(F.getPath("userData"), xp);
	return {
		setupsPath: e,
		readSetups: () => z(e, "utf8").catch(async (t) => {
			try {
				if (!x(t) || t.code !== "ENOENT") throw t;
				return await Un(e) ? await z(e, "utf8") : null;
			} catch (t) {
				throw Error(G("errors.settingsRead", { file: e }), { cause: t });
			}
		}),
		writeSetups: async (t) => {
			await R(W.dirname(e), { recursive: !0 }), await ar(e, t);
		},
		backupSetups: async () => {
			let t = `${e}.bak`;
			for (let n = 1; await Sp(t); n++) t = `${e}.bak.${n}`;
			return await jt(e, t), t;
		},
		readConfig: () => Jn(_r()),
		editConfig: (e) => er(_r(), e),
		listSaves: ep
	};
}
function wp(e) {
	return bi(Cp(), Y, async () => zr(await e()), G);
}
async function Tp() {
	return Qr(await Cp().readSetups().catch(() => null));
}
async function Ep() {
	let e = await Cp().readSetups().catch(() => null);
	try {
		let t = Xr(JSON.parse(e ?? "null")).setups;
		return t ? $r(t) : null;
	} catch {
		return null;
	}
}
async function Dp() {
	return Zr(await Cp().readSetups());
}
async function Op() {
	let e = await Ep();
	return e ? {
		setup: e.name,
		enabled: e.restartOnCrash
	} : {
		setup: null,
		enabled: !1
	};
}
//#endregion
//#region electron/main/services/autoRestart.ts
var kp = 3e4;
function Ap(e, t, n) {
	return Math.max(n, e + t * 36e5 - kp);
}
var jp = class {
	hooks;
	timer = null;
	generation = 0;
	startedAt = null;
	warnedHours = null;
	constructor(e) {
		this.hooks = e;
	}
	async update(e) {
		let t = ++this.generation;
		if (this.clear(), this.startedAt = e, this.warnedHours = null, e === null) return;
		let n = await this.hooks.readSetting().catch(() => null);
		t === this.generation && n?.enabled && this.schedule(t, e, n.hours);
	}
	async settingChanged() {
		let { startedAt: e, warnedHours: t } = this;
		if (e === null || t === null) return this.update(e);
		let n = this.generation, r = await this.hooks.readSetting().catch(() => null);
		if (!(n !== this.generation || r === null || r.enabled && r.hours === t)) {
			if (!r.enabled) {
				let e = this.timer !== null;
				this.generation++, this.clear(), e && this.hooks.cancelledAfterWarning();
				return;
			}
			this.generation++, this.clear(), this.warnedHours = null, this.schedule(this.generation, e, r.hours);
		}
	}
	schedule(e, t, n) {
		let { clock: r } = this.hooks, i = Ap(t, n, r.now()) - r.now();
		this.timer = r.setTimeout(() => {
			e === this.generation && (this.warnedHours = n, this.hooks.warn(), this.timer = r.setTimeout(() => {
				this.timer = null, e === this.generation && this.hooks.restart().catch((e) => this.hooks.failed(e));
			}, kp));
		}, i);
	}
	clear() {
		this.timer !== null && this.hooks.clock.clearTimeout(this.timer), this.timer = null;
	}
}, Mp = class {
	hooks;
	history = [];
	loadRetryUsed = !1;
	timer = null;
	generation = 0;
	current = null;
	starting = !1;
	setup = null;
	constructor(e) {
		this.hooks = e;
	}
	generationNow() {
		return this.generation;
	}
	async onExit(e, t, n = null, r = !1, i = this.generation) {
		if (i !== this.generation || !De(e, t, r)) return;
		if (n?.mode === "load") {
			this.history = Te(this.history, Date.now()).history, this.hooks.line((e) => e("launcherLine.loadRetryFailed"), !0), this.set({
				kind: "gaveUp",
				crashes: this.history.length,
				loadRetry: !0
			});
			return;
		}
		let a = n !== null && n.loadedASave && !this.loadRetryUsed;
		a && (this.loadRetryUsed = !0);
		let o = i, s = await this.hooks.readSetting().catch(() => null);
		if (o !== this.generation || !(a || s?.enabled)) return;
		let { history: c, plan: l } = Te(this.history, Date.now());
		if (this.history = c, this.setup = s?.setup ?? null, l.kind === "giveUp") {
			this.hooks.line((e) => e("launcherLine.crashRestartGaveUp", { count: l.crashes }), !0), this.set({
				kind: "gaveUp",
				crashes: l.crashes
			});
			return;
		}
		let u = l.delayMilliseconds / 1e3;
		this.hooks.line((e) => a ? e("launcherLine.loadRetryIn", { seconds: u }) : e("launcherLine.crashRestartIn", {
			seconds: u,
			count: l.crashes
		}), !1), this.set({
			kind: "waiting",
			restartAt: new Date(Date.now() + l.delayMilliseconds).toISOString(),
			crashes: l.crashes,
			...a ? { loadRetry: a } : {}
		}), this.timer = setTimeout(() => void this.fire(o, a), l.delayMilliseconds);
	}
	async fire(e, t) {
		if (this.timer = null, e === this.generation) {
			this.set(null), this.starting = !0;
			try {
				await this.hooks.restart(() => this.stillWanted(e, t), () => e === this.generation, t);
			} catch (e) {
				let t = e instanceof Error ? e.message : String(e);
				this.hooks.line((e) => e("launcherLine.crashRestartFailed", { error: t }), !0);
			} finally {
				this.starting = !1;
			}
		}
	}
	async stillWanted(e, t) {
		if (e !== this.generation) return !1;
		let n = await this.hooks.readSetting().catch(() => null);
		return e !== this.generation || !(t || n?.enabled) ? !1 : this.setup !== null && n && n.setup !== this.setup ? (this.hooks.line((e) => e("launcherLine.crashRestartSetupChanged"), !1), !1) : !0;
	}
	cancel() {
		this.generation++, this.timer && clearTimeout(this.timer), this.timer = null;
		let e = this.current?.kind === "waiting";
		return e && this.set(null), e || this.starting;
	}
	async afterWrite(e) {
		return this.cancel() && this.hooks.line((e) => e("launcherLine.crashRestartSettingsChanged"), !1), e();
	}
	resetForRescue() {
		this.cancel() && this.hooks.line((e) => e("launcherLine.crashRestartRescue"), !1), this.reset();
	}
	reset() {
		this.cancel(), this.history = [], this.loadRetryUsed = !1, this.current && this.set(null);
	}
	setupSwitched(e) {
		(this.setup === null || this.setup !== e) && (this.setup = null, this.reset());
	}
	setupRenamed(e, t) {
		this.setup === e && (this.setup = t);
	}
	set(e) {
		this.current = e, this.hooks.publish(e);
	}
}, Np = 17, Pp = 256, Fp = 2147483647, Ip = "Bannerlord Coop server";
function Lp(e) {
	return Number.isInteger(e) && e >= 1 && e <= 65535;
}
function Rp(e, t) {
	let n = (e ?? "").trim();
	return !n || n === "*" || n.toLowerCase() === "any" || n.split(",").some((e) => {
		let n = e.trim(), r = /^(\d+)-(\d+)$/.exec(n);
		return r ? t >= Number(r[1]) && t <= Number(r[2]) : /^\d+$/.test(n) && Number(n) === t;
	});
}
var zp = /* @__PURE__ */ new Set([
	"wd",
	"au",
	"bu",
	"iu",
	"s-1-1-0",
	"s-1-5-11",
	"s-1-5-32-545",
	"s-1-5-4"
]);
function Bp(e, t) {
	if (!e?.trim()) return !0;
	let n = [...e.matchAll(/\(A;[^;]*;[^;]*;[^;]*;[^;]*;([^)]+)\)/g)].map((e) => e[1].trim().toLowerCase());
	return n.length === 0 || n.some((e) => zp.has(e)) ? !0 : !t || n.includes(t.toLowerCase());
}
function Vp(e, t, n) {
	if (!e?.trim() || !t?.trim()) return !1;
	let r = e.trim().replace(/%([^%]+)%/g, (e, t) => {
		let r = Object.keys(n).find((e) => e.toLowerCase() === t.toLowerCase());
		return r ? n[r] ?? e : e;
	});
	return W.win32.resolve(r).toLowerCase() === W.win32.resolve(t.trim()).toLowerCase();
}
function Hp(e, t, n, r = {}) {
	if (!e) return "unknown";
	let i = e.currentProfiles, a = e.rules.filter((t) => t.enabled && (t.protocol === Np || t.protocol === Pp) && !t.service?.trim() && Bp(t.localUsers, e.userSid)), o = (e) => (!e.application?.trim() || n.some((t) => Vp(e.application, t, r))) && Rp(e.localPorts, t);
	if (a.some((e) => !e.allow && (e.profiles & (i || Fp)) !== 0 && o(e))) return "blocked";
	let s = a.filter((e) => e.allow && Wp(e.remoteAddresses) && o(e)).reduce((e, t) => e | t.profiles, 0);
	return (i === 0 ? s !== 0 : (s & i) === i) ? "allowed" : "missing";
}
var Up = [
	"*",
	"any",
	"0.0.0.0-255.255.255.255",
	"0.0.0.0/0",
	"0.0.0.0/0.0.0.0"
];
function Wp(e) {
	let t = e.split(",").map((e) => e.trim().toLowerCase());
	return t.every((e) => e === "") || t.some((e) => Up.includes(e));
}
function Gp(e) {
	return typeof e == "string" ? e : null;
}
function Kp(e) {
	let t;
	try {
		t = JSON.parse(e.charCodeAt(0) === 65279 ? e.slice(1) : e);
	} catch {
		return null;
	}
	if (!t || typeof t != "object" || Array.isArray(t)) return null;
	let n = t, r = Array.isArray(n.rules) ? n.rules : n.rules && typeof n.rules == "object" ? [n.rules] : null;
	if (!r) return null;
	let i = [];
	for (let e of r) {
		if (!e || typeof e != "object") continue;
		let t = e;
		i.push({
			name: Gp(t.n) ?? "",
			allow: t.a === 1,
			enabled: t.e === !0,
			protocol: typeof t.p == "number" ? t.p : 0,
			localPorts: Gp(t.l) ?? "*",
			application: Gp(t.app),
			service: Gp(t.s),
			localUsers: Gp(t.u),
			profiles: typeof t.pr == "number" ? t.pr : Fp,
			remoteAddresses: Gp(t.ra) ?? "*"
		});
	}
	return {
		rules: i,
		currentProfiles: typeof n.cp == "number" ? n.cp : 0,
		userSid: Gp(n.sid),
		udpEndpoints: typeof n.udp == "number" ? n.udp : 0
	};
}
function qp(e) {
	if (!Lp(e)) throw Error(`Invalid port ${e}`);
	return [
		"$ErrorActionPreference = 'Stop'",
		"$policy = New-Object -ComObject HNetCfg.FwPolicy2",
		"$rules = foreach ($r in $policy.Rules) { if ($r.Direction -eq 1) {",
		"  $u = $null; try { $u = $r.LocalUserAuthorizedList } catch { }",
		"  [pscustomobject]@{ n = $r.Name; a = $r.Action; e = $r.Enabled; p = $r.Protocol; l = $r.LocalPorts; app = $r.ApplicationName; s = $r.ServiceName; u = $u; pr = $r.Profiles; ra = $r.RemoteAddresses } } }",
		"$sid = $null; try { $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value } catch { }",
		`$udp = @(Get-NetUDPEndpoint -LocalPort ${e} -ErrorAction SilentlyContinue).Count`,
		"[pscustomobject]@{ sid = $sid; udp = $udp; cp = $policy.CurrentProfileTypes; rules = @($rules) } | ConvertTo-Json -Depth 3 -Compress"
	].join("\n");
}
function Jp(e) {
	return !!e && /^[A-Za-z]:\\[\p{L}\p{N} _.\-()\\]+$/u.test(e) && !e.includes("\\\\");
}
function Yp(e) {
	return /^[A-Za-z]:\\Windows\\System32\\?$/i.test(e);
}
function Xp(e) {
	if (!Yp(e)) throw Error("System32 is not where Windows keeps it");
	return `${e.replace(/\\$/, "")}\\`;
}
function Zp(e) {
	let t = /* @__PURE__ */ new Set();
	for (let n of e) {
		let e = /^Bannerlord Coop server UDP (\d{1,5})$/.exec(n.name);
		e && Lp(Number(e[1])) && t.add(Number(e[1]));
	}
	return [...t];
}
function Qp(e, t = []) {
	let n = [.../* @__PURE__ */ new Set([e, ...t])].filter(Lp).slice(0, 20);
	return [
		Ip,
		`${Ip} program`,
		...n.map((e) => `${Ip} UDP ${e}`)
	];
}
function $p(e, t, n, r = []) {
	if (!Lp(e)) throw Error(`Invalid port ${e}`);
	let i = `${Xp(n)}netsh.exe`, a = Jp(t) ? ` program="${t}"` : "";
	return [...Qp(e, r).map((e) => `${i} advfirewall firewall delete rule name="${e}" dir=in >nul 2>&1`), `${i} advfirewall firewall add rule name="${Ip}" dir=in action=allow${a} protocol=UDP localport=${e} profile=any enable=yes`];
}
function em(e, t, n, r = []) {
	let i = `/c ${$p(e, t, n, r).join(" & ")}`.replace(/'/g, "''"), a = Xp(n);
	return [
		"try {",
		`  $p = Start-Process -FilePath '${a}cmd.exe' -WorkingDirectory '${a.slice(0, -1)}' -ArgumentList '${i}' -Verb RunAs -WindowStyle Hidden -Wait -PassThru -ErrorAction Stop`,
		"  exit $p.ExitCode",
		"} catch {",
		"  $e = $_.Exception",
		"  while ($e) { if ($e.NativeErrorCode -eq 1223) { exit 1223 }; $e = $e.InnerException }",
		"  exit 1",
		"}"
	].join("\n");
}
function tm(e, t = !1) {
	return t ? "waiting" : e === 0 ? "added" : e === 1223 ? "declined" : "failed";
}
function nm(e) {
	return Buffer.from(e, "utf16le").toString("base64");
}
//#endregion
//#region electron/main/services/portOwner.ts
var rm = W.join(process.env.SystemRoot ?? "C:\\Windows", "System32", "WindowsPowerShell", "v1.0", "powershell.exe"), im = 2e3;
function am(e, t) {
	let n = Promise.all(e.map((e) => e.closed ? Promise.resolve() : new Promise((t) => {
		e.once("close", t);
	}))), r, i = new Promise((e) => {
		r = setTimeout(e, t);
	});
	return Promise.race([n.then(() => void 0), i]).finally(() => clearTimeout(r));
}
function om(e, t, n, r) {
	e.once("exit", (i) => {
		let a = t();
		am([e.stdout, e.stderr], n).then(() => r(i, a));
	});
}
var sm = class extends Error {
	portInUse;
	constructor(e) {
		super(G("server.portInUse", { port: e.port })), this.portInUse = e;
	}
};
function cm(e, t = "") {
	let n = {
		ownerPid: null,
		ownerName: null
	};
	return process.platform !== "win32" || !Number.isInteger(e) ? Promise.resolve(n) : new Promise((r) => {
		let i = `$ids = @(Get-NetUDPEndpoint -LocalPort ${e} -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique); if ($ids.Count -eq 0) { exit 1 }; $owners = @($ids | ForEach-Object { $owner = Get-Process -Id $_ -ErrorAction SilentlyContinue; [pscustomobject]@{ pid = [int]$_; name = if ($null -eq $owner) { $null } else { [string]$owner.ProcessName }; path = if ($null -eq $owner) { $null } else { [string]$owner.Path } } }); ConvertTo-Json -Compress -InputObject $owners`;
		Vt(rm, [
			"-NoProfile",
			"-NonInteractive",
			"-EncodedCommand",
			nm(i)
		], {
			windowsHide: !0,
			timeout: 5e3
		}, (e, i) => {
			r(e || !i.trim() ? n : at(i, t));
		});
	});
}
function lm(e) {
	return /^[a-z]:[\\/]|^\\\\/i.test(e) ? W.win32 : W.posix;
}
function um(e, t) {
	let n = /^[a-z]:[\\/]|^\\\\/i.test(t), r = (e) => n ? e.replace(/\//g, "\\").toLowerCase() : e;
	return r(e) === r(t);
}
function dm(e, t, n, r = process.pid) {
	let i = lm(t);
	if (!t.trim() || !i.basename(t)) return [];
	let a = i.dirname(t);
	return e.flatMap((e) => e.pid !== r && typeof e.startedAt == "number" && e.startedAt >= n && xe(e.path, a) ? [{
		pid: e.pid,
		startedAt: e.startedAt,
		path: e.path
	}] : []);
}
function fm(e, t, n, r = process.pid) {
	let i = lm(t);
	if (!t.trim() || !i.basename(t)) return [];
	let a = i.dirname(t);
	if (e.some((e) => e.pid !== r && um(e.path, t))) return [];
	let o = new Map(e.map((e) => [e.pid, e])), s = n.filter((e) => {
		if (!e.host) return !1;
		let t = o.get(e.pid);
		return !t || um(t.path, e.path) && typeof t.startedAt == "number" && Math.abs(t.startedAt - e.startedAt) <= 5e3;
	}), c = (e) => {
		let t = e;
		for (let n = 0; n < 4 && t?.parentPid !== void 0; n++) {
			let n = t.parentPid;
			if (s.some((t) => t.pid === n && typeof e.startedAt == "number" && e.startedAt >= t.startedAt)) return !0;
			t = o.get(n);
		}
		return !1;
	};
	return e.filter((e) => e.pid !== r && xe(e.path, a) && (n.some((t) => !t.host && t.pid === e.pid && t.startedAt === e.startedAt && um(e.path, t.path)) || c(e)));
}
async function pm() {
	if (process.platform === "win32") return new Promise((e) => {
		Vt(rm, [
			"-NoProfile",
			"-NonInteractive",
			"-EncodedCommand",
			nm("ConvertTo-Json -Compress -InputObject @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath } | ForEach-Object { [pscustomobject]@{ pid = [int]$_.ProcessId; name = [string]$_.Name; path = [string]$_.ExecutablePath; ppid = [int]$_.ParentProcessId; started = if ($_.CreationDate) { ([DateTimeOffset]$_.CreationDate).ToUnixTimeMilliseconds() } else { $null } } })")
		], {
			windowsHide: !0,
			timeout: 1e4,
			maxBuffer: 16777216
		}, (t, n) => {
			e(t ? [] : mm(n));
		});
	});
	let e = [], t = Number(/^btime (\d+)$/m.exec(await z("/proc/stat", "utf8").catch(() => ""))?.[1] ?? NaN);
	for (let n of await B("/proc").catch(() => [])) {
		if (!/^\d+$/.test(n)) continue;
		let r = await Ft(`/proc/${n}/exe`).catch(() => null);
		if (!r) continue;
		let i = await z(`/proc/${n}/stat`, "utf8").catch(() => ""), a = i.slice(i.lastIndexOf(")") + 2).split(" "), o = Number(a[19]), s = Number(a[1]), c = Number.isFinite(t) && i && Number.isFinite(o) ? t * 1e3 + o * 10 : null;
		e.push({
			pid: Number(n),
			name: W.basename(r),
			path: r,
			startedAt: c,
			...i && Number.isInteger(s) ? { parentPid: s } : {}
		});
	}
	return e;
}
function mm(e) {
	try {
		let t = JSON.parse(e);
		return (Array.isArray(t) ? t : [t]).flatMap((e) => {
			let t = e;
			return typeof t?.pid == "number" && Number.isInteger(t.pid) && typeof t.name == "string" && typeof t.path == "string" && t.path ? [{
				pid: t.pid,
				name: t.name,
				path: t.path,
				startedAt: typeof t.started == "number" && Number.isFinite(t.started) ? t.started : null,
				...typeof t.ppid == "number" && Number.isInteger(t.ppid) ? { parentPid: t.ppid } : {}
			}] : [];
		});
	} catch {
		return [];
	}
}
var hm = {
	list: pm,
	kill: (e) => {
		try {
			return process.kill(e, "SIGKILL"), !0;
		} catch {
			return !1;
		}
	}
};
async function gm(e, t, n = hm) {
	return !e.trim() || t.length === 0 ? [] : fm(await n.list(), e, t).filter((e) => n.kill(e.pid));
}
function _m(e) {
	try {
		let t = JSON.parse(e);
		return Array.isArray(t) ? t.flatMap((e) => {
			let t = e;
			return typeof t?.pid == "number" && Number.isInteger(t.pid) && typeof t.startedAt == "number" && Number.isFinite(t.startedAt) && typeof t.path == "string" && t.path ? [{
				pid: t.pid,
				startedAt: t.startedAt,
				path: t.path,
				...t.host === !0 ? { host: !0 } : {}
			}] : [];
		}) : [];
	} catch {
		return [];
	}
}
var vm = class {
	noted = null;
	since = 0;
	run = 0;
	writing = Promise.resolve();
	store;
	deps;
	constructor(e, t = hm) {
		this.store = e, this.deps = t;
	}
	begin(e) {
		return this.since = e, this.reset();
	}
	clear() {
		return this.reset();
	}
	noteHost(e, t) {
		return e === void 0 ? Promise.resolve() : (this.noted = [...this.noted ?? [], {
			pid: e,
			startedAt: this.since,
			path: t,
			host: !0
		}], this.write());
	}
	async note(e) {
		let t = this.run, n = dm(await this.deps.list().catch(() => []), e, this.since);
		if (t !== this.run) return;
		let r = this.noted ?? [], i = n.filter((e) => !r.some((t) => t.pid === e.pid && t.startedAt === e.startedAt));
		i.length !== 0 && (this.noted = [...r, ...i], await this.write());
	}
	async owns(e, t) {
		return this.noted ??= _m(await this.store.read().catch(() => "[]")), this.noted.length !== 0 && fm(await this.deps.list().catch(() => []), e, this.noted).some((e) => e.pid === t);
	}
	async endLeftovers(e) {
		return this.noted ??= _m(await this.store.read().catch(() => "[]")), gm(e, this.noted, this.deps).catch(() => []);
	}
	reset() {
		return this.run++, this.noted = [], this.write();
	}
	write() {
		let e = JSON.stringify(this.noted ?? []);
		return this.writing = this.writing.then(() => this.store.write(e)).catch((e) => {
			console.warn(`[Server] could not keep this run's engine processes: ${e instanceof Error ? e.message : String(e)}`);
		}), this.writing;
	}
}, ym = "https://raw.githubusercontent.com/Coodsz/Coodsz-Coop-and-Friends/main/compat-list/crash-signatures.json", bm = 1;
function xm(e, t) {
	if (!e) return null;
	let n = new Map(t.map((e) => [e.id, e]));
	return {
		...e,
		signatures: e.signatures.map((e) => {
			let t = n.get(e.id);
			return t ? {
				...e,
				side: t.side,
				tools: t.tools,
				priority: t.priority,
				category: t.category
			} : e;
		})
	};
}
function Sm(e, t) {
	let n = (e) => Array.isArray(e) ? e.map(n) : typeof e == "object" && e ? Object.fromEntries(Object.keys(e).sort().map((t) => [t, n(e[t])])) : e;
	return JSON.stringify(n(e)) === JSON.stringify(n(t));
}
var Cm = (e, t, n) => {
	try {
		let r = new RegExp(e, t);
		return n.map((e) => {
			let t = r.exec(e);
			return t ? Object.fromEntries(Object.entries(t.groups ?? {}).filter((e) => typeof e[1] == "string")) : null;
		});
	} catch {
		return null;
	}
};
function wm(e) {
	return typeof e == "string";
}
var Tm = {
	signatures: 400,
	rulesPerSignature: 32,
	filesPerRule: 16,
	patternLength: 2e3
};
function Em(e) {
	let t = e.match;
	if (e.tools !== void 0 && !(Array.isArray(e.tools) && e.tools.every(wm)) || t.exitCodes !== void 0 && !(Array.isArray(t.exitCodes) && t.exitCodes.every(Number.isInteger))) return !1;
	let n = [
		t.all,
		t.any,
		t.none
	].flatMap((e) => Array.isArray(e) ? e : e === void 0 ? [] : [null]);
	return n.length > Tm.rulesPerSignature ? !1 : n.every((e) => typeof e == "object" && !!e && (e.files === void 0 || Array.isArray(e.files) && e.files.length <= Tm.filesPerRule && e.files.every((e) => wm(e) && e.length <= Tm.patternLength)) && [
		e.file,
		e.contains,
		e.regex,
		e.lastLine,
		e.module,
		e.ignore
	].every((e) => e === void 0 || wm(e) && e.length <= Tm.patternLength));
}
function Dm(e) {
	let t;
	try {
		t = JSON.parse(e.charCodeAt(0) === 65279 ? e.slice(1) : e);
	} catch {
		return null;
	}
	if (typeof t != "object" || !t) return null;
	let n = t;
	if (n.schema !== bm || !Array.isArray(n.signatures)) return null;
	let r = n.signatures.slice(0, Tm.signatures).filter((e) => typeof e == "object" && !!e && wm(e.id) && e.id.trim() !== "" && typeof e.match == "object" && e.match !== null && Em(e)).map((e) => ({
		...e,
		side: wm(e.side) ? e.side : "both",
		priority: typeof e.priority == "number" ? e.priority : 0,
		category: wm(e.category) ? e.category : "",
		title: wm(e.title) ? e.title : "",
		whatHappened: wm(e.whatHappened) ? e.whatHappened : "",
		whatToDo: wm(e.whatToDo) ? e.whatToDo : ""
	}));
	return {
		schema: bm,
		version: wm(n.version) ? n.version : "",
		signatures: r
	};
}
function Om(e, t) {
	let n = (e) => /^\d+(\.\d+)*$/.test(e.trim()) ? e.trim().split(".").map(Number) : null, [r, i] = [n(e), n(t)];
	if (!r || !i) return !!r - +!!i;
	for (let e = 0; e < Math.max(r.length, i.length); e++) {
		let t = (r[e] ?? 0) - (i[e] ?? 0);
		if (t !== 0) return t;
	}
	return 0;
}
function km(...e) {
	return e.reduce((e, t) => !t || t.signatures.length === 0 ? e : !e || Om(t.version, e.version) > 0 ? t : e, null);
}
function Am(e) {
	return e.startsWith("(?i)") ? {
		pattern: e.slice(4),
		flags: "i"
	} : {
		pattern: e,
		flags: ""
	};
}
var jm = 10, Mm = 3, Nm = /\{([A-Za-z][A-Za-z0-9_]*)\}/g;
function Pm(e, t) {
	return (e ?? "").replace(Nm, (e, n) => t[Object.keys(t).find((e) => e.toLowerCase() === n.toLowerCase()) ?? ""] ?? "a mod");
}
function Fm(e) {
	return e === "" || e === "both" || e.toLowerCase() === "server";
}
function Im(e) {
	return !e || e.length === 0 || e.some((e) => e.toLowerCase() === "coop");
}
function Lm(e) {
	return e.replace(/\r/g, "").split("\n");
}
function Rm(e, t) {
	for (let [n, r] of Object.entries(e)) !Object.keys(t).some((e) => e.toLowerCase() === n.toLowerCase()) && r.trim() !== "" && (t[n] = r.trim());
}
function zm(e, t, n, r, i) {
	if (e.module?.trim()) {
		let r = e.module.trim().toLowerCase();
		return t.modules.some((e) => e.toLowerCase() === r) ? (n.push(`Module on: ${e.module.trim()}`), !0) : !1;
	}
	if (e.files && e.files.length > 0) return e.files.some((a) => a.trim() !== "" && zm({
		...e,
		files: void 0,
		file: a
	}, t, n, r, i));
	if (!e.file?.trim()) return !1;
	let a = t.texts[e.file] ?? [];
	if (a.length === 0) return !1;
	let o = (t) => {
		if (!e.ignore) return t.map(() => !1);
		let { pattern: n, flags: r } = Am(e.ignore), a = i(n, r, t);
		return a ? a.map((e) => e !== null) : null;
	};
	if (e.lastLine) {
		let t = Lm(a[0]), s = o(t);
		if (!s) return !1;
		for (let a = t.length - 1; a >= 0; a--) {
			if (t[a].trim() === "" || s[a]) continue;
			let { pattern: o, flags: c } = Am(e.lastLine), l = i(o, c, [t[a]])?.[0] ?? null;
			return l ? (Rm(l, r), n.push(t[a].trim()), !0) : !1;
		}
		return !1;
	}
	if (!e.regex && !e.contains) return !1;
	let s = Math.max(1, e.minCount ?? 1), c = 0, l = [], u = e.newestOnly ? Math.min(1, a.length) : a.length;
	for (let t = 0; t < u && !(c >= s && l.length >= Mm); t++) {
		let n = Lm(a[t]), u = e.tail && e.tail > 0 ? n.slice(Math.max(0, n.length - e.tail)) : n, d = o(u);
		if (!d) return !1;
		let f;
		if (e.regex) {
			let { pattern: t, flags: n } = Am(e.regex), r = i(t, n, u);
			if (!r) return !1;
			f = r;
		} else {
			let t = e.contains.toLowerCase();
			f = u.map((e) => e.toLowerCase().includes(t) ? {} : null);
		}
		for (let e = 0; e < u.length; e++) {
			let t = f[e];
			if (!d[e] && t && (Rm(t, r), c++, l.length < Mm && l.push(u[e].trim()), c >= s && l.length >= Mm)) break;
		}
	}
	return c < s ? !1 : (s > 1 && l.push(`(${c >= s && l.length >= Mm ? `at least ${c}` : c} lines like this)`), n.push(...l), !0);
}
function Bm(e, t, n, r) {
	if (!Fm(e.side) || !Im(e.tools)) return null;
	let i = e.match, a = [], o = {}, s = i.exitCodes ?? [];
	if (s.length > 0) {
		if (t.exitCode === null || !s.includes(t.exitCode)) return null;
		a.push(`Exit code ${t.exitCode}`);
	}
	for (let e of i.all ?? []) if (!zm(e, t, a, o, r)) return null;
	let c = i.any ?? [];
	if (c.length > 0) {
		let e = !1;
		for (let n of c) e = zm(n, t, a, o, r) || e;
		if (!e) return null;
	}
	for (let e of i.none ?? []) if (zm(e, t, [], {}, r)) return null;
	return {
		signature: e,
		groups: o,
		evidence: [...new Set(a.filter((e) => e !== ""))].slice(0, jm),
		version: n
	};
}
function Vm(e, t, n = Cm) {
	let r = null;
	for (let i of e.signatures) r && i.priority <= r.signature.priority || (r = Bm(i, t, e.version, n) ?? r);
	return r;
}
function Hm(e) {
	return e === "pt-BR" ? "pt" : e;
}
function Um(e, t, n) {
	let r = e.translations?.[Hm(n)], i = (e, n) => Pm(e?.trim() ? e : n, t), a = i(r?.whatNotToDo, e.whatNotToDo);
	return {
		title: i(r?.title, e.title),
		whatHappened: i(r?.whatHappened, e.whatHappened),
		whatToDo: i(r?.whatToDo, e.whatToDo),
		whatNotToDo: a.trim() ? a : null
	};
}
var Wm = 6, Gm = 300;
function Km(e) {
	let t = yt(se(e).replace(/\b\d{1,3}(?:\.\d{1,3}){3}(?::\d{1,5})?\b/g, "[address]").replace(/\b7656\d{13}\b/g, "[id]")).replace(/\s+/g, " ").trim();
	return t.length > Gm ? `${t.slice(0, 297)}...` : t;
}
function qm(e, t) {
	return e === "server-raw-assets" && t.mod ? {
		kind: "hideAssets",
		mod: t.mod
	} : e === "coop-ds-save-did-not-load" ? { kind: "lastGood" } : e === "smart-app-control-blocked" ? { kind: "windowsSecurity" } : e === "coop-old-mylittlewarband" ? {
		kind: "openPage",
		page: "mods"
	} : e === "coop-ds-war-sails-save-mismatch" || e === "coop-ds-war-sails-setup" ? {
		kind: "openPage",
		page: "mod-config"
	} : e === "coop-ds-mapmod-distance-cache" ? {
		kind: "openPage",
		page: "saves"
	} : { kind: "startAgain" };
}
function Jm(e, t) {
	return t ? {
		kind: "turnModOff",
		mod: t
	} : e === "saveLoad" ? { kind: "lastGood" } : e === "accessViolation" ? { kind: "unblockFiles" } : { kind: "startAgain" };
}
function Ym(e, t) {
	return e && t !== "silent-exit" && t !== "not-a-crash";
}
var Xm = /ERROR: (Microsoft\.Win32\.Primitives|DedicatedServer\.Core|Mono\.Cecil(?:\.Mdb|\.Pdb|\.Rocks)?|MonoMod\.(?:Core|Backports|Iced|ILHelpers|Utils))\.dll: Could not load file or assembly '[^']*(?<![\\/]Modules[\\/][^\\/']+)[\\/]bin[\\/]Win64_Shipping_Server[\\/]\1\.dll'\. The system cannot find the file specified\./i;
function Zm(...e) {
	for (let t of e) {
		if (!t) continue;
		let e = t.replace(/\r/g, "").split("\n").findLast((e) => /\bCould not load\b|\b[A-Za-z.]*Exception\b:/.test(e) && !Xm.test(e) && e.trim() !== "");
		if (e) return e.trim();
	}
	return null;
}
function Qm(e) {
	let t = je(e.exitCode), n = e.startedAt ? Math.max(0, Math.round((Date.parse(e.at) - Date.parse(e.startedAt)) / 1e3)) : null, r = {
		id: e.at,
		startedAt: e.startedAt,
		save: e.save,
		exitCode: t,
		ranSeconds: n,
		log: e.log,
		outcome: "down",
		fixedAt: null,
		dismissed: !1
	}, i = e.match;
	if (i) {
		let t = Object.fromEntries(Object.entries(i.groups).map(([e, t]) => [e, Km(t)]).filter(([, e]) => e !== "")), n = Um(i.signature, t, "en"), a = e.bundled?.find((e) => e.id === i.signature.id), o = a !== void 0 && Sm(a.match, i.signature.match), s = !t.mod || i.evidence.some((e) => e.toLowerCase().includes(t.mod.toLowerCase()));
		return {
			...r,
			known: !0,
			cause: i.signature.id,
			category: a?.category ?? i.signature.category,
			groups: t,
			english: n,
			mod: t.mod ?? null,
			evidence: i.evidence.filter((e) => !/^Exit code -?\d+$/.test(e)).map(Km).filter((e) => e !== "").slice(0, Wm),
			fix: o && s ? qm(a.id, t) : { kind: "startAgain" },
			held: o && Ym(!0, a.category)
		};
	}
	let a = rt(t, e.refusalSeen)?.kind ?? "other", o = e.logError ? Km(e.logError) : "", s = e.errorLines.map(Km).filter((e) => e !== "" && e !== o);
	return {
		...r,
		known: !1,
		cause: a,
		category: "",
		groups: {},
		english: null,
		mod: e.faultMod,
		evidence: o ? [o, ...s.slice(-5)] : s.slice(-6),
		fix: Jm(a, e.faultMod),
		held: !1,
		...o ? { logError: o } : {}
	};
}
function $m(e, t) {
	return [t, ...e.filter((e) => e.id !== t.id)].sort((e, t) => t.id.localeCompare(e.id)).slice(0, 100);
}
function eh(e, t, n, r) {
	return e.map((e) => e.id === t ? {
		...e,
		outcome: n,
		fixedAt: n === "fixed" ? r : e.fixedAt
	} : e);
}
function th(e) {
	let t = e[0];
	return t?.outcome === "down" ? eh(e, t.id, "startedAgain", "") : e;
}
function nh(e, t) {
	return e.map((e) => e.id === t ? {
		...e,
		dismissed: !0
	} : e);
}
function rh(e) {
	if (!Array.isArray(e)) return [];
	let t = [
		"startAgain",
		"hideAssets",
		"turnModOff",
		"lastGood",
		"unblockFiles",
		"windowsSecurity",
		"openPage"
	];
	return e.filter((e) => typeof e == "object" && !!e && typeof e.id == "string" && !Number.isNaN(Date.parse(e.id)) && typeof e.exitCode == "number" && typeof e.cause == "string" && typeof e.known == "boolean" && Array.isArray(e.evidence) && (typeof e.save == "string" || e.save === null) && typeof e.fix == "object" && e.fix !== null && t.includes(e.fix.kind) && [
		"down",
		"startedAgain",
		"fixed",
		"lastGood"
	].includes(e.outcome)).map((e) => e.save === null ? {
		...e,
		save: ""
	} : e).sort((e, t) => t.id.localeCompare(e.id)).slice(0, 100);
}
//#endregion
//#region electron/main/services/crashEvidence.ts
var ih = 1e6, ah = 2e6, oh = 2e3, sh = 5, ch = /^rgl_log_\d+\.txt$/i;
function lh(e = process.env.ProgramData || "C:\\ProgramData") {
	return W.join(e, "Mount and Blade II Bannerlord", "logs");
}
async function uh(e, t = lh()) {
	let n = e ? Date.parse(e) - oh : 0, r = (await B(t).catch(() => [])).filter((e) => ch.test(e)), i = [];
	for (let e of r) {
		let r = W.join(t, e), a = await L(r).catch(() => null);
		a?.isFile() && a.mtimeMs >= n && i.push({
			file: r,
			time: a.mtimeMs
		});
	}
	for (let e of i.sort((e, t) => t.time - e.time).slice(0, sh)) {
		let t = await Ze(e.file, ih);
		if (t && !/\/singleplayer/i.test(t)) return t;
	}
	return null;
}
async function dh(e) {
	return e && (await L(e).catch(() => null))?.isFile() ? Ze(e, ah) : null;
}
function fh(e) {
	return `Server process exited with code ${e}.`;
}
function ph(e) {
	let t = e.console.join("\n");
	return {
		exitCode: e.exitCode,
		texts: {
			server: [t],
			hostConsole: [`${t}\n${fh(e.exitCode)}`],
			...e.runLog ? { serverLog: [e.runLog] } : {},
			...e.engineLog ? { rgl: [e.engineLog] } : {}
		},
		modules: e.modules
	};
}
//#endregion
//#region electron/main/services/crashRegex.ts
var mh = 1e3, hh = 5e3, gh = an.createContext({}), _h = new an.Script("(() => {\n    const regex = new RegExp(pattern, flags);\n    const out = [];\n    for (let index = 0; index < lines.length; index++) {\n        const match = regex.exec(String(lines[index]));\n        out.push(match ? Object.fromEntries(Object.entries(match.groups || {}).filter((entry) => typeof entry[1] === 'string')) : null);\n    }\n    return JSON.stringify(out);\n})()");
function vh(e, t, n, r) {
	try {
		return Object.assign(gh, {
			pattern: e,
			flags: t,
			lines: n
		}), JSON.parse(_h.runInContext(gh, { timeout: Math.max(1, Math.ceil(r)) }));
	} catch {
		return null;
	} finally {
		Object.assign(gh, {
			pattern: "",
			flags: "",
			lines: []
		});
	}
}
function yh(e = hh, t = mh, n = () => performance.now()) {
	let r = n() + e, i = !1, a = ((e, a, o) => {
		let s = r - n();
		if (s <= 0) return i = !0, null;
		let c = vh(e, a, o, Math.min(t, s));
		return c === null && r - n() <= 0 && (i = !0), c;
	});
	return a.spent = () => i, a;
}
var bh = {
	schema: 1,
	version: "2026.11.19.3",
	note: "Known crash patterns for the Coodsz tools (CrashSignatureMatcher in the tools, the crash report worker). The highest priority match wins. whatNotToDo is optional and only Coodsz Host prints it. translations (optional) holds the player text per language (ar, de, fr, ja, ko, pt, ru, tr, zh-CN), any field may be left out and falls back to English, and placeholders stay as they are. Reports to Coodsz always use the English text. Files: coopClient (Coop_client.log and Coop_client_<pid>.log), coopReport (Coop's crash report.txt), rgl (engine log), watchdog (watchdog log), server (Coodsz Host server window), serverLog (coop server log), hostConsole (Coodsz Host console and its exit lines), launcher (the launcher's logs), crashStack (crash-stack.txt, the summary read from the crash dump; tools built before it skip such a rule, so use it only in any). Rules: contains, regex, lastLine (regex on the last line that is not blank or ignored), module (a turned on module id). minCount, tail (only the last N lines) and ignore are optional. exitCodes lists the codes the signature needs. Player text uses {name} for a regex group (?<name>...). tools (optional) lists the tools a signature is for (coop, ad1259, taom, be, rot), missing means every tool. newestOnly (optional on a rule) reads only the first log of that kind, the newest or the one of the crash. files (optional on a rule, instead of file) lists several logs and the rule holds when it holds for one of them; tools built before files was added skip such a rule, so use it only in all or any, never in none. A line break in the player text starts a new line on the screen, so a path goes on its own line. sendMyLogs (optional) also runs a signature in Send my logs, shown there only as a hint while Send stays as it is; the tools take it only for a setup signature without exitCodes.",
	signatures: [
		{
			id: "coop-siege-teams-loop",
			side: "client",
			priority: 95,
			category: "coop-bug",
			match: { any: [{
				file: "coopClient",
				contains: "Number of teams is not 0",
				minCount: 3
			}, {
				file: "coopClient",
				contains: "DeploymentPoint.SetBreachSideDeploymentPoint"
			}] },
			title: "Endless loading after joining a running siege battle",
			whatHappened: "You joined a town siege battle that was already running. The battle failed to start on your side, then every tick failed with Number of teams is not 0, so the loading screen never ended. This is a known Coop bug.",
			whatToDo: "Close the game and join again. Wait on the campaign map until that siege battle is over before you go into it.",
			reportNeeded: !0,
			labels: ["siege"],
			trackingIssue: 8,
			upstream: "https://github.com/Bannerlord-Coop-Team/BannerlordCoop/issues/3660",
			translations: {
				ar: {
					title: "تحميل لا ينتهي بعد الانضمام إلى معركة حصار جارية",
					whatHappened: "انضممت إلى معركة حصار مدينة كانت قد بدأت بالفعل. فشلت المعركة في البدء عندك، ثم فشلت كل لحظة بالخطأ Number of teams is not 0، فلم تنته شاشة التحميل أبدًا. هذا خطأ معروف في Coop.",
					whatToDo: "أغلق اللعبة وانضم مرة أخرى. انتظر على خريطة الحملة حتى تنتهي معركة الحصار تلك قبل أن تدخلها."
				},
				de: {
					title: "Endloses Laden nach dem Beitritt zu einer laufenden Belagerungsschlacht",
					whatHappened: "Du bist einer Belagerungsschlacht um eine Stadt beigetreten, die schon lief. Die Schlacht konnte bei dir nicht starten, danach schlug jeder Tick mit Number of teams is not 0 fehl, deshalb hörte der Ladebildschirm nie auf. Das ist ein bekannter Coop Fehler.",
					whatToDo: "Schließ das Spiel und tritt wieder bei. Warte auf der Kampagnenkarte, bis diese Belagerungsschlacht vorbei ist, bevor du hineingehst."
				},
				fr: {
					title: "Chargement sans fin après avoir rejoint une bataille de siège en cours",
					whatHappened: "Tu as rejoint une bataille de siège d'une ville qui avait déjà commencé. La bataille n'a pas pu démarrer de ton côté, puis chaque tick a échoué avec Number of teams is not 0, donc l'écran de chargement ne s'est jamais terminé. C'est un bug connu de Coop.",
					whatToDo: "Ferme le jeu et rejoins à nouveau. Attends sur la carte de campagne que cette bataille de siège soit finie avant d'y entrer."
				},
				pt: {
					title: "Carregamento sem fim depois de entrar numa batalha de cerco em andamento",
					whatHappened: "Você entrou numa batalha de cerco de uma cidade que já estava em andamento. A batalha não conseguiu começar do seu lado, depois cada tick falhou com Number of teams is not 0, então a tela de carregamento nunca terminou. Este é um bug conhecido do Coop.",
					whatToDo: "Feche o jogo e entre de novo. Espere no mapa da campanha até essa batalha de cerco acabar antes de entrar nela."
				},
				ru: {
					title: "Бесконечная загрузка после входа в уже идущую осадную битву",
					whatHappened: "Ты вошёл в осадную битву за город, которая уже шла. У тебя битва не смогла начаться, потом каждый тик падал с ошибкой Number of teams is not 0, поэтому экран загрузки так и не закончился. Это известная ошибка Coop.",
					whatToDo: "Закрой игру и подключись снова. Подожди на карте кампании, пока эта осадная битва не закончится, и только потом входи в неё."
				},
				tr: {
					title: "Devam eden bir kuşatma savaşına katıldıktan sonra bitmeyen yükleme",
					whatHappened: "Zaten başlamış bir şehir kuşatması savaşına katıldın. Savaş senin tarafında başlayamadı, sonra her tick Number of teams is not 0 hatasıyla başarısız oldu, bu yüzden yükleme ekranı hiç bitmedi. Bu bilinen bir Coop hatası.",
					whatToDo: "Oyunu kapat ve tekrar katıl. O kuşatma savaşı bitene kadar sefer haritasında bekle, sonra içine gir."
				},
				ja: {
					title: "進行中の攻城戦に参加したあと、読み込みが終わらない",
					whatHappened: "すでに進行中の都市攻城戦に参加しました。戦闘がこちら側で開始できず、そのあと毎ティック Number of teams is not 0 というエラーが出て、読み込み画面が終わりませんでした。Coop の既知のバグです。",
					whatToDo: "ゲームを閉じて、もう一度参加してください。その攻城戦が終わるまでキャンペーンマップで待ってから入ってください。"
				},
				ko: {
					title: "진행 중인 공성전에 참가한 뒤 로딩이 끝나지 않아요",
					whatHappened: "이미 진행 중인 도시 공성전에 참가했어요. 전투가 내 쪽에서 시작되지 못했고, 이후 매 틱마다 Number of teams is not 0 오류가 나서 로딩 화면이 끝나지 않았어요. Coop의 알려진 버그예요.",
					whatToDo: "게임을 닫고 다시 참가하세요. 그 공성전이 끝날 때까지 캠페인 지도에서 기다린 다음 들어가세요."
				},
				"zh-CN": {
					title: "加入正在进行的围城战后一直卡在加载界面",
					whatHappened: "你加入了一场已经在进行的城镇围城战。战斗在你这边没能启动，之后每一帧都报错 Number of teams is not 0，所以加载界面一直不结束。这是 Coop 已知的问题。",
					whatToDo: "关闭游戏后重新加入。请先在战役地图上等那场围城战结束，再进入。"
				}
			}
		},
		{
			id: "server-raw-assets",
			side: "server",
			tools: ["coop", "ad1259"],
			priority: 85,
			category: "mod-assets",
			match: {
				exitCodes: [-1073741819],
				all: [{
					file: "rgl",
					lastLine: "Loading packages\\s+\\$BASE/Modules/(?<mod>[^/\\\\.\\r\\n][^/\\\\\\r\\n]*)/Assets(?:\\.\\.\\.)?\\s*$",
					ignore: "^\\s*(?:\\[[^\\]]*\\]\\s*)?(?:Registering items\\.*|Initializing items\\.*|Unable to find item to add dependency.*)?\\s*$"
				}]
			},
			title: "A mod's Assets folder crashed the server",
			whatHappened: "The Assets folder of {mod} crashed the server before the save loaded, so your save is fine.",
			whatToDo: "Press Start server again. The tool renamed that Assets folder to Assets.off in the server copy only, so the server skips it and players keep theirs.",
			whatNotToDo: "Do not move Bannerlord Coop, load a backup, run the save fixes or turn {mod} off.",
			reportNeeded: !1,
			labels: ["assets"],
			translations: {
				ar: {
					title: "مجلد Assets الخاص بمود أوقف الخادم",
					whatHappened: "أوقف مجلد Assets الخاص بـ {mod} الخادم قبل تحميل الحفظ، لذلك حفظك سليم.",
					whatToDo: "اضغط تشغيل الخادم مرة أخرى. أعادت الأداة تسمية مجلد Assets هذا إلى Assets.off في نسخة الخادم فقط، فيتخطاه الخادم ويحتفظ اللاعبون بنسختهم.",
					whatNotToDo: "لا تنقل Bannerlord Coop ولا تحمّل نسخة احتياطية ولا تشغّل إصلاحات الحفظ ولا توقف {mod}."
				},
				de: {
					title: "Der Assets Ordner einer Mod hat den Server abstürzen lassen",
					whatHappened: "Der Assets Ordner von {mod} hat den Server abstürzen lassen, bevor der Spielstand geladen wurde, also ist dein Spielstand in Ordnung.",
					whatToDo: "Drück noch einmal auf Server starten. Das Tool hat diesen Assets Ordner nur in der Serverkopie in Assets.off umbenannt, also überspringt der Server ihn und Spieler behalten ihren.",
					whatNotToDo: "Verschieb Bannerlord Coop nicht, lade kein Backup, führ keine Spielstand Reparaturen aus und schalte {mod} nicht aus."
				},
				fr: {
					title: "Le dossier Assets d'un mod a fait planter le serveur",
					whatHappened: "Le dossier Assets de {mod} a fait planter le serveur avant le chargement de la sauvegarde, donc ta sauvegarde va bien.",
					whatToDo: "Clique de nouveau sur Démarrer le serveur. L'outil a renommé ce dossier Assets en Assets.off dans la copie du serveur seulement, donc le serveur l'ignore et les joueurs gardent le leur.",
					whatNotToDo: "Ne déplace pas Bannerlord Coop, ne charge pas de sauvegarde de secours, ne lance pas les réparations de sauvegarde et ne désactive pas {mod}."
				},
				pt: {
					title: "A pasta Assets de um mod derrubou o servidor",
					whatHappened: "A pasta Assets de {mod} derrubou o servidor antes de carregar o save, então seu save está bem.",
					whatToDo: "Clique em Iniciar servidor de novo. A ferramenta renomeou essa pasta Assets para Assets.off só na cópia do servidor, então o servidor a ignora e os jogadores ficam com a deles.",
					whatNotToDo: "Não mova o Bannerlord Coop, não carregue um backup, não rode as correções de save nem desligue {mod}."
				},
				ru: {
					title: "Папка Assets мода уронила сервер",
					whatHappened: "Папка Assets мода {mod} уронила сервер ещё до загрузки сохранения, так что с сохранением всё в порядке.",
					whatToDo: "Снова нажми Запустить сервер. Программа переименовала эту папку Assets в Assets.off только в копии сервера, поэтому сервер её пропустит, а у игроков их папка остаётся.",
					whatNotToDo: "Не перемещай Bannerlord Coop, не загружай резервную копию, не запускай исправления сохранения и не выключай {mod}."
				},
				tr: {
					title: "Bir modun Assets klasörü sunucuyu çökertti",
					whatHappened: "{mod} modunun Assets klasörü, kayıt yüklenmeden önce sunucuyu çökertti, yani kaydın sağlam.",
					whatToDo: "Sunucuyu başlat düğmesine tekrar bas. Araç bu Assets klasörünün adını yalnızca sunucu kopyasında Assets.off yaptı, böylece sunucu onu atlar ve oyuncular kendi klasörlerini tutar.",
					whatNotToDo: "Bannerlord Coop'u taşıma, yedek yükleme, kayıt düzeltmelerini çalıştırma ve {mod} modunu kapatma."
				},
				ja: {
					title: "MOD の Assets フォルダーでサーバーが落ちました",
					whatHappened: "セーブを読み込む前に {mod} の Assets フォルダーでサーバーが落ちたため、セーブは無事です。",
					whatToDo: "「サーバーを起動」をもう一度押してください。ツールはサーバー用コピーでだけその Assets フォルダーを Assets.off に名前変更したので、サーバーは読み飛ばし、プレイヤー側のフォルダーはそのままです。",
					whatNotToDo: "Bannerlord Coop を移動したり、バックアップを読み込んだり、セーブの修復を実行したり、{mod} をオフにしたりしないでください。"
				},
				ko: {
					title: "어떤 모드의 Assets 폴더 때문에 서버가 중단됐어요",
					whatHappened: "저장 파일을 불러오기 전에 {mod}의 Assets 폴더 때문에 서버가 중단됐으니, 저장 파일은 괜찮아요.",
					whatToDo: "‘서버 시작’을 다시 누르세요. 도구가 서버용 사본에서만 그 Assets 폴더 이름을 Assets.off로 바꿔서 서버는 건너뛰고, 플레이어 쪽 폴더는 그대로예요.",
					whatNotToDo: "Bannerlord Coop을 옮기거나 백업을 불러오거나 저장 파일 수정 기능을 실행하거나 {mod}을(를) 끄지 마세요."
				},
				"zh-CN": {
					title: "某个模组的 Assets 文件夹让服务器崩溃了",
					whatHappened: "{mod} 的 Assets 文件夹在加载存档之前让服务器崩溃了，所以你的存档没有问题。",
					whatToDo: "再次点击“启动服务器”。工具只在服务器副本里把那个 Assets 文件夹改名为 Assets.off，服务器会跳过它，玩家自己那边的文件不受影响。",
					whatNotToDo: "不要移走 Bannerlord Coop、加载备份、运行存档修复或关闭 {mod}。"
				}
			}
		},
		{
			id: "coopmodpatch-first-setup",
			side: "server",
			priority: 80,
			category: "setup",
			match: {
				exitCodes: [1],
				all: [{
					file: "server",
					regex: "CoopModPatch.*first-time setup complete"
				}, {
					file: "server",
					contains: "The server was stopped intentionally; start it again to load them."
				}]
			},
			title: "CoopModPatch finished its first setup",
			whatHappened: "CoopModPatch stopped the server on purpose after copying its server files, so this is not a crash.",
			whatToDo: "Setup finished. Press Start server again.",
			whatNotToDo: "Do not move Bannerlord Coop or turn CoopModPatch off for this.",
			reportNeeded: !1,
			labels: ["coopmodpatch"],
			translations: {
				ar: {
					title: "أنهى CoopModPatch إعداده الأول",
					whatHappened: "أوقف CoopModPatch الخادم عمدًا بعد نسخ ملفات الخادم التي يحتاجها، لذلك هذا ليس انهيارًا.",
					whatToDo: "انتهى الإعداد. اضغط تشغيل الخادم مرة أخرى.",
					whatNotToDo: "لا تنقل Bannerlord Coop ولا توقف CoopModPatch لهذا."
				},
				de: {
					title: "CoopModPatch hat seine Ersteinrichtung abgeschlossen",
					whatHappened: "CoopModPatch hat den Server absichtlich gestoppt, nachdem es seine Serverdateien kopiert hat, also ist das kein Absturz.",
					whatToDo: "Einrichtung fertig. Drück noch einmal auf Server starten.",
					whatNotToDo: "Verschieb Bannerlord Coop nicht und schalte CoopModPatch dafür nicht aus."
				},
				fr: {
					title: "CoopModPatch a terminé sa première configuration",
					whatHappened: "CoopModPatch a arrêté le serveur exprès après avoir copié ses fichiers serveur, donc ce n'est pas un plantage.",
					whatToDo: "Configuration terminée. Clique de nouveau sur Démarrer le serveur.",
					whatNotToDo: "Ne déplace pas Bannerlord Coop et ne désactive pas CoopModPatch pour ça."
				},
				pt: {
					title: "O CoopModPatch terminou a primeira configuração",
					whatHappened: "O CoopModPatch parou o servidor de propósito depois de copiar os arquivos de servidor dele, então isto não é um crash.",
					whatToDo: "Configuração concluída. Clique em Iniciar servidor de novo.",
					whatNotToDo: "Não mova o Bannerlord Coop nem desligue o CoopModPatch por causa disso."
				},
				ru: {
					title: "CoopModPatch закончил первую настройку",
					whatHappened: "CoopModPatch специально остановил сервер после копирования своих файлов сервера, так что это не вылет.",
					whatToDo: "Настройка закончена. Снова нажми Запустить сервер.",
					whatNotToDo: "Не перемещай Bannerlord Coop и не выключай CoopModPatch из за этого."
				},
				tr: {
					title: "CoopModPatch ilk kurulumunu bitirdi",
					whatHappened: "CoopModPatch, sunucu dosyalarını kopyaladıktan sonra sunucuyu bilerek durdurdu, yani bu bir çökme değil.",
					whatToDo: "Kurulum bitti. Sunucuyu başlat düğmesine tekrar bas.",
					whatNotToDo: "Bunun için Bannerlord Coop'u taşıma ve CoopModPatch'i kapatma."
				},
				ja: {
					title: "CoopModPatch が初回セットアップを終えました",
					whatHappened: "CoopModPatch がサーバー用ファイルをコピーしたあと意図的にサーバーを止めたので、クラッシュではありません。",
					whatToDo: "セットアップは完了です。「サーバーを起動」をもう一度押してください。",
					whatNotToDo: "これで Bannerlord Coop を移動したり CoopModPatch をオフにしたりしないでください。"
				},
				ko: {
					title: "CoopModPatch가 첫 설정을 마쳤어요",
					whatHappened: "CoopModPatch가 서버 파일을 복사한 뒤 일부러 서버를 멈춘 거라서, 충돌이 아니에요.",
					whatToDo: "설정이 끝났어요. ‘서버 시작’을 다시 누르세요.",
					whatNotToDo: "이 일로 Bannerlord Coop을 옮기거나 CoopModPatch를 끄지 마세요."
				},
				"zh-CN": {
					title: "CoopModPatch 完成了首次设置",
					whatHappened: "CoopModPatch 复制完服务器文件后故意停止了服务器，所以这不是崩溃。",
					whatToDo: "设置已完成。再次点击“启动服务器”。",
					whatNotToDo: "不要为此移走 Bannerlord Coop 或关闭 CoopModPatch。"
				}
			}
		},
		{
			id: "diplomacy-without-coopcompat",
			side: "client",
			priority: 70,
			category: "mod-missing-patch",
			match: {
				all: [
					{ module: "Bannerlord.Diplomacy" },
					{
						file: "coopClient",
						regex: "^\\s*at Diplomacy\\.",
						tail: 3e3
					},
					{
						file: "coopClient",
						regex: "Client updated managed|^\\s*at Diplomacy\\.Messengers\\.MessengerManager",
						tail: 3e3
					}
				],
				none: [{ module: "Diplomacy.CoopCompat" }]
			},
			title: "Diplomacy is on without Diplomacy Coop Compat",
			whatHappened: "Diplomacy is on but Diplomacy Coop Compat is not. In co op, Diplomacy's messengers and some of its buttons change things only the host may change, and the game breaks soon after.",
			whatToDo: "Subscribe to Diplomacy Coop Compat on the Steam Workshop (item 3824313421), turn it on in your mod list and play again. Diplomacy itself can stay on.",
			reportNeeded: !1,
			labels: ["diplomacy"],
			translations: {
				ar: {
					title: "Diplomacy مفعّل بدون Diplomacy Coop Compat",
					whatHappened: "Diplomacy مفعّل لكن Diplomacy Coop Compat غير مفعّل. في اللعب الجماعي، يغيّر رسل Diplomacy وبعض أزراره أشياء لا يحق تغييرها إلا للمضيف، فتتعطل اللعبة بعد قليل.",
					whatToDo: "اشترك في Diplomacy Coop Compat على Steam Workshop (العنصر 3824313421)، وفعّله في قائمة المودات والعب مرة أخرى. يمكن أن يبقى Diplomacy نفسه مفعّلًا."
				},
				de: {
					title: "Diplomacy ist an, aber Diplomacy Coop Compat nicht",
					whatHappened: "Diplomacy ist an, aber Diplomacy Coop Compat nicht. Im Koop ändern die Boten von Diplomacy und einige seiner Knöpfe Dinge, die nur der Host ändern darf, und das Spiel geht kurz danach kaputt.",
					whatToDo: "Abonniere Diplomacy Coop Compat im Steam Workshop (Item 3824313421), schalte es in deiner Mod Liste an und spiel wieder. Diplomacy selbst kann an bleiben."
				},
				fr: {
					title: "Diplomacy est activé sans Diplomacy Coop Compat",
					whatHappened: "Diplomacy est activé mais Diplomacy Coop Compat ne l'est pas. En coop, les messagers de Diplomacy et certains de ses boutons changent des choses que seul l'hôte peut changer, et le jeu casse peu après.",
					whatToDo: "Abonne toi à Diplomacy Coop Compat sur le Steam Workshop (objet 3824313421), active le dans ta liste de mods et rejoue. Diplomacy lui même peut rester activé."
				},
				pt: {
					title: "O Diplomacy está ligado sem o Diplomacy Coop Compat",
					whatHappened: "O Diplomacy está ligado mas o Diplomacy Coop Compat não. No coop, os mensageiros do Diplomacy e alguns dos seus botões mudam coisas que só o host pode mudar, e o jogo quebra logo depois.",
					whatToDo: "Inscreva se no Diplomacy Coop Compat na Steam Workshop (item 3824313421), ligue o na sua lista de mods e jogue de novo. O próprio Diplomacy pode continuar ligado."
				},
				ru: {
					title: "Diplomacy включён без Diplomacy Coop Compat",
					whatHappened: "Diplomacy включён, а Diplomacy Coop Compat нет. В кооперативе гонцы Diplomacy и некоторые его кнопки меняют то, что может менять только хост, и вскоре игра ломается.",
					whatToDo: "Подпишись на Diplomacy Coop Compat в Steam Workshop (предмет 3824313421), включи его в списке модов и играй снова. Сам Diplomacy можно оставить включённым."
				},
				tr: {
					title: "Diplomacy açık ama Diplomacy Coop Compat yok",
					whatHappened: "Diplomacy açık ama Diplomacy Coop Compat açık değil. Co op oyunda Diplomacy'nin elçileri ve bazı düğmeleri yalnızca hostun değiştirebileceği şeyleri değiştirir ve oyun kısa süre sonra bozulur.",
					whatToDo: "Steam Workshop'ta Diplomacy Coop Compat'e abone ol (öğe 3824313421), mod listende aç ve tekrar oyna. Diplomacy'nin kendisi açık kalabilir."
				},
				ja: {
					title: "Diplomacy がオンですが、Diplomacy Coop Compat がありません",
					whatHappened: "Diplomacy はオンですが、Diplomacy Coop Compat はオンになっていません。協力プレイでは、Diplomacy の使者や一部のボタンがホストだけが変更できるものを変えてしまい、そのあとすぐにゲームが壊れます。",
					whatToDo: "Steam Workshop で Diplomacy Coop Compat（アイテム 3824313421）をサブスクライブし、MOD リストでオンにして、もう一度プレイしてください。Diplomacy 自体はオンのままで大丈夫です。"
				},
				ko: {
					title: "Diplomacy는 켜져 있는데 Diplomacy Coop Compat이 없어요",
					whatHappened: "Diplomacy는 켜져 있지만 Diplomacy Coop Compat은 켜져 있지 않아요. 협동 플레이에서 Diplomacy의 전령과 일부 버튼은 호스트만 바꿀 수 있는 것들을 바꾸고, 그 뒤 곧 게임이 망가져요.",
					whatToDo: "Steam Workshop에서 Diplomacy Coop Compat(항목 3824313421)을 구독하고, 모드 목록에서 켠 다음 다시 플레이하세요. Diplomacy는 켜 둔 채로 괜찮아요."
				},
				"zh-CN": {
					title: "已开启 Diplomacy，但没有 Diplomacy Coop Compat",
					whatHappened: "已开启 Diplomacy，但没有开启 Diplomacy Coop Compat。在联机合作中，Diplomacy 的信使和部分按钮会改动只有房主才能改动的内容，游戏很快就会出问题。",
					whatToDo: "在 Steam Workshop 订阅 Diplomacy Coop Compat（物品 3824313421），在模组列表中开启它，然后重新游玩。Diplomacy 本身可以保持开启。"
				}
			}
		},
		{
			id: "join-closed-mod-mismatch",
			side: "client",
			tools: ["coop", "ad1259"],
			priority: 60,
			category: "mod-mismatch",
			match: {
				all: [{
					file: "coopClient",
					contains: "Steam tunnel to the host established"
				}, {
					file: "coopClient",
					contains: "reason=client-disposed"
				}],
				none: [{
					file: "coopClient",
					contains: "Game State is changing to MapState"
				}]
			},
			title: "The join closed right after connecting",
			whatHappened: "Your game reached the host, then the connection closed before the campaign loaded. This almost always means your mods do not match the mods on the server.",
			whatToDo: "Open Connect and click Get all of this server's mods, so your mod list matches the server. Then join again. If you added or removed mods since your last join, ask the host which mods the server runs.",
			reportNeeded: !1,
			labels: ["join"],
			translations: {
				ar: {
					title: "أُغلق الانضمام بعد الاتصال مباشرة",
					whatHappened: "وصلت لعبتك إلى المضيف، ثم أُغلق الاتصال قبل تحميل الحملة. هذا يعني في الغالب أن موداتك لا تطابق المودات على الخادم.",
					whatToDo: "افتح اتصال واستخدم الزر الذي يجلب كل مودات هذا الخادم، لكي تطابق قائمة موداتك الخادم. ثم انضم مرة أخرى. إذا أضفت أو أزلت مودات منذ آخر انضمام، اسأل المضيف عن المودات التي يشغّلها الخادم."
				},
				de: {
					title: "Der Beitritt wurde direkt nach dem Verbinden geschlossen",
					whatHappened: "Dein Spiel hat den Host erreicht, dann wurde die Verbindung geschlossen, bevor die Kampagne geladen war. Das heißt fast immer, dass deine Mods nicht zu den Mods auf dem Server passen.",
					whatToDo: "Öffne Verbinden und nutze den Knopf, der alle Mods dieses Servers holt, damit deine Mod Liste zum Server passt. Tritt dann wieder bei. Wenn du seit dem letzten Beitritt Mods hinzugefügt oder entfernt hast, frag den Host, welche Mods der Server nutzt."
				},
				fr: {
					title: "La connexion s'est fermée juste après s'être connectée",
					whatHappened: "Ton jeu a atteint l'hôte, puis la connexion s'est fermée avant le chargement de la campagne. Cela veut presque toujours dire que tes mods ne correspondent pas aux mods du serveur.",
					whatToDo: "Ouvre Se connecter et utilise le bouton qui récupère tous les mods de ce serveur, pour que ta liste de mods corresponde au serveur. Puis rejoins à nouveau. Si tu as ajouté ou retiré des mods depuis ta dernière connexion, demande à l'hôte quels mods le serveur utilise."
				},
				pt: {
					title: "A entrada fechou logo depois de conectar",
					whatHappened: "Seu jogo chegou ao host, depois a conexão fechou antes de a campanha carregar. Isso quase sempre quer dizer que seus mods não batem com os mods do servidor.",
					whatToDo: "Abra Conectar e use o botão que pega todos os mods deste servidor, para que sua lista de mods bata com o servidor. Depois entre de novo. Se você adicionou ou removeu mods desde a última entrada, pergunte ao host quais mods o servidor usa."
				},
				ru: {
					title: "Подключение закрылось сразу после соединения",
					whatHappened: "Твоя игра дошла до хоста, но соединение закрылось ещё до загрузки кампании. Почти всегда это значит, что твои моды не совпадают с модами на сервере.",
					whatToDo: "Открой Подключиться и нажми кнопку, которая получает все моды этого сервера, чтобы твой список модов совпал с сервером. Потом подключись снова. Если ты добавлял или убирал моды после прошлого подключения, спроси у хоста, какие моды стоят на сервере."
				},
				tr: {
					title: "Katılım bağlandıktan hemen sonra kapandı",
					whatHappened: "Oyunun hosta ulaştı, sonra sefer yüklenmeden bağlantı kapandı. Bu neredeyse her zaman modlarının sunucudaki modlarla eşleşmediği anlamına gelir.",
					whatToDo: "Bağlan'ı aç ve bu sunucunun tüm modlarını getiren düğmeyi kullan, böylece mod listen sunucuyla eşleşir. Sonra tekrar katıl. Son katılımından beri mod eklediysen ya da çıkardıysan, hosta sunucunun hangi modları çalıştırdığını sor."
				},
				ja: {
					title: "接続した直後に参加が閉じました",
					whatHappened: "ゲームはホストに届きましたが、キャンペーンが読み込まれる前に接続が閉じました。ほぼ確実に、あなたの MOD がサーバーの MOD と合っていないことを意味します。",
					whatToDo: "「接続」を開いて「このサーバーの MOD をすべて取得」を押し、MOD リストをサーバーに合わせてください。そのあともう一度参加してください。前回の参加以降に MOD を追加または削除した場合は、サーバーがどの MOD を使っているかホストに聞いてください。"
				},
				ko: {
					title: "연결하자마자 참가가 닫혔어요",
					whatHappened: "게임이 호스트에는 닿았지만, 캠페인이 로드되기 전에 연결이 닫혔어요. 거의 항상 내 모드가 서버의 모드와 맞지 않다는 뜻이에요.",
					whatToDo: "‘연결’을 열고 ‘이 서버의 모드 모두 받기’를 눌러서 내 모드 목록을 서버와 맞추세요. 그런 다음 다시 참가하세요. 지난번 참가 이후 모드를 추가하거나 뺐다면, 호스트에게 서버가 어떤 모드를 쓰는지 물어보세요."
				},
				"zh-CN": {
					title: "连接后加入马上被关闭了",
					whatHappened: "你的游戏已经连上了房主，但在战役加载之前连接就被关闭了。这几乎总是说明你的模组和服务器上的模组不一致。",
					whatToDo: "打开“连接”，点击“获取此服务器的全部模组”，让你的模组列表和服务器一致，然后重新加入。如果你上次加入之后添加或移除过模组，请问房主服务器在运行哪些模组。"
				}
			}
		},
		{
			id: "client-clean-exit",
			side: "client",
			priority: 10,
			category: "not-a-crash",
			match: {
				exitCodes: [-1],
				all: [{
					file: "rgl",
					lastLine: "Managed Interface deleted|There are no living managed objects|Final_cleanup"
				}]
			},
			title: "The game closed normally",
			whatHappened: "You quit the game the normal way. Bannerlord ends with exit code -1 when it quits, and Coop makes a crash report for every exit code that is not 0. There was no error and no crash.",
			whatToDo: "Nothing to fix. Start the game again when you want to play.",
			reportNeeded: !1,
			labels: [],
			translations: {
				ar: {
					title: "أُغلقت اللعبة بشكل طبيعي",
					whatHappened: "خرجت من اللعبة بالطريقة العادية. ينتهي Bannerlord برمز الخروج -1 عند الخروج، ويصنع Coop تقرير انهيار لكل رمز خروج ليس 0. لم يكن هناك خطأ ولا انهيار.",
					whatToDo: "لا يوجد شيء لإصلاحه. شغّل اللعبة مرة أخرى عندما تريد اللعب."
				},
				de: {
					title: "Das Spiel wurde normal geschlossen",
					whatHappened: "Du hast das Spiel ganz normal beendet. Bannerlord endet beim Beenden mit dem Exit Code -1, und Coop macht für jeden Exit Code außer 0 einen Absturzbericht. Es gab keinen Fehler und keinen Absturz.",
					whatToDo: "Nichts zu reparieren. Starte das Spiel wieder, wenn du spielen willst."
				},
				fr: {
					title: "Le jeu s'est fermé normalement",
					whatHappened: "Tu as quitté le jeu normalement. Bannerlord se termine avec le code de sortie -1 quand il quitte, et Coop crée un rapport de plantage pour chaque code de sortie qui n'est pas 0. Il n'y a eu ni erreur ni plantage.",
					whatToDo: "Rien à réparer. Relance le jeu quand tu veux jouer."
				},
				pt: {
					title: "O jogo fechou normalmente",
					whatHappened: "Você saiu do jogo do jeito normal. O Bannerlord termina com o código de saída -1 ao sair, e o Coop faz um relatório de crash para todo código de saída que não seja 0. Não houve erro nem crash.",
					whatToDo: "Nada para consertar. Abra o jogo de novo quando quiser jogar."
				},
				ru: {
					title: "Игра закрылась нормально",
					whatHappened: "Ты вышел из игры обычным способом. При выходе Bannerlord завершается с кодом выхода -1, а Coop создаёт отчёт о вылете для любого кода выхода кроме 0. Не было ни ошибки, ни вылета.",
					whatToDo: "Чинить нечего. Запусти игру снова, когда захочешь играть."
				},
				tr: {
					title: "Oyun normal şekilde kapandı",
					whatHappened: "Oyundan normal yoldan çıktın. Bannerlord kapanırken -1 çıkış koduyla biter ve Coop, 0 olmayan her çıkış kodu için bir çökme raporu oluşturur. Ne hata ne de çökme vardı.",
					whatToDo: "Düzeltilecek bir şey yok. Oynamak istediğinde oyunu yeniden başlat."
				},
				ja: {
					title: "ゲームが正常に終了しました",
					whatHappened: "ゲームを通常の方法で終了しました。Bannerlord は終了時に終了コード -1 を返し、Coop は 0 以外の終了コードのたびにクラッシュレポートを作ります。エラーもクラッシュもありませんでした。",
					whatToDo: "直すことはありません。遊びたくなったらゲームをまた起動してください。"
				},
				ko: {
					title: "게임이 정상적으로 종료됐어요",
					whatHappened: "게임을 정상적인 방법으로 종료했어요. Bannerlord는 종료할 때 종료 코드 -1을 내고, Coop은 0이 아닌 종료 코드마다 충돌 보고서를 만들어요. 오류도 충돌도 없었어요.",
					whatToDo: "고칠 건 없어요. 플레이하고 싶을 때 게임을 다시 시작하세요."
				},
				"zh-CN": {
					title: "游戏正常关闭了",
					whatHappened: "你是用正常的方式退出游戏的。Bannerlord 退出时会返回退出代码 -1，而 Coop 对每个不是 0 的退出代码都会生成崩溃报告。没有出错，也没有崩溃。",
					whatToDo: "无需处理。想玩的时候再启动游戏就行。"
				}
			}
		},
		{
			id: "server-exit-code-1-silent",
			side: "server",
			tools: [
				"coop",
				"ad1259",
				"be",
				"rot"
			],
			priority: 5,
			category: "silent-exit",
			match: {
				exitCodes: [1],
				none: [{
					file: "server",
					regex: "(?i)\\b(?:unhandled exception|fatal error|EXCEPTION_ACCESS_VIOLATION|access violation|stack overflow|out of memory)\\b|\\b(?:[A-Z]\\w*\\.)*[A-Z]\\w*Exception\\b\\s*:",
					ignore: "(?i)FMOD|Serilog|AccessTools|ReflectionTypeLoadException|attribute is not declared",
					tail: 200
				}, {
					file: "serverLog",
					regex: "(?i)\\b(?:unhandled exception|fatal error|EXCEPTION_ACCESS_VIOLATION|access violation|stack overflow|out of memory)\\b|\\b(?:[A-Z]\\w*\\.)*[A-Z]\\w*Exception\\b\\s*:",
					ignore: "(?i)FMOD|Serilog|AccessTools|ReflectionTypeLoadException|attribute is not declared",
					tail: 200
				}]
			},
			title: "The server closed with no error (code 1)",
			whatHappened: "The server stopped with exit code 1 and no error, likely closed from outside by an antivirus, Task Manager or a script.",
			whatToDo: "Allow the DedicatedServer folder in your antivirus and stop any script that closes the server, then press Start server again. On a Windows Insider build, try a normal Windows build.",
			whatNotToDo: "Do not move Bannerlord Coop or turn your mods off for this.",
			reportNeeded: !0,
			labels: ["exit-code-1"],
			trackingIssue: 12,
			translations: {
				ar: {
					title: "أُغلق الخادم بلا أي خطأ (الرمز 1)",
					whatHappened: "توقف الخادم برمز الخروج 1 وبلا أي خطأ، وغالبًا لأن برنامج مكافحة فيروسات أو مدير المهام أو سكربتًا أغلقه.",
					whatToDo: "اسمح لمجلد DedicatedServer في برنامج مكافحة الفيروسات وأوقف أي سكربت يغلق الخادم، ثم اضغط تشغيل الخادم مرة أخرى. إذا كان هذا الحاسوب يعمل بإصدار Windows Insider، فجرّب إصدار Windows عاديًا.",
					whatNotToDo: "لا تنقل Bannerlord Coop ولا توقف موداتك لهذا."
				},
				de: {
					title: "Der Server wurde ohne Fehler beendet (Code 1)",
					whatHappened: "Der Server hat mit Exit Code 1 und ohne Fehler gestoppt, meist weil ein Virenscanner, der Task Manager oder ein Skript ihn beendet hat.",
					whatToDo: "Erlaube den DedicatedServer Ordner in deinem Virenscanner, stopp jedes Skript, das den Server beendet, und drück dann noch einmal auf Server starten. Auf einem Windows Insider Build probier ein normales Windows.",
					whatNotToDo: "Verschieb Bannerlord Coop nicht und schalte deine Mods dafür nicht aus."
				},
				fr: {
					title: "Le serveur s'est fermé sans erreur (code 1)",
					whatHappened: "Le serveur s'est arrêté avec le code de sortie 1 et sans erreur, en général parce qu'un antivirus, le Gestionnaire des tâches ou un script l'a fermé.",
					whatToDo: "Autorise le dossier DedicatedServer dans ton antivirus et arrête tout script qui ferme le serveur, puis clique de nouveau sur Démarrer le serveur. Sur une version Windows Insider, essaie une version normale de Windows.",
					whatNotToDo: "Ne déplace pas Bannerlord Coop et ne désactive pas tes mods pour ça."
				},
				pt: {
					title: "O servidor fechou sem erro (código 1)",
					whatHappened: "O servidor parou com o código de saída 1 e sem erro, geralmente porque um antivírus, o Gerenciador de Tarefas ou um script o fechou.",
					whatToDo: "Libere a pasta DedicatedServer no seu antivírus e pare qualquer script que feche o servidor, depois clique em Iniciar servidor de novo. Numa versão Windows Insider, tente uma versão normal do Windows.",
					whatNotToDo: "Não mova o Bannerlord Coop nem desligue seus mods por causa disso."
				},
				ru: {
					title: "Сервер закрылся без ошибки (код 1)",
					whatHappened: "Сервер остановился с кодом выхода 1 и без ошибки, обычно потому, что его закрыл антивирус, диспетчер задач или скрипт.",
					whatToDo: "Разреши папку DedicatedServer в антивирусе и останови любой скрипт, который закрывает сервер, потом снова нажми Запустить сервер. На сборке Windows Insider попробуй обычную Windows.",
					whatNotToDo: "Не перемещай Bannerlord Coop и не выключай моды из за этого."
				},
				tr: {
					title: "Sunucu hatasız kapandı (kod 1)",
					whatHappened: "Sunucu 1 çıkış koduyla ve hatasız durdu, genelde bir antivirüs, Görev Yöneticisi ya da bir betik onu kapattığı için.",
					whatToDo: "Antivirüsünde DedicatedServer klasörüne izin ver ve sunucuyu kapatan betikleri durdur, sonra Sunucuyu başlat düğmesine tekrar bas. Windows Insider sürümündeysen normal bir Windows sürümü dene.",
					whatNotToDo: "Bunun için Bannerlord Coop'u taşıma ve modlarını kapatma."
				},
				ja: {
					title: "サーバーがエラーなしで終了しました（コード 1）",
					whatHappened: "サーバーが終了コード 1 でエラーなく止まったのは、たいていウイルス対策ソフト、タスク マネージャー、またはスクリプトが閉じたためです。",
					whatToDo: "ウイルス対策ソフトで DedicatedServer フォルダーを許可し、サーバーを閉じるスクリプトを止めてから、「サーバーを起動」をもう一度押してください。Windows Insider ビルドなら、通常の Windows で試してください。",
					whatNotToDo: "これで Bannerlord Coop を移動したり MOD をオフにしたりしないでください。"
				},
				ko: {
					title: "서버가 오류 없이 종료됐어요(코드 1)",
					whatHappened: "서버가 종료 코드 1로 오류 없이 멈췄는데, 보통 백신이나 작업 관리자, 스크립트가 닫은 경우예요.",
					whatToDo: "백신에서 DedicatedServer 폴더를 허용하고 서버를 닫는 스크립트를 멈춘 다음, ‘서버 시작’을 다시 누르세요. Windows Insider 빌드라면 일반 Windows에서 해 보세요.",
					whatNotToDo: "이 일로 Bannerlord Coop을 옮기거나 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "服务器没有报错就关闭了（代码 1）",
					whatHappened: "服务器以退出代码 1 停止且没有报错，通常是杀毒软件、任务管理器或脚本关闭了它。",
					whatToDo: "在杀毒软件里放行 DedicatedServer 文件夹，并停止任何会关闭服务器的脚本，然后再次点击“启动服务器”。如果这台电脑用的是 Windows Insider 版本，请换成正式版 Windows 试试。",
					whatNotToDo: "不要为此移走 Bannerlord Coop 或关闭你的模组。"
				}
			}
		},
		{
			id: "server-exit-code-minus-1-silent",
			side: "server",
			tools: [
				"coop",
				"ad1259",
				"be",
				"rot"
			],
			priority: 5,
			category: "silent-exit",
			match: {
				exitCodes: [-1],
				none: [{
					file: "server",
					regex: "(?i)\\b(?:unhandled exception|fatal error|EXCEPTION_ACCESS_VIOLATION|access violation|stack overflow|out of memory)\\b|\\b(?:[A-Z]\\w*\\.)*[A-Z]\\w*Exception\\b\\s*:",
					ignore: "(?i)FMOD|Serilog|AccessTools|ReflectionTypeLoadException|attribute is not declared",
					tail: 200
				}, {
					file: "serverLog",
					regex: "(?i)\\b(?:unhandled exception|fatal error|EXCEPTION_ACCESS_VIOLATION|access violation|stack overflow|out of memory)\\b|\\b(?:[A-Z]\\w*\\.)*[A-Z]\\w*Exception\\b\\s*:",
					ignore: "(?i)FMOD|Serilog|AccessTools|ReflectionTypeLoadException|attribute is not declared",
					tail: 200
				}]
			},
			title: "The server closed with no error (code -1)",
			whatHappened: "The server stopped with exit code -1 and no error, likely closed from outside by an antivirus, Task Manager or a script.",
			whatToDo: "Allow the DedicatedServer folder in your antivirus and stop any script that closes the server, then press Start server again. On a Windows Insider build, try a normal Windows build.",
			whatNotToDo: "Do not move Bannerlord Coop or turn your mods off for this.",
			reportNeeded: !0,
			labels: ["exit-code-1"],
			trackingIssue: 12,
			translations: {
				ar: {
					title: "أُغلق الخادم بلا أي خطأ (الرمز -1)",
					whatHappened: "توقف الخادم برمز الخروج -1 وبلا أي خطأ، وغالبًا لأن برنامج مكافحة فيروسات أو مدير المهام أو سكربتًا أغلقه.",
					whatToDo: "اسمح لمجلد DedicatedServer في برنامج مكافحة الفيروسات وأوقف أي سكربت يغلق الخادم، ثم اضغط تشغيل الخادم مرة أخرى. إذا كان هذا الحاسوب يعمل بإصدار Windows Insider، فجرّب إصدار Windows عاديًا.",
					whatNotToDo: "لا تنقل Bannerlord Coop ولا توقف موداتك لهذا."
				},
				de: {
					title: "Der Server wurde ohne Fehler beendet (Code -1)",
					whatHappened: "Der Server hat mit Exit Code -1 und ohne Fehler gestoppt, meist weil ein Virenscanner, der Task Manager oder ein Skript ihn beendet hat.",
					whatToDo: "Erlaube den DedicatedServer Ordner in deinem Virenscanner, stopp jedes Skript, das den Server beendet, und drück dann noch einmal auf Server starten. Auf einem Windows Insider Build probier ein normales Windows.",
					whatNotToDo: "Verschieb Bannerlord Coop nicht und schalte deine Mods dafür nicht aus."
				},
				fr: {
					title: "Le serveur s'est fermé sans erreur (code -1)",
					whatHappened: "Le serveur s'est arrêté avec le code de sortie -1 et sans erreur, en général parce qu'un antivirus, le Gestionnaire des tâches ou un script l'a fermé.",
					whatToDo: "Autorise le dossier DedicatedServer dans ton antivirus et arrête tout script qui ferme le serveur, puis clique de nouveau sur Démarrer le serveur. Sur une version Windows Insider, essaie une version normale de Windows.",
					whatNotToDo: "Ne déplace pas Bannerlord Coop et ne désactive pas tes mods pour ça."
				},
				pt: {
					title: "O servidor fechou sem erro (código -1)",
					whatHappened: "O servidor parou com o código de saída -1 e sem erro, geralmente porque um antivírus, o Gerenciador de Tarefas ou um script o fechou.",
					whatToDo: "Libere a pasta DedicatedServer no seu antivírus e pare qualquer script que feche o servidor, depois clique em Iniciar servidor de novo. Numa versão Windows Insider, tente uma versão normal do Windows.",
					whatNotToDo: "Não mova o Bannerlord Coop nem desligue seus mods por causa disso."
				},
				ru: {
					title: "Сервер закрылся без ошибки (код -1)",
					whatHappened: "Сервер остановился с кодом выхода -1 и без ошибки, обычно потому, что его закрыл антивирус, диспетчер задач или скрипт.",
					whatToDo: "Разреши папку DedicatedServer в антивирусе и останови любой скрипт, который закрывает сервер, потом снова нажми Запустить сервер. На сборке Windows Insider попробуй обычную Windows.",
					whatNotToDo: "Не перемещай Bannerlord Coop и не выключай моды из за этого."
				},
				tr: {
					title: "Sunucu hatasız kapandı (kod -1)",
					whatHappened: "Sunucu -1 çıkış koduyla ve hatasız durdu, genelde bir antivirüs, Görev Yöneticisi ya da bir betik onu kapattığı için.",
					whatToDo: "Antivirüsünde DedicatedServer klasörüne izin ver ve sunucuyu kapatan betikleri durdur, sonra Sunucuyu başlat düğmesine tekrar bas. Windows Insider sürümündeysen normal bir Windows sürümü dene.",
					whatNotToDo: "Bunun için Bannerlord Coop'u taşıma ve modlarını kapatma."
				},
				ja: {
					title: "サーバーがエラーなしで終了しました（コード -1）",
					whatHappened: "サーバーが終了コード -1 でエラーなく止まったのは、たいていウイルス対策ソフト、タスク マネージャー、またはスクリプトが閉じたためです。",
					whatToDo: "ウイルス対策ソフトで DedicatedServer フォルダーを許可し、サーバーを閉じるスクリプトを止めてから、「サーバーを起動」をもう一度押してください。Windows Insider ビルドなら、通常の Windows で試してください。",
					whatNotToDo: "これで Bannerlord Coop を移動したり MOD をオフにしたりしないでください。"
				},
				ko: {
					title: "서버가 오류 없이 종료됐어요(코드 -1)",
					whatHappened: "서버가 종료 코드 -1로 오류 없이 멈췄는데, 보통 백신이나 작업 관리자, 스크립트가 닫은 경우예요.",
					whatToDo: "백신에서 DedicatedServer 폴더를 허용하고 서버를 닫는 스크립트를 멈춘 다음, ‘서버 시작’을 다시 누르세요. Windows Insider 빌드라면 일반 Windows에서 해 보세요.",
					whatNotToDo: "이 일로 Bannerlord Coop을 옮기거나 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "服务器没有报错就关闭了（代码 -1）",
					whatHappened: "服务器以退出代码 -1 停止且没有报错，通常是杀毒软件、任务管理器或脚本关闭了它。",
					whatToDo: "在杀毒软件里放行 DedicatedServer 文件夹，并停止任何会关闭服务器的脚本，然后再次点击“启动服务器”。如果这台电脑用的是 Windows Insider 版本，请换成正式版 Windows 试试。",
					whatNotToDo: "不要为此移走 Bannerlord Coop 或关闭你的模组。"
				}
			}
		},
		{
			id: "server-steam-pipe-closed",
			side: "server",
			tools: ["coop", "ad1259"],
			priority: 50,
			category: "silent-exit",
			match: {
				exitCodes: [1],
				all: [{
					file: "rgl",
					contains: "CClientPipe::BWriteAndReadResult"
				}, {
					file: "rgl",
					contains: "Fatal assert; application exiting"
				}]
			},
			title: "The server lost its link to Steam",
			whatHappened: "The server shuts down when Steam on this PC closes, restarts, updates or signs out while it runs.",
			whatToDo: "Keep Steam open and signed in, then press Start server again. If it happens again right as you close your own game on this PC, use Send my logs.",
			whatNotToDo: "Do not move Bannerlord Coop or turn your mods off for this.",
			reportNeeded: !0,
			labels: ["exit-code-1"],
			trackingIssue: 12,
			translations: {
				ar: {
					title: "فقد الخادم اتصاله بـ Steam",
					whatHappened: "يُغلق الخادم عندما يُغلق Steam على هذا الحاسوب أو يُعاد تشغيله أو يتحدث أو يسجّل الخروج أثناء عمل الخادم.",
					whatToDo: "أبقِ Steam مفتوحًا ومسجّل الدخول، ثم اضغط تشغيل الخادم مرة أخرى. إذا تكرر ذلك عند إغلاق لعبتك على هذا الحاسوب، فاستخدم أرسل سجلاتي.",
					whatNotToDo: "لا تنقل Bannerlord Coop ولا توقف موداتك لهذا."
				},
				de: {
					title: "Der Server hat die Verbindung zu Steam verloren",
					whatHappened: "Der Server beendet sich, wenn Steam auf diesem PC schließt, neu startet, aktualisiert oder sich abmeldet, während er läuft.",
					whatToDo: "Lass Steam offen und angemeldet und drück dann noch einmal auf Server starten. Wenn es wieder genau beim Schließen deines eigenen Spiels auf diesem PC passiert, nutze Meine Logs senden.",
					whatNotToDo: "Verschieb Bannerlord Coop nicht und schalte deine Mods dafür nicht aus."
				},
				fr: {
					title: "Le serveur a perdu sa liaison avec Steam",
					whatHappened: "Le serveur se ferme quand Steam sur ce PC se ferme, redémarre, se met à jour ou se déconnecte pendant qu'il tourne.",
					whatToDo: "Garde Steam ouvert et connecté, puis clique de nouveau sur Démarrer le serveur. Si ça recommence juste quand tu fermes ton propre jeu sur ce PC, utilise Envoyer mes journaux.",
					whatNotToDo: "Ne déplace pas Bannerlord Coop et ne désactive pas tes mods pour ça."
				},
				pt: {
					title: "O servidor perdeu a ligação com o Steam",
					whatHappened: "O servidor fecha quando a Steam neste PC fecha, reinicia, atualiza ou sai da conta enquanto ele roda.",
					whatToDo: "Deixe a Steam aberta e conectada, depois clique em Iniciar servidor de novo. Se acontecer de novo bem quando você fecha seu próprio jogo neste PC, use Enviar meus logs.",
					whatNotToDo: "Não mova o Bannerlord Coop nem desligue seus mods por causa disso."
				},
				ru: {
					title: "Сервер потерял связь со Steam",
					whatHappened: "Сервер закрывается, когда Steam на этом ПК закрывается, перезапускается, обновляется или выходит из аккаунта, пока сервер работает.",
					whatToDo: "Держи Steam открытым и с входом в аккаунт, потом снова нажми Запустить сервер. Если это повторится ровно когда ты закрываешь свою игру на этом ПК, используй Отправить мои логи.",
					whatNotToDo: "Не перемещай Bannerlord Coop и не выключай моды из за этого."
				},
				tr: {
					title: "Sunucu Steam ile bağlantısını kaybetti",
					whatHappened: "Sunucu çalışırken bu bilgisayardaki Steam kapanır, yeniden başlar, güncellenir ya da oturumu kapatırsa sunucu da kapanır.",
					whatToDo: "Steam'i açık ve oturumu açık tut, sonra Sunucuyu başlat düğmesine tekrar bas. Bu bilgisayarda kendi oyununu kapattığın anda yine olursa Günlüklerimi gönder'i kullan.",
					whatNotToDo: "Bunun için Bannerlord Coop'u taşıma ve modlarını kapatma."
				},
				ja: {
					title: "サーバーが Steam とのつながりを失いました",
					whatHappened: "サーバーの実行中にこの PC の Steam が閉じる、再起動する、更新する、またはサインアウトすると、サーバーも終了します。",
					whatToDo: "Steam を開いてサインインしたままにして、「サーバーを起動」をもう一度押してください。この PC で自分のゲームを閉じたときにまた起きるなら、「ログを送信」を使ってください。",
					whatNotToDo: "これで Bannerlord Coop を移動したり MOD をオフにしたりしないでください。"
				},
				ko: {
					title: "서버가 Steam과의 연결을 잃었어요",
					whatHappened: "서버가 실행 중일 때 이 PC의 Steam이 닫히거나 다시 시작되거나 업데이트되거나 로그아웃되면 서버도 종료돼요.",
					whatToDo: "Steam을 열고 로그인한 상태로 둔 다음 ‘서버 시작’을 다시 누르세요. 이 PC에서 내 게임을 닫을 때 또 생기면 ‘내 로그 보내기’를 쓰세요.",
					whatNotToDo: "이 일로 Bannerlord Coop을 옮기거나 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "服务器与 Steam 的连接断开了",
					whatHappened: "服务器运行时，如果这台电脑上的 Steam 关闭、重启、更新或退出登录，服务器也会关闭。",
					whatToDo: "让 Steam 保持打开并登录，然后再次点击“启动服务器”。如果在这台电脑上关闭你自己的游戏时又出现，请使用“发送我的日志”。",
					whatNotToDo: "不要为此移走 Bannerlord Coop 或关闭你的模组。"
				}
			}
		},
		{
			id: "taom-coopcompat-startup-check",
			side: "server",
			tools: ["taom"],
			priority: 90,
			category: "setup",
			match: { any: [{
				file: "hostConsole",
				contains: "pre-serving attestation failed",
				newestOnly: !0
			}, {
				file: "hostConsole",
				contains: "rejected AssertPreServingReady",
				newestOnly: !0
			}] },
			title: "TAOM.CoopCompat stopped the start during its own startup check",
			whatHappened: "TAOM.CoopCompat checks the server before it lets players in. That check failed on this start, so it stopped the server on purpose. The save was not loaded yet, so your save is fine.",
			whatToDo: "Press Start server again. If it keeps stopping the same way, send this report.",
			reportNeeded: !0,
			labels: ["taom-startup-check"],
			translations: {
				ar: {
					title: "أوقف TAOM.CoopCompat التشغيل أثناء فحص البدء الخاص به",
					whatHappened: "يفحص TAOM.CoopCompat الخادم قبل أن يسمح للاعبين بالدخول. فشل هذا الفحص في هذا التشغيل، فأوقف الخادم عمدًا. لم يكن الحفظ قد حُمّل بعد، لذلك حفظك سليم.",
					whatToDo: "اضغط تشغيل الخادم مرة أخرى. إذا استمر في التوقف بالطريقة نفسها، فأرسل هذا التقرير."
				},
				de: {
					title: "TAOM.CoopCompat hat den Start bei seiner eigenen Startprüfung gestoppt",
					whatHappened: "TAOM.CoopCompat prüft den Server, bevor es Spieler hereinlässt. Diese Prüfung ist bei diesem Start fehlgeschlagen, deshalb hat es den Server absichtlich gestoppt. Der Spielstand war noch nicht geladen, also ist dein Spielstand in Ordnung.",
					whatToDo: "Drück erneut auf Server starten. Wenn er immer wieder genauso stoppt, schick diesen Bericht."
				},
				fr: {
					title: "TAOM.CoopCompat a arrêté le démarrage pendant sa propre vérification de démarrage",
					whatHappened: "TAOM.CoopCompat vérifie le serveur avant de laisser entrer les joueurs. Cette vérification a échoué à ce démarrage, donc il a arrêté le serveur exprès. La sauvegarde n'était pas encore chargée, donc ta sauvegarde n'a rien.",
					whatToDo: "Clique à nouveau sur Démarrer le serveur. S'il continue de s'arrêter de la même façon, envoie ce rapport."
				},
				pt: {
					title: "O TAOM.CoopCompat parou a inicialização durante a própria verificação de início",
					whatHappened: "O TAOM.CoopCompat verifica o servidor antes de deixar os jogadores entrarem. Essa verificação falhou nesta inicialização, então ele parou o servidor de propósito. O save ainda não tinha sido carregado, então seu save está bem.",
					whatToDo: "Clique em Iniciar servidor de novo. Se continuar parando do mesmo jeito, envie este relatório."
				},
				ru: {
					title: "TAOM.CoopCompat остановил запуск во время своей проверки при старте",
					whatHappened: "TAOM.CoopCompat проверяет сервер, прежде чем пустить игроков. Эта проверка не прошла при этом запуске, поэтому он намеренно остановил сервер. Сохранение ещё не было загружено, так что с твоим сохранением всё в порядке.",
					whatToDo: "Нажми Запустить сервер ещё раз. Если он и дальше останавливается так же, отправь этот отчёт."
				},
				tr: {
					title: "TAOM.CoopCompat başlatmayı kendi başlangıç denetimi sırasında durdurdu",
					whatHappened: "TAOM.CoopCompat oyuncuları içeri almadan önce sunucuyu denetler. Bu denetim bu başlatmada başarısız oldu, bu yüzden sunucuyu bilerek durdurdu. Kayıt henüz yüklenmemişti, yani kayıt dosyan sağlam.",
					whatToDo: "Sunucuyu başlat düğmesine yeniden bas. Aynı şekilde durmaya devam ederse bu raporu gönder."
				},
				ja: {
					title: "TAOM.CoopCompat が自身の起動チェックで起動を止めました",
					whatHappened: "TAOM.CoopCompat は、プレイヤーを入れる前にサーバーをチェックします。今回の起動ではそのチェックに失敗したため、わざとサーバーを止めました。セーブはまだ読み込まれていないので、セーブには問題ありません。",
					whatToDo: "「サーバーを起動」をもう一度押してください。同じように止まり続ける場合は、このレポートを送ってください。"
				},
				ko: {
					title: "TAOM.CoopCompat이 자체 시작 점검에서 시작을 멈췄어요",
					whatHappened: "TAOM.CoopCompat은 플레이어를 들이기 전에 서버를 점검해요. 이번 시작에서 그 점검이 실패해서 일부러 서버를 멈췄어요. 저장 파일은 아직 불러오기 전이라 문제가 없어요.",
					whatToDo: "‘서버 시작’을 다시 누르세요. 계속 같은 식으로 멈추면 이 보고서를 보내 주세요."
				},
				"zh-CN": {
					title: "TAOM.CoopCompat 在自己的启动检查中停止了启动",
					whatHappened: "TAOM.CoopCompat 会在放玩家进入之前检查服务器。这次启动时检查没有通过，所以它特意停止了服务器。当时还没有加载存档，所以你的存档没有问题。",
					whatToDo: "再次点击“启动服务器”。如果它一直这样停止，请发送这份报告。"
				}
			}
		},
		{
			id: "gpu-create-texture-array",
			side: "both",
			priority: 40,
			category: "setup",
			match: {
				exitCodes: [5],
				all: [{
					file: "rgl",
					contains: "create_texture_array failed",
					newestOnly: !0
				}]
			},
			title: "Graphics error loading the map terrain",
			whatHappened: "Bannerlord could not make a map texture on your graphics card, a problem with the card or its driver, not Coop.",
			whatToDo: "Update your graphics driver from the NVIDIA, AMD or Intel website and try another Terrain quality in the video settings. Avoid Windows Insider builds, and if single player crashes too, it is not Coop.",
			reportNeeded: !1,
			labels: ["gpu"],
			translations: {
				ar: {
					title: "خطأ رسوميات أثناء تحميل تضاريس الخريطة",
					whatHappened: "لم يستطع Bannerlord إنشاء نسيج للخريطة على بطاقة الرسوميات، وهذه مشكلة في البطاقة أو تعريفها وليست في Coop.",
					whatToDo: "حدّث تعريف بطاقة الرسوميات من موقع NVIDIA أو AMD أو Intel وجرّب جودة مختلفة لخيار Terrain في إعدادات الفيديو. تجنب إصدارات Windows Insider، وإذا تعطلت حملة اللعب الفردي أيضًا فالمشكلة ليست في Coop."
				},
				de: {
					title: "Grafikfehler beim Laden des Kartengeländes",
					whatHappened: "Bannerlord konnte keine Kartentextur auf deiner Grafikkarte anlegen, ein Problem der Karte oder ihres Treibers, nicht von Coop.",
					whatToDo: "Aktualisiere deinen Grafiktreiber über die Website von NVIDIA, AMD oder Intel und probier in den Videoeinstellungen eine andere Terrain Qualität. Meide Windows Insider Builds, und wenn auch Einzelspieler abstürzt, liegt es nicht an Coop."
				},
				fr: {
					title: "Erreur graphique au chargement du terrain de la carte",
					whatHappened: "Bannerlord n'a pas pu créer une texture de la carte sur ta carte graphique, un problème de la carte ou de son pilote, pas de Coop.",
					whatToDo: "Mets à jour ton pilote graphique depuis le site de NVIDIA, AMD ou Intel et essaie une autre qualité de Terrain dans les réglages vidéo. Évite les versions Windows Insider, et si le solo plante aussi, ce n'est pas Coop."
				},
				pt: {
					title: "Erro gráfico ao carregar o terreno do mapa",
					whatHappened: "O Bannerlord não conseguiu criar uma textura do mapa na sua placa de vídeo, um problema da placa ou do driver, não do Coop.",
					whatToDo: "Atualize o driver da placa de vídeo pelo site da NVIDIA, AMD ou Intel e tente outra qualidade de Terrain nas configurações de vídeo. Evite versões Windows Insider, e se o single player travar também, não é o Coop."
				},
				ru: {
					title: "Ошибка графики при загрузке ландшафта карты",
					whatHappened: "Bannerlord не смог создать текстуру карты на твоей видеокарте, это проблема видеокарты или её драйвера, а не Coop.",
					whatToDo: "Обнови драйвер видеокарты с сайта NVIDIA, AMD или Intel и попробуй другое качество Terrain в настройках видео. Не используй сборки Windows Insider, а если одиночная игра тоже вылетает, дело не в Coop."
				},
				tr: {
					title: "Harita arazisi yüklenirken grafik hatası",
					whatHappened: "Bannerlord ekran kartında bir harita dokusu oluşturamadı, bu Coop'un değil kartın ya da sürücüsünün sorunu.",
					whatToDo: "Ekran kartı sürücünü NVIDIA, AMD ya da Intel sitesinden güncelle ve video ayarlarında başka bir Terrain kalitesi dene. Windows Insider sürümlerinden kaçın, tek oyunculu da çöküyorsa sorun Coop değil."
				},
				ja: {
					title: "マップの地形を読み込み中のグラフィックスエラー",
					whatHappened: "Bannerlord がグラフィックスカード上にマップのテクスチャを作れなかったのは、Coop ではなくカードかドライバーの問題です。",
					whatToDo: "NVIDIA、AMD、Intel のサイトからグラフィックスドライバーを更新し、ビデオ設定で地形の品質を変えてみてください。Windows Insider ビルドは避け、シングルプレイでも落ちるなら Coop のせいではありません。"
				},
				ko: {
					title: "지도 지형을 불러오는 중 그래픽 오류",
					whatHappened: "Bannerlord가 그래픽 카드에서 지도 텍스처를 만들지 못했는데, Coop이 아니라 카드나 드라이버 문제예요.",
					whatToDo: "NVIDIA, AMD, Intel 웹사이트에서 그래픽 드라이버를 업데이트하고 비디오 설정에서 지형 품질을 바꿔 보세요. Windows Insider 빌드는 피하고, 싱글 플레이에서도 중단된다면 Coop 때문이 아니에요."
				},
				"zh-CN": {
					title: "加载地图地形时出现显卡错误",
					whatHappened: "Bannerlord 无法在你的显卡上创建地图纹理，这是显卡或驱动的问题，不是 Coop 的问题。",
					whatToDo: "到 NVIDIA、AMD 或 Intel 的网站更新显卡驱动，并在视频设置里换一个“地形质量”试试。不要使用 Windows Insider 版本；如果单人游戏也崩溃，那就和 Coop 无关。"
				}
			}
		},
		{
			id: "coop-childbirth-name-null",
			side: "server",
			priority: 90,
			category: "coop-bug",
			match: { any: [
				{
					file: "serverLog",
					contains: "HeroChangeNameData..ctor"
				},
				{
					file: "server",
					contains: "HeroChangeNameData..ctor"
				},
				{
					file: "hostConsole",
					contains: "HeroChangeNameData..ctor"
				}
			] },
			title: "Server crash when a child is born",
			whatHappened: "A child was born and Coop failed to name it on the server, a known Coop crash.",
			whatToDo: "Update the tool to the newest version, then start the server again.",
			whatNotToDo: "Don't load an earlier save to get past it, since the same birth crashes it again.",
			reportNeeded: !1,
			upstream: "https://github.com/Bannerlord-Coop-Team/BannerlordCoop/issues/4104",
			translations: {
				ar: {
					title: "توقف الخادم عند ولادة طفل",
					whatHappened: "وُلد طفل وفشل Coop في تسميته على الخادم، وهذا انهيار معروف في Coop.",
					whatToDo: "حدّث الأداة إلى أحدث إصدار، ثم شغّل الخادم مرة أخرى.",
					whatNotToDo: "لا تحمّل حفظًا أقدم لتتجاوز ذلك، لأن الولادة نفسها ستوقفه مرة أخرى."
				},
				de: {
					title: "Server stürzt ab, wenn ein Kind geboren wird",
					whatHappened: "Ein Kind wurde geboren und Coop konnte ihm auf dem Server keinen Namen geben, ein bekannter Coop Absturz.",
					whatToDo: "Aktualisiere das Tool auf die neueste Version und starte dann den Server neu.",
					whatNotToDo: "Lade keinen älteren Spielstand, um daran vorbeizukommen, denn dieselbe Geburt lässt ihn wieder abstürzen."
				},
				fr: {
					title: "Le serveur plante quand un enfant naît",
					whatHappened: "Un enfant est né et Coop n'a pas réussi à lui donner un nom sur le serveur, un plantage connu de Coop.",
					whatToDo: "Mets l'outil à jour vers la dernière version, puis relance le serveur.",
					whatNotToDo: "Ne charge pas une sauvegarde plus ancienne pour passer ce moment, car la même naissance la fera planter à nouveau."
				},
				pt: {
					title: "O servidor cai quando nasce uma criança",
					whatHappened: "Uma criança nasceu e o Coop não conseguiu dar um nome a ela no servidor, um crash conhecido do Coop.",
					whatToDo: "Atualize a ferramenta para a versão mais nova e depois inicie o servidor de novo.",
					whatNotToDo: "Não carregue um save mais antigo para passar disso, porque o mesmo nascimento trava ele de novo."
				},
				ru: {
					title: "Сервер падает при рождении ребёнка",
					whatHappened: "Родился ребёнок, и Coop не смог дать ему имя на сервере, это известный вылет Coop.",
					whatToDo: "Обнови программу до новейшей версии, потом снова запусти сервер.",
					whatNotToDo: "Не загружай более раннее сохранение, чтобы обойти это, потому что то же рождение уронит его снова."
				},
				tr: {
					title: "Bir çocuk doğduğunda sunucu çöküyor",
					whatHappened: "Bir çocuk doğdu ve Coop sunucuda ona isim veremedi, bu bilinen bir Coop çökmesi.",
					whatToDo: "Aracı en yeni sürüme güncelle, sonra sunucuyu yeniden başlat.",
					whatNotToDo: "Bunu geçmek için daha eski bir kayıt yükleme, çünkü aynı doğum onu yine çökertir."
				},
				ja: {
					title: "子どもが生まれるとサーバーが落ちます",
					whatHappened: "子どもが生まれたときに Coop がサーバーで名前を付けられずに落ちる、既知の Coop のクラッシュです。",
					whatToDo: "ツールを最新版に更新してから、サーバーをもう一度起動してください。",
					whatNotToDo: "同じ出産でまた落ちるので、回避のために前のセーブを読み込まないでください。"
				},
				ko: {
					title: "아이가 태어날 때 서버가 중단돼요",
					whatHappened: "아이가 태어났는데 Coop이 서버에서 이름을 붙이지 못한, 알려진 Coop 충돌이에요.",
					whatToDo: "도구를 최신 버전으로 업데이트한 다음 서버를 다시 시작하세요.",
					whatNotToDo: "같은 출산 때문에 또 중단되니, 피하려고 이전 저장 파일을 불러오지 마세요."
				},
				"zh-CN": {
					title: "孩子出生时服务器崩溃",
					whatHappened: "战役中有孩子出生，Coop 在服务器上没能给孩子起名，这是 Coop 已知的崩溃。",
					whatToDo: "把工具更新到最新版本，然后再次启动服务器。",
					whatNotToDo: "不要为了绕过它而加载更早的存档，同一次出生还会让它再次崩溃。"
				}
			}
		},
		{
			id: "coop-empty-clan-banner-load",
			side: "server",
			priority: 85,
			category: "coop-bug",
			tools: [
				"taom",
				"be",
				"rot"
			],
			match: { any: [
				{
					file: "serverLog",
					contains: "Banner.ChangeBackgroundColor"
				},
				{
					file: "server",
					contains: "Banner.ChangeBackgroundColor"
				},
				{
					file: "hostConsole",
					contains: "Banner.ChangeBackgroundColor"
				}
			] },
			title: "Save won't load because a clan has an empty banner",
			whatHappened: "A clan lost its banner in the campaign, for example when it left a kingdom, and the world was saved like that. Now the server stops every time it loads this save. This is a known Coop bug.",
			whatToDo: "In the Server Tool click Restore save backup on the Modules page and pick an automatic backup of this save from before the problem started. You lose the play since that backup, but the campaign comes back.",
			whatNotToDo: "Don't delete the save or change your mod list for this. It won't fix the banner.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "لا يمكن تحميل الحفظ لأن لعشيرة رايةً فارغة",
					whatHappened: "فقدت عشيرة رايتها في الحملة، مثلًا عندما غادرت مملكة، وحُفظ العالم على هذا الحال. الآن يتوقف الخادم في كل مرة يحمّل فيها هذا الحفظ. هذا خطأ معروف في Coop.",
					whatToDo: "في أداة الخادم انقر استعادة نسخة الحفظ واختر نسخة احتياطية تلقائية لهذا الحفظ من قبل بدء المشكلة. ستخسر ما لعبته بعد تلك النسخة، لكن الحملة تعود.",
					whatNotToDo: "لا تحذف الحفظ ولا تغيّر قائمة التعديلات من أجل هذا. لن يصلح ذلك الراية."
				},
				de: {
					title: "Spielstand lädt nicht, weil ein Clan ein leeres Banner hat",
					whatHappened: "Ein Clan hat in der Kampagne sein Banner verloren, zum Beispiel als er ein Königreich verlassen hat, und die Welt wurde so gespeichert. Jetzt hält der Server jedes Mal an, wenn er diesen Spielstand lädt. Das ist ein bekannter Coop Fehler.",
					whatToDo: "Hol im Server Tool auf der Seite Module eine automatische Sicherung dieses Spielstands von vor dem Problem zurück. Du verlierst das Spiel seit dieser Sicherung, aber die Kampagne kommt zurück.",
					whatNotToDo: "Lösche den Spielstand nicht und ändere deshalb nicht deine Modliste. Das repariert das Banner nicht."
				},
				fr: {
					title: "La sauvegarde ne charge pas car un clan a une bannière vide",
					whatHappened: "Un clan a perdu sa bannière dans la campagne, par exemple en quittant un royaume, et le monde a été sauvegardé ainsi. Maintenant le serveur s'arrête à chaque chargement de cette sauvegarde. C'est un bug connu de Coop.",
					whatToDo: "Dans l'outil serveur, clique sur Restaurer une copie de sauvegarde et choisis une sauvegarde automatique de cette partie d'avant le problème. Tu perds ce que tu as joué depuis, mais la campagne revient.",
					whatNotToDo: "Ne supprime pas la sauvegarde et ne change pas ta liste de mods pour ça. Ça ne répare pas la bannière."
				},
				pt: {
					title: "O save não carrega porque um clã tem um estandarte vazio",
					whatHappened: "Um clã perdeu o estandarte na campanha, por exemplo ao sair de um reino, e o mundo foi salvo assim. Agora o servidor para toda vez que carrega este save. Este é um bug conhecido do Coop.",
					whatToDo: "Na ferramenta do servidor clique em Restaurar cópia do save e escolha um backup automático deste save de antes do problema. Você perde o que jogou depois desse backup, mas a campanha volta.",
					whatNotToDo: "Não apague o save nem mude sua lista de mods por isso. Isso não conserta o estandarte."
				},
				ru: {
					title: "Сохранение не загружается, потому что у клана пустое знамя",
					whatHappened: "Клан потерял знамя в кампании, например когда покинул королевство, и мир был сохранён в таком виде. Теперь сервер останавливается каждый раз, когда загружает это сохранение. Это известная ошибка Coop.",
					whatToDo: "В инструменте сервера нажми «Вернуть копию сохранения» и выбери автоматическую копию этого сохранения, сделанную до проблемы. Ты потеряешь игру после этой копии, но кампания вернётся.",
					whatNotToDo: "Не удаляй сохранение и не меняй список модов ради этого. Это не исправит знамя."
				},
				tr: {
					title: "Bir klanın sancağı boş olduğu için kayıt yüklenmiyor",
					whatHappened: "Bir klan seferde sancağını kaybetti, örneğin bir krallıktan ayrıldığında, ve dünya bu hâliyle kaydedildi. Artık sunucu bu kaydı her yüklediğinde duruyor. Bu bilinen bir Coop hatası.",
					whatToDo: "Sunucu aracında Kayıt yedeğini geri yükle düğmesine tıkla ve bu kaydın sorundan önceki otomatik bir yedeğini seç. O yedekten sonra oynadıklarını kaybedersin ama sefer geri gelir.",
					whatNotToDo: "Bunun için kaydı silme ya da mod listeni değiştirme. Bu sancağı düzeltmez."
				},
				ja: {
					title: "クランの旗が空のため、セーブが読み込めません",
					whatHappened: "キャンペーンであるクランが旗を失い（たとえば王国を離れたとき）、その状態のまま世界が保存されました。今は、このセーブを読み込むたびにサーバーが止まります。Coop の既知のバグです。",
					whatToDo: "Server Tool の「モジュール」ページで「セーブのバックアップを復元」を押し、問題が始まる前に作られたこのセーブの自動バックアップを選んでください。そのバックアップ以降のプレイは失われますが、キャンペーンは戻ります。",
					whatNotToDo: "これでセーブを削除したり MOD リストを変えたりしないでください。旗は直りません。"
				},
				ko: {
					title: "클랜 깃발이 비어 있어서 저장 파일이 불러와지지 않아요",
					whatHappened: "캠페인에서 어떤 클랜이 깃발을 잃었어요. 예를 들어 왕국을 떠날 때요. 그리고 세계가 그 상태로 저장됐어요. 이제 이 저장 파일을 불러올 때마다 서버가 멈춰요. Coop의 알려진 버그예요.",
					whatToDo: "Server Tool의 ‘모드’ 페이지에서 ‘저장 파일 백업 복원’을 누르고, 문제가 시작되기 전에 만들어진 이 저장 파일의 자동 백업을 고르세요. 그 백업 이후에 플레이한 내용은 사라지지만 캠페인은 돌아와요.",
					whatNotToDo: "이 일로 저장 파일을 지우거나 모드 목록을 바꾸지 마세요. 깃발은 고쳐지지 않아요."
				},
				"zh-CN": {
					title: "因为某个氏族的旗帜为空，存档无法加载",
					whatHappened: "战役中有一个氏族丢失了旗帜，比如它离开王国的时候，而世界就这样被保存了下来。现在服务器每次加载这个存档都会停止。这是 Coop 已知的问题。",
					whatToDo: "在 Server Tool 的“模块”页面点击“还原存档备份”，选一个问题出现之前的、这个存档的自动备份。从那个备份之后玩的进度会丢失，但战役可以恢复。",
					whatNotToDo: "不要为此删除存档或更改模组列表。这些都无法修复旗帜。"
				}
			}
		},
		{
			id: "coop-workshop-server-native-missing",
			side: "server",
			tools: ["coop", "ad1259"],
			priority: 85,
			category: "setup",
			match: { all: [{
				file: "hostConsole",
				contains: "Required core module descriptor is missing",
				newestOnly: !0,
				tail: 60
			}, {
				file: "hostConsole",
				contains: "3770450698\\DedicatedServer",
				newestOnly: !0,
				tail: 60
			}] },
			title: "The Coop server download is missing files",
			whatHappened: "The server didn't start because a file is missing from the Coop server folder Steam downloaded.",
			whatToDo: "Close the Server Tool. In Steam click Unsubscribe on the Bannerlord Coop Workshop page, wait until it is removed, then click Subscribe and start the server after the download.",
			whatNotToDo: "Don't copy files from your own Bannerlord folder into the Coop server folder.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "ملفات ناقصة في تنزيل خادم Coop",
					whatHappened: "لم يبدأ الخادم لأن ملفًا ناقص في مجلد خادم Coop الذي نزّله Steam.",
					whatToDo: "أغلق أداة الخادم. في Steam انقر إلغاء الاشتراك في صفحة Bannerlord Coop في الورشة، وانتظر حتى يُحذف، ثم انقر اشتراك وشغّل الخادم بعد اكتمال التنزيل.",
					whatNotToDo: "لا تنسخ ملفات من مجلد Bannerlord الخاص بك إلى مجلد خادم Coop."
				},
				de: {
					title: "Im Coop Server Download fehlen Dateien",
					whatHappened: "Der Server ist nicht gestartet, weil eine Datei im Coop Server Ordner fehlt, den Steam heruntergeladen hat.",
					whatToDo: "Schließ das Server Tool. Klick in Steam auf der Workshop Seite von Bannerlord Coop auf Abonnement entfernen, warte, bis es weg ist, klick dann auf Abonnieren und starte den Server nach dem Download.",
					whatNotToDo: "Kopier keine Dateien aus deinem eigenen Bannerlord Ordner in den Coop Server Ordner."
				},
				fr: {
					title: "Il manque des fichiers au serveur Coop téléchargé",
					whatHappened: "Le serveur n'a pas démarré parce qu'un fichier manque dans le dossier du serveur Coop que Steam a téléchargé.",
					whatToDo: "Ferme l'outil serveur. Dans Steam, clique sur Se désabonner sur la page Workshop de Bannerlord Coop, attends qu'il soit supprimé, puis clique sur S'abonner et lance le serveur après le téléchargement.",
					whatNotToDo: "Ne copie pas de fichiers de ton propre dossier Bannerlord dans le dossier du serveur Coop."
				},
				pt: {
					title: "Faltam arquivos no download do servidor do Coop",
					whatHappened: "O servidor não iniciou porque falta um arquivo na pasta do servidor do Coop que a Steam baixou.",
					whatToDo: "Feche a ferramenta do servidor. Na Steam, clique em Cancelar inscrição na página do Bannerlord Coop na Oficina, espere ele sumir, depois clique em Inscrever e inicie o servidor após o download.",
					whatNotToDo: "Não copie arquivos da sua própria pasta do Bannerlord para a pasta do servidor do Coop."
				},
				ru: {
					title: "В загрузке сервера Coop не хватает файлов",
					whatHappened: "Сервер не запустился, потому что в папке сервера Coop, которую скачал Steam, не хватает файла.",
					whatToDo: "Закрой инструмент сервера. В Steam нажми Отписаться на странице Bannerlord Coop в Мастерской, подожди удаления, потом нажми Подписаться и запусти сервер после загрузки.",
					whatNotToDo: "Не копируй файлы из своей папки Bannerlord в папку сервера Coop."
				},
				tr: {
					title: "Coop sunucu indirmesinde dosyalar eksik",
					whatHappened: "Sunucu başlamadı, çünkü Steam'in indirdiği Coop sunucu klasöründe bir dosya eksik.",
					whatToDo: "Sunucu aracını kapat. Steam'de Bannerlord Coop'un Atölye sayfasında Abonelikten çık'a tıkla, kaldırılmasını bekle, sonra Abone ol'a tıkla ve indirme bitince sunucuyu başlat.",
					whatNotToDo: "Kendi Bannerlord klasöründen Coop sunucu klasörüne dosya kopyalama."
				},
				ja: {
					title: "Coop サーバーのダウンロードにファイルが足りません",
					whatHappened: "Steam がダウンロードした Coop サーバーフォルダーにファイルが足りないため、サーバーが起動しませんでした。",
					whatToDo: "Server Tool を閉じてください。Steam で Bannerlord Coop の Workshop ページの「サブスクライブ解除」を押し、削除を待ってから「サブスクライブ」を押して、ダウンロード後にサーバーを起動してください。",
					whatNotToDo: "自分の Bannerlord フォルダーから Coop サーバーフォルダーにファイルをコピーしないでください。"
				},
				ko: {
					title: "Coop 서버 다운로드에 파일이 빠졌어요",
					whatHappened: "Steam이 받은 Coop 서버 폴더에 파일이 빠져서 서버가 시작되지 않았어요.",
					whatToDo: "Server Tool을 닫으세요. Steam의 Bannerlord Coop Workshop 페이지에서 ‘구독 취소’를 누르고 지워질 때까지 기다린 다음, ‘구독’을 누르고 다운로드가 끝나면 서버를 시작하세요.",
					whatNotToDo: "내 Bannerlord 폴더의 파일을 Coop 서버 폴더에 복사하지 마세요."
				},
				"zh-CN": {
					title: "Coop 服务器下载缺少文件",
					whatHappened: "Steam 下载的 Coop 服务器文件夹里缺少一个文件，所以服务器没有启动。",
					whatToDo: "关闭 Server Tool。在 Steam 的 Bannerlord Coop Workshop 页面点击“取消订阅”，等它被移除后点击“订阅”，下载完成后再启动服务器。",
					whatNotToDo: "不要把你自己 Bannerlord 文件夹里的文件复制到 Coop 服务器文件夹。"
				}
			}
		},
		{
			id: "coop-old-mylittlewarband",
			side: "server",
			tools: ["coop"],
			priority: 85,
			category: "mod-mismatch",
			match: { any: [
				{
					file: "hostConsole",
					regex: "\\[MyLittleWarband\\] (?:patch|finalizer) failed: .*MBCharacterSkills\\.get_Skills\\(\\)",
					newestOnly: !0
				},
				{
					file: "server",
					regex: "\\[MyLittleWarband\\] (?:patch|finalizer) failed: .*MBCharacterSkills\\.get_Skills\\(\\)"
				},
				{
					file: "serverLog",
					regex: "\\[MyLittleWarband\\] (?:patch|finalizer) failed: .*MBCharacterSkills\\.get_Skills\\(\\)",
					newestOnly: !0
				}
			] },
			title: "This My Little Warband is too old",
			whatHappened: "My Little Warband 1.2.7 from December 2023 calls game code this Bannerlord no longer has, so the server stopped.",
			whatToDo: "Use MrGangGang's My Little Warband (Workshop 3627538517) with CoopModPatch on the server and every player, and put it in the server's mod list. Unsubscribe from the old one (Workshop 2892150920), or delete its Modules folder if it came from Nexus, then start the server again.",
			whatNotToDo: "Don't resubscribe to or reinstall the old 1.2.7.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "نسخة My Little Warband هذه قديمة جدًا",
					whatHappened: "تستدعي My Little Warband 1.2.7 من ديسمبر 2023 شيفرة لم تعد موجودة في Bannerlord الحالية، لذلك توقف الخادم.",
					whatToDo: "استخدم My Little Warband من MrGangGang (Workshop 3627538517) مع CoopModPatch على الخادم وعند كل لاعب، وأضفها إلى قائمة تعديلات الخادم. ألغِ الاشتراك في النسخة القديمة (Workshop 2892150920)، أو احذف مجلدها في Modules إن كانت من Nexus، ثم شغّل الخادم مرة أخرى.",
					whatNotToDo: "لا تشترك من جديد في النسخة القديمة 1.2.7 ولا تُعد تثبيتها."
				},
				de: {
					title: "Dieses My Little Warband ist zu alt",
					whatHappened: "My Little Warband 1.2.7 von Dezember 2023 ruft Spielcode auf, den das aktuelle Bannerlord nicht mehr hat, deshalb hat der Server angehalten.",
					whatToDo: "Nimm MrGangGangs My Little Warband (Workshop 3627538517) mit CoopModPatch auf dem Server und bei jedem Spieler und setz es in die Modliste des Servers. Beende das Abo der alten Version (Workshop 2892150920) oder lösche ihren Ordner in Modules, wenn sie von Nexus ist, und starte dann den Server neu.",
					whatNotToDo: "Abonnier die alte 1.2.7 nicht erneut und installier sie nicht neu."
				},
				fr: {
					title: "Ce My Little Warband est trop ancien",
					whatHappened: "My Little Warband 1.2.7 de décembre 2023 appelle du code que le Bannerlord actuel n'a plus, donc le serveur s'est arrêté.",
					whatToDo: "Utilise le My Little Warband de MrGangGang (Workshop 3627538517) avec CoopModPatch sur le serveur et chez chaque joueur, et ajoute My Little Warband à la liste de mods du serveur. Annule ton abonnement à l'ancien (Workshop 2892150920), ou supprime son dossier dans Modules s'il vient de Nexus, puis relance le serveur.",
					whatNotToDo: "Ne te réabonne pas à l'ancien 1.2.7 et ne le réinstalle pas."
				},
				pt: {
					title: "Este My Little Warband é velho demais",
					whatHappened: "O My Little Warband 1.2.7 de dezembro de 2023 chama código do jogo que o Bannerlord atual não tem mais, então o servidor parou.",
					whatToDo: "Use o My Little Warband do MrGangGang (Workshop 3627538517) com o CoopModPatch no servidor e em todos os jogadores, e coloque ele na lista de mods do servidor. Cancele a inscrição no antigo (Workshop 2892150920), ou apague a pasta dele em Modules se veio da Nexus, depois inicie o servidor de novo.",
					whatNotToDo: "Não se inscreva de novo nem reinstale o antigo 1.2.7."
				},
				ru: {
					title: "Эта версия My Little Warband слишком старая",
					whatHappened: "My Little Warband 1.2.7 от декабря 2023 года вызывает код, которого в текущей Bannerlord больше нет, поэтому сервер остановился.",
					whatToDo: "Используй My Little Warband от MrGangGang (Workshop 3627538517) вместе с CoopModPatch на сервере и у каждого игрока и добавь его в список модов сервера. Отпишись от старого (Workshop 2892150920) или удали его папку в Modules, если он с Nexus, потом снова запусти сервер.",
					whatNotToDo: "Не подписывайся снова на старую 1.2.7 и не переустанавливай её."
				},
				tr: {
					title: "Bu My Little Warband çok eski",
					whatHappened: "Aralık 2023 tarihli My Little Warband 1.2.7, güncel Bannerlord'da artık olmayan oyun kodunu çağırıyor, bu yüzden sunucu durdu.",
					whatToDo: "MrGangGang'in My Little Warband'ını (Workshop 3627538517) CoopModPatch ile sunucuda ve her oyuncuda kullan ve sunucunun mod listesine ekle. Eskisinin (Workshop 2892150920) aboneliğini iptal et ya da Nexus'tan aldıysan Modules içindeki klasörünü sil, sonra sunucuyu yeniden başlat.",
					whatNotToDo: "Eski 1.2.7'ye yeniden abone olma ve onu yeniden kurma."
				},
				ja: {
					title: "この My Little Warband は古すぎます",
					whatHappened: "2023 年 12 月の My Little Warband 1.2.7 は今の Bannerlord にないゲームコードを呼び出すため、サーバーが止まりました。",
					whatToDo: "サーバーと全プレイヤーで、MrGangGang 版 My Little Warband（Workshop 3627538517）を CoopModPatch と一緒に使い、サーバーの MOD リストに入れてください。古いもの（Workshop 2892150920）はサブスクライブ解除するか、Nexus から入れた場合は Modules のフォルダーを削除してから、サーバーをもう一度起動してください。",
					whatNotToDo: "古い 1.2.7 をもう一度サブスクライブしたり再インストールしたりしないでください。"
				},
				ko: {
					title: "이 My Little Warband는 너무 오래됐어요",
					whatHappened: "2023년 12월의 My Little Warband 1.2.7은 지금 Bannerlord에 없는 게임 코드를 호출해서 서버가 멈췄어요.",
					whatToDo: "서버와 모든 플레이어가 MrGangGang의 My Little Warband(Workshop 3627538517)를 CoopModPatch와 함께 쓰고, 서버의 모드 목록에 넣으세요. 옛 버전(Workshop 2892150920)은 구독을 취소하거나 Nexus에서 받았다면 Modules 안의 폴더를 지운 다음 서버를 다시 시작하세요.",
					whatNotToDo: "옛 1.2.7을 다시 구독하거나 다시 설치하지 마세요."
				},
				"zh-CN": {
					title: "这个 My Little Warband 版本太旧了",
					whatHappened: "2023 年 12 月的 My Little Warband 1.2.7 调用了当前 Bannerlord 已经没有的游戏代码，所以服务器停止了。",
					whatToDo: "服务器和所有玩家都改用 MrGangGang 的 My Little Warband（Workshop 3627538517）并搭配 CoopModPatch，再把它加入服务器的模组列表。取消订阅旧版本（Workshop 2892150920），如果是从 Nexus 下载的就删除它在 Modules 里的文件夹，然后再次启动服务器。",
					whatNotToDo: "不要重新订阅或重新安装旧的 1.2.7。"
				}
			}
		},
		{
			id: "coop-workshop-server-template-missing",
			side: "server",
			tools: ["coop", "ad1259"],
			priority: 85,
			category: "setup",
			match: { all: [{
				file: "server",
				contains: "The fresh-campaign template is missing",
				tail: 60
			}, {
				file: "server",
				contains: "3770450698\\DedicatedServer",
				tail: 60
			}] },
			title: "The new campaign file is missing",
			whatHappened: "A new campaign can't start because default_new_game.sav is missing from the Coop server folder, but your existing campaigns are fine.",
			whatToDo: "Close the Server Tool. In Steam click Unsubscribe on the Bannerlord Coop Workshop page, wait until it is removed, then click Subscribe and make the new campaign again after the download. If your antivirus quarantined default_new_game.sav, restoring it works too.",
			whatNotToDo: "Don't copy save files into the server folders by hand.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "ملف الحملة الجديدة مفقود",
					whatHappened: "لا يمكن بدء حملة جديدة لأن default_new_game.sav مفقود من مجلد خادم Coop، لكن حملاتك الحالية سليمة.",
					whatToDo: "أغلق أداة الخادم. في Steam انقر إلغاء الاشتراك في صفحة Bannerlord Coop في الورشة، وانتظر حتى يُحذف، ثم انقر اشتراك واصنع الحملة الجديدة مرة أخرى بعد التنزيل. إذا عزل برنامج مكافحة الفيروسات default_new_game.sav، فاستعادته تنفع أيضًا.",
					whatNotToDo: "لا تنسخ ملفات الحفظ إلى مجلدات الخادم يدويًا."
				},
				de: {
					title: "Die Datei für neue Kampagnen fehlt",
					whatHappened: "Eine neue Kampagne kann nicht starten, weil default_new_game.sav im Coop Server Ordner fehlt, aber deine bestehenden Kampagnen sind in Ordnung.",
					whatToDo: "Schließ das Server Tool. Klick in Steam auf der Workshop Seite von Bannerlord Coop auf Abonnement entfernen, warte, bis es weg ist, klick dann auf Abonnieren und leg die neue Kampagne nach dem Download noch einmal an. Wenn dein Virenscanner default_new_game.sav in Quarantäne verschoben hat, hilft es auch, die Datei wiederherzustellen.",
					whatNotToDo: "Kopier keine Spielstände von Hand in die Serverordner."
				},
				fr: {
					title: "Le fichier de nouvelle campagne manque",
					whatHappened: "Une nouvelle campagne ne peut pas démarrer parce que default_new_game.sav manque dans le dossier du serveur Coop, mais tes campagnes existantes vont bien.",
					whatToDo: "Ferme l'outil serveur. Dans Steam, clique sur Se désabonner sur la page Workshop de Bannerlord Coop, attends qu'il soit supprimé, puis clique sur S'abonner et refais la nouvelle campagne après le téléchargement. Si ton antivirus a mis default_new_game.sav en quarantaine, le restaurer marche aussi.",
					whatNotToDo: "Ne copie pas de fichiers de sauvegarde à la main dans les dossiers du serveur."
				},
				pt: {
					title: "Falta o arquivo de campanha nova",
					whatHappened: "Uma campanha nova não pode começar porque falta o default_new_game.sav na pasta do servidor do Coop, mas suas campanhas existentes estão bem.",
					whatToDo: "Feche a ferramenta do servidor. Na Steam, clique em Cancelar inscrição na página do Bannerlord Coop na Oficina, espere ele sumir, depois clique em Inscrever e crie a campanha nova de novo após o download. Se o seu antivírus colocou o default_new_game.sav em quarentena, restaurar o arquivo também resolve.",
					whatNotToDo: "Não copie arquivos de save para as pastas do servidor na mão."
				},
				ru: {
					title: "Нет файла для новой кампании",
					whatHappened: "Новая кампания не может начаться, потому что в папке сервера Coop нет default_new_game.sav, но твои существующие кампании в порядке.",
					whatToDo: "Закрой инструмент сервера. В Steam нажми Отписаться на странице Bannerlord Coop в Мастерской, подожди удаления, потом нажми Подписаться и после загрузки снова создай новую кампанию. Если антивирус поместил default_new_game.sav в карантин, можно и просто восстановить его.",
					whatNotToDo: "Не копируй файлы сохранений в папки сервера вручную."
				},
				tr: {
					title: "Yeni sefer dosyası eksik",
					whatHappened: "Coop sunucu klasöründe default_new_game.sav eksik olduğu için yeni bir sefer başlayamıyor, ama mevcut seferlerin sağlam.",
					whatToDo: "Sunucu aracını kapat. Steam'de Bannerlord Coop'un Atölye sayfasında Abonelikten çık'a tıkla, kaldırılmasını bekle, sonra Abone ol'a tıkla ve indirme bitince yeni seferi tekrar oluştur. Antivirüsün default_new_game.sav dosyasını karantinaya aldıysa, onu geri yüklemek de işe yarar.",
					whatNotToDo: "Kayıt dosyalarını sunucu klasörlerine elle kopyalama."
				},
				ja: {
					title: "新しいキャンペーン用のファイルがありません",
					whatHappened: "Coop サーバーフォルダーに default_new_game.sav がないため新しいキャンペーンを始められませんが、既存のキャンペーンは無事です。",
					whatToDo: "Server Tool を閉じてください。Steam で Bannerlord Coop の Workshop ページの「サブスクライブ解除」を押し、削除を待ってから「サブスクライブ」を押して、ダウンロード後に新しいキャンペーンをもう一度作ってください。ウイルス対策ソフトが default_new_game.sav を隔離していたなら、復元しても直ります。",
					whatNotToDo: "セーブファイルを手でサーバーのフォルダーにコピーしないでください。"
				},
				ko: {
					title: "새 캠페인 파일이 없어요",
					whatHappened: "Coop 서버 폴더에 default_new_game.sav가 없어서 새 캠페인을 시작할 수 없지만, 기존 캠페인은 괜찮아요.",
					whatToDo: "Server Tool을 닫으세요. Steam의 Bannerlord Coop Workshop 페이지에서 ‘구독 취소’를 누르고 지워질 때까지 기다린 다음, ‘구독’을 누르고 다운로드가 끝나면 새 캠페인을 다시 만드세요. 백신이 default_new_game.sav를 격리했다면 복원해도 돼요.",
					whatNotToDo: "저장 파일을 서버 폴더에 직접 복사하지 마세요."
				},
				"zh-CN": {
					title: "缺少新战役文件",
					whatHappened: "Coop 服务器文件夹里缺少 default_new_game.sav，所以无法开始新战役，但你现有的战役没有问题。",
					whatToDo: "关闭 Server Tool。在 Steam 的 Bannerlord Coop Workshop 页面点击“取消订阅”，等它被移除后点击“订阅”，下载完成后重新创建新战役。如果杀毒软件隔离了 default_new_game.sav，把它恢复也可以。",
					whatNotToDo: "不要手动把存档文件复制到服务器文件夹里。"
				}
			}
		},
		{
			id: "coop-ds-mapmod-distance-cache",
			side: "server",
			tools: ["coop"],
			priority: 85,
			category: "coop-bug",
			match: {
				exitCodes: [-532462766],
				all: [{
					file: "server",
					regex: "Main_map read OK, navmesh CRC=(?!1465536726(?!\\d))\\d+",
					tail: 15
				}, {
					file: "server",
					regex: "(?i)SandBox[\\\\/]+ModuleData[\\\\/]+DistanceCaches[\\\\/]+settlements_distance_cache_Default\\.bin",
					tail: 15
				}],
				none: [
					{ module: "DedicatedServer.AD1259CoopCompat" },
					{ module: "BurningEmpires.CoopCompat" },
					{ module: "MoreNationsRemastered" },
					{
						file: "server",
						contains: "campaign map from"
					}
				]
			},
			title: "New campaign on a map mod crashes the server",
			whatHappened: "The Coop server used the travel data of the Vanilla map with your map mod's map, and they don't fit.",
			whatToDo: "Until Coop fixes it, pick Vanilla campaign Map as the Campaign map on the Saves page and start a new campaign, or keep the map mod off.",
			whatNotToDo: "Don't delete the save or reinstall the map mod for this.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "حملة جديدة على تعديل خريطة توقف الخادم",
					whatHappened: "استخدم خادم Coop بيانات التنقل الخاصة بالخريطة الأصلية مع خريطة تعديلك، وهي لا تناسبها.",
					whatToDo: "إلى أن يصلح Coop هذا، اختر خريطة الحملة الأصلية في خريطة الحملة في صفحة ملفات الحفظ وابدأ حملة جديدة، أو أبقِ تعديل الخريطة متوقفًا.",
					whatNotToDo: "لا تحذف الحفظ ولا تُعد تثبيت تعديل الخريطة لهذا السبب."
				},
				de: {
					title: "Eine neue Kampagne mit einem Karten Mod lässt den Server abstürzen",
					whatHappened: "Der Coop Server hat die Reisedaten der Vanilla Karte mit der Karte deines Karten Mods benutzt, und die passen nicht zusammen.",
					whatToDo: "Bis Coop das behebt, wähle auf der Seite Speicherstände bei Kampagnenkarte die Vanilla Kampagnenkarte und starte eine neue Kampagne, oder lass den Karten Mod aus.",
					whatNotToDo: "Lösche den Spielstand nicht und installiere den Karten Mod dafür nicht neu."
				},
				fr: {
					title: "Une nouvelle campagne sur un mod de carte fait planter le serveur",
					whatHappened: "Le serveur Coop a utilisé les données de trajet de la carte vanilla avec la carte de ton mod, et elles ne correspondent pas.",
					whatToDo: "En attendant que Coop le corrige, choisis Carte de campagne vanilla dans Carte de campagne sur la page Sauvegardes et démarre une nouvelle campagne, ou laisse le mod de carte désactivé.",
					whatNotToDo: "Ne supprime pas la sauvegarde et ne réinstalle pas le mod de carte pour ça."
				},
				pt: {
					title: "Uma campanha nova em um mod de mapa derruba o servidor",
					whatHappened: "O servidor do Coop usou os dados de viagem do mapa vanilla com o mapa do seu mod, e eles não combinam.",
					whatToDo: "Até o Coop corrigir isso, escolha Mapa de campanha vanilla em Mapa da campanha na página Saves e comece uma campanha nova, ou deixe o mod de mapa desligado.",
					whatNotToDo: "Não apague o save nem reinstale o mod de mapa por causa disso."
				},
				ru: {
					title: "Новая кампания на моде карты роняет сервер",
					whatHappened: "Сервер Coop использовал данные о путях ванильной карты вместе с картой твоего мода, а они не подходят.",
					whatToDo: "Пока Coop это не исправит, выбери Ванильная карта кампании в поле Карта кампании на странице Сохранения и начни новую кампанию, или держи мод карты выключенным.",
					whatNotToDo: "Не удаляй сохранение и не переустанавливай мод карты из за этого."
				},
				tr: {
					title: "Harita modunda yeni bir sefer sunucuyu çökertiyor",
					whatHappened: "Coop sunucusu, harita modunun haritasıyla vanilla haritanın yol verilerini kullandı ve bunlar uyuşmuyor.",
					whatToDo: "Coop bunu düzeltene kadar, Kayıtlar sayfasında Sefer haritası olarak Vanilla sefer haritası'nı seç ve yeni bir sefer başlat, ya da harita modunu kapalı tut.",
					whatNotToDo: "Bunun için kaydı silme ya da harita modunu yeniden kurma."
				},
				ja: {
					title: "マップ MOD で新しいキャンペーンを始めるとサーバーが落ちます",
					whatHappened: "Coop サーバーが、マップ MOD のマップにバニラのマップの移動データを使ってしまい、それが合いません。",
					whatToDo: "Coop が修正するまでは、「セーブ」ページで「キャンペーンマップ」を「バニラのキャンペーンマップ」にして新しいキャンペーンを始めるか、マップ MOD をオフのままにしてください。",
					whatNotToDo: "これでセーブを削除したりマップ MOD を再インストールしたりしないでください。"
				},
				ko: {
					title: "지도 모드로 새 캠페인을 하면 서버가 중단돼요",
					whatHappened: "Coop 서버가 지도 모드의 지도에 기본 지도의 이동 데이터를 썼고, 그게 맞지 않아요.",
					whatToDo: "Coop이 고칠 때까지는 ‘저장 파일’ 페이지에서 ‘캠페인 지도’를 ‘기본 게임 캠페인 지도’로 고르고 새 캠페인을 시작하거나, 지도 모드를 꺼 두세요.",
					whatNotToDo: "이 일로 저장 파일을 지우거나 지도 모드를 다시 설치하지 마세요."
				},
				"zh-CN": {
					title: "在地图模组上新建战役会让服务器崩溃",
					whatHappened: "Coop 服务器把原版地图的行程数据用在了地图模组的地图上，两者对不上。",
					whatToDo: "在 Coop 修复之前，请在“存档”页面把“战役地图”选为“原版战役地图”，再新建战役，或者保持地图模组关闭。",
					whatNotToDo: "不要为此删除存档或重新安装地图模组。"
				}
			}
		},
		{
			id: "smart-app-control-blocked",
			side: "both",
			priority: 92,
			category: "setup",
			match: { any: [
				{
					file: "server",
					regex: "(?i)Application Control policy has blocked this file|(?:Could not load|FileLoadException|failed to load)[^\\r\\n]*0x800711C7"
				},
				{
					file: "serverLog",
					regex: "(?i)Application Control policy has blocked this file|(?:Could not load|FileLoadException|failed to load)[^\\r\\n]*0x800711C7",
					newestOnly: !0
				},
				{
					file: "hostConsole",
					regex: "(?i)Application Control policy has blocked this file|(?:Could not load|FileLoadException|failed to load)[^\\r\\n]*0x800711C7",
					newestOnly: !0
				},
				{
					file: "coopClient",
					regex: "(?i)Application Control policy has blocked this file|(?:Could not load|FileLoadException|failed to load)[^\\r\\n]*0x800711C7",
					newestOnly: !0
				},
				{
					file: "coopReport",
					regex: "(?i)Application Control policy has blocked this file|(?:Could not load|FileLoadException|failed to load)[^\\r\\n]*0x800711C7",
					newestOnly: !0
				},
				{
					file: "rgl",
					regex: "(?i)Application Control policy has blocked this file|(?:Could not load|FileLoadException|failed to load)[^\\r\\n]*0x800711C7",
					newestOnly: !0
				}
			] },
			title: "Smart App Control blocked a Coop file",
			whatHappened: "Smart App Control, a Windows 11 security setting, blocked a file that Coop or a mod needs. The file itself is fine.",
			whatToDo: "Turn off Smart App Control, then start the game or the server again.\n\nIn Windows Security, open this page and set Smart App Control to Off.\nApp & browser control > Smart App Control settings\n\nTurning it back on later may need a reset of Windows on some versions, so check that first if it matters to you.",
			whatNotToDo: "Don't reinstall Coop or turn your mods off for this.",
			reportNeeded: !1,
			sendMyLogs: !0,
			translations: {
				ar: {
					title: "التحكم الذكي في التطبيقات حظر ملفًا من Coop",
					whatHappened: "حظر التحكم الذكي في التطبيقات، وهو إعداد أمان في Windows 11، ملفًا يحتاجه Coop أو أحد التعديلات. الملف نفسه سليم.",
					whatToDo: "أوقف التحكم الذكي في التطبيقات، ثم شغّل اللعبة أو الخادم مرة أخرى.\n\nفي أمن Windows افتح هذه الصفحة واضبط التحكم الذكي في التطبيقات على إيقاف.\nالتحكم في التطبيقات والمستعرض > إعدادات التحكم الذكي في التطبيقات\n\nقد تحتاج إعادة تشغيله لاحقًا إلى إعادة تعيين Windows في بعض الإصدارات، فتحقق من ذلك أولًا إذا كان يهمك.",
					whatNotToDo: "لا تُعد تثبيت Coop ولا توقف تعديلاتك لهذا السبب."
				},
				de: {
					title: "Die intelligente App Steuerung hat eine Coop Datei blockiert",
					whatHappened: "Die intelligente App Steuerung, eine Sicherheitseinstellung von Windows 11, hat eine Datei blockiert, die Coop oder ein Mod braucht. Die Datei selbst ist in Ordnung.",
					whatToDo: "Schalte die intelligente App Steuerung aus und starte dann das Spiel oder den Server neu.\n\nÖffne in Windows Sicherheit diese Seite und stell die intelligente App Steuerung auf Aus.\nApp & Browsersteuerung > Einstellungen für intelligente App Steuerung\n\nSie später wieder einzuschalten kann bei manchen Windows Versionen ein Zurücksetzen von Windows brauchen, also prüf das vorher, wenn es dir wichtig ist.",
					whatNotToDo: "Installiere Coop deshalb nicht neu und schalte deine Mods nicht aus."
				},
				fr: {
					title: "Le contrôle intelligent des applications a bloqué un fichier de Coop",
					whatHappened: "Le contrôle intelligent des applications, un réglage de sécurité de Windows 11, a bloqué un fichier dont Coop ou un mod a besoin. Le fichier lui même va bien.",
					whatToDo: "Désactive le contrôle intelligent des applications, puis relance le jeu ou le serveur.\n\nDans Sécurité Windows, ouvre cette page et règle le contrôle intelligent des applications sur Désactivé.\nContrôle des applications et du navigateur > Paramètres du contrôle intelligent des applications\n\nLe réactiver plus tard peut demander une réinitialisation de Windows sur certaines versions, alors vérifie d'abord si ça compte pour toi.",
					whatNotToDo: "Ne réinstalle pas Coop et ne désactive pas tes mods pour ça."
				},
				pt: {
					title: "O Controle Inteligente de Aplicativos bloqueou um arquivo do Coop",
					whatHappened: "O Controle Inteligente de Aplicativos, uma configuração de segurança do Windows 11, bloqueou um arquivo que o Coop ou um mod precisa. O arquivo em si está bom.",
					whatToDo: "Desligue o Controle Inteligente de Aplicativos e depois abra o jogo ou o servidor de novo.\n\nNa Segurança do Windows, abra esta página e coloque o Controle Inteligente de Aplicativos em Desativado.\nControle de aplicativos e do navegador > Configurações do Controle Inteligente de Aplicativos\n\nLigar ele de novo depois pode precisar de uma redefinição do Windows em algumas versões, então confira isso antes se for importante para você.",
					whatNotToDo: "Não reinstale o Coop nem desligue seus mods por causa disso."
				},
				ru: {
					title: "Интеллектуальное управление приложениями заблокировало файл Coop",
					whatHappened: "Интеллектуальное управление приложениями, настройка безопасности Windows 11, заблокировало файл, который нужен Coop или моду. С самим файлом всё в порядке.",
					whatToDo: "Выключи интеллектуальное управление приложениями, затем снова запусти игру или сервер.\n\nВ Безопасности Windows открой эту страницу и выбери Выкл.\nУправление приложениями и браузером > Параметры интеллектуального управления приложениями\n\nВ некоторых версиях Windows, чтобы потом включить его снова, может понадобиться сброс Windows, так что сначала проверь это, если для тебя это важно.",
					whatNotToDo: "Не переустанавливай Coop и не выключай моды ради этого."
				},
				tr: {
					title: "Akıllı Uygulama Denetimi bir Coop dosyasını engelledi",
					whatHappened: "Windows 11'in bir güvenlik ayarı olan Akıllı Uygulama Denetimi, Coop'un ya da bir modun ihtiyaç duyduğu bir dosyayı engelledi. Dosyanın kendisi sağlam.",
					whatToDo: "Akıllı Uygulama Denetimi'ni kapat, sonra oyunu ya da sunucuyu yeniden başlat.\n\nWindows Güvenliği'nde bu sayfayı aç ve Akıllı Uygulama Denetimi'ni Kapalı yap.\nUygulama ve tarayıcı denetimi > Akıllı Uygulama Denetimi ayarları\n\nBazı sürümlerde onu daha sonra tekrar açmak için Windows'u sıfırlamak gerekebilir, bu senin için önemliyse önce bunu kontrol et.",
					whatNotToDo: "Bunun için Coop'u yeniden kurma ya da modlarını kapatma."
				},
				ja: {
					title: "スマート アプリ コントロールが Coop のファイルをブロックしました",
					whatHappened: "Windows 11 のセキュリティ設定であるスマート アプリ コントロール（Smart App Control）が、Coop または MOD に必要なファイルをブロックしました。ファイル自体には問題ありません。",
					whatToDo: "スマート アプリ コントロールをオフにして、ゲームまたはサーバーをもう一度起動してください。\n\nWindows セキュリティで次のページを開き、スマート アプリ コントロールを「オフ」にします。\nアプリとブラウザー コントロール > スマート アプリ コントロールの設定\n\nあとでオンに戻すには、バージョンによっては Windows のリセットが必要になることがあるので、気になる場合は先に確認してください。",
					whatNotToDo: "これで Coop を再インストールしたり MOD をオフにしたりしないでください。"
				},
				ko: {
					title: "스마트 앱 컨트롤이 Coop 파일을 차단했어요",
					whatHappened: "Windows 11의 보안 설정인 스마트 앱 컨트롤(Smart App Control)이 Coop이나 모드에 필요한 파일을 차단했어요. 파일 자체는 문제없어요.",
					whatToDo: "스마트 앱 컨트롤을 끈 다음 게임이나 서버를 다시 시작하세요.\n\nWindows 보안에서 이 페이지를 열고 스마트 앱 컨트롤을 끔으로 바꾸세요.\n앱 및 브라우저 컨트롤 > 스마트 앱 컨트롤 설정\n\n나중에 다시 켜려면 버전에 따라 Windows를 초기화해야 할 수 있으니, 신경 쓰인다면 먼저 확인하세요.",
					whatNotToDo: "이 일로 Coop을 다시 설치하거나 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "智能应用控制拦截了一个 Coop 文件",
					whatHappened: "智能应用控制（Smart App Control，Windows 11 的一项安全设置）拦截了 Coop 或某个模组需要的文件。文件本身没有问题。",
					whatToDo: "关闭智能应用控制，然后再次启动游戏或服务器。\n\n在 Windows 安全中心打开下面这个页面，把智能应用控制设为“关”。\n应用和浏览器控制 > 智能应用控制设置\n\n以后再打开它，在某些版本上可能需要重置 Windows，如果你在意这一点，请先确认。",
					whatNotToDo: "不要为此重新安装 Coop 或关闭你的模组。"
				}
			}
		},
		{
			id: "game-bin-foreign-common-dll",
			side: "client",
			priority: 90,
			category: "setup",
			match: { any: [
				{
					file: "coopClient",
					regex: "Could not load type '[^']+' from assembly 'Common, Version=(?!1\\.0\\.0\\.0\\b)(?<version>\\d+(?:\\.\\d+){1,3})",
					newestOnly: !0
				},
				{
					file: "coopReport",
					regex: "Could not load type '[^']+' from assembly 'Common, Version=(?!1\\.0\\.0\\.0\\b)(?<version>\\d+(?:\\.\\d+){1,3})",
					newestOnly: !0
				},
				{
					file: "rgl",
					regex: "Could not load type '[^']+' from assembly 'Common, Version=(?!1\\.0\\.0\\.0\\b)(?<version>\\d+(?:\\.\\d+){1,3})",
					newestOnly: !0
				}
			] },
			title: "A different Common.dll is loaded",
			whatHappened: "The game loaded a Common.dll that isn't the one Coop comes with, and Coop can't load with it. Most likely another mod or an old install left one in the game's bin folder, where Bannerlord doesn't put one.",
			whatToDo: "Move the extra Common.dll out of the game's bin folder.\n\nClose the game and move this file out to your Desktop.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (version {version})\n\nBannerlord doesn't come with a Common.dll there, so another mod or an old install left it, and the game loads it instead of Coop's own. Once it's gone Coop loads again, so start the game again to check. If that folder has no Common.dll, send your logs.",
			reportNeeded: !1,
			sendMyLogs: !0,
			translations: {
				ar: {
					title: "يتم تحميل Common.dll مختلف",
					whatHappened: "حمّلت اللعبة ملف Common.dll ليس الملف الذي يأتي مع Coop، ولا يستطيع Coop التحميل معه. على الأرجح ترك تعديل آخر أو تثبيت قديم واحدًا في مجلد bin الخاص باللعبة، حيث لا تضع Bannerlord واحدًا.",
					whatToDo: "انقل ملف Common.dll الزائد خارج مجلد bin الخاص باللعبة.\n\nأغلق اللعبة وانقل هذا الملف إلى سطح المكتب.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (الإصدار {version})\n\nلا تأتي Bannerlord بملف Common.dll هناك، لذا تركه تعديل آخر أو تثبيت قديم، وتحمّله اللعبة بدل ملف Coop. بعد نقله يعود Coop للتحميل، فشغّل اللعبة مرة أخرى للتأكد. إذا لم يكن في ذلك المجلد Common.dll، فأرسل سجلاتك."
				},
				de: {
					title: "Eine andere Common.dll wird geladen",
					whatHappened: "Das Spiel hat eine Common.dll geladen, die nicht die von Coop ist, und damit kann Coop nicht laden. Wahrscheinlich hat ein anderer Mod oder eine alte Installation eine im bin Ordner des Spiels gelassen, wo Bannerlord keine hinlegt.",
					whatToDo: "Verschieb die zusätzliche Common.dll aus dem bin Ordner des Spiels.\n\nSchließ das Spiel und verschieb diese Datei auf deinen Desktop.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (Version {version})\n\nBannerlord bringt dort keine Common.dll mit, also hat ein anderer Mod oder eine alte Installation sie dort gelassen, und das Spiel lädt sie statt der von Coop. Wenn sie weg ist, lädt Coop wieder, also starte das Spiel neu und prüf es. Wenn in diesem Ordner keine Common.dll liegt, schick deine Logs."
				},
				fr: {
					title: "Un autre Common.dll est chargé",
					whatHappened: "Le jeu a chargé un Common.dll qui n'est pas celui fourni avec Coop, et Coop ne peut pas se charger avec. Très probablement un autre mod ou une ancienne installation en a laissé un dans le dossier bin du jeu, où Bannerlord n'en met pas.",
					whatToDo: "Déplace le Common.dll en trop hors du dossier bin du jeu.\n\nFerme le jeu et déplace ce fichier sur ton Bureau.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (version {version})\n\nBannerlord n'a pas de Common.dll à cet endroit, donc un autre mod ou une ancienne installation l'a laissé, et le jeu le charge à la place de celui de Coop. Une fois retiré, Coop se charge de nouveau, alors relance le jeu pour vérifier. Si ce dossier n'a pas de Common.dll, envoie tes journaux."
				},
				pt: {
					title: "Um Common.dll diferente está sendo carregado",
					whatHappened: "O jogo carregou um Common.dll que não é o que vem com o Coop, e o Coop não carrega com ele. O mais provável é que outro mod ou uma instalação antiga tenha deixado um na pasta bin do jogo, onde o Bannerlord não coloca nenhum.",
					whatToDo: "Tire o Common.dll a mais da pasta bin do jogo.\n\nFeche o jogo e mova este arquivo para a sua Área de Trabalho.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (versão {version})\n\nO Bannerlord não vem com um Common.dll ali, então outro mod ou uma instalação antiga deixou ele, e o jogo carrega ele no lugar do Common.dll do Coop. Sem ele o Coop carrega de novo, então abra o jogo de novo para conferir. Se essa pasta não tiver um Common.dll, envie seus logs."
				},
				ru: {
					title: "Загружается другой Common.dll",
					whatHappened: "Игра загрузила Common.dll, который не идёт с Coop, и с ним Coop не загружается. Скорее всего его оставил другой мод или старая установка в папке bin игры, куда Bannerlord его не кладёт.",
					whatToDo: "Убери лишний Common.dll из папки bin игры.\n\nЗакрой игру и перенеси этот файл на рабочий стол.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (версия {version})\n\nВ Bannerlord там нет Common.dll, значит его оставил другой мод или старая установка, и игра загружает его вместо файла Coop. Без него Coop снова загружается, так что запусти игру снова и проверь. Если в этой папке нет Common.dll, отправь свои логи."
				},
				tr: {
					title: "Farklı bir Common.dll yükleniyor",
					whatHappened: "Oyun, Coop ile gelen olmayan bir Common.dll yükledi ve Coop bununla yüklenemiyor. Büyük ihtimalle başka bir mod ya da eski bir kurulum oyunun bin klasöründe bir tane bıraktı, Bannerlord oraya böyle bir dosya koymaz.",
					whatToDo: "Fazladan Common.dll dosyasını oyunun bin klasöründen çıkar.\n\nOyunu kapat ve bu dosyayı Masaüstüne taşı.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (sürüm {version})\n\nBannerlord orada bir Common.dll ile gelmez, yani onu başka bir mod ya da eski bir kurulum bıraktı ve oyun Coop'unki yerine onu yüklüyor. O gidince Coop tekrar yüklenir, kontrol etmek için oyunu yeniden başlat. O klasörde Common.dll yoksa günlüklerini gönder."
				},
				ja: {
					title: "別の Common.dll が読み込まれています",
					whatHappened: "ゲームが、Coop に付属するものではない Common.dll を読み込み、Coop はそれでは読み込めません。ほかの MOD や古いインストールがゲームの bin フォルダーに残した可能性が高いです。Bannerlord はそこに Common.dll を置きません。",
					whatToDo: "余分な Common.dll をゲームの bin フォルダーから移動してください。\n\nゲームを閉じて、このファイルをデスクトップに移動します。\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (version {version})\n\nBannerlord はそこに Common.dll を置きません。ほかの MOD や古いインストールが残したもので、ゲームは Coop 自身のものの代わりにそれを読み込みます。なくなれば Coop がまた読み込まれるので、ゲームをもう一度起動して確認してください。そのフォルダーに Common.dll がない場合は、ログを送ってください。"
				},
				ko: {
					title: "다른 Common.dll이 로드됐어요",
					whatHappened: "게임이 Coop과 함께 오는 것이 아닌 Common.dll을 불러왔고, Coop은 그것과 함께 로드될 수 없어요. 다른 모드나 예전 설치가 게임의 bin 폴더에 하나 남겨 둔 것 같아요. Bannerlord는 그곳에 이 파일을 두지 않아요.",
					whatToDo: "남는 Common.dll을 게임의 bin 폴더에서 옮기세요.\n\n게임을 닫고 이 파일을 바탕 화면으로 옮기세요.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (version {version})\n\nBannerlord는 그곳에 Common.dll을 두지 않아요. 다른 모드나 예전 설치가 남겨 둔 것이고, 게임이 Coop의 것 대신 그것을 불러와요. 없어지면 Coop이 다시 로드되니, 게임을 다시 시작해서 확인하세요. 그 폴더에 Common.dll이 없다면 로그를 보내 주세요."
				},
				"zh-CN": {
					title: "加载了另一个 Common.dll",
					whatHappened: "游戏加载了一个不是 Coop 自带的 Common.dll，Coop 无法配合它加载。很可能是别的模组或旧的安装在游戏的 bin 文件夹里留下了一个，而 Bannerlord 本来不会在那里放这个文件。",
					whatToDo: "把多出来的 Common.dll 从游戏的 bin 文件夹里移走。\n\n关闭游戏，把下面这个文件移到桌面。\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\Common.dll (version {version})\n\nBannerlord 在那里本来没有 Common.dll，是别的模组或旧的安装留下的，游戏加载了它，而不是 Coop 自带的那个。移走之后 Coop 就能正常加载，所以请再次启动游戏确认一下。如果那个文件夹里没有 Common.dll，请发送你的日志。"
				}
			}
		},
		{
			id: "game-bin-old-harmony",
			side: "client",
			priority: 90,
			category: "setup",
			match: { any: [
				{
					file: "coopClient",
					regex: "Method not found: '[^']*\\bHarmonyLib\\.Harmony\\.PatchCategory\\(",
					newestOnly: !0
				},
				{
					file: "coopReport",
					regex: "Method not found: '[^']*\\bHarmonyLib\\.Harmony\\.PatchCategory\\(",
					newestOnly: !0
				},
				{
					file: "rgl",
					regex: "Method not found: '[^']*\\bHarmonyLib\\.Harmony\\.PatchCategory\\(",
					newestOnly: !0
				}
			] },
			title: "An old 0Harmony.dll is loaded before the Harmony mod",
			whatHappened: "A mod asked Harmony for something only newer versions have, so the game had loaded an old 0Harmony.dll. Most likely it sits in the game's bin folder, where Bannerlord doesn't put one, and the game loads it before the Harmony mod's own copy.",
			whatToDo: "Move the old 0Harmony.dll out of the game's bin folder.\n\nClose the game and move this file out to your Desktop.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord doesn't put a 0Harmony.dll there, and the game loads it before the Harmony mod's newer copy, so a mod that needs a newer Harmony fails. Once it's gone the Harmony mod's copy loads. If that folder has no 0Harmony.dll, send your logs.",
			reportNeeded: !1,
			sendMyLogs: !0,
			translations: {
				ar: {
					title: "يتم تحميل 0Harmony.dll قديم قبل تعديل Harmony",
					whatHappened: "طلب أحد التعديلات من Harmony شيئًا لا يوجد إلا في الإصدارات الأحدث، أي أن اللعبة حمّلت 0Harmony.dll قديمًا. على الأرجح هو موجود في مجلد bin الخاص باللعبة، حيث لا تضع Bannerlord واحدًا، فتحمّله اللعبة قبل النسخة الخاصة بتعديل Harmony.",
					whatToDo: "انقل ملف 0Harmony.dll القديم خارج مجلد bin الخاص باللعبة.\n\nأغلق اللعبة وانقل هذا الملف إلى سطح المكتب.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nلا تضع Bannerlord ملف 0Harmony.dll هناك، وتحمّله اللعبة قبل النسخة الأحدث من تعديل Harmony، فيفشل أي تعديل يحتاج Harmony أحدث. بعد نقله تُحمَّل نسخة تعديل Harmony. إذا لم يكن في ذلك المجلد 0Harmony.dll، فأرسل سجلاتك."
				},
				de: {
					title: "Eine alte 0Harmony.dll wird vor dem Harmony Mod geladen",
					whatHappened: "Ein Mod wollte etwas von Harmony, das nur neuere Versionen haben, also hat das Spiel eine alte 0Harmony.dll geladen. Wahrscheinlich liegt sie im bin Ordner des Spiels, wo Bannerlord keine hinlegt, und das Spiel lädt sie vor der eigenen Kopie des Harmony Mods.",
					whatToDo: "Verschieb die alte 0Harmony.dll aus dem bin Ordner des Spiels.\n\nSchließ das Spiel und verschieb diese Datei auf deinen Desktop.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord legt dort keine 0Harmony.dll hin, und das Spiel lädt sie vor der neueren Kopie des Harmony Mods, deshalb scheitert ein Mod, der ein neueres Harmony braucht. Wenn sie weg ist, lädt die Kopie des Harmony Mods. Wenn in diesem Ordner keine 0Harmony.dll liegt, schick deine Logs."
				},
				fr: {
					title: "Un ancien 0Harmony.dll est chargé avant le mod Harmony",
					whatHappened: "Un mod a demandé à Harmony quelque chose que seules les versions récentes ont, donc le jeu avait chargé un ancien 0Harmony.dll. Il est très probablement dans le dossier bin du jeu, où Bannerlord n'en met pas, et le jeu le charge avant la copie du mod Harmony.",
					whatToDo: "Déplace l'ancien 0Harmony.dll hors du dossier bin du jeu.\n\nFerme le jeu et déplace ce fichier sur ton Bureau.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord ne met pas de 0Harmony.dll à cet endroit, et le jeu le charge avant la copie plus récente du mod Harmony, donc un mod qui a besoin d'un Harmony récent échoue. Une fois retiré, la copie du mod Harmony se charge. Si ce dossier n'a pas de 0Harmony.dll, envoie tes journaux."
				},
				pt: {
					title: "Um 0Harmony.dll antigo é carregado antes do mod Harmony",
					whatHappened: "Um mod pediu ao Harmony algo que só versões mais novas têm, então o jogo tinha carregado um 0Harmony.dll antigo. O mais provável é que ele esteja na pasta bin do jogo, onde o Bannerlord não coloca nenhum, e o jogo carrega ele antes da cópia do próprio mod Harmony.",
					whatToDo: "Tire o 0Harmony.dll antigo da pasta bin do jogo.\n\nFeche o jogo e mova este arquivo para a sua Área de Trabalho.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nO Bannerlord não coloca um 0Harmony.dll ali, e o jogo carrega ele antes da cópia mais nova do mod Harmony, então um mod que precisa de um Harmony mais novo falha. Sem ele a cópia do mod Harmony carrega. Se essa pasta não tiver um 0Harmony.dll, envie seus logs."
				},
				ru: {
					title: "Старый 0Harmony.dll загружается раньше мода Harmony",
					whatHappened: "Мод попросил у Harmony то, что есть только в новых версиях, значит игра загрузила старый 0Harmony.dll. Скорее всего он лежит в папке bin игры, куда Bannerlord его не кладёт, и игра загружает его раньше копии самого мода Harmony.",
					whatToDo: "Убери старый 0Harmony.dll из папки bin игры.\n\nЗакрой игру и перенеси этот файл на рабочий стол.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord не кладёт туда 0Harmony.dll, а игра загружает его раньше более новой копии мода Harmony, поэтому мод, которому нужен новый Harmony, падает. Без него загружается копия мода Harmony. Если в этой папке нет 0Harmony.dll, отправь свои логи."
				},
				tr: {
					title: "Harmony modundan önce eski bir 0Harmony.dll yükleniyor",
					whatHappened: "Bir mod Harmony'den sadece yeni sürümlerde olan bir şey istedi, yani oyun eski bir 0Harmony.dll yüklemişti. Büyük ihtimalle oyunun bin klasöründe duruyor, Bannerlord oraya böyle bir dosya koymaz ve oyun onu Harmony modunun kendi kopyasından önce yükler.",
					whatToDo: "Eski 0Harmony.dll dosyasını oyunun bin klasöründen çıkar.\n\nOyunu kapat ve bu dosyayı Masaüstüne taşı.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord oraya 0Harmony.dll koymaz ve oyun onu Harmony modunun daha yeni kopyasından önce yükler, bu yüzden daha yeni Harmony isteyen bir mod çöker. O gidince Harmony modunun kopyası yüklenir. O klasörde 0Harmony.dll yoksa günlüklerini gönder."
				},
				ja: {
					title: "古い 0Harmony.dll が Harmony MOD より先に読み込まれています",
					whatHappened: "ある MOD が新しいバージョンにしかないものを Harmony に求めたため、ゲームが古い 0Harmony.dll を読み込んでいたことがわかりました。おそらくゲームの bin フォルダーにあります。Bannerlord はそこに置かず、ゲームは Harmony MOD 自身のコピーより先にそれを読み込みます。",
					whatToDo: "古い 0Harmony.dll をゲームの bin フォルダーから移動してください。\n\nゲームを閉じて、このファイルをデスクトップに移動します。\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord はそこに 0Harmony.dll を置きません。ゲームは Harmony MOD の新しいコピーより先にそれを読み込むため、新しい Harmony が必要な MOD が失敗します。なくなれば Harmony MOD のコピーが読み込まれます。そのフォルダーに 0Harmony.dll がない場合は、ログを送ってください。"
				},
				ko: {
					title: "오래된 0Harmony.dll이 Harmony 모드보다 먼저 로드됐어요",
					whatHappened: "어떤 모드가 최신 버전에만 있는 기능을 Harmony에 요청했는데, 게임이 오래된 0Harmony.dll을 불러온 상태였어요. 아마 게임의 bin 폴더에 있을 거예요. Bannerlord는 그곳에 이 파일을 두지 않고, 게임은 Harmony 모드 자체의 사본보다 그것을 먼저 불러와요.",
					whatToDo: "오래된 0Harmony.dll을 게임의 bin 폴더에서 옮기세요.\n\n게임을 닫고 이 파일을 바탕 화면으로 옮기세요.\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord는 그곳에 0Harmony.dll을 두지 않고, 게임이 Harmony 모드의 더 새로운 사본보다 그것을 먼저 불러와서, 더 새로운 Harmony가 필요한 모드가 실패해요. 없어지면 Harmony 모드의 사본이 로드돼요. 그 폴더에 0Harmony.dll이 없다면 로그를 보내 주세요."
				},
				"zh-CN": {
					title: "旧的 0Harmony.dll 在 Harmony 模组之前被加载了",
					whatHappened: "有个模组向 Harmony 请求了只有较新版本才有的功能，所以游戏加载的是一个旧的 0Harmony.dll。很可能它放在游戏的 bin 文件夹里，而 Bannerlord 本来不会在那里放这个文件，游戏会先加载它，再加载 Harmony 模组自带的那份。",
					whatToDo: "把旧的 0Harmony.dll 从游戏的 bin 文件夹里移走。\n\n关闭游戏，把下面这个文件移到桌面。\n...\\Mount & Blade II Bannerlord\\bin\\Win64_Shipping_Client\\0Harmony.dll\n\nBannerlord 不会在那里放 0Harmony.dll，游戏会先加载它，再加载 Harmony 模组较新的那份，所以需要较新 Harmony 的模组就会失败。移走之后，就会加载 Harmony 模组自带的那份。如果那个文件夹里没有 0Harmony.dll，请发送你的日志。"
				}
			}
		},
		{
			id: "steam-join-unreachable",
			side: "client",
			priority: 35,
			category: "setup",
			match: {
				any: [
					{
						file: "coopClient",
						regex: "(?i)Could not reach the co-?op host through Steam|Timed out attempting to negotiate rendezvous",
						newestOnly: !0
					},
					{
						file: "rgl",
						regex: "(?i)Could not reach the co-?op host through Steam|Timed out attempting to negotiate rendezvous",
						newestOnly: !0
					},
					{
						file: "launcher",
						regex: "(?i)Could not reach the co-?op host through Steam|Timed out attempting to negotiate rendezvous",
						newestOnly: !0
					}
				],
				none: [{
					file: "coopClient",
					contains: "Steam tunnel to the host established",
					newestOnly: !0
				}]
			},
			title: "Your game couldn't reach the host through Steam",
			whatHappened: "Your game tried to connect to the host through Steam, but the connection never came up. Cloudflare WARP or another program that changes your DNS often blocks it.",
			whatToDo: "Check the host is still in their session and ask for a new invite.\n\nIf that doesn't help, close Cloudflare WARP or any other DNS changer, then join again. WARP and other programs that change your DNS often block the Steam connection to the host. If it still fails, ask the host for the server's address and port and join with those instead of through Steam.",
			reportNeeded: !1,
			sendMyLogs: !0,
			labels: ["join"],
			translations: {
				ar: {
					title: "لم تتمكن لعبتك من الوصول إلى المضيف عبر Steam",
					whatHappened: "حاولت لعبتك الاتصال بالمضيف عبر Steam، لكن الاتصال لم يتم أبدًا. غالبًا ما يحظره Cloudflare WARP أو برنامج آخر يغيّر DNS لديك.",
					whatToDo: "تأكد أن المضيف ما زال في جلسته واطلب دعوة جديدة.\n\nإذا لم ينفع ذلك، فأغلق Cloudflare WARP أو أي برنامج آخر يغيّر DNS، ثم انضم مرة أخرى. غالبًا ما يحظر WARP والبرامج الأخرى التي تغيّر DNS اتصال Steam بالمضيف. إذا استمر الفشل، فاطلب من المضيف عنوان الخادم والمنفذ وانضم بهما بدل Steam."
				},
				de: {
					title: "Dein Spiel hat den Host über Steam nicht erreicht",
					whatHappened: "Dein Spiel wollte sich über Steam mit dem Host verbinden, aber die Verbindung kam nie zustande. Cloudflare WARP oder ein anderes Programm, das deinen DNS ändert, blockiert das oft.",
					whatToDo: "Prüf, ob der Host noch in seiner Sitzung ist, und bitte um eine neue Einladung.\n\nWenn das nicht hilft, schließ Cloudflare WARP oder jedes andere Programm, das deinen DNS ändert, und tritt dann erneut bei. WARP und andere Programme, die deinen DNS ändern, blockieren oft die Steam Verbindung zum Host. Wenn es immer noch nicht klappt, frag den Host nach Adresse und Port des Servers und tritt damit bei statt über Steam."
				},
				fr: {
					title: "Ton jeu n'a pas pu joindre l'hôte via Steam",
					whatHappened: "Ton jeu a essayé de se connecter à l'hôte via Steam, mais la connexion ne s'est jamais établie. Cloudflare WARP ou un autre programme qui change ton DNS la bloque souvent.",
					whatToDo: "Vérifie que l'hôte est toujours dans sa session et demande une nouvelle invitation.\n\nSi ça n'aide pas, ferme Cloudflare WARP ou tout autre programme qui change ton DNS, puis rejoins à nouveau. WARP et les autres programmes qui changent ton DNS bloquent souvent la connexion Steam vers l'hôte. Si ça échoue encore, demande à l'hôte l'adresse et le port du serveur et rejoins avec eux au lieu de passer par Steam."
				},
				pt: {
					title: "Seu jogo não conseguiu alcançar o host pela Steam",
					whatHappened: "Seu jogo tentou se conectar ao host pela Steam, mas a conexão nunca abriu. O Cloudflare WARP ou outro programa que muda o seu DNS costuma bloquear isso.",
					whatToDo: "Confira se o host ainda está na sessão dele e peça um convite novo.\n\nSe não ajudar, feche o Cloudflare WARP ou qualquer outro programa que mude o seu DNS e entre de novo. O WARP e outros programas que mudam o seu DNS costumam bloquear a conexão da Steam com o host. Se ainda falhar, peça ao host o endereço e a porta do servidor e entre com eles em vez de pela Steam."
				},
				ru: {
					title: "Игре не удалось связаться с хостом через Steam",
					whatHappened: "Игра пыталась подключиться к хосту через Steam, но соединение так и не установилось. Часто его блокирует Cloudflare WARP или другая программа, которая меняет DNS.",
					whatToDo: "Проверь, что хост всё ещё в своей сессии, и попроси новое приглашение.\n\nЕсли не помогло, закрой Cloudflare WARP или любую другую программу, которая меняет DNS, и подключись снова. WARP и другие программы, которые меняют DNS, часто блокируют соединение Steam с хостом. Если всё равно не выходит, спроси у хоста адрес и порт сервера и подключись по ним, а не через Steam."
				},
				tr: {
					title: "Oyunun Steam üzerinden hosta ulaşamadı",
					whatHappened: "Oyunun Steam üzerinden hosta bağlanmaya çalıştı ama bağlantı hiç kurulmadı. Cloudflare WARP ya da DNS'ini değiştiren başka bir program bunu sık sık engeller.",
					whatToDo: "Hostun hâlâ oturumunda olduğunu kontrol et ve yeni bir davet iste.\n\nBu işe yaramazsa Cloudflare WARP'ı ya da DNS'ini değiştiren başka bir programı kapat, sonra tekrar katıl. WARP ve DNS'ini değiştiren diğer programlar hosta giden Steam bağlantısını sık sık engeller. Hâlâ olmuyorsa hosttan sunucunun adresini ve portunu iste ve Steam yerine onlarla katıl."
				},
				ja: {
					title: "Steam 経由でホストに届きませんでした",
					whatHappened: "ゲームは Steam 経由でホストに接続しようとしましたが、接続が確立しませんでした。Cloudflare WARP など DNS を変更するプログラムが原因でブロックされることがよくあります。",
					whatToDo: "ホストがまだセッションにいるか確認して、新しい招待をもらってください。\n\nそれでも直らなければ、Cloudflare WARP など DNS を変更するプログラムを閉じて、もう一度参加してください。WARP など DNS を変更するプログラムは、ホストへの Steam 接続をよくブロックします。それでも失敗する場合は、ホストにサーバーのアドレスとポートを聞いて、Steam の代わりにそれで参加してください。"
				},
				ko: {
					title: "게임이 Steam으로 호스트에 닿지 못했어요",
					whatHappened: "게임이 Steam을 통해 호스트에 연결하려 했지만 연결이 끝내 이뤄지지 않았어요. Cloudflare WARP나 DNS를 바꾸는 다른 프로그램이 이를 막는 경우가 많아요.",
					whatToDo: "호스트가 아직 세션에 있는지 확인하고, 새 초대를 받아 보세요.\n\n그래도 안 되면 Cloudflare WARP나 DNS를 바꾸는 다른 프로그램을 닫고 다시 참가하세요. WARP처럼 DNS를 바꾸는 프로그램이 호스트로의 Steam 연결을 막는 경우가 많아요. 그래도 실패하면 호스트에게 서버 주소와 포트를 물어서, Steam 대신 그것으로 참가하세요."
				},
				"zh-CN": {
					title: "你的游戏无法通过 Steam 连上房主",
					whatHappened: "你的游戏尝试通过 Steam 连接房主，但连接始终没有建立。Cloudflare WARP 或其他会更改 DNS 的程序经常会阻止它。",
					whatToDo: "确认房主还在他的游戏会话里，并请他重新发一个邀请。\n\n如果这样还不行，请关闭 Cloudflare WARP 或任何其他更改 DNS 的程序，然后再次加入。WARP 和其他会更改 DNS 的程序经常会阻止到房主的 Steam 连接。如果仍然失败，请向房主要服务器的地址和端口，用它们加入，而不是通过 Steam。"
				}
			}
		},
		{
			id: "onedrive-documents-coopdata",
			side: "both",
			priority: 75,
			category: "setup",
			match: { all: [{
				files: [
					"server",
					"serverLog",
					"hostConsole",
					"coopClient",
					"coopReport",
					"rgl"
				],
				regex: "(?i)(?:Save-History Cleanup Failed|Unable to save|Access to the path|Could not find a part of the path)[^\\r\\n]*?[\\\\/]OneDrive[^\\\\/\\r\\n]*[\\\\/]+(?:[^\\\\/\\r\\n]+[\\\\/]+)*?CoopData\\b|[\\\\/]OneDrive[^\\\\/\\r\\n]*[\\\\/]+(?:[^\\\\/\\r\\n]+[\\\\/]+)*?CoopData\\b[^\\r\\n]*?(?:Save-History Cleanup Failed|Unable to save|is denied|being used by another process)",
				newestOnly: !0
			}] },
			title: "OneDrive is syncing your Documents folder",
			whatHappened: "OneDrive syncs CoopData in your Documents folder while Coop uses it, so Coop can't save its files.",
			whatToDo: "Stop OneDrive from syncing your Documents folder.\n\nCopy this folder somewhere safe first.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nIn OneDrive settings, open this page and turn Documents off.\nSync and backup > Manage backup\n\nThen start the game or the server again. If it keeps happening, uninstall OneDrive.",
			whatNotToDo: "Don't reinstall Coop or turn your mods off for this.",
			reportNeeded: !1,
			sendMyLogs: !0,
			translations: {
				ar: {
					title: "يقوم OneDrive بمزامنة مجلد المستندات لديك",
					whatHappened: "يزامن OneDrive مجلد CoopData داخل مجلد المستندات أثناء استخدام Coop له، فلا يستطيع Coop حفظ ملفاته.",
					whatToDo: "أوقف OneDrive عن مزامنة مجلد المستندات.\n\nانسخ هذا المجلد إلى مكان آمن أولًا.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nفي إعدادات OneDrive افتح هذه الصفحة وأوقف المستندات.\nالمزامنة والنسخ الاحتياطي > إدارة النسخ الاحتياطي\n\nثم شغّل اللعبة أو الخادم مرة أخرى. إذا استمر ذلك، فأزل تثبيت OneDrive.",
					whatNotToDo: "لا تُعد تثبيت Coop ولا توقف موداتك لهذا."
				},
				de: {
					title: "OneDrive synchronisiert deinen Dokumente Ordner",
					whatHappened: "OneDrive synchronisiert CoopData in deinem Dokumente Ordner, während Coop es benutzt, deshalb kann Coop seine Dateien nicht speichern.",
					whatToDo: "Hör auf, deinen Dokumente Ordner mit OneDrive zu synchronisieren.\n\nKopier zuerst diesen Ordner an einen sicheren Ort.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nÖffne in den OneDrive Einstellungen diese Seite und schalte Dokumente aus.\nSynchronisieren und sichern > Sicherung verwalten\n\nStarte dann das Spiel oder den Server neu. Wenn es weiter passiert, deinstalliere OneDrive.",
					whatNotToDo: "Installiere Coop deshalb nicht neu und schalte deine Mods nicht aus."
				},
				fr: {
					title: "OneDrive synchronise ton dossier Documents",
					whatHappened: "OneDrive synchronise CoopData dans ton dossier Documents pendant que Coop l'utilise, donc Coop ne peut pas sauvegarder ses fichiers.",
					whatToDo: "Empêche OneDrive de synchroniser ton dossier Documents.\n\nCopie d'abord ce dossier dans un endroit sûr.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nDans les paramètres de OneDrive, ouvre cette page et désactive Documents.\nSynchronisation et sauvegarde > Gérer la sauvegarde\n\nPuis relance le jeu ou le serveur. Si ça continue, désinstalle OneDrive.",
					whatNotToDo: "Ne réinstalle pas Coop et ne désactive pas tes mods pour ça."
				},
				pt: {
					title: "O OneDrive está sincronizando sua pasta Documentos",
					whatHappened: "O OneDrive sincroniza o CoopData na sua pasta Documentos enquanto o Coop usa ele, então o Coop não consegue salvar os arquivos dele.",
					whatToDo: "Faça o OneDrive parar de sincronizar a sua pasta Documentos.\n\nPrimeiro copie esta pasta para um lugar seguro.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nNas configurações do OneDrive, abra esta página e desligue Documentos.\nSincronizar e fazer backup > Gerenciar backup\n\nDepois abra o jogo ou o servidor de novo. Se continuar acontecendo, desinstale o OneDrive.",
					whatNotToDo: "Não reinstale o Coop nem desligue seus mods por causa disso."
				},
				ru: {
					title: "OneDrive синхронизирует твою папку Документы",
					whatHappened: "OneDrive синхронизирует CoopData в папке Документы, пока Coop им пользуется, поэтому Coop не может сохранить свои файлы.",
					whatToDo: "Останови синхронизацию папки Документы в OneDrive.\n\nСначала скопируй эту папку в надёжное место.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nВ параметрах OneDrive открой эту страницу и выключи Документы.\nСинхронизация и резервное копирование > Управление резервным копированием\n\nПотом снова запусти игру или сервер. Если это повторяется, удали OneDrive.",
					whatNotToDo: "Не переустанавливай Coop и не выключай моды ради этого."
				},
				tr: {
					title: "OneDrive Belgeler klasörünü eşitliyor",
					whatHappened: "OneDrive, Coop kullanırken Belgeler klasöründeki CoopData'yı eşitliyor, bu yüzden Coop dosyalarını kaydedemiyor.",
					whatToDo: "OneDrive'ın Belgeler klasörünü eşitlemesini durdur.\n\nÖnce bu klasörü güvenli bir yere kopyala.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nOneDrive ayarlarında bu sayfayı aç ve Belgeler'i kapat.\nEşitleme ve yedekleme > Yedeklemeyi yönet\n\nSonra oyunu ya da sunucuyu yeniden başlat. Devam ederse OneDrive'ı kaldır.",
					whatNotToDo: "Bunun için Coop'u yeniden kurma ya da modlarını kapatma."
				},
				ja: {
					title: "OneDrive がドキュメントフォルダーを同期しています",
					whatHappened: "Coop が使っている間に OneDrive がドキュメント内の CoopData を同期するため、Coop がファイルを保存できません。",
					whatToDo: "OneDrive がドキュメントフォルダーを同期しないようにしてください。\n\nまずこのフォルダーを安全な場所にコピーしてください。\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nOneDrive の設定で次のページを開き、ドキュメントをオフにします。\n同期とバックアップ > バックアップを管理\n\nそのあとゲームまたはサーバーをもう一度起動してください。それでも続く場合は OneDrive をアンインストールしてください。",
					whatNotToDo: "これで Coop を再インストールしたり MOD をオフにしたりしないでください。"
				},
				ko: {
					title: "OneDrive가 내 문서 폴더를 동기화하고 있어요",
					whatHappened: "Coop이 쓰는 동안 OneDrive가 문서 폴더의 CoopData를 동기화해서 Coop이 파일을 저장하지 못해요.",
					whatToDo: "OneDrive가 내 문서 폴더를 동기화하지 않게 하세요.\n\n먼저 이 폴더를 안전한 곳에 복사해 두세요.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\nOneDrive 설정에서 이 페이지를 열고 문서를 끄세요.\n동기화 및 백업 > 백업 관리\n\n그런 다음 게임이나 서버를 다시 시작하세요. 계속 생기면 OneDrive를 지우세요.",
					whatNotToDo: "이 일로 Coop을 다시 설치하거나 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "OneDrive 正在同步你的“文档”文件夹",
					whatHappened: "Coop 使用 CoopData 时，OneDrive 在同步“文档”里的这个文件夹，所以 Coop 无法保存文件。",
					whatToDo: "停止让 OneDrive 同步你的“文档”文件夹。\n\n先把下面这个文件夹复制到安全的地方。\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\n在 OneDrive 设置里打开下面这个页面，把“文档”关掉。\n同步和备份 > 管理备份\n\n然后再次启动游戏或服务器。如果问题一直出现，就卸载 OneDrive。",
					whatNotToDo: "不要为此重新安装 Coop 或关闭你的模组。"
				}
			}
		},
		{
			id: "taom-coopcompat-dll-missing",
			side: "server",
			tools: ["taom"],
			priority: 92,
			category: "setup",
			match: { any: [{
				file: "server",
				regex: "TAOM\\.CoopCompat preflight failed.*DLL is missing",
				newestOnly: !0
			}, {
				file: "hostConsole",
				regex: "TAOM\\.CoopCompat preflight failed.*DLL is missing",
				newestOnly: !0
			}] },
			title: "A TAOM.CoopCompat file is missing from the server",
			whatHappened: "A TAOM.CoopCompat file is missing from the server folder, so TAOM.CoopCompat stopped the start during its own check. Antivirus most likely removed it. The save was not loaded yet, so your save is fine.",
			whatToDo: "Update the TAOM Server Tool and press Start server. It puts the file back. If it goes again, click Fix antivirus.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "ملف من TAOM.CoopCompat مفقود من الخادم",
					whatHappened: "ملف من TAOM.CoopCompat مفقود من مجلد الخادم، لذلك أوقف TAOM.CoopCompat التشغيل أثناء فحصه الخاص. على الأرجح حذفه مكافح الفيروسات. لم يكن الحفظ قد حُمّل بعد، لذلك حفظك سليم.",
					whatToDo: "حدّث TAOM Server Tool واضغط تشغيل الخادم. سيعيد الملف. إذا اختفى مرة أخرى، انقر على إصلاح مكافح الفيروسات."
				},
				de: {
					title: "Eine Datei von TAOM.CoopCompat fehlt auf dem Server",
					whatHappened: "Eine Datei von TAOM.CoopCompat fehlt im Serverordner, deshalb hat TAOM.CoopCompat den Start bei seiner eigenen Prüfung gestoppt. Wahrscheinlich hat ein Antivirus sie entfernt. Der Spielstand war noch nicht geladen, dein Spielstand ist also in Ordnung.",
					whatToDo: "Aktualisiere das TAOM Server Tool und drücke Server starten. Es legt die Datei zurück. Verschwindet sie wieder, klicke auf Antivirus beheben."
				},
				fr: {
					title: "Un fichier TAOM.CoopCompat manque sur le serveur",
					whatHappened: "Un fichier TAOM.CoopCompat manque dans le dossier du serveur, donc TAOM.CoopCompat a arrêté le démarrage pendant sa propre vérification. Très probablement un antivirus l'a supprimé. La sauvegarde n'était pas encore chargée, donc ta sauvegarde va bien.",
					whatToDo: "Mets à jour le TAOM Server Tool et appuie sur Démarrer le serveur. Il remet le fichier. S'il disparaît encore, clique sur Réparer l'antivirus."
				},
				pt: {
					title: "Um arquivo do TAOM.CoopCompat está faltando no servidor",
					whatHappened: "Um arquivo do TAOM.CoopCompat está faltando na pasta do servidor, então o TAOM.CoopCompat parou o início durante a própria verificação. O mais provável é que um antivírus tenha removido. O save ainda não tinha carregado, então o seu save está bem.",
					whatToDo: "Atualize o TAOM Server Tool e aperte Iniciar servidor. Ele coloca o arquivo de volta. Se ele sumir de novo, clique em Corrigir antivírus."
				},
				ru: {
					title: "На сервере не хватает файла TAOM.CoopCompat",
					whatHappened: "В папке сервера не хватает файла TAOM.CoopCompat, поэтому TAOM.CoopCompat остановил запуск во время своей проверки. Скорее всего его удалил антивирус. Сохранение ещё не загрузилось, так что с ним всё в порядке.",
					whatToDo: "Обновите TAOM Server Tool и нажмите Запустить сервер. Он вернёт файл. Если файл снова пропадёт, нажмите Исправить антивирус."
				},
				tr: {
					title: "Sunucuda bir TAOM.CoopCompat dosyası eksik",
					whatHappened: "Sunucu klasöründe bir TAOM.CoopCompat dosyası eksik, bu yüzden TAOM.CoopCompat kendi kontrolü sırasında başlatmayı durdurdu. Büyük ihtimalle antivirüs onu sildi. Kayıt henüz yüklenmemişti, yani kaydın sağlam.",
					whatToDo: "TAOM Server Tool'u güncelle ve Sunucuyu başlat'a bas. Dosyayı geri koyar. Yine giderse Antivirüsü düzelt'e tıkla."
				},
				ja: {
					title: "サーバーに TAOM.CoopCompat のファイルがありません",
					whatHappened: "サーバーフォルダーに TAOM.CoopCompat のファイルが 1 つなく、TAOM.CoopCompat が自身のチェックで起動を止めました。ウイルス対策ソフトが削除した可能性が高いです。セーブはまだ読み込まれていないので、セーブには問題ありません。",
					whatToDo: "TAOM Server Tool を更新して「サーバーを起動」を押してください。ファイルを元に戻します。また消えた場合は、「ウイルス対策を修正」を押してください。"
				},
				ko: {
					title: "서버에 TAOM.CoopCompat 파일이 없어요",
					whatHappened: "서버 폴더에 TAOM.CoopCompat 파일 하나가 없어서 TAOM.CoopCompat이 자체 점검에서 시작을 멈췄어요. 백신이 지웠을 가능성이 가장 커요. 저장 파일은 아직 불러오기 전이라 문제가 없어요.",
					whatToDo: "TAOM Server Tool을 업데이트하고 ‘서버 시작’을 누르세요. 파일을 다시 넣어 줘요. 또 사라지면 ‘백신 문제 해결’을 누르세요."
				},
				"zh-CN": {
					title: "服务器上缺少一个 TAOM.CoopCompat 文件",
					whatHappened: "服务器文件夹里缺少一个 TAOM.CoopCompat 文件，所以 TAOM.CoopCompat 在自己的检查中停止了启动。很可能是杀毒软件把它删掉了。当时还没有加载存档，所以你的存档没有问题。",
					whatToDo: "更新 TAOM Server Tool，然后点击“启动服务器”。它会把文件放回去。如果它又消失了，请点击“修复杀毒软件问题”。"
				}
			}
		},
		{
			id: "taom-coopcompat-new-module",
			side: "server",
			tools: ["taom"],
			priority: 93,
			category: "setup",
			match: { any: [{
				file: "server",
				regex: "(?i)TAOM\\.CoopCompat preflight failed.*fc45cb12",
				newestOnly: !0
			}, {
				file: "hostConsole",
				regex: "(?i)TAOM\\.CoopCompat preflight failed.*fc45cb12",
				newestOnly: !0
			}] },
			title: "The server has the TAOM.CoopCompat from the new TAOM download",
			whatHappened: "The TAOM.CoopCompat in the server folder is the one in the new TAOM download for Bannerlord 1.5.7, so the server's TAOM.CoopCompat check stopped the start. The save was not loaded yet, so your save is fine.",
			whatToDo: "These TAOM tools run TAOM 2.0.29.5 on Bannerlord 1.4.8 with Coop 0.1.6, so they leave that module alone. Use the TAOM download's own instructions for 1.5.7.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "الخادم فيه TAOM.CoopCompat من تنزيل TAOM الجديد",
					whatHappened: "الـ TAOM.CoopCompat في مجلد الخادم هو الموجود في تنزيل TAOM الجديد لـ Bannerlord 1.5.7، لذلك أوقف فحص TAOM.CoopCompat في الخادم التشغيل. لم يكن الحفظ قد حُمّل بعد، لذلك حفظك سليم.",
					whatToDo: "أدوات TAOM هذه تشغّل TAOM 2.0.29.5 على Bannerlord 1.4.8 مع Coop 0.1.6، لذلك لا تلمس تلك الوحدة. لـ 1.5.7 اتبع تعليمات تنزيل TAOM نفسه."
				},
				de: {
					title: "Der Server hat das TAOM.CoopCompat aus dem neuen TAOM Download",
					whatHappened: "Das TAOM.CoopCompat im Serverordner ist das aus dem neuen TAOM Download für Bannerlord 1.5.7, deshalb hat die TAOM.CoopCompat Prüfung des Servers den Start gestoppt. Der Spielstand war noch nicht geladen, dein Spielstand ist also in Ordnung.",
					whatToDo: "Diese TAOM Tools nutzen TAOM 2.0.29.5 auf Bannerlord 1.4.8 mit Coop 0.1.6, deshalb lassen sie dieses Modul in Ruhe. Folge für 1.5.7 der Anleitung im TAOM Download."
				},
				fr: {
					title: "Le serveur a le TAOM.CoopCompat du nouveau téléchargement TAOM",
					whatHappened: "Le TAOM.CoopCompat du dossier du serveur est celui du nouveau téléchargement TAOM pour Bannerlord 1.5.7, donc la vérification TAOM.CoopCompat du serveur a arrêté le démarrage. La sauvegarde n'était pas encore chargée, donc ta sauvegarde va bien.",
					whatToDo: "Ces outils TAOM font tourner TAOM 2.0.29.5 sur Bannerlord 1.4.8 avec Coop 0.1.6, donc ils ne touchent pas à ce module. Pour 1.5.7, suis les instructions du téléchargement TAOM lui même."
				},
				pt: {
					title: "O servidor tem o TAOM.CoopCompat do novo download do TAOM",
					whatHappened: "O TAOM.CoopCompat na pasta do servidor é o do novo download do TAOM para o Bannerlord 1.5.7, então a verificação do TAOM.CoopCompat do servidor parou o início. O save ainda não tinha carregado, então o seu save está bem.",
					whatToDo: "Estas ferramentas do TAOM rodam o TAOM 2.0.29.5 no Bannerlord 1.4.8 com o Coop 0.1.6, então elas não mexem nesse módulo. Para o 1.5.7, siga as instruções do próprio download do TAOM."
				},
				ru: {
					title: "На сервере TAOM.CoopCompat из новой загрузки TAOM",
					whatHappened: "TAOM.CoopCompat в папке сервера взят из новой загрузки TAOM для Bannerlord 1.5.7, поэтому проверка TAOM.CoopCompat на сервере остановила запуск. Сохранение ещё не загрузилось, так что с ним всё в порядке.",
					whatToDo: "Эти инструменты TAOM запускают TAOM 2.0.29.5 на Bannerlord 1.4.8 с Coop 0.1.6, поэтому они не трогают этот модуль. Для 1.5.7 следуйте инструкциям из самой загрузки TAOM."
				},
				tr: {
					title: "Sunucuda yeni TAOM indirmesindeki TAOM.CoopCompat var",
					whatHappened: "Sunucu klasöründeki TAOM.CoopCompat, Bannerlord 1.5.7 için yeni TAOM indirmesindeki sürüm, bu yüzden sunucunun TAOM.CoopCompat kontrolü başlatmayı durdurdu. Kayıt henüz yüklenmemişti, yani kaydın sağlam.",
					whatToDo: "Bu TAOM araçları TAOM 2.0.29.5 sürümünü Bannerlord 1.4.8 üzerinde Coop 0.1.6 ile çalıştırır, bu yüzden o modüle dokunmaz. 1.5.7 için TAOM indirmesinin kendi talimatlarını izle."
				},
				ja: {
					title: "サーバーに新しい TAOM ダウンロードの TAOM.CoopCompat があります",
					whatHappened: "サーバーフォルダーの TAOM.CoopCompat は Bannerlord 1.5.7 用の新しい TAOM ダウンロードに入っているもので、サーバーの TAOM.CoopCompat チェックが起動を止めました。セーブはまだ読み込まれていないので、セーブには問題ありません。",
					whatToDo: "これらの TAOM ツールは TAOM 2.0.29.5 を Bannerlord 1.4.8 と Coop 0.1.6 で動かすので、そのモジュールには手を付けません。1.5.7 では TAOM ダウンロード自体の手順に従ってください。"
				},
				ko: {
					title: "서버에 새 TAOM 다운로드의 TAOM.CoopCompat이 있어요",
					whatHappened: "서버 폴더의 TAOM.CoopCompat은 Bannerlord 1.5.7용 새 TAOM 다운로드에 들어 있는 거라서, 서버의 TAOM.CoopCompat 점검이 시작을 멈췄어요. 저장 파일은 아직 불러오기 전이라 문제가 없어요.",
					whatToDo: "이 TAOM 도구들은 Bannerlord 1.4.8에서 Coop 0.1.6과 함께 TAOM 2.0.29.5를 실행하니까 그 모듈은 건드리지 않아요. 1.5.7에서는 TAOM 다운로드에 있는 안내를 따르세요."
				},
				"zh-CN": {
					title: "服务器上是新版 TAOM 下载包里的 TAOM.CoopCompat",
					whatHappened: "服务器文件夹里的 TAOM.CoopCompat 是 Bannerlord 1.5.7 新版 TAOM 下载包里的那个，所以服务器的 TAOM.CoopCompat 检查停止了启动。当时还没有加载存档，所以你的存档没有问题。",
					whatToDo: "这些 TAOM 工具在 Bannerlord 1.4.8 上配合 Coop 0.1.6 运行 TAOM 2.0.29.5，所以不会动那个模块。1.5.7 请按照 TAOM 下载包自带的说明操作。"
				}
			}
		},
		{
			id: "taom-coopcompat-file-changed",
			side: "server",
			tools: ["taom"],
			priority: 92,
			category: "setup",
			match: { any: [{
				file: "server",
				regex: "(?i)TAOM\\.CoopCompat preflight failed.*does not match the wrapper pin|required TAOM\\.CoopCompat module descriptor is missing",
				newestOnly: !0
			}, {
				file: "hostConsole",
				regex: "(?i)TAOM\\.CoopCompat preflight failed.*does not match the wrapper pin|required TAOM\\.CoopCompat module descriptor is missing",
				newestOnly: !0
			}] },
			title: "A TAOM.CoopCompat file on the server changed or is gone",
			whatHappened: "A TAOM.CoopCompat file in the server folder is not the one the server expects, or its SubModule.xml is gone, so TAOM.CoopCompat stopped the start during its own check. Antivirus may have quarantined it. The save was not loaded yet, so your save is fine.",
			whatToDo: "Update the TAOM Server Tool and press Start server. It puts back the right file from the TAOM host kit. If it happens again, click Fix antivirus.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "ملف من TAOM.CoopCompat على الخادم تغيّر أو اختفى",
					whatHappened: "ملف من TAOM.CoopCompat في مجلد الخادم ليس الملف الذي يتوقعه الخادم، أو أن SubModule.xml الخاص به اختفى، لذلك أوقف TAOM.CoopCompat التشغيل أثناء فحصه الخاص. ربما وضعه برنامج مكافحة الفيروسات في الحجر. لم يكن الحفظ قد حُمّل بعد، لذلك حفظك سليم.",
					whatToDo: "حدّث TAOM Server Tool واضغط تشغيل الخادم. سيعيد الملف الصحيح من حزمة استضافة TAOM. إذا تكرر ذلك، انقر على إصلاح مكافح الفيروسات."
				},
				de: {
					title: "Eine Datei von TAOM.CoopCompat auf dem Server wurde geändert oder fehlt",
					whatHappened: "Eine Datei von TAOM.CoopCompat im Serverordner ist nicht die, die der Server erwartet, oder seine SubModule.xml fehlt, deshalb hat TAOM.CoopCompat den Start bei seiner eigenen Prüfung gestoppt. Vielleicht hat ein Antivirus sie in Quarantäne verschoben. Der Spielstand war noch nicht geladen, dein Spielstand ist also in Ordnung.",
					whatToDo: "Aktualisiere das TAOM Server Tool und drücke Server starten. Es legt die richtige Datei aus dem TAOM Host Kit zurück. Passiert das wieder, klicke auf Antivirus beheben."
				},
				fr: {
					title: "Un fichier TAOM.CoopCompat du serveur a changé ou a disparu",
					whatHappened: "Un fichier TAOM.CoopCompat du dossier du serveur n'est pas celui que le serveur attend, ou son SubModule.xml a disparu, donc TAOM.CoopCompat a arrêté le démarrage pendant sa propre vérification. Il se peut qu'un antivirus l'ait mis en quarantaine. La sauvegarde n'était pas encore chargée, donc ta sauvegarde va bien.",
					whatToDo: "Mets à jour le TAOM Server Tool et appuie sur Démarrer le serveur. Il remet le bon fichier depuis le kit d'hôte TAOM. Si ça recommence, clique sur Réparer l'antivirus."
				},
				pt: {
					title: "Um arquivo do TAOM.CoopCompat no servidor mudou ou sumiu",
					whatHappened: "Um arquivo do TAOM.CoopCompat na pasta do servidor não é o que o servidor espera, ou o SubModule.xml dele sumiu, então o TAOM.CoopCompat parou o início durante a própria verificação. Um antivírus pode ter colocado ele em quarentena. O save ainda não tinha carregado, então o seu save está bem.",
					whatToDo: "Atualize o TAOM Server Tool e aperte Iniciar servidor. Ele coloca de volta o arquivo certo do kit de host do TAOM. Se acontecer de novo, clique em Corrigir antivírus."
				},
				ru: {
					title: "Файл TAOM.CoopCompat на сервере изменился или пропал",
					whatHappened: "Файл TAOM.CoopCompat в папке сервера не тот, который ждёт сервер, или пропал его SubModule.xml, поэтому TAOM.CoopCompat остановил запуск во время своей проверки. Возможно, антивирус поместил его в карантин. Сохранение ещё не загрузилось, так что с ним всё в порядке.",
					whatToDo: "Обновите TAOM Server Tool и нажмите Запустить сервер. Он вернёт нужный файл из комплекта хоста TAOM. Если это повторится, нажмите Исправить антивирус."
				},
				tr: {
					title: "Sunucudaki bir TAOM.CoopCompat dosyası değişti ya da kayboldu",
					whatHappened: "Sunucu klasöründeki bir TAOM.CoopCompat dosyası sunucunun beklediği dosya değil ya da SubModule.xml dosyası kayıp, bu yüzden TAOM.CoopCompat kendi kontrolü sırasında başlatmayı durdurdu. Antivirüs onu karantinaya almış olabilir. Kayıt henüz yüklenmemişti, yani kaydın sağlam.",
					whatToDo: "TAOM Server Tool'u güncelle ve Sunucuyu başlat'a bas. Doğru dosyayı TAOM host kitinden geri koyar. Yine olursa Antivirüsü düzelt'e tıkla."
				},
				ja: {
					title: "サーバーの TAOM.CoopCompat のファイルが変わったか、なくなっています",
					whatHappened: "サーバーフォルダーの TAOM.CoopCompat のファイルがサーバーの想定と違うか、その SubModule.xml がなくなっていて、TAOM.CoopCompat が自身のチェックで起動を止めました。ウイルス対策ソフトが隔離した可能性があります。セーブはまだ読み込まれていないので、セーブには問題ありません。",
					whatToDo: "TAOM Server Tool を更新して「サーバーを起動」を押してください。TAOM のホストキットから正しいファイルを元に戻します。また起きた場合は、「ウイルス対策を修正」を押してください。"
				},
				ko: {
					title: "서버의 TAOM.CoopCompat 파일이 바뀌었거나 없어졌어요",
					whatHappened: "서버 폴더의 TAOM.CoopCompat 파일이 서버가 기대하는 파일이 아니거나 SubModule.xml이 없어져서, TAOM.CoopCompat이 자체 점검에서 시작을 멈췄어요. 백신이 격리했을 수 있어요. 저장 파일은 아직 불러오기 전이라 문제가 없어요.",
					whatToDo: "TAOM Server Tool을 업데이트하고 ‘서버 시작’을 누르세요. TAOM 호스트 키트에서 올바른 파일을 다시 넣어 줘요. 또 그러면 ‘백신 문제 해결’을 누르세요."
				},
				"zh-CN": {
					title: "服务器上的一个 TAOM.CoopCompat 文件被改动或不见了",
					whatHappened: "服务器文件夹里的一个 TAOM.CoopCompat 文件不是服务器要的那个，或者它的 SubModule.xml 不见了，所以 TAOM.CoopCompat 在自己的检查中停止了启动。可能是杀毒软件把它隔离了。当时还没有加载存档，所以你的存档没有问题。",
					whatToDo: "更新 TAOM Server Tool，然后点击“启动服务器”。它会从 TAOM 主机套件放回正确的文件。如果再次发生，请点击“修复杀毒软件问题”。"
				}
			}
		},
		{
			id: "coop-mod-common-dll-clash",
			side: "client",
			tools: ["coop"],
			priority: 89,
			category: "setup",
			match: { any: [{
				file: "crashStack",
				regex: "TypeLoadException: Could not load type 'Common\\.[^']+' from assembly 'Common, Version=(?!1\\.0\\.0\\.0\\b)(?<version>\\d+(?:\\.\\d+){1,3})"
			}] },
			title: "Another mod's Common.dll clashes with Coop",
			whatHappened: "The game loaded a Common.dll, version {version}, that isn't the one Coop comes with, so Coop could not load and the game closed while it loaded the mods.",
			whatToDo: "Another mod brings a file named Common.dll that clashes with Coop. Turn off the mod you added last, then Test to main menu.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "ملف Common.dll من مود آخر يتعارض مع Coop",
					whatHappened: "حمّلت اللعبة ملف Common.dll، الإصدار {version}، ليس الملف الذي يأتي مع Coop، فلم يستطع Coop التحميل وأُغلقت اللعبة أثناء تحميل المودات.",
					whatToDo: "يجلب مود آخر ملفًا اسمه Common.dll يتعارض مع Coop. أوقف المود الذي أضفته آخر مرة، ثم اضغط اختبار حتى القائمة الرئيسية."
				},
				de: {
					title: "Die Common.dll eines anderen Mods stört Coop",
					whatHappened: "Das Spiel hat eine Common.dll in Version {version} geladen, die nicht die von Coop ist, deshalb konnte Coop nicht laden und das Spiel hat sich beim Laden der Mods geschlossen.",
					whatToDo: "Ein anderer Mod bringt eine Datei namens Common.dll mit, die sich mit Coop nicht verträgt. Schalte den Mod aus, den du zuletzt hinzugefügt hast, und drücke dann Test bis Hauptmenü."
				},
				fr: {
					title: "Le Common.dll d'un autre mod entre en conflit avec Coop",
					whatHappened: "Le jeu a chargé un Common.dll, version {version}, qui n'est pas celui fourni avec Coop, donc Coop n'a pas pu se charger et le jeu s'est fermé pendant le chargement des mods.",
					whatToDo: "Un autre mod apporte un fichier nommé Common.dll qui entre en conflit avec Coop. Désactive le mod que tu as ajouté en dernier, puis clique sur Test jusqu'au menu principal."
				},
				pt: {
					title: "O Common.dll de outro mod entra em conflito com o Coop",
					whatHappened: "O jogo carregou um Common.dll, versão {version}, que não é o que vem com o Coop, então o Coop não carregou e o jogo fechou enquanto carregava os mods.",
					whatToDo: "Outro mod traz um arquivo chamado Common.dll que entra em conflito com o Coop. Desligue o mod que você adicionou por último e depois clique em Testar até o menu principal."
				},
				ru: {
					title: "Common.dll другого мода конфликтует с Coop",
					whatHappened: "Игра загрузила Common.dll версии {version}, который не идёт с Coop, поэтому Coop не смог загрузиться и игра закрылась во время загрузки модов.",
					whatToDo: "Другой мод приносит файл Common.dll, который конфликтует с Coop. Выключите мод, который вы добавили последним, затем нажмите Тест до главного меню."
				},
				tr: {
					title: "Başka bir modun Common.dll dosyası Coop ile çakışıyor",
					whatHappened: "Oyun Coop ile gelen olmayan, {version} sürümlü bir Common.dll yükledi, bu yüzden Coop yüklenemedi ve oyun modları yüklerken kapandı.",
					whatToDo: "Başka bir mod Coop ile çakışan Common.dll adlı bir dosya getiriyor. En son eklediğin modu kapat, sonra Ana menüye kadar test et'e tıkla."
				},
				ja: {
					title: "別の MOD の Common.dll が Coop と競合しています",
					whatHappened: "ゲームが、Coop に付属するものではない Common.dll（バージョン {version}）を読み込んだため、Coop が読み込めず、MOD を読み込み中にゲームが閉じました。",
					whatToDo: "別の MOD が、Coop と競合する Common.dll というファイルを持ち込んでいます。最後に追加した MOD をオフにして、「メインメニューまでテスト」を押してください。"
				},
				ko: {
					title: "다른 모드의 Common.dll이 Coop과 충돌해요",
					whatHappened: "게임이 Coop과 함께 오는 것이 아닌 Common.dll(버전 {version})을 불러와서 Coop이 로드되지 못했고, 모드를 불러오는 중에 게임이 닫혔어요.",
					whatToDo: "다른 모드가 Coop과 충돌하는 Common.dll이라는 파일을 가져와요. 마지막으로 추가한 모드를 끄고 ‘메인 메뉴까지 테스트’를 누르세요."
				},
				"zh-CN": {
					title: "另一个模组的 Common.dll 与 Coop 冲突",
					whatHappened: "游戏加载了一个版本为 {version} 的 Common.dll，它不是 Coop 自带的，所以 Coop 无法加载，游戏在加载模组时关闭了。",
					whatToDo: "另一个模组带来了一个名为 Common.dll 的文件，与 Coop 冲突。请关闭你最后添加的那个模组，然后点击“测试到主菜单”。"
				}
			}
		},
		{
			id: "server-client-coop-in-server-folder",
			side: "server",
			tools: ["coop", "ad1259"],
			priority: 90,
			category: "setup",
			match: { all: [{
				files: [
					"server",
					"serverLog",
					"hostConsole"
				],
				regex: "FileLoadException:\\s*Assembly with same name is already loaded"
			}, {
				files: [
					"server",
					"serverLog",
					"hostConsole"
				],
				regex: "\\bat\\s+[\\w.+`<>]*CoopDriver\\."
			}] },
			title: "Game Coop files are in the server folder",
			whatHappened: "A game (client) Coop was copied into this server folder, so the server can't load Coop (your save is fine).\nDedicatedServer\\engine\\Modules\\Coop",
			whatToDo: "In Steam, unsubscribe from Workshop item 3770450698, subscribe again and press Start server after the download. If you downloaded the server yourself, download it again and replace this DedicatedServer folder.",
			whatNotToDo: "Do not copy Coop files into the DedicatedServer folder or turn your mods off for this.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "ملفات Coop الخاصة باللعبة في مجلد الخادم",
					whatHappened: "نُسخ Coop الخاص باللعبة (العميل) إلى مجلد الخادم هذا، فلا يستطيع الخادم تحميل Coop (حفظك سليم).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "في Steam ألغِ الاشتراك في عنصر Workshop رقم 3770450698، ثم اشترك مجددًا واضغط تشغيل الخادم بعد التنزيل. إذا نزّلت الخادم بنفسك، فنزّله مرة أخرى وضع مجلد DedicatedServer الجديد مكان هذا.",
					whatNotToDo: "لا تنسخ ملفات Coop إلى مجلد DedicatedServer ولا توقف موداتك لهذا."
				},
				de: {
					title: "Coop Dateien aus dem Spiel liegen im Serverordner",
					whatHappened: "Ein Coop aus dem Spiel (Client) wurde in diesen Serverordner kopiert, deshalb kann der Server Coop nicht laden (dein Spielstand ist in Ordnung).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "Deabonniere in Steam das Workshop Objekt 3770450698, abonniere es erneut und drück nach dem Download auf Server starten. Wenn du den Server selbst heruntergeladen hast, lade ihn erneut herunter und ersetze diesen DedicatedServer Ordner.",
					whatNotToDo: "Kopier keine Coop Dateien in den DedicatedServer Ordner und schalte deine Mods dafür nicht aus."
				},
				fr: {
					title: "Des fichiers Coop du jeu sont dans le dossier du serveur",
					whatHappened: "Un Coop du jeu (client) a été copié dans ce dossier du serveur, donc le serveur ne peut pas charger Coop (ta sauvegarde va bien).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "Dans Steam, annule ton abonnement à l'objet Workshop 3770450698, puis reprends l'abonnement et clique sur Démarrer le serveur après le téléchargement. Si tu as téléchargé le serveur à part, refais le téléchargement et remplace ce dossier DedicatedServer.",
					whatNotToDo: "Ne copie pas de fichiers Coop dans le dossier DedicatedServer et ne désactive pas tes mods pour ça."
				},
				pt: {
					title: "Arquivos do Coop do jogo estão na pasta do servidor",
					whatHappened: "Um Coop do jogo (cliente) foi copiado para esta pasta do servidor, então o servidor não consegue carregar o Coop (seu save está bem).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "Na Steam, cancele a inscrição no item 3770450698 da Workshop, faça a inscrição de novo e aperte Iniciar servidor depois do download. Se você baixou o servidor por conta própria, baixe de novo e coloque a pasta DedicatedServer nova no lugar desta.",
					whatNotToDo: "Não copie arquivos do Coop para a pasta DedicatedServer nem desligue seus mods por causa disso."
				},
				ru: {
					title: "Файлы Coop из игры лежат в папке сервера",
					whatHappened: "В эту папку сервера скопирован Coop из игры (клиентский), поэтому сервер не может загрузить Coop (с сохранением всё в порядке).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "В Steam отпишись от предмета Workshop 3770450698, подпишись снова и нажми Запустить сервер после загрузки. Если ты скачал сервер сам, скачай его заново и замени эту папку DedicatedServer.",
					whatNotToDo: "Не копируй файлы Coop в папку DedicatedServer и не выключай моды из за этого."
				},
				tr: {
					title: "Oyunun Coop dosyaları sunucu klasöründe",
					whatHappened: "Bu sunucu klasörüne oyunun (istemci) Coop'u kopyalanmış, bu yüzden sunucu Coop'u yükleyemiyor (kaydın sağlam).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "Steam'de 3770450698 numaralı Workshop öğesinden aboneliğini kaldır, yeniden abone ol ve indirme bitince Sunucuyu başlat'a bas. Sunucuyu kendin indirdiysen yeniden indir ve bu DedicatedServer klasörünün yerine koy.",
					whatNotToDo: "DedicatedServer klasörüne Coop dosyası kopyalama ve bunun için modlarını kapatma."
				},
				ja: {
					title: "ゲーム用の Coop がサーバーフォルダーにあります",
					whatHappened: "ゲーム（クライアント）用の Coop がこのサーバーフォルダーにコピーされているため、サーバーは Coop を読み込めません（セーブは無事です）。\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "Steam で Workshop アイテム 3770450698 をサブスクライブ解除してもう一度サブスクライブし、ダウンロード後に「サーバーを起動」を押してください。サーバーを自分でダウンロードした場合は、もう一度ダウンロードしてこの DedicatedServer フォルダーと入れ替えてください。",
					whatNotToDo: "DedicatedServer フォルダーに Coop のファイルをコピーしたり、これで MOD をオフにしたりしないでください。"
				},
				ko: {
					title: "게임용 Coop 파일이 서버 폴더에 있어요",
					whatHappened: "게임(클라이언트)용 Coop이 이 서버 폴더에 복사돼서 서버가 Coop을 불러올 수 없어요(저장 파일은 괜찮아요).\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "Steam에서 Workshop 항목 3770450698의 구독을 취소하고 다시 구독한 뒤, 다운로드가 끝나면 ‘서버 시작’을 누르세요. 서버를 직접 받았다면 다시 받아서 이 DedicatedServer 폴더를 바꾸세요.",
					whatNotToDo: "DedicatedServer 폴더에 Coop 파일을 복사하거나 이 일로 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "游戏版 Coop 文件在服务器文件夹里",
					whatHappened: "一份游戏（客户端）版的 Coop 被复制到了这个服务器文件夹，所以服务器无法加载 Coop（你的存档没有问题）。\nDedicatedServer\\engine\\Modules\\Coop",
					whatToDo: "在 Steam 中取消订阅 Workshop 物品 3770450698，再重新订阅，下载完成后点击“启动服务器”。如果你是自己下载的服务器，请重新下载并替换这个 DedicatedServer 文件夹。",
					whatNotToDo: "不要把 Coop 文件复制到 DedicatedServer 文件夹，也不要为此关闭你的模组。"
				}
			}
		},
		{
			id: "coop-ds-war-sails-save-mismatch",
			side: "server",
			tools: [
				"coop",
				"ad1259",
				"taom",
				"be"
			],
			priority: 90,
			category: "setup",
			match: {
				exitCodes: [9],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\[DedicatedServer\\] FATAL: save .+ was (?:not )?created with NavalDLC"
				}, {
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					contains: "\"refusal\":\"save-mismatch\""
				}]
			},
			title: "Save and server differ on War Sails",
			whatHappened: "This save and the server don't agree on War Sails (NavalDLC), but your save is not damaged.",
			whatToDo: "Pick a save made without War Sails, or start a new campaign. If \"warSails\" is true in mod-config.json in\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nset it to false, then press Start server again.",
			whatNotToDo: "Don't edit the save or turn NavalDLC on for this.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "الحفظ والخادم مختلفان في War Sails",
					whatHappened: "هذا الحفظ والخادم لا يتفقان على War Sails (NavalDLC)، لكن حفظك ليس تالفًا.",
					whatToDo: "اختر حفظًا صُنع بدون War Sails، أو ابدأ حملة جديدة. إذا كانت قيمة \"warSails\" هي true في mod-config.json داخل\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nفاجعلها false، ثم اضغط تشغيل الخادم مرة أخرى.",
					whatNotToDo: "لا تعدّل الحفظ ولا تشغّل NavalDLC لهذا السبب."
				},
				de: {
					title: "Spielstand und Server passen bei War Sails nicht",
					whatHappened: "Dieser Spielstand und der Server stimmen bei War Sails (NavalDLC) nicht überein, aber dein Spielstand ist nicht beschädigt.",
					whatToDo: "Wähle einen Spielstand ohne War Sails oder starte eine neue Kampagne. Wenn \"warSails\" in mod-config.json in\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nauf true steht, setz es auf false und drück dann noch einmal auf Server starten.",
					whatNotToDo: "Bearbeite dafür nicht den Spielstand und schalte NavalDLC nicht ein."
				},
				fr: {
					title: "La sauvegarde et le serveur diffèrent sur War Sails",
					whatHappened: "Cette sauvegarde et le serveur ne sont pas d'accord sur War Sails (NavalDLC), mais ta sauvegarde n'est pas abîmée.",
					whatToDo: "Choisis une sauvegarde faite sans War Sails, ou démarre une nouvelle campagne. Si \"warSails\" vaut true dans mod-config.json dans\nDocuments\\Mount and Blade II Bannerlord\\CoopData\npasse sa valeur à false, puis clique de nouveau sur Démarrer le serveur.",
					whatNotToDo: "Ne modifie pas la sauvegarde et n'active pas NavalDLC pour ça."
				},
				pt: {
					title: "Save e servidor diferem no War Sails",
					whatHappened: "Este save e o servidor não concordam sobre o War Sails (NavalDLC), mas seu save não está danificado.",
					whatToDo: "Escolha um save feito sem War Sails, ou comece uma campanha nova. Se \"warSails\" estiver true no mod-config.json em\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nmude para false e depois clique em Iniciar servidor de novo.",
					whatNotToDo: "Não edite o save nem ligue o NavalDLC por causa disso."
				},
				ru: {
					title: "Сохранение и сервер расходятся по War Sails",
					whatHappened: "Это сохранение и сервер не совпадают по War Sails (NavalDLC), но твоё сохранение не повреждено.",
					whatToDo: "Выбери сохранение, сделанное без War Sails, или начни новую кампанию. Если \"warSails\" стоит true в mod-config.json в папке\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nпоставь false и снова нажми Запустить сервер.",
					whatNotToDo: "Не редактируй сохранение и не включай NavalDLC из за этого."
				},
				tr: {
					title: "Kayıt ve sunucu War Sails'te uyuşmuyor",
					whatHappened: "Bu kayıt ve sunucu War Sails (NavalDLC) konusunda uyuşmuyor, ama kaydın bozuk değil.",
					whatToDo: "War Sails olmadan yapılmış bir kayıt seç ya da yeni bir sefer başlat. Şu klasördeki mod-config.json içinde \"warSails\" true ise\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nfalse yap, sonra Sunucuyu başlat düğmesine tekrar bas.",
					whatNotToDo: "Bunun için kaydı düzenleme ve NavalDLC'yi açma."
				},
				ja: {
					title: "セーブとサーバーで War Sails の設定が違います",
					whatHappened: "このセーブとサーバーで War Sails (NavalDLC) の設定が合っていませんが、セーブは壊れていません。",
					whatToDo: "War Sails なしで作ったセーブを選ぶか、新しいキャンペーンを始めてください。次の場所の mod-config.json で \"warSails\" が true なら false に変えてから、もう一度「サーバーを起動」を押してください。\nDocuments\\Mount and Blade II Bannerlord\\CoopData",
					whatNotToDo: "このために、セーブを編集したり NavalDLC をオンにしたりしないでください。"
				},
				ko: {
					title: "저장 파일과 서버의 War Sails 설정이 달라요",
					whatHappened: "이 저장 파일과 서버의 War Sails (NavalDLC) 설정이 맞지 않지만, 저장 파일은 손상되지 않았어요.",
					whatToDo: "War Sails 없이 만든 저장 파일을 고르거나 새 캠페인을 시작하세요. 아래 위치의 mod-config.json에서 \"warSails\"가 true라면 false로 바꾼 다음 ‘서버 시작’을 다시 누르세요.\nDocuments\\Mount and Blade II Bannerlord\\CoopData",
					whatNotToDo: "이 때문에 저장 파일을 고치거나 NavalDLC를 켜지 마세요."
				},
				"zh-CN": {
					title: "存档和服务器的 War Sails 设置不同",
					whatHappened: "这个存档和服务器在 War Sails (NavalDLC) 上设置不一致，但你的存档没有损坏。",
					whatToDo: "请选择一个没用 War Sails 创建的存档，或者开始一个新战役。如果下面这个位置的 mod-config.json 里 \"warSails\" 是 true，请改成 false，然后再点击一次“启动服务器”。\nDocuments\\Mount and Blade II Bannerlord\\CoopData",
					whatNotToDo: "不要为此编辑存档，也不要打开 NavalDLC。"
				}
			}
		},
		{
			id: "coop-ds-war-sails-setup",
			side: "server",
			tools: [
				"coop",
				"ad1259",
				"taom",
				"be"
			],
			priority: 90,
			category: "setup",
			match: {
				exitCodes: [10],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\[DedicatedServer\\] FATAL: [^\\r\\n]*(?:\"warSails\"|NavalDLC)"
				}, {
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					contains: "\"refusal\":\"unsupported\""
				}]
			},
			title: "This War Sails setup can't run",
			whatHappened: "\"warSails\" in mod-config.json and NavalDLC in the module list don't agree, or this Coop has no War Sails. Your save is fine.",
			whatToDo: "These tools can't host War Sails yet, so open mod-config.json in\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nset \"warSails\" to false and turn NavalDLC off in the server's module list. Then press Start server again.",
			whatNotToDo: "Don't turn your other mods off for this.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "إعداد War Sails هذا لا يمكن تشغيله",
					whatHappened: "قيمة \"warSails\" في mod-config.json ووجود NavalDLC في قائمة الوحدات لا يتفقان، أو أن Coop هذا ليس فيه War Sails. حفظك سليم.",
					whatToDo: "هذه الأدوات لا تستطيع استضافة War Sails بعد، لذلك افتح mod-config.json داخل\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nواجعل \"warSails\" بقيمة false، وأوقف NavalDLC في قائمة وحدات الخادم. ثم اضغط تشغيل الخادم مرة أخرى.",
					whatNotToDo: "لا توقف موداتك الأخرى لهذا السبب."
				},
				de: {
					title: "Dieses War Sails Setup kann nicht laufen",
					whatHappened: "\"warSails\" in mod-config.json und NavalDLC in der Modulliste passen nicht zusammen, oder dieses Coop hat kein War Sails. Dein Spielstand ist in Ordnung.",
					whatToDo: "Diese Tools können War Sails noch nicht hosten, also öffne mod-config.json in\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nsetze \"warSails\" auf false und schalte NavalDLC in der Modulliste des Servers aus. Drück dann noch einmal auf Server starten.",
					whatNotToDo: "Schalte deine anderen Mods dafür nicht aus."
				},
				fr: {
					title: "Ce réglage de War Sails ne peut pas tourner",
					whatHappened: "\"warSails\" dans mod-config.json et NavalDLC dans la liste des modules ne vont pas ensemble, ou ce Coop n'a pas War Sails. Ta sauvegarde va bien.",
					whatToDo: "Ces outils ne peuvent pas encore héberger War Sails, donc ouvre mod-config.json dans\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nmets \"warSails\" à false, et désactive NavalDLC dans la liste des modules du serveur. Puis clique de nouveau sur Démarrer le serveur.",
					whatNotToDo: "Ne désactive pas tes autres mods pour ça."
				},
				pt: {
					title: "Esta configuração de War Sails não roda",
					whatHappened: "O \"warSails\" no mod-config.json e o NavalDLC na lista de módulos não batem, ou este Coop não tem War Sails. Seu save está bem.",
					whatToDo: "Estas ferramentas ainda não conseguem hospedar War Sails, então abra o mod-config.json em\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nmude \"warSails\" para false e desligue o NavalDLC na lista de módulos do servidor. Depois clique em Iniciar servidor de novo.",
					whatNotToDo: "Não desligue seus outros mods por causa disso."
				},
				ru: {
					title: "Такая настройка War Sails не запустится",
					whatHappened: "\"warSails\" в mod-config.json и NavalDLC в списке модулей не совпадают, или в этом Coop нет War Sails. С сохранением всё в порядке.",
					whatToDo: "Эти программы пока не умеют запускать сервер с War Sails, поэтому открой mod-config.json в папке\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nпоставь \"warSails\" в false и выключи NavalDLC в списке модулей сервера. Потом снова нажми Запустить сервер.",
					whatNotToDo: "Не выключай другие моды из за этого."
				},
				tr: {
					title: "Bu War Sails ayarı çalışamaz",
					whatHappened: "mod-config.json içindeki \"warSails\" ile modül listesindeki NavalDLC uyuşmuyor ya da bu Coop'ta War Sails yok. Kaydın sağlam.",
					whatToDo: "Bu araçlar henüz War Sails barındıramıyor, bu yüzden şu klasördeki mod-config.json dosyasını aç\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n\"warSails\" değerini false yap ve sunucunun modül listesinde NavalDLC'yi kapat. Sonra Sunucuyu başlat düğmesine tekrar bas.",
					whatNotToDo: "Bunun için diğer modlarını kapatma."
				},
				ja: {
					title: "この War Sails の設定では動きません",
					whatHappened: "mod-config.json の \"warSails\" とモジュールリストの NavalDLC が食い違っているか、この Coop に War Sails が入っていません。セーブは無事です。",
					whatToDo: "これらのツールはまだ War Sails をホストできないので、次の場所の mod-config.json を開いて、\"warSails\" を false にし、サーバーのモジュールリストで NavalDLC をオフにしてください。\nDocuments\\Mount and Blade II Bannerlord\\CoopData\nそのあと、もう一度「サーバーを起動」を押してください。",
					whatNotToDo: "このために、ほかの MOD をオフにしないでください。"
				},
				ko: {
					title: "이 War Sails 설정으로는 실행할 수 없어요",
					whatHappened: "mod-config.json의 \"warSails\"와 모듈 목록의 NavalDLC가 서로 맞지 않거나, 이 Coop에 War Sails가 없어요. 저장 파일은 괜찮아요.",
					whatToDo: "이 도구들은 아직 War Sails를 호스트할 수 없으니, 아래 위치의 mod-config.json을 열어 \"warSails\"를 false로 바꾸고, 서버 모듈 목록에서 NavalDLC를 끄세요.\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n그런 다음 ‘서버 시작’을 다시 누르세요.",
					whatNotToDo: "이 때문에 다른 모드를 끄지 마세요."
				},
				"zh-CN": {
					title: "这个 War Sails 设置无法运行",
					whatHappened: "mod-config.json 里的 \"warSails\" 和模块列表里的 NavalDLC 不一致，或者这个 Coop 里没有 War Sails。你的存档没有问题。",
					whatToDo: "这些工具目前还不能托管 War Sails，所以请打开下面这个位置的 mod-config.json，把 \"warSails\" 设为 false，并在服务器的模块列表里关闭 NavalDLC。\nDocuments\\Mount and Blade II Bannerlord\\CoopData\n然后再点击一次“启动服务器”。",
					whatNotToDo: "不要为此关闭你的其他模组。"
				}
			}
		},
		{
			id: "coop-ds-save-did-not-load",
			side: "server",
			tools: [
				"coop",
				"ad1259",
				"taom",
				"be"
			],
			priority: 80,
			category: "setup",
			match: {
				exitCodes: [11],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\[DedicatedServer\\] FATAL: save '(?<save>[^'\\r\\n]+)' did not start loading"
				}]
			},
			title: "The save did not load",
			whatHappened: "The save {save} did not start loading, maybe because it is damaged or Coop hit an error.",
			whatToDo: "Put back a backup from before this happened, or pick another save, then press Start server. If it happens again, send the server crash report.",
			whatNotToDo: "Don't delete the save or press Start server again and again on it.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "الحفظ لم يُحمَّل",
					whatHappened: "لم يبدأ تحميل الحفظ {save}، ربما لأنه تالف أو لأن Coop واجه خطأ.",
					whatToDo: "أرجع نسخة احتياطية من قبل حدوث هذا، أو اختر حفظًا آخر، ثم اضغط تشغيل الخادم. إذا تكرر ذلك، فأرسل تقرير انهيار الخادم.",
					whatNotToDo: "لا تحذف الحفظ ولا تضغط تشغيل الخادم مرة بعد مرة عليه."
				},
				de: {
					title: "Der Spielstand wurde nicht geladen",
					whatHappened: "Der Spielstand {save} hat nicht angefangen zu laden, vielleicht weil er beschädigt ist oder Coop auf einen Fehler gestoßen ist.",
					whatToDo: "Spiel ein Backup von vor diesem Problem zurück oder wähle einen anderen Spielstand und drück dann Server starten. Wenn es wieder passiert, schick den Absturzbericht des Servers.",
					whatNotToDo: "Lösch den Spielstand nicht und drück nicht immer wieder Server starten damit."
				},
				fr: {
					title: "La sauvegarde ne s'est pas chargée",
					whatHappened: "La sauvegarde {save} n'a pas commencé à charger, probablement parce qu'elle est abîmée ou que Coop a rencontré une erreur.",
					whatToDo: "Remets une sauvegarde de secours d'avant le problème, ou choisis une autre sauvegarde, puis clique sur Démarrer le serveur. Si ça recommence, envoie le rapport de plantage du serveur.",
					whatNotToDo: "Ne supprime pas la sauvegarde et ne clique pas sans arrêt sur Démarrer le serveur avec elle."
				},
				pt: {
					title: "O save não carregou",
					whatHappened: "O save {save} não começou a carregar, talvez porque está danificado ou o Coop encontrou um erro.",
					whatToDo: "Restaure um backup de antes disso, ou escolha outro save, depois clique em Iniciar servidor. Se acontecer de novo, envie o relatório de crash do servidor.",
					whatNotToDo: "Não apague o save nem clique em Iniciar servidor de novo e de novo com ele."
				},
				ru: {
					title: "Сохранение не загрузилось",
					whatHappened: "Сохранение {save} не начало загружаться, возможно, оно повреждено или Coop столкнулся с ошибкой.",
					whatToDo: "Верни резервную копию из времени до этого или выбери другое сохранение, потом нажми Запустить сервер. Если это повторится, отправь отчёт о вылете сервера.",
					whatNotToDo: "Не удаляй сохранение и не нажимай Запустить сервер с ним снова и снова."
				},
				tr: {
					title: "Kayıt yüklenmedi",
					whatHappened: "{save} kaydı yüklenmeye başlamadı, belki bozuk ya da Coop bir hatayla karşılaştı.",
					whatToDo: "Bu olmadan önceki bir yedeği geri yükle ya da başka bir kayıt seç, sonra Sunucuyu başlat'a bas. Yine olursa sunucu çökme raporunu gönder.",
					whatNotToDo: "Kaydı silme ve aynı kayıtla Sunucuyu başlat'a tekrar tekrar basma."
				},
				ja: {
					title: "セーブを読み込めませんでした",
					whatHappened: "セーブ {save} は、壊れているか Coop でエラーが起きたためか、読み込みが始まりませんでした。",
					whatToDo: "この問題より前のバックアップを戻すか別のセーブを選んでから、「サーバーを起動」を押してください。また起きたら、サーバーのクラッシュレポートを送ってください。",
					whatNotToDo: "セーブを削除したり、同じセーブで何度も「サーバーを起動」を押したりしないでください。"
				},
				ko: {
					title: "저장 파일을 불러오지 못했어요",
					whatHappened: "저장 파일 {save}의 불러오기가 시작되지 않았는데, 파일이 손상됐거나 Coop에서 오류가 났을 수 있어요.",
					whatToDo: "이 일이 있기 전의 백업을 되돌리거나 다른 저장 파일을 고른 다음 ‘서버 시작’을 누르세요. 또 생기면 서버 충돌 보고서를 보내세요.",
					whatNotToDo: "저장 파일을 지우거나 같은 저장 파일로 ‘서버 시작’을 계속 누르지 마세요."
				},
				"zh-CN": {
					title: "存档没有加载",
					whatHappened: "存档 {save} 没有开始加载，可能是存档损坏，或者 Coop 遇到了错误。",
					whatToDo: "恢复出问题之前的备份，或者选择另一个存档，然后点击“启动服务器”。如果再次发生，请发送服务器崩溃报告。",
					whatNotToDo: "不要删除存档，也不要用这个存档反复点击“启动服务器”。"
				}
			}
		},
		{
			id: "coop-server-launcher-module-missing",
			side: "server",
			tools: [
				"coop",
				"ad1259",
				"taom",
				"be"
			],
			priority: 70,
			category: "setup",
			match: {
				exitCodes: [7, 8],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					contains: "[BannerlordCoopServer] FATAL: "
				}, {
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "(?i)dev module re-stage failed"
				}]
			},
			title: "The server launcher can't find a module",
			whatHappened: "Coop's server launcher could not find or copy a module from the server's module list, so the server stopped.",
			whatToDo: "Allow the server folder in your antivirus if it took a file, then press Start server again. If it still stops, download the Coop server again.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "مشغّل الخادم لا يجد وحدة",
					whatHappened: "لم يستطع مشغّل خادم Coop العثور على وحدة من قائمة وحدات الخادم أو نسخها، لذلك توقف الخادم.",
					whatToDo: "اسمح لمجلد الخادم في برنامج مكافحة الفيروسات إذا أخذ ملفًا، ثم اضغط تشغيل الخادم مرة أخرى. إذا توقف مجددًا، فنزّل خادم Coop مرة أخرى."
				},
				de: {
					title: "Der Serverstarter findet ein Modul nicht",
					whatHappened: "Der Serverstarter von Coop konnte ein Modul aus der Modulliste des Servers nicht finden oder nicht kopieren, deshalb hat der Server gestoppt.",
					whatToDo: "Erlaube den Serverordner in deinem Virenscanner, falls er eine Datei genommen hat, und drück dann noch einmal auf Server starten. Wenn er weiter stoppt, lade den Coop Server erneut herunter."
				},
				fr: {
					title: "Le lanceur du serveur ne trouve pas un module",
					whatHappened: "Le lanceur du serveur de Coop n'a pas pu trouver ou copier un module de la liste des modules du serveur, donc le serveur s'est arrêté.",
					whatToDo: "Autorise le dossier du serveur dans ton antivirus s'il a pris un fichier, puis clique de nouveau sur Démarrer le serveur. S'il s'arrête encore, télécharge de nouveau le serveur Coop."
				},
				pt: {
					title: "O inicializador do servidor não acha um módulo",
					whatHappened: "O inicializador do servidor do Coop não conseguiu achar ou copiar um módulo da lista de módulos do servidor, então o servidor parou.",
					whatToDo: "Libere a pasta do servidor no seu antivírus se ele pegou um arquivo, depois clique em Iniciar servidor de novo. Se ainda parar, baixe o servidor do Coop de novo."
				},
				ru: {
					title: "Загрузчик сервера не находит модуль",
					whatHappened: "Загрузчик сервера Coop не смог найти или скопировать модуль из списка модулей сервера, поэтому сервер остановился.",
					whatToDo: "Разреши папку сервера в антивирусе, если он забрал файл, потом снова нажми Запустить сервер. Если сервер всё ещё останавливается, скачай сервер Coop заново."
				},
				tr: {
					title: "Sunucu başlatıcısı bir modülü bulamıyor",
					whatHappened: "Coop'un sunucu başlatıcısı, sunucunun modül listesindeki bir modülü bulamadı ya da kopyalayamadı, bu yüzden sunucu durdu.",
					whatToDo: "Antivirüs bir dosyayı aldıysa sunucu klasörüne izin ver, sonra Sunucuyu başlat düğmesine tekrar bas. Hâlâ duruyorsa Coop sunucusunu yeniden indir."
				},
				ja: {
					title: "サーバーランチャーがモジュールを見つけられません",
					whatHappened: "Coop のサーバーランチャーがサーバーのモジュールリストにあるモジュールを見つけられないかコピーできず、サーバーが止まりました。",
					whatToDo: "ウイルス対策ソフトがファイルを取っていたらサーバーフォルダーを許可し、「サーバーを起動」をもう一度押してください。それでも止まるなら、Coop サーバーをもう一度ダウンロードしてください。"
				},
				ko: {
					title: "서버 실행기가 모듈을 찾지 못해요",
					whatHappened: "Coop 서버 실행기가 서버 모듈 목록의 모듈을 찾거나 복사하지 못해서 서버가 멈췄어요.",
					whatToDo: "백신이 파일을 가져갔다면 서버 폴더를 허용하고 ‘서버 시작’을 다시 누르세요. 그래도 멈추면 Coop 서버를 다시 받으세요."
				},
				"zh-CN": {
					title: "服务器启动器找不到一个模块",
					whatHappened: "Coop 的服务器启动器找不到或无法复制服务器模块列表里的一个模块，所以服务器停止了。",
					whatToDo: "如果杀毒软件拿走了文件，就在杀毒软件里放行服务器文件夹，然后再次点击“启动服务器”。如果还是停止，请重新下载 Coop 服务器。"
				}
			}
		},
		{
			id: "join-server-needs-war-sails",
			side: "client",
			tools: [
				"coop",
				"ad1259",
				"taom",
				"be"
			],
			priority: 65,
			category: "mod-mismatch",
			match: { any: [{
				file: "coopClient",
				regex: "To join the server the module (?:'NavalDLC'|'[^'\\r\\n]*' \\(NavalDLC\\)) with version"
			}] },
			title: "This server runs War Sails",
			whatHappened: "The server needs War Sails (NavalDLC), and your game doesn't have it on. The Coodsz tools can't host or join War Sails servers yet, so this server was not set up with them.",
			whatToDo: "Ask the host to start a server without War Sails, or join another server.",
			reportNeeded: !1,
			labels: ["join"],
			translations: {
				ar: {
					title: "هذا الخادم يعمل مع War Sails",
					whatHappened: "الخادم يحتاج War Sails (NavalDLC)، ولعبتك ليس فيها مفعّلًا. أدوات Coodsz لا تستطيع بعد استضافة خوادم War Sails أو الانضمام إليها، لذلك هذا الخادم لم يُعدّ بها.",
					whatToDo: "اطلب من المضيف تشغيل خادم بدون War Sails، أو انضم إلى خادم آخر."
				},
				de: {
					title: "Dieser Server läuft mit War Sails",
					whatHappened: "Der Server braucht War Sails (NavalDLC), und in deinem Spiel ist es nicht an. Die Coodsz Tools können War Sails Server noch nicht hosten oder ihnen beitreten, also wurde dieser Server nicht mit ihnen eingerichtet.",
					whatToDo: "Bitte den Host, einen Server ohne War Sails zu starten, oder tritt einem anderen Server bei."
				},
				fr: {
					title: "Ce serveur utilise War Sails",
					whatHappened: "Le serveur demande War Sails (NavalDLC), et il n'est pas activé dans ton jeu. Les outils Coodsz ne peuvent pas encore héberger ni rejoindre des serveurs War Sails, donc ce serveur n'a pas été préparé avec eux.",
					whatToDo: "Demande à l'hôte de lancer un serveur sans War Sails, ou rejoins un autre serveur."
				},
				pt: {
					title: "Este servidor usa War Sails",
					whatHappened: "O servidor precisa do War Sails (NavalDLC), e ele não está ligado no seu jogo. As ferramentas Coodsz ainda não conseguem hospedar nem entrar em servidores com War Sails, então este servidor não foi preparado com elas.",
					whatToDo: "Peça ao host para iniciar um servidor sem War Sails, ou entre em outro servidor."
				},
				ru: {
					title: "Этот сервер работает с War Sails",
					whatHappened: "Серверу нужен War Sails (NavalDLC), а в твоей игре он не включён. Программы Coodsz пока не умеют запускать серверы с War Sails или подключаться к ним, так что этот сервер настроен не ими.",
					whatToDo: "Попроси хоста запустить сервер без War Sails или подключись к другому серверу."
				},
				tr: {
					title: "Bu sunucu War Sails ile çalışıyor",
					whatHappened: "Sunucu War Sails (NavalDLC) istiyor ve oyununda açık değil. Coodsz araçları henüz War Sails sunucularını barındıramıyor ve onlara katılamıyor, yani bu sunucu onlarla kurulmadı.",
					whatToDo: "Ev sahibinden War Sails olmadan bir sunucu başlatmasını iste ya da başka bir sunucuya katıl."
				},
				ja: {
					title: "このサーバーは War Sails で動いています",
					whatHappened: "サーバーは War Sails (NavalDLC) を必要としていますが、お使いのゲームではオンになっていません。Coodsz のツールはまだ War Sails のサーバーをホストも参加もできないため、このサーバーはツールで設定されていません。",
					whatToDo: "ホストに War Sails なしのサーバーを起動してもらうか、別のサーバーに参加してください。"
				},
				ko: {
					title: "이 서버는 War Sails로 실행돼요",
					whatHappened: "서버에는 War Sails (NavalDLC)가 필요한데, 내 게임에는 켜져 있지 않아요. Coodsz 도구는 아직 War Sails 서버를 호스트하거나 접속할 수 없어서, 이 서버는 도구로 설정되지 않았어요.",
					whatToDo: "호스트에게 War Sails 없는 서버를 시작해 달라고 부탁하거나, 다른 서버에 접속하세요."
				},
				"zh-CN": {
					title: "这个服务器运行着 War Sails",
					whatHappened: "服务器需要 War Sails (NavalDLC)，而你的游戏里没有开启它。Coodsz 工具目前还不能托管或加入 War Sails 服务器，所以这个服务器不是用它们设置的。",
					whatToDo: "请让主机启动一个没有 War Sails 的服务器，或者加入别的服务器。"
				}
			}
		},
		{
			id: "join-war-sails-on-in-game",
			side: "client",
			tools: [
				"coop",
				"ad1259",
				"taom",
				"be"
			],
			priority: 65,
			category: "mod-mismatch",
			match: { any: [{
				file: "coopClient",
				regex: "DLC is not supported\\.[^\\r\\n]*\\bNavalDLC\\b"
			}] },
			title: "War Sails is on in your game",
			whatHappened: "The server refused you because War Sails (NavalDLC) is on in your game, and this server doesn't run War Sails.",
			whatToDo: "Start the game from the Coodsz launcher, which leaves War Sails off, or turn NavalDLC off in the game's own launcher. Then join again.",
			reportNeeded: !1,
			labels: ["join"],
			translations: {
				ar: {
					title: "War Sails مفعّل في لعبتك",
					whatHappened: "رفضك الخادم لأن War Sails (NavalDLC) مفعّل في لعبتك، وهذا الخادم لا يعمل مع War Sails.",
					whatToDo: "شغّل اللعبة من مشغّل Coodsz، فهو يبقي War Sails متوقفًا، أو أوقف NavalDLC في مشغّل اللعبة نفسه. ثم انضم مرة أخرى."
				},
				de: {
					title: "War Sails ist in deinem Spiel an",
					whatHappened: "Der Server hat dich abgewiesen, weil War Sails (NavalDLC) in deinem Spiel an ist und dieser Server kein War Sails hat.",
					whatToDo: "Starte das Spiel aus dem Coodsz Launcher, der War Sails aus lässt, oder schalte NavalDLC im Launcher des Spiels aus. Tritt dann wieder bei."
				},
				fr: {
					title: "War Sails est activé dans ton jeu",
					whatHappened: "Le serveur t'a refusé parce que War Sails (NavalDLC) est activé dans ton jeu, et ce serveur n'utilise pas War Sails.",
					whatToDo: "Lance le jeu depuis le lanceur Coodsz, qui laisse War Sails désactivé, ou désactive NavalDLC dans le lanceur du jeu. Puis rejoins de nouveau."
				},
				pt: {
					title: "O War Sails está ligado no seu jogo",
					whatHappened: "O servidor recusou você porque o War Sails (NavalDLC) está ligado no seu jogo, e este servidor não usa War Sails.",
					whatToDo: "Abra o jogo pelo launcher Coodsz, que deixa o War Sails desligado, ou desligue o NavalDLC no launcher do próprio jogo. Depois entre de novo."
				},
				ru: {
					title: "В твоей игре включён War Sails",
					whatHappened: "Сервер не пустил тебя, потому что в твоей игре включён War Sails (NavalDLC), а этот сервер работает без War Sails.",
					whatToDo: "Запусти игру из лаунчера Coodsz, он оставляет War Sails выключенным, или выключи NavalDLC в лаунчере самой игры. Потом подключись снова."
				},
				tr: {
					title: "Oyununda War Sails açık",
					whatHappened: "Sunucu seni reddetti, çünkü oyununda War Sails (NavalDLC) açık ve bu sunucu War Sails ile çalışmıyor.",
					whatToDo: "Oyunu War Sails'i kapalı bırakan Coodsz başlatıcısından aç ya da oyunun kendi başlatıcısında NavalDLC'yi kapat. Sonra yeniden katıl."
				},
				ja: {
					title: "お使いのゲームで War Sails がオンになっています",
					whatHappened: "お使いのゲームで War Sails (NavalDLC) がオンになっていて、このサーバーは War Sails で動いていないため、サーバーが参加を断りました。",
					whatToDo: "War Sails をオフのままにする Coodsz のランチャーからゲームを起動するか、ゲーム自身のランチャーで NavalDLC をオフにしてください。そのあと、もう一度参加してください。"
				},
				ko: {
					title: "내 게임에서 War Sails가 켜져 있어요",
					whatHappened: "내 게임에서 War Sails (NavalDLC)가 켜져 있는데 이 서버는 War Sails로 실행되지 않아서, 서버가 접속을 거부했어요.",
					whatToDo: "War Sails를 꺼 두는 Coodsz 런처로 게임을 시작하거나, 게임 자체 런처에서 NavalDLC를 끄세요. 그런 다음 다시 접속하세요."
				},
				"zh-CN": {
					title: "你的游戏里开着 War Sails",
					whatHappened: "服务器拒绝了你，因为你的游戏里开着 War Sails (NavalDLC)，而这个服务器没有运行 War Sails。",
					whatToDo: "请用 Coodsz 启动器启动游戏，它会让 War Sails 保持关闭，或者在游戏自带的启动器里关闭 NavalDLC。然后再加入。"
				}
			}
		},
		{
			id: "rot-server-load-failed",
			side: "server",
			tools: ["rot"],
			priority: 80,
			category: "setup",
			match: {
				exitCodes: [2],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\[DedicatedServer\\] (?:LOAD TIMEOUT after \\d+ ticks|LOAD FAILED:|game manager loaded after \\d+ ticks but Campaign\\.Current is null)"
				}]
			},
			title: "The server could not load the Realm of Thrones campaign",
			whatHappened: "The server stopped because the campaign save did not finish loading. The save may be damaged, or it needs a mod that is not in your mods setup.",
			whatToDo: "Click Restore save backup and pick a backup from before this happened, or pick another save. If the save was made with extra mods, add them to your mods setup. Then press Start server again.",
			whatNotToDo: "Don't delete the save. A backup can only go back over it.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "لم يستطع الخادم تحميل حملة Realm of Thrones",
					whatHappened: "توقف الخادم لأن حفظ الحملة لم ينته من التحميل. قد يكون الحفظ تالفًا، أو يحتاج إلى مود ليس في إعداد المودات عندك.",
					whatToDo: "اضغط Restore save backup واختر نسخة احتياطية من قبل حدوث هذا، أو اختر حفظًا آخر. إذا صُنع الحفظ بمودات إضافية فأضفها إلى إعداد المودات. ثم اضغط Start server مرة أخرى.",
					whatNotToDo: "لا تحذف الحفظ. النسخة الاحتياطية لا يمكن أن تعود إلا فوقه."
				},
				de: {
					title: "Der Server konnte die Realm of Thrones Kampagne nicht laden",
					whatHappened: "Der Server hat angehalten, weil der Kampagnenspielstand nicht fertig geladen wurde. Der Spielstand ist vielleicht beschädigt, oder er braucht eine Mod, die nicht in deinem Mod Setup ist.",
					whatToDo: "Klick auf Restore save backup und wähle eine Sicherung von vor dem Problem, oder wähle einen anderen Spielstand. Wenn der Spielstand mit zusätzlichen Mods gemacht wurde, füge sie deinem Mod Setup hinzu. Drück dann wieder Start server.",
					whatNotToDo: "Lösch den Spielstand nicht. Eine Sicherung kann nur über ihn zurückgespielt werden."
				},
				fr: {
					title: "Le serveur n'a pas pu charger la campagne Realm of Thrones",
					whatHappened: "Le serveur s'est arrêté parce que la sauvegarde de la campagne n'a pas fini de charger. Il se peut que la sauvegarde soit abîmée, ou qu'elle ait besoin d'un mod qui n'est pas dans ta configuration de mods.",
					whatToDo: "Clique sur Restore save backup et choisis une sauvegarde d'avant le problème, ou choisis une autre sauvegarde. Si la sauvegarde a été faite avec des mods en plus, ajoute ces mods à ta configuration de mods. Puis appuie de nouveau sur Start server.",
					whatNotToDo: "Ne supprime pas la sauvegarde. Une copie de secours ne peut que la remplacer."
				},
				pt: {
					title: "O servidor não conseguiu carregar a campanha de Realm of Thrones",
					whatHappened: "O servidor parou porque o save da campanha não terminou de carregar. O save pode estar danificado, ou precisa de um mod que não está na sua configuração de mods.",
					whatToDo: "Clique em Restore save backup e escolha um backup de antes do problema, ou escolha outro save. Se o save foi feito com mods extras, adicione esses mods à sua configuração de mods. Depois aperte Start server de novo.",
					whatNotToDo: "Não apague o save. Um backup só pode voltar por cima dele."
				},
				ru: {
					title: "Сервер не смог загрузить кампанию Realm of Thrones",
					whatHappened: "Сервер остановился, потому что сохранение кампании не догрузилось. Сохранение может быть повреждено, или ему нужен мод, которого нет в твоём наборе модов.",
					whatToDo: "Нажми Restore save backup и выбери резервную копию до этой проблемы или другое сохранение. Если сохранение сделано с дополнительными модами, добавь их в набор модов. Потом снова нажми Start server.",
					whatNotToDo: "Не удаляй сохранение. Резервная копия может вернуться только поверх него."
				},
				tr: {
					title: "Sunucu Realm of Thrones seferini yükleyemedi",
					whatHappened: "Sefer kaydı yüklenmeyi bitiremediği için sunucu durdu. Kayıt bozuk olabilir ya da mod düzeninde olmayan bir moda ihtiyaç duyuyor olabilir.",
					whatToDo: "Restore save backup'a tıkla ve bu sorundan önceki bir yedeği seç ya da başka bir kayıt seç. Kayıt ek modlarla yapıldıysa onları mod düzenine ekle. Sonra Start server'a tekrar bas.",
					whatNotToDo: "Kaydı silme. Bir yedek ancak onun üzerine geri yüklenebilir."
				},
				ja: {
					title: "サーバーが Realm of Thrones のキャンペーンを読み込めませんでした",
					whatHappened: "キャンペーンのセーブの読み込みが終わらなかったため、サーバーが停止しました。セーブが壊れているか、MOD セットアップにない MOD が必要なのかもしれません。",
					whatToDo: "「セーブのバックアップを復元」を押して、こうなる前のバックアップを選ぶか、別のセーブを選んでください。追加の MOD で作ったセーブなら、その MOD を MOD セットアップに加えてください。そのあと、もう一度「サーバーを起動」を押します。",
					whatNotToDo: "セーブを削除しないでください。バックアップは上書きで戻すことしかできません。"
				},
				ko: {
					title: "서버가 Realm of Thrones 캠페인을 불러오지 못했어요",
					whatHappened: "캠페인 저장 파일을 끝까지 불러오지 못해서 서버가 멈췄어요. 저장 파일이 손상되었거나, 모드 구성에 없는 모드가 필요할 수 있어요.",
					whatToDo: "‘저장 파일 백업 복원’을 누르고 이런 일이 생기기 전의 백업을 고르거나, 다른 저장 파일을 고르세요. 추가 모드로 만든 저장 파일이라면 그 모드를 모드 구성에 더하세요. 그런 다음 ‘서버 시작’을 다시 누르세요.",
					whatNotToDo: "저장 파일을 지우지 마세요. 백업은 덮어써서 되돌릴 수만 있어요."
				},
				"zh-CN": {
					title: "服务器无法加载 Realm of Thrones 战役",
					whatHappened: "服务器停止了，因为战役存档没有加载完成。存档可能已损坏，也可能它需要一个不在你的模组配置里的模组。",
					whatToDo: "点击“还原存档备份”，选择出问题之前的备份，或者选择另一个存档。如果存档是用额外模组创建的，请把它们加入你的模组配置。然后再点击一次“启动服务器”。",
					whatNotToDo: "不要删除存档。备份只能覆盖回去。"
				}
			}
		},
		{
			id: "rot-server-module-missing",
			side: "server",
			tools: ["rot"],
			priority: 75,
			category: "setup",
			match: {
				exitCodes: [8],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\[BannerlordCoopServer\\] FATAL: module \"(?<module>[^\"\\r\\n]+)\" is not installed"
				}]
			},
			title: "A module was missing from the server folder",
			whatHappened: "The server stopped before loading because the module {module} was not in the server's Modules folder. Your save is not the problem.",
			whatToDo: "Click Prepare server so the tool copies the modules into the server folder again, then press Start server. If it stops again, check your antivirus history and allow the server folder.",
			whatNotToDo: "Don't take the module out of your mods setup for this.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "كان مود ناقصًا في مجلد الخادم",
					whatHappened: "توقف الخادم قبل التحميل لأن المود {module} لم يكن في مجلد Modules الخاص بالخادم. الحفظ ليس هو المشكلة.",
					whatToDo: "اضغط Prepare server لينسخ الأداة المودات إلى مجلد الخادم من جديد، ثم اضغط Start server. إذا توقف مرة أخرى فافحص سجل مضاد الفيروسات واسمح بمجلد الخادم.",
					whatNotToDo: "لا تُخرج المود من إعداد المودات بسبب هذا."
				},
				de: {
					title: "Ein Modul fehlte im Serverordner",
					whatHappened: "Der Server hat vor dem Laden angehalten, weil das Modul {module} nicht im Modules Ordner des Servers war. Dein Spielstand ist nicht das Problem.",
					whatToDo: "Klick auf Prepare server, damit das Tool die Module wieder in den Serverordner kopiert, und drück dann Start server. Wenn er wieder anhält, schau in den Verlauf deines Virenschutzes und erlaube den Serverordner.",
					whatNotToDo: "Nimm das Modul dafür nicht aus deinem Mod Setup."
				},
				fr: {
					title: "Un module manquait dans le dossier du serveur",
					whatHappened: "Le serveur s'est arrêté avant de charger parce que le module {module} n'était pas dans le dossier Modules du serveur. Ta sauvegarde n'est pas en cause.",
					whatToDo: "Clique sur Prepare server pour que l'outil copie de nouveau les modules dans le dossier du serveur, puis appuie sur Start server. S'il s'arrête encore, regarde l'historique de ton antivirus et autorise le dossier du serveur.",
					whatNotToDo: "Ne retire pas le module de ta configuration de mods pour ça."
				},
				pt: {
					title: "Faltava um módulo na pasta do servidor",
					whatHappened: "O servidor parou antes de carregar porque o módulo {module} não estava na pasta Modules do servidor. O seu save não é o problema.",
					whatToDo: "Clique em Prepare server para a ferramenta copiar os módulos para a pasta do servidor de novo, depois aperte Start server. Se parar de novo, veja o histórico do seu antivírus e libere a pasta do servidor.",
					whatNotToDo: "Não tire o módulo da sua configuração de mods por causa disso."
				},
				ru: {
					title: "В папке сервера не хватало модуля",
					whatHappened: "Сервер остановился до загрузки, потому что модуля {module} не было в папке Modules сервера. Сохранение тут ни при чём.",
					whatToDo: "Нажми Prepare server, чтобы инструмент снова скопировал модули в папку сервера, потом нажми Start server. Если он снова остановится, проверь журнал антивируса и разреши папку сервера.",
					whatNotToDo: "Не убирай модуль из набора модов по этой причине."
				},
				tr: {
					title: "Sunucu klasöründe bir modül eksikti",
					whatHappened: "{module} modülü sunucunun Modules klasöründe olmadığı için sunucu yüklemeden önce durdu. Sorun kaydında değil.",
					whatToDo: "Aracın modülleri sunucu klasörüne yeniden kopyalaması için Prepare server'a tıkla, sonra Start server'a bas. Yine durursa antivirüs geçmişine bak ve sunucu klasörüne izin ver.",
					whatNotToDo: "Bunun için modülü mod düzeninden çıkarma."
				},
				ja: {
					title: "サーバーフォルダーにモジュールが足りませんでした",
					whatHappened: "モジュール {module} がサーバーの Modules フォルダーになかったため、サーバーは読み込む前に停止しました。セーブは原因ではありません。",
					whatToDo: "「サーバーを準備」を押して、ツールにモジュールをサーバーフォルダーへもう一度コピーさせ、そのあと「サーバーを起動」を押してください。また止まる場合は、ウイルス対策の履歴を確認して、サーバーフォルダーを許可してください。",
					whatNotToDo: "このために、そのモジュールを MOD セットアップから外さないでください。"
				},
				ko: {
					title: "서버 폴더에 모듈이 없었어요",
					whatHappened: "모듈 {module}이(가) 서버의 Modules 폴더에 없어서, 서버가 불러오기 전에 멈췄어요. 저장 파일은 문제가 아니에요.",
					whatToDo: "‘서버 준비’를 눌러 도구가 모듈을 서버 폴더에 다시 복사하게 한 다음 ‘서버 시작’을 누르세요. 또 멈추면 백신 기록을 확인하고 서버 폴더를 허용하세요.",
					whatNotToDo: "이 때문에 그 모듈을 모드 구성에서 빼지 마세요."
				},
				"zh-CN": {
					title: "服务器文件夹里缺少一个模块",
					whatHappened: "服务器在加载之前就停止了，因为模块 {module} 不在服务器的 Modules 文件夹里。问题不在你的存档。",
					whatToDo: "点击“准备服务器”，让工具把模块重新复制到服务器文件夹里，然后点击“启动服务器”。如果又停止了，请查看杀毒软件的历史记录，并允许服务器文件夹。",
					whatNotToDo: "不要为此把这个模块从你的模组配置里拿掉。"
				}
			}
		},
		{
			id: "rot-server-save-without-war-sails",
			side: "server",
			tools: ["rot"],
			priority: 92,
			category: "setup",
			match: {
				exitCodes: [9],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\] FATAL: save .+ was not created with NavalDLC"
				}, {
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					contains: "\"refusal\":\"save-mismatch\""
				}]
			},
			title: "This save was made without War Sails",
			whatHappened: "Realm of Thrones in Coop always runs with War Sails (NavalDLC) on, and this save was made without it. A campaign can't gain War Sails later. Your save is not damaged.",
			whatToDo: "Pick a save made with this tool, or click New campaign to start a new Realm of Thrones campaign. Then press Start server again.",
			whatNotToDo: "Don't set \"warSails\" to false in mod-config.json. Realm of Thrones needs War Sails on.",
			reportNeeded: !1,
			translations: {
				ar: {
					title: "صُنع هذا الحفظ بدون War Sails",
					whatHappened: "يعمل Realm of Thrones في Coop دائمًا مع تشغيل War Sails (NavalDLC)، وهذا الحفظ صُنع بدونه. لا يمكن للحملة أن تكسب War Sails لاحقًا. حفظك ليس تالفًا.",
					whatToDo: "اختر حفظًا صُنع بهذه الأداة، أو اضغط New campaign لبدء حملة Realm of Thrones جديدة. ثم اضغط Start server مرة أخرى.",
					whatNotToDo: "لا تضبط \"warSails\" على false في mod-config.json. يحتاج Realm of Thrones إلى تشغيل War Sails."
				},
				de: {
					title: "Dieser Spielstand wurde ohne War Sails gemacht",
					whatHappened: "Realm of Thrones läuft in Coop immer mit War Sails (NavalDLC), und dieser Spielstand wurde ohne gemacht. Eine Kampagne kann War Sails nicht nachträglich bekommen. Dein Spielstand ist nicht beschädigt.",
					whatToDo: "Wähle einen Spielstand, der mit diesem Tool gemacht wurde, oder klick auf New campaign für eine neue Realm of Thrones Kampagne. Drück dann wieder Start server.",
					whatNotToDo: "Setz \"warSails\" in mod-config.json nicht auf false. Realm of Thrones braucht War Sails."
				},
				fr: {
					title: "Cette sauvegarde a été faite sans War Sails",
					whatHappened: "Realm of Thrones dans Coop tourne toujours avec War Sails (NavalDLC), et cette sauvegarde a été faite sans. Une campagne ne peut pas gagner War Sails plus tard. Ta sauvegarde n'est pas abîmée.",
					whatToDo: "Choisis une sauvegarde faite avec cet outil, ou clique sur New campaign pour lancer une nouvelle campagne Realm of Thrones. Puis appuie de nouveau sur Start server.",
					whatNotToDo: "Ne mets pas \"warSails\" à false dans mod-config.json. Realm of Thrones a besoin de War Sails."
				},
				pt: {
					title: "Este save foi feito sem War Sails",
					whatHappened: "Realm of Thrones no Coop sempre roda com War Sails (NavalDLC) ligado, e este save foi feito sem ele. Uma campanha não pode ganhar War Sails depois. O seu save não está danificado.",
					whatToDo: "Escolha um save feito com esta ferramenta, ou clique em New campaign para começar uma nova campanha de Realm of Thrones. Depois aperte Start server de novo.",
					whatNotToDo: "Não mude \"warSails\" para false no mod-config.json. Realm of Thrones precisa de War Sails ligado."
				},
				ru: {
					title: "Это сохранение сделано без War Sails",
					whatHappened: "Realm of Thrones в Coop всегда работает с включённым War Sails (NavalDLC), а это сохранение сделано без него. Кампания не может получить War Sails позже. Сохранение не повреждено.",
					whatToDo: "Выбери сохранение, сделанное этим инструментом, или нажми New campaign, чтобы начать новую кампанию Realm of Thrones. Потом снова нажми Start server.",
					whatNotToDo: "Не ставь \"warSails\" в false в mod-config.json. Realm of Thrones нужен включённый War Sails."
				},
				tr: {
					title: "Bu kayıt War Sails olmadan yapılmış",
					whatHappened: "Coop'ta Realm of Thrones her zaman War Sails (NavalDLC) açık çalışır ve bu kayıt onsuz yapılmış. Bir sefer War Sails'i sonradan kazanamaz. Kaydın bozuk değil.",
					whatToDo: "Bu araçla yapılmış bir kayıt seç ya da yeni bir Realm of Thrones seferi başlatmak için New campaign'e tıkla. Sonra Start server'a tekrar bas.",
					whatNotToDo: "mod-config.json içinde \"warSails\" değerini false yapma. Realm of Thrones'un War Sails'in açık olmasına ihtiyacı var."
				},
				ja: {
					title: "このセーブは War Sails なしで作られています",
					whatHappened: "Coop 版の Realm of Thrones は常に War Sails (NavalDLC) をオンにして動きますが、このセーブは War Sails なしで作られています。キャンペーンに後から War Sails を足すことはできません。セーブは壊れていません。",
					whatToDo: "このツールで作ったセーブを選ぶか、「新しいキャンペーン」を押して新しい Realm of Thrones キャンペーンを始めてください。そのあと、もう一度「サーバーを起動」を押します。",
					whatNotToDo: "mod-config.json の \"warSails\" を false にしないでください。Realm of Thrones には War Sails がオンである必要があります。"
				},
				ko: {
					title: "이 저장 파일은 War Sails 없이 만들어졌어요",
					whatHappened: "Coop의 Realm of Thrones는 항상 War Sails (NavalDLC)를 켠 채로 실행되는데, 이 저장 파일은 War Sails 없이 만들어졌어요. 캠페인에 나중에 War Sails를 더할 수는 없어요. 저장 파일은 손상되지 않았어요.",
					whatToDo: "이 도구로 만든 저장 파일을 고르거나, ‘새 캠페인’을 눌러 새 Realm of Thrones 캠페인을 시작하세요. 그런 다음 ‘서버 시작’을 다시 누르세요.",
					whatNotToDo: "mod-config.json의 \"warSails\"를 false로 바꾸지 마세요. Realm of Thrones에는 War Sails가 켜져 있어야 해요."
				},
				"zh-CN": {
					title: "这个存档是在没有 War Sails 的情况下创建的",
					whatHappened: "Coop 里的 Realm of Thrones 始终开着 War Sails (NavalDLC) 运行，而这个存档是在没有它的情况下创建的。战役不能之后再加上 War Sails。你的存档没有损坏。",
					whatToDo: "请选择用本工具创建的存档，或者点击“新战役”开始一个新的 Realm of Thrones 战役。然后再点击一次“启动服务器”。",
					whatNotToDo: "不要把 mod-config.json 里的 \"warSails\" 设为 false。Realm of Thrones 需要开着 War Sails。"
				}
			}
		},
		{
			id: "rot-server-war-sails-setup",
			side: "server",
			tools: ["rot"],
			priority: 92,
			category: "setup",
			match: {
				exitCodes: [10],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\] FATAL: [^\\r\\n]*(?:\"warSails\"|NavalDLC)"
				}, {
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					contains: "\"refusal\":\"unsupported\""
				}]
			},
			title: "This Coop server can't run War Sails",
			whatHappened: "The server stopped before loading because War Sails (NavalDLC) can't run on this Coop server as it is set up, and Realm of Thrones in Coop always runs with War Sails on. Your save is not the problem.",
			whatToDo: "Click Choose Coop server and pick the Coop server the Realm of Thrones tools are made for, then click Prepare server. Then press Start server again.",
			whatNotToDo: "Don't set \"warSails\" to false in mod-config.json. Realm of Thrones needs War Sails on.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "خادم Coop هذا لا يستطيع تشغيل War Sails",
					whatHappened: "توقف الخادم قبل التحميل لأن War Sails (NavalDLC) لا يمكن أن يعمل على خادم Coop هذا بإعداده الحالي، ويعمل Realm of Thrones في Coop دائمًا مع تشغيل War Sails. الحفظ ليس هو المشكلة.",
					whatToDo: "اضغط Choose Coop server واختر خادم Coop المصنوعة له أدوات Realm of Thrones، ثم اضغط Prepare server. ثم اضغط Start server مرة أخرى.",
					whatNotToDo: "لا تضبط \"warSails\" على false في mod-config.json. يحتاج Realm of Thrones إلى تشغيل War Sails."
				},
				de: {
					title: "Dieser Coop Server kann War Sails nicht ausführen",
					whatHappened: "Der Server hat vor dem Laden angehalten, weil War Sails (NavalDLC) auf diesem Coop Server so wie er eingerichtet ist nicht laufen kann, und Realm of Thrones läuft in Coop immer mit War Sails. Dein Spielstand ist nicht das Problem.",
					whatToDo: "Klick auf Choose Coop server und wähle den Coop Server, für den die Realm of Thrones Tools gemacht sind, und klick dann auf Prepare server. Drück dann wieder Start server.",
					whatNotToDo: "Setz \"warSails\" in mod-config.json nicht auf false. Realm of Thrones braucht War Sails."
				},
				fr: {
					title: "Ce serveur Coop ne peut pas faire tourner War Sails",
					whatHappened: "Le serveur s'est arrêté avant de charger parce que War Sails (NavalDLC) ne peut pas tourner sur ce serveur Coop tel qu'il est configuré, et Realm of Thrones dans Coop tourne toujours avec War Sails. Ta sauvegarde n'est pas en cause.",
					whatToDo: "Clique sur Choose Coop server et choisis le serveur Coop pour lequel les outils Realm of Thrones sont faits, puis clique sur Prepare server. Puis appuie de nouveau sur Start server.",
					whatNotToDo: "Ne mets pas \"warSails\" à false dans mod-config.json. Realm of Thrones a besoin de War Sails."
				},
				pt: {
					title: "Este servidor Coop não consegue rodar War Sails",
					whatHappened: "O servidor parou antes de carregar porque War Sails (NavalDLC) não consegue rodar neste servidor Coop do jeito que ele está configurado, e Realm of Thrones no Coop sempre roda com War Sails ligado. O seu save não é o problema.",
					whatToDo: "Clique em Choose Coop server e escolha o servidor Coop para o qual as ferramentas de Realm of Thrones foram feitas, depois clique em Prepare server. Depois aperte Start server de novo.",
					whatNotToDo: "Não mude \"warSails\" para false no mod-config.json. Realm of Thrones precisa de War Sails ligado."
				},
				ru: {
					title: "Этот сервер Coop не может запустить War Sails",
					whatHappened: "Сервер остановился до загрузки, потому что War Sails (NavalDLC) не может работать на этом сервере Coop в его текущей настройке, а Realm of Thrones в Coop всегда работает с включённым War Sails. Сохранение тут ни при чём.",
					whatToDo: "Нажми Choose Coop server и выбери сервер Coop, для которого сделаны инструменты Realm of Thrones, потом нажми Prepare server. Потом снова нажми Start server.",
					whatNotToDo: "Не ставь \"warSails\" в false в mod-config.json. Realm of Thrones нужен включённый War Sails."
				},
				tr: {
					title: "Bu Coop sunucusu War Sails çalıştıramıyor",
					whatHappened: "War Sails (NavalDLC) bu Coop sunucusunda şu anki ayarıyla çalışamadığı için sunucu yüklemeden önce durdu ve Coop'ta Realm of Thrones her zaman War Sails açık çalışır. Sorun kaydında değil.",
					whatToDo: "Choose Coop server'a tıkla ve Realm of Thrones araçlarının yapıldığı Coop sunucusunu seç, sonra Prepare server'a tıkla. Sonra Start server'a tekrar bas.",
					whatNotToDo: "mod-config.json içinde \"warSails\" değerini false yapma. Realm of Thrones'un War Sails'in açık olmasına ihtiyacı var."
				},
				ja: {
					title: "この Coop サーバーは War Sails を動かせません",
					whatHappened: "War Sails (NavalDLC) がこの Coop サーバーの現在の設定では動かせず、Coop 版の Realm of Thrones は常に War Sails をオンにして動くため、サーバーは読み込む前に停止しました。セーブは原因ではありません。",
					whatToDo: "「Coop サーバーを選ぶ」を押して、Realm of Thrones ツール用の Coop サーバーを選び、「サーバーを準備」を押してください。そのあと、もう一度「サーバーを起動」を押します。",
					whatNotToDo: "mod-config.json の \"warSails\" を false にしないでください。Realm of Thrones には War Sails がオンである必要があります。"
				},
				ko: {
					title: "이 Coop 서버는 War Sails를 실행할 수 없어요",
					whatHappened: "이 Coop 서버의 현재 설정으로는 War Sails (NavalDLC)를 실행할 수 없고 Coop의 Realm of Thrones는 항상 War Sails를 켠 채로 실행되기 때문에, 서버가 불러오기 전에 멈췄어요. 저장 파일은 문제가 아니에요.",
					whatToDo: "‘Coop 서버 선택’을 눌러 Realm of Thrones 도구에 맞는 Coop 서버를 고르고, ‘서버 준비’를 누르세요. 그런 다음 ‘서버 시작’을 다시 누르세요.",
					whatNotToDo: "mod-config.json의 \"warSails\"를 false로 바꾸지 마세요. Realm of Thrones에는 War Sails가 켜져 있어야 해요."
				},
				"zh-CN": {
					title: "这个 Coop 服务器无法运行 War Sails",
					whatHappened: "服务器在加载之前就停止了，因为 War Sails (NavalDLC) 无法在这个 Coop 服务器的当前设置下运行，而 Coop 里的 Realm of Thrones 始终开着 War Sails 运行。问题不在你的存档。",
					whatToDo: "点击“选择 Coop 服务器”，选择 Realm of Thrones 工具对应的 Coop 服务器，然后点击“准备服务器”。然后再点击一次“启动服务器”。",
					whatNotToDo: "不要把 mod-config.json 里的 \"warSails\" 设为 false。Realm of Thrones 需要开着 War Sails。"
				}
			}
		},
		{
			id: "rot-server-save-did-not-load",
			side: "server",
			tools: ["rot"],
			priority: 82,
			category: "setup",
			match: {
				exitCodes: [11],
				any: [{
					files: [
						"server",
						"serverLog",
						"hostConsole"
					],
					regex: "\\[DedicatedServer\\] FATAL: save '(?<save>[^'\\r\\n]+)' did not start loading"
				}],
				none: [{
					file: "server",
					contains: "!!! Fresh campaign: REFUSED save"
				}, {
					file: "hostConsole",
					contains: "!!! Fresh campaign: REFUSED save"
				}]
			},
			title: "The campaign save did not start loading",
			whatHappened: "The save {save} did not start loading, so the server stopped. The save may be damaged, or Coop or Realm of Thrones hit an error while opening it. Your other saves are not touched.",
			whatToDo: "Click Restore save backup and pick a backup from before this happened, or pick another save. Then press Start server. If it happens again, send the server crash report so the error can be looked at.",
			whatNotToDo: "Don't press Start server again and again on the same save. It fails the same way each time. Don't delete the save, a backup can only go back over it.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "لم يبدأ حفظ الحملة في التحميل",
					whatHappened: "لم يبدأ الحفظ {save} في التحميل، فتوقف الخادم. قد يكون الحفظ تالفًا، أو واجه Coop أو Realm of Thrones خطأ أثناء فتحه. حفظاتك الأخرى لم تُلمس.",
					whatToDo: "اضغط Restore save backup واختر نسخة احتياطية من قبل حدوث هذا، أو اختر حفظًا آخر. ثم اضغط Start server. إذا تكرر ذلك فأرسل تقرير تعطل الخادم حتى يمكن فحص الخطأ.",
					whatNotToDo: "لا تضغط Start server مرارًا على نفس الحفظ. سيفشل بنفس الطريقة كل مرة. لا تحذف الحفظ، فالنسخة الاحتياطية لا يمكن أن تعود إلا فوقه."
				},
				de: {
					title: "Der Kampagnenspielstand hat nicht angefangen zu laden",
					whatHappened: "Der Spielstand {save} hat nicht angefangen zu laden, deshalb hat der Server angehalten. Der Spielstand ist vielleicht beschädigt, oder Coop oder Realm of Thrones ist beim Öffnen auf einen Fehler gestoßen. Deine anderen Spielstände sind nicht betroffen.",
					whatToDo: "Klick auf Restore save backup und wähle eine Sicherung von vor dem Problem, oder wähle einen anderen Spielstand. Drück dann Start server. Wenn es wieder passiert, schick den Server Absturzbericht, damit der Fehler angeschaut werden kann.",
					whatNotToDo: "Drück nicht immer wieder Start server mit demselben Spielstand. Es schlägt jedes Mal gleich fehl. Lösch den Spielstand nicht, eine Sicherung kann nur über ihn zurückgespielt werden."
				},
				fr: {
					title: "La sauvegarde de la campagne n'a pas commencé à charger",
					whatHappened: "La sauvegarde {save} n'a pas commencé à charger, donc le serveur s'est arrêté. Il se peut que la sauvegarde soit abîmée, ou que Coop ou Realm of Thrones ait rencontré une erreur en l'ouvrant. Tes autres sauvegardes ne sont pas touchées.",
					whatToDo: "Clique sur Restore save backup et choisis une sauvegarde d'avant le problème, ou choisis une autre sauvegarde. Puis appuie sur Start server. Si ça recommence, envoie le rapport de plantage du serveur pour que l'erreur soit examinée.",
					whatNotToDo: "N'appuie pas sur Start server encore et encore avec la même sauvegarde. Ça échoue de la même façon à chaque fois. Ne supprime pas la sauvegarde, une copie de secours ne peut que la remplacer."
				},
				pt: {
					title: "O save da campanha não começou a carregar",
					whatHappened: "O save {save} não começou a carregar, então o servidor parou. O save pode estar danificado, ou o Coop ou o Realm of Thrones encontrou um erro ao abrir o arquivo. Seus outros saves não foram mexidos.",
					whatToDo: "Clique em Restore save backup e escolha um backup de antes do problema, ou escolha outro save. Depois aperte Start server. Se acontecer de novo, envie o relatório de crash do servidor para o erro ser analisado.",
					whatNotToDo: "Não aperte Start server várias vezes no mesmo save. Ele falha do mesmo jeito toda vez. Não apague o save, um backup só pode voltar por cima dele."
				},
				ru: {
					title: "Сохранение кампании не начало загружаться",
					whatHappened: "Сохранение {save} не начало загружаться, поэтому сервер остановился. Сохранение может быть повреждено, или Coop или Realm of Thrones столкнулся с ошибкой при его открытии. Другие сохранения не затронуты.",
					whatToDo: "Нажми Restore save backup и выбери резервную копию до этой проблемы или другое сохранение. Потом нажми Start server. Если это повторится, отправь отчёт о сбое сервера, чтобы ошибку посмотрели.",
					whatNotToDo: "Не нажимай Start server снова и снова с тем же сохранением. Каждый раз будет та же ошибка. Не удаляй сохранение, резервная копия может вернуться только поверх него."
				},
				tr: {
					title: "Sefer kaydı yüklenmeye başlamadı",
					whatHappened: "{save} kaydı yüklenmeye başlamadı, bu yüzden sunucu durdu. Kayıt bozuk olabilir ya da Coop veya Realm of Thrones onu açarken bir hatayla karşılaştı. Diğer kayıtlarına dokunulmadı.",
					whatToDo: "Restore save backup'a tıkla ve bu sorundan önceki bir yedeği seç ya da başka bir kayıt seç. Sonra Start server'a bas. Yine olursa hataya bakılabilmesi için sunucu çökme raporunu gönder.",
					whatNotToDo: "Aynı kayıtla tekrar tekrar Start server'a basma. Her seferinde aynı şekilde başarısız olur. Kaydı silme, bir yedek ancak onun üzerine geri yüklenebilir."
				},
				ja: {
					title: "キャンペーンのセーブが読み込みを始められませんでした",
					whatHappened: "セーブ {save} の読み込みが始まらなかったため、サーバーが停止しました。セーブが壊れているか、開くときに Coop か Realm of Thrones でエラーが起きた可能性があります。ほかのセーブには影響しません。",
					whatToDo: "「セーブのバックアップを復元」を押して、こうなる前のバックアップを選ぶか、別のセーブを選んでください。そのあと「サーバーを起動」を押します。また起きたら、原因を調べられるようにサーバーのクラッシュレポートを送ってください。",
					whatNotToDo: "同じセーブで「サーバーを起動」を何度も押さないでください。毎回同じように失敗します。セーブも削除しないでください。バックアップは上書きで戻すことしかできません。"
				},
				ko: {
					title: "캠페인 저장 파일을 불러오기 시작하지 못했어요",
					whatHappened: "저장 파일 {save}을(를) 불러오기 시작하지 못해서 서버가 멈췄어요. 저장 파일이 손상되었거나, 여는 중에 Coop나 Realm of Thrones에서 오류가 났을 수 있어요. 다른 저장 파일은 건드리지 않았어요.",
					whatToDo: "‘저장 파일 백업 복원’을 누르고 이런 일이 생기기 전의 백업을 고르거나, 다른 저장 파일을 고르세요. 그런 다음 ‘서버 시작’을 누르세요. 또 같은 일이 생기면 오류를 살펴볼 수 있도록 서버 충돌 보고서를 보내 주세요.",
					whatNotToDo: "같은 저장 파일로 ‘서버 시작’을 계속 누르지 마세요. 매번 똑같이 실패해요. 저장 파일을 지우지도 마세요. 백업은 덮어써서 되돌릴 수만 있어요."
				},
				"zh-CN": {
					title: "战役存档没能开始加载",
					whatHappened: "存档 {save} 没能开始加载，所以服务器停止了。存档可能已损坏，也可能是 Coop 或 Realm of Thrones 在打开它时出了错。你的其他存档没有被动过。",
					whatToDo: "点击“还原存档备份”，选择出问题之前的备份，或者选择另一个存档。然后点击“启动服务器”。如果再次发生，请发送服务器崩溃报告，方便查看错误。",
					whatNotToDo: "不要在同一个存档上反复点击“启动服务器”，每次都会以同样的方式失败。也不要删除存档，备份只能覆盖回去。"
				}
			}
		},
		{
			id: "rot-server-map-crash",
			side: "server",
			tools: ["rot"],
			priority: 88,
			category: "setup",
			match: { any: [{
				files: ["server", "hostConsole"],
				regex: "\\[RealmOfThrones\\.CoopCompat\\] Map redirect: [^\\r\\n]*the server keeps its own map"
			}] },
			title: "The server ran Realm of Thrones on the wrong campaign map",
			whatHappened: "Realm of Thrones Coop Compat could not point the server at Realm of Thrones' campaign map, so the server kept its own map. That map doesn't fit a Realm of Thrones world, so the server crashed.",
			whatToDo: "Click Prepare server so the tool makes the server map again, then press Start server. If it crashes again, send the server crash report.",
			whatNotToDo: "Don't delete the save. The map is the problem, not the save.",
			reportNeeded: !0,
			translations: {
				ar: {
					title: "شغّل الخادم Realm of Thrones على خريطة حملة خاطئة",
					whatHappened: "لم يستطع Realm of Thrones Coop Compat توجيه الخادم إلى خريطة حملة Realm of Thrones، فأبقى الخادم خريطته الخاصة. تلك الخريطة لا تناسب عالم Realm of Thrones، فتعطل الخادم.",
					whatToDo: "اضغط Prepare server لتصنع الأداة خريطة الخادم من جديد، ثم اضغط Start server. إذا تعطل مرة أخرى فأرسل تقرير تعطل الخادم.",
					whatNotToDo: "لا تحذف الحفظ. المشكلة في الخريطة وليست في الحفظ."
				},
				de: {
					title: "Der Server hat Realm of Thrones auf der falschen Kampagnenkarte gestartet",
					whatHappened: "Realm of Thrones Coop Compat konnte den Server nicht auf die Kampagnenkarte von Realm of Thrones umleiten, deshalb hat der Server seine eigene Karte behalten. Diese Karte passt nicht zu einer Realm of Thrones Welt, deshalb ist der Server abgestürzt.",
					whatToDo: "Klick auf Prepare server, damit das Tool die Serverkarte neu macht, und drück dann Start server. Wenn er wieder abstürzt, schick den Server Absturzbericht.",
					whatNotToDo: "Lösch den Spielstand nicht. Das Problem ist die Karte, nicht der Spielstand."
				},
				fr: {
					title: "Le serveur a lancé Realm of Thrones sur la mauvaise carte de campagne",
					whatHappened: "Realm of Thrones Coop Compat n'a pas pu diriger le serveur vers la carte de campagne de Realm of Thrones, donc le serveur a gardé sa propre carte. Cette carte ne va pas avec un monde Realm of Thrones, donc le serveur a planté.",
					whatToDo: "Clique sur Prepare server pour que l'outil refasse la carte du serveur, puis appuie sur Start server. S'il plante encore, envoie le rapport de plantage du serveur.",
					whatNotToDo: "Ne supprime pas la sauvegarde. Le problème vient de la carte, pas de la sauvegarde."
				},
				pt: {
					title: "O servidor rodou Realm of Thrones no mapa de campanha errado",
					whatHappened: "O Realm of Thrones Coop Compat não conseguiu apontar o servidor para o mapa de campanha de Realm of Thrones, então o servidor ficou com o próprio mapa. Esse mapa não serve para um mundo de Realm of Thrones, então o servidor travou.",
					whatToDo: "Clique em Prepare server para a ferramenta fazer o mapa do servidor de novo, depois aperte Start server. Se travar de novo, envie o relatório de crash do servidor.",
					whatNotToDo: "Não apague o save. O problema é o mapa, não o save."
				},
				ru: {
					title: "Сервер запустил Realm of Thrones не на той карте кампании",
					whatHappened: "Realm of Thrones Coop Compat не смог направить сервер на карту кампании Realm of Thrones, поэтому сервер оставил свою карту. Эта карта не подходит к миру Realm of Thrones, поэтому сервер упал.",
					whatToDo: "Нажми Prepare server, чтобы инструмент заново сделал карту сервера, потом нажми Start server. Если он снова упадёт, отправь отчёт о сбое сервера.",
					whatNotToDo: "Не удаляй сохранение. Проблема в карте, а не в сохранении."
				},
				tr: {
					title: "Sunucu Realm of Thrones'u yanlış sefer haritasında çalıştırdı",
					whatHappened: "Realm of Thrones Coop Compat sunucuyu Realm of Thrones'un sefer haritasına yönlendiremedi, bu yüzden sunucu kendi haritasını tuttu. O harita bir Realm of Thrones dünyasına uymuyor, bu yüzden sunucu çöktü.",
					whatToDo: "Aracın sunucu haritasını yeniden yapması için Prepare server'a tıkla, sonra Start server'a bas. Yine çökerse sunucu çökme raporunu gönder.",
					whatNotToDo: "Kaydı silme. Sorun haritada, kayıtta değil."
				},
				ja: {
					title: "サーバーが間違ったキャンペーンマップで Realm of Thrones を動かしました",
					whatHappened: "Realm of Thrones Coop Compat がサーバーを Realm of Thrones のキャンペーンマップに向けられず、サーバーが自分のマップのままになりました。そのマップは Realm of Thrones のワールドに合わないため、サーバーがクラッシュしました。",
					whatToDo: "「サーバーを準備」を押して、ツールにサーバーのマップをもう一度作らせ、そのあと「サーバーを起動」を押してください。またクラッシュしたら、サーバーのクラッシュレポートを送ってください。",
					whatNotToDo: "セーブを削除しないでください。問題はマップで、セーブではありません。"
				},
				ko: {
					title: "서버가 잘못된 캠페인 맵으로 Realm of Thrones를 실행했어요",
					whatHappened: "Realm of Thrones Coop Compat가 서버를 Realm of Thrones의 캠페인 맵으로 돌리지 못해서, 서버가 자기 맵을 그대로 썼어요. 그 맵은 Realm of Thrones 월드와 맞지 않아서 서버가 충돌했어요.",
					whatToDo: "‘서버 준비’를 눌러 도구가 서버 맵을 다시 만들게 한 다음 ‘서버 시작’을 누르세요. 또 충돌하면 서버 충돌 보고서를 보내 주세요.",
					whatNotToDo: "저장 파일을 지우지 마세요. 문제는 저장 파일이 아니라 맵이에요."
				},
				"zh-CN": {
					title: "服务器用错误的战役地图运行了 Realm of Thrones",
					whatHappened: "Realm of Thrones Coop Compat 没能让服务器指向 Realm of Thrones 的战役地图，所以服务器沿用了它自己的地图。那张地图不适合 Realm of Thrones 的世界，所以服务器崩溃了。",
					whatToDo: "点击“准备服务器”，让工具重新生成服务器地图，然后点击“启动服务器”。如果再次崩溃，请发送服务器崩溃报告。",
					whatNotToDo: "不要删除存档。问题出在地图，不在存档。"
				}
			}
		},
		{
			id: "rot-join-needs-war-sails",
			side: "client",
			tools: ["rot"],
			priority: 66,
			category: "mod-mismatch",
			match: { any: [{
				file: "coopClient",
				regex: "To join the server the module (?:'NavalDLC'|'[^'\\r\\n]*' \\(NavalDLC\\)) with version"
			}] },
			title: "Realm of Thrones servers run War Sails",
			whatHappened: "The server needs War Sails (NavalDLC), and your game didn't have it on. Realm of Thrones in Coop always runs with War Sails on.",
			whatToDo: "Make sure War Sails is installed in Steam. Then join with Connect in the Realm of Thrones Client Launcher, which starts the game with War Sails on.",
			reportNeeded: !1,
			labels: ["join"],
			translations: {
				ar: {
					title: "خوادم Realm of Thrones تعمل مع War Sails",
					whatHappened: "يحتاج الخادم إلى War Sails (NavalDLC)، ولم يكن مفعّلًا في لعبتك. يعمل Realm of Thrones في Coop دائمًا مع تشغيل War Sails.",
					whatToDo: "تأكد أن War Sails مثبت في Steam. ثم انضم عبر Connect في Realm of Thrones Client Launcher، الذي يشغّل اللعبة مع War Sails."
				},
				de: {
					title: "Realm of Thrones Server laufen mit War Sails",
					whatHappened: "Der Server braucht War Sails (NavalDLC), und in deinem Spiel war es nicht an. Realm of Thrones läuft in Coop immer mit War Sails.",
					whatToDo: "Stell sicher, dass War Sails in Steam installiert ist. Tritt dann mit Connect im Realm of Thrones Client Launcher bei, der das Spiel mit War Sails startet."
				},
				fr: {
					title: "Les serveurs Realm of Thrones tournent avec War Sails",
					whatHappened: "Le serveur a besoin de War Sails (NavalDLC), et il n'était pas activé dans ton jeu. Realm of Thrones dans Coop tourne toujours avec War Sails.",
					whatToDo: "Vérifie que War Sails est installé dans Steam. Puis rejoins avec Connect dans le Realm of Thrones Client Launcher, qui lance le jeu avec War Sails."
				},
				pt: {
					title: "Servidores de Realm of Thrones rodam War Sails",
					whatHappened: "O servidor precisa de War Sails (NavalDLC), e ele não estava ligado no seu jogo. Realm of Thrones no Coop sempre roda com War Sails ligado.",
					whatToDo: "Confira se War Sails está instalado na Steam. Depois entre com Connect no Realm of Thrones Client Launcher, que abre o jogo com War Sails ligado."
				},
				ru: {
					title: "Серверы Realm of Thrones работают с War Sails",
					whatHappened: "Серверу нужен War Sails (NavalDLC), а в твоей игре он не был включён. Realm of Thrones в Coop всегда работает с включённым War Sails.",
					whatToDo: "Убедись, что War Sails установлен в Steam. Потом подключайся через Connect в Realm of Thrones Client Launcher, который запускает игру с включённым War Sails."
				},
				tr: {
					title: "Realm of Thrones sunucuları War Sails ile çalışır",
					whatHappened: "Sunucunun War Sails'e (NavalDLC) ihtiyacı var ve oyununda açık değildi. Coop'ta Realm of Thrones her zaman War Sails açık çalışır.",
					whatToDo: "War Sails'in Steam'de kurulu olduğundan emin ol. Sonra oyunu War Sails açık başlatan Realm of Thrones Client Launcher'daki Connect ile katıl."
				},
				ja: {
					title: "Realm of Thrones のサーバーは War Sails で動いています",
					whatHappened: "サーバーは War Sails (NavalDLC) を必要としていますが、お使いのゲームではオンになっていませんでした。Coop 版の Realm of Thrones は常に War Sails をオンにして動きます。",
					whatToDo: "Steam で War Sails がインストールされていることを確かめてください。そのあと、Realm of Thrones Client Launcher の「接続」で参加してください。War Sails をオンにしてゲームが起動します。"
				},
				ko: {
					title: "Realm of Thrones 서버는 War Sails로 실행돼요",
					whatHappened: "서버에는 War Sails (NavalDLC)가 필요한데, 내 게임에는 켜져 있지 않았어요. Coop의 Realm of Thrones는 항상 War Sails를 켠 채로 실행돼요.",
					whatToDo: "Steam에 War Sails가 설치되어 있는지 확인하세요. 그런 다음 Realm of Thrones Client Launcher의 ‘연결’로 접속하세요. War Sails를 켠 채로 게임이 시작돼요."
				},
				"zh-CN": {
					title: "Realm of Thrones 服务器运行着 War Sails",
					whatHappened: "服务器需要 War Sails (NavalDLC)，而你的游戏里没有开启它。Coop 里的 Realm of Thrones 始终开着 War Sails 运行。",
					whatToDo: "请确认 Steam 里已经安装了 War Sails。然后用 Realm of Thrones Client Launcher 里的“连接”加入，它会在开着 War Sails 的情况下启动游戏。"
				}
			}
		}
	]
}, xh = 15e3, Sh = 2097152;
function Ch() {
	return W.join(F.getPath("userData"), "crash-signatures.json");
}
function wh() {
	return [
		W.join(process.resourcesPath, "crash-signatures.json"),
		W.join(process.resourcesPath, "resources", "crash-signatures.json"),
		W.join(F.getAppPath(), "resources", "crash-signatures.json")
	];
}
async function Th(e) {
	for (let t of e) {
		let e = Dm(await z(t, "utf8").catch(() => ""));
		if (e && e.signatures.length > 0) return e;
	}
	return null;
}
var Eh = null;
function Dh() {
	return Eh ??= Th(wh()).catch(() => null).then((e) => e ?? Dm(JSON.stringify(bh))), Eh;
}
function Oh() {
	return Dh().then((e) => e?.signatures ?? []);
}
var kh = null;
function Ah() {
	return kh ??= (async () => {
		let e = await Oh(), t = (t) => xm(t, e);
		try {
			let e = await fetch(ym, {
				redirect: "error",
				signal: AbortSignal.timeout(xh)
			});
			if (e.ok) {
				let n = await lt(e, Sh), r = Dm(n);
				if (r && r.signatures.length > 0) return await R(W.dirname(Ch()), { recursive: !0 }), await ar(Ch(), n).catch(() => void 0), t(km(r, await Dh()));
			}
		} catch {}
		return t(km(await Th([Ch()]), await Dh()));
	})(), kh;
}
var jh = new class extends Bt {
	records = null;
	queue = Promise.resolve();
	file() {
		return W.join(F.getPath("userData"), "crash-records.json");
	}
	async read() {
		if (this.records) return this.records;
		let e = await z(this.file(), "utf8").catch(() => ""), t = [];
		try {
			t = e ? JSON.parse(e) : [];
		} catch {}
		return this.records = rh(t), this.records;
	}
	async snapshot() {
		return {
			records: await this.read(),
			signatures: await Ah()
		};
	}
	change(e) {
		let t = this.queue.then(async () => {
			let t = await this.read(), n = e(t);
			n !== t && (this.records = n, await R(W.dirname(this.file()), { recursive: !0 }), await ar(this.file(), JSON.stringify(n)).catch(() => void 0));
			let r = await this.snapshot();
			return this.emit("change", r), r;
		});
		return this.queue = t.catch(() => void 0), t;
	}
	add(e) {
		return this.change((t) => $m(t, e));
	}
	setOutcome(e, t) {
		return this.change((n) => eh(n, e, t, (/* @__PURE__ */ new Date()).toISOString()));
	}
	dismiss(e) {
		return this.change((t) => nh(t, e));
	}
	started() {
		return this.change(th);
	}
}(), Mh = /^(?:\[[\d:.]+\] )?ERROR: ([^\\/:']+\.dll): Could not load file or assembly '[^']*(?<!\\Modules\\[^\\']+)\\bin\\Win64_Shipping_Server\\\1'\. The system cannot find the file specified\.\s*$/i, Nh = /^(?:\[[\d:.]+\] )?Messagebox \[ERROR\] message: Cannot load: ([^\\/:']+\.dll)\s*$/i;
function Ph() {
	return {
		warningCount: 0,
		errorCount: 0,
		previous: null
	};
}
function Fh(e, t, n) {
	t === "WARN" ? e.warningCount += n : t === "ERROR" && (e.errorCount += n);
}
function Ih(e, t) {
	let n = e.previous;
	e.previous = {
		level: t.level,
		message: t.message
	};
	let r = Mh.exec(t.message)?.[1];
	if (r && n && Nh.exec(n.message)?.[1] === r) {
		Fh(e, n.level, -1);
		return;
	}
	Fh(e, t.level, 1);
}
function Lh(e, t, n = null, r = Date.now()) {
	return !t.running || e === null ? !1 : t.since === null ? n !== null && r - Date.parse(n) <= 6e5 : Date.parse(e) >= Date.parse(t.since) - 6e4;
}
function Rh(e, t, n) {
	if (t === null) return null;
	let r = Date.parse(t) - 2e3, i = Date.parse(n);
	return e.filter((e) => Date.parse(e.startedAt) >= r && Date.parse(e.startedAt) <= i).sort((e, t) => Date.parse(t.startedAt) - Date.parse(e.startedAt))[0]?.name ?? null;
}
var zh = 20;
function Bh() {
	return {
		exit: null,
		stoppedByHost: !1,
		stopAt: null,
		serving: !1,
		slowSync: null,
		faults: [],
		rescue: {
			mode: null,
			fixes: [],
			signs: [],
			battleClosed: !1,
			freed: {}
		}
	};
}
function Vh(e) {
	let t = e.rescue;
	return {
		...e,
		slowSync: e.slowSync && { ...e.slowSync },
		faults: [...e.faults],
		rescue: {
			...t,
			fixes: [...t.fixes],
			signs: [...t.signs],
			freed: { ...t.freed }
		}
	};
}
var Hh = [
	["halfFinished", /half-finalized loaded player map event/i],
	["notFinished", /Failed to auto-finalize concluded map event/i],
	["battleFailed", /\[CoopSaveRescue\].*failed its update/]
], Uh = /\[CoopSaveRescue\] FIXED: (?:Force-)?[Cc]losed broken battle/, Wh = /Releasing (\d+) parties from ended map event\s*"?([^"\s]*)/i;
function Gh(e, t) {
	if (!t.includes("[CoopSaveRescue]") && !t.includes("map event")) return;
	let n = nf(t);
	if (n !== null) {
		e.mode = n;
		return;
	}
	let r = ef(t);
	if (r !== null) {
		Uh.test(t) && (e.battleClosed = !0), !e.fixes.includes(r) && e.fixes.length < zh && e.fixes.push(r);
		return;
	}
	for (let [n, r] of Hh) r.test(t) && !e.signs.includes(n) && e.signs.push(n);
	let i = Wh.exec(t);
	if (i) {
		let t = i[2], n = Number(i[1]);
		e.freed[t] = t === "" ? (e.freed[t] ?? 0) + n : Math.max(e.freed[t] ?? 0, n);
	}
}
var Kh = [
	/^\[BannerlordCoopServer\] engine exited with code (-?\d+)/,
	/^\[BannerlordCoopServer\] session ended \(exit (-?\d+)(, operator stop)?\)/,
	/^\[(?:launcher|BannerlordCoopServer)\] the server exited unexpectedly \(code (-?\d+)\)/
], qh = /^\[BannerlordCoopServer\] stopping server|^\[DedicatedServer\] > (?:stop|shutdown|exit|quit)\s*$/i, Jh = 600;
function Yh(e) {
	let t = /^(\d{2}):(\d{2}):(\d{2})/.exec(e);
	return t ? Number(t[1]) * 3600 + Number(t[2]) * 60 + Number(t[3]) : null;
}
function Xh(e, t) {
	let n = Yh(e), r = Yh(t);
	return n === null || r === null ? null : (r - n + 86400) % 86400;
}
var Zh = /^\[DedicatedServer\] SERVING\b/, Qh = /^\[Coop\].*?(?:Resuming campaign time after|Catch-up pause ended after) (\d+(?:[.,]\d+)?)s\b/, $h = "@DS@";
function eg(e, t) {
	let n = t.message;
	for (let r of Kh) {
		let i = r.exec(n);
		if (!i) continue;
		e.exit = {
			code: Number(i[1]),
			at: t.timestamp
		};
		let a = e.stopAt === null ? null : Xh(e.stopAt, t.timestamp);
		e.stoppedByHost = !!i[2] || a !== null && a <= Jh;
		return;
	}
	if (qh.test(n)) {
		e.stopAt = t.timestamp;
		return;
	}
	if (Zh.test(n)) {
		e.serving = !0;
		return;
	}
	let r = Qh.exec(n);
	if (r) {
		let t = Math.round(Number(r[1].replace(",", ".")) * 1e3);
		e.slowSync = {
			count: (e.slowSync?.count ?? 0) + 1,
			maxMs: Math.max(e.slowSync?.maxMs ?? 0, t)
		};
		return;
	}
	if (Gh(e.rescue, n), n.startsWith($h) && n.includes("\"module-fault\"") && e.faults.length < 3) try {
		let t = JSON.parse(n.slice(4));
		typeof t == "object" && t && !Array.isArray(t) && t.ev === "module-fault" && e.faults.push({
			event: t,
			loading: !e.serving
		});
	} catch {}
}
//#endregion
//#region electron/main/services/logFile.ts
var tg = 4194304, ng = 65536, rg = /^(\d{2}:\d{2}:\d{2}\.\d{3})\s{2}(.*)$/, ig = 10;
function ag(e) {
	let t = e.toLowerCase();
	return e.includes("FATAL") || e.includes("ERROR") || e.includes("ASSERT") || e.includes("Exception") ? {
		level: "ERROR",
		source: og(e)
	} : e.includes("WARNING") || e.includes(" WARN ") || t.includes("warning:") ? {
		level: "WARN",
		source: og(e)
	} : t.includes("autosave") || t.includes("manual save") || t.includes("shutdown save") || t.includes("save completed") ? {
		level: "SAVE",
		source: og(e)
	} : e.startsWith("[Coop]") || t.includes("harmony") || t.includes("patch") ? {
		level: "MOD",
		source: og(e)
	} : {
		level: "INFO",
		source: og(e)
	};
}
function og(e) {
	let t = /^\[([^\]]+)]/.exec(e);
	return t ? t[1] : e.startsWith("@DS@") ? "Control" : e.toLowerCase().includes("steam") ? "Steam" : e.toLowerCase().includes("player") ? "Players" : e.toLowerCase().includes("campaign") ? "Campaign" : "Engine";
}
function sg(e, t, n) {
	let r = rg.exec(e), i = r?.[1] ?? "", a = n ? n.line(r?.[2] ?? e) : se(r?.[2] ?? e), o = ag(a);
	return {
		id: String(t + 1),
		timestamp: i,
		level: o.level,
		source: o.source,
		message: a
	};
}
var cg = 65279;
function lg(e) {
	return e.charCodeAt(0) === cg ? e.slice(1) : e;
}
function ug(e, t = 0) {
	let n = (t === 0 ? lg(e) : e).split(/\r?\n/), r = new Se();
	return n.map((e, n) => sg(e, t + n, r)).filter((e) => e.message.trim().length > 0);
}
function dg() {
	return {
		offset: 0,
		lineCount: 0,
		entryCount: 0,
		issues: Ph(),
		facts: Bh()
	};
}
function fg(e, t) {
	return t.ino !== 0 && t.ino === e.ino && t.size > e.size && t.mtimeMs >= e.mtimeMs;
}
function pg(e, t) {
	let n = sg(t.replace(/\r$/, ""), e.lineCount);
	e.lineCount++, n.message.trim().length !== 0 && (e.entryCount++, Ih(e.issues, n), eg(e.facts, n));
}
async function mg(e, t, n, r = ng) {
	let i = {
		...n,
		issues: { ...n.issues },
		facts: Vh(n.facts)
	}, a = [], o = 0, s = 0, c = (e) => {
		s += e.length;
		let t = r - o;
		if (t <= 0 || e.length === 0) return;
		let n = e.subarray(0, t);
		a.push(n), o += n.length;
	}, l = () => a.length === 1 ? a[0] : Buffer.concat(a);
	if (t > i.offset) {
		let n = nn(e, {
			start: i.offset,
			end: t - 1
		});
		for await (let e of n) {
			let t = 0, n = e.indexOf(ig, t);
			for (; n !== -1;) c(e.subarray(t, n)), pg(i, hg(l(), i.lineCount)), i.offset += s + 1, a = [], o = 0, s = 0, t = n + 1, n = e.indexOf(ig, t);
			c(e.subarray(t));
		}
	}
	let u = {
		...i,
		issues: { ...i.issues },
		facts: Vh(i.facts)
	};
	return s > 0 && pg(u, hg(l(), u.lineCount)), {
		counts: {
			entryCount: u.entryCount,
			warningCount: u.issues.warningCount,
			errorCount: u.issues.errorCount,
			facts: u.facts
		},
		progress: i
	};
}
function hg(e, t) {
	let n = e.toString("utf8");
	return t === 0 ? lg(n) : n;
}
async function gg(e, t, n, r = tg) {
	let i = Math.max(0, t - r), a = await Pt(e, "r"), o, s = i === 0;
	try {
		if (!s) {
			let e = Buffer.alloc(1);
			s = (await a.read(e, 0, 1, i - 1)).bytesRead === 1 && e[0] === ig;
		}
		o = Buffer.alloc(t - i);
		let e = 0;
		for (; e < o.length;) {
			let t = await a.read(o, e, o.length - e, i + e);
			if (t.bytesRead === 0) break;
			e += t.bytesRead;
		}
		o = o.subarray(0, e);
	} finally {
		await a.close();
	}
	if (i === 0) return {
		entries: ug(o.toString("utf8")),
		truncated: !1
	};
	let c = o.indexOf(ig);
	if (!s && c === -1) return {
		entries: ug(o.toString("utf8"), n),
		truncated: !0
	};
	if (!s && c === o.length - 1) return {
		entries: ug(o.toString("utf8"), n - 1),
		truncated: !0
	};
	let l = s ? o : o.subarray(c + 1), u = 0;
	for (let e = l.indexOf(ig); e !== -1; e = l.indexOf(ig, e + 1)) u++;
	return {
		entries: ug(l.toString("utf8"), n - u),
		truncated: !0
	};
}
var _g = class {
	done = /* @__PURE__ */ new Map();
	queued = /* @__PURE__ */ new Map();
	countLines;
	constructor(e = mg) {
		this.countLines = e;
	}
	count(e, t, n) {
		let r = `${n.ino}:${n.size}:${n.mtimeMs}`, i = this.queued.get(e);
		if (i?.version === r) return i.count;
		let a = this.done.get(e);
		if (!i && a?.version === r) return Promise.resolve({
			counts: a.counts,
			lineCount: a.progress.lineCount
		});
		let o = (i ? i.count.then(() => void 0, () => void 0) : Promise.resolve()).then(async () => {
			let i = this.done.get(e);
			if (i?.version === r) return {
				counts: i.counts,
				lineCount: i.progress.lineCount
			};
			let a = i !== void 0 && fg(i.stamp, n);
			i && !a && this.done.delete(e);
			let o = a && i ? i.progress : dg(), { counts: s, progress: c } = await this.countLines(t, n.size, o);
			return this.done.set(e, {
				version: r,
				stamp: n,
				counts: s,
				progress: c
			}), {
				counts: s,
				lineCount: c.lineCount
			};
		}).finally(() => {
			this.queued.get(e)?.count === o && this.queued.delete(e);
		});
		return this.queued.set(e, {
			version: r,
			count: o
		}), o;
	}
	keepOnly(e) {
		for (let t of this.done.keys()) e.includes(t) || this.done.delete(t);
	}
}, vg = "logs", yg = /^coop-server-(\d{8})-(\d{6})\.log$/;
function bg() {
	return W.join(K(), vg);
}
function xg(e) {
	if (typeof e != "string") throw Error(G("errors.logIdType"));
	if (!yg.test(e)) throw Error(G("errors.logIdInvalid"));
	return e;
}
function Sg(e) {
	return W.join(bg(), xg(e));
}
function Cg(e) {
	let t = yg.exec(e);
	if (!t) throw Error(G("errors.logFileName", { name: e }));
	let n = t[1], r = t[2], i = Number(n.slice(0, 4)), a = Number(n.slice(4, 6)) - 1, o = Number(n.slice(6, 8)), s = Number(r.slice(0, 2)), c = Number(r.slice(2, 4)), l = Number(r.slice(4, 6));
	return new Date(i, a, o, s, c, l).toISOString();
}
async function wg(e, t) {
	let n = Sg(e), r = await U(n), { counts: i, lineCount: a } = await Og(e, r), { entries: o, truncated: s } = await gg(n, r.size, a), c = e === t, l = c ? null : r.mtime.toISOString();
	return {
		id: e,
		fileName: e,
		startedAt: Cg(e),
		endedAt: l,
		sizeBytes: r.size,
		modifiedAt: r.mtime.toISOString(),
		live: c,
		...i,
		entries: o,
		truncated: s
	};
}
async function Tg() {
	let e = bg();
	return await R(e, { recursive: !0 }), (await B(e, { withFileTypes: !0 })).filter((e) => e.isFile() && yg.test(e.name)).map((e) => e.name).sort((e, t) => t.localeCompare(e));
}
async function Eg(e, t) {
	let n = e[0];
	if (n === void 0) return null;
	let r = await U(Sg(n)).then((e) => e.mtime.toISOString(), () => null);
	return Lh(Cg(n), t, r) ? n : null;
}
var Dg = new _g();
function Og(e, t) {
	return Dg.count(e, Sg(e), {
		ino: t.ino,
		size: t.size,
		mtimeMs: t.mtimeMs
	});
}
async function kg(e) {
	let t = await Tg(), n = await Eg(t, e);
	return Dg.keepOnly(t), {
		sessions: await Promise.all(t.map(async (e) => {
			let t = await U(Sg(e)), r = e === n;
			return {
				id: e,
				fileName: e,
				startedAt: Cg(e),
				endedAt: r ? null : t.mtime.toISOString(),
				sizeBytes: t.size,
				modifiedAt: t.mtime.toISOString(),
				live: r,
				...(await Og(e, t)).counts
			};
		})),
		logsDirectory: bg()
	};
}
async function Ag(e, t) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "read-log" }));
	let n = xg(e.id), r = await Tg();
	if (!r.includes(n)) throw Error(G("errors.logMissing"));
	return wg(n, await Eg(r, t));
}
async function jg(e) {
	if (!x(e)) throw Error(G("errors.requestInvalid", { request: "export-log" }));
	let t = xg(e.id);
	if (!(await Tg()).includes(t)) throw Error(G("errors.logMissing"));
	let n = await wt.showSaveDialog({
		title: G("common.exportTitle", { name: t }),
		defaultPath: t,
		filters: [{
			name: G("logs.fileType"),
			extensions: ["log"]
		}]
	});
	return n.canceled || !n.filePath ? !1 : (await jt(Sg(t), n.filePath), !0);
}
async function Mg(e, t) {
	let n = Rh((await Tg().catch(() => [])).map((e) => ({
		name: e,
		startedAt: Cg(e)
	})), e, t);
	return n === null ? null : {
		name: n,
		file: Sg(n)
	};
}
function Ng() {
	return bg();
}
//#endregion
//#region electron/main/services/serverProcessService.ts
var Pg = 5e3, Fg = W.join(process.env.SystemRoot ?? "C:\\Windows", "System32"), Ig = W.join(Fg, "WindowsPowerShell", "v1.0", "powershell.exe"), Lg = 3e4, Rg = 6e4, zg = 8e3, Bg = 3e3, Vg = 1048576, Hg = "@DS@", Ug = 6, Wg = 2e3, Gg = 1e4;
function Kg(e) {
	return /Play_2x/i.test(e) ? "2" : "1";
}
function qg(e, t) {
	return e.startsWith("[DedicatedServer] > ") ? "command" : t || e.includes("FATAL") || e.includes("ERROR") || e.includes("ASSERT") || e.includes("Exception") ? "error" : e.includes("WARNING") || e.includes(" WARN ") || e.toLowerCase().includes("warning:") ? "warning" : e.includes("SERVING") || e.toLowerCase().includes("player connect") || e.toLowerCase().includes("player entered") ? "notice" : e.startsWith("[DedicatedServer]") ? "dedicated" : e.startsWith("[Coop]") ? "coop" : "normal";
}
var Jg = class extends Bt {
	child = null;
	stdoutReader = null;
	stderrReader = null;
	lines = [];
	state = M();
	lastExit = null;
	lineId = 0;
	stopTimer = null;
	telemetryTimer = null;
	telemetryInterval = Wg;
	previousCpuSeconds = null;
	previousCpuSampleTime = null;
	telemetryProcessId = null;
	telemetrySampling = !1;
	commandProbeTimer = null;
	timeModeTimer = null;
	readingTimeMode = !1;
	readTimeModeAgain = !1;
	timeModeFailures = 0;
	timeModeUnsupported = !1;
	commandProbeId = null;
	pendingManagedCommands = /* @__PURE__ */ new Map();
	tracker = new Ri();
	idFilters = new ht();
	startedMods = {
		installed: [],
		enabled: [],
		warSails: !1
	};
	sharedSteamIdsWarned = /* @__PURE__ */ new Set();
	saveTimer = null;
	restartCancelReason = null;
	stopRequested = !1;
	crashRestartThisRun = !0;
	rescueMode = "auto";
	servedThisRun = !1;
	loadedASave = !1;
	fixesBackedUp = !1;
	faultMod = null;
	crashRestarts = new Mp({
		readSetting: Op,
		restart: (e, t, n) => Y(async () => {
			if (await e()) {
				this.restartCancelReason = null, this.state = {
					...this.state,
					restarting: !0
				}, this.emitState();
				try {
					n && await this.backupBeforeFixes(this.state.saveName), await this.launch(!1, t, n ? { [Kd]: "load" } : {});
				} finally {
					this.restartCancelReason = null, this.state = {
						...this.state,
						restarting: !1
					}, this.emitState();
				}
			}
		}),
		publish: (e) => {
			this.state = {
				...this.state,
				crashRestart: e
			}, this.emitState();
		},
		line: (e, t) => this.addLauncherLine(e, t)
	});
	autoRestart = new jp({
		readSetting: Dp,
		warn: () => {
			try {
				this.sendCommand(`say ${G("autoRestart.say")}`);
			} catch {}
			this.addLauncherLine((e) => e("launcherLine.autoRestart"), !1);
		},
		restart: () => this.restart(),
		failed: (e) => {
			let t = e instanceof Error ? e.message : String(e);
			this.addLauncherLine((e) => e("launcherLine.autoRestartFailed", { error: t }), !0);
		},
		cancelledAfterWarning: () => this.addLauncherLine((e) => e("launcherLine.autoRestartOff"), !1),
		clock: {
			now: Date.now,
			setTimeout: (e, t) => setTimeout(e, t),
			clearTimeout: (e) => clearTimeout(e)
		}
	});
	autoRestartRun = null;
	joinPause = new Dd();
	pauseOnJoin = !1;
	joinPauseTimer = null;
	joinPauseQueue = Promise.resolve();
	autoBackups = new zf((e) => Y(() => mp(e, () => this.state)), (e, t) => this.addLauncherLine((n) => n("launcherLine.autoBackupFailed", {
		name: e,
		error: t instanceof Error ? t.message : String(t)
	}), !0), () => {
		this.state = {
			...this.state,
			backedUpAt: (/* @__PURE__ */ new Date()).toISOString()
		}, this.emitState();
	});
	async backupBeforeFixes(e) {
		if (e) try {
			await hp(e, () => this.state), this.addLauncherLine((t) => t("launcherLine.fixesBackupKept", { name: e }), !1);
		} catch (t) {
			this.addLauncherLine((n) => n("launcherLine.fixesBackupFailed", {
				name: e,
				error: t instanceof Error ? t.message : String(t)
			}), !0);
		}
	}
	async recordCrash(e, t) {
		try {
			let n = (/* @__PURE__ */ new Date()).toISOString(), r = this.state.startedAt, i = await Mg(r, n), [a, o, s, c] = await Promise.all([
				Ah(),
				Oh(),
				dh(i?.file ?? null),
				uh(r)
			]), l = Xe(this.lines, r), u = ph({
				exitCode: je(e),
				console: l.map((e) => e.text),
				runLog: s,
				engineLog: c,
				modules: this.startedMods.enabled
			}), d = yh(), f = a ? Vm(a, u, d) : null, p = d.spent() ? null : f, m = rt(e, t)?.kind ?? "other", h = Qm({
				match: p,
				exitCode: e,
				refusalSeen: t,
				faultMod: this.faultMod,
				errorLines: Je(l, m).map((e) => e.text),
				at: n,
				startedAt: r,
				save: this.state.saveName,
				log: i?.name ?? null,
				bundled: o,
				logError: p ? null : Zm(c, s)
			});
			return await jh.add(h), h.held && this.addLauncherLine((e) => e("launcherLine.crashHeld"), !1), h.held;
		} catch (e) {
			return console.warn(`[Crashes] the crash could not be recorded: ${Km(e instanceof Error ? e.message : String(e))}`), !1;
		}
	}
	lastExitCode() {
		return this.lastExit;
	}
	snapshot() {
		return {
			state: {
				...this.state,
				players: [...this.state.players],
				...this.modTest ? { modTest: { ...this.modTest } } : {}
			},
			lines: [...this.lines]
		};
	}
	modTest = null;
	modTestStop = null;
	lastOutputAt = 0;
	engineNotes = new vm({
		read: () => z(W.join(F.getPath("userData"), "server-run-processes.json"), "utf8"),
		write: (e) => ar(W.join(F.getPath("userData"), "server-run-processes.json"), e)
	});
	modTestReserved = !1;
	modTestActive() {
		return this.modTest !== null || this.modTestReserved;
	}
	refuseDuringModTest() {
		if (this.modTest || this.modTestReserved) throw Error(G("modTest.busy"));
	}
	reserveModTest() {
		return this.modTestReserved = !0, () => {
			this.modTestReserved = !1;
		};
	}
	startGate = () => Promise.resolve(!0);
	setStartGate(e) {
		this.startGate = e;
	}
	beginModTest(e) {
		this.crashRestarts.cancel(), this.modTest = {
			done: 0,
			total: 0
		}, this.modTestStop = e, this.emitState();
	}
	endModTest() {
		this.modTest = null, this.modTestStop = null, this.state.running || (this.state = {
			...this.state,
			exitCode: null,
			exitedAt: null,
			stoppedByHost: !0
		}), this.emitState();
	}
	modTestProgress(e, t) {
		this.modTest && (this.modTest = {
			done: e,
			total: t
		}, this.emitState());
	}
	async launchModTest() {
		this.lastOutputAt = Date.now(), await Y(() => {
			if (this.child) throw Error(G("modTest.stopFirst"));
			return this.launch(!1, void 0, {}, !1);
		});
	}
	async endLeftoverEngine() {
		if (this.child || this.state.running) return;
		let e = await Bi().catch(() => null);
		e && this.addLeftoverLine(await this.engineNotes.endLeftovers(e));
	}
	stopModTestRun() {
		return !this.child || !this.state.running ? Promise.resolve() : new Promise((e) => {
			let t = (n) => {
				n.running || (this.off("state", t), e());
			};
			this.on("state", t), !this.state.stopping && this.stopGracefully();
		});
	}
	modTestWatch() {
		return {
			phase: this.state.phase,
			running: this.state.running,
			exitCode: this.state.exitCode,
			lastOutputAt: this.lastOutputAt,
			startedAt: this.state.startedAt ? Date.parse(this.state.startedAt) : Date.now()
		};
	}
	async refresh() {
		if (this.child) return this.snapshot();
		let e = await Bi().catch(() => null);
		if (!e) return this.state.externalServer && (this.state = {
			...this.state,
			externalServer: !1
		}, this.emitState()), this.snapshot();
		let t = await Qg(e, K());
		return t !== this.state.externalServer && (this.state = {
			...this.state,
			externalServer: t
		}, this.emitState()), this.snapshot();
	}
	resyncPlayers() {
		if (!i(this.state)) throw Error(G(this.state.stopping ? "game.stopping" : "server.notRunning"));
		this.sendCommand("@sync");
	}
	players() {
		return {
			current: this.tracker.current,
			seen: this.tracker.seen
		};
	}
	banFile() {
		return this.tracker.banFile;
	}
	kickPeer(e) {
		this.operatorCommand(pt(e));
	}
	start(e = !1, t) {
		return this.refuseDuringModTest(), this.crashRestarts.reset(), Y(async () => {
			if (this.refuseDuringModTest(), t !== void 0) {
				let e = await Tp();
				if (e !== null && e !== t) throw Error(G("setups.changedBeforeStart"));
			}
			return this.launch(e);
		});
	}
	resetCrashRestartsForRescue() {
		this.crashRestarts.resetForRescue();
	}
	forceStopForRescue() {
		this.forceStop();
	}
	exclusive(e) {
		return Y(e);
	}
	async launchRescue(e) {
		this.refuseDuringModTest(), await this.launch(!1, void 0, e, !1);
	}
	async launch(e, t, n = {}, r = !0) {
		if (this.child && !this.child.killed) return this.snapshot();
		if (!this.modTest && !await this.startGate().catch(() => !1)) throw Error(G("modTest.restoreFirst"));
		this.state.portInUse && (this.state = {
			...this.state,
			portInUse: null
		}, this.emitState());
		let i = await Bi(), a = K();
		if (await Qg(i, a)) throw Error(G("server.alreadyRunning"));
		let o = await this.engineNotes.endLeftovers(i);
		o.length > 0 && await new Promise((e) => setTimeout(e, 1e3));
		let s = await yr(), c = s.exists ? s.config : Mn;
		if (s.exists && s.errors.port) throw Error(G("server.invalidConfig", { error: s.errors.port }));
		try {
			await Zg(c.port, W.dirname(i));
		} catch (e) {
			if (!(e instanceof sm)) throw e;
			return this.state = {
				...this.state,
				portInUse: await this.ownedPortInUse(e.portInUse, i)
			}, this.addLeftoverLine(o), this.addLauncherLine((e) => e("server.portInUse", { port: c.port }), !0), this.emitState(), this.snapshot();
		}
		let l = () => Uu().then((e) => ({
			snapshot: e,
			error: null
		}), (e) => ({
			snapshot: null,
			error: e instanceof Error ? e.message : String(e)
		})), { snapshot: u, error: d } = await l(), f = u && !this.modTest ? await od(u) : [];
		f.length > 0 && ({snapshot: u, error: d} = await l()), u && !this.modTest && await Gu(u).catch((e) => (console.warn(`[Server] could not add the companion modules: ${e instanceof Error ? e.message : String(e)}`), !1)) && ({snapshot: u, error: d} = await l());
		let p = u ? await sd(u) : [], m = c.saveName, h = this.modTest ? null : await Tu(m).then((e) => e === "noFile" ? {
			build: (e) => e("launcherLine.saveSettingsLater", { name: m }),
			stderr: !1
		} : e ? {
			build: (t) => t("launcherLine.saveSettingsUsed", {
				name: m,
				count: e
			}),
			stderr: !1
		} : null, (e) => ({
			build: (t) => t("launcherLine.saveSettingsFailed", {
				name: m,
				error: e instanceof Error ? e.message : String(e)
			}),
			stderr: !0
		})), g = await pu(), _ = await mu(), v = (await Ep())?.region ?? "EU", y = await Lu(), b = Oi(process.env.COOP_STEAM_BAN_FILE, await fr(), await Di(W.dirname(i))), x = c.saveName !== "" && await U(W.join(Uf(), `${c.saveName}.sav`)).then((e) => e.isFile(), () => !1);
		if (this.restartCancelReason) {
			let e = this.restartCancelReason;
			return this.addLeftoverLine(o), this.addLauncherLine((t) => t("launcherLine.restartCancelled", { reason: t(e) }), !0), this.snapshot();
		}
		if (t && !t()) return this.addLeftoverLine(o), this.snapshot();
		this.pauseOnJoin = y, this.sharedSteamIdsWarned = /* @__PURE__ */ new Set(), this.tracker.start(b), this.joinPause.reset(), this.clearReaders(), this.startedMods = u?.exists ? {
			installed: u.installed,
			enabled: u.enabled,
			warSails: u.warSails
		} : {
			installed: [],
			enabled: [],
			warSails: !1
		}, this.clearStopTimer(), this.lines = [], this.crashRestartThisRun = r, this.stopRequested = !1, this.rescueMode = n.COODSZ_SAVE_RESCUE === "full" || n.COODSZ_SAVE_RESCUE === "load" ? n[Kd] : "auto", this.servedThisRun = !1, this.loadedASave = x, this.fixesBackedUp = this.rescueMode !== "auto", this.faultMod = null, this.state = {
			...M(),
			running: !0,
			phase: "starting",
			saveName: c.saveName,
			joinPort: c.port,
			passwordProtected: c.password.length > 0,
			steamLobby: c.steam,
			autosaveMinutes: c.autosaveMinutes,
			timeControlsAtStart: g,
			pvpRulesAtStart: _,
			startedAt: (/* @__PURE__ */ new Date()).toISOString(),
			executablePath: i,
			needsEula: !1,
			commandInputVerified: !1,
			telemetry: null
		}, this.addLeftoverLine(o);
		let S = d ?? (u?.exists ? u.discoveryError : null);
		S && this.addLauncherLine((e) => e("launcherLine.modsUnread", { error: S.trim().replace(/\.+$/, "") }), !1);
		for (let e of f) this.addLauncherLine(e.build, e.warning);
		for (let e of p) this.addLauncherLine(e, !0);
		h && this.addLauncherLine(h.build, h.stderr), this.engineNotes.begin(Date.now()), this.child = Ht(i, Lr({
			acceptEula: e,
			dataDirectory: a,
			region: v
		}), {
			cwd: W.dirname(i),
			env: {
				...process.env,
				[Kd]: "auto",
				...n,
				BANNERLORD_USER_DIR: a,
				COODSZ_SERVER_DATA_DIR: a,
				COOP_DS_PLAYER_IDS: "1"
			},
			windowsHide: !0,
			stdio: [
				"pipe",
				"pipe",
				"pipe"
			]
		}), this.engineNotes.noteHost(this.child.pid, i), this.startTelemetry(), this.modTest || jh.started().catch(() => void 0), this.joinPauseTimer = setInterval(() => this.tickJoinPause(), 1e3), this.stdoutReader = $t({ input: this.child.stdout }), this.stderrReader = $t({ input: this.child.stderr }), this.stdoutReader.on("line", (e) => this.handleOutput(e, !1)), this.stderrReader.on("line", (e) => this.handleOutput(e, !0)), this.child.once("error", (e) => {
			this.addLauncherLine((t) => t("launcherLine.couldNotStart", { error: e.message }), !0), this.loadedASave = !1, this.finish(-1);
		});
		let C = this.child;
		return om(C, () => ({
			stopWanted: this.stopRequested,
			generation: this.crashRestarts.generationNow()
		}), im, (e, t) => {
			this.child === C && this.finish(e ?? -1, t.stopWanted, t.generation);
		}), this.emitState(), this.snapshot();
	}
	async readEula() {
		let e = W.dirname(await Bi()), [t, n] = await Promise.all(["EULA.md", "LICENSE.txt"].map((t) => z(W.join(e, t), "utf8").catch(() => null)));
		return t === null || n === null ? null : {
			agreement: t,
			license: n
		};
	}
	sendCommand(e) {
		if (typeof e != "string") throw Error(G("errors.consoleType"));
		let t = e.trim();
		if (!t) throw Error(G("errors.consoleEmpty"));
		if (t.length > 2048) throw Error(G("errors.consoleTooLong"));
		if (/[\r\n\0]/.test(t)) throw Error(G("errors.consoleControl"));
		if (!this.child || !this.state.running || !this.child.stdin.writable) throw Error(G("server.notRunning"));
		this.child.stdin.write(`${t}\n`, "utf8");
	}
	executeManagedCommand(e, t = !1, n = fe) {
		if (typeof e != "string") return Promise.reject(Error(G("errors.managedType")));
		if (!this.state.commandInputVerified) return Promise.reject(Error(G("cheats.channelUnconfirmed")));
		let r = e.trim();
		if (!r) return Promise.reject(Error(G("errors.managedEmpty")));
		if (r.length > 2048) return Promise.reject(Error(G("errors.managedTooLong")));
		if (/[\r\n\0]/.test(r)) return Promise.reject(Error(G("errors.managedControl")));
		if (!n(r)) return Promise.reject(Error(G("errors.managedName")));
		if (!this.child || !this.state.running || !this.child.stdin.writable) return Promise.reject(Error(G("server.notRunning")));
		let i = Wt(16).toString("hex");
		t && this.joinPause.hostSending(r);
		let a = new Promise((e, t) => {
			let n = setTimeout(() => {
				this.pendingManagedCommands.delete(i), t(Error(G("cheats.timeout")));
			}, 15e3);
			this.pendingManagedCommands.set(i, {
				command: r,
				resolve: e,
				reject: t,
				timer: n
			});
			try {
				this.child?.stdin.write(`@managed ${i} ${r}\n`, "utf8");
			} catch (e) {
				clearTimeout(n), this.pendingManagedCommands.delete(i), t(e instanceof Error ? e : Error(String(e)));
			}
		});
		return t ? a.then((e) => (Ed(r, e) && this.joinPause.hostAccepted(r), e)) : a;
	}
	operatorCommand(e) {
		if (typeof e != "string" || g(e) !== "operator") throw Error(G("errors.operatorName"));
		if (!i(this.state)) throw Error(G(this.state.stopping ? "game.stopping" : "server.notRunning"));
		let t = e.trim();
		if (t.toLowerCase() !== "save") this.sendCommand(t);
		else if (!this.save()) throw Error(G(this.state.stopping ? "game.stopping" : "game.saving"));
	}
	stop(e = !1) {
		if (this.modTest && this.modTestStop) {
			this.modTestStop();
			return;
		}
		let t = this.child ? ke(this.state, e) : "none";
		e && t !== "graceful" || (this.cancelRestart("restart.stoppedFromManager"), this.crashRestarts.cancel(), t === "force" ? this.forceStop() : t === "graceful" && this.stopGracefully());
	}
	stopGracefully() {
		this.stopRequested = !0, this.state = {
			...this.state,
			stopping: !0,
			phase: "stopping"
		}, this.addLauncherLine((e) => e("launcherLine.stopping"), !1), this.emitState(), this.sendCommand("stop"), this.stopTimer = setTimeout(() => {
			this.addLauncherLine((e) => e("launcherLine.forceKill"), !0), this.cancelRestart("restart.forceStopped"), this.forceStop();
		}, Lg);
	}
	save() {
		return !this.child || !this.state.running || this.state.stopping || this.state.saving ? !1 : (this.sendCommand("save"), this.state = {
			...this.state,
			saving: !0
		}, this.emitState(), this.saveTimer = setTimeout(() => {
			this.saveTimer = null, this.addLauncherLine((e) => e("launcherLine.saveUnconfirmed"), !0), this.state = {
				...this.state,
				saving: !1
			}, this.emitState();
		}, Rg), !0);
	}
	async restart() {
		if (this.refuseDuringModTest(), !this.child || !this.state.running || this.state.stopping || this.state.restarting) return this.snapshot();
		let e = () => {}, t = new Promise((t) => {
			e = t;
		}), n = (t) => {
			t.running || e(t.exitCode);
		};
		this.on("state", n), this.restartCancelReason = null, this.state = {
			...this.state,
			restarting: !0
		};
		try {
			this.stopGracefully();
			let e = await t, n = this.restartCancelReason, r = b(e, n);
			return r ? (this.addLauncherLine((t) => t("launcherLine.restartCancelled", { reason: t(r, { code: e ?? "unknown" }) }), !0), this.snapshot()) : await this.start();
		} finally {
			this.off("state", n), this.restartCancelReason = null, this.state = {
				...this.state,
				restarting: !1
			}, this.emitState();
		}
	}
	cancelRestart(e) {
		this.state.restarting && !this.restartCancelReason && (this.restartCancelReason = e);
	}
	autoRestartChanged() {
		this.autoRestart.settingChanged();
	}
	cancelCrashRestart() {
		this.crashRestarts.cancel();
	}
	writesHeldBy = Promise.resolve();
	holdWritesUntil(e) {
		this.writesHeldBy = e.catch(() => void 0);
	}
	writesSettled() {
		return this.writesHeldBy;
	}
	settingsWrite(e) {
		return this.writesHeldBy.then(async () => {
			if (!this.modTest && !await this.startGate().catch(() => !1)) throw Error(G("modTest.restoreFirst"));
			return this.crashRestarts.afterWrite(e);
		});
	}
	setupSwitched(e) {
		this.crashRestarts.setupSwitched(e), this.state.portInUse && (this.state = {
			...this.state,
			portInUse: null
		}, this.emitState());
	}
	setupRenamed(e, t) {
		this.crashRestarts.setupRenamed(e, t);
	}
	stopWithoutSave() {
		if (this.modTest) return Promise.reject(Error(G("modTest.busy")));
		if (!this.child) return Promise.resolve();
		let e = new Promise((e) => {
			let t = setTimeout(e, Lg);
			this.once("exit", () => {
				clearTimeout(t), e();
			});
		});
		return this.cancelRestart("restart.stoppedFromManager"), this.crashRestarts.cancel(), this.forceStop(), e;
	}
	forceStop() {
		let e = this.child;
		if (e?.pid) {
			if (this.stopRequested = !0, this.clearStopTimer(), this.stopTelemetry(), this.rejectPendingManagedCommands(G("errors.commandForceStopped")), process.platform === "win32") {
				Ht(W.join(Fg, "taskkill.exe"), [
					"/pid",
					String(e.pid),
					"/t",
					"/f"
				], {
					windowsHide: !0,
					stdio: "ignore"
				}).unref();
				return;
			}
			try {
				e.kill("SIGKILL");
			} catch {}
		}
	}
	handleOutput(t, n) {
		if (!n && t.startsWith(Hg) && this.handleControl(t.slice(4))) return;
		this.addLine(this.idFilters.line(t, n), n), !this.state.refusalSeen && ut.test(t) && (this.state = {
			...this.state,
			refusalSeen: !0
		});
		let r = n ? null : S(t), i = r?.reason === "operator save" && this.state.saving;
		if (r && (r.saved || i) && (i && this.clearSaveTimer(), this.state = {
			...this.state,
			saving: !i && this.state.saving,
			savedAt: r.saved ? (/* @__PURE__ */ new Date()).toISOString() : this.state.savedAt
		}, this.emitState()), r?.save && !this.modTest && this.autoBackups.saved(r.save), !n && !this.fixesBackedUp && !this.modTest && ef(t) !== null) {
			this.fixesBackedUp = !0;
			let e = this.state.saveName;
			Y(() => this.backupBeforeFixes(e));
		}
		let a = n ? null : $e(t);
		a && (this.startedMods = {
			...this.startedMods,
			warSails: a.on
		}, this.state = {
			...this.state,
			warSails: a
		}, this.emitState());
		let o = n ? this.state : ve(this.state, t);
		o !== this.state && (this.state = o, this.emitState());
		let s = n ? this.state : e(this.state, t);
		s !== this.state && (this.state = s, this.emitState());
		let c = n ? this.state : ae(this.state, t);
		c !== this.state && (this.state = c, this.emitState()), this.state.phase !== "serving" && /^\[DedicatedServer\] SERVING\b/.test(t) && (this.servedThisRun = !0, this.state = {
			...this.state,
			phase: "serving"
		}, this.emitState(), this.state.executablePath && this.engineNotes.note(this.state.executablePath), this.trySendCommand("@sync"), this.probeCommandInput());
	}
	handleControl(e) {
		let t;
		try {
			t = JSON.parse(e);
		} catch {
			return this.addLine(this.idFilters.line(`${Hg}${e}`, !1), !1), this.trySendCommand("@sync"), !0;
		}
		if (t.ev === "players") {
			this.state = {
				...this.state,
				players: this.tracker.update(t.list, Date.now())
			}, this.emitState();
			for (let e of u(this.tracker.current, this.sharedSteamIdsWarned)) this.addLauncherLine((t) => t(e.count === 2 ? "launcherLine.sharedSteamIdTwo" : "launcherLine.sharedSteamIdMany", {
				name: e.name,
				count: e.count
			}), !0);
			return this.runJoinPause(this.joinPause.update(this.state.players, Date.now(), this.joinPauseActive())), this.readTimeMode(), !0;
		}
		if (t.ev === "state") return this.state = {
			...this.state,
			phase: typeof t.phase == "string" ? t.phase : this.state.phase,
			saveName: typeof t.save == "string" ? t.save : this.state.saveName,
			detail: typeof t.detail == "string" ? t.detail : "",
			passwordProtected: t.pw === !0
		}, this.state.phase === "serving" && (this.servedThisRun = !0), this.emitState(), !0;
		if (t.ev === "managed-command") {
			let e = typeof t.id == "string" ? t.id : "";
			if (e === this.commandProbeId) return this.clearCommandProbe(), this.state.running && (this.state = {
				...this.state,
				commandInputVerified: !0
			}, this.emitState(), this.startTimeModeReads(), this.executeManagedCommand(m).catch(() => void 0)), !0;
			let n = this.pendingManagedCommands.get(e);
			if (!n) return !0;
			clearTimeout(n.timer), this.pendingManagedCommands.delete(e);
			let r = typeof t.output == "string" ? t.output.slice(0, Vg) : "", i = me(this.state, n.command, t.ok === !0, r);
			return i !== this.state && (this.state = i, this.emitState()), n.resolve({
				requestId: e,
				succeeded: t.ok === !0,
				output: r
			}), !0;
		}
		if (t.ev === "module-fault") {
			let e = this.startedMods, n = this.state.phase !== "serving", r = t.module;
			n && typeof r == "string" && r.trim() && (this.faultMod = Ce(e.installed, r.trim())?.id ?? r.trim());
			let i = kd(t, e, n);
			return i && this.addLine(i, !0, Md((r) => kd(t, e, n, r) ?? i)), !0;
		}
		return !0;
	}
	trySendCommand(e) {
		try {
			this.child?.stdin.writable && this.child.stdin.write(`${e}\n`, "utf8");
		} catch {}
	}
	addLauncherLine(e, t) {
		let { text: n, translated: r } = jd(e);
		this.addLine(n, t, r);
	}
	addLine(e, t, n) {
		if (!e.trim()) return;
		let r = {
			id: ++this.lineId,
			text: e,
			kind: qg(e, t),
			stderr: t,
			receivedAt: (/* @__PURE__ */ new Date()).toISOString(),
			...n ? { translated: n } : {}
		};
		this.lastOutputAt = Date.now(), this.lines.push(r), this.lines.length > Pg && this.lines.splice(0, this.lines.length - Pg), this.emit("line", r);
	}
	finish(e, t = this.stopRequested, n = this.crashRestarts.generationNow()) {
		if (!this.state.running && !this.child) return;
		this.stopRequested = t, this.clearStopTimer(), this.clearSaveTimer(), this.stopTelemetry(), this.clearCommandProbe(), this.stopTimeModeReads(), this.joinPauseTimer && clearInterval(this.joinPauseTimer), this.joinPauseTimer = null, this.joinPause.reset(), this.rejectPendingManagedCommands(G("errors.commandExited")), this.clearReaders(), this.child = null, this.tracker.stop(), this.lastExit = e;
		let r = e !== 0 && !this.stopRequested && Xe(this.lines, this.state.startedAt).some((e) => Ue(e.text, this.state.joinPort));
		this.state = {
			...this.state,
			...r ? { portInUse: {
				port: this.state.joinPort,
				ownerPid: null,
				ownerName: null
			} } : {},
			running: !1,
			stopping: !1,
			phase: e === 0 ? "exited" : "fatal",
			exitedAt: (/* @__PURE__ */ new Date()).toISOString(),
			exitCode: e,
			needsEula: e === Ug,
			stoppedByHost: this.stopRequested,
			commandInputVerified: !1,
			players: [],
			saving: !1,
			timeControlsAtStart: null,
			pvpRulesAtStart: null
		}, e === Ug ? this.addLauncherLine((e) => e("launcherLine.eula"), !1) : e !== 0 && !this.stopRequested && this.addLauncherLine((t) => t("launcherLine.exitedUnexpectedly", { code: Le(e) }), !0), this.emit("exit", e, this.stopRequested), this.emitState();
		let i = this.servedThisRun || this.rescueMode === "full" ? null : {
			mode: this.rescueMode,
			loadedASave: this.loadedASave
		}, a = this.state.refusalSeen, o = !r && !this.stopRequested && this.rescueMode !== "full" && !this.modTest && rt(e, a) !== null, s = (t) => {
			!t && !r && this.crashRestartThisRun && this.crashRestarts.onExit(e, this.stopRequested, i, a, n);
		}, c = this.state.joinPort, l = this.state.executablePath;
		r && l && cm(c, W.dirname(l)).then((e) => this.ownedPortInUse({
			port: c,
			...e
		}, l)).then((e) => {
			this.state.running || this.state.portInUse?.port !== c || (this.state = {
				...this.state,
				portInUse: e
			}, this.emitState());
		}), o ? this.recordCrash(e, a).then(s, () => s(!1)) : s(!1);
		let u = this.state.executablePath;
		u && e === 0 ? this.engineNotes.clear() : u && this.engineNotes.note(u).then(() => this.engineNotes.endLeftovers(u)).then((e) => this.addLeftoverLine(e));
	}
	async ownedPortInUse(e, t) {
		let { ownServer: n, ...r } = e;
		return n && r.ownerPid !== null && await this.engineNotes.owns(t, r.ownerPid) ? e : r;
	}
	addLeftoverLine(e) {
		if (e.length === 0) return;
		let t = [...new Set(e.map((e) => e.name))].join(", ");
		this.addLauncherLine((e) => e("launcherLine.leftoverEnded", { names: t }), !1);
	}
	emitState() {
		this.emit("state", this.snapshot().state);
		let e = this.state.running && !this.modTest ? this.state.startedAt : null;
		e !== this.autoRestartRun && (this.autoRestartRun = e, this.autoRestart.update(e === null ? null : Date.parse(e)));
	}
	probeCommandInput() {
		if (this.commandProbeId) return;
		let e = Wt(16).toString("hex");
		this.commandProbeId = e, this.commandProbeTimer = setTimeout(() => {
			this.clearCommandProbe(), this.addLauncherLine((e) => e("launcherLine.channelSilent"), !0);
		}, 15e3), this.trySendCommand(`@managed ${e} coop.debug.steam.status`);
	}
	clearCommandProbe() {
		this.commandProbeTimer && clearTimeout(this.commandProbeTimer), this.commandProbeTimer = null, this.commandProbeId = null;
	}
	startTimeModeReads() {
		this.timeModeFailures = 0, this.timeModeUnsupported = !1, this.readTimeMode(), this.timeModeTimer ||= setInterval(() => this.readTimeMode(), zg);
	}
	stopTimeModeReads() {
		this.timeModeTimer && clearInterval(this.timeModeTimer), this.timeModeTimer = null, this.readTimeModeAgain = !1;
	}
	readTimeMode() {
		if (!this.timeModeUnsupported && i(this.state)) {
			if (this.readingTimeMode) {
				this.readTimeModeAgain = !0;
				return;
			}
			this.readingTimeMode = !0, this.executeManagedCommand("coop.debug.get_time_mode").then((e) => {
				let t = ct(this.timeModeFailures, e.succeeded);
				this.timeModeFailures = t.failures, t.unsupported && (this.timeModeUnsupported = !0, this.stopTimeModeReads());
			}, () => void 0).finally(() => {
				this.readingTimeMode = !1, this.readTimeModeAgain && (this.readTimeModeAgain = !1, this.readTimeMode());
			});
		}
	}
	setPauseOnJoin(e) {
		this.pauseOnJoin = e;
	}
	joinPauseActive() {
		return this.pauseOnJoin && this.state.phase === "serving" && i(this.state);
	}
	tickJoinPause() {
		(this.joinPause.holding || this.joinPause.waiting.length !== 0) && this.runJoinPause(this.joinPause.tick(Date.now(), this.joinPauseActive()));
	}
	runJoinPause(e) {
		if (e === "none") return;
		let t = this.joinPause.hostCommandCount;
		this.joinPauseQueue = this.joinPauseQueue.then(async () => {
			let n = async (e) => {
				let t = await this.executeManagedCommand(e);
				return {
					ok: t.succeeded,
					output: t.output
				};
			};
			if (e === "pause") {
				let e;
				try {
					e = await n(vd);
				} catch {
					this.joinPause.pauseFailed(Date.now()), this.addLauncherLine((e) => e("launcherLine.joinPauseFailed"), !0);
					return;
				}
				if (!this.joinPause.paused(e.ok ? e.output : null, Date.now(), this.joinPauseActive())) return;
				let t;
				try {
					t = await n(bd);
				} catch {
					this.joinPause.pauseUnknown(), this.addLauncherLine((e) => e("launcherLine.joinPauseUnknown"), !0);
					return;
				}
				let r = wd(t.output);
				if (!t.ok || r !== null && r !== "Pause") {
					this.joinPause.pauseFailed(Date.now()), this.addLauncherLine((e) => e("launcherLine.joinPauseFailed"), !0);
					return;
				}
				let i = this.joinPause.pauseLanded();
				if (i !== null) {
					let e = await n(i).catch(() => ({
						ok: !1,
						output: ""
					})), t = Kg(i);
					this.addLauncherLine((n) => e.ok ? n("launcherLine.joinHostSpeed", { speed: t }) : n("launcherLine.joinResumeFailed"), !e.ok);
					return;
				}
				if (!this.joinPause.holding) return;
				let a = Kg(this.joinPause.resumeCommand);
				this.addLauncherLine((e) => e("launcherLine.joinPaused", { speed: a }), !1);
				return;
			}
			let r = this.joinPause.gaveUp, i = this.joinPause.resumeCommand, a = Kg(i);
			for (let e = 0; e < 2; e++) {
				if (e > 0 && await new Promise((e) => setTimeout(e, Bg)), this.joinPause.hostCommandCount !== t || !this.state.running) return;
				if ((await n(i).catch(() => ({
					ok: !1,
					output: ""
				}))).ok) {
					this.addLauncherLine((e) => e(r ? "launcherLine.joinGaveUp" : "launcherLine.joinResumed", { speed: a }), !1);
					return;
				}
			}
			this.addLauncherLine((e) => e("launcherLine.joinResumeFailed"), !0);
		});
	}
	clearReaders() {
		this.stdoutReader?.close(), this.stderrReader?.close(), this.stdoutReader = null, this.stderrReader = null;
	}
	clearStopTimer() {
		this.stopTimer && clearTimeout(this.stopTimer), this.stopTimer = null;
	}
	clearSaveTimer() {
		this.saveTimer && clearTimeout(this.saveTimer), this.saveTimer = null;
	}
	rejectPendingManagedCommands(e) {
		for (let t of this.pendingManagedCommands.values()) clearTimeout(t.timer), t.reject(Object.assign(Error(e), { code: ge }));
		this.pendingManagedCommands.clear();
	}
	startTelemetry() {
		this.stopTelemetry(), this.previousCpuSeconds = null, this.previousCpuSampleTime = null, this.telemetryProcessId = null, this.startTelemetryTimer(), this.sampleTelemetry();
	}
	setTelemetryInterval(e) {
		this.telemetryInterval = e, this.telemetryTimer && this.startTelemetryTimer();
	}
	startTelemetryTimer() {
		this.telemetryTimer && clearInterval(this.telemetryTimer), this.telemetryTimer = setInterval(() => {
			this.sampleTelemetry();
		}, this.telemetryInterval);
	}
	stopTelemetry() {
		this.telemetryTimer && clearInterval(this.telemetryTimer), this.telemetryTimer = null;
	}
	async sampleTelemetry() {
		let e = this.child?.pid;
		if (e && this.state.running && !this.telemetrySampling) {
			this.telemetrySampling = !0;
			try {
				let t = await Yg(e);
				if (!this.state.running || this.child?.pid !== e) return;
				if (!t) {
					this.state.telemetry !== null && (this.state = {
						...this.state,
						telemetry: null
					}, this.emitState());
					return;
				}
				let { processId: n, cpuSeconds: r, memoryBytes: i } = t;
				n !== this.telemetryProcessId && (this.state.executablePath && this.engineNotes.note(this.state.executablePath), this.telemetryProcessId = n, this.previousCpuSeconds = null, this.previousCpuSampleTime = null);
				let a = Date.now(), o = 0;
				if (this.previousCpuSeconds !== null && this.previousCpuSampleTime !== null) {
					let e = r - this.previousCpuSeconds, t = (a - this.previousCpuSampleTime) / 1e3;
					o = t > 0 ? Math.max(0, Math.min(100, e / t / Math.max(1, Kt().length) * 100)) : 0;
				}
				this.previousCpuSeconds = r, this.previousCpuSampleTime = a;
				let s = Kt(), c = s.length > 0 ? s.reduce((e, t) => e + t.speed, 0) / s.length : 0, l = {
					timestamp: new Date(a).toISOString(),
					cpuPercent: o,
					cpuSpeedMHz: c,
					memoryBytes: i,
					systemMemoryBytes: Zt(),
					systemFreeMemoryBytes: qt()
				};
				this.state = {
					...this.state,
					telemetry: l
				}, this.emit("telemetry", l);
			} finally {
				this.telemetrySampling = !1;
			}
		}
	}
};
function Yg(e) {
	return process.platform === "win32" ? new Promise((t) => {
		let n = `$child = Get-CimInstance Win32_Process -Filter "ParentProcessId=${e}" | Where-Object { $_.Name -eq 'dotnet.exe' -and $_.CommandLine -like '*TaleWorlds.Starter.DotNetCore.dll*' } | Select-Object -First 1; if ($null -eq $child) { exit 1 }; $server = Get-Process -Id $child.ProcessId -ErrorAction SilentlyContinue; if ($null -eq $server) { exit 1 }; [pscustomobject]@{ pid = [int]$server.Id; cpu = [double]$server.CPU; memory = [int64]$server.WorkingSet64 } | ConvertTo-Json -Compress`;
		Vt(Ig, [
			"-NoProfile",
			"-NonInteractive",
			"-Command",
			n
		], {
			windowsHide: !0,
			timeout: 5e3
		}, (e, n) => {
			if (e || !n.trim()) {
				t(null);
				return;
			}
			try {
				let e = JSON.parse(n);
				if (typeof e.pid != "number" || typeof e.cpu != "number" || typeof e.memory != "number") {
					t(null);
					return;
				}
				t({
					processId: e.pid,
					cpuSeconds: e.cpu,
					memoryBytes: e.memory
				});
			} catch {
				t(null);
			}
		});
	}) : Promise.resolve(null);
}
function Xg(e, t, n) {
	return new Promise((r, i) => {
		let a = tn(t);
		a.once("error", (e) => {
			a.close(), e.code === "EADDRINUSE" || e.code === "EACCES" ? r(!1) : i(e);
		}), a.bind({
			port: e,
			address: n,
			exclusive: !0
		}, () => {
			a.close(), r(!0);
		});
	});
}
async function Zg(e, t) {
	if (!(await Xg(e, "udp4", "0.0.0.0") && await Xg(e, "udp6", "::"))) throw new sm({
		port: e,
		...await cm(e, t)
	});
}
function Qg(e, t) {
	return process.platform === "win32" ? new Promise((n) => {
		let r = W.basename(e), i = `Get-CimInstance Win32_Process | Where-Object { $_.Name -eq '${r}' -or $_.Name -eq 'dotnet.exe' } | Select-Object ProcessId,ParentProcessId,Name,ExecutablePath,CommandLine | ConvertTo-Json -Compress`;
		Vt(Ig, [
			"-NoProfile",
			"-NonInteractive",
			"-Command",
			i
		], {
			windowsHide: !0,
			timeout: 5e3
		}, (i, a) => {
			if (i || !a.trim()) return n(!1);
			try {
				let i = JSON.parse(a), o = Array.isArray(i) ? i : [i], s = W.resolve(e).toLowerCase(), c = W.resolve(t).toLowerCase(), l = o.filter((e) => {
					if (typeof e != "object" || !e) return !1;
					let t = e;
					return typeof t.ProcessId == "number" && typeof t.ParentProcessId == "number" && typeof t.Name == "string" && typeof t.ExecutablePath == "string" && typeof t.CommandLine == "string";
				});
				n(l.some((e) => e.Name.toLowerCase() === r.toLowerCase() && W.resolve(e.ExecutablePath).toLowerCase() === s && e.CommandLine.toLowerCase().includes(c) && l.some((t) => t.ParentProcessId === e.ProcessId && t.Name.toLowerCase() === "dotnet.exe" && t.CommandLine.includes("TaleWorlds.Starter.DotNetCore.dll"))));
			} catch {
				n(!1);
			}
		});
	}) : Promise.resolve(!1);
}
var X = new Jg(), $g = (e) => X.settingsWrite(e);
//#endregion
//#region electron/main/ipc/serverConfigIpc.ts
function e_(e) {
	I.handle("server-config:load", async () => e.readSettled(() => yr())), I.handle("server-config:save", async (t, n) => {
		if (X.snapshot().state.modTest) throw Error(G("modTest.busy"));
		return $g(() => e.withSettledSetups(() => br(n)));
	}), I.handle("server-config:openDataDirectory", async () => {
		let e = await Ot.openPath(xr());
		if (e) throw Error(e);
	});
}
//#endregion
//#region electron/main/ipc/modConfigIpc.ts
var t_ = Promise.resolve();
function n_(e) {
	let t = t_.then(e, e);
	return t_ = t.catch(() => void 0), t;
}
function r_() {
	I.handle("mod-config:load", async (e, t) => xu(t)), I.handle("mod-config:saveSummary", async (e, t) => wu(t)), I.handle("mod-config:battleHostChoices", async (e, t) => {
		let n = typeof t == "string" && t.trim() ? null : await yr().catch(() => null), r = typeof t == "string" && t.trim() ? t.trim() : n?.exists ? n.config.saveName.trim() : "", i = r && W.basename(r) === r && r !== ".." ? await z(W.join(bp(), `${r}.json`), "utf8").catch(() => "") : "", { current: a, seen: o } = X.players();
		return dl(i, [...o, ...a].map((e) => ({
			steamId: e.controllerId,
			name: e.name
		})));
	});
	let e = () => {
		if (X.snapshot().state.modTest) throw Error(G("modTest.busy"));
	};
	I.handle("mod-config:save", async (t, n, r) => (e(), $g(() => Y(() => Su(n, r))))), I.handle("mod-config:saveRaw", async (t, n) => (e(), $g(() => Y(() => Cu(n))))), I.handle("mod-config:loadServerTools", async () => Ou()), I.handle("mod-config:saveServerTools", async (e, t) => {
		let n = await $g(() => Y(() => ku(t)));
		return n.available && n.problem === null && X.setPauseOnJoin(n.settings.pauseOnJoin), n;
	}), I.handle("mod-config:loadMcm", async () => Y(() => n_(() => Au()))), I.handle("mod-config:saveMcm", async (e, t) => $g(() => Y(() => n_(() => ju(t))))), I.handle("mod-config:loadSinglePlayerMcm", async () => $g(() => Y(() => n_(() => Mu())))), I.handle("mod-config:resetMcm", async (e, t) => $g(() => Y(() => n_(() => {
		let e = X.snapshot().state;
		return Nu(t, e.running || e.restarting || e.externalServer);
	})))), I.handle("mod-config:importMcm", async (e, t) => {
		let n = await Fu(t);
		return n === null ? null : $g(() => Y(() => n_(() => Iu(n))));
	}), I.handle("mod-config:openDataDirectory", async () => {
		let e = await Ot.openPath(await Eu());
		if (e) throw Error(e);
	});
}
//#endregion
//#region electron/main/ipc/modsIpc.ts
function i_(e, t) {
	I.handle("mods:load", async () => t.readSettled(() => Uu())), I.handle("mods:save", async (n, r) => $g(() => t.withSettledSetups(() => Wu(r, e)))), I.handle("mods:openModulesDirectory", async () => {
		let e = await Ot.openPath(await J());
		if (e) throw Error(e);
	}), I.handle("mods:find", async () => Yu()), I.handle("mods:addFound", async (t, n) => td(n, e)), I.handle("mods:add", async () => ud(e)), I.handle("mods:workshopIds", async () => nd()), I.handle("mods:openPage", async (e, t) => rd(t)), I.handle("mods:delete", async (t, n) => cd(n, e)), I.handle("mods:share", async (e, t) => dd(t)), I.handle("mods:import", async () => fd()), I.handle("mods:report", async (e, t) => md(t)), I.handle("mods:openFullModList", async () => pd());
}
//#endregion
//#region electron/main/ipc/savesIpc.ts
function a_(e, t) {
	I.handle("saves:load", async () => t.readSettled(() => tp())), I.handle("saves:readActiveSaveModules", async () => t.readSettled(() => rp())), I.handle("saves:create", async (t, n) => $g(() => Y(async () => {
		let t = await op(n, e);
		return t.selectedSaveName && await Pl.forget(t.selectedSaveName), t;
	}))), I.handle("saves:pickSinglePlayerSave", async () => sp()), I.handle("saves:import", async (t, n) => $g(() => Y(async () => {
		let t = await cp(n, e);
		return t.selectedSaveName && await Pl.forget(t.selectedSaveName), t;
	}))), I.handle("saves:export", async (t, n) => lp(n, e)), I.handle("saves:rename", async (n, r) => {
		let { result: i, notice: a } = await $g(() => t.renameSave((t) => up(r, e, t, (e, t) => Pl.rename(e, t))));
		return a ? {
			...i,
			notice: a
		} : i;
	}), I.handle("saves:duplicate", async (t, n) => $g(() => Y(async () => {
		let t = await dp(n, e);
		return t.selectedSaveName && await Pl.copy(n.sourceName.trim(), t.selectedSaveName), t;
	}))), I.handle("saves:delete", async (t, n) => $g(() => Y(async () => {
		let t = await fp(n, e);
		return await Pl.forget(n.name.trim()), t;
	}))), I.handle("saves:backupNow", async (t, n) => Y(() => pp(n, e))), I.handle("saves:restoreBackup", async (t, n) => $g(() => Y(() => vp(n, e)))), I.handle("saves:lastGood", async (t, n) => gp(n, e)), I.handle("saves:restoreLastGood", async (t, n) => $g(() => Y(() => _p(n, e, () => X.stopWithoutSave())))), I.handle("saves:setActive", async (n, r) => $g(() => t.withSettledSetups(() => yp(r, e)))), I.handle("saves:openDirectory", async () => {
		let e = await Ot.openPath(bp());
		if (e) throw Error(e);
	});
}
//#endregion
//#region electron/main/ipc/logsIpc.ts
function o_() {
	let e = X.snapshot().state;
	return {
		running: e.running || e.externalServer,
		since: e.running ? e.startedAt : null
	};
}
function s_() {
	I.handle("logs:load", async () => kg(o_())), I.handle("logs:read", async (e, t) => Ag(t, o_())), I.handle("logs:export", async (e, t) => jg(t)), I.handle("logs:openDirectory", async () => {
		let e = await Ot.openPath(Ng());
		if (e) throw Error(e);
	});
}
//#endregion
//#region electron/main/ipc/consoleIpc.ts
function c_() {
	I.handle("console:snapshot", async () => X.snapshot()), I.handle("console:refresh", async () => X.refresh()), I.handle("console:start", async (e, t) => X.start(!1, typeof t == "string" ? t : void 0)), I.handle("console:readEula", async () => X.readEula()), I.handle("console:acceptEulaAndStart", async (e, t) => X.start(!0, typeof t == "string" ? t : void 0)), I.handle("console:executeManagedCommand", async (e, t) => {
		if (typeof t != "object" || !t || Array.isArray(t)) throw Error(G("errors.requestInvalid", { request: "managed-command" }));
		return X.executeManagedCommand(t.command, !0);
	}), I.handle("console:operatorCommand", async (e, t) => {
		if (typeof t != "object" || !t || Array.isArray(t)) throw Error(G("errors.requestInvalid", { request: "operator-command" }));
		X.operatorCommand(t.command);
	}), I.handle("console:stop", async (e, t) => {
		X.stop(t?.gracefulOnly === !0);
	}), I.handle("console:save", async () => {
		X.save();
	}), I.handle("console:restart", async () => X.restart()), X.on("line", (e) => {
		for (let t of xt.getAllWindows()) t.webContents.send("console:line", e);
	}), X.on("state", (e) => {
		for (let t of xt.getAllWindows()) t.webContents.send("console:state", e);
	}), X.on("telemetry", (e) => {
		for (let t of xt.getAllWindows()) t.webContents.send("console:telemetry", e);
	});
}
//#endregion
//#region shared/cheatCatalogParser.ts
var l_ = {
	"coop.debug.hero.ill_days": ["hero_name"],
	"coop.unstuck": ["player"]
};
function u_(e, t, n) {
	let r = e[t];
	if (typeof r != "string" || !r.trim()) throw Error(n("errors.catalogField", { field: t }));
	return r;
}
function d_(e, t, n) {
	if (!x(e)) throw Error(n("errors.catalogParameter"));
	let r = u_(e, "name", n);
	return {
		id: r,
		label: r,
		description: u_(e, "description", n),
		required: e.required === !0 || t.includes(r),
		type: "text",
		defaultValue: ""
	};
}
function f_(e, t) {
	return t.reduce((e, t) => e.split(`[<${t}>]`).join(`<${t}>`), e);
}
function p_(e, t) {
	if (!x(e)) throw Error(t("errors.catalogCommand"));
	let n = u_(e, "side", t);
	if (n !== "server" && n !== "either" && n !== "client") throw Error(t("errors.catalogSide", { side: n }));
	let r = u_(e, "kind", t);
	if (![
		"action",
		"inspect",
		"audit"
	].includes(r)) throw Error(t("errors.catalogKind", { kind: r }));
	let i = u_(e, "command", t), a = e.arguments;
	if (!Array.isArray(a)) throw Error(t("errors.catalogArguments", { command: i }));
	let o = l_[i] ?? [];
	return {
		id: i,
		name: u_(e, "summary", t),
		description: u_(e, "summary", t),
		category: u_(e, "category", t),
		command: i,
		syntax: f_(u_(e, "usage", t), o),
		side: n === "either" ? "both" : n,
		type: r === "inspect" ? "inspect" : "gameplay",
		parameters: a.map((e) => d_(e, o, t))
	};
}
function m_(e, t) {
	if (!x(e) || !x(e.source) || !Array.isArray(e.commands)) throw Error(t("errors.catalogInvalid"));
	let n = u_(e.source, "commit", t), r = e.commands.map((e) => p_(e, t)), i = /* @__PURE__ */ new Set();
	for (let e of r) {
		if (i.has(e.command)) throw Error(t("errors.catalogDuplicate", { command: e.command }));
		i.add(e.command);
	}
	return {
		sourceRevision: n,
		commands: r.filter((e) => e.side !== "client"),
		clientCommands: r.filter((e) => e.side === "client")
	};
}
//#endregion
//#region electron/main/services/cheatCatalogService.ts
async function h_(e) {
	try {
		return (await U(e)).isFile();
	} catch {
		return !1;
	}
}
function g_() {
	let e = F.getAppPath();
	return [
		W.join(process.resourcesPath, "commands.json"),
		W.join(process.resourcesPath, "resources", "commands.json"),
		W.join(e, "resources", "commands.json")
	];
}
async function __() {
	for (let e of g_()) if (await h_(e)) return e;
	throw Error(G("errors.catalogMissing"));
}
async function v_() {
	let e = await __();
	return m_(JSON.parse(await z(e, "utf8")), G);
}
//#endregion
//#region electron/main/ipc/cheatCatalogIpc.ts
function y_() {
	I.handle("cheats:loadCatalog", async () => v_());
}
//#endregion
//#region electron/main/ipc/settingsIpc.ts
function b_(e, t) {
	I.handle("settings:load", async () => Zo()), I.handle("settings:save", async (t, n) => {
		let r = await ts(n);
		return e(r.settings), r;
	}), I.handle("settings:reset", async () => {
		let t = await is();
		return e(t.settings), t;
	}), I.handle("settings:saveAppearance", async (e, n) => {
		let r = await ns(n);
		return t(r), r;
	}), I.handle("settings:saveStreamerMode", async (e, t) => rs(t)), I.handle("settings:rememberPage", async (e, t) => Qo(t));
}
//#endregion
//#region electron/main/ipc/setupsIpc.ts
function x_(e, t) {
	let n = async (e) => {
		let n = await e;
		return t.switched(n.active), n;
	};
	I.handle("setups:load", async () => e.load()), I.handle("setups:acknowledgeNotice", async (t, n) => e.acknowledgeNotice(n)), I.handle("setups:switch", async (t, r) => n(e.switchTo(r))), I.handle("setups:create", async () => n(e.create())), I.handle("setups:duplicate", async (t, r) => n(e.duplicate(r))), I.handle("setups:rename", async (n, r, i) => {
		let a = await e.rename(r, i);
		return typeof i == "string" && t.renamed(i, a.active), a;
	}), I.handle("setups:delete", async (t, r) => n(e.delete(r))), I.handle("setups:setRestartOnCrash", async (n, r, i) => (r === !1 && t.restartTurnedOff(), e.setRestartOnCrash(r, i))), I.handle("setups:setManagerValues", async (n, r, i) => {
		let a = await e.setManagerValues(r, i);
		return t.managerValuesChanged(), a;
	});
}
et["launcherLine.unblockFailed"].split("{count}")[0];
function S_(e) {
	let t = (e) => e.replace(/[\\/]+/g, "\\").replace(/\\$/, "").toLowerCase(), n = [...new Set(e.filter((e) => !!e && e.trim() !== "").map((e) => /^[A-Za-z]:[\\/]*$/.test(e) ? `${e.slice(0, 2)}\\` : e.replace(/(?<=.)[\\/]+$/, "")))];
	return n.filter((e, r) => !n.some((n, i) => i !== r && (t(e) === t(n) ? i < r : t(e).startsWith(`${t(n)}\\`))));
}
//#endregion
//#region electron/main/services/unblockFiles.ts
var C_ = class extends Error {};
async function w_(e, t = process.platform) {
	let n = {
		removed: 0,
		failed: 0,
		failures: []
	};
	if (t !== "win32") return n;
	let r = W.resolve(e);
	if (W.parse(r).root === r || (await L(r)).isSymbolicLink()) throw new C_();
	let i = (e, t) => {
		n.failed++, n.failures.push({
			path: e,
			code: t.code ?? "UNKNOWN"
		});
	}, a = [r];
	for (let e = a.pop(); e !== void 0; e = a.pop()) {
		let t = e, r = await B(t, { withFileTypes: !0 }).catch((e) => (i(t, e), []));
		for (let e of r) {
			let r = W.join(t, e.name);
			if (e.isDirectory() && a.push(r), e.isFile()) try {
				await Lt(`${r}:Zone.Identifier`), n.removed++;
			} catch (e) {
				let t = e.code;
				t !== "ENOENT" && t !== "ENOTDIR" && i(r, e);
			}
		}
	}
	return n;
}
//#endregion
//#region electron/main/ipc/serverInfoIpc.ts
var T_ = 20;
function E_(e) {
	I.handle("server-info:load", async () => {
		let e = await Bi().catch(() => null);
		if (!e) return {
			eulaAccepted: !1,
			bannerlordVersion: null,
			fromWorkshop: !1,
			coopPin: null
		};
		let [t, n, r] = await Promise.all([
			ko(K(), W.dirname(e)),
			J().then(To, () => null),
			Eo(W.dirname(e))
		]);
		return {
			eulaAccepted: t,
			bannerlordVersion: n,
			fromWorkshop: Ao(e),
			coopPin: r
		};
	}), I.handle("server-info:openServerFolder", async () => {
		let e = await Ot.openPath(W.dirname(await Bi()));
		if (e) throw Error(e);
	}), I.handle("server-info:unblockFiles", async () => {
		let t = await w_(W.dirname(await Bi())).catch((e) => {
			throw e instanceof C_ ? Error(G("errors.unblockRefused")) : e;
		});
		for (let { path: n, code: r } of t.failures.slice(0, T_)) e((e) => e("launcherLine.unblockKept", {
			path: n,
			code: r
		}), !0);
		return t.failed > T_ && e((e) => e("launcherLine.unblockKeptMore", { count: t.failed - T_ }), !0), t;
	}), I.handle("server-info:antivirusFolders", async () => {
		let e = await Bi().catch(() => null);
		return S_([
			e && W.dirname(e),
			e && await J().catch(() => null),
			K(),
			F.isPackaged ? W.dirname(process.execPath) : null
		]);
	}), I.handle("server-info:openWindowsSecurity", async () => Ot.openExternal("windowsdefender://threat"));
}
//#endregion
//#region shared/network.ts
function D_(e) {
	let t = (e ?? "").trim().split(".");
	if (t.length !== 4 || t.some((e) => !/^\d{1,3}$/.test(e) || Number(e) > 255)) return "invalid";
	let [n, r] = t.map(Number);
	return n === 0 ? "unspecified" : n === 127 ? "loopback" : n === 169 && r === 254 ? "linkLocal" : n === 10 || n === 172 && r >= 16 && r <= 31 || n === 192 && r === 168 ? "private" : n === 100 && r >= 64 && r <= 127 ? "carrierShared" : n >= 224 ? "multicast" : "public";
}
function O_(e) {
	return [
		"private",
		"carrierShared",
		"linkLocal",
		"loopback"
	].includes(D_(e));
}
function k_(e) {
	return [
		"private",
		"carrierShared",
		"public"
	].includes(D_(e));
}
var A_ = [
	"hyper-v",
	"vethernet",
	"virtualbox",
	"vmware",
	"wsl",
	"docker",
	"bluetooth",
	"npcap",
	"loopback",
	"kernel debug"
];
function j_(e, t) {
	let n = D_(t);
	if (n === "invalid" || n === "unspecified" || n === "loopback" || n === "linkLocal" || n === "multicast") return null;
	let r = e.toLowerCase();
	if (r.includes("radmin")) return "radmin";
	if (r.includes("hamachi") || r.includes("logmein")) return "hamachi";
	if (r.includes("zerotier")) return "zerotier";
	if (r.includes("tailscale")) return "tailscale";
	if (A_.some((e) => r.includes(e))) return null;
	let i = t.split(".")[0];
	return i === "26" ? "radmin" : i === "25" ? "hamachi" : n === "public" ? "public" : n === "private" ? "lan" : null;
}
function M_(e) {
	let t = [];
	for (let [n, r] of Object.entries(e)) for (let e of r ?? []) {
		if (e.internal || e.family !== "IPv4" && e.family !== 4) continue;
		let r = j_(n, e.address);
		r && !t.some((t) => t.address === e.address) && t.push({
			name: n,
			address: e.address,
			kind: r
		});
	}
	let n = [
		"radmin",
		"hamachi",
		"zerotier",
		"tailscale",
		"lan",
		"public"
	];
	return t.sort((e, t) => n.indexOf(e.kind) - n.indexOf(t.kind));
}
function N_(e, t) {
	let n = e.filter((e) => e.kind === "lan");
	return n.find((e) => e.address === t)?.address ?? n[0]?.address ?? null;
}
var P_ = {
	radmin: "Radmin VPN",
	hamachi: "Hamachi",
	zerotier: "ZeroTier",
	tailscale: "Tailscale"
};
function F_(e) {
	let t = e.routerPort.state === "off" ? "skipped" : e.mappingPresent ? "ok" : "problem", n = e.firewall === "allowed" ? "ok" : "problem", r = e.serverRunning ? e.listening === null ? "skipped" : e.listening ? "ok" : "problem" : "problem", i = [
		{
			item: "router",
			result: t
		},
		{
			item: "firewall",
			result: n
		},
		{
			item: "listening",
			result: r
		}
	];
	return {
		items: i,
		looksOpen: i.every((e) => e.result !== "problem") && r === "ok"
	};
}
function I_(e, t, n, r) {
	return e && (t === null || n - t > r);
}
//#endregion
//#region electron/main/services/upnp.ts
var L_ = "239.255.255.250", R_ = 1900, z_ = [
	"urn:schemas-upnp-org:device:InternetGatewayDevice:1",
	"urn:schemas-upnp-org:device:InternetGatewayDevice:2",
	"urn:schemas-upnp-org:service:WANIPConnection:1",
	"urn:schemas-upnp-org:service:WANIPConnection:2",
	"urn:schemas-upnp-org:service:WANPPPConnection:1"
], B_ = ["urn:schemas-upnp-org:service:WANIPConnection:", "urn:schemas-upnp-org:service:WANPPPConnection:"];
function V_(e) {
	return B_.some((t) => e.toLowerCase().startsWith(t.toLowerCase())) && e.length <= 100;
}
function H_(e) {
	return W_(e) !== null;
}
function U_(e) {
	return [
		"M-SEARCH * HTTP/1.1",
		`HOST: ${L_}:${R_}`,
		"MAN: \"ssdp:discover\"",
		"MX: 2",
		`ST: ${e}`,
		"",
		""
	].join("\r\n");
}
function W_(e, t) {
	try {
		let n = new URL(e, t);
		return n.protocol !== "http:" || n.username || n.password ? null : ["private", "linkLocal"].includes(D_(n.hostname)) ? n : null;
	} catch {
		return null;
	}
}
function G_(e, t) {
	let n = e.replace(/\r\n/g, "\n").split("\n");
	if (!n[0]?.includes("200")) return null;
	for (let e of n.slice(1)) {
		let n = e.indexOf(":");
		if (n <= 0 || e.slice(0, n).trim().toLowerCase() !== "location") continue;
		let r = W_(e.slice(n + 1).trim());
		return r && r.hostname === t ? r.href : null;
	}
	return null;
}
function K_(e) {
	if (e.length > 131072) return null;
	let t = (e) => e === 0 || e === 65279 || e === 9 || e === 10 || e === 13 || e === 32, n = 0, r = e.length;
	for (; n < r && t(e.charCodeAt(n));) n++;
	for (; r > n && t(e.charCodeAt(r - 1));) r--;
	let i = e.slice(n, r).replace(/&(?!(?:[A-Za-z][A-Za-z0-9]*|#\d+|#x[0-9A-Fa-f]+);)/g, "&amp;");
	if (!i) return null;
	try {
		let e = new ma.DOMParser({ onError: ma.onErrorStopParsing }).parseFromString(i, "text/xml");
		return e.documentElement ? e : null;
	} catch {
		return null;
	}
}
function q_(e, t) {
	let n = [], r = [], i = (e) => {
		let t = [];
		for (let n = e.firstChild; n; n = n.nextSibling) n.nodeType === n.ELEMENT_NODE && t.push(n);
		for (let e = t.length - 1; e >= 0; e--) r.push(t[e]);
	};
	for (i(e); r.length > 0;) {
		let e = r.pop();
		(e.localName ?? e.nodeName) === t && n.push(e), i(e);
	}
	return n;
}
function J_(e, t) {
	for (let n = e.firstChild; n; n = n.nextSibling) if (n.nodeType === n.ELEMENT_NODE && (n.localName ?? n.nodeName) === t) return (n.textContent ?? "").trim();
	return "";
}
function Y_(e, t) {
	let n = K_(e), r = W_(t);
	if (!n || !r) return [];
	let i = q_(n, "URLBase")[0]?.textContent?.trim() ?? "", a = i ? W_(i) : null, o = a && a.hostname === r.hostname ? a.href : r.href, s = [];
	for (let e of q_(n, "service")) {
		let t = J_(e, "serviceType"), n = J_(e, "controlURL");
		if (!n || !V_(t)) continue;
		let i = W_(n, o);
		i && i.hostname === r.hostname && !s.some((e) => e.controlUrl === i.href) && s.push({
			controlUrl: i.href,
			serviceType: t
		});
	}
	let c = (e) => (e.serviceType.toUpperCase().includes("WANPPP") ? 100 : 0) - (Number(e.serviceType.slice(-1)) || 0);
	return s.sort((e, t) => c(e) - c(t)).slice(0, 4);
}
function X_(e, t) {
	return `"${e.serviceType}#${t}"`;
}
function Z_(e) {
	return e.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;").replace(/'/g, "&apos;");
}
function Q_(e, t, n = []) {
	let r = n.map(([e, t]) => `<${e}>${Z_(t)}</${e}>`).join("");
	return `<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/" s:encodingStyle="http://schemas.xmlsoap.org/soap/encoding/"><s:Body><u:${t} xmlns:u="${Z_(e)}">${r}</u:${t}></s:Body></s:Envelope>`;
}
function $_(e) {
	return Q_(e, "GetExternalIPAddress");
}
function ev(e, t, n, r, i) {
	return Q_(e, "AddPortMapping", [
		["NewRemoteHost", ""],
		["NewExternalPort", String(t)],
		["NewProtocol", "UDP"],
		["NewInternalPort", String(t)],
		["NewInternalClient", n],
		["NewEnabled", "1"],
		["NewPortMappingDescription", r],
		["NewLeaseDuration", String(i)]
	]);
}
function tv(e, t) {
	return Q_(e, "DeletePortMapping", [
		["NewRemoteHost", ""],
		["NewExternalPort", String(t)],
		["NewProtocol", "UDP"]
	]);
}
function nv(e, t) {
	return Q_(e, "GetSpecificPortMappingEntry", [
		["NewRemoteHost", ""],
		["NewExternalPort", String(t)],
		["NewProtocol", "UDP"]
	]);
}
function rv(e) {
	let t = K_(e);
	if (!t) return null;
	let n = (e) => {
		let n = q_(t, e)[0];
		return n ? (n.textContent ?? "").trim() : null;
	}, r = null;
	if (q_(t, "Fault").length > 0) {
		let e = Number.parseInt(n("errorCode") ?? "", 10);
		r = {
			code: Number.isFinite(e) ? e : 0,
			description: n("errorDescription") ?? n("faultstring") ?? ""
		};
	}
	return {
		fault: r,
		value: n,
		has: (e) => q_(t, e).length > 0
	};
}
function iv(e) {
	if (!e || e.fault) return null;
	let t = e.value("NewInternalClient");
	if (!t) return null;
	let n = (t) => Number.parseInt(e.value(t) ?? "", 10) || 0, r = e.value("NewEnabled");
	return {
		internalClient: t,
		internalPort: n("NewInternalPort"),
		enabled: r === null || r === "1" || r.toLowerCase() === "true",
		description: e.value("NewPortMappingDescription") ?? "",
		leaseSeconds: n("NewLeaseDuration")
	};
}
function av(e) {
	return new URL(e.controlUrl).hostname;
}
//#endregion
//#region electron/main/services/routerPort.ts
var ov = "Bannerlord Coop server", sv = 3600, cv = 3e3, lv = 4e3, uv = 15e3;
function dv(e, t) {
	if (!e || typeof e != "object") return null;
	let n = e;
	if (typeof n.port != "number" || !Number.isInteger(n.port) || n.port < 1 || n.port > 65535 || typeof n.controlUrl != "string" || !H_(n.controlUrl) || typeof n.serviceType != "string" || !V_(n.serviceType) || typeof n.local != "string" || D_(n.local) !== "private") return null;
	let r = typeof n.at == "number" && typeof n.lease == "number", i = r ? n.at : 0, a = r ? n.lease : 0;
	if (a < 0) return null;
	let o = typeof n.tries == "number" && n.tries >= 0 ? n.tries : 0;
	return a > 0 && t - i > a * 1e3 || a === 0 && o >= 3 ? null : {
		port: n.port,
		controlUrl: n.controlUrl,
		serviceType: n.serviceType,
		local: n.local,
		at: i,
		lease: a,
		tries: o
	};
}
function fv(e, t) {
	let n = /* @__PURE__ */ new Map();
	for (let t of e) {
		if (n.has(t.from)) continue;
		if (n.size >= 32) break;
		let e = G_(t.text, t.from);
		e && n.set(t.from, e);
	}
	return (t.length > 0 ? t.filter((e) => n.has(e)) : [...n.keys()]).slice(0, 4).map((e) => n.get(e));
}
function pv(e, t, n) {
	let r, i = new Promise((e) => {
		r = setTimeout(() => e(n), t);
	});
	return Promise.race([e.catch(() => n), i]).finally(() => clearTimeout(r));
}
async function mv(e, t) {
	let [n, r] = await Promise.all([e.search(z_.map(U_), cv, t), e.gateways ? pv(e.gateways(t), lv, []) : Promise.resolve([])]), i = null;
	for (let a of fv(n, r)) {
		if (t.aborted) return null;
		try {
			let t = await e.get(a);
			if (!t || t.status !== 200) continue;
			for (let n of Y_(t.body, a)) {
				let t = await e.postSoap(n.controlUrl, X_(n, "GetExternalIPAddress"), $_(n.serviceType)), r = t ? rv(t.body) : null;
				if (!r || r.fault) continue;
				let a = r.value("NewExternalIPAddress") ?? "";
				if (k_(a)) return {
					service: n,
					external: a
				};
				i ??= {
					service: n,
					external: ""
				};
			}
		} catch {
			continue;
		}
	}
	return i;
}
async function hv(e, t = uv) {
	let n = new AbortController();
	try {
		return await pv(mv(e, n.signal), t, null);
	} finally {
		n.abort();
	}
}
var gv = class {
	router = null;
	localAddress = null;
	port = 0;
	lease = sv;
	at = 0;
	tries = 0;
	restored = !1;
	network;
	budget;
	hasMapping = !1;
	constructor(e, t = uv) {
		this.network = e, this.budget = t;
	}
	record() {
		return this.hasMapping && this.router && this.localAddress ? {
			port: this.port,
			controlUrl: this.router.service.controlUrl,
			serviceType: this.router.service.serviceType,
			local: this.localAddress,
			at: this.at,
			lease: this.lease,
			tries: this.tries
		} : null;
	}
	restore(e, t) {
		this.router = {
			service: {
				controlUrl: e.controlUrl,
				serviceType: e.serviceType
			},
			external: ""
		}, this.localAddress = e.local, this.port = e.port, this.at = e.at, this.lease = e.lease, this.tries = e.tries, this.restored = t, this.hasMapping = !0;
	}
	async open(e) {
		this.port = e, this.lease = sv, this.hasMapping = !1, this.restored = !1;
		let t = (t, n = null, r = null) => ({
			state: t,
			port: e,
			otherPc: n && k_(n) ? n : null,
			routerCode: r,
			permanent: t === "open" && this.lease === 0
		});
		try {
			if (this.router = await hv(this.network, this.budget), !this.router) return t("noRouter");
			let { external: e } = this.router;
			if (this.localAddress = await this.network.localAddressFor(av(this.router.service)), !this.localAddress) return t("failed");
			if (O_(e)) return t("shared");
			let n = await this.readEntry(), r = n.mapping;
			if (r && !this.isOurs(r)) return t("taken", r.internalClient);
			if (!r && !n.missing) return t("failed", null, n.code);
			let i = await this.add();
			return i?.code === 725 && (this.lease = 0, i = await this.add()), i ? i.code === 718 ? t("taken", r?.internalClient ?? null, i.code) : t("refused", null, i.code || null) : (this.hasMapping = !0, this.at = Date.now(), this.tries = 0, t("open"));
		} catch {
			return t("failed");
		}
	}
	async renew() {
		if (!this.hasMapping || !this.router || !this.localAddress) return "failed";
		try {
			let e = await this.readEntry();
			return e.missing ? "gone" : e.mapping && !this.isOurs(e.mapping) ? (this.hasMapping = !1, "taken") : !e.mapping || await this.add() !== null ? "failed" : (this.at = Date.now(), await this.refreshExternal(), "renewed");
		} catch {
			return "failed";
		}
	}
	async present() {
		if (!this.router || !this.localAddress) return !1;
		try {
			let e = (await this.readEntry()).mapping;
			return e !== null && e.enabled && e.internalPort === this.port && this.isOurs(e);
		} catch {
			return !1;
		}
	}
	async close() {
		if (!this.hasMapping || !this.router) return !0;
		let { service: e } = this.router;
		try {
			let t = await this.readEntry();
			if (t.missing || t.mapping && !this.isOurs(t.mapping)) return this.hasMapping = !1, !0;
			if (!t.mapping) return !1;
			if (this.restored) {
				let n = await this.network.localAddressFor(av(e));
				if (!n) return !1;
				if (n.toLowerCase() !== t.mapping.internalClient.toLowerCase() || t.mapping.internalPort !== this.port || t.mapping.description !== "Bannerlord Coop server") return this.hasMapping = !1, !0;
			}
			let n = await this.network.postSoap(e.controlUrl, X_(e, "DeletePortMapping"), tv(e.serviceType, this.port)), r = n ? rv(n.body) : null, i = n !== null && (n.status === 200 && r !== null && !r.fault || r?.fault?.code === 714);
			return i && (this.hasMapping = !1), i;
		} catch {
			return !1;
		}
	}
	countFailedStart() {
		this.tries++;
	}
	async refreshExternal() {
		let { service: e } = this.router, t = await this.network.postSoap(e.controlUrl, X_(e, "GetExternalIPAddress"), $_(e.serviceType)).catch(() => null), n = t ? rv(t.body)?.value("NewExternalIPAddress") ?? "" : "";
		k_(n) && (this.router = {
			service: e,
			external: n
		});
	}
	isOurs(e) {
		return e.internalClient.toLowerCase() === this.localAddress?.toLowerCase();
	}
	async readEntry() {
		let { service: e } = this.router, t = await this.network.postSoap(e.controlUrl, X_(e, "GetSpecificPortMappingEntry"), nv(e.serviceType, this.port)), n = t ? rv(t.body) : null;
		return {
			mapping: iv(n),
			missing: n?.fault?.code === 714,
			code: n?.fault?.code || null
		};
	}
	async add() {
		let { service: e } = this.router, t = await this.network.postSoap(e.controlUrl, X_(e, "AddPortMapping"), ev(e.serviceType, this.port, this.localAddress, ov, this.lease)), n = t ? rv(t.body) : null;
		return n?.fault ? n.fault : t?.status === 200 && n?.has("AddPortMappingResponse") ? null : {
			code: 0,
			description: "No answer"
		};
	}
}, _v = (sv - 600) * 1e3, vv = 3e3, yv = (e) => ({
	state: "idle",
	port: e,
	otherPc: null,
	routerCode: null,
	permanent: !1
}), bv = class {
	status;
	found = null;
	current = null;
	leftovers = [];
	mappedPort = null;
	queue = Promise.resolve();
	renewTimer = null;
	failedPort = null;
	failedAt = 0;
	newMapper;
	onChange;
	renewEvery;
	retryAfter;
	store;
	constructor(e, t, n, r = {}) {
		this.newMapper = e, this.onChange = t, this.renewEvery = r.renewEvery ?? _v, this.retryAfter = r.retryAfter ?? 3e5, this.store = r.store ?? null, this.status = yv(n);
	}
	get mapped() {
		return this.mappedPort !== null;
	}
	start() {
		return this.enqueue(async () => {
			let e = await this.store?.load().catch(() => []) ?? [], t = Date.now();
			for (let n of e.slice(0, 8)) {
				let e = dv(n, t);
				if (!e) continue;
				let r = this.newMapper();
				r.restore(e, !0), this.leftovers.push(r);
			}
			await this.sweep();
			for (let e of this.leftovers) e.countFailedStart();
			e.length > 0 && await this.persist();
		});
	}
	want(e, t = !1) {
		return this.enqueue(async () => {
			if (e === this.mappedPort) {
				e === null && this.status.state !== "idle" && (this.status = yv(this.status.port), this.failedPort = null, this.onChange());
				return;
			}
			if (!(e !== null && e === this.failedPort && !t && Date.now() - this.failedAt < this.retryAfter)) {
				if (this.current && this.mappedPort !== null && (this.stopRenewing(), await this.current.close() || this.leftovers.push(this.current), this.status = yv(this.mappedPort), this.current = null, this.mappedPort = null, await this.persist()), await this.sweep(), e !== null) {
					let t = this.newMapper();
					this.current = t, this.mappedPort = e, this.status = {
						...yv(e),
						state: "opening"
					}, this.onChange(), this.status = await t.open(e), this.noteFound(t), t.hasMapping ? (this.failedPort = null, this.renewTimer = setInterval(() => void this.renew(), this.renewEvery), this.renewTimer.unref(), await this.persist()) : this.openFailed(e);
				} else this.failedPort = null;
				this.onChange();
			}
		});
	}
	present() {
		let e = !1;
		return this.enqueue(async () => {
			e = this.current !== null && this.current.hasMapping && await this.current.present();
		}).then(() => e);
	}
	renew() {
		return this.enqueue(async () => {
			let e = this.mappedPort, t = this.current;
			if (e === null || !t) return;
			let n = t.record(), r = await t.renew();
			if (r === "renewed") {
				this.noteFound(t), await this.persist(), this.onChange();
				return;
			}
			if (r === "taken") this.stopRenewing(), this.status = {
				...yv(e),
				state: "taken"
			}, this.openFailed(e);
			else if (this.status = await t.open(e), this.noteFound(t), !t.hasMapping && (this.stopRenewing(), this.openFailed(e), r === "failed" && n)) {
				let e = this.newMapper();
				e.restore(n, !1), this.leftovers.push(e);
			}
			await this.persist(), this.onChange();
		});
	}
	shutdown(e = vv) {
		this.stopRenewing();
		let t, n = new Promise((n) => {
			t = setTimeout(n, e);
		}), r = this.want(null).then(() => this.enqueue(() => this.sweep()));
		return Promise.race([r, n]).finally(() => clearTimeout(t));
	}
	settled() {
		return this.queue;
	}
	openFailed(e) {
		this.current = null, this.mappedPort = null, this.failedPort = e, this.failedAt = Date.now();
	}
	async sweep() {
		if (this.leftovers.length === 0) return;
		let e = [];
		for (let t of this.leftovers) await t.close() || e.push(t);
		this.leftovers = e, await this.persist();
	}
	async persist() {
		let e = [this.current, ...this.leftovers].map((e) => e?.record() ?? null).filter((e) => e !== null);
		await this.store?.save(e.slice(0, 8)).catch(() => void 0);
	}
	noteFound(e) {
		e.router && e.router.external && (this.found = {
			router: e.router,
			local: e.localAddress
		});
	}
	enqueue(e) {
		return this.queue = this.queue.then(e).catch(() => void 0), this.queue;
	}
	stopRenewing() {
		this.renewTimer && clearInterval(this.renewTimer), this.renewTimer = null;
	}
}, xv = 8e3, Sv = 3e3, Cv = [
	"Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | ForEach-Object {",
	"  $i = Get-NetIPInterface -InterfaceIndex $_.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue",
	"  [pscustomobject]@{ h = $_.NextHop; m = $_.RouteMetric + $(if ($i) { $i.InterfaceMetric } else { 0 }) } } | Sort-Object m | ForEach-Object { $_.h }"
].join("\n");
function wv(e) {
	let t = [];
	for (let n of e.split(/\r?\n/).map((e) => e.trim())) D_(n) === "private" && !t.includes(n) && t.push(n);
	return t;
}
function Tv() {
	let e = [], t = /* @__PURE__ */ new Map();
	return {
		answers: e,
		add: (n) => {
			let r = t.get(n.from) ?? 0;
			r >= 4 || r === 0 && t.size >= 32 || (t.set(n.from, r + 1), e.push(n));
		}
	};
}
async function Ev(e, t, n) {
	let r = M_(Xt()).filter((e) => e.kind === "lan").map((e) => e.address), i = Tv(), a = i.answers, o = (await Promise.all((r.length > 0 ? r : [void 0]).map((e) => new Promise((t) => {
		let n = en.createSocket("udp4");
		n.once("error", () => {
			n.close(), t(null);
		}), n.bind(0, e, () => {
			try {
				e && n.setMulticastInterface(e), n.setMulticastTTL(2);
			} catch {}
			n.removeAllListeners("error"), n.on("error", () => void 0), n.on("message", (e, t) => i.add({
				from: t.address,
				text: e.toString("ascii")
			})), t(n);
		});
	})))).filter((e) => e !== null);
	for (let t of o) for (let n of e) t.send(n, R_, L_, () => void 0);
	await new Promise((e) => {
		let r = setTimeout(e, t);
		n?.addEventListener("abort", () => {
			clearTimeout(r), e();
		}, { once: !0 });
	});
	for (let e of o) e.close();
	return a;
}
function Dv(e, t, n, r = xv) {
	return new Promise((i) => {
		let a = !1, o = (e) => {
			a || (a = !0, clearTimeout(c), i(e));
		}, s = on.request(e, {
			...t,
			insecureHTTPParser: !0
		}, (e) => {
			let t = [], n = 0;
			e.on("data", (e) => {
				if (n += e.length, n > 131072) {
					s.destroy(), o(null);
					return;
				}
				t.push(e);
			}), e.on("end", () => o({
				status: e.statusCode ?? 0,
				body: Buffer.concat(t).toString("utf8")
			})), e.on("error", () => o(null));
		}), c = setTimeout(() => {
			s.destroy(), o(null);
		}, r);
		s.on("error", () => o(null)), s.end(n);
	});
}
function Ov(e, t = Sv, n = () => en.createSocket("udp4")) {
	return new Promise((r) => {
		let i = n(), a = !1, o = (e) => {
			if (!a) {
				a = !0, clearTimeout(s);
				try {
					i.close();
				} catch {}
				r(e);
			}
		}, s = setTimeout(() => o(null), t);
		i.once("error", () => o(null)), i.connect(R_, e, () => o(i.address().address));
	});
}
var kv = {
	search: Ev,
	get: (e) => Dv(e, { method: "GET" }),
	postSoap: (e, t, n) => Dv(e, {
		method: "POST",
		headers: {
			"Content-Type": "text/xml; charset=\"utf-8\"",
			SOAPAction: t,
			Connection: "close",
			"Content-Length": Buffer.byteLength(n)
		}
	}, n),
	localAddressFor: (e) => Ov(e)
}, Av = 6e4, jv = 3e5, Mv = 12e4, Nv = 3e5, Pv = W.join(process.env.SystemRoot ?? "C:\\Windows", "System32");
function Fv(e, t, n) {
	let r = W.join(Pv, "WindowsPowerShell", "v1.0", "powershell.exe");
	return new Promise((i) => {
		Vt(r, [
			"-NoProfile",
			"-NonInteractive",
			"-EncodedCommand",
			nm(e)
		], {
			windowsHide: !0,
			timeout: t,
			maxBuffer: 33554432,
			signal: n
		}, (e, t) => i({
			exitCode: e ? typeof e.code == "number" ? e.code : null : 0,
			stdout: String(t),
			timedOut: e?.killed === !0
		}));
	});
}
async function Iv(e) {
	if (process.platform !== "win32" || !Lp(e) || !Yp(Pv)) return null;
	let t = await Fv(qp(e), 6e4);
	return t.exitCode === 0 ? Kp(t.stdout.trim()) : null;
}
var Lv = null;
async function Rv(e) {
	if (Lv && Date.now() - Lv.at < jv) return Lv.list;
	if (process.platform !== "win32" || !Yp(Pv)) return [];
	let t = await Fv(Cv, 15e3, e);
	if (t.exitCode !== 0) return [];
	let n = wv(t.stdout);
	return Lv = {
		list: n,
		at: Date.now()
	}, n;
}
var zv = {
	...kv,
	gateways: Rv
};
async function Bv() {
	let e = await Bi().catch(() => null);
	if (!e) return null;
	let t = W.dirname(e);
	for (let e of [W.join(t, "engine", "dotnet", "dotnet.exe"), W.join(t, "dotnet", "dotnet.exe")]) if (await U(e).then((e) => e.isFile(), () => !1)) return e;
	return null;
}
async function Vv() {
	let e = await Bv();
	return e ? [e] : [
		process.env.ProgramW6432,
		process.env.ProgramFiles,
		"C:\\Program Files"
	].filter((e) => !!e).map((e) => W.join(e, "dotnet", "dotnet.exe"));
}
var Hv = () => W.join(F.getPath("userData"), "router-mappings.json"), Uv = {
	load: async () => {
		try {
			let e = JSON.parse(await z(Hv(), "utf8"));
			return Array.isArray(e) ? e : [];
		} catch {
			return [];
		}
	},
	save: async (e) => {
		await R(F.getPath("userData"), { recursive: !0 }), await ar(Hv(), JSON.stringify(e));
	}
}, Wv = new class {
	keeper = new bv(() => new gv(zv), () => void this.broadcastNow(), Mn.port, { store: Uv });
	openRouterPort = !0;
	serverState = null;
	router = null;
	routerLookup = null;
	firewall = "unknown";
	firewallPort = null;
	firewallRead = null;
	allowing = null;
	promptMayBeOpenUntil = 0;
	listeners = /* @__PURE__ */ new Set();
	chosenAddress = null;
	onStatus(e) {
		this.listeners.add(e);
	}
	async start() {
		this.openRouterPort = await Zo().then(({ settings: e }) => e.openRouterPort, () => !0), this.keeper.start(), this.apply();
	}
	serverChanged(e) {
		this.serverState = e, this.apply();
	}
	settingsChanged(e) {
		e !== this.openRouterPort && (this.openRouterPort = e, this.apply());
	}
	async setOpenRouterPort(e) {
		return await ts({ openRouterPort: e }), this.settingsChanged(e), await this.keeper.settled(), this.status();
	}
	async refreshAddresses() {
		this.broadcast(this.snapshot(await this.port()));
	}
	shutdown() {
		return this.keeper.shutdown();
	}
	async status() {
		let e = await this.port();
		return I_(this.openRouterPort, this.router?.at ?? null, Date.now(), Av) && this.lookupRouter(), this.firewallPort !== e && this.refreshFirewall(e), this.snapshot(e);
	}
	allowFirewall() {
		return Date.now() < this.promptMayBeOpenUntil ? this.port().then((e) => ({
			outcome: "waiting",
			status: this.snapshot(e)
		})) : (this.allowing ??= this.addFirewallRule().finally(() => {
			this.allowing = null;
		}), this.allowing);
	}
	async check() {
		this.promptMayBeOpenUntil = 0, this.apply(!0), await this.keeper.settled();
		let e = await this.port(), t = await this.keeper.present();
		!t && this.keeper.mapped && (await this.keeper.renew(), t = await this.keeper.present());
		let n = await this.refreshFirewall(e, !0), r = this.serverState?.running === !0, i = F_({
			serverRunning: r,
			listening: n && r ? n.udpEndpoints > 0 : null,
			routerPort: this.routerStatus(e),
			mappingPresent: t,
			firewall: this.firewall
		}), a = this.snapshot(e);
		return this.broadcast(a), {
			...i,
			status: a
		};
	}
	async addFirewallRule() {
		let e = await this.port();
		if (process.platform !== "win32" || !Lp(e) || !Yp(Pv)) return {
			outcome: "failed",
			status: await this.status()
		};
		let t = await Iv(e), n = await Fv(em(e, await Bv(), Pv, t ? Zp(t.rules) : []), Mv), r = tm(n.exitCode, n.timedOut);
		return r === "waiting" && (this.promptMayBeOpenUntil = Date.now() + Nv), await this.refreshFirewall(e, !0), {
			outcome: r,
			status: this.snapshot(e)
		};
	}
	async port() {
		if (this.chosenAddress = (await Ep().catch(() => null))?.serverAddress || null, this.serverState?.running) return this.serverState.joinPort;
		let e = await yr().catch(() => null);
		return e?.exists ? e.config.port : Mn.port;
	}
	routerStatus(e) {
		return this.openRouterPort ? {
			...this.keeper.status,
			port: this.keeper.status.state === "idle" ? e : this.keeper.status.port
		} : {
			state: "off",
			port: e,
			otherPc: null,
			routerCode: null,
			permanent: !1
		};
	}
	snapshot(e) {
		let t = M_(Xt()), n = this.openRouterPort ? this.router : null, r = n?.found ?? null, i = (r && k_(r.external) ? r.external : null) ?? t.find((e) => e.kind === "public")?.address ?? null;
		return {
			addresses: {
				port: e,
				chosen: this.chosenAddress,
				internet: i,
				internetShared: i !== null && O_(i),
				lan: N_(t, n?.local ?? null),
				virtualLans: t.flatMap((e) => e.kind === "lan" || e.kind === "public" ? [] : [{
					app: P_[e.kind],
					address: e.address
				}]),
				looking: this.openRouterPort && this.router === null
			},
			routerPort: this.routerStatus(e),
			firewall: this.firewall,
			openRouterPort: this.openRouterPort
		};
	}
	broadcast(e) {
		for (let t of this.listeners) t(e);
	}
	async broadcastNow() {
		let e = this.keeper.found;
		e && (!this.router || this.router.found !== e.router) && (this.router = {
			found: e.router,
			local: e.local,
			at: Date.now()
		}), this.broadcast(this.snapshot(await this.port()));
	}
	lookupRouter() {
		return this.routerLookup ??= (async () => {
			let e = await hv(zv).catch(() => null), t = e ? await kv.localAddressFor(av(e.service)) : null;
			this.router = {
				found: e,
				local: t,
				at: Date.now()
			}, this.routerLookup = null, this.broadcast(this.snapshot(await this.port()));
		})(), this.routerLookup;
	}
	refreshFirewall(e, t = !1) {
		if (this.firewallRead && this.firewallPort === e && !t) return this.firewallRead.then(() => null);
		this.firewallPort = e;
		let n = null, r = (this.firewallRead ?? Promise.resolve()).catch(() => void 0).then(async () => {
			n = await Iv(e);
			let t = Hp(n, e, await Vv(), process.env);
			this.firewallRead === r && (this.firewall = t), this.broadcast(this.snapshot(await this.port()));
		}).catch(() => void 0).finally(() => {
			this.firewallRead === r && (this.firewallRead = null);
		});
		return this.firewallRead = r, r.then(() => n);
	}
	apply(e = !1) {
		let t = this.serverState;
		t && !t.running && t.restarting || this.keeper.want(this.openRouterPort && t?.running ? t.joinPort : null, e);
	}
}();
//#endregion
//#region electron/main/ipc/networkIpc.ts
function Gv() {
	I.handle("network:status", async () => Wv.status()), I.handle("network:setOpenRouterPort", async (e, t) => Wv.setOpenRouterPort(t === !0)), I.handle("network:allowFirewall", async () => Wv.allowFirewall()), I.handle("network:check", async () => Wv.check()), Wv.onStatus((e) => {
		for (let t of xt.getAllWindows()) t.webContents.send("network:status", e);
	}), X.on("state", (e) => Wv.serverChanged(e)), Wv.serverChanged(X.snapshot().state), Wv.start();
}
//#endregion
//#region electron/main/ipc/reportsIpc.ts
function Kv() {
	I.handle("log-report:prepare", async (e, t) => ms(t)), I.handle("log-report:send", async (e, t, n) => hs(t, n)), I.handle("compat:load", async () => fc()), fc();
}
//#endregion
//#region electron/main/services/rescueSave.ts
async function qv(e) {
	try {
		return (await U(e)).isFile() ? "file" : "missing";
	} catch (e) {
		return e.code === "ENOENT" ? "missing" : { error: Jv(e) };
	}
}
function Jv(e) {
	return e instanceof Error ? e.message : String(e);
}
var Yv = /^\[DedicatedServer\] SERVING\b/, Xv = ".autosave-transaction", Zv = class extends Bt {
	current = { status: "idle" };
	fixes = [];
	mode = null;
	served = !1;
	reported = null;
	saving = !1;
	timer = null;
	overall = null;
	release = [];
	server;
	starting = !1;
	constructor(e) {
		super(), this.server = e;
	}
	state() {
		return this.current;
	}
	publish(e) {
		return this.current = e, this.emit("state", e), e;
	}
	refuse(e, t = "") {
		return this.publish({
			status: "refused",
			reason: e,
			detail: t,
			at: this.at()
		});
	}
	at() {
		return this.server.now().toISOString();
	}
	stopWatching() {
		for (let e of this.release.splice(0)) e();
		for (let e of [this.timer, this.overall]) e !== null && this.server.clearTimer(e);
		this.timer = null, this.overall = null;
	}
	wait(e, t) {
		this.timer !== null && this.server.clearTimer(this.timer), this.timer = this.server.setTimer(() => {
			this.timer = null, t();
		}, e);
	}
	async run(e, t) {
		if (this.starting || this.current.status === "running") return this.current;
		this.starting = !0;
		try {
			return await this.server.exclusive(() => this.begin(e, t));
		} catch (e) {
			return this.stopWatching(), this.refuse("startFailed", Jv(e));
		} finally {
			this.starting = !1;
		}
	}
	async begin(e, t) {
		if (this.server.running()) return this.refuse("running");
		if (e !== void 0) {
			let t;
			try {
				t = await this.server.activeSetup();
			} catch (e) {
				return this.server.log(`Run Rescue save could not read the saved setups: ${Jv(e)}`), this.refuse("setupChanged", Jv(e));
			}
			if (t !== null && t !== e) return this.refuse("setupChanged");
		}
		if (t !== void 0) {
			let e;
			try {
				e = await this.server.startCheck();
			} catch (e) {
				return this.server.log(`Run Rescue save could not check the save and mods: ${Jv(e)}`), this.refuse("checkChanged", Jv(e));
			}
			if (e.blocked !== void 0 || e.key !== t) return this.refuse("checkChanged", e.blocked ?? "");
		}
		let n;
		try {
			n = (await this.server.saveName()).trim();
		} catch (e) {
			return this.refuse("configUnreadable", Jv(e));
		}
		let r = this.server.savesDirectory();
		if (!n || W.basename(n) !== n) return this.refuse("noSave", n);
		let i = await qv(W.join(r, `${n}.sav`));
		if (i === "missing") return this.refuse("noSave", n);
		if (i !== "file") return this.refuse("unreadable", i.error);
		let a;
		try {
			a = await this.server.modulesDirectory();
		} catch (e) {
			return this.refuse("noServer", Jv(e));
		}
		if (await Zl(a, "DedicatedServer.CoopSaveRescue") === null) return this.refuse("noModule", W.join(a, Gd));
		let o = W.join(r, qd), s = !1, c;
		try {
			await R(o, { recursive: !0 });
			let e = uf(n, this.server.now()), t = W.join(o, e);
			for (let n = 2;; n++) {
				let r = [await qv(`${t}.sav`), await qv(`${t}.json`)], i = r.find((e) => typeof e == "object");
				if (i) throw Error(i.error);
				if (r.every((e) => e === "missing")) break;
				t = W.join(o, `${e}-${n}`);
			}
			await this.server.copySave(W.join(r, n), t);
			let i = W.join(r, `${n}${Xv}`), a = await z(W.join(i, "state"), "utf8").catch(() => null);
			a !== null && a.trim().toLowerCase().startsWith("saving") && (await this.server.copySave(W.join(i, "primary"), `${t}.before-cut-save`), s = !0), c = `${t}.sav`;
		} catch (e) {
			return this.refuse("backupFailed", Jv(e));
		}
		this.fixes = [], this.mode = null, this.served = !1, this.reported = null, this.saving = !1, this.stopWatching();
		let l = {
			save: n,
			backup: c,
			interrupted: s
		};
		this.release.push(this.server.onLine((e) => this.line(e)), this.server.onExit((e, t) => this.exit(e, t))), this.publish({
			status: "running",
			...l,
			startedAt: this.at()
		}), this.overall = this.server.setTimer(() => {
			this.overall = null, this.saving || this.finishWith({
				status: "slow",
				...l,
				at: this.at()
			});
		}, Xd);
		try {
			this.server.beforeLaunch(), await this.server.launch({ [Kd]: "full" });
		} catch (e) {
			return this.stopWatching(), this.refuse("startFailed", Jv(e));
		}
		return this.state().status === "running" ? this.server.running() ? this.current : (this.stopWatching(), this.refuse("startFailed")) : this.current;
	}
	activeRun() {
		let e = this.current;
		return e.status === "running" ? {
			save: e.save,
			backup: e.backup,
			interrupted: e.interrupted
		} : null;
	}
	stopServer() {
		try {
			return this.server.stop(), !0;
		} catch (e) {
			return this.server.log(`Run Rescue save could not stop the server: ${Jv(e)}`), !1;
		}
	}
	endAndStop(e) {
		this.stopWatching();
		let t = this.stopServer();
		this.publish(e(!t));
	}
	endWithoutSave(e) {
		this.stopWatching();
		try {
			this.server.forceStop();
		} catch (e) {
			this.server.log(`Run Rescue save could not stop the server: ${Jv(e)}`);
		}
		this.publish(e);
	}
	finishWith(e) {
		this.stopWatching(), this.publish(e);
	}
	line(e) {
		let t = this.activeRun();
		if (!t) return;
		let n = e.trimStart();
		if (this.saving) {
			let e = S(n);
			if (e?.reason !== "operator save") return;
			this.finishSave(e.saved ? "saved" : /\bFAILED \(/.test(n) ? "failed" : "skipped");
			return;
		}
		let r = nf(n);
		if (r !== null) {
			this.mode = r, r !== "full" && this.endAndStop((e) => ({
				status: "notFull",
				...t,
				mode: r,
				stopFailed: e,
				at: this.at()
			}));
			return;
		}
		if (Yv.test(n)) {
			this.served = !0, wn(this.server.runningSave().trim(), t.save) ? this.mode === "full" ? this.reported === null ? this.wait(Jd, () => this.endAndStop((e) => ({
				status: "noReport",
				...t,
				stopFailed: e,
				at: this.at()
			}))) : this.report() : this.endAndStop((e) => ({
				status: "notFull",
				...t,
				mode: this.mode,
				stopFailed: e,
				at: this.at()
			})) : this.endWithoutSave({
				status: "refused",
				reason: "otherSave",
				detail: t.save,
				at: this.at()
			});
			return;
		}
		if (this.mode !== "full") return;
		let i = ef(n);
		if (i) {
			this.fixes.push(i);
			return;
		}
		tf(n) && (this.reported = lf(n), this.served && this.report());
	}
	report() {
		let e = this.activeRun();
		if (e) {
			if (Math.max(this.reported ?? 0, this.fixes.length) === 0) {
				this.endAndStop((t) => ({
					status: "done",
					...e,
					fixes: [],
					count: 0,
					saved: null,
					stopFailed: t,
					at: this.at()
				}));
				return;
			}
			try {
				this.server.save();
			} catch {
				this.finishSave("failed");
				return;
			}
			this.saving = !0, this.wait(Yd, () => this.finishSave("unknown"));
		}
	}
	finishSave(e) {
		let t = this.activeRun();
		if (!t) return;
		this.saving = !1;
		let n = Math.max(this.reported ?? 0, this.fixes.length), r = (r) => ({
			status: "done",
			...t,
			fixes: [...this.fixes],
			count: n,
			saved: e,
			stopFailed: r,
			at: this.at()
		});
		e === "unknown" ? this.finishWith(r(!1)) : this.endAndStop(r);
	}
	exit(e, t) {
		let n = this.activeRun();
		n && this.finishWith({
			status: "stopped",
			...n,
			fixes: [...this.fixes],
			count: Math.max(this.reported ?? 0, this.fixes.length),
			exitCode: e,
			byHost: t,
			at: this.at()
		});
	}
};
//#endregion
//#region shared/startCheck.ts
function Qv(e, t, n, r) {
	if (!t.exists || n.length === 0) return null;
	let i = (r?.setups ?? []).filter((e) => e.name !== r?.active), a = (n, r) => {
		let i = ft(e.modules, n.modules, t.warSails);
		return i.missing.length === 0 && (!r || i.added.length === 0);
	}, o = (t) => e.saveName !== "" && t.saveName.toLowerCase() === e.saveName.toLowerCase(), s = i.find((e) => o(e) && a(e, !1)) ?? i.find((e) => e.saveName.trim() === "" && a(e, !0)) ?? i.find((e) => a(e, !0));
	if (s) return {
		kind: "useSetup",
		setup: s.name,
		save: e.saveName,
		setupSave: s.saveName
	};
	if (r?.setups.find((e) => e.name === r.active)?.locked) return null;
	let c = n.map((e) => Ce(t.installed, e));
	return c.every((e) => e !== void 0 && !e.installError) ? {
		kind: "turnOn",
		mods: c.map((e) => e.id)
	} : { kind: "openMods" };
}
var $v = 5;
function ey(e, t, n = N, r = null, i = !1) {
	let a = t.exists ? t.enabled : [], o = t.exists ? t.installed : [], s = t.exists && t.warSails, c = (e) => a.flatMap((t) => {
		let n = Ce(o, t);
		return n?.installError ? [e("startCheck.cannotLoad", {
			name: n.name,
			error: ce(n.installError, e)
		})] : [];
	}), l = (e) => t.exists && !t.discoveryError ? [...c(e), ...T(a, o, s, e).map((e) => e.message)] : [], u = c(n), d = l(n), f = JSON.stringify([
		e.saveName.toLowerCase(),
		e.modules,
		a.map((e) => e.toLowerCase()),
		s,
		l(N),
		e.noFile === !0
	]), p = d.length > $v ? [...d.slice(0, $v), n("startCheck.more", { count: d.length - $v })] : d, m = (...e) => e.filter((e) => e !== !1).join(" ");
	if (a.some(Ve)) return {
		key: f,
		confirmation: null,
		blocked: n("startCheck.warSailsListed")
	};
	let h = t.exists ? _(e.modules, s) : null;
	if (h) return {
		key: f,
		confirmation: null,
		blocked: n(h, { save: e.saveName })
	};
	if (!i && e.noFile === !0 && e.saveName.trim() !== "") return {
		key: f,
		confirmation: {
			title: n("startCheck.noSaveTitle"),
			description: m(n("startCheck.noSave", { save: e.saveName }), ...p),
			confirmLabel: n("startCheck.noSaveButton"),
			destructive: !1
		}
	};
	let { missing: g, added: v } = ft(e.modules, a, s);
	if (g.length > 0) {
		let i = Qv(e, t, g, r), a = g.filter((e) => !Ce(o, e));
		return {
			key: f,
			...i ? { fix: i } : {},
			confirmation: {
				title: n("startCheck.missingTitle"),
				description: m(n(g.length === 1 ? "startCheck.missingOne" : "startCheck.missingMany", {
					save: e.saveName,
					mods: ze(g, o)
				}), v.length > 0 && n("startCheck.alsoAdds", { mods: ze(v, o) }), a.length > 0 && n("startCheck.notOnServer", { mods: a.join(", ") }), i?.kind === "useSetup" && n("startCheck.setupHasThem", { setup: i.setup }), ...p, n("startCheck.startAnyway")),
				confirmLabel: n("startCheck.startAnywayButton"),
				destructive: !0
			}
		};
	}
	return d.length > 0 ? {
		key: f,
		confirmation: {
			title: u.length === d.length ? n("startCheck.brokenTitle") : n("startCheck.needsTitle"),
			description: m(...p, n("startCheck.failLater"), v.length > 0 && n("startCheck.alsoAddsToSave", {
				mods: ze(v, o),
				save: e.saveName
			}), n("startCheck.startAnyway")),
			confirmLabel: n("startCheck.startAnywayButton"),
			destructive: !0
		}
	} : v.length > 0 ? {
		key: f,
		confirmation: {
			title: n("startCheck.addingTitle"),
			description: n(v.length === 1 ? "startCheck.addingOne" : "startCheck.addingMany", {
				mods: ze(v, o),
				save: e.saveName
			}),
			confirmLabel: n("common.start"),
			destructive: !1
		}
	} : {
		key: f,
		confirmation: null
	};
}
//#endregion
//#region electron/main/ipc/rescueIpc.ts
var ty = new Zv({
	running: () => {
		let e = X.snapshot().state;
		return e.running || e.externalServer || e.restarting || e.crashRestart?.kind === "waiting" || !!e.modTest;
	},
	exclusive: (e) => X.exclusive(e),
	activeSetup: Tp,
	startCheck: async () => ey(await rp(), await Uu()),
	saveName: async () => {
		let e = await yr();
		if (!e.exists) return "";
		let t = cf(await z(e.configPath, "utf8"));
		if (t.length > 0) throw Error(t.join(", "));
		return e.config.saveName;
	},
	savesDirectory: Uf,
	modulesDirectory: J,
	copySave: Of,
	launch: (e) => X.launchRescue(e),
	runningSave: () => X.snapshot().state.saveName,
	save: () => X.save(),
	stop: () => X.stop(!0),
	forceStop: () => X.forceStopForRescue(),
	beforeLaunch: () => X.resetCrashRestartsForRescue(),
	onLine: (e) => {
		let t = (t) => e(t.text);
		return X.on("line", t), () => {
			X.off("line", t);
		};
	},
	onExit: (e) => (X.on("exit", e), () => {
		X.off("exit", e);
	}),
	log: (e) => X.addLauncherLine(() => e, !0),
	now: () => /* @__PURE__ */ new Date(),
	setTimer: (e, t) => setTimeout(e, t),
	clearTimer: (e) => clearTimeout(e)
});
function ny() {
	I.handle("rescue:run", async (e, t, n) => ty.run(typeof t == "string" ? t : void 0, typeof n == "string" ? n : void 0)), I.handle("rescue:state", async () => ty.state()), I.handle("rescue:openBackups", async () => {
		let e = W.join(Uf(), qd);
		await R(e, { recursive: !0 });
		let t = await Ot.openPath(e);
		if (t) throw Error(t);
	}), ty.on("state", (e) => {
		for (let t of xt.getAllWindows()) t.webContents.send("rescue:state", e);
	});
}
//#endregion
//#region electron/main/services/serverRawAssets.ts
var ry = "Assets.off", iy = [
	"native",
	"sandbox",
	"sandboxcore",
	"storymode",
	"custombattle",
	"multiplayer",
	"dedicatedserver.windows",
	"navaldlc",
	"birthanddeath",
	"fastmode"
];
function ay(e) {
	return iy.includes(e.toLowerCase());
}
async function oy(e) {
	return L(e).then((e) => e.isSymbolicLink(), () => !0);
}
async function sy(e) {
	return L(e).then((e) => e.isDirectory(), () => !1);
}
async function cy(e) {
	let t = await ha(W.join(e, "SubModule.xml")).catch(() => null);
	return t ? /<Id\s+value\s*=\s*"([^"]+)"/i.exec(t)?.[1]?.trim() ?? null : null;
}
async function ly(e, t) {
	if (!t.trim() || ay(t) || !await sy(e) || await oy(e) || await oy(W.dirname(W.resolve(e)))) return null;
	let n = t.trim().toLowerCase();
	for (let t of await B(e, { withFileTypes: !0 }).catch(() => [])) {
		if (!t.isDirectory() || ay(t.name)) continue;
		let r = W.join(e, t.name);
		if (await oy(r)) continue;
		if (t.name.toLowerCase() === n) return r;
		let i = await cy(r);
		if (i && i.toLowerCase() === n && !ay(i)) return r;
	}
	return null;
}
async function uy(e, t) {
	let n = await ly(e, t);
	if (!n) return !1;
	let r = W.join(n, "Assets"), i = W.join(n, ry);
	return await sy(r) ? !await oy(r) && (await dy(t, async () => {
		await sy(i) && !await oy(i) && await H(i, {
			recursive: !0,
			force: !0
		}), await V(r, i);
	}), !0) : sy(i);
}
async function dy(e, t) {
	try {
		await t();
	} catch (t) {
		let n = t.code;
		throw n !== "EPERM" && n !== "EBUSY" && n !== "EACCES" ? t : (console.warn(`[Crashes] ${e}'s Assets folder could not be renamed: ${t instanceof Error ? t.message : String(t)}`), Error(G("crash.fix.assetsLocked", { mod: e }), { cause: t }));
	}
}
async function fy(e, t) {
	let n = await ly(e, t);
	if (!n) return !1;
	let r = W.join(n, "Assets"), i = W.join(n, ry);
	return await sy(r) ? !0 : !await sy(i) || await oy(i) ? !1 : (await dy(t, () => V(i, r)), !0);
}
async function py(e) {
	if (!await sy(e) || await oy(e)) return [];
	let t = [];
	for (let n of await B(e, { withFileTypes: !0 }).catch(() => [])) {
		if (!n.isDirectory() || ay(n.name)) continue;
		let r = W.join(e, n.name);
		!await oy(r) && await sy(W.join(r, "Assets.off")) && t.push(n.name);
	}
	return t;
}
//#endregion
//#region electron/main/ipc/crashesIpc.ts
var my = [
	"down",
	"startedAgain",
	"fixed",
	"lastGood"
];
function hy() {
	let e = X.snapshot().state;
	if (e.running || e.restarting || e.externalServer || e.modTest) throw Error(G("crash.assetsRunning"));
}
function gy(e) {
	if (typeof e != "string" || !e.trim() || /[\\/]/.test(e) || e.trim() === "." || e.trim() === "..") throw Error(G("errors.requestInvalid", { request: "crash-assets" }));
	return e.trim();
}
function _y() {
	I.handle("crashes:load", async () => jh.snapshot()), I.handle("crashes:setOutcome", async (e, t, n) => {
		if (typeof t != "string" || !my.includes(n)) throw Error(G("errors.requestInvalid", { request: "crash-outcome" }));
		return jh.setOutcome(t, n);
	}), I.handle("crashes:dismiss", async (e, t) => {
		if (typeof t != "string") throw Error(G("errors.requestInvalid", { request: "crash-dismiss" }));
		return jh.dismiss(t);
	}), I.handle("crashes:hideAssets", async (e, t) => $g(() => Y(async () => (hy(), uy(await J(), gy(t)))))), I.handle("crashes:showAssets", async (e, t) => $g(() => Y(async () => (hy(), fy(await J(), gy(t)))))), I.handle("crashes:hiddenAssets", async () => py(await J().catch(() => ""))), jh.on("change", (e) => {
		for (let t of xt.getAllWindows()) t.webContents.send("crashes:change", e);
	});
}
//#endregion
//#region electron/main/services/playersActions.ts
function vy(e, t) {
	let n = e.players().current.filter((e) => c(e.controllerId) === t);
	if (n.length === 0) return null;
	let r = !0;
	for (let t of n) try {
		e.kick(t);
	} catch (e) {
		r = !1, console.warn(`[Players] a kick could not be sent: ${e instanceof Error ? e.message : String(e)}`);
	}
	return r;
}
var yy = (e, t) => e === null ? t : e ? "kicked" : "failed";
async function by(e, t, n) {
	let r = await e.banFile(), i = await Li(r, (e) => v(e, t, n));
	if (!i.bans.some((e) => e.steamId === t)) throw Error(G("players.bansWriteFailed", { file: W.basename(r) }));
	return i;
}
async function xy(e, t) {
	let r = O(t);
	if (r === null) throw Error(G("errors.requestInvalid", { request: "players:ban" }));
	let { current: i, seen: a } = e.players(), o = n(a, i, r);
	if ("error" in o) throw Error(G(o.error === "notSteam" ? "players.noSteamId" : o.error === "gone" ? "players.gone" : "players.idUnknown"));
	return {
		bans: await by(e, o.steamId, o.name),
		name: o.name,
		kick: yy(vy(e, o.steamId), "left")
	};
}
async function Sy(e, t) {
	let n = c(t);
	if (n === null) throw Error(G("players.addInvalid"));
	let { name: r } = Be(e.players().current, n), i = !1, a = await e.banFile(), o = await Li(a, (e) => (i = E(e).some((e) => e.steamId === n), i ? e : v(e, n, r)));
	if (!o.bans.some((e) => e.steamId === n)) throw Error(G("players.bansWriteFailed", { file: W.basename(a) }));
	return {
		bans: o,
		name: r,
		kick: yy(vy(e, n), "offline"),
		already: i
	};
}
async function Cy(e, t) {
	let n = c(t);
	if (n === null) throw Error(G("players.addInvalid"));
	let r = await e.banFile(), i = await (e.changeBans ?? Li)(r, (e) => e === null ? {} : w(e, n));
	if (i.bans.some((e) => e.steamId === n)) throw Error(G("players.unbanFailed", { file: W.basename(r) }));
	return i;
}
function wy(e, t) {
	let n = O(t);
	if (n === null) throw Error(G("errors.requestInvalid", { request: "players:kick" }));
	let r = o(e.players().current, n);
	if (!r) throw Error(G("players.goneKick"));
	e.kick(r);
}
//#endregion
//#region electron/main/ipc/playersIpc.ts
async function Ty() {
	let e = X.banFile();
	if (e) return e;
	let t = await Bi().then((e) => Di(W.dirname(e)), () => null);
	return Oi(process.env.COOP_STEAM_BAN_FILE, await fr(), t);
}
var Ey = {
	players: () => X.players(),
	banFile: Ty,
	kick: (e) => X.kickPeer(e)
};
function Dy() {
	I.handle("players:loadBans", async () => ki(await Ty())), I.handle("players:ban", (e, t) => xy(Ey, t)), I.handle("players:addBan", (e, t) => Sy(Ey, t)), I.handle("players:removeBan", (e, t) => Cy(Ey, t)), I.handle("players:kick", async (e, t) => wy(Ey, t)), I.handle("players:refresh", async () => {
		X.resyncPlayers();
	});
}
//#endregion
//#region shared/liveMap.ts
var Oy = (e) => e.split(/\r?\n/).map((e) => e.trim()), ky = (e) => {
	if (e === void 0 || e.trim() === "") return null;
	let t = Number(e);
	return Number.isFinite(t) ? t : null;
}, Ay = (e) => Math.max(0, Math.round(ky(e) ?? 0)), jy = (e) => /^[0-9A-Fa-f]{1,8}$/.test(e ?? "") ? Number.parseInt(e, 16) >>> 0 : 0;
function My(e) {
	let t = Oy(e);
	if (!t.includes("COODSZ_END")) return null;
	let n = {
		kingdoms: [],
		settlements: [],
		parties: []
	};
	for (let e of t) {
		let t = e.split("|");
		if (t[0] === "MAPKINGDOM" && t.length >= 5 && t[1]) n.kingdoms.push({
			id: t[1],
			name: t[2],
			color: jy(t[3]),
			color2: jy(t[4])
		});
		else if (t[0] === "MAPSETTLEMENT" && t.length >= 12 && t[1] && (t[3] === "town" || t[3] === "castle" || t[3] === "village")) {
			let e = ky(t[4]), r = ky(t[5]);
			if (e === null || r === null) continue;
			n.settlements.push({
				id: t[1],
				name: t[2],
				kind: t[3],
				x: e,
				y: r,
				ownerClanId: t[6],
				ownerClan: t[7],
				kingdomId: t[8],
				color: jy(t[9]),
				boundId: t[10],
				underSiege: t[11] === "1"
			});
		} else if (t[0] === "MAPPARTY" && t.length >= 19 && t[2]) {
			let e = ky(t[8]), r = ky(t[9]);
			if (e === null || r === null) continue;
			n.parties.push({
				partyId: t[1],
				heroId: t[2],
				name: t[3],
				clanId: t[4],
				clan: t[5],
				kingdomId: t[6],
				player: t[7] === "player",
				x: e,
				y: r,
				troops: Ay(t[10]),
				wounded: Ay(t[11]),
				settlementId: t[12],
				armyLeaderId: t[13],
				armyTroops: Ay(t[14]),
				inBattle: t[15] === "1",
				besieging: t[16] === "1",
				targetId: t[17],
				color: jy(t[18])
			});
		}
	}
	return n;
}
function Ny(e, t) {
	return {
		kingdoms: t.kingdoms.length > 0 ? t.kingdoms : e.kingdoms,
		settlements: t.settlements.length > 0 ? t.settlements : e.settlements,
		parties: t.parties
	};
}
var Py = (e) => e.settlements.length > 0;
function Fy(e, t) {
	if (!e || !t) return !1;
	let n = (e) => e.startsWith("Hero_") ? e.slice(5) : e;
	return n(e) === n(t);
}
//#endregion
//#region shared/playerCheats.ts
var Iy = 1e8, Ly = 1e3, Ry = 1e4, zy = (e, t, n, r, i) => ({
	key: "amount",
	kind: "number",
	label: e,
	value: t,
	min: n,
	max: r,
	presets: i
}), By = (e, t, n) => ({
	key: e,
	kind: t,
	label: n,
	value: 0,
	min: 0,
	max: 0,
	presets: []
});
function Z(e) {
	let t = e.id.replace(/\./g, "_");
	return {
		title: `cheat.title.${t}`,
		help: `cheat.help.${t}`,
		inputs: [],
		notAPlayer: !1,
		module: !1,
		confirm: !1,
		number: null,
		window: null,
		...e
	};
}
var Vy = [
	1e3,
	1e4,
	5e4,
	1e5
], Hy = [
	10,
	25,
	50,
	100
], Uy = [
	Z({
		id: "gold.give",
		category: "gold",
		command: "coop.debug.hero.set_gold",
		number: "gold",
		inputs: [zy("cheat.field.goldGive", 1e4, 1, Iy, Vy)]
	}),
	Z({
		id: "gold.take",
		category: "gold",
		command: "coop.debug.hero.set_gold",
		number: "gold",
		inputs: [zy("cheat.field.goldTake", 1e3, 1, Iy, Vy)]
	}),
	Z({
		id: "gold.set",
		category: "gold",
		command: "coop.debug.hero.set_gold",
		number: "gold",
		inputs: [zy("cheat.field.gold", 1e4, 0, Iy, [
			0,
			1e4,
			1e5,
			1e6
		])]
	}),
	Z({
		id: "clan.influence",
		category: "clan",
		command: "coop.debug.clan.add_influence",
		number: "influence",
		inputs: [zy("cheat.field.influence", 100, -1e4, 1e4, [
			50,
			100,
			500,
			1e3
		])]
	}),
	Z({
		id: "clan.renown",
		category: "clan",
		command: "coop.debug.clan.add_renown",
		number: "renown",
		inputs: [zy("cheat.field.renown", 100, 1, 1e5, [
			50,
			100,
			500,
			1e3
		])]
	}),
	Z({
		id: "clan.vassal",
		category: "clan",
		command: "coop.debug.kingdom.force_player_vassalage",
		inputs: [By("kingdom", "kingdom", "cheat.field.kingdom"), {
			...By("rewards", "toggle", "cheat.field.rewards"),
			value: 1
		}]
	}),
	Z({
		id: "clan.renown.take",
		category: "clan",
		command: "coodsz.renown",
		module: !0,
		number: "renown",
		inputs: [zy("cheat.field.renown", 100, 1, 1e5, [
			50,
			100,
			500,
			1e3
		])]
	}),
	Z({
		id: "clan.tier",
		category: "clan",
		command: "coodsz.clan_tier",
		module: !0,
		number: "clanTier",
		inputs: [zy("cheat.field.tier", 1, 0, 6, [
			1,
			2,
			3,
			4,
			5,
			6
		])]
	}),
	Z({
		id: "skills.xp",
		category: "skills",
		command: "coop.debug.hero_developer.add_skill_xp",
		inputs: [By("skill", "skill", "cheat.field.skill"), zy("cheat.field.xp", 1e3, 1, 1e6, [
			500,
			1e3,
			5e3,
			2e4
		])]
	}),
	Z({
		id: "skills.attribute",
		category: "skills",
		command: "coop.debug.hero_developer.add_attribute_points",
		number: "unspentAttribute",
		inputs: [zy("cheat.field.points", 2, 1, 100, [
			1,
			2,
			5,
			10
		])]
	}),
	Z({
		id: "skills.focus",
		category: "skills",
		command: "coop.debug.hero_developer.add_focus_points",
		number: "unspentFocus",
		inputs: [zy("cheat.field.points", 2, 1, 100, [
			1,
			2,
			5,
			10
		])]
	}),
	Z({
		id: "skills.reset",
		category: "skills",
		command: "coop.debug.hero_developer.reset_skills",
		confirm: !0
	}),
	Z({
		id: "party.troops",
		category: "party",
		command: "coop.debug.mobile_party.add_troops",
		number: "troops"
	}),
	Z({
		id: "party.troopxp",
		category: "party",
		command: "coop.debug.mobile_party.add_troop_xp",
		inputs: [zy("cheat.field.troopXp", 500, 1, 1e6, [
			100,
			500,
			1e3,
			5e3
		])]
	}),
	Z({
		id: "party.crafted",
		category: "party",
		command: "coop.debug.crafting.add_crafted_items"
	}),
	Z({
		id: "party.hideout",
		category: "party",
		command: "coop.debug.hideout.teleport_party"
	}),
	Z({
		id: "party.army",
		category: "party",
		command: "coodsz.troops",
		module: !0,
		window: "troops"
	}),
	Z({
		id: "party.heal",
		category: "party",
		command: "coodsz.heal_troops",
		module: !0,
		number: "wounded"
	}),
	Z({
		id: "party.items",
		category: "party",
		command: "coodsz.give_item",
		module: !0,
		window: "items"
	}),
	Z({
		id: "hero.age",
		category: "hero",
		command: "coop.debug.hero.set_age",
		number: "age",
		inputs: [zy("cheat.field.age", 25, 18, 90, [
			20,
			25,
			30,
			40
		])]
	}),
	Z({
		id: "hero.relation",
		category: "hero",
		command: "coop.debug.hero.set_relation",
		inputs: [By("hero", "hero", "cheat.field.otherHero"), zy("cheat.field.relation", 50, -100, 100, [
			-100,
			0,
			50,
			100
		])]
	}),
	Z({
		id: "hero.heal",
		category: "hero",
		command: "coodsz.health",
		module: !0,
		number: "hitPoints"
	}),
	Z({
		id: "hero.health.give",
		category: "hero",
		command: "coodsz.health",
		module: !0,
		number: "hitPoints",
		inputs: [zy("cheat.field.health", 50, 1, 1e4, Hy)]
	}),
	Z({
		id: "hero.health.take",
		category: "hero",
		command: "coodsz.health",
		module: !0,
		number: "hitPoints",
		inputs: [zy("cheat.field.health", 50, 1, 1e4, Hy)]
	}),
	Z({
		id: "hero.health.set",
		category: "hero",
		command: "coodsz.health",
		module: !0,
		number: "hitPoints",
		inputs: [zy("cheat.field.health", 100, 1, 1e4, [
			25,
			50,
			100,
			150
		])]
	}),
	Z({
		id: "world.prosperity",
		category: "world",
		command: "coop.debug.town.set_prosperity",
		notAPlayer: !0,
		inputs: [By("town", "town", "cheat.field.town"), zy("cheat.field.prosperity", 5e3, 0, 1e5, [
			1e3,
			3e3,
			5e3,
			1e4
		])]
	}),
	Z({
		id: "world.hearth",
		category: "world",
		command: "coop.debug.village.set_hearth",
		notAPlayer: !0,
		inputs: [By("village", "village", "cheat.field.village"), zy("cheat.field.hearth", 500, 0, 1e4, [
			100,
			300,
			500,
			1e3
		])]
	})
];
function Wy(e) {
	return typeof e == "string" ? Uy.find((t) => t.id === e) ?? null : null;
}
var Gy = [
	"OneHanded",
	"TwoHanded",
	"Polearm",
	"Bow",
	"Crossbow",
	"Throwing",
	"Riding",
	"Athletics",
	"Crafting",
	"Scouting",
	"Tactics",
	"Roguery",
	"Charm",
	"Leadership",
	"Trade",
	"Steward",
	"Medicine",
	"Engineering"
].map((e) => ({
	id: e,
	label: `cheat.skill.${e}`
}));
function Ky(e) {
	return "problem" in e;
}
function qy(e) {
	let t = (e ?? "").trim().replace(/[\s,.']/g, "");
	if (!/^[-+]?\d{1,12}$/.test(t)) return null;
	let n = Number(t);
	return Number.isSafeInteger(n) ? n : null;
}
function Jy(e) {
	return `"${e.replace(/[\r\n\t]+/g, " ").split(" ").filter(Boolean).join(" ").replace(/\\/g, "\\\\").replace(/"/g, "\\\"")}"`;
}
function Yy(e) {
	return typeof e == "string" && /^[A-Za-z0-9_.-]{1,96}$/.test(e);
}
function Xy(e) {
	return !/[\p{Cc};&|`]/u.test(e);
}
function Zy(e, t, n = "amount") {
	let r = e.inputs.find((e) => e.key === n), i = qy(t[n]);
	return i === null ? {
		problem: "cheat.problem.number",
		params: { field: r.label }
	} : i < r.min || i > r.max ? {
		problem: "cheat.problem.range",
		params: {
			field: r.label,
			min: r.min,
			max: r.max
		}
	} : { value: i };
}
function Qy(e, t, n) {
	let r = e[t]?.trim() ?? "";
	return r === "" ? { problem: n } : Yy(r) ? { value: r } : { problem: "cheat.problem.badId" };
}
function $y(e, t, n) {
	if (!n) return {
		to: Math.max(0, e - t),
		capped: !1
	};
	let r = Math.max(e, Math.min(Iy, e + t));
	return {
		to: r,
		capped: r !== e + t
	};
}
function eb(e, t, n, r = {}, i = null) {
	if (e.window !== null) return { problem: "cheat.problem.window" };
	if (!e.notAPlayer && t === null && i === null) return { problem: "cheat.pickPlayer" };
	let a = t?.name.trim() ?? "", o = t ? Jy(t.heroId) : `"<${i?.player ?? ""}>"`, s = t?.heroId ?? `<${i?.player ?? ""}>`, c = a, l = e.command, u = (e, t, n) => e ? Yy(e) ? e : { problem: "cheat.problem.badId" } : i === null ? {
		problem: t,
		params: { name: c }
	} : `<${n}>`, d = e.inputs.some((e) => e.key === "amount") ? Zy(e, n) : { value: 0 };
	if ("problem" in d) return d;
	let f = d.value, p = (e, t = {}) => ({
		key: `cheat.log.${e}`,
		params: {
			name: c,
			...t
		}
	});
	switch (e.id) {
		case "gold.give":
		case "gold.take": {
			let n = t?.gold;
			if (n == null) return i === null ? {
				problem: "cheat.problem.goldUnknown",
				params: { name: c }
			} : {
				command: `${l} ${o} <gold>`,
				log: p("goldGive", { amount: f }),
				undo: null
			};
			let r = e.id === "gold.give", { to: a, capped: s } = $y(n, f, r);
			if (a === n) return {
				problem: r ? "cheat.problem.goldMax" : "cheat.problem.goldNone",
				params: { name: c }
			};
			let u = s ? p("goldGiveCapped", {
				amount: a - n,
				max: Iy
			}) : p(r ? "goldGive" : "goldTake", { amount: Math.abs(a - n) });
			return {
				command: `${l} ${o} ${a}`,
				log: u,
				undo: {
					kind: "gold",
					delta: a - n
				}
			};
		}
		case "gold.set": {
			let e = t?.gold;
			return {
				command: `${l} ${o} ${f}`,
				log: p("goldSet", { amount: f }),
				undo: e == null ? null : {
					kind: "gold",
					delta: f - e
				}
			};
		}
		case "clan.influence":
		case "clan.renown": {
			if (e.id === "clan.influence" && f === 0) return { problem: "cheat.problem.notZero" };
			let n = u(t?.clanId, "cheat.problem.noClan", "clan");
			if (typeof n != "string") return n;
			let r = `${l} ${n} ${f}`;
			return e.id === "clan.renown" ? {
				command: r,
				log: p("renownGive", { amount: f }),
				undo: null
			} : {
				command: r,
				log: p(f > 0 ? "influenceGive" : "influenceTake", { amount: Math.abs(f) }),
				undo: {
					kind: "command",
					command: `${l} ${n} ${-f}`
				}
			};
		}
		case "clan.vassal": {
			let e = n.kingdom?.trim() ? Qy(n, "kingdom", "cheat.problem.pickKingdom") : i === null ? { problem: "cheat.problem.pickKingdom" } : { value: "<kingdom>" };
			if ("problem" in e) return e;
			let a = u(t?.controllerId, "cheat.problem.noController", "controller");
			if (typeof a != "string") return a;
			if (t?.clanTier !== null && t?.clanTier !== void 0 && t.clanTier < 2) return {
				problem: "cheat.problem.vassalTier",
				params: {
					name: c,
					tier: t.clanTier,
					min: 2
				}
			};
			let o = n.rewards !== "0";
			return {
				command: `${l} ${a} ${e.value} ${o ? "true" : "false"}`,
				log: p("vassal", { kingdom: r.kingdom ?? e.value }),
				undo: null
			};
		}
		case "skills.xp": {
			let e = n.skill?.trim() ?? "";
			return Gy.some((t) => t.id === e) ? {
				command: `${l} ${o} ${e} ${f}`,
				log: p("skillXp", {
					amount: f,
					skill: r.skill ?? e
				}),
				undo: null
			} : i === null ? { problem: "cheat.problem.pickSkill" } : {
				command: `${l} ${o} <skill> ${f}`,
				log: p("skillXp", {
					amount: f,
					skill: ""
				}),
				undo: null
			};
		}
		case "skills.attribute":
		case "skills.focus": {
			let t = e.id === "skills.attribute";
			return {
				command: `${l} ${o} ${f}`,
				log: p(t ? "attribute" : "focus", { amount: f }),
				undo: {
					kind: "unspent",
					attribute: t,
					points: f
				}
			};
		}
		case "skills.reset": return {
			command: `${l} ${o}`,
			log: p("reset"),
			undo: null
		};
		case "party.troops": return {
			command: `${l} ${o}`,
			log: p("troops"),
			undo: null
		};
		case "party.troopxp": return {
			command: `${l} ${o} ${f}`,
			log: p("troopXp", { amount: f }),
			undo: null
		};
		case "party.crafted": return {
			command: `${l} ${o}`,
			log: p("crafted"),
			undo: null
		};
		case "party.hideout": {
			let e = u(t?.partyId, "cheat.problem.noParty", "party");
			return typeof e == "string" ? {
				command: `${l} ${e}`,
				log: p("hideout"),
				undo: null
			} : e;
		}
		case "hero.age": {
			let e = t?.age;
			return {
				command: `${l} ${o} ${f}`,
				log: p("age", { amount: f }),
				undo: e == null ? null : {
					kind: "command",
					command: `${l} ${o} ${Math.round(e)}`
				}
			};
		}
		case "hero.relation": {
			let e = n.hero?.trim() ? Qy(n, "hero", "cheat.problem.pickHero") : i === null ? { problem: "cheat.problem.pickHero" } : { value: "<hero>" };
			return "problem" in e ? e : t && e.value === t.heroId ? { problem: "cheat.problem.sameHero" } : t && !Yy(t.heroId) ? { problem: "cheat.problem.badId" } : {
				command: `${l} ${s} ${e.value} ${f}`,
				log: p("relation", {
					other: r.hero ?? e.value,
					amount: f
				}),
				undo: null
			};
		}
		case "world.prosperity":
		case "world.hearth": {
			let t = e.id === "world.prosperity", a = t ? "town" : "village", o = n[a]?.trim() ? Qy(n, a, t ? "cheat.problem.pickTown" : "cheat.problem.pickVillage") : i === null ? { problem: t ? "cheat.problem.pickTown" : "cheat.problem.pickVillage" } : { value: `<${a}>` };
			return "problem" in o ? o : {
				command: `${l} ${o.value} ${f}`,
				log: {
					key: t ? "cheat.log.prosperity" : "cheat.log.hearth",
					params: {
						place: (t ? r.town : r.village) ?? o.value,
						amount: f
					}
				},
				undo: null
			};
		}
		case "clan.renown.take": return {
			command: `${l} ${s} ${-f}`,
			log: p("renownTake", { amount: f }),
			undo: null
		};
		case "clan.tier": return {
			command: `${l} ${s} ${f}`,
			log: p("tier", { amount: f }),
			undo: null
		};
		case "party.heal": return t?.wounded === 0 ? {
			problem: "cheat.problem.noWounded",
			params: { name: c }
		} : {
			command: `${l} ${s}`,
			log: p("healTroops"),
			undo: null
		};
		case "hero.heal": {
			let e = t?.maxHitPoints ?? null;
			return e === null ? i === null ? {
				problem: "cheat.problem.healthUnknown",
				params: { name: c }
			} : {
				command: `${l} ${s} <health>`,
				log: p("heal"),
				undo: null
			} : t?.hitPoints !== null && t?.hitPoints !== void 0 && t.hitPoints >= e ? {
				problem: "cheat.problem.fullHealth",
				params: { name: c }
			} : {
				command: `${l} ${s} ${e}`,
				log: p("heal"),
				undo: null
			};
		}
		case "hero.health.give":
		case "hero.health.take":
		case "hero.health.set": {
			let n = t?.hitPoints ?? null, r = t?.maxHitPoints ?? null;
			if (e.id === "hero.health.set") return {
				command: `${l} ${s} ${r === null ? f : Math.min(f, r)}`,
				log: p("healthSet", { amount: f }),
				undo: null
			};
			if (n === null || r === null) return i === null ? {
				problem: "cheat.problem.healthUnknown",
				params: { name: c }
			} : {
				command: `${l} ${s} <health>`,
				log: p("healthGive", { amount: f }),
				undo: null
			};
			let a = e.id === "hero.health.give", o = a ? Math.min(n + f, r) : Math.max(1, n - f);
			return o === n ? {
				problem: a ? "cheat.problem.fullHealth" : "cheat.problem.lowHealth",
				params: { name: c }
			} : {
				command: `${l} ${s} ${o}`,
				log: p(a ? "healthGive" : "healthTake", { amount: Math.abs(o - n) }),
				undo: null
			};
		}
	}
	return { problem: "cheat.problem.unknown" };
}
function tb(e) {
	let t = /COODSZ_SET hero=(\S+) what=(\S+) old=(-?\d+) new=(-?\d+)/.exec(e);
	return t ? {
		heroId: t[1],
		what: t[2],
		old: Number(t[3]),
		now: Number(t[4])
	} : null;
}
function nb(e) {
	let t = /COODSZ_ERROR (.+)/.exec(e);
	return t ? t[1].trim() : null;
}
function rb(e, t) {
	if (t.old === t.now || !Yy(t.heroId)) return null;
	switch (e) {
		case "clan.renown.take": return `coodsz.renown ${t.heroId} ${t.old - t.now}`;
		case "hero.heal":
		case "hero.health.give":
		case "hero.health.take":
		case "hero.health.set": return `coodsz.health ${t.heroId} ${t.old}`;
	}
	return null;
}
({ ...Object.fromEntries([
	"tier",
	"renownGive",
	"vassal",
	"skillXp",
	"reset",
	"troopXp",
	"crafted",
	"hideout",
	"relation",
	"healTroops"
].map((e) => [`cheat.log.${e}`, "cheat.noUndo"])) });
function ib(e, t, n, r) {
	if (!Yy(t) || !Yy(n)) return { problem: "cheat.problem.badId" };
	let i = e === "troops" ? Ly : Ry;
	return !Number.isInteger(r) || r === 0 || Math.abs(r) > i ? {
		problem: "cheat.problem.count",
		params: { max: i }
	} : e === "troops" ? `coodsz.troops ${t} ${n} ${r}` : r > 0 ? `coodsz.give_item ${t} ${n} ${r}` : `coodsz.take_item ${t} ${n} ${-r}`;
}
var ab = [
	"coodsz.ping",
	"coodsz.hero",
	"coodsz.skills",
	"coodsz.equipment",
	"coodsz.inventory",
	"coodsz.roster",
	"coodsz.items",
	"coodsz.troop_types",
	"coodsz.renown",
	"coodsz.clan_tier",
	"coodsz.health",
	"coodsz.troops",
	"coodsz.heal_troops",
	"coodsz.give_item",
	"coodsz.take_item",
	"coodsz.skill",
	"coodsz.focus",
	"coodsz.attribute",
	"coodsz.map",
	"coodsz.terrain",
	"coodsz.world"
];
function ob(e) {
	let t = e.split(" ", 1)[0];
	return ab.includes(t) && /^[a-z_.]+( [A-Za-z0-9_.-]{1,96}){0,3}$/.test(e) && Xy(e);
}
//#endregion
//#region shared/cheatReplies.ts
var sb = (e) => e.split(/\r?\n/).map((e) => e.trim());
function cb(e) {
	let t = e.trim().split(/\s+/)[0] ?? "";
	return t === "" || t.startsWith("<") ? null : t;
}
function lb(e) {
	let t = [], n = null;
	for (let r of sb(e)) r.startsWith("- PlayerName:") ? (n && t.push(n), n = {
		name: r.slice(13).trim().replace(/ \(you\)$/, ""),
		controllerId: null,
		heroId: null,
		partyId: null,
		clanId: null
	}) : n && r.startsWith("ControllerId:") ? n.controllerId = cb(r.slice(13)) : n && r.startsWith("Hero:") ? n.heroId = cb(r.slice(5)) : n && r.startsWith("Party:") ? n.partyId = cb(r.slice(6)) : n && r.startsWith("Clan:") && (n.clanId = cb(r.slice(5)));
	return n && t.push(n), t;
}
var ub = (e) => [...new Map(e.map((e) => [e.id, e])).values()].sort((e, t) => e.name.localeCompare(t.name));
function db(e, t) {
	let n = RegExp(`^${t}\\s*:\\s*'(.*)'$`).exec(e);
	return n ? n[1] : null;
}
function fb(e) {
	let t = [], n = null;
	for (let r of sb(e)) {
		let e = db(r, "Name"), i = db(r, "Id");
		e === null ? i !== null && n !== null && (t.push({
			id: i,
			name: n
		}), n = null) : n = e;
	}
	return ub(t);
}
function pb(e) {
	let t = [], n = null;
	for (let r of sb(e)) {
		let e = db(r, "ID"), i = db(r, "Name");
		e === null ? i !== null && n !== null && (t.push({
			id: n,
			name: i
		}), n = null) : n = e;
	}
	return ub(t);
}
var mb = /^ID: '([^']*)', Name: '(.*?)', Game ID/;
function hb(e) {
	return ub(sb(e).flatMap((e) => {
		let t = mb.exec(e);
		return t && t[1] !== "" ? [{
			id: t[1],
			name: t[2]
		}] : [];
	}));
}
function gb(e, t) {
	let n = /HERO_GOLD_STATE hero=(\S+) gold=(-?\d+)/.exec(e);
	return n && n[1] === t ? Number(n[2]) : null;
}
var _b = (e) => sb(e).includes("COODSZ_END"), Q = (e) => e !== void 0 && /^-?\d+$/.test(e) ? Number(e) : null, vb = (e) => e !== void 0 && /^-?\d+(\.\d+)?$/.test(e) ? Number(e) : null;
function yb(e) {
	if (!_b(e)) return null;
	for (let t of sb(e)) {
		let e = t.split("|");
		if (e[0] !== "HERO" || e.length < 22 || e[1] === "") continue;
		let n = Q(e[3]), r = Q(e[4]), i = Q(e[5]), a = Q(e[6]), o = vb(e[7]), s = vb(e[8]), c = vb(e[9]), l = Q(e[10]), u = Q(e[11]), d = Q(e[12]);
		return [
			n,
			r,
			i,
			a,
			o,
			s,
			c,
			l,
			u,
			d
		].some((e) => e === null) ? null : {
			heroId: e[1],
			name: e[2],
			level: n,
			gold: r,
			hitPoints: i,
			maxHitPoints: a,
			age: o,
			influence: Math.round(s),
			renown: Math.round(c),
			clanTier: l,
			troops: u,
			wounded: d,
			clanId: e[13],
			clan: e[14],
			kingdom: e[16],
			culture: e[18],
			place: e[20],
			partyId: e[21]
		};
	}
	return null;
}
function bb(e) {
	if (!_b(e)) return null;
	let t = null, n = [], r = [];
	for (let i of sb(e)) {
		let e = i.split("|");
		if (e[0] === "DEV" && e.length >= 5) {
			let n = e.slice(1, 5).map(Q);
			n.every((e) => e !== null) && (t = n);
		} else e[0] === "ATTR" && e.length >= 4 && Q(e[3]) !== null ? n.push({
			id: e[1],
			name: e[2],
			value: Q(e[3])
		}) : e[0] === "SKILL" && e.length >= 7 && Q(e[3]) !== null && r.push({
			id: e[1],
			name: e[2],
			level: Q(e[3]),
			focus: Q(e[4]) ?? 0,
			progress: Q(e[5]) ?? 0,
			attribute: e[6]
		});
	}
	return t === null ? null : {
		level: t[0],
		totalXp: t[1],
		unspentAttribute: t[2],
		unspentFocus: t[3],
		attributes: n,
		skills: r
	};
}
function xb(e) {
	return _b(e) ? sb(e).flatMap((e) => {
		let t = e.split("|");
		return t[0] !== "EQ" || t.length < 6 || t[1] !== "battle" && t[1] !== "civilian" ? [] : [{
			set: t[1],
			slot: t[2],
			itemId: t[3],
			name: t[4],
			value: Q(t[5]) ?? 0
		}];
	}) : null;
}
function Sb(e) {
	return _b(e) ? sb(e).flatMap((e) => {
		let t = e.split("|"), n = Q(t[3]);
		return t[0] === "INV" && t.length >= 5 && n !== null && n > 0 ? [{
			itemId: t[1],
			name: t[2],
			count: n,
			value: Q(t[4]) ?? 0
		}] : [];
	}) : null;
}
function Cb(e) {
	if (!_b(e)) return null;
	let t = null, n = [];
	for (let r of sb(e)) {
		let e = r.split("|");
		e[0] === "PARTY" && e.length >= 4 ? t = {
			partyId: e[1],
			troops: Q(e[2]) ?? 0,
			wounded: Q(e[3]) ?? 0
		} : e[0] === "TROOP" && e.length >= 10 && (e[1] === "members" || e[1] === "prisoners") && e[7] !== "1" && Q(e[4]) !== null && n.push({
			kind: e[1],
			troopId: e[2],
			name: e[3],
			count: Q(e[4]),
			wounded: Q(e[5]) ?? 0,
			tier: Q(e[8]) ?? 0,
			culture: e[9]
		});
	}
	return t ? {
		...t,
		lines: n
	} : null;
}
function wb(e, t) {
	for (let n of sb(e)) {
		let e = n.split("|");
		if (e[0] === "COODSZ_FILE" && e[1] === t && e[2]) return e[2];
	}
	return null;
}
function Tb(e) {
	return _b(e) ? sb(e).flatMap((e) => {
		let t = e.split("|");
		return t[0] === "ITEM" && t.length >= 8 && t[1] !== "" ? [{
			id: t[1],
			name: t[2] || t[1],
			type: t[3],
			value: Q(t[4]) ?? 0,
			tier: Q(t[5]) ?? 0,
			culture: t[7]
		}] : [];
	}).sort((e, t) => e.name.localeCompare(t.name)) : null;
}
function Eb(e) {
	return _b(e) ? sb(e).flatMap((e) => {
		let t = e.split("|");
		return t[0] === "TT" && t.length >= 9 && t[1] !== "" ? [{
			id: t[1],
			name: t[2] || t[1],
			culture: t[4],
			tier: Q(t[5]) ?? 0,
			formation: t[6],
			mounted: t[7] === "1",
			ranged: t[8] === "1"
		}] : [];
	}).sort((e, t) => e.tier - t.tier || e.name.localeCompare(t.name)) : null;
}
//#endregion
//#region shared/cheatsApi.ts
var Db = (e, t) => typeof e == "string" && e.length <= t ? e : null;
function Ob(e) {
	let t = O(e);
	if (t === null || !x(e)) return null;
	let n = Db(e.heroId, 96);
	return n ? {
		...t,
		heroId: n
	} : null;
}
function kb(e) {
	if (!x(e)) return null;
	let t = Db(e.cheat, 40), n = e.note === void 0 ? "" : Db(e.note, 200);
	if (t === null || n === null) return null;
	let r = e.player === null || e.player === void 0 ? null : Ob(e.player);
	if (r === null && e.player !== null && e.player !== void 0) return null;
	let i = {};
	if (e.values !== void 0) {
		if (!x(e.values)) return null;
		for (let [t, n] of Object.entries(e.values)) {
			let e = Db(n, 120);
			if (e === null || !/^[a-z]{1,20}$/.test(t)) return null;
			i[t] = e;
		}
	}
	let a;
	if (e.lines !== void 0) {
		if (!Array.isArray(e.lines) || e.lines.length === 0 || e.lines.length > 40) return null;
		a = [];
		for (let t of e.lines) {
			if (!x(t) || typeof t.id != "string" || t.id.length > 96 || typeof t.count != "number" || !Number.isInteger(t.count)) return null;
			a.push({
				id: t.id,
				count: t.count
			});
		}
	}
	return {
		cheat: t,
		player: r,
		values: i,
		note: n.replace(/[\p{Cc}\u{2028}\u{2029}]+/gu, " ").trim(),
		lines: a
	};
}
function Ab(e) {
	if (!x(e)) return null;
	let t = Ob(e.player), n = e.note === void 0 ? "" : Db(e.note, 200);
	return t === null || n === null || e.what !== "skill" && e.what !== "focus" && e.what !== "attribute" || typeof e.id != "string" || !/^[A-Za-z]{1,40}$/.test(e.id) || typeof e.step != "number" || !Number.isInteger(e.step) || e.step === 0 || Math.abs(e.step) > (e.what === "skill" ? 50 : 10) ? null : {
		player: t,
		what: e.what,
		id: e.id,
		step: e.step,
		note: n.replace(/[\p{Cc}\u{2028}\u{2029}]+/gu, " ").trim()
	};
}
var jb = class extends Error {};
function $(e, t = {}) {
	throw new jb(G(e, t));
}
function Mb(e, t = 300) {
	return Ye(e.length > t * 4 ? e.slice(0, t * 4) : e, [], []).slice(0, t);
}
function Nb(e) {
	let t = { ...e.params };
	typeof t.field == "string" && (t.field = G(t.field).toLowerCase()), $(e.problem, t);
}
var Pb = (e) => e.number === "hitPoints" ? "health" : e.number === "wounded" ? "wounded" : "plain";
function Fb(e, t) {
	let n = (e) => t(e.replace(/[\p{Cc}\p{Zl}\p{Zp}]+/gu, " ")).slice(0, 300), r = (e) => ({
		key: e.key,
		params: Object.fromEntries(Object.entries(e.params).map(([e, t]) => [e, typeof t == "string" ? n(t) : t]))
	});
	return e.slice(0, 200).map((e) => ({
		...e,
		text: r(e.text),
		undoOf: e.undoOf ? r(e.undoOf) : null,
		note: n(e.note ?? "")
	}));
}
function Ib(e) {
	return Array.isArray(e) ? e.filter((e) => typeof e == "object" && !!e && typeof e.id == "string" && typeof e.at == "number" && typeof e.text?.key == "string").slice(0, 200) : [];
}
var Lb = class {
	entries = null;
	undos = /* @__PURE__ */ new Map();
	moduleState = null;
	lists = /* @__PURE__ */ new Map();
	files = /* @__PURE__ */ new Map();
	listRun = null;
	queue = Promise.resolve();
	deps;
	constructor(e) {
		this.deps = e;
	}
	serial(e) {
		let t = this.queue.then(e, e);
		return this.queue = t.catch(() => void 0), t;
	}
	requireServer() {
		this.deps.testing?.() && $("modTest.startOff"), this.deps.canSend() || $("cheat.notServing");
	}
	async status() {
		if (!this.deps.canSend() || this.deps.testing?.()) return { module: null };
		let e = this.deps.run();
		if (this.moduleState?.run === e) return { module: this.moduleState.loaded };
		let t = await this.deps.module("coodsz.ping").catch(() => null);
		if (t === null) return { module: null };
		let n = t.output.includes("COODSZ_TOOLS");
		return (n || t.output.includes("no game console command")) && (this.moduleState = {
			run: e,
			loaded: n
		}), { module: n ? !0 : !t.output.includes("no game console command") && null };
	}
	async requireModule() {
		let { module: e } = await this.status();
		e === !1 && $("cheat.needsModule"), e !== !0 && $("cheat.moduleUnknown");
	}
	livePlayer(e) {
		let t = o(this.deps.players(), e);
		return t || $("cheat.playerGone"), (t.joining || t.heroId !== e.heroId) && $("cheat.playerChanged"), Yy(e.heroId) || $("cheat.problem.badId"), t;
	}
	async readTarget(e) {
		let t = e.heroId, n = lb((await this.deps.coop("coop.debug.players.list")).output).find((e) => Fy(e.heroId, t)), r = (await this.status()).module === !0, i = r ? yb((await this.deps.module(`coodsz.hero ${t}`)).output) : null, a = r ? bb((await this.deps.module(`coodsz.skills ${t}`)).output) : null, o = i?.gold ?? gb((await this.deps.coop(`coop.debug.hero.gold_state ${t}`)).output, t);
		return {
			heroId: t,
			name: e.name,
			controllerId: n?.controllerId ?? c(e.controllerId),
			clanId: n?.clanId ?? (i?.clanId || null),
			partyId: n?.partyId ?? (i?.partyId || null),
			gold: o,
			influence: i?.influence ?? null,
			renown: i?.renown ?? null,
			clanTier: i?.clanTier ?? null,
			unspentAttribute: a?.unspentAttribute ?? null,
			unspentFocus: a?.unspentFocus ?? null,
			age: i?.age ?? null,
			hitPoints: i?.hitPoints ?? null,
			maxHitPoints: i?.maxHitPoints ?? null,
			troops: i?.troops ?? null,
			wounded: i?.wounded ?? null,
			module: i !== null
		};
	}
	async target(e) {
		let t = Ob(e);
		return t === null && $("errors.requestInvalid", { request: "playerCheats:target" }), this.requireServer(), this.publicTarget(await this.readTarget(this.livePlayer(t)));
	}
	freshRun() {
		let e = this.deps.run();
		return this.listRun !== e && (this.listRun = e, this.lists = /* @__PURE__ */ new Map(), this.files = /* @__PURE__ */ new Map()), e;
	}
	async list(e) {
		let t = {
			kingdom: ["coop.debug.kingdom.list", fb],
			town: ["coop.debug.town.list_towns", pb],
			village: ["coop.debug.village.list", pb],
			hero: ["coop.debug.hero.list", hb]
		};
		(typeof e != "string" || !(e in t)) && $("errors.requestInvalid", { request: "playerCheats:list" }), this.requireServer(), this.freshRun();
		let n = this.lists.get(e);
		if (n) return n;
		let [r, i] = t[e], a = await this.deps.coop(r);
		a.succeeded || $("cheat.listFailed", { reply: Mb(a.output) });
		let o = i(a.output);
		return this.lists.set(e, o), o;
	}
	nameIn(e, t) {
		return t ? this.lists.get(e)?.find((e) => e.id === t)?.name : void 0;
	}
	async moduleFile(e, t, n) {
		this.requireServer(), await this.requireModule(), this.freshRun();
		let r = this.files.get(t);
		if (r) return r;
		let i = wb((await this.deps.module(e)).output, t), a = W.resolve(this.deps.toolsOut());
		(i === null || W.relative(a, W.resolve(i)).startsWith("..") || W.isAbsolute(W.relative(a, W.resolve(i)))) && $("cheat.fileFailed");
		let o = n(await this.deps.readText(W.resolve(i)).catch(() => $("cheat.fileFailed")));
		return o === null && $("cheat.fileFailed"), this.files.set(t, o), o;
	}
	troopTypes() {
		return this.moduleFile("coodsz.troop_types", "troop_types", Eb);
	}
	items() {
		return this.moduleFile("coodsz.items", "items", Tb);
	}
	async heroRead(e, t, n) {
		let r = Ob(e);
		r === null && $("errors.requestInvalid", { request: "playerCheats" }), this.requireServer(), await this.requireModule();
		let i = this.livePlayer(r), a = await this.deps.module(`${t} ${i.heroId}`), o = n(a.output);
		return o === null && $("cheat.readFailed", { reply: Mb(nb(a.output) ?? a.output, 200) }), o;
	}
	roster(e) {
		return this.heroRead(e, "coodsz.roster", Cb);
	}
	inventory(e) {
		return this.heroRead(e, "coodsz.inventory", Sb);
	}
	async profile(e) {
		let t = Ob(e);
		t === null && $("errors.requestInvalid", { request: "playerCheats:profile" }), this.requireServer(), await this.requireModule();
		let n = this.livePlayer(t).heroId, r = async (e, t) => this.deps.module(`${e} ${n}`).then((e) => t(e.output), () => null);
		return {
			hero: await r("coodsz.hero", yb),
			skills: await r("coodsz.skills", bb),
			equipment: await r("coodsz.equipment", xb),
			inventory: await r("coodsz.inventory", Sb),
			roster: await r("coodsz.roster", Cb)
		};
	}
	async cleaner() {
		return this.deps.cleanText ? await this.deps.cleanText().catch(() => null) ?? (() => "") : (e) => e;
	}
	async loadEntries() {
		return this.entries === null && (this.entries = Fb(Ib(await this.deps.loadLog().catch(() => null)), await this.cleaner())), this.entries;
	}
	shown(e) {
		let t = this.undos.get(e.id);
		return {
			...e,
			canUndo: t !== void 0 && t.run === this.deps.run()
		};
	}
	async log() {
		return (await this.loadEntries()).map((e) => this.shown(e));
	}
	async addEntry(e, t) {
		let n = await this.loadEntries(), [r] = Fb([{
			id: Gt(),
			at: this.deps.now(),
			...e
		}], await this.cleaner());
		n.unshift(r), n.splice(200), t && this.undos.set(r.id, t);
		let i = new Set(n.slice(0, 15).map((e) => e.id));
		for (let e of [...this.undos.keys()]) i.has(e) || this.undos.delete(e);
		return await this.deps.saveLog(n).catch((e) => console.warn(`[Cheats] the admin log could not be saved: ${e instanceof Error ? e.message : String(e)}`)), this.shown(r);
	}
	async send(e, t) {
		let n = await (t ? this.deps.module(e) : this.deps.coop(e)).catch((e) => {
			throw e?.code === "serverGone" && $("cheat.serverGone"), e;
		}), r = n.output.trim();
		if (t) {
			let e = nb(r), t = tb(r);
			return (!n.succeeded || e !== null || t === null) && $("cheat.failed", { reply: Mb(e ?? r) }), {
				reply: r,
				change: t
			};
		}
		return n.succeeded || $("cheat.failed", { reply: Mb(r || e) }), {
			reply: r,
			change: null
		};
	}
	run(e) {
		return this.serial(() => this.runNow(e));
	}
	async runNow(e) {
		let t = kb(e);
		t === null && $("errors.requestInvalid", { request: "playerCheats:run" });
		let n = Wy(t.cheat);
		n === null && $("cheat.problem.unknown"), this.requireServer(), n.module && await this.requireModule(), !n.notAPlayer && t.player === null && $("cheat.pickPlayer");
		let r = n.notAPlayer ? null : t.player, i = r ? this.livePlayer(r) : null, a = i ? await this.readTarget(i) : null;
		if (n.window !== null) return this.runWindow(n, r, a, t.lines ?? [], t.note);
		n.inputs.some((e) => e.kind === "kingdom") && await this.list("kingdom"), n.inputs.some((e) => e.kind === "hero") && await this.list("hero"), n.inputs.some((e) => e.kind === "town") && await this.list("town"), n.inputs.some((e) => e.kind === "village") && await this.list("village");
		let o = eb(n, a, t.values, {
			kingdom: this.nameIn("kingdom", t.values.kingdom),
			hero: this.nameIn("hero", t.values.hero),
			town: this.nameIn("town", t.values.town),
			village: this.nameIn("village", t.values.village)
		});
		Ky(o) && Nb(o), r && this.livePlayer(r);
		let s = await this.send(o.command, n.module), c = i ? await this.readTarget(i).catch(() => null) : null, l = n.number, u = s.change ? {
			from: s.change.old,
			to: s.change.now,
			unit: Pb(n)
		} : l && a?.[l] !== null && a?.[l] !== void 0 && c?.[l] !== null && c?.[l] !== void 0 ? {
			from: a[l],
			to: c[l],
			unit: Pb(n)
		} : null, d = this.undoFor(n, o.undo, s.change, a), f = await this.addEntry({
			text: o.log,
			change: u,
			note: t.note,
			undoOf: null,
			heroId: a?.heroId ?? null
		}, d ? {
			run: this.deps.run(),
			player: r,
			name: a?.name ?? "",
			cheat: n.id,
			undo: d
		} : null), p = n.id === "clan.vassal" && a?.clanTier === null ? {
			key: "cheat.vassalNote",
			params: { min: 2 }
		} : null;
		return {
			entries: [f],
			target: c ? this.publicTarget(c) : null,
			reply: Mb(s.reply, 2e3),
			notice: p
		};
	}
	publicTarget(e) {
		let t = { ...e };
		return delete t.controllerId, t;
	}
	undoFor(e, t, n, r) {
		if (n) {
			let t = rb(e.id, n);
			return t ? {
				kind: "module",
				command: t
			} : null;
		}
		return t?.kind === "unspent" && !r?.module || t?.kind === "gold" && t.delta === 0 ? null : t;
	}
	async runWindow(e, t, n, r, i) {
		r.length === 0 && $(e.window === "troops" ? "cheat.troops.empty" : "cheat.items.empty");
		let a = e.window, o = this.files.get(a === "troops" ? "troop_types" : "items"), s = [], c = [], l = [];
		for (let e of r) {
			let t = ib(a, n.heroId, e.id, e.count);
			typeof t != "string" && Nb(t);
		}
		for (let u of r) {
			let r = ib(a, n.heroId, u.id, u.count), d;
			try {
				this.livePlayer(t), d = await this.send(r, !0);
			} catch (e) {
				l.push(e instanceof Error ? e.message : String(e));
				break;
			}
			c.push(d.reply);
			let f = d.change.now - d.change.old, p = o?.find((e) => e.id === u.id)?.name ?? u.id;
			if (f === 0) {
				l.push(G("cheat.window.noneLeft", { thing: p }));
				continue;
			}
			let m = a === "troops" ? f >= 0 ? "cheat.log.troopsGive" : "cheat.log.troopsTake" : f >= 0 ? "cheat.log.itemsGive" : "cheat.log.itemsTake", h = rb(e.id, d.change);
			s.push(await this.addEntry({
				text: {
					key: m,
					params: {
						name: n.name,
						count: Math.abs(f),
						thing: p
					}
				},
				change: {
					from: d.change.old,
					to: d.change.now,
					unit: "plain"
				},
				note: i,
				undoOf: null,
				heroId: n.heroId
			}, h ? {
				run: this.deps.run(),
				player: t,
				name: n.name,
				cheat: e.id,
				undo: {
					kind: "module",
					command: h
				}
			} : null));
		}
		if (l.length > 0 && s.length === 0) throw new jb(l.join(" "));
		let u;
		try {
			u = this.livePlayer(t);
		} catch {
			u = null;
		}
		let d = u ? await this.readTarget(u).catch(() => null) : null;
		return {
			entries: s,
			target: d ? this.publicTarget(d) : null,
			reply: Mb(c.join("\n"), 2e3),
			notice: l.length > 0 ? {
				key: "cheat.partly",
				params: {
					done: s.length,
					reply: Mb(l.join(" "))
				}
			} : null
		};
	}
	sheet(e) {
		return this.serial(async () => {
			let t = Ab(e);
			t === null && $("errors.requestInvalid", { request: "playerCheats:sheet" }), this.requireServer(), await this.requireModule();
			let n = this.livePlayer(t.player), r = `coodsz.${t.what} ${n.heroId} ${t.id} ${t.step}`;
			ob(r) || $("cheat.problem.badId");
			let i = await this.send(r, !0), a = i.change;
			a.heroId !== n.heroId && $("cheat.failed", { reply: Mb(i.reply) }), a.old === a.now && $("cheat.sheet.noChange", { name: n.name });
			let o = `coodsz.${t.what} ${n.heroId} ${t.id} ${a.old - a.now}`;
			return {
				entries: [await this.addEntry({
					text: {
						key: `cheat.log.sheet.${t.what}`,
						params: t.what === "attribute" ? {
							name: n.name,
							attribute: t.id
						} : {
							name: n.name,
							skill: t.id
						}
					},
					change: {
						from: a.old,
						to: a.now,
						unit: "plain"
					},
					note: t.note,
					undoOf: null,
					heroId: n.heroId
				}, Math.abs(a.old - a.now) <= 330 ? {
					run: this.deps.run(),
					player: t.player,
					name: n.name,
					cheat: `sheet.${t.what}`,
					undo: {
						kind: "module",
						command: o
					}
				} : null)],
				target: null,
				reply: Mb(i.reply, 2e3),
				notice: null
			};
		});
	}
	undo(e) {
		return this.serial(() => this.undoNow(e));
	}
	async undoNow(e) {
		typeof e != "string" && $("errors.requestInvalid", { request: "playerCheats:undo" });
		let t = (await this.loadEntries()).find((t) => t.id === e), n = this.undos.get(e);
		(!t || !n) && $("cheat.undo.gone"), n.run !== this.deps.run() && $("cheat.undo.otherRun"), this.requireServer();
		let r = n.player ? this.livePlayer(n.player) : null, i, a = !1, o = n.undo;
		if (o.kind === "module") await this.requireModule(), i = o.command, a = !0;
		else if (o.kind === "command") i = o.command;
		else {
			let e = await this.readTarget(r);
			if (o.kind === "gold") {
				e.gold === null && $("cheat.problem.goldUnknown", { name: e.name });
				let t = e.gold - o.delta;
				t < 0 && $("cheat.undo.goldSpent", { name: e.name }), i = `coop.debug.hero.set_gold ${Jy(e.heroId)} ${t}`;
			} else {
				let t = o.attribute ? e.unspentAttribute : e.unspentFocus;
				t === null && $("cheat.undo.unknown"), t < o.points && $("cheat.undo.pointsSpent", { name: e.name }), i = `${o.attribute ? "coop.debug.hero_developer.add_attribute_points" : "coop.debug.hero_developer.add_focus_points"} ${Jy(e.heroId)} ${-o.points}`;
			}
		}
		n.player && this.livePlayer(n.player);
		let s = await this.send(i, a);
		this.undos.delete(e);
		let c = r ? await this.readTarget(r).catch(() => null) : null;
		return {
			entries: [await this.addEntry({
				text: {
					key: "cheat.log.undo",
					params: {}
				},
				change: s.change ? {
					from: s.change.old,
					to: s.change.now,
					unit: t.change?.unit ?? "plain"
				} : null,
				note: "",
				undoOf: t.text,
				heroId: t.heroId
			}, null)],
			target: c ? this.publicTarget(c) : null,
			reply: Mb(s.reply, 2e3),
			notice: null
		};
	}
};
function Rb(e) {
	return (t) => ob(t) ? e(t, ob) : Promise.reject(Error(G("errors.managedName")));
}
//#endregion
//#region shared/mapTerrain.ts
var zb = {
	Unknown: 0,
	Land: 1,
	Forest: 2,
	Mountain: 3,
	Desert: 4,
	Snow: 5,
	Steppe: 6,
	Swamp: 7,
	Beach: 8,
	River: 9,
	Water: 10,
	DeepWater: 11,
	Impassable: 12
}, Bb = 1200, Vb = (e) => `coodsz.terrain ${Bb} ${Math.max(0, Math.floor(e))} 250`, Hb = (e) => {
	let t = Number(e);
	return e !== void 0 && e.trim() !== "" && Number.isFinite(t) ? t : null;
}, Ub = (e) => /^\d{1,5}$/.test(e ?? "") ? Number(e) : null;
function Wb(e, t, n, r) {
	let i = 0, a = 0;
	for (; a < e.length;) {
		let o = e.charCodeAt(a++), s = o >= 97 && o <= 122 ? o - 97 : 255, c = 0;
		for (; a < e.length && e.charCodeAt(a) >= 48 && e.charCodeAt(a) <= 57;) c = c * 10 + e.charCodeAt(a++) - 48;
		if (c === 0 && (c = 1), i + c > r) return !1;
		t.fill(s, n + i, n + i + c), i += c;
	}
	return i === r;
}
function Gb(e, t = null) {
	let n = t;
	for (let t of e.split(/\r?\n/)) {
		let e = t.trim();
		if (e.startsWith("TERRAIN|")) {
			let t = e.split("|"), [r, i, a, o] = [
				Hb(t[1]),
				Hb(t[2]),
				Hb(t[3]),
				Hb(t[4])
			], s = Ub(t[5]), c = Ub(t[6]);
			if (r === null || i === null || a === null || o === null || s === null || c === null || s < 1 || c < 1 || s > 4e3 || c > 4e3 || a <= r || o <= i) return null;
			let l = {
				minX: r,
				minY: i,
				maxX: a,
				maxY: o
			};
			if (n === null) n = {
				bounds: l,
				columns: s,
				rows: c,
				cells: new Uint8Array(s * c).fill(254),
				read: Array(c).fill(!1)
			};
			else if (n.columns !== s || n.rows !== c || n.bounds.minX !== r || n.bounds.minY !== i || n.bounds.maxX !== a || n.bounds.maxY !== o) return null;
		} else if (n !== null && e.startsWith("TROW|")) {
			let t = e.split("|"), r = Ub(t[1]);
			r !== null && r < n.rows && t[2] !== void 0 && Wb(t[2], n.cells, r * n.columns, n.columns) && (n.read[r] = !0);
		}
	}
	return n;
}
function Kb(e, t, n) {
	let r = e.split(/\r?\n/).map((e) => e.trim()).filter((e) => e !== ""), i = r[0]?.startsWith("TERRAIN|") ? r[0].split("|") : null, a = Ub(i?.[7]), o = Ub(i?.[8]);
	if (i === null || r[r.length - 1] !== "COODSZ_END" || a !== n || o === null || o < 1) return null;
	for (let e of r) {
		if (!e.startsWith("TROW|")) continue;
		let t = Ub(e.split("|")[1]);
		if (t === null || t < a || t >= a + o) return null;
	}
	let s = Gb(e, t);
	if (s === null || a + o > s.rows) return null;
	for (let e = a; e < a + o; e++) if (!s.read[e]) return null;
	return s;
}
var qb = (e) => e.read.indexOf(!1);
function Jb(e) {
	switch (e) {
		case 254: return zb.Unknown;
		case 255:
		case 23: return zb.Impassable;
		case 2:
		case 16: return zb.Desert;
		case 3: return zb.Snow;
		case 4: return zb.Forest;
		case 5: return zb.Steppe;
		case 6:
		case 11:
		case 22:
		case 25: return zb.River;
		case 7:
		case 13:
		case 21: return zb.Mountain;
		case 8:
		case 10:
		case 18:
		case 24: return zb.Water;
		case 19: return zb.DeepWater;
		case 15: return zb.Swamp;
		case 20: return zb.Beach;
		default: return zb.Land;
	}
}
function Yb(e) {
	let { cells: t, columns: n } = e, r = new Uint8Array(t.length), i = new Int32Array(t.length), a = 0, o = 0;
	for (let e = 0; e < t.length; e++) r[e] = Jb(t[e]), (t[e] === 10 || t[e] === 18 || t[e] === 19 || t[e] === 24) && (i[o++] = e);
	let s = (e) => {
		t[e] === 255 && r[e] !== zb.DeepWater && (r[e] = zb.DeepWater, i[o++] = e);
	};
	for (; a < o;) {
		let e = i[a++], r = e % n;
		r > 0 && s(e - 1), r < n - 1 && s(e + 1), e >= n && s(e - n), e + n < t.length && s(e + n);
	}
	return {
		bounds: e.bounds,
		columns: n,
		rows: e.rows,
		ground: r
	};
}
function Xb(e) {
	let t = e.bounds, n = [`TERRAIN|${t.minX}|${t.minY}|${t.maxX}|${t.maxY}|${e.columns}|${e.rows}|0|${e.rows}|0`];
	for (let t = 0; t < e.rows; t++) {
		let r = "", i = 0;
		for (; i < e.columns;) {
			let n = e.cells[t * e.columns + i], a = 1;
			for (; i + a < e.columns && e.cells[t * e.columns + i + a] === n;) a++;
			r += (n <= 25 ? String.fromCharCode(97 + n) : ".") + (a > 1 ? String(a) : ""), i += a;
		}
		n.push(`TROW|${t}|${r}`);
	}
	return n.join("\n") + "\n";
}
function Zb(e) {
	return [...e.settlements].sort((e, t) => e.id < t.id ? -1 : +(e.id > t.id)).map((e) => `${e.id}|${Math.round(e.x)}|${Math.round(e.y)}\n`).join("");
}
//#endregion
//#region electron/main/services/mapService.ts
var Qb = 67108864;
async function $b(e, t, n = Qb) {
	let [r, i] = await Promise.all([It(t), It(e)]), a = W.relative(r, i);
	if (a === "" || a.startsWith("..") || W.isAbsolute(a)) throw Error(`${W.basename(e)} is not in the module's out folder.`);
	let o = await L(e);
	if (!o.isFile()) throw Error(`${W.basename(e)} is not a plain file.`);
	if (o.size > n) throw Error(`${W.basename(e)} is too big to be a module answer.`);
	return z(e, "utf8");
}
var ex = (e, t = "") => ({
	ok: !1,
	problem: e,
	detail: t
});
async function tx(e, t, n) {
	let r;
	try {
		r = await e.module(t);
	} catch (e) {
		return ex("failed", e instanceof Error ? e.message : String(e));
	}
	let i = r.output.trim();
	if (i.includes("no game console command")) return ex("noModule");
	let a = nb(i);
	if (a !== null) return ex(/no campaign/i.test(a) ? "noCampaign" : "failed", a);
	let o = wb(i, n);
	if (o === null) return ex("noAnswer", i.slice(0, 300));
	let s = W.resolve(e.toolsOut()), c = W.relative(s, W.resolve(o));
	return c.startsWith("..") || W.isAbsolute(c) ? ex("noAnswer") : e.readText(W.resolve(o)).catch((e) => (rx(n, e), ex("noAnswer")));
}
var nx = /* @__PURE__ */ new Set();
function rx(e, t) {
	let n = typeof t?.code == "string" ? t.code : "other";
	nx.has(`${e}|${n}`) || (nx.add(`${e}|${n}`), console.warn(`[Module answer] ${e} could not be read (${n}): ${Ye(t instanceof Error ? t.message : String(t), [], [])}`));
}
var ix = class {
	known = null;
	ground = null;
	terrainWork = null;
	mapQueue = Promise.resolve();
	deps;
	constructor(e) {
		this.deps = e;
	}
	moduleFile(e, t) {
		return tx(this.deps, e, t);
	}
	read(e) {
		let t = this.mapQueue.then(() => this.readNow(e));
		return this.mapQueue = t.catch(() => void 0), t;
	}
	async readNow(e) {
		if (!this.deps.canSend()) return ex("notServing");
		let t = this.deps.run();
		this.known?.run !== t && (this.known = null);
		let n = e !== !0 && this.known !== null, r = await this.moduleFile(n ? "coodsz.map parties" : "coodsz.map", "map");
		if (typeof r != "string") return r;
		let i = My(r);
		if (i === null) return ex("noAnswer");
		if (this.deps.run() !== t) return ex("notServing");
		let a = n && this.known ? Ny(this.known.map, i) : i;
		return Py(a) ? (n || (this.known = {
			run: t,
			map: a
		}), {
			ok: !0,
			map: a,
			full: !n,
			run: t
		}) : ex("noAnswer");
	}
	terrain() {
		if (!this.deps.canSend()) return Promise.resolve(ex("notServing"));
		let e = this.deps.run();
		return this.ground?.run === e ? Promise.resolve({
			ok: !0,
			ground: this.ground.ground,
			run: e
		}) : (this.terrainWork?.run !== e && (this.terrainWork = {
			run: e,
			work: this.readGround(e).finally(() => {
				this.terrainWork?.run === e && (this.terrainWork = null);
			})
		}), this.terrainWork.work);
	}
	async readGround(e) {
		if (this.known?.run !== e) return ex("noAnswer");
		let t = `terrain-${this.deps.hash(Zb(this.known.map)).slice(0, 16)}.txt`, n = Gb(await this.deps.readKept(t).catch(() => ""));
		if (n === null || qb(n) >= 0) {
			let r = await this.fromServer(e);
			if (!("cells" in r)) return r;
			if (n = r, this.deps.run() !== e) return ex("notServing");
			await this.deps.keep(t, Xb(n)).catch((e) => console.warn(`[Map] the terrain copy could not be kept: ${e instanceof Error ? e.message : String(e)}`));
		}
		if (this.deps.run() !== e) return ex("notServing");
		let r = Yb(n);
		return this.ground = {
			run: e,
			ground: r
		}, {
			ok: !0,
			ground: r,
			run: e
		};
	}
	async fromServer(e) {
		let t = null, n = 0;
		for (;;) {
			let r = await this.moduleFile(Vb(n), "terrain");
			if (typeof r != "string") return r;
			if (this.deps.run() !== e) return ex("notServing");
			if (t = Kb(r, t, n), t === null) return ex("noAnswer");
			let i = qb(t);
			if (i < 0) return t;
			n = i;
		}
	}
}, ax = () => W.join(F.getPath("userData"), "admin-log.json");
async function ox() {
	let e = await yr().catch(() => null), t = e?.exists ? [e.config.password] : [], n = fs();
	return (e) => Ye(e, t, n);
}
var sx = new Lb({
	players: () => X.players().current,
	canSend: () => i(X.snapshot().state),
	testing: () => !!X.snapshot().state.modTest,
	run: () => {
		let e = X.snapshot().state;
		return e.running ? e.startedAt : null;
	},
	coop: (e) => X.executeManagedCommand(e),
	module: Rb((e, t) => X.executeManagedCommand(e, !1, t)),
	toolsOut: () => W.join(K(), "coodsz-tools-out"),
	readText: (e) => $b(e, W.join(K(), "coodsz-tools-out")),
	loadLog: () => z(ax(), "utf8").then((e) => JSON.parse(e)),
	saveLog: async (e) => {
		await ar(ax(), JSON.stringify(Fb(e, await ox()), null, 2));
	},
	cleanText: ox,
	now: Date.now
});
function cx() {
	I.handle("playerCheats:status", () => sx.status()), I.handle("playerCheats:target", (e, t) => sx.target(t)), I.handle("playerCheats:list", (e, t) => sx.list(t)), I.handle("playerCheats:run", (e, t) => sx.run(t)), I.handle("playerCheats:undo", (e, t) => sx.undo(t)), I.handle("playerCheats:log", () => sx.log()), I.handle("playerCheats:troopTypes", () => sx.troopTypes()), I.handle("playerCheats:items", () => sx.items()), I.handle("playerCheats:roster", (e, t) => sx.roster(t)), I.handle("playerCheats:inventory", (e, t) => sx.inventory(t)), I.handle("playerCheats:profile", (e, t) => sx.profile(t)), I.handle("playerCheats:sheet", (e, t) => sx.sheet(t));
}
//#endregion
//#region electron/main/ipc/mapIpc.ts
var lx = () => W.join(F.getPath("userData"), "map"), ux = new ix({
	canSend: () => {
		let e = X.snapshot().state;
		return i(e) && !e.modTest;
	},
	run: () => {
		let e = X.snapshot().state;
		return e.running ? e.startedAt : null;
	},
	module: Rb((e, t) => X.executeManagedCommand(e, !1, t)),
	toolsOut: () => W.join(K(), "coodsz-tools-out"),
	readText: (e) => $b(e, W.join(K(), "coodsz-tools-out")),
	readKept: (e) => z(W.join(lx(), e), "utf8"),
	keep: async (e, t) => {
		await R(lx(), { recursive: !0 }), await ar(W.join(lx(), e), t);
	},
	hash: (e) => Ut("sha256").update(e, "utf8").digest("hex")
});
function dx() {
	I.handle("map:read", (e, t) => ux.read(t)), I.handle("map:terrain", () => ux.terrain());
}
//#endregion
//#region shared/encyclopedia.ts
var fx = (e) => e.split(/\r?\n/).map((e) => e.trim()), px = (e) => {
	let t = Number(e);
	return e !== void 0 && e.trim() !== "" && Number.isFinite(t) ? Math.round(t) : 0;
}, mx = (e) => (e ?? "").split(";").map((e) => e.trim()).filter((e) => e !== "");
function hx(e) {
	let t = fx(e);
	if (!t.includes("COODSZ_END")) return null;
	let n = {
		kingdoms: [],
		clans: [],
		heroes: [],
		settlements: [],
		troops: []
	};
	for (let e of t) {
		let t = e.split("|");
		t[1] && (t[0] === "KINGDOM" && t.length >= 9 ? n.kingdoms.push({
			id: t[1],
			name: t[2],
			cultureId: t[3],
			culture: t[4],
			rulerId: t[5],
			ruler: t[6],
			warIds: mx(t[7]),
			text: t[8]
		}) : t[0] === "CLAN" && t.length >= 15 ? n.clans.push({
			id: t[1],
			name: t[2],
			cultureId: t[3],
			culture: t[4],
			kingdomId: t[5],
			kingdom: t[6],
			leaderId: t[7],
			leader: t[8],
			tier: px(t[9]),
			renown: px(t[10]),
			minor: t[11] === "1",
			bandit: t[12] === "1",
			player: t[13] === "1",
			text: t[14]
		}) : t[0] === "LORD" && t.length >= 24 ? n.heroes.push({
			id: t[1],
			name: t[2],
			clanId: t[3],
			clan: t[4],
			kingdomId: t[5],
			kingdom: t[6],
			cultureId: t[7],
			culture: t[8],
			age: px(t[9]),
			female: t[10] === "1",
			level: px(t[11]),
			gold: px(t[12]),
			hitPoints: px(t[13]),
			maxHitPoints: px(t[14]),
			placeId: t[15],
			place: t[16],
			state: t[17],
			player: t[18] === "1",
			spouseId: t[19],
			fatherId: t[20],
			motherId: t[21],
			kind: t[22],
			text: t[23]
		}) : t[0] === "SETTLEMENT" && t.length >= 19 ? n.settlements.push({
			id: t[1],
			name: t[2],
			kind: t[3],
			cultureId: t[4],
			culture: t[5],
			ownerClanId: t[6],
			ownerClan: t[7],
			kingdomId: t[8],
			kingdom: t[9],
			prosperity: px(t[10]),
			hearth: px(t[11]),
			loyalty: px(t[12]),
			security: px(t[13]),
			food: px(t[14]),
			garrison: px(t[15]),
			militia: px(t[16]),
			boundId: t[17],
			text: t[18]
		}) : t[0] === "TROOP" && t.length >= 13 && n.troops.push({
			id: t[1],
			name: t[2],
			cultureId: t[3],
			culture: t[4],
			tier: px(t[5]),
			level: px(t[6]),
			formation: t[7],
			mounted: t[8] === "1",
			ranged: t[9] === "1",
			upgradeIds: mx(t[10]),
			skills: mx(t[11]).map((e) => {
				let t = e.indexOf("=");
				return t > 0 ? {
					id: e.slice(0, t),
					value: px(e.slice(t + 1))
				} : {
					id: "",
					value: 0
				};
			}).filter((e) => e.id !== ""),
			itemIds: mx(t[12])
		}));
	}
	return n;
}
function gx(e) {
	let t = fx(e);
	if (!t.includes("COODSZ_END")) return null;
	let n = /* @__PURE__ */ new Set(), r = [];
	for (let e of t) {
		let t = e.split("|");
		t[0] !== "ITEM" || t.length < 13 || !t[1] || !t[2] || n.has(t[1]) || t[3] === "Banner" || t[3] === "Invalid" || t[1].includes("tournament") || /^dummy/i.test(t[2]) || /^dummy/i.test(t[1]) || t[1] === "trash_item" || /^trash item$/i.test(t[2]) || (n.add(t[1]), r.push({
			id: t[1],
			name: t[2],
			type: t[3],
			value: px(t[4]),
			tier: px(t[5]),
			cultureId: t[6],
			culture: t[7],
			civilian: t[8] === "1",
			food: t[9] === "1",
			tradeGood: t[10] === "1",
			weaponClass: t[11],
			weight: Number(t[12]) || 0
		}));
	}
	return r;
}
//#endregion
//#region electron/main/ipc/encyclopediaIpc.ts
var _x = new class {
	world = null;
	items = null;
	work = null;
	deps;
	constructor(e) {
		this.deps = e;
	}
	read(e) {
		if (!this.deps.canSend()) return Promise.resolve(ex("notServing"));
		let t = this.deps.run();
		if (this.world?.run === t && e !== !0) return Promise.resolve({
			ok: !0,
			world: this.world.world,
			run: t
		});
		if (this.work?.run === t && (this.work.refresh || e !== !0)) return this.work.done;
		let n = this.readNow(t).finally(() => {
			this.work?.done === n && (this.work = null);
		});
		return this.work = {
			run: t,
			refresh: e === !0,
			done: n
		}, n;
	}
	async readNow(e) {
		let t = await tx(this.deps, "coodsz.world", "world");
		if (typeof t != "string") return t;
		let n = hx(t);
		if (n === null) return ex("noAnswer");
		let r = this.items?.run === e ? this.items.items : null;
		if (r === null) {
			let t = await tx(this.deps, "coodsz.items", "items");
			r = typeof t == "string" ? gx(t) : null, r !== null && (this.items = {
				run: e,
				items: r
			});
		}
		let i = await tx(this.deps, "coodsz.map parties", "map"), a = {}, o = {};
		if (typeof i == "string") for (let e of My(i)?.kingdoms ?? []) a[e.id] = e.color, o[e.id] = e.color2;
		if (this.deps.run() !== e) return ex("notServing");
		let s = {
			...n,
			items: r ?? [],
			colours: a,
			colours2: o
		};
		return s.kingdoms.length + s.clans.length + s.heroes.length + s.settlements.length + s.troops.length === 0 ? ex("noAnswer") : (this.world = {
			run: e,
			world: s
		}, {
			ok: !0,
			world: s,
			run: e
		});
	}
}({
	canSend: () => {
		let e = X.snapshot().state;
		return i(e) && !e.modTest;
	},
	run: () => {
		let e = X.snapshot().state;
		return e.running ? e.startedAt : null;
	},
	module: Rb((e, t) => X.executeManagedCommand(e, !1, t)),
	toolsOut: () => W.join(K(), "coodsz-tools-out"),
	readText: (e) => $b(e, W.join(K(), "coodsz-tools-out"))
});
function vx() {
	I.handle("encyclopedia:read", (e, t) => _x.read(t));
}
//#endregion
//#region shared/pictures.ts
var yx = [
	"item",
	"troop",
	"lord"
], bx = "/singleplayer _MODULES_*Native*SandBoxCore*Sandbox*CoodszImageExporter*_MODULES_", xx = "export-done.txt", Sx = {
	notWindows: "cheat.pictures.notWindows",
	payloadMissing: "cheat.pictures.payloadMissing",
	gameMissing: "cheat.pictures.gameMissing",
	gameOpen: "cheat.pictures.gameOpen",
	running: "cheat.pictures.running"
};
function Cx(e) {
	return e.running ? "running" : e.windows ? e.payload ? e.game ? e.gameOpen ? "gameOpen" : null : "gameMissing" : "payloadMissing" : "notWindows";
}
function wx(e) {
	return typeof e == "string" && /^[A-Za-z0-9_.-]{1,96}$/.test(e) && !/^\.+$/.test(e) && !/^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$/i.test(e);
}
function Tx(e) {
	return typeof e == "string" && yx.includes(e);
}
function Ex(e) {
	return e.split(/\r?\n/).some((e) => /^"(Bannerlord|Bannerlord\.Native)\.exe",/i.test(e.trim()));
}
//#endregion
//#region electron/main/services/pictureService.ts
var Dx = "CoodszImageExporter", Ox = "coodsz-manager-build.txt";
function kx(e) {
	return W.join(e, "ClientModules", Dx);
}
function Ax(e) {
	return W.join(e, "Coodsz", "images");
}
function jx(e) {
	return W.join(e, "bin", "Win64_Shipping_Client", "Bannerlord.exe");
}
var Mx = (e) => L(e).catch(() => null);
async function Nx(e) {
	let t = await Mx(e);
	return t !== null && t.isDirectory() && !t.isSymbolicLink();
}
function Px(e, t) {
	return W.dirname(W.dirname(W.resolve(t))) === W.resolve(e);
}
async function Fx(e, t, n) {
	if (!Px(e, t)) throw Error("not a folder of the picture store");
	if (await R(e, { recursive: !0 }), !await Nx(e) || (await R(W.dirname(t), { recursive: !0 }), !await Nx(W.dirname(t)))) throw Error("not a real folder");
	await n();
}
async function Ix(e, t) {
	Px(e, t) && await Nx(e) && await Nx(W.dirname(t)) && (await Mx(t))?.isFile() && await H(t, { force: !0 });
}
async function Lx(e, t = "") {
	let n = [];
	for (let r of await B(W.join(e, t), { withFileTypes: !0 })) {
		let i = W.join(t, r.name);
		r.isSymbolicLink() || (r.isDirectory() ? n.push(...await Lx(e, i)) : r.isFile() && n.push(i));
	}
	return n;
}
var Rx = class {
	running = !1;
	starting = !1;
	lastRun = null;
	ended = Promise.resolve();
	deps;
	constructor(e) {
		this.deps = e;
	}
	get store() {
		return Ax(this.deps.appData);
	}
	async count(e) {
		let t = W.join(this.store, e);
		if (!await Nx(t)) return {
			count: 0,
			ids: []
		};
		let n = (await B(t, { withFileTypes: !0 }).catch(() => [])).filter((e) => e.isFile() && e.name.toLowerCase().endsWith(".png")).map((e) => e.name.slice(0, -4)).sort();
		return {
			count: n.length,
			ids: n.filter(wx).slice(0, 3)
		};
	}
	async payload() {
		let e = await this.deps.serverRoot().catch(() => null);
		if (!e) return null;
		let t = kx(e);
		return (await Mx(W.join(t, "SubModule.xml")))?.isFile() && await Nx(t) ? t : null;
	}
	async game() {
		let e = await this.deps.gameRoot().catch(() => null), t = e ? await Mx(jx(e)) : null;
		return e && t?.isFile() ? e : null;
	}
	async gameOpen() {
		return Ex(await this.deps.tasklist().catch(() => ""));
	}
	async status() {
		!this.running && !this.starting && await this.cleanUpLeftover().catch(() => void 0);
		let [e, t, n, r] = await Promise.all([
			this.count("item"),
			this.count("troop"),
			this.count("lord"),
			Mx(W.join(this.store, xx))
		]), i = [...e.ids.map((e) => ({
			kind: "item",
			id: e
		})), ...t.ids.map((e) => ({
			kind: "troop",
			id: e
		}))], a = this.deps.windows, [o, s, c] = a && !this.running ? await Promise.all([
			this.payload(),
			this.game(),
			this.gameOpen()
		]) : [
			null,
			null,
			!1
		], l = Cx({
			windows: a,
			payload: o !== null,
			game: s !== null,
			gameOpen: c,
			running: this.running
		});
		return {
			items: e.count,
			troops: t.count,
			lords: n.count,
			sample: i,
			finished: r?.isFile() ?? !1,
			running: this.running,
			problem: l,
			lastRun: this.lastRun
		};
	}
	moduleFolder(e) {
		return W.join(e, "Modules", Dx);
	}
	async removeModule(e) {
		let t = this.moduleFolder(e);
		return await Mx(t) === null ? !0 : !await Nx(t) || !(await Mx(W.join(t, "coodsz-manager-build.txt")))?.isFile() ? !1 : (await H(t, {
			recursive: !0,
			force: !0
		}), !0);
	}
	async cleanUpLeftover() {
		let e = await z(this.deps.markerFile, "utf8").catch(() => null);
		if (e === null) return;
		let t;
		try {
			t = JSON.parse(e);
		} catch {
			t = null;
		}
		await this.gameOpen() || t && typeof t.gameRoot == "string" && (await Mx(jx(t.gameRoot)))?.isFile() && await this.removeModule(t.gameRoot).catch(() => null) === null || await H(this.deps.markerFile, { force: !0 });
	}
	async build(e) {
		if (this.starting || this.running) throw Error(G(Sx.running));
		this.starting = !0;
		try {
			return await this.startBuild(e);
		} finally {
			this.starting = !1;
		}
	}
	async startBuild(e) {
		let t = await this.status();
		if (t.problem) throw Error(G(Sx[t.problem]));
		let n = await this.payload(), r = await this.game();
		this.running = !0, this.lastRun = null;
		try {
			if (!await this.removeModule(r)) throw Error(G("cheat.pictures.moduleTaken"));
			let t = this.store;
			if (await R(t, { recursive: !0 }), !await Nx(t)) throw Error(G("cheat.pictures.storeLink"));
			if (await H(W.join(t, xx), { force: !0 }), e === !0) for (let e of yx) {
				let n = W.join(t, e);
				await Nx(n) && await H(n, {
					recursive: !0,
					force: !0
				});
			}
			await Rt(this.deps.markerFile, JSON.stringify({ gameRoot: r }));
			let i = this.moduleFolder(r);
			await R(i), await Rt(W.join(i, Ox), "Made by the server manager's Build pictures, which removes this folder.\r\n", { flag: "wx" });
			for (let e of await Lx(n)) await R(W.dirname(W.join(i, e)), { recursive: !0 }), await jt(W.join(n, e), W.join(i, e));
			let a = this.deps.start(jx(r), bx, {
				cwd: W.dirname(jx(r)),
				env: {
					COODSZ_EXPORT_AUTOSTART: "1",
					COODSZ_EXPORT_ROOT: t
				}
			});
			this.ended = a.catch(() => null).then(() => this.finish(r));
		} catch (e) {
			throw await this.finish(r, !0), e;
		}
		return this.status();
	}
	async finish(e, t = !1) {
		await this.removeModule(e).catch(() => null) !== null && await H(this.deps.markerFile, { force: !0 }).catch(() => void 0);
		let n = (await Mx(W.join(this.store, "export-done.txt")))?.isFile() ?? !1;
		this.lastRun = t ? "failed" : n ? "done" : "closedEarly", this.running = !1;
	}
	async find(e, t) {
		if (!Tx(e) || !wx(t)) return null;
		let n = await zx(this.store, e, `${t}.png`, 4194304);
		return n ? `data:image/png;base64,${Buffer.from(n).toString("base64")}` : null;
	}
};
async function zx(e, t, n, r) {
	let i = W.join(e, t), a = W.join(i, n);
	if (W.dirname(i) !== e || W.dirname(a) !== i || !await Nx(e) || !await Nx(i)) return null;
	let o = await Mx(a);
	if (!o?.isFile() || o.size > r) return null;
	let s = await z(a).catch(() => null);
	return s ? new Uint8Array(s) : null;
}
//#endregion
//#region shared/drawnPictures.ts
var Bx = [
	"OneHanded",
	"TwoHanded",
	"Polearm",
	"Bow",
	"Crossbow",
	"Throwing",
	"Riding",
	"Athletics",
	"Crafting",
	"Scouting",
	"Tactics",
	"Roguery",
	"Charm",
	"Leadership",
	"Trade",
	"Steward",
	"Medicine",
	"Engineering"
], Vx = (e) => Bx.includes(e), Hx = ["static0.fextralifeimages.com", "static.wikia.nocookie.net"], Ux = (e) => `https://static0.fextralifeimages.com/file/mountandblade2bannerlord/${e}-mount-%26-blade-2-bannerlord-wiki-guide.png`, Wx = {
	OneHanded: "9/94/1-handed",
	TwoHanded: "2/2e/2-handed",
	Polearm: "d/d5/Polearm",
	Bow: "5/53/Bow",
	Crossbow: "8/8e/Crossbow",
	Throwing: "d/db/Throwing",
	Riding: "6/67/Riding",
	Athletics: "1/14/Athletic",
	Crafting: "a/a4/Smithing",
	Scouting: "7/7e/Scouting",
	Tactics: "e/e8/Tactics",
	Roguery: "a/aa/Roguery",
	Charm: "6/66/Charm",
	Leadership: "f/f6/Leadership",
	Trade: "4/46/Trade",
	Steward: "e/ef/Steward",
	Medicine: "d/d0/Medicine",
	Engineering: "c/c6/Engineering"
}, Gx = "https://static.wikia.nocookie.net/mountandblade/images/1/1d/Calradia_Bannerlord_Lite.png/revision/latest?cb=20241114220941&format=original", Kx = "calradia.png", qx = [...Object.entries(Wx).map(([e, t]) => ({
	folder: "skill",
	file: `${e}.png`,
	url: Ux(t),
	maxBytes: 524288
})), {
	folder: "map",
	file: Kx,
	url: Gx,
	maxBytes: 12582912
}];
function Jx(e) {
	let t;
	try {
		t = new URL(e);
	} catch {
		return !1;
	}
	return t.protocol === "https:" && Hx.includes(t.hostname) && t.port === "" && t.username === "" && t.password === "" && qx.some((t) => t.url === e);
}
var Yx = (e) => e.length > 8 && [
	137,
	80,
	78,
	71,
	13,
	10,
	26,
	10
].every((t, n) => e[n] === t), Xx = class extends Error {}, Zx = class {
	busy = null;
	deps;
	constructor(e) {
		this.deps = e;
	}
	file(e) {
		return W.join(W.resolve(this.deps.root()), e.folder, e.file);
	}
	async status() {
		let e = 0, t = !1;
		for (let n of qx) await this.deps.exists(this.file(n)).catch(() => !1) && (n.folder === "skill" ? e++ : t = !0);
		return {
			skills: e,
			map: t
		};
	}
	async download(e) {
		if (!Jx(e.url)) return null;
		let t = await this.deps.fetch(e.url, {
			redirect: "manual",
			signal: AbortSignal.timeout(this.deps.timeoutMs ?? 3e4),
			headers: { "User-Agent": "BannerlordCoopServerManager" }
		});
		if (t.status !== 200 || t.body === null || !(t.headers.get("content-type") ?? "").toLowerCase().startsWith("image/png") || Number(t.headers.get("content-length") ?? "0") > e.maxBytes) return null;
		let n = [], r = 0;
		try {
			for await (let i of t.body) {
				if (r += i.byteLength, r > e.maxBytes) throw new Xx();
				n.push(i);
			}
		} catch (e) {
			if (e instanceof Xx) return null;
			throw e;
		}
		let i = new Uint8Array(r), a = 0;
		for (let e of n) i.set(e, a), a += e.byteLength;
		return Yx(i) ? i : null;
	}
	get() {
		return this.busy ??= (async () => {
			let e = 0;
			for (let t of qx) {
				let n = this.file(t);
				if (await this.deps.exists(n).catch(() => !1)) {
					e++;
					continue;
				}
				let r = await this.download(t).catch(() => null);
				r !== null && await this.deps.write(n, r).then(() => {
					e++;
				}, () => void 0);
			}
			return {
				got: e,
				total: qx.length,
				status: await this.status()
			};
		})().finally(() => {
			this.busy = null;
		}), this.busy;
	}
	async remove() {
		for (let e of qx) await this.deps.remove(this.file(e)).catch(() => void 0);
		return this.status();
	}
	async picture(e) {
		let t = e === "map" ? qx.find((e) => e.file === Kx) : typeof e == "string" && Vx(e) ? qx.find((t) => t.folder === "skill" && t.file === `${e}.png`) : void 0;
		if (!t) return null;
		let n = await this.deps.read(t.folder, t.file, t.maxBytes).catch(() => null);
		return n && Yx(n) ? `data:image/png;base64,${Buffer.from(n).toString("base64")}` : null;
	}
}, Qx = () => Ax(F.getPath("appData")), $x = new Zx({
	root: Qx,
	fetch: async (e, t) => {
		let n = await fetch(e, t);
		return {
			status: n.status,
			headers: n.headers,
			body: n.body ? sn.fromWeb(n.body) : null
		};
	},
	write: (e, t) => Fx(Qx(), e, () => ar(e, t)),
	read: (e, t, n) => zx(W.resolve(Qx()), e, t, n),
	exists: (e) => kt(e).then(() => !0, () => !1),
	remove: (e) => Ix(Qx(), e)
});
function eS() {
	I.handle("wikiPictures:status", () => $x.status()), I.handle("wikiPictures:get", () => $x.get()), I.handle("wikiPictures:remove", () => $x.remove()), I.handle("wikiPictures:picture", (e, t) => $x.picture(t));
}
//#endregion
//#region electron/main/ipc/picturesIpc.ts
var tS = new Rx({
	windows: process.platform === "win32",
	appData: F.getPath("appData"),
	serverRoot: async () => W.dirname(await Bi()),
	gameRoot: async () => {
		let { game: e } = await qu();
		return e[0] ? W.dirname(e[0]) : null;
	},
	tasklist: () => new Promise((e) => {
		Vt(W.join(process.env.SystemRoot ?? "C:\\Windows", "System32", "tasklist.exe"), [
			"/FO",
			"CSV",
			"/NH"
		], {
			windowsHide: !0,
			timeout: 1e4
		}, (t, n) => e(t ? "" : n));
	}),
	start: (e, t, n) => new Promise((r, i) => {
		let a = Ht(e, t.split(" "), {
			cwd: n.cwd,
			env: {
				...process.env,
				...n.env
			},
			windowsVerbatimArguments: !0,
			stdio: "ignore"
		});
		a.once("error", i), a.once("exit", (e) => r(e));
	}),
	markerFile: W.join(F.getPath("userData"), "picture-build.json")
});
function nS() {
	tS.cleanUpLeftover().catch(() => void 0), I.handle("pictures:status", () => tS.status()), I.handle("pictures:build", (e, t) => tS.build(t)), I.handle("pictures:find", (e, t, n) => tS.find(t, n));
}
//#endregion
//#region shared/modTest.ts
var rS = "modtest-";
function iS(e = Math.random) {
	return rS + Math.floor(e() * 4294967296).toString(16).padStart(8, "0").slice(-8);
}
function aS(e) {
	return RegExp(`^${rS}[0-9a-f]{8}$`).test(e);
}
function oS(e, t) {
	let n = (t) => e.find((e) => k(e.id, t)), i = (e) => d(e) || r(e) || l(e) || Ne(e) !== null, a = [];
	for (let r of e) {
		if (i(r.id) || ne(r.id) || a.some((e) => k(e.id, r.id))) continue;
		let e = t(r.id);
		if (e === "Works") continue;
		let o = [], s = !1, c = (e) => {
			for (let t of e.requirements) {
				if (t.optional || (ne(t.id) && (s = !0), i(t.id) || k(t.id, r.id) || o.some((e) => k(e, t.id)))) continue;
				let e = n(t.id);
				e && (o.push(e.id), c(e));
			}
		};
		c(r), !s && a.push({
			id: r.id,
			name: r.name || r.id,
			version: r.version,
			status: e,
			picked: e !== "Broken",
			needs: o
		});
	}
	return a.sort((e, t) => e.name.localeCompare(t.name, void 0, { sensitivity: "base" }));
}
function sS(e, t) {
	let n = y.filter((e) => Ce(t, e) !== void 0);
	return D([
		...n,
		...e.needs,
		e.id
	], t);
}
var cS = {
	totalMilliseconds: 18e5,
	quietMilliseconds: 6e5
};
function lS(e, t = cS) {
	return e.running && e.phase === "serving" ? { passed: !0 } : e.running ? e.phase === "fatal" ? {
		passed: !1,
		why: "fatal"
	} : e.now - e.lastOutputAt >= t.quietMilliseconds ? {
		passed: !1,
		why: "quiet"
	} : e.now - e.startedAt >= t.totalMilliseconds ? {
		passed: !1,
		why: "total"
	} : null : {
		passed: !1,
		why: "exit",
		exitCode: e.exitCode
	};
}
function uS(e, t) {
	return [t, ...e.filter((e) => !(k(e.id, t.id) && e.version === t.version))].slice(0, 200);
}
function dS(e) {
	try {
		let t = JSON.parse(e);
		return Array.isArray(t) ? t.filter((e) => !!e && typeof e == "object" && typeof e.id == "string" && typeof e.version == "string" && typeof e.passed == "boolean" && typeof e.date == "string").map((e) => ({
			id: e.id,
			version: e.version,
			passed: e.passed,
			date: e.date,
			...typeof e.reason == "string" ? { reason: e.reason } : {}
		})) : [];
	} catch {
		return [];
	}
}
//#endregion
//#region electron/main/services/modTestRunner.ts
var fS = ".coodsz-modtest";
async function pS(e, t) {
	await R(W.dirname(e), { recursive: !0 });
	let n = `${e}.tmp`, r = await Pt(n, "w");
	try {
		await r.writeFile(JSON.stringify(t), "utf8"), await r.sync();
	} finally {
		await r.close();
	}
	await jt(e, `${e}.bak`).catch(async (t) => {
		if (t.code !== "ENOENT") throw t;
		await H(`${e}.bak`, { force: !0 });
	}), await V(n, e);
}
async function mS(e) {
	try {
		let t = JSON.parse(await z(e, "utf8"));
		return t && Array.isArray(t.files) && Array.isArray(t.copies) && Array.isArray(t.saves) ? t : null;
	} catch {
		return null;
	}
}
async function hS(e) {
	return Promise.all(e.map(async (e) => {
		try {
			return {
				path: e,
				data: (await z(e)).toString("base64")
			};
		} catch (t) {
			if (t.code === "ENOENT") return {
				path: e,
				data: null
			};
			throw Error(`${W.basename(e)}: ${t instanceof Error ? t.message : String(t)}`, { cause: t });
		}
	}));
}
function gS(e, t) {
	let n = (e) => process.platform === "win32" ? W.resolve(e).toLowerCase() : W.resolve(e);
	return n(e) === n(t);
}
var _S = [
	".sav",
	".json",
	".sav.partial",
	".backup1.sav",
	".backup1.json",
	".backup2.sav",
	".backup2.json"
], vS = ".autosave-transaction";
async function yS(e, t, n, r = async () => !0) {
	if (!aS(n)) return;
	let i = async (e, t) => {
		let n = await L(e).catch(() => null);
		!n || n.isSymbolicLink() || (t ? !n.isDirectory() : !n.isFile()) || await r() && await H(e, {
			recursive: t,
			force: !0
		});
	};
	for (let t of _S) await i(W.join(e, n + t), !1);
	await i(W.join(e, n + vS), !0), await i(W.join(t, n), !0);
}
async function bS(e, t, n) {
	let r = /* @__PURE__ */ new Set();
	for (let t of await B(e).catch(() => [])) {
		let e = [..._S, vS].find((e) => t.endsWith(e) && aS(t.slice(0, -e.length)));
		e && r.add(t.slice(0, -e.length));
	}
	for (let e of await B(t).catch(() => [])) aS(e) && r.add(e);
	for (let i of r) await yS(e, t, i, n).catch(() => void 0);
}
async function xS(e, t) {
	if (!await L(e).then(() => !0, () => !1)) return [];
	let n = await mS(e), r = n ?? await mS(`${e}.bak`);
	if (!r) return ["The note of an unfinished test could not be read, so nothing was put back and starts stay off"];
	if (n === null && t.modulesDirectory !== null) {
		let e = t.modulesDirectory, n = await B(e, { withFileTypes: !0 }).catch(() => []);
		r.copies = [...r.copies, ...n.filter((e) => e.isDirectory() && !e.isSymbolicLink()).map((t) => W.join(e, t.name)).filter((e) => !r.copies.some((t) => typeof t == "string" && gS(t, e)))];
	}
	let i = [], a = [], o = (e) => e instanceof Error ? e.message : String(e);
	for (let e of r.files) {
		let n = e && typeof e.path == "string" && (e.data === null || typeof e.data == "string") ? t.keptPaths.find((t) => gS(t, e.path)) : void 0;
		if (n === void 0) {
			a.push(`${typeof e?.path == "string" ? W.basename(e.path) : "?"}: not a file Test mods keeps, left alone`);
			continue;
		}
		if ((await L(n).catch(() => null))?.isSymbolicLink()) {
			i.push(`${W.basename(n)}: a link now, left alone`);
			continue;
		}
		try {
			e.data === null ? await Lt(n).catch((e) => {
				if (e.code !== "ENOENT") throw e;
			}) : await Rt(n, Buffer.from(e.data, "base64"));
		} catch (e) {
			i.push(`${W.basename(n)}: ${o(e)}`);
		}
	}
	for (let e of r.copies) {
		let n = typeof e == "string" ? W.basename(e) : "?";
		if (typeof e != "string" || t.modulesDirectory === null || !gS(W.dirname(W.resolve(e)), t.modulesDirectory) || n === "." || n === "..") {
			a.push(`${n}: not inside the server's Modules folder, left alone`);
			continue;
		}
		try {
			let t = await L(e).catch(() => null);
			if (t === null) continue;
			if (!t.isDirectory()) {
				a.push(`${n}: not a real folder, left alone`);
				continue;
			}
			await L(W.join(e, ".coodsz-modtest")).then((e) => e.isFile(), () => !1) && await H(e, {
				recursive: !0,
				force: !0
			});
		} catch (e) {
			i.push(`${n}: ${o(e)}`);
		}
	}
	(!gS(r.savesDirectory ?? "", t.savesDirectory) || !gS(r.backupsDirectory ?? "", t.backupsDirectory)) && a.push("the saves folders the note named are not this server's, so only this server's were cleaned");
	for (let e of r.saves) typeof e == "string" && await yS(t.savesDirectory, t.backupsDirectory, e).catch((t) => i.push(`${e}: ${o(t)}`));
	return i.length === 0 && (await Lt(e).catch((t) => {
		t.code !== "ENOENT" && i.push(`${W.basename(e)}: ${o(t)}`);
	}), i.length === 0 && await H(`${e}.bak`, { force: !0 }).catch(() => void 0)), [...i, ...a];
}
function SS(e, t, n) {
	if (e.why === "fatal") return t("modTest.reasonFatal");
	if (e.why === "quiet") return t("modTest.reasonQuiet");
	if (e.why === "total") return t("modTest.reasonTotal");
	let r = n(e.exitCode ?? null);
	return r ? t("modTest.reasonExitHelp", { help: r }) : t("modTest.reasonExit", { code: e.exitCode ?? "?" });
}
var CS = class {
	state;
	stopAsked = !1;
	deps;
	crash;
	constructor(e, t) {
		this.deps = e, this.crash = t, this.state = {
			running: !1,
			stopping: !1,
			rows: [],
			done: 0,
			total: 0,
			finished: !1,
			stopped: !1,
			restored: !0
		};
	}
	snapshot() {
		return this.state;
	}
	stop() {
		this.state.running && !this.stopAsked && (this.stopAsked = !0, this.set({ stopping: !0 }));
	}
	dismiss() {
		!this.state.running && this.state.finished && this.set({
			finished: !1,
			stopped: !1,
			rows: [],
			done: 0,
			total: 0,
			problem: void 0
		});
	}
	restoreOutcome(e, t = !1) {
		this.state.running || (e.length > 0 ? this.set({
			restored: !1,
			restoreProblem: e.join("; "),
			stuck: t
		}) : (!this.state.restored || this.state.stuck) && this.set({
			restored: !0,
			restoreProblem: void 0,
			stuck: !1
		}));
	}
	markerLeft() {
		return L(this.deps.markerPath).then(() => !0, (e) => e.code !== "ENOENT");
	}
	restoring = null;
	restoreUnfinished() {
		return this.state.running ? Promise.resolve([]) : (this.restoring ??= this.markerLeft().then(async (e) => {
			e && await this.deps.endLeftovers?.().catch(() => void 0);
		}).then(() => this.restoreScope()).then((e) => (this.deps.restore ?? xS)(this.deps.markerPath, e)).catch((e) => [e instanceof Error ? e.message : String(e)]).then(async (e) => {
			let t = await this.markerLeft(), n = async () => !this.state.running && !await this.markerLeft();
			return await n() && await bS(this.deps.savesDirectory, this.deps.backupsDirectory, n), this.restoreOutcome(e, t), e;
		}).finally(() => {
			this.restoring = null;
		}), this.restoring);
	}
	async startAllowed() {
		return this.state.running ? !0 : (await this.restoreUnfinished(), !await this.markerLeft());
	}
	async forgetUnfinished() {
		if (this.state.running) return;
		await this.restoring;
		let e = new Date(this.deps.now()).toISOString().replace(/[:.]/g, "-");
		await V(this.deps.markerPath, `${this.deps.markerPath}.forgotten-${e}`).catch((e) => {
			if (e.code !== "ENOENT") throw e;
		}), this.set({
			restored: !0,
			restoreProblem: void 0,
			stuck: !1
		});
	}
	async restoreScope() {
		let { deps: e } = this;
		return {
			keptPaths: await e.keptPaths(),
			modulesDirectory: await e.modulesDirectory().catch(() => null),
			savesDirectory: e.savesDirectory,
			backupsDirectory: e.backupsDirectory
		};
	}
	set(e) {
		this.state = {
			...this.state,
			...e
		}, this.deps.emit(this.state);
	}
	setRow(e, t) {
		this.set({ rows: this.state.rows.map((n) => n.id === e ? {
			...n,
			...t
		} : n) });
	}
	async run(e) {
		let { deps: t } = this;
		this.stopAsked = !1, this.set({
			running: !0,
			stopping: !1,
			finished: !1,
			stopped: !1,
			restored: !1,
			restoreProblem: void 0,
			problem: void 0,
			done: 0,
			total: e.length,
			rows: e.map((e) => ({
				id: e.id,
				name: e.name,
				version: e.version,
				state: "waiting",
				seconds: 0
			}))
		});
		let n = !1;
		try {
			let r;
			try {
				r = {
					files: await hS(await t.keptPaths()),
					copies: [],
					saves: [],
					savesDirectory: t.savesDirectory,
					backupsDirectory: t.backupsDirectory
				}, await pS(t.markerPath, r);
			} catch (e) {
				throw Error(t.t("modTest.keepFailed", { error: e instanceof Error ? e.message : String(e) }), { cause: e });
			}
			t.server.begin(() => this.stop()), n = !0;
			for (let n of e) {
				if (this.stopAsked) break;
				t.server.progress(this.state.done, this.state.total), await this.runOne(n, r), this.set({ done: this.state.done + 1 });
			}
		} catch (e) {
			this.set({ problem: e instanceof Error ? e.message : String(e) });
		} finally {
			let e = await this.restoreScope().then((e) => xS(t.markerPath, e)).catch((e) => [e instanceof Error ? e.message : String(e)]);
			n && t.server.end();
			let r = await this.markerLeft();
			this.set({
				running: !1,
				stopping: !1,
				finished: !0,
				stopped: this.stopAsked,
				restored: e.length === 0 && !r,
				stuck: r,
				...e.length > 0 ? { restoreProblem: e.join("; ") } : {}
			});
		}
		return this.state;
	}
	async runOne(e, t) {
		let { deps: n } = this, r = n.now();
		this.setRow(e.id, {
			state: "testing",
			startedAt: r,
			seconds: 0
		});
		let i = async (t) => {
			this.setRow(e.id, {
				state: "failed",
				reason: t,
				seconds: Math.round((n.now() - r) / 1e3)
			}), await n.record({
				id: e.id,
				version: e.version,
				passed: !1,
				date: new Date(n.now()).toISOString().slice(0, 10),
				reason: t
			}).catch(() => void 0);
		};
		try {
			let a = await n.modulesDirectory(), o = await n.installed(a), s = [...e.needs, e.id].filter((e) => !Ce(o, e)), c = [];
			for (let e of s) {
				let t = n.pcFolder(e);
				if (!t) return await i(n.t("modTest.reasonMissing", { name: e }));
				c.push(t);
			}
			if (c.length > 0) {
				let e = await n.copyIn(c, a);
				for (let n of e.added) {
					let e = W.join(a, n);
					await Rt(W.join(e, fS), "A Coodsz manager test copy; it goes when the test ends.", "utf8"), t.copies.push(e);
				}
				await pS(n.markerPath, t), o = await n.installed(a);
			}
			let l = sS(e, o), u = T(l, o, await n.warSails(), n.t).filter((t) => [...e.needs, e.id].some((e) => k(e, t.modId)));
			if (u.length > 0) return await i(u[0].message);
			await n.writeModules(l, a);
			let d = iS(n.random);
			t.saves.push(d), await pS(n.markerPath, t), await n.createWorld(d), await n.setSaveName(d), await n.server.launch();
			let f = null;
			for (; !f && !this.stopAsked;) await n.sleep(n.pollMilliseconds ?? 2e3), f = lS({
				...n.server.watch(),
				now: n.now()
			}), this.setRow(e.id, { seconds: Math.round((n.now() - r) / 1e3) });
			if (await n.server.stop(), await yS(n.savesDirectory, n.backupsDirectory, d), this.stopAsked && !f) {
				this.setRow(e.id, {
					state: "waiting",
					startedAt: void 0,
					seconds: 0
				});
				return;
			}
			f?.passed ? (this.setRow(e.id, {
				state: "passed",
				seconds: Math.round((n.now() - r) / 1e3)
			}), await n.record({
				id: e.id,
				version: e.version,
				passed: !0,
				date: new Date(n.now()).toISOString().slice(0, 10)
			}).catch(() => void 0)) : f && await i(SS(f, n.t, this.crash));
		} catch (e) {
			await n.server.stop().catch(() => void 0), await i(n.t("modTest.reasonNoStart", { error: e instanceof Error ? e.message : String(e) }));
		}
	}
}, wS = () => W.join(F.getPath("userData"), "modtest-restore.json"), TS = () => W.join(F.getPath("userData"), "modtest-results.json");
async function ES() {
	let e = _r();
	return [
		e,
		W.join(W.dirname(e), "coodsz-modules-added.txt"),
		W.join(F.getPath("userData"), "setups.json"),
		W.join(await fr(), "mod-config.json"),
		W.join(F.getPath("userData"), "save-settings.json")
	];
}
var DS = /* @__PURE__ */ new Map();
async function OS() {
	let e = await J().catch(() => null), t = e ? await so(e).catch(() => []) : [], n = await Ju().catch(() => []);
	DS = new Map(n.map((e) => [e.id.toLowerCase(), e.folder]));
	let r = await Promise.all(n.map(async (e) => {
		let t = await ha(W.join(e.folder, "SubModule.xml")).catch(() => "");
		return {
			id: e.id,
			name: e.name,
			version: e.version,
			requirements: xa(t)?.requirements ?? []
		};
	})), i = t.filter((e) => !e.installError).map((e) => ({
		id: e.id,
		name: e.name,
		version: e.version,
		requirements: e.requirements
	})), a = (await fc().catch(() => null))?.entries ?? [];
	return oS([...i, ...r], (e) => a.length > 0 ? Yi(a, e)?.status ?? "Unknown" : null);
}
function kS(e) {
	for (let t of xt.getAllWindows()) t.webContents.send("modTest:state", e);
}
async function AS(e) {
	let t = dS(await z(TS(), "utf8").catch(() => "[]"));
	await Rt(TS(), JSON.stringify(uS(t, e), null, 2), "utf8");
}
async function jS() {
	return dS(await z(TS(), "utf8").catch(() => "[]"));
}
var MS = G, NS = new CS({
	markerPath: wS(),
	get savesDirectory() {
		return Wf().saves;
	},
	get backupsDirectory() {
		return Wf().backups;
	},
	keptPaths: ES,
	modulesDirectory: J,
	installed: so,
	pcFolder: (e) => DS.get(e.toLowerCase()) ?? null,
	copyIn: ja,
	warSails: uu,
	writeModules: (e, t) => co(e, t, Er),
	createWorld: Gf,
	setSaveName: Cr,
	server: {
		begin: (e) => X.beginModTest(e),
		end: () => X.endModTest(),
		progress: (e, t) => X.modTestProgress(e, t),
		launch: () => X.launchModTest(),
		stop: () => X.stopModTestRun(),
		watch: () => X.modTestWatch()
	},
	now: () => Date.now(),
	sleep: (e) => new Promise((t) => setTimeout(t, e)),
	t: MS,
	record: AS,
	emit: kS,
	endLeftovers: () => X.endLeftoverEngine()
}, (e) => {
	let t = rt(e);
	return t ? G(t.title) : null;
});
function PS() {
	return NS.snapshot();
}
function FS() {
	NS.dismiss();
}
function IS() {
	return NS.restoreUnfinished();
}
async function LS() {
	return await NS.restoreUnfinished(), NS.snapshot();
}
async function RS() {
	return await NS.forgetUnfinished(), NS.snapshot();
}
X.setStartGate(() => NS.startAllowed());
async function zS(e) {
	if (!Array.isArray(e) || !e.every((e) => typeof e == "string")) throw Error(G("errors.requestInvalid", { request: "mod-test" }));
	return X.exclusive(async () => {
		let t = X.snapshot().state;
		if (t.running || t.restarting || t.externalServer || X.modTestActive() || NS.snapshot().running) throw Error(G("modTest.stopFirst"));
		let n = X.reserveModTest();
		try {
			if (!await NS.startAllowed()) throw Error(G("modTest.restoreFirst"));
			let t = await Bi();
			if (!await ko(xr(), W.dirname(t))) throw Error(G("modTest.eulaFirst"));
			if ((await Tr())?.fullOrder) throw Error(G("modTest.fullOrderOff"));
			let r = await OS(), i = e.flatMap((e) => r.filter((t) => t.id.toLowerCase() === e.toLowerCase()));
			if (i.length === 0) throw Error(G("modTest.nonePicked"));
			return NS.run(i).finally(n), NS.snapshot();
		} catch (e) {
			throw n(), e;
		}
	});
}
function BS() {
	NS.stop();
}
//#endregion
//#region electron/main/ipc/modTestIpc.ts
function VS() {
	I.handle("modTest:candidates", async () => OS()), I.handle("modTest:start", async (e, t) => zS(t)), I.handle("modTest:stop", async () => {
		BS();
	}), I.handle("modTest:dismiss", async () => {
		FS();
	}), I.handle("modTest:retryRestore", async () => LS()), I.handle("modTest:forget", async () => RS()), I.handle("modTest:state", async () => PS()), I.handle("modTest:results", async () => jS());
}
//#endregion
//#region electron/main/services/trayNotice.ts
function HS(e) {
	let t = null;
	return () => t ??= (async () => {
		await e.wasShown() || (e.show(), await e.markShown());
	})().catch((e) => {
		console.error("Tray notice failed:", e);
	});
}
//#endregion
//#region electron/main/index.ts
var US = F.requestSingleInstanceLock();
US || F.quit();
var WS = W.dirname(zt(import.meta.url)), GS = W.join(F.getAppPath(), "resources", "coopicon.ico"), KS = null, qS = null, JS = !1, YS = !1, XS = !1, ZS = !1, QS = !1, $S = null, eC = null;
async function tC() {
	try {
		let e = JSON.parse(await z(W.join(F.getPath("userData"), "launcher-window.json"), "utf8"));
		if (![
			e.x,
			e.y,
			e.width,
			e.height
		].every((e) => typeof e == "number" && Number.isInteger(e))) return null;
		let t = e;
		return t.width < 1100 || t.height < 700 ? null : Dt.getAllDisplays().some((e) => {
			let n = e.workArea;
			return t.x < n.x + n.width - 100 && t.x + t.width > n.x + 100 && t.y < n.y + n.height - 100 && t.y + t.height > n.y + 100;
		}) ? t : null;
	} catch {
		return null;
	}
}
function nC() {
	if (!KS) {
		sC();
		return;
	}
	KS.isMinimized() && KS.restore(), KS.show(), KS.focus();
}
function rC() {
	if (qS) return;
	let e = Tt.createFromPath(GS);
	qS = new Ct(e.isEmpty() ? Tt.createFromPath(W.join(F.getAppPath(), "resources", "cooplogo.png")) : e), iC(qS), qS.on("double-click", nC);
}
function iC(e) {
	e.setToolTip(G("app.name")), e.setContextMenu(St.buildFromTemplate([
		{
			label: G("tray.open"),
			click: nC
		},
		{ type: "separator" },
		{
			label: G("tray.exit"),
			click: () => {
				JS = !0, F.quit();
			}
		}
	]));
}
var aC = HS({
	wasShown: $o,
	markShown: es,
	show: () => qS?.displayBalloon({
		title: G("app.name"),
		content: G("tray.stillRunning"),
		iconType: "info"
	})
});
function oC(e) {
	rC(), e.hide(), aC();
}
async function sC() {
	let e = lC;
	try {
		e = (await Zo()).settings;
	} catch (e) {
		console.error("Could not load launcher preferences:", e);
	}
	let t = e.rememberWindowSize ? await tC() : null;
	if (KS && !KS.isDestroyed()) return;
	KS = new xt({
		width: t?.width ?? 1440,
		height: t?.height ?? 900,
		...t ? {
			x: t.x,
			y: t.y
		} : {},
		minWidth: 1100,
		minHeight: 700,
		frame: !1,
		backgroundColor: uC(e.appearance),
		show: !1,
		title: G("app.name"),
		icon: GS,
		webPreferences: {
			preload: W.join(WS, "index.mjs"),
			contextIsolation: !0,
			nodeIntegration: !1,
			sandbox: !0
		}
	});
	let n = KS;
	n.once("ready-to-show", () => n.show()), n.on("close", (e) => {
		if (!JS && lC.closeToTray) {
			e.preventDefault(), oC(n);
			return;
		}
		ue(X.snapshot().state, {
			quitting: JS,
			keepsRunning: qS !== null || process.platform === "darwin",
			sessionEnding: ZS
		}) && (e.preventDefault(), !XS && (XS = !0, wt.showMessageBox(n, {
			type: "warning",
			title: G("app.name"),
			message: G("status.stopConfirmTitle"),
			detail: G("status.stopConfirmText"),
			buttons: [G("status.stopAndClose"), G("common.cancel")],
			defaultId: 1,
			cancelId: 1,
			noLink: !0
		}).then(({ response: e }) => {
			e !== 0 || n.isDestroyed() || (JS = !0, n.close());
		}).finally(() => {
			XS = !1;
		})));
	}), n.on("query-session-end", () => {
		ZS = !0;
	}), n.on("session-end", () => {
		ZS = !0;
	}), n.on("focus", () => {
		ZS = !1;
	}), n.on("minimize", () => {
		lC.minimizeToTray && oC(n);
	}), cC(n), n.on("resize", () => dC(n)), n.on("move", () => dC(n)), n.on("closed", () => {
		KS = null;
	}), n.webContents.on("will-navigate", (e, t) => {
		ta(t, n.webContents.getURL()) || e.preventDefault();
	}), n.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
	let r = {
		theme: e.appearance.theme,
		cb: e.appearance.colourBlindSafe ? "1" : "0",
		follow: e.appearance.followWindows ? "1" : "0"
	};
	if (process.env.VITE_DEV_SERVER_URL) {
		let e = new URL(process.env.VITE_DEV_SERVER_URL);
		for (let [t, n] of Object.entries(r)) e.searchParams.set(t, n);
		n.loadURL(e.toString());
	} else n.loadFile(W.join(WS, "../dist/index.html"), { query: r });
}
function cC(e) {
	let t = () => X.setTelemetryInterval(Wg), n = () => X.setTelemetryInterval(Gg);
	e.on("show", t), e.on("restore", t), e.on("hide", n), e.on("minimize", n), e.on("closed", n);
}
var lC = {
	minimizeToTray: !0,
	closeToTray: !1,
	rememberWindowSize: !0,
	appearance: Po
};
function uC(e) {
	return Fo[Ro(e, !Et.shouldUseDarkColors)];
}
function dC(e) {
	eC && clearTimeout(eC), eC = setTimeout(() => {
		fC(e);
	}, 400);
}
async function fC(e) {
	if (!(e.isDestroyed() || !lC.rememberWindowSize || e.isMinimized() || e.isMaximized())) try {
		let t = W.join(F.getPath("userData"), "launcher-window.json");
		await R(W.dirname(t), { recursive: !0 }), await Rt(t, JSON.stringify(e.getBounds()), "utf8");
	} catch {}
}
I.handle("external:open", async (e, t) => {
	if (!na(t)) throw Error(G("errors.urlNotAllowed"));
	await Ot.openExternal(t);
}), I.handle("app:set-language", (e, t) => {
	Ln(t) && qS && iC(qS);
}), I.handle("window:minimize", (e) => {
	xt.fromWebContents(e.sender)?.minimize();
}), I.handle("window:toggle-maximize", (e) => {
	let t = xt.fromWebContents(e.sender);
	t && (t.isMaximized() ? t.unmaximize() : t.maximize());
}), I.handle("window:close", (e) => {
	xt.fromWebContents(e.sender)?.close();
}), I.handle("window:is-maximized", (e) => xt.fromWebContents(e.sender)?.isMaximized() ?? !1);
var pC = wp(async () => (await X.writesSettled(), (await X.refresh()).state));
e_(pC), r_();
var mC = () => {
	let e = X.snapshot().state;
	return e.modTest ? {
		...e,
		restarting: !0
	} : e;
};
a_(mC, pC), i_(mC, pC), s_(), c_(), y_(), x_(pC, {
	switched: (e) => {
		X.setupSwitched(e), Wv.refreshAddresses();
	},
	renamed: (e, t) => X.setupRenamed(e, t),
	restartTurnedOff: () => X.cancelCrashRestart(),
	managerValuesChanged: () => {
		X.autoRestartChanged(), Wv.refreshAddresses();
	}
}), E_((e, t) => X.addLauncherLine(e, t)), Gv(), Kv(), ny(), _y(), Dy(), cx(), dx(), vx(), eS(), nS(), VS(), b_((e) => {
	lC = e, Wv.settingsChanged(e.openRouterPort), !e.closeToTray && !e.minimizeToTray && qS && (qS.destroy(), qS = null, xt.getAllWindows().some((e) => e.isVisible()) || nC());
}, (e) => {
	lC = {
		...lC,
		appearance: e
	}, KS?.setBackgroundColor(uC(e));
}), Et.on("updated", () => KS?.setBackgroundColor(uC(lC.appearance))), US && F.on("second-instance", () => {
	F.whenReady().then(nC);
}), F.whenReady().then(() => {
	if (!US) return;
	let e = IS();
	X.holdWritesUntil(e), e.then((e) => {
		e.length > 0 && console.error("Test mods could not put everything back:", e.join("; "));
	}), F.setAppUserModelId("org.bannerlordcoop.dedicatedservermanager"), Zo().then(({ settings: e }) => (lC = e, F.isPackaged && F.setLoginItemSettings({ openAtLogin: e.launchAtStartup }), sC())).catch((e) => {
		console.error("Could not load launcher settings:", e), sC();
	}), F.on("activate", () => {
		xt.getAllWindows().length === 0 && sC();
	});
}), F.on("window-all-closed", () => {
	process.platform !== "darwin" && !qS && F.quit();
});
function hC(e) {
	e.running || e.restarting || (X.off("state", hC), YS = !1, F.quit());
}
F.on("before-quit", (e) => {
	JS = !0, X.cancelCrashRestart();
	let { running: t, stopping: n, restarting: r } = X.snapshot().state;
	if (!t && !r) {
		if (QS) return;
		e.preventDefault(), $S ??= Wv.shutdown().finally(() => {
			QS = !0, F.quit();
		});
		return;
	}
	e.preventDefault(), !YS && (YS = !0, QS = !1, $S = null, X.cancelRestart("restart.managerClosing"), X.on("state", hC), t && !n && X.stop());
});
//#endregion
export {};
