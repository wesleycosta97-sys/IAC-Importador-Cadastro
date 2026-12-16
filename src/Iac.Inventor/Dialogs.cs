using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Iac.Core.Ax;

namespace Iac.Inventor
{
    /// <summary>Pesquisa de itens do AX por código ou descrição (RF11, RF19, RF20, RF04).</summary>
    public class AxSearchForm : Form
    {
        readonly IAxCatalog _ax;
        readonly TextBox _q = new TextBox { Dock = DockStyle.Top };
        readonly ListView _list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
        public AxItem Selected { get; private set; }

        AxSearchForm(IAxCatalog ax, string title, string initial)
        {
            _ax = ax;
            Text = title;
            Width = 760;
            Height = 520;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            _list.Columns.Add("Código", 110);
            _list.Columns.Add("Descrição", 420);
            _list.Columns.Add("Grupo", 60);
            _list.Columns.Add("Situação", 100);
            var ok = new Button { Text = "Selecionar", Dock = DockStyle.Bottom, Height = 32 };
            ok.Click += (s, e) => Accept();
            _list.DoubleClick += (s, e) => Accept();
            _q.TextChanged += (s, e) => Fill();
            Controls.Add(_list);
            Controls.Add(new Label { Text = "Pesquisar por código ou descrição:", Dock = DockStyle.Top, Height = 20 });
            Controls.Add(_q);
            Controls.Add(ok);
            _q.Text = initial ?? "";
            Fill();
        }

        void Fill()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var i in _ax.Search(_q.Text).Take(500))
            {
                var it = new ListViewItem(new[] { i.Code, i.Name, i.ItemGroup, i.Blocked ? "BLOQUEADO" : i.Active ? "Ativo" : "Inativo" }) { Tag = i };
                if (i.Blocked || !i.Active) it.ForeColor = Color.Firebrick;
                _list.Items.Add(it);
            }
            _list.EndUpdate();
        }

        void Accept()
        {
            if (_list.SelectedItems.Count == 0) return;
            var i = (AxItem)_list.SelectedItems[0].Tag;
            if (i.Blocked || !i.Active)
            {
                MessageBox.Show(this, "Item bloqueado ou inativo no AX não pode ser usado.", "IAC");
                return;
            }
            Selected = i;
            DialogResult = DialogResult.OK;
        }

        public static AxItem Pick(IWin32Window owner, IAxCatalog ax, string title, string initial = "")
        {
            using (var f = new AxSearchForm(ax, title, initial))
                return f.ShowDialog(owner) == DialogResult.OK ? f.Selected : null;
        }
    }

    public static class InputDialog
    {
        public static string Ask(IWin32Window owner, string title, string prompt, string value = "")
        {
            using (var f = new Form { Text = title, Width = 480, Height = 190, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false })
            {
                var lbl = new Label { Text = prompt, Left = 12, Top = 10, Width = 440, Height = 60 };
                var txt = new TextBox { Left = 12, Top = 74, Width = 440, Text = value };
                var ok = new Button { Text = "OK", Left = 296, Top = 108, Width = 75, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancelar", Left = 377, Top = 108, Width = 75, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { lbl, txt, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? txt.Text : null;
            }
        }
    }
}
