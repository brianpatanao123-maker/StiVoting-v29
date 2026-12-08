// =============================================================
// STI Voting — shared helpers for every page
// =============================================================
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];

const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

const ICONS = {
  ballot: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><rect x="4" y="3" width="16" height="18" rx="3"/><path d="m8.5 12 2.5 2.5 4.5-5"/></svg>',
  check: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>',
  arrow: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14M13 6l6 6-6 6"/></svg>',
  back: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5M11 6l-6 6 6 6"/></svg>',
  user: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="12" cy="8" r="4"/><path d="M4 21c1.5-4 4.5-6 8-6s6.5 2 8 6"/></svg>',
  users: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c1-3.5 3.5-5.5 6.5-5.5s5.5 2 6.5 5.5"/><path d="M16 4.5a3.5 3.5 0 0 1 0 7M18 14.8c2 .7 3.2 2.5 3.8 5.2"/></svg>',
  eye: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12Z"/><circle cx="12" cy="12" r="3"/></svg>',
  eyeOff: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M3 3l18 18M10.6 5.1A10 10 0 0 1 12 5c6.5 0 10 7 10 7a17 17 0 0 1-3.2 4.1M6.6 6.6A17 17 0 0 0 2 12s3.5 7 10 7a9.7 9.7 0 0 0 5.4-1.6M9.9 9.9a3 3 0 0 0 4.2 4.2"/></svg>',
  shield: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 4 6v6c0 4.5 3.4 8 8 9 4.6-1 8-4.5 8-9V6l-8-3Z"/><path d="m9 12 2 2 4-4"/></svg>',
  lock: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/></svg>',
  logout: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3M10 17l5-5-5-5M15 12H3"/></svg>',
  grid: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="3" width="7" height="7" rx="2"/><rect x="14" y="3" width="7" height="7" rx="2"/><rect x="3" y="14" width="7" height="7" rx="2"/><rect x="14" y="14" width="7" height="7" rx="2"/></svg>',
  list: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M9 6h12M9 12h12M9 18h12"/><path d="m3 6 1.5 1.5L7 5M3 12l1.5 1.5L7 11M3 18l1.5 1.5L7 17"/></svg>',
  search: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>',
  download: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 4v11M7 10l5 5 5-5M5 20h14"/></svg>',
  print: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round"><path d="M7 9V3h10v6"/><rect x="3" y="9" width="18" height="8" rx="2"/><path d="M7 14h10v7H7z"/></svg>',
  plus: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"><path d="M12 5v14M5 12h14"/></svg>',
  more: '<svg viewBox="0 0 24 24" fill="currentColor"><circle cx="5" cy="12" r="2"/><circle cx="12" cy="12" r="2"/><circle cx="19" cy="12" r="2"/></svg>',
  close: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M6 6l12 12M18 6 6 18"/></svg>',
  menu: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M4 7h16M4 12h16M4 17h16"/></svg>',
  refresh: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M20 11a8 8 0 0 0-14.6-4.5L4 8M4 4v4h4M4 13a8 8 0 0 0 14.6 4.5L20 16M20 20v-4h-4"/></svg>',
  flag: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 21V4M5 4h11l-2 4 2 4H5"/></svg>',
  edit: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 20h4L19 9l-4-4L4 16v4ZM14 6l4 4"/></svg>',
  trash: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3"/></svg>',
  key: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="8" cy="15" r="4"/><path d="m11 12 9-9M17 6l3 3M15 8l2 2"/></svg>',
  info: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/></svg>',
  copy: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><rect x="9" y="9" width="11" height="11" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h10"/></svg>',
  upload: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 16V4M7 9l5-5 5 5M5 20h14"/></svg>',
};
ICONS.screen = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="3" width="20" height="14" rx="2"/><path d="M8 21h8M12 17v4"/></svg>';
ICONS.home = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 10.5 12 3l9 7.5"/><path d="M5 9.5V21h5v-6h4v6h5V9.5"/></svg>';
ICONS.search = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>';
ICONS.mail = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="5" width="18" height="14" rx="2"/><path d="m3 7 9 6 9-6"/></svg>';
ICONS.clock = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 12a9 9 0 1 0 3-6.7"/><path d="M3 4v4h4"/><path d="M12 7v5l3 2"/></svg>';
ICONS.calendar = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4.5" width="18" height="16" rx="2"/><path d="M3 9.5h18M8 3v3M16 3v3M8 14h3"/></svg>';
ICONS.palette = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3a9 9 0 1 0 0 18c1.1 0 1.7-.9 1.4-1.9-.4-1.2.4-2.1 1.6-2.1H17a4 4 0 0 0 4-4c0-5.5-4-10-9-10z"/><circle cx="7.5" cy="11" r="1.2"/><circle cx="10" cy="7" r="1.2"/><circle cx="15" cy="7.5" r="1.2"/></svg>';
ICONS.panel = '<svg class="p-close" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" fill-rule="evenodd" d="M5 2h14a3 3 0 0 1 3 3v14a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3V5a3 3 0 0 1 3-3Zm0 2.5a.5.5 0 0 0-.5.5v14a.5.5 0 0 0 .5.5h8v-15Z"/></svg>';
ICONS.panelOpen = '<svg class="p-open" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" fill-rule="evenodd" d="M5 2h14a3 3 0 0 1 3 3v14a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3v-6h2.5v6a.5.5 0 0 0 .5.5h8v-15H5a.5.5 0 0 0-.5.5v6H2V5a3 3 0 0 1 3-3Z"/><path d="M1.5 12h8.5M7 9l3 3-3 3" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>';
ICONS.heart = '<svg viewBox="0 0 24 24"><path fill="currentColor" d="M12 21s-7.5-4.6-9.6-9.3C.9 8.3 3 4.5 6.7 4.5c2.1 0 3.5 1.1 4.3 2.4.4.6 1.6.6 2 0 .8-1.3 2.2-2.4 4.3-2.4 3.7 0 5.8 3.8 4.3 7.2C19.5 16.4 12 21 12 21Z"/></svg>';
ICONS.down = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="m6 9 6 6 6-6"/></svg>';
ICONS.pie = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 12A9 9 0 1 1 12 3"/><path d="M12 3a9 9 0 0 1 9 9h-9z"/></svg>';
ICONS.chart = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 20V10M10 20V4M16 20v-7M22 20H2"/></svg>';
ICONS.gear = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06A1.65 1.65 0 0 0 4.6 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06A1.65 1.65 0 0 0 9 4.6a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/></svg>';
ICONS.moon = '<svg class="moon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/></svg>';
ICONS.sun = '<svg class="sun" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>';
ICONS.alert = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/><path d="M12 9v4M12 17h.01"/></svg>';
ICONS.help = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="9"/><path d="M9.6 9.3a2.5 2.5 0 0 1 4.8.9c0 1.7-2.4 2.2-2.4 3.6"/><path d="M12 17.2h.01"/></svg>';
ICONS.send = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 3 10 14"/><path d="M21 3 14.5 21l-4.5-7-7-4.5z"/></svg>';
const icon = (n) => ICONS[n] || "";

// ------------ Light / dark ------------
// Voters and admins keep separate preferences (the admin laptop may also be used to test the voter pages).
const THEME_KEY = location.pathname.startsWith("/admin") ? "sti-theme-admin" : "sti-theme-voter";
function getTheme() { return document.documentElement.dataset.theme === "dark" ? "dark" : "light"; }
function setTheme(t) {
  const root = document.documentElement;
  root.classList.add("theme-anim");
  root.dataset.theme = t;
  try { localStorage.setItem(THEME_KEY, t); } catch {}
  setTimeout(() => root.classList.remove("theme-anim"), 350);
  $$(".theme-toggle").forEach((b) => b.setAttribute("aria-label", t === "dark" ? "Switch to light mode" : "Switch to dark mode"));
}
function themeToggle() {
  const dark = getTheme() === "dark";
  return `<button class="theme-toggle" type="button" onclick="setTheme(getTheme()==='dark'?'light':'dark')" title="Light / dark mode" aria-label="${dark ? "Switch to light mode" : "Switch to dark mode"}">${ICONS.moon}${ICONS.sun}</button>`;
}

// Which election this page shows: 0 is the student council, others are organizations.
// Admins choose on the Organizations page (cookie); voters by their link (?e=, kept for this tab while they vote).
const orgCookie = () => /(?:^|; )sti_org=(\d+)/.exec(document.cookie)?.[1] || "0";
const ORG = (() => {
  const q = new URLSearchParams(location.search);
  if (location.pathname.startsWith("/admin") || (location.pathname === "/present.html" && !q.get("k"))) return orgCookie();
  // The sign-in page obeys only its link: the plain address is always the council, even in a tab that had another election open.
  const front = location.pathname === "/" || location.pathname === "/index.html";
  try {
    if (front) sessionStorage.removeItem("sti-e");
    if (/^\d+$/.test(q.get("e") || "")) sessionStorage.setItem("sti-e", q.get("e"));
    return sessionStorage.getItem("sti-e") || "0";
  } catch { return /^\d+$/.test(q.get("e") || "") ? q.get("e") : "0"; }
})();
const HOME = ORG === "0" ? "/" : "/?e=" + ORG;   // this election's sign-in page
function reloadElection() { try { sessionStorage.removeItem("sti-me"); } catch {} location.reload(); }
function openElection(id, to = "/admin/") {
  document.cookie = "sti_org=" + id + ";path=/;samesite=strict";
  try { sessionStorage.removeItem("sti-me"); } catch {}
  // Same page with another #section: the browser wouldn't reload by itself, and would keep the old election's data.
  if (to.split("#")[0] === location.pathname) { history.replaceState(null, "", to); location.reload(); }
  else location.href = to;
}

