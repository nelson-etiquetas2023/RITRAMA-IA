using System.Drawing;
using System.Globalization;
using System.Threading;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ritrama2025.Forms;
using Ritrama2025.Helpers;
using Ritrama2025.Models;
using Ritrama2025.Services.OrdenesCompras;
using Ritrama2025.Services.ClienteService;
using Ritrama2025.Services.CommonData;
using Ritrama2025.Services.CommonService;
using Ritrama2025.Services.DespachoService.DespachoService;
using Ritrama2025.Services.ExportData;
using Ritrama2025.Services.InventarioService;
using Ritrama2025.Services.MateriaPrima;
using Ritrama2025.Services.PedidoService;
using Ritrama2025.Services.ProduccionService;
using Ritrama2025.Services.ProductsService;
using Ritrama2025.Services.ProveedorService;
using Ritrama2025.Services.ReportsService.ReportsService;
using Ritrama2025.Services.SeguridadService;
using Ritrama2025.Services.VendedorService;
using Sunny.UI;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace Ritrama2025
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            // SunnyUI usa sus propios recursos (registramos español en Main.cs).
            // UICulture=es-ES para cualquier texto de framework; Culture=es-ES mantiene
            // el formato de números/fechas de la app en español.
            CultureInfo culturaUI = new CultureInfo("es-ES");
            CultureInfo culturaApp = new CultureInfo("es-ES");
            CultureInfo.DefaultThreadCurrentUICulture = culturaUI;
            CultureInfo.DefaultThreadCurrentCulture = culturaApp;
            Thread.CurrentThread.CurrentUICulture = culturaUI;
            Thread.CurrentThread.CurrentCulture = culturaApp;

            // dotnet-winforms-basics: High-DPI PerMonitorV2 antes de Initialize (recomendado para multi-monitor)
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            ApplicationConfiguration.Initialize();

            // Tema global SunnyUI (cambiar UIStyle para otro look: Blue, Dark, DarkBlue, Colorful, etc.)
            // Debe configurarse ANTES de crear el primer IWin32Window (el form Main se resuelve por DI abajo).
            UIStyles.SetStyle(UIStyle.Blue);
            Application.SetDefaultFont(new Font("JetBrains Mono", 10.5F, FontStyle.Regular, GraphicsUnit.Point));

            // Entorno: se toma desde la clave "Ambiente" del appsettings.json
            // (appsettings.json -> appsettings.{Ambiente}), sin variables de entorno.
            IConfiguration configInicial = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddEnvironmentVariables()
                .Build();
            string ambiente = configInicial["Ambiente"] ?? R.ENVIRONMET.DESARROLLO;
            string environmentName = ambiente switch
            {
                "Produccion" => "Production",
                "Desarrollo" => "Development",
                "Testing" => "Testing",
                _ => "Development"
            };
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                EnvironmentName = environmentName
            });

            // Configuración: appsettings.json + environment + User Secrets (Development) + env vars
            builder.Configuration
                .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
                .AddUserSecrets<Main>(optional: true)
                .AddEnvironmentVariables();

            IConfiguration configuration = builder.Configuration;
            if (string.Equals(configuration["Ambiente"], R.ENVIRONMET.PRODUCCION, StringComparison.OrdinalIgnoreCase)
                && !TryValidateProductionConnection(
                    configuration["ConnectionStringsEnvironment:Produccion"],
                    out string errorProduccion))
            {
                MessageBox.Show(errorProduccion, "Configuración de Producción", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (string.Equals(configuration["Ambiente"], R.ENVIRONMET.TESTING, StringComparison.OrdinalIgnoreCase)
                && !TryValidateTestingConnection(
                    configuration["ConnectionStringsEnvironment:Testing"],
                    out string errorTesting))
            {
                MessageBox.Show(errorTesting, "Configuración de Testing", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            builder.Services.AddSingleton<IConfiguration>(configuration);

            // Servicios estándar de la App
            builder.Services.AddTransient<IServiceCommonData, ServiceDataCommon>();
            builder.Services.AddTransient<IServiceMateriaPrima, ServiceMateriaPrima>();
            builder.Services.AddTransient<IProduccionService, ProduccionService>();
            builder.Services.AddTransient<IOrdenCorteService, OrdenCorteService>();
            builder.Services.AddTransient<IConsecutivosService, ConsecutivosService>();
            builder.Services.AddTransient<IConsumoMasterService, ConsumoMasterService>();
            builder.Services.AddTransient<IDespachoService, DespachoService>();
            builder.Services.AddTransient<IReportsService, ReportsService>();
            builder.Services.AddTransient<ICommonService, CommonService>();
            builder.Services.AddTransient<IExportDataService, ExportDataService>();
            builder.Services.AddTransient<IProductsService, ProductsService>();
            builder.Services.AddTransient<IProductsImportService, ProductsImportService>();
builder.Services.AddTransient<IPedidoService, PedidoService>();
            builder.Services.AddTransient<IOrdenesComprasService, OrdenesComprasService>();
            builder.Services.AddTransient<IClienteService, ClienteService>();
            builder.Services.AddTransient<IProveedorService, ProveedorService>();
            builder.Services.AddTransient<IVendedorService, VendedorService>();
            builder.Services.AddTransient<IInventarioService, InventarioService>();
            builder.Services.AddTransient<IReconciliacionService, ReconciliacionService>();
            builder.Services.AddTransient<IOperacionLogService, OperacionLogService>();
            builder.Services.AddTransient<ILogViewerService, LogViewerService>();
            builder.Services.AddSingleton<IAuditoriaStore, AuditoriaStore>();

            // Servicio de Seguridad
            builder.Services.AddTransient<ISeguridadService, SeguridadService>();

            builder.Services.AddSingleton<FormManager>();
            // Forms registrados para DI
            builder.Services.AddTransient<Main>();
            builder.Services.AddTransient<FrmMateriaPrima>();
            builder.Services.AddTransient<FrmDespacho>();
            builder.Services.AddTransient<FrmCodeBarLabel>();
            builder.Services.AddTransient<FrmOrdenCorte>();
            builder.Services.AddTransient<FrmProductos>();
            builder.Services.AddTransient<Frm_Inventarios>();
            builder.Services.AddTransient<FrmPedidos>();
            builder.Services.AddTransient<FrmOrdenesCompra>();
            builder.Services.AddTransient<FrmClientes>();
            builder.Services.AddTransient<FrmProveedores>();
            builder.Services.AddTransient<FrmVendedores>();
            builder.Services.AddTransient<FrmLogViewer>();
            builder.Services.AddTransient<FrmLogin>();
            builder.Services.AddTransient<FrmUsuarios>();
            builder.Services.AddTransient<FrmRoles>();
            builder.Services.AddTransient<FrmAuditoriaInconsistencias>();
            builder.Services.AddTransient<FrmCambiarContrasena>();

            using IHost host = builder.Build();

            using IServiceScope scope = host.Services.CreateScope();
            IServiceProvider serviceProvider = scope.ServiceProvider;

            // Mostrar login antes de abrir Main
            ISeguridadService seguridadService = serviceProvider.GetRequiredService<ISeguridadService>();
            using (FrmLogin loginForm = serviceProvider.GetRequiredService<FrmLogin>())
            {
                if (loginForm.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                // Defensa en profundidad: sin un usuario activo no se monta la
                // sesion ni se abre Main, pase lo que pase arriba.
                Usuario? usuarioAutenticado = loginForm.UsuarioAutenticado;
                if (usuarioAutenticado is not { Activo: true })
                {
                    return;
                }

                SesionActual.Usuario = usuarioAutenticado;
                SesionActual.Permisos = loginForm.Permisos;

                // Si es primer login, mostrar cambio de contraseña
                if (SesionActual.Usuario.PrimerLogin)
                {
                    using FrmCambiarContrasena frmCambiar = serviceProvider.GetRequiredService<FrmCambiarContrasena>();
                    if (frmCambiar.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                }
            }

            Main main = serviceProvider.GetRequiredService<Main>();
            Application.Run(main);
        }

        internal static bool TryValidateProductionConnection(string? connectionString, out string error)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                error = "Falta la conexión de Producción. Inicie la aplicación con Iniciar-Ritrama-Produccion.cmd para ingresar las credenciales.";
                return false;
            }

            SqlConnectionStringBuilder connection;
            try
            {
                connection = new SqlConnectionStringBuilder(connectionString);
            }
            catch (ArgumentException)
            {
                error = "La conexión de Producción no tiene un formato válido.";
                return false;
            }

            bool destinoValido = EsDestinoProduccionValido(connection);

            if (!destinoValido)
            {
                error = "La conexión de Producción debe apuntar al servidor y base de datos configurados para Ritrama, con autenticación SQL ingresada al iniciar.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool EsDestinoProduccionValido(SqlConnectionStringBuilder connection)
            => string.Equals(connection.DataSource, "RITRAMASRV01", StringComparison.OrdinalIgnoreCase)
               && string.Equals(connection.InitialCatalog, "Ritrama2026-PRO", StringComparison.OrdinalIgnoreCase)
               && string.Equals(connection.UserID, "Npino", StringComparison.OrdinalIgnoreCase)
               && !string.IsNullOrWhiteSpace(connection.Password)
               && !connection.IntegratedSecurity;

        internal static bool TryValidateTestingConnection(string? connectionString, out string error)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                error = "Falta la conexi�n de Testing. Verifique la configuraci�n en appsettings.Testing.json.";
                return false;
            }

            SqlConnectionStringBuilder connection;
            try
            {
                connection = new SqlConnectionStringBuilder(connectionString);
            }
            catch (ArgumentException)
            {
                error = "La conexi�n de Testing no tiene un formato v�lido.";
                return false;
            }

            bool destinoValido = EsDestinoTestingValido(connection);

            if (!destinoValido)
            {
                error = "La conexi�n de Testing debe apuntar al servidor y base de datos configurados para el entorno de pruebas (RITRAMASRV01 / RITRAMA2026-TESTING), con autenticaci�n integrada de Windows o autenticaci�n SQL v�lida.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool EsDestinoTestingValido(SqlConnectionStringBuilder connection)
        {
            bool destino = string.Equals(connection.DataSource, "RITRAMASRV01", StringComparison.OrdinalIgnoreCase)
                && string.Equals(connection.InitialCatalog, "RITRAMA2026-TESTING", StringComparison.OrdinalIgnoreCase);

            if (!destino)
            {
                return false;
            }

            // Permite autenticacion integrada (usuarios del sistema) sin script/credenciales,
            // o autenticacion SQL con usuario y contrasena.
            if (connection.IntegratedSecurity)
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(connection.UserID)
                && !string.IsNullOrWhiteSpace(connection.Password);
        }
}
}
