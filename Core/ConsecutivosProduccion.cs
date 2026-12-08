namespace Ritrama2025.Core;

/// <summary>
/// Semillas de los consecutivos de produccion que no arrancan en 1.
///
/// El contador vive en la tabla <c>control</c> (columna <c>par1</c>, filtro <c>COC</c> para la
/// Orden de Corte) y guarda siempre el ULTIMO numero entregado: cada llamada devuelve
/// guardado + 1. Por eso la semilla es el primer numero menos uno.
/// </summary>
public static class ConsecutivosProduccion
{
    /// <summary>
    /// Primer numero que entrega el consecutivo de la Orden de Corte: la primera OC de una
    /// base nueva es la 1000.
    /// </summary>
    public const int PrimerNumeroOC = 1000;

    /// <summary>
    /// Valor que debe quedar guardado en <c>control.par1</c> (filtro <c>COC</c>) para que la
    /// proxima OC sea <see cref="PrimerNumeroOC"/>. Tambien es el piso del contador: una fila
    /// atrasada (o sin inicializar) nunca entrega un numero menor.
    /// </summary>
    public const int SemillaOC = PrimerNumeroOC - 1;
}
