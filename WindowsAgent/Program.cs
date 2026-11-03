using Microsoft.Win32;
using System.IO;
using System.Management;
using System.Diagnostics;   
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using System.Text.Json;
using System.Security.Cryptography.X509Certificates;

var builder = WebApplication.CreateBuilder(args);

// Configurar como servicio de Windows
builder.Host.UseWindowsService(options =>
{
    options.ServiceName = "ControlPC";
});

// Por ahora, solo acepta conexiones de esta PC
var store = new X509Store(StoreName.My, StoreLocation.LocalMachine);
store.Open(OpenFlags.ReadOnly);

var certificado = store.Certificates
    .Find(
        X509FindType.FindByThumbprint,
        "B10C8928142848F1DAC3769439702BB22E1BE941",
        false
    )
    .OfType<X509Certificate2>()
    .FirstOrDefault();

store.Close();

if (certificado == null || !certificado.HasPrivateKey)
{
    throw new Exception("No se encontro el certificado HTTPS de ControlPC.");
}

builder.WebHost.ConfigureKestrel(opciones =>
{
    opciones.ListenAnyIP(5055, escucha =>
    {
        escucha.UseHttps(certificado);
    });
});

var app = builder.Build();
var emparejamiento = new ControlPC.Agent.Emparejamiento();
string archivoAlertas = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    "ControlPC",
    "alertas.json"
);

Directory.CreateDirectory(Path.GetDirectoryName(archivoAlertas)!);
var procesosDetectados = new List<object>();
var alertasDetectadas = new List<object>();
// Última ventana activa detectada por ControlPC Desktop
object? ventanaActiva = null;
var bloqueoVentana = new object();
// Recuperar las alertas guardadas anteriormente
void AgregarAlertas(JsonElement elemento)
{
    if (elemento.ValueKind == JsonValueKind.Array)
    {
        foreach (JsonElement item in elemento.EnumerateArray())
        {
            AgregarAlertas(item);
        }
    }
    else if (elemento.ValueKind == JsonValueKind.Object)
    {
        alertasDetectadas.Add(elemento.Clone());
    }
}

if (File.Exists(archivoAlertas))
{
    try
    {
        JsonElement alertasGuardadas =
            JsonSerializer.Deserialize<JsonElement>(
                File.ReadAllText(archivoAlertas)
            );

        AgregarAlertas(alertasGuardadas);

        // Guardar nuevamente las alertas en una lista plana
        File.WriteAllText(
            archivoAlertas,
            JsonSerializer.Serialize(
                alertasDetectadas,
                new JsonSerializerOptions { WriteIndented = true }
            )
        );
    }
    catch
    {
        Console.WriteLine("No se pudieron recuperar las alertas guardadas.");
    }
}
var bloqueoProcesos = new object();
var monitorProcesos = new ControlPC.Agent.MonitorProcesos();



bool TieneCaracteristicasDeInstalador(
    string ruta,
    string argumentos,
    string nombre
)
{
    string nombreMinuscula = nombre.ToLowerInvariant();
    string argumentosMinuscula = argumentos.ToLowerInvariant();
    // Excluir procesos que no son instaladores
if (
    nombreMinuscula == "cmd.exe" ||
    nombreMinuscula == "cmake.exe"
)
{
    return false;
}

    if (nombreMinuscula == "msiexec.exe")
        return true;

    if (
        nombreMinuscula == "setup.exe" ||
        nombreMinuscula == "install.exe" ||
        nombreMinuscula == "installer.exe"
    )
        return true;

    if (argumentosMinuscula.Contains(".msi"))
        return true;

    if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
        return false;

    try
    {
        var datos = System.Diagnostics.FileVersionInfo.GetVersionInfo(ruta);

        string descripcion = (datos.FileDescription ?? "").ToLowerInvariant();
        string producto = (datos.ProductName ?? "").ToLowerInvariant();
        string original = (datos.OriginalFilename ?? "").ToLowerInvariant();

        bool descripcionInstalador =
            descripcion.Contains("installer") ||
            descripcion.Contains("installation") ||
            descripcion.Contains("setup");

        bool nombreOriginalInstalador =
            original.Contains("install") ||
            original.Contains("setup");

        bool productoConDescripcion =
            !string.IsNullOrWhiteSpace(producto) &&
            descripcionInstalador;

        return descripcionInstalador ||
               nombreOriginalInstalador ||
               productoConDescripcion;
    }
    catch
    {
        return false;
    }
}

