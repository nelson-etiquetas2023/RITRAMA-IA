using System.Data;
using System.Reflection;
using FluentAssertions;
using Ritrama2025.Core;
using Ritrama2025.Forms;
using Ritrama2025.Models;
using Ritrama2025.Services.InventarioService;
using Xunit;

namespace Ritrama2025.Tests;

/// <summary>
/// Guardado de la pestana Cargar Inventario: el conteo de lo que se guardo, lo
/// que se omisio por ya existir y lo que fallo, el mensaje que ve el usuario y
/// el cartel de "cargando". No toca base de datos: el servicio va con un stub.
/// </summary>
[Trait("Categoria", "Unit")]
public class FrmInventariosGuardadoTests
{
    /// <summary>
    /// Servicio de inventario sin base de datos: decide que rollid ya existe y
    /// que guardado falla, y apunta lo que se le pidio guardar.
    /// </summary>
    private sealed class InventarioServiceStub : IInventarioService
    {
        /// <summary>Rollids que ya estan en la base de datos.</summary>
        public HashSet<string> RollidsExistentes { get; } = [];

        /// <summary>Rollids que el servicio no consigue guardar.</summary>
        public HashSet<string> RollidsConFallo { get; } = [];

        /// <summary>
        /// Product_ids que ya estan en la base de datos. El alta de productos que
        /// no existian vuelve a comprobarlos antes de insertar.
        /// </summary>
        public HashSet<string> ProductosExistentes { get; } = [];

        /// <summary>
        /// Product_ids que el servicio no consigue crear. El alta de productos que
        /// no existian va por product_id (el rollid no se usa ahi).
        /// </summary>
        public HashSet<string> ProductosConFallo { get; } = [];

        /// <summary>Rollids de los masters que se le pidieron guardar.</summary>
        public List<string> MastersGuardados { get; } = [];

        /// <summary>Rollids de los rollos cortados que se le pidieron guardar.</summary>
        public List<string> RollosGuardados { get; } = [];

        /// <summary>Orden de las operaciones, para comprobar que el alta va antes del guardado.</summary>
        public List<string> OrdenOperaciones { get; } = [];

        public bool SaveMasterInitialDB(ProductMAP producto)
        {
            if (RollidsConFallo.Contains(producto.Rollid))
            {
                return false;
            }
            MastersGuardados.Add(producto.Rollid);
            OrdenOperaciones.Add("master:" + producto.Rollid);
            return true;
        }

        public bool SaveRolloCortado(RolloCortado rollo)
        {
            if (RollidsConFallo.Contains(rollo.Roll_Id))
            {
                return false;
            }
            RollosGuardados.Add(rollo.Roll_Id);
            OrdenOperaciones.Add("rollo:" + rollo.Roll_Id);
            return true;
        }

        public bool ValidRollId(string rollid) => RollidsExistentes.Contains(rollid);

        public bool ValidProductid(string id) => ProductosExistentes.Contains(id);

        public bool InsertProduct(Product producto)
        {
            if (ProductosConFallo.Contains(producto.Product_id))
            {
                return false;
            }
            ProductosGuardados.Add(producto.Product_id);
            ProductosCreados.Add(producto);
            OrdenOperaciones.Add("producto:" + producto.Product_id);
            ProductosExistentes.Add(producto.Product_id);
            return true;
        }

        /// <summary>Product_ids de los productos que se le pidieron crear.</summary>
        public List<string> ProductosGuardados { get; } = [];

        /// <summary>Productos completos que se le pidieron crear, para mirar su categoria.</summary>
        public List<Product> ProductosCreados { get; } = [];

        // El resto no interviene en el guardado: que no toque la base de datos.
        public Result CrearPlantillaMaster(string pathFileName) => Result.Success();
        public Task<DataTable?> BuscarMasterInventario(string? rollid, string? productId, string? productName,
            string? ubicacion, string? estado) => Task.FromResult<DataTable?>(null);
        public Task<DataTable?> BuscarMastersDeProducto(string productId) => Task.FromResult<DataTable?>(null);
        public Task<DataTable?> BuscarRollosCortadosInventario(string? rollid, string? productId,
            string? productName, string? ubicacion, string? uniqueCode, string? codePerson,
            string? numeroOC) => Task.FromResult<DataTable?>(null);
        public List<string> GetExistingProductIds(IEnumerable<string> productIds)
            => productIds.Where(id => ProductosExistentes.Contains(id)).ToList();
        public List<string> GetExistingRollIds(IEnumerable<string> rollIds) => [];
        public bool BorrarMasterDB(string rollid) => false;
        public bool BorrarMastersDB(IEnumerable<string> rollIds) => false;
        public bool DropTableInit(int indexTable) => false;
    }

