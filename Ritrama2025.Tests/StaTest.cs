namespace Ritrama2025.Tests;

/// <summary>
/// Ejecuta el codigo de una prueba en un hilo STA. Frm_Inventarios activa
/// AllowDrop en el control de pestanas y Control.SetAcceptDrops llama a OLE,
/// que exige un hilo STA; xUnit ejecuta las pruebas en MTA y ahi revienta.
/// </summary>
public static class StaTest
{
    /// <summary>
    /// Ejecuta la accion en un hilo STA y espera a que termine. Si la accion
    /// lanza, el error se vuelve a lanzar aqui con su tipo original, para que
    /// el fallo de la prueba se lea como lo que es.
    /// </summary>
    public static void Ejecutar(Action accion)
    {
        Exception? fallo = null;
        Thread hilo = new(() =>
        {
            try
            {
                accion();
            }
            catch (Exception ex)
            {
                fallo = ex;
            }
        });
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        hilo.Join();

        if (fallo is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fallo).Throw();
        }
    }
}
