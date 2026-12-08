using Ritrama2025.Services.ProduccionService;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Apaga el canal de notificacion de <c>ServiceErrors</c> mientras dura la coleccion.
/// Ese canal acaba en <c>MessageBox.Show</c> por defecto, y un dialogo modal dentro
/// de una prueba deja el proceso de pruebas colgado hasta que vstest lo corta por tiempo de
/// inactividad (le pasaba a "Exportar_SiElServicioFallaSeAvisaYNoSeDaPorHecho" y a
/// "ElFiltroDeRolSobreviveAUnaRecargaDelListado"). El canal se repone al terminar para
/// no dejarlo apagado al resto del ensamblado.
///
/// Va en su propio fichero porque lo montan varias colecciones: la de Usuarios y la de
/// Productos. Sin eso, que una prueba de Productos abriera un MessageBox dependia de que
/// por casualidad otra coleccion hubiera silenciado el canal antes.
/// </summary>
public sealed class SilencioDialogosDeServicio : IDisposable
{
    private readonly Action<string> _notifyOriginal = ServiceErrors.Notify;

    public SilencioDialogosDeServicio() => ServiceErrors.Notify = _ => { };

    public void Dispose() => ServiceErrors.Notify = _notifyOriginal;
}
