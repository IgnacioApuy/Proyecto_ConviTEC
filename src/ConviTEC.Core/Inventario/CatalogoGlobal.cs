using System.Text.Json;
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Persistencia;

namespace ConviTEC.Core.Inventarios;
//Cuántas unidades disponibles informó una sede de un producto.
public class DisponibilidadSede
{
    public string CodigoSede { get; }
    public int Cantidad { get; internal set; }

    public DisponibilidadSede(string codigoSede, int cantidad)
    {
        CodigoSede = codigoSede;
        Cantidad = cantidad;
    }
}

public class EntradaCatalogoGlobal
{
    public Producto Producto { get; }
    public DisponibilidadSede[] Sedes { get; }

    public int Total
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Sedes.Length; i++)
                total += Sedes[i].Cantidad;
            return total;
        }
    }

    public EntradaCatalogoGlobal(Producto producto, DisponibilidadSede[] sedes)
    {
        Producto = producto;
        Sedes = sedes;
    }
}
public class CatalogoGlobal : IPersistible
{
    private class Entrada
    {
        public Producto Producto;
        public Lista<DisponibilidadSede> Sedes = new Lista<DisponibilidadSede>();

        public Entrada(Producto producto)
        {
            Producto = producto;
        }
    }

    private readonly object _candado = new object();
    private readonly ServicioPersistencia? _persistencia;
    private ArbolAVL<string, Entrada> _arbol = new ArbolAVL<string, Entrada>();

    public string NombreArchivo => "catalogo-global.json";

    public CatalogoGlobal(ServicioPersistencia? persistencia = null)
    {
        _persistencia = persistencia;
    }

