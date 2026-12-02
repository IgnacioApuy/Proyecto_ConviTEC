
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using System.Text.Json;
using ConviTEC.Core.Persistencia;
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
public void PedidoConfirmado_SeGuardaAutomaticamente()
{
    // Crear una carpeta temporal independiente.
    string carpeta = Path.Combine(
        Path.GetTempPath(),
        Guid.NewGuid().ToString("N"));

    try
    {
        var inventario = CrearInventario();

        var archivos = new GestorArchivos(carpeta);

        var persistencia =
            new ServicioPersistencia(archivos);

        var gestor = new GestorPedidos(
            inventario, "ALA", persistencia);

        persistencia.Registrar(gestor);

        var resultado = gestor.RegistrarPedido(
            "Heredia",
            new DetallePedido[]
            {
                new DetallePedido("P1", 2)
            }
        );

        Assert.True(resultado.Aceptado);

        string ruta = Path.Combine(
            carpeta, "pedidos.json");

        // Comprobar que se creó el archivo.
        Assert.True(File.Exists(ruta));

        string json = File.ReadAllText(ruta);

        // Comprobar que contiene el pedido.
        Assert.Contains(resultado.IdPedido!, json);
        Assert.Contains("Confirmado", json);
    }
    finally
    {
        // Eliminar los archivos generados por la prueba.
        if (Directory.Exists(carpeta))
            Directory.Delete(carpeta, recursive: true);
    }
}


[Fact]
public void Persistencia_RecuperaPedidoConfirmado()
{
    var gestor = new GestorPedidos(
        CrearInventario(), "ALA");

    gestor.RegistrarPedido(
        "Heredia",
        new DetallePedido[]
        {
            new DetallePedido("P1", 3),
            new DetallePedido("P2", 2)
        }
    );

    Pedido original = Assert.Single(
        gestor.ObtenerHistorial());

    string json = gestor.Serializar();

    var recuperado = new GestorPedidos(
        CrearInventario(), "ALA");

    recuperado.Reconstruir(json);

    Pedido pedido = Assert.Single(
        recuperado.ObtenerHistorial());

    Assert.Equal(original.Id, pedido.Id);
    Assert.Equal(original.FechaCreacion, pedido.FechaCreacion);
    Assert.Equal(original.Destino, pedido.Destino);
    Assert.Equal(original.MontoTotal, pedido.MontoTotal);
    Assert.Equal(original.SedesParticipantes,
                 pedido.SedesParticipantes);

    Assert.Equal(EstadoPedido.Confirmado, pedido.Estado);
    Assert.Equal(2, pedido.Detalles.Length);
    Assert.Equal(3, pedido.Detalles[0].Cantidad);
    Assert.Equal(1000m, pedido.Detalles[0].PrecioUnitario);
    Assert.Single(recuperado.ObtenerPendientes());
}


[Fact]
public void Persistencia_RecuperaPedidoCancelado()
{
    var gestor = new GestorPedidos(
        CrearInventario(), "ALA");

    gestor.RegistrarPedido(
        "Heredia",
        new DetallePedido[]
        {
            new DetallePedido("P1", 50)
        }
    );

    Pedido original = Assert.Single(
        gestor.ObtenerHistorial());

    string json = gestor.Serializar();

    var recuperado = new GestorPedidos(
        CrearInventario(), "ALA");

    recuperado.Reconstruir(json);

    Pedido pedido = Assert.Single(
        recuperado.ObtenerHistorial());

    Assert.Equal(original.Id, pedido.Id);
    Assert.Equal(EstadoPedido.Cancelado, pedido.Estado);
    Assert.NotNull(pedido.MotivoCancelacion);

    Assert.Equal(original.MotivoCancelacion,
                 pedido.MotivoCancelacion);

    Assert.Empty(recuperado.ObtenerPendientes());
}


