using FluentAssertions;
using Ritrama2025.Core;
using Ritrama2025.Services.ProduccionService;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Pruebas de integración del contador interno de productos contra el SQL Server de pruebas/dev.
///
/// Cubren el bug del "contador que siempre daba 99999": el método usaba OUTPUT DELETED.par1
/// (el valor ANTES de sumar) y el semillero hacía INSERT con 99999 devolviendo 99999, de modo
/// que la siguiente llamada volvía a entregar 99999 y dos altas seguidas se quedaban con el
/// mismo código. Con INSERTED el valor guardado es siempre el último entregado.
/// </summary>
[Trait("Categoria", "Integracion")]
[Collection("BaseDeDatos")]
public class ConsecutivosServiceTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;
    private readonly ConsecutivosService _service;

    public ConsecutivosServiceTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _service = new ConsecutivosService(TestConfiguration.BuildServiceConfiguration());
    }

    [Fact]
    public void ConsecutivoProducto_EntregaElValorYaIncrementadoYNuncaRepite()
    {
        // Par1 es nvarchar en la base: se lee tal cual y se convierte.
        object? previo = _fixture.ExecuteScalar("SELECT par1 FROM control WHERE filter = 'PROD'");

        // Sin semillero, el propio servicio lo crea y el primer codigo entregado es 1;
        // con semillero, lo que toca es el valor guardado mas uno.
        int esperado = previo is null ? 1 : Convert.ToInt32(previo) + 1;

        int primero = _service.GetAndIncrementConsecProducto();
        primero.Should().Be(
            esperado,
            "el contador debe entregar el valor YA incrementado (INSERTED); con DELETED devolvia "
                + "el valor anterior y repetia el primer codigo");

        int segundo = _service.GetAndIncrementConsecProducto();
        segundo.Should().Be(
            primero + 1,
            "dos altas de producto seguidas no pueden repetir numero ni saltarse ninguno");
    }

    [Fact]
    public void ConsecutivoOC_EntregaElValorYaIncrementadoYNuncaRepite()
    {
        object? previo = _fixture.ExecuteScalar("SELECT par1 FROM control WHERE filter = 'COC'");
        int guardado = previo is null ? 0 : Convert.ToInt32(previo);

        // El contador nunca entrega un numero por debajo de la semilla: una fila atrasada
        // (o inexistente) arranca en la OC 1000.
        int esperado = Math.Max(guardado, ConsecutivosProduccion.SemillaOC) + 1;

        int primero = _service.GetAndIncrementConsecOC();
        primero.Should().Be(
            esperado,
            "el consecutivo de OC debe devolver el valor ya incrementado y no repetir el numero");
        primero.Should().BeGreaterThanOrEqualTo(
            ConsecutivosProduccion.PrimerNumeroOC,
            "la numeracion de la Orden de Corte arranca en 1000");

        int segundo = _service.GetAndIncrementConsecOC();
        segundo.Should().Be(
            primero + 1,
            "dos ordenes nuevas seguidas deben avanzar siempre en uno");
    }

    [Fact]
    public void ConsecutivoOC_SinFilaEnControl_ArrancaEnMil()
    {
        object? previo = _fixture.ExecuteScalar("SELECT par1 FROM control WHERE filter = 'COC'");
        try
        {
            _fixture.ExecuteNonQuery("DELETE FROM control WHERE filter = 'COC'");

            int primero = _service.GetAndIncrementConsecOC();
            primero.Should().Be(
                ConsecutivosProduccion.PrimerNumeroOC,
                "la primera OC de una base sin contador inicializado es la 1000");

            int segundo = _service.GetAndIncrementConsecOC();
            segundo.Should().Be(
                ConsecutivosProduccion.PrimerNumeroOC + 1,
                "el contador creado con la semilla sigue de a uno");
        }
        finally
        {
            // Restaurar el contador original para no dejar rastro en la base compartida.
            _fixture.ExecuteNonQuery("DELETE FROM control WHERE filter = 'COC'");
            if (previo is not null)
            {
                _fixture.ExecuteNonQuery(
                    "INSERT INTO control (filter, par1) VALUES ('COC', @p1)",
                    ("@p1", previo));
            }
        }
    }
}
