
using System;
using System.Security.Cryptography;

namespace ControlPC.Agent
{
    public class Emparejamiento
    {
        private string? codigoActual;
        private DateTime vencimiento;
        private readonly object bloqueo = new object();

        // Genera un codigo temporal valido durante 2 minutos
        public string GenerarCodigo()
        {
            lock (bloqueo)
            {
                byte[] datos = RandomNumberGenerator.GetBytes(32);

                codigoActual = Convert.ToBase64String(datos)
                    .Replace("+", "-")
                    .Replace("/", "_")
                    .Replace("=", "");

                vencimiento = DateTime.UtcNow.AddMinutes(2);

                return codigoActual;
            }
        }

        // Comprueba el codigo y lo invalida si se utiliza correctamente
        public bool ValidarCodigo(string codigo)
        {
            lock (bloqueo)
            {
                if (codigoActual == null)
                    return false;

                if (DateTime.UtcNow > vencimiento)
                {
                    codigoActual = null;
                    return false;
                }

                bool valido = CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(codigoActual),
                    System.Text.Encoding.UTF8.GetBytes(codigo)
                );

                if (valido)
                    codigoActual = null;

                return valido;
            }
        }
    }
}
