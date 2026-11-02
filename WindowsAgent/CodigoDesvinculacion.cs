
using System;
using System.Security.Cryptography;

namespace ControlPC.Agent
{
    public class CodigoDesvinculacion
    {
        private string? codigoActual;
        private string? dispositivoId;
        private DateTime vencimiento;
        private DateTime proximaGeneracion;
        private int intentosRestantes;

        private readonly object bloqueo = new object();

        // Genera un codigo de 6 digitos para un dispositivo
        public string Generar(string id)
        {
            lock (bloqueo)
            {
                if (DateTime.UtcNow < proximaGeneracion)
                {
                    throw new InvalidOperationException(
                        "Debes esperar antes de generar otro codigo."
                    );
                }

                codigoActual = RandomNumberGenerator
                    .GetInt32(0, 1000000)
                    .ToString("D6");

                dispositivoId = id;
                vencimiento = DateTime.UtcNow.AddMinutes(2);
                intentosRestantes = 5;

                proximaGeneracion = DateTime.UtcNow.AddSeconds(10);

                return codigoActual;
            }
        }

        // Comprueba el codigo y el dispositivo al que pertenece
        public bool Validar(string codigo, string id)
        {
            lock (bloqueo)
            {
                if (codigoActual == null)
                    return false;

                if (DateTime.UtcNow >= vencimiento)
                {
                    Invalidar();
                    return false;
                }

                if (id != dispositivoId ||
                    string.IsNullOrEmpty(codigo) ||
                    codigo.Length != 6)
                {
                    intentosRestantes--;
                }
                else
                {
                    bool valido = CryptographicOperations.FixedTimeEquals(
                        System.Text.Encoding.UTF8.GetBytes(codigoActual),
                        System.Text.Encoding.UTF8.GetBytes(codigo)
                    );

                    if (valido)
                    {
                        Invalidar();
                        return true;
                    }

                    intentosRestantes--;
                }

                if (intentosRestantes <= 0)
                    Invalidar();

                return false;
            }
        }

        private void Invalidar()
        {
            codigoActual = null;
            dispositivoId = null;
            vencimiento = DateTime.MinValue;
            intentosRestantes = 0;
        }
    }
}
