
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using Xunit;

namespace ConviTEC.Tests;

public class GestorPedidosTests
{
    // Crea un inventario independiente para cada prueba.
    private static Inventario CrearInventario()
    {
        Sede sede = new Sede(
            "ALA", "Alajuela", "Alajuela");

        Inventario inventario = new Inventario(sede);

        inventario.AgregarProducto(
            new Producto(
                "P1", "Leche", "", "General", 1000m),
            10
        );

        inventario.AgregarProducto(
            new Producto(
                "P2", "Pan", "", "General", 500m),
            5
        );

        return inventario;
    }

    [Fact]
    public void PedidoValido_SeConfirma()
    {
        var inventario = CrearInventario();
        var gestor = new GestorPedidos(inventario, "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 3)
            }
        );

        Assert.True(resultado.Aceptado);
        Assert.NotNull(resultado.IdPedido);
        Assert.Equal(3000m, resultado.MontoTotal);

        Pedido pedido = Assert.Single(
            gestor.ObtenerHistorial());

        Assert.Equal(EstadoPedido.Confirmado, pedido.Estado);
        Assert.Equal(resultado.IdPedido, pedido.Id);
        Assert.Equal("ALA", Assert.Single(
            pedido.SedesParticipantes));

        Assert.Equal(7, inventario.Existencias("P1"));
        Assert.Equal(7, inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void InventarioInsuficiente_SeCancela()
    {
        var inventario = CrearInventario();
        var gestor = new GestorPedidos(inventario, "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 15)
            }
        );

        Assert.False(resultado.Aceptado);
        Assert.NotNull(resultado.Motivo);

        Pedido pedido = Assert.Single(
            gestor.ObtenerHistorial());

        Assert.Equal(EstadoPedido.Cancelado, pedido.Estado);
        Assert.Equal(10, inventario.Existencias("P1"));
        Assert.Equal(10, inventario.Disponibilidad("P1"));
        Assert.Empty(gestor.ObtenerPendientes());
    }

    [Fact]
    public void ProductoInexistente_SeRechaza()
    {
        var inventario = CrearInventario();
        var gestor = new GestorPedidos(inventario, "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P99", 2)
            }
        );

        Assert.False(resultado.Aceptado);
        Assert.NotNull(resultado.Motivo);
        Assert.Empty(gestor.ObtenerPendientes());
        Assert.Equal(10, inventario.Existencias("P1"));
    }

    [Fact]
    public void PedidoSinProductos_SeRechaza()
    {
        var gestor = new GestorPedidos(
            CrearInventario(), "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia", new DetallePedido[0]);

        Assert.False(resultado.Aceptado);
        Assert.Empty(gestor.ObtenerHistorial());
    }

    [Fact]
    public void DestinoVacio_SeRechaza()
    {
        var gestor = new GestorPedidos(
            CrearInventario(), "ALA");

        var resultado = gestor.RegistrarPedido(
            "",
            new DetallePedido[]
            {
                new DetallePedido("P1", 2)
            }
        );

        Assert.False(resultado.Aceptado);
        Assert.Empty(gestor.ObtenerHistorial());
    }

    [Fact]
    public void ProductosRepetidos_SeAgrupan()
    {
        var inventario = CrearInventario();
        var gestor = new GestorPedidos(inventario, "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 2),
                new DetallePedido("P1", 3)
            }
        );

        Assert.True(resultado.Aceptado);
        Assert.Equal(5000m, resultado.MontoTotal);
        Assert.Equal(5, inventario.Existencias("P1"));

        Pedido pedido = Assert.Single(
            gestor.ObtenerHistorial());

        DetallePedido detalle = Assert.Single(
            pedido.Detalles);

        Assert.Equal(5, detalle.Cantidad);
    }

    [Fact]
    public void PrecioCliente_SeUtilizaPrecioReal()
    {
        var gestor = new GestorPedidos(
            CrearInventario(), "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 2, 1m)
            }
        );

        Assert.True(resultado.Aceptado);
        Assert.Equal(2000m, resultado.MontoTotal);
    }

    [Fact]
    public void ReservaParcialFallida_LiberaTodo()
    {
        var inventario = CrearInventario();
        var gestor = new GestorPedidos(inventario, "ALA");

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 4),
                new DetallePedido("P2", 8)
            }
        );

        Assert.False(resultado.Aceptado);

        // No se descontaron existencias.
        Assert.Equal(10, inventario.Existencias("P1"));
        Assert.Equal(5, inventario.Existencias("P2"));

        // Tampoco quedaron unidades reservadas.
        Assert.Equal(10, inventario.Disponibilidad("P1"));
        Assert.Equal(5, inventario.Disponibilidad("P2"));

        Pedido pedido = Assert.Single(
            gestor.ObtenerHistorial());

        Assert.Equal(EstadoPedido.Cancelado, pedido.Estado);
    }

    [Fact]
    public void Historial_ContienePedidosProcesados()
    {
        var gestor = new GestorPedidos(
            CrearInventario(), "ALA");

        gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 2)
            }
        );

        gestor.RegistrarPedido(
            "Cartago",
            new DetallePedido[]
            {
                new DetallePedido("P2", 20)
            }
        );

        Pedido[] historial = gestor.ObtenerHistorial();

        Assert.Equal(2, historial.Length);
        Assert.Equal(
            EstadoPedido.Confirmado, historial[0].Estado);
        Assert.Equal(
            EstadoPedido.Cancelado, historial[1].Estado);
    }

    [Fact]
    public void Pendientes_SoloIncluyeConfirmados()
    {
        var gestor = new GestorPedidos(
            CrearInventario(), "ALA");

        gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 2)
            }
        );

        gestor.RegistrarPedido(
            "Cartago",
            new DetallePedido[]
            {
                new DetallePedido("P2", 20)
            }
        );

        Pedido pendiente = Assert.Single(
            gestor.ObtenerPendientes());

        Assert.Equal(
            EstadoPedido.Confirmado, pendiente.Estado);
        Assert.Equal("Heredia", pendiente.Destino);
    }
}
