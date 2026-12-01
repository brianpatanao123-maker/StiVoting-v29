// My profile: drawn in the window that opens from any admin page, or on profile.html
// (the address Google and Microsoft send people back to).
window.Profile = (function (top$, top$$) {
let ME, P, BOX;   // BOX: where the profile is drawn, the page or the window
const $ = (s, r = BOX) => top$(s, r), $$ = (s, r = BOX) => top$$(s, r);   // ids are looked up inside it, so they can't clash with the page behind
const VIA = { council: "council sign-in", password: "e-mail and password", google: "Google", microsoft: "Microsoft" };
const viaIcon = (v) => (v === "google" ? googleLogo() : v === "microsoft" ? microsoftLogo() : icon("lock"));
const deviceIcon = () => '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/></svg>';
const camIcon = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 8h3l2-3h6l2 3h3v11H4z"/><circle cx="12" cy="13" r="3.5"/></svg>';


// One Google / Microsoft row: linked account (with Unlink), or a Link button, or "not set up".
function providerRow(k, name, logo) {
  const link = P.links?.[k];
  if (!P.providers[k]) return `<div class="method">${logo}<span class="grow"><b>${name}</b><small>Not set up yet</small></span>${P.isOwner ? '<a class="btn btn-ghost btn-sm" href="/admin/settings.html#security">Set up</a>' : '<span class="pill">Off</span>'}</div>`;
  if (link) return `<div class="method">${logo}<span class="grow"><b>${name}</b><small>Linked to ${esc(link.email || `your ${name} account`)} · ${esc(fmtDate(link.at))}</small></span><span class="pill pill-green">Linked</span><button class="btn btn-ghost btn-sm" data-unlink="${k}" data-name="${name}">Unlink</button></div>`;
  return `<div class="method">${logo}<span class="grow"><b>${name}</b><small>${P.email ? `Works with the ${name} account for ${esc(maskEmail(P.email))}. Use a different one? Link it.` : `Link your ${name} account to use Continue with ${name}.`}</small></span><a class="btn btn-ghost btn-sm" href="/api/admin/oauth/${k}/start?link=true">Link ${name}</a></div>`;
}

async function load() {
  try { P = await api("/api/admin/profile/"); } catch (e) { return toast(e.message, "error"); }
  render();
}

function render() {
  const roleText = P.isOwner ? "Head Admin — can approve admins, give or remove access, and change every setting." : "Administrator — can run the election, manage the ballot and voters.";
  BOX.innerHTML = `
    <div class="page-head"><div class="grow"><h1>My profile</h1><p class="muted">Your photo, name, account, sign-ins and access.</p></div></div>
    <div class="prof-grid">
      <div>
        <section class="card">
          <div class="prof-id">
            <div class="prof-photo" id="ph" tabindex="0" role="button" aria-label="Change photo">${meAvatar(P)}<span class="cam">${camIcon}</span></div>
            <div style="min-width:0">
              <h2>${esc(P.name)}</h2>
              <div class="muted mono">@${esc(P.username)}</div>
              <div class="acts">
                <button class="btn btn-ghost btn-sm" id="chg">${icon("upload")} ${P.photo ? "Change photo" : "Add photo"}</button>
                ${P.photo ? `<button class="btn btn-ghost btn-sm" id="rmp">${icon("trash")} Remove</button>` : ""}
              </div>
              <p class="small muted" style="margin-top:8px">JPG, PNG or WEBP, up to 5 MB. Drag a picture onto your photo, or click it.</p>
            </div>
          </div>
          <form class="card-body form-grid" id="nf" novalidate>
            <div class="field span-2"><label for="nm">Full name</label><input class="input" id="nm" maxlength="100" value="${esc(P.name)}" autocomplete="name"><span class="hint">Shown in the sidebar and on records you change.</span></div>
            <div class="span-2"><button class="btn btn-primary" id="saveN" disabled>Save name</button></div>
          </form>
        </section>

        <section class="card" id="account">
          <div class="card-head"><h3>Account</h3></div>
          <div class="acct-row"><b>Username</b><span class="val mono">${esc(P.username)}</span><button class="btn btn-ghost btn-sm" data-edit="username" aria-label="Edit username">Edit</button></div>
          <div class="acct-row"><b>E-mail</b><span class="val"><span id="emVal">${P.email ? esc(maskEmail(P.email)) : '<span class="muted">Not set</span>'}</span>${P.email ? '<button class="link-btn" id="reveal" type="button" aria-pressed="false">Reveal</button>' : ""}${P.email ? (P.emailVerified ? "" : '<span class="pill pill-amber">Not confirmed</span>') : ""}</span><button class="btn btn-ghost btn-sm" data-edit="email" aria-label="Edit e-mail">Edit</button></div>
          <div class="acct-row"><b>Password</b><span class="val">${ME.usingDefaultPassword ? '<span class="pill pill-amber">Still the default</span>' : '<span class="muted" aria-label="Hidden">••••••••</span>'}</span><button class="btn btn-ghost btn-sm" data-edit="password" aria-label="Change password">Edit</button></div>
        </section>

        <section class="card">
          <div class="card-head"><h3>Access</h3><span class="pill ${P.isOwner ? "pill-yellow" : "pill-blue"}">${P.isOwner ? "Head Admin" : "Administrator"}</span></div>
          <dl class="pkv">
            <dt>Role</dt><dd>${esc(roleText)}</dd>
            <dt>Status</dt><dd><span class="pill pill-green">${esc(P.status)}</span></dd>
            <dt>Admin since</dt><dd>${esc(fmtDate(P.createdAt)) || "—"}</dd>
            ${P.approvedBy ? `<dt>Approved by</dt><dd>${esc(P.approvedBy)}${P.approvedAt ? ` · ${esc(fmtDate(P.approvedAt))}` : ""}</dd>` : ""}
          </dl>
        </section>
      </div>

      <div>
        <section class="card">
          <div class="card-head"><h3>Sign-in activity</h3></div>
          <div class="device now"><span class="ic">${deviceIcon()}</span><span class="grow"><b>${esc(P.current.device)}</b> <span class="pill pill-blue" style="margin-left:4px">This device</span>
            <span class="small muted">Signed in with ${esc(VIA[P.current.via] || P.current.via)}${P.current.since ? ` · ${esc(fmtDateTime(P.current.since))}` : ""}</span></span></div>
          ${P.signIns.slice(1, 5).map((x) => `<div class="device"><span class="ic">${viaIcon(x.via)}</span><span class="grow"><b>${esc(x.device)}</b>
            <span class="small muted">${esc(VIA[x.via] || x.via)} · ${esc(fmtDateTime(x.at))}${x.ip ? ` · ${esc(x.ip)}` : ""}</span></span></div>`).join("")}
          <div class="card-body" style="border-top:1px solid var(--border-2)">
            <p class="small muted" style="margin-bottom:10px">See a sign-in you don't recognise? Sign out everywhere else. This device stays signed in.</p>
            <button class="btn btn-ghost" id="soo">${icon("logout")} Sign out other devices</button>
          </div>
        </section>

        <section class="card">
          <div class="card-head"><h3>Ways to sign in</h3></div>
          <div class="method">${icon("lock")}<span class="grow"><b>E-mail and password</b><small>${P.email ? `${esc(maskEmail(P.email))} or @${esc(P.username)}` : "Add an e-mail in Account above"}</small></span><button class="btn btn-ghost btn-sm" data-edit="password">Change password</button></div>
          ${providerRow("google", "Google", googleLogo())}
          ${providerRow("microsoft", "Microsoft", microsoftLogo())}
        </section>
      </div>
    </div>`;
  fadeIn(BOX);
  wire();
}

function wire() {
  const nm = $("#nm"), saveN = $("#saveN");
  nm.oninput = () => (saveN.disabled = !nm.value.trim() || nm.value.trim() === P.name);
  $("#nf").onsubmit = (e) => e.preventDefault();
  saveN.onclick = async (ev) => {
    ev.preventDefault();
    const done = busy(saveN, "Saving");
    try { const r = await api("/api/admin/profile/", { method: "PUT", body: { name: nm.value.trim() } }); P.name = r.name; ME.name = r.name; refreshMe(); toast("Name saved.", "ok"); render(); }
    catch (e) { done(); toast(e.message, "error"); }
  };

  const upload = async (f) => {
    const fd = new FormData(); fd.append("file", f);
    $("#ph .avatar").innerHTML = `<img src="${previewFile(f)}" alt="">`;
    try { const r = await api("/api/admin/profile/photo", { body: fd }); P.photo = r.photo; ME.photo = r.photo; refreshMe(); toast("Photo saved.", "ok"); render(); }
    catch (e) { toast(e.message, "error"); render(); }
  };
  dropZone($("#ph"), { maxMb: 5, onFile: upload });
  $("#chg").onclick = () => $("#ph input[type=file]").click();
  $("#rmp")?.addEventListener("click", async () => {
    try { await api("/api/admin/profile/photo", { method: "DELETE" }); P.photo = null; ME.photo = null; refreshMe(); toast("Photo removed.", "ok"); render(); }
    catch (e) { toast(e.message, "error"); }
  });

  // Account: e-mail hidden until Reveal; each Edit opens its own small form.
  $("#reveal")?.addEventListener("click", (ev) => {
    const on = ev.currentTarget.getAttribute("aria-pressed") !== "true";
    ev.currentTarget.setAttribute("aria-pressed", String(on));
    ev.currentTarget.textContent = on ? "Hide" : "Reveal";
    $("#emVal").textContent = on ? P.email : maskEmail(P.email);
  });
  $$("[data-edit]").forEach((b) => (b.onclick = () => EDIT[b.dataset.edit]()));
  $$("[data-unlink]").forEach((b) => (b.onclick = async () => {
    const name = b.dataset.name;
    if (!(await confirmModal(`Unlink ${name}?`, `Continue with ${name} will then only work if that ${name} account uses your admin e-mail.`, "Unlink", true))) return;
    try { await api(`/api/admin/profile/link/${b.dataset.unlink}`, { method: "DELETE" }); toast(`${name} unlinked.`, "ok"); await load(); }
    catch (e) { toast(e.message, "error"); }
  }));

  $("#soo").onclick = async (ev) => {
    if (!(await confirmModal("Sign out other devices?", "Every other browser signed in as you will be signed out on its next click. This device stays signed in.", "Sign them out", true))) return;
    const done = busy(ev.currentTarget, "Signing out");
    try { await api("/api/admin/profile/signout-others", { method: "POST" }); toast("Other devices are signed out.", "ok"); await load(); }
    catch (e) { done(); toast(e.message, "error"); }
  };
}

// "**********@school.edu": the name part is hidden, the domain stays so you know which inbox it is.
function maskEmail(e) { const [name, domain] = String(e || "").split("@"); return "*".repeat(Math.max(4, name.length)) + "@" + (domain || ""); }

// One small form per Edit button. Each asks for the current password, like the server does.
const pwInput = (id, label, auto) => `<div class="field"><label for="${id}">${label}</label><input class="input" id="${id}" type="password" autocomplete="${auto}" maxlength="128"></div>`;
function editForm(title, fields, okLabel, onSave) {
  const close = openModal({
    title,
    body: `<form class="stack" id="ef" novalidate>${fields}</form>`,
    foot: `<button class="btn btn-ghost" data-close>Cancel</button><button class="btn btn-primary" id="efGo">${okLabel}</button>`,
    onMount: (bd) => {
      const go = async (ev) => { ev.preventDefault(); const done = busy($("#efGo", bd), "Saving"); try { if (await onSave(bd)) close(); else done(); } catch (e) { done(); toast(e.message, "error"); } };
      $("#efGo", bd).onclick = go;
      $("#ef", bd).onsubmit = go;
    },
  });
}
const EDIT = {
  username: () => editForm("Change your username",
    `<div class="field"><label for="eu">New username</label><input class="input mono" id="eu" maxlength="30" autocapitalize="none" spellcheck="false" autocomplete="username" value="${esc(P.username)}"><span class="hint">3–30 letters, numbers, dots, dashes or underscores. You can sign in with it or your e-mail.</span></div>${pwInput("eup", "Your password", "current-password")}`,
    "Save username", async (bd) => {
      const u = $("#eu", bd).value.trim().toLowerCase();
      if (!/^[a-z0-9][a-z0-9._-]{2,29}$/.test(u)) { toast("Use 3–30 letters, numbers, dots, dashes or underscores, starting with a letter or number.", "error"); return false; }
      if (!$("#eup", bd).value) { toast("Enter your password to confirm it's you.", "error"); return false; }
      const r = await api("/api/admin/profile/username", { method: "PUT", body: { username: u, password: $("#eup", bd).value } });
      P.username = ME.username = r.username; toast("Username changed.", "ok"); render(); return true;
    }),
  email: () => {
    let sent = false;
    editForm("Change your e-mail",
      `<p class="muted small">You sign in with this e-mail, and password-reset codes are sent to it. We'll send a 6-digit code to check it.</p>
       <div class="field"><label for="ee">New e-mail</label><input class="input" id="ee" type="email" maxlength="254" autocomplete="email" placeholder="name@school.edu"></div>${pwInput("eep", "Your password", "current-password")}
       <div class="field hidden" id="ecRow"><label for="ec">6-digit code from the e-mail</label><input class="input code-input" id="ec" inputmode="numeric" autocomplete="one-time-code" maxlength="6" style="max-width:220px"></div>`,
      "Send code", async (bd) => {
        if (!sent) {
          const email = $("#ee", bd).value.trim();
          if (!/^[^\s@]+@[^\s@]+\.[A-Za-z]{2,}$/.test(email)) { toast("Enter a valid e-mail address.", "error"); return false; }
          if (!$("#eep", bd).value) { toast("Enter your password to confirm it's you.", "error"); return false; }
          const r = await api("/api/admin/account/email", { body: { email, password: $("#eep", bd).value } });
          P.email = ME.email = email.toLowerCase(); P.emailVerified = ME.emailVerified = false; sent = true;
          $("#ecRow", bd).classList.remove("hidden"); $("#efGo", bd).textContent = "Confirm";
          $("#ec", bd).oninput = (e) => (e.target.value = e.target.value.replace(/\D/g, "").slice(0, 6));
          $("#ec", bd).focus();
          toast(r.message + (r.outbox ? " (Test mode: see the server window.)" : ""), "ok");
          return false;
        }
        await api("/api/admin/account/verify", { body: { code: $("#ec", bd).value } });
        P.emailVerified = ME.emailVerified = true; toast("E-mail confirmed.", "ok"); render(); return true;
      });
  },
  password: () => editForm("Change your password",
    `${pwInput("pc", "Current password", "current-password")}${pwInput("pn", "New password", "new-password")}<span class="hint" style="margin-top:-8px">At least 8 characters, with a letter and a number.</span>${pwInput("pa", "Repeat new password", "new-password")}`,
    "Change password", async (bd) => {
      const cur = $("#pc", bd).value, nw = $("#pn", bd).value;
      if (!cur || !nw) { toast("Fill in your current and new password.", "error"); return false; }
      if (nw.length < 8 || !/[A-Za-z]/.test(nw) || !/\d/.test(nw)) { toast("Use at least 8 characters with a letter and a number.", "error"); return false; }
      if (nw !== $("#pa", bd).value) { toast("The new passwords don't match.", "error"); return false; }
      await api("/api/admin/password", { body: { current: cur, new: nw } });
      ME.usingDefaultPassword = false; top$(".pw-warn")?.closest(".admin-content")?.remove(); toast("Password changed.", "ok"); render(); return true;
    }),
};

// Keep the sidebar card and top-bar avatar in step with changes made here.
function refreshMe() {
  top$$(".me-av").forEach((a) => (a.outerHTML = meAvatar(ME, a.classList.contains("avatar-sm") ? "avatar-sm" : "")));
  const b = top$(".sidebar .me-link b"); if (b) b.textContent = ME.name;
}

return { async open(box, me) { BOX = box; ME = me; box.classList.add("prof-box"); await load(); } };
})($, $$);