monitorProcesos.ProcesoIniciado += (nombre, pid, hora) =>
{
    // Diagnóstico temporal: registrar todos los procesos detectados
    try
    {
        File.AppendAllText(
            @"C:\ProgramData\ControlPC\procesos-diagnostico.txt",
            $"{DateTime.Now} | {nombre} | PID: {pid}\n"
        );
    }
    catch (Exception ex)
    {
        Console.WriteLine("Error de diagnóstico: " + ex.Message);
    }

    string ruta = "";
    string argumentos = "";

    // Intentar obtener la ruta y los argumentos del proceso
    // hasta 3 veces por si Windows todavía no lo registró.
    for (int intento = 0; intento < 3; intento++)
    {
        try
        {
            using var buscador = new ManagementObjectSearcher(
                $"SELECT ExecutablePath, CommandLine FROM Win32_Process WHERE ProcessId = {pid}"
            );

            using var resultados = buscador.Get();

            foreach (ManagementObject proceso in resultados)
            {
                ruta = proceso["ExecutablePath"]?.ToString() ?? "";
                argumentos = proceso["CommandLine"]?.ToString() ?? "";
                proceso.Dispose();
            }
        }
        catch
        {
            // Algunos procesos no permiten consultar estos datos.
        }

        if (ruta != "" && argumentos != "")
        {
            break;
        }

        Thread.Sleep(200);
    }

string nombreMinuscula = nombre.ToLowerInvariant();

bool esWindowsInstaller =
    nombreMinuscula == "msiexec.exe";

bool posibleInstalador =
    TieneCaracteristicasDeInstalador(
        ruta,
        argumentos,
        nombre
    );
    // Diagnóstico temporal de instaladores
if (nombre.Contains("7z", StringComparison.OrdinalIgnoreCase))
{
    try
    {
        string diagnostico = 
            $"Fecha: {DateTime.Now}\n" +
            $"Nombre: {nombre}\n" +
            $"PID: {pid}\n" +
            $"Ruta: {ruta}\n" +
            $"Argumentos: {argumentos}\n";

        if (!string.IsNullOrWhiteSpace(ruta) && File.Exists(ruta))
        {
            var datos = System.Diagnostics.FileVersionInfo.GetVersionInfo(ruta);

            diagnostico +=
                $"Descripción: {datos.FileDescription}\n" +
                $"Producto: {datos.ProductName}\n" +
                $"Fabricante: {datos.CompanyName}\n" +
                $"Nombre original: {datos.OriginalFilename}\n";
        }

        diagnostico +=
            $"Detectado como instalador: {posibleInstalador}\n" +
            "-----------------------------\n";

        File.AppendAllText(
            @"C:\ProgramData\ControlPC\diagnostico.txt",
            diagnostico
        );
    }
    catch
    {
        // Evitar que un error de diagnóstico interrumpa el monitor.
    }
}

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

        if (posibleInstalador)
        {
            alertasDetectadas.Add(new
            {
                tipo = esWindowsInstaller
                    ? "Windows Installer"
                    : "Posible instalador",
                nombre = nombre,
                pid = pid,
                ruta = ruta,
                argumentos = argumentos,
                hora = hora.ToString("yyyy-MM-dd HH:mm:ss"),
                mensaje = esWindowsInstaller
                    ? "Se detectó actividad de Windows Installer."
                    : "Se detectó un proceso con características de instalador."
            });

            if (alertasDetectadas.Count > 200)
            {
                alertasDetectadas.RemoveAt(0);
            }

            // Guardar las alertas en el archivo JSON
            File.WriteAllText(
                archivoAlertas,
                JsonSerializer.Serialize(
                    alertasDetectadas,
                    new JsonSerializerOptions { WriteIndented = true }
                )
            );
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
var dispositivosAutorizados =
    new ControlPC.Agent.DispositivosAutorizados(carpeta);

    var codigoDesvinculacion =
    new ControlPC.Agent.CodigoDesvinculacion();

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
    string ruta = context.Request.Path.Value ?? "";

    // El celular puede autenticarse con su propia credencial
  // El celular puede autorizarse mediante un codigo temporal
if (ruta == "/api/emparejamiento/autorizar")
{
    await next();
    return;
}
// El celular puede consultar informacion basica de la PC
if (
    ruta == "/api/status" ||
    ruta == "/api/procesos" ||
    ruta == "/api/eventos" ||
    ruta == "/api/alertas" ||
    ruta == "/api/ventana-activa"
)
{
    string tokenDispositivo =
        context.Request.Headers["X-ControlPC-Token"].ToString();

    bool autorizado =
        dispositivosAutorizados.Validar(tokenDispositivo);

    // Permitir tambien el token permanente de la PC
    if (
    ruta == "/api/ventana-activa" ||
    ruta == "/api/alertas"
)
    {
       byte[] tokenVentanaEsperado = Encoding.UTF8.GetBytes(token);
byte[] tokenVentanaRecibido = Encoding.UTF8.GetBytes(tokenDispositivo);

if (CryptographicOperations.FixedTimeEquals(
    tokenVentanaEsperado, tokenVentanaRecibido))
        {
            autorizado = true;
        }
    }

    if (autorizado)
    {
        await next();
        return;
    }

    context.Response.StatusCode = 401;

    await context.Response.WriteAsJsonAsync(new
    {
        error = "Dispositivo no autorizado."
    });

    return;
}
// El celular puede autenticarse con su propia credencial
if (ruta == "/api/desvinculacion/confirmar")
{
    string tokenDispositivo =
        context.Request.Headers["X-ControlPC-Token"].ToString();

    if (dispositivosAutorizados.Validar(tokenDispositivo))
    {
        await next();
        return;
    }

    context.Response.StatusCode = 401;

    await context.Response.WriteAsJsonAsync(new
    {
        error = "Dispositivo no autorizado."
    });

    return;
}

    // Las demas rutas requieren el token de la PC
    string tokenRecibido =
        context.Request.Headers["X-ControlPC-Token"].ToString();

    byte[] tokenPcEsperado = Encoding.UTF8.GetBytes(token);
byte[] tokenPcRecibido = Encoding.UTF8.GetBytes(tokenRecibido);

if (CryptographicOperations.FixedTimeEquals(
    tokenPcEsperado, tokenPcRecibido))
    {
        context.Response.StatusCode = 401;

        await context.Response.WriteAsJsonAsync(new
        {
            error = "Acceso no autorizado."
        });

        return;
    }

    await next();
});


