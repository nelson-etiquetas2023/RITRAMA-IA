using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Todas las pruebas de Usuarios van en la MISMA coleccion, porque xUnit ejecuta de
/// forma secuencial lo que esta en una coleccion. Sin esto se pisarian entre si:
/// <c>SesionActual</c> es un estatico compartido, asi que la prueba "sin permiso" puede
/// encontrarse con la sesion que acaba de abrir otra prueba y fallar sin motivo. Mismo
/// criterio que ColeccionProductos; el resto del proyecto sigue ejecutandose en
/// paralelo.
///
/// La coleccion ademas monta <see cref="SilencioDialogosDeServicio"/>: con esto el unico
/// hilo que puede estar ejecutando pruebas de Usuarios es el de la coleccion, que corre
/// sola al final, y ServiceErrors no puede enseñar un MessageBox a medias.
/// </summary>
[CollectionDefinition("Usuarios", DisableParallelization = true)]
public class ColeccionUsuarios : ICollectionFixture<SilencioDialogosDeServicio>
{
}
