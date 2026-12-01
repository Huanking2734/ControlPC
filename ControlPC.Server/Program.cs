
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Obtener la clave de seguridad
var token = Environment.GetEnvironmentVariable("CONTROLPC_SERVER_TOKEN");

if (string.IsNullOrWhiteSpace(token))
{
    throw new InvalidOperationException(
        "No se encontró la clave de seguridad del servidor.");
}

// Proteger las solicitudes
app.Use(async (context, next) =>
{
    var recibido = context.Request.Headers["X-ControlPC-Token"].ToString();

    var claveCorrecta = System.Security.Cryptography.CryptographicOperations
        .FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(token),
            System.Text.Encoding.UTF8.GetBytes(recibido));

    if (!claveCorrecta)
    {
        context.Response.StatusCode = 401;
        await context.Response.WriteAsync("Acceso no autorizado.");
        return;
    }

    await next();
});

// Endpoint principal
app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        nombre = "ControlPC Server",
        estado = "Funcionando",
        version = "1.0"
    });
});

app.Run();
