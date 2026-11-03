using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ControlPC.Desktop.Servicios
{
    public class ConexionAgente
    {
        private readonly HttpClient cliente;

        public ConexionAgente()
        {
            string certificado = @"C:\ProgramData\ControlPC\controlpc-public.cer";

            var handler = new HttpClientHandler();

            handler.ServerCertificateCustomValidationCallback =
                (mensaje, cert, cadena, errores) =>
                {
                    if (cert == null)
                        return false;

                    using var certificadoLocal =
                        X509CertificateLoader.LoadCertificateFromFile(certificado);

                    return cert.GetCertHashString() ==
                        certificadoLocal.GetCertHashString();
                        
                };

            cliente = new HttpClient(handler);
            cliente.BaseAddress = new Uri("https://127.0.0.1:5055/");
            cliente.Timeout = TimeSpan.FromSeconds(10);
            
        }

        private void ConfigurarToken()
        {
            string rutaToken = @"C:\ProgramData\ControlPC\api-token.txt";
            string token = File.ReadAllText(rutaToken).Trim();

            cliente.DefaultRequestHeaders.Remove("X-ControlPC-Token");
            cliente.DefaultRequestHeaders.Add("X-ControlPC-Token", token);
        }

        public async Task<string> GenerarCodigoQR()
        {
            ConfigurarToken();

            HttpResponseMessage respuesta =
                await cliente.PostAsync("api/emparejamiento/generar", null);

            respuesta.EnsureSuccessStatusCode();

            return await respuesta.Content.ReadAsStringAsync();
        }
        

        public async Task EnviarVentanaActivaAsync(
            string nombre, string titulo, int pid)
        {
            ConfigurarToken();

            var datos = new
            {
                Nombre = nombre,
                Titulo = titulo,
                Pid = pid
            };

            string json = JsonSerializer.Serialize(datos);

            using var contenido = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"
            );

            HttpResponseMessage respuesta =
                await cliente.PostAsync("api/ventana-activa", contenido);

            respuesta.EnsureSuccessStatusCode();
            
        }
        
    }
    
}