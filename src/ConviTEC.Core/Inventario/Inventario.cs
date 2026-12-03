using System.Text.Json;
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Persistencia;

namespace ConviTEC.Core.Inventarios;


public class Inventario : IInventario, IPersistible
{
    private readonly object _candado = new object();

    private CatalogoLocal _catalogo = new CatalogoLocal();
    private ArbolAVL<string, int> _existencias = new ArbolAVL<string, int>();
    private Lista<Reserva> _reservas = new Lista<Reserva>();

    private readonly ServicioPersistencia? _persistencia;

    public Sede Sede { get; }

    public string NombreArchivo => "inventario.json";
    public Inventario(Sede sede, ServicioPersistencia? persistencia = null)
    {
        ArgumentNullException.ThrowIfNull(sede);
        Sede = sede;
        _persistencia = persistencia;
    }

    public bool AgregarProducto(Producto producto, int existenciasIniciales = 0)
    {
        ArgumentNullException.ThrowIfNull(producto);
        if (existenciasIniciales < 0)
            throw new ArgumentOutOfRangeException(nameof(existenciasIniciales), "Las existencias no pueden ser negativas.");

        lock (_candado)
        {
            if (!_catalogo.Agregar(producto))
                return false;

            _existencias.Insertar(producto.Codigo, existenciasIniciales);
            Guardar();
            return true;
        }
    }

    public bool ActualizarProducto(Producto producto)
    {
        ArgumentNullException.ThrowIfNull(producto);

        lock (_candado)
        {
            if (!_catalogo.Actualizar(producto))
                return false;

            Guardar();
            return true;
        }
    }

    public bool IncorporarUnidades(string codigo, int cantidad)
    {
        string clave = Producto.Requerido(codigo, nameof(codigo));
        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor que cero.");

        lock (_candado)
        {
            if (!_existencias.Buscar(clave, out int actuales))
                return false;

            if (cantidad > int.MaxValue - actuales)
                throw new ArgumentOutOfRangeException(
                    nameof(cantidad),
                    "La cantidad excede el máximo de existencias permitido.");

            _existencias.Actualizar(clave, actuales + cantidad);
            Guardar();
            return true;
        }
    }

    public bool Descontar(string codigo, int cantidad)
    {
        string clave = Producto.Requerido(codigo, nameof(codigo));
        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor que cero.");

        lock (_candado)
        {
            if (!_existencias.Buscar(clave, out int actuales))
                return false;

            if (actuales - ReservadoSinCandado(clave) < cantidad)
                return false;

            _existencias.Actualizar(clave, actuales - cantidad);
            Guardar();
            return true;
        }
    }


    public Producto? BuscarProducto(string codigo)
    {
        lock (_candado)
        {
            return _catalogo.BuscarPorCodigo(codigo);
        }
    }

    public int Existencias(string codigo)
    {
        lock (_candado)
        {
            return ExistenciasSinCandado(codigo);
        }
    }

    public int Reservado(string codigo)
    {
        lock (_candado)
        {
            return ReservadoSinCandado(codigo);
        }
    }

    public int Disponibilidad(string codigo)
    {
        lock (_candado)
        {
            return ExistenciasSinCandado(codigo) - ReservadoSinCandado(codigo);
        }
    }

    public int CantidadProductos
    {
        get
        {
            lock (_candado)
            {
                return _catalogo.Cantidad;
            }
        }
    }

    public Producto[] ObtenerCatalogo()
    {
        lock (_candado)
        {
            return _catalogo.ObtenerProductos();
        }
    }

    public LineaInventario[] ObtenerLineas()
    {
        lock (_candado)
        {
            return ObtenerLineasSinCandado();
        }
    }

    public bool TieneReservas(string idPedido)
    {
        if (string.IsNullOrWhiteSpace(idPedido))
            return false;

        string id = idPedido.Trim();

        lock (_candado)
        {
            for (int i = 0; i < _reservas.Cantidad; i++)
            {
                if (_reservas[i].IdPedido == id)
                    return true;
            }

            return false;
        }
    }

