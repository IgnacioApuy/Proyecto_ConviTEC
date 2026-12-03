
namespace ConviTEC.Core.Pedidos;

// Estados internos del procesamiento distribuido.
public enum EstadoTransaccion
{
    Preparando,
    Confirmando,
    Cancelando,
    Confirmada,
    Cancelada
}
