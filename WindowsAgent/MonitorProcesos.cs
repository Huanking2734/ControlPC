
using System;
using System.Management;

namespace ControlPC.Agent
{
    public class MonitorProcesos
    {
        private ManagementEventWatcher? monitor;

        public event Action<string, int, DateTime>? ProcesoIniciado;

        public void Iniciar()
        {
            WqlEventQuery consulta = new WqlEventQuery(
                "SELECT * FROM Win32_ProcessStartTrace"
            );

            monitor = new ManagementEventWatcher(consulta);

            monitor.EventArrived += (sender, e) =>
            {
                string nombre = e.NewEvent["ProcessName"]?.ToString()
                    ?? "Desconocido";

                int pid = Convert.ToInt32(e.NewEvent["ProcessID"]);

                DateTime hora = DateTime.Now;

                ProcesoIniciado?.Invoke(nombre, pid, hora);
            };

            monitor.Start();
        }

        public void Detener()
        {
            if (monitor != null)
            {
                monitor.Stop();
                monitor.Dispose();
                monitor = null;
            }
        }
    }
}
