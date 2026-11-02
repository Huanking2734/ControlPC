
using System;
using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using QRCoder;
using ControlPC.Desktop.Servicios;

namespace ControlPC.Desktop
{
    public partial class Form1 : Form
    {
        private PictureBox imagenQR;
        private Label estado;
        private Label vencimiento;
        private readonly ConexionAgente conexion = new ConexionAgente();

        public Form1()
        {
            InitializeComponent();

            Text = "ControlPC";
            Size = new Size(800, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(16, 24, 32);

            Label titulo = new Label();
            titulo.Text = "ControlPC";
            titulo.ForeColor = Color.White;
            titulo.Font = new Font("Arial", 24, FontStyle.Bold);
            titulo.Location = new Point(30, 25);
            titulo.AutoSize = true;

            estado = new Label();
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
                    botonQR.Enabled = false;
                    estado.Text = "Generando codigo...";
                    vencimiento!.Text = "";

                    string respuesta = await conexion.GenerarCodigoQR();

                    using JsonDocument documento = JsonDocument.Parse(respuesta);
                    string? codigo = documento.RootElement
    .GetProperty("codigo").GetString();

if (string.IsNullOrWhiteSpace(codigo))
{
    throw new Exception("El agente no devolvio un codigo valido.");
}

                    int segundos = documento.RootElement
                        .GetProperty("venceEnSegundos").GetInt32();

                    string ip = "192.168.1.8";

                    string contenidoQR = JsonSerializer.Serialize(new
                    {
                        direccion = "https://" + ip + ":5055",
                        codigo = codigo
                    });

                    using QRCodeGenerator generador = new QRCodeGenerator();
                    using QRCodeData datos = generador.CreateQrCode(
                        contenidoQR,
                        QRCodeGenerator.ECCLevel.Q
                    );

                    using QRCode qr = new QRCode(datos);
                    using Bitmap imagen = qr.GetGraphic(10);

                    if (imagenQR != null)
{
    imagenQR.Image?.Dispose();
    imagenQR.Image = new Bitmap(imagen);
}

                    estado.Text = "Estado del agente: Conectado";
                    vencimiento.Text = "El codigo vence en " + segundos + " segundos.";
                }
                catch (Exception error)
                {
                    estado.Text = "Error al generar el QR";
                    MessageBox.Show(error.Message, "ControlPC");
                }
                finally
                {
                    botonQR.Enabled = true;
                }
            };

            imagenQR = new PictureBox();
            imagenQR.Location = new Point(300, 120);
            imagenQR.Size = new Size(300, 300);
            imagenQR.SizeMode = PictureBoxSizeMode.Zoom;
            imagenQR.BackColor = Color.White;

            vencimiento = new Label();
            vencimiento.Text = "";
            vencimiento.ForeColor = Color.White;
            vencimiento.Location = new Point(300, 440);
            vencimiento.AutoSize = true;

            Controls.Add(titulo);
            Controls.Add(estado);
            Controls.Add(botonQR);
            Controls.Add(imagenQR);
            Controls.Add(vencimiento);
        }
    }
}
