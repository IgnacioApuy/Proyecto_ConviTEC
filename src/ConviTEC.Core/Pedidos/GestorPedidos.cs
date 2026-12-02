
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConviTEC.Core.Persistencia;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Mensajeria;
using ConviTEC.Core.Modelo;
namespace ConviTEC.Core.Pedidos;

// Coordina el registro y la administración de pedidos.
public class GestorPedidos : IGestorPedidos, IPersistible
{
    private readonly IInventario _inventario;
    private readonly SincronizadorInventario? _sincronizador;
    private readonly ServicioPersistencia? _persistencia;
    private readonly Func<string, string, bool>?
    _validarRuta;

    private readonly string _ubicacionSede;
    private readonly GestorTransacciones _gestorTransacciones;
    private readonly string _codigoSede;
    private Lista<Pedido> _pedidos;
    private readonly SemaphoreSlim _candadoTransacciones =
    new SemaphoreSlim(1, 1);

private readonly CatalogoGlobal? _catalogoGlobal;

private readonly GestorSolicitudes? _gestorSolicitudes;

private static readonly string[] _sedes =
{
    "LIB",
    "ALA",
    "SJO",
    "LIM"
};

    private readonly object _candado = new object();

// Nombre del archivo de persistencia.
public string NombreArchivo => "pedidos.json";

// Configuración del formato JSON.
private static readonly JsonSerializerOptions _opcionesJson =
    new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters =
        {
            new JsonStringEnumConverter(
                namingPolicy: null,
                allowIntegerValues: false)
        }
    };

    


public GestorPedidos(
    IInventario inventario,
    string codigoSede,
    ServicioPersistencia? persistencia = null,
    CatalogoGlobal? catalogoGlobal = null,
    GestorSolicitudes? gestorSolicitudes = null,
    GestorTransacciones? gestorTransacciones = null,
    SincronizadorInventario? sincronizador = null,
    Func<string, string, bool>? validarRuta = null)
{
    ArgumentNullException.ThrowIfNull(inventario);

    if (string.IsNullOrWhiteSpace(codigoSede))
        throw new ArgumentException(
            "El código de sede es obligatorio.",
            nameof(codigoSede));

    _inventario = inventario;

    _codigoSede =
        codigoSede.Trim().ToUpperInvariant();

    _ubicacionSede = _codigoSede switch
    {
        "LIB" => "Liberia",
        "ALA" => "Alajuela",
        "SJO" => "San José",
        "LIM" => "Limón",

        _ => throw new ArgumentException(
            "Código de sede desconocido.",
            nameof(codigoSede))
    };

    _persistencia = persistencia;

    _catalogoGlobal = catalogoGlobal;
    _sincronizador = sincronizador;

    _gestorSolicitudes = gestorSolicitudes;

    _gestorTransacciones =
        gestorTransacciones ?? new GestorTransacciones();

    _validarRuta = validarRuta;

    _pedidos = new Lista<Pedido>();
}





private void NotificarCambioInventarioLocal()
{
    if (_sincronizador == null)
        return;

    try
    {
        _sincronizador.DifundirInventario();
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(
            $"Error sincronizando inventario local: " +
            $"{ex.Message}");
    }
}



private bool ValidarDestino(string destino)
{
    if (string.IsNullOrWhiteSpace(destino))
        return false;

    // Compatibilidad temporal con las pruebas locales.
    if (_validarRuta == null)
    {
        if (_gestorSolicitudes != null)
        {
            throw new InvalidOperationException(
                "El módulo de rutas no está configurado.");
        }

        return true;
    }

    return _validarRuta(
        _ubicacionSede,
        destino.Trim());
}

