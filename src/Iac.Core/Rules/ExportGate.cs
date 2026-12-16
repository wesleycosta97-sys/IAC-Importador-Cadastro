using System.Collections.Generic;
using System.Linq;
using Iac.Core.Model;

namespace Iac.Core.Rules
{
    public class ExportCheck
    {
        /// <summary>Sem nenhum impeditivo (vermelho) e BOM editável.</summary>
        public bool Allowed { get; set; }
        public List<string> Blockers { get; } = new List<string>();
        /// <summary>Alertas amarelos ainda não validados pelo usuário (RN11).</summary>
        public List<string> PendingWarnings { get; } = new List<string>();
    }

    /// <summary>Seção 4 – critérios gerais de exportação.</summary>
    public static class ExportGate
    {
        public static ExportCheck Check(IEnumerable<StructureLine> lines, ImportContext ctx)
        {
            var r = new ExportCheck();
            if (ctx.BomSituation == BomSituation.ExistingBomVersion)
                r.Blockers.Add("Versão de BOM existente no AX não pode ser alterada pelo IAC (RN21). Escolha nova versão de BOM.");

            foreach (var l in lines.Where(x => !x.OutOfScope))
            {
                foreach (var i in l.Issues.Where(i => i.Severity == Severity.Red))
                    r.Blockers.Add($"{Label(l)}: {i.Message} ({i.Rule})");
                if (!l.WarningsValidated)
                    foreach (var i in l.Issues.Where(i => i.Severity == Severity.Yellow))
                        r.PendingWarnings.Add($"{Label(l)}: {i.Message} ({i.Rule})");
            }
            r.Allowed = r.Blockers.Count == 0;
            return r;
        }

        static string Label(StructureLine l) => l.IsRoot ? $"Item pai {l.Code}" : $"Linha {l.Id} – {l.OriginalDescription}";
    }
}
