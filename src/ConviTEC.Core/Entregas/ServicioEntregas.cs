using ConviTEC.Core.Contratos;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using ConviTEC.Core.Persistencia;
using ConviTEC.Core.Rutas;

namespace ConviTEC.Core.Entregas;

public sealed record ResultadoEntrega(
    bool HayPendientes,
    string Mensaje,
    string UbicacionAnterior,
    string Destino,
    int TiempoMinutos,
    string[] Ruta,
    string[] PedidosEntregados,
    int TiempoAcumuladoMinutos,
    bool RecorridoTerminado)
{
    public static ResultadoEntrega SinPendientes(string mensaje) =>
        new(false, mensaje, "", "", 0,
            Array.Empty<string>(), Array.Empty<string>(), 0, false);
}

/// <summary>
/// Ejecuta el recorrido de entregas de una sede: entrega el destino más cercano,
/// registra la venta y avanza la ubicación del vehículo.
/// </summary>
public sealed class ServicioEntregas
{
    private readonly GestorPedidos _pedidos;
    private readonly IGestorRutas _rutas;
    private readonly HistorialVentas _ventas;
    private readonly string _codigoSede;
    private readonly string _ubicacionSede;
    private readonly ServicioPersistencia? _persistencia;
    private readonly Func<string, string> _nombreProducto;
    private readonly object _candado = new();

    private string _ubicacionActual;
    private int _tiempoAcumulado;

    public ServicioEntregas(
        GestorPedidos pedidos,
        IGestorRutas rutas,
        HistorialVentas ventas,
        string codigoSede,
        string ubicacionSede,
        ServicioPersistencia? persistencia,
        Func<string, string> nombreProducto)
    {
        _pedidos = pedidos;
        _rutas = rutas;
        _ventas = ventas;
        _codigoSede = codigoSede;
        _ubicacionSede = ubicacionSede;
        _persistencia = persistencia;
        _nombreProducto = nombreProducto;
        _ubicacionActual = ubicacionSede;
    }

    /// <summary>Pedidos confirmados que esperan ser entregados.</summary>
    public Pedido[] ObtenerPendientes()
    {
        lock (_candado)
        {
            return FiltrarConfirmados(null);
        }
    }

    public ResultadoEntrega EntregarSiguiente()
    {
        lock (_candado)
        {
            Pedido[] entregables = FiltrarConfirmados(_ubicacionActual);
            if (entregables.Length == 0)
            {
                Reiniciar();
                return ResultadoEntrega.SinPendientes(
                    "No hay entregas pendientes alcanzables desde esta sede.");
            }

            var entregas = new EntregaPendiente[entregables.Length];
            for (int i = 0; i < entregables.Length; i++)
                entregas[i] = new EntregaPendiente(entregables[i].Id, entregables[i].Destino);

            ResultadoRecorrido recorrido = _rutas.PlanificarRecorrido(_ubicacionActual, entregas);
            if (recorrido.Paradas.Length == 0)
            {
                Reiniciar();
                return ResultadoEntrega.SinPendientes(
                    "No hay entregas pendientes alcanzables desde esta sede.");
            }

            ParadaEntrega parada = recorrido.Paradas[0];
            string anterior = _ubicacionActual;
            _tiempoAcumulado += parada.TiempoMinutos;

            // Todos los pedidos con el mismo destino se entregan en una sola visita.
            var ids = new string[entregables.Length];
            int cantidad = 0;
            for (int i = 0; i < entregables.Length; i++)
            {
                if (!string.Equals(entregables[i].Destino, parada.Destino,
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                Entregar(entregables[i], _tiempoAcumulado);
                ids[cantidad++] = entregables[i].Id;
            }

            if (cantidad == 0)
                throw new InvalidOperationException(
                    $"El recorrido eligió '{parada.Destino}' pero no hay pedidos para ese destino.");

            var entregados = new string[cantidad];
            Array.Copy(ids, entregados, cantidad);

            _ubicacionActual = parada.Destino;
            _persistencia?.GuardarTodo();

            int total = _tiempoAcumulado;
            bool terminado = FiltrarConfirmados(_ubicacionActual).Length == 0;
            if (terminado)
                Reiniciar();

            string mensaje = terminado
                ? $"Entrega realizada en {parada.Destino}. Recorrido terminado: {total} min en total."
                : $"Entrega realizada en {parada.Destino}.";

            return new ResultadoEntrega(true, mensaje, anterior, parada.Destino,
                parada.TiempoMinutos, parada.Ruta, entregados, total, terminado);
        }
    }

    // Un recorrido nuevo siempre parte de la sede.
    private void Reiniciar()
    {
        _ubicacionActual = _ubicacionSede;
        _tiempoAcumulado = 0;
    }

    private void Entregar(Pedido pedido, int tiempoTraslado)
    {
        // Se usa la instancia que administra GestorPedidos.
        Pedido real = _pedidos.BuscarPedido(pedido.Id) ?? pedido;
        real.MarcarEntregado(tiempoTraslado);

        DetallePedido[] lineas = real.Detalles;
        var detalles = new DetalleVenta[lineas.Length];
        for (int i = 0; i < lineas.Length; i++)
        {
            detalles[i] = new DetalleVenta(
                lineas[i].Codigo,
                _nombreProducto(lineas[i].Codigo),
                lineas[i].Cantidad,
                lineas[i].PrecioUnitario);
        }

        _ventas.Registrar(new Venta(real.Id, DateTime.Now, _codigoSede, tiempoTraslado, detalles));
    }

    // origen == null: solo filtra por estado. Con origen: exige ruta desde ahí.
    private Pedido[] FiltrarConfirmados(string? origen)
    {
        Pedido[] todos = _pedidos.ObtenerPendientes();
        var filtrados = new Pedido[todos.Length];
        int n = 0;

        for (int i = 0; i < todos.Length; i++)
        {
            if (todos[i].Estado != EstadoPedido.Confirmado)
                continue;
            if (origen != null && !_rutas.EsAlcanzable(origen, todos[i].Destino))
                continue;
            filtrados[n++] = todos[i];
        }

        var resultado = new Pedido[n];
        Array.Copy(filtrados, resultado, n);
        return resultado;
    }
}