private void ReconciliarPedido(
    TransaccionPedido transaccion)
{
    if (!transaccion.EsTerminal)
        throw new InvalidOperationException(
            "La transacción todavía no ha finalizado.");

    lock (_candado)
    {
        Pedido? existente =
            BuscarPedido(transaccion.IdPedido);

        if (existente != null)
        {
            bool compatible =
                transaccion.Estado ==
                    EstadoTransaccion.Confirmada
                ? existente.Estado ==
                    EstadoPedido.Confirmado ||
                  existente.Estado ==
                    EstadoPedido.Entregado
                : existente.Estado ==
                    EstadoPedido.Cancelado;

            if (!compatible)
                throw new InvalidDataException(
                    "El estado del historial no coincide " +
                    "con el estado de la transacción.");

            // No duplicar ni reemplazar pedidos entregados.
            return;
        }

        Pedido pedido = transaccion.Pedido;

        if (pedido.Estado == EstadoPedido.Pendiente)
        {
            if (transaccion.Estado ==
                EstadoTransaccion.Confirmada)
            {
                string[] sedes =
                    transaccion.Plan
                        .ObtenerSedesParticipantes();

                for (int i = 0; i < sedes.Length; i++)
                {
                    pedido.AgregarSedeParticipante(
                        sedes[i]);
                }

                pedido.Confirmar();
            }
            else
            {
                pedido.Cancelar(
                    transaccion.MotivoCancelacion ??
                    "Pedido cancelado.");
            }
        }

        bool estadoValido =
            transaccion.Estado ==
                EstadoTransaccion.Confirmada
            ? pedido.Estado == EstadoPedido.Confirmado
            : pedido.Estado == EstadoPedido.Cancelado;

        if (!estadoValido)
            throw new InvalidDataException(
                "El estado del pedido es incompatible.");

        RegistrarEnHistorial(pedido);
    }
}


public async Task<int>
    RecuperarTransaccionesPendientesAsync()
{
    await _candadoTransacciones.WaitAsync();

    try
    {
        TransaccionPedido[] transacciones =
            _gestorTransacciones.ObtenerTodas();

        int recuperadas = 0;

        for (int i = 0;
             i < transacciones.Length;
             i++)
        {
            TransaccionPedido transaccion =
                transacciones[i];

            bool eraPendiente =
                !transaccion.EsTerminal;

            bool completada =
                await RecuperarTransaccionAsync(
                    transaccion);

            if (eraPendiente && completada)
                recuperadas++;
        }

        return recuperadas;
    }
    finally
    {
        _candadoTransacciones.Release();
    }
}



public async Task<ResultadoPedido> RegistrarPedidoAsync(
    string destino,
    DetallePedido[] detalles)
{
    await _candadoTransacciones.WaitAsync();

    try
    {
        // 1. Validar datos generales.
        if (string.IsNullOrWhiteSpace(destino))
        {
            return ResultadoPedido.Rechazado(
                "El destino es obligatorio.");
        }

        if (detalles == null || detalles.Length == 0)
        {
            return ResultadoPedido.Rechazado(
                "El pedido debe contener productos.");
        }

        for (int i = 0; i < detalles.Length; i++)
        {
            if (detalles[i] == null)
            {
                return ResultadoPedido.Rechazado(
                    "El pedido contiene detalles inválidos.");
            }
        }

        // 2. Agrupar productos repetidos.
        DetallePedido[] agrupados =
            AgruparDetalles(detalles);

        DetallePedido[] valorados =
            new DetallePedido[agrupados.Length];

        // 3. Consultar productos y precios reales.
        for (int i = 0; i < agrupados.Length; i++)
        {
            Producto? producto =
                BuscarProductoGlobal(
                    agrupados[i].Codigo);

            if (producto == null)
            {
                return ResultadoPedido.Rechazado(
                    $"El producto {agrupados[i].Codigo} " +
                    "no existe.");
            }

            valorados[i] = new DetallePedido(
                producto.Codigo,
                agrupados[i].Cantidad,
                producto.Precio);
        }

        // 4. Crear el pedido.
        Pedido pedido = new Pedido(
            GenerarId(),
            destino,
            valorados);

        // 5. Crear y registrar la transacción.
        PlanReservas plan =
            new PlanReservas(pedido.Id);

        TransaccionPedido transaccion =
            _gestorTransacciones.Registrar(
                pedido,
                plan);

        bool planCompleto = false;

        string? motivoCancelacion = null;

        // 6. Validar destino y realizar reservas.
        try
        {
            if (!ValidarDestino(pedido.Destino))
            {
                motivoCancelacion =
                    "El destino no es alcanzable.";
            }
            else
            {
                planCompleto =
                    await ConstruirPlanReservasAsync(
                        pedido,
                        plan);

                if (!planCompleto)
                {
                    motivoCancelacion =
                        "Inventario global insuficiente.";
                }
            }
        }
        catch (TimeoutException)
        {
            motivoCancelacion =
                "Tiempo de espera agotado " +
                "durante las reservas.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);

            motivoCancelacion =
                "Error durante la preparación " +
                "del pedido.";
        }

        // 7. Establecer y guardar la decisión.
        if (planCompleto)
        {
            IniciarConfirmacionTransaccion(
                transaccion);
        }
        else
        {
            IniciarCancelacionTransaccion(
                transaccion,
                motivoCancelacion ??
                "No fue posible completar el pedido.");
        }

        // 8. Ejecutar la decisión registrada.
        return await EjecutarDecisionAsync(
            transaccion);
    }
    finally
    {
        _candadoTransacciones.Release();
    }
}

