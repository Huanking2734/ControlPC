using Microsoft.Win32;
using System.Diagnostics;
using System.Management;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

// --------------------------------------------------
// CONFIGURACIÓN INICIAL
// --------------------------------------------------

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseWindowsService(options =>
{
    options.ServiceName = "ControlPC";
});

string carpeta = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    "ControlPC"
);

string carpetaDiagnosticos = Path.Combine(carpeta, "Diagnosticos");

Directory.CreateDirectory(carpeta);
Directory.CreateDirectory(carpetaDiagnosticos);

// --------------------------------------------------
// SISTEMA DE DIAGNÓSTICOS
// --------------------------------------------------

void EscribirLog(string archivo, string mensaje)
{
    try
    {
        string ruta = Path.Combine(carpetaDiagnosticos, archivo);

        if (File.Exists(ruta))
        {
            FileInfo informacion = new FileInfo(ruta);

            // Rotar el archivo cuando supere los 2 MB.
            if (informacion.Length > 2 * 1024 * 1024)
            {
                string anterior = ruta + ".1";

                if (File.Exists(anterior))
                    File.Delete(anterior);

                File.Move(ruta, anterior);
            }
        }

        File.AppendAllText(
            ruta,
            $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {mensaje}{Environment.NewLine}"
        );
    }
    catch (Exception ex)
    {
        Console.WriteLine("Error escribiendo diagnóstico: " + ex.Message);
    }
}

// --------------------------------------------------
// CERTIFICADO HTTPS
// --------------------------------------------------


// --------------------------------------------------
// CERTIFICADO HTTPS AUTOMATICO
// --------------------------------------------------

string rutaCertificado = Path.Combine(carpeta, "controlpc.pfx");
string rutaCertificadoPublico = Path.Combine(carpeta, "controlpc-public.cer");

X509Certificate2 certificado;

if (File.Exists(rutaCertificado))
{
    certificado = X509CertificateLoader.LoadPkcs12FromFile(
    rutaCertificado,
    null,
    X509KeyStorageFlags.MachineKeySet |
    X509KeyStorageFlags.PersistKeySet |
    X509KeyStorageFlags.Exportable
);

    if (!certificado.HasPrivateKey)
    {
        throw new Exception("El certificado no contiene clave privada.");
    }

    File.WriteAllBytes(
        rutaCertificadoPublico,
        certificado.Export(X509ContentType.Cert)
    );
}
else
{
    using RSA clave = RSA.Create(2048);

    var solicitud = new CertificateRequest(
        "CN=ControlPC",
        clave,
        HashAlgorithmName.SHA256,
        RSASignaturePadding.Pkcs1
    );

    solicitud.CertificateExtensions.Add(
        new X509BasicConstraintsExtension(false, false, 0, false)
    );

    solicitud.CertificateExtensions.Add(
        new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature |
            X509KeyUsageFlags.KeyEncipherment,
            false
        )
    );

    solicitud.CertificateExtensions.Add(
        new X509SubjectKeyIdentifierExtension(solicitud.PublicKey, false)
    );

    using X509Certificate2 temporal = solicitud.CreateSelfSigned(
        DateTimeOffset.UtcNow.AddMinutes(-5),
        DateTimeOffset.UtcNow.AddYears(5)
    );

    certificado = X509CertificateLoader.LoadPkcs12(
    temporal.Export(X509ContentType.Pkcs12),
    null,
    X509KeyStorageFlags.MachineKeySet |
    X509KeyStorageFlags.PersistKeySet |
    X509KeyStorageFlags.Exportable
);

    File.WriteAllBytes(
        rutaCertificado,
        certificado.Export(X509ContentType.Pkcs12)
    );

    File.WriteAllBytes(
        rutaCertificadoPublico,
        certificado.Export(X509ContentType.Cert)
    );
}

builder.WebHost.ConfigureKestrel(opciones =>
{
    opciones.ListenAnyIP(5055, escucha =>
    {
        escucha.UseHttps(certificado);
    });
});


var app = builder.Build();

EscribirLog("agente.log", "Iniciando ControlPC Agent.");

