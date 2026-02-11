using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Linq;
using System.IO;

namespace FC_Truss_Creator
{
    public class RegistrationForm : Form
    {
        private TextBox txtNome;
        private TextBox txtEmail;
        private TextBox txtTelefone;
        private Button btnAtivar;
        private Label lblStatus;

        public RegistrationForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "Registro de Trial - FC_Truss_2025.1.0";
            this.Size = new Size(400, 450);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(30, 30, 30);
            this.ForeColor = Color.White;

            // Set Form Icon from logo.png (Check multiple locations)
            try
            {
                string[] possiblePaths = new string[] {
                    "Resources/FC_Logo.png",
                    "FC_Logo.png",
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "FC_Logo.png"),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FC_Logo.png"),
                    Path.Combine(Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory).FullName, "Resources", "FC_Logo.png"),
                    Path.Combine(Directory.GetParent(Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory).FullName).FullName, "Resources", "FC_Logo.png")
                };

                foreach (var path in possiblePaths)
                {
                    if (File.Exists(path))
                    {
                        using (Bitmap bmp = new Bitmap(path))
                        {
                            this.Icon = Icon.FromHandle(bmp.GetHicon());
                        }
                        break;
                    }
                }
            }
            catch { }
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            Label lblTitle = new Label
            {
                Text = "Ative seu Trial de 7 Dias",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 174, 219),
                Location = new Point(20, 20),
                Size = new Size(360, 40),
                TextAlign = ContentAlignment.MiddleCenter
            };

            Label lblDesc = new Label
            {
                Text = "Para começar, informe seus dados abaixo:",
                Font = new Font("Segoe UI", 10),
                Location = new Point(20, 70),
                Size = new Size(360, 30),
                TextAlign = ContentAlignment.MiddleCenter
            };

            txtNome = CreateInput("Nome Completo", 120);
            txtEmail = CreateInput("E-mail", 180);
            txtTelefone = CreateInput("Telefone (WhatsApp)", 240);

            btnAtivar = new Button
            {
                Text = "ATIVAR TRIAL GRATUITO",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                Location = new Point(50, 310),
                Size = new Size(300, 45),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 174, 219),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            btnAtivar.FlatAppearance.BorderSize = 0;
            btnAtivar.Click += BtnAtivar_Click;

            lblStatus = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9),
                Location = new Point(20, 370),
                Size = new Size(360, 30),
                TextAlign = ContentAlignment.MiddleCenter
            };

            this.Controls.Add(lblTitle);
            this.Controls.Add(lblDesc);
            this.Controls.Add(btnAtivar);
            this.Controls.Add(lblStatus);
        }

        private TextBox CreateInput(string placeholder, int y)
        {
            Label lbl = new Label
            {
                Text = placeholder,
                Font = new Font("Segoe UI", 9),
                Location = new Point(50, y),
                Size = new Size(300, 20)
            };
            TextBox txt = new TextBox
            {
                Location = new Point(50, y + 20),
                Size = new Size(300, 30),
                BackColor = Color.FromArgb(45, 45, 45),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10)
            };
            this.Controls.Add(lbl);
            this.Controls.Add(txt);

            // Special handling for phone to allow only digits
            if (placeholder.Contains("Telefone"))
            {
                txt.KeyPress += (s, e) =>
                {
                    if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    {
                        e.Handled = true;
                    }
                };
            }

            return txt;
        }

        private async void BtnAtivar_Click(object sender, EventArgs e)
        {
            string nome = txtNome.Text.Trim();
            string email = txtEmail.Text.Trim();
            string telefone = txtTelefone.Text.Trim();

            if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(telefone))
            {
                ShowError("Por favor, preencha todos os campos.");
                return;
            }

            // 1. Name Validation (at least two words)
            if (!nome.Contains(" ") || nome.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length < 2)
            {
                ShowError("Por favor, digite seu nome e sobrenome.");
                return;
            }

            // 2. Email Validation
            string emailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
            if (!Regex.IsMatch(email, emailPattern))
            {
                ShowError("Por favor, insira um e-mail válido.");
                return;
            }

            // 3. Phone Validation (only digits handled by KeyPress, but check length/content)
            if (telefone.Length < 8 || !telefone.All(char.IsDigit))
            {
                ShowError("Por favor, insira um telefone válido (apenas números).");
                return;
            }

            btnAtivar.Enabled = false;
            btnAtivar.Text = "PROCESSANDO...";
            lblStatus.Text = "Registrando hardware e trial...";

            try
            {
                await LicenseManager.Initialize();
                bool success = await LicenseManager.RegisterUserAsync(txtNome.Text, txtEmail.Text, txtTelefone.Text);

                if (success)
                {
                    MessageBox.Show("Trial ativado com sucesso! Você tem 7 dias de acesso.", "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    lblStatus.Text = "Erro ao registrar. Tente novamente.";
                    lblStatus.ForeColor = Color.Salmon;
                    btnAtivar.Enabled = true;
                    btnAtivar.Text = "ATIVAR TRIAL GRATUITO";
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "ERRO: " + ex.Message;
                lblStatus.ForeColor = Color.Salmon;
                MessageBox.Show("Erro de conexão ou banco: " + ex.Message + "\n\n" + (ex.InnerException?.Message ?? ""), "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnAtivar.Enabled = true;
                btnAtivar.Text = "ATIVAR TRIAL GRATUITO";
            }
        }

        private void ShowError(string msg)
        {
            lblStatus.Text = msg;
            lblStatus.ForeColor = Color.Salmon;
        }
    }
}
