using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Iac.Core.Ax;
using Iac.Core.Parameters;

namespace Iac.Inventor
{
    /// <summary>
    /// Telas de parametrização do RF01. Código e descrição vêm do AX e não são editáveis;
    /// o IAC só altera "Habilitado". O botão Atualizar lê a exportação do AX e traz
    /// registros novos como não habilitados.
    /// </summary>
    public class ParametersForm : Form
    {
        readonly IacSettings _s;
        readonly IacParameters _p;
        readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };

        public ParametersForm(IacSettings settings)
        {
            _s = settings;
            _p = settings.LoadParameters();
            Text = "IAC – Parametrização (RF01)";
            Width = 980;
            Height = 640;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            AddRecordsTab("Depósitos", _p.Warehouses, () => _s.AxWarehousesCsv, null);
            AddRecordsTab("Modelos de item", _p.ItemModels, () => _s.AxItemModelsCsv, _p.CanEnableModel);
            AddRecordsTab("Grupos de itens", _p.ItemGroups, () => _s.AxItemGroupsCsv, _p.CanEnableGroup);
            AddRecordsTab("Tipos de linha", _p.LineTypes, null, null);
            AddRecordsTab("Operações (sucata)", _p.ScrapOperations, null, null, allowAdd: true);
            AddListTab("Sucata por categoria", new BindingList<ScrapCategory>(_p.ScrapByCategory), l => _p.ScrapByCategory = l.ToList());
            AddListTab("Matriz depósito × operação", new BindingList<WarehouseMatrixEntry>(_p.WarehouseMatrix), l => _p.WarehouseMatrix = l.ToList());
            AddListTab("Operação da MP por tipo", new BindingList<RawMaterialOperation>(_p.RawMaterialOperations), l => _p.RawMaterialOperations = l.ToList());
            AddLimitsTab();

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var save = new Button { Text = "Salvar", Width = 100 };
            save.Click += (s, e) => Save();
            var cancel = new Button { Text = "Fechar", Width = 100, DialogResult = DialogResult.Cancel };
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(save);
            bottom.Controls.Add(new Label { Text = "Arquivo: " + _s.ParametersPath, AutoSize = true, Margin = new Padding(6, 8, 20, 0), ForeColor = Color.DimGray });
            Controls.Add(_tabs);
            Controls.Add(bottom);
        }

        readonly List<Action> _commit = new List<Action>();

