# ConviTEC

**Sistema distribuido de inventario y planificación de entregas**

Proyecto 2 del curso **CE1103 Algoritmos y Estructuras de Datos 1**
Escuela de Ingeniería en Computadores, Instituto Tecnológico de Costa Rica.

---

## Descripción

ConviTEC simula una cadena de tiendas de conveniencia con cuatro sedes en distintas provincias de Costa Rica: **Liberia, Alajuela, San José y Limón**. Cada sede es una instancia independiente de la aplicación, con su propio frontend web, su backend y sus archivos locales (productos, inventario, pedidos y ventas).

Las sedes se comunican **únicamente por paso de mensajes** (RabbitMQ). Ninguna sede accede a las estructuras de datos o archivos de otra.

Funcionalidades principales:

- **Catálogo e inventario:** cada sede administra su inventario local y mantiene una copia del catálogo global, sincronizada por mensajes.
- **Pedidos distribuidos:** un pedido puede incluir productos de otras sedes. Se reserva el inventario en la sede dueña, se valida la ruta y, si algo falla, se cancela el pedido completo y se liberan las reservas.
- **Rutas de entrega:** la red de distribución es un grafo no dirigido y ponderado (matriz de adyacencia) cargado desde un JSON. Se usa Dijkstra, ejecutado de nuevo tras cada entrega, para elegir el destino pendiente más cercano. Los pedidos con el mismo destino se entregan en una sola visita. Cada sede sale dos veces al día (11:00 a. m. y 3:00 p. m.).
- **Guanacaste aislada:** la sede de Liberia puede abastecerse del inventario global, pero solo entrega dentro de su componente del grafo. Los destinos inalcanzables se rechazan con una explicación.
- **Estadísticas:** historial de ventas, producto estrella (cantidad × precio unitario) y peores pedidos (monto ÷ tiempo de traslado).
- **Persistencia local:** archivos JSON por sede, recuperados al iniciar para reconstruir el árbol, el grafo y las colas, y guardados tras cada cambio.

### Restricciones del enunciado

- Sin colecciones nativas (`List`, `Dictionary`, `Queue`, `Stack`, etc.); solo arreglos nativos como base.
- Sin `Sort()`, `OrderBy()` ni equivalentes; búsqueda, recorrido y ordenamiento propios.
- Sin gestor de base de datos.
- Ninguna sede toca los datos de otra: solo mensajes.
- La interfaz no contiene lógica de negocio.

---

## Integrantes

| Integrante | Rol | Alcance |
|---|---|---|
| Ulfran | Backend: inventario y estructuras | Estructuras de datos propias, árbol AVL del catálogo, inventario, ventas, estadísticas, UML |
| Christian | Backend: pedidos y mensajería | Pedidos, reservas, cancelaciones, RabbitMQ, protocolo entre sedes |
| Isaac | Backend: grafos y distribución | Matriz de adyacencia, JSON de rutas, Dijkstra, recorrido de entregas |
| Ignacio | Frontend y persistencia | Interfaz web, API REST, archivos locales, scripts de arranque, README |

---

## Tecnologías

- **Lenguaje:** C# (.NET 10)
- **Backend / API:** ASP.NET Core
- **Frontend:** HTML, CSS y JavaScript (módulos ES, sin librerías), servidos por la propia API de cada sede
- **Mensajería:** RabbitMQ
- **Persistencia:** archivos JSON locales
- **Pruebas:** xUnit
- **Control de versiones:** Git

---

## Arquitectura

Hay dos canales de comunicación distintos:

```
   Navegador (dependiente)
          │
          │  REST (HTTP): el usuario habla con SU sede
          ▼
   ┌─────────────────┐                      ┌─────────────────┐
   │ Backend Liberia │                      │ Backend San José│
   └────────┬────────┘                      └────────┬────────┘
            │   Mensajes: las sedes hablan entre sí  │
            ▼                                        ▼
        ┌────────────────────────────────────────────────┐
        │                   RabbitMQ                     │
        └────────────────────────────────────────────────┘
```

- **REST** conecta el navegador con **su propia sede**. La interfaz solo pide datos a la API y los muestra.
- **RabbitMQ** conecta **sede con sede**. Es la única vía para pedir o modificar datos de otra sede. Las sedes solo hacen conexiones *salientes* hacia RabbitMQ y nunca se conectan entre sí.
- Las 4 sedes son **el mismo programa** ejecutado con distinta configuración (`config/sede-*.json`).
- Cada sede sirve su frontend y su API en el mismo puerto, por lo que no hay problemas de CORS.

