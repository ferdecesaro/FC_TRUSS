using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;

namespace FC_Truss_Creator
{
    public partial class ModelSelectorForm : Form
    {
        public GeometryModel SelectedModel { get; private set; }
        private FlowLayoutPanel _flowLayoutPanel;

        public ModelSelectorForm(GeometryModel currentModel)
        {
            InitializeComponent();
            SelectedModel = currentModel;
            LoadModels();
        }

        private void InitializeComponent()
        {
            this.Text = "Selecione o Modelo Geométrico";
            this.Size = new Size(650, 400);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            _flowLayoutPanel = new FlowLayoutPanel();
            _flowLayoutPanel.Dock = DockStyle.Fill;
            _flowLayoutPanel.AutoScroll = true;
            _flowLayoutPanel.Padding = new Padding(10);
            this.Controls.Add(_flowLayoutPanel);
        }

        private void LoadModels()
        {
            string resourcesPath = string.Empty;
            try
            {
                string assemblyFolder = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                resourcesPath = Path.Combine(assemblyFolder, "Resources");
                if (!Directory.Exists(resourcesPath))
                {
                    resourcesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources");
                }
            }
            catch
            {
                resourcesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources");
            }

            for (int i = 0; i < 8; i++)
            {
                try
                {
                    int modelIndex = i;
                    string modelName = $"Model_{i + 1}";
                    string imagePath = Path.Combine(resourcesPath, $"FC_Truss_{modelName}.png");

                    Panel panel = new Panel();
                    panel.Size = new Size(140, 100);
                    panel.Margin = new Padding(5);
                    panel.BorderStyle = BorderStyle.FixedSingle;

                    if (i == (int)SelectedModel)
                    {
                        panel.BackColor = Color.LightBlue; // Highlight current
                    }

                    PictureBox pb = new PictureBox();
                    pb.Size = new Size(130, 70);
                    pb.Location = new Point(5, 5);
                    pb.SizeMode = PictureBoxSizeMode.Zoom;

                    if (File.Exists(imagePath))
                    {
                        try
                        {
                            // Use stream and Bitmap constructor to avoid file locking
                            using (FileStream fs = new FileStream(imagePath, FileMode.Open, FileAccess.Read))
                            {
                                pb.Image = new Bitmap(fs);
                            }
                        }
                        catch { /* Image load error, skip */ }
                    }

                    Label lbl = new Label();
                    lbl.Text = modelName;
                    lbl.TextAlign = ContentAlignment.MiddleCenter;
                    lbl.Location = new Point(5, 80);
                    lbl.Size = new Size(130, 15);

                    // Event Handlers for Selection
                    EventHandler selectHandler = (s, e) =>
                    {
                        SelectedModel = (GeometryModel)modelIndex;
                        this.DialogResult = DialogResult.OK;
                        this.Close();
                    };

                    pb.Click += selectHandler;
                    lbl.Click += selectHandler;
                    panel.Click += selectHandler;

                    panel.Controls.Add(pb);
                    panel.Controls.Add(lbl);
                    _flowLayoutPanel.Controls.Add(panel);
                }
                catch { /* Skip individual failures to keep form running */ }
            }
        }
    }
}