// --------------------------------------------------
// DATOS Y ARCHIVOS
// --------------------------------------------------

var emparejamiento = new ControlPC.Agent.Emparejamiento();
var dispositivosAutorizados =
    new ControlPC.Agent.DispositivosAutorizados(carpeta);

var codigoDesvinculacion =
    new ControlPC.Agent.CodigoDesvinculacion();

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

string archivoAlertas = Path.Combine(carpeta, "alertas.json");

var procesosDetectados = new List<object>();
var alertasDetectadas = new List<object>();

var bloqueoProcesos = new object();
var bloqueoVentana = new object();

object? ventanaActiva = null;
DateTime? ultimaActualizacionVentana = null;
// --------------------------------------------------
// RECUPERAR ALERTAS ANTERIORES
// --------------------------------------------------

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

        File.WriteAllText(
            archivoAlertas,
            JsonSerializer.Serialize(
                alertasDetectadas,
                new JsonSerializerOptions { WriteIndented = true }
            )
        );

        EscribirLog(
            "agente.log",
            $"Se recuperaron {alertasDetectadas.Count} alertas anteriores."
        );
    }
    catch (Exception ex)
    {
        EscribirLog(
            "agente.log",
            "No se pudieron recuperar las alertas: " + ex.Message
        );
    }
}

// --------------------------------------------------
// DETECCIÓN DE INSTALADORES
// --------------------------------------------------

