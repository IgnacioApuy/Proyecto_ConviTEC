
using System.Text.Json;
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Inventarios;

namespace ConviTEC.Core.Mensajeria;

// Administra la sincronización del catálogo
// global entre las cuatro sedes.
public class SincronizadorInventario
{
    private readonly Inventario _inventario;

    private readonly CatalogoGlobal _catalogoGlobal;

    private readonly IMensajeria _mensajeria;

    private readonly string _codigoSede;

    private static readonly string[] _sedes =
    {
        "LIB", "ALA", "SJO", "LIM"
    };

    private static readonly JsonSerializerOptions _opciones =
        new JsonSerializerOptions
        {
            PropertyNamingPolicy =
                JsonNamingPolicy.CamelCase
        };

    public SincronizadorInventario(
        Inventario inventario,
        CatalogoGlobal catalogoGlobal,
        IMensajeria mensajeria,
        string codigoSede)
    {
        ArgumentNullException.ThrowIfNull(inventario);
        ArgumentNullException.ThrowIfNull(catalogoGlobal);
        ArgumentNullException.ThrowIfNull(mensajeria);

        if (string.IsNullOrWhiteSpace(codigoSede))
        {
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));
        }

        _inventario = inventario;
        _catalogoGlobal = catalogoGlobal;
        _mensajeria = mensajeria;
        _codigoSede = codigoSede.Trim().ToUpperInvariant();

        if (!EsSedeValida(_codigoSede))
        {
            throw new ArgumentException(
                "Código de sede desconocido.",
                nameof(codigoSede));
        }
    }

    private static bool EsSedeValida(string codigoSede)
    {
        for (int i = 0; i < _sedes.Length; i++)
        {
            if (_sedes[i] == codigoSede)
                return true;
        }

        return false;
    }

    // Genera una representación JSON del inventario.
    public string GenerarDatosInventario()
    {
        LineaInventario[] lineas =
            _inventario.ObtenerLineas();

        LineaSincronizacionDto[] datos =
            new LineaSincronizacionDto[lineas.Length];

        for (int i = 0; i < lineas.Length; i++)
        {
            datos[i] =
                LineaSincronizacionDto.DesdeLinea(
                    lineas[i]);
        }

        return JsonSerializer.Serialize(
            datos,
            _opciones);
    }

    // Actualiza el catálogo con el inventario local.
    public void ActualizarCatalogoLocal()
    {
        _catalogoGlobal.AplicarSincronizacion(
            _codigoSede,
            _inventario.ObtenerLineas());
    }

    // Envía el inventario completo a otra sede.
    public void EnviarInventario(string sedeDestino)
    {
        if (string.IsNullOrWhiteSpace(sedeDestino))
        {
            throw new ArgumentException(
                "La sede de destino es obligatoria.");
        }

        sedeDestino =
            sedeDestino.Trim().ToUpperInvariant();

        if (!EsSedeValida(sedeDestino))
        {
            throw new ArgumentException(
                "La sede de destino no existe.");
        }

        if (sedeDestino == _codigoSede)
        {
            ActualizarCatalogoLocal();
            return;
        }

        Mensaje mensaje = new Mensaje
        {
            Tipo = TipoMensaje.ActualizarInventario,
            SedeOrigen = _codigoSede,
            SedeDestino = sedeDestino,
            Datos = GenerarDatosInventario()
        };

        _mensajeria.Enviar(
            sedeDestino,
            mensaje);
    }

    // Publica el inventario en todas las sedes.

public void DifundirInventario()
{
    try
    {
        ActualizarCatalogoLocal();
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(
            $"Error actualizando catálogo local: " +
            $"{ex.Message}");
    }

    for (int i = 0; i < _sedes.Length; i++)
    {
        if (_sedes[i] == _codigoSede)
            continue;

        try
        {
            EnviarInventario(_sedes[i]);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"Error sincronizando con " +
                $"{_sedes[i]}: {ex.Message}");
        }
    }
}



public void SolicitarInventario(string sedeDestino)
{
    if (string.IsNullOrWhiteSpace(sedeDestino))
    {
        throw new ArgumentException(
            "La sede de destino es obligatoria.");
    }

    sedeDestino =
        sedeDestino.Trim().ToUpperInvariant();

    if (!EsSedeValida(sedeDestino))
    {
        throw new ArgumentException(
            "La sede de destino no existe.");
    }

    if (sedeDestino == _codigoSede)
        return;

    Mensaje mensaje = new Mensaje
    {
        Tipo = TipoMensaje.SolicitarSincronizacion,
        SedeOrigen = _codigoSede,
        SedeDestino = sedeDestino
    };

    _mensajeria.Enviar(
        sedeDestino,
        mensaje);
}


public void ProcesarSolicitud(Mensaje mensaje)
{
    ArgumentNullException.ThrowIfNull(mensaje);

    if (mensaje.Tipo !=
        TipoMensaje.SolicitarSincronizacion)
    {
        throw new InvalidDataException(
            "Tipo de mensaje incorrecto.");
    }

    if (mensaje.SedeDestino != _codigoSede)
    {
        throw new InvalidDataException(
            "El mensaje pertenece a otra sede.");
    }

    if (!EsSedeValida(mensaje.SedeOrigen) ||
        mensaje.SedeOrigen == _codigoSede)
    {
        throw new InvalidDataException(
            "La sede de origen es inválida.");
    }

    EnviarInventario(mensaje.SedeOrigen);
}


public void SincronizarAlInicio()
{
    DifundirInventario();

    SolicitarInventarios();
}

public void SolicitarInventarios()
{
    for (int i = 0; i < _sedes.Length; i++)
    {
        if (_sedes[i] == _codigoSede)
            continue;

        try
        {
            SolicitarInventario(_sedes[i]);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"Error solicitando inventario de " +
                $"{_sedes[i]}: {ex.Message}");
        }
    }
}

    // Procesa el inventario recibido de otra sede.
    public void ProcesarActualizacion(Mensaje mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (mensaje.Tipo !=
            TipoMensaje.ActualizarInventario)
        {
            throw new InvalidDataException(
                "Tipo de mensaje incorrecto.");
        }

        if (mensaje.SedeDestino != _codigoSede)
        {
            throw new InvalidDataException(
                "El mensaje pertenece a otra sede.");
        }

        if (!EsSedeValida(mensaje.SedeOrigen) ||
            mensaje.SedeOrigen == _codigoSede)
        {
            throw new InvalidDataException(
                "La sede de origen es inválida.");
        }

        if (string.IsNullOrWhiteSpace(mensaje.Datos))
        {
            throw new InvalidDataException(
                "El mensaje no contiene inventario.");
        }

        LineaSincronizacionDto[] datos =
            JsonSerializer.Deserialize
                <LineaSincronizacionDto[]>(
                    mensaje.Datos,
                    _opciones)
            ?? throw new InvalidDataException(
                "No se pudo reconstruir el inventario.");

        LineaInventario[] lineas =
            new LineaInventario[datos.Length];

        for (int i = 0; i < datos.Length; i++)
        {
            if (datos[i] == null)
            {
                throw new InvalidDataException(
                    "El inventario contiene datos nulos.");
            }

            lineas[i] = datos[i].ALinea();
        }

        _catalogoGlobal.AplicarSincronizacion(
            mensaje.SedeOrigen,
            lineas);
    }
}
