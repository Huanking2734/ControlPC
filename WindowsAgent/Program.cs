using Microsoft.Win32;
using System.IO;
using System.Management;
using System.Diagnostics;   
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Configurar como servicio de Windows
builder.Host.UseWindowsService(options =>
{
    options.ServiceName = "ControlPC";
});

// Por ahora, solo acepta conexiones de esta PC
builder.WebHost.UseUrls("http://127.0.0.1:5055");

var app = builder.Build();
var procesosDetectados = new List<object>();
var alertasDetectadas = new List<object>();
var bloqueoProcesos = new object();
var monitorProcesos = new ControlPC.Agent.MonitorProcesos();

monitorProcesos.ProcesoIniciado += (nombre, pid, hora) =>
{
    lock (bloqueoProcesos)
    {
        procesosDetectados.Add(new
        {
            nombre = nombre,
            pid = pid,
            hora = hora.ToString("yyyy-MM-dd HH:mm:ss")
        });

        if (procesosDetectados.Count > 200)
        {
            procesosDetectados.RemoveAt(0);
        }

        // Detectar actividad de Windows Installer
        if (nombre.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase))
        {
            alertasDetectadas.Add(new
            {
                tipo = "Windows Installer",
                nombre = nombre,
                pid = pid,
                hora = hora.ToString("yyyy-MM-dd HH:mm:ss"),
                mensaje = "Se detectó actividad de Windows Installer."
            });

            if (alertasDetectadas.Count > 200)
            {
                alertasDetectadas.RemoveAt(0);
            }
        }
    }
};

monitorProcesos.Iniciar();
using var cpu = new PerformanceCounter(
    "Processor",
    "% Processor Time",
    "_Total"
);
// Carpeta donde guardamos los datos
string carpeta = Path.Combine(
    Environment.GetFolderPath(
        Environment.SpecialFolder.CommonApplicationData),
    "ControlPC"
);

Directory.CreateDirectory(carpeta);

// Identificador permanente de la PC
string archivoID = Path.Combine(carpeta, "id.txt");

string id;

if (File.Exists(archivoID))
{
    id = File.ReadAllText(archivoID).Trim();
}
else
{
    id = Guid.NewGuid().ToString();
    File.WriteAllText(archivoID, id);
}

// Crear el token de seguridad
string archivoToken = Path.Combine(carpeta, "api-token.txt");

string token;

if (File.Exists(archivoToken))
{
    token = File.ReadAllText(archivoToken).Trim();
}
else
{
    token = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(32)
    );

    File.WriteAllText(archivoToken, token);
}

// Comprobar el token en cada solicitud
app.Use(async (context, next) =>
{
    string tokenRecibido =
        context.Request.Headers["X-ControlPC-Token"].ToString();

    byte[] esperado = Encoding.UTF8.GetBytes(token);
    byte[] recibido = Encoding.UTF8.GetBytes(tokenRecibido);

    if (!CryptographicOperations.FixedTimeEquals(
        esperado, recibido))
    {
        context.Response.StatusCode = 401;

        await context.Response.WriteAsJsonAsync(new
        {
            error = "Acceso no autorizado"
        });

        return;
    }

    await next();
});