bool TieneCaracteristicasDeInstalador(
    string ruta,
    string argumentos,
    string nombre
)
{
    string nombreMinuscula = nombre.ToLowerInvariant();
    string argumentosMinuscula = argumentos.ToLowerInvariant();

    // Excluir procesos que no son instaladores.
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
    {
        return true;
    }

    if (argumentosMinuscula.Contains(".msi"))
        return true;

    if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
        return false;

    try
    {
        var datos = FileVersionInfo.GetVersionInfo(ruta);

        string descripcion =
            (datos.FileDescription ?? "").ToLowerInvariant();

        string producto =
            (datos.ProductName ?? "").ToLowerInvariant();

        string original =
            (datos.OriginalFilename ?? "").ToLowerInvariant();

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

// --------------------------------------------------
// IDENTIFICAR UNA INSTALACIÓN PARA EVITAR DUPLICADOS
// --------------------------------------------------

string ObtenerClaveInstalacion(
    string ruta,
    string argumentos,
    string nombre
)
{
    // Buscar una ruta MSI entre los argumentos.
    Match coincidencia = Regex.Match(
        argumentos,
        @"(?i)""([^""]+\.msi)""|((?:[A-Z]:\\|\\\\)[^""\s]+\.msi)"
    );

    string rutaMsi = "";

    if (coincidencia.Success)
    {
        rutaMsi = coincidencia.Groups[1].Success
            ? coincidencia.Groups[1].Value
            : coincidencia.Groups[2].Value;
    }

    string identificador;

    if (!string.IsNullOrWhiteSpace(rutaMsi))
    {
        identificador = rutaMsi;
    }
    else if (!string.IsNullOrWhiteSpace(ruta))
    {
        identificador = ruta;
    }
    else
    {
        identificador = nombre + "|" + argumentos;
    }

    try
    {
        if (Path.IsPathRooted(identificador))
        {
            identificador = Path.GetFullPath(identificador);
        }
    }
    catch
    {
        // Si no se puede normalizar, se usa el texto original.
    }

    return identificador.ToLowerInvariant();
}

// --------------------------------------------------
// MONITOR DE PROCESOS
// --------------------------------------------------

var monitorProcesos = new ControlPC.Agent.MonitorProcesos();

var ultimasAlertas = new Dictionary<string, DateTime>();

monitorProcesos.ProcesoIniciado += (nombre, pid, hora) =>
{
    try
    {
        EscribirLog(
            "procesos.log",
            $"Proceso: {nombre} | PID: {pid}"
        );

        string ruta = "";
        string argumentos = "";

        // Intentar obtener la ruta y los argumentos.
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
                    using (proceso)
                    {
                        ruta = proceso["ExecutablePath"]?.ToString() ?? "";
                        argumentos = proceso["CommandLine"]?.ToString() ?? "";
                    }
                }
            }
            catch (Exception ex)
            {
                EscribirLog(
                    "agente.log",
                    $"No se pudo consultar el proceso {pid}: {ex.Message}"
                );
            }

            if (!string.IsNullOrWhiteSpace(ruta))
                break;

            Thread.Sleep(200);
        }

        bool esWindowsInstaller =
            nombre.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase);

        bool posibleInstalador =
            TieneCaracteristicasDeInstalador(
                ruta,
                argumentos,
                nombre
            );

        if (posibleInstalador)
        {
            string informacion = 
                $"Nombre: {nombre}{Environment.NewLine}" +
                $"PID: {pid}{Environment.NewLine}" +
                $"Ruta: {ruta}{Environment.NewLine}" +
                $"Argumentos: {argumentos}";

            if (!string.IsNullOrWhiteSpace(ruta) && File.Exists(ruta))
            {
                try
                {
                    var datos = FileVersionInfo.GetVersionInfo(ruta);

                    informacion +=
                        $"{Environment.NewLine}Descripción: {datos.FileDescription}" +
                        $"{Environment.NewLine}Producto: {datos.ProductName}" +
                        $"{Environment.NewLine}Fabricante: {datos.CompanyName}" +
                        $"{Environment.NewLine}Nombre original: {datos.OriginalFilename}";
                }
                catch
                {
                    // Los metadatos no siempre están disponibles.
                }
            }

            EscribirLog("instaladores.log", informacion);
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
                string clave = ObtenerClaveInstalacion(
                    ruta,
                    argumentos,
                    nombre
                );

                bool duplicada = false;

                if (ultimasAlertas.TryGetValue(clave, out DateTime ultimaHora))
                {
                    if ((hora - ultimaHora).TotalSeconds < 120)
                    {
                        duplicada = true;
                    }
                }

                ultimasAlertas[clave] = hora;

                // Limpiar claves antiguas.
                foreach (string claveAntigua in ultimasAlertas
                    .Where(x => (hora - x.Value).TotalMinutes > 10)
                    .Select(x => x.Key)
                    .ToList())
                {
                    ultimasAlertas.Remove(claveAntigua);
                }

                if (!duplicada)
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

                    try
                    {
                        File.WriteAllText(
                            archivoAlertas,
                            JsonSerializer.Serialize(
                                alertasDetectadas,
                                new JsonSerializerOptions
                                {
                                    WriteIndented = true
                                }
                            )
                        );

                        EscribirLog(
                            "instaladores.log",
                            $"ALERTA REGISTRADA: {nombre} | PID: {pid}"
                        );
                    }
                    catch (Exception ex)
                    {
                        EscribirLog(
                            "agente.log",
                            "Error guardando alertas: " + ex.Message
                        );
                    }
                }
                else
                {
                    EscribirLog(
                        "instaladores.log",
                        $"Alerta duplicada omitida: {nombre} | PID: {pid}"
                    );
                }
            }
        }
    }
    catch (Exception ex)
    {
        EscribirLog(
            "agente.log",
            $"Error procesando evento de {nombre} ({pid}): {ex}"
        );
    }
};

try
{
    monitorProcesos.Iniciar();

    EscribirLog("agente.log", "Monitor de procesos iniciado correctamente.");
}
catch (Exception ex)
{
    EscribirLog(
        "agente.log",
        "No se pudo iniciar el monitor de procesos: " + ex
    );

    throw;
}

app.Lifetime.ApplicationStopping.Register(() =>
{
    monitorProcesos.Detener();

    EscribirLog(
        "agente.log",
        "Monitor de procesos detenido."
    );
});

// --------------------------------------------------
// RENDIMIENTO
// --------------------------------------------------

using var cpu = new PerformanceCounter(
    "Processor",
    "% Processor Time",
    "_Total"
);

// --------------------------------------------------
// AUTENTICACIÓN
// --------------------------------------------------

