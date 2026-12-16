using System.Collections.Generic;
using System.Linq;
using Iac.Core.Model;
using Iac.Core.Reading;
using Xunit;

namespace Iac.Core.Tests
{
    public class PartsListConverterTests
    {
        static RawPartsRow Row(string sheet, string item, string qtd, string desc, string emb = "", string cod = "", string larg = "", string comp = "", string un = "") =>
            new RawPartsRow
            {
                Sheet = sheet,
                Cells = new Dictionary<string, string>
                {
                    ["ITEM"] = item, ["QTD"] = qtd, ["DENOMINAÇÃO"] = desc, ["EMB"] = emb, ["CÓDIGO"] = cod,
                    ["LARGURA"] = larg, ["COMPRIMENTO"] = comp, ["UN"] = un
                }
            };

        [Fact]
        public void Consolida_folhas_e_monta_hierarquia_pelo_numero_do_item()
        {
            var rows = new[]
            {
                Row("Folha:1", "1", "1", "FUNIL", "G"),
                Row("Folha:1", "4", "16 PÇ", "PARAFUSO", "(IC)", "0010210"),
                Row("Folha:2", "1.1", "1", "CHAPA #6,35MM", "", "0055020", "1200", "800"),
                Row("Folha:2", "1", "1", "FUNIL", "G") // repetido na folha 2 (RN18)
            };
            var lines = PartsListConverter.Convert("72054701", "VAZADOR", rows, new ColumnMapping());
            Assert.Equal(4, lines.Count);
            var chapa = lines.Single(l => l.Id == "1.1");
            Assert.Equal("1", chapa.ParentId);
            Assert.Equal(2, chapa.Level);
            Assert.Equal("m²", chapa.Unit);
            Assert.Equal("Folha:2", chapa.SourceSheet);
            Assert.Equal("001", lines.Single(l => l.Id == "1").Position);
            Assert.Equal(EmbMark.IC, lines.Single(l => l.Id == "4").Emb);
            Assert.Equal(16m, lines.Single(l => l.Id == "4").Quantity);
        }

        [Fact]
        public void Detalhamento_unico_usa_desenho_proprio()
        {
            var r = Row("Folha:1", "2", "1", "CANTONEIRA-ESQUADRO", "PI");
            r.DetailedInThisDrawing = false;
            r.OwnDrawingNumber = "72094437";
            var lines = PartsListConverter.Convert("72094435", "SUPORTE", new[] { r }, new ColumnMapping());
            var l = lines.Single(x => x.Id == "2");
            Assert.Equal("72094437", l.Drawing);
            Assert.False(l.DetailedInAssembly);
        }

        [Fact]
        public void Hash_le_desenho_filho_e_pendura_os_itens()
        {
            var rows = new[] { Row("Folha:1", "3", "1", "TAMPA", "#") };
            var child = PartsListConverter.Convert("72054799", "TAMPA", new[] { Row("Folha:1", "1", "1", "CHAPA #3MM", "PI", "0055001", "100", "100") }, new ColumnMapping());
            var lines = PartsListConverter.Convert("72054701", "VAZADOR", rows, new ColumnMapping(), _ => child);
            var c = lines.Single(l => l.Id == "3/1");
            Assert.Equal("3", c.ParentId);
            Assert.Equal("72054799", c.Drawing);
            Assert.Equal(2, c.Level);
        }

        [Fact]
        public void Item_sem_pai_vira_aviso_de_quebra_de_hierarquia()
        {
            var warnings = new List<string>();
            var lines = PartsListConverter.Convert("1", "X", new[] { Row("F1", "5.1", "1", "CHAPA") }, new ColumnMapping(), null, warnings);
            Assert.Equal("r", lines.Single(l => l.Id == "5.1").ParentId);
            Assert.Single(warnings);
        }
    }
}
