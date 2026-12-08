using System.Data;
using FluentAssertions;
using Ritrama2025.Services.ExportData;
using Xunit;

namespace Ritrama2025.Tests;

[Trait("Categoria", "Unit")]
public class OrdenCortePickingExporterTests
{
    [Fact]
    public void CrearTxt_CreaArchivoPorOrdenConSoloLosCodigosRcEnLineasSeparadas()
    {
        string escritorio = Path.Combine(Path.GetTempPath(), $"RitramaPicking-{Guid.NewGuid():N}");
        try
        {
            DataTable rollos = new();
            rollos.Columns.Add("unique_code", typeof(string));
            rollos.Rows.Add("RC12345");
            rollos.Rows.Add("  RC67890  ");
            rollos.Rows.Add("0");
            rollos.Rows.Add("otro codigo");

            string ruta = OrdenCortePickingExporter.CrearTxt(rollos.Select(), "1000", escritorio);

            ruta.Should().Be(Path.Combine(escritorio, "orderstopicking", "OC1000.txt"));
            File.ReadAllLines(ruta).Should().Equal("RC12345", "RC67890");
        }
        finally
        {
            if (Directory.Exists(escritorio))
            {
                Directory.Delete(escritorio, recursive: true);
            }
        }
    }

    [Fact]
    public void CrearTxt_ReemplazaElArchivoExistenteDeLaOrden()
    {
        string escritorio = Path.Combine(Path.GetTempPath(), $"RitramaPicking-{Guid.NewGuid():N}");
        try
        {
            string carpeta = Path.Combine(escritorio, "orderstopicking");
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, "OC1000.txt"), "RCANTERIOR");

            DataTable rollos = new();
            rollos.Columns.Add("unique_code", typeof(string));
            rollos.Rows.Add("RC1000");

            string ruta = OrdenCortePickingExporter.CrearTxt(rollos.Select(), "1000", escritorio);

            File.ReadAllLines(ruta).Should().Equal("RC1000");
        }
        finally
        {
            if (Directory.Exists(escritorio))
            {
                Directory.Delete(escritorio, recursive: true);
            }
        }
    }
}