[Fact]
public void Persistencia_RecuperaPedidoEntregado()
{
    var gestor = new GestorPedidos(
        CrearInventario(), "ALA");

    gestor.RegistrarPedido(
        "Heredia",
        new DetallePedido[]
        {
            new DetallePedido("P1", 3)
        }
    );

    Pedido original = Assert.Single(
        gestor.ObtenerHistorial());

    // Simular una entrega de 20 minutos.
    original.MarcarEntregado(20);

    string json = gestor.Serializar();

    var recuperado = new GestorPedidos(
        CrearInventario(), "ALA");

    recuperado.Reconstruir(json);

    Pedido pedido = Assert.Single(
        recuperado.ObtenerHistorial());

    Assert.Equal(original.Id, pedido.Id);
    Assert.Equal(EstadoPedido.Entregado, pedido.Estado);
    Assert.Equal(20, pedido.TiempoTrasladoMin);
    Assert.Equal(3000m, pedido.MontoTotal);

    Assert.Empty(recuperado.ObtenerPendientes());
}


[Fact]
public void Persistencia_JsonInvalido_LanzaExcepcion()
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

    string jsonOriginal = gestor.Serializar();

    string jsonInvalido = "{ contenido incorrecto";

    Assert.Throws<JsonException>(() =>
        gestor.Reconstruir(jsonInvalido));

    // El historial original debe permanecer intacto.
    Assert.Equal(jsonOriginal, gestor.Serializar());
}


[Fact]
public void Persistencia_IdsDuplicados_LanzaExcepcion()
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

    string jsonOriginal = gestor.Serializar();

    using var documento =
        JsonDocument.Parse(jsonOriginal);

    string pedido =
        documento.RootElement[0].GetRawText();

    // Construir un JSON con el mismo pedido dos veces.
    string duplicado = $"[{pedido},{pedido}]";

    Assert.Throws<InvalidDataException>(() =>
        gestor.Reconstruir(duplicado));

    Assert.Equal(jsonOriginal, gestor.Serializar());
}


[Fact]
public void Persistencia_HistorialVacio_SeReconstruye()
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

    gestor.Reconstruir("[]");

    Assert.Empty(gestor.ObtenerHistorial());
    Assert.Empty(gestor.ObtenerPendientes());
    Assert.Equal("[]", gestor.Serializar());
}


[Fact]
public void Persistencia_Reinicio_RecuperaHistorial()
{
    string carpeta = Path.Combine(
        Path.GetTempPath(),
        Guid.NewGuid().ToString("N"));

    try
    {
        // Primera ejecución de la sede.
        var archivos1 = new GestorArchivos(carpeta);

        var persistencia1 =
            new ServicioPersistencia(archivos1);

        var gestor1 = new GestorPedidos(
            CrearInventario(), "ALA", persistencia1);

        persistencia1.Registrar(gestor1);

        // Registrar un pedido confirmado.
        gestor1.RegistrarPedido(
            "Heredia",  
            new DetallePedido[]
            {
                new DetallePedido("P1", 3)
            }
        );

        // Registrar un pedido cancelado.
        gestor1.RegistrarPedido(
            "Cartago",
            new DetallePedido[]
            {
                new DetallePedido("P2", 50)
            }
        );

        Pedido[] originales =
            gestor1.ObtenerHistorial();

        // Simular el reinicio con nuevas instancias.
        var archivos2 = new GestorArchivos(carpeta);

        var persistencia2 =
            new ServicioPersistencia(archivos2);

        var inventario2 = CrearInventario();

        var gestor2 = new GestorPedidos(
            inventario2, "ALA", persistencia2);

        persistencia2.Registrar(gestor2);

        // Recuperar los datos almacenados.
        var resultados = persistencia2.CargarTodo();

        Assert.Equal(
            EstadoCarga.Cargado,
            Assert.Single(resultados).Estado);

        Pedido[] recuperados =
            gestor2.ObtenerHistorial();

        Assert.Equal(2, recuperados.Length);

        Assert.Equal(originales[0].Id, recuperados[0].Id);
        Assert.Equal(originales[1].Id, recuperados[1].Id);

        Assert.Equal(
            EstadoPedido.Confirmado,
            recuperados[0].Estado);

        Assert.Equal(
            EstadoPedido.Cancelado,
            recuperados[1].Estado);

        Assert.Equal(3000m, recuperados[0].MontoTotal);

        Assert.Single(gestor2.ObtenerPendientes());

        // Reconstruir pedidos no debe descontar inventario.
        Assert.Equal(10, inventario2.Existencias("P1"));
        Assert.Equal(5, inventario2.Existencias("P2"));
    }
    finally
    {
        if (Directory.Exists(carpeta))
            Directory.Delete(carpeta, recursive: true);
    }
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
