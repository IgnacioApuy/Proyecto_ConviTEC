
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConviTEC.Core.Persistencia;
namespace ConviTEC.Core.Pedidos;

// Coordina el registro y la administración de pedidos.
public class GestorPedidos : IGestorPedidos, IPersistible
{
    private readonly IInventario _inventario;
    private readonly ServicioPersistencia? _persistencia;
    private readonly string _codigoSede;
    private Lista<Pedido> _pedidos;
    private readonly object _candado = new object();

// Nombre del archivo de persistencia.
public string NombreArchivo => "pedidos.json";

// Configuración del formato JSON.
private static readonly JsonSerializerOptions _opcionesJson =
    new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters =
        {
            new JsonStringEnumConverter(
                namingPolicy: null,
                allowIntegerValues: false)
        }
    };

    public GestorPedidos(IInventario inventario,
                         string codigoSede, ServicioPersistencia? persistencia = null)
    {
        ArgumentNullException.ThrowIfNull(inventario);

        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        _inventario = inventario;
        _codigoSede = codigoSede.Trim();
        _persistencia = persistencia;
        _pedidos = new Lista<Pedido>();
    }

// Guarda el estado actual del módulo.
private void GuardarCambios()
{
    _persistencia?.Guardar(this);
}



// Reconstruye el historial desde los datos JSON.
public void Reconstruir(string json)
{
    if (string.IsNullOrWhiteSpace(json))
        throw new ArgumentException(
            "El contenido JSON está vacío.",
            nameof(json));

    PedidoDto[]? datos =
        JsonSerializer.Deserialize<PedidoDto[]>(
            json, _opcionesJson);

    if (datos == null)
        throw new InvalidDataException(
            "No se pudieron recuperar los pedidos.");

    // Construir una lista temporal.
    Lista<Pedido> reconstruidos = new Lista<Pedido>();

    for (int i = 0; i < datos.Length; i++)
    {
        if (datos[i] == null)
            throw new InvalidDataException(
                "Se encontró un pedido nulo.");

        Pedido pedido = datos[i].APedido();

        // Verificar que el identificador no esté repetido.
        for (int j = 0; j < reconstruidos.Cantidad; j++)
        {
            if (reconstruidos[j].Id == pedido.Id)
                throw new InvalidDataException(
                    $"Identificador duplicado: {pedido.Id}");
        }

        reconstruidos.Agregar(pedido);
    }

    // Reemplazar el historial únicamente si todo es válido.
    lock (_candado)
    {
        _pedidos = reconstruidos;
    }
}


// Convierte el historial completo de pedidos a JSON.
public string Serializar()
{
    lock (_candado)
    {
        PedidoDto[] datos =
            new PedidoDto[_pedidos.Cantidad];

        for (int i = 0; i < _pedidos.Cantidad; i++)
        {
            datos[i] = PedidoDto.DesdePedido(
                _pedidos[i]);
        }

        return JsonSerializer.Serialize(
            datos, _opcionesJson);
    }
}


// Registra un pedido y guarda el historial actualizado.
private void RegistrarEnHistorial(Pedido pedido)
{
    ArgumentNullException.ThrowIfNull(pedido);

    lock (_candado)
    {
        _pedidos.Agregar(pedido);
        GuardarCambios();
    }
}


    // Genera un identificador único para cada pedido.
    private string GenerarId()
    {
        return $"{_codigoSede}-{Guid.NewGuid():N}";
    }

    // Registra y procesa un nuevo pedido.