async function api(path, opts = {}) {
  const init = { method: opts.method || (opts.body ? "POST" : "GET"), headers: { "X-Election": ORG }, credentials: "same-origin" };
  if (opts.body instanceof FormData) init.body = opts.body;
  else if (opts.body !== undefined) { init.body = JSON.stringify(opts.body); init.headers["Content-Type"] = "application/json"; }
  let res;
  Net.start();
  try { res = await fetch(path, init); }
  catch { Net.done(); throw new Error("Can't reach the voting server. Make sure the app is still running (keep its console window open), then try again."); }
  Net.done();
  let data = null;
  try { data = await res.json(); } catch { /* empty body */ }
  if (!res.ok) {
    if (res.status === 412) reloadElection();
    if (res.status === 410) openElection(0, "/admin/organizations.html");
    const err = new Error((data && data.error) || (res.status === 401 ? "Please sign in again." : `Request failed (${res.status}).`));
    err.status = res.status;
    throw err;
  }
  return data;
}

function toast(msg, type = "") {
  let box = $(".toasts");
  if (!box) { box = document.createElement("div"); box.className = "toasts"; box.setAttribute("role", "status"); document.body.appendChild(box); }
  const t = document.createElement("div");
  t.className = "toast " + type;
  t.textContent = msg;
  box.appendChild(t);
  setTimeout(() => t.remove(), 4200);
}

