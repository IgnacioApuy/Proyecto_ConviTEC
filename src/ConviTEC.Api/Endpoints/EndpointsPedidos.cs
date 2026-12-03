using ConviTEC.Core.Configuracion;
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Entregas;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using ConviTEC.Core.Rutas;

namespace ConviTEC.Api.Endpoints;

public record ItemSolicitud(string? Codigo, int Cantidad);
public record SolicitudPedido(string? Destino, ItemSolicitud[]? Items);

/// <summary>Endpoints de pedidos, entregas y estadísticas de rendimiento, conectados al Core.</summary>
public static class EndpointsPedidos
{
        public static void MapEndpointsPedidos(this WebApplication app, ConfigSede config)
        {
                app.MapGet("/api/pedidos", (GestorPedidos pedidos, CatalogoGlobal catalogo) =>
                    Results.Ok(ConstruirPedidos(pedidos.ObtenerHistorial(), catalogo)));

                app.MapGet("/api/pedidos/pendientes", (ServicioEntregas entregas, CatalogoGlobal catalogo) =>
                    Results.Ok(ConstruirPedidos(entregas.ObtenerPendientes(), catalogo)));

                app.MapGet("/api/entregas/pendientes", (ServicioEntregas entregas, CatalogoGlobal catalogo) =>
                    Results.Ok(ConstruirPedidos(entregas.ObtenerPendientes(), catalogo)));

                app.MapGet("/api/destinos", (IGestorRutas rutas) => Results.Ok(rutas.ObtenerDestinos()));

                app.MapGet("/api/estadisticas/peores-pedidos",
                    (HistorialVentas historial, GestorPedidos pedidos) => PeoresPedidos(historial, pedidos));

                app.MapPost("/api/pedidos", (SolicitudPedido? solicitud, GestorPedidos pedidos,
            CatalogoGlobal catalogo, IGestorRutas rutas) =>
            RealizarPedido(solicitud, pedidos, catalogo, rutas));

                app.MapPost("/api/entregas/siguiente", (ServicioEntregas entregas) => SiguienteEntrega(entregas));
        }

        private static async Task<IResult> RealizarPedido(
    SolicitudPedido? solicitud, GestorPedidos pedidos,
    CatalogoGlobal catalogo, IGestorRutas rutas)
        {
                string? error = Validar(solicitud);
                if (error != null)
                        return Results.BadRequest(new { error });

                ItemSolicitud[] items = solicitud!.Items!;
                EntradaCatalogoGlobal[] entradas = catalogo.Consultar();
                var detalles = new DetallePedido[items.Length];

                for (int i = 0; i < items.Length; i++)
                {
                        string codigo = items[i].Codigo!.Trim();
                        Producto? producto = BuscarProducto(entradas, codigo);
                        if (producto == null)
                                return Results.BadRequest(new { error = $"El producto '{codigo}' no existe en el catálogo." });

                        detalles[i] = new DetallePedido(producto.Codigo, items[i].Cantidad, producto.Precio);
                }

                string? destino = BuscarDestino(rutas.ObtenerDestinos(), solicitud.Destino!.Trim());
                if (destino == null)
                        return Rechazo($"El destino '{solicitud.Destino.Trim()}' no existe en la red de distribución.");

                try
                {
                        ResultadoPedido r = await pedidos.RegistrarPedidoAsync(destino, detalles);

                        if (r.PendienteRecuperacion)
                                return Results.Ok(new
                                {
                                        aceptado = false,
                                        pendiente = true,
                                        idPedido = r.IdPedido,
                                        motivo = r.Mensaje ?? r.Motivo ?? "Una sede no respondió; el pedido queda en recuperación."
                                });

                        if (!r.Aceptado)
                                return Rechazo(r.Motivo ?? "El pedido fue rechazado.");

                        return Results.Ok(new
                        {
                                aceptado = true,
                                idPedido = r.IdPedido,
                                mensaje = r.Mensaje ?? $"Pedido {r.IdPedido} aceptado. Destino: {destino}.",
                                montoTotal = r.MontoTotal
                        });
                }
                catch (ArgumentException ex)
                {
                        return Results.BadRequest(new { error = ex.Message });
                }
                catch (InvalidOperationException ex)
                {
                        return Results.Json(new { error = ex.Message }, statusCode: 500);
                }
        }

        private static IResult Rechazo(string motivo) =>
            Results.Ok(new { aceptado = false, motivo });

