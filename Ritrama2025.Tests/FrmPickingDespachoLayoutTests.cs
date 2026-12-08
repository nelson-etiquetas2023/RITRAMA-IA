using System.Data;
using FluentAssertions;
using Ritrama2025.Forms;
using Ritrama2025.Models;
using Ritrama2025.Services.CommonService;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Prueba estructural de la ventana de Picking del modulo Despacho (FrmPickingDespacho).
/// No toca base de datos: construye el formulario con un stub de ICommonService y lo
/// muestra en un hilo STA para leer las posiciones REALES despues del pipeline de
/// carga de WinForms (autoscale incluido), que es donde los botones terminaban
/// montados unos sobre otros.
/// </summary>
public class FrmPickingDespachoLayoutTests
{
    /// <summary>
    /// ICommonService en memoria: el formulario solo lo asigna en el constructor; nada
    /// del pipeline de layout lo usa. Los metodos quedan vacios para que cualquier uso
    /// accidental del formulario mostrado no reviente.
    /// </summary>
    private sealed class CommonServiceStub : ICommonService
    {
        public Task<List<RolloCortado>> GetDataRolloCortado(List<RolloCortado> lista) => Task.FromResult(lista);

        public void SaveTransportEntity(string Id, string Name) { }

        public void DeleteTransportEntity(string Id) { }

        public void SaveChoferEntity(string Id, string Name) { }

        public void DeleteChoferEntity(string Id) { }

        public void SaveCamionEntity(string Id, string Name) { }

        public void DeleteCamionEntity(string Id) { }

        public void SaveProvaiderEntity(string Id, string Name) { }

        public void DeleteProvaiderEntity(string Id) { }

        public void SavePersonEntity(string Id, string Name) { }

        public void DeletePersonEntity(string Id) { }

        public void SaveOperatorEntity(string Id, string Name) { }

        public void DeleteOperatorEntity(string Id) { }

        public void SaveCustomerEntity(string Id, string Name) { }

        public void SaveVendedorEntity(string Id, string Name) { }

        public bool DocumentCheckWriteOC(DocumentCheckOC doc) => true;

        public DocumentCheckOC DocumentCheckReadOC(string oc) => new();

        public RolloCortado SearchCodigoUnico(string id) => new();
    }

    /// <summary>
    /// Muestra el formulario sin abrir una ventana real (mismo patron que FrmProductos y
    /// Frm_Inventarios): TopLevel = false evita la ventana; Show() ejecuta el Load y con
    /// eso el pipeline completo de escala de WinForms, que es lo que desordena el layout.
    /// </summary>
    private static FrmPickingDespacho MostrarFormulario()
    {
        FrmPickingDespacho form = new(new CommonServiceStub())
        {
            TopLevel = false,
        };
        form.Show();
        Application.DoEvents();
        return form;
    }

    /// <summary>Los 7 controles top-level que el diseniador declara para esta ventana.</summary>
    private static List<Control> ControlesDiseniador(FrmPickingDespacho form)
    {
        string[] nombres =
        [
            "groupBox1", "groupBox2", "tabControl1",
            "BOT_DESPACHAR", "BOT_LEER_TXT", "BOT_ELIMINAR_RENGLON", "BOT_CARGAR_RESERVA",
        ];
        return [.. nombres.Select(n => form.Controls.Find(n, false).Single())];
    }

    [Fact]
    public void ElLayoutDelPickingNoSuperponeControles()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmPickingDespacho form = MostrarFormulario();
            List<Control> controles = ControlesDiseniador(form);

            for (int i = 0; i < controles.Count; i++)
            {
                for (int j = i + 1; j < controles.Count; j++)
                {
                    Control a = controles[i];
                    Control b = controles[j];
                    a.Bounds.IntersectsWith(b.Bounds).Should().BeFalse(
                        $"{a.Name} y {b.Name} no deben superponerse (a={a.Bounds}, b={b.Bounds}, " +
                        $"formulario={form.ClientSize}, escala = {form.DeviceDpi} dpi, " +
                        $"fuente={form.Font.FontFamily.Name} {form.Font.Size})");
                }
            }

            foreach (Control control in controles)
            {
                control.Right.Should().BeLessThanOrEqualTo(form.ClientSize.Width,
                    $"{control.Name} debe quedar dentro del area cliente");
            }
        });
    }
}
