
namespace ConviTEC.Core.Pedidos;

// Representa la cantidad de un producto
// reservada en una sede determinada.
public class AsignacionReserva
{
    public string CodigoSede { get; }

    public string CodigoProducto { get; }

    public int Cantidad { get; }

    public AsignacionReserva(
        string codigoSede,
        string codigoProducto,
        int cantidad)
    {
        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        if (string.IsNullOrWhiteSpace(codigoProducto))
            throw new ArgumentException(
                "El código del producto es obligatorio.",
                nameof(codigoProducto));

        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(cantidad),
                "La cantidad debe ser mayor que cero.");

        CodigoSede = codigoSede.Trim().ToUpperInvariant();

        CodigoProducto = codigoProducto.Trim();

        Cantidad = cantidad;
    }
}
