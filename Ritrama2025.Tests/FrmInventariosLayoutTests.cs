using System.Drawing;
using System.Windows.Forms;
using FluentAssertions;
using Ritrama2025.Forms;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// El modulo de Inventarios se incrusta en la pestana central del Main, pero su
/// contenido esta disenado para 1026 px. En pantallas mas anchas no debe
/// estirarse hasta el borde y en pantallas mas angostas los grupos de opciones
/// no deben quedar fuera del area visible.
/// </summary>
[Trait("Categoria", "Unit")]
public class FrmInventariosLayoutTests
{
    private const int AnchoDiseno = 1026;

    private static void EnHiloSta(Action accion) => StaTest.Ejecutar(accion);

    private static Frm_Inventarios CrearFormulario(int ancho, int alto, string? pagina = null)
    {
        Frm_Inventarios form = new(null!, null!, null!, null!, null)
        {
            TopLevel = false,
            FormBorderStyle = FormBorderStyle.None,
            ClientSize = new Size(ancho, alto)
        };
        form.CreateControl();

        if (pagina is not null)
        {
            TabControl tabs = form.Controls.Find("TabPages_Inventario", true)
                .OfType<TabControl>()
                .Single();
            TabPage? destino = tabs.TabPages.Cast<TabPage>()
                .FirstOrDefault(p => p.Name == pagina);
            destino.Should().NotBeNull($"el formulario debe contener la pagina {pagina}");
            tabs.SelectedTab = destino;
        }

        AplicarLayout(form);
        return form;
    }

    private static void AplicarLayout(Frm_Inventarios form)
    {
        form.PerformLayout();
        foreach (Control hijo in form.Controls)
        {
            hijo.PerformLayout();
        }

        TabControl? tabs = form.Controls.Find("TabPages_Inventario", true)
            .OfType<TabControl>()
            .SingleOrDefault();
        tabs?.PerformLayout();
        tabs?.SelectedTab?.PerformLayout();
    }

    private static Control Control(Frm_Inventarios form, string nombre)
    {
        Control? control = form.Controls.Find(nombre, true).FirstOrDefault();
        control.Should().NotBeNull($"el formulario debe contener el control {nombre}");
        return control!;
    }

    [Fact]
    public void Contenedor_EnVentanaAncha_SeLimitaAlAnchoDeDisenoYAlineaALaIzquierda()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(1600, 800);

            Control panel = Control(form, "panelContenedorModulo");

