
using System;
using System.Management;

namespace ControlPC.Agent
{
    public class MonitorProcesos : IDisposable
    {
        private ManagementEventWatcher? monitor;
        private readonly object bloqueo = new object();
        private bool iniciado;

        public event Action<string, int, DateTime>? ProcesoIniciado;

        public void Iniciar()
        {
            lock (bloqueo)
            {
                if (iniciado)
                    return;

                try
                {
                    WqlEventQuery consulta = new WqlEventQuery(
                        "SELECT * FROM Win32_ProcessStartTrace"
                    );

                    monitor = new ManagementEventWatcher(consulta);

                    monitor.EventArrived += (sender, e) =>
                    {
                        try
                        {
                            string nombre =
                                e.NewEvent["ProcessName"]?.ToString()
                                ?? "Desconocido";

                            int pid = Convert.ToInt32(
                                e.NewEvent["ProcessID"]
                            );

                            ProcesoIniciado?.Invoke(
                                nombre,
                                pid,
                                DateTime.Now
                            );
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(
                                "Error procesando evento WMI: " + ex.Message
                            );
                        }
                    };

                    monitor.Start();
                    iniciado = true;

                    Console.WriteLine("Monitor de procesos iniciado.");
                }
                catch
                {
                    monitor?.Dispose();
                    monitor = null;
                    iniciado = false;
                    throw;
                }
            }
        }

        public void Detener()
        {
            lock (bloqueo)
            {
                if (monitor == null)
                    return;

                try
                {
                    monitor.Stop();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        "Error deteniendo monitor: " + ex.Message
                    );
                }
                finally
                {
                    monitor.Dispose();
                    monitor = null;
                    iniciado = false;
                }
            }
        }

        public void Dispose()
        {
            Detener();
        }
    }
}
