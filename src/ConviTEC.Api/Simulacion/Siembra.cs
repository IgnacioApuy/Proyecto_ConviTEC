using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Api.Simulacion;

/// <summary>Datos iniciales temporales. Se borra cuando haya pedidos reales.</summary>
public static class Siembra
{
    public static void SembrarInventario(Inventario inventario, string nombreSede)
    {
        int sede = DatosSimulados.IndiceDeSede(nombreSede);
        if (sede < 0) return;

        for (int i = 0; i < DatosSimulados.Productos.Length; i++)
        {
            ProductoSim p = DatosSimulados.Productos[i];
            var producto = new Producto(p.Codigo, p.Nombre, p.Descripcion, p.Categoria, p.Precio);
            inventario.AgregarProducto(producto, DatosSimulados.Existencias[i][sede]);
        }
    }

    public static void SembrarVentas(HistorialVentas historial, string codigoSede)
    {
        PedidoSim[] entregados = DatosSimulados.PorEstado("Entregado");
        for (int i = 0; i < entregados.Length; i++)
        {
            PedidoSim pedido = entregados[i];
            var detalles = new DetalleVenta[pedido.Detalles.Length];
            for (int j = 0; j < detalles.Length; j++)
            {
                Detalle d = pedido.Detalles[j];
                detalles[j] = new DetalleVenta(d.Codigo, d.Nombre, d.Cantidad, d.PrecioUnitario);
            }

            historial.Registrar(new Venta(
                pedido.Id,
                pedido.FechaEntrega ?? pedido.FechaCreacion,
                codigoSede,
                pedido.TiempoTrasladoMin ?? 0,
                detalles));
        }
    }
}