app.MapPost("/api/emparejamiento/generar", () =>
{
    string codigo = emparejamiento.GenerarCodigo();

    return Results.Ok(new
    {
        codigo = codigo,
        venceEnSegundos = 120
    });
});

// Generar codigo para desvincular el celular
app.MapPost("/api/desvinculacion/generar", () =>
{
    string? dispositivoId = dispositivosAutorizados.ObtenerId();

    if (dispositivoId == null)
    {
        return Results.NotFound(new
        {
            mensaje = "No hay ningun celular autorizado."
        });
    }

    try
    {
        string codigo = codigoDesvinculacion.Generar(dispositivoId);

        return Results.Ok(new
        {
            codigo = codigo,
            venceEnSegundos = 120,
            mensaje = "Codigo de confirmacion generado."
        });
    }
    catch (InvalidOperationException)
    {
        return Results.StatusCode(429);
    }
});


// Confirmar la desvinculacion del celular
app.MapPost("/api/desvinculacion/confirmar", (HttpRequest request) =>
{
    string codigo = request.Headers["X-ControlPC-Codigo"].ToString();
    string token = request.Headers["X-ControlPC-Token"].ToString();

    if (string.IsNullOrWhiteSpace(codigo) ||
        string.IsNullOrWhiteSpace(token))
    {
        return Results.BadRequest(new
        {
            mensaje = "Falta el codigo o la credencial del celular."
        });
    }

    if (!dispositivosAutorizados.Validar(token))
    {
        return Results.Unauthorized();
    }

    string? dispositivoId = dispositivosAutorizados.ObtenerId();

    if (dispositivoId == null ||
        !codigoDesvinculacion.Validar(codigo, dispositivoId))
    {
        return Results.Unauthorized();
    }

    bool revocado = dispositivosAutorizados.Revocar(dispositivoId);

    if (!revocado)
    {
        return Results.NotFound();
    }

    return Results.Ok(new
    {
        mensaje = "Celular desvinculado correctamente."
    });
});


app.MapPost("/api/emparejamiento/autorizar", (HttpRequest request) =>
{
    string codigo = request.Headers["X-ControlPC-Codigo"].ToString();
    string nombre = request.Headers["X-ControlPC-Dispositivo"].ToString();

    if (string.IsNullOrWhiteSpace(codigo))
        return Results.BadRequest(new { mensaje = "Falta el codigo temporal." });

    if (string.IsNullOrWhiteSpace(nombre))
        return Results.BadRequest(new { mensaje = "Falta el nombre del dispositivo." });

    if (nombre.Length > 50)
        return Results.BadRequest(new { mensaje = "El nombre es demasiado largo." });

    if (!emparejamiento.ValidarCodigo(codigo))
        return Results.Unauthorized();

  if (dispositivosAutorizados.TieneDispositivoAutorizado())
{
    return Results.Conflict(new
    {
        mensaje = "Esta PC ya tiene un celular autorizado."
    });
}

var dispositivo = dispositivosAutorizados.Registrar(nombre);

    return Results.Ok(new
    {
        id = dispositivo.id,
        token = dispositivo.token,
        mensaje = "Dispositivo autorizado correctamente."
    });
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
// Recibir la ventana activa desde ControlPC Desktop
app.MapPost("/api/ventana-activa", (VentanaActiva datos) =>
{
    if (string.IsNullOrWhiteSpace(datos.Nombre) ||
        string.IsNullOrWhiteSpace(datos.Titulo))
    {
        return Results.BadRequest(new
        {
            mensaje = "Faltan datos de la ventana activa."
        });
    }

    lock (bloqueoVentana)
    {
        ventanaActiva = new
        {
            nombre = datos.Nombre,
            titulo = datos.Titulo,
            pid = datos.Pid,
            hora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };
    }

    return Results.Ok(new
    {
        mensaje = "Ventana activa recibida."
    });
});

// Consultar la última ventana activa desde Android
app.MapGet("/api/ventana-activa", () =>
{
    lock (bloqueoVentana)
    {
        return Results.Ok(ventanaActiva);
    }
});
app.Run();
public record VentanaActiva(
    string Nombre,
    string Titulo,
    int Pid
);