            panel.Width.Should().Be(AnchoDiseno,
                "el contenido no debe ocupar todo el ancho de la pantalla");
            panel.Left.Should().Be(0,
                "el contenedor debe quedar alineado a la izquierda");
            Control(form, "PANEL_TITULO").Parent.Should().BeSameAs(panel);
            Control(form, "barra_herramientas").Parent.Should().BeSameAs(panel);
            Control(form, "TabPages_Inventario").Parent.Should().BeSameAs(panel);
        });
    }

    [Fact]
    public void Contenedor_EnVentanaAngosta_UsaElAnchoDisponibleDelFormulario()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(900, 700);

            Control panel = Control(form, "panelContenedorModulo");

            panel.Width.Should().Be(900);
            panel.Left.Should().Be(0);
        });
    }

    [Fact]
    public void CargarInventario_EnAnchoDeDiseno_MantieneOpcionesDentroDelContenedor()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(AnchoDiseno, 799, "tabPage5");
            Control pagina = Control(form, "tabPage5");
            Control groupBox1 = Control(form, "groupBox1");
            Control groupBox8 = Control(form, "groupBox8");
            Control filtro = Control(form, "groupBox7");
            Control grid = Control(form, "Grid_Items");
            Control log = Control(form, "txt_log_notifications");
            Control guardar = Control(form, "btn_saveDatabase");

            pagina.DisplayRectangle.Width.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width,
                "la pagina no debe necesitar scroll horizontal");
            groupBox1.Width.Should().Be(999);
            foreach (Control control in new[] { groupBox8, filtro, grid, log, guardar })
            {
                control.Right.Should().BeLessThanOrEqualTo(groupBox1.ClientSize.Width,
                    $"{control.Name} no debe sobresalir del contenedor de Cargar Inventario");
            }

            groupBox8.Bounds.IntersectsWith(grid.Bounds).Should().BeFalse(
                "validaciones debe quedar debajo de la grilla, no montado sobre ella");
            groupBox8.Bounds.IntersectsWith(filtro.Bounds).Should().BeFalse(
                "validaciones no debe pisar el filtro");
            log.Bounds.IntersectsWith(grid.Bounds).Should().BeFalse(
                "notificaciones debe quedar debajo de la grilla");
            log.Bounds.IntersectsWith(filtro.Bounds).Should().BeFalse(
                "notificaciones no debe pisar el filtro");
            log.Top.Should().BeGreaterThanOrEqualTo(groupBox8.Bottom + 8,
                "notificaciones debe quedar debajo de validaciones");
        });
    }

    [Fact]
    public void CargarInventario_EnVentanaAngosta_ReubicaOpcionesSinDesbordar()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(900, 700, "tabPage5");
            Control pagina = Control(form, "tabPage5");
            Control groupBox1 = Control(form, "groupBox1");
            Control groupBox8 = Control(form, "groupBox8");
            Control filtro = Control(form, "groupBox7");
            Control grid = Control(form, "Grid_Items");
            Control log = Control(form, "txt_log_notifications");
            Control guardar = Control(form, "btn_saveDatabase");

            pagina.DisplayRectangle.Width.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width,
                "la pagina no debe necesitar scroll horizontal");
            groupBox1.Right.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width);
            groupBox8.Right.Should().BeLessThanOrEqualTo(groupBox1.ClientSize.Width);
            filtro.Right.Should().BeLessThanOrEqualTo(groupBox1.ClientSize.Width);
            grid.Right.Should().BeLessThanOrEqualTo(groupBox1.ClientSize.Width);
            log.Right.Should().BeLessThanOrEqualTo(groupBox1.ClientSize.Width);
            guardar.Right.Should().BeLessThanOrEqualTo(groupBox1.ClientSize.Width);

            groupBox8.Top.Should().BeGreaterThan(480,
                "al no caber al lado de los datos, las opciones bajan a una segunda fila");
            groupBox8.Bounds.IntersectsWith(grid.Bounds).Should().BeFalse(
                $"validaciones debe quedar debajo de la grilla (validaciones={groupBox8.Bounds}, "
                + $"grilla={grid.Bounds}, pagina={pagina.ClientSize.Width}, formulario={form.ClientSize.Width})");
            groupBox8.Bounds.IntersectsWith(filtro.Bounds).Should().BeFalse(
                "validaciones no debe pisar el filtro");
            log.Bounds.IntersectsWith(grid.Bounds).Should().BeFalse(
                "notificaciones debe quedar debajo de la grilla");
            log.Bounds.IntersectsWith(filtro.Bounds).Should().BeFalse(
                "notificaciones no debe pisar el filtro");
            log.Top.Should().BeGreaterThan(groupBox8.Bottom,
                "las notificaciones deben quedar debajo de las opciones reubicadas");
            guardar.Top.Should().BeGreaterThan(log.Bottom,
                "los botones de accion bajan despues de las notificaciones");
            groupBox1.Height.Should().BeGreaterThanOrEqualTo(guardar.Bottom + 14,
                "el contenedor debe crecer para que los botones no queden cortados");
        });
    }

    [Theory]
    [InlineData(900, 700)]
    [InlineData(1026, 800)]
    [InlineData(1366, 768)]
    public void CargarInventario_ControlesVisiblesNoSeSuperponen(int ancho, int alto)
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(ancho, alto, "tabPage5");
            Control grupo = Control(form, "groupBox1");
            Stack<Control> contenedores = new();
            contenedores.Push(grupo);
            while (contenedores.Count > 0)
            {
                Control contenedor = contenedores.Pop();
                Control[] controlesVisibles = contenedor.Controls.Cast<Control>()
                    .Where(control => control.Visible && control.Width > 0 && control.Height > 0)
                    .ToArray();

                for (int i = 0; i < controlesVisibles.Length; i++)
                {
                    if (controlesVisibles[i].HasChildren)
                    {
                        contenedores.Push(controlesVisibles[i]);
                    }

                    for (int j = i + 1; j < controlesVisibles.Length; j++)
                    {
                        controlesVisibles[i].Bounds.IntersectsWith(controlesVisibles[j].Bounds)
                            .Should().BeFalse(
                                $"{controlesVisibles[i].Name} y {controlesVisibles[j].Name} no deben "
                                + $"superponerse en una ventana de {ancho}x{alto}");
                    }
                }
            }
        });
    }

    [Fact]
    public void RollosCortados_EnVentanaAngosta_MantieneBuscarLimpiarYGrillaDentro()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(900, 700, "Page_RolloCortado");
            Control pagina = Control(form, "Page_RolloCortado");
            Control grid = Control(form, "GridRollosCortados");
            Control buscar = Control(form, "bot_buscar_cor");
            Control limpiar = Control(form, "bto_limpiar_cor");
            Control buscador = Control(form, "txt_buscar_cor");

            foreach (Control control in new[] { grid, buscar, limpiar, buscador })
            {
                control.Right.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width,
                    $"{control.Name} debe quedar dentro del ancho de Rollos Cortados");
            }

            pagina.DisplayRectangle.Width.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width,
                "la pagina no debe necesitar scroll horizontal");
        });
    }

    [Fact]
    public void Master_EnVentanaAngosta_MantieneLaGrillaDentroYEvitaTituloDesbordado()
    {
        EnHiloSta(() =>
        {
            using Frm_Inventarios form = CrearFormulario(900, 700, "tabPage1");
            Control pagina = Control(form, "tabPage1");
            Control grid = Control(form, "GridMaster");
            Control titulo = Control(form, "label11");
            Control buscador = Control(form, "btn_buscar");
            Control cargando = Control(form, "panel_loading");

            grid.Right.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width);
            buscador.Right.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width);
            cargando.Right.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width);
            pagina.DisplayRectangle.Width.Should().BeLessThanOrEqualTo(pagina.ClientSize.Width,
                "la pagina no debe necesitar scroll horizontal");
            (titulo.Visible == false || titulo.Right <= pagina.ClientSize.Width)
                .Should().BeTrue("el titulo decorativo no debe forzar scroll horizontal");
        });
    }
}
