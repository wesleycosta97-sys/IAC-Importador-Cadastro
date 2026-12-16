using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Iac.Core.Ax;
using Iac.Core.Export;
using Iac.Core.Model;
using Iac.Core.Parameters;
using Iac.Core.Rules;

namespace Iac.Inventor
{
    /// <summary>Tela principal do IAC: seleção (RF01), grade da estrutura com cores (RN10/RN11) e exportação DMF.</summary>
    public class MainForm : Form
    {
        static readonly Color Red = Color.FromArgb(253, 228, 228);
        static readonly Color Yellow = Color.FromArgb(255, 246, 204);
        static readonly Color Grey = Color.FromArgb(238, 240, 243);
        static readonly Color Blue = Color.FromArgb(227, 239, 255);

        readonly IacSettings _settings;
        readonly DrawingReadResult _read;
        IacParameters _p;
        IAxCatalog _ax;
        ImportProcessor _proc;
        readonly ImportContext _ctx = new ImportContext();
        List<StructureLine> _lines;
        ImportResult _res;
        bool _loading;

        ComboBox _cbDep, _cbModel, _cbGroup, _cbBom;
        TextBox _txtRootCode;
        CheckBox _chkTri;
        DataGridView _grid;
        ListBox _lstIssues;
        Label _lblCounters, _lblBanner;
        Button _btnValidate, _btnLink, _btnBlocked, _btnPlate, _btnCodeMode, _btnCreate03, _btnLevel, _btnLabor, _btnRemove, _btnExport;

