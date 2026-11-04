using System;
using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using QRCoder;
using ControlPC.Desktop.Servicios;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Net;

namespace ControlPC.Desktop
{
    
    public partial class Form1 : Form
    {
        private PictureBox imagenQR;
        private Label estado;
        private Label vencimiento;

        private readonly ConexionAgente conexion = new ConexionAgente();

        private System.Windows.Forms.Timer monitorVentana;
        private bool enviandoVentana = false;
        private NotifyIcon iconoBandeja;
private bool salirDeControlPC = false;
        

        // Funciones de Windows para detectar la ventana activa
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetWindowText(
            IntPtr ventana, System.Text.StringBuilder texto, int cantidad);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(
            IntPtr ventana, out uint procesoId);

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

                    string ip = ObtenerIPLocal();
string huella = ObtenerHuellaCertificado();

string contenidoQR = JsonSerializer.Serialize(new
{
    direccion = "https://" + ip + ":5055",
    codigo = codigo,
    huella = huella
});


                    using QRCodeGenerator generador = new QRCodeGenerator();

                    using QRCodeData datos = generador.CreateQrCode(
                        contenidoQR,
                        QRCodeGenerator.ECCLevel.Q
                    );

                    using QRCode qr = new QRCode(datos);
                    using Bitmap imagen = qr.GetGraphic(10);

                    imagenQR?.Image?.Dispose();
                    imagenQR.Image = new Bitmap(imagen);

                    estado.Text = "Estado del agente: Conectado";
                    vencimiento.Text = "El codigo vence en " + segundos + " segundos.";
                }
                catch (Exception error)
{
    estado.Text = "Error al generar el QR";

    MessageBox.Show(
        error.ToString(),
        "Error detallado de ControlPC",
        MessageBoxButtons.OK,
        MessageBoxIcon.Error
    );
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

            // Iniciar el detector de ventanas cada 2 segundos
            monitorVentana = new System.Windows.Forms.Timer();
            monitorVentana.Interval = 2000;
            monitorVentana.Tick += async (sender, e) =>
            {
                await DetectarVentanaActiva();
            };

            monitorVentana.Start();
            // Icono de ControlPC en la bandeja del sistema
ContextMenuStrip menuBandeja = new ContextMenuStrip();

ToolStripMenuItem abrir = new ToolStripMenuItem("Abrir ControlPC");
abrir.Click += (sender, e) =>
{
    MostrarVentana();
};

ToolStripMenuItem salir = new ToolStripMenuItem("Salir de ControlPC");
salir.Click += (sender, e) =>
{
    salirDeControlPC = true;
    Close();
};

menuBandeja.Items.Add(abrir);
menuBandeja.Items.Add(salir);

iconoBandeja = new NotifyIcon();
iconoBandeja.Icon = SystemIcons.Application;
iconoBandeja.Text = "ControlPC";
iconoBandeja.ContextMenuStrip = menuBandeja;
iconoBandeja.Visible = true;

iconoBandeja.DoubleClick += (sender, e) =>
{
    MostrarVentana();
};
        }
        
private void MostrarVentana()
{
    Show();
    WindowState = FormWindowState.Normal;
    Activate();
}
        private async Task DetectarVentanaActiva()
        {
            if (enviandoVentana)
                return;

            enviandoVentana = true;

            try
            {
                IntPtr ventana = GetForegroundWindow();

                if (ventana == IntPtr.Zero)
                    return;

                uint pid;
                GetWindowThreadProcessId(ventana, out pid);

                if (pid == 0 || pid == (uint)Process.GetCurrentProcess().Id)
                    return;

                System.Text.StringBuilder texto =
                    new System.Text.StringBuilder(512);

                GetWindowText(ventana, texto, texto.Capacity);

                string titulo = texto.ToString();

                if (string.IsNullOrWhiteSpace(titulo))
                    return;

                string nombre;

                using (Process proceso = Process.GetProcessById((int)pid))
                {
                    nombre = proceso.ProcessName + ".exe";
                }

                await conexion.EnviarVentanaActivaAsync(
                    nombre,
                    titulo,
                    (int)pid
                );
            }
            catch
            {
                // Si el agente no responde, se volvera a intentar
                // en el siguiente ciclo.
            }
            finally
            {
                enviandoVentana = false;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
{
    if (!salirDeControlPC)
    {
        e.Cancel = true;
        Hide();
        return;
    }

    base.OnFormClosing(e);
}

protected override void OnFormClosed(FormClosedEventArgs e)
{
    monitorVentana.Stop();
    monitorVentana.Dispose();

    imagenQR.Image?.Dispose();

    iconoBandeja.Visible = false;
    iconoBandeja.Dispose();

        base.OnFormClosed(e);
}

private string ObtenerIPLocal()
{
    foreach (NetworkInterface interfaz in NetworkInterface.GetAllNetworkInterfaces())
    {
        if (interfaz.OperationalStatus != OperationalStatus.Up)
            continue;

        var propiedades = interfaz.GetIPProperties();

        if (!propiedades.GatewayAddresses.Any(g =>
            g.Address.AddressFamily == AddressFamily.InterNetwork))
            continue;

        foreach (var direccion in propiedades.UnicastAddresses)
        {
            if (direccion.Address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(direccion.Address))
            {
                return direccion.Address.ToString();
            }
        }
    }

    throw new Exception("No se encontró una IP local válida.");
}

private string ObtenerHuellaCertificado()
{
    string ruta = @"C:\ProgramData\ControlPC\controlpc-public.cer";

    if (!File.Exists(ruta))
        throw new Exception("No se encontró el certificado público del Agente.");

    using var certificado = X509CertificateLoader.LoadCertificateFromFile(ruta);

    return certificado.GetCertHashString(
        System.Security.Cryptography.HashAlgorithmName.SHA256
    );
}
}
}