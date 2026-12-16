using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Iac.Core.Ax;
using Iac.Core.Export;
using Iac.Core.Model;
using Iac.Core.Parameters;
using Iac.Core.Rules;
using Xunit;

namespace Iac.Core.Tests
{
    public class RulesTests
    {
        static readonly string Samples = Path.Combine(AppContext.BaseDirectory, "samples");

        static (ImportProcessor proc, List<StructureLine> lines, ImportContext ctx, CsvAxCatalog ax, IacParameters p) Setup(BomSituation bom = BomSituation.NewBomVersion)
        {
            var p = DefaultParameters.Create();
            var ax = CsvAxCatalog.Load(Path.Combine(Samples, "itens_ax.csv"), Path.Combine(Samples, "etc_ax.csv"));
            var lines = StructureCsv.Load(Path.Combine(Samples, "estrutura_72054701.csv"));
            var ctx = new ImportContext
            {
                ListDrawing = "72054701", ParentWarehouse = "E01", ItemModel = "03-PROD PROCESSO-COMP ACO",
                BomSituation = bom, ExistingRootCode = "T0211556"
            };
            return (new ImportProcessor(p, ax), lines, ctx, ax, p);
        }

        static StructureLine L(ImportResult r, string id) => r.Lines.Single(l => l.Id == id);
        static bool HasRule(StructureLine l, string rule, Severity s) => l.Issues.Any(i => i.Rule == rule && i.Severity == s);

        [Fact]
        public void RF02_descricao_concatena_desenho()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.Equal("GOLA – 72054701", L(r, "2").Description);
            Assert.Equal("CHAPA ACO ASTM A36 #4,75MM", L(r, "2.1").Description); // MP mantém a descrição do AX
        }

        [Fact]
        public void RF13_reutiliza_codigo_existente_e_gera_novo_quando_nao_existe()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.Equal("T0211553", L(r, "1").Code);
            Assert.True(L(r, "1").CodeReused);
            Assert.Equal("T0215444", L(r, "2").Code); // continua a maior sequência T0 do AX
            Assert.False(L(r, "2").CodeReused);