app.Use(async (context, next) =>
{
    string ruta = context.Request.Path.Value ?? "";

    // Autorizar el emparejamiento mediante código temporal.
    if (ruta == "/api/emparejamiento/autorizar")
    {
        await next();
        return;
    }

    // Rutas que aceptan la credencial del celular.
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

        // La PC también puede enviar datos de ventana y alertas.
        if (
            ruta == "/api/ventana-activa" ||
            ruta == "/api/alertas"
        )
        {
            byte[] tokenEsperado = Encoding.UTF8.GetBytes(token);
            byte[] tokenRecibido = Encoding.UTF8.GetBytes(tokenDispositivo);

            if (CryptographicOperations.FixedTimeEquals(
                tokenEsperado,
                tokenRecibido))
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

    // Confirmar desvinculación con credencial del celular.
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

    // Las demás rutas requieren el token permanente de la PC.
    string tokenPcTexto =
    context.Request.Headers["X-ControlPC-Token"].ToString();

byte[] tokenPcEsperado = Encoding.UTF8.GetBytes(token);
byte[] tokenPcRecibido = Encoding.UTF8.GetBytes(tokenPcTexto);

    if (!CryptographicOperations.FixedTimeEquals(
        tokenPcEsperado,
        tokenPcRecibido))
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

// --------------------------------------------------
// EMPAREJAMIENTO
// --------------------------------------------------

app.MapPost("/api/emparejamiento/generar", () =>
{
    string codigo = emparejamiento.GenerarCodigo();

    return Results.Ok(new
    {
        codigo = codigo,
        venceEnSegundos = 120
    });
});

// --------------------------------------------------
// DESVINCULACIÓN
// --------------------------------------------------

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

app.MapPost("/api/desvinculacion/confirmar", (HttpRequest request) =>
{
    string codigo = request.Headers["X-ControlPC-Codigo"].ToString();
    string tokenDispositivo =
        request.Headers["X-ControlPC-Token"].ToString();

    if (
        string.IsNullOrWhiteSpace(codigo) ||
        string.IsNullOrWhiteSpace(tokenDispositivo)
    )
    {
        return Results.BadRequest(new
        {
            mensaje = "Falta el codigo o la credencial del celular."
        });
    }

    if (!dispositivosAutorizados.Validar(tokenDispositivo))
        return Results.Unauthorized();

    string? dispositivoId = dispositivosAutorizados.ObtenerId();

    if (
        dispositivoId == null ||
        !codigoDesvinculacion.Validar(codigo, dispositivoId)
    )
    {
        return Results.Unauthorized();
    }

    bool revocado = dispositivosAutorizados.Revocar(dispositivoId);

    if (!revocado)
        return Results.NotFound();

    EscribirLog("agente.log", "Se desvinculó el celular autorizado.");

    return Results.Ok(new
    {
        mensaje = "Celular desvinculado correctamente."
    });
});

// --------------------------------------------------
// AUTORIZAR CELULAR
// --------------------------------------------------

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

        bool codigoValido = emparejamiento.ValidarCodigo(codigo);

EscribirLog(
    "agente.log",
    $"Intento de vinculación. Longitud del código recibido: {codigo.Length}. Resultado: {(codigoValido ? "VÁLIDO" : "INVÁLIDO")}."
);

if (!codigoValido)
    return Results.Unauthorized();

        if (dispositivosAutorizados.TieneDispositivoAutorizado())
        {
            return Results.Conflict(new
            {
                mensaje = "Esta PC ya tiene un celular autorizado."
            });
        }

        var dispositivo = dispositivosAutorizados.Registrar(nombre);

        EscribirLog(
            "agente.log",
            $"Se autorizó un dispositivo: {nombre}."
        );

        return Results.Ok(new
        {
            id = dispositivo.id,
            token = dispositivo.token,
            mensaje = "Dispositivo autorizado correctamente."
        });
    });

// --------------------------------------------------
// ESTADO DE LA PC
// --------------------------------------------------

app.MapGet("/api/status", () =>
{
    string versionWindows = "Desconocida";

    using (RegistryKey? clave = Registry.LocalMachine.OpenSubKey(
        @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
    {
        versionWindows =
            clave?.GetValue("ProductName")?.ToString() ?? "Desconocida";
    }

    return Results.Ok(new
    {
        nombre = Environment.MachineName,
        identificador = id,
        estado = "Funcionando",
        version = "0.3",
        sistemaOperativo = versionWindows,
        arquitectura = Environment.Is64BitOperatingSystem
            ? "64 bits"
            : "32 bits",
        tiempoEncendida = TimeSpan.FromMilliseconds(
            Environment.TickCount64
        ).ToString(@"d\.hh\:mm\:ss")
    });
});

// --------------------------------------------------
// INFORMACIÓN DEL EQUIPO
// --------------------------------------------------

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
            using (resultado)
            {
                ramTotal = Convert.ToDouble(resultado["TotalVisibleMemorySize"]);
                ramDisponible = Convert.ToDouble(resultado["FreePhysicalMemory"]);
            }
        }
    }

    return Results.Ok(new
    {
        procesadoresLogicos = procesadoresLogicos,
        ramTotalGB = Math.Round(ramTotal / 1024 / 1024, 2),
        ramDisponibleGB = Math.Round(ramDisponible / 1024 / 1024, 2)
    });
});

