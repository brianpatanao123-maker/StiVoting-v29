/* Loading screen: the LoVote logo (the ballot paper slides into the box) with its bottom line as the progress bar,
   over soft color blobs taken from the System colors (Settings → Appearance).
   Loaded in <head> on every page, before the page itself, so it covers the page while it loads.
   The look is chosen by a Head Admin in Settings → Appearance and cached in localStorage ("sti-loader"),
   so the screen can appear before any request is made. */
(function () {
  "use strict";
  var DEFAULTS = {
    enabled: true, background: "match", logo: "primary", bar: "sti",
    motion: "fill", size: "md", message: "", minMs: 900,
    logoColor: "#0072BC", barColor: "#FCAF17",
  };
  var SIZES = { sm: 200, md: 260, lg: 340 };
  var HEX = /^#[0-9a-fA-F]{6}$/;

  function read(key) { try { return JSON.parse(localStorage.getItem(key) || "null"); } catch (e) { return null; } }
  function cfgFrom(o) { var c = {}, k; for (k in DEFAULTS) c[k] = DEFAULTS[k]; if (o) for (k in o) if (o[k] != null && k in DEFAULTS) c[k] = o[k]; return c; }
  function colors(over) { var c = over || read("sti-colors") || {}; return { primary: c.primary || "#0072BC", accent: c.accent || "#FFF200", highlight: c.highlight || "#FCAF17" }; }
  function isDark() { return document.documentElement.dataset.theme === "dark"; }
  function reduced() { try { return matchMedia("(prefers-reduced-motion: reduce)").matches; } catch (e) { return false; } }
  function mix(color, pct) { return "color-mix(in srgb," + color + " " + pct + "%,transparent)"; }

  // Resolves the settings into actual colors for one render.
  // The background always uses the System colors; light and dark each get their own logo and line colors.
  function palette(cfg, over) {
    var c = colors(over), kind = cfg.background === "match" ? (isDark() ? "dark" : "light") : cfg.background;
    var onDark = kind === "brand" || kind === "dark";
    var bg = kind === "brand" ? c.primary
      : kind === "dark" ? "color-mix(in srgb," + c.primary + " 10%,#0b121b)"
      : "color-mix(in srgb," + c.primary + " 4%,#ffffff)";
    var blobs = kind === "brand" ? [mix("#ffffff", 14), mix(c.accent, 28), mix(c.highlight, 30)]
      : kind === "dark" ? [mix(c.primary, 55), mix(c.accent, 14), mix(c.highlight, 16)]
      : [mix(c.primary, 22), mix(c.accent, 45), mix(c.highlight, 30)];

    var logo;
    if (cfg.logo === "custom" && HEX.test(cfg.logoColor || "")) logo = cfg.logoColor;
    else {
      logo = { primary: c.primary, ink: "#1d2733", white: "#ffffff", accent: c.accent, highlight: c.highlight }[cfg.logo] || c.primary;
      if (onDark && (logo === c.primary || logo === "#1d2733")) logo = "#ffffff";   // keep the logo visible on dark
      if (!onDark && (logo === "#ffffff" || logo === c.accent)) logo = c.primary;
    }

    var fill, solid;
    if (cfg.bar === "custom" && HEX.test(cfg.barColor || "")) fill = solid = cfg.barColor;
    else if (cfg.bar === "accent") fill = solid = c.accent;
    else if (cfg.bar === "highlight") fill = solid = c.highlight;
    else if (cfg.bar === "primary") fill = solid = onDark ? c.accent : c.primary;
    else { fill = "linear-gradient(90deg," + c.accent + "," + c.highlight + ")"; solid = c.highlight; }

    return { bg: bg, kind: kind, blobs: blobs, logo: logo, fill: fill, solid: solid, text: onDark ? "rgba(255,255,255,.8)" : "#5b6573" };
  }

  var LAYER = "position:absolute;inset:0;background:var(--stl-logo);-webkit-mask-size:100% 100%;mask-size:100% 100%;-webkit-mask-repeat:no-repeat;mask-repeat:no-repeat";
  var CSS = [
    ".stl{position:fixed;inset:0;z-index:2147483000;display:grid;place-items:center;background:var(--stl-bg);color-scheme:light;container-type:size;transition:opacity .45s cubic-bezier(.2,.7,.2,1),visibility 0s linear .45s;font-family:'Century Gothic','Futura','Avenir',Helvetica,Arial,sans-serif;overflow:hidden;padding:env(safe-area-inset-top,0) 16px env(safe-area-inset-bottom,0)}",
    ".stl[data-kind=dark],.stl[data-kind=brand]{color-scheme:dark}",
    ".stl.in-box{position:absolute;z-index:1;border-radius:inherit;padding:0}",
    ".stl.gone{opacity:0;visibility:hidden}",
    ".stl-bg{position:absolute;inset:0;overflow:hidden;pointer-events:none}",
    ".stl-blob{position:absolute;border-radius:50%;filter:blur(calc(60px*var(--stl-k,1)));will-change:transform;animation:stl-drift 11s ease-in-out infinite alternate}",
    ".stl-b1{width:60vmax;height:60vmax;left:-15vmax;top:-20vmax;width:60cqmax;height:60cqmax;left:-15cqmax;top:-20cqmax;background:var(--stl-b1)}",
    ".stl-b2{width:45vmax;height:45vmax;right:-12vmax;top:10vmax;width:45cqmax;height:45cqmax;right:-12cqmax;top:10cqmax;background:var(--stl-b2);animation-delay:-4s;animation-direction:alternate-reverse}",
    ".stl-b3{width:50vmax;height:50vmax;left:15vmax;bottom:-28vmax;width:50cqmax;height:50cqmax;left:15cqmax;bottom:-28cqmax;background:var(--stl-b3);animation-delay:-7s}",
    ".stl-wrap{position:relative;width:min(var(--stl-w),72vw);width:min(var(--stl-w),72cqw);display:flex;flex-direction:column;align-items:center;animation:stl-in .7s cubic-bezier(.2,.8,.2,1) both}",
    ".stl.cont .stl-wrap,.stl.cont .stl-msg{animation:none}",
    ".stl-logo{position:relative;width:100%;aspect-ratio:720/577}",
    ".stl-knock{position:absolute;inset:0;-webkit-mask:url(/img/lovote-knock.png) 0 0/100% 100% no-repeat;mask:url(/img/lovote-knock.png) 0 0/100% 100% no-repeat}",
    ".stl-paper{" + LAYER + ";-webkit-mask-image:url(/img/lovote-paper.png);mask-image:url(/img/lovote-paper.png);animation:stl-slot 2.6s ease-in-out infinite}",
    ".stl-rest{" + LAYER + ";-webkit-mask-image:url(/img/lovote-rest.png);mask-image:url(/img/lovote-rest.png)}",
    ".stl-track{position:relative;width:100%;height:max(6px,calc(var(--stl-w)*.031));margin-top:calc(var(--stl-w)*.031);border-radius:99px;background:color-mix(in srgb,var(--stl-logo) 16%,transparent);overflow:hidden}",
    ".stl-fill{position:absolute;inset:0 auto 0 0;width:calc(var(--stl-p,0)*100%);border-radius:inherit;background:var(--stl-fill);overflow:hidden;transition:width .35s cubic-bezier(.3,.7,.2,1)}",
    ".stl-fill::after{content:'';position:absolute;inset:0;background:linear-gradient(90deg,transparent,rgba(255,255,255,.65),transparent);transform:translateX(-100%);animation:stl-sheen 1.3s ease-in-out infinite}",
    ".stl[data-motion=sweep] .stl-fill{width:38%;animation:stl-sweep 1.15s cubic-bezier(.45,0,.25,1) infinite}",
    ".stl[data-motion=pulse] .stl-fill{width:100%;animation:stl-pulse 1.2s ease-in-out infinite}",
    ".stl[data-motion=sweep] .stl-fill::after,.stl[data-motion=pulse] .stl-fill::after{display:none}",
    ".stl.done .stl-fill{width:100%!important;left:0!important;transform:none!important;opacity:1!important;animation:none!important}",
    ".stl.done .stl-wrap{transform:translateY(-6px) scale(1.02);transition:transform .5s cubic-bezier(.2,.8,.2,1)}",
    ".stl-msg{margin-top:18px;min-height:1em;font-size:13px;letter-spacing:.02em;color:var(--stl-text);text-align:center;text-wrap:balance}",
    ".stl-msg:empty{display:none}",
    ".stl-sr{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0)}",
    "@keyframes stl-in{from{opacity:0;transform:translateY(10px)}to{opacity:1;transform:none}}",
    "@keyframes stl-slot{0%,100%{transform:translateY(0)}50%{transform:translateY(7%)}}",
    "@keyframes stl-sheen{to{transform:translateX(100%)}}",
    "@keyframes stl-sweep{0%{left:-38%}100%{left:100%}}",
    "@keyframes stl-pulse{0%,100%{opacity:.35}50%{opacity:1}}",
    "@keyframes stl-drift{to{transform:translate(4%,-3%) scale(1.05)}}",
    "@media (prefers-reduced-motion:reduce){.stl-blob,.stl-paper,.stl-wrap,.stl-fill::after,.stl-msg{animation:none!important}.stl[data-motion] .stl-fill{animation:none;left:0;width:calc(var(--stl-p,0)*100%);opacity:1}}",
  ].join("\n");

  function ensureStyle() {
    if (document.getElementById("stl-style")) return;
    var s = document.createElement("style"); s.id = "stl-style"; s.textContent = CSS;
    (document.head || document.documentElement).appendChild(s);
  }

  // Builds the loading screen element (not yet placed on the page).
  function build(cfg, scale, over) {
    ensureStyle();
    var p = palette(cfg, over), el = document.createElement("div"), k = scale || 1, w = (SIZES[cfg.size] || SIZES.md) * k;
    el.className = "stl";
    el.dataset.motion = reduced() ? "fill" : cfg.motion;
    el.dataset.kind = p.kind;
    el.setAttribute("role", "progressbar"); el.setAttribute("aria-label", "Loading"); el.setAttribute("aria-valuemin", "0"); el.setAttribute("aria-valuemax", "100");
    var st = el.style;
    st.setProperty("--stl-bg", p.bg); st.setProperty("--stl-logo", p.logo); st.setProperty("--stl-fill", p.fill);
    st.setProperty("--stl-b1", p.blobs[0]); st.setProperty("--stl-b2", p.blobs[1]); st.setProperty("--stl-b3", p.blobs[2]);
    st.setProperty("--stl-text", p.text); st.setProperty("--stl-w", w + "px"); st.setProperty("--stl-k", k);
    el.innerHTML = '<div class="stl-bg" aria-hidden="true"><div class="stl-blob stl-b1"></div><div class="stl-blob stl-b2"></div><div class="stl-blob stl-b3"></div></div>'
      + '<div class="stl-wrap"><div class="stl-logo" aria-hidden="true"><div class="stl-knock"><div class="stl-paper"></div></div><div class="stl-rest"></div></div>'
      + '<div class="stl-track"><div class="stl-fill"></div></div><div class="stl-msg"></div></div><span class="stl-sr">Loading…</span>';
    el.querySelector(".stl-msg").textContent = cfg.message || "";
    return el;
  }
  function setP(el, v) { el.style.setProperty("--stl-p", v.toFixed(3)); el.setAttribute("aria-valuenow", Math.round(v * 100)); }

  // Runs a loading screen: fills while waiting, finishes when `until` resolves, then fades away.
  function run(el, cfg, until) {
    var t0 = Date.now(), p = 0.06, done = false;
    setP(el, p);
    var tick = setInterval(function () { if (!done) { p += (0.9 - p) * 0.07; setP(el, p); } }, 110);
    function finish() {
      if (done) return; done = true; clearInterval(tick);
      var wait = Math.max(0, (cfg.minMs || 0) - (Date.now() - t0));
      setTimeout(function () {
        setP(el, 1); el.classList.add("done");
        setTimeout(function () {
          el.classList.add("gone");
          document.documentElement.removeAttribute("aria-busy");
          setTimeout(function () { el.remove(); }, 500);
        }, reduced() ? 120 : 380);
      }, wait);
    }
    until(function (v) { if (!done && v > p) { p = v; setP(el, p); } }, finish);
    setTimeout(finish, 9000);   // never keep the page covered for long
    return finish;
  }

  // --- On page load -------------------------------------------------------
  // Shown only (1) when the site is opened from outside (typed or pasted address, a search result,
  // a bookmark), (2) right after signing in, and (3) right after signing out (admin or voter).
  // Moving between pages inside the app, going Back, or reloading doesn't show it.
  var cfg = cfgFrom(read("sti-loader"));
  var navType = "navigate";
  try { var ne = performance.getEntriesByType("navigation")[0]; if (ne) navType = ne.type; } catch (e) {}
  var fromOutside = false;
  try { fromOutside = !document.referrer || new URL(document.referrer).origin !== location.origin; } catch (e) { fromOutside = true; }
  var flag = null;
  try { flag = sessionStorage.getItem("sti-loader-next"); sessionStorage.removeItem("sti-loader-next"); } catch (e) {}
  if (cfg.enabled && (flag || (navType === "navigate" && fromOutside))) {
    var el = build(cfg);
    if (flag === "cont") el.classList.add("cont");   // already on screen from the previous page: no entrance
    document.documentElement.setAttribute("aria-busy", "true");
    document.documentElement.appendChild(el);
    run(el, cfg, function (progress, finish) {
      document.addEventListener("DOMContentLoaded", function () { progress(0.6); });
      if (document.readyState === "complete") finish();
      else window.addEventListener("load", finish);
    });
    // Coming back with the Back button shows the page straight away.
    window.addEventListener("pageshow", function (e) { if (e.persisted && el.isConnected) el.remove(); });
  }

  window.StiLoader = {
    defaults: DEFAULTS,
    config: function () { return cfgFrom(read("sti-loader")); },
    // Call right before going to the next page after a successful sign-in.
    next: function () { try { sessionStorage.setItem("sti-loader-next", "1"); } catch (e) {} },
    // Signing out: covers this page now and keeps covering the next page until it's ready.
    leave: function () {
      var c = cfgFrom(read("sti-loader"));
      if (!c.enabled) return;
      try { sessionStorage.setItem("sti-loader-next", "cont"); } catch (e) {}
      if (document.querySelector(".stl:not(.in-box)")) return;
      var x = build(c); document.documentElement.appendChild(x);
      run(x, c, function () {});   // the next page takes over; the 9 s safety net still applies
    },
    save: function (c) { try { localStorage.setItem("sti-loader", JSON.stringify(cfgFrom(c))); } catch (e) {} },
    // Looping preview inside a box; it never goes blank. Calling it again redraws it with new settings.
    preview: function (host, c, scale, over) {
      clearInterval(host._stlTimer);
      if (getComputedStyle(host).position === "static") host.style.position = "relative";   // keep the preview inside its box
      host.style.overflow = "hidden";
      host.querySelectorAll(".stl").forEach(function (x) { x.remove(); });
      var conf = cfgFrom(c), x = build(conf, scale || 0.55, over), p = 0, hold = 0;
      x.classList.add("in-box"); x.classList.add("cont"); x.setAttribute("aria-hidden", "true");
      x.querySelector(".stl-fill").style.transition = "none";
      host.appendChild(x);
      setP(x, 0);
      if (reduced()) { setP(x, 0.6); return; }
      host._stlTimer = setInterval(function () {
        if (!host.isConnected) return clearInterval(host._stlTimer);
        if (p >= 1) { if (++hold > 25) { p = 0; hold = 0; } }
        else p = Math.min(1, p + Math.random() * 0.024);
        setP(x, p);
      }, 40);
    },
    // Full-screen demo with the given settings.
    demo: function (c, over) {
      var x = build(cfgFrom(c), 1, over); document.body.appendChild(x);
      run(x, cfgFrom(c), function (progress, finish) { setTimeout(finish, 2200); });
    },
  };
})();
