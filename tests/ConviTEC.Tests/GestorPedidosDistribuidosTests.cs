
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using ConviTEC.Core.Mensajeria;
using Xunit;

namespace ConviTEC.Tests;

public class GestorPedidosDistribuidosTests : IDisposable
{
    private readonly string[] _codigos =
    {
        "ALA", "LIB", "SJO", "LIM"
    };

    private readonly string[] _nombres =
    {
        "Alajuela", "Liberia", "San José", "Limón"
    };

    private readonly Inventario[] _inventarios =
        new Inventario[4];

    private readonly MensajeriaSimulada[] _mensajerias =
        new MensajeriaSimulada[4];

    private readonly ProcesadorMensajes[] _procesadores =
        new ProcesadorMensajes[4];

    private readonly CatalogoGlobal _catalogoGlobal =
        new CatalogoGlobal();

    private readonly GestorTransacciones _transacciones =
        new GestorTransacciones();

    private readonly GestorSolicitudes _solicitudes;

    private readonly GestorPedidos _gestor;

    private bool _rutaAlcanzable = true;

    private bool _perderConfirmacion;

    private bool _perderReserva;

    public GestorPedidosDistribuidosTests()
    {
        int[] cantidades = { 8, 4, 5, 10 };

        Producto producto = new Producto(
            "P1",
            "Leche",
            "",
            "General",
            1000m);

        for (int i = 0; i < _codigos.Length; i++)
        {
            Sede sede = new Sede(
                _codigos[i],
                _nombres[i],
                _nombres[i]);

            _inventarios[i] = new Inventario(sede);

            _inventarios[i].AgregarProducto(
                producto,
                cantidades[i]);

            _catalogoGlobal.ActualizarDisponibilidad(
                _codigos[i],
                producto,
                cantidades[i]);

            _mensajerias[i] =
                new MensajeriaSimulada();

            _procesadores[i] =
                new ProcesadorMensajes(
                    _inventarios[i],
                    _mensajerias[i],
                    _codigos[i]);

            _procesadores[i].Iniciar();
        }

        // Conectar las cuatro sedes simuladas.
        for (int i = 0; i < _mensajerias.Length; i++)
        {
            _mensajerias[i].AlEnviar =
                mensaje => EnrutarMensaje(mensaje);
        }

        // Alajuela será la sede coordinadora.
        _solicitudes = new GestorSolicitudes(
            _mensajerias[0],
            _procesadores[0],
            "ALA");

        _gestor = new GestorPedidos(
            _inventarios[0],
            "ALA",
            catalogoGlobal: _catalogoGlobal,
            gestorSolicitudes: _solicitudes,
            gestorTransacciones: _transacciones,
            validarRuta: (origen, destino) =>
                _rutaAlcanzable);
    }


[Fact]
public async Task PedidoLocal_SeConfirma()
{
    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(5));

    Assert.True(resultado.Aceptado);

    Assert.False(resultado.PendienteRecuperacion);

    Assert.Equal(5000m, resultado.MontoTotal);

    Assert.Equal(3, _inventarios[0].Existencias("P1"));

    Assert.Equal(4, _inventarios[1].Existencias("P1"));

    Assert.Equal(22, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Pedido pedido =
        Assert.Single(_gestor.ObtenerPendientes());

    Assert.Equal(
        "ALA",
        Assert.Single(pedido.SedesParticipantes));
}

[Fact]
public async Task PedidoDosSedes_SeConfirma()
{
    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(10));

    Assert.True(resultado.Aceptado);

    Assert.Equal(10000m, resultado.MontoTotal);

    Assert.Equal(0, _inventarios[0].Existencias("P1"));

    Assert.Equal(2, _inventarios[1].Existencias("P1"));

    Assert.Equal(5, _inventarios[2].Existencias("P1"));

    Assert.Equal(10, _inventarios[3].Existencias("P1"));

    Assert.Equal(17, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Pedido pedido =
        Assert.Single(_gestor.ObtenerPendientes());

    Assert.Equal(2, pedido.SedesParticipantes.Length);

    Assert.Contains("ALA", pedido.SedesParticipantes);

    Assert.Contains("LIB", pedido.SedesParticipantes);
}

[Fact]
public async Task PedidoCuatroSedes_SeConfirma()
{
    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(20));