        private static string? Validar(SolicitudPedido? solicitud)
        {
                if (solicitud == null) return "Falta el cuerpo de la solicitud.";
                if (string.IsNullOrWhiteSpace(solicitud.Destino)) return "Debe indicar el destino.";
                if (solicitud.Items == null || solicitud.Items.Length == 0)
                        return "El pedido debe incluir al menos un producto.";

                for (int i = 0; i < solicitud.Items.Length; i++)
                {
                        ItemSolicitud? item = solicitud.Items[i];
                        if (item == null || string.IsNullOrWhiteSpace(item.Codigo))
                                return $"El producto #{i + 1} no tiene código.";
                        if (item.Cantidad <= 0)
                                return $"La cantidad de '{item.Codigo}' debe ser mayor que cero.";
                        for (int j = 0; j < i; j++)
                        {
                                if (string.Equals(solicitud.Items[j]?.Codigo?.Trim(), item.Codigo.Trim(),
                                        StringComparison.OrdinalIgnoreCase))
                                        return $"El producto '{item.Codigo}' está repetido en el pedido.";
                        }
                }
                return null;
        }

        private static Producto? BuscarProducto(EntradaCatalogoGlobal[] entradas, string codigo)
        {
                for (int i = 0; i < entradas.Length; i++)
                {
                        if (string.Equals(entradas[i].Producto.Codigo, codigo, StringComparison.OrdinalIgnoreCase))
                                return entradas[i].Producto;
                }
                return null;
        }

        private static string? BuscarDestino(string[] destinos, string nombre)
        {
                for (int i = 0; i < destinos.Length; i++)
                {
                        if (string.Equals(destinos[i], nombre, StringComparison.OrdinalIgnoreCase))
                                return destinos[i];
                }
                return null;
        }

        public static string NombreProducto(CatalogoGlobal catalogo, string codigo)
        {
                EntradaCatalogoGlobal[] entradas = catalogo.Consultar();
                for (int i = 0; i < entradas.Length; i++)
                {
                        if (entradas[i].Producto.Codigo == codigo)
                                return entradas[i].Producto.Nombre;
                }
                return codigo;
        }

        private static object[] ConstruirPedidos(Pedido[] pedidos, CatalogoGlobal catalogo)
        {
                var resultado = new object[pedidos.Length];
                for (int i = 0; i < pedidos.Length; i++)
                {
                        Pedido p = pedidos[i];
                        DetallePedido[] lineas = p.Detalles;
                        var items = new object[lineas.Length];
                        for (int j = 0; j < lineas.Length; j++)
                        {
                                items[j] = new
                                {
                                        Codigo = lineas[j].Codigo,
                                        Nombre = NombreProducto(catalogo, lineas[j].Codigo),
                                        lineas[j].Cantidad,
                                        lineas[j].PrecioUnitario,
                                        lineas[j].Subtotal
                                };
                        }

                        resultado[i] = new
                        {
                                p.Id,
                                p.FechaCreacion,
                                Estado = p.Estado.ToString(),
                                p.Destino,
                                p.SedesParticipantes,
                                Detalles = items,
                                p.MontoTotal,
                                p.TiempoTrasladoMin,
                                p.MotivoCancelacion
                        };
                }
                return resultado;
        }

        // El ordenamiento lo hace Estadisticas.PeoresPedidos (código propio del Core).
        private static IResult PeoresPedidos(HistorialVentas historial, GestorPedidos pedidos)
        {
                RendimientoPedido[] peores = Estadisticas.PeoresPedidos(historial.ObtenerHistorial(), 10);
                var resultado = new object[peores.Length];
                for (int i = 0; i < peores.Length; i++)
                {
                        Pedido? pedido = pedidos.BuscarPedido(peores[i].IdPedido);
                        resultado[i] = new
                        {
                                Id = peores[i].IdPedido,
                                Destino = pedido?.Destino ?? "-",
                                peores[i].MontoTotal,
                                TiempoTrasladoMin = peores[i].TiempoTrasladoMinutos,
                                Rendimiento = peores[i].TiempoTrasladoMinutos == 0
    ? (decimal?)null
    : peores[i].Rendimiento
                        };
                }
                return Results.Ok(resultado);
        }

        private static IResult SiguienteEntrega(ServicioEntregas entregas)
        {
                try
                {
                        ResultadoEntrega r = entregas.EntregarSiguiente();
                        if (!r.HayPendientes)
                                return Results.Ok(new { hayPendientes = false, mensaje = r.Mensaje });

                        return Results.Ok(new
                        {
                                hayPendientes = true,
                                mensaje = r.Mensaje,
                                ubicacionActual = r.UbicacionAnterior,
                                destino = r.Destino,
                                tiempoMinutos = r.TiempoMinutos,
                                tiempoTotalMinutos = r.TiempoAcumuladoMinutos,
                                ruta = r.Ruta,
                                pedidos = r.PedidosEntregados,
                                recorridoTerminado = r.RecorridoTerminado,
                                proximaSalida = HorarioSalidas.ProximaSalida(DateTime.Now)
                        });
                }
                catch (InvalidOperationException ex)
                {
                        return Results.BadRequest(new { error = ex.Message });
                }
        }
}