private async Task<ResultadoPedido>
    EjecutarDecisionAsync(
        TransaccionPedido transaccion)
{
    bool completada =
        await RecuperarTransaccionAsync(
            transaccion);

    if (!completada)
    {
        return ResultadoPedido.EnRecuperacion(
            transaccion.IdPedido,
            "Existen operaciones pendientes " +
            "en una o más sedes.");
    }

    if (transaccion.Estado ==
        EstadoTransaccion.Confirmada)
    {
        Pedido pedido =
            BuscarPedido(transaccion.IdPedido)
            ?? throw new InvalidOperationException(
                "El pedido confirmado no está " +
                "registrado en el historial.");

        return ResultadoPedido.Exitoso(pedido);
    }

    return ResultadoPedido.Rechazado(
        transaccion.MotivoCancelacion ??
        "El pedido fue cancelado.");
}

private async Task<bool> RecuperarTransaccionAsync(
    TransaccionPedido transaccion)
{
    ArgumentNullException.ThrowIfNull(transaccion);

    if (transaccion.EsTerminal)
    {
        ReconciliarPedido(transaccion);
        return true;
    }

    // Una preparación interrumpida no tiene
    // una decisión definitiva de confirmación.
    if (transaccion.Estado ==
        EstadoTransaccion.Preparando)
    {
        IniciarCancelacionTransaccion(
            transaccion,
            "Procesamiento interrumpido.");
    }

    // Obtener únicamente las sedes pendientes.
    string[] sedes =
        transaccion.SedesPendientes;

    for (int i = 0; i < sedes.Length; i++)
    {
        ResultadoOperacionSede resultado;

        if (transaccion.Estado ==
            EstadoTransaccion.Confirmando)
        {
            resultado =
                await RecuperarConfirmacionAsync(
                    sedes[i],
                    transaccion.IdPedido);
        }
        else if (transaccion.Estado ==
                 EstadoTransaccion.Cancelando)
        {
            resultado =
                await LiberarEnSedeAsync(
                    sedes[i],
                    transaccion.IdPedido);
        }
        else
        {
            throw new InvalidOperationException(
                "Estado de transacción inválido.");
        }

        if (resultado.Exitoso &&
            !resultado.ResultadoDesconocido)
        {
            transaccion.RegistrarSedeCompletada(
                sedes[i]);

            _gestorTransacciones.GuardarCambios();
        }
        else
        {
            Console.Error.WriteLine(
                $"Transacción {transaccion.IdPedido}: " +
                $"operación pendiente en {sedes[i]}. " +
                $"{resultado.Motivo}");
        }
    }

    // Si todavía existen operaciones pendientes,
    // conservar la transacción para otro intento.
    if (transaccion.SedesPendientes.Length > 0)
        return false;

    FinalizarTransaccion(transaccion);

    ReconciliarPedido(transaccion);

    return true;
}