    //Reservas

    public bool Reservar(string idPedido, string codigo, int cantidad)
    {
        string id = Producto.Requerido(idPedido, nameof(idPedido));
        string clave = Producto.Requerido(codigo, nameof(codigo));
        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor que cero.");

        lock (_candado) 
        {
            if (!_existencias.Buscar(clave, out int existencias))
                return false; 

            if (BuscarIndiceReserva(id, clave) >= 0)
                return false; 

            if (existencias - ReservadoSinCandado(clave) < cantidad)
                return false; 

            _reservas.Agregar(new Reserva(id, clave, cantidad));
            Guardar();
            return true;
        }
    }

    public void Liberar(string idPedido)
    {
        if (string.IsNullOrWhiteSpace(idPedido))
            return;

        string id = idPedido.Trim();

        lock (_candado)
        {
            bool huboCambios = false;

            for (int i = _reservas.Cantidad - 1; i >= 0; i--)
            {
                if (_reservas[i].IdPedido == id)
                {
                    _reservas.EliminarEn(i);
                    huboCambios = true;
                }
            }

            if (huboCambios)
                Guardar();
        }
    }

    public bool Confirmar(string idPedido)
    {
        if (string.IsNullOrWhiteSpace(idPedido))
            return false;

        string id = idPedido.Trim();
        bool huboReservas = false;

        lock (_candado)
        {
            for (int i = _reservas.Cantidad - 1; i >= 0; i--)
            {
                Reserva reserva = _reservas[i];
                if (reserva.IdPedido != id)
                    continue;

                _existencias.Buscar(reserva.Codigo, out int actuales);
                _existencias.Actualizar(reserva.Codigo, actuales - reserva.Cantidad);
                _reservas.EliminarEn(i);
                huboReservas = true;
            }

            if (huboReservas)
                Guardar();
        }

        return huboReservas;
    }

    // Persistencia (IPersistible)

    private class ExistenciaDto
    {
        public ProductoDto Producto { get; set; } = new ProductoDto();
        public int Existencias { get; set; }
    }

    private class ReservaDto
    {
        public string IdPedido { get; set; } = "";
        public string Codigo { get; set; } = "";
        public int Cantidad { get; set; }
    }

    private class InventarioDto
    {
        public string CodigoSede { get; set; } = "";
        public ExistenciaDto[] Productos { get; set; } = Array.Empty<ExistenciaDto>();
        public ReservaDto[] Reservas { get; set; } = Array.Empty<ReservaDto>();
    }

    private static readonly JsonSerializerOptions OpcionesJson = new JsonSerializerOptions { WriteIndented = true };

    public string Serializar()
    {
        lock (_candado)
        {
            LineaInventario[] lineas = ObtenerLineasSinCandado();

            var dto = new InventarioDto
            {
                CodigoSede = Sede.Codigo,
                Productos = new ExistenciaDto[lineas.Length],
                Reservas = new ReservaDto[_reservas.Cantidad]
            };

            for (int i = 0; i < lineas.Length; i++)
            {
                dto.Productos[i] = new ExistenciaDto
                {
                    Producto = ProductoDto.De(lineas[i].Producto),
                    Existencias = lineas[i].Existencias
                };
            }

            for (int i = 0; i < _reservas.Cantidad; i++)
            {
                Reserva r = _reservas[i];
                dto.Reservas[i] = new ReservaDto { IdPedido = r.IdPedido, Codigo = r.Codigo, Cantidad = r.Cantidad };
            }

            return JsonSerializer.Serialize(dto, OpcionesJson);
        }
    }

