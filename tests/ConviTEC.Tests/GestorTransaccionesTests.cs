
using ConviTEC.Core.Pedidos;
using Xunit;

namespace ConviTEC.Tests;

public class GestorTransaccionesTests
{
    private static TransaccionPedido CrearTransaccion(
        GestorTransacciones gestor)
    {
        Pedido pedido = new Pedido(
            "ALA-PED-001",
            "Cartago",
            new DetallePedido[]
            {
                new DetallePedido("P1", 10, 1000m)
            });

        PlanReservas plan =
            new PlanReservas(pedido.Id);

        plan.AgregarAsignacion("ALA", "P1", 6);
        plan.AgregarAsignacion("SJO", "P1", 4);

        return gestor.Registrar(pedido, plan);
    }
    

[Fact]
public void Recuperacion_ConservaSedesPendientes()
{
    GestorTransacciones gestor =
        new GestorTransacciones();

    TransaccionPedido transaccion =
        CrearTransaccion(gestor);

    transaccion.IniciarConfirmacion();

    transaccion.RegistrarSedeCompletada("ALA");

    Assert.Single(transaccion.SedesPendientes);

    Assert.Contains(
        "SJO",
        transaccion.SedesPendientes);
}

[Fact]
public void Recuperacion_PermiteFinalizarConfirmacion()
{
    GestorTransacciones gestor =
        new GestorTransacciones();

    TransaccionPedido transaccion =
        CrearTransaccion(gestor);

    transaccion.IniciarConfirmacion();

    transaccion.RegistrarSedeCompletada("ALA");
    transaccion.RegistrarSedeCompletada("SJO");

    transaccion.Finalizar();

    Assert.Equal(
        EstadoTransaccion.Confirmada,
        transaccion.Estado);

    Assert.True(transaccion.EsTerminal);
}

[Fact]
public void Recuperacion_PermiteFinalizarCancelacion()
{
    GestorTransacciones gestor =
        new GestorTransacciones();

    TransaccionPedido transaccion =
        CrearTransaccion(gestor);

    transaccion.IniciarCancelacion(
        "Inventario insuficiente.");

    transaccion.RegistrarSedeCompletada("ALA");
    transaccion.RegistrarSedeCompletada("SJO");

    transaccion.Finalizar();

    Assert.Equal(
        EstadoTransaccion.Cancelada,
        transaccion.Estado);

    Assert.True(transaccion.EsTerminal);
}

[Fact]
public void Recuperacion_OperacionRepetidaNoDuplicaCambios()
{
    GestorTransacciones gestor =
        new GestorTransacciones();

    TransaccionPedido transaccion =
        CrearTransaccion(gestor);

    transaccion.IniciarConfirmacion();

    transaccion.RegistrarSedeCompletada("ALA");
    transaccion.RegistrarSedeCompletada("ALA");

    Assert.Equal(
        "SJO",
        Assert.Single(transaccion.SedesPendientes));
}

    [Fact]
    public void Persistencia_RecuperaTransaccionPreparando()
    {
        GestorTransacciones original =
            new GestorTransacciones();

        CrearTransaccion(original);

        GestorTransacciones recuperado =
            new GestorTransacciones();

        recuperado.Reconstruir(original.Serializar());

        TransaccionPedido transaccion =
            Assert.Single(recuperado.ObtenerTodas());

        Assert.Equal(
            EstadoTransaccion.Preparando,
            transaccion.Estado);

        Assert.Equal(
            2, transaccion.Plan.Asignaciones.Length);
    }

    [Fact]
    public void Persistencia_RecuperaConfirmacionPendiente()
    {
        GestorTransacciones original =
            new GestorTransacciones();

        TransaccionPedido transaccion =
            CrearTransaccion(original);

        transaccion.IniciarConfirmacion();

        transaccion.RegistrarSedeCompletada("ALA");

        GestorTransacciones recuperado =
            new GestorTransacciones();

        recuperado.Reconstruir(original.Serializar());

        TransaccionPedido resultado =
            Assert.Single(recuperado.ObtenerPendientes());

        Assert.Equal(
            EstadoTransaccion.Confirmando,
            resultado.Estado);

        Assert.Equal(
            "SJO",
            Assert.Single(resultado.SedesPendientes));
    }

    [Fact]
    public void Persistencia_RecuperaCancelacionPendiente()
    {
        GestorTransacciones original =
            new GestorTransacciones();

        TransaccionPedido transaccion =
            CrearTransaccion(original);

        transaccion.Plan.RegistrarSedeContactada("LIB");

        transaccion.IniciarCancelacion(
            "Inventario insuficiente.");

        transaccion.RegistrarSedeCompletada("ALA");

        GestorTransacciones recuperado =
            new GestorTransacciones();

        recuperado.Reconstruir(original.Serializar());

        TransaccionPedido resultado =
            Assert.Single(recuperado.ObtenerPendientes());

        Assert.Equal(
            EstadoTransaccion.Cancelando,
            resultado.Estado);

        Assert.Equal(
            "Inventario insuficiente.",
            resultado.MotivoCancelacion);

        Assert.Contains("SJO", resultado.SedesPendientes);
        Assert.Contains("LIB", resultado.SedesPendientes);

        Assert.DoesNotContain(
            "ALA", resultado.SedesPendientes);
    }

    [Fact]
    public void Persistencia_RecuperaTransaccionConfirmada()
    {
        GestorTransacciones original =
            new GestorTransacciones();

        TransaccionPedido transaccion =
            CrearTransaccion(original);

        transaccion.IniciarConfirmacion();

        transaccion.RegistrarSedeCompletada("ALA");
        transaccion.RegistrarSedeCompletada("SJO");

        transaccion.Finalizar();

        GestorTransacciones recuperado =
            new GestorTransacciones();

        recuperado.Reconstruir(original.Serializar());

        TransaccionPedido resultado =
            Assert.Single(recuperado.ObtenerTodas());

        Assert.Equal(
            EstadoTransaccion.Confirmada,
            resultado.Estado);

        Assert.Empty(recuperado.ObtenerPendientes());
    }

    [Fact]
    public void ConfirmacionIniciada_NoPermiteCancelar()
    {
        GestorTransacciones gestor =
            new GestorTransacciones();

        TransaccionPedido transaccion =
            CrearTransaccion(gestor);

        transaccion.IniciarConfirmacion();

        Assert.Throws<InvalidOperationException>(
            () => transaccion.IniciarCancelacion(
                "Error de comunicación."));
    }

    [Fact]
    public void TransaccionConSedesPendientes_NoFinaliza()
    {
        GestorTransacciones gestor =
            new GestorTransacciones();

        TransaccionPedido transaccion =
            CrearTransaccion(gestor);

        transaccion.IniciarConfirmacion();

        Assert.Throws<InvalidOperationException>(
            () => transaccion.Finalizar());
    }

    [Fact]
    public void Persistencia_RecuperaTransaccionesVacias()
    {
        GestorTransacciones gestor =
            new GestorTransacciones();

        gestor.Reconstruir("[]");

        Assert.Equal(0, gestor.Cantidad);
    }

    [Fact]
    public void Persistencia_JsonInvalido_LanzaExcepcion()
    {
        GestorTransacciones gestor =
            new GestorTransacciones();

        Assert.ThrowsAny<System.Text.Json.JsonException>(
            () => gestor.Reconstruir("{"));
    }
}
