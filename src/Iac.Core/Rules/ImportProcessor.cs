using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Iac.Core.Ax;
using Iac.Core.Model;
using Iac.Core.Parameters;

namespace Iac.Core.Rules
{
    public interface ICodeGenerator
    {
        string Next();
    }

    /// <summary>Gera códigos 03 continuando a maior sequência existente no AX (ex.: T0211556 → T0211557).</summary>
    public class SequentialCodeGenerator : ICodeGenerator
    {
        readonly string _prefix;
        long _last;
        readonly int _digits;

        public SequentialCodeGenerator(string prefix, long lastUsed, int digits = 6)
        {
            _prefix = prefix;
            _last = lastUsed;
            _digits = digits;
        }

        public string Next() => _prefix + (++_last).ToString(new string('0', _digits), CultureInfo.InvariantCulture);
    }

    public class ImportResult
    {
        public List<StructureLine> Lines { get; set; }
        public ExportCheck Export { get; set; }
        public IEnumerable<StructureLine> InScope => Lines.Where(l => !l.OutOfScope);
        public int RedCount => InScope.Count(l => l.RowColor == Severity.Red);
        public int YellowCount => InScope.Count(l => l.RowColor == Severity.Yellow);
    }

    /// <summary>
    /// Aplica todas as regras do IAC sobre a estrutura lida do desenho. Pode ser chamado de novo
    /// a cada edição do usuário: os códigos gerados e as decisões ficam guardados na própria linha.
    /// </summary>
    public class ImportProcessor
    {
        readonly IacParameters _p;
        readonly IAxCatalog _ax;
        readonly ICodeGenerator _gen;

        public ImportProcessor(IacParameters parameters, IAxCatalog ax, ICodeGenerator generator = null)
        {
            _p = parameters;
            _ax = ax;
            _gen = generator ?? new SequentialCodeGenerator(parameters.CodePrefix, ax.MaxNumber(parameters.CodePrefix));
        }

        public ImportResult Process(List<StructureLine> lines, ImportContext ctx)
        {
            var byId = lines.ToDictionary(l => l.Id);
            Func<StructureLine, StructureLine> parent = l => l.ParentId != null && byId.TryGetValue(l.ParentId, out var p) ? p : null;
            Func<StructureLine, List<StructureLine>> children = l => lines.Where(c => c.ParentId == l.Id).ToList();

            foreach (var l in lines)
            {
                l.Issues.Clear();
                if (l.Type == MaterialType.Unknown) l.Type = Classify(l);
            }

            // RN14 – fora de escopo (a linha ou qualquer ancestral)
            foreach (var l in lines) l.OutOfScope = Ancestors(l, parent).Prepend(l).Any(a => !a.InScope);

            // RN01 – geração obrigatória de código
            foreach (var l in lines) l.NeedsCode03 = NeedsCode03(l);

            // RN02 / RF07 / RN03 – desenho e posição
            foreach (var l in lines.Where(x => !x.ManualDrawingPosition && !x.IsRoot))
            {
                var p = parent(l);
                if (!l.DetailedInAssembly) { l.Position = "001"; continue; }
                if (p != null && p.NeedsCode03 && !l.NeedsCode03 && MaterialClassifier.IsRawMaterial(l.Type) && children(p).Count == 1)
                {
                    l.Drawing = "--";
                    l.Position = "001";
                }
            }

            // RF13 / RN20 – códigos
            foreach (var l in lines) AssignCode(l, ctx);

            // Categoria de compras a partir do cadastro do AX
            foreach (var l in lines.Where(x => string.IsNullOrEmpty(x.PurchaseCategory)))
                l.PurchaseCategory = _ax.Find(l.AxCode)?.PurchaseCategory;

            // RF02 – descrição
            foreach (var l in lines)
                l.Description = l.NeedsCode03 ? $"{l.OriginalDescription} – {l.Drawing}" : l.OriginalDescription;

            // RN02 – depósito, nº de operação, Concluir, tipo de linha (pais antes dos filhos)
            foreach (var root in lines.Where(l => l.IsRoot)) DeriveWarehouse(root, null, ctx, children);

            // RF12 / RN06 – sucata
            foreach (var l in lines) ApplyScrap(l);

            Validate(lines, ctx, parent, children);

            return new ImportResult { Lines = lines, Export = ExportGate.Check(lines, ctx) };
        }

