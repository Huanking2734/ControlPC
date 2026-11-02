
using System;
using System.Security.Cryptography;
using System.Text;

namespace ControlPC.Agent
{
    public class Emparejamiento
    {
        private string? codigoActual;
        private DateTime vencimiento;
        private int intentosRestantes;
        private DateTime proximaGeneracion;
        private readonly object bloqueo = new object();

        // Genera un codigo temporal de un solo uso
        public string GenerarCodigo()
        {
            lock (bloqueo)
            {
                if (DateTime.UtcNow < proximaGeneracion)
                    throw new InvalidOperationException(
                        "Debes esperar antes de generar otro codigo."
                    );

                byte[] datos = RandomNumberGenerator.GetBytes(32);

                codigoActual = Convert.ToBase64String(datos)
                    .Replace("+", "-")
                    .Replace("/", "_")
                    .Replace("=", "");

                vencimiento = DateTime.UtcNow.AddMinutes(2);
                intentosRestantes = 5;

                // Evita generar codigos continuamente
                proximaGeneracion = DateTime.UtcNow.AddSeconds(10);

                return codigoActual;
            }
        }

        // Valida el codigo y lo invalida despues de utilizarlo
        public bool ValidarCodigo(string codigo)
        {
            lock (bloqueo)
            {
                if (codigoActual == null)
                    return false;

                if (DateTime.UtcNow >= vencimiento)
                {
                    InvalidarCodigo();
                    return false;
                }

                if (string.IsNullOrEmpty(codigo) || codigo.Length != 43)
                {
                    intentosRestantes--;
                }
                else
                {
                    bool valido = CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(codigoActual),
                        Encoding.UTF8.GetBytes(codigo)
                    );

                    if (valido)
                    {
                        InvalidarCodigo();
                        return true;
                    }

                    intentosRestantes--;
                }

                if (intentosRestantes <= 0)
                    InvalidarCodigo();

                return false;
            }
        }

        private void InvalidarCodigo()
        {
            codigoActual = null;
            vencimiento = DateTime.MinValue;
            intentosRestantes = 0;
        }
    }
}