        void AddRecordsTab(string title, List<AxRecord> records, Func<string> axCsv, Func<string, bool> canEnable, bool allowAdd = false)
        {
            var page = new TabPage(title);
            var binding = new BindingList<AxRecord>(records) { AllowNew = allowAdd };
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = allowAdd, RowHeadersVisible = false,
                DataSource = binding, BackgroundColor = Color.White
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", DataPropertyName = "Code", Width = 260, ReadOnly = !allowAdd });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Descrição", DataPropertyName = "Description", Width = 420, ReadOnly = !allowAdd });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Habilitado", DataPropertyName = "Enabled", Width = 90 });
            grid.CellBeginEdit += (s, e) =>
            {
                // Regra de escopo: só modelos "03-PROD PROCESSO" e grupo 03 podem ser habilitados
                if (canEnable != null && e.ColumnIndex == 2 && !canEnable(binding[e.RowIndex].Code))
                {
                    e.Cancel = true;
                    MessageBox.Show(this, "O IAC cria somente itens do grupo 03 – PRODUTO EM PROCESSO. Este registro não pode ser habilitado.", "IAC");
                }
            };
            page.Controls.Add(grid);

            if (axCsv != null)
            {
                var btn = new Button { Text = "⟳ Atualizar do AX", Dock = DockStyle.Top, Height = 30 };
                btn.Click += (s, e) =>
                {
                    var path = axCsv();
                    if (!File.Exists(path))
                    {
                        MessageBox.Show(this, $"Exportação do AX não encontrada:\n{path}\n\nCabeçalho esperado: Codigo;Descricao", "IAC");
                        return;
                    }
                    var fromAx = Csv.Read(path).Select(r => new AxRecord { Code = r.Get("Codigo"), Description = r.Get("Descricao") }).Where(r => r.Code != null);
                    var n = IacParameters.Refresh(records, fromAx);
                    binding.ResetBindings();
                    MessageBox.Show(this, n > 0 ? $"{n} registro(s) novo(s) trazido(s) do AX como não habilitado(s)." : "Lista sincronizada com o AX – nenhum registro novo.", "IAC");
                };
                page.Controls.Add(btn);
            }
            else if (!allowAdd)
            {
                page.Controls.Add(new Label { Text = "Lista fixa do AX – sem Atualizar.", Dock = DockStyle.Top, Height = 22, ForeColor = Color.DimGray });
            }
            _tabs.TabPages.Add(page);
        }

        void AddListTab<T>(string title, BindingList<T> list, Action<BindingList<T>> commit)
        {
            var page = new TabPage(title);
            var grid = new DataGridView { Dock = DockStyle.Fill, DataSource = list, AllowUserToAddRows = true, AllowUserToDeleteRows = true, BackgroundColor = Color.White };
            grid.DataError += (s, e) => { e.ThrowException = false; MessageBox.Show(this, "Valor inválido: " + e.Exception?.Message, "IAC"); };
            page.Controls.Add(grid);
            _commit.Add(() => commit(list));
            _tabs.TabPages.Add(page);
        }

        void AddLimitsTab()
        {
            var page = new TabPage("Limites e leitura da descrição");
            var grid = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = new Limits(_p), HelpVisible = true, ToolbarVisible = false };
            page.Controls.Add(grid);
            _tabs.TabPages.Add(page);
        }

        void Save()
        {
            foreach (var c in _commit) c();
            _p.Save(_s.ParametersPath);
            MessageBox.Show(this, "Parametrização salva.", "IAC");
        }

        /// <summary>Exibição amigável no PropertyGrid.</summary>
        class Limits
        {
            readonly IacParameters _p;
            public Limits(IacParameters p) { _p = p; }

            [DisplayName("Diâmetro limite para redondos (pol)"), Description("Redondos com diâmetro igual ou superior não recebem sucata (RN06).")]
            public decimal Diameter { get => _p.RoundDiameterLimitInches; set => _p.RoundDiameterLimitInches = value; }

            [DisplayName("Espessura limite de chapa (mm)"), Description("Acima disso o usuário precisa selecionar/criar o item (RF19).")]
            public decimal Plate { get => _p.ThickPlateLimitMm; set => _p.ThickPlateLimitMm = value; }

            [DisplayName("Padrão do diâmetro (regex)"), Description("Grupo 'v' = valor em polegadas. Definir com TI.")]
            public string DiameterPattern { get => _p.DiameterPattern; set => _p.DiameterPattern = value; }

            [DisplayName("Padrão da espessura (regex)"), Description("Grupo 'v' = valor em mm. Definir com TI.")]
            public string ThicknessPattern { get => _p.ThicknessPattern; set => _p.ThicknessPattern = value; }

            [DisplayName("Depósito de matéria-prima")]
            public string RawWarehouse { get => _p.RawMaterialWarehouse; set => _p.RawMaterialWarehouse = value; }

            [DisplayName("Depósito de itens comerciais")]
            public string CommercialWarehouse { get => _p.CommercialWarehouse; set => _p.CommercialWarehouse = value; }

            [DisplayName("Depósito de mão de obra")]
            public string LaborWarehouse { get => _p.LaborWarehouse; set => _p.LaborWarehouse = value; }

            [DisplayName("Prefixo dos códigos gerados")]
            public string CodePrefix { get => _p.CodePrefix; set => _p.CodePrefix = value; }

            [DisplayName("Termos de usinagem (RF05)"), Description("Separados por vírgula.")]
            public string Keywords
            {
                get => string.Join(", ", _p.OutsourcingKeywords);
                set => _p.OutsourcingKeywords = (value ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            }
        }
    }
}