        // ------------------------------------------------------------------
        static IEnumerable<StructureLine> Ancestors(StructureLine l, Func<StructureLine, StructureLine> parent)
        {
            for (var p = parent(l); p != null; p = parent(p)) yield return p;
        }

        static MaterialType Classify(StructureLine l)
        {
            var t = MaterialClassifier.Classify(l.OriginalDescription);
            if (t != MaterialType.Unknown) return t;
            switch (l.Emb)
            {
                case EmbMark.G: case EmbMark.Hash: return MaterialType.Assembly;
                case EmbMark.PI: return MaterialType.Part;
                case EmbMark.IC: return MaterialType.Commercial;
                case EmbMark.Dash: return MaterialType.Linked;
                default: return string.IsNullOrEmpty(l.AxCode) ? MaterialType.Unknown : MaterialType.Commercial;
            }
        }

        static bool NeedsCode03(StructureLine l)
        {
            if (l.Type == MaterialType.Labor) return false;
            if (l.Type == MaterialType.Level) return true;
            switch (l.EffectiveEmb)
            {
                case EmbMark.G:
                case EmbMark.PI:
                case EmbMark.Hash:
                    return true;
                case EmbMark.Dash:
                    return l.CreateCode03;
                case EmbMark.IC:
                    // Somente quando o item de embarque está em mm ou m²; senão usa o código do AX da legenda
                    return string.IsNullOrEmpty(l.AxCode) && (l.Unit == "mm" || l.Unit == "m²" || l.Unit == "m2");
                default:
                    return l.IsRoot;
            }
        }

        void AssignCode(StructureLine l, ImportContext ctx)
        {
            l.CodeReused = false;
            if (l.IsRoot && ctx.BomSituation != BomSituation.NewItem && !string.IsNullOrEmpty(ctx.ExistingRootCode))
            {
                l.Code = ctx.ExistingRootCode;
                l.CodeReused = true;
                return;
            }
            if (!l.NeedsCode03)
            {
                l.Code = l.AxCode;
                return;
            }
            var existing = _ax.FindByDrawingPosition(l.Drawing, l.Position);
            if (existing != null && !l.ForceNewCode)
            {
                l.Code = existing.Code;
                l.CodeReused = true;
                return;
            }
            if (string.IsNullOrEmpty(l.GeneratedCode)) l.GeneratedCode = _gen.Next();
            l.Code = l.GeneratedCode;
        }

        void DeriveWarehouse(StructureLine l, StructureLine p, ImportContext ctx, Func<StructureLine, List<StructureLine>> children)
        {
            if (p == null)
            {
                l.Warehouse = l.WarehouseOverride ?? ctx.ParentWarehouse;
                l.Operation = null;
                l.Finish = false;
                l.LineType = null;
            }
            else
            {
                l.Warehouse = l.WarehouseOverride ?? DefaultWarehouse(l, p);
                var m = _p.FindMatrix(p.Warehouse, l.Warehouse);
                if (m == null)
                {
                    l.Operation = null;
                    l.Finish = false;
                }
                else
                {
                    l.Operation = m.UseRawMaterialOperation ? _p.FindRawMaterialOperation(l.Type)?.Operation : m.Operation;
                    l.Finish = m.Finish;
                }
                // Padrão: código 03 = Fantasma; MP e comerciais = Item. Alterável e não impeditivo.
                l.LineType = l.LineTypeOverride ?? (l.NeedsCode03 ? "Fantasma" : m?.DefaultLineType ?? "Item");
            }
            foreach (var c in children(l)) DeriveWarehouse(c, l, ctx, children);
        }

        string DefaultWarehouse(StructureLine l, StructureLine p)
        {
            if (l.Type == MaterialType.Labor) return _p.LaborWarehouse;
            if (l.NeedsCode03 || l.Type == MaterialType.Linked) return p.Warehouse;
            if (MaterialClassifier.IsRawMaterial(l.Type)) return _p.RawMaterialWarehouse;
            return _p.CommercialWarehouse;
        }