// --------------------------------------------------
// DISCOS
// --------------------------------------------------

app.MapGet("/api/discos", () =>
{
    var discos = DriveInfo.GetDrives()
        .Where(d => d.IsReady)
        .Select(d => new
        {
            unidad = d.Name,
            nombre = d.VolumeLabel,
            espacioTotalGB = Math.Round(
                (double)d.TotalSize / 1024 / 1024 / 1024, 2
            ),
            espacioDisponibleGB = Math.Round(
                (double)d.AvailableFreeSpace / 1024 / 1024 / 1024, 2
            ),
            espacioUsadoGB = Math.Round(
                (double)(d.TotalSize - d.AvailableFreeSpace) /
                1024 / 1024 / 1024, 2
            )
        });

    return Results.Ok(discos);
});

// --------------------------------------------------
// RENDIMIENTO
// --------------------------------------------------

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
            using (resultado)
            {
                ramTotal = Convert.ToDouble(resultado["TotalVisibleMemorySize"]);
                ramDisponible = Convert.ToDouble(resultado["FreePhysicalMemory"]);
            }
        }
    }

    double ramUsada = ramTotal - ramDisponible;

    double porcentajeRAM = ramTotal > 0
        ? (ramUsada / ramTotal) * 100
        : 0;

    return Results.Ok(new
    {
        usoCPU = Math.Round(usoCPU, 2),
        ramUsadaGB = Math.Round(ramUsada / 1024 / 1024, 2),
        ramDisponibleGB = Math.Round(ramDisponible / 1024 / 1024, 2),
        porcentajeRAM = Math.Round(porcentajeRAM, 2)
    });
});

// --------------------------------------------------
// PROCESOS ACTIVOS
// --------------------------------------------------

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
        procesos.OrderBy(
            p => p.GetType().GetProperty("nombre")?.GetValue(p)
        )
    );
});

// --------------------------------------------------
// EVENTOS Y ALERTAS
// --------------------------------------------------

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

// --------------------------------------------------
// VENTANA ACTIVA
// --------------------------------------------------

app.MapPost("/api/ventana-activa", (VentanaActiva datos) =>
{
    if (
        string.IsNullOrWhiteSpace(datos.Nombre) ||
        string.IsNullOrWhiteSpace(datos.Titulo)
    )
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

    ultimaActualizacionVentana = DateTime.UtcNow;
}

    return Results.Ok(new
    {
        mensaje = "Ventana activa recibida."
    });
});

app.MapGet("/api/ventana-activa", () =>
{
    lock (bloqueoVentana)
    {
        if (ultimaActualizacionVentana == null ||
            DateTime.UtcNow - ultimaActualizacionVentana.Value >
            TimeSpan.FromSeconds(8))
        {
            return Results.Ok(null);
        }

        return Results.Ok(ventanaActiva);
    }
});

// --------------------------------------------------
// INICIAR AGENTE
// --------------------------------------------------

EscribirLog("agente.log", "ControlPC Agent listo. Puerto HTTPS: 5055.");

app.Run();

public record VentanaActiva(
    string Nombre,
    string Titulo,
    int Pid
);
