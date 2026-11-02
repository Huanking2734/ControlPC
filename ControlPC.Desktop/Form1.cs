
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ControlPC.Desktop
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();

            Text = "ControlPC";
            Size = new Size(800, 500);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(16, 24, 32);

            Label titulo = new Label();
            titulo.Text = "ControlPC";
            titulo.ForeColor = Color.White;
            titulo.Font = new Font("Arial", 24, FontStyle.Bold);
            titulo.Location = new Point(30, 25);
            titulo.AutoSize = true;

            Label estado = new Label();
            estado.Text = "Estado del agente: Esperando conexion";
            estado.ForeColor = Color.LightGreen;
            estado.Font = new Font("Arial", 12);
            estado.Location = new Point(35, 100);
            estado.AutoSize = true;

            Button botonQR = new Button();
            botonQR.Text = "Generar codigo QR";
            botonQR.Location = new Point(35, 160);
            botonQR.Size = new Size(200, 45);

            botonQR.Click += (sender, e) =>
            {
                MessageBox.Show(
                    "Proximamente mostraremos aqui el codigo QR.",
                    "ControlPC"
                );
            };

            Controls.Add(titulo);
            Controls.Add(estado);
            Controls.Add(botonQR);
        }
    }
}
