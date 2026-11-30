using ConviTEC.Core.Configuracion;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Api.Endpoints;

/// <summary>Endpoints conectados a los módulos reales de inventario, catálogo y ventas.</summary>
public static class EndpointsReales
{
    public static void MapEndpointsReales(this WebApplication app, ConfigSede config)
    {
        app.MapGet("/api/inventario", (Inventario inventario) =>
        {
            LineaInventario[] lineas = inventario.ObtenerLineas();
            var resultado = new object[lineas.Length];
            for (int i = 0; i < lineas.Length; i++)
            {
                Producto p = lineas[i].Producto;
                resultado[i] = new
                {
                    p.Codigo, p.Nombre, p.Categoria, p.Precio,
                    Cantidad = lineas[i].Existencias,
                    lineas[i].Reservado,
                    lineas[i].Disponible
                };
            }
            return Results.Ok(resultado);
        });

        app.MapGet("/api/catalogo", (CatalogoGlobal catalogo) =>
        {
            EntradaCatalogoGlobal[] entradas = catalogo.Consultar();
            var resultado = new object[entradas.Length];
            for (int i = 0; i < entradas.Length; i++)
            {
                Producto p = entradas[i].Producto;
                DisponibilidadSede[] sedes = entradas[i].Sedes;
                var disponibilidad = new object[sedes.Length];
                for (int s = 0; s < sedes.Length; s++)
                    disponibilidad[s] = new { Sede = sedes[s].CodigoSede, sedes[s].Cantidad };

                resultado[i] = new { p.Codigo, p.Nombre, p.Descripcion, p.Categoria, p.Precio, Disponibilidad = disponibilidad };
            }
            return Results.Ok(resultado);
        });

        app.MapGet("/api/ventas", (HistorialVentas historial) =>
        {
            Venta[] ventas = historial.ObtenerHistorial();
            var resultado = new object[ventas.Length];
            for (int i = 0; i < ventas.Length; i++)
            {
                Venta v = ventas[i];
                DetalleVenta[] detalles = v.ObtenerDetalles();
                var items = new object[detalles.Length];
                for (int j = 0; j < detalles.Length; j++)
                    items[j] = new
                    {
                        Codigo = detalles[j].CodigoProducto,
                        Nombre = detalles[j].NombreProducto,
                        detalles[j].Cantidad,
                        detalles[j].PrecioUnitario,
                        detalles[j].Subtotal
                    };

                string idVenta = v.IdPedido.StartsWith("PED-") ? "V" + v.IdPedido.Substring(4) : "V-" + v.IdPedido;
                resultado[i] = new
                {
                    IdVenta = idVenta,
                    v.IdPedido,
                    v.Fecha,
                    Sede = config.Nombre,
                    Detalles = items,
                    v.MontoTotal
                };
            }
            return Results.Ok(resultado);
        });

        app.MapGet("/api/estadisticas/producto-estrella", (HistorialVentas historial) =>
        {
            ResumenProducto? estrella = Estadisticas.ProductoEstrella(historial.ObtenerHistorial());
            if (estrella == null)
                return Results.Ok(new { hayVentas = false, mensaje = "Aún no hay ventas registradas." });

            return Results.Ok(new
            {
                hayVentas = true,
                estrella.Codigo,
                estrella.Nombre,
                estrella.UnidadesVendidas,
                Precio = estrella.UnidadesVendidas == 0 ? 0 : estrella.Ingresos / estrella.UnidadesVendidas,
                estrella.Ingresos
            });
        });
    }
}