public ResultadoPedido RegistrarPedido(
    string destino, DetallePedido[] detalles)
{
    // 1. Validar los datos de entrada.
    if (string.IsNullOrWhiteSpace(destino))
        return ResultadoPedido.Rechazado(
            "El destino es obligatorio.");

    if (detalles == null || detalles.Length == 0)
        return ResultadoPedido.Rechazado(
            "El pedido debe contener productos.");

    for (int i = 0; i < detalles.Length; i++)
    {
        if (detalles[i] == null)
            return ResultadoPedido.Rechazado(
                "El pedido contiene detalles inválidos.");
    }

    // 2. Agrupar los productos repetidos.
    DetallePedido[] agrupados = AgruparDetalles(detalles);

    // 3. Consultar los precios reales del inventario.
    DetallePedido[] valorados =
        new DetallePedido[agrupados.Length];

    for (int i = 0; i < agrupados.Length; i++)
    {
        var producto = _inventario.BuscarProducto(
            agrupados[i].Codigo);

        if (producto == null)
            return ResultadoPedido.Rechazado(
                $"El producto {agrupados[i].Codigo} no existe.");

        valorados[i] = new DetallePedido(
            producto.Codigo,
            agrupados[i].Cantidad,
            producto.Precio
        );
    }

    // 4. Crear el pedido.
    Pedido pedido = new Pedido(
        GenerarId(), destino, valorados);

    // 5. Reservar los productos.
    for (int i = 0; i < valorados.Length; i++)
    {
        bool reservado = _inventario.Reservar(
            pedido.Id,
            valorados[i].Codigo,
            valorados[i].Cantidad
        );

        if (!reservado)
        {
            return CancelarPedido(
                pedido,
                $"Inventario insuficiente para " +
                $"{valorados[i].Codigo}."
            );
        }
    }

    // 6. Registrar la sede proveedora.
    pedido.AgregarSedeParticipante(_codigoSede);

    // 7. Confirmar las reservas y descontar inventario.
    if (!_inventario.Confirmar(pedido.Id))
    {
        return CancelarPedido(
            pedido,
            "No se pudieron confirmar las reservas."
        );
    }

    // 8. Confirmar el pedido.
pedido.Confirmar();

RegistrarEnHistorial(pedido);

return ResultadoPedido.Exitoso(pedido);
}

// Agrupa los detalles que tienen el mismo código.
private DetallePedido[] AgruparDetalles(
    DetallePedido[] detalles)
{
    Lista<DetallePedido> agrupados =
        new Lista<DetallePedido>();

    for (int i = 0; i < detalles.Length; i++)
    {
        DetallePedido actual = detalles[i];
        int posicion = -1;

        // Buscar si el producto ya fue agregado.
        for (int j = 0; j < agrupados.Cantidad; j++)
        {
            if (agrupados[j].Codigo == actual.Codigo)
            {
                posicion = j;
                break;
            }
        }

        if (posicion == -1)
        {
            // El producto todavía no existe en la lista.
            agrupados.Agregar(actual);
        }
        else
        {
            // Sumar las cantidades del mismo producto.
            int cantidadTotal = checked(
                agrupados[posicion].Cantidad +
                actual.Cantidad
            );

            agrupados[posicion] = new DetallePedido(
                actual.Codigo,
                cantidadTotal
            );
        }
    }

    return agrupados.ToArray();
}

// Cancela un pedido y libera sus reservas locales.
// Cancela un pedido y libera sus reservas locales.
private ResultadoPedido CancelarPedido(
    Pedido pedido, string motivo)
{
    // Liberar las reservas.
    _inventario.Liberar(pedido.Id);

    // Actualizar el estado.
    pedido.Cancelar(motivo);

    // Registrar y guardar el pedido cancelado.
    RegistrarEnHistorial(pedido);

    return ResultadoPedido.Rechazado(motivo);
}




    // Obtiene los pedidos confirmados pendientes de entrega.
    public Pedido[] ObtenerPendientes()
    {
        lock (_candado)
        {
            Lista<Pedido> pendientes = new Lista<Pedido>();

            for (int i = 0; i < _pedidos.Cantidad; i++)
            {
                if (_pedidos[i].Estado ==
                    EstadoPedido.Confirmado)
                {
                    pendientes.Agregar(_pedidos[i]);
                }
            }

            return pendientes.ToArray();
        }
    }

    // Obtiene todos los pedidos registrados.
    public Pedido[] ObtenerHistorial()
    {
        lock (_candado)
        {
            return _pedidos.ToArray();
        }
    }

    // Busca un pedido mediante su identificador.
    public Pedido? BuscarPedido(string idPedido)
    {
        lock (_candado)
        {
            for (int i = 0; i < _pedidos.Cantidad; i++)
            {
                if (_pedidos[i].Id == idPedido)
                {
                    return _pedidos[i];
                }
            }

            return null;
        }
    }
}