// Class lists are in CAPITALS ("ABEROS, CARL JOSEPH"). Show them as "Aberos, Carl Joseph" on voter pages.
// Names someone typed in mixed case are left as they are.
function personName(name) {
  const s = String(name || "");
  if (s !== s.toUpperCase()) return s;
  return s.toLowerCase().replace(/(^|[\s,\-'.(])(\p{L})/gu, (m, a, b) => a + b.toUpperCase());
}
// First given name: "ABEROS, CARL JOSEPH" → "Carl"; "Juan Dela Cruz" → "Juan".
function firstName(name) {
  const s = personName(name);
  const given = s.includes(",") ? s.split(",")[1] : s;
  const parts = given.trim().split(/\s+/).filter(Boolean);
  return parts.find((w) => !w.endsWith(".")) || parts[0] || s;   // skip "Ma." → use the next name
}

function initials(name) {
  return String(name || "?").split(/\s+/).filter(Boolean).map((p) => p[0]).slice(0, 2).join("").toUpperCase();
}
const INDEPENDENT = { name: "Independent", short: "IND", color: "#6B7A90" };
function partyOf(list, id) { return (list || []).find((p) => p.id === id) || INDEPENDENT; }
// A candidate's place in a result (the server decides winners): "win", "tie" (tied for the last winning place) or "".
// Positions can have several winners (r.seats), e.g. 2 Peace Officers.
function standing(r, c) {
  if ((r.winners || []).includes(c.id)) return "win";
  const s = r.seats || 1, cut = r.candidates[s - 1]?.votes, next = r.candidates[s]?.votes;
  return c.votes > 0 && c.votes === cut && cut === next ? "tie" : "";
}
const seatsNote = (r) => (r.seats > 1 ? ` · ${r.seats} winners` : "");
function partyLogo(p, cls = "") {
  return p && p.logo ? `<img class="party-logo ${cls}" src="${esc(p.logo)}" alt="">` : `<span class="party-dot ${cls}" style="--c:${esc(p?.color || INDEPENDENT.color)}"></span>`;
}
function partyTag(p) { return `<span class="party${p.logo ? " has-logo" : ""}" style="--c:${esc(p.color)}">${p.logo ? `<img src="${esc(p.logo)}" alt="">` : ""}${esc(p.name)}</span>`; }
function avatar(name, photo, color, cls = "") {
  return `<span class="avatar ${cls}" style="--c:${esc(color || "#6B7A90")}">${photo ? `<img src="${esc(photo)}" alt="">` : `<img class="default" src="/img/avatar-default.svg" alt="">`}</span>`;
}
// "Block A-101" for college blocks, "Sec 1" for JHS/SHS sections.
const secLabel = (s, long) => (/^[A-Z]-\d{3}$/.test(String(s)) ? `Block\u00a0${String(s).replace("-", "\u2011")}` : `${long ? "Section" : "Sec"} ${s}`);
const yearLabel = (y) => (y >= 5 ? `Grade ${y}` : ["", "1st Year", "2nd Year", "3rd Year", "4th Year"][y] || `Year ${y}`);
const pct = (a, b) => (b ? (a * 100) / b : 0);
const fmtPct = (a, b) => pct(a, b).toFixed(1) + "%";
const fmtNum = (n) => Number(n || 0).toLocaleString();
function fmtDate(d) {
  if (!d) return "";
  const dt = new Date(d.length <= 10 ? d + "T00:00:00" : d);
  return dt.toLocaleDateString(undefined, { day: "numeric", month: "long", year: "numeric" });
}
// Election days: "29 October 2026", "29 October 2026 – 31 October 2026" when in a row, or a list.
const daysOf = (e) => (e.days?.length ? e.days : [e.date]);
function fmtDays(e) {
  const d = daysOf(e), row = d.length > 2 && Date.parse(d.at(-1)) - Date.parse(d[0]) === (d.length - 1) * 864e5;
  return row ? `${fmtDate(d[0])} – ${fmtDate(d.at(-1))}` : d.map(fmtDate).join(", ");
}
// A field for one or more election days: pick a date, "Add day", repeat.
const daysField = (id, off) => `<div class="field span-2"><label for="${id}">Election days</label>
  <div class="row"><input class="input" type="date" id="${id}" ${off ? "disabled" : ""}><button class="btn btn-ghost" type="button" id="${id}-add" ${off ? "disabled" : ""}>${icon("plus")} Add day</button></div>
  <div class="row wrap" id="${id}-list"></div><span class="hint">Add as many days as you need. Voting opens and closes at the same hours on each day.</span></div>`;
// Returns a function that gives the chosen days (a date picked but not yet added counts too).
function bindDays(id, start, off) {
  let days = [...start];
  const inp = $("#" + id), list = $(`#${id}-list`);
  const draw = () => {
    list.innerHTML = days.map((d) => `<span class="pill pill-blue">${esc(fmtDate(d))}${off ? "" : `<button class="icon-btn day-x" type="button" data-day="${d}" aria-label="Remove ${esc(fmtDate(d))}">${icon("close")}</button>`}</span>`).join("");
    $$("[data-day]", list).forEach((b) => (b.onclick = () => { days = days.filter((d) => d !== b.dataset.day); draw(); }));
  };
  const add = () => { if (inp.value && !days.includes(inp.value)) days = [...days, inp.value].sort(); inp.value = ""; draw(); };
  $(`#${id}-add`).onclick = () => (inp.value ? add() : toast("Pick a date first.", "error"));
  draw();
  return () => { add(); return days; };
}
function fmtDateTime(d) {
  if (!d) return "";
  return new Date(d).toLocaleString(undefined, { day: "numeric", month: "long", year: "numeric", hour: "numeric", minute: "2-digit" });
}
function fmtTime(t) {
  if (!t) return "";
  const [h, m] = t.split(":").map(Number);
  return new Date(2000, 0, 1, h, m).toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit" });
}
function statusPill(status) {
  if (status === "Open") return `<span class="pill pill-green live"><span class="dot"></span>Voting open</span>`;
  if (status === "Closed") return `<span class="pill pill-red"><span class="dot"></span>Voting closed</span>`;
  if (status === "Scheduled") return `<span class="pill pill-blue"><span class="dot"></span>Scheduled</span>`;
  return `<span class="pill pill-amber"><span class="dot"></span>Not yet open</span>`;
}

function brand(sub) {
  return `<span class="brand-mark lv"><span class="lv-logo" role="img" aria-label="LoVote"></span></span><span><span class="brand-name">Student Elections</span>${sub ? `<span class="brand-sub" style="display:block">${esc(sub)}</span>` : ""}</span>`;
}

// The footer of the voter pages: brand, the motto, privacy promise and who to e-mail.
const CONTACT_EMAIL = "lovote.admin@gmail.com";
function footer() {
  return `<footer class="site-foot">
    <div class="site-foot-in">
      <div class="sf-brand">
        <span class="sf-mark" role="img" aria-label="LoVote"></span>
        <div><b>LoVote</b><span>STI Student Electoral Commission</span></div>
      </div>
      <p class="sf-quote"><span class="sf-heart" aria-hidden="true">${ICONS.heart}</span>Vote with <em>Love</em></p>
      <div class="sf-contact">
        <span>Questions about voting?</span>
        <a href="mailto:${CONTACT_EMAIL}">${icon("mail")}${CONTACT_EMAIL}</a>
      </div>
    </div>
    <div class="sf-bar">
      <span>© ${new Date().getFullYear()} LoVote · STI Student Electoral Commission</span>
      <span>${icon("lock")}One student, one ballot. Who you vote for stays private.</span>
    </div>
  </footer>`;
}

// ------------ Modal ------------
function openModal({ title, body, foot, onMount, wide }) {
  const bd = document.createElement("div");
  bd.className = "modal-backdrop";
  bd.innerHTML = `<div class="modal" role="dialog" aria-modal="true" aria-label="${esc(title)}" style="${wide ? "width:min(860px,100%)" : ""}">
      <div class="modal-head"><h2>${esc(title)}</h2><button class="icon-btn" data-close aria-label="Close">${icon("close")}</button></div>
      <div class="modal-body">${body}</div>
      ${foot ? `<div class="modal-foot">${foot}</div>` : ""}
    </div>`;
  let closed = false;
  const close = () => {
    if (closed) return; closed = true;
    document.removeEventListener("keydown", onKey);
    if (reduceMotion) { bd.remove(); return; }
    bd.classList.add("closing");
    setTimeout(() => bd.remove(), 160);
  };
  const onKey = (e) => { if (e.key === "Escape" && $$(".modal-backdrop:not(.closing)").at(-1) === bd) close(); };   // only the top window
  bd.addEventListener("click", (e) => { if (e.target === bd || e.target.closest("[data-close]")) close(); });
  document.addEventListener("keydown", onKey);
  document.body.appendChild(bd);
  const first = bd.querySelector("input,select,textarea,button:not([data-close])");
  if (first) first.focus();
  if (onMount) onMount(bd, close);
  return close;
}

function confirmModal(title, message, okLabel = "Confirm", danger = false) {
  return new Promise((resolve) => {
    let done = false;
    const close = openModal({
      title,
      body: `<p class="muted">${message}</p>`,
      foot: `<button class="btn btn-ghost" data-close>Cancel</button><button class="btn ${danger ? "btn-danger" : "btn-primary"}" data-ok>${esc(okLabel)}</button>`,
      onMount: (el, c) => {
        el.querySelector("[data-ok]").onclick = () => { done = true; c(); resolve(true); };
        new MutationObserver(() => { if (!document.body.contains(el) && !done) resolve(false); }).observe(document.body, { childList: true });
      },
    });
    return close;
  });
}

function formData(form) {
  const o = {};
  new FormData(form).forEach((v, k) => (o[k] = typeof v === "string" ? v.trim() : v));
  return o;
}

function closeMenusOnOutsideClick() {
  document.addEventListener("click", (e) => {
    if (!e.target.closest(".menu")) $$(".menu-pop").forEach((m) => m.remove());
  });
}

async function logout(to) {
  if (to === "/") to = HOME;
  window.StiLoader?.leave();   // loading screen while signing out, carried onto the next page
  try { await api(to.startsWith("/admin") ? "/api/logout?admin=1" : "/api/logout", { method: "POST" }); } catch {}
  sessionStorage.removeItem("sti-ballot"); sessionStorage.removeItem("sti-me"); sessionStorage.removeItem("sti-nav");
  location.href = to;
}

// Shared voting computers: if a student walks away, sign them out so the next person can't use their ballot.
// Shows a warning 30 seconds before signing out; any tap, key or scroll keeps the session.
function idleSignOut(minutes = 5, to = "/") {
  let warnAt, outAt, bar;
  const reset = () => {
    clearTimeout(warnAt); clearTimeout(outAt);
    if (bar) { bar.remove(); bar = null; }
    warnAt = setTimeout(() => {
      bar = document.createElement("div");
      bar.className = "toast error";
      bar.style.cssText = "position:fixed;left:50%;top:16px;transform:translateX(-50%);z-index:300;max-width:90vw";
      bar.textContent = "Are you still there? You'll be signed out in 30 seconds. Tap anywhere to stay.";
      document.body.appendChild(bar);
    }, Math.max(0, minutes * 60 - 30) * 1000);
    outAt = setTimeout(() => logout(to), minutes * 60 * 1000);
  };
  // Activity in any tab of the same kind (admin or voter) keeps every such tab signed in.
  const key = "sti-active:" + to;
  let told = 0;
  const touch = () => { reset(); if (Date.now() - told > 5000) { told = Date.now(); try { localStorage.setItem(key, told); } catch {} } };
  ["pointerdown", "keydown", "scroll", "touchstart"].forEach((ev) => addEventListener(ev, touch, { passive: true }));
  addEventListener("storage", (e) => { if (e.key === key) reset(); });
  touch();
}

// ------------ Voter top bar ------------
function voterTopbar(election, voter) {
  return `<header class="topbar"><div class="topbar-in">
    <a class="brand" href="${HOME}">${brand()}</a>
    <div class="center"><span class="title">${esc(election?.name || "")} · ${esc(election?.schoolYear || "")}</span>${election ? statusPill(election.status) : ""}</div>
    ${voter ? `<div class="user"><div class="who"><b>${esc(personName(voter.name))}</b><small>${esc(voter.course)} · ${esc(yearLabel(voter.year))} · ${esc(secLabel(voter.section))}</small></div>
      <span class="avatar avatar-sm">${esc(initials(voter.name))}</span>
      <button class="icon-btn" title="Sign out" aria-label="Sign out" onclick="logout('/')">${icon("logout")}</button>${themeToggle()}</div>`
      : `<div class="user">${themeToggle()}</div>`}
  </div></header>`;
}

function stepper(active) {
  const steps = ["Choose candidates", "Review ballot", "Voting receipt"];
  return `<div class="stepper" aria-label="Progress">${steps.map((s, i) => {
    const n = i + 1, cls = n < active ? "done" : n === active ? "active" : "";
    return `${i ? '<span class="step-line"></span>' : ""}<span class="step ${cls}" ${n === active ? 'aria-current="step"' : ""}><span class="n">${n < active ? icon("check") : n}</span><span class="lbl">${s}</span></span>`;
  }).join("")}</div>`;
}

// ------------ Admin shell ------------
// Admin menu: key, link, icon, label, and for a dropdown the links inside it.
// "elections" is where the elections go.
const ADMIN_NAV = [
  ["Main", [
    ["home", "/admin/", "home", "Dashboard"],
  ]],
  ["Election Setup", [
    ["add", "/admin/add-election.html", "plus", "Add Election"],
    ["clubs", "/admin/organizations.html", "flag", "Elections"],
  ]],
  ["My elections", [["elections"]]],
  ["Academic", [
    ["voters", "/admin/voters.html", "users", "Student Voters"],
    ["overgroup", "", "chart", "Overview Result", [
      ["results", "/admin/results.html", "chart", "Result"],
      ["data", "/admin/settings.html#data", "clock", "History and Data"],
    ]],
  ]],
  ["System", [
    ["settings", "/admin/settings.html#appearance", "gear", "Settings"], ["help", "/admin/help.html", "help", "Help"],
  ]],
];
// The links inside each election in the menu.
const ELECTION_NAV = [
  ["election", "/admin/settings.html#election", "calendar", "Election"],
  ["ballot", "/admin/candidates.html", "list", "Positions and Candidates"],
  ["overview", "/admin/overview.html", "grid", "Analytics"],
  ["presentation", "/admin/settings.html#presentation", "screen", "Presentation"],
];
const OF_ELECTION = [...ELECTION_NAV.map(([k]) => k), "voters", "results", "data"];   // pages that show the open election
// The kinds of settings sit as buttons in the top bar of every admin page.
const SETTINGS_TABS = [
  ["email", "/admin/settings.html#email", "mail", "Email", "Email Settings"],
  ["admins", "/admin/settings.html#admins", "users", "Admins", "Admin Management"],
  ["security", "/admin/settings.html#security", "shield", "Security", "Security Settings"],
  ["appearance", "/admin/settings.html#appearance", "palette", "Appearance", "Appearance"],
  ["about", "/admin/settings.html#about", "info", "About", "About LoVote"],
];
const HEAD_ONLY = ["email", "security"];   // settings sections only Head Admins see
const NAV_PAGES = [...ADMIN_NAV.flatMap(([, items]) => items.flatMap((it) => it[4] || (it[1] ? [it] : []))), ...ELECTION_NAV].map(([k, href, ic, label]) => ({ k, href, ic, label }));
const ADMIN_LABEL = Object.fromEntries([...NAV_PAGES.map((p) => [p.k, p.label]), ...SETTINGS_TABS.map(([k, , , , l]) => [k, l]), ["profile", "My profile"]]);

// Every election in the menu, each opening to its own links. Dropdowns open only by clicking;
// only one is open at a time, and it stays open only while you're on one of its pages.
const NAV_STATUS = { Open: ["live", "LIVE"], Scheduled: ["soon", "UPCOMING"], Closed: ["ended", "ENDED"] };
let navKey = "";
const navSubs = (items) => items.map(([k, href, ic, label]) => `<a class="sb-sub" href="${href}" data-k="${k}" title="${label}">${icon(ic)}<span>${label}</span></a>`).join("");
const navOpen = (() => { try { return new Set(JSON.parse(sessionStorage.getItem("sti-nav") || "[]")); } catch { return new Set(); } })();
function navSync() {
  $$(".sb-grp").forEach((g) => { const b = $("button", g), on = navOpen.has(b.getAttribute("aria-controls")); g.classList.toggle("open", on); b.setAttribute("aria-expanded", String(on)); });
  try { sessionStorage.setItem("sti-nav", JSON.stringify([...navOpen])); } catch {}
}
// Only the dropdown holding this page stays open.
function navKeep(key) {
  const groups = { ["sbg-" + ORG]: ELECTION_NAV, ...Object.fromEntries(ADMIN_NAV.flatMap(([, items]) => items).filter((it) => it[4]).map((it) => ["sbf-" + it[0], it[4]])) };
  navOpen.forEach((id) => { if (!groups[id]?.some(([k]) => k === key)) navOpen.delete(id); });
  navSync();
}
function navToggle(g) {
  const b = $("button", g), id = b.getAttribute("aria-controls");
  b.onclick = () => {
    const open = !navOpen.has(id);
    navOpen.clear();
    if (open) navOpen.add(id);
    navSync();
  };
}
function drawElections(list) {
  const box = $(".sb-elections");
  box.innerHTML = list.map((o) => {
    const here = String(o.id) === ORG, [cls, badge] = NAV_STATUS[o.election.status] || ["setup", "SETUP"];
    return `<div class="sb-grp ${cls}${here ? " here" : ""}" data-id="${o.id}">
      <button type="button" aria-controls="sbg-${o.id}" title="${esc(o.name)} - ${esc(o.election.name)}"><span class="gi">${icon("ballot")}</span><span class="dot"></span><span class="nm">${o.id ? esc(o.name) : "Student Elections"}</span><span class="badge">${badge}</span>${icon("down")}</button>
      <div class="sb-tree" id="sbg-${o.id}"><div>${navSubs(ELECTION_NAV)}</div></div>
    </div>`;
  }).join("");
  $$(".sb-grp", box).forEach((g) => {
    navToggle(g);
    $$("a", g).forEach((a) => a.addEventListener("click", (ev) => {
      $(".admin").classList.remove("open");
      if (g.dataset.id !== ORG) { ev.preventDefault(); openElection(g.dataset.id, a.getAttribute("href")); }
    }));
  });
  navSync();
  setNavActive(navKey);
}
function setNavActive(key) {
  if (key !== navKey) navKeep(key);
  navKey = key;
  const mark = (a, on) => {
    a.classList.toggle("active", on);
    if (on) a.setAttribute("aria-current", "page"); else a.removeAttribute("aria-current");
  };
  $$(".set-tabs a").forEach((a) => mark(a, a.dataset.k === key));
  $$(".sidebar a.sb-it, .sidebar .me-link, .top-me").forEach((a) =>
    mark(a, (a.dataset.k || (a.classList.contains("top-me") ? "profile" : "")) === (SETTINGS_TABS.some(([t]) => t === key) ? "settings" : key)));
  $$(".sb-grp").forEach((g) => $$("a", g).forEach((a) => mark(a, (g.classList.contains("here") || g.classList.contains("sb-fold")) && a.dataset.k === key)));
  const c = $(".crumbs b"), here = $(".sb-grp.here .nm");
  if (c && here && OF_ELECTION.includes(key)) c.textContent = `${here.textContent} / ${ADMIN_LABEL[key]}`;
  else if (c && ADMIN_LABEL[key]) c.textContent = ADMIN_LABEL[key];
}

// The signed-in admin's photo, or their initials.
function meAvatar(me, cls = "") {
  return `<span class="avatar ${cls} me-av">${me.photo ? `<img src="${esc(me.photo)}" alt="">` : esc(initials(me.name))}</span>`;
}

// The whole profile in a window over the current page.
function profileWindow(me, account) {
  openModal({
    title: "My profile", wide: true, body: skeleton(),
    onMount: async (bd, close) => {
      $(".modal", bd).classList.add("prof-modal");
      const body = $(".modal-body", bd);
      body.addEventListener("click", (ev) => { if (ev.target.closest("a[href]")) close(); });   // a link leaves the profile
      try {
        if (!window.Profile) await new Promise((ok, no) => { const s = document.createElement("script"); s.src = "/js/profile.js"; s.onload = ok; s.onerror = () => no(new Error("Couldn't open your profile. Try again.")); document.head.append(s); });
        await Profile.open(body, me);
        if (account) $("#account", body)?.scrollIntoView();
      } catch (e) { close(); toast(e.message, "error"); }
    },
  });
}

try { if (localStorage.getItem("sti-nav-mini")) document.documentElement.dataset.nav = "mini"; } catch {}
async function adminShell(active, crumb) {
  // Draw the menu and top bar right away from the previous page's copy, so the page-change transition
  // has them in its first frame (no blank flash); the server's answer still decides access and is returned.
  // shortcut: the menu shows the previous page's name/status/badge until the next page change.
  const fresh = api("/api/admin/me").then((m) => { try { sessionStorage.setItem("sti-me", JSON.stringify(m)); } catch {} return m; });
  let me = null;
  try { me = JSON.parse(sessionStorage.getItem("sti-me")); } catch {}
  const cached = !!me;
  if (!cached) {
    try { me = await fresh; }
    catch { location.href = "/admin/login.html"; return null; }
  }
  // Email and Security settings are only shown to Head Admins.
  if (!me.isOwner) {
    for (let i = SETTINGS_TABS.length - 1; i >= 0; i--) if (HEAD_ONLY.includes(SETTINGS_TABS[i][0])) SETTINGS_TABS.splice(i, 1);
    for (let i = SEARCH_PAGES.length - 1; i >= 0; i--) if (HEAD_ONLY.includes(SEARCH_PAGES[i].k)) SEARCH_PAGES.splice(i, 1);
  }
  const shell = document.createElement("div");
  shell.className = "admin";
  shell.innerHTML = `
    <aside class="sidebar sb2" aria-label="Admin navigation">
      <div class="sb-top"><a class="brand" href="/admin/">${brand("Election Administration")}</a><button class="sb-toggle" type="button">${ICONS.panel}${ICONS.panelOpen}</button></div>
      <nav class="sb-nav">${ADMIN_NAV.map(([group, items]) => `<div class="nav-group">${group}</div>` + items.filter(([k]) => k !== "add" || me.isOwner).map(([k, href, ic, label, subs]) =>
        k === "elections" ? '<div class="sb-elections"></div>'
        : subs ? `<div class="sb-grp sb-fold"><button type="button" aria-controls="sbf-${k}" title="${label}">${icon(ic)}<span class="nm">${label}</span>${icon("down")}</button>
            <div class="sb-tree" id="sbf-${k}"><div>${navSubs(subs)}</div></div></div>`
        : `<a class="sb-it" href="${href}" data-k="${k}" title="${label}">${icon(ic)}<span>${label}</span>${k === "settings" && me.pendingAdmins ? `<span class="nav-badge" title="Admin requests waiting">${me.pendingAdmins}</span>` : ""}</a>`).join("")).join("")}</nav>
      <div class="side-foot">
        <a class="me-link" href="/admin/profile.html" data-k="profile" title="My profile">${meAvatar(me, "avatar-sm")}<span><b>${esc(me.name)}</b><small>${me.isOwner ? "Head Admin" : "Administrator"} · My profile</small></span></a>
        <button onclick="logout('/admin/login.html')" title="Sign out of admin">${icon("logout")} Sign out of admin</button>
      </div>
    </aside>
    <div class="scrim"></div>
    <div class="admin-main">
      <header class="admin-top"><div class="admin-top-in">
        <button class="icon-btn menu-btn" aria-label="Open menu">${icon("menu")}</button>
        <div class="crumbs">Administration / <b>${esc(crumb)}</b></div>
        <button class="search-btn" type="button" onclick="openSearch()" aria-label="Search (Ctrl+K)">${icon("search")}<span>Search…</span><kbd>Ctrl K</kbd></button>
        <a class="top-me" href="/admin/profile.html" title="My profile" aria-label="My profile">${meAvatar(me, "avatar-sm")}</a>
      </div></header>
      ${!["profile", "home"].includes(active) && (me.usingDefaultPassword || !me.email) ? `<div class="admin-content no-print" style="padding-bottom:0"><div class="alert alert-warn pw-warn" role="alert"><span>${icon("alert")} <b>${me.usingDefaultPassword ? "You're still using the default admin password." : "Add your e-mail address."}</b> ${me.usingDefaultPassword ? "Change it before election day." : "You'll need it to reset your password."}</span><a class="btn btn-ghost btn-sm" href="/admin/profile.html#account">Open My profile</a></div></div>` : ""}
      <main class="admin-content" id="content">${skeleton("admin")}</main>
    </div>`;
  document.body.prepend(shell);
  // When the page's data replaces the loading placeholder, slide its sections in.
  const main = $("#content", shell);
  // Only the first time: Analytics, Results and Dashboard redraw every 30 s and must not replay it.
  new MutationObserver((_, obs) => {
    if (main.querySelector('[aria-busy="true"]')) return;
    obs.disconnect(); main.classList.add("content-in");
    setTimeout(() => main.classList.remove("content-in"), 900);
  }).observe(main, { childList: true });
  $$(".sb-fold", shell).forEach(navToggle);
  navKeep(navKey = active);
  drawElections(me.elections || []);
  $(".menu-btn", shell).onclick = () => shell.classList.add("open");   // phones
  // Wider screens: the button beside the logo collapses the menu to icons, remembered on this computer.
  const root = document.documentElement, tg = $(".sb-toggle", shell);
  const label = () => tg.setAttribute("aria-label", root.dataset.nav === "mini" ? "Expand menu" : "Collapse menu");
  tg.onclick = () => {
    if (root.dataset.nav === "mini") delete root.dataset.nav; else root.dataset.nav = "mini";
    try { localStorage.setItem("sti-nav-mini", root.dataset.nav === "mini" ? "1" : ""); } catch {}
    label(); hideTip();
  };
  label();
  // Collapsed: a small bubble beside the icon shows its name (the browser's own tooltip is held back meanwhile).
  const tip = document.createElement("div"); tip.className = "sb-tip"; tip.hidden = true; document.body.append(tip);
  let tipOf = null;
  const hideTip = () => { tip.hidden = true; if (tipOf?.dataset.title) { tipOf.title = tipOf.dataset.title; delete tipOf.dataset.title; } tipOf = null; };
  const showTip = (ev) => {
    const el = ev.target.closest(".sidebar a, .sidebar button");
    if (el === tipOf) return;
    hideTip();
    if (!el || root.dataset.nav !== "mini" || !matchMedia("(min-width: 921px)").matches) return;
    const text = el.title || el.getAttribute("aria-label");
    if (!text) return;
    tipOf = el;
    if (el.title) { el.dataset.title = el.title; el.setAttribute("aria-label", el.title); el.removeAttribute("title"); }
    tip.textContent = text; tip.hidden = false;
    const r = el.getBoundingClientRect(), side = $(".sidebar", shell).getBoundingClientRect().right;
    tip.style.left = side + 8 + "px"; tip.style.top = r.top + r.height / 2 + "px";
  };
  const sb = $(".sidebar", shell);
  sb.addEventListener("pointerover", showTip); sb.addEventListener("focusin", showTip);
  sb.addEventListener("pointerleave", hideTip); sb.addEventListener("focusout", hideTip); sb.addEventListener("scroll", hideTip, true);
  // Every link to My profile opens the window. On its own page they stay normal; Ctrl+click still opens the page in a new tab.
  if (active !== "profile") document.addEventListener("click", (ev) => {
    const a = ev.target.closest('a[href^="/admin/profile.html"]');
    if (!a || ev.ctrlKey || ev.metaKey || ev.shiftKey) return;
    ev.preventDefault(); shell.classList.remove("open"); profileWindow(me, a.hash === "#account");
  }, true);
  $(".scrim", shell).onclick = () => shell.classList.remove("open");
  $$(".sidebar a.sb-it, .sb-fold a", shell).forEach((a) => a.addEventListener("click", () => shell.classList.remove("open")));
  if (cached) {
    try { me = await fresh; }
    catch { try { sessionStorage.removeItem("sti-me"); } catch {} location.href = "/admin/login.html"; return null; }
    drawElections(me.elections || []);
  }
  idleSignOut(me.adminIdleMinutes || 30, "/admin/login.html");
  // Another tab switched to a different election: this tab follows, so nothing is saved into the wrong one.
  const follow = () => { if (!document.hidden && orgCookie() !== ORG) reloadElection(); };
  addEventListener("focus", follow); document.addEventListener("visibilitychange", follow);
  return me;
}

// =============================================================
// SEARCH — Ctrl+K (or the search box) from any admin page.
// =============================================================
const SEARCH_PAGES = [...NAV_PAGES,
  ...SETTINGS_TABS.map(([k, href, ic, , label]) => ({ k, href, ic, label })), { k: "profile", href: "/admin/profile.html", ic: "user", label: "My profile" }].filter((p) => p.k !== "settings");
function openSearch(initial = "") {
  if ($(".search-modal")) return;
  let seq = 0, items = [], sel = 0;
  const bd = document.createElement("div");
  bd.className = "modal-backdrop search-modal";
  bd.innerHTML = `<div class="modal search-box" role="dialog" aria-modal="true" aria-label="Search">
      <div class="search-input">${icon("search")}<input id="sq" placeholder="Search voters, candidates, positions, past elections, pages…" autocomplete="off" maxlength="80" value="${esc(initial)}"><kbd>Esc</kbd></div>
      <div class="search-results" id="sr" role="listbox"></div>
    </div>`;
  document.body.appendChild(bd);
  const input = $("#sq", bd), out = $("#sr", bd);
  const close = () => { bd.classList.add("closing"); setTimeout(() => bd.remove(), 150); document.removeEventListener("keydown", key, true); };
  const go = (i) => { const it = items[i]; if (it) { close(); if (it.href === "/admin/profile.html" && $(".me-link")) return $(".me-link").click(); location.href = it.href; if (it.href.includes("#") && location.pathname === it.href.split("#")[0]) setTimeout(() => location.reload(), 10); } };
  const paint = (groups) => {
    items = groups.flatMap((g) => g.rows);
    sel = Math.min(sel, Math.max(0, items.length - 1));
    let i = 0;
    out.innerHTML = groups.filter((g) => g.rows.length).map((g) => `<div class="sr-group">${esc(g.title)}</div>` + g.rows.map((r) =>
      `<a class="sr-item${i === sel ? " on" : ""}" role="option" href="${esc(r.href)}" data-i="${i++}">${icon(r.ic)}<span class="grow"><b>${esc(r.title)}</b>${r.sub ? `<small>${esc(r.sub)}</small>` : ""}</span>${r.tag || ""}</a>`).join("")).join("")
      || `<div class="sr-empty">${input.value.trim().length < 2 ? "Type at least 2 letters." : "No matches. Try a name, Voter ID, program code or school year."}</div>`;
    $$(".sr-item", out).forEach((a) => (a.onclick = (ev) => { ev.preventDefault(); go(Number(a.dataset.i)); }));
  };
  const pagesFor = (q) => SEARCH_PAGES.filter((p) => p.label.toLowerCase().includes(q.toLowerCase())).slice(0, 5)
    .map((p) => ({ title: p.label, sub: "Go to page", href: p.href, ic: p.ic }));
  const run = async () => {
    const q = input.value.trim(), my = ++seq;
    if (q.length < 2) { paint([{ title: "Pages", rows: SEARCH_PAGES.slice(0, 8).map((p) => ({ title: p.label, sub: "Go to page", href: p.href, ic: p.ic })) }]); return; }
    let r;
    try { r = await api("/api/admin/search?q=" + encodeURIComponent(q)); } catch { return; }
    if (my !== seq) return;
    paint([
      { title: "Pages", rows: pagesFor(q) },
      { title: "Voters", rows: r.voters.map((v) => ({ title: personName(v.name), sub: `${v.studentNo} · ${v.course} ${v.yearLabel} · ${v.section}`, href: `/admin/voters.html?q=${encodeURIComponent(v.studentNo)}`, ic: "user", tag: v.hasVoted ? '<span class="pill pill-green">Voted</span>' : '<span class="pill">Not voted</span>' })) },
      { title: "Candidates", rows: r.candidates.map((c) => ({ title: personName(c.name), sub: `${c.position || ""} · ${c.partylist}`, href: "/admin/candidates.html#candidates", ic: "ballot" })) },
      { title: "Positions", rows: r.positions.map((p) => ({ title: p.name, sub: p.scope, href: "/admin/candidates.html#positions", ic: "list" })) },
      { title: "Party-lists", rows: r.partylists.map((p) => ({ title: p.name, sub: "Party-list", href: "/admin/candidates.html#partylists", ic: "flag" })) },
      { title: "Programs", rows: r.programs.map((c) => ({ title: `${c.code} — ${c.name}`, sub: `${c.dept} · ${fmtNum(c.voters)} voters`, href: `/admin/voters.html?course=${encodeURIComponent(c.code)}`, ic: "grid" })) },
      { title: "Past elections", rows: r.history.map((h) => ({ title: h.name, sub: `${h.schoolYear} · ${fmtDate(h.date)}`, href: "/admin/settings.html#data", ic: "clock" })) },
    ]);
  };
  let t;
  input.oninput = () => { clearTimeout(t); sel = 0; t = setTimeout(run, 180); };
  const key = (ev) => {
    if (ev.key === "Escape") { ev.preventDefault(); close(); }
    else if (ev.key === "ArrowDown" || ev.key === "ArrowUp") {
      ev.preventDefault(); if (!items.length) return;
      sel = (sel + (ev.key === "ArrowDown" ? 1 : -1) + items.length) % items.length;
      $$(".sr-item", out).forEach((a) => a.classList.toggle("on", Number(a.dataset.i) === sel));
      $(".sr-item.on", out)?.scrollIntoView({ block: "nearest" });
    } else if (ev.key === "Enter") { ev.preventDefault(); go(sel); }
  };
  document.addEventListener("keydown", key, true);
  bd.addEventListener("mousedown", (ev) => { if (ev.target === bd) close(); });
  input.focus(); run();
}
addEventListener("keydown", (e) => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k" && document.querySelector(".admin")) { e.preventDefault(); openSearch(); }
});

// =============================================================
// SEARCHABLE DROPDOWN — combo(select): type to filter a long <select>.
// The real <select> stays in the form (hidden), so values, validation and change events keep working.
// =============================================================
function combo(sel, { placeholder = "Type to search…" } = {}) {
  if (!sel || sel.dataset.combo) return;
  sel.dataset.combo = "1";
  const wrap = document.createElement("div");
  wrap.className = "combo";
  sel.parentNode.insertBefore(wrap, sel);
  wrap.appendChild(sel);
  sel.classList.add("combo-native");
  sel.tabIndex = -1;
  const input = document.createElement("input");
  input.className = "input combo-input"; input.type = "text"; input.placeholder = placeholder; input.autocomplete = "off";
  input.setAttribute("role", "combobox"); input.setAttribute("aria-expanded", "false");
  if (sel.id) { input.id = sel.id + "-combo"; $$(`label[for="${sel.id}"]`).forEach((l) => l.setAttribute("for", input.id)); }
  const list = document.createElement("div");
  list.className = "combo-list"; list.setAttribute("role", "listbox");
  wrap.append(input, list);
  const caret = document.createElement("span"); caret.className = "combo-caret"; caret.innerHTML = icon("down"); wrap.appendChild(caret);
  let active = -1;
  const opts = () => $$("option", sel).map((o) => ({ v: o.value, t: o.textContent, g: o.parentElement.tagName === "OPTGROUP" ? o.parentElement.label : "" }));
  const label = () => sel.selectedOptions[0]?.textContent || "";
  const sync = () => { input.value = label(); };
  const draw = (q) => {
    const all = opts(), f = q ? all.filter((o) => (o.t + " " + o.g).toLowerCase().includes(q.toLowerCase())) : all;
    let lastG = null;
    list.innerHTML = f.map((o, i) => (o.g !== lastG ? ((lastG = o.g), o.g ? `<div class="combo-group">${esc(o.g)}</div>` : "") : "") +
      `<div class="combo-opt${o.v === sel.value ? " sel" : ""}" role="option" data-v="${esc(o.v)}" data-i="${i}">${esc(o.t)}</div>`).join("") || `<div class="combo-empty">No match</div>`;
    active = -1;
    $$(".combo-opt", list).forEach((d) => d.addEventListener("mousedown", (e) => { e.preventDefault(); pick(d.dataset.v); }));
  };
  const open = () => { wrap.classList.add("open"); input.setAttribute("aria-expanded", "true"); draw(""); input.select(); $(".combo-opt.sel", list)?.scrollIntoView({ block: "nearest" }); };
  const shut = () => { wrap.classList.remove("open"); input.setAttribute("aria-expanded", "false"); sync(); };
  const pick = (v) => { sel.value = v; sel.dispatchEvent(new Event("change", { bubbles: true })); shut(); };
  input.addEventListener("focus", open);
  input.addEventListener("input", () => { wrap.classList.add("open"); draw(input.value.trim()); });
  input.addEventListener("blur", () => setTimeout(shut, 120));
  input.addEventListener("keydown", (e) => {
    const els = $$(".combo-opt", list);
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault(); if (!wrap.classList.contains("open")) open();
      active = Math.max(0, Math.min(els.length - 1, active + (e.key === "ArrowDown" ? 1 : -1)));
      els.forEach((d, i) => d.classList.toggle("on", i === active)); els[active]?.scrollIntoView({ block: "nearest" });
    } else if (e.key === "Enter") { e.preventDefault(); const d = els[active] || (els.length === 1 ? els[0] : null); if (d) pick(d.dataset.v); }
    else if (e.key === "Escape") { shut(); input.blur(); }
  });
  caret.addEventListener("mousedown", (e) => { e.preventDefault(); wrap.classList.contains("open") ? input.blur() : input.focus(); });
  sel.addEventListener("change", sync);
  new MutationObserver(sync).observe(sel, { childList: true, subtree: true });
  sync();
  return input;
}

// =============================================================
// MOTION — reveal on scroll, count-up numbers, parallax,
// scroll progress, loading bar, button spinners, skeletons.
// All of it is skipped when the device asks for reduced motion.
// =============================================================
const reduceMotion = matchMedia("(prefers-reduced-motion: reduce)").matches;

// ---- Top loading bar while the server is answering ----
const Net = (() => {
  let bar, pending = 0, hideTimer;
  const el = () => {
    if (!bar) { bar = document.createElement("div"); bar.className = "net-bar"; bar.innerHTML = "<span></span>"; document.body.appendChild(bar); }
    return bar;
  };
  return {
    start() {
      if (!document.body) return;
      pending++; clearTimeout(hideTimer);
      const b = el();
      if (pending === 1) { b.classList.remove("done"); b.classList.remove("on"); void b.offsetWidth; b.classList.add("on"); }
    },
    done() {
      if (!bar) return;
      pending = Math.max(0, pending - 1);
      if (pending) return;
      bar.classList.add("done");
      hideTimer = setTimeout(() => bar.classList.remove("on", "done"), 350);
    },
  };
})();

// ---- Reveal elements as they scroll into view, one after another ----
const REVEAL = ".card, .position, .stat, .review-row, .result, .party-card, .party-box, .ticket, .member, .table tbody tr:not(.group), .alert, .lb-row, .standing > div, .hero ol.how li, .hero .when, .auth-form > *";
const revealObserver = "IntersectionObserver" in window
  ? new IntersectionObserver((entries) => {
      entries.forEach((e) => { if (e.isIntersecting) { e.target.classList.add("in"); revealObserver.unobserve(e.target); } });
    }, { rootMargin: "0px 0px -6% 0px", threshold: 0.06 })
  : null;

// Runs when the loading screen starts to fade (at once if there is none), so nothing plays behind it.
function afterLoader(fn) {
  const h = document.documentElement;
  if (!h.hasAttribute("aria-busy")) return fn();
  const mo = new MutationObserver(() => { if (!h.hasAttribute("aria-busy")) { mo.disconnect(); fn(); } });
  mo.observe(h, { attributeFilter: ["aria-busy"] });
}
function reveal(root = document) {
  if (reduceMotion || !revealObserver) return;
  const seen = new Map(), els = [];
  $$(REVEAL, root).forEach((el) => {
    if (el.classList.contains("reveal") || el.closest(".modal")) return;
    // Stagger siblings: each one a little later than the one before (max 10 steps)
    const n = seen.get(el.parentElement) || 0;
    seen.set(el.parentElement, n + 1);
    el.style.setProperty("--i", Math.min(n, 10));
    el.classList.add("reveal");
    els.push(el);
  });
  afterLoader(() => {
    els.forEach((el) => revealObserver.observe(el));
    // Voter pages slide in like the admin pages.
    if (root.id !== "page") return;
    root.classList.add("content-in");
    setTimeout(() => root.classList.remove("content-in"), 900);
  });
  $$(".heat tbody tr", root).forEach((tr, r) => $$("td", tr).forEach((td, c) => td.style.setProperty("--c", r * 3 + c)));
  countUp(root);
}

// ---- Numbers count up when they appear:  <b data-count="1896" data-suffix="%" data-decimals="1"> ----
function countUp(root = document) {
  $$("[data-count]", root).forEach((el) => {
    if (el.dataset.counted) return;
    el.dataset.counted = "1";
    const target = Number(el.dataset.count), dec = Number(el.dataset.decimals || 0), suf = el.dataset.suffix || "";
    const show = (v) => (el.textContent = (dec ? v.toFixed(dec) : Math.round(v).toLocaleString()) + suf);
    if (reduceMotion || !target) { show(target); return; }
    show(0);
    const run = () => {
      const t0 = performance.now(), dur = 1100;
      const step = (t) => {
        const k = Math.min(1, (t - t0) / dur), eased = 1 - Math.pow(1 - k, 3);
        show(target * eased);
        if (k < 1) requestAnimationFrame(step);
      };
      requestAnimationFrame(step);
    };
    if (!revealObserver) return run();
    const io = new IntersectionObserver((es) => { if (es[0].isIntersecting) { io.disconnect(); run(); } });
    io.observe(el);
  });
}

// ---- Button shows a spinner while it works.  const done = busy(btn, "Signing in"); … done(); ----
function busy(btn, label) {
  if (!btn) return () => {};
  const old = btn.innerHTML, wasDisabled = btn.disabled;
  btn.classList.add("is-busy");
  btn.disabled = true;
  btn.innerHTML = `<span class="spinner" aria-hidden="true"></span><span>${esc(label)}</span>`;
  btn.setAttribute("aria-busy", "true");
  return () => { btn.innerHTML = old; btn.disabled = wasDisabled; btn.classList.remove("is-busy"); btn.removeAttribute("aria-busy"); };
}

// ---- Shimmer placeholders shown while a page loads ----
function skeleton(kind) {
  const line = (w) => `<div class="sk sk-line" style="width:${w}%"></div>`;
  const cand = `<div class="card sk-card row" style="gap:14px;align-items:flex-start"><div class="sk sk-avatar"></div><div class="grow">${line(70)}${line(45)}${line(30)}</div></div>`;
  if (kind === "ballot") {
    return `<div aria-busy="true" aria-label="Loading your ballot"><div class="sk sk-title"></div>${line(55)}
      ${[0, 1].map(() => `<div class="card sk-card" style="margin-top:18px"><div class="sk sk-line" style="width:35%;height:18px"></div>${line(25)}<div class="sk-grid" style="margin-top:14px">${cand}${cand}</div></div>`).join("")}</div>`;
  }
  if (kind === "rows") {
    return [...Array(8)].map(() => `<tr class="sk-row"><td colspan="8"><div class="row" style="gap:16px">${line(14)}${line(26)}${line(8)}${line(10)}${line(6)}</div></td></tr>`).join("");
  }
  if (kind === "admin") {
    return `<div aria-busy="true" aria-label="Loading"><div class="sk sk-title"></div>${line(40)}
      <div class="stats" style="margin-top:22px">${[0, 1, 2, 3].map(() => `<div class="card sk-card">${line(40)}<div class="sk" style="height:30px;width:60%;margin:10px 0"></div>${line(55)}</div>`).join("")}</div>
      <div class="card sk-card section">${line(30)}${line(90)}${line(80)}${line(85)}${line(70)}</div></div>`;
  }
  return `<div class="card sk-card" aria-busy="true">${line(60)}${line(90)}${line(75)}${line(40)}</div>`;
}

// ---- Right sign-in (admins and voters): a check mark draws itself over the card, then the next page opens ----
function successVeil(card, title, sub, then) {
  card.insertAdjacentHTML("beforeend", `<div class="success-veil" role="status"><svg viewBox="0 0 92 92"><circle cx="46" cy="46" r="41"/><path d="M28 47l12 12 24-26"/></svg><b>${esc(title)}</b><span class="muted">${esc(sub)}</span></div>`);
  setTimeout(then, reduceMotion ? 300 : 1300);
}

// ---- Fade new content in after a tab/filter switch:  fadeIn($("#list")) ----
function fadeIn(el) {
  if (!el || reduceMotion) return;
  el.classList.remove("pane-in"); void el.offsetWidth; el.classList.add("pane-in");
}

// ---- Page changes: browsers with cross-page view transitions use the CSS cross-fade;
//      others get a short fade-out before the next page loads. ----
document.addEventListener("click", (e) => {
  const a = e.target.closest("a[href]");
  if (!a || reduceMotion || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
  if (a.target || a.hasAttribute("download") || a.origin !== location.origin) return;
  const href = a.getAttribute("href");
  if (!href || href.startsWith("#") || href.startsWith("javascript:") || /\.(csv|xlsx|xls|zip)(\?|$)/i.test(href)) return;
  if (a.pathname === location.pathname && a.hash) return;
  if ("onpagereveal" in window) return;            // native view transition handles it
  e.preventDefault();
  document.body.classList.add("leaving");
  setTimeout(() => (location.href = a.href), 150);
});
addEventListener("pageshow", () => document.body.classList.remove("leaving"));

// ---- Candidate photos fade in once they've loaded (no pop-in) ----
document.addEventListener("load", (e) => {
  const img = e.target;
  if (img.tagName === "IMG" && img.closest(".avatar") && !img.classList.contains("default")) img.classList.add("loaded");
}, true);

// ---- Countdown bar for pages that refresh themselves:  const now = refreshTimer("#tick", 30, load); now() refreshes immediately ----
function refreshTimer(sel, seconds, fn) {
  let left = seconds, t, running = false;
  const draw = () => {
    const el = $(sel); if (!el) return;
    el.classList.toggle("busy", running);
    el.style.setProperty("--p", (1 - left / seconds).toFixed(3));
    const lbl = el.querySelector("[data-left]");
    if (lbl) lbl.textContent = running ? "Updating…" : `Next update in ${left}s`;
  };
  const run = async () => {
    running = true; draw();
    try { await fn(true); } finally { running = false; left = seconds; draw(); }
  };
  const tick = async () => {
    if (!document.hidden && !document.querySelector(".modal-backdrop") && !running) { left--; draw(); if (left <= 0) await run(); }
    t = setTimeout(tick, 1000);
  };
  draw(); t = setTimeout(tick, 1000);
  return () => { if (!running) run(); };
}

// =============================================================
// WHO CAN VOTE — the conditions of one election (Add Election and the Election page).
// Picks students from Student Voters (the campus list): everyone, those matching ticked groups,
// or hand-picked students only; plus students added or left out by hand.
// =============================================================
const RULE_EMPTY = () => ({ mode: "all", depts: [], courses: [], years: [], sections: [], include: [], exclude: [] });
function ruleEditor(host, { rule, options, picked = [], locked = false, onChange } = {}) {
  const r = { ...RULE_EMPTY(), ...structuredClone(rule || {}) };
  const names = Object.fromEntries(picked.map((s) => [s.studentNo, s]));
  const off = locked ? "disabled" : "";
  const chip = (k, v, label, dept = "") => `<button type="button" class="chip re-chip" data-k="${k}" data-v="${esc(v)}" data-dept="${esc(dept)}" aria-pressed="${r[k].includes(v)}" ${off}>${esc(label)}</button>`;
  const O = options;
  host.innerHTML = `<div class="re">
    <div class="seg re-mode" role="group" aria-label="Who can vote">${[["all", "Everyone"], ["match", "Students who match"], ["pick", "Hand-picked only"]].map(([m, l]) => `<button type="button" data-mode="${m}" aria-pressed="${r.mode === m}" ${off}>${l}</button>`).join("")}</div>
    <p class="small muted re-help"></p>
    <div class="re-match">
      <fieldset class="re-group"><legend>Department <span class="small muted">(one)</span></legend><div class="re-chips">${O.depts.map((d) => chip("depts", d, d === "College" ? "Tertiary (College)" : d, d)).join("")}</div></fieldset>
      <fieldset class="re-group"><legend>Program</legend>${O.depts.map((d) => `<div class="re-dept" data-dept="${esc(d)}"><div class="re-sub">${esc(d)}</div><div class="re-chips">${O.courses.filter((c) => c.dept === d).map((c) => chip("courses", c.code, c.code, d)).join("")}</div></div>`).join("")}</fieldset>
      <fieldset class="re-group"><legend>Year level</legend><div class="re-chips">${O.years.map((y) => chip("years", y.year, y.label, y.dept)).join("")}</div></fieldset>
      <fieldset class="re-group"><legend>Block / section</legend><div class="re-chips re-scroll">${O.sections.map((s) => chip("sections", s, s)).join("") || '<span class="small muted">No sections yet.</span>'}</div></fieldset>
      <p class="small muted">Tick nothing in a group to allow all of it. Ticked groups must all match: for example BSIT + 1st Year = first-year BSIT students only.</p>
    </div>
    <div class="re-pick">
      <label class="re-label" for="reQ"></label>
      <div class="search">${icon("search")}<input class="input" id="reQ" placeholder="Search a student by name, Voter ID, LRN or e-mail" autocomplete="off" maxlength="80" ${off}></div>
      <div class="re-hits" aria-live="polite"></div>
      <div class="re-lists"></div>
    </div>
    <div class="re-count" aria-live="polite"></div>
  </div>`;
  const $h = (s) => $(s, host), $$h = (s) => $$(s, host);
  let t, seq = 0;
  const count = () => {
    clearTimeout(t);
    $h(".re-count").innerHTML = '<span class="small muted">Counting…</span>';
    t = setTimeout(async () => {
      const my = ++seq;
      try {
        const p = await api("/api/admin/election/voters/preview", { body: { rule: r } });
        if (my !== seq) return;
        $h(".re-count").innerHTML = `${icon("users")}<span><b>${fmtNum(p.count)}</b> student${p.count === 1 ? "" : "s"} can vote${p.sample.length ? ` <span class="small muted">· ${esc(p.sample.map(personName).join(" · "))}${p.count > p.sample.length ? "…" : ""}</span>` : ""}</span>`;
        host.dataset.count = p.count;
      } catch (e) { $h(".re-count").textContent = e.message; }
    }, 250);
  };
  const lists = () => {
    const row = (k, label) => r[k].length ? `<div class="re-list"><b>${label} (${r[k].length})</b><div class="re-chips">${r[k].map((sn) => `<span class="pill ${k === "exclude" ? "pill-red" : "pill-blue"} re-pill">${esc(names[sn] ? personName(names[sn].name) : sn)} <span class="mono small">${esc(sn)}</span>${locked ? "" : `<button type="button" class="icon-btn" data-drop="${k}" data-sn="${sn}" aria-label="Remove ${esc(sn)}">${icon("close")}</button>`}</span>`).join("")}</div></div>` : "";
    $h(".re-lists").innerHTML = row("include", r.mode === "pick" ? "Chosen" : "Added by hand") + (r.mode === "pick" ? "" : row("exclude", "Left out"));
    $$h("[data-drop]").forEach((b) => (b.onclick = () => { r[b.dataset.drop] = r[b.dataset.drop].filter((x) => x !== b.dataset.sn); changed(); }));
  };
  const mode = () => {
    $$h("[data-mode]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.mode === r.mode)));
    $h(".re-match").hidden = r.mode !== "match";
    $h(".re-help").textContent = { all: "Every student on Student Voters can vote. You can still leave some out below.", match: "Only students in the groups you tick can vote.", pick: "Only the students you choose below can vote, for example club members from different blocks and levels." }[r.mode];
    $h(".re-label").textContent = r.mode === "pick" ? "Choose the students who can vote" : "Add or leave out individual students";
    lists();
  };
  // One department at a time: picking College hides Basic Education's programs and levels (and the other way round).
  const dept = () => {
    const d = r.depts[0];
    $$h("[data-k=depts]").forEach((b) => (b.disabled = locked || (!!d && b.dataset.v !== d)));
    $$h(".re-dept").forEach((x) => (x.hidden = !!d && x.dataset.dept !== d));
    $$h("[data-k=years]").forEach((b) => (b.hidden = !!d && b.dataset.dept !== d));
  };
  const changed = () => { mode(); dept(); count(); onChange?.(r); };
  $$h("[data-mode]").forEach((b) => (b.onclick = () => { r.mode = b.dataset.mode; $h(".re-hits").innerHTML = ""; $h("#reQ").value = ""; changed(); }));
  $$h(".re-chip").forEach((b) => (b.onclick = () => {
    const k = b.dataset.k, v = k === "years" ? Number(b.dataset.v) : b.dataset.v, on = !r[k].includes(v);
    r[k] = on ? [...r[k], v] : r[k].filter((x) => x !== v);
    b.setAttribute("aria-pressed", String(on));
    if (k === "depts" && on) {   // drop programs and levels of the other department
      const keep = (x) => x.dataset.dept === v;
      $$h("[data-k=courses], [data-k=years]").forEach((x) => { if (!keep(x) && x.getAttribute("aria-pressed") === "true") { const kk = x.dataset.k, vv = kk === "years" ? Number(x.dataset.v) : x.dataset.v; r[kk] = r[kk].filter((y) => y !== vv); x.setAttribute("aria-pressed", "false"); } });
    }
    changed();
  }));
  let qt;
  $h("#reQ").oninput = (e) => {
    clearTimeout(qt);
    const q = e.target.value.trim();
    if (q.length < 2) { $h(".re-hits").innerHTML = ""; return; }
    qt = setTimeout(async () => {
      let hits = [];
      try { hits = await api("/api/admin/students?q=" + encodeURIComponent(q)); } catch (x) { return toast(x.message, "error"); }
      $h(".re-hits").innerHTML = hits.map((s) => { names[s.studentNo] = s; const inc = r.include.includes(s.studentNo), exc = r.exclude.includes(s.studentNo);
        return `<div class="re-hit"><span class="grow"><b>${esc(personName(s.name))}</b><br><span class="small muted mono">${esc(s.studentNo)}</span> <span class="small muted">· ${esc(s.course)} ${esc(yearLabel(s.year))} · ${esc(s.section)}</span></span>
          <button type="button" class="btn btn-ghost btn-sm" data-pick="include" data-sn="${s.studentNo}" ${inc ? "disabled" : ""}>${inc ? "Added" : r.mode === "pick" ? "Choose" : "Add"}</button>
          ${r.mode === "pick" ? "" : `<button type="button" class="btn btn-ghost btn-sm" data-pick="exclude" data-sn="${s.studentNo}" ${exc ? "disabled" : ""}>${exc ? "Left out" : "Leave out"}</button>`}</div>`; }).join("") || '<p class="small muted">No student matches.</p>';
      $$h("[data-pick]").forEach((b) => (b.onclick = () => {
        const k = b.dataset.pick, other = k === "include" ? "exclude" : "include", sn = b.dataset.sn;
        r[other] = r[other].filter((x) => x !== sn);
        if (!r[k].includes(sn)) r[k] = [...r[k], sn];
        b.disabled = true; b.textContent = k === "include" ? "Added" : "Left out"; changed();
      }));
    }, 200);
  };
  mode(); dept(); count();
  return { get: () => structuredClone(r), picked: () => Object.values(names).filter((s) => r.include.includes(s.studentNo) || r.exclude.includes(s.studentNo)) };
}

// =============================================================
// SYSTEM COLORS — set by an admin in Settings → Appearance.
// Kept in localStorage so the next page paints with them at once.
// =============================================================
function applyColors(c) {
  if (!c) return;
  const r = document.documentElement.style;
  if (c.primary) r.setProperty("--brand-primary", c.primary);
  if (c.accent) r.setProperty("--brand-accent", c.accent);
  if (c.highlight) r.setProperty("--brand-highlight", c.highlight);
  // The admin menu's own background; its text turns dark or white, whichever is easier to read on it.
  const d = document.documentElement;
  if (!/^#[0-9a-f]{6}$/i.test(c.sidebar || "")) { delete d.dataset.sb; return; }
  const [R, G, B] = [1, 3, 5].map((i) => { const v = parseInt(c.sidebar.slice(i, i + 2), 16) / 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; });
  d.dataset.sb = 0.2126 * R + 0.7152 * G + 0.0722 * B > 0.18 ? "light" : "dark";
  r.setProperty("--brand-sidebar", c.sidebar);
}
try { applyColors(JSON.parse(localStorage.getItem("sti-colors"))); } catch {}   // before the menu is drawn
const Site = (() => {
  let p = null;
  return {
    load() {
      if (!p) p = fetch("/api/public/site", { headers: { "X-Election": ORG }, credentials: "same-origin" }).then((r) => r.json()).then((s) => {
        try { localStorage.setItem("sti-colors", JSON.stringify(s.colors)); } catch {}
        if (s.loader) window.StiLoader?.save(s.loader);
        applyColors(s.colors);
        return s;
      }).catch(() => ({ colors: null, banner: "/img/banner.jpg", tagline: "" }));
      return p;
    },
  };
})();
Site.load();

// =============================================================
// DRAG & DROP image upload:  dropZone(el, { onFile, accept }) — also opens the file picker on click.
// =============================================================
function dropZone(zone, { onFile, accept = "image/jpeg,image/png,image/webp", maxMb = 5 }) {
  const input = document.createElement("input");
  input.type = "file"; input.accept = accept; input.className = "sr-only"; input.tabIndex = -1;
  zone.appendChild(input);
  zone.setAttribute("tabindex", "0");
  zone.setAttribute("role", "button");
  const take = (f) => {
    if (!f) return;
    const okType = accept.split(",").some((t) => f.type === t.trim() || (t.trim().startsWith(".") && f.name.toLowerCase().endsWith(t.trim())));
    if (!okType) return toast(accept.includes("gif") ? "Use a JPG, PNG, GIF or WEBP image." : "Use a JPG, PNG or WEBP image.", "error");
    if (f.size > maxMb * 1024 * 1024) return toast(`The image must be ${maxMb} MB or smaller.`, "error");
    onFile(f);
  };
  zone.addEventListener("click", (e) => { if (e.target !== input) input.click(); });
  zone.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); input.click(); } });
  input.addEventListener("change", () => take(input.files[0]));
  ["dragenter", "dragover"].forEach((ev) => zone.addEventListener(ev, (e) => { e.preventDefault(); zone.classList.add("drag"); }));
  ["dragleave", "drop"].forEach((ev) => zone.addEventListener(ev, (e) => { e.preventDefault(); zone.classList.remove("drag"); }));
  zone.addEventListener("drop", (e) => take(e.dataTransfer.files[0]));
}
function previewFile(f) { return URL.createObjectURL(f); }