    public int Cantidad
    {
        get
        {
            lock (_candado)
            {
                return _arbol.Cantidad;
            }
        }
    }
    public void ActualizarDisponibilidad(string codigoSede, Producto producto, int cantidad)
    {
        string sede = Producto.Requerido(codigoSede, nameof(codigoSede));
        ArgumentNullException.ThrowIfNull(producto);
        if (cantidad < 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La disponibilidad no puede ser negativa.");

        lock (_candado)
        {
            ActualizarSinCandado(sede, producto, cantidad);
            _persistencia?.Guardar(this);
        }
    }

    public void AplicarSincronizacion(string codigoSede, LineaInventario[] lineas)
    {
        string sede = Producto.Requerido(codigoSede, nameof(codigoSede));
        ArgumentNullException.ThrowIfNull(lineas);

        lock (_candado)
        {
            _arbol.RecorrerInOrden((_, entrada) =>
            {
                int indice = IndiceDeSede(entrada, sede);
                if (indice >= 0)
                    entrada.Sedes[indice].Cantidad = 0;
            });

            foreach (LineaInventario linea in lineas)
            {
                ArgumentNullException.ThrowIfNull(linea);
                ActualizarSinCandado(sede, linea.Producto, Math.Max(0, linea.Disponible));
            }

            _persistencia?.Guardar(this);
        }
    }

    public Producto? BuscarProducto(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;

        lock (_candado)
        {
            return _arbol.Buscar(codigo.Trim(), out Entrada? entrada) ? entrada.Producto : null;
        }
    }

    public int DisponibilidadEn(string codigoProducto, string codigoSede)
    {
        if (string.IsNullOrWhiteSpace(codigoProducto) || string.IsNullOrWhiteSpace(codigoSede))
            return 0;

        lock (_candado)
        {
            if (!_arbol.Buscar(codigoProducto.Trim(), out Entrada? entrada))
                return 0;

            int indice = IndiceDeSede(entrada, codigoSede.Trim());
            return indice >= 0 ? entrada.Sedes[indice].Cantidad : 0;
        }
    }

    public int DisponibilidadTotal(string codigoProducto)
    {
        if (string.IsNullOrWhiteSpace(codigoProducto))
            return 0;

        lock (_candado)
        {
            if (!_arbol.Buscar(codigoProducto.Trim(), out Entrada? entrada))
                return 0;

            return CrearEntradaPublica(entrada).Total;
        }
    }

    public DisponibilidadSede[] SedesConDisponibilidad(string codigoProducto, int cantidadMinima = 1)
    {
        if (string.IsNullOrWhiteSpace(codigoProducto) || cantidadMinima < 1)
            return Array.Empty<DisponibilidadSede>();

        lock (_candado)
        {
            if (!_arbol.Buscar(codigoProducto.Trim(), out Entrada? entrada))
                return Array.Empty<DisponibilidadSede>();

            int coinciden = 0;
            for (int i = 0; i < entrada.Sedes.Cantidad; i++)
            {
                if (entrada.Sedes[i].Cantidad >= cantidadMinima)
                    coinciden++;
            }

            DisponibilidadSede[] resultado = new DisponibilidadSede[coinciden];
            int posicion = 0;
            for (int i = 0; i < entrada.Sedes.Cantidad; i++)
            {
                DisponibilidadSede d = entrada.Sedes[i];
                if (d.Cantidad >= cantidadMinima)
                    resultado[posicion++] = new DisponibilidadSede(d.CodigoSede, d.Cantidad);
            }

            return resultado;
        }
    }

    public EntradaCatalogoGlobal[] Consultar()
    {
        lock (_candado)
        {
            Entrada[] entradas = _arbol.ObtenerValoresInOrden();
            EntradaCatalogoGlobal[] resultado = new EntradaCatalogoGlobal[entradas.Length];

            for (int i = 0; i < entradas.Length; i++)
                resultado[i] = CrearEntradaPublica(entradas[i]);

            return resultado;
        }
    }

    //Persistencia (IPersistible)

    private class SedeDto
    {
        public string CodigoSede { get; set; } = "";
        public int Cantidad { get; set; }
    }

    private class EntradaDto
    {
        public ProductoDto Producto { get; set; } = new ProductoDto();
        public SedeDto[] Sedes { get; set; } = Array.Empty<SedeDto>();
    }

    private class CatalogoGlobalDto
    {
        public EntradaDto[] Productos { get; set; } = Array.Empty<EntradaDto>();
    }

    private static readonly JsonSerializerOptions OpcionesJson = new JsonSerializerOptions { WriteIndented = true };

    public string Serializar()
    {
        EntradaCatalogoGlobal[] entradas = Consultar();
        var dto = new CatalogoGlobalDto { Productos = new EntradaDto[entradas.Length] };

        for (int i = 0; i < entradas.Length; i++)
        {
            var fila = new EntradaDto
            {
                Producto = ProductoDto.De(entradas[i].Producto),
                Sedes = new SedeDto[entradas[i].Sedes.Length]
            };

            for (int j = 0; j < entradas[i].Sedes.Length; j++)
            {
                fila.Sedes[j] = new SedeDto
                {
                    CodigoSede = entradas[i].Sedes[j].CodigoSede,
                    Cantidad = entradas[i].Sedes[j].Cantidad
                };
            }

            dto.Productos[i] = fila;
        }

        return JsonSerializer.Serialize(dto, OpcionesJson);
    }

    public void Reconstruir(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("El JSON no puede estar vacío.", nameof(json));

        CatalogoGlobalDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<CatalogoGlobalDto>(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El JSON del catálogo global no es válido: " + ex.Message, ex);
        }

        if (dto == null)
            throw new InvalidDataException("El JSON del catálogo global está vacío.");

        var arbol = new ArbolAVL<string, Entrada>();

        foreach (EntradaDto? fila in dto.Productos ?? Array.Empty<EntradaDto>())
        {
            if (fila == null)
                throw new InvalidDataException("Hay un producto vacío (null) en el JSON.");

            var entrada = new Entrada(fila.Producto.ConvertirAProducto());

            foreach (SedeDto? s in fila.Sedes ?? Array.Empty<SedeDto>())
            {
                if (s == null || string.IsNullOrWhiteSpace(s.CodigoSede))
                    throw new InvalidDataException($"El producto '{entrada.Producto.Codigo}' tiene una sede sin código.");
                if (s.Cantidad < 0)
                    throw new InvalidDataException($"El producto '{entrada.Producto.Codigo}' tiene disponibilidad negativa en '{s.CodigoSede}'.");
                if (IndiceDeSede(entrada, s.CodigoSede.Trim()) >= 0)
                    throw new InvalidDataException($"El producto '{entrada.Producto.Codigo}' repite la sede '{s.CodigoSede}'.");

                entrada.Sedes.Agregar(new DisponibilidadSede(s.CodigoSede.Trim(), s.Cantidad));
            }

            if (!arbol.Insertar(entrada.Producto.Codigo, entrada))
                throw new InvalidDataException($"El código de producto '{entrada.Producto.Codigo}' está duplicado.");
        }

        lock (_candado)
        {
            _arbol = arbol;
        }
    }

    //Auxiliares

    private void ActualizarSinCandado(string codigoSede, Producto producto, int cantidad)
    {
        if (!_arbol.Buscar(producto.Codigo, out Entrada? entrada))
        {
            entrada = new Entrada(producto);
            _arbol.Insertar(producto.Codigo, entrada);
        }
        else
        {
            entrada.Producto = producto; 
        }

        int indice = IndiceDeSede(entrada, codigoSede);
        if (indice >= 0)
            entrada.Sedes[indice].Cantidad = cantidad;
        else
            entrada.Sedes.Agregar(new DisponibilidadSede(codigoSede, cantidad));
    }

    private static int IndiceDeSede(Entrada entrada, string codigoSede)
    {
        for (int i = 0; i < entrada.Sedes.Cantidad; i++)
        {
            if (entrada.Sedes[i].CodigoSede == codigoSede)
                return i;
        }

        return -1;
    }
    
    private static EntradaCatalogoGlobal CrearEntradaPublica(Entrada entrada)
    {
        DisponibilidadSede[] copia = new DisponibilidadSede[entrada.Sedes.Cantidad];
        for (int i = 0; i < copia.Length; i++)
            copia[i] = new DisponibilidadSede(entrada.Sedes[i].CodigoSede, entrada.Sedes[i].Cantidad);

        return new EntradaCatalogoGlobal(entrada.Producto, copia);
    }
}
