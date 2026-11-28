using System.Text.Json;
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Persistencia;

namespace ConviTEC.Core.Inventarios;


public class HistorialVentas : IPersistible
{
    private readonly object _candado = new object();
    private readonly string _codigoSede;
    private readonly ServicioPersistencia? _persistencia;

    private Lista<Venta> _ventas = new Lista<Venta>();
    private ArbolAVL<string, Venta> _porPedido = new ArbolAVL<string, Venta>();

    public string NombreArchivo => "ventas.json";

    public HistorialVentas(string codigoSede, ServicioPersistencia? persistencia = null)
    {
        _codigoSede = Producto.Requerido(codigoSede, nameof(codigoSede));
        _persistencia = persistencia;
    }

    public int Cantidad
    {
        get
        {
            lock (_candado)
            {
                return _ventas.Cantidad;
            }
        }
    }

    public bool Registrar(Venta venta)
    {
        ArgumentNullException.ThrowIfNull(venta);

        if (venta.CodigoSede != _codigoSede)
            throw new ArgumentException($"La venta es de la sede '{venta.CodigoSede}', no de '{_codigoSede}'.", nameof(venta));

        lock (_candado)
        {
            if (!_porPedido.Insertar(venta.IdPedido, venta))
                return false;

            _ventas.Agregar(venta);
            _persistencia?.Guardar(this);
            return true;
        }
    }

    public Venta? BuscarPorPedido(string idPedido)
    {
        if (string.IsNullOrWhiteSpace(idPedido))
            return null;

        lock (_candado)
        {
            return _porPedido.Buscar(idPedido.Trim(), out Venta? venta) ? venta : null;
        }
    }

    public Venta[] ObtenerHistorial()
    {
        lock (_candado)
        {
            return _ventas.ToArray();
        }
    }

    public decimal IngresosTotales()
    {
        lock (_candado)
        {
            decimal total = 0;
            for (int i = 0; i < _ventas.Cantidad; i++)
                total += _ventas[i].MontoTotal;
            return total;
        }
    }

    //Persistencia (IPersistible)

    private class DetalleDto
    {
        public string CodigoProducto { get; set; } = "";
        public string NombreProducto { get; set; } = "";
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
    }

    private class VentaDto
    {
        public string IdPedido { get; set; } = "";
        public DateTime Fecha { get; set; }
        public string CodigoSede { get; set; } = "";
        public int TiempoTrasladoMinutos { get; set; }
        public DetalleDto[] Detalles { get; set; } = Array.Empty<DetalleDto>();
    }

    private class HistorialDto
    {
        public string CodigoSede { get; set; } = "";
        public VentaDto[] Ventas { get; set; } = Array.Empty<VentaDto>();
    }

    private static readonly JsonSerializerOptions OpcionesJson = new JsonSerializerOptions { WriteIndented = true };

    public string Serializar()
    {
        Venta[] ventas = ObtenerHistorial();
        var dto = new HistorialDto { CodigoSede = _codigoSede, Ventas = new VentaDto[ventas.Length] };

        for (int i = 0; i < ventas.Length; i++)
        {
            DetalleVenta[] detalles = ventas[i].ObtenerDetalles();
            var fila = new VentaDto
            {
                IdPedido = ventas[i].IdPedido,
                Fecha = ventas[i].Fecha,
                CodigoSede = ventas[i].CodigoSede,
                TiempoTrasladoMinutos = ventas[i].TiempoTrasladoMinutos,
                Detalles = new DetalleDto[detalles.Length]
            };

            for (int j = 0; j < detalles.Length; j++)
            {
                fila.Detalles[j] = new DetalleDto
                {
                    CodigoProducto = detalles[j].CodigoProducto,
                    NombreProducto = detalles[j].NombreProducto,
                    Cantidad = detalles[j].Cantidad,
                    PrecioUnitario = detalles[j].PrecioUnitario
                };
            }

            dto.Ventas[i] = fila;
        }

        return JsonSerializer.Serialize(dto, OpcionesJson);
    }

    public void Reconstruir(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("El JSON no puede estar vacío.", nameof(json));

        HistorialDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<HistorialDto>(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El JSON del historial de ventas no es válido: " + ex.Message, ex);
        }

        if (dto == null)
            throw new InvalidDataException("El JSON del historial de ventas está vacío.");

        if (dto.CodigoSede != _codigoSede)
            throw new InvalidDataException($"El archivo pertenece a la sede '{dto.CodigoSede}', no a '{_codigoSede}'.");

        var ventas = new Lista<Venta>();
        var porPedido = new ArbolAVL<string, Venta>();

        foreach (VentaDto? fila in dto.Ventas ?? Array.Empty<VentaDto>())
        {
            if (fila == null)
                throw new InvalidDataException("Hay una venta vacía (null) en el JSON.");

            DetalleDto?[] filas = fila.Detalles ?? Array.Empty<DetalleDto>();
            DetalleVenta[] detalles = new DetalleVenta[filas.Length];

            try
            {
                for (int i = 0; i < filas.Length; i++)
                {
                    DetalleDto? d = filas[i] ?? throw new InvalidDataException("Hay un detalle vacío (null) en el JSON.");
                    detalles[i] = new DetalleVenta(d.CodigoProducto, d.NombreProducto, d.Cantidad, d.PrecioUnitario);
                }

                var venta = new Venta(fila.IdPedido, fila.Fecha, fila.CodigoSede, fila.TiempoTrasladoMinutos, detalles);

                if (venta.CodigoSede != _codigoSede)
                    throw new InvalidDataException($"La venta del pedido '{venta.IdPedido}' es de otra sede ('{venta.CodigoSede}').");
                if (!porPedido.Insertar(venta.IdPedido, venta))
                    throw new InvalidDataException($"El pedido '{venta.IdPedido}' aparece dos veces en el historial.");

                ventas.Agregar(venta);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"Venta inválida en el JSON (pedido '{fila.IdPedido}'): {ex.Message}", ex);
            }
        }

        lock (_candado)
        {
            _ventas = ventas;
            _porPedido = porPedido;
        }
    }
}
