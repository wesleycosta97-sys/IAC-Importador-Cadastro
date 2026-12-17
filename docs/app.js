(function () {
  "use strict";
  const D = window.IAC_DATA;
  const $ = (s, el = document) => el.querySelector(s);
  const $$ = (s, el = document) => Array.from(el.querySelectorAll(s));
  const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const clone = (o) => JSON.parse(JSON.stringify(o));
  const fmt = (n, d = 2) => (n == null || isNaN(n) ? "" : Number(n).toLocaleString("pt-BR", { maximumFractionDigits: d }));

  // ---------------- Estado da parametrização (RF01) ----------------
  const P = {
    dep: D.depositos.map(([c, d, h]) => ({ c, d, h })),
    depNovos: clone(D.depositosNovosAX),
    mod: D.modelos.map(([c, h]) => ({ c, h })),
    modNovos: clone(D.modelosNovosAX),
    grp: D.grupos.map(([c, d, h]) => ({ c, d, h })),
    tl: D.tiposLinha.map(([c, h]) => ({ c, h })),
    ops: D.operacoesSucata.map(([c, d, h]) => ({ c, d, h })),
    suc: D.sucataCategoria.map(([c, p]) => ({ c, p })),
    diam: D.diametroLimite,
    mat: D.matriz.map(([pai, filho, op, concluir, tl]) => ({ pai, filho, op, concluir, tl })),
    opMP: D.opMP.map(([t, op]) => ({ t, op })),
    fresh: new Set()
  };

  // ---------------- Estado da importação ----------------
  const S = {
    ctx: { dep: "E01", modelo: "03-PROD PROCESSO-COMP ACO", grupo: "03", bom: "novo", triang: false },
    rows: [],
    seq: 230970,
    added: 0
  };

  const ROOT_EXISTING = "T0211556";
  const KEEP = { keep: true };
  const is03Type = (r) => ["conjunto", "peca", "nivel"].includes(r.tipo);
  const editable = () => S.ctx.bom !== "existente";
  const byId = (id) => S.rows.find((r) => r.id === id);
  const children = (id) => S.rows.filter((r) => r.pai === id);
  const ancestors = (r) => { const a = []; let p = r.pai && byId(r.pai); while (p) { a.push(p); p = p.pai && byId(p.pai); } return a; };
  const inScope = (r) => r.escopo && ancestors(r).every((a) => a.escopo);

  function newCode() { S.seq += 1; return "T0" + S.seq; }

  function needs03(r) {
    if (r.tipo === "maoobra") return false;
    if (["G", "PI", "#"].includes(r.emb)) return true;
    if (r.emb === "IC") return ["mm", "m²"].includes(r.unidade) && !r.mp; // RN01: IC só em mm/m²
    if (r.emb === "-") return !!r.criar03; // usuário decide
    return r.tipo === "nivel";
  }

  // ---------------- Processamento do desenho ----------------
  function processar(base) {
    if (S.empty && !base) { render(); return; }
    const src = base || clone(S.base || D.estrutura);
    S.seq = 230970;
    S.rows = src.map((r) => Object.assign({ escopo: true, etc: "", validado: false, manual: {}, codMode: "auto" }, r));
    // RN02: peça (PI) feita de uma única matéria-prima → MP com desenho "--" e posição 001
    S.rows.forEach((r) => {
      if (r.emb === "PI" || r.tipo === "peca") {
        const k = children(r.id);
        if (k.length === 1 && !needs03(k[0])) { k[0].desenho = "--"; k[0].posicao = "001"; k[0].rn02 = true; }
      }
    });
    S.rows.forEach((r) => assignCode(r));
    render();
  }

  function assignCode(r) {
    if (!r.pai && S.ctx.bom !== "novo") { r.codigo = ROOT_EXISTING; r.reuso = true; return; }
    if (needs03(r)) {
      const ex = D.axCodigos[r.desenho + "|" + r.posicao];
      if (ex && r.codMode !== "novo") { r.codigo = ex.codigo; r.reuso = true; }
      else { r.reuso = false; if (!r.codNovo) r.codNovo = newCode(); r.codigo = r.codNovo; }
    } else {
      r.reuso = false;
      r.codigo = r.mp || "";
    }
  }

  // ---------------- Regras automáticas (RN02 / RF12) ----------------
  function defaultDeposito(r, parentDep) {
    if (r.manual.deposito) return r.deposito;
    if (!r.pai) return S.ctx.dep;
    if (r.tipo === "maoobra") return "S01";
    if (needs03(r) || r.tipo === "vinculado") return parentDep;
    if (["chapa", "barra", "perfil", "tubo", "plastico", "sobmedida"].includes(r.tipo)) return "P04";
    return "A01";
  }

  function opMPFor(r) {
    const map = { chapa: "Chapa", barra: "Perfil / barra / cantoneira", perfil: "Perfil / barra / cantoneira", tubo: "Perfil / barra / cantoneira", plastico: "Peça plástica", sobmedida: "Peça sob medida" };
    const o = P.opMP.find((x) => x.t === map[r.tipo]);
    return o ? o.op : null;
  }

  function derive() {
    // percorre em ordem (pais antes dos filhos)
    S.rows.forEach((r) => {
      assignCode(r);
      const p = r.pai ? byId(r.pai) : null;
      r.deposito = defaultDeposito(r, p ? p.deposito : S.ctx.dep);
      r.descricao = needs03(r) ? `${r.descOrig} – ${r.desenho}` : r.descOrig; // RF02
      if (!p) { r.op = ""; r.concluir = ""; r.tipoLinha = ""; r.sucata = null; return; }
      const m = P.mat.find((x) => x.pai === p.deposito && x.filho === r.deposito);
      r.matrizOk = !!m;
      r.op = m ? (m.op === "MP" ? opMPFor(r) : m.op) : "";
      r.concluir = m ? m.concluir : "";
      if (!r.manual.tipoLinha) r.tipoLinha = m ? (needs03(r) ? "Fantasma" : m.tl) : "";
      // RF12 / RN06: sucata
      r.sucata = null; r.sucataNota = "";
      if (r.tipo === "chapa") { r.sucataNota = "Chapa: nunca recebe sucata"; }
      else if (r.categoria) {
        const cat = P.suc.find((c) => c.c === r.categoria);
        const opOn = P.ops.some((o) => o.h && String(o.c) === String(r.op));
        if (!cat || cat.p == null) r.sucataNota = "Categoria sem % parametrizado";
        else if (!opOn) r.sucataNota = `Op. ${r.op || "?"} não habilitada p/ sucata`;
        else if (r.diametro != null && r.diametro >= P.diam) r.sucataNota = `Ø ${fmt(r.diametro)}" ≥ limite ${fmt(P.diam)}" (RN06)`;
        else r.sucata = cat.p;
      }
    });
  }

  // ---------------- Validações (RF09, RF10, RF11, RF17, RF19, RF05) ----------------
  function validate() {
    const depOk = new Set(P.dep.filter((d) => d.h).map((d) => d.c));
    S.rows.forEach((r) => {
      const e = [], w = [], info = [];
      r.off = !inScope(r);
      if (r.off) { r.e = e; r.w = w; r.info = ["Fora de escopo – não será importado (RN14)"]; return; }
      const isRoot = !r.pai;
      if (!r.codigo) e.push(r.emb === "IC" ? "Item comercial sem código do AX na lista de materiais: use \"Vincular código\" (RF20)" : "Código obrigatório ausente");
      if (!isRoot) {
        if (!r.desenho) e.push("Desenho obrigatório (RN02)");
        if (!r.posicao) e.push("Posição obrigatória (RN02)");
        if (!r.deposito) e.push("Depósito obrigatório (RF09)");
        else if (!depOk.has(r.deposito)) e.push(`Depósito ${r.deposito} não habilitado/inexistente no AX (RF01)`);
        if (!r.op) e.push(r.matrizOk === false ? `Sem nº de operação na matriz para ${byId(r.pai).deposito} → ${r.deposito} (RN02)` : "Nº de operação obrigatório (RF09)");
        if (!(Number(r.qtd) > 0)) e.push("Quantidade deve ser maior que zero (RF09)");
        if (["mm", "m"].includes(r.unidade) && !(Number(r.comprimento) > 0)) e.push(`Comprimento obrigatório para unidade ${r.unidade} (RF09)`);
        if (r.unidade === "m²") {
          if (!(Number(r.largura) > 0)) e.push("Largura obrigatória para unidade m² (RF09)");
          if (!(Number(r.comprimento) > 0)) e.push("Comprimento obrigatório para unidade m² (RF09)");
        }
      }
      if (r.codigo && D.axBloqueados.includes(r.codigo)) e.push(`Código ${r.codigo} bloqueado no AX – substitua (RF11 / RN09)`);
      // RF10 / RN05 – recircularidade
      if (r.codigo) {
        const anc = ancestors(r).find((a) => a.codigo === r.codigo);
        if (anc) e.push(`Recircularidade: ${r.codigo} já é pai nesta estrutura (${anc.codigo} → … → ${r.codigo}) (RF10)`);
      }
      // RF19 / RN17 – chapas > 25 mm
      const esp = espessura(r);
      if (r.tipo === "chapa" && esp > 25 && !r.chapaOk) e.push(`Chapa #${fmt(esp)} mm > 25 mm: selecione item existente ou crie novo (RF19 / RN17)`);
      if (r.tipo === "chapa" && esp > 25 && r.chapaOk) info.push(`Chapa > 25 mm resolvida: ${r.chapaOk}`);
      // RF05 / RN15 – terceirização (amarelo)
      const txt = (r.descOrig + " " + r.desenho).toUpperCase();
      if (["barra", "tubo", "perfil"].includes(r.tipo)) w.push("Barra/tubo/perfil: verificar possível terceirização (RF05)");
      if (/\bUSI(N|NAGEM)?\b|USINAGEM/.test(txt)) w.push("Desenho com usinagem: verificar terceirização (RF05)");
      if (r.reuso) info.push(`Código existente no AX reutilizado (RF13 / RN20)`);
      if (r.sucataNota && r.categoria && r.tipo !== "chapa") info.push(`Sem sucata: ${r.sucataNota}`);
      if (r.sucata != null) info.push(`Sucata automática ${r.sucata}% (categoria ${r.categoria}) (RF12)`);
      if (r.rn02) info.push(`MP única de peça: desenho "--" / posição 001 (RN02)`);
      if (r.etc) info.push(`ETC vinculada – linha tratada como IC (RF14)`);
      if (r.substituido) info.push(`Substituído: ${r.substituido}`);
      if (r.nota) info.push(r.nota);
      if (r.folha && S.base) info.push(`Lido do PDF, folha ${r.folha}`);
      r.e = e; r.w = w; r.info = info;
    });
  }

  function espessura(r) {
    // Padrão de leitura a definir com TI; aqui: "#31,75MM"
    const m = /#\s*(\d+(?:[.,]\d+)?)\s*MM/i.exec(r.descOrig || "");
    return m ? parseFloat(m[1].replace(",", ".")) : 0;
  }

  function qtdAX(r) {
    let q = Number(r.qtd) || 0;
    if (r.unidade === "m²") q = (Number(r.largura) || 0) * (Number(r.comprimento) || 0) / 1e6 * q;
    else if (r.unidade === "mm") q = (Number(r.comprimento) || 0) * q;
    else if (r.unidade === "m") q = (Number(r.comprimento) || 0) * q;
    return q;
  }

  // ---------------- Renderização ----------------
  function optList(arr, sel, allowEmpty) {
    return (allowEmpty ? `<option value=""></option>` : "") + arr.map((v) => `<option ${v === sel ? "selected" : ""} value="${esc(v)}">${esc(v)}</option>`).join("");
  }

  function renderCtx() {
    const depEn = P.dep.filter((d) => d.h);
    if (!depEn.some((d) => d.c === S.ctx.dep)) S.ctx.dep = depEn[0] ? depEn[0].c : "";
    $("#c-dep").innerHTML = depEn.map((d) => `<option value="${d.c}" ${d.c === S.ctx.dep ? "selected" : ""}>${d.c} – ${esc(d.d)}</option>`).join("");
    const modEn = P.mod.filter((m) => m.h);
    if (!modEn.some((m) => m.c === S.ctx.modelo)) S.ctx.modelo = modEn[0] ? modEn[0].c : "";
    $("#c-modelo").innerHTML = modEn.map((m) => `<option ${m.c === S.ctx.modelo ? "selected" : ""}>${esc(m.c)}</option>`).join("");
    const grEn = P.grp.filter((g) => g.h);
    if (!grEn.some((g) => g.c === S.ctx.grupo)) S.ctx.grupo = grEn[0] ? grEn[0].c : "";
    $("#c-grupo").innerHTML = grEn.map((g) => `<option value="${g.c}" ${g.c === S.ctx.grupo ? "selected" : ""}>${g.c} – ${esc(g.d)}</option>`).join("");
    $("#c-bom").value = S.ctx.bom;
  }

  function render() {
    if (S.empty) {
      $("#grid tbody").innerHTML = `<tr class="empty"><td colspan="18"><div class="empty-state"><b>Nenhum desenho carregado</b><span>Escolha o PDF do desenho no quadro acima ou use o desenho de exemplo.</span></div></td></tr>`;
      $("#counters").innerHTML = `<span>0 linhas</span>`;
      ["#b-nivel", "#b-mo", "#b-proc", "#b-exp"].forEach((x) => ($(x).disabled = true));
      $("#bom-banner").className = "banner hidden";
      return;
    }
    ["#b-proc", "#b-exp"].forEach((x) => ($(x).disabled = false));
    derive();
    validate();
    const ed = editable();
    const depEn = P.dep.filter((d) => d.h).map((d) => d.c);
    const tlEn = P.tl.filter((t) => t.h).map((t) => t.c);
    const rows = S.rows.map((r) => {
      const isRoot = !r.pai;
      const cls = r.off ? "r-off" : r.e.length ? "r-red" : r.w.length && !r.validado ? "r-yellow" : "";
      const dis = ed && !r.off ? "" : "disabled";
      const disEsc = ed ? "" : "disabled";
      const codeTag = needs03(r) ? (r.reuso ? `<span class="tag reuse">existente</span>` : `<span class="tag new">novo 03</span>`) : "";
      const msgs = [
        ...r.e.map((m) => `<span class="msg e">✖ ${esc(m)}</span>`),
        ...r.w.map((m) => `<span class="msg w">${r.validado ? "✔ Validado: " : "⚠ "}${esc(m)}</span>`),
        ...r.info.map((m) => `<span class="msg i">ℹ ${esc(m)}</span>`)
      ];
      const acts = [];
      if (!r.off && ed) {
        if (r.codigo && D.axBloqueados.includes(r.codigo)) acts.push(`<button class="btn sm" data-act="subst" data-id="${r.id}">Substituir</button>`);
        if (r.tipo === "chapa" && espessura(r) > 25 && !r.chapaOk) acts.push(`<button class="btn sm" data-act="chapa" data-id="${r.id}">Selecionar chapa</button>`);
        if (!isRoot && !needs03(r)) acts.push(`<button class="btn sm" data-act="vinc" data-id="${r.id}">Vincular código</button>`);
        if (needs03(r) && D.axCodigos[r.desenho + "|" + r.posicao]) acts.push(`<button class="btn sm" data-act="codmode" data-id="${r.id}">${r.reuso ? "Gerar novo" : "Reutilizar existente"}</button>`);
        if (r.emb === "-") acts.push(`<button class="btn sm" data-act="criar03" data-id="${r.id}">${r.criar03 ? "Não criar 03" : "Criar código 03"}</button>`);
        if (r.w.length && !r.validado) acts.push(`<button class="btn sm" data-act="validar" data-id="${r.id}">Validar alerta</button>`);
        if (r.added) acts.push(`<button class="btn sm danger" data-act="rm" data-id="${r.id}">Remover</button>`);
      }
      const indent = `<span class="ind" style="width:${r.nivel * 16}px"></span>`;
      const inp = (f, cls = "", type = "text") => `<input type="${type}" class="${cls}" data-f="${f}" data-id="${r.id}" value="${esc(r[f] ?? "")}" ${dis}>`;
      return `<tr class="${cls} ${isRoot ? "r-root" : ""}">
        <td>${indent}${isRoot ? "▾ " : r.nivel === 1 ? "└ " : "· "}${esc(isRoot ? "Pai" : r.id)}</td>
        <td>${r.emb ? `<span class="tag emb">${esc(r.emb)}</span>` : ""}</td>
        <td><span class="code">${esc(r.codigo)}</span>${codeTag}</td>
        <td class="desc">${esc(r.descricao)}</td>
        <td>${isRoot ? esc(r.desenho) : inp("desenho")}</td>
        <td>${isRoot ? "" : inp("posicao", "w-s")}</td>
        <td>${isRoot ? `<b>${esc(r.deposito)}</b>` : `<select data-f="deposito" data-id="${r.id}" ${dis}>${optList(depEn.includes(r.deposito) ? depEn : [r.deposito, ...depEn], r.deposito)}</select>`}</td>
        <td>${esc(r.op)}</td>
        <td>${esc(r.concluir)}</td>
        <td>${isRoot ? "" : `<select data-f="tipoLinha" data-id="${r.id}" ${dis}>${optList(tlEn, r.tipoLinha, true)}</select>`}</td>
        <td>${esc(r.unidade)}</td>
        <td>${r.unidade === "m²" ? inp("largura", "w-s", "number") : ""}</td>
        <td>${["mm", "m", "m²"].includes(r.unidade) ? inp("comprimento", "w-s", "number") : ""}</td>
        <td>${isRoot ? "1" : inp("qtd", "w-s", "number")}${["mm", "m²"].includes(r.unidade) && qtdAX(r) ? `<br><small>AX: ${fmt(qtdAX(r) * (1 + (r.sucata || 0) / 100), 3)} ${r.unidade}</small>` : ""}</td>
        <td>${r.sucata != null ? `<b>${r.sucata}%</b>` : r.sucataNota ? `<span class="nosuc" title="${esc(r.sucataNota)}">0% ⓘ</span>` : ""}</td>
        <td>${isRoot ? "" : `<select data-f="etc" data-id="${r.id}" ${dis}>${optList(D.axETC, r.etc, true)}</select>`}</td>
        <td>${isRoot ? "" : `<input type="checkbox" data-f="escopo" data-id="${r.id}" ${r.escopo ? "checked" : ""} ${disEsc}>`}</td>
        <td>${r.e.length ? '<span class="st e">Erro</span>' : r.off ? '<span class="st">Fora</span>' : r.w.length && !r.validado ? '<span class="st w">Alerta</span>' : '<span class="st ok">OK</span>'}</td>
      </tr>${msgs.length || acts.length ? `<tr class="sub ${cls}"><td></td><td colspan="17"><div class="status">${msgs.join("")}${acts.length ? `<span class="acts">${acts.join("")}</span>` : ""}</div></td></tr>` : ""}`;
    });
    $("#grid tbody").innerHTML = rows.join("");
    const act = S.rows.filter((r) => !r.off);
    const nr = act.filter((r) => r.e.length).length;
    const ny = act.filter((r) => !r.e.length && r.w.length && !r.validado).length;
    $("#counters").innerHTML = `<span>${act.length} linhas</span><span class="c-red">${nr} vermelho</span><span class="c-yellow">${ny} amarelo</span><span class="c-ok">${act.length - nr - ny} ok</span>`;
    ["#b-nivel", "#b-mo"].forEach((s) => ($(s).disabled = !ed));
    const ban = $("#bom-banner");
    if (S.ctx.bom === "existente") { ban.className = "banner lock"; ban.innerHTML = `🔒 <b>Versão de BOM existente no AX (${ROOT_EXISTING}).</b> Somente leitura: RF03, RF04, RF08, RF11, RF15 e RF20 ficam indisponíveis (RN21). Para alterar, escolha "Nova versão de BOM".`; }
    else if (S.ctx.bom === "nova") { ban.className = "banner info"; ban.innerHTML = `Nova versão de BOM para ${ROOT_EXISTING}. ${S.copyNote || ""}`; }
    else ban.className = "banner hidden";
  }

  // ---------------- Modal ----------------
  function modal(title, body, buttons) {
    return new Promise((resolve) => {
      $("#m-title").textContent = title;
      $("#m-body").innerHTML = body;
      $("#m-actions").innerHTML = "";
      (buttons || [{ label: "Fechar", value: null }]).forEach((b) => {
        const el = document.createElement("button");
        el.className = "btn " + (b.cls || "");
        el.textContent = b.label;
        el.onclick = () => { const v = typeof b.value === "function" ? b.value() : b.value; if (v === KEEP) return; close(); resolve(v); };
        $("#m-actions").appendChild(el);
      });
      $("#modal").classList.remove("hidden");
      $("#m-body").onclick = (ev) => {
        const tr = ev.target.closest("[data-pick]");
        if (tr) { close(); resolve({ pick: tr.dataset.pick }); }
      };
      function close() { $("#modal").classList.add("hidden"); $("#m-body").onclick = null; }
    });
  }

  function pickTable(list, cols) {
    return `<table><thead><tr>${cols.map((c) => `<th>${c}</th>`).join("")}</tr></thead><tbody>${list
      .map((it) => `<tr class="row-pick" data-pick="${esc(it.codigo)}"><td class="code">${esc(it.codigo)}</td><td>${esc(it.descricao)}</td></tr>`)
      .join("")}</tbody></table>`;
  }

  function axCatalog() {
    const list = [
      ...D.axSubstitutos, ...D.axChapasGrossas, ...D.axMaoDeObra,
      { codigo: "0055020", descricao: "CHAPA ACO ASTM A36 #6,35MM" }, { codigo: "0055018", descricao: "CHAPA ACO ASTM A36 #4,75MM" },
      { codigo: "0046067", descricao: "CANTONEIRA ABAS IGUAIS 2\" x 3/16\"" }, { codigo: "0047710", descricao: "BARRA REDONDA LAMINADA SAE 1020 Ø4\"" },
      { codigo: "0047502", descricao: "BARRA REDONDA TREFILADA SAE 1045 Ø1.1/2\"" }, { codigo: "0010210", descricao: "PARAFUSO SEXT M12 x 40" },
      { codigo: "0010330", descricao: "ARRUELA LISA M12" }, { codigo: "T0215443", descricao: "SUPORTE APOIO – 72094435" },
      { codigo: "T0211554", descricao: "GOLA – 72054701" }, { codigo: "T0211555", descricao: "TAMPA – 72054701" }
    ];
    Object.values(D.axCodigos).forEach((c) => list.push(c));
    return list;
  }

  async function vincular(r, title, note) {
    const all = axCatalog();
    const body = `${note ? `<p>${note}</p>` : ""}<div class="field">Pesquisar por código ou descrição (RF20)<input type="search" id="m-q" placeholder="ex.: porca, 0010, chapa"></div><div id="m-res">${pickTable(all, ["Código", "Descrição"])}</div>`;
    const p = modal(title, body, [{ label: "Cancelar", value: null }]);
    $("#m-q").focus();
    $("#m-q").oninput = (ev) => {
      const q = ev.target.value.toUpperCase();
      $("#m-res").innerHTML = pickTable(all.filter((i) => (i.codigo + " " + i.descricao).toUpperCase().includes(q)), ["Código", "Descrição"]);
    };
    const res = await p;
    if (res && res.pick) {
      const item = all.find((i) => i.codigo === res.pick);
      r.substituido = `${r.codigo || "(vazio)"} → ${item.codigo}`;
      r.mp = item.codigo; r.descOrig = item.descricao.replace(/ – \d+$/, ""); r.criar03 = false;
      if (r.emb === "-" || r.tipo === "vinculado") r.tipo = "vinculado";
      render();
    }
  }

  // ---------------- Ações na grade ----------------
  $("#grid").addEventListener("change", (ev) => {
    const el = ev.target; const r = byId(el.dataset.id); if (!r) return;
    const f = el.dataset.f;
    if (f === "escopo") r.escopo = el.checked;
    else if (f === "etc") { r.etc = el.value; if (el.value) { r.embOrig = r.embOrig ?? r.emb; r.emb = "IC"; } else if (r.embOrig !== undefined) { r.emb = r.embOrig; } }
    else if (f === "deposito" || f === "tipoLinha") { r[f] = el.value; r.manual[f] = true; }
    else if (["qtd", "largura", "comprimento"].includes(f)) r[f] = el.value === "" ? null : Number(el.value);
    else { r[f] = el.value.trim(); if (f === "desenho" || f === "posicao") { r.rn02 = false; r.codNovo = r.codNovo; } }
    render();
  });

  $("#grid").addEventListener("click", async (ev) => {
    const b = ev.target.closest("button[data-act]"); if (!b) return;
    const r = byId(b.dataset.id); const a = b.dataset.act;
    if (a === "validar") { r.validado = true; render(); }
    else if (a === "codmode") { r.codMode = r.reuso ? "novo" : "auto"; render(); }
    else if (a === "criar03") { r.criar03 = !r.criar03; render(); }
    else if (a === "rm") { const ids = new Set([r.id]); S.rows.forEach((x) => { if (ids.has(x.pai)) ids.add(x.id); }); S.rows = S.rows.filter((x) => !ids.has(x.id)); render(); }
    else if (a === "subst") vincular(r, `Substituir código bloqueado ${r.codigo} (RF11)`, `O código <b>${esc(r.codigo)}</b> está bloqueado no AX. Selecione um substituto:`);
    else if (a === "vinc") vincular(r, "Vincular código existente do AX (RF20)", `Linha ${esc(r.id)} – ${esc(r.descOrig)}. O código gerado/lido será substituído.`);
    else if (a === "chapa") {
      const res = await modal(`Chapa #${fmt(espessura(r))} mm – ${r.descOrig} (RF19)`,
        `<p>Itens compatíveis encontrados no AX. Clique para selecionar, ou crie um novo item pelo processo padrão de cadastro.</p>${pickTable(D.axChapasGrossas, ["Código", "Descrição"])}`,
        [{ label: "Cancelar", value: null }, { label: "Criar novo item", value: "novo", cls: "primary" }]);
      if (res === "novo") { r.mp = "0061299"; r.chapaOk = "novo item 0061299 criado"; }
      else if (res && res.pick) { r.mp = res.pick; r.chapaOk = "item existente " + res.pick; }
      render();
    }
  });

  // RF03 – inclusão de níveis
  $("#b-nivel").onclick = async () => {
    const pais = S.rows.filter((r) => needs03(r) && !r.off);
    const res = await modal("Incluir nível na estrutura (RF03)", `
      <div class="field">Tipo<select id="m-tipo"><option>Processo interno</option><option>Processo terceirizado</option><option>Subestrutura intermediária</option></select></div>
      <div class="field">Descrição<input type="text" id="m-desc" value="GALVANIZAÇÃO A FOGO"></div>
      <div class="field">Item pai<select id="m-pai">${pais.map((p) => `<option value="${p.id}">${esc(p.codigo)} – ${esc(p.descOrig)}</option>`).join("")}</select></div>`,
      [{ label: "Cancelar", value: null }, { label: "Incluir", cls: "primary", value: () => ({ tipo: $("#m-tipo").value, desc: $("#m-desc").value.trim(), pai: $("#m-pai").value }) }]);
    if (!res || !res.desc) return;
    const p = byId(res.pai);
    S.added += 1;
    const id = `N${S.added}`;
    const posMax = children(p.id).length + 1;
    insertAfterSubtree(p, { id, pai: p.id, nivel: p.nivel + 1, emb: "G", desenho: p.desenho, posicao: String(100 + posMax).slice(-3) + "N", descOrig: `${res.desc} (${res.tipo.toLowerCase()})`, tipo: "nivel", unidade: "UN", qtd: 1, added: true });
  };

  // RF04 – mão de obra (lista S01)
  $("#b-mo").onclick = async () => {
    const pais = S.rows.filter((r) => needs03(r) && !r.off);
    const res = await modal("Incluir mão de obra – depósito S01 (RF04)", `
      <div class="field">Item de mão de obra<select id="m-mo">${D.axMaoDeObra.map((m) => `<option value="${m.codigo}">${m.codigo} – ${esc(m.descricao)}</option>`).join("")}</select></div>
      <div class="field">Horas<input type="number" id="m-h" value="4"></div>
      <div class="field">Item pai<select id="m-pai">${pais.map((p) => `<option value="${p.id}">${esc(p.codigo)} – ${esc(p.descOrig)} (${esc(p.deposito)})</option>`).join("")}</select></div>
      <p class="muted">A operação é preenchida pela matriz depósito × operação (ex.: E01 → S01 = op 300). Se não houver combinação, a linha fica vermelha.</p>`,
      [{ label: "Cancelar", value: null }, { label: "Incluir", cls: "primary", value: () => ({ mo: $("#m-mo").value, h: Number($("#m-h").value), pai: $("#m-pai").value }) }]);
    if (!res) return;
    const p = byId(res.pai); const mo = D.axMaoDeObra.find((m) => m.codigo === res.mo);
    S.added += 1;
    insertAfterSubtree(p, { id: `MO${S.added}`, pai: p.id, nivel: p.nivel + 1, emb: "", desenho: p.desenho, posicao: "MO" + S.added, descOrig: mo.descricao, mp: mo.codigo, tipo: "maoobra", unidade: "h", qtd: res.h, added: true });
  };

  function insertAfterSubtree(p, row) {
    const ids = new Set([p.id]); let last = S.rows.indexOf(p);
    S.rows.forEach((x, i) => { if (ids.has(x.pai)) { ids.add(x.id); last = i; } });
    S.rows.splice(last + 1, 0, Object.assign({ escopo: true, etc: "", validado: false, manual: {}, codMode: "auto" }, row));
    render();
  }

  // ---------------- Contexto ----------------
  $("#c-dep").onchange = (e) => { S.ctx.dep = e.target.value; render(); };
  $("#c-modelo").onchange = (e) => { S.ctx.modelo = e.target.value; };
  $("#c-grupo").onchange = (e) => { S.ctx.grupo = e.target.value; };
  $("#c-triang").onchange = (e) => { S.ctx.triang = e.target.checked; };
  $("#b-proc").onclick = () => { S.ctx.bom === "nova" ? novaVersao() : processar(); };
  $("#c-bom").onchange = (e) => {
    S.ctx.bom = e.target.value;
    if (S.ctx.bom === "nova") novaVersao();
    else { S.copyNote = ""; processar(); }
  };

  // RN21 – nova versão de BOM: pergunta em cascata
  async function novaVersao() {
    if (S.empty) { render(); return; }
    const base = clone(S.base || D.estrutura);
    const yes = await modal("Nova versão de BOM (RN21)", `<p>Deseja copiar a BOM da versão anterior de <b>${ROOT_EXISTING}</b>?</p>`,
      [{ label: "Não", value: false }, { label: "Sim", cls: "primary", value: true }]);
    let rows;
    if (!yes) { rows = [base[0]]; S.copyNote = "Iniciada sem itens (não copiou a BOM anterior)."; }
    else {
      rows = base; const skip = new Set(); const log = [];
      for (const r of base) {
        if (r.pai && ["G", "PI", "#"].includes(r.emb) && !skip.has(r.pai) && !skip.has(r.id)) {
          const ex = D.axCodigos[r.desenho + "|" + r.posicao];
          const code = ex ? ex.codigo : "(item 03)";
          const k = base.filter((x) => x.pai === r.id).length;
          if (!k) continue;
          const y = await modal("Copiar BOM do item 03 (RN21)", `<p>O item <b>${esc(code)} – ${esc(r.descOrig)}</b> é do grupo 03 – PRODUTO EM PROCESSO e possui ${k} componente(s).</p><p>Deseja copiar a BOM da versão anterior deste item?</p>`,
            [{ label: "Não", value: false }, { label: "Sim", cls: "primary", value: true }]);
          if (!y) { base.forEach((x) => { if (x.pai === r.id || skip.has(x.pai)) skip.add(x.id); }); log.push(`${r.descOrig}: sem itens`); }
          else log.push(`${r.descOrig}: copiada`);
        }
      }
      rows = base.filter((x) => !skip.has(x.id));
      S.copyNote = "BOM anterior copiada. " + (log.length ? "Itens 03 → " + log.join("; ") + "." : "");
    }
    processar(rows);
  }

  // ---------------- Exportação ----------------
  $("#b-exp").onclick = async () => {
    render();
    const act = S.rows.filter((r) => !r.off);
    const red = act.filter((r) => r.e.length);
    if (S.ctx.bom === "existente") {
      return modal("Exportação não necessária", `<p>A versão de BOM selecionada já existe no AX e não pode ser alterada pelo IAC (RN21). Escolha <b>Nova versão de BOM</b> para gerar alterações.</p>`);
    }
    if (red.length) {
      return modal(`Exportação bloqueada – ${red.length} linha(s) em vermelho`,
        `<p>Corrija as inconsistências abaixo antes de exportar (RN10 / seção 4):</p><ul class="errlist">${red.map((r) => `<li><b>${esc(r.id === "r" ? "Pai" : r.id)} – ${esc(r.descOrig)}</b><br>${r.e.map(esc).join("<br>")}</li>`).join("")}</ul>`);
    }
    const yel = act.filter((r) => r.w.length && !r.validado);
    if (yel.length) {
      const ok = await modal(`${yel.length} alerta(s) em amarelo`, `<p>Os alertas abaixo não bloqueiam, mas precisam de validação do usuário (RN11):</p><ul class="errlist">${yel.map((r) => `<li><b>${esc(r.id)} – ${esc(r.descOrig)}</b>: ${r.w.map(esc).join("; ")}</li>`).join("")}</ul>`,
        [{ label: "Voltar", value: false }, { label: "Validei os alertas – exportar", cls: "primary", value: true }]);
      if (!ok) return;
      yel.forEach((r) => (r.validado = true)); render();
    }
    exportar(act);
  };

  // Mesmas colunas do add-in (Iac.Core.Export.DmfExporter)
  const COLS_ITENS = ["ItemId", "Name", "NameAlias", "ModelGroupId", "ItemGroupId", "InventLocationId", "Drawing", "Position", "Triangulation"];
  const COLS_BOM = ["BOMItemId", "LineNum", "ItemId", "Drawing", "Position", "InventLocationId", "OprNum", "EndSchedConsump", "BOMType", "UnitId", "BOMQty", "Width", "Depth", "ScrapVar", "ETC"];
  const num = (v) => (v === null || v === undefined || v === "" || isNaN(Number(v)) ? "" : Math.round(Number(v) * 1e6) / 1e6);

  function dmfRows(act) {
    const itens = act.filter((r) => needs03(r) && !r.reuso).map((r) => [
      r.codigo, r.descricao, r.descricao.slice(0, 20), S.ctx.modelo, S.ctx.grupo, r.deposito, r.desenho, r.posicao, S.ctx.triang ? "Sim" : "Não"
    ]);
    const bom = [];
    const pais = [];
    act.filter((r) => r.pai).forEach((r) => { if (!pais.includes(r.pai)) pais.push(r.pai); });
    pais.forEach((pid) => {
      const p = byId(pid);
      act.filter((r) => r.pai === pid).forEach((r, i) => bom.push([
        p.codigo, i + 1, r.codigo, r.desenho, r.posicao, r.deposito, num(r.op), r.concluir || "", r.tipoLinha || "",
        r.unidade, num(qtdAX(r)), num(r.largura), num(r.comprimento), num(r.sucata), r.etc || ""
      ]));
    });
    return { itens, bom };
  }

  function stamp() {
    const d = new Date(), z = (n) => String(n).padStart(2, "0");
    return `${d.getFullYear()}${z(d.getMonth() + 1)}${z(d.getDate())}_${z(d.getHours())}${z(d.getMinutes())}`;
  }

  function exportar(act) {
    const { itens, bom } = dmfRows(act);
    const desenho = byId("r").desenho, st = stamp();
    const files = {
      unica: () => IacXlsx.download(`IAC_DMF_${desenho}_${st}.xlsx`, IacXlsx.build([{ name: "Itens", rows: [COLS_ITENS, ...itens] }, { name: "BOM", rows: [COLS_BOM, ...bom] }])),
      itens: () => IacXlsx.download(`IAC_Itens_${desenho}_${st}.xlsx`, IacXlsx.build([{ name: "Itens", rows: [COLS_ITENS, ...itens] }])),
      bom: () => IacXlsx.download(`IAC_BOM_${desenho}_${st}.xlsx`, IacXlsx.build([{ name: "BOM", rows: [COLS_BOM, ...bom] }]))
    };
    files.unica();
    const tbl = (head, rows) => rows.length
      ? `<div class="scroll"><table><thead><tr>${head.map((h) => `<th>${h}</th>`).join("")}</tr></thead><tbody>${rows.map((x) => `<tr>${x.map((v) => `<td>${esc(v)}</td>`).join("")}</tr>`).join("")}</tbody></table></div>`
      : "<p class='muted'>Nenhum item novo – todos os códigos 03 foram reaproveitados do AX.</p>";
    modal("Planilha gerada ✔", `
      <p class="ok-big">Validações concluídas – nenhuma inconsistência impeditiva.</p>
      <p>O arquivo <b>IAC_DMF_${esc(desenho)}_${st}.xlsx</b> foi baixado, com as abas <b>Itens</b> (${itens.length} item(ns) novo(s)) e <b>BOM</b> (${bom.length} linha(s)).
        As colunas são as mesmas que o add-in gera para o DMF. No AX, importe primeiro os itens e depois a BOM.</p>
      <h4>Itens novos (grupo ${esc(S.ctx.grupo)})</h4>${tbl(COLS_ITENS, itens)}
      <h4>Linhas de BOM</h4>${tbl(COLS_BOM, bom)}`,
      [{ label: "Baixar de novo", value: () => { files.unica(); return KEEP; } },
       { label: "Só itens (.xlsx)", value: () => { files.itens(); return KEEP; } },
       { label: "Só BOM (.xlsx)", value: () => { files.bom(); return KEEP; } },
       { label: "Fechar", cls: "primary", value: null }]);
  }

  // ---------------- Parametrização (RF01) ----------------
  function tog(key, i, on, disabled, title) {
    return `<label class="toggle" title="${esc(title || "")}"><input type="checkbox" data-pk="${key}" data-i="${i}" ${on ? "checked" : ""} ${disabled ? "disabled" : ""}><span></span></label>`;
  }
  function parCard(title, sub, upd, head, body, note) {
    return `<div class="par"><header><h4>${title}<small>${sub}</small></h4>${upd ? `<button class="btn sm" data-upd="${upd}">⟳ Atualizar</button>` : ""}</header>
      <div class="body"><table><thead><tr>${head.map((h) => `<th>${h}</th>`).join("")}</tr></thead><tbody>${body}</tbody></table></div>${note ? `<div class="note">${note}</div>` : ""}</div>`;
  }
  function renderPar() {
    const fr = (k) => (P.fresh.has(k) ? "fresh" : "");
    const html = [
      parCard("Depósitos", "Origem: cadastro de depósitos do AX", "dep", ["Código", "Descrição", "Habilitado"],
        P.dep.map((d, i) => `<tr class="${fr("dep" + d.c)}"><td class="code">${d.c}</td><td>${esc(d.d)}</td><td>${tog("dep", i, d.h)}</td></tr>`).join("")),
      parCard("Modelos de item", "Nome do modelo = código no AX", "mod", ["Código", "Habilitado"],
        P.mod.map((m, i) => { const ok = m.c.startsWith("03-PROD PROCESSO"); return `<tr class="${fr("mod" + m.c)}"><td>${esc(m.c)}</td><td>${tog("mod", i, m.h, !ok, ok ? "" : "Somente modelos do grupo 03 podem ser habilitados")}</td></tr>`; }).join(""),
        "Regra de escopo: somente modelos \"03-PROD PROCESSO\" podem ser habilitados."),
      parCard("Grupos de itens", "Origem: cadastro de grupos do AX", "grp", ["Código", "Descrição", "Habilitado"],
        P.grp.map((g, i) => `<tr><td class="code">${g.c}</td><td>${esc(g.d)}</td><td>${tog("grp", i, g.h, g.c !== "03", g.c !== "03" ? "O IAC cria somente itens do grupo 03" : "")}</td></tr>`).join("")),
      parCard("Tipos de linha", "Lista fixa do AX – sem Atualizar", null, ["Descrição", "Habilitado"],
        P.tl.map((t, i) => `<tr><td>${esc(t.c)}</td><td>${tog("tl", i, t.h)}</td></tr>`).join("")),
      parCard("Operações (sucata)", "Operações consideradas na regra de sucata", "ops", ["Código", "Descrição", "Habilitado"],
        P.ops.map((o, i) => `<tr><td class="code">${o.c}</td><td>${esc(o.d)}</td><td>${tog("ops", i, o.h)}</td></tr>`).join("")),
      parCard("Sucata por categoria de compras", "Categoria sem % não recebe sucata", "suc", ["Categoria de compras", "% Sucata"],
        P.suc.map((s, i) => `<tr><td>${esc(s.c)}</td><td><input type="number" class="w-s" style="width:70px" data-suc="${i}" value="${s.p ?? ""}" placeholder="—"></td></tr>`).join("")),
      parCard("Diâmetro limite para redondos", "Parâmetro do IAC (RN06)", null, ["Diâmetro (pol)"],
        `<tr><td><input type="number" step="0.25" id="p-diam" value="${P.diam}" style="width:90px"> polegadas</td></tr>`,
        "Redondos com diâmetro ≥ limite não recebem sucata. Diâmetro lido da descrição (padrão a definir com TI)."),
      parCard("Matriz depósito × operação", "Define op., Concluir e tipo de linha dos filhos (RN02)", null, ["Dep. pai", "Dep. filho", "Nº op.", "Concluir", "Tipo de linha"],
        P.mat.map((m) => `<tr><td>${m.pai}</td><td>${m.filho}</td><td>${m.op === "MP" ? "10 (*)" : m.op}</td><td>${m.concluir || "—"}</td><td>${m.tl}</td></tr>`).join(""),
        "(*) Matéria-prima em P04: nº de operação conforme tipo de material."),
      parCard("Operação da MP por tipo de material", "Parâmetro do IAC (P04)", null, ["Tipo de material", "Nº operação"],
        P.opMP.map((o, i) => `<tr><td>${esc(o.t)}</td><td><input type="number" style="width:70px" data-opmp="${i}" value="${o.op}"></td></tr>`).join(""))
    ];
    $("#par-grid").innerHTML = html.join("");
  }

  $("#par-grid").addEventListener("change", (ev) => {
    const el = ev.target;
    if (el.dataset.pk) { P[el.dataset.pk][Number(el.dataset.i)].h = el.checked; P.fresh.clear(); }
    else if (el.dataset.suc !== undefined) { P.suc[Number(el.dataset.suc)].p = el.value === "" ? null : Number(el.value); }
    else if (el.dataset.opmp !== undefined) { P.opMP[Number(el.dataset.opmp)].op = Number(el.value); }
    else if (el.id === "p-diam") { P.diam = Number(el.value) || 0; }
    renderCtx(); render();
  });
  $("#par-grid").addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-upd]"); if (!b) return;
    const k = b.dataset.upd; let n = 0;
    if (k === "dep") P.depNovos.splice(0).forEach(([c, d]) => { P.dep.push({ c, d, h: false }); P.fresh.add("dep" + c); n++; });
    if (k === "mod") P.modNovos.splice(0).forEach((c) => { P.mod.push({ c, h: false }); P.fresh.add("mod" + c); n++; });
    renderPar();
    const card = b.closest(".par");
    const note = document.createElement("div"); note.className = "note";
    note.textContent = n ? `${n} registro(s) novo(s) trazido(s) do AX como não habilitado(s).` : "Lista sincronizada com o AX – nenhum registro novo.";
    $$(".par", $("#par-grid")).forEach((c) => { if (c.querySelector(`[data-upd="${k}"]`)) c.appendChild(note); });
    void card;
  });

  // ---------------- Tabs ----------------
  $$(".tab").forEach((t) => (t.onclick = () => {
    $$(".tab").forEach((x) => x.classList.toggle("active", x === t));
    $$(".tabpane").forEach((p) => p.classList.toggle("active", p.id === "tab-" + t.dataset.tab));
  }));

  // ---------------- Importação do desenho em PDF ----------------
  const SAMPLE = { key: "exemplo", label: "72054701 – VAZADOR 1 PARTE CURVA (exemplo)", text: "Desenho de exemplo 72054701 – Vazador 1 parte curva (dados ilustrativos, sem conexão com o AX)." };
  const lists = [SAMPLE];
  let pdfLib = null;

  function loadScript(src) {
    return new Promise((ok, fail) => { const el = document.createElement("script"); el.src = src; el.onload = ok; el.onerror = () => fail(new Error("Não foi possível carregar " + src)); document.head.appendChild(el); });
  }
  async function getPdfLib() {
    if (pdfLib) return pdfLib;
    if (!window.pdfjsLib) await loadScript("vendor/pdfjs/pdf.min.js");
    window.pdfjsLib.GlobalWorkerOptions.workerSrc = "vendor/pdfjs/pdf.worker.min.js";
    return (pdfLib = window.pdfjsLib);
  }

  function renderLists(sel) {
    $("#c-lista").innerHTML = (S.empty ? `<option value="" selected>— nenhum desenho —</option>` : "") + lists.map((l) => `<option value="${esc(l.key)}" ${l.key === sel ? "selected" : ""}>${esc(l.label)}</option>`).join("");
  }

  function useList(key) {
    const l = lists.find((x) => x.key === key) || SAMPLE;
    S.empty = false;
    $("#b-limpar").hidden = false;
    $("#b-exemplo").hidden = true;
    S.base = l.rows ? clone(l.rows) : null;
    S.lista = l;
    $("#proto-sub").textContent = l.text;
    $("#pdf-status").innerHTML = l.status || `Usando o <b>desenho de exemplo</b>. Para testar com um desenho seu, escolha o PDF.`;
    $("#b-lido").hidden = !l.pdf;
    renderLists(l.key);
    S.ctx.bom === "nova" ? novaVersao() : processar();
  }

  async function importPdf(file) {
    if (!file) return;
    const st = $("#pdf-status");
    if (!/\.pdf$/i.test(file.name) && file.type !== "application/pdf") { st.innerHTML = `<span class="c-red">✖ ${esc(file.name)} não é um PDF.</span>`; return; }
    st.innerHTML = `Lendo <b>${esc(file.name)}</b>…`;
    try {
      const lib = await getPdfLib();
      const data = new Uint8Array(await file.arrayBuffer());
      const pdf = await IacPdf.readPdf(lib, data);
      const folhas = pdf.sheets.filter((x) => x.hasList).map((x) => x.sheet || x.page).join(", ");
      if (!pdf.rows.length) {
        const motivo = pdf.textChars < 50
          ? "o PDF não tem texto (parece escaneado ou é uma imagem). Seria preciso OCR, que não está no escopo."
          : "não achei a lista de materiais com texto selecionável (cabeçalho POS / EMB / DESCRIÇÃO / QT). Em desenhos exportados do AutoCAD com fonte SHX, o texto vira linhas e não pode ser lido. Exporte o PDF com fonte TrueType ou importe pelo Inventor.";
        st.innerHTML = `<span class="c-red">✖ <b>${esc(file.name)}</b>${pdf.drawing ? ` (desenho ${esc(pdf.drawing)})` : ""}: ${motivo}</span>`;
        return;
      }
      const rows = IacPdf.toStructure(pdf);
      const key = "pdf:" + (pdf.drawing || file.name) + ":" + Date.now();
      const dw = pdf.drawing || "sem número";
      const l = {
        key, pdf, rows, file: file.name,
        label: `${dw} – ${pdf.title || file.name} (PDF)`,
        text: `Desenho ${dw}${pdf.title ? " – " + pdf.title : ""}, lido do PDF ${file.name}. Códigos do AX e bloqueios são simulados.`,
        status: `<span class="c-ok">✔</span> <b>${esc(file.name)}</b>: desenho <b>${esc(dw)}</b>, ${pdf.pages} folha(s), lista de materiais na folha ${esc(folhas)}, <b>${pdf.rows.length} posição(ões)</b> lida(s) → ${rows.length - 1} linha(s) na estrutura.`
      };
      lists.push(l);
      useList(key);
    } catch (err) {
      st.innerHTML = `<span class="c-red">✖ Erro ao ler ${esc(file.name)}: ${esc(err.message || err)}</span>`;
    }
  }

  async function clearImport() {
    const n = lists.length - 1;
    const ok = await modal("Limpar importação", `<p>A grade será esvaziada${n ? ` e ${n === 1 ? "o PDF importado será removido" : `os ${n} PDFs importados serão removidos`} da lista` : ""}.</p><p>As correções feitas na grade (vínculos, validações, níveis incluídos) serão perdidas. A parametrização não muda.</p>`,
      [{ label: "Cancelar", value: false }, { label: "Limpar", cls: "primary", value: true }]);
    if (!ok) return;
    lists.splice(1);
    Object.assign(S, { empty: true, rows: [], base: null, lista: null, copyNote: "" });
    $("#c-pdf").value = "";
    $("#proto-sub").textContent = "Nenhum desenho carregado.";
    $("#pdf-status").innerHTML = "Nenhum desenho carregado. Escolha o PDF do desenho ou use o exemplo.";
    $("#b-lido").hidden = true;
    $("#b-limpar").hidden = true;
    $("#b-exemplo").hidden = false;
    renderLists("");
    render();
  }

  function showRead() {
    const l = S.lista; if (!l || !l.pdf) return;
    const cols = ["pos", "emb", "desc", "qt", "dim", "des", "cod", "sheet"];
    const head = ["POS.", "EMB.", "DESCRIÇÃO", "QT", "DIMENSÕES", "NÚM/DES", "CÓDIGO", "Folha"];
    modal(`Lido do PDF – ${l.pdf.drawing || l.file}`,
      `<p>Título: <b>${esc(l.pdf.title || "—")}</b>. Confira se a leitura bate com a lista de materiais do desenho.</p>
       <div class="scroll"><table><thead><tr>${head.map((h) => `<th>${h}</th>`).join("")}</tr></thead><tbody>${l.pdf.rows
        .map((r) => `<tr>${cols.map((c) => `<td>${esc(r[c] || "")}</td>`).join("")}</tr>`).join("")}</tbody></table></div>`);
  }

  $("#c-lista").onchange = (e) => { if (e.target.value) useList(e.target.value); };
  $("#c-pdf").onchange = (e) => { importPdf(e.target.files[0]); e.target.value = ""; };
  $("#b-lido").onclick = showRead;
  $("#b-limpar").onclick = clearImport;
  $("#b-exemplo").onclick = () => useList(SAMPLE.key);
  const dz = $("#dropzone");
  ["dragenter", "dragover"].forEach((ev) => dz.addEventListener(ev, (e) => { e.preventDefault(); dz.classList.add("over"); }));
  ["dragleave", "drop"].forEach((ev) => dz.addEventListener(ev, (e) => { e.preventDefault(); dz.classList.remove("over"); }));
  dz.addEventListener("drop", (e) => importPdf(e.dataTransfer.files[0]));

  // ---------------- Init ----------------
  renderLists(SAMPLE.key);
  renderCtx();
  renderPar();
  processar();
})();
