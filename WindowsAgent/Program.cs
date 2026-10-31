using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseWindowsService(options =>
{
    options.ServiceName = "ControlPC";
});

// Por ahora, aceptar conexiones solamente desde esta PC
builder.WebHost.UseUrls("http://127.0.0.1:5055");

var app = builder.Build();

// Obtener el nombre de Windows
string nombrePC = Environment.MachineName;

// Ubicación donde guardamos el ID
string carpeta = Path.Combine(
    Environment.GetFolderPath(
        Environment.SpecialFolder.CommonApplicationData),
    "ControlPC"
);

Directory.CreateDirectory(carpeta);

string archivoID = Path.Combine(carpeta, "id.txt");

// Leer el ID existente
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

// Primera función de nuestra API
app.MapGet("/api/status", () =>
{
    return Results.Ok(new
    {
        nombre = nombrePC,
        identificador = id,
        estado = "Funcionando",
        version = "0.1"
    });
});

app.Run();
