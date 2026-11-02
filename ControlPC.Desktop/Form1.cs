
using System;
using System.Drawing;
using System.Windows.Forms;
using ControlPC.Desktop.Servicios;
using System.Text.Json;

namespace ControlPC.Desktop
{
    public partial class Form1 : Form
    {
        private readonly ConexionAgente conexion = new ConexionAgente();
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

           botonQR.Click += async (sender, e) =>
{
    try
    {
        string respuesta = await conexion.GenerarCodigoQR();

        using JsonDocument documento = JsonDocument.Parse(respuesta);

        string codigo = documento.RootElement
            .GetProperty("codigo").GetString() ?? "";

        MessageBox.Show(
            "Código temporal generado:\n\n" + codigo +
            "\n\nVence en 120 segundos.",
            "ControlPC"
        );
    }
    catch (Exception error)
    {
        MessageBox.Show(
            "No se pudo conectar con el agente:\n\n" + error.Message,
            "Error de conexión"
        );
    }
};

            Controls.Add(titulo);
            Controls.Add(estado);
            Controls.Add(botonQR);
        }
    }
    
}