    public void Reconstruir(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("El JSON no puede estar vacío.", nameof(json));

        InventarioDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<InventarioDto>(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El JSON del inventario no es válido: " + ex.Message, ex);
        }

        if (dto == null)
            throw new InvalidDataException("El JSON del inventario está vacío.");

        if (dto.CodigoSede != Sede.Codigo)
            throw new InvalidDataException($"El archivo pertenece a la sede '{dto.CodigoSede}', no a '{Sede.Codigo}'.");

        var catalogo = new CatalogoLocal();
        var existencias = new ArbolAVL<string, int>();
        var reservas = new Lista<Reserva>();

        foreach (ExistenciaDto? fila in dto.Productos ?? Array.Empty<ExistenciaDto>())
        {
            if (fila == null)
                throw new InvalidDataException("Hay un producto vacío (null) en el JSON.");
            if (fila.Existencias < 0)
                throw new InvalidDataException($"El producto '{fila.Producto.Codigo}' tiene existencias negativas.");

            Producto producto = fila.Producto.ConvertirAProducto();

            if (!catalogo.Agregar(producto))
                throw new InvalidDataException($"El código de producto '{producto.Codigo}' está duplicado.");

            existencias.Insertar(producto.Codigo, fila.Existencias);
        }

        foreach (ReservaDto? r in dto.Reservas ?? Array.Empty<ReservaDto>())
        {
            if (r == null)
                throw new InvalidDataException("Hay una reserva vacía (null) en el JSON.");
            if (string.IsNullOrWhiteSpace(r.IdPedido) || string.IsNullOrWhiteSpace(r.Codigo))
                throw new InvalidDataException("Hay una reserva sin idPedido o sin código de producto.");
            if (r.Cantidad <= 0)
                throw new InvalidDataException($"La reserva del pedido '{r.IdPedido}' tiene una cantidad no válida.");
            if (!existencias.Contiene(r.Codigo))
                throw new InvalidDataException($"La reserva del pedido '{r.IdPedido}' apunta a un producto inexistente ('{r.Codigo}').");

            for (int i = 0; i < reservas.Cantidad; i++)
            {
                if (reservas[i].IdPedido == r.IdPedido && reservas[i].Codigo == r.Codigo)
                    throw new InvalidDataException($"El pedido '{r.IdPedido}' tiene dos reservas del producto '{r.Codigo}'.");
            }

            reservas.Agregar(new Reserva(r.IdPedido, r.Codigo, r.Cantidad));
        }

        foreach (Producto producto in catalogo.ObtenerProductos())
        {
            int reservado = 0;
            for (int i = 0; i < reservas.Cantidad; i++)
            {
                if (reservas[i].Codigo == producto.Codigo)
                    reservado += reservas[i].Cantidad;
            }

            existencias.Buscar(producto.Codigo, out int total);
            if (reservado > total)
                throw new InvalidDataException($"Se reservaron {reservado} unidades de '{producto.Codigo}' pero solo hay {total}.");
        }

        lock (_candado)
        {
            _catalogo = catalogo;
            _existencias = existencias;
            _reservas = reservas;
        }
    }
    //Auxiliares
    private void Guardar()
    {
        _persistencia?.Guardar(this);
    }

    private int ExistenciasSinCandado(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return 0;

        return _existencias.Buscar(codigo.Trim(), out int existencias) ? existencias : 0;
    }

    private int ReservadoSinCandado(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return 0;

        string clave = codigo.Trim();
        int total = 0;

        for (int i = 0; i < _reservas.Cantidad; i++)
        {
            if (_reservas[i].Codigo == clave)
                total += _reservas[i].Cantidad;
        }

        return total;
    }

    private int BuscarIndiceReserva(string idPedido, string codigo)
    {
        for (int i = 0; i < _reservas.Cantidad; i++)
        {
            if (_reservas[i].IdPedido == idPedido && _reservas[i].Codigo == codigo)
                return i;
        }

        return -1;
    }

    private LineaInventario[] ObtenerLineasSinCandado()
    {
        Producto[] productos = _catalogo.ObtenerProductos();
        LineaInventario[] lineas = new LineaInventario[productos.Length];

        for (int i = 0; i < productos.Length; i++)
        {
            string codigo = productos[i].Codigo;
            lineas[i] = new LineaInventario(productos[i], ExistenciasSinCandado(codigo), ReservadoSinCandado(codigo));
        }

        return lineas;
    }
}