        public MainForm(IacSettings settings, DrawingReadResult read)
        {
            _settings = settings;
            _read = read;
            Text = $"IAC – Importador de Cadastro · {read.DrawingNumber} – {read.Description} ({read.SheetCount} folha(s))";
            Width = 1500;
            Height = 850;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            LoadData();
            _lines = read.Lines.Select(l => l.Clone()).ToList();
            _ctx.ListDrawing = read.DrawingNumber;
            BuildUi();
            Reprocess();

            if (read.Warnings.Count > 0)
                MessageBox.Show(this, "Avisos da leitura do desenho:\n\n" + string.Join("\n", read.Warnings), "IAC",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void LoadData()
        {
            _p = _settings.LoadParameters();
            if (File.Exists(_settings.AxItemsCsv))
                _ax = CsvAxCatalog.Load(_settings.AxItemsCsv, _settings.AxEtcCsv);
            else
            {
                _ax = new CsvAxCatalog(Enumerable.Empty<AxItem>());
                MessageBox.Show($"Arquivo de itens do AX não encontrado:\n{_settings.AxItemsCsv}\n\nSem ele o IAC não verifica códigos existentes, bloqueados nem ativos.",
                    "IAC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            _proc = new ImportProcessor(_p, _ax);
        }

        // ------------------------------------------------------------------ UI
        void BuildUi()
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(8), WrapContents = false, AutoScroll = true };
            _cbDep = Combo(_p.Warehouses.Where(w => w.Enabled).Select(w => w.Code + " – " + w.Description), 230);
            _cbModel = Combo(_p.ItemModels.Where(m => m.Enabled && _p.CanEnableModel(m.Code)).Select(m => m.Code), 230);
            _cbGroup = Combo(_p.ItemGroups.Where(g => g.Enabled && _p.CanEnableGroup(g.Code)).Select(g => g.Code + " – " + g.Description), 180);
            _cbBom = Combo(new[] { "Item novo", "Nova versão de BOM", "Versão de BOM existente" }, 170);
            _txtRootCode = new TextBox { Width = 90 };
            _chkTri = new CheckBox { Text = "Triangulação (RF16)", AutoSize = true, Margin = new Padding(8, 22, 0, 0) };
            top.Controls.AddRange(new Control[]
            {
                Labeled("Depósito do item pai", _cbDep), Labeled("Modelo de item", _cbModel), Labeled("Grupo de itens", _cbGroup),
                Labeled("Situação da BOM (RN21)", _cbBom), Labeled("Código do pai no AX", _txtRootCode), _chkTri
            });
            var dep = _p.Warehouses.FirstOrDefault(w => w.Enabled && w.Code == "E01") ?? _p.Warehouses.FirstOrDefault(w => w.Enabled);
            if (dep != null) _cbDep.SelectedItem = dep.Code + " – " + dep.Description;
            if (_cbModel.Items.Count > 0) _cbModel.SelectedIndex = 0;
            if (_cbGroup.Items.Count > 0) _cbGroup.SelectedIndex = 0;
            _cbBom.SelectedIndex = 0;
            _cbDep.SelectedIndexChanged += (s, e) => Reprocess();
            _cbModel.SelectedIndexChanged += (s, e) => Reprocess();
            _cbGroup.SelectedIndexChanged += (s, e) => Reprocess();
            _chkTri.CheckedChanged += (s, e) => Reprocess();
            _txtRootCode.Leave += (s, e) => Reprocess();
            _cbBom.SelectionChangeCommitted += (s, e) => OnBomSituationChanged();

            _lblBanner = new Label { Dock = DockStyle.Top, Height = 0, BackColor = Color.FromArgb(255, 241, 224), Padding = new Padding(8, 6, 8, 6) };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                EditMode = DataGridViewEditMode.EditOnEnter, BackgroundColor = Color.White
            };
            AddCol("Item", 70, true); AddCol("EMB", 40, true); AddCol("Código", 85, true); AddCol("Descrição (RF02)", 260, true);
            AddCol("Desenho", 80, false); AddCol("Pos.", 50, false); AddCol("Cód. AX/MP", 80, false);
            AddCombo("Depósito", 70, _p.Warehouses.Where(w => w.Enabled).Select(w => w.Code));
            AddCol("Op.", 45, true); AddCol("Concluir", 60, true);
            AddCombo("Tipo de linha", 120, _p.LineTypes.Where(t => t.Enabled).Select(t => t.Code));
            AddCol("Un.", 40, true); AddCol("Larg.", 60, false); AddCol("Comp.", 60, false); AddCol("Qtd", 55, false);
            AddCol("Qtd AX", 70, true); AddCol("Sucata %", 60, true);
            AddCombo("ETC (RF14)", 160, new[] { "" }.Concat(_ax.Etcs));
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Escopo", Width = 55, Name = "Escopo" });
            AddCol("Status", 80, true);
            _grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_grid.IsCurrentCellDirty && (_grid.CurrentCell is DataGridViewCheckBoxCell || _grid.CurrentCell is DataGridViewComboBoxCell))
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellValueChanged += OnCellChanged;
            _grid.SelectionChanged += (s, e) => ShowSelected();
            _grid.DataError += (s, e) => e.ThrowException = false;

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 170 };
            _lstIssues = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 620, Padding = new Padding(6) };
            _btnValidate = Btn("Validar alertas (RN11)", (s, e) => WithLine(l => l.WarningsValidated = true));
            _btnLink = Btn("Vincular código do AX (RF20)", (s, e) => LinkCode(false));
            _btnBlocked = Btn("Substituir bloqueado (RF11)", (s, e) => LinkCode(true));
            _btnPlate = Btn("Resolver chapa > 25 mm (RF19)", (s, e) => ResolvePlate());
            _btnCodeMode = Btn("Gerar novo código (RF13)", (s, e) => WithLine(l => l.ForceNewCode = !l.ForceNewCode));
            _btnCreate03 = Btn("Criar código 03 para ( - )", (s, e) => WithLine(l => l.CreateCode03 = !l.CreateCode03));
            _btnLevel = Btn("+ Nível (RF03)", (s, e) => AddLevel());
            _btnLabor = Btn("+ Mão de obra (RF04)", (s, e) => AddLabor());
            _btnRemove = Btn("Remover linha incluída", (s, e) => WithLine(l => Editor().Remove(l.Id), requireAdded: true));
            var btnParams = Btn("Parametrização…", (s, e) => { using (var f = new ParametersForm(_settings)) f.ShowDialog(this); LoadData(); Reprocess(); });
            _btnExport = Btn("Exportar planilhas DMF ▸", (s, e) => Export());
            _btnExport.Font = new Font(Font, FontStyle.Bold);
            _btnExport.BackColor = Color.FromArgb(31, 95, 168);
            _btnExport.ForeColor = Color.White;
            _lblCounters = new Label { AutoSize = true, Margin = new Padding(6, 10, 6, 0) };
            actions.Controls.AddRange(new Control[] { _btnValidate, _btnLink, _btnBlocked, _btnPlate, _btnCodeMode, _btnCreate03,
                _btnLevel, _btnLabor, _btnRemove, btnParams, _btnExport, _lblCounters });
            bottom.Controls.Add(_lstIssues);
            bottom.Controls.Add(actions);

