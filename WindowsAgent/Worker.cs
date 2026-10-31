
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        string nombrePC = Environment.MachineName;

        string carpeta = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.CommonApplicationData),
            "ControlPC"
        );

        Directory.CreateDirectory(carpeta);

        string archivoID = Path.Combine(carpeta, "id.txt");

        string id;

        if (File.Exists(archivoID))
        {
            id = File.ReadAllText(archivoID);
        }
        else
        {
            id = Guid.NewGuid().ToString();
            File.WriteAllText(archivoID, id);
        }

        _logger.LogInformation("ControlPC iniciado");
        _logger.LogInformation("Nombre de PC: {Nombre}", nombrePC);
        _logger.LogInformation("ID de PC: {ID}", id);

        while (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "ControlPC sigue funcionando correctamente."
            );

            await Task.Delay(
                TimeSpan.FromSeconds(30),
                stoppingToken
            );
        }
    }
}
