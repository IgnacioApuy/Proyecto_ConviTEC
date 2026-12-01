
using ConviTEC.Core.Pedidos;

namespace ConviTEC.Core.Contratos;

/// <summary>
/// Define las operaciones para registrar y consultar pedidos.
/// </summary>
public interface IGestorPedidos
{
    ResultadoPedido RegistrarPedido(
        string destino, DetallePedido[] detalles);

    Pedido[] ObtenerPendientes();

    Pedido[] ObtenerHistorial();
}
