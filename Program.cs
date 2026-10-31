using System;
using System.IO;

string nombrePC = Environment.MachineName;

string carpeta = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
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

Console.WriteLine("=== ControlPC ===");
Console.WriteLine();
Console.WriteLine("Nombre de la PC: " + nombrePC);
Console.WriteLine("ID de la PC: " + id);
Console.WriteLine();
Console.WriteLine("ControlPC se inicio correctamente.");

Console.ReadKey();
