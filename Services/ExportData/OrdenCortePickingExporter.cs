using System.Data;

namespace Ritrama2025.Services.ExportData;

public static class OrdenCortePickingExporter
{
    public static string CrearTxt(DataRow[] rollos, string numeroOrden, string escritorio)
    {
        ArgumentNullException.ThrowIfNull(rollos);
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroOrden);
        ArgumentException.ThrowIfNullOrWhiteSpace(escritorio);

        string numeroLimpio = numeroOrden.Trim();
        if (!numeroLimpio.All(char.IsDigit))
        {
            throw new ArgumentException("El numero de la orden debe contener solo digitos.", nameof(numeroOrden));
        }

        string[] codigos = rollos
            .Select(row => row["unique_code"]?.ToString()?.Trim() ?? string.Empty)
            .Where(codigo => codigo.StartsWith("RC", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (codigos.Length == 0)
        {
            throw new InvalidOperationException($"La orden {numeroOrden} no tiene rollos etiquetados con codigo RC.");
        }

        string carpetaDestino = Path.Combine(escritorio, "orderstopicking");
        Directory.CreateDirectory(carpetaDestino);

        string rutaArchivo = Path.Combine(carpetaDestino, $"OC{numeroLimpio}.txt");
        File.WriteAllLines(rutaArchivo, codigos);
        return rutaArchivo;
    }
}