    Assert.True(resultado.Aceptado);

    Assert.Equal(20000m, resultado.MontoTotal);

    Assert.Equal(0, _inventarios[0].Existencias("P1"));

    Assert.Equal(0, _inventarios[1].Existencias("P1"));

    Assert.Equal(0, _inventarios[2].Existencias("P1"));

    Assert.Equal(7, _inventarios[3].Existencias("P1"));

    Assert.Equal(7, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Pedido pedido =
        Assert.Single(_gestor.ObtenerPendientes());

    Assert.Equal(
        EstadoPedido.Confirmado,
        pedido.Estado);

    Assert.Equal(
        4,
        pedido.SedesParticipantes.Length);

    TransaccionPedido transaccion =
        Assert.Single(_transacciones.ObtenerTodas());

    Assert.Equal(
        EstadoTransaccion.Confirmada,
        transaccion.Estado);
}


[Fact]
public async Task ProductoRemoto_SeConfirma()
{
    Producto producto = new Producto(
        "P2",
        "Pan",
        "",
        "General",
        500m);

    // El producto solamente existe en San José.
    _inventarios[2].AgregarProducto(producto, 10);

    _catalogoGlobal.ActualizarDisponibilidad(
        "SJO",
        producto,
        10);

    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            new DetallePedido[]
            {
                new DetallePedido("P2", 4)
            });

    Assert.True(resultado.Aceptado);

    Assert.Equal(2000m, resultado.MontoTotal);

    Assert.Equal(
        6,
        _inventarios[2].Existencias("P2"));

    Assert.Equal(0, ReservasTotales("P2"));

    Pedido pedido =
        Assert.Single(_gestor.ObtenerPendientes());

    Assert.Equal(
        "SJO",
        Assert.Single(pedido.SedesParticipantes));
}

[Fact]
public async Task InventarioGlobalInsuficiente_SeCancela()
{
    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(30));

    Assert.False(resultado.Aceptado);

    Assert.False(resultado.PendienteRecuperacion);

    Assert.Equal(27, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Assert.Equal(8, _inventarios[0].Disponibilidad("P1"));

    Assert.Equal(4, _inventarios[1].Disponibilidad("P1"));

    Assert.Equal(5, _inventarios[2].Disponibilidad("P1"));

    Assert.Equal(10, _inventarios[3].Disponibilidad("P1"));

    Assert.Empty(_gestor.ObtenerPendientes());

    Pedido pedido =
        Assert.Single(_gestor.ObtenerHistorial());

    Assert.Equal(
        EstadoPedido.Cancelado,
        pedido.Estado);

    TransaccionPedido transaccion =
        Assert.Single(_transacciones.ObtenerTodas());

    Assert.Equal(
        EstadoTransaccion.Cancelada,
        transaccion.Estado);
}

[Fact]
public async Task DestinoInalcanzable_SeCancela()
{
    _rutaAlcanzable = false;

    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Liberia",
            CrearDetalles(20));

    Assert.False(resultado.Aceptado);

    Assert.False(resultado.PendienteRecuperacion);

    Assert.Equal(27, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Assert.Empty(_gestor.ObtenerPendientes());

    Pedido pedido =
        Assert.Single(_gestor.ObtenerHistorial());

    Assert.Equal(
        EstadoPedido.Cancelado,
        pedido.Estado);

    TransaccionPedido transaccion =
        Assert.Single(_transacciones.ObtenerTodas());

    Assert.Empty(transaccion.Plan.SedesContactadas);

    Assert.Empty(transaccion.Plan.Asignaciones);
}

[Fact]
public async Task ConfirmacionSinRespuesta_QuedaPendiente()
{
    _perderConfirmacion = true;

    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(20));

    Assert.False(resultado.Aceptado);

    Assert.True(resultado.PendienteRecuperacion);

    Assert.NotNull(resultado.IdPedido);

    TransaccionPedido transaccion =
        Assert.Single(_transacciones.ObtenerPendientes());

    Assert.Equal(
        EstadoTransaccion.Confirmando,
        transaccion.Estado);

    Assert.Equal(
        "SJO",
        Assert.Single(transaccion.SedesPendientes));

    Assert.Empty(_gestor.ObtenerPendientes());

    // San José confirmó, pero su respuesta se perdió.
    Assert.Equal(
        0,
        _inventarios[2].Existencias("P1"));

    Assert.Equal(7, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());
}

