using System.Collections.Generic;
using System.Linq;
using Iac.Core.Model;

namespace Iac.Core.Parameters
{
    /// <summary>Parametrização inicial com os exemplos da especificação (situação atual, ilustrativa).</summary>
    public static class DefaultParameters
    {
        public static IacParameters Create()
        {
            var p = new IacParameters
            {
                Warehouses = R(
                    ("A01", "ALMOXARIFADO CENTRAL", true), ("A02", "MATERIAL DE CONSUMO", false),
                    ("A03", "ITENS MEGA-ESTOQUE ESTRATÉGICO", false), ("A05", "PATRIMONIO/IMOBLIZADOS", false),
                    ("A07", "BRINDES/BONIFICAÇÃO/DOAÇÃO/TESTE DESTRUTIVO", false), ("A99", "ITENS NÃO CONFORMES IMPROPRIOS PARA USO", false),
                    ("CA1", "PEÇAS CALDEIRARIA", true), ("CA2", "KANBAN FIXADORES MPL'S", true),
                    ("CD1", "PECAS CALDEIRARIA", true), ("CD2", "ENTRADA DA PINTURA", true),
                    ("CD3", "ITENS LIBERADOS P/ ESTOQUE UN_SC", true), ("CD4", "ITENS SEMIACABADOS UN_PSP", true),
                    ("E01", "EXPEDICAO-PRODUCAO", true), ("E02", "EXPEDICAO-ITENS DE CONSUMO", true),
                    ("E03", "ITENS SECADORES", true), ("EXPO", "DISPOSICAO", false),
                    ("MT1", "MONTAGEM", true), ("P04", "MATÉRIA-PRIMA PRODUÇÃO", true), ("S01", "MÃO DE OBRA", true),
                    ("TR1", "TRIANGULAÇAO E INDUSTRIALIZAÇÃO", true), ("TR1_MG", "TRIANGULAÇAO E INDUSTRIALIZAÇÃO", true)),
                ItemModels = new[]
                {
                    "00-REVENDA-NOVOS DPS", "00-REVENDA-USADOS", "01-MP-CAIXA ROLAMENTO", "01-MP-CHAPA ACO CONF MEDIDAS",
                    "01-MP-CHAPAS-PERFIS INTEIROS", "01-MP-COMP ELETRICOS S/ LOTE", "01-MP-COMP ESPEC CONF DES MPL",
                    "01-MP-COMP MEC EM UN S/ LOTE", "01-MP-ESTRUTURAS METALICAS", "01-MP-FIXADORES ESTRUTURAIS C/ LOTE",
                    "01-MP-GRADES METALICAS", "01-MP-LENCOL BORR CONF MEDIDAS", "01-MP-MOTORES ELETRICOS",
                    "01-MP-PAINEIS ELETR ATE 1KV", "01-MP-TINTAS", "02-EMBALAGEM",
                    "03-PROD PROCESSO-ALUMINIO", "03-PROD PROCESSO-BORRACHA", "03-PROD PROCESSO-COMP ACO",
                    "03-PROD PROCESSO-FUNDIDO ACO", "03-PROD PROCESSO-MPL", "03-PROD PROCESSO-PLASTICOS", "03-PROD PROCESSO-SECADORES"
                }.Select(c => new AxRecord { Code = c, Enabled = c.StartsWith("03-") }).ToList(),
                ItemGroups = R(
                    ("00", "MERCADORIA P REVENDA", false), ("01", "MATÉRIA PRIMA", false), ("02", "EMBALAGEM", false),
                    ("03", "PRODUTO EM PROCESSO", true), ("04", "PRODUTO ACABADO", false), ("05", "SUBPRODUTO", false),
                    ("06", "PRODUTO INTERMEDIÁRIO", false), ("07", "MATERIAL DE USO E CONSUMO", false),
                    ("08", "ATIVO IMOBILIZADO", false), ("09", "SERVIÇOS", false), ("10", "OUT INSUMOS - INTANGÍVEL", false)),
                LineTypes = R(("Fornecimento vinculado", "", true), ("Item", "", true), ("Fornecedor", "", false), ("Fantasma", "", true)),
                ScrapOperations = R(("12", "CORTE DE PERFIS / BARRAS", true)),
                ScrapByCategory = new List<ScrapCategory>(),
                RoundDiameterLimitInches = 3m,
                ThickPlateLimitMm = 25m,
                RawMaterialOperations = new List<RawMaterialOperation>
                {
                    new RawMaterialOperation { MaterialType = MaterialType.Plate, Operation = 10, NeverScrap = true },
                    new RawMaterialOperation { MaterialType = MaterialType.Bar, Operation = 12 },
                    new RawMaterialOperation { MaterialType = MaterialType.Profile, Operation = 12 },
                    new RawMaterialOperation { MaterialType = MaterialType.Tube, Operation = 12 },
                    new RawMaterialOperation { MaterialType = MaterialType.Plastic, Operation = 14 },
                    new RawMaterialOperation { MaterialType = MaterialType.CustomMade, Operation = 15 }
                }
            };

            foreach (var c in new[] { "ACO CARB CORTADAS SOB MEDIDA", "ACO CARB ESTRUTURAIS", "ACO CARB GALVANIZADAS", "ACO CARB LAMINADAS A FRIO",
                "ACO CARB QUALIDADE COMERCIAL", "ACO CARB RESISTENTES A CORROSAO", "ACO CARB RESISTENTES AO DESGASTE", "ACO INOXIDAVEL",
                "ACO PARA ESTAMPAGEM", "EXPANDIDAS", "HELICOIDAIS", "MECANICOS", "OUTRAS", "OUTROS PERFIS", "PISO", "PLACAS ANTIDESGASTE",
                "REDONDAS FORJADAS", "TRILHOS E ACESSORIOS" })
                p.ScrapByCategory.Add(new ScrapCategory { Category = c });
            foreach (var c in new[] { "BARRAS ROSCADAS", "CANTONEIRAS", "CHATAS", "CONDUCAO", "ESTRUTURAIS", "I", "INDUSTRIAIS", "PRECISAO",
                "QUADRADAS", "REDONDAS LAMINADAS", "REDONDAS TREFILADAS ACO CARB", "REDONDAS TREFILADAS INOX", "U", "W - H - HP" })
                p.ScrapByCategory.Add(new ScrapCategory { Category = c, Percent = 10m });

            p.WarehouseMatrix = new List<WarehouseMatrixEntry>
            {
                M("CD1", "A01", 920, false, "Item"), M("CD1", "CD1", 930, true, "Fantasma"), MP("CD1"),
                M("MT1", "A01", 940, false, "Item"), M("MT1", "CD1", 950, true, "Fantasma"), M("MT1", "MT1", 950, true, "Fantasma"),
                MP("MT1"), M("MT1", "S01", 300, false, "Item"),
                M("E01", "A01", 960, false, "Item"), M("E01", "CD1", 290, true, "Fantasma"), M("E01", "MT1", 290, true, "Fantasma"),
                MP("E01"), M("E01", "E01", 290, true, "Fantasma"), M("E01", "CD3", 500, true, "Item"), M("E01", "S01", 300, false, "Item"),
                M("CD3", "A01", 960, false, "Item"), M("CD3", "CD1", 290, true, "Fantasma"), M("CD3", "MT1", 290, true, "Fantasma"), MP("CD3")
            };
            return p;
        }

        static List<AxRecord> R(params (string c, string d, bool h)[] rows) =>
            rows.Select(r => new AxRecord { Code = r.c, Description = r.d, Enabled = r.h }).ToList();

        static WarehouseMatrixEntry M(string pai, string filho, int op, bool concluir, string tl) =>
            new WarehouseMatrixEntry { ParentWarehouse = pai, ChildWarehouse = filho, Operation = op, Finish = concluir, DefaultLineType = tl };

        static WarehouseMatrixEntry MP(string pai) =>
            new WarehouseMatrixEntry { ParentWarehouse = pai, ChildWarehouse = "P04", UseRawMaterialOperation = true, Finish = true, DefaultLineType = "Item" };
    }
}