        void ApplyScrap(StructureLine l)
        {
            l.ScrapPercent = null;
            l.ScrapNote = null;
            if (l.IsRoot || string.IsNullOrEmpty(l.PurchaseCategory) && l.Type != MaterialType.Plate) return;
            var raw = _p.FindRawMaterialOperation(l.Type);
            if (l.Type == MaterialType.Plate || raw != null && raw.NeverScrap)
            {
                l.ScrapNote = "Chapa nunca recebe sucata";
                return;
            }
            var pct = _p.ScrapPercentFor(l.PurchaseCategory);
            if (pct == null) { l.ScrapNote = $"Categoria {l.PurchaseCategory} sem % de sucata"; return; }
            if (!_p.IsScrapOperation(l.Operation)) { l.ScrapNote = $"Operação {l.Operation?.ToString() ?? "?"} não considerada na sucata"; return; }
            if (MaterialClassifier.IsBarTubeProfile(l.Type))
            {
                var d = DescriptionParser.DiameterInches(l.OriginalDescription, _p.DiameterPattern);
                if (d.HasValue && d.Value >= _p.RoundDiameterLimitInches)
                {
                    l.ScrapNote = $"Ø {d.Value:0.###}\" ≥ limite {_p.RoundDiameterLimitInches:0.###}\"";
                    return;
                }
            }
            l.ScrapPercent = pct;
        }