### Cómo funciona un pedido

1. El dependiente registra el pedido en **su sede** (productos, cantidades y punto de entrega).
2. La sede valida que exista ruta hacia el destino desde su ubicación.
3. Para cada producto elige la sede proveedora: primero la local y luego las demás. A las remotas les envía una solicitud de reserva por mensaje.
4. Cada sede proveedora verifica y reserva su stock en una sola sección crítica, así dos pedidos simultáneos no pueden sobrevender.
5. Si todas las reservas se logran, el pedido se confirma y se descuenta el stock. Si algo falla (sin stock, ruta inexistente, sede que no responde), el pedido se cancela completo y se liberan las reservas en todas las sedes.
6. El pedido confirmado queda **pendiente de entrega en la sede que lo registró**. Al entregarlo, esa sede registra la venta con su monto y su tiempo de traslado.

Importante: las sedes proveedoras solo ponen el stock. Según el enunciado, el traslado entre sedes ocurre antes del despacho y no se simula, así que el inventario de la sede que registra el pedido no aumenta. El pedido, el historial y la venta pertenecen a la sede que lo registra y lo entrega.

### Funcionalidades implementadas

| Parte | Estado |
|---|---|
| Proyecto base, configuración de sedes y servidor | Listo |
| Interfaz web (7 consultas y operaciones de pedidos, entregas e inventario) | Lista, conectada a la API real |
| API REST | Real, conectada a los módulos del Core |
| Estructuras propias, inventario, catálogo, ventas y estadísticas | Listo |
| Pedidos, reservas y cancelaciones | Listo |
| Mensajería entre sedes con RabbitMQ | Lista |
| Rutas (Dijkstra) y recorrido de entregas | Listo |
| Persistencia (guardar y cargar por sede) | Lista |
| Menú de arranque y hub de sedes | Listo |

La documentación de los endpoints está en [`docs/api-endpoints.md`](docs/api-endpoints.md), los contratos entre módulos en [`docs/contratos.md`](docs/contratos.md), el contrato detallado del inventario en [`docs/contratos-inventario.md`](docs/contratos-inventario.md), la justificación del AVL en [`docs/justificacion-avl.md`](docs/justificacion-avl.md) y los mensajes entre sedes en [`docs/protocolo-mensajes.md`](docs/protocolo-mensajes.md).

---

## Estructura del proyecto

```
Proyecto_ConviTEC/
├── .gitignore
├── README.md
├── ConviTEC.slnx
├── Run_ConviTEC.bat              Menú de arranque para Windows
├── scripts/
│   └── convitec.ps1                Menú y administración de procesos
├── config/                          Configuración de cada sede
│   ├── sede-liberia.json            código, nombre, puerto, carpeta de datos, RabbitMQ
│   ├── sede-alajuela.json
│   ├── sede-sanjose.json
│   └── sede-limon.json
├── data/
│   ├── rutas.json                   Rutas del grafo de distribución
│   └── sedes/                       Archivos JSON locales, ignorados por Git
│       ├── liberia/
│       ├── alajuela/
│       ├── sanjose/
│       └── limon/
├── docs/
│   ├── api-endpoints.md             Endpoints REST de cada sede
│   ├── contratos.md                 Contratos entre módulos
│   ├── contratos-inventario.md      Contratos del inventario
│   ├── justificacion-avl.md         Justificación de la estructura del catálogo
│   ├── protocolo-mensajes.md        Mensajes entre sedes
│   ├── diagrama-uml.png             Diagrama UML de clases
│   └── documento-diseño.pdf         Documento de diseño
├── frontend/                        Interfaz web (sin lógica de negocio)
│   ├── index.html
│   ├── hub.html                     Estado y enlaces de las cuatro sedes
│   ├── css/
│   │   └── estilos.css
│   └── js/
│       ├── app.js                   Menú, navegación por hash y carga de vistas
│       ├── api.js                   Cliente de la API (fetch)
│       ├── ui.js                    Utilidades para construir la interfaz
│       └── vistas.js                Consultas y operaciones de la interfaz
├── src/
│   ├── ConviTEC.Core/               Biblioteca de clases (lógica de negocio)
│   │   ├── Configuracion/           ConfigSede
│   │   ├── Contratos/               Interfaces de los módulos
│   │   ├── Entregas/                Servicio de entregas
│   │   ├── Estructuras/             Lista, Cola, Pila, ArbolAVL, Ordenamiento
│   │   ├── Inventario/              Inventario, catálogo, ventas y estadísticas
│   │   ├── Mensajeria/              Protocolo RabbitMQ y sincronización
│   │   ├── Modelo/                  Producto, Sede, Venta
│   │   ├── Pedidos/                 Pedidos, reservas y transacciones
│   │   ├── Persistencia/            Archivos y servicio de persistencia
│   │   └── Rutas/                   Grafo y algoritmo de rutas
│   └── ConviTEC.Api/                API REST de cada sede
│       ├── Program.cs               Composición y arranque de la sede
│       ├── Endpoints/               Endpoints REST
│       └── Simulacion/              Inventario de demostración para el primer inicio
└── tests/
    └── ConviTEC.Tests/              Pruebas xUnit de API, estructuras y módulos
```

