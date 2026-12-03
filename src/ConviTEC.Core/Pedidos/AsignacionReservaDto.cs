
namespace ConviTEC.Core.Pedidos;

internal class AsignacionReservaDto
{
    public required string CodigoSede { get; set; }

    public required string CodigoProducto { get; set; }

    public required int Cantidad { get; set; }

    public static AsignacionReservaDto DesdeAsignacion(
        AsignacionReserva asignacion)
    {
        return new AsignacionReservaDto
        {
            CodigoSede = asignacion.CodigoSede,
            CodigoProducto = asignacion.CodigoProducto,
            Cantidad = asignacion.Cantidad
        };
    }
}