private async Task<ResultadoOperacionSede>
    RecuperarConfirmacionAsync(
        string codigoSede,
        string idPedido)
{
    // Recuperación de la confirmación local.
    if (codigoSede == _codigoSede)
    {
        return await ConfirmarEnSedeAsync(
            codigoSede,
            idPedido);
    }

    if (_gestorSolicitudes == null)
    {
        return new ResultadoOperacionSede(
            codigoSede,
            false,
            resultadoDesconocido: true,
            motivo: "Mensajería no disponible.");
    }

    try
    {
        Mensaje respuesta =
            await _gestorSolicitudes.ConsultarEstadoAsync(
                codigoSede,
                idPedido);

        if (respuesta.Exitoso != true)
        {
            return new ResultadoOperacionSede(
                codigoSede,
                false,
                resultadoDesconocido: true,
                motivo: respuesta.Motivo);
        }

        switch (respuesta.Datos)
        {
            case "Confirmada":

                return new ResultadoOperacionSede(
                    codigoSede,
                    true);

            case "Reservada":

                return await ConfirmarEnSedeAsync(
                    codigoSede,
                    idPedido);

            case "Liberada":

                return new ResultadoOperacionSede(
                    codigoSede,
                    false,
                    motivo: "La reserva fue liberada " +
                            "antes de confirmarse.");

            case "NoRegistrada":

                return new ResultadoOperacionSede(
                    codigoSede,
                    false,
                    resultadoDesconocido: true,
                    motivo: "No existe información " +
                            "sobre la reserva.");

            default:

                return new ResultadoOperacionSede(
                    codigoSede,
                    false,
                    resultadoDesconocido: true,
                    motivo: "Estado remoto desconocido.");
        }
    }
    catch (Exception ex)
    {
        return new ResultadoOperacionSede(
            codigoSede,
            false,
            resultadoDesconocido: true,
            motivo: ex.Message);
    }
}

// Devuelve primero la sede local y después las demás.
private string[] ObtenerOrdenSedes()
{
    string[] orden = new string[_sedes.Length];

    orden[0] = _codigoSede;

    int posicion = 1;

    for (int i = 0; i < _sedes.Length; i++)
    {
        if (_sedes[i] != _codigoSede)
        {
            if (posicion >= orden.Length)
                throw new InvalidOperationException(
                    "La sede local no es válida.");

            orden[posicion] = _sedes[i];

            posicion++;
        }
    }

    return orden;
}


public TransaccionPedido[] ObtenerTransaccionesPendientes()
{
    return _gestorTransacciones.ObtenerPendientes();
}



private void IniciarConfirmacionTransaccion(
    TransaccionPedido transaccion)
{
    transaccion.IniciarConfirmacion();

    _gestorTransacciones.GuardarCambios();
}

private void IniciarCancelacionTransaccion(
    TransaccionPedido transaccion,
    string motivo)
{
    transaccion.IniciarCancelacion(motivo);

    _gestorTransacciones.GuardarCambios();
}

private void FinalizarTransaccion(
    TransaccionPedido transaccion)
{
    transaccion.Finalizar();

    _gestorTransacciones.GuardarCambios();
}



private void AplicarResultadoTransaccion(
    TransaccionPedido transaccion,
    ResultadoPlanReservas resultado)
{
    ArgumentNullException.ThrowIfNull(transaccion);
    ArgumentNullException.ThrowIfNull(resultado);

    ResultadoOperacionSede[] operaciones =
        resultado.Resultados;

    for (int i = 0; i < operaciones.Length; i++)
    {
        ResultadoOperacionSede operacion =
            operaciones[i];

        if (operacion.Exitoso &&
            !operacion.ResultadoDesconocido)
        {
            transaccion.RegistrarSedeCompletada(
                operacion.CodigoSede);

            _gestorTransacciones.GuardarCambios();
        }
    }
}


// Busca un producto localmente y después
// en el catálogo global.
private Producto? BuscarProductoGlobal(string codigo)
{
    Producto? producto =
        _inventario.BuscarProducto(codigo);

    if (producto != null)
        return producto;

    return _catalogoGlobal?.BuscarProducto(codigo);
}

// Guarda el estado actual del módulo.
private void GuardarCambios()
{
    _persistencia?.Guardar(this);
}