            L(r, "1").ForceNewCode = true;
            r = proc.Process(lines, ctx);
            Assert.StartsWith("T02154", L(r, "1").Code);
        }

        [Fact]
        public void Codigo_gerado_se_mantem_ao_reprocessar()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var a = proc.Process(lines, ctx).Lines.Single(l => l.Id == "3").Code;
            var b = proc.Process(lines, ctx).Lines.Single(l => l.Id == "3").Code;
            Assert.Equal(a, b);
        }

        [Fact]
        public void RN02_mp_unica_de_peca_recebe_desenho_tracos_e_posicao_001()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.Equal("--", L(r, "3.1").Drawing);
            Assert.Equal("001", L(r, "3.1").Position);
            // conjunto com várias subposições mantém desenho do conjunto e subposição
            Assert.Equal("72054701", L(r, "2.1").Drawing);
            Assert.Equal("2.1", L(r, "2.1").Position);
        }

        [Fact]
        public void RN02_matriz_deposito_operacao()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            var gola = L(r, "2");
            Assert.Equal(("E01", 290, true, "Fantasma"), (gola.Warehouse, gola.Operation.Value, gola.Finish, gola.LineType));
            var chapa = L(r, "2.1");
            Assert.Equal(("P04", 10, true, "Item"), (chapa.Warehouse, chapa.Operation.Value, chapa.Finish, chapa.LineType));
            var barra = L(r, "2.2");
            Assert.Equal(12, barra.Operation);
            var parafuso = L(r, "4");
            Assert.Equal(("A01", 960, false), (parafuso.Warehouse, parafuso.Operation.Value, parafuso.Finish));
        }

        [Fact]
        public void RN02_troca_do_deposito_pai_recalcula_filhos()
        {
            var (proc, lines, ctx, _, _) = Setup();
            ctx.ParentWarehouse = "MT1";
            var r = proc.Process(lines, ctx);
            Assert.Equal(950, L(r, "2").Operation);   // MT1 → MT1
            Assert.Equal(940, L(r, "4").Operation);   // MT1 → A01
        }

        [Fact]
        public void RN02_combinacao_fora_da_matriz_fica_vermelha()
        {
            var (proc, lines, ctx, _, _) = Setup();
            ctx.ParentWarehouse = "CA1";
            var r = proc.Process(lines, ctx);
            Assert.Null(L(r, "4").Operation);
            Assert.True(HasRule(L(r, "4"), "RN02", Severity.Red));
        }

        [Fact]
        public void RF12_RN06_sucata_por_categoria_e_diametro()
        {
            var (proc, lines, ctx, _, p) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.Null(L(r, "2.2").ScrapPercent);      // Ø4" ≥ 3"
            Assert.Equal(10m, L(r, "2.3").ScrapPercent); // Ø1.1/2" < 3"
            Assert.Null(L(r, "2.1").ScrapPercent);      // chapa nunca recebe

            p.RoundDiameterLimitInches = 5m;
            r = proc.Process(lines, ctx);
            Assert.Equal(10m, L(r, "2.2").ScrapPercent);

            p.ScrapOperations.Single(o => o.Code == "12").Enabled = false;
            r = proc.Process(lines, ctx);
            Assert.Null(L(r, "2.3").ScrapPercent);
        }

        [Theory]
        [InlineData("BARRA REDONDA Ø4\"", 4)]
        [InlineData("BARRA REDONDA Ø1.1/2\"", 1.5)]
        [InlineData("BARRA REDONDA Ø 1 1/2\"", 1.5)]
        [InlineData("BARRA REDONDA Ø3/4\"", 0.75)]
        [InlineData("BARRA REDONDA Ø2,5 POL", 2.5)]
        public void Leitura_de_diametro(string desc, double expected) =>
            Assert.Equal((decimal)expected, DescriptionParser.DiameterInches(desc));

        [Theory]
        [InlineData("CHAPA ACO ASTM A36 #31,75MM", 31.75)]
        [InlineData("CHAPA ACO # 6.35 MM", 6.35)]
        [InlineData("CHAPA INOX ESP. 25MM", 25)]
        public void Leitura_de_espessura(string desc, double expected) =>
            Assert.Equal((decimal)expected, DescriptionParser.ThicknessMm(desc));

        [Fact]
        public void RF09_campos_obrigatorios()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.True(HasRule(L(r, "3.1"), "RF09", Severity.Red)); // comprimento em mm
            lines.Single(l => l.Id == "6").Quantity = 0;
            r = proc.Process(lines, ctx);
            Assert.Contains(L(r, "6").Issues, i => i.Message.Contains("Quantidade"));
        }

        [Fact]
        public void RF10_recircularidade_direta_e_indireta()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.True(HasRule(L(r, "1.3"), "RF10", Severity.Red)); // item dentro da própria BOM

            // A → B → A
            var lines2 = new List<StructureLine>
            {
                new StructureLine { Id = "A", Emb = EmbMark.G, Drawing = "1", Position = "000", OriginalDescription = "A", Quantity = 1 },
                new StructureLine { Id = "B", ParentId = "A", Emb = EmbMark.Dash, AxCode = "T0211553", Drawing = "1", Position = "001", OriginalDescription = "B", Quantity = 1, Unit = "UN" },
                new StructureLine { Id = "C", ParentId = "B", Emb = EmbMark.Dash, AxCode = "T0211556", Drawing = "1", Position = "002", OriginalDescription = "A de novo", Quantity = 1, Unit = "UN" }
            };
            r = proc.Process(lines2, ctx); // raiz recebe T0211556 (nova versão)
            Assert.True(HasRule(r.Lines.Single(l => l.Id == "C"), "RF10", Severity.Red));
        }

        [Fact]
        public void RF11_codigo_bloqueado_e_substituicao()
        {
            var (proc, lines, ctx, ax, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.True(HasRule(L(r, "5"), "RF11", Severity.Red));
            new StructureEditor(lines, ctx).ReplaceBlocked("5", ax.Find("0010450"));
            r = proc.Process(lines, ctx);
            Assert.False(L(r, "5").HasErrors);
            Assert.Equal("0010450", L(r, "5").Code);
        }

        [Fact]
        public void RF19_chapa_grossa_exige_selecao()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.True(HasRule(L(r, "1.2"), "RF19", Severity.Red));
            new StructureEditor(lines, ctx).ResolveThickPlate("1.2", "0061230");
            r = proc.Process(lines, ctx);
            Assert.False(L(r, "1.2").HasErrors);
        }

        [Fact]
        public void RF05_terceirizacao_e_amarela_e_nao_bloqueia()
        {
            var (proc, lines, ctx, _, _) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.Equal(Severity.Yellow, L(r, "3").RowColor); // TAMPA USINAGEM
            Assert.Equal(Severity.Yellow, L(r, "2.3").RowColor); // barra
            Assert.Equal(Severity.Info, L(r, "7").RowColor);
        }

        [Fact]
        public void RF14_etc_transforma_em_IC()
        {
            var (proc, lines, ctx, _, _) = Setup();
            lines.Single(l => l.Id == "6").Etc = "ETC-0451";
            lines.Single(l => l.Id == "3").Etc = "ETC-0451";
            var r = proc.Process(lines, ctx);
            Assert.Equal(EmbMark.IC, L(r, "6").EffectiveEmb);
            Assert.False(L(r, "3").NeedsCode03); // PI com ETC passa a IC (UN) → não cria 03
        }

        [Fact]
        public void RN01_IC_em_mm_gera_codigo_03()
        {
            var (proc, _, ctx, _, _) = Setup();
            var lines = new List<StructureLine>
            {
                new StructureLine { Id = "r", Emb = EmbMark.G, Drawing = "9", Position = "000", OriginalDescription = "X", Quantity = 1 },
                new StructureLine { Id = "a", ParentId = "r", Emb = EmbMark.IC, Drawing = "9", Position = "001", OriginalDescription = "VEDAÇÃO", Unit = "mm", Length = 500, Quantity = 1 },
                new StructureLine { Id = "b", ParentId = "r", Emb = EmbMark.IC, AxCode = "0010210", Drawing = "9", Position = "002", OriginalDescription = "PARAFUSO", Unit = "UN", Quantity = 4 }
            };
            ctx.BomSituation = BomSituation.NewItem;
            var r = proc.Process(lines, ctx);
            Assert.True(L(r, "a").NeedsCode03);
            Assert.False(L(r, "b").NeedsCode03);
            Assert.Equal("0010210", L(r, "b").Code);
        }

        [Fact]
        public void RN14_fora_de_escopo_leva_os_filhos()
        {
            var (proc, lines, ctx, _, _) = Setup();
            new StructureEditor(lines, ctx).SetScope("1", false);
            var r = proc.Process(lines, ctx);
            Assert.True(L(r, "1.2").OutOfScope);
            Assert.DoesNotContain(r.Export.Blockers, b => b.Contains("1.2"));
        }

        [Fact]
        public void RN21_versao_existente_e_somente_leitura()
        {
            var (proc, lines, ctx, ax, _) = Setup(BomSituation.ExistingBomVersion);
            var r = proc.Process(lines, ctx);
            Assert.False(r.Export.Allowed);
            Assert.Throws<InvalidOperationException>(() => new StructureEditor(lines, ctx).AddLabor("r", ax.Find("MO-0010"), 2));
        }

        [Fact]
        public void RN21_item_novo_com_BOM_existente_no_AX_bloqueia()
        {
            var (proc, lines, ctx, _, _) = Setup(BomSituation.NewItem);
            var r = proc.Process(lines, ctx);
            Assert.True(HasRule(L(r, "r"), "RN21", Severity.Red));
        }

        [Fact]
        public void RN21_copia_em_cascata()
        {
            var (_, lines, _, _, _) = Setup();
            var none = BomCopyPlanner.Plan(lines, false, _ => true);
            Assert.Single(none);

            var plan = BomCopyPlanner.Plan(lines, true, item => item.Id != "1"); // não copia a BOM do FUNIL
            Assert.Contains(plan, l => l.Id == "1");
            Assert.DoesNotContain(plan, l => l.ParentId == "1");
            Assert.Contains(plan, l => l.Id == "2.1");
        }

        [Fact]
        public void RF03_RF04_inclusao_de_nivel_e_mao_de_obra()
        {
            var (proc, lines, ctx, ax, _) = Setup();
            var ed = new StructureEditor(lines, ctx);
            ed.AddLevel("r", "GALVANIZAÇÃO A FOGO", "008");
            var mo = ed.AddLabor("r", ax.Find("MO-0010"), 4);
            var r = proc.Process(lines, ctx);
            Assert.Equal("S01", L(r, mo.Id).Warehouse);
            Assert.Equal(300, L(r, mo.Id).Operation); // E01 → S01
            Assert.Contains(r.Lines, l => l.OriginalDescription == "GALVANIZAÇÃO A FOGO" && l.NeedsCode03);
        }

        [Fact]
        public void RF01_parametrizacao_atualizar_e_escopo()
        {
            var p = DefaultParameters.Create();
            var fromAx = p.Warehouses.Select(w => new AxRecord { Code = w.Code, Description = w.Description }).ToList();
            fromAx.Add(new AxRecord { Code = "CD5", Description = "NOVO" });
            Assert.Equal(1, IacParameters.Refresh(p.Warehouses, fromAx));
            Assert.False(p.Warehouses.Single(w => w.Code == "CD5").Enabled);
            Assert.True(p.Warehouses.Single(w => w.Code == "A01").Enabled); // mantém habilitação
            Assert.False(p.CanEnableModel("01-MP-TINTAS"));
            Assert.True(p.CanEnableModel("03-PROD PROCESSO-MPL"));

            var json = p.ToJson();
            Assert.Equal(p.WarehouseMatrix.Count, IacParameters.FromJson(json).WarehouseMatrix.Count);
        }

        [Fact]
        public void Fluxo_completo_corrige_pendencias_e_gera_planilhas_DMF()
        {
            var (proc, lines, ctx, ax, p) = Setup();
            var r = proc.Process(lines, ctx);
            Assert.False(r.Export.Allowed);
            Assert.Throws<InvalidOperationException>(() => new DmfExporter(p).Export(r, ctx, Path.GetTempPath(), true));

            var ed = new StructureEditor(lines, ctx);
            ed.ReplaceBlocked("5", ax.Find("0010450"));
            ed.ResolveThickPlate("1.2", "0061230");
            lines.Single(l => l.Id == "3.1").Length = 600;
            lines.Single(l => l.Id == "1.3").CreateCode03 = true; // resolve recircularidade criando código próprio
            r = proc.Process(lines, ctx);

            Assert.True(r.Export.Allowed, string.Join("\n", r.Export.Blockers));
            Assert.NotEmpty(r.Export.PendingWarnings);
            Assert.Throws<InvalidOperationException>(() => new DmfExporter(p).Export(r, ctx, Path.GetTempPath(), false));

            var dir = Path.Combine(Path.GetTempPath(), "iac-test-" + Guid.NewGuid().ToString("N"));
            var files = new DmfExporter(p).Export(r, ctx, dir, true);
            Assert.True(File.Exists(files.ItemsFile));
            Assert.Equal(lines.Count - 1, files.BomLines);

            using (var wb = new XLWorkbook(files.BomFile))
            {
                var ws = wb.Worksheet(1);
                Assert.Equal("BOMItemId", ws.Cell(1, 1).GetString());
                var row = ws.RowsUsed().Skip(1).First(x => x.Cell(3).GetString() == "0047502");
                Assert.Equal(1200m, row.Cell(11).GetValue<decimal>()); // BOMQty = comprimento × qtd
                Assert.Equal(10m, row.Cell(14).GetValue<decimal>());   // ScrapVar
            }
            using (var wb = new XLWorkbook(files.ItemsFile))
            {
                var codes = wb.Worksheet(1).RowsUsed().Skip(1).Select(x => x.Cell(1).GetString()).ToList();
                Assert.DoesNotContain("T0211553", codes); // reutilizado não é cadastrado de novo
                Assert.DoesNotContain("T0211556", codes); // pai existente (nova versão)
                Assert.Contains(lines.Single(l => l.Id == "2").Code, codes);
            }
            Directory.Delete(dir, true);
        }
    }
}
