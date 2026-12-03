using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ConviTEC.Tests;

/// <summary>Flujo real de la sede de Alajuela (sin RabbitMQ): pedido, entrega, venta y estadísticas.</summary>
public class ApiFlujoRealTests : IClassFixture<ApiAlajuela>
{
        private readonly HttpClient _cliente;

        public ApiFlujoRealTests(ApiAlajuela api) => _cliente = api.CreateClient();

        [Fact]
        public async Task PedidoEntregado_RegistraVentaYAlimentaLasEstadisticas()
        {
                // Producto con existencias suficientes en el inventario sembrado.
                JsonElement inventario = await _cliente.GetFromJsonAsync<JsonElement>("/api/inventario");
                string? codigo = null;
                decimal precio = 0;
                foreach (JsonElement p in inventario.EnumerateArray())
                {
                        if (p.GetProperty("cantidad").GetInt32() >= 2)
                        {
                                codigo = p.GetProperty("codigo").GetString();
                                precio = p.GetProperty("precio").GetDecimal();
                                break;
                        }
                }
                Assert.NotNull(codigo);

                // 1. Realizar pedido a Heredia (Alajuela -> Heredia = 20 min).
                HttpResponseMessage respuesta = await _cliente.PostAsJsonAsync("/api/pedidos",
                    new { destino = "Heredia", items = new[] { new { codigo, cantidad = 2 } } });
                JsonElement pedido = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

                Assert.True(pedido.GetProperty("aceptado").GetBoolean());
                string idPedido = pedido.GetProperty("idPedido").GetString()!;
                Assert.Equal(2 * precio, pedido.GetProperty("montoTotal").GetDecimal());

                // 2. Queda pendiente.
                JsonElement pendientes = await _cliente.GetFromJsonAsync<JsonElement>("/api/pedidos/pendientes");
                Assert.Equal(1, pendientes.GetArrayLength());
                Assert.Equal(idPedido, pendientes[0].GetProperty("id").GetString());

                // 3. Entregar el siguiente punto.
                HttpResponseMessage entrega = await _cliente.PostAsync("/api/entregas/siguiente", null);
                JsonElement datos = await entrega.Content.ReadFromJsonAsync<JsonElement>();

                Assert.True(datos.GetProperty("hayPendientes").GetBoolean());
                Assert.Equal("Heredia", datos.GetProperty("destino").GetString());
                Assert.Equal(20, datos.GetProperty("tiempoMinutos").GetInt32());
                Assert.True(datos.GetProperty("recorridoTerminado").GetBoolean());

                // 4. Ya no hay pendientes, pero el pedido sigue en el historial como Entregado.
                pendientes = await _cliente.GetFromJsonAsync<JsonElement>("/api/pedidos/pendientes");
                Assert.Equal(0, pendientes.GetArrayLength());

                JsonElement historial = await _cliente.GetFromJsonAsync<JsonElement>("/api/pedidos");
                string? estado = null;
                foreach (JsonElement h in historial.EnumerateArray())
                {
                        if (h.GetProperty("id").GetString() == idPedido)
                                estado = h.GetProperty("estado").GetString();
                }
                Assert.Equal("Entregado", estado);

                // 5. La venta quedó registrada con el monto del pedido.
                JsonElement ventas = await _cliente.GetFromJsonAsync<JsonElement>("/api/ventas");
                Assert.Equal(1, ventas.GetArrayLength());
                Assert.Equal(idPedido, ventas[0].GetProperty("idPedido").GetString());
                Assert.Equal(2 * precio, ventas[0].GetProperty("montoTotal").GetDecimal());

                // 6. Producto estrella.
                JsonElement estrella = await _cliente.GetFromJsonAsync<JsonElement>("/api/estadisticas/producto-estrella");
                Assert.True(estrella.GetProperty("hayVentas").GetBoolean());
                Assert.Equal(codigo, estrella.GetProperty("codigo").GetString());
                Assert.Equal(2, estrella.GetProperty("unidadesVendidas").GetInt32());
                Assert.Equal(2 * precio, estrella.GetProperty("ingresos").GetDecimal());

                // 7. Peores pedidos: monto / tiempo de traslado.
                JsonElement peores = await _cliente.GetFromJsonAsync<JsonElement>("/api/estadisticas/peores-pedidos");
                Assert.Equal(1, peores.GetArrayLength());
                Assert.Equal(idPedido, peores[0].GetProperty("id").GetString());
                Assert.Equal(20, peores[0].GetProperty("tiempoTrasladoMin").GetInt32());
                Assert.Equal(2 * precio / 20, peores[0].GetProperty("rendimiento").GetDecimal());
        }

        [Fact]
        public async Task PedidoADestinoInalcanzable_SeRechazaConMotivoYNoCambiaElInventario()
        {
                JsonElement antes = await _cliente.GetFromJsonAsync<JsonElement>("/api/inventario");
                string codigo = antes[0].GetProperty("codigo").GetString()!;

                // Cañas solo conecta con Liberia: es inalcanzable desde Alajuela.
                HttpResponseMessage respuesta = await _cliente.PostAsJsonAsync("/api/pedidos",
                    new { destino = "Cañas", items = new[] { new { codigo, cantidad = 1 } } });
                JsonElement resultado = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

                Assert.False(resultado.GetProperty("aceptado").GetBoolean());
                Assert.False(string.IsNullOrWhiteSpace(resultado.GetProperty("motivo").GetString()));

                JsonElement despues = await _cliente.GetFromJsonAsync<JsonElement>("/api/inventario");
                Assert.Equal(antes[0].GetProperty("cantidad").GetInt32(), despues[0].GetProperty("cantidad").GetInt32());
                Assert.Equal(antes[0].GetProperty("reservado").GetInt32(), despues[0].GetProperty("reservado").GetInt32());
        }

        [Fact]
        public async Task PedidoSinProductos_DevuelveErrorDeEntrada()
        {
                HttpResponseMessage respuesta = await _cliente.PostAsJsonAsync("/api/pedidos",
                    new { destino = "Heredia", items = Array.Empty<object>() });

                Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        }
}