private async Task<int> ConsultarDisponibilidadAsync(
    string codigoSede,
    string codigoProducto)
{
    // Consultar directamente el inventario local.
    if (codigoSede == _codigoSede)
    {
        return _inventario.Disponibilidad(
            codigoProducto);
    }

    // Si no hay mensajería, trabajar únicamente
    // con el inventario local.
    if (_gestorSolicitudes == null)
        return 0;

    Mensaje respuesta =
        await _gestorSolicitudes.ConsultarInventarioAsync(
            codigoSede,
            codigoProducto);

    if (respuesta.Exitoso != true)
        return 0;

    if (respuesta.Cantidad < 0)
        throw new InvalidDataException(
            "La disponibilidad recibida es inválida.");

    return respuesta.Cantidad;
}


private async Task<bool> ReservarEnSedeAsync(
    PlanReservas plan,
    string codigoSede,
    string codigoProducto,
    int cantidad)
{
    if (cantidad <= 0)
        throw new ArgumentOutOfRangeException(
            nameof(cantidad));

    if (codigoSede != _codigoSede &&
        _gestorSolicitudes == null)
    {
        return false;
    }

    // Registrar antes de ejecutar la operación.
    plan.RegistrarSedeContactada(codigoSede);
    _gestorTransacciones.GuardarCambios();
    bool reservado;

    if (codigoSede == _codigoSede)
    {
        reservado = _inventario.Reservar(
            plan.IdPedido,
            codigoProducto,
            cantidad);
    }
    else
    {
        Mensaje respuesta =
            await _gestorSolicitudes!.ReservarAsync(
                codigoSede,
                plan.IdPedido,
                codigoProducto,
                cantidad);

        reservado = respuesta.Exitoso == true;

        if (reservado &&
            respuesta.Cantidad != cantidad)
        {
            throw new InvalidDataException(
                "La cantidad reservada no coincide " +
                "con la cantidad solicitada.");
        }
    }


if (reservado)
{
    plan.AgregarAsignacion(
        codigoSede,
        codigoProducto,
        cantidad);

    _gestorTransacciones.GuardarCambios();

    if (codigoSede == _codigoSede)
    {
        NotificarCambioInventarioLocal();
    }
}


    return reservado;
}


private async Task<bool> ReservarProductoAsync(
    PlanReservas plan,
    DetallePedido detalle)
{
    int cantidadPendiente = detalle.Cantidad;

    string[] ordenSedes = ObtenerOrdenSedes();

    for (int i = 0; i < ordenSedes.Length; i++)
    {
        if (cantidadPendiente == 0)
            break;

        string codigoSede = ordenSedes[i];

        int disponible =
            await ConsultarDisponibilidadAsync(
                codigoSede,
                detalle.Codigo);

        if (disponible <= 0)
            continue;

        // Reservar únicamente lo necesario.
        int cantidadReservar = Math.Min(
            disponible,
            cantidadPendiente);

        bool reservado =
            await ReservarEnSedeAsync(
                plan,
                codigoSede,
                detalle.Codigo,
                cantidadReservar);

        if (!reservado)
            continue;

        cantidadPendiente -= cantidadReservar;
    }

    return cantidadPendiente == 0;
}


private async Task<bool> ConstruirPlanReservasAsync(
    Pedido pedido,
    PlanReservas plan)
{
    ArgumentNullException.ThrowIfNull(pedido);
    ArgumentNullException.ThrowIfNull(plan);

    if (pedido.Id != plan.IdPedido)
        throw new ArgumentException(
            "El plan no pertenece al pedido.");

    DetallePedido[] detalles = pedido.Detalles;

    for (int i = 0; i < detalles.Length; i++)
    {
        bool reservado =
            await ReservarProductoAsync(
                plan,
                detalles[i]);

        if (!reservado)
            return false;
    }

    return plan.EstaCompleto(detalles);
}


private async Task<ResultadoOperacionSede>
    LiberarEnSedeAsync(
        string codigoSede,
        string idPedido)
{
    try
    {
        // Liberación local.
        if (codigoSede == _codigoSede)
        {
            _inventario.Liberar(idPedido);
            NotificarCambioInventarioLocal();

            return new ResultadoOperacionSede(
                codigoSede,
                true);
        }

        // Liberación remota.
        if (_gestorSolicitudes == null)
        {
            return new ResultadoOperacionSede(
                codigoSede,
                false,
                resultadoDesconocido: true,
                motivo: "Mensajería no disponible.");
        }

        Mensaje respuesta =
            await _gestorSolicitudes.LiberarAsync(
                codigoSede,
                idPedido);

        return new ResultadoOperacionSede(
            codigoSede,
            respuesta.Exitoso == true,
            motivo: respuesta.Motivo);
    }
    catch (Exception ex)
    {
        return new ResultadoOperacionSede(
            codigoSede,
            false,
            resultadoDesconocido: true,
            motivo: ex.Message);
    }
}