// =============================================================
// SMOOTH SCROLLING (Lenis) and scroll reveals (GSAP) on voter pages.
// Loaded from /vendor so it works without internet.
// =============================================================
let lenis = null;
function smoothScroll() {
  if (reduceMotion || !window.Lenis || lenis) return;
  lenis = new Lenis({ duration: 1.05, easing: (t) => Math.min(1, 1.001 - Math.pow(2, -10 * t)), smoothWheel: true });
  const raf = (t) => { lenis.raf(t); requestAnimationFrame(raf); };
  requestAnimationFrame(raf);
  if (window.ScrollTrigger) lenis.on("scroll", ScrollTrigger.update);
  // In-page links (#pos-12) glide instead of jumping.
  document.addEventListener("click", (e) => {
    const a = e.target.closest('a[href^="#"]');
    if (!a || a.getAttribute("href").length < 2) return;
    const t = document.querySelector(a.getAttribute("href"));
    if (t) { e.preventDefault(); lenis.scrollTo(t, { offset: -96 }); history.replaceState(null, "", a.getAttribute("href")); }
  });
}

/** Staggered entrance for the elements marked data-enter="1", data-enter="2"… (GSAP). */
function enterTimeline(root = document) {
  const els = $$("[data-enter]", root).sort((a, b) => a.dataset.enter - b.dataset.enter);
  if (!els.length) return;
  if (reduceMotion || !window.gsap) { els.forEach((e) => (e.style.opacity = 1)); return; }
  gsap.fromTo(els, { opacity: 0, y: 26, filter: "blur(6px)" },
    { opacity: 1, y: 0, filter: "blur(0px)", duration: 0.85, ease: "power3.out", stagger: 0.09, clearProps: "filter,transform" });
}

