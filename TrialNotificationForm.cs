using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;

namespace FC_Truss_Creator
{
    public class TrialNotificationForm : Form
    {
        private int _daysRemaining;
        private bool _isExpired;
        private string _licenseType;
        private string _acquireUrl = "https://api.whatsapp.com/send/?phone=54981313316&text=Ol%C3%A1+Fernando%21+%0AQuero+adquirir+o+plugin+FC+Truss+Creator%21&type=phone_number&app_absent=0";
        private string _renewUrl = "https://api.whatsapp.com/send/?phone=54981313316&text=Ol%C3%A1+Fernando%21+%0AQuero+renovar+o+plugin+FC+Truss+Creator%21&type=phone_number&app_absent=0";

        public TrialNotificationForm(int daysRemaining, bool isExpired = false, string licenseType = "trial")
        {
            _daysRemaining = daysRemaining;
            _isExpired = isExpired;
            _licenseType = licenseType?.ToLower() ?? "trial";
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            string titlePrefix = (_licenseType == "trial") ? "Trial" : "Assinatura";
            this.Text = _isExpired ? "Licença Expirada" : $"FC_Truss_2025.1.0 ({titlePrefix})";

            this.Size = new Size(350, 220);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;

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
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(41, 44, 51);
            this.ForeColor = Color.White;

            string message;
            if (_isExpired)
            {
                message = $"Sua licença {(_licenseType == "trial" ? "Trial" : "de Assinatura")} expirou.\n\nEntre em contato para renovar o acesso.";
            }
            else
            {
                message = $"Sua licença {(_licenseType == "trial" ? "Trial" : "de Assinatura")} está ativa.\n\nFaltam {(_daysRemaining == 1 ? "1 dia" : _daysRemaining + " dias")} para expirar.";
            }

            Label lblMessage = new Label
            {
                Text = message,
                Location = new Point(20, 20),
                Size = new Size(310, 80),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = _isExpired ? Color.Salmon : Color.Cyan
            };

            string buyButtonText = (_licenseType == "trial") ? "ADQUIRIR" : "RENOVAR";

            if (!_isExpired)
            {
                Button btnContinue = new Button
                {
                    Text = "CONTINUAR",
                    Location = new Point(30, 110),
                    Size = new Size(130, 45),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(0, 122, 204),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9, FontStyle.Bold),
                    DialogResult = DialogResult.OK
                };
                this.Controls.Add(btnContinue);
                this.AcceptButton = btnContinue;

                Button btnBuy = new Button
                {
                    Text = buyButtonText,
                    Location = new Point(180, 110),
                    Size = new Size(130, 45),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(39, 174, 96),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9, FontStyle.Bold)
                };
                btnBuy.Click += (s, e) => OpenPurchaseLink();
                this.Controls.Add(btnBuy);
            }
            else
            {
                Button btnBuyCentered = new Button
                {
                    Text = buyButtonText,
                    Location = new Point(110, 110), // Centered
                    Size = new Size(130, 45),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(39, 174, 96),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9, FontStyle.Bold)
                };
                btnBuyCentered.Click += (s, e) => OpenPurchaseLink();
                this.Controls.Add(btnBuyCentered);
            }

            this.Controls.Add(lblMessage);
        }

        private void OpenPurchaseLink()
        {
            try
            {
                string url = (_licenseType == "trial") ? _acquireUrl : _renewUrl;
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao abrir o navegador: " + ex.Message);
            }
        }
    }
}
