using System;
using System.Collections;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
using TSG = Tekla.Structures.Geometry3d;
using TSM = Tekla.Structures.Model;
using Tekla.Structures.Model.UI;
using Tekla.Structures.Dialog;

namespace FC_Truss_Creator
{
    /// <summary>
    /// Formulario principal para criacao de trelicas
    /// </summary>
    public partial class MainForm : Form
    {
        private TrussData _data;
        private LicenseManager.UsuarioTekla _validatedUser;
        private Button btnUpdatePanels;

        private string _attributesPath;
        private bool _isInitializing = true;
        private bool _isProgrammaticChange = false;

        public MainForm(LicenseManager.UsuarioTekla validatedUser = null)
        {
            _validatedUser = validatedUser;
            _data = new TrussData();
            _isInitializing = true;

            // Initialize Attributes Path
            try
            {
                var model = new Tekla.Structures.Model.Model();
                var modelInfo = model.GetInfo();
                if (modelInfo != null && !string.IsNullOrEmpty(modelInfo.ModelPath))
                {
                    _attributesPath = System.IO.Path.Combine(modelInfo.ModelPath, "attributes");
                }
                else
                {
                    _attributesPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "attributes");
                }
            }
            catch
            {
                _attributesPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "attributes");
            }

            if (!System.IO.Directory.Exists(_attributesPath))
            {
                System.IO.Directory.CreateDirectory(_attributesPath);
            }

            InitializeComponent();
            this.TopMost = true; // Always on top of Tekla window
            LoadDefaultValues();

            // Ensure 'standard.fctruss' exists and load it
            string standardPath = System.IO.Path.Combine(_attributesPath, "standard.fctruss");

            RefreshSettingsList(); // Populate combos first

            if (System.IO.File.Exists(standardPath))
            {
                LoadAttributeFile("standard");
                if (cmbSettings.Items.Contains("standard"))
                    cmbSettings.SelectedItem = "standard";

                // MIGRATION FIX:
                // If the loaded standard file has the old default (UseAngle=false, Height2=1000 or 2000), 
                // force it to the new default (UseAngle=true, Angle=0).
                if (!_data.UseAngleForSlope && (_data.Height2 == 1000.0 || _data.Height2 == 2000.0))
                {
                    _data.UseAngleForSlope = true;
                    _data.SlopeAngle = 0.0;
                    LoadDefaultValues(); // Refresh UI with corrected defaults
                }
            }
            else
            {
                SaveAttributeFile("standard");
                // Re-refresh to include the newly created file
                RefreshSettingsList();
            }

            _isInitializing = false; // Finaliza inicializacao

            // Enable Help Button
            if (this.btnHelp != null)
            {
                this.btnHelp.Enabled = true;
                this.btnHelp.Click += (s, e) => this.tabMain.SelectedTab = this.tabHelp;
            }

            // Initialize Help Tab UI
            InitializeHelpTab();