// Consultar el estado de la PC
// Consultar estado e información del sistema
app.MapGet("/api/status", () =>
{
    string versionWindows = "Desconocida";

    using (RegistryKey? clave = Registry.LocalMachine.OpenSubKey(
        @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
    {
        versionWindows = clave?.GetValue("ProductName")?.ToString()
            ?? "Desconocida";
    }

    return Results.Ok(new
    {
        nombre = Environment.MachineName,
        identificador = id,
        estado = "Funcionando",
        version = "0.3",
        sistemaOperativo = versionWindows,
        arquitectura = Environment.Is64BitOperatingSystem ? "64 bits" : "32 bits",
        tiempoEncendida = TimeSpan.FromMilliseconds(
            Environment.TickCount64
        ).ToString(@"d\.hh\:mm\:ss")
    });
});

app.MapGet("/api/equipo", () =>
{
    int procesadoresLogicos = Environment.ProcessorCount;

    double ramTotal = 0;
    double ramDisponible = 0;

    using (ManagementObjectSearcher buscador =
        new ManagementObjectSearcher(
            "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
    {
        foreach (ManagementObject resultado in buscador.Get())
        {
            ramTotal = Convert.ToDouble(resultado["TotalVisibleMemorySize"]);
            ramDisponible = Convert.ToDouble(resultado["FreePhysicalMemory"]);
        }
    }

    return Results.Ok(new
    {
        procesadoresLogicos = procesadoresLogicos,
        ramTotalGB = Math.Round(ramTotal / 1024 / 1024, 2),
        ramDisponibleGB = Math.Round(ramDisponible / 1024 / 1024, 2)
    });
});
app.MapGet("/api/discos", () =>
{
    var discos = DriveInfo.GetDrives()
        .Where(d => d.IsReady)
        .Select(d => new
        {
            unidad = d.Name,
            nombre = d.VolumeLabel,
            espacioTotalGB = Math.Round((double)d.TotalSize / 1024 / 1024 / 1024, 2),
            espacioDisponibleGB = Math.Round((double)d.AvailableFreeSpace / 1024 / 1024 / 1024, 2),
            espacioUsadoGB = Math.Round((double)(d.TotalSize - d.AvailableFreeSpace) / 1024 / 1024 / 1024, 2)
        });

    return Results.Ok(discos);
});
app.MapGet("/api/rendimiento", async () =>
{
    cpu.NextValue();

    await Task.Delay(1000);

    double usoCPU = cpu.NextValue();

    double ramTotal = 0;
    double ramDisponible = 0;

    using (ManagementObjectSearcher buscador =
        new ManagementObjectSearcher(
            "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
    {
        foreach (ManagementObject resultado in buscador.Get())
        {
            ramTotal = Convert.ToDouble(resultado["TotalVisibleMemorySize"]);
            ramDisponible = Convert.ToDouble(resultado["FreePhysicalMemory"]);
        }
    }

    double ramUsada = ramTotal - ramDisponible;
    double porcentajeRAM = (ramUsada / ramTotal) * 100;

    return Results.Ok(new
    {
        usoCPU = Math.Round(usoCPU, 2),
        ramUsadaGB = Math.Round(ramUsada / 1024 / 1024, 2),
        ramDisponibleGB = Math.Round(ramDisponible / 1024 / 1024, 2),
        porcentajeRAM = Math.Round(porcentajeRAM, 2)
    });
});

app.MapGet("/api/procesos", () =>
{
    var procesos = new List<object>();

    foreach (Process proceso in Process.GetProcesses())
    {
        using (proceso)
        {
            string? ruta = null;
            string? inicio = null;

            try
            {
                ruta = proceso.MainModule?.FileName;
            }
            catch
            {
                // Algunos procesos tienen acceso restringido.
            }

            try
            {
                inicio = proceso.StartTime.ToString("yyyy-MM-dd HH:mm:ss");
            }
            catch
            {
                // La fecha puede no estar disponible.
            }

            procesos.Add(new
            {
                nombre = proceso.ProcessName,
                pid = proceso.Id,
                ruta = ruta,
                inicio = inicio
            });
        }
    }

    return Results.Ok(
        procesos.OrderBy(p => p.GetType().GetProperty("nombre")?.GetValue(p))
    );
});
app.MapGet("/api/eventos", () =>
{
    lock (bloqueoProcesos)
    {
        return Results.Ok(procesosDetectados.ToList());
    }
});
app.MapGet("/api/alertas", () =>
{
    lock (bloqueoProcesos)
    {
        return Results.Ok(alertasDetectadas.ToList());
    }
});
app.Run();