using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Todas las pruebas que tocan la base de datos van en la MISMA coleccion,
/// porque xUnit ejecuta de forma secuencial lo que esta en una coleccion.
///
/// Sin esto se pisan entre si: las clases usan IClassFixture&lt;DatabaseFixture&gt;, que
/// crea una instancia por clase, pero todas apuntan a la MISMA base de pruebas. Dos
/// clases podian escribir a la vez en las mismas filas (MasterInic, control, producto) y
/// una se comia el cambio de la otra: el fallo era intermitente y no dependia del codigo
/// bajo prueba, sino del orden en que casualmente se ejecutaran.
///
/// OJO: esta coleccion NO lleva DisableParallelization. Con el, las pruebas de base de
/// datos se ejecutarian al final y solas, y el resto del ensamblado las esperaria: se
/// ha visto como el proceso de pruebas se colgaba en una prueba de Productos que abria
/// un MessageBox de ServiceErrors, porque el canal de error ya no estaba silenciado
/// (lo silencia el DatabaseFixture al construirse, y todavia no se habia construido).
/// Lo que hace falta es que estas clases no corran en paralelo ENTRE SI, no que
/// bloqueen a las demas.
/// </summary>
[CollectionDefinition("BaseDeDatos")]
public class ColeccionBaseDeDatos
{
}