private async Task<ResultadoPlanReservas>
    LiberarPlanReservasAsync(PlanReservas plan)
{
    ArgumentNullException.ThrowIfNull(plan);

    ResultadoPlanReservas resultado =
        new ResultadoPlanReservas();

    string[] sedes = plan.SedesContactadas;

    for (int i = 0; i < sedes.Length; i++)
    {
        ResultadoOperacionSede operacion =
            await LiberarEnSedeAsync(
                sedes[i],
                plan.IdPedido);

        resultado.Agregar(operacion);
    }

    return resultado;
}


private async Task<ResultadoOperacionSede>
    ConfirmarEnSedeAsync(
        string codigoSede,
        string idPedido)
{
    try
    {
        // Confirmación local.
        if (codigoSede == _codigoSede)
        {
            bool confirmado =
                _inventario.Confirmar(idPedido);

            return new ResultadoOperacionSede(
                codigoSede,
                confirmado,
                motivo: confirmado
                    ? null
                    : "No se encontraron reservas activas.");
        }

        // Confirmación remota.
        if (_gestorSolicitudes == null)
        {
            return new ResultadoOperacionSede(
                codigoSede,
                false,
                resultadoDesconocido: true,
                motivo: "Mensajería no disponible.");
        }

        Mensaje respuesta =
            await _gestorSolicitudes.ConfirmarAsync(
                codigoSede,
                idPedido);

        return new ResultadoOperacionSede(
            codigoSede,
            respuesta.Exitoso == true,
            motivo: respuesta.Motivo);
    }
    catch (Exception ex)
    {
        return new ResultadoOperacionSede(
            codigoSede,
            false,
            resultadoDesconocido: true,
            motivo: ex.Message);
    }
}


private async Task<ResultadoPlanReservas>
    ConfirmarPlanReservasAsync(
        Pedido pedido,
        PlanReservas plan)
{
    ArgumentNullException.ThrowIfNull(pedido);
    ArgumentNullException.ThrowIfNull(plan);

    if (pedido.Id != plan.IdPedido)
        throw new ArgumentException(
            "El plan no pertenece al pedido.");

    if (pedido.Estado != EstadoPedido.Pendiente)
        throw new InvalidOperationException(
            "El pedido ya fue procesado.");

    if (!plan.EstaCompleto(pedido.Detalles))
        throw new InvalidOperationException(
            "No se puede confirmar un plan incompleto.");

    ResultadoPlanReservas resultado =
        new ResultadoPlanReservas();

    string[] sedes =
        plan.ObtenerSedesParticipantes();

    if (sedes.Length == 0)
        throw new InvalidOperationException(
            "El plan no contiene sedes participantes.");

    for (int i = 0; i < sedes.Length; i++)
    {
        ResultadoOperacionSede operacion =
            await ConfirmarEnSedeAsync(
                sedes[i],
                plan.IdPedido);

        resultado.Agregar(operacion);
    }

    return resultado;
}


// Reconstruye el historial desde los datos JSON.
public void Reconstruir(string json)
{
    if (string.IsNullOrWhiteSpace(json))
        throw new ArgumentException(
            "El contenido JSON está vacío.",
            nameof(json));

    PedidoDto[]? datos =
        JsonSerializer.Deserialize<PedidoDto[]>(
            json, _opcionesJson);

    if (datos == null)
        throw new InvalidDataException(
            "No se pudieron recuperar los pedidos.");

    // Construir una lista temporal.
    Lista<Pedido> reconstruidos = new Lista<Pedido>();

    for (int i = 0; i < datos.Length; i++)
    {
        if (datos[i] == null)
            throw new InvalidDataException(
                "Se encontró un pedido nulo.");

        Pedido pedido = datos[i].APedido();

        // Verificar que el identificador no esté repetido.
        for (int j = 0; j < reconstruidos.Cantidad; j++)
        {
            if (reconstruidos[j].Id == pedido.Id)
                throw new InvalidDataException(
                    $"Identificador duplicado: {pedido.Id}");
        }

        reconstruidos.Agregar(pedido);
    }

    // Reemplazar el historial únicamente si todo es válido.
    lock (_candado)
    {
        _pedidos = reconstruidos;
    }
}