// Brand marks for the sign-in buttons
function googleLogo() { return '<svg class="brand-logo" viewBox="0 0 48 48" aria-hidden="true"><path fill="#FFC107" d="M43.6 20.5H42V20H24v8h11.3C33.7 32.7 29.2 36 24 36c-6.6 0-12-5.4-12-12s5.4-12 12-12c3.1 0 5.8 1.2 7.9 3.1l5.7-5.7C34 6.1 29.3 4 24 4 12.9 4 4 12.9 4 24s8.9 20 20 20 20-8.9 20-20c0-1.3-.1-2.4-.4-3.5z"/><path fill="#FF3D00" d="m6.3 14.7 6.6 4.8C14.7 15.1 19 12 24 12c3.1 0 5.8 1.2 7.9 3.1l5.7-5.7C34 6.1 29.3 4 24 4 16.3 4 9.7 8.3 6.3 14.7z"/><path fill="#4CAF50" d="M24 44c5.2 0 9.9-2 13.4-5.2l-6.2-5.2C29.2 35.1 26.7 36 24 36c-5.2 0-9.6-3.3-11.3-8l-6.5 5C9.5 39.6 16.2 44 24 44z"/><path fill="#1976D2" d="M43.6 20.5H42V20H24v8h11.3c-.8 2.2-2.2 4.2-4.1 5.6l6.2 5.2C37 39.2 44 34 44 24c0-1.3-.1-2.4-.4-3.5z"/></svg>'; }
function microsoftLogo() { return '<svg class="brand-logo" viewBox="0 0 23 23" aria-hidden="true"><path fill="#F25022" d="M1 1h10v10H1z"/><path fill="#7FBA00" d="M12 1h10v10H12z"/><path fill="#00A4EF" d="M1 12h10v10H1z"/><path fill="#FFB900" d="M12 12h10v10H12z"/></svg>'; }

