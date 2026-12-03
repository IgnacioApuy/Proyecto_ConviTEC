
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Persistencia;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConviTEC.Core.Pedidos;

public class GestorTransacciones : IPersistible
{
    private Lista<TransaccionPedido> _transacciones =
        new Lista<TransaccionPedido>();

    private readonly object _candado = new object();

    private readonly ServicioPersistencia? _persistencia;

    public string NombreArchivo => "transacciones.json";

    private static readonly JsonSerializerOptions
        _opcionesJson = new JsonSerializerOptions
        {
            WriteIndented = true,

            PropertyNamingPolicy =
                JsonNamingPolicy.CamelCase,

            Converters =
            {
                new JsonStringEnumConverter(
                    namingPolicy: null,
                    allowIntegerValues: false)
            }
        };

    public GestorTransacciones(
        ServicioPersistencia? persistencia = null)
    {
        _persistencia = persistencia;
    }

    public TransaccionPedido Registrar(
        Pedido pedido,
        PlanReservas plan)
    {
        TransaccionPedido transaccion =
            new TransaccionPedido(pedido, plan);

        lock (_candado)
        {
            if (Buscar(pedido.Id) != null)
                throw new InvalidOperationException(
                    "El pedido ya tiene una transacción.");

            _transacciones.Agregar(transaccion);

            GuardarCambios();
        }

        return transaccion;
    }

    public TransaccionPedido? Buscar(string idPedido)
    {
        lock (_candado)
        {
            for (int i = 0;
                 i < _transacciones.Cantidad;
                 i++)
            {
                if (_transacciones[i].IdPedido == idPedido)
                    return _transacciones[i];
            }

            return null;
        }
    }

    public TransaccionPedido[] ObtenerPendientes()
    {
        lock (_candado)
        {
            Lista<TransaccionPedido> pendientes =
                new Lista<TransaccionPedido>();

            for (int i = 0;
                 i < _transacciones.Cantidad;
                 i++)
            {
                if (!_transacciones[i].EsTerminal)
                    pendientes.Agregar(_transacciones[i]);
            }

            return pendientes.ToArray();
        }
    }

    public TransaccionPedido[] ObtenerTodas()
    {
        lock (_candado)
        {
            return _transacciones.ToArray();
        }
    }

    public int Cantidad
    {
        get
        {
            lock (_candado)
            {
                return _transacciones.Cantidad;
            }
        }
    }

    public void GuardarCambios()
    {
        lock (_candado)
        {
            _persistencia?.Guardar(this);
        }
    }

    // Convierte las transacciones a JSON.
    public string Serializar()
    {
        lock (_candado)
        {
            TransaccionPedidoDto[] datos =
                new TransaccionPedidoDto[
                    _transacciones.Cantidad];

            for (int i = 0;
                 i < _transacciones.Cantidad;
                 i++)
            {
                datos[i] =
                    TransaccionPedidoDto.DesdeTransaccion(
                        _transacciones[i]);
            }

            return JsonSerializer.Serialize(
                datos,
                _opcionesJson);
        }
    }

    // Recupera las transacciones desde JSON.
    public void Reconstruir(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException(
                "El contenido JSON está vacío.",
                nameof(json));

        TransaccionPedidoDto[]? datos =
            JsonSerializer.Deserialize<
                TransaccionPedidoDto[]>(
                    json,
                    _opcionesJson);

        if (datos == null)
            throw new InvalidDataException(
                "No se pudieron recuperar las transacciones.");

        Lista<TransaccionPedido> reconstruidas =
            new Lista<TransaccionPedido>();

        for (int i = 0; i < datos.Length; i++)
        {
            if (datos[i] == null)
                throw new InvalidDataException(
                    "Se encontró una transacción nula.");

            TransaccionPedido transaccion =
                datos[i].ATransaccion();

            for (int j = 0;
                 j < reconstruidas.Cantidad;
                 j++)
            {
                if (reconstruidas[j].IdPedido ==
                    transaccion.IdPedido)
                {
                    throw new InvalidDataException(
                        "Identificador de transacción duplicado.");
                }
            }

            reconstruidas.Agregar(transaccion);
        }

        lock (_candado)
        {
            _transacciones = reconstruidas;
        }
    }
}
