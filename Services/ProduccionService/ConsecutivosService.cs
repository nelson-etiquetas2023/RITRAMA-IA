using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Ritrama2025.Core;

namespace Ritrama2025.Services.ProduccionService;

public class ConsecutivosService : IConsecutivosService
{
    private readonly string _conn;

    public ConsecutivosService(IConfiguration config)
    {
        _conn = ConexionResolver.Resolver(config);
    }

    /// <summary>Filtro de <c>control</c> donde vive el consecutivo de la Orden de Corte.</summary>
    private const string FiltroConsecOC = "COC";

    /// <summary>
    /// SQL atomico del consecutivo de OC: suma uno y devuelve el valor YA incrementado
    /// (INSERTED). El CASE aplica la semilla como piso, de modo que una base sin inicializar
    /// (o con el contador atrasado) arranca en <see cref="ConsecutivosProduccion.PrimerNumeroOC"/>
    /// y nunca entrega un numero menor.
    /// </summary>
    private const string SqlIncrementarConsecOC =
        "UPDATE control SET par1 = CASE WHEN ISNULL(TRY_CAST(par1 AS int), 0) < @semilla THEN @semilla ELSE CAST(par1 AS int) END + 1 "
        + "OUTPUT INSERTED.par1 WHERE filter = @filter";

    /// <summary>
    /// Obtiene y avanza el consecutivo de la Orden de Corte de forma atomica (UPDATE + OUTPUT),
    /// devolviendo el valor ya incrementado y evitando la repeticion del mismo numero cuando
    /// se crea una OC nueva. La primera OC de una base nueva es la
    /// <see cref="ConsecutivosProduccion.PrimerNumeroOC"/> (1000).
    /// </summary>
    public int GetAndIncrementConsecOC()
    {
        try
        {
            using SqlConnection conn = new(_conn);
            conn.Open();
            return ObtenerSiguienteConsecOC(conn, null);
        }
        catch (Exception ex)
        {
            ServiceErrors.Report("Error SQL en tabla [control] (SELECT/UPDATE consecutivo OC): " + ex.Message);
            throw;
        }
    }

    public int GetAndIncrementConsecOCTransactional(SqlConnection conn, SqlTransaction transaction)
        => ObtenerSiguienteConsecOC(conn, transaction);

    /// <summary>
    /// Nucleo comun de las dos variantes (con y sin la transaccion del llamador). Si el filtro
    /// no existe, crea la fila con la semilla y repite el incremento: el valor entregado y el
    /// guardado deben coincidir, de lo contrario la proxima llamada repetiria el mismo numero.
    /// </summary>
    private static int ObtenerSiguienteConsecOC(SqlConnection conn, SqlTransaction? transaction)
    {
        using SqlCommand comando = new()
        {
            Connection = conn,
            Transaction = transaction,
            CommandText = SqlIncrementarConsecOC,
            CommandType = CommandType.Text
        };
        comando.Parameters.Add(new SqlParameter("@filter", SqlDbType.NVarChar, 10) { Value = FiltroConsecOC });
        comando.Parameters.Add(new SqlParameter("@semilla", SqlDbType.Int) { Value = ConsecutivosProduccion.SemillaOC });
        object? result = comando.ExecuteScalar();

        if (result != null && result != DBNull.Value)
        {
            return Convert.ToInt32(result);
        }

        using SqlCommand initCmd = new()
        {
            Connection = conn,
            Transaction = transaction,
            CommandText = "INSERT INTO control (filter, par1) VALUES (@filter, @par1)",
            CommandType = CommandType.Text
        };
        initCmd.Parameters.Add(new SqlParameter("@filter", SqlDbType.NVarChar, 10) { Value = FiltroConsecOC });
        initCmd.Parameters.Add(new SqlParameter("@par1", SqlDbType.NVarChar, 20)
        {
            Value = ConsecutivosProduccion.SemillaOC.ToString(CultureInfo.InvariantCulture)
        });
        initCmd.ExecuteNonQuery();

        // La fila quedo con la semilla (999): se repite el incremento para que el valor
        // guardado sea el mismo que se entrega (1000). Sin esto la proxima llamada
        // volveria a entregar 1000.
        return ObtenerSiguienteConsecOC(conn, transaction);
    }

    public int BuscarUniqueCodeConsec()
    {
        int Consec;
        try
        {
            using SqlConnection conn = new(_conn);
            conn.Open();
            SqlCommand comando = new()
            {
                Connection = conn,
                CommandText = "select par1 from control where filter='UC'",
                CommandType = CommandType.Text
            };
            Consec = Convert.ToInt32(comando.ExecuteScalar());
        }
        catch (Exception ex)
        {
            ServiceErrors.Report("Error SQL en tabla [control] (SELECT unique-code OC): " + ex.Message);
            throw;
        }
        return Consec;
    }

