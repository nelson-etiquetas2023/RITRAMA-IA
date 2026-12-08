using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using FluentAssertions;
using Ritrama2025.Forms;
using Sunny.UI;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Bug: al abrir el modulo de Orden de Corte se veia un "pantallazo" naranja.
/// El primer frame se pintaba con los colores naranjas del disenador porque
/// SunnyUI solo reaplica el estilo a los hijos en OnShown/Render, es decir
/// DESPUES del primer pintado. El form debe estar verde claro desde el primer frame.
/// </summary>
[Trait("Categoria", "Unit")]
public class FrmOrdenCorteTemaVerdeTests
{
    private static readonly Color Verde = Color.FromArgb(110, 190, 40);
    private static readonly Color VerdeClaro = Color.FromArgb(225, 240, 210);
    private static readonly Color NaranjaViejo = Color.FromArgb(235, 109, 14);

    private static FrmOrdenCorte CrearFormulario()
    {
        // Los servicios no se usan en el constructor: solo se asignan.
        FrmOrdenCorte form = new(null!, null!, null!, null!)
        {
            TopLevel = false,
            FormBorderStyle = FormBorderStyle.None,
            ClientSize = new Size(1026, 799)
        };
        form.CreateControl();
        return form;
    }

    private static UIDataGridView Grid(FrmOrdenCorte form, string nombre)
    {
        UIDataGridView? grid = form.Controls.Find(nombre, true).OfType<UIDataGridView>().SingleOrDefault();
        grid.Should().NotBeNull($"el formulario debe contener la grilla {nombre}");
        return grid!;
    }

    [Fact]
    public void Constructor_DejaElTituloYLasGrillasEnVerdeAntesDeMostrar()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmOrdenCorte form = CrearFormulario();

            form.TitleColor.Should().Be(Verde,
                "el titulo debe pintarse verde desde el primer frame");