        // ------------------------------------------------------------------
        void Validate(List<StructureLine> lines, ImportContext ctx, Func<StructureLine, StructureLine> parent, Func<StructureLine, List<StructureLine>> children)
        {
            var edges = lines.Where(l => !l.OutOfScope && !l.IsRoot && parent(l) != null && !string.IsNullOrEmpty(l.Code) && !string.IsNullOrEmpty(parent(l).Code))
                             .Select(l => (from: parent(l).Code, to: l.Code)).ToList();

            foreach (var l in lines)
            {
                var add = new Action<Severity, string, string>((s, r, m) => l.Issues.Add(new Issue(s, r, m)));
                if (l.OutOfScope) { add(Severity.Info, "RN14", "Fora de escopo – não será importado"); continue; }

                if (l.IsRoot)
                {
                    if (string.IsNullOrEmpty(l.Warehouse)) add(Severity.Red, "RF01", "Depósito do item pai não informado");
                    else if (!_p.IsWarehouseEnabled(l.Warehouse)) add(Severity.Red, "RF01", $"Depósito {l.Warehouse} não habilitado ou inexistente no AX");
                    if (string.IsNullOrEmpty(ctx.ItemModel) || !_p.ItemModels.Any(m => m.Enabled && m.Code == ctx.ItemModel) || !_p.CanEnableModel(ctx.ItemModel))
                        add(Severity.Red, "RF01", $"Modelo de item '{ctx.ItemModel}' não habilitado (somente {_p.AllowedModelPrefix})");
                    if (ctx.BomSituation == BomSituation.NewItem && l.CodeReused && _ax.Find(l.Code)?.HasBom == true)
                        add(Severity.Red, "RN21", $"O item {l.Code} já possui BOM no AX: escolha \"Nova versão de BOM\" (versão existente não pode ser alterada)");
                    if (ctx.ItemGroup != _p.AllowedItemGroup) add(Severity.Red, "RF01", $"O IAC cria somente itens do grupo {_p.AllowedItemGroup}");
                }
                else
                {
                    if (string.IsNullOrEmpty(l.Code)) add(Severity.Red, "RF09", "Código obrigatório ausente");
                    if (string.IsNullOrEmpty(l.Drawing)) add(Severity.Red, "RN02", "Desenho obrigatório");
                    if (string.IsNullOrEmpty(l.Position)) add(Severity.Red, "RN02", "Posição obrigatória");
                    if (string.IsNullOrEmpty(l.Warehouse)) add(Severity.Red, "RF09", "Depósito obrigatório");
                    else if (!_p.IsWarehouseEnabled(l.Warehouse)) add(Severity.Red, "RF01", $"Depósito {l.Warehouse} não habilitado ou inexistente no AX");
                    if (l.Operation == null)
                        add(Severity.Red, "RN02", _p.FindMatrix(parent(l)?.Warehouse, l.Warehouse) == null
                            ? $"Sem nº de operação na matriz para {parent(l)?.Warehouse} → {l.Warehouse}"
                            : "Nº de operação obrigatório");
                    if (l.Quantity <= 0) add(Severity.Red, "RF09", "Quantidade deve ser maior que zero");
                    if ((l.Unit == "mm" || l.Unit == "m") && !(l.Length > 0)) add(Severity.Red, "RF09", $"Comprimento obrigatório para unidade {l.Unit}");
                    if (l.Unit == "m²" || l.Unit == "m2")
                    {
                        if (!(l.Width > 0)) add(Severity.Red, "RF09", "Largura obrigatória para unidade m²");
                        if (!(l.Length > 0)) add(Severity.Red, "RF09", "Comprimento obrigatório para unidade m²");
                    }
                    if (l.EffectiveEmb == EmbMark.Hash && children(l).Count == 0)
                        add(Severity.Red, "RF09", "(#) marcação no desenho filho, mas o desenho filho não foi encontrado/lido");
                    if (l.EffectiveEmb == EmbMark.Hash && children(l).Any(c => c.Emb == EmbMark.None && !MaterialClassifier.IsRawMaterial(c.Type)))
                        add(Severity.Red, "RF09", "(#) itens abaixo precisam ter embarque marcado");
                }

                // RF01 – códigos informados precisam existir e estar ativos no AX; RF11 / RN09 – bloqueados
                if (!string.IsNullOrEmpty(l.Code) && !(l.NeedsCode03 && !l.CodeReused))
                {
                    var ax = _ax.Find(l.Code);
                    if (ax == null) add(Severity.Red, "RF01", $"Código {l.Code} não existe no AX");
                    else if (ax.Blocked) add(Severity.Red, "RF11", $"Código {l.Code} bloqueado no AX – substitua antes de exportar");
                    else if (!ax.Active) add(Severity.Red, "RF01", $"Código {l.Code} inativo no AX");
                }

                // RF10 / RN05 – recircularidade (direta ou indireta)
                var p = parent(l);
                if (p != null && !string.IsNullOrEmpty(l.Code) && !string.IsNullOrEmpty(p.Code) && Reaches(edges, l.Code, p.Code))
                    add(Severity.Red, "RF10", string.Equals(l.Code, p.Code, StringComparison.OrdinalIgnoreCase)
                        ? $"Recircularidade: o item {l.Code} está inserido na sua própria BOM"
                        : $"Recircularidade: {l.Code} já contém {p.Code} na estrutura ({p.Code} → {l.Code} → … → {p.Code})");

                // RF19 / RN17 – chapas grossas
                if (l.Type == MaterialType.Plate && !l.ThickPlateResolved)
                {
                    var t = DescriptionParser.ThicknessMm(l.OriginalDescription, _p.ThicknessPattern);
                    if (t > _p.ThickPlateLimitMm)
                        add(Severity.Red, "RF19", $"Chapa {t:0.##} mm > {_p.ThickPlateLimitMm:0.##} mm: selecione item existente compatível ou crie novo");
                }

                // RF05 / RN15 – possível terceirização (amarelo)
                if (MaterialClassifier.IsBarTubeProfile(l.Type))
                    add(Severity.Yellow, "RF05", "Barra/tubo/perfil: verificar possível terceirização");
                if (HasOutsourcingKeyword(l.OriginalDescription) || HasOutsourcingKeyword(l.Drawing))
                    add(Severity.Yellow, "RF05", "Desenho com usinagem: verificar terceirização");

                if (l.CodeReused && !l.IsRoot) add(Severity.Info, "RF13", $"Código existente no AX reutilizado ({l.Code})");
                if (!string.IsNullOrEmpty(l.Etc)) add(Severity.Info, "RF14", $"ETC {l.Etc} – linha tratada como IC");
                if (l.ScrapPercent.HasValue) add(Severity.Info, "RF12", $"Sucata automática {l.ScrapPercent:0.##}%");
                else if (l.ScrapNote != null && MaterialClassifier.IsBarTubeProfile(l.Type)) add(Severity.Info, "RN06", "Sem sucata: " + l.ScrapNote);
            }
        }

        bool HasOutsourcingKeyword(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var words = Regex.Split(text.ToUpperInvariant(), @"[^\p{L}\p{N}]+");
            return words.Any(w => _p.OutsourcingKeywords.Any(k => w == k.ToUpperInvariant()));
        }

        /// <summary>Existe caminho from →…→ to no grafo de códigos? (from == to conta)</summary>
        static bool Reaches(List<(string from, string to)> edges, string from, string to)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push(from);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                if (string.Equals(c, to, StringComparison.OrdinalIgnoreCase)) return true;
                if (!seen.Add(c)) continue;
                foreach (var e in edges.Where(e => string.Equals(e.from, c, StringComparison.OrdinalIgnoreCase))) stack.Push(e.to);
            }
            return false;
        }
    }
}