    /// <summary>
    /// Formulario con el dialogo sustituido por una captura: un MessageBox real
    /// dentro de una prueba la dejaria colgada a la espera de un boton.
    /// </summary>
    private sealed class FrmInventariosSinDialogos(IInventarioService inventario)
        : Frm_Inventarios(inventario, null!, null!, null!, null)
    {
        public List<string> Avisos { get; } = [];

        public List<bool> AvisosConFallos { get; } = [];

        protected override void MostrarResultadoGuardado(string mensaje, bool hayFallos)
        {
            Avisos.Add(mensaje);
            AvisosConFallos.Add(hayFallos);
        }
    }

    private static FrmInventariosSinDialogos CrearFormulario(InventarioServiceStub servicio)
        => new(servicio);

    /// <summary>Un master de la hoja, con el rollid que lo identifica.</summary>
    private static ProductMAP Master(string rollid)
        => new() { Rollid = rollid, Product_Id = "00753", Product_Name = "Producto de prueba" };

    /// <summary>Un rollo cortado de la hoja, con el rollid que lo identifica.</summary>
    private static RolloCortado Rollo(string rollid)
        => new() { Roll_Id = rollid, Product_Id = "00753", Product_Name = "Producto de prueba" };

    /// <summary>La lista de masters que el formulario tiene pendiente de guardar.</summary>
    private static List<ProductMAP> ListaMasters(Frm_Inventarios form)
        => (List<ProductMAP>)typeof(Frm_Inventarios)
            .GetField("lista", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(form)!;

    /// <summary>La lista de rollos cortados que el formulario tiene pendiente de guardar.</summary>
    private static List<RolloCortado> ListaRollos(Frm_Inventarios form)
        => (List<RolloCortado>)typeof(Frm_Inventarios)
            .GetField("listaRollos", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(form)!;

    /// <summary>
    /// La lista de productos de la hoja que no existian en la base de datos. El
    /// formulario no la limpia entre cargas, por eso el test la mira de cerca.
    /// </summary>
    private static List<Product> ListaProductosNoEncontrados(Frm_Inventarios form)
        => (List<Product>)typeof(Frm_Inventarios)
            .GetField("ListaProductsNotFound", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(form)!;

    /// <summary>Un producto de la hoja que no existe en la base de datos.</summary>
    private static Product Producto(string codigo)
        => new() { Product_id = codigo, Product_Name = "Producto " + codigo };

    /// <summary>Invoca un metodo privado del formulario y devuelve su resultado.</summary>
    private static T Invocar<T>(Frm_Inventarios form, string metodo, params object[] argumentos)
        => (T)typeof(Frm_Inventarios)
            // Instance y Static a la vez: hay metodos privados estaticos (los que
            // solo componen un texto) y de instancia (los que tocan el formulario).
            .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic)
            // Por nombre y numero de argumentos: SaveProductsNotDFoundDB tiene una
            // sobrecarga sin parametros (la del boton historico) y otra que recibe
            // la lista y la categoria.
            .Single(candidato => candidato.Name == metodo
                && candidato.GetParameters().Length == argumentos.Length)
            .Invoke(form, argumentos)!;

    /// <summary>Guarda los masters pendientes y devuelve el resumen del guardado.</summary>
    private static (int Guardados, int Omitidos, int Fallidos, List<string> Log) GuardarMasters(Frm_Inventarios form)
        => Invocar<(int, int, int, List<string>)>(form, "GuardarMasterBD");

    /// <summary>Guarda los rollos cortados pendientes y devuelve el resumen del guardado.</summary>
    private static (int Guardados, int Omitidos, int Fallidos, List<string> Log) GuardarRollos(Frm_Inventarios form)
        => Invocar<(int, int, int, List<string>)>(form, "GuardarRolloCortados");

    /// <summary>
    /// Ejecuta el guardado integrado: crea (si corresponde) los productos que
    /// faltan y despues guarda el inventario.
    /// </summary>
    private static (int ProductosCreados, int ProductosYaExistian, int ProductosFallidos,
        int Guardados, int Omitidos, int Fallidos, List<string> Log) GuardarInventario(
        Frm_Inventarios form, bool crearProductos, bool esMaster)
        => Invocar<(int ProductosCreados, int ProductosYaExistian, int ProductosFallidos,
            int Guardados, int Omitidos, int Fallidos, List<string> Log)>(
            form, "GuardarInventario", crearProductos, esMaster);

    /// <summary>Compone el mensaje que ve el usuario con el resumen del guardado.</summary>
    private static string MensajeGuardado(
        Frm_Inventarios form, (int Guardados, int Omitidos, int Fallidos, List<string> Log) resumen)
        => Invocar<string>(form, "MensajeGuardado", resumen);

    /// <summary>Indice de la pestana Cargar Inventario dentro del control de pestanas.</summary>
    private const int IndicePestanaCarga = 4;

    /// <summary>
    /// Deja el formulario mostrado, con la pestana indicada activa, sin abrir una
    /// ventana real. <see cref="Control.Visible"/> devuelve la visibilidad EFECTIVA
    /// (la del control Y la de sus padres), asi que sin Show() y sin activar la
    /// pestana "esta visible" y "esta oculto" leerian el mismo false y la
    /// asercion no probaria nada. TopLevel=false es lo que evita la ventana.
    /// </summary>
    private static void MostrarFormulario(Frm_Inventarios form, int indicePestana)
    {
        form.TopLevel = false;
        form.Show();
        ((TabControl)form.Controls.Find("TabPages_Inventario", true).Single()).SelectedIndex = indicePestana;
        Application.DoEvents();
    }

    [Fact]
    public void GuardarMasters_CuentaGuardadosOmitidosYFallidos()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.RollidsExistentes.Add("EXISTE-1");
            servicio.RollidsConFallo.Add("FALLA-1");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).AddRange([Master("OK-1"), Master("EXISTE-1"), Master("FALLA-1"), Master("OK-2")]);

            (int guardados, int omitidos, int fallidos, List<string> log) = GuardarMasters(form);

            guardados.Should().Be(2, "los dos masters que no existian y no fallaron si se guardan");
            omitidos.Should().Be(1, "el master que ya existia se omite");
            fallidos.Should().Be(1, "un master que el servicio no puede guardar tiene que verse en el resumen");
            servicio.MastersGuardados.Should().Equal(new[] { "OK-1", "OK-2" },
                "el duplicado no se manda a guardar otra vez");
            log.Should().HaveCount(2, "el log avisa del omitido y del fallido");
        });
    }

    [Fact]
    public void GuardarRolloCortados_CuentaLosInsertFallidos()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.RollidsConFallo.Add("FALLA-1");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaRollos(form).AddRange([Rollo("OK-1"), Rollo("FALLA-1"), Rollo("OK-2")]);

            (int guardados, int omitidos, int fallidos, List<string> log) = GuardarRollos(form);

            guardados.Should().Be(2);
            fallidos.Should().Be(1, "antes el bool de SaveRolloCortado se descartaba y el fallo pasaba inadvertido");
            omitidos.Should().Be(0, "los rollos cortados no se omiten, se guardan todos");
            log.Should().ContainSingle("el rollo que fallo tiene que quedar anotado en el log");
        });
    }

    [Fact]
    public void ElGuardado_NoEscribeEnLaInterfazDesdeElHiloDeGuardado()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.RollidsExistentes.Add("EXISTE-1");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).Add(Master("EXISTE-1"));

            Control log = form.Controls.Find("txt_log_notifications", true).Single();
            string textoInicial = log.Text;

            (_, _, _, List<string> avisos) = GuardarMasters(form);

            avisos.Should().ContainSingle("el log se devuelve para escribirlo despues, en el hilo de UI");
            log.Text.Should().Be(textoInicial,
                "escribir en un control desde el hilo del guardado seria una operacion cruzada entre hilos");
        });
    }

    [Fact]
    public void ElMensaje_DiceCuantosSeGuardaronYCuantosFallaron()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());

            MensajeGuardado(form, (120, 0, 0, []))
                .Should().Contain("120").And.Contain("correctamente");

            MensajeGuardado(form, (118, 3, 2, []))
                .Should().Contain("118")
                .And.Contain("3 omitidos")
                .And.Contain("2 no se pudieron guardar");
        });
    }

    [Fact]
    public void ElCartelDeCargaEmpiezaOcultoYApareceAlGuardar()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());
            MostrarFormulario(form, IndicePestanaCarga);

            Control cartel = form.Controls.Find("panel_loading_carga", true).Single();
            cartel.Visible.Should().BeFalse("el cartel solo aparece mientras se guarda");

            ((PictureBox)form.Controls.Find("pictureBox7", true).Single()).Image.Should().NotBeNull(
                "el icono del cartel se saca del mismo recurso que el de la pestana Master");

            Invocar<object?>(form, "ToggleloadingCarga", true);
            cartel.Visible.Should().BeTrue("guardando tiene que verse el cartel de cargando");

            Invocar<object?>(form, "ToggleloadingCarga", false);
            cartel.Visible.Should().BeFalse("al terminar el guardado el cartel se retira");
        });
    }

    [Fact]
    public void CrearProductosQueNoExisten_CuentaLosCreadosYLosFallidos()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.ProductosConFallo.Add("FALLA-1");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaProductosNoEncontrados(form).AddRange([Producto("OK-1"), Producto("FALLA-1")]);

            (int creados, int yaExistian, int fallidos, List<string> log) =
                Invocar<(int, int, int, List<string>)>(form, "SaveProductsNotDFoundDB");

            creados.Should().Be(1, "el que el servicio acepto si se creo");
            fallidos.Should().Be(1, "el que el servicio rechazo no puede darse por creado");
            yaExistian.Should().Be(0);
            servicio.ProductosGuardados.Should().Equal(new[] { "OK-1" },
                "el rechazado no se manda a crear otra vez");
            log.Should().HaveCount(2, "el log avisa de los dos");
            log.Should().Contain(linea => linea.Contains("No se pudo crear el producto FALLA-1"));
        });
    }

    [Fact]
    public void CrearProductosQueYaExisten_NoIntentaCrearlosNiFalla()
    {
        // El producto ya esta en la base de datos: insertarlo a ciegas reventaba
        // con "Infraccion de la restriccion PRIMARY KEY".
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.ProductosExistentes.Add("01528");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaProductosNoEncontrados(form).Add(Producto("01528"));

            (int creados, int yaExistian, int fallidos, _) =
                Invocar<(int, int, int, List<string>)>(form, "SaveProductsNotDFoundDB");

            creados.Should().Be(0, "un producto que ya existe no se crea otra vez");
            yaExistian.Should().Be(1, "se cuenta como que ya estaba, no como un fallo");
            fallidos.Should().Be(0, "no es un error: no hay que asustar al usuario con un error de SQL");
            servicio.ProductosGuardados.Should().BeEmpty("no se manda a insertar nada");
        });
    }

    [Fact]
    public void LaListaDeProductosQueNoExistian_NoRepiteElMismoCodigo()
    {
        // La hoja de inventario tiene una fila por rollo master: el mismo
        // product_id aparece en muchas filas. Sin deduplicar, el mismo codigo
        // entraba N veces en la lista y la segunda alta reventaba la PK.
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            for (int i = 0; i < 5; i++)
            {
                ListaMasters(form).Add(new ProductMAP
                {
                    Product_Id = "01528",
                    Product_Name = "Producto Uno",
                });
            }

            // El metodo real del formulario: el que decide que no existen.
            Invocar<object?>(form, "ValidProductsMasterNotFoundDB");

            ListaProductosNoEncontrados(form).Should().ContainSingle(
                "el mismo codigo no puede entrar cinco veces en la lista de altas");
        });
    }

    [Fact]
    public void CrearProductosQueNoExisten_NoEscribeEnLaInterfazDesdeElHiloDeGuardado()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());
            ListaProductosNoEncontrados(form).Add(Producto("OK-1"));

            // El log de la hoja venia con los avisos de "PRODUCTO NO EXISTE".
            Control log = form.Controls.Find("txt_log_notifications", true).Single();
            log.Text = "-> PRODUCTO NO EXISTE: [ OK-1 - Producto OK-1 ]";

            (_, _, _, List<string> lineas) = Invocar<(int, int, int, List<string>)>(form, "SaveProductsNotDFoundDB");

            lineas.Should().ContainSingle("las lineas se devuelven para escribirlas despues, en el hilo de UI");
            lineas[0].Should().Contain("Se creo el producto OK-1");
            log.Text.Should().Be("-> PRODUCTO NO EXISTE: [ OK-1 - Producto OK-1 ]",
                "escribir en un control desde el hilo de la creacion seria una operacion cruzada entre hilos");
        });
    }

    [Fact]
    public void ElMensajeDeProductosCreados_DistingueElExitoDelFallo()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());

            Invocar<string>(form, "MensajeProductosCreados", 1, 0, 0)
                .Should().Contain("Se creo 1 producto");

            Invocar<string>(form, "MensajeProductosCreados", 3, 0, 0)
                .Should().Contain("Se crearon 3 productos");

            Invocar<string>(form, "MensajeProductosCreados", 0, 2, 0)
                .Should().Contain("No se creo ningun producto nuevo")
                .And.Contain("2 ya existian en la base de datos");

            Invocar<string>(form, "MensajeProductosCreados", 2, 0, 1)
                .Should().Contain("2 productos")
                .And.Contain("1 no se pudieron crear");
        });
    }

    [Fact]
    public void VolcarLog_AnotaSinBorrarLoQueYaHabia()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());
            Control log = form.Controls.Find("txt_log_notifications", true).Single();
            log.Text = "-> PRODUCTO NO EXISTE: [ OK-1 ]";

            // El cast a object es necesario: si no, el array de string se
            // desarma en los argumentos sueltos del params.
            Invocar<object?>(form, "VolcarLog", (object)new[] { "Se creo el producto OK-1" });

            log.Text.Should().Contain("PRODUCTO NO EXISTE",
                "el log de la carga no se puede borrar: es la lista de lo que faltaba");
            log.Text.Should().Contain("Se creo el producto OK-1");
        });
    }

    [Fact]
    public void LaListaDeProductosQueNoExistian_NoSeAcumulaEntreCargas()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());
            ListaProductosNoEncontrados(form).Add(Producto("OK-1"));

            // Limpiar la rejilla es lo que hace el boton de la pestana.
            Invocar<object?>(form, "Btn_clearGrid_Click", form, EventArgs.Empty);

            ListaProductosNoEncontrados(form).Should().BeEmpty(
                "si no se limpia, al guardar otra vez se intenta crear de nuevo lo ya creado");
        });
    }

    [Fact]
    public void GuardarInventario_ConCheckMarcado_CreaLosProductosFaltantesAntesDeGuardarLosMasters()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).Add(Master("ROLL-1"));

            var resultado = GuardarInventario(form, crearProductos: true, esMaster: true);

            resultado.ProductosCreados.Should().Be(1,
                "el product_id de la hoja no existe y el check esta marcado");
            resultado.Guardados.Should().Be(1, "despues de crear el producto se guarda el master");
            servicio.ProductosGuardados.Should().Equal(new[] { "00753" });
            servicio.MastersGuardados.Should().Equal(new[] { "ROLL-1" });
            servicio.OrdenOperaciones.Should().Equal(new[] { "producto:00753", "master:ROLL-1" },
                "el producto tiene que existir antes de guardar el master que lo referencia");

            Product creado = servicio.ProductosCreados.Single();
            creado.Master.Should().BeTrue("la hoja es de masters");
            creado.RolloCortado.Should().BeFalse("las categorias de producto son excluyentes");
        });
    }

    [Fact]
    public void GuardarInventario_SinCheck_NoCreaProductos()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).Add(Master("ROLL-1"));

            var resultado = GuardarInventario(form, crearProductos: false, esMaster: true);

            resultado.ProductosCreados.Should().Be(0,
                "sin el check no se toca el catalogo de productos");
            resultado.Guardados.Should().Be(1, "el inventario se guarda igual");
            servicio.ProductosGuardados.Should().BeEmpty();
        });
    }

    [Fact]
    public void GuardarInventario_SiUnProductoNoSePuedeCrear_SigueGuardandoElInventario()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.ProductosConFallo.Add("00753");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).Add(Master("ROLL-1"));

            var resultado = GuardarInventario(form, crearProductos: true, esMaster: true);

            resultado.ProductosFallidos.Should().Be(1);
            resultado.Guardados.Should().Be(1,
                "un producto que no se pudo crear no puede impedir que se guarde el master");
            servicio.MastersGuardados.Should().Equal(new[] { "ROLL-1" });
            resultado.Log.Should().Contain(linea =>
                linea.Contains("No se pudo crear el producto 00753"));
        });
    }

    [Fact]
    public void GuardarInventario_ConRollosCortados_CreaElProductoEnLaCategoriaRolloCortado()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaRollos(form).Add(Rollo("ROLL-CORTADO-1"));

            var resultado = GuardarInventario(form, crearProductos: true, esMaster: false);

            resultado.ProductosCreados.Should().Be(1);
            resultado.Guardados.Should().Be(1);
            servicio.RollosGuardados.Should().Equal(new[] { "ROLL-CORTADO-1" });

            Product creado = servicio.ProductosCreados.Single();
            creado.RolloCortado.Should().BeTrue("la hoja es de rollos cortados");
            creado.Master.Should().BeFalse("las categorias de producto son excluyentes");
        });
    }

    [Fact]
    public void GuardarInventario_ConProductosQueYaExisten_NoLosVuelveACrear()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();
            servicio.ProductosExistentes.Add("00753");

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).Add(Master("ROLL-1"));

            var resultado = GuardarInventario(form, crearProductos: true, esMaster: true);

            resultado.ProductosCreados.Should().Be(0);
            servicio.ProductosGuardados.Should().BeEmpty();
            resultado.Guardados.Should().Be(1,
                "el inventario se guarda aunque el producto ya exista");
        });
    }

    [Fact]
    public void GuardarInventario_ConElMismoProductoEnVariasFilas_LoCreaUnaSolaVez()
    {
        StaTest.Ejecutar(() =>
        {
            InventarioServiceStub servicio = new();

            using FrmInventariosSinDialogos form = CrearFormulario(servicio);
            ListaMasters(form).AddRange([Master("ROLL-1"), Master("ROLL-2"), Master("ROLL-3")]);

            var resultado = GuardarInventario(form, crearProductos: true, esMaster: true);

            resultado.ProductosCreados.Should().Be(1,
                "la hoja repite el product_id en una fila por rollo");
            servicio.ProductosGuardados.Should().Equal(new[] { "00753" });
        });
    }

    [Fact]
    public void ElMensajeDelGuardadoIntegrado_IncluyeProductosEInventario()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());

            string mensaje = Invocar<string>(form, "MensajeGuardadoCompleto",
                (object)(1, 0, 0, 2, 1, 0, new List<string>()), true, true);

            mensaje.Should().Contain("Se creo 1 producto")
                .And.Contain("Se guardaron 2 masters")
                .And.Contain("1 omitidos");
        });
    }

    [Fact]
    public void ElBotonEjecutar_YaNoExistePorqueLaCreacionSeIntegroEnGuardarBD()
    {
        StaTest.Ejecutar(() =>
        {
            using FrmInventariosSinDialogos form = CrearFormulario(new InventarioServiceStub());
            MostrarFormulario(form, IndicePestanaCarga);

            form.Controls.Find("btn_accion", true).Should().BeEmpty(
                "la creacion de productos se hace ahora desde Guardar BD");
            form.Controls.Find("chk_saveproductsnotfound", true).Single().Visible.Should().BeTrue(
                "el check sigue siendo la opcion que controla la creacion");
            form.Controls.Find("groupBox8", true).Single().Text.Should().Be("Validaciones");
        });
    }
}