            foreach (string nombre in new[] { "grid_cortes", "grid_items" })
            {
                UIDataGridView grid = Grid(form, nombre);
                grid.ColumnHeadersDefaultCellStyle.BackColor.Should().Be(Verde,
                    $"el encabezado de {nombre} no puede salir con el color del disenador");
                grid.AlternatingRowsDefaultCellStyle.BackColor.Should().Be(VerdeClaro,
                    $"las filas alternas de {nombre} deben ser verde claro");
                grid.DefaultCellStyle.SelectionBackColor.Should().Be(Verde,
                    $"la seleccion de {nombre} debe ser verde");
                grid.EnableHeadersVisualStyles.Should().BeFalse(
                    "con estilos visuales del sistema el encabezado ignora el color asignado");
            }
        });
    }

    [Fact]
    public void ReaplicarTema_RestauraElVerdeSiSunnyUILoPisoConNaranja()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmOrdenCorte form = CrearFormulario();
            UIDataGridView grid = Grid(form, "grid_cortes");

            // Simula el re-estilizado global de SunnyUI (UIStyleManager del Main),
            // que es exactamente lo que producia el flash naranja.
            grid.ColumnHeadersDefaultCellStyle.BackColor = NaranjaViejo;
            grid.AlternatingRowsDefaultCellStyle.BackColor = NaranjaViejo;
            form.TitleColor = NaranjaViejo;

            form.ReaplicarTema();

            form.TitleColor.Should().Be(Verde);
            grid.ColumnHeadersDefaultCellStyle.BackColor.Should().Be(Verde);
            grid.AlternatingRowsDefaultCellStyle.BackColor.Should().Be(VerdeClaro);
        });
    }

    [Fact]
    public void Disenador_NoConservaColoresNaranjas()
    {
        string disenador = LeerFuente("Forms", "FrmOrdenCorte.Designer.cs");

        foreach (string naranja in new[]
                 {
                     "235, 109, 14",
                     "255, 239, 230",
                     "220, 155, 40",
                     "253, 249, 241",
                     "227, 175, 83",
                     "176, 124, 32"
                 })
        {
            disenador.Should().NotContain(naranja,
                $"el disenador es el primer frame visible: {naranja} reintroduce el flash naranja");
        }
    }

    [Fact]
    public void GridCortes_SoloLaColumnaItEsDeSoloLectura()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmOrdenCorte form = CrearFormulario();
            form.Show();
            MethodInfo configurarGrid = typeof(FrmOrdenCorte)
                .GetMethod("ConfigurarGridCortes", BindingFlags.Instance | BindingFlags.NonPublic)!;

            configurarGrid.Invoke(form, null);

            UIDataGridView grid = Grid(form, "grid_cortes");
            MethodInfo habilitarEdicion = typeof(FrmOrdenCorte)
                .GetMethod("HabilitarEdicionGridCortes", BindingFlags.Instance | BindingFlags.NonPublic)!;
            habilitarEdicion.Invoke(form, null);
            grid.Columns["it"]!.ReadOnly.Should().BeTrue();
            grid.Columns["width"]!.ReadOnly.Should().BeFalse();
            grid.Columns["lenght"]!.ReadOnly.Should().BeFalse();
            grid.Columns["msi"]!.ReadOnly.Should().BeFalse();

            grid.Rows.Add();
            grid.CurrentCell = grid.Rows[0].Cells["it"];
            Application.DoEvents();
            grid.CurrentCell!.OwningColumn!.Name.Should().Be("width",
                "It. solo informa el numero de corte y no debe quedar seleccionado");
            grid.Rows[0].Cells["it"].Selected.Should().BeFalse();
        });
    }

    [Fact]
    public void GuardarOrden_MuestraElOverlayConElMensajeGuardandoDatos()
    {
        string fuente = LeerFuente("Forms", "FrmOrdenCorte.cs");

        fuente.Should().Contain("Toggleloading(true, \"Guardando los datos...\")",
            "el guardado debe avisar con el mismo overlay del loading y el texto \"Guardando los datos...\"");
        fuente.Should().NotContain("Guardando orden...",
            "el texto del overlay al guardar debe ser \"Guardando los datos...\"");
        fuente.Should().NotContain("Se actualizo la orden de corte correctamente.",
            "la confirmacion del guardado la da el overlay verde, no un MessageBox");
        fuente.Should().Contain("const int minimoMs = 1500",
            "el overlay de guardado debe quedar visible al menos 1.5 segundos para leerse");
    }

    [Fact]
    public void OverlayDeGuardado_MuestraElTextoConElEstiloDelMensajeDeCarga()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmOrdenCorte form = CrearFormulario();
            form.Show();

            MethodInfo toggle = typeof(FrmOrdenCorte)
                .GetMethod("Toggleloading", BindingFlags.Instance | BindingFlags.NonPublic)!;
            toggle.Invoke(form, new object?[] { true, "Guardando los datos..." });

            form.PerformLayout();
            Panel overlay = form.Controls.OfType<Panel>()
                .Single(p => p.Controls.OfType<Label>().Any(l => l.Text == "Guardando los datos..."));
            overlay.PerformLayout();

            overlay.Visible.Should().BeTrue();
            overlay.BackColor.Should().Be(Color.White,
                "el mensaje usa la misma ventana blanca redondeada que el FrmLoading de entrada");

            Label mensaje = overlay.Controls.OfType<Label>().Single();
            mensaje.Text.Should().Be("Guardando los datos...");
            mensaje.Visible.Should().BeTrue();
            mensaje.ForeColor.Should().Be(Verde,
                "el texto va en verde, igual que el mensaje \"Cargando datos...\"");
            mensaje.Font.Size.Should().Be(11f);
            mensaje.Bounds.Width.Should().Be(340);
            mensaje.Bounds.Height.Should().Be(60);
            mensaje.Bounds.X.Should().Be(0);
            mensaje.Bounds.Y.Should().Be(35,
                "el mensaje debe quedar centrado verticalmente respecto a toda la ventana");
            mensaje.TextAlign.Should().Be(ContentAlignment.MiddleCenter,
                "el mensaje debe quedar centrado horizontal y verticalmente");
            mensaje.Bounds.Width.Should().BeGreaterThan(0);
            mensaje.Bounds.Height.Should().BeGreaterThan(0);

            // Regresion: antes habia un panel verde opaco encima del texto y solo se veia
            // el fondo verde, sin letras.
            foreach (Control hermano in overlay.Controls)
            {
                if (ReferenceEquals(hermano, mensaje))
                {
                    continue;
                }

                hermano.Bounds.IntersectsWith(mensaje.Bounds).Should().BeFalse(
                    $"{hermano.GetType().Name} no debe tapar el texto del mensaje");
            }

            toggle.Invoke(form, new object?[] { false, null });
            overlay.Visible.Should().BeFalse("al terminar el guardado el mensaje se oculta");
            form.Hide();
        });
    }

    private static string LeerFuente(params string[] partes)
    {
        string[] raices = new[]
        {
            Directory.GetCurrentDirectory(),
            AppDomain.CurrentDomain.BaseDirectory
        };

        foreach (string raiz in raices)
        {
            string? actual = raiz.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(actual); i++)
            {
                string candidato = Path.Combine(actual, Path.Combine(partes));
                if (File.Exists(candidato))
                {
                    return File.ReadAllText(candidato);
                }

                actual = Path.GetDirectoryName(actual);
            }
        }

        string fallback = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(partes)));
        return File.ReadAllText(fallback);
    }
}