    public int BuscarConsecOC()
    {
        int Consec;
        try
        {
            using SqlConnection conn = new(_conn);
            conn.Open();
            SqlCommand comando = new()
            {
                Connection = conn,
                CommandText = "select par1 from control where filter='COC'",
                CommandType = CommandType.Text
            };
            Consec = Convert.ToInt32(comando.ExecuteScalar());
        }
        catch (Exception ex)
        {
            ServiceErrors.Report("Error SQL en tabla [control] (SELECT consecutivo OC): " + ex.Message);
            throw;
        }
        return Consec;
    }

    public bool UpdateConsecOC(string consec)
    {
        try
        {
            using SqlConnection conn = new(_conn);
            conn.Open();
            SqlCommand comando = new()
            {
                Connection = conn,
                CommandText = "update control set par1=@p1 where filter='COC'",
                CommandType = CommandType.Text
            };
            SqlParameter p1 = new("@p1", consec);
            comando.Parameters.Add(p1);
            comando.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            ServiceErrors.Report("Error SQL en tabla [control] (UPDATE consecutivo OC): " + ex.Message);
            return false;
        }
    }

    public bool UpdateUniqueCodeBD(string consec)
    {
        try
        {
            using SqlConnection conn = new(_conn);
            conn.Open();
            SqlCommand comando = new()
            {
                Connection = conn,
                CommandText = "update control set par1=@p1 where filter='UC'",
                CommandType = CommandType.Text
            };
            SqlParameter p1 = new("@p1", consec);
            comando.Parameters.Add(p1);
            comando.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            ServiceErrors.Report("Error SQL en tabla [control] (UPDATE unique-code rollos cortados): " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Obtiene y avanza el código interno de Clientes (1, 2, 3...) de forma atomica.
    /// </summary>
    public int GetAndIncrementConsecCliente() => GetAndIncrementInterno("CLI", "Clientes", 1);

    /// <summary>
    /// Obtiene y avanza el código interno de Proveedores (1, 2, 3...) de forma atomica.
    /// </summary>
    public int GetAndIncrementConsecProveedor() => GetAndIncrementInterno("PROV", "Proveedores", 1);

    /// <summary>
    /// Obtiene y avanza el código interno de Vendedores (1, 2, 3...) de forma atomica.
    /// </summary>
    public int GetAndIncrementConsecVendedor() => GetAndIncrementInterno("VEND", "Vendedores", 1);

    /// <summary>
    /// Obtiene y avanza el consecutivo interno de Productos (columna IdConsec). Arranca
    /// en 1: es referencial y el usuario no lo toca. El codigo Ritrama que teclea el
    /// usuario vive en <see cref="Product.Product_id"/>, que es la clave del producto.
    /// </summary>
    public int GetAndIncrementConsecProducto() => GetAndIncrementInterno("PROD", "Productos", 1);

    /// <summary>
    /// Núcleo común de los consecutivos internos: UPDATE atómico que devuelve el valor
    /// ya incrementado (INSERTED, no DELETED: así el primero es el semillero y nunca se
    /// repite). Si el filtro no existe, lo crea con <paramref name="semilla"/>, que es
    /// también el primer valor entregado: asi el valor guardado es siempre el ultimo
    /// entregado y la proxima llamada devuelve guardado + 1.
    ///
    /// Usar DELETED (el valor ANTES de sumar) era el bug del contador de productos: el
    /// INSERT del semillero devolvia 99999 y lo dejaba guardado, de modo que la primera
    /// llamada siguiente volvia a devolver 99999 y dos altas seguidas se quedaban con el
    /// mismo código.
    ///
    /// El filtro va parametrizado (nunca concatenado), aunque los llamadores usen constantes.
    /// </summary>
    private int GetAndIncrementInterno(string filter, string modulo, int semilla)
    {
        try
        {
            using SqlConnection conn = new(_conn);
            conn.Open();
            using SqlCommand comando = new()
            {
                Connection = conn,
                CommandText = "UPDATE control SET par1 = par1 + 1 OUTPUT INSERTED.par1 WHERE filter = @filter",
                CommandType = CommandType.Text
            };
            comando.Parameters.Add(new SqlParameter("@filter", SqlDbType.NVarChar, 10) { Value = filter });
            object? result = comando.ExecuteScalar();
            if (result == null || result == DBNull.Value)
            {
                using SqlCommand initCmd = new()
                {
                    Connection = conn,
                    CommandText = "INSERT INTO control (filter, par1) VALUES (@filter, @par1)",
                    CommandType = CommandType.Text
                };
                initCmd.Parameters.Add(new SqlParameter("@filter", SqlDbType.NVarChar, 10) { Value = filter });
                initCmd.Parameters.Add(new SqlParameter("@par1", SqlDbType.NVarChar, 20) { Value = semilla.ToString(CultureInfo.InvariantCulture) });
                initCmd.ExecuteNonQuery();
                return semilla;
            }
            return Convert.ToInt32(result);
        }
        catch (Exception ex)
        {
            ServiceErrors.Report("Error SQL en tabla [control] (UPDATE consecutivo interno " + modulo + "): " + ex.Message);
            throw;
        }
    }
}