// Convierte el historial completo de pedidos a JSON.
public string Serializar()
{
    lock (_candado)
    {
        PedidoDto[] datos =
            new PedidoDto[_pedidos.Cantidad];

        for (int i = 0; i < _pedidos.Cantidad; i++)
        {
            datos[i] = PedidoDto.DesdePedido(
                _pedidos[i]);
        }

        return JsonSerializer.Serialize(
            datos, _opcionesJson);
    }
}


// Registra un pedido y guarda el historial actualizado.
private void RegistrarEnHistorial(Pedido pedido)
{
    ArgumentNullException.ThrowIfNull(pedido);

    lock (_candado)
    {
        _pedidos.Agregar(pedido);
        GuardarCambios();
    }
}


    // Genera un identificador único para cada pedido.
    private string GenerarId()
    {
        return $"{_codigoSede}-{Guid.NewGuid():N}";
    }

    // Registra y procesa un nuevo pedido.


public ResultadoPedido RegistrarPedido(
    string destino,
    DetallePedido[] detalles)
{
    return RegistrarPedidoAsync(
        destino,
        detalles)
        .GetAwaiter()
        .GetResult();
}


// Agrupa los detalles que tienen el mismo código.
private DetallePedido[] AgruparDetalles(
    DetallePedido[] detalles)
{
    Lista<DetallePedido> agrupados =
        new Lista<DetallePedido>();

    for (int i = 0; i < detalles.Length; i++)
    {
        DetallePedido actual = detalles[i];
        int posicion = -1;

        // Buscar si el producto ya fue agregado.
        for (int j = 0; j < agrupados.Cantidad; j++)
        {
            if (agrupados[j].Codigo == actual.Codigo)
            {
                posicion = j;
                break;
            }
        }

        if (posicion == -1)
        {
            // El producto todavía no existe en la lista.
            agrupados.Agregar(actual);
        }
        else
        {
            // Sumar las cantidades del mismo producto.
            int cantidadTotal = checked(
                agrupados[posicion].Cantidad +
                actual.Cantidad
            );

            agrupados[posicion] = new DetallePedido(
                actual.Codigo,
                cantidadTotal
            );
        }
    }

    return agrupados.ToArray();
}

// Cancela un pedido y libera sus reservas locales.
// Cancela un pedido y libera sus reservas locales.
private ResultadoPedido CancelarPedido(
    Pedido pedido, string motivo)
{
    // Liberar las reservas.
    _inventario.Liberar(pedido.Id);

    // Actualizar el estado.
    pedido.Cancelar(motivo);

    // Registrar y guardar el pedido cancelado.
    RegistrarEnHistorial(pedido);

    return ResultadoPedido.Rechazado(motivo);
}




    // Obtiene los pedidos confirmados pendientes de entrega.
    public Pedido[] ObtenerPendientes()
    {
        lock (_candado)
        {
            Lista<Pedido> pendientes = new Lista<Pedido>();

            for (int i = 0; i < _pedidos.Cantidad; i++)
            {
                if (_pedidos[i].Estado ==
                    EstadoPedido.Confirmado)
                {
                    pendientes.Agregar(_pedidos[i]);
                }
            }

            return pendientes.ToArray();
        }
    }

    // Obtiene todos los pedidos registrados.
    public Pedido[] ObtenerHistorial()
    {
        lock (_candado)
        {
            return _pedidos.ToArray();
        }
    }

    // Busca un pedido mediante su identificador.
    public Pedido? BuscarPedido(string idPedido)
    {
        lock (_candado)
        {
            for (int i = 0; i < _pedidos.Cantidad; i++)
            {
                if (_pedidos[i].Id == idPedido)
                {
                    return _pedidos[i];
                }
            }

            return null;
        }
    }
}
