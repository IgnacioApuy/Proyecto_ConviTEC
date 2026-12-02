
namespace ConviTEC.Core.Mensajeria;

// Registra el estado de un pedido remoto.
internal class ReservaRemota
{
    public string IdPedido { get; }

    public string SedeOrigen { get; }

    public EstadoReservaRemota Estado { get; set; }

    public ReservaRemota(
        string idPedido,
        string sedeOrigen,
        EstadoReservaRemota estado)
    {
        IdPedido = idPedido;
        SedeOrigen = sedeOrigen;
        Estado = estado;
    }
}