[Fact]
public async Task Recuperacion_NoDescuentaDosVeces()
{
    _perderConfirmacion = true;

    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(20));

    Assert.True(resultado.PendienteRecuperacion);

    int existenciasAntes = ExistenciasTotales();

    // Restablecer la comunicación.
    _perderConfirmacion = false;

    int recuperadas =
        await _gestor
            .RecuperarTransaccionesPendientesAsync();

    Assert.Equal(1, recuperadas);

    Assert.Equal(
        existenciasAntes,
        ExistenciasTotales());

    Assert.Equal(7, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Assert.Empty(
        _transacciones.ObtenerPendientes());

    Pedido pedido =
        Assert.Single(_gestor.ObtenerPendientes());

    Assert.Equal(
        EstadoPedido.Confirmado,
        pedido.Estado);

    Assert.Equal(resultado.IdPedido, pedido.Id);

    // Una segunda recuperación tampoco debe
    // duplicar el pedido ni descontar inventario.
    int segundaRecuperacion =
        await _gestor
            .RecuperarTransaccionesPendientesAsync();

    Assert.Equal(0, segundaRecuperacion);

    Assert.Single(_gestor.ObtenerHistorial());

    Assert.Equal(7, ExistenciasTotales());
}

[Fact]
public async Task ReservaSinRespuesta_LiberaTodo()
{
    _perderReserva = true;

    ResultadoPedido resultado =
        await _gestor.RegistrarPedidoAsync(
            "Cartago",
            CrearDetalles(20));

    Assert.False(resultado.Aceptado);

    Assert.False(resultado.PendienteRecuperacion);

    Assert.Equal(27, ExistenciasTotales());

    Assert.Equal(0, ReservasTotales());

    Assert.Equal(
        5,
        _inventarios[2].Disponibilidad("P1"));

    TransaccionPedido transaccion =
        Assert.Single(_transacciones.ObtenerTodas());

    Assert.Equal(
        EstadoTransaccion.Cancelada,
        transaccion.Estado);

    Assert.Contains(
        "SJO",
        transaccion.Plan.SedesContactadas);

    Assert.Empty(transaccion.SedesPendientes);

    Assert.Empty(_gestor.ObtenerPendientes());
}

    private void EnrutarMensaje(Mensaje mensaje)
    {
        // Simular pérdida de respuestas de San José.
        if (_perderConfirmacion &&
            mensaje.SedeOrigen == "SJO" &&
            mensaje.Tipo == TipoMensaje.RespuestaOperacion)
        {
            return;
        }

        if (_perderReserva &&
            mensaje.SedeOrigen == "SJO" &&
            mensaje.Tipo == TipoMensaje.RespuestaReserva)
        {
            return;
        }

        for (int i = 0; i < _codigos.Length; i++)
        {
            if (_codigos[i] == mensaje.SedeDestino)
            {
                _mensajerias[i].Recibir(mensaje);
                return;
            }
        }

        throw new InvalidOperationException(
            "La sede de destino no existe.");
    }

    private static DetallePedido[] CrearDetalles(
        int cantidad)
    {
        return new DetallePedido[]
        {
            new DetallePedido("P1", cantidad)
        };
    }

    private int ExistenciasTotales(string codigo = "P1")
    {
        int total = 0;

        for (int i = 0; i < _inventarios.Length; i++)
        {
            total += _inventarios[i].Existencias(codigo);
        }

        return total;
    }

    private int ReservasTotales(string codigo = "P1")
    {
        int total = 0;

        for (int i = 0; i < _inventarios.Length; i++)
        {
            total += _inventarios[i].Reservado(codigo);
        }

        return total;
    }

    public void Dispose()
    {
        _solicitudes.Dispose();
    }
}
