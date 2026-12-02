
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Pedidos;

// Coordina el registro y la administración de pedidos.
public class GestorPedidos : IGestorPedidos
{
    private readonly IInventario _inventario;
    private readonly string _codigoSede;
    private readonly Lista<Pedido> _pedidos;
    private readonly object _candado = new object();

    public GestorPedidos(IInventario inventario,
                         string codigoSede)
    {
        ArgumentNullException.ThrowIfNull(inventario);

        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        _inventario = inventario;
        _codigoSede = codigoSede.Trim();
        _pedidos = new Lista<Pedido>();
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

    // 9. Guardar en el historial.
    lock (_candado)
    {
        _pedidos.Agregar(pedido);
    }

    // 10. Devolver el resultado.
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
private ResultadoPedido CancelarPedido(
    Pedido pedido, string motivo)
{
    // Liberar todas las reservas del pedido.
    _inventario.Liberar(pedido.Id);

    // Actualizar su estado.
    pedido.Cancelar(motivo);

    // Conservar el pedido en el historial.
    lock (_candado)
    {
        _pedidos.Agregar(pedido);
    }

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