            // Run silent check on startup
            System.Threading.Tasks.Task.Run(async () => await UpdateManager.CheckForUpdatesAsync(silent: true));
        }

        private void InitializeHelpTab()
        {
            this.tabHelp.Padding = new System.Windows.Forms.Padding(3);
            this.tabHelp.BackColor = System.Drawing.Color.WhiteSmoke;

            int y = 20;
            int x = 20;

            // Title / Version
            Label lblTitle = new Label();
            lblTitle.Text = "FC Truss Creator";
            lblTitle.Font = new System.Drawing.Font("Segoe UI", 16, System.Drawing.FontStyle.Bold);
            lblTitle.AutoSize = true;
            lblTitle.Location = new System.Drawing.Point(x, y);
            this.tabHelp.Controls.Add(lblTitle);
            y += 40;

            lblVersionInfo = new Label();
            lblVersionInfo.Text = "Versão Instalada: " + UpdateManager.CURRENT_VERSION;
            lblVersionInfo.Font = new System.Drawing.Font("Segoe UI", 10);
            lblVersionInfo.AutoSize = true;
            lblVersionInfo.Location = new System.Drawing.Point(x, y);
            this.tabHelp.Controls.Add(lblVersionInfo);
            y += 40;

            // Check Updates Button
            btnCheckUpdates = new Button();
            btnCheckUpdates.Text = "Verificar por Atualizações";
            btnCheckUpdates.Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Bold);
            btnCheckUpdates.Location = new System.Drawing.Point(x, y);
            btnCheckUpdates.Size = new System.Drawing.Size(200, 40);
            btnCheckUpdates.BackColor = System.Drawing.Color.LightBlue;
            btnCheckUpdates.Click += async (s, e) =>
            {
                btnCheckUpdates.Enabled = false;
                string originalText = btnCheckUpdates.Text;
                btnCheckUpdates.Text = "Verificando...";
                await UpdateManager.CheckForUpdatesAsync(silent: false);
                btnCheckUpdates.Text = originalText;
                btnCheckUpdates.Enabled = true;
            };
            this.tabHelp.Controls.Add(btnCheckUpdates);
        }

        private List<string> GetAttributeFilePaths()
        {
            var paths = new List<string>();

            // 1. Model Attributes (Read/Write)
            if (!string.IsNullOrEmpty(_attributesPath) && System.IO.Directory.Exists(_attributesPath))
                paths.Add(_attributesPath);

            // Tenta obter os caminhos de projeto, empresa e sistema via Open API mas TRATA ERROS
            // se o Tekla nao estiver aberto (evita crash fatal no startup)
            try
            {
                // Verifica se temos conexao basica antes de tentar ler opcoes avancadas
                // Isso evita o TypeInitializationException em muitos casos
                var teklaModel = new TSM.Model();
                if (!teklaModel.GetConnectionStatus()) return paths;

                // 2. Project Folder (Read Only)
                string xsProject = string.Empty;
                Tekla.Structures.TeklaStructuresSettings.GetAdvancedOption("XS_PROJECT", ref xsProject);
                if (!string.IsNullOrEmpty(xsProject))
                {
                    foreach (var p in xsProject.Split(';'))
                    {
                        string path = System.IO.Path.Combine(p, "attributes");
                        if (System.IO.Directory.Exists(path)) paths.Add(path);
                        else if (System.IO.Directory.Exists(p)) paths.Add(p);
                    }
                }

                // 3. Firm Folder (Read Only)
                string xsFirm = string.Empty;
                Tekla.Structures.TeklaStructuresSettings.GetAdvancedOption("XS_FIRM", ref xsFirm);
                if (!string.IsNullOrEmpty(xsFirm))
                {
                    foreach (var p in xsFirm.Split(';'))
                    {
                        string path = System.IO.Path.Combine(p, "attributes");
                        if (System.IO.Directory.Exists(path)) paths.Add(path);
                        else if (System.IO.Directory.Exists(p)) paths.Add(p);
                    }
                }

                // 4. System Folder (Read Only)
                string xsSystem = string.Empty;
                Tekla.Structures.TeklaStructuresSettings.GetAdvancedOption("XS_SYSTEM", ref xsSystem);
                if (!string.IsNullOrEmpty(xsSystem))
                {
                    foreach (var p in xsSystem.Split(';'))
                    {
                        if (System.IO.Directory.Exists(p)) paths.Add(p);
                    }
                }
            }
            catch
            {
                // Silencioso: se falhar, apenas nao traz os diretorios do Tekla (usuario pode estar offline/Tekla fechado)
            }

            return paths;
        }
        private bool LoadTrussDataFromObject(TSM.ModelObject obj, string trussId)
        {
            try
            {
                double height = 0;
                if (obj.GetUserProperty("FC_TRUSS_HEIGHT", ref height))
                {
                    _isInitializing = true;
                    _data.Height = height;

                    int panels = 0; obj.GetUserProperty("FC_TRUSS_PANELS", ref panels); _data.PanelCount = panels;
                    int alignH = 0; obj.GetUserProperty("FC_TRUSS_ALIGN", ref alignH); _data.Alignment = (TrussAlignment)alignH;
                    int alignV = 0; obj.GetUserProperty("FC_TRUSS_VERT_ALIGN", ref alignV); _data.VerticalAlignment = (VerticalAlignment)alignV;
                    int model = 0; obj.GetUserProperty("FC_TRUSS_MODEL", ref model); _data.Model = (GeometryModel)model;
                    double h2 = height; obj.GetUserProperty("FC_TR_HEIGHT2", ref h2); _data.Height2 = h2;
                    double angleVal = 0; obj.GetUserProperty("FC_TR_ANGLE", ref angleVal); _data.SlopeAngle = angleVal;
                    int useAngleVal = 0; obj.GetUserProperty("FC_TR_USE_ANGLE", ref useAngleVal); _data.UseAngleForSlope = useAngleVal == 1;

                    double sOff = 0; obj.GetUserProperty("FC_TRUSS_START_OFFSET", ref sOff); _data.StartOffset = sOff;
                    double eOff = 0; obj.GetUserProperty("FC_TRUSS_END_OFFSET", ref eOff); _data.EndOffset = eOff;
                    double vOff = 0; obj.GetUserProperty("FC_TRUSS_VERT_END_OFFSET", ref vOff); _data.VerticalEndOffset = vOff;
                    double dOff = 0; obj.GetUserProperty(TrussCreator.UDA_PARAM_DIAG_END_OFFSET, ref dOff); _data.DiagonalEndOffset = dOff;
                    string spacing = ""; obj.GetUserProperty(TrussCreator.UDA_PARAM_CUSTOM_SPACING, ref spacing); _data.CustomSpacing = spacing;
                    string pattern = ""; obj.GetUserProperty(TrussCreator.UDA_PARAM_DIAG_PATTERN, ref pattern); _data.DiagonalPattern = pattern;
                    string vPattern = ""; obj.GetUserProperty(TrussCreator.UDA_PARAM_VERT_PATTERN, ref vPattern); _data.VerticalPattern = vPattern;
                    string dvPattern = ""; obj.GetUserProperty(TrussCreator.UDA_PARAM_DOUBLE_VERTS, ref dvPattern); _data.DoubleVerticalPattern = dvPattern;

                    // Load Chords
                    for (int i = 0; i < 2; i++)
                    {
                        string prefix = $"FC_TR_CHORD{i + 1}_";
                        string prof = ""; obj.GetUserProperty(prefix + "PROF", ref prof); _data.Chords[i].Profile = prof;
                        string mat = ""; obj.GetUserProperty(prefix + "MAT", ref mat); _data.Chords[i].Material = mat;
                        string pre = ""; obj.GetUserProperty(prefix + "PRE", ref pre); _data.Chords[i].Prefix = pre;
                        int st = 1; obj.GetUserProperty(prefix + "ST", ref st); _data.Chords[i].StartNo = st;
                        string name = ""; obj.GetUserProperty(prefix + "NAME", ref name); _data.Chords[i].Name = name;
                        string cls = ""; obj.GetUserProperty(prefix + "CLS", ref cls); _data.Chords[i].Class = cls;
                    }

                    // Load Profile Sets (1-7)
                    for (int i = 0; i < 7; i++)
                    {
                        string prefixSet = $"FC_TR_SET{i + 1}_";
                        string prof = ""; obj.GetUserProperty(prefixSet + "PROF", ref prof); _data.ProfileSets[i].Profile = prof;
                        string mat = ""; obj.GetUserProperty(prefixSet + "MAT", ref mat); _data.ProfileSets[i].Material = mat;
                        string pre = ""; obj.GetUserProperty(prefixSet + "PRE", ref pre); _data.ProfileSets[i].Prefix = pre;
                        int st = 1; obj.GetUserProperty(prefixSet + "ST", ref st); _data.ProfileSets[i].StartNo = st;
                        string name = ""; obj.GetUserProperty(prefixSet + "NAME", ref name); _data.ProfileSets[i].Name = name;
                        string cls = ""; obj.GetUserProperty(prefixSet + "CLS", ref cls); _data.ProfileSets[i].Class = cls;
                    }

                    // Load Web Groups (Diagonals, Verticals 1, Verticals 2)
                    for (int i = 0; i < 3; i++)
                    {
                        string prefixWeb = $"FC_TR_WEB{i + 1}_";
                        string idx = "2"; obj.GetUserProperty(prefixWeb + "IDX", ref idx); _data.WebGroups[i].ProfileIndices = idx;
                        int twin = 0; obj.GetUserProperty(prefixWeb + "TWIN", ref twin); _data.WebGroups[i].IsTwin = twin;
                        string type = "L"; obj.GetUserProperty(prefixWeb + "TYPE", ref type); _data.WebGroups[i].TwinType = type;
                        double cl = 0; obj.GetUserProperty(prefixWeb + "CLEAR", ref cl); _data.WebGroups[i].Clearance = cl;
                    }

                    _isInitializing = false;
                    LoadDefaultValues();

                    _data.TrussID = trussId;
                    this.Text = $"FC_Truss v2025.1.0 - {trussId.Substring(0, 8)}";
                    return true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao ler dados do objeto: " + ex.Message);
            }
            return false;
        }

        /// <summary>
        /// Carrega valores padrao no formulario
        /// </summary>
        private void LoadDefaultValues()
        {
            _isInitializing = true;
            // Dimensions
            txtHeight.Text = _data.Height.ToString("0.##");
            // Height2 removed
            // SMART ANGLE/HEIGHT DISPLAY
            if (_data.UseAngleForSlope)
            {
                txtSlopeAngle.Text = _data.SlopeAngle.ToString("0.##");
            }
            else
            {
                txtSlopeAngle.Text = _data.Height2.ToString("0.##");
            }
            // chkUseAngle removed
            // _manualUseAngle removed
            txtPanelCount.Text = _data.PanelCount.ToString();
            cmbAlignment.SelectedIndex = (int)_data.Alignment;
            cmbVerticalAlignment.SelectedIndex = (int)_data.VerticalAlignment;
            txtStartOffset.Text = _data.StartOffset.ToString("0.##");
            txtEndOffset.Text = _data.EndOffset.ToString("0.##");
            txtVerticalEndOffset.Text = _data.VerticalEndOffset.ToString("0.##");
            txtDiagonalEndOffset.Text = _data.DiagonalEndOffset.ToString("0.##");
            txtCustomSpacing.Text = _data.CustomSpacing;
            txtDiagonalPattern.Text = _data.DiagonalPattern;
            txtVerticalPattern.Text = _data.VerticalPattern;
            txtDoubleVerticals.Text = _data.DoubleVerticalPattern;

            // Chords
            txtTopChordProfile.Text = _data.Chords[0].Profile;
            txtTopChordMaterial.Text = _data.Chords[0].Material;
            txtTopChordPrefix.Text = _data.Chords[0].Prefix;
            txtTopChordStartNo.Text = _data.Chords[0].StartNo.ToString();
            txtTopChordName.Text = _data.Chords[0].Name;
            txtTopChordClass.Text = _data.Chords[0].Class;

            txtBottomChordProfile.Text = _data.Chords[1].Profile;
            txtBottomChordMaterial.Text = _data.Chords[1].Material;
            txtBottomChordPrefix.Text = _data.Chords[1].Prefix;
            txtBottomChordStartNo.Text = _data.Chords[1].StartNo.ToString();
            txtBottomChordName.Text = _data.Chords[1].Name;
            txtBottomChordClass.Text = _data.Chords[1].Class;

            // Sets
            for (int i = 0; i < 7; i++)
            {
                txtSetProfiles[i].Text = _data.ProfileSets[i].Profile;
                txtSetMaterials[i].Text = _data.ProfileSets[i].Material;
                txtSetPrefixes[i].Text = _data.ProfileSets[i].Prefix;
                txtSetStartNos[i].Text = _data.ProfileSets[i].StartNo.ToString();
                txtSetNames[i].Text = _data.ProfileSets[i].Name;
                txtSetClasses[i].Text = _data.ProfileSets[i].Class;
            }

            // Web Groups
            for (int i = 0; i < 3; i++)
            {
                txtWebIndices[i].Text = _data.WebGroups[i].ProfileIndices;
                cmbWebTwins[i].SelectedIndex = _data.WebGroups[i].IsTwin;
                // Mapping TwinType to index (L=0, T=1, F=2)
                if (_data.WebGroups[i].TwinType == "T") cmbWebTwinTypes[i].SelectedIndex = 1;
                else if (_data.WebGroups[i].TwinType == "F") cmbWebTwinTypes[i].SelectedIndex = 2;
                else cmbWebTwinTypes[i].SelectedIndex = 0;
                txtWebClearances[i].Text = _data.WebGroups[i].Clearance.ToString("0.##");
            }

            // Truss Type
            // Truss Type is implicit from Angle
            if (lblModelStatus != null)
            {
                lblModelStatus.Text = GetModelName(_data.Model);
                lblModelStatus.ForeColor = System.Drawing.Color.Black;
            }
            _isInitializing = false;
            UpdatePreview();
        }


        /// <summary>
        /// Atualiza o objeto de dados com os valores do formulario
        /// </summary>
        private void UpdateDataFromForm()
        {
            if (_isInitializing) return;

            // Dimensions
            if (double.TryParse(txtHeight.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double h)) _data.Height = h;
            // SMART ANGLE/HEIGHT PARSING
            // 0-90 = Degrees
            // Ends with % = Percentage
            // > 90 = Height2 (mm)
            string slopeText = txtSlopeAngle.Text.Trim().Replace(",", ".");
            if (slopeText.EndsWith("%"))
            {
                if (double.TryParse(slopeText.TrimEnd('%'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double pct))
                {
                    // Convert Percentage to Degrees: angle = atan(pct/100)
                    _data.SlopeAngle = Math.Atan(pct / 100.0) * (180.0 / Math.PI);
                    _data.UseAngleForSlope = true;
                }
            }
            else if (double.TryParse(slopeText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
            {
                if (val > 90.0)
                {
                    _data.Height2 = val;
                    // _data.SlopeAngle = 0; // Optional: Reset angle or keep calculated
                    _data.UseAngleForSlope = false;
                }
                else
                {
                    _data.SlopeAngle = val;
                    _data.UseAngleForSlope = true;
                }
            }

            // PanelCount is ONLY updated via btnUpdatePanels_Click to ensure confirmation
            // if (int.TryParse(txtPanelCount.Text, out int pc)) _data.PanelCount = pc;
            _data.Alignment = (TrussAlignment)cmbAlignment.SelectedIndex;
            _data.VerticalAlignment = (VerticalAlignment)cmbVerticalAlignment.SelectedIndex;

            if (double.TryParse(txtStartOffset.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double so)) _data.StartOffset = so;
            if (double.TryParse(txtEndOffset.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double eo)) _data.EndOffset = eo;
            if (double.TryParse(txtVerticalEndOffset.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double vo)) _data.VerticalEndOffset = vo;
            if (double.TryParse(txtDiagonalEndOffset.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double doff)) _data.DiagonalEndOffset = doff;

            _data.CustomSpacing = txtCustomSpacing.Text;
            _data.DiagonalPattern = txtDiagonalPattern.Text;
            _data.VerticalPattern = txtVerticalPattern.Text;
            _data.DoubleVerticalPattern = txtDoubleVerticals.Text;

            // Chords
            _data.Chords[0].Profile = txtTopChordProfile.Text;
            _data.Chords[0].Material = txtTopChordMaterial.Text;
            _data.Chords[0].Prefix = txtTopChordPrefix.Text;
            int.TryParse(txtTopChordStartNo.Text, out int cst1); _data.Chords[0].StartNo = cst1;
            _data.Chords[0].Name = txtTopChordName.Text;
            _data.Chords[0].Class = txtTopChordClass.Text;

            _data.Chords[1].Profile = txtBottomChordProfile.Text;
            _data.Chords[1].Material = txtBottomChordMaterial.Text;
            _data.Chords[1].Prefix = txtBottomChordPrefix.Text;
            int.TryParse(txtBottomChordStartNo.Text, out int cst2); _data.Chords[1].StartNo = cst2;
            _data.Chords[1].Name = txtBottomChordName.Text;
            _data.Chords[1].Class = txtBottomChordClass.Text;

            // Sets
            for (int i = 0; i < 7; i++)
            {
                _data.ProfileSets[i].Profile = txtSetProfiles[i].Text;
                _data.ProfileSets[i].Material = txtSetMaterials[i].Text;
                _data.ProfileSets[i].Prefix = txtSetPrefixes[i].Text;
                int.TryParse(txtSetStartNos[i].Text, out int st); _data.ProfileSets[i].StartNo = st;
                _data.ProfileSets[i].Name = txtSetNames[i].Text;
                _data.ProfileSets[i].Class = txtSetClasses[i].Text;
            }

            // Web Groups
            for (int i = 0; i < 3; i++)
            {
                // Validate Indices (1-7)
                var parts = txtWebIndices[i].Text.Split(new[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    if (int.TryParse(p, out int val))
                    {
                        if (val < 1 || val > 7)
                        {
                            throw new Exception($"Valor invalido '{val}' no campo de indices (Grupo {i + 1}).\nUse apenas valores de 1 a 7.\n\nPara suprimir membros, use o Padrao Vertical/Diagonal.");
                        }
                    }
                }

                _data.WebGroups[i].ProfileIndices = txtWebIndices[i].Text;
                _data.WebGroups[i].IsTwin = cmbWebTwins[i].SelectedIndex;
                if (cmbWebTwinTypes[i].SelectedIndex == 1) _data.WebGroups[i].TwinType = "T";
                else if (cmbWebTwinTypes[i].SelectedIndex == 2) _data.WebGroups[i].TwinType = "F";
                else _data.WebGroups[i].TwinType = "L";
                if (double.TryParse(txtWebClearances[i].Text.Replace(",", "."), out double cl)) _data.WebGroups[i].Clearance = cl;
            }
        }

        /// <summary>
        /// Botao Criar - Seleciona pontos e cria a trelica
        /// </summary>
        private void btnCreate_Click(object sender, EventArgs e)
        {
            if (!EnsureTeklaConnection()) return;

            // RULE: Block execution if panel count was changed but not updated
            if (btnUpdatePanels != null && btnUpdatePanels.Enabled)
            {
                MessageBox.Show(this, PluginLocalizer.IsPortuguese ? "Por favor, clique no botao 'Update' ao lado do numero de paineis antes de criar." : "Please click the 'Update' button next to the panels field before creating.",
                    PluginLocalizer.IsPortuguese ? "Atualizacao Necessaria" : "Update Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                UpdateDataFromForm();

                // Esconde a janela para permitir a seleÃ§Ã£o no Tekla
                this.Hide();

                // Loop para criacao continua
                while (true)
                {
                    _data.TrussID = string.Empty;

                    Picker picker = new Picker();
                    TSG.Point startPoint = null;
                    TSG.Point endPoint = null;

                    try
                    {
                        startPoint = picker.PickPoint("Selecione o ponto inicial da trelica (ESC para sair)");
                        endPoint = picker.PickPoint("Selecione o ponto final da trelica");
                    }
                    catch (Exception pickEx)
                    {
                        // Se a excecao for apenas cancelamento pelo usuario (ESC)
                        if (pickEx.Message.ToLower().Contains("cancel") || pickEx.Message.ToLower().Contains("interrup"))
                        {
                            break;
                        }
                        // Se for outro erro, mostra para o usuario
                        MessageBox.Show("Erro durante a selecao de pontos:\n\n" + pickEx.Message, "Erro de Selecao", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        break;
                    }

                    if (startPoint == null || endPoint == null) break;

                    // Cria a trelica
                    TrussCreator creator = new TrussCreator(_data);
                    creator.CreateTruss(startPoint, endPoint);
                }

                // Mostra a janela novamente
                this.Show();
                this.BringToFront();
            }
            catch (Exception ex)
            {
                this.Show();
                MessageBox.Show($"Erro inesperado ao criar trelica:\n\n{ex.Message}", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool EnsureTeklaConnection()
        {
            try
            {
                var model = new TSM.Model();
                if (!model.GetConnectionStatus())
                {
                    string diagnosticInfo = "Nao foi possivel conectar ao Tekla Structures.\n\n";

                    // 1. Verifica se Tekla esta rodando
                    var processes = System.Diagnostics.Process.GetProcessesByName("TeklaStructures");
                    if (processes.Length == 0)
                    {
                        diagnosticInfo += "MOTIVO: O processo 'TeklaStructures.exe' nao foi encontrado.\nCertifique-se de que o Tekla esta aberto.";
                    }
                    else
                    {
                        diagnosticInfo += "MOTIVO: O Tekla esta aberto, mas a API nao conseguiu se comunicar.\n";

                        // 2. Verifica Elevacao (Admin)
                        bool appIsAdmin = false;
                        try
                        {
                            using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                            {
                                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                                appIsAdmin = principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                            }
                        }
                        catch { }

                        diagnosticInfo += $"\nDebug Info:\n- App rodando como Admin: {appIsAdmin}\n";

                        if (!appIsAdmin)
                        {
                            diagnosticInfo += "-> DICA: Tente fechar este aplicativo e clicar com o botÃ£o direito > 'Executar como Administrador'.\n";
                        }

                        // 3. Info de Build/Assembly e Processo
                        try
                        {
                            var assembly = System.Reflection.Assembly.GetAssembly(typeof(TSM.Model));
                            var fvi = System.Diagnostics.FileVersionInfo.GetVersionInfo(assembly.Location);
                            diagnosticInfo += $"- Assembly: {System.IO.Path.GetFileName(assembly.Location)}\n";
                            diagnosticInfo += $"- DLL Version: {fvi.FileVersion}\n";
                            diagnosticInfo += $"- DLL Path: {assembly.Location}\n";

                            foreach (var p in processes)
                            {
                                try
                                {
                                    diagnosticInfo += $"- Tekla Path: {p.MainModule.FileName}\n";
                                }
                                catch { diagnosticInfo += "- Tekla Path: [ACESSO NEGADO - Provavelmente Tekla e Admin e App nao]\n"; }
                            }

                            // 4. Tenta forcar erro de IPC para ver a mensagem real
                            try
                            {
                                var m = new TSM.Model();
                                var info = m.GetInfo();
                                if (string.IsNullOrEmpty(info.ModelPath))
                                    diagnosticInfo += "- Model Status: Conectado ao processo, mas nenhum modelo esta aberto.\n";
                                else
                                    diagnosticInfo += $"- Model Open: {info.ModelName}\n";
                            }
                            catch (Exception ex2)
                            {
                                diagnosticInfo += $"- IPC Error: {ex2.Message}\n";
                                if (ex2.InnerException != null)
                                {
                                    diagnosticInfo += $"- Inner Error: {ex2.InnerException.Message}\n";
                                    if (ex2.InnerException.InnerException != null)
                                        diagnosticInfo += $"- Root Error: {ex2.InnerException.InnerException.Message}\n";
                                }

                                if (ex2 is TypeInitializationException tie)
                                {
                                    diagnosticInfo += $"- Type: {tie.TypeName}\n";
                                }
                            }
                        }
                        catch { }
                    }

                    MessageBox.Show(diagnosticInfo, "Erro de Conexao", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro crÃ­tico ao carregar API do Tekla:\n\n" + ex.Message + "\n\nStack: " + ex.StackTrace, "Erro de API", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        /// <summary>
        /// Botao Modificar - Pega o item selecionado no Tekla e atualiza a trelica
        /// </summary>
        private void btnModify_Click(object sender, EventArgs e)
        {
            if (!EnsureTeklaConnection()) return;

            // RULE: Block execution if panel count was changed but not updated
            if (btnUpdatePanels != null && btnUpdatePanels.Enabled)
            {
                MessageBox.Show(this, PluginLocalizer.IsPortuguese ? "Por favor, clique no botao 'Update' ao lado do numero de paineis antes de modificar." : "Please click the 'Update' button next to the panels field before modifying.",
                    PluginLocalizer.IsPortuguese ? "Atualizacao Necessaria" : "Update Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                UpdateDataFromForm();

                // Pega o seletor de objetos da UI (itens selecionados)
                var selector = new Tekla.Structures.Model.UI.ModelObjectSelector();
                var enumerator = selector.GetSelectedObjects();

                // Tenta pegar e modificar todas as treliÃ§as selecionadas (suporte a Multi-Select)
                HashSet<string> processedTrussIds = new HashSet<string>();
                List<string> errorMessages = new List<string>();
                int modifiedCount = 0;

                while (enumerator.MoveNext())
                {
                    TSM.ModelObject currentObject = enumerator.Current;
                    if (currentObject == null) continue;

                    string trussId = "";
                    currentObject.GetUserProperty("FC_TRUSS_ID", ref trussId);

                    // Se o objeto tem ID e ainda nÃ£o processamos essa treliÃ§a
                    if (!string.IsNullOrEmpty(trussId) && !processedTrussIds.Contains(trussId))
                    {
                        try
                        {
                            // 0. Verifica conflitos de ID (CÃ³pia Manual)
                            // Se a treliÃ§a foi copiada, ela terÃ¡ o mesmo ID da original.
                            // ResolveIdConflicts detecta se hÃ¡ mais de um grupo de peÃ§as com esse ID
                            // e atribui um GUID novo para o grupo onde 'currentObject' estÃ¡.
                            trussId = ResolveIdConflicts(trussId, currentObject);

                            processedTrussIds.Add(trussId);

                            // Atualiza o ID no objeto de dados antes de passar para o criador
                            _data.TrussID = trussId;

                            // Cria uma NOVA instÃ¢ncia para cada treliÃ§a para garantir limpeza de estado
                            TrussCreator creator = new TrussCreator(_data);
                            creator.ModifyTruss(currentObject);
                            modifiedCount++;
                        }
                        catch (Exception ex)
                        {
                            // Coleta a mensagem de erro especÃ­fica
                            errorMessages.Add($"TreliÃ§a {trussId}: {ex.Message}");
                        }
                    }
                }

                if (processedTrussIds.Count == 0)
                {
                    MessageBox.Show(
                       "Nenhuma trelica valida encontrada na selecao.\nCertifique-se de selecionar pecas de trelicas criadas com a nova versao.",
                       "Aviso",
                       MessageBoxButtons.OK,
                       MessageBoxIcon.Warning
                   );
                }
                else
                {
                    string msg = $"Concluido! {modifiedCount} trelica(s) modificada(s).";

                    if (errorMessages.Count > 0)
                    {
                        msg += $"\n\n{errorMessages.Count} erro(s) ocorreram:\n" + string.Join("\n", errorMessages);
                        MessageBox.Show(msg, "Resultado com Erros", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erro ao modificar trelica: {ex.Message}", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnReposition_Click(object sender, EventArgs e)
        {
            if (!EnsureTeklaConnection()) return;

            try
            {
                UpdateDataFromForm();

                // Esconde a janela para permitir a seleÃ§Ã£o no Tekla
                this.Hide();

                // 1. Seleciona a treliÃ§a existente
                Picker picker = new Picker();
                TSM.ModelObject existingObj = null;
                try
                {
                    existingObj = picker.PickObject(Picker.PickObjectEnum.PICK_ONE_OBJECT, "Selecione a treliÃ§a para reposicionar (clique em qualquer montante)");
                }
                catch { }

                if (existingObj == null)
                {
                    this.Show();
                    return;
                }

                // 2. Seleciona novos pontos
                TSG.Point startPoint = null;
                TSG.Point endPoint = null;
                try
                {
                    startPoint = picker.PickPoint("Selecione o NOVO ponto inicial da treliÃ§a");
                    endPoint = picker.PickPoint("Selecione o NOVO ponto final da treliÃ§a");
                }
                catch { }

                this.Show();

                if (startPoint == null || endPoint == null)
                {
                    MessageBox.Show(
                        "Ã‰ necessÃ¡rio selecionar dois pontos para reposicionar a treliÃ§a.",
                        "Pontos Insuficientes",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    return;
                }

                // 2. Valida se Ã© uma treliÃ§a (tem FC_TRUSS_ID)
                string trussId = "";
                existingObj.GetUserProperty("FC_TRUSS_ID", ref trussId);

                if (string.IsNullOrEmpty(trussId))
                {
                    MessageBox.Show(
                        "O objeto selecionado nÃ£o Ã© uma treliÃ§a criada por este aplicativo.",
                        "SeleÃ§Ã£o InvÃ¡lida",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    return;
                }

                // 3. Carrega parÃ¢metros da treliÃ§a existente
                if (!LoadTrussDataFromObject(existingObj, trussId))
                {
                    MessageBox.Show(
                        "Erro ao carregar parÃ¢metros da treliÃ§a.",
                        "Erro",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    return;
                }

                // 5. Atualiza _data.TrussID para manter o mesmo ID
                _data.TrussID = trussId;

                // 6. Chama RepositionTruss
                TrussCreator creator = new TrussCreator(_data);
                creator.RepositionTruss(existingObj, startPoint, endPoint);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Erro ao reposicionar treliÃ§a: {ex.Message}",
                    "Erro",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        /// <summary>
        /// BotÃ£o Obter (Get) - Carrega dados da treliÃ§a selecionada
        /// </summary>
        private void btnGet_Click(object sender, EventArgs e)
        {
            if (!EnsureTeklaConnection()) return;

            try
            {
                // Esconde para selecionar
                this.Hide();

                Picker picker = new Picker();
                TSM.ModelObject obj = null;
                try
                {
                    obj = picker.PickObject(Picker.PickObjectEnum.PICK_ONE_OBJECT, "Selecione um montante da treliÃ§a para carregar as propriedades");
                }
                catch { }

                this.Show();
                if (obj == null) return;

                string trussId = "";
                if (obj.GetUserProperty("FC_TRUSS_ID", ref trussId) && !string.IsNullOrEmpty(trussId))
                {
                    LoadTrussDataFromObject(obj, trussId);
                    MessageBox.Show("Dados carregados com sucesso!", "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show("Selecione uma peÃ§a de treliÃ§a criada com este aplicativo.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                this.Show();
                MessageBox.Show("Erro ao obter dados: " + ex.Message);
            }
        }

        /// <summary>
        /// BotÃ£o Fechar
        /// </summary>
        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void RefreshSettingsList()
        {
            cmbSettings.Items.Clear();
            cmbSettings.Items.Add("standard");

            HashSet<string> foundFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Search in all paths (Model -> Project -> Firm -> System)
            foreach (string path in GetAttributeFilePaths())
            {
                try
                {
                    if (System.IO.Directory.Exists(path))
                    {
                        string[] files = System.IO.Directory.GetFiles(path, "*.fctruss");
                        foreach (string file in files)
                        {
                            string name = System.IO.Path.GetFileNameWithoutExtension(file);
                            if (!name.Equals("standard", StringComparison.OrdinalIgnoreCase))
                            {
                                if (!foundFiles.Contains(name))
                                {
                                    cmbSettings.Items.Add(name);
                                    foundFiles.Add(name);
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            // Select 'standard' by default if nothing else is selected
            if (cmbSettings.SelectedIndex < 0) cmbSettings.SelectedIndex = 0;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            string filename = cmbSettings.Text.Trim();
            if (string.IsNullOrEmpty(filename)) return;

            SaveAttributeFile(filename);

            // Refresh in case it's a new file
            RefreshSettingsList();
        }

        private void SaveAttributeFile(string name)
        {
            try
            {
                UpdateDataFromForm();
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(_data, Newtonsoft.Json.Formatting.Indented);

                // ALWAYS save to Model Attributes
                string fullPath = System.IO.Path.Combine(_attributesPath, name + ".fctruss");
                System.IO.File.WriteAllText(fullPath, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao salvar: " + ex.Message);
            }
        }

        private void btnLoad_Click(object sender, EventArgs e)
        {
            string filename = cmbSettings.Text.Trim();
            if (string.IsNullOrEmpty(filename)) return;

            LoadAttributeFile(filename);

            // Update SaveAs textbox to match loaded file
            txtSaveAs.Text = filename;
        }

        private void btnSaveAs_Click(object sender, EventArgs e)
        {
            string filename = txtSaveAs.Text.Trim();
            if (string.IsNullOrEmpty(filename))
            {
                MessageBox.Show("Digite um nome para salvar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SaveAttributeFile(filename);

            // Refresh list and select the new file
            RefreshSettingsList();
            cmbSettings.SelectedItem = filename;
            // If not found (case sensitivity), try setting text
            if (cmbSettings.SelectedIndex < 0) cmbSettings.Text = filename;
        }

        private void LoadAttributeFile(string name)
        {
            try
            {
                string fullPath = string.Empty;
                bool found = false;

                // Search priority: Model -> Project -> Firm -> System
                foreach (string path in GetAttributeFilePaths())
                {
                    string tempPath = System.IO.Path.Combine(path, name + ".fctruss");
                    if (System.IO.File.Exists(tempPath))
                    {
                        fullPath = tempPath;
                        found = true;
                        break; // Found in highest priority
                    }
                }

                if (!found)
                {
                    if (name.Equals("standard", StringComparison.OrdinalIgnoreCase))
                    {
                        LoadDefaultValues();
                        UpdateDataFromForm(); // Sync internal data
                        return;
                    }
                    MessageBox.Show("Arquivo de configuraÃ§Ã£o nÃ£o encontrado: " + name);
                    return;
                }

                string json = System.IO.File.ReadAllText(fullPath);
                TrussData loadedData = Newtonsoft.Json.JsonConvert.DeserializeObject<TrussData>(json);
                if (loadedData != null)
                {
                    _isInitializing = true;
                    _data = loadedData;

                    // Ensure minimum capacities
                    if (_data.Chords == null) _data.Chords = new List<TrussProfileSet>();
                    while (_data.Chords.Count < 2) _data.Chords.Add(new TrussProfileSet());

                    if (_data.ProfileSets == null) _data.ProfileSets = new List<TrussProfileSet>();
                    while (_data.ProfileSets.Count < 7) _data.ProfileSets.Add(new TrussProfileSet());

                    if (_data.WebGroups == null) _data.WebGroups = new List<TrussMemberGroup>();
                    while (_data.WebGroups.Count < 3) _data.WebGroups.Add(new TrussMemberGroup());

                    _isInitializing = false;
                    LoadDefaultValues();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao carregar: " + ex.Message);
            }
        }

        /// <summary>
        /// BotÃ£o Carregar Preset - Carrega configuraÃ§Ãµes de um arquivo JSON
        /// </summary>
        private void btnLoadPreset_Click(object sender, EventArgs e)
        {
            try
            {
                OpenFileDialog openFileDialog = new OpenFileDialog();
                openFileDialog.Filter = "Arquivos JSON (*.json)|*.json";
                openFileDialog.Title = "Carregar Preset de TreliÃ§a";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    string json = System.IO.File.ReadAllText(openFileDialog.FileName);
                    TrussData loadedData = Newtonsoft.Json.JsonConvert.DeserializeObject<TrussData>(json);

                    if (loadedData != null)
                    {
                        _isInitializing = true;
                        _data = loadedData;

                        // Ensure minimum capacities
                        if (_data.Chords == null) _data.Chords = new List<TrussProfileSet>();
                        while (_data.Chords.Count < 2) _data.Chords.Add(new TrussProfileSet());

                        if (_data.ProfileSets == null) _data.ProfileSets = new List<TrussProfileSet>();
                        while (_data.ProfileSets.Count < 7) _data.ProfileSets.Add(new TrussProfileSet());

                        if (_data.WebGroups == null) _data.WebGroups = new List<TrussMemberGroup>();
                        while (_data.WebGroups.Count < 3) _data.WebGroups.Add(new TrussMemberGroup());

                        _isInitializing = false;
                        LoadDefaultValues();
                        MessageBox.Show("Preset carregado com sucesso!", "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao carregar preset: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InitializeComponent()
        {
            this.tabMain = new System.Windows.Forms.TabControl();
            this.tabDimensions = new System.Windows.Forms.TabPage();
            this.tabParts = new System.Windows.Forms.TabPage();
            this.tabConnections = new System.Windows.Forms.TabPage();
            this.tabHelp = new System.Windows.Forms.TabPage();

            // Dimensions Tab Controls
            this.txtHeight = new System.Windows.Forms.TextBox() { Name = "txtHeight" };
            // txtHeight2 removed
            this.txtSlopeAngle = new System.Windows.Forms.TextBox() { Name = "txtSlopeAngle" };
            // chkUseAngle removed
            this.txtPanelCount = new System.Windows.Forms.TextBox() { Name = "txtPanelCount" };
            this.txtCustomSpacing = new System.Windows.Forms.TextBox() { Name = "txtCustomSpacing" };
            this.cmbAlignment = new System.Windows.Forms.ComboBox() { Name = "cmbAlignment" };
            this.cmbVerticalAlignment = new System.Windows.Forms.ComboBox() { Name = "cmbVerticalAlignment" };
            this.txtStartOffset = new System.Windows.Forms.TextBox() { Name = "txtStartOffset" };
            this.txtEndOffset = new System.Windows.Forms.TextBox() { Name = "txtEndOffset" };
            this.txtVerticalEndOffset = new System.Windows.Forms.TextBox() { Name = "txtVerticalEndOffset" };
            this.txtDiagonalEndOffset = new System.Windows.Forms.TextBox() { Name = "txtDiagonalEndOffset" };
            this.txtDiagonalPattern = new System.Windows.Forms.TextBox() { Name = "txtDiagonalPattern" };
            this.txtDoubleVerticals = new System.Windows.Forms.TextBox() { Name = "txtDoubleVerticals" };
            this.txtVerticalPattern = new System.Windows.Forms.TextBox() { Name = "txtVerticalPattern" };

            // Parts Tab Controls - Chords
            this.chkTopChord = new System.Windows.Forms.CheckBox();
            this.txtTopChordProfile = new System.Windows.Forms.TextBox();
            this.txtTopChordPrefix = new System.Windows.Forms.TextBox();
            this.txtTopChordStartNo = new System.Windows.Forms.TextBox();
            this.txtTopChordMaterial = new System.Windows.Forms.TextBox();
            this.txtTopChordName = new System.Windows.Forms.TextBox();
            this.txtTopChordClass = new System.Windows.Forms.TextBox();
            this.btnSelTopChordProfile = new System.Windows.Forms.Button();
            this.btnSelTopChordMaterial = new System.Windows.Forms.Button();

            this.chkBottomChord = new System.Windows.Forms.CheckBox();
            this.txtBottomChordProfile = new System.Windows.Forms.TextBox();
            this.txtBottomChordPrefix = new System.Windows.Forms.TextBox();
            this.txtBottomChordStartNo = new System.Windows.Forms.TextBox();
            this.txtBottomChordMaterial = new System.Windows.Forms.TextBox();
            this.txtBottomChordName = new System.Windows.Forms.TextBox();
            this.txtBottomChordClass = new System.Windows.Forms.TextBox();
            this.btnSelBottomChordProfile = new System.Windows.Forms.Button();
            this.btnSelBottomChordMaterial = new System.Windows.Forms.Button();

            // Parts Tab Controls - Sets (1-7)
            for (int i = 0; i < 7; i++)
            {
                this.chkProfiles[i] = new CheckBox();
                this.txtSetProfiles[i] = new TextBox();
                this.txtSetPrefixes[i] = new TextBox();
                this.txtSetStartNos[i] = new TextBox();
                this.txtSetNames[i] = new TextBox();
                this.txtSetMaterials[i] = new TextBox();
                this.txtSetClasses[i] = new TextBox();
                this.btnSetProfiles[i] = new Button();
                this.btnSetMaterials[i] = new Button();
            }

            // Parts Tab Controls - Web Groups
            for (int i = 0; i < 3; i++)
            {
                this.txtWebIndices[i] = new TextBox();
                this.cmbWebTwins[i] = new ComboBox();
                this.cmbWebTwinTypes[i] = new ComboBox();
                this.txtWebClearances[i] = new TextBox();
            }

            // Global Buttons
            this.btnCreate = new System.Windows.Forms.Button();
            this.btnModify = new System.Windows.Forms.Button();
            this.btnReposition = new System.Windows.Forms.Button();
            this.btnGet = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.rdoTypeFlat = new System.Windows.Forms.RadioButton();
            this.rdoTypeScissor = new System.Windows.Forms.RadioButton();
            this.btnSave = new System.Windows.Forms.Button();
            this.btnLoad = new System.Windows.Forms.Button();
            this.btnSaveAs = new System.Windows.Forms.Button();
            this.txtSaveAs = new System.Windows.Forms.TextBox();
            this.cmbSettings = new System.Windows.Forms.ComboBox();
            this.btnHelp = new System.Windows.Forms.Button();
            this.btnChooseTemplate = new System.Windows.Forms.Button();
            this.btnUpdatePanels = new System.Windows.Forms.Button(); // Promoted to field

            this.SuspendLayout();

            this.Text = "FC_Truss v2025.1.0";

            // Set Form Icon
            try
            {
                string iconPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "FC_Logo.png");
                if (System.IO.File.Exists(iconPath))
                {
                    using (var bmp = new System.Drawing.Bitmap(iconPath))
                        this.Icon = System.Drawing.Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch { }

            int topMargin = 40;
            int toolbarY = 10;
            // --- Toolbar (Buttons justified to the left) ---
            int x = 10;
            int h = 23;

            this.btnSave.Location = new System.Drawing.Point(x, toolbarY);
            this.btnSave.Size = new System.Drawing.Size(60, h);
            this.btnSave.Text = PluginLocalizer.GetString("Btn_Save", "Save");
            this.btnSave.Click += new System.EventHandler(this.btnSave_Click);
            this.Controls.Add(this.btnSave);
            x += 65;

            this.btnLoad.Location = new System.Drawing.Point(x, toolbarY);
            this.btnLoad.Size = new System.Drawing.Size(60, h);
            this.btnLoad.Text = PluginLocalizer.GetString("Btn_Load", "Load");
            this.btnLoad.Click += new System.EventHandler(this.btnLoad_Click);
            this.Controls.Add(this.btnLoad);
            x += 65;

            this.cmbSettings.Location = new System.Drawing.Point(x, toolbarY);
            this.cmbSettings.Size = new System.Drawing.Size(180, h);
            this.cmbSettings.DropDownStyle = ComboBoxStyle.DropDownList;
            this.Controls.Add(this.cmbSettings);
            x += 185;

            this.btnSaveAs.Location = new System.Drawing.Point(x, toolbarY);
            this.btnSaveAs.Size = new System.Drawing.Size(70, h);
            this.btnSaveAs.Text = PluginLocalizer.GetString("Btn_SaveAs", "Save as");
            this.btnSaveAs.Click += new System.EventHandler(this.btnSaveAs_Click);
            this.Controls.Add(this.btnSaveAs);
            x += 75;

            this.txtSaveAs.Location = new System.Drawing.Point(x, toolbarY + 1);
            this.txtSaveAs.Size = new System.Drawing.Size(120, h);
            this.txtSaveAs.Text = "standard";
            this.Controls.Add(this.txtSaveAs);
            x += 125;

            this.btnHelp.Location = new System.Drawing.Point(x, toolbarY);
            this.btnHelp.Size = new System.Drawing.Size(60, h);
            this.btnHelp.Text = PluginLocalizer.GetString("Btn_Help", "Help...");
            this.Controls.Add(this.btnHelp);

            // --- TabControl ---
            this.tabMain.Location = new System.Drawing.Point(10, topMargin + 10);
            this.tabMain.Size = new System.Drawing.Size(715, 500);
            this.tabMain.Controls.Add(this.tabDimensions);
            this.tabMain.Controls.Add(this.tabParts);
            this.tabMain.Controls.Add(this.tabConnections);
            this.tabMain.Controls.Add(this.tabHelp);
            this.tabDimensions.Text = PluginLocalizer.GetString("Tab_Dimensions", "Dimensions");
            this.tabParts.Text = PluginLocalizer.GetString("Tab_Parts", "Parts");
            this.tabHelp.Text = "Ajuda / Updates";
            this.tabParts.Text = PluginLocalizer.GetString("Tab_Parts", "Parts");
            this.tabConnections.Text = PluginLocalizer.GetString("Tab_Connections", "Connections");
            this.Controls.Add(this.tabMain);

            // --- Dimensions Tab (Two Columns) ---
            int dy = 10;
            int dSpacing = 28;
            int col1 = 10;
            int col2 = 360;
            int labelWidth = 140;
            int inputWidth = 110;

            // Row 1: Truss Type
            // Choose Template button (Moved to left, replacing radio buttons)
            this.btnChooseTemplate.Text = PluginLocalizer.GetString("Btn_ChooseTemplate", "Choose Template");
            this.btnChooseTemplate.Location = new System.Drawing.Point(col1, dy);
            this.btnChooseTemplate.Size = new System.Drawing.Size(120, 23);
            this.btnChooseTemplate.Click += new System.EventHandler(this.btnChooseTemplate_Click);
            tabDimensions.Controls.Add(this.btnChooseTemplate);

            this.lblModelStatus = new Label();
            this.lblModelStatus.Location = new System.Drawing.Point(col1 + 130, dy + 4);
            this.lblModelStatus.Size = new System.Drawing.Size(200, 20);
            this.lblModelStatus.Text = GetModelName(_data.Model);
            this.lblModelStatus.ForeColor = System.Drawing.Color.Black;
            this.lblModelStatus.Font = new System.Drawing.Font("Segoe UI", 9, FontStyle.Italic);
            tabDimensions.Controls.Add(this.lblModelStatus);

            dy += dSpacing;

            // Column 1
            int c1y = dy;
            AddLabelAndTextBox(PluginLocalizer.GetString("Label_Height", "Height 1 (mm):"), txtHeight, ref c1y, dSpacing, tabDimensions, col1, labelWidth, inputWidth);
            txtHeight.TextChanged += (s, e) => UpdatePreview();

            // Height (End) field removed

            // Slope Angle
            Label lblSlope = new Label();
            lblSlope.Text = PluginLocalizer.GetString("Label_Slope", "Slope Angle:");
            lblSlope.Location = new System.Drawing.Point(col1, c1y);
            lblSlope.Size = new System.Drawing.Size(labelWidth, 20);
            tabDimensions.Controls.Add(lblSlope);
            txtSlopeAngle.Location = new System.Drawing.Point(col1 + labelWidth, c1y);
            txtSlopeAngle.Size = new System.Drawing.Size(inputWidth, 20);

            bool isUpdatingAngle = false;
            txtSlopeAngle.TextChanged += (s, e) =>
            {
                if (isUpdatingAngle) return;

                // Auto-convert percentage to angle (e.g., "10%" â†’ 5.71Â°)
                string text = txtSlopeAngle.Text.Trim();
                if (text.EndsWith("%"))
                {
                    string numPart = text.Substring(0, text.Length - 1).Trim().Replace(",", ".");
                    if (double.TryParse(numPart, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double percentage))
                    {
                        // Convert percentage to angle: angle = arctan(percentage/100)
                        double angleInRadians = Math.Atan(percentage / 100.0);
                        double angleInDegrees = angleInRadians * 180.0 / Math.PI;

                        // Update field without triggering recursion (use invariant culture for decimal format)
                        isUpdatingAngle = true;
                        txtSlopeAngle.Text = angleInDegrees.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                        isUpdatingAngle = false;
                    }
                }
                UpdatePreview();
            };

            // Force dot as decimal separator on input
            txtSlopeAngle.KeyPress += (s, e) =>
            {
                // Convert comma to dot
                if (e.KeyChar == ',')
                {
                    e.Handled = true;
                    int pos = txtSlopeAngle.SelectionStart;
                    txtSlopeAngle.Text = txtSlopeAngle.Text.Insert(pos, ".");
                    txtSlopeAngle.SelectionStart = pos + 1;
                }
                // Allow digits, dot, backspace, delete, %, and minus
                else if (!char.IsDigit(e.KeyChar) && e.KeyChar != '.' && e.KeyChar != (char)8 && e.KeyChar != '%' && e.KeyChar != '-')
                {
                    e.Handled = true;
                }
            };
            tabDimensions.Controls.Add(txtSlopeAngle);

            // Checkbox removed
            c1y += dSpacing;

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_Panels", "Panels:"), txtPanelCount, ref c1y, dSpacing, tabDimensions, col1, labelWidth, inputWidth - 65);

            btnUpdatePanels = new Button()
            {
                Text = PluginLocalizer.GetString("Btn_Update", "Update"),
                Location = new System.Drawing.Point(col1 + labelWidth + inputWidth - 62, c1y - dSpacing),
                Size = new System.Drawing.Size(60, 22),
                FlatStyle = FlatStyle.Flat,
                BackColor = SystemColors.Control,
                ForeColor = SystemColors.ControlText,
                Enabled = false, // Initially disabled
                UseVisualStyleBackColor = false
            };
            tabDimensions.Controls.Add(btnUpdatePanels);

            btnUpdatePanels.Click += (s, e) =>
            {
                if (int.TryParse(txtPanelCount.Text, out int pc))
                {
                    _isProgrammaticChange = true;
                    try
                    {
                        _data.PanelCount = pc;
                        txtDiagonalPattern.Text = GenerateDefaultDiagonalPattern(txtDiagonalPattern.Text);
                        txtVerticalPattern.Text = GenerateDefaultVerticalPattern(txtVerticalPattern.Text);
                        this.btnUpdatePanels.Enabled = false;
                        this.btnUpdatePanels.BackColor = SystemColors.Control;
                        this.btnUpdatePanels.ForeColor = SystemColors.ControlText;
                        this.btnUpdatePanels.Invalidate();
                        UpdatePreview();
                    }
                    finally
                    {
                        _isProgrammaticChange = false;
                    }
                }
            };

            txtPanelCount.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtPanelCount.Text, out int pc))
                {
                    // Enable button ONLY if it differs from current stored data
                    bool needsUpdate = (pc != _data.PanelCount);
                    this.btnUpdatePanels.Enabled = needsUpdate;

                    if (needsUpdate)
                    {
                        this.btnUpdatePanels.BackColor = System.Drawing.Color.FromArgb(0, 122, 204); // VS Blue
                        this.btnUpdatePanels.ForeColor = System.Drawing.Color.White;
                    }
                    else
                    {
                        this.btnUpdatePanels.BackColor = SystemColors.Control;
                        this.btnUpdatePanels.ForeColor = SystemColors.ControlText;
                    }
                }
                else
                {
                    this.btnUpdatePanels.Enabled = false;
                    this.btnUpdatePanels.BackColor = SystemColors.Control;
                    this.btnUpdatePanels.ForeColor = SystemColors.ControlText;
                }
                this.btnUpdatePanels.Invalidate();
            };

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_DiagPattern", "Diag Pattern:"), txtDiagonalPattern, ref c1y, dSpacing, tabDimensions, col1, labelWidth, inputWidth);
            txtDiagonalPattern.TextChanged += (s, e) => { MarkAsCustom(); UpdatePreview(); };
            Label lblHelpDiag = new Label() { Text = "\u24D8", Location = new System.Drawing.Point(col1 + labelWidth + inputWidth + 5, c1y - dSpacing + 2), Size = new System.Drawing.Size(18, 18), Cursor = Cursors.Help, ForeColor = System.Drawing.Color.LightBlue, Font = new System.Drawing.Font("Segoe UI", 10, FontStyle.Bold) };
            tabDimensions.Controls.Add(lblHelpDiag);

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_VertPattern", "Vert. Pattern:"), txtVerticalPattern, ref c1y, dSpacing, tabDimensions, col1, labelWidth, inputWidth);
            txtVerticalPattern.TextChanged += (s, e) => { MarkAsCustom(); UpdatePreview(); };
            Label lblHelpVert = new Label() { Text = "\u24D8", Location = new System.Drawing.Point(col1 + labelWidth + inputWidth + 5, c1y - dSpacing + 2), Size = new System.Drawing.Size(18, 18), Cursor = Cursors.Help, ForeColor = System.Drawing.Color.LightBlue, Font = new System.Drawing.Font("Segoe UI", 10, FontStyle.Bold) };
            tabDimensions.Controls.Add(lblHelpVert);

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_DoubleVerticals", "Double Verts:"), txtDoubleVerticals, ref c1y, dSpacing, tabDimensions, col1, labelWidth, inputWidth);
            txtDoubleVerticals.TextChanged += (s, e) => { MarkAsCustom(); UpdatePreview(); };

            // Shared ToolTip for all fields
            ToolTip sharedTT = new ToolTip();
            sharedTT.InitialDelay = 100;
            sharedTT.SetToolTip(lblHelpDiag, "0=None, 1=Ascending (/), 2=Descending (\\)");
            sharedTT.SetToolTip(lblHelpVert, "0=All, -1=Internal, -2=External, 1+=Sequence");
            sharedTT.SetToolTip(txtDoubleVerticals, "Indices to double (e.g., 1 4)");

            // Column 2
            int c2y = dy;
            AddLabelAndTextBox(PluginLocalizer.GetString("Label_Spacing", "Spacing (mm):"), txtCustomSpacing, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            txtCustomSpacing.TextChanged += (s, e) => UpdatePreview();

            AddLabelAndComboBox(PluginLocalizer.GetString("Label_Align_Horiz", "Horiz. Align:"), cmbAlignment, new string[] { "Middle", "Front", "Back" }, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            cmbAlignment.SelectedIndexChanged += (s, e) => UpdatePreview();

            AddLabelAndComboBox(PluginLocalizer.GetString("Label_Align_Vert", "Vert. Align:"), cmbVerticalAlignment, new string[] { "Bottom", "Middle", "Top" }, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            cmbVerticalAlignment.SelectedIndexChanged += (s, e) => UpdatePreview();

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_StartOffset", "Start Offset (mm):"), txtStartOffset, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            txtStartOffset.TextChanged += (s, e) => UpdatePreview();

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_EndOffset", "End Offset (mm):"), txtEndOffset, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            txtEndOffset.TextChanged += (s, e) => UpdatePreview();

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_VertOffset", "Vert Cut (mm):"), txtVerticalEndOffset, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            txtVerticalEndOffset.TextChanged += (s, e) => UpdatePreview();

            AddLabelAndTextBox(PluginLocalizer.GetString("Label_DiagOffset", "Diag Cut (mm):"), txtDiagonalEndOffset, ref c2y, dSpacing, tabDimensions, col2, labelWidth, inputWidth);
            txtDiagonalEndOffset.TextChanged += (s, e) => UpdatePreview();


            // --- Geometry Preview (aligned with spacing for bottom buttons) ---
            picGeometryPreview = new PictureBox();
            picGeometryPreview.Location = new System.Drawing.Point(10, 240);
            picGeometryPreview.Size = new System.Drawing.Size(695, 204);
            picGeometryPreview.BackColor = System.Drawing.Color.FromArgb(40, 40, 40);
            picGeometryPreview.BorderStyle = BorderStyle.FixedSingle;
            picGeometryPreview.Paint += PicGeometryPreview_Paint;
            tabDimensions.Controls.Add(picGeometryPreview);

            // --- Parts Tab ---
            int py = 15;
            int pSpacing = 26;

            // Headers Member (Global for Sets and Chords)
            AddHeaderLabel(PluginLocalizer.GetString("Header_Comp", "Component"), 10, py, 90, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Profile", "Profile"), 105, py, 120, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Mat", "Material"), 257, py, 80, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Prefix", "Pref"), 372, py, 40, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Start", "Start"), 417, py, 40, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Name", "Name"), 462, py, 120, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Class", "Class"), 587, py, 30, tabParts);
            py += 22;

            // 1. Profile Sets (1-7)
            for (int i = 0; i < 7; i++)
            {
                AddMemberRow((i + 1).ToString(), py, txtSetProfiles[i], btnSetProfiles[i], txtSetMaterials[i], btnSetMaterials[i], txtSetPrefixes[i], txtSetStartNos[i], txtSetNames[i], txtSetClasses[i], tabParts);
                py += pSpacing;
            }
            py += 10;

            // 2. Chords (Top / Bottom)
            AddMemberRow(PluginLocalizer.GetString("Row_TopChord", "Top Chord"), py, txtTopChordProfile, btnSelTopChordProfile, txtTopChordMaterial, btnSelTopChordMaterial, txtTopChordPrefix, txtTopChordStartNo, txtTopChordName, txtTopChordClass, tabParts);
            py += pSpacing;
            AddMemberRow(PluginLocalizer.GetString("Row_BottomChord", "Bottom Chord"), py, txtBottomChordProfile, btnSelBottomChordProfile, txtBottomChordMaterial, btnSelBottomChordMaterial, txtBottomChordPrefix, txtBottomChordStartNo, txtBottomChordName, txtBottomChordClass, tabParts);
            py += pSpacing + 15;

            // 3. Web Groups Header
            Label lblWeb = new Label() { Text = PluginLocalizer.GetString("Header_WebMapping", "Web Member Mapping"), Location = new System.Drawing.Point(10, py), Size = new System.Drawing.Size(300, 20), Font = new System.Drawing.Font(this.Font, System.Drawing.FontStyle.Bold) };
            tabParts.Controls.Add(lblWeb);
            py += 22;

            AddHeaderLabel(PluginLocalizer.GetString("Header_Comp", "Component"), 10, py, 90, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_SetsIdx", "Sets (ex: 1 2)"), 105, py, 80, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Twin", "Twin"), 195, py, 60, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_TwinType", "Type"), 265, py, 60, tabParts);
            AddHeaderLabel(PluginLocalizer.GetString("Header_Clearance", "Clearance"), 335, py, 50, tabParts);
            py += 20;

            string[] webLabels = { "Diagonals", PluginLocalizer.GetString("Label_Verticals1", "Verticals 1 (Internal)"), PluginLocalizer.GetString("Label_Verticals2", "Verticals 2 (Ends)") };
            for (int i = 0; i < 3; i++)
            {
                AddWebGroupRow(webLabels[i], py, txtWebIndices[i], cmbWebTwins[i], cmbWebTwinTypes[i], txtWebClearances[i], tabParts);
                py += pSpacing;
            }

            // --- Global Bottom Buttons ---
            int btnY = tabMain.Bottom + 15;
            this.btnCreate.Location = new System.Drawing.Point(10, btnY);
            this.btnCreate.Size = new System.Drawing.Size(90, 30);
            this.btnCreate.Text = PluginLocalizer.GetString("Btn_Create", "Create");
            this.btnCreate.Click += new System.EventHandler(this.btnCreate_Click);
            this.Controls.Add(btnCreate);

            this.btnModify.Location = new System.Drawing.Point(110, btnY);
            this.btnModify.Size = new System.Drawing.Size(90, 30);
            this.btnModify.Text = PluginLocalizer.GetString("Btn_Modify", "Modify");
            this.btnModify.Click += new System.EventHandler(this.btnModify_Click);
            this.Controls.Add(btnModify);

            this.btnReposition.Location = new System.Drawing.Point(210, btnY);
            this.btnReposition.Size = new System.Drawing.Size(90, 30);
            this.btnReposition.Text = PluginLocalizer.GetString("Btn_Reposition", "Reposic.");
            this.btnReposition.Click += new System.EventHandler(this.btnReposition_Click);
            this.Controls.Add(btnReposition);

            this.btnGet.Location = new System.Drawing.Point(310, btnY);
            this.btnGet.Size = new System.Drawing.Size(90, 30);
            this.btnGet.Text = PluginLocalizer.GetString("Btn_Get", "Get");
            this.btnGet.Click += new System.EventHandler(this.btnGet_Click);
            this.Controls.Add(btnGet);

            this.btnClose.Location = new System.Drawing.Point(635, btnY);
            this.btnClose.Size = new System.Drawing.Size(90, 30);
            this.btnClose.Text = PluginLocalizer.GetString("Btn_Close", "Close");
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            this.Controls.Add(btnClose);

            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(735, btnY + 45);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private void AddHeaderLabel(string text, int x, int y, int width, Control container = null)
        {
            if (container == null) container = this;
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Location = new System.Drawing.Point(x, y);
            lbl.Size = new System.Drawing.Size(width, 15);
            lbl.Font = new System.Drawing.Font(lbl.Font, System.Drawing.FontStyle.Bold);
            lbl.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            container.Controls.Add(lbl);
        }

        private void AddMemberRow(string labelText, int y,
            TextBox txtProf, Button btnProf,
            TextBox txtMat, Button btnMat,
            TextBox txtPre, TextBox txtSt,
            TextBox txtName, TextBox txtCls,
            Control container = null)
        {
            if (container == null) container = this;
            int x = 10;

            // Label
            Label lbl = new Label();
            lbl.Text = labelText;
            lbl.Location = new System.Drawing.Point(x, y + 3);
            lbl.Size = new System.Drawing.Size(90, 15);
            container.Controls.Add(lbl);
            x += 95;

            // Perfil
            txtProf.Location = new System.Drawing.Point(x, y);
            txtProf.Size = new System.Drawing.Size(120, 20);
            container.Controls.Add(txtProf);
            x += 122;

            btnProf.Text = "...";
            btnProf.Location = new System.Drawing.Point(x, y - 1);
            btnProf.Size = new System.Drawing.Size(25, 22);
            btnProf.Tag = txtProf;
            btnProf.Click += SelectorButton_Click;
            container.Controls.Add(btnProf);
            x += 30;

            // Material
            txtMat.Location = new System.Drawing.Point(x, y);
            txtMat.Size = new System.Drawing.Size(80, 20);
            container.Controls.Add(txtMat);
            x += 82;

            btnMat.Text = "...";
            btnMat.Location = new System.Drawing.Point(x, y - 1);
            btnMat.Size = new System.Drawing.Size(25, 22);
            btnMat.Tag = txtMat;
            btnMat.Click += SelectorButton_Click;
            container.Controls.Add(btnMat);
            x += 35;

            // Prefix
            txtPre.Location = new System.Drawing.Point(x, y);
            txtPre.Size = new System.Drawing.Size(40, 20);
            container.Controls.Add(txtPre);
            x += 45;

            // Start No
            txtSt.Location = new System.Drawing.Point(x, y);
            txtSt.Size = new System.Drawing.Size(40, 20);
            container.Controls.Add(txtSt);
            x += 45;

            // Name
            txtName.Location = new System.Drawing.Point(x, y);
            txtName.Size = new System.Drawing.Size(120, 20);
            container.Controls.Add(txtName);
            x += 125;

            // Class
            txtCls.Location = new System.Drawing.Point(x, y);
            txtCls.Size = new System.Drawing.Size(30, 20);
            container.Controls.Add(txtCls);
        }

        private void AddWebGroupRow(string labelText, int y,
            TextBox txtIdx, ComboBox cmbTwin, ComboBox cmbType, TextBox txtClear,
            Control container = null)
        {
            if (container == null) container = this;
            int x = 10;

            // Label
            Label lbl = new Label();
            lbl.Text = labelText;
            lbl.Location = new System.Drawing.Point(x, y + 3);
            lbl.Size = new System.Drawing.Size(90, 15);
            container.Controls.Add(lbl);
            x += 95;

            // Indices
            txtIdx.Location = new System.Drawing.Point(x, y);
            txtIdx.Size = new System.Drawing.Size(80, 20);
            container.Controls.Add(txtIdx);
            x += 90;

            // Twin
            cmbTwin.Location = new System.Drawing.Point(x, y);
            cmbTwin.Size = new System.Drawing.Size(60, 21);
            cmbTwin.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTwin.Items.Clear();
            cmbTwin.Items.AddRange(new object[] { PluginLocalizer.GetString("No", "NÃ£o"), PluginLocalizer.GetString("Yes", "Sim") });
            cmbTwin.SelectedIndex = 0;
            cmbTwin.Enabled = false;
            container.Controls.Add(cmbTwin);
            x += 70;

            // Type
            cmbType.Location = new System.Drawing.Point(x, y);
            cmbType.Size = new System.Drawing.Size(60, 21);
            cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbType.Items.Clear();
            cmbType.Items.AddRange(new object[] { "L", "T", "F" });
            cmbType.SelectedIndex = 0;
            cmbType.Enabled = false;
            container.Controls.Add(cmbType);
            x += 70;

            // Clearance
            txtClear.Location = new System.Drawing.Point(x, y);
            txtClear.Size = new System.Drawing.Size(50, 20);
            txtClear.Text = "0.0";
            txtClear.Enabled = false;
            container.Controls.Add(txtClear);
        }

        private string GenerateDefaultVerticalPattern(string existing = "", int overridePanelCount = -1)
        {
            // Default for Model 2 and 4 is no internals (-1)
            bool isSimpleModel = (_data.Model == GeometryModel.Model_2 || _data.Model == GeometryModel.Model_4);
            string modelDefault = isSimpleModel ? "-1" : "";

            // If we have an existing pattern and it's NOT the default for the PREVIOUS state, 
            // we assume it's a manual edit and we keep it.
            // (Exception: if existing is empty, we always apply default)
            if (!string.IsNullOrEmpty(existing) && existing.Trim() != modelDefault)
            {
                return existing;
            }

            return modelDefault;
        }



        private string GenerateDefaultDiagonalPattern(string existing = "", int overridePanelCount = -1)
        {
            var patternParts = new System.Collections.Generic.List<string>();
            string[] existingParts = string.IsNullOrWhiteSpace(existing) ? new string[0] : existing.Split(new[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);

            int currentPC = (overridePanelCount >= 0) ? overridePanelCount : _data.PanelCount;

            // SPECIAL LOGIC: For Models 6, 7 and 8 (Geometric/Symmetric), we ALWAYS REGENERATE
            // because the center/direction depends strictly on the PanelCount (or override).
            bool isSymmetricModel = (_data.Model == GeometryModel.Model_6 || _data.Model == GeometryModel.Model_7 || _data.Model == GeometryModel.Model_8);

            // DETECT MANUAL MODE: If existing pattern doesn't match the model default for its size, we treat it as manual.
            string modelDefaultForExistingSize = (overridePanelCount >= 0) ? "" : GenerateDefaultDiagonalPattern("", existingParts.Length);
            bool isManual = (existingParts.Length > 0 && existing.Trim() != modelDefaultForExistingSize.Trim());

            for (int i = 0; i < currentPC; i++)
            {
                if (i < existingParts.Length && !isSymmetricModel)
                {
                    patternParts.Add(existingParts[i]);
                }
                else
                {
                    // If brand new, symmetric, or increasing, use geometric default.
                    double border = currentPC / 2.0;
                    bool diagAscending = false;
                    switch (_data.Model)
                    {
                        case GeometryModel.Model_1:
                        case GeometryModel.Model_2: diagAscending = (i % 2 == 0); break;
                        case GeometryModel.Model_3:
                        case GeometryModel.Model_4: diagAscending = (i % 2 != 0); break;
                        case GeometryModel.Model_5: diagAscending = false; break;
                        case GeometryModel.Model_6: diagAscending = (i < border); break;
                        case GeometryModel.Model_7: diagAscending = true; break;
                        case GeometryModel.Model_8: diagAscending = (i >= border); break;
                    }

                    if (isManual && !isSymmetricModel && i >= existingParts.Length)
                    {
                        // MANUAL MODE: Just repeat the last value for new segments
                        patternParts.Add(existingParts[existingParts.Length - 1]);
                    }
                    else
                    {
                        // NATURAL MODE: Follow the model's geometric defaults
                        patternParts.Add(diagAscending ? "1" : "2");
                    }
                }
            }
            return string.Join(" ", patternParts);
        }

        private void AddLabelAndComboBox(string labelText, ComboBox cmb, string[] items, ref int y, int spacing, Control parent, int xOffset = 10, int labelWidth = 140, int inputWidth = 120)
        {
            Label lbl = new Label() { Text = labelText, Location = new System.Drawing.Point(xOffset, y), Size = new System.Drawing.Size(labelWidth, 20) };
            cmb.Location = new System.Drawing.Point(xOffset + labelWidth, y);
            cmb.Size = new System.Drawing.Size(inputWidth, 20);
            cmb.DropDownStyle = ComboBoxStyle.DropDownList;
            cmb.Items.AddRange(items);
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
            parent.Controls.Add(lbl);
            parent.Controls.Add(cmb);
            y += spacing;
        }

        private void AddLabelAndTextBox(string labelText, TextBox txt, ref int y, int spacing, Control parent, int xOffset = 10, int labelWidth = 140, int inputWidth = 120)
        {
            Label lbl = new Label() { Text = labelText, Location = new System.Drawing.Point(xOffset, y), Size = new System.Drawing.Size(labelWidth, 20) };
            txt.Location = new System.Drawing.Point(xOffset + labelWidth, y);
            txt.Size = new System.Drawing.Size(inputWidth, 20);
            parent.Controls.Add(lbl);
            parent.Controls.Add(txt);
            y += spacing;
        }

        private void UpdatePreview()
        {
            if (_isInitializing || picGeometryPreview == null) return;
            picGeometryPreview.Invalidate();
        }

        private void PicGeometryPreview_Paint(object sender, PaintEventArgs e)
        {
            try
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                int w = picGeometryPreview.Width;
                int h = picGeometryPreview.Height;
                int margin = 30;

                // Get Current Geometry (use InvariantCulture for decimal parsing)
                double.TryParse(txtHeight.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double h1);
                double.TryParse(txtSlopeAngle.Text.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double angle);
                int panels = _data.PanelCount; // CRITICAL: Use data value, not text box, to respect "Update" button
                if (panels < 1) panels = 1;

                bool isScissor = (Math.Abs(angle) > 0.001);
                // bool useAngle = isScissor; // (Implicit)

                // Monocline Truss (Single Slope)
                double trussL = 10000.0;
                double heightStart = h1;
                // Height End always calculated from Angle for Scissor
                double heightEnd = isScissor ? (h1 + Math.Tan(angle * Math.PI / 180.0) * trussL) : h1;

                // Scaling factors
                double viewW = w - 2 * margin;
                double viewH = h - 2 * margin;
                double maxRealH = Math.Max(heightStart, heightEnd);
                if (maxRealH < 100) maxRealH = 1000;

                double scaleX = viewW / trussL;
                double scaleY = viewH / (maxRealH * 1.2);

                float startX = margin;
                float startY = h - margin;

                Pen penChord = new Pen(System.Drawing.Color.Cyan, 2);
                Pen penWeb = new Pen(System.Drawing.Color.LimeGreen, 1);

                // Bottom Chord (Horizontal)
                g.DrawLine(penChord, startX, startY, startX + (float)(trussL * scaleX), startY);

                // Top Chord (Straight line for monocline)
                PointF topStart = new PointF(startX, startY - (float)(heightStart * scaleY));
                PointF topEnd = new PointF(startX + (float)(trussL * scaleX), startY - (float)(heightEnd * scaleY));
                g.DrawLine(penChord, topStart, topEnd);

                // Web Members (with Custom Spacing Support)
                string customSpacingText = txtCustomSpacing.Text.Trim();
                string[] customSpacings = customSpacingText.Split(new char[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);

                // Parse custom spacings if available (with math expression support)
                List<double> spacings = new List<double>();
                bool hasCustomSpacing = false;
                if (customSpacings.Length > 0)
                {
                    foreach (string s in customSpacings)
                    {
                        try
                        {
                            // Simple math expression evaluation (e.g., "2*500")
                            string expr = s.Trim();
                            double val = 0;
                            if (expr.Contains("*"))
                            {
                                string[] parts = expr.Split('*');
                                if (parts.Length == 2 && double.TryParse(parts[0], out double a) && double.TryParse(parts[1], out double b))
                                    val = a * b;
                            }
                            else if (expr.Contains("/"))
                            {
                                string[] parts = expr.Split('/');
                                if (parts.Length == 2 && double.TryParse(parts[0], out double a) && double.TryParse(parts[1], out double b) && b != 0)
                                    val = a / b;
                            }
                            else
                            {
                                double.TryParse(expr, out val);
                            }

                            if (val > 0)
                            {
                                spacings.Add(val);
                                hasCustomSpacing = true;
                            }
                        }
                        catch { }
                    }
                }

                // CRITICAL: If single value provided, apply it to ALL panels
                if (hasCustomSpacing && spacings.Count == 1)
                {
                    // Single value means all panels have this spacing
                    double singleSpacing = spacings[0];
                    spacings.Clear();
                    for (int i = 0; i < panels; i++)
                    {
                        spacings.Add(singleSpacing);
                    }
                }
                // If fewer spacings than panels, repeat last value for remaining panels
                else if (hasCustomSpacing && spacings.Count > 0 && spacings.Count < panels)
                {
                    double lastSpacing = spacings[spacings.Count - 1];
                    while (spacings.Count < panels)
                    {
                        spacings.Add(lastSpacing);
                    }
                }
                else if (!hasCustomSpacing || spacings.Count == 0)
                {
                    // No custom spacing: uniform distribution based on panel count
                    double uniformSpacing = trussL / panels;
                    for (int i = 0; i < panels; i++)
                    {
                        spacings.Add(uniformSpacing);
                    }
                }

                // Calculate positions based on spacings
                List<double> positions = new List<double>();
                positions.Add(0.0); // Start position
                double cumulative = 0.0;
                double totalSpacing = 0.0;
                foreach (double sp in spacings)
                {
                    totalSpacing += sp;
                }

                // Normalize to trussL
                foreach (double sp in spacings)
                {
                    cumulative += (sp / totalSpacing) * trussL;
                    positions.Add(cumulative);
                }

                // Parse Vertical Pattern for preview
                List<int> vPattern = new List<int>();
                for (int k = 0; k < positions.Count; k++) vPattern.Add(1);

                // Apply Double Verts
                HashSet<int> dvIdx = ParseDoubleVerticalIndices(txtDoubleVerticals.Text);
                foreach (int idx in dvIdx) if (idx >= 0 && idx < vPattern.Count) vPattern[idx] = 2;

                // Apply Suppression
                string vPatternText = txtVerticalPattern.Text.Trim();
                string[] vParts = vPatternText.Split(new char[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in vParts)
                {
                    if (int.TryParse(part, out int val))
                    {
                        if (val == 0) for (int k = 0; k < vPattern.Count; k++) vPattern[k] = 0;
                        else if (val == -1) for (int k = 1; k < vPattern.Count - 1; k++) vPattern[k] = 0;
                        else if (val == -2) { if (vPattern.Count > 0) vPattern[0] = 0; if (vPattern.Count > 1) vPattern[vPattern.Count - 1] = 0; }
                        else if (val >= 1) { int targetIdx = val - 1; if (targetIdx >= 0 && targetIdx < vPattern.Count) vPattern[targetIdx] = 0; }
                    }
                }

                string patternText = txtDiagonalPattern.Text.Trim();
                string[] patternParts = patternText.Split(new char[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);

                bool hasVerticals = true;

                for (int i = 0; i < positions.Count; i++)
                {
                    float px = startX + (float)(positions[i] * scaleX);
                    double progress = positions[i] / trussL;
                    double hy = heightStart + (heightEnd - heightStart) * progress;
                    float py = startY - (float)(hy * scaleY);

                    // Draw Vertical (if suppression pattern is not 0)
                    float currentHalfOffset = 0f;
                    int vMode = vPattern[i];
                    if (vMode != 0)
                    {
                        // vMode 2 = Double Vertical
                        bool isDouble = (vMode == 2);

                        if (isDouble)
                        {
                            // Estimate profile width for visual representation
                            string vertProfile = "";
                            if (_data.ProfileSets != null && _data.ProfileSets.Count > 1)
                                vertProfile = _data.ProfileSets[1].Profile;

                            double width = GetProfileWidth(vertProfile);
                            // Ensure visible separation even at small scales (min 2px)
                            currentHalfOffset = Math.Max((float)(width * scaleX / 2.0f), 2.0f);

                            // Draw two lines spread around center (Left and Right)
                            g.DrawLine(penWeb, px - currentHalfOffset, startY, px - currentHalfOffset, py);
                            g.DrawLine(penWeb, px + currentHalfOffset, startY, px + currentHalfOffset, py);
                        }
                        else
                        {
                            // Single line
                            g.DrawLine(penWeb, px, startY, px, py);
                        }
                    }

                    // Draw Diagonal
                    if (i < positions.Count - 1)
                    {
                        string p = (i < patternParts.Length) ? patternParts[i] : (patternParts.Length > 0 ? patternParts[patternParts.Length - 1] : "1");

                        // NODE MEETING LOGIC for PREVIEW
                        int vModeCurrent = vPattern[i];
                        int vModeNext = vPattern[i + 1];

                        float nextPx = startX + (float)(positions[i + 1] * scaleX);

                        double nextProgress = positions[i + 1] / trussL;
                        double nextHy = heightStart + (heightEnd - heightStart) * nextProgress;
                        float nextPy = startY - (float)(nextHy * scaleY);

                        // Calculate offset for next node (i+1)
                        float nextHalfOffset = 0f;
                        if (hasVerticals && vModeNext != 0) // only relevant if next vertical exist
                        {
                            if (vModeNext == 2) // Double Vertical
                            {
                                string vertProfile = "";
                                if (_data.ProfileSets != null && _data.ProfileSets.Count > 1)
                                    vertProfile = _data.ProfileSets[1].Profile;
                                double width = GetProfileWidth(vertProfile);
                                nextHalfOffset = Math.Max((float)(width * scaleX / 2.0f), 2.0f);
                            }
                        }

                        // Final Preview Points: px/nextPx are node centers. 
                        // dStartOffset and dEndOffset must be adjusted relative to centers.
                        float dStartOffset = (float)px;
                        float dEndOffset = (float)nextPx;

                        // Vertical Width for Gap Calculation
                        float vWidthHalf = 0f;
                        if (hasVerticals)
                        {
                            string vProf = "U120"; // Approximation
                            if (_data.ProfileSets != null && _data.ProfileSets.Count > 1) vProf = _data.ProfileSets[1].Profile;
                            vWidthHalf = (float)(GetProfileWidth(vProf) * scaleX / 2.0);
                        }

                        // gStart/gEnd in PREVIEW units
                        // Pattern 0: 5mm. 
                        // Pattern 1: vWidthHalf + pg.
                        // Pattern 2: (nodeShift + vWidthHalf + pg) = (vWidthHalf * 2 + pg).
                        float pg = (float)(10.0 * scaleX);
                        float pgStart = (vModeCurrent == 0) ? (float)(5.0 * scaleX) : ((vModeCurrent == 2 ? (currentHalfOffset * 2.0f) : vWidthHalf) + pg);
                        float pgEnd = (vModeNext == 0) ? (float)(5.0 * scaleX) : ((vModeNext == 2 ? (nextHalfOffset * 2.0f) : vWidthHalf) + pg);

                        dStartOffset = px + pgStart;
                        dEndOffset = nextPx - pgEnd;

                        if (p == "1") // Ascending
                            g.DrawLine(penWeb, dStartOffset, startY, dEndOffset, nextPy);
                        else if (p == "2") // Descending
                            g.DrawLine(penWeb, dStartOffset, py, dEndOffset, startY);
                        else if (p.ToUpper() == "X")
                        {
                            g.DrawLine(penWeb, dStartOffset, startY, dEndOffset, nextPy);
                            g.DrawLine(penWeb, dStartOffset, py, dEndOffset, startY);
                        }
                    }
                }
            }
            catch { }
        }

        private void SelectorButton_Click(object sender, EventArgs e)
        {
            Button btn = sender as Button;
            TextBox txt = btn.Tag as TextBox;
            if (txt == null) return;

            try
            {
                bool isMaterial = txt.Name.Contains("Material");

                // Suspend TopMost to prevent Z-Order deadlocks with modal dialogs
                this.TopMost = false;

                using (CatalogForm form = new CatalogForm(isMaterial))
                {
                    // Pass 'this' as owner to ensure modal behavior
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        txt.Text = form.SelectedItem;
                        UpdateDataFromForm(); // Sincroniza com os dados internos do aplicativo
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Erro ao abrir seletor: " + ex.Message);
            }
            finally
            {
                // Restore TopMost
                this.TopMost = true;
            }
        }

        private System.Windows.Forms.TextBox txtHeight;
        private System.Windows.Forms.TextBox txtPanelCount;
        private System.Windows.Forms.ComboBox cmbAlignment;
        private System.Windows.Forms.ComboBox cmbVerticalAlignment;
        private System.Windows.Forms.TextBox txtStartOffset;
        private System.Windows.Forms.TextBox txtEndOffset;
        private System.Windows.Forms.TextBox txtVerticalEndOffset;
        private System.Windows.Forms.TextBox txtDiagonalEndOffset;
        private System.Windows.Forms.TextBox txtVerticalPattern;

        private System.Windows.Forms.TabControl tabMain;
        private System.Windows.Forms.TabPage tabDimensions;
        private System.Windows.Forms.TabPage tabParts;
        private System.Windows.Forms.TabPage tabConnections;
        private System.Windows.Forms.TabPage tabHelp;
        private System.Windows.Forms.Button btnCheckUpdates;
        private System.Windows.Forms.Label lblVersionInfo;

        private System.Windows.Forms.TextBox txtSlopeAngle;
        private System.Windows.Forms.TextBox txtDiagonalPattern;
        private System.Windows.Forms.TextBox txtDoubleVerticals;
        private System.Windows.Forms.TextBox txtCustomSpacing;
        private System.Windows.Forms.RadioButton rdoTypeFlat;
        private System.Windows.Forms.RadioButton rdoTypeScissor;

        // Banzos (Parts Tab)
        private System.Windows.Forms.CheckBox chkTopChord;
        private System.Windows.Forms.TextBox txtTopChordProfile;
        private System.Windows.Forms.TextBox txtTopChordPrefix;
        private System.Windows.Forms.TextBox txtTopChordStartNo;
        private System.Windows.Forms.TextBox txtTopChordMaterial;
        private System.Windows.Forms.TextBox txtTopChordName;
        private System.Windows.Forms.TextBox txtTopChordClass;
        private System.Windows.Forms.Button btnSelTopChordProfile;
        private System.Windows.Forms.Button btnSelTopChordMaterial;

        private System.Windows.Forms.CheckBox chkBottomChord;
        private System.Windows.Forms.TextBox txtBottomChordProfile;
        private System.Windows.Forms.TextBox txtBottomChordPrefix;
        private System.Windows.Forms.TextBox txtBottomChordStartNo;
        private System.Windows.Forms.TextBox txtBottomChordMaterial;
        private System.Windows.Forms.TextBox txtBottomChordName;
        private System.Windows.Forms.TextBox txtBottomChordClass;
        private System.Windows.Forms.Button btnSelBottomChordProfile;
        private System.Windows.Forms.Button btnSelBottomChordMaterial;

        // Sets de Perfil 1-7 (Parts Tab)
        private System.Windows.Forms.CheckBox[] chkProfiles = new CheckBox[7];
        private System.Windows.Forms.TextBox[] txtSetProfiles = new TextBox[7];
        private System.Windows.Forms.TextBox[] txtSetPrefixes = new TextBox[7];
        private System.Windows.Forms.TextBox[] txtSetStartNos = new TextBox[7];
        private System.Windows.Forms.TextBox[] txtSetNames = new TextBox[7];
        private System.Windows.Forms.TextBox[] txtSetMaterials = new TextBox[7];
        private System.Windows.Forms.TextBox[] txtSetClasses = new TextBox[7];
        private System.Windows.Forms.Button[] btnSetProfiles = new Button[7];
        private System.Windows.Forms.Button[] btnSetMaterials = new Button[7];

        // Grupos de Alma (Parts Tab)
        private System.Windows.Forms.TextBox[] txtWebIndices = new TextBox[3]; // Diagonals, Verticals 1, Verticals 2
        private System.Windows.Forms.ComboBox[] cmbWebTwins = new ComboBox[3];
        private System.Windows.Forms.ComboBox[] cmbWebTwinTypes = new ComboBox[3];
        private System.Windows.Forms.TextBox[] txtWebClearances = new TextBox[3];

        private System.Windows.Forms.Button btnCreate;
        private System.Windows.Forms.Button btnModify;
        private System.Windows.Forms.Button btnReposition;
        private System.Windows.Forms.Button btnGet;
        private System.Windows.Forms.Button btnClose;

        // Tekla Toolbar Fields
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.Button btnLoad;
        private System.Windows.Forms.ComboBox cmbSettings;
        private System.Windows.Forms.Button btnHelp;
        private System.Windows.Forms.Button btnSaveAs;
        private System.Windows.Forms.TextBox txtSaveAs;
        private System.Windows.Forms.Button btnChooseTemplate;
        private System.Windows.Forms.Label lblModelStatus;
        private System.Windows.Forms.PictureBox picGeometryPreview;

        private void btnChooseTemplate_Click(object sender, EventArgs e)
        {
            // Check for manual modifications
            string currentDefault = GenerateDefaultDiagonalPattern();
            if (txtDiagonalPattern.Text.Trim() != currentDefault.Trim() && !string.IsNullOrEmpty(txtDiagonalPattern.Text))
            {
                if (MessageBox.Show(this, PluginLocalizer.IsPortuguese ? "AtenÃ§Ã£o: A configuraÃ§Ã£o manual das diagonais serÃ¡ perdida ao trocar o modelo.\nDeseja continuar?" : "Attention: Manual diagonal configuration will be lost when changing the model.\nDo you want to continue?",
                    PluginLocalizer.IsPortuguese ? "Confirmar Troca de Modelo" : "Confirm Model Change", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }
            }

            GeometryModel currentModel = _data.Model;

            // Suspend TopMost to prevent Z-Order deadlocks
            this.TopMost = false;

            try
            {
                using (ModelSelectorForm selector = new ModelSelectorForm(currentModel))
                {
                    if (selector.ShowDialog(this) == DialogResult.OK)
                    {
                        _isProgrammaticChange = true;
                        try
                        {
                            _data.Model = selector.SelectedModel;
                            // Reset patterns to new model default
                            txtDiagonalPattern.Text = GenerateDefaultDiagonalPattern("");
                            txtVerticalPattern.Text = GenerateDefaultVerticalPattern("");
                            lblModelStatus.Text = GetModelName(_data.Model);
                            lblModelStatus.ForeColor = System.Drawing.Color.Black;
                        }
                        finally
                        {
                            _isProgrammaticChange = false;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Erro ao abrir seletor de modelos:\n\n" + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.TopMost = true;
            }
        }

        private void MarkAsCustom()
        {
            if (_isInitializing || _isProgrammaticChange) return;
            if (lblModelStatus != null)
            {
                lblModelStatus.Text = PluginLocalizer.IsPortuguese ? "Customizado" : "Customized";
                lblModelStatus.ForeColor = System.Drawing.Color.Orange;
            }
        }

        private string GetModelName(GeometryModel model)
        {
            return model.ToString().Replace("_", " ");
        }

        private string ResolveIdConflicts(string currentTrussId, TSM.ModelObject referenceObject)
        {
            try
            {
                // 1. Encontra TODAS as peÃ§as com este ID
                TSM.Model model = new TSM.Model();
                TSM.ModelObjectSelector selector = model.GetModelObjectSelector();

                // OtimizaÃ§Ã£o: Se possÃ­vel, use filtros de UDA se o Tekla suportar na busca
                TSM.ModelObjectEnumerator allObjects = selector.GetAllObjectsWithType(TSM.ModelObject.ModelObjectEnum.BEAM);

                List<TSM.Part> parts = new List<TSM.Part>();
                while (allObjects.MoveNext())
                {
                    if (allObjects.Current is TSM.Part p)
                    {
                        string id = "";
                        p.GetUserProperty("FC_TRUSS_ID", ref id);
                        if (id == currentTrussId)
                        {
                            parts.Add(p);
                        }
                    }
                }

                if (parts.Count < 2) return currentTrussId;

                // 2. Agrupamento Espacial (Clustering Simples)
                List<List<TSM.Part>> clusters = new List<List<TSM.Part>>();

                foreach (var part in parts)
                {
                    bool addedToCluster = false;
                    TSG.Point center = GetPartCenter(part);

                    foreach (var cluster in clusters)
                    {
                        foreach (var clusterPart in cluster)
                        {
                            // Clustering distance (50m) para garantir que toda a treliÃ§a seja um Ãºnico grupo
                            if (TSG.Distance.PointToPoint(center, GetPartCenter(clusterPart)) < 50000.0)
                            {
                                cluster.Add(part);
                                addedToCluster = true;
                                break;
                            }
                        }
                        if (addedToCluster) break;
                    }

                    if (!addedToCluster)
                    {
                        clusters.Add(new List<TSM.Part> { part });
                    }
                }

                // 3. Se houver mais de 1 cluster, temos conflito!
                // Significa que a mesma TrussID existe em locais diferentes (ex: CÃ³pia manual)
                if (clusters.Count > 1)
                {
                    List<TSM.Part> myCluster = null;

                    foreach (var cluster in clusters)
                    {
                        foreach (var p in cluster)
                        {
                            if (p.Identifier.ID == referenceObject.Identifier.ID)
                            {
                                myCluster = cluster;
                                break;
                            }
                        }
                        if (myCluster != null) break;
                    }

                    if (myCluster != null)
                    {
                        string newId = Guid.NewGuid().ToString();

                        foreach (var part in myCluster)
                        {
                            part.SetUserProperty("FC_TRUSS_ID", newId);
                        }

                        foreach (var part in myCluster) part.Modify();
                        model.CommitChanges();

                        return newId;
                    }
                }

                return currentTrussId;
            }
            catch
            {
                return currentTrussId;
            }
        }

        private TSG.Point GetPartCenter(TSM.Part part)
        {
            try
            {
                if (part is TSM.Beam beam)
                {
                    return new TSG.Point(
                        (beam.StartPoint.X + beam.EndPoint.X) / 2.0,
                        (beam.StartPoint.Y + beam.EndPoint.Y) / 2.0,
                        (beam.StartPoint.Z + beam.EndPoint.Z) / 2.0);
                }

                // Fallback para outros tipos de peÃ§as (lento mas garantido)
                TSM.Solid solid = part.GetSolid();
                if (solid == null) return new TSG.Point(0, 0, 0);

                return new TSG.Point((solid.MinimumPoint.X + solid.MaximumPoint.X) / 2.0,
                                     (solid.MinimumPoint.Y + solid.MaximumPoint.Y) / 2.0,
                                     (solid.MinimumPoint.Z + solid.MaximumPoint.Z) / 2.0);
            }
            catch { return new TSG.Point(0, 0, 0); }
        }

        /// <summary>
        /// Helper to parse double vertical indices for Preview
        /// </summary>
        private HashSet<int> ParseDoubleVerticalIndices(string pattern)
        {
            var indices = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(pattern)) return indices;

            var parts = pattern.Split(new[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                if (int.TryParse(part, out int idx) && idx >= 1)
                {
                    indices.Add(idx - 1);
                }
            }
            return indices;
        }

        /// <summary>
        /// Helper to estimate profile width for Preview
        /// </summary>
        private double GetProfileWidth(string profileString)
        {
            if (string.IsNullOrWhiteSpace(profileString)) return 100.0;

            profileString = profileString.Trim().ToUpper();
            if (profileString.StartsWith("HEA") || profileString.StartsWith("HEB") ||
                profileString.StartsWith("HEM") || profileString.StartsWith("IPE"))
            {
                string numPart = profileString.Substring(3);
                if (double.TryParse(numPart, out double val)) return val;
            }

            var parts = profileString.Split(new[] { 'X', 'x', '*' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                string widthPart = parts[1].Trim();
                if (double.TryParse(widthPart.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double w))
                {
                    return w;
                }
            }
            return 100.0;
        }

    }
}
