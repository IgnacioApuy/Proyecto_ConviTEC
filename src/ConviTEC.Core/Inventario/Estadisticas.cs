using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Core.Inventarios;

public class ResumenProducto
{
    public string Codigo { get; }
    public string Nombre { get; }
    public int UnidadesVendidas { get; private set; }

    public decimal Ingresos { get; private set; }

    public ResumenProducto(string codigo, string nombre)
    {
        Codigo = codigo;
        Nombre = nombre;
    }

    internal void Acumular(int unidades, decimal ingresos)
    {
        UnidadesVendidas += unidades;
        Ingresos += ingresos;
    }
}

public class RendimientoPedido
{
    public string IdPedido { get; }
    public decimal MontoTotal { get; }
    public int TiempoTrasladoMinutos { get; }
    public decimal Rendimiento { get; }

    public RendimientoPedido(Venta venta)
    {
        IdPedido = venta.IdPedido;
        MontoTotal = venta.MontoTotal;
        TiempoTrasladoMinutos = venta.TiempoTrasladoMinutos;
        Rendimiento = venta.Rendimiento;
    }
}

public static class Estadisticas
{

    public static ResumenProducto[] RankingProductos(Venta[] ventas)
    {
        ArgumentNullException.ThrowIfNull(ventas);

        // El AVL sirve de acumulador: una entrada por código de producto.
        var acumulado = new ArbolAVL<string, ResumenProducto>();

        foreach (Venta venta in ventas)
        {
            ArgumentNullException.ThrowIfNull(venta, nameof(ventas));

            foreach (DetalleVenta detalle in venta.ObtenerDetalles())
            {
                if (!acumulado.Buscar(detalle.CodigoProducto, out ResumenProducto? resumen))
                {
                    resumen = new ResumenProducto(detalle.CodigoProducto, detalle.NombreProducto);
                    acumulado.Insertar(detalle.CodigoProducto, resumen);
                }

                resumen.Acumular(detalle.Cantidad, detalle.Subtotal);
            }
        }

        ResumenProducto[] ranking = acumulado.ObtenerValoresInOrden();

        Ordenamiento.MergeSort(ranking, (a, b) =>
        {
            int porIngresos = b.Ingresos.CompareTo(a.Ingresos); // descendente
            return porIngresos != 0 ? porIngresos : string.CompareOrdinal(a.Codigo, b.Codigo);
        });

        return ranking;
    }
    public static ResumenProducto? ProductoEstrella(Venta[] ventas)
    {
        ResumenProducto[] ranking = RankingProductos(ventas);
        return ranking.Length == 0 ? null : ranking[0];
    }
    public static RendimientoPedido[] PeoresPedidos(Venta[] ventas, int cantidad = 5)
    {
        ArgumentNullException.ThrowIfNull(ventas);
        if (cantidad < 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad no puede ser negativa.");

        RendimientoPedido[] todos = new RendimientoPedido[ventas.Length];
        for (int i = 0; i < ventas.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(ventas[i], nameof(ventas));
            todos[i] = new RendimientoPedido(ventas[i]);
        }

        Ordenamiento.MergeSort(todos, (a, b) =>
        {
            int porRendimiento = a.Rendimiento.CompareTo(b.Rendimiento); // ascendente: el peor primero
            return porRendimiento != 0 ? porRendimiento : string.CompareOrdinal(a.IdPedido, b.IdPedido);
        });

        int cuantos = Math.Min(cantidad, todos.Length);
        RendimientoPedido[] peores = new RendimientoPedido[cuantos];
        for (int i = 0; i < cuantos; i++)
            peores[i] = todos[i];

        return peores;
    }

    public static decimal IngresosTotales(Venta[] ventas)
    {
        ArgumentNullException.ThrowIfNull(ventas);

        decimal total = 0;
        foreach (Venta venta in ventas)
        {
            ArgumentNullException.ThrowIfNull(venta, nameof(ventas));
            total += venta.MontoTotal;
        }

        return total;
    }
}
