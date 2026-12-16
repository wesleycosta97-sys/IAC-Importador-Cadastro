using System;
using System.Collections.Generic;
using System.Linq;
using Iac.Core.Ax;
using Iac.Core.Model;

namespace Iac.Core.Rules
{
    /// <summary>
    /// Alterações manuais na estrutura. Todas exigem item novo ou nova versão de BOM (RN21).
    /// Depois de cada alteração, chame ImportProcessor.Process de novo.
    /// </summary>
    public class StructureEditor
    {
        readonly List<StructureLine> _lines;
        readonly ImportContext _ctx;
        int _seq;

        public StructureEditor(List<StructureLine> lines, ImportContext ctx)
        {
            _lines = lines;
            _ctx = ctx;
        }

        void EnsureEditable(string rf)
        {
            if (!_ctx.IsEditable)
                throw new InvalidOperationException($"{rf}: permitido somente para item novo ou nova versão de BOM (RN21).");
        }

        StructureLine Get(string id) => _lines.FirstOrDefault(l => l.Id == id) ?? throw new ArgumentException("Linha não encontrada: " + id);

        void InsertAfterSubtree(StructureLine parent, StructureLine line)
        {
            var ids = new HashSet<string> { parent.Id };
            int last = _lines.IndexOf(parent);
            for (int i = last + 1; i < _lines.Count; i++)
            {
                if (_lines[i].ParentId != null && ids.Contains(_lines[i].ParentId)) { ids.Add(_lines[i].Id); last = i; }
            }
            _lines.Insert(last + 1, line);
        }

        /// <summary>RF03 – inclusão de nível (processo interno/terceirizado, subestrutura).</summary>
        public StructureLine AddLevel(string parentId, string description, string position)
        {
            EnsureEditable("RF03");
            var p = Get(parentId);
            var l = new StructureLine
            {
                Id = $"N{++_seq}", ParentId = p.Id, Level = p.Level + 1, Emb = EmbMark.G, Type = MaterialType.Level,
                Drawing = p.Drawing, Position = position, OriginalDescription = description, Unit = "UN", Quantity = 1,
                AddedManually = true, ManualDrawingPosition = true
            };
            InsertAfterSubtree(p, l);
            return l;
        }

        /// <summary>RF04 – mão de obra (itens do depósito S01).</summary>
        public StructureLine AddLabor(string parentId, AxItem labor, decimal hours)
        {
            EnsureEditable("RF04");
            var p = Get(parentId);
            var l = new StructureLine
            {
                Id = $"MO{++_seq}", ParentId = p.Id, Level = p.Level + 1, Type = MaterialType.Labor, AxCode = labor.Code,
                Drawing = p.Drawing, Position = "MO" + _seq, OriginalDescription = labor.Name, Unit = "h", Quantity = hours,
                AddedManually = true, ManualDrawingPosition = true
            };
            InsertAfterSubtree(p, l);
            return l;
        }

        public void Remove(string id)
        {
            EnsureEditable("RF03");
            var ids = new HashSet<string> { id };
            foreach (var l in _lines) if (l.ParentId != null && ids.Contains(l.ParentId)) ids.Add(l.Id);
            _lines.RemoveAll(l => ids.Contains(l.Id));
        }

        /// <summary>RF08 – edição manual de desenho, posição e código da matéria-prima.</summary>
        public void Edit(string id, string drawing = null, string position = null, string rawMaterialCode = null)
        {
            EnsureEditable("RF08");
            var l = Get(id);
            if (drawing != null) { l.Drawing = drawing; l.ManualDrawingPosition = true; }
            if (position != null) { l.Position = position; l.ManualDrawingPosition = true; }
            if (rawMaterialCode != null) l.AxCode = rawMaterialCode;
        }

        /// <summary>RF11 – substitui código bloqueado.</summary>
        public void ReplaceBlocked(string id, AxItem replacement)
        {
            EnsureEditable("RF11");
            if (replacement.Blocked) throw new InvalidOperationException("O substituto também está bloqueado.");
            LinkCode(id, replacement);
        }

        /// <summary>RF20 – vincula manualmente um código existente do AX.</summary>
        public void LinkCode(string id, AxItem item)
        {
            EnsureEditable("RF20");
            var l = Get(id);
            l.AxCode = item.Code;
            l.CreateCode03 = false;
            if (l.Emb == EmbMark.Dash) l.Type = MaterialType.Linked;
            if (l.NeedsCode03)
            {
                // Linha que geraria 03 passa a usar o código existente
                l.Emb = EmbMark.Dash;
                l.Type = MaterialType.Linked;
            }
        }

        /// <summary>RF19 – chapa &gt; 25 mm: item existente compatível ou novo item.</summary>
        public void ResolveThickPlate(string id, string code)
        {
            var l = Get(id);
            l.AxCode = code;
            l.ThickPlateResolved = true;
        }

        /// <summary>RF15 / RN14 – marca item dentro/fora do escopo (os filhos acompanham).</summary>
        public void SetScope(string id, bool inScope)
        {
            EnsureEditable("RF15");
            Get(id).InScope = inScope;
        }
    }

    /// <summary>RN21 – nova versão de BOM: pergunta se copia a BOM anterior, em cascata para os itens 03.</summary>
    public static class BomCopyPlanner
    {
        /// <param name="previous">BOM da versão anterior (linha raiz + componentes).</param>
        /// <param name="copyRoot">"Deseja copiar a BOM da versão anterior?"</param>
        /// <param name="copyItem03">Mesma pergunta para cada item 03 copiado, nível a nível.</param>
        public static List<StructureLine> Plan(List<StructureLine> previous, bool copyRoot, Func<StructureLine, bool> copyItem03)
        {
            var root = previous.First(l => l.IsRoot);
            if (!copyRoot) return new List<StructureLine> { root };

            var skip = new HashSet<string>();
            var result = new List<StructureLine>();
            foreach (var l in previous)
            {
                if (l.ParentId != null && skip.Contains(l.ParentId)) { skip.Add(l.Id); continue; }
                result.Add(l);
                bool isItem03 = !l.IsRoot && (l.Emb == EmbMark.G || l.Emb == EmbMark.PI || l.Emb == EmbMark.Hash);
                bool hasChildren = previous.Any(c => c.ParentId == l.Id);
                if (isItem03 && hasChildren && !copyItem03(l))
                {
                    // filhos deste item não são copiados
                    foreach (var c in previous.Where(c => c.ParentId == l.Id)) skip.Add(c.Id);
                }
            }
            // remove descendentes de itens pulados
            return result.Where(l => !skip.Contains(l.Id)).ToList();
        }
    }
}
