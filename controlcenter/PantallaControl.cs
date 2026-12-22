using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace controlcenter
{
    public partial class PantallaControl : UserControl
    {
        private TrackBar slider;
        private Label brightnessValueLabel;
        public PantallaControl()
        {
            InitializeComponent();
            SetupUI();
            Load += async (s, e) => await LoadBrightnessAsync();
        }

        private async Task LoadBrightnessAsync()
        {
            slider.Enabled = false;
            brightnessValueLabel.Text = (string)T("loading");

            Task<int?> readTask = Task.Run(() => dosu.System.BrightnessMGMT.GetBrightness());
            Task completedTask = await Task.WhenAny(readTask, Task.Delay(TimeSpan.FromSeconds(5)));
            if (completedTask != readTask)
            {
                brightnessValueLabel.Text = (string)T("unavailable");
                return;
            }

            int? brightness;
            try
            {
                brightness = await readTask;
            }
            catch
            {
                brightness = null;
            }

            if (brightness is >= 0 and <= 100)
            {
                slider.Value = brightness.Value;
                brightnessValueLabel.Text = $"{brightness.Value}%";
                slider.Enabled = true;
            }
            else
            {
                brightnessValueLabel.Text = (string)T("unavailable");
            }
        }

        private void PantallaControl_Load(object sender, EventArgs e)
        {

        }
        private void SetupUI()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.White;

            // Ícono
            PictureBox icono = new PictureBox();
            icono.Image = (Properties.Resources.icons8_illumination_brightness_100); // pon un ícono aquí desde Resources
            icono.Size = new Size(32, 32);
            icono.Location = new Point(20, 20);
            icono.SizeMode = PictureBoxSizeMode.Zoom;

            // Etiqueta
            Label lbl = new Label();
            lbl.Text = (string)T("brightness");
            lbl.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            lbl.AutoSize = true;
            lbl.Location = new Point(60, 25);

            // Slider
            slider = new TrackBar();
            slider.Minimum = 0;
            slider.Maximum = 100;
            slider.Value = 50;
            slider.TickStyle = TickStyle.None;
            slider.Width = 250;
            slider.Location = new Point(20, 70);
            slider.Scroll += (s, e) => {
                Console.WriteLine($"{T("newbrightness")}: {slider.Value}%");
            };

            // Label con el brillo
            brightnessValueLabel = new Label();
            brightnessValueLabel.Text = (string)T("loading");
            brightnessValueLabel.Font = new Font("Segoe UI", 11);
            brightnessValueLabel.AutoSize = true;
            brightnessValueLabel.Location = new Point(285, 70);

            DPKCore.Models.Manifest manifest = new()
            {
                Author = "repoficialx",
                EntryPoint = "controlcenter.exe",
                Name = "Control Center",
                Version = "0.3.1",
                Permissions = ["system.ui"],
                TargetRuntime = "net10.0"
            };

            // Botón establecer el brillo
            Button button = new Button();
            button.Text = $"{T("setbgns")}";
            button.AutoSize = true;
            button.Location = new Point(20, 130);
            button.Click += async (s, e) => {
                button.Enabled = false;
                try
                {
                    int requestedBrightness = slider.Value;
                    await Task.Run(() => dosu.System.BrightnessLaptopMGMT.SetBrightness((byte)requestedBrightness, manifest));
                    brightnessValueLabel.Text = $"{requestedBrightness}%";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, (string)T("err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    button.Enabled = true;
                }
            };
            button.Font = new Font("Segoe UI", 11);


            // Agrega los controles al panel
            this.Controls.Add(icono);
            this.Controls.Add(lbl);
            this.Controls.Add(slider);
            this.Controls.Add(brightnessValueLabel);
            this.Controls.Add(button);
            
            
        }
    }
}
