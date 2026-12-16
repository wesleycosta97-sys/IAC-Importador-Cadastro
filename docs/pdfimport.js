/* IAC – leitura da LISTA DE MATERIAIS de desenhos em PDF (protótipo).
 * Funciona com PDFs exportados do Inventor/Windchill com texto selecionável.
 * Entrada: itens de texto do pdf.js (getTextContent). Sem dependências além do pdf.js. */
(function (root) {
  "use strict";

  const norm = (s) => String(s || "").normalize("NFD").replace(/[̀-ͯ]/g, "").toUpperCase();
  const key = (s) => norm(s).replace(/[^A-Z0-9]/g, "");

  // Títulos de coluna aceitos (mesma ideia do ColumnMapping do add-in)
  const HEADERS = [
    ["pos", (k) => k === "POS" || k === "ITEM" || k === "POSICAO"],
    ["emb", (k) => k === "EMB" || k === "EMBARQUE"],
    ["desc", (k) => k.startsWith("DESCRI") || k === "DENOMINACAO"],
    ["qt", (k) => ["QT", "QTD", "QTDE", "QUANT", "QUANTIDADE"].includes(k)],
    ["dim", (k) => k.startsWith("DIMENS")],
    ["des", (k) => k === "NUMDES" || k === "DESENHO" || k === "NDES" || k === "NUMDESENHO"],
    ["peso", (k) => k.startsWith("PESO")],
    ["cod", (k) => k === "COD" || k === "CODIGO" || k === "CODAX" || k === "CODIGOAX"]
  ];
  const fieldOf = (text) => { const k = key(text); const h = HEADERS.find(([, f]) => f(k)); return h ? h[0] : null; };

  /** Converte itens do pdf.js em palavras {str,x,y,w,size}, juntando pedaços colados ("DESCRI"+"ÇÃ"+"O"). */
  function toTokens(items) {
    const raw = items
      .filter((i) => i.str && i.str.trim() && Math.abs(i.transform[1]) < 0.01 && Math.abs(i.transform[2]) < 0.01)
      .map((i) => ({ str: i.str, x: i.transform[4], y: i.transform[5], w: i.width, size: Math.abs(i.transform[3]) || Math.abs(i.transform[0]) }));
    raw.sort((a, b) => b.y - a.y || a.x - b.x);
    const lines = [];
    raw.forEach((t) => {
      const l = lines.find((L) => Math.abs(L.y - t.y) <= Math.max(0.9, t.size * 0.12) && Math.abs(L.size - t.size) < 0.5);
      if (l) l.items.push(t); else lines.push({ y: t.y, size: t.size, items: [t] });
    });
    const out = [];
    lines.forEach((L) => {
      L.items.sort((a, b) => a.x - b.x);
      let cur = null;
      L.items.forEach((t) => {
        if (cur && t.x - (cur.x + cur.w) < t.size * 0.15) { cur.str += t.str; cur.w = t.x + t.w - cur.x; }
        else { cur = Object.assign({}, t); out.push(cur); }
      });
    });
    return out;
  }

  function findHeader(tokens) {
    const byLine = [];
    tokens.forEach((t) => {
      const l = byLine.find((L) => Math.abs(L.y - t.y) <= 1.2);
      if (l) l.toks.push(t); else byLine.push({ y: t.y, toks: [t] });
    });
    for (const L of byLine) {
      const cols = L.toks.map((t) => ({ t, f: fieldOf(t.str) })).filter((c) => c.f);
      const fs = new Set(cols.map((c) => c.f));
      if (fs.has("pos") && fs.has("desc") && fs.has("qt")) {
        // pode haver mais de uma lista na mesma altura: fica com as colunas próximas do POS
        cols.sort((a, b) => a.t.x - b.t.x);
        const start = cols.findIndex((c) => c.f === "pos");
        const seen = new Set(); const sel = [];
        for (let i = start; i < cols.length; i++) { if (seen.has(cols[i].f)) break; seen.add(cols[i].f); sel.push(cols[i]); }
        if (sel.some((c) => c.f === "desc") && sel.some((c) => c.f === "qt")) return { y: L.y, cols: sel.map((c) => ({ f: c.f, x0: c.t.x, x1: c.t.x + c.t.w, size: c.t.size })) };
      }
    }
    return null;
  }

  const isPos = (s) => /^\d{1,3}(\.\d{1,3})*$/.test(s.trim());

  /** Lê uma página: devolve { rows:[{pos,emb,desc,qt,dim,des,peso,cod}], header } ou null. */
  function readPage(items) {
    const tokens = toTokens(items);
    const hdr = findHeader(tokens);
    if (!hdr) return null;
    const cols = hdr.cols;
    const minX = cols[0].x0 - 12, maxX = cols[cols.length - 1].x1 + 40;
    const size = cols[0].size || 7;
    const center = (c) => (c.x0 + c.x1) / 2;
    const cand = tokens.filter((t) => t.y > hdr.y + size * 0.6 && t.x >= minX && t.x + t.w <= maxX && Math.abs(t.size - size) <= size * 0.25);
    // limites iniciais: meio entre títulos
    let bounds = cols.slice(1).map((c, i) => (cols[i].x1 + c.x0) / 2);
    const colOf = (t) => { const cx = t.x + t.w / 2; let i = 0; while (i < bounds.length && cx > bounds[i]) i++; return cols[i].f; };
    // âncoras: números de posição na coluna POS, subindo a partir do cabeçalho
    const anchors = cand.filter((t) => colOf(t) === "pos" && isPos(t.str)).sort((a, b) => a.y - b.y);
    const rows = []; let lastY = hdr.y;
    for (const a of anchors) { if (a.y - lastY > size * 5.5) break; rows.push({ y: a.y, pos: a.str.trim(), parts: [] }); lastY = a.y; }
    if (!rows.length) return { rows: [], header: hdr };
    const top = lastY + size * 1.6;
    const inTable = cand.filter((t) => t.y <= top);
    // limites finais: maior faixa vazia (sem texto) entre os centros de títulos vizinhos
    const spans = inTable.concat(cols.map((c) => ({ x: c.x0, w: c.x1 - c.x0 }))).map((t) => [t.x, t.x + t.w]).sort((a, b) => a[0] - b[0]);
    bounds = cols.slice(1).map((c, i) => {
      const L = center(cols[i]), R = center(c);
      let best = null, cursor = L;
      spans.forEach(([s, e]) => {
        if (e <= cursor) return;
        if (s > cursor) { const g0 = cursor, g1 = Math.min(s, R); if (g1 > g0 && (!best || g1 - g0 > best[1] - best[0])) best = [g0, g1]; }
        cursor = Math.max(cursor, e);
      });
      if (cursor < R && (!best || R - cursor > best[1] - best[0])) best = [cursor, R];
      return best ? (best[0] + best[1]) / 2 : (cols[i].x1 + c.x0) / 2;
    });
    inTable.forEach((t) => {
      // células alinhadas pelo topo: o texto pertence à linha cuja posição está na mesma altura ou acima
      const tol = size * 0.4;
      let best = null;
      rows.forEach((r) => { if (r.y >= t.y - tol && (!best || r.y < best.y)) best = r; });
      if (!best || best.y - t.y > size * 4) return;
      best.parts.push({ f: colOf(t), t });
    });
    const out = rows.map((r) => {
      const o = { pos: r.pos };
      cols.forEach((c) => {
        if (c.f === "pos") return;
        o[c.f] = r.parts.filter((p) => p.f === c.f).sort((a, b) => b.t.y - a.t.y || a.t.x - b.t.x).map((p) => p.t.str.trim()).join(" ").replace(/\s+/g, " ").trim();
      });
      return o;
    });
    return { rows: out, header: hdr };
  }

  /** Número do desenho, título e folha a partir do carimbo (legenda) TMSA. */
  function readTitleBlock(items) {
    const tokens = toTokens(items);
    const find = (re) => tokens.find((t) => re.test(norm(t.str)));
    const lab = find(/^DESENHO N/);
    const numbers = tokens.filter((t) => /^\d{7,8}$/.test(t.str.trim()));
    let drawing = null;
    if (lab) {
      const near = numbers.filter((t) => t.y < lab.y && lab.y - t.y < 40 && Math.abs(t.x - lab.x) < 80);
      if (near.length) drawing = near.sort((a, b) => b.size - a.size)[0].str.trim();
    }
    if (!drawing && numbers.length) drawing = numbers.slice().sort((a, b) => b.size - a.size)[0].str.trim();
    let sheet = null;
    const fl = find(/^FOLHA/);
    if (fl) { const s = tokens.find((t) => /^\d+\s*\/\s*\d+$/.test(t.str.trim()) && t.y < fl.y && fl.y - t.y < 40 && Math.abs(t.x - fl.x) < 40); if (s) sheet = s.str.replace(/\s/g, ""); }
    let title = "";
    const part = find(/^PART:?$/), sub = find(/^SUB-ASSEMBLY/);
    if (part && lab) {
      const yMin = part.y - 10, yMax = sub ? sub.y - 1 : part.y + 18;
      title = tokens.filter((t) => t.y >= yMin && t.y <= yMax && t.x > part.x + 25 && t.x < lab.x - 5 && t.size >= 8)
        .sort((a, b) => b.y - a.y || a.x - b.x).map((t) => t.str.trim()).join(" ");
    }
    return { drawing, sheet, title };
  }

  /** Lê o documento inteiro (todas as folhas – RF06/RN12/RN18). */
  async function readPdf(pdfjs, data) {
    const doc = await pdfjs.getDocument({ data }).promise;
    const res = { drawing: null, title: "", pages: doc.numPages, sheets: [], rows: [], textChars: 0 };
    const seen = new Set();
    for (let p = 1; p <= doc.numPages; p++) {
      const page = await doc.getPage(p);
      const tc = await page.getTextContent();
      res.textChars += tc.items.reduce((n, i) => n + (i.str || "").trim().length, 0);
      const tb = readTitleBlock(tc.items);
      if (!res.drawing && tb.drawing) res.drawing = tb.drawing;
      if (!res.title && tb.title) res.title = tb.title;
      const pg = readPage(tc.items);
      res.sheets.push({ page: p, sheet: tb.sheet, rows: pg ? pg.rows.length : 0, hasList: !!pg });
      if (pg) pg.rows.forEach((r) => {
        const k = r.pos + "|" + r.desc;
        if (seen.has(k)) return; seen.add(k);
        r.sheet = tb.sheet || String(p);
        res.rows.push(r);
      });
    }
    const nat = (s) => s.split(".").map((n) => n.padStart(4, "0")).join(".");
    res.rows.sort((a, b) => (nat(a.pos) < nat(b.pos) ? -1 : 1));
    return res;
  }

  // ---------- Conversão para a estrutura do protótipo ----------
  function classify(desc) {
    const d = norm(desc);
    if (/\bCHAPA\b|\bCH\b|#\s*\d/.test(d)) return "chapa";
    if (/\bTUBO\b/.test(d)) return "tubo";
    if (/\bBARRA\b|\bREDONDO\b|\bREDONDA\b|\bSEXTAVADO\b|\bCHATO\b/.test(d)) return "barra";
    if (/CANTONEIRA|PERFIL|\bVIGA\b|\bW\d|\bUDC\b|\bUE\b/.test(d)) return "perfil";
    if (/POLIACETAL|NYLON|UHMW|TECNIL|POLIETILENO|POLIURETANO|CELERON/.test(d)) return "plastico";
    return "comercial";
  }
  function category(desc, tipo) {
    const d = norm(desc);
    if (/CANTONEIRA/.test(d)) return "CANTONEIRAS";
    if (/TREFILAD/.test(d)) return "REDONDAS TREFILADAS ACO CARB";
    if (/REDOND/.test(d)) return "REDONDAS LAMINADAS";
    if (tipo === "chapa") return "ACO CARB ESTRUTURAIS";
    return "";
  }
  const num = (s) => { const v = parseFloat(String(s).replace(/\./g, "").replace(",", ".")); return isNaN(v) ? null : v; };
  function dims(s) {
    const ns = String(s || "").toUpperCase().split(/\s*X\s*/).map((x) => num(x.replace(/[^\d.,]/g, ""))).filter((v) => v != null && v > 0);
    return ns;
  }
  function embOf(s) {
    const e = norm(s).replace(/\s/g, "");
    if (/^G\d*$/.test(e)) return "G";
    if (/^PI\d*$/.test(e)) return "PI";
    if (e === "#") return "#";
    if (/^(-|–|—)$/.test(String(s).trim())) return "-";
    if (e === "IC") return "IC";
    return "";
  }
  const pad = (p) => (p.includes(".") ? p : p.padStart(3, "0"));
  function diametro(desc) {
    const m = /(?:Ø|DIAM\.?\s*)\s*(\d+)(?:[.,](\d+)\/(\d+)|\/(\d+))?\s*"/.exec(desc || "");
    if (!m) return null;
    if (m[2]) return +m[1] + m[2] / m[3];
    if (m[4]) return m[1] / m[4];
    return +m[1];
  }

  /** Monta as linhas da estrutura do simulador a partir do resultado do PDF. */
  function toStructure(pdf) {
    const dw = pdf.drawing || "SEM-NUMERO";
    const rows = [{ id: "r", pai: null, nivel: 0, emb: "G", desenho: dw, posicao: "000", descOrig: pdf.title || ("DESENHO " + dw), tipo: "conjunto", unidade: "UN", qtd: 1 }];
    const ids = new Set(["r"]);
    pdf.rows.forEach((x) => {
      let id = x.pos; while (ids.has(id)) id += "'"; ids.add(id);
      const parentPos = x.pos.includes(".") ? x.pos.slice(0, x.pos.lastIndexOf(".")) : null;
      const pai = parentPos && ids.has(parentPos) ? parentPos : "r";
      const nivel = pai === "r" ? 1 : (rows.find((r) => r.id === pai).nivel + 1);
      const emb = embOf(x.emb || "");
      const desc = (x.desc || "").trim();
      const qtd = num(x.qt) ?? 0;
      const ownDw = /^\d{6,9}$/.test((x.des || "").trim()) && x.des.trim() !== dw ? x.des.trim() : null;
      const cod = /^[A-Z]{0,3}\d{4,}$/i.test((x.cod || "").trim()) ? x.cod.trim().toUpperCase() : "";
      const ds = dims(x.dim);
      const tipo = classify(desc);
      const mpLine = (o) => {
        const u = o.tipo === "chapa" ? "m²" : ["barra", "perfil", "tubo"].includes(o.tipo) && ds.length ? "mm" : "UN";
        Object.assign(o, { unidade: u, categoria: category(desc, o.tipo), diametro: diametro(desc) });
        if (u === "m²") { o.largura = ds.length > 1 ? ds[0] : null; o.comprimento = ds.length > 1 ? ds[1] : ds[0] ?? null; }
        else if (u === "mm") o.comprimento = ds[ds.length - 1] ?? null;
        return o;
      };
      const base = { id, pai, nivel, emb, descOrig: desc, qtd, folha: x.sheet };
      if (emb === "IC") {
        rows.push(ds.length && tipo !== "comercial" ? mpLine(Object.assign(base, { desenho: dw, posicao: pad(x.pos), mp: cod, tipo })) : Object.assign(base, { desenho: dw, posicao: pad(x.pos), mp: cod, tipo: "comercial", unidade: "UN" }));
        return;
      }
      if (ownDw) {
        // item com desenho próprio (detalhamento único → posição 001, RF07/RN03)
        const isPeca = emb === "-" || emb === "PI" || (cod && ds.length);
        const line = Object.assign(base, { desenho: ownDw, posicao: "001", tipo: isPeca ? "peca" : "conjunto", unidade: "UN", criar03: emb === "-" });
        rows.push(line);
        if (cod) {
          const mid = id + ".mp"; ids.add(mid);
          rows.push(mpLine({ id: mid, pai: id, nivel: nivel + 1, emb: "", desenho: ownDw, posicao: "001", descOrig: desc, mp: cod, tipo: tipo === "comercial" ? "comercial" : tipo, qtd: 1, folha: x.sheet }));
        } else {
          line.nota = `${isPeca ? "Matéria-prima" : "Componentes"} no desenho ${ownDw}: importe o PDF desse desenho para completar a estrutura`;
        }
        return;
      }
      if (cod) { rows.push(mpLine(Object.assign(base, { desenho: dw, posicao: pad(x.pos), mp: cod, tipo }))); return; }
      rows.push(Object.assign(base, { desenho: dw, posicao: pad(x.pos), tipo: emb === "G" || emb === "#" ? "conjunto" : "peca", unidade: "UN", criar03: emb === "-" }));
    });
    return rows;
  }

  const api = { toTokens, readPage, readTitleBlock, readPdf, toStructure };
  if (typeof module !== "undefined" && module.exports) module.exports = api;
  else root.IacPdf = api;
})(typeof window !== "undefined" ? window : this);
