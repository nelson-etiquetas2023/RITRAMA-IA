using FluentAssertions;
using Ritrama2025;
using Xunit;

namespace Ritrama2025.Tests;

public class EstadoInventarioMasterTests
{
    [Fact]
    public void Inventario_clasifica_consumido_total_y_desperdicio_por_porcentaje_restante()
    {
        string sql = R.QUERY.PRODUCTION.SQL_QUERY_SELECT_LOAD_ROLL_ID_INVENTARIO;

        // Consumido por completo (restante <= 0) => Consumido Total, no Desperdicio.
        sql.Should().Contain("<= 0 THEN 'Consumido Total'");
        sql.Should().NotContain("<= 0 THEN 'Agotado'");

        // Desperdicio: sobra > 0% y <= 5% del largo original (por porcentaje, no 100 pies fijo).
        sql.Should().Contain("<= 5 THEN 'Desperdicio'");
        sql.Should().Contain("NULLIF(a.Lenght, 0)");
        sql.Should().Contain("NULLIF(a.length, 0)");
        sql.Should().NotContain("<= 100 THEN 'Desperdicio'");

        // La consulta base (picker/reportes) mantiene el comportamiento original.
        R.QUERY.PRODUCTION.SQL_QUERY_SELECT_LOAD_ROLL_ID.Should().Contain("<= 0 THEN 'Agotado'");
    }
}
