using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Ritrama2025.Forms;
using Ritrama2025.Helpers;
using Sunny.UI;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// FormManager: el registro de formularios abiertos. El modulo de Inventarios lo
/// usa para avisar al catalogo de Productos de que acaba de crear productos
/// nuevos, para que el usuario los vea sin cerrar y reabrir la pestana.
/// </summary>
public class FormManagerTests
{
    /// <summary>Formulario tonto, solo para probar el registro de formularios abiertos.</summary>
    private sealed class FormularioDePrueba : Form
    {
    }

    [Fact]
    public void Obtener_DeUnFormularioQueNoEstaAbierto_DevuelveNull()
    {
        FormManager manager = new(new ServiceCollection().BuildServiceProvider());

        manager.Obtener<FrmProductos>().Should().BeNull("el formulario no se ha abierto nunca");
    }

    [Fact]
    public void Obtener_DevuelveElFormularioQueEstaAbierto()
    {
        ServiceCollection servicios = new();
        servicios.AddTransient<FormularioDePrueba>();
        FormManager manager = new(servicios.BuildServiceProvider());

        // Con host: el formulario se muestra dentro de una pestana, sin ventana.
        manager.HostTabControl = new UITabControl();

        FormularioDePrueba abierto = manager.ShowForm<FormularioDePrueba>()!;

        try
        {
            manager.Obtener<FormularioDePrueba>().Should().BeSameAs(abierto,
                "el modulo de Inventarios tiene que poder localizar el catalogo de Productos abierto");
        }
        finally
        {
            manager.CleanupForm(abierto);
        }
    }
}
