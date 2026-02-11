using System;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using Tekla.Structures.Catalogs;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FC_Truss_Creator
{
    public class CatalogForm : Form
    {
        private ListBox lstItems;
        private TreeView tvItems;
        private TextBox txtSearch;
        private Button btnSelect;
        private Button btnCancel;
        public string SelectedItem { get; private set; }
        private bool _isMaterial;
        private string _filter;

        public class CatalogEntry
        {
            public string Name;
            public string Type;
            public string Prefix;
            public int Order;
        }
        private static List<CatalogEntry> _cachedMaterials = null;
        private static List<CatalogEntry> _cachedProfiles = null;

        public CatalogForm(bool isMaterial, string filter = "")
        {
            _isMaterial = isMaterial;
            _filter = filter;
            InitializeComponent();
            this.SizeChanged += (s, e) => UpdateLayout();
            LoadItems();
        }

        private void InitializeComponent()
        {
            // Localized Title
            this.Text = _isMaterial
                ? PluginLocalizer.GetString("Title_Material", "Select Material")
                : PluginLocalizer.GetString("Title_Profile", "Select Profile");

            this.Size = new Size(350, 500);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(41, 44, 51);
            this.ForeColor = Color.White;
            this.MinimizeBox = false;
            this.MaximizeBox = false;

            // Localized Label "Filter:"
            Label lblSearch = new Label() { Text = PluginLocalizer.GetString("Label_Search", "Filter:"), Location = new Point(10, 10), AutoSize = true, ForeColor = Color.White };
            this.Controls.Add(lblSearch);

            txtSearch = new TextBox() { Location = new Point(10, 30), Width = 310, BackColor = Color.FromArgb(60, 60, 60), ForeColor = Color.White };
            txtSearch.TextChanged += (s, e) => FilterItems(txtSearch.Text);
            this.Controls.Add(txtSearch);

            lstItems = new ListBox() { Location = new Point(10, 60), Width = 310, Height = 350, BackColor = Color.FromArgb(60, 60, 60), ForeColor = Color.White };
            lstItems.DoubleClick += (s, e) => SelectAndClose();
            this.Controls.Add(lstItems);

            tvItems = new TreeView()
            {
                Location = new Point(10, 60),
                Width = 310,
                Height = 350,
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White,
                Indent = 15
            };
            tvItems.NodeMouseDoubleClick += (s, e) => SelectAndClose();
            this.Controls.Add(tvItems);

            // Localized Buttons
            btnSelect = new Button() { Text = PluginLocalizer.GetString("Btn_Select", "Select"), Location = new Point(70, 420), Width = 90, BackColor = Color.FromArgb(60, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnSelect.Click += (s, e) => SelectAndClose();
            this.Controls.Add(btnSelect);

            btnCancel = new Button() { Text = PluginLocalizer.GetString("Btn_Cancel", "Cancel"), Location = new Point(170, 420), Width = 90, BackColor = Color.FromArgb(60, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnCancel.Click += (s, e) => this.Close();
            this.Controls.Add(btnCancel);
        }

        private void UpdateLayout()
        {
            if (txtSearch == null) return;
            int w = this.ClientSize.Width - 20;
            int h = this.ClientSize.Height - 100;
            txtSearch.Width = w;
            lstItems.Width = w; lstItems.Height = h;
            tvItems.Width = w; tvItems.Height = h;
            btnSelect.Location = new Point(this.ClientSize.Width / 2 - 95, this.ClientSize.Height - 40);
            btnCancel.Location = new Point(this.ClientSize.Width / 2 + 5, this.ClientSize.Height - 40);
        }

        private bool CheckType(string actual, params string[] candidates)
        {
            foreach (var c in candidates)
                if (actual == c) return true;
            return false;
        }

        private (string Name, int Order) GetProfileGroupInfo(string rawType)
        {
            if (string.IsNullOrEmpty(rawType)) return (PluginLocalizer.GetString("Group_Others", "Others") + " (Null)", 99);
            string r = rawType.ToUpper();

            // Localized Group Names

            // 1. Profile I
            if (CheckType(r, "I", "I_PROFILE", "P_I_PROFILE", "PROFILE_I"))
                return (PluginLocalizer.GetString("Group_ProfileI", "Profile I"), 1);

            // 2. Profile L (Fixed: Added PROFILE_FPL)
            if (CheckType(r, "L", "L_PROFILE", "P_L_PROFILE", "PROFILE_L", "FPL", "PROFILE_FPL"))
                return (PluginLocalizer.GetString("Group_ProfileL", "Profile L"), 2);

            // 4. Profile C (Cold Formed - Priority)
            if (CheckType(r, "CC", "CC_PROFILE", "P_CC_PROFILE", "PROFILE_CC", "COLD_FORMED"))
                return (PluginLocalizer.GetString("Group_ProfileC", "Profile C"), 4);

            // 3. Profile U (Includes standard C and U)
            if (CheckType(r, "U", "U_PROFILE", "P_U_PROFILE", "PROFILE_U"))
                return (PluginLocalizer.GetString("Group_ProfileU", "Profile U"), 3);
            if (CheckType(r, "C", "C_PROFILE", "P_C_PROFILE", "PROFILE_C"))
                return (PluginLocalizer.GetString("Group_ProfileU", "Profile U"), 3);

            // 5. Profile T
            if (CheckType(r, "T", "T_PROFILE", "P_T_PROFILE", "PROFILE_T"))
                return (PluginLocalizer.GetString("Group_ProfileT", "Profile T"), 5);

            // 6. Circular Section
            if (CheckType(r, "D", "D_PROFILE", "P_D_PROFILE", "PROFILE_D", "ROD", "CIRCULAR", "CIRCULAR_SECTION"))
                return (PluginLocalizer.GetString("Group_Circular", "Circular Section"), 6);

            // 7. Hollow Section (P, PD, RHS, Pipe)
            if (CheckType(r, "PD", "PD_PROFILE", "P_PD_PROFILE", "P", "P_PROFILE", "PIPE", "HOLLOW", "RECTANGULAR_HOLLOW_SECTION", "SQUARE_HOLLOW_SECTION", "CIRCULAR_HOLLOW_SECTION"))
                return (PluginLocalizer.GetString("Group_Hollow", "Hollow Section"), 7);

            // 8. Bar Profile (PL)
            if (CheckType(r, "PL", "PL_PROFILE", "P_PL_PROFILE", "PLATE", "FLAT", "BAR"))
                return (PluginLocalizer.GetString("Group_Bar", "Bar Profile"), 8);

            // 99. Others
            return (PluginLocalizer.GetString("Group_Others", "Others") + " (" + rawType + ")", 99);
        }

        private string GetProfilePrefix(string name)
        {
            var match = Regex.Match(name, @"^([0-9]*[a-zA-Z]+)");
            if (match.Success) return match.Value;
            return "";
        }

        private string FormatMaterialType(string rawType)
        {
            if (string.IsNullOrEmpty(rawType)) return PluginLocalizer.GetString("Group_Others", "Others");
            string formatted = rawType.Replace('_', ' ').ToLower();

            // Translate explicit known types if needed, or rely on English names which are universal (Steel, Concrete)
            // Simple title case without culture dependency (language already handled via XS_language)
            string cap = formatted.Length > 0 ? char.ToUpper(formatted[0]) + formatted.Substring(1).ToLower() : formatted;

            // Example mapping for common defaults
            if (cap.Contains("Steel")) return PluginLocalizer.GetString("Group_Steel", "Steel");
            // if (cap.Contains("Concrete")) return PluginLocalizer.GetString("Group_Concrete", "Concrete");

            return cap;
        }

        private void LoadItems()
        {
            if (_isMaterial)
            {
                if (_cachedMaterials == null)
                {
                    try
                    {
                        Cursor.Current = Cursors.WaitCursor;
                        CatalogHandler handler = new CatalogHandler();
                        _cachedMaterials = new List<CatalogEntry>();
                        MaterialItemEnumerator enumerator = handler.GetMaterialItems();
                        while (enumerator.MoveNext())
                        {
                            MaterialItem item = enumerator.Current as MaterialItem;
                            if (item != null)
                            {
                                string typeName = FormatMaterialType(item.Type.ToString());
                                _cachedMaterials.Add(new CatalogEntry { Name = item.MaterialName, Type = typeName, Order = 0, Prefix = "" });
                            }
                        }
                        _cachedMaterials = _cachedMaterials.OrderBy(x => x.Type).ThenBy(x => x.Name).ToList();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Erro ao carregar materiais: " + ex.Message);
                    }
                    finally { Cursor.Current = Cursors.Default; }
                }
                PopulateTreeView(_cachedMaterials);
            }
            else
            {
                if (_cachedProfiles == null)
                {
                    try
                    {
                        Cursor.Current = Cursors.WaitCursor;
                        CatalogHandler handler = new CatalogHandler();
                        _cachedProfiles = new List<CatalogEntry>();
                        ProfileItemEnumerator enumerator = handler.GetProfileItems();
                        while (enumerator.MoveNext())
                        {
                            LibraryProfileItem item = enumerator.Current as LibraryProfileItem;
                            if (item != null)
                            {
                                var info = GetProfileGroupInfo(item.ProfileItemType.ToString());
                                string prefix = GetProfilePrefix(item.ProfileName);
                                _cachedProfiles.Add(new CatalogEntry { Name = item.ProfileName, Type = info.Name, Order = info.Order, Prefix = prefix });
                            }
                        }
                        _cachedProfiles = _cachedProfiles.OrderBy(x => x.Order).ThenBy(x => x.Type).ThenBy(x => x.Prefix).ThenBy(x => x.Name).ToList();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Erro ao carregar perfis: " + ex.Message);
                    }
                    finally { Cursor.Current = Cursors.Default; }
                }
                PopulateTreeView(_cachedProfiles);
            }

            lstItems.Visible = false;
            tvItems.Visible = true;
        }

        private void PopulateTreeView(List<CatalogEntry> entries)
        {
            tvItems.BeginUpdate();
            tvItems.Nodes.Clear();

            var groups = entries
                .GroupBy(m => new { m.Type, m.Order })
                .OrderBy(g => g.Key.Order)
                .ThenBy(g => g.Key.Type);

            foreach (var group in groups)
            {
                TreeNode typeNode = new TreeNode(group.Key.Type);

                var subgroups = group.GroupBy(x => x.Prefix).OrderBy(g => g.Key);

                foreach (var subgroup in subgroups)
                {
                    if (string.IsNullOrEmpty(subgroup.Key))
                    {
                        foreach (var entry in subgroup)
                        {
                            typeNode.Nodes.Add(new TreeNode(entry.Name) { Tag = entry.Name });
                        }
                    }
                    else
                    {
                        TreeNode prefixNode = new TreeNode(subgroup.Key);
                        foreach (var entry in subgroup)
                        {
                            prefixNode.Nodes.Add(new TreeNode(entry.Name) { Tag = entry.Name });
                        }
                        typeNode.Nodes.Add(prefixNode);
                    }
                }

                // Expand "Profile I" or "Steel"
                string t = group.Key.Type.ToUpper();
                if (t.Contains("PROFILE I") || t.Contains("STEEL") || t.Contains("PERFIL I") || t.Contains("ACO"))
                    typeNode.Expand();

                tvItems.Nodes.Add(typeNode);
            }

            if (tvItems.Nodes.Count > 0 && tvItems.Nodes.Count < 3)
                tvItems.Nodes[0].Expand();

            tvItems.EndUpdate();
        }

        private void FilterItems(string search)
        {
            List<CatalogEntry> source = _isMaterial ? _cachedMaterials : _cachedProfiles;

            if (string.IsNullOrWhiteSpace(search))
            {
                tvItems.Visible = true;
                lstItems.Visible = false;
            }
            else
            {
                tvItems.Visible = false;
                lstItems.Visible = true;

                if (source != null)
                {
                    var filtered = source
                        .Where(m => m.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                        .Select(m => m.Name)
                        .ToList();
                    UpdateList(filtered);
                }
            }
        }

        private void UpdateList(List<string> items)
        {
            lstItems.BeginUpdate();
            lstItems.Items.Clear();
            foreach (var item in items) lstItems.Items.Add(item);
            lstItems.EndUpdate();
        }

        private void SelectAndClose()
        {
            if (lstItems.Visible && lstItems.SelectedItem != null)
            {
                SelectedItem = lstItems.SelectedItem.ToString();
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else if (tvItems.Visible && tvItems.SelectedNode != null)
            {
                if (tvItems.SelectedNode.Tag != null)
                {
                    SelectedItem = tvItems.SelectedNode.Tag.ToString();
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    tvItems.SelectedNode.Toggle();
                }
            }
        }
    }
}
