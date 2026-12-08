using FluentAssertions;
using Ritrama2025.Forms;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// El modulo de Inventarios posiciona su contenido en absoluto (grids y groupBox
/// con alto fijo), de modo que en pantallas de baja resolucion el borde inferior
/// se sale del area visible y queda inalcanzable. Cada pagina de pestana debe
/// poder desplazarse verticalmente.
/// </summary>
[Trait("Categoria", "Unit")]
public class FrmInventariosScrollTests
{
    /// <summary>
    /// Alto util de contenido del modulo en una pantalla de baja resolucion. Es
    /// el area que queda tras el cromo fijo, restando la barra verde del modulo
    /// (43 px), la cabecera de pestanas del modulo (30 px), la cabecera de
    /// pestanas del host (~36 px) y la cabecera del host (35 px):
    /// 1366x768 deja ~584 px y 1280x720 deja ~536 px. Se usa el menor de los
    /// dos para que la comprobacion valga en cualquiera de las dos.
    /// </summary>
    private const int AltoUtilBajaResolucion = 530;

    /// <summary>
    /// Ejecuta la accion en un hilo STA. Frm_Inventarios activa AllowDrop en el
    /// control de pestanas y Control.SetAcceptDrops llama a OLE, que exige un
    /// hilo STA; xUnit ejecuta las pruebas en MTA y ahi revienta.
    /// </summary>
    private static void EnHiloSta(Action accion) => StaTest.Ejecutar(accion);

    /// <summary>
    /// El constructor solo asigna los servicios (no los usa), asi que el
    /// formulario puede construirse sin dependencias reales.
    /// </summary>
    private static Frm_Inventarios CrearFormulario()
        => new(null!, null!, null!, null!, null);

    private static TabPage Pagina(Frm_Inventarios form, string nombre)
        => (TabPage)form.Controls.Find(nombre, true).Single();

    /// <summary>
    /// Alto que ocupa el contenido de la pagina: borde inferior del hijo mas
    /// bajo. Las paginas vacias ocupan 0.
    /// </summary>
    private static int AltoContenido(TabPage pagina)
        => pagina.Controls.Cast<Control>().Select(c => c.Bottom).DefaultIfEmpty(0).Max();

    [Theory]
    [InlineData("tabPage1")]          // Master
    [InlineData("tabPage2")]          // Graphics
    [InlineData("tabPage3")]          // Hojas
    [InlineData("Page_RolloCortado")] // Rollos Cortados
    [InlineData("tabPage5")]          // Cargar Inventario
    [InlineData("tabPage6")]          // Notificaciones
    public void Pagina_HabilitaScrollVertical(string nombre)
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario();

            Pagina(form, nombre).AutoScroll.Should().BeTrue(
                $"la pagina {nombre} debe permitir desplazamiento vertical");
        });
    }

    [Theory]
    [InlineData("tabPage1")]
    [InlineData("tabPage2")]
    [InlineData("tabPage3")]
    [InlineData("Page_RolloCortado")]
    [InlineData("tabPage5")]
    [InlineData("tabPage6")]
    public void ContenidoQueNoCabe_EnBajaResolucion_TieneScrollVertical(string nombre)
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario();
            TabPage pagina = Pagina(form, nombre);

            int contenido = AltoContenido(pagina);
            if (contenido > AltoUtilBajaResolucion)
            {
                pagina.AutoScroll.Should().BeTrue(
                    $"el contenido de {nombre} llega a {contenido} px y el area util es de "
                    + $"{AltoUtilBajaResolucion} px: sin scroll el borde inferior quedaria cortado");
            }
        });
    }

    [Fact]
    public void PestanasConFormatos_ExcedenElAltoUtilEnBajaResolucion()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario();

            // Documenta el problema que motiva el scroll. Si deja de cumplirse,
            // hay que reevaluar el AltoUtilBajaResolucion.
            AltoContenido(Pagina(form, "Page_RolloCortado"))
                .Should().BeGreaterThan(AltoUtilBajaResolucion,
                    "la pestana Rollos Cortados no cabe en una pantalla de baja resolucion");
            AltoContenido(Pagina(form, "tabPage5"))
                .Should().BeGreaterThan(AltoUtilBajaResolucion,
                    "la pestana Cargar Inventario no cabe en una pantalla de baja resolucion");
        });
    }
}
