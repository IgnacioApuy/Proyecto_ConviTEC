# API REST de cada sede

Cada sede publica la misma API en su propio puerto (`config/sede-*.json`).
Todas las respuestas son JSON y provienen de los módulos del Core y de los
archivos JSON locales de la sede. En el primer inicio, si no hay inventario
persistido, se agrega el inventario de demostración.

## Consultas

| Endpoint | Descripción |
|---|---|
| `GET /api/sede` | Código, nombre y puerto de la sede |
| `GET /api/ventas` | Historial de ventas: productos, cantidades, precios, fecha y monto |
| `GET /api/pedidos` | Historial de pedidos, en cualquier estado |
| `GET /api/pedidos/pendientes` | Pedidos confirmados que aún no se entregan |
| `GET /api/inventario` | Inventario local: código, nombre, categoría, precio y cantidad |
| `GET /api/catalogo` | Catálogo global con la disponibilidad en cada sede |
| `GET /api/estadisticas/producto-estrella` | Producto con más ingresos (unidades x precio) |
| `GET /api/estadisticas/peores-pedidos` | Pedidos entregados, de menor a mayor rendimiento (monto / minutos) |
| `GET /api/destinos` | Lista de ubicaciones disponibles como punto de entrega |

## Operaciones

### `POST /api/inventario/unidades`: incorporar unidades al inventario local

Cuerpo:

```json
{ "codigo": "P001", "cantidad": 5 }
```

La cantidad debe ser positiva y el producto debe existir en el inventario de la
sede. La operación persiste el cambio y actualiza la copia local del catálogo;
si RabbitMQ está habilitado, difunde el inventario actualizado a las otras sedes.
Responde `200` con las existencias y disponibilidad actualizadas, `400` si el
código o la cantidad son inválidos y `404` si el producto no existe localmente.

### `POST /api/pedidos`: realizar un pedido

Cuerpo:

```json
{
  "destino": "Heredia",
  "items": [
    { "codigo": "P001", "cantidad": 2 },
    { "codigo": "P003", "cantidad": 1 }
  ]
}
```

Respuestas:

| Código | Cuándo | Cuerpo |
|---|---|---|
| `200` | Aceptado | `{ "aceptado": true, "idPedido": "PED-007", "mensaje": "...", "montoTotal": 5100 }` |
| `200` | Rechazado por el negocio (sin inventario, destino inalcanzable o inexistente) | `{ "aceptado": false, "motivo": "..." }` |
| `400` | Datos inválidos (sin destino, sin productos, código inexistente, cantidad <= 0, producto repetido) | `{ "error": "..." }` |

### `GET /api/entregas/pendientes`: consultar entregas pendientes

Igual que `GET /api/pedidos/pendientes`.

### `POST /api/entregas/siguiente`: entregar en el siguiente punto

Sin cuerpo. Entrega los pedidos del destino alcanzable más cercano y responde:

```json
{
  "hayPendientes": true,
  "ubicacionActual": "Alajuela",
  "destino": "Heredia",
  "tiempoMinutos": 20,
  "tiempoTotalMinutos": 20,
  "ruta": ["Alajuela", "Heredia"],
  "pedidos": ["PED-004"],
  "recorridoTerminado": true,
  "mensaje": "...",
  "proximaSalida": "2026-11-30T15:00:00-06:00"
}
```

Si no hay entregas pendientes alcanzables: `{ "hayPendientes": false, "mensaje": "..." }`.
La ruta se calcula con el grafo de `data/rutas.json`. `tiempoTotalMinutos`
acumula los tramos del recorrido; el siguiente punto se recalcula desde cada
destino visitado. `proximaSalida` indica la siguiente salida diaria de las
11:00 a. m. o 3:00 p. m.; no modifica el cálculo de las rutas.

## Notas

- Estados de un pedido: `Pendiente`, `Confirmado`, `Entregado`, `Cancelado`. Un pedido *pendiente de entrega* está `Confirmado`.
- Cada sede devuelve únicamente sus propios registros, salvo `/api/catalogo`.
- `GET /api/estadisticas/peores-pedidos` devuelve hasta 10 pedidos entregados en orden de menor rendimiento. Un pedido sin tiempo de traslado se representa con `rendimiento: null`.