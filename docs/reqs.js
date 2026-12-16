// Catálogo de requisitos (página inicial)
(function () {
  "use strict";
  const $ = (s, el = document) => el.querySelector(s);
  const $$ = (s, el = document) => Array.from(el.querySelectorAll(s));
  const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  if (!$("#reqs")) return;
  // ---------------- Requisitos ----------------
  let filt = "all";
  function renderReqs() {
    const q = ($("#q").value || "").toUpperCase();
    const list = window.IAC_REQS.filter((r) => (filt === "all" || r.tipo === filt || (filt === "bom" && r.bom)) &&
      (!q || (r.id + " " + r.titulo + " " + r.resumo + " " + r.tags.join(" ")).toUpperCase().includes(q)));
    $("#reqs").innerHTML = list.map((r) => `<div class="req ${r.tipo === "RN" ? "rn" : ""}"><div class="hd"><span class="id">${r.id}</span><h4>${esc(r.titulo)}</h4></div>
      <p>${esc(r.resumo)}</p><div class="tg">${r.bom ? `<span class="bom">só item novo / nova versão BOM</span>` : ""}${r.tags.map((t) => `<span>${esc(t)}</span>`).join("")}</div></div>`).join("") || `<p class="muted">Nada encontrado.</p>`;
  }
  $("#q").oninput = renderReqs;
  $$("#seg button").forEach((b) => (b.onclick = () => { filt = b.dataset.f; $$("#seg button").forEach((x) => x.classList.toggle("on", x === b)); renderReqs(); }));

  renderReqs();
})();