// =============================================================
// BLOCK / SECTION dropdown, filled from the database (/api/admin/lookups).
// College: A-{year}01 (1st sem) and A-{year}02 (2nd sem) plus any block already used.
// Basic Education: the sections already used for that program and level, or "Other…".
// The value the form sends is in the hidden input name="section".
// =============================================================
let LOOKUPS = null;
async function lookups(refresh) {
  if (!LOOKUPS || refresh) LOOKUPS = await api("/api/admin/lookups");
  return LOOKUPS;
}
function sectionFieldHtml(value, label = "Block / Section") {
  return `<div class="field"><label id="secLbl">${label}</label>
    <select class="select" data-sec-sel required></select>
    <input class="input hidden" data-sec-other maxlength="8" placeholder="Type the block or section" style="margin-top:8px">
    <input type="hidden" name="section" value="${esc(value || "")}"><span class="hint" id="secHint"></span></div>`;
}
function wireSection(el, L, getCourse, getYear) {
  const sel = $("[data-sec-sel]", el), other = $("[data-sec-other]", el), hidden = $("[name=section]", el);
  const sync = () => (hidden.value = sel.value === "__other" ? other.value.trim().toUpperCase() : sel.value);
  const fill = () => {
    const c = L.courses.find((x) => x.code === getCourse()), y = Number(getYear());
    if (!c) return;
    const college = c.dept === "College";
    const base = college ? [`A-${y}01`, `A-${y}02`] : [];
    const used = L.sections[`${c.code}|${y}`] || [];
    const list = [...new Set([...base, ...used])];
    if (!college && !list.length) list.push("1");
    const want = hidden.value || (college ? `A-${y}01` : list[0]);
    const inList = list.includes(want);
    sel.innerHTML = list.map((s) => `<option value="${esc(s)}" ${s === want ? "selected" : ""}>${esc(college ? blockText(s) : `Section ${s}`)}</option>`).join("") +
      `<option value="__other" ${!inList && want ? "selected" : ""}>Other…</option>`;
    if (!inList && want) other.value = want;
    other.classList.toggle("hidden", sel.value !== "__other");
    $("#secLbl", el).textContent = college ? "Block" : "Section";
    $("#secHint", el).textContent = college ? "Year + semester: A-" + y + "01 is 1st sem, A-" + y + "02 is 2nd sem." : "Sections already used for this program and level.";
    sync();
  };
  sel.onchange = () => { other.classList.toggle("hidden", sel.value !== "__other"); if (sel.value === "__other") other.focus(); sync(); };
  other.oninput = () => { other.value = other.value.toUpperCase().replace(/[^A-Z0-9-]/g, ""); sync(); };
  // Call refill(true) when the program or level changes (picks that level's first block again).
  return (reset) => { if (reset) hidden.value = ""; fill(); };
}
function blockText(s) {
  const m = /^A-(\d)0(\d)$/.exec(s);
  if (!m) return s;
  return `${s} — ${m[2] === "1" ? "1st" : "2nd"} sem`;
}
function sectionValid(el) {
  const v = $("[name=section]", el).value;
  if (!v) { toast("Choose a block / section (or type one under Other…).", "error"); $("[data-sec-sel]", el).focus(); return false; }
  return true;
}