### Responsables por carpeta

| Carpeta | Responsable |
|---|---|
| `Estructuras/`, `Modelo/`, `Inventario/`, `docs/diagrama-uml.png` | Ulfran |
| `Pedidos/`, `Mensajeria/`, `docs/protocolo-mensajes.md` | Christian |
| `Rutas/`, `data/rutas.json` | Isaac |
| `frontend/`, `Persistencia/`, `Configuracion/`, `ConviTEC.Api/`, `config/`, `scripts/`, `docs/api-endpoints.md`, `README.md` | Ignacio |
| `Contratos/`, `docs/contratos.md`, `docs/documento-diseño.pdf`, `tests/` | Todos |

---

## Diagrama UML

![Diagrama UML de clases](docs/diagrama-uml.png)

---

## Configuración, compilación y ejecución

### Requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download) en **cada** computadora (`dotnet --version` debe mostrar 10.x)
- Git
- RabbitMQ en una de las computadoras (ver [Instalar RabbitMQ](#instalar-rabbitmq))
- Windows para el menú de arranque (`Run_ConviTEC.bat`). En macOS y Linux las sedes se levantan con los comandos manuales.

### Compilación

Desde la raíz del repositorio:

```bash
dotnet build
```

### Pruebas

```bash
dotnet test
```

Las pruebas no necesitan RabbitMQ: la API se levanta en memoria con la mensajería deshabilitada.

### Configuración de una sede

Cada sede se configura con su archivo `config/sede-<nombre>.json`:

```json
{
  "codigo": "LIB",
  "nombre": "Liberia",
  "puerto": 5001,
  "carpetaDatos": "data/sedes/liberia",
  "rabbitMq": {
    "host": "localhost",
    "puerto": 5672,
    "usuario": "guest",
    "contrasena": "guest"
  }
}
```

| Campo | Descripción |
|---|---|
| `codigo` | Código único de la sede |
| `nombre` | Nombre de la sede |
| `puerto` | Puerto en el que escucha la API y el frontend (1 a 65535) |
| `carpetaDatos` | Carpeta de los archivos locales de la sede, relativa a la raíz del repositorio |
| `rabbitMq` | Datos de conexión por defecto a RabbitMQ. Se pueden sobreescribir con variables de entorno (ver más abajo) |

Puertos por defecto:

| Sede | Archivo | Puerto |
|---|---|---|
| Liberia | `config/sede-liberia.json` | 5001 |
| Alajuela | `config/sede-alajuela.json` | 5002 |
| San José | `config/sede-sanjose.json` | 5003 |
| Limón | `config/sede-limon.json` | 5004 |

Si un campo falta o es inválido, la sede no arranca y muestra el error de configuración.

Los archivos `sede-*.json` del repositorio llevan `localhost`, `guest` y `guest`. **No se escribe en ellos la IP ni la contraseña real de RabbitMQ:** esos datos se pasan al arrancar, con el menú o con variables de entorno.

### Instalar RabbitMQ

Solo se instala en **una** computadora (la que alojará el broker).

**Opción A: Docker (la más simple)**

```bash
docker run -d --name rabbit -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

**Opción B: instalación nativa en Windows**

```powershell
winget install -e --id Erlang.ErlangOTP
winget install -e --id Pivotal.RabbitMQ
```

Luego, en la terminal "RabbitMQ Command Prompt (sbin dir)" abierta como administrador:

```
rabbitmq-plugins enable rabbitmq_management
```

Si `winget` no los encuentra, usar los instaladores de [rabbitmq.com](https://www.rabbitmq.com/docs/install-windows), respetando la compatibilidad de versiones entre Erlang y RabbitMQ.

**Comprobar que funciona**

```powershell
Test-NetConnection localhost -Port 5672     # TcpTestSucceeded : True
```

El panel de gestión queda en `http://localhost:15672` (usuario `guest`, contraseña `guest`, solo desde la propia máquina). Con las sedes conectadas, en la pestaña **Queues** aparece una cola por sede.

**Usuario propio para conexiones remotas.** `guest` solo acepta conexiones desde la misma máquina, así que para usar dos computadoras hay que crear otro usuario (con Docker):

```
docker exec rabbit rabbitmqctl add_user convitec NUEVA_CONTRASENA
docker exec rabbit rabbitmqctl set_user_tags convitec administrator
docker exec rabbit rabbitmqctl set_permissions -p / convitec ".*" ".*" ".*"
```

**Firewall de la computadora que aloja RabbitMQ** (PowerShell como administrador):

```powershell
New-NetFirewallRule -DisplayName "RabbitMQ" -Direction Inbound -Protocol TCP -LocalPort 5672 -Action Allow
```

El puerto 15672 (panel de gestión) solo hace falta abrirlo si se quiere ver desde otra máquina. No se debe exponer a Internet.

### Ejecución con el menú (recomendada, Windows)

Doble clic en `Run_ConviTEC.bat`, o desde la raíz:

```powershell
Run_ConviTEC.bat
```

El menú ofrece:

1. **Iniciar sedes:** pregunta el modo y guía el resto.
   - **Modo:** local (sin RabbitMQ) o con RabbitMQ.
   - **IP de RabbitMQ**, **usuario** y **contraseña** (solo en modo RabbitMQ). Escribir `localhost`, `127.0.0.1`, `0.0.0.0` o dejar vacío significa "esta computadora".
   - **Sedes a abrir:** números separados por coma (por ejemplo `1,3`). `Enter` abre las 4.
   - Si no se abren las 4 sedes en modo RabbitMQ, pregunta la IP de la otra computadora, solo para que el hub pueda mostrar sus sedes.
   - Opción de borrar los datos locales de las sedes elegidas.
2. **Detener sedes:** cierra todas las sedes y sus ventanas.
3. **Abrir el hub** en el navegador.
4. **Salir** (las sedes siguen abiertas).

Al iniciar, el menú imprime el enlace del hub para abrirlo con Ctrl+clic.

### Hub de sedes

El hub (`http://localhost:5001/hub.html`, con el puerto de cualquier sede abierta) muestra una tarjeta por sede con su estado (en línea o sin respuesta) y un enlace a su interfaz, además del estado del panel de RabbitMQ.

Por defecto asume que todas las sedes están en la computadora desde la que se abre. Para sedes en otra computadora se indica su IP en la dirección (el menú ya genera este enlace):

```
http://localhost:5001/hub.html?sanjose=192.168.1.20&limon=192.168.1.20&rabbit=192.168.1.20
```

Para que el hub vea en verde las sedes de otra computadora, los puertos 5001 a 5004 deben estar abiertos en el firewall de esa computadora. Si no lo están, las sedes funcionan igual pero el hub las muestra en rojo.

### Ejecución manual de una sede

Cada sede se levanta indicando su nombre (el de su archivo de configuración).

**Sin RabbitMQ (modo local):**

```bash
dotnet run --project src/ConviTEC.Api -- --sede liberia
```

En este modo los pedidos que necesiten stock de otra sede se rechazan, porque no hay con quién comunicarse.

**Con RabbitMQ (PowerShell):**

```powershell
$env:CONVITEC_RABBITMQ = "true"
$env:CONVITEC_RABBIT_HOST = "192.168.1.10"
$env:CONVITEC_RABBIT_USUARIO = "convitec"
$env:CONVITEC_RABBIT_CONTRASENA = "<contraseña>"
dotnet run --project src/ConviTEC.Api -- --sede liberia
```

Al conectar debe aparecer `RabbitMQ conectado correctamente.`

Variables de entorno disponibles:

| Variable | Efecto |
|---|---|
| `CONVITEC_SEDE` | Sede a levantar, si no se usa `--sede` |
| `CONVITEC_RABBITMQ` | `true` activa la mensajería. Sin ella la sede arranca en modo local |
| `CONVITEC_RABBIT_HOST` | IP o nombre de la computadora que aloja RabbitMQ |
| `CONVITEC_RABBIT_PUERTO` | Puerto de RabbitMQ (por defecto 5672) |
| `CONVITEC_RABBIT_USUARIO` | Usuario de RabbitMQ |
| `CONVITEC_RABBIT_CONTRASENA` | Contraseña de RabbitMQ |
| `CONVITEC_DATOS` | Carpeta de datos, en lugar de `carpetaDatos` del JSON |

Al iniciar, la sede muestra su nombre, su puerto y su carpeta de datos, carga sus archivos locales y deja disponible la interfaz en `http://localhost:<puerto>`. Por ejemplo, Liberia en `http://localhost:5001`. Cada sede escucha en todas las interfaces de red, así que también se puede abrir desde otra computadora o desde un celular de la misma red usando la IP de la computadora.

Para detener una sede se usa `Ctrl+C`; antes de cerrar guarda todos sus datos.

### Ejecución de las 4 sedes en una computadora

Con el menú: modo RabbitMQ, IP `localhost`, usuario `guest`, contraseña `guest` y `Enter` en las sedes.

A mano: una terminal por sede, con las variables de RabbitMQ definidas, ejecutando en cada una:

```bash
dotnet run --project src/ConviTEC.Api -- --sede liberia
dotnet run --project src/ConviTEC.Api -- --sede alajuela
dotnet run --project src/ConviTEC.Api -- --sede sanjose
dotnet run --project src/ConviTEC.Api -- --sede limon
```

### Ejecución de las 4 sedes en 2 computadoras

Las sedes solo se conectan a RabbitMQ, nunca entre sí. Por eso basta con que la computadora que aloja RabbitMQ acepte conexiones en el puerto 5672. La otra computadora solo necesita poder salir hacia ese puerto.

1. **Computadora A (aloja RabbitMQ):** instalar RabbitMQ con Docker y crear el usuario de conexión. Reemplace `NUEVA_CONTRASENA` por una contraseña propia:
```powershell
docker run -d --name rabbit -p 5672:5672 -p 15672:15672 rabbitmq:3-management
docker exec rabbit rabbitmqctl add_user convitec NUEVA_CONTRASENA
docker exec rabbit rabbitmqctl set_user_tags convitec administrator
docker exec rabbit rabbitmqctl set_permissions -p / convitec ".*" ".*" ".*"
```
Luego abra el puerto 5672 en el firewall y anote la IPv4 (`ipconfig`).
2. **Verificar desde la computadora B:**
```powershell
Test-NetConnection <IP_A> -Port 5672     # TcpTestSucceeded : True
```
3. **Computadora A:** en el menú, modo RabbitMQ, IP `localhost`, usuario `convitec` con su contraseña, y las sedes `1,2` (Liberia y Alajuela).
4. **Computadora B:** en el menú, modo RabbitMQ, IP `<IP_A>`, el **mismo** usuario y contraseña, y las sedes `3,4` (San José y Limón).
5. Comprobar que cada ventana muestre `RabbitMQ conectado correctamente.` y que en el panel de RabbitMQ aparezcan las 4 colas.
6. Abrir el hub desde cualquiera de las dos computadoras con las IP de ambas (el menú imprime el enlace).

Si la red aísla a los equipos entre sí (ocurre en algunas redes institucionales), usar el punto de acceso de un celular o un cable de red directo.

### Solución de problemas

| Síntoma | Causa probable y solución |
|---|---|
| Un pedido que necesita otra sede da error por tiempo de espera | La sede proveedora está apagada, o se abrió sin `CONVITEC_RABBITMQ=true`. El pedido queda cancelado y sin reservas |
| `Error iniciando el backend distribuido` | RabbitMQ no está corriendo, la IP es incorrecta o el usuario y la contraseña no coinciden |
| Solo funciona desde la misma máquina de RabbitMQ | Se está usando `guest`, que no acepta conexiones remotas. Crear otro usuario |
| `TcpTestSucceeded : False` | Firewall de la computadora de RabbitMQ sin el puerto 5672, o la red bloquea ese puerto |
| El hub muestra una sede en rojo, pero la sede está viva | Faltan abrir los puertos 5001 a 5004 en la computadora de esa sede |
| La sede no arranca y habla de un archivo de datos | Archivo local corrupto. Se corrige o se borra a propósito; la sede nunca lo sobrescribe sola |
| Se ven datos viejos tras cambiar el código | Borrar los datos locales (opción del menú) o los `*.json` de `data/sedes/<sede>/` |

---

## Guía de demostración

Con las 4 sedes abiertas en modo RabbitMQ y datos limpios, una pestaña por sede (el hub tiene los enlaces).

1. **Catálogo global:** en cada sede, mostrar que se ven los mismos productos con la disponibilidad de las 4 sedes.
2. **Pedido local:** en una sede, pedir un producto que ella tenga. Debe aceptarse y bajar su inventario.
3. **Pedido multi-sede:** pedir un producto cuyo stock local no alcance pero cuyo total entre sedes sí. Debe aceptarse, bajar el inventario de las sedes proveedoras y reflejarse en el catálogo global de las demás pestañas. En el historial de pedidos, la columna "Sedes participantes" muestra todas las sedes que aportaron stock.
4. **Rechazo por stock:** pedir más que la suma de las 4 sedes. Debe rechazarse con el motivo y sin cambiar ningún inventario.
5. **Rechazo por ruta:** desde Alajuela con destino Cañas, o desde Liberia con destino Cartago. Debe rechazarse con explicación y sin dejar reservas (la columna "reservado" del inventario queda en 0 en todas las sedes).
6. **Entregas pendientes:** registrar pedidos a varios destinos (por ejemplo Heredia y Cartago desde Alajuela) y consultar las pendientes.
7. **Siguiente punto de entrega:** usar el botón varias veces. Cada pulsación entrega el destino más cercano, muestra la ruta y el tiempo del tramo y el acumulado, y entrega juntos los pedidos del mismo destino. Un pedido cuyo destino es la propia sede tiene traslado de 0 minutos y su rendimiento se muestra como "Sin traslado".
8. **Estadísticas:** tras las entregas, mostrar el historial de ventas, el producto estrella y los peores pedidos (monto ÷ tiempo de traslado).
9. **Sede caída:** apagar una sede proveedora y pedir algo que la necesite. El pedido se cancela por tiempo de espera y aparece como Cancelado en el historial. Al reiniciar la sede, consume los mensajes que se acumularon en su cola.
10. **Persistencia:** cerrar y volver a abrir una sede. Sus pedidos, ventas e inventario siguen ahí.

Las sedes proveedoras no registran el pedido: el historial, los pendientes y la venta quedan en la sede que lo registró.

---

## Datos locales de cada sede

Cada sede guarda sus datos en la carpeta indicada por `carpetaDatos` (por ejemplo `data/sedes/liberia/`), un archivo JSON por módulo: catálogo global, inventario, pedidos, transacciones, ventas y operaciones remotas ya procesadas.

- Al iniciar, la sede carga sus archivos y reconstruye sus estructuras, validando la consistencia. Si un archivo está corrupto, la sede **no arranca** y **no lo sobrescribe**.
- Tras cada cambio, el módulo correspondiente guarda su archivo. La escritura es segura: se escribe un archivo temporal y luego se reemplaza.
- Si es el primer arranque y no hay archivos, la sede carga un inventario inicial de demostración y sin pedidos ni ventas.
- Estos archivos **no se suben a Git** (`data/sedes/*/*.json` está en `.gitignore`).

---

## Flujo de trabajo con Git

- Ramas principales: `main` (versión estable) y `development` (avances).
- Cada tarea se desarrolla en su propia rama `feature/<modulo>-<descripcion>` y se integra por Pull Request a `development`.
- Cada Pull Request debe ser revisado por otra persona, compilar y pasar sus pruebas.
- Mensajes de commit con el formato `tipo: descripción corta`, con tipos `feat`, `fix`, `test`, `docs` y `refactor`.
  Ejemplo: `fix: liberación de reservas al cancelar pedido`.
- No se suben binarios ni datos locales de las sedes.
