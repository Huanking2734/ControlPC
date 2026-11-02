
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ControlPC.Agent
{
    public class DispositivosAutorizados
    {
        private class Dispositivo
        {
            public string Id { get; set; } = "";
            public string Nombre { get; set; } = "";
            public string TokenHash { get; set; } = "";
            public string FechaRegistro { get; set; } = "";
        }

        private readonly string archivo;
        private readonly object bloqueo = new object();

        public DispositivosAutorizados(string carpeta)
        {
            Directory.CreateDirectory(carpeta);
            archivo = Path.Combine(carpeta, "dispositivos.json");
        }

        private List<Dispositivo> Cargar()
        {
            if (!File.Exists(archivo))
                return new List<Dispositivo>();

            return JsonSerializer.Deserialize<List<Dispositivo>>(
                File.ReadAllText(archivo)
            ) ?? new List<Dispositivo>();
        }

        private void Guardar(List<Dispositivo> dispositivos)
        {
            string temporal = archivo + ".tmp";

            File.WriteAllText(
                temporal,
                JsonSerializer.Serialize(
                    dispositivos,
                    new JsonSerializerOptions { WriteIndented = true }
                )
            );

            File.Move(temporal, archivo, true);
        }

        // Registra un unico celular por PC
        public (string id, string token) Registrar(string nombre)
        {
            lock (bloqueo)
            {
                var dispositivos = Cargar();

                if (dispositivos.Count > 0)
                    throw new InvalidOperationException(
                        "Esta PC ya tiene un celular autorizado."
                    );

                string id = Guid.NewGuid().ToString();

                string token = Convert.ToBase64String(
                    RandomNumberGenerator.GetBytes(32)
                );

                string hash = Convert.ToBase64String(
                    SHA256.HashData(Encoding.UTF8.GetBytes(token))
                );

                dispositivos.Add(new Dispositivo
                {
                    Id = id,
                    Nombre = nombre,
                    TokenHash = hash,
                    FechaRegistro = DateTime.UtcNow.ToString("o")
                });

                Guardar(dispositivos);

                return (id, token);
            }
        }

        // Comprueba las credenciales del celular
        public bool Validar(string token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > 200)
                return false;

            string hash = Convert.ToBase64String(
                SHA256.HashData(Encoding.UTF8.GetBytes(token))
            );

            lock (bloqueo)
            {
                return Cargar().Any(dispositivo =>
                {
                    try
                    {
                        byte[] hashGuardado =
                            Convert.FromBase64String(dispositivo.TokenHash);

                        byte[] hashRecibido =
                            Convert.FromBase64String(hash);

                        return hashGuardado.Length == hashRecibido.Length &&
                            CryptographicOperations.FixedTimeEquals(
                                hashGuardado,
                                hashRecibido
                            );
                    }
                    catch
                    {
                        return false;
                    }
                });
            }
        }

        // Revoca la autorizacion de un celular
        public bool Revocar(string id)
        {
            lock (bloqueo)
            {
                var dispositivos = Cargar();

                int cantidadAnterior = dispositivos.Count;

                dispositivos.RemoveAll(d => d.Id == id);

                if (dispositivos.Count == cantidadAnterior)
                    return false;

                Guardar(dispositivos);

                return true;
            }
        }

        // Comprueba si ya existe un celular autorizado
        public bool TieneDispositivoAutorizado()
        {
            lock (bloqueo)
            {
                return Cargar().Count > 0;
            }
        }
        
// Devuelve el identificador del celular autorizado
public string? ObtenerId()
{
    lock (bloqueo)
    {
        var dispositivos = Cargar();

        if (dispositivos.Count == 0)
            return null;

        return dispositivos[0].Id;
    }
}

    }
    
}
