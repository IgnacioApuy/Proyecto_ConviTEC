using ConviTEC.Core.Modelo;

namespace ConviTEC.Core.Inventarios;

public class LineaInventario
{
    public Producto Producto { get; }
    public int Existencias { get; }
    public int Reservado { get; }

    public int Disponible => Existencias - Reservado;

    public LineaInventario(Producto producto, int existencias, int reservado)
    {
        ArgumentNullException.ThrowIfNull(producto);
        Producto = producto;
        Existencias = existencias;
        Reservado = reservado;
    }
}