            Controls.Add(_grid);
            Controls.Add(_lblBanner);
            Controls.Add(top);
            Controls.Add(bottom);
        }

        ComboBox Combo(IEnumerable<string> items, int width)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };
            c.Items.AddRange(items.Cast<object>().ToArray());
            return c;
        }

        static Control Labeled(string text, Control c)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, 0, 10, 0) };
            p.Controls.Add(new Label { Text = text, AutoSize = true, ForeColor = Color.DimGray });
            p.Controls.Add(c);
            return p;
        }

        Button Btn(string text, EventHandler click)
        {
            var b = new Button { Text = text, AutoSize = true, Margin = new Padding(3) };
            b.Click += click;
            return b;
        }

        void AddCol(string name, int width, bool ro) =>
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, Name = name, Width = width, ReadOnly = ro, SortMode = DataGridViewColumnSortMode.NotSortable });

        void AddCombo(string name, int width, IEnumerable<string> items)
        {
            var c = new DataGridViewComboBoxColumn { HeaderText = name, Name = name, Width = width, FlatStyle = FlatStyle.Flat };
            c.Items.AddRange(items.Distinct().Cast<object>().ToArray());
            _grid.Columns.Add(c);
        }

        // ------------------------------------------------------------------ Processamento
        static string CodeOf(ComboBox c) => (c.SelectedItem as string)?.Split(new[] { " – " }, StringSplitOptions.None)[0];

        void Reprocess()
        {
            _ctx.ParentWarehouse = CodeOf(_cbDep);
            _ctx.ItemModel = _cbModel.SelectedItem as string;
            _ctx.ItemGroup = CodeOf(_cbGroup);
            _ctx.Triangulation = _chkTri.Checked;
            _ctx.BomSituation = (BomSituation)Math.Max(0, _cbBom.SelectedIndex);
            _ctx.ExistingRootCode = string.IsNullOrWhiteSpace(_txtRootCode.Text) ? null : _txtRootCode.Text.Trim();
            _res = _proc.Process(_lines, _ctx);
            Fill();
        }

        void Fill()
        {
            _loading = true;
            var selId = SelectedLine()?.Id;
            _grid.Rows.Clear();
            foreach (var l in _res.Lines)
            {
                var i = _grid.Rows.Add(
                    new string(' ', l.Level * 3) + (l.IsRoot ? "Pai" : l.Id), Emb(l.EffectiveEmb),
                    l.Code + (l.NeedsCode03 ? (l.CodeReused ? " (exist.)" : " (novo)") : ""), l.Description,
                    l.Drawing, l.IsRoot ? "" : l.Position, l.AxCode, l.Warehouse, l.Operation?.ToString(), l.Finish ? "Concluir" : "",
                    l.LineType, l.Unit, l.Width?.ToString("0.##"), l.Length?.ToString("0.##"), l.Quantity.ToString("0.###"),
                    l.AxQuantity.ToString("0.###"), l.ScrapPercent?.ToString("0.#"), l.Etc ?? "", l.InScope,
                    l.OutOfScope ? "Fora" : l.RowColor == Severity.Red ? "Erro" : l.RowColor == Severity.Yellow ? "Alerta" : "OK");
                var row = _grid.Rows[i];
                row.Tag = l;
                row.DefaultCellStyle.BackColor = l.OutOfScope ? Grey : l.RowColor == Severity.Red ? Red : l.RowColor == Severity.Yellow ? Yellow : l.CodeReused ? Blue : Color.White;
                if (l.OutOfScope) row.DefaultCellStyle.ForeColor = Color.Gray;
                if (l.IsRoot) { row.ReadOnly = true; row.DefaultCellStyle.Font = new Font(Font, FontStyle.Bold); }
                // Depósito/tipo de linha que não estão nas listas (ex.: não habilitado) aparecem mesmo assim
                EnsureComboValue(row, "Depósito", l.Warehouse);
                EnsureComboValue(row, "Tipo de linha", l.LineType);
                EnsureComboValue(row, "ETC (RF14)", l.Etc ?? "");
                if (selId == l.Id) row.Selected = true;
            }
            _grid.ReadOnly = !_ctx.IsEditable;
            _lblCounters.Text = $"{_res.InScope.Count()} linhas · {_res.RedCount} vermelho · {_res.YellowCount} amarelo";
            _lblBanner.Text = _ctx.IsEditable ? "" :
                "🔒 Versão de BOM existente no AX: somente leitura. RF03, RF04, RF08, RF11, RF15 e RF20 indisponíveis (RN21). Para alterar, escolha \"Nova versão de BOM\".";
            _lblBanner.Height = _ctx.IsEditable ? 0 : 30;
            foreach (var b in new[] { _btnLink, _btnBlocked, _btnLevel, _btnLabor, _btnRemove, _btnCreate03, _btnCodeMode })
                b.Enabled = _ctx.IsEditable;
            _loading = false;
            ShowSelected();
        }

        static void EnsureComboValue(DataGridViewRow row, string col, string value)
        {
            var cell = (DataGridViewComboBoxCell)row.Cells[col];
            if (value != null && !cell.Items.Contains(value)) cell.Items.Add(value);
            cell.Value = value;
        }

        static string Emb(EmbMark e) => e == EmbMark.Hash ? "#" : e == EmbMark.Dash ? "-" : e == EmbMark.None ? "" : e.ToString();

        StructureLine SelectedLine() => _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0].Tag as StructureLine : null;

        void ShowSelected()
        {
            if (_loading) return;
            var l = SelectedLine();
            _lstIssues.Items.Clear();
            if (l == null) return;
            foreach (var i in l.Issues)
                _lstIssues.Items.Add($"{(i.Severity == Severity.Red ? "✖" : i.Severity == Severity.Yellow ? (l.WarningsValidated ? "✔" : "⚠") : "ℹ")} {i.Message} ({i.Rule})");
            if (l.Issues.Count == 0) _lstIssues.Items.Add("✔ Linha sem pendências");
            _btnValidate.Enabled = l.HasWarnings && !l.WarningsValidated;
            _btnBlocked.Enabled = _ctx.IsEditable && l.Issues.Any(i => i.Rule == "RF11");
            _btnPlate.Enabled = l.Issues.Any(i => i.Rule == "RF19");
            _btnCodeMode.Enabled = _ctx.IsEditable && l.NeedsCode03 && !l.IsRoot && (l.CodeReused || l.ForceNewCode);
            _btnCodeMode.Text = l.ForceNewCode ? "Reutilizar código existente (RF13)" : "Gerar novo código (RF13)";
            _btnCreate03.Enabled = _ctx.IsEditable && l.Emb == EmbMark.Dash;
            _btnCreate03.Text = l.CreateCode03 ? "Não criar código 03 ( - )" : "Criar código 03 para ( - )";
            _btnRemove.Enabled = _ctx.IsEditable && l.AddedManually;
            _btnLink.Enabled = _ctx.IsEditable && !l.IsRoot;
        }

        void OnCellChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_loading || e.RowIndex < 0) return;
            var row = _grid.Rows[e.RowIndex];
            var l = (StructureLine)row.Tag;
            var col = _grid.Columns[e.ColumnIndex].Name;
            var v = row.Cells[e.ColumnIndex].Value?.ToString()?.Trim();
            try
            {
                var ed = Editor();
                switch (col)
                {
                    case "Desenho": ed.Edit(l.Id, drawing: v ?? ""); break;                     // RF08
                    case "Pos.": ed.Edit(l.Id, position: v ?? ""); break;                       // RF08
                    case "Cód. AX/MP": ed.Edit(l.Id, rawMaterialCode: v ?? ""); break;          // RF08
                    case "Depósito": l.WarehouseOverride = v; break;
                    case "Tipo de linha": l.LineTypeOverride = v; break;                        // alterável, não impeditivo
                    case "Larg.": l.Width = Csv.Dec(v); break;
                    case "Comp.": l.Length = Csv.Dec(v); break;
                    case "Qtd": l.Quantity = Csv.Dec(v) ?? 0; break;
                    case "ETC (RF14)": l.Etc = string.IsNullOrEmpty(v) ? null : v; break;
                    case "Escopo": ed.SetScope(l.Id, row.Cells[e.ColumnIndex].Value is bool b && b); break; // RF15
                }
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(this, ex.Message, "IAC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            BeginInvoke((Action)Reprocess);
        }

        StructureEditor Editor() => new StructureEditor(_lines, _ctx);

        void WithLine(Action<StructureLine> action, bool requireAdded = false)
        {
            var l = SelectedLine();
            if (l == null || requireAdded && !l.AddedManually) return;
            try { action(l); }
            catch (InvalidOperationException ex) { MessageBox.Show(this, ex.Message, "IAC"); }
            Reprocess();
        }

        // ------------------------------------------------------------------ Ações
        void LinkCode(bool blocked)
        {
            var l = SelectedLine();
            if (l == null) return;
            var title = blocked ? $"Substituir código bloqueado {l.Code} (RF11)" : $"Vincular código do AX à linha {l.Id} (RF20)";
            var item = AxSearchForm.Pick(this, _ax, title, blocked ? StripCode(l.OriginalDescription) : "");
            if (item == null) return;
            try
            {
                if (blocked) Editor().ReplaceBlocked(l.Id, item);
                else Editor().LinkCode(l.Id, item);
            }
            catch (InvalidOperationException ex) { MessageBox.Show(this, ex.Message, "IAC"); }
            Reprocess();
        }

        static string StripCode(string s) => (s ?? "").Split(' ').FirstOrDefault() ?? "";

        void ResolvePlate()
        {
            var l = SelectedLine();
            if (l == null) return;
            var r = MessageBox.Show(this, $"{l.OriginalDescription}\n\nSim: selecionar item existente compatível no AX.\nNão: informar o código do item novo criado pelo processo padrão de cadastro.",
                "Chapa acima de 25 mm (RF19)", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            string code = null;
            if (r == DialogResult.Yes) code = AxSearchForm.Pick(this, _ax, "Chapas compatíveis no AX (RF19)", "CHAPA")?.Code;
            else code = InputDialog.Ask(this, "Novo item de chapa", "Código do item criado no AX:");
            if (string.IsNullOrWhiteSpace(code)) return;
            Editor().ResolveThickPlate(l.Id, code.Trim());
            Reprocess();
        }

        StructureLine ChooseParent()
        {
            var l = SelectedLine() ?? _lines.First(x => x.IsRoot);
            while (l != null && !l.NeedsCode03) l = _lines.FirstOrDefault(x => x.Id == l.ParentId);
            return l ?? _lines.First(x => x.IsRoot);
        }

        void AddLevel()
        {
            var parent = ChooseParent();
            var desc = InputDialog.Ask(this, "Incluir nível (RF03)", $"Descrição do novo nível dentro de {parent.Code} – {parent.OriginalDescription}\n(processo interno, terceirizado ou subestrutura):");
            if (string.IsNullOrWhiteSpace(desc)) return;
            var pos = InputDialog.Ask(this, "Incluir nível (RF03)", "Posição:", (_lines.Count(x => x.ParentId == parent.Id) + 1).ToString("000"));
            if (string.IsNullOrWhiteSpace(pos)) return;
            try { Editor().AddLevel(parent.Id, desc.Trim().ToUpperInvariant(), pos.Trim()); }
            catch (InvalidOperationException ex) { MessageBox.Show(this, ex.Message, "IAC"); }
            Reprocess();
        }

        void AddLabor()
        {
            var parent = ChooseParent();
            var item = AxSearchForm.Pick(this, _ax, $"Mão de obra – depósito {_p.LaborWarehouse} (RF04) para {parent.Code}", "MÃO DE OBRA");
            if (item == null) return;
            var h = Csv.Dec(InputDialog.Ask(this, "Mão de obra (RF04)", "Quantidade (horas):", "1"));
            if (h == null) return;
            try { Editor().AddLabor(parent.Id, item, h.Value); }
            catch (InvalidOperationException ex) { MessageBox.Show(this, ex.Message, "IAC"); }
            Reprocess();
        }

        /// <summary>RN21 – nova versão: pergunta se copia a BOM anterior e repete para cada item 03.</summary>
        void OnBomSituationChanged()
        {
            if (_cbBom.SelectedIndex == (int)BomSituation.NewBomVersion)
            {
                if (string.IsNullOrWhiteSpace(_txtRootCode.Text))
                    _txtRootCode.Text = _ax.FindByDrawingPosition(_read.DrawingNumber, "000")?.Code
                        ?? InputDialog.Ask(this, "Nova versão de BOM", "Código do item pai existente no AX:");
                var copy = MessageBox.Show(this, $"Deseja copiar a BOM da versão anterior de {_txtRootCode.Text}?", "Nova versão de BOM (RN21)",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
                var previous = _read.Lines.Select(x => x.Clone()).ToList();
                _lines = BomCopyPlanner.Plan(previous, copy, item03 =>
                    MessageBox.Show(this, $"O item {_ax.FindByDrawingPosition(item03.Drawing, item03.Position)?.Code ?? ""} {item03.OriginalDescription} é do grupo 03 – PRODUTO EM PROCESSO.\n\nDeseja copiar a BOM da versão anterior deste item?",
                        "Nova versão de BOM (RN21)", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
            }
            else
            {
                _lines = _read.Lines.Select(x => x.Clone()).ToList();
            }
            Reprocess();
        }

        void Export()
        {
            Reprocess();
            var chk = _res.Export;
            if (!chk.Allowed)
            {
                MessageBox.Show(this, $"Exportação bloqueada – corrija as linhas em vermelho:\n\n{string.Join("\n", chk.Blockers.Take(25))}" +
                    (chk.Blockers.Count > 25 ? $"\n… e mais {chk.Blockers.Count - 25}" : ""), "IAC – Exportação", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return;
            }
            if (chk.PendingWarnings.Count > 0)
            {
                var ok = MessageBox.Show(this, $"Há {chk.PendingWarnings.Count} alerta(s) em amarelo (RN11):\n\n{string.Join("\n", chk.PendingWarnings.Take(20))}\n\nConfirma que os alertas foram validados?",
                    "IAC – Validação de alertas", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (ok != DialogResult.Yes) return;
                foreach (var l in _lines.Where(x => x.HasWarnings)) l.WarningsValidated = true;
                Reprocess();
            }
            try
            {
                var files = new DmfExporter(_p).Export(_res, _ctx, _settings.OutputFolder, true);
                MessageBox.Show(this, $"Planilhas DMF geradas:\n\n{files.NewItems} item(ns) novo(s): {files.ItemsFile}\n{files.BomLines} linha(s) de BOM: {files.BomFile}\n\nImporte no AX pelo DMF (itens primeiro, depois BOM).",
                    "IAC – Exportação concluída", MessageBoxButtons.OK, MessageBoxIcon.Information);
                System.Diagnostics.Process.Start("explorer.exe", _settings.OutputFolder);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "IAC – Exportação", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
