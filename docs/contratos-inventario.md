# Contratos del módulo Inventario y estructuras

Parte de `docs/contratos.md` que entrega el rol **Backend: inventario y estructuras** (Ulfran).
Namespaces: `ConviTEC.Core.Contratos`, `ConviTEC.Core.Modelo`, `ConviTEC.Core.Estructuras` y
`ConviTEC.Core.Inventarios` (con "s", para no chocar con la clase `Inventario`); los archivos viven en la carpeta
`src/ConviTEC.Core/Inventario/`.

## Para Pedidos y mensajería (`IInventario`)

| Método | Qué hace | Devuelve |
|---|---|---|
| `BuscarProducto(codigo)` | Busca en el catálogo local | `Producto?` (null si no existe) |
| `Disponibilidad(codigo)` | Existencias − reservado | `int` (0 si no existe) |
| `Reservar(idPedido, codigo, cantidad)` | Verifica y reserva en una sola sección crítica | `false` si no existe, no alcanza o ese pedido ya reservó ese producto |
| `Liberar(idPedido)` | Cancela todas las reservas del pedido | nada (no falla si no hay reservas) |
| `Confirmar(idPedido)` | Convierte las reservas en descuento real | `bool`: `false` si el pedido no tenía reservas (en `docs/contratos.md` figuraba como `void`; este PR lo corrige) |

Reglas:
- Códigos e `idPedido` vacíos o cantidad ≤ 0 lanzan excepción (error de programación). Los fallos de negocio devuelven `false`.
- Es seguro entre hilos: pueden llegar varios `SolicitudReserva` a la vez sin sobreventa.
- Un pedido con varios productos llama a `Reservar` una vez por producto. Si alguno falla, quien orquesta llama a `Liberar(idPedido)` para cancelar todo.
- `Confirmar` solo se llama cuando ya se validó la ruta; descontar dos veces el mismo pedido es imposible (la segunda devuelve `false`).

Uso típico (sede dueña del inventario):
```csharp
var inventario = new Inventario(new Sede("ALA", "Alajuela", "Alajuela"));
inventario.AgregarProducto(new Producto("P001", "Leche", "1L", "Lácteos", 1200m), 20);

bool ok = inventario.Reservar("PED-1", "P001", 3);   // SolicitudReserva
// ... ruta válida ...
inventario.Confirmar("PED-1");                         // ConfirmarReserva
// ... o si algo falla:
inventario.Liberar("PED-1");                           // CancelarReserva
```

## Para el mensaje `SincronizarInventario`

La sede que cambió su inventario envía `inventario.ObtenerLineas()` (producto + existencias + reservado).
Quien lo recibe hace:
```csharp
catalogoGlobal.AplicarSincronizacion(codigoSedeQueEnvia, lineas);
```
La sede también aplica su propio inventario al catálogo global:
`catalogoGlobal.AplicarSincronizacion(inventario.Sede.Codigo, inventario.ObtenerLineas());`
El catálogo global guarda la cantidad **disponible** (existencias − reservado) de cada sede.

Para elegir la sede proveedora: `catalogoGlobal.SedesConDisponibilidad(codigo, cantidad)`
devuelve las sedes que tienen al menos esa cantidad (primero se prueba la local, luego las demás).

## Para Estadísticas (entrada desde Pedidos y Grafos)

Al **entregar** un pedido se registra una venta con el tiempo de traslado que calculó el módulo de rutas:
```csharp
var venta = new Venta(idPedido, DateTime.Now, sede.Codigo, tiempoTrasladoMinutos, new[]
{
    new DetalleVenta("P001", "Leche", 3, 1200m)   // código, nombre, cantidad, precio unitario
});
historialVentas.Registrar(venta);   // false si ese pedido ya estaba registrado
```
`venta.CodigoSede` debe ser el `Sede.Codigo` de esa sede (si no, lanza excepción).

## Para Frontend y persistencia

| Consulta / dato | Método |
|---|---|
| Inventario local | `inventario.ObtenerLineas()` |
| Catálogo global | `catalogoGlobal.Consultar()` |
| Historial de ventas | `historialVentas.ObtenerHistorial()` |
| Producto estrella | `Estadisticas.ProductoEstrella(historialVentas.ObtenerHistorial())` (null si no hay ventas) |
| Ranking de productos | `Estadisticas.RankingProductos(ventas)` |
| Peores pedidos | `Estadisticas.PeoresPedidos(ventas, cantidad)` (por defecto 5) |

Persistencia (`IPersistible`, que incluye `NombreArchivo`): `Inventario` (`inventario.json`), `CatalogoGlobal`
(`catalogo-global.json`) e `HistorialVentas` (`ventas.json`) tienen `Serializar()` (texto JSON) y `Reconstruir(json)`. `Reconstruir` valida todo (duplicados, cantidades negativas,
reservas mayores que las existencias, archivo de otra sede) y lanza `InvalidDataException` **sin modificar el estado actual**
si algo está mal. Guardar los archivos en disco lo hace `GestorArchivos` (Ignacio).

Guardado automático: los tres constructores reciben, de forma opcional, el `ServicioPersistencia`
(`new Inventario(sede, persistencia)`, `new CatalogoGlobal(persistencia)`, `new HistorialVentas(codigoSede, persistencia)`).
Con servicio, cada cambio se guarda en disco por sí solo (acuerdo de "guardar tras cada cambio"); sin servicio, el módulo
trabaja solo en memoria. El módulo debe registrarse con `persistencia.Registrar(modulo)` antes de usarse; si no, la primera
operación que cambie algo lanza `InvalidOperationException`. Si el disco falla, la excepción sube a quien llamó.

Registro en `Program.cs` (en orden de dependencia: catálogo, luego inventario, luego ventas):
```csharp
var sede = new Sede(config.Codigo, config.Nombre, config.Nombre);   // la ubicación debe ser el vértice de la sede en rutas.json
var catalogoGlobal = new CatalogoGlobal(persistencia);
var inventario = new Inventario(sede, persistencia);
var ventas = new HistorialVentas(config.Codigo, persistencia);
persistencia.Registrar(catalogoGlobal);
persistencia.Registrar(inventario);
persistencia.Registrar(ventas);
```
