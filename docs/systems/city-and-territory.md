# Ciudad, territorio y crecimiento

## Vista macro

La pantalla principal muestra parcelas, edificios, caminos, rutas, recursos,
zonas bloqueadas, infraestructura y actividad urbana desde una perspectiva
ortogonal elevada. La cuadrícula y las siluetas se leen de frente y desde
arriba; la dirección pseudoisométrica (proyección diagonal) queda descartada
para preservar claridad, coste de producción de assets y compatibilidad con
parcelas desbloqueables. Esto no excluye la perspectiva pseudo-3D por calles
descrita abajo: es una vista frontal con escala por profundidad (estilo
juegos de carreras Atari), no una proyección isométrica/diagonal.

Los habitantes macro son representaciones de 4 a 8 píxeles. Comunican tránsito y vida, pero no representan uno a uno toda la población ni ejecutan simulación completa.

### Mundo macro caminable

La vista macro es un mundo caminable con cámara, no un lienzo fijo, con una
perspectiva pseudo-3D por calles (ver
`../presentation/visual-language.md`, "Ciudad macro (perspectiva por
calles)"): los elementos más lejos (arriba en pantalla) se ven más pequeños y
angostos; los más cerca (abajo), más grandes y anchos, al estilo de las
pistas de carreras Atari. La ciudad se organiza en calles — filas discretas
de profundidad, distintas del corredor de navegación de 2 tiles descrito en
`frontage-and-corridors.md` (ver la desambiguación en el doc visual). Avanzar/retroceder en
profundidad es una transición escalonada entre calles adyacentes, con una
animación breve y cuantizada, nunca un scroll continuo; el desplazamiento
horizontal dentro de una calle es cuantizado pero medianamente libre.

**Seleccionar un ciudadano** (con `CitizenId` real) es independiente de la
cámara: sirve para ver su info y delegarlo a una zona/asignación, y no mueve
la cámara por sí solo. La **cámara libre** (pan/zoom) sigue disponible en todo
momento, haya o no un ciudadano seleccionado — en la ciudad macro, ese paneo
libre es él mismo cuantizado/escalonado por calle, no un arrastre continuo.

Se puede elegir a más de una persona a la vez, y la orden sale una vez por
elegida. El sistema —las dos superficies desde las que se elige, el gesto
aditivo y por qué la elección sobrevive a un clic en el suelo— está en
[`citizens.md`](citizens.md) → «Elegir quién, y después qué».

**Cámara-sigue** es un modo aparte que el jugador activa explícitamente (un
toggle) sobre el ciudadano ya seleccionado. Es una función de observación, no
de control: el ciudadano sigue moviéndose por su propia agenda/asignación
(delegación), el jugador solo decide a quién mirar, y puede desactivar el
seguimiento en cualquier momento para volver a pan/zoom libre. No aplica a los
puntos macro genéricos de 4-8 píxeles, solo a un ciudadano explícitamente
seleccionado y con seguimiento activado.

La selección de parcelas y edificios por clic se mantiene igual; ahora ocurre
dentro de un mundo con cámara en vez de sobre una vista estática. Ver
"Profundidad y desniveles" en `../presentation/visual-language.md` para la
mecánica visual y `../engineering/architecture.md` §9-§10 para la arquitectura
técnica.

## Escenas detalladas de edificios

Seleccionar una mina, granja, hospital o taller abre una estancia visual propia.

Ejemplo:

```text
Trabajadores asignados: 18
Capacidad visual: 4
Trabajadores visibles: 4
Trabajando dentro: 14
```

Cada trabajador visible corresponde a un `CitizenId` real. Al reasignarlo, abandona visualmente la escena y cambia su asignación lógica.

## Parcelas

Una parcela puede contener:

- Terreno.
- Recursos.
- Fertilidad.
- Agua.
- Amenazas.
- Ruinas.
- Poblaciones.
- Infraestructura.
- Estado de exploración.
- Estado de seguridad.
- Conexiones.
- Uso actual.

Una parcela aporta territorio a filas urbanas de profundidad fija, pero no se
subdivide de manera autoritativa en nueve solares rígidos. La unidad mínima de
reserva es una columna de frente por tres tiles de profundidad. Una construcción
normal reserva entre tres y seis columnas contiguas dentro de una misma fila.

La geometría lógica admite medios tiles dentro de la reserva para separar el
área territorial de la huella sólida. Los clearances de obstáculos adyacentes
pueden combinarse en callejones y caminos. Una construcción reserva su intervalo
completo, pero una unidad de recurso ocupa solo una celda de frente explícita:
varios árboles, alimentos, ramas, fibras o piedras pueden compartir parcela y
fila. Las celdas restantes siguen disponibles para construir; navegación solo
bloquea la huella sólida de cada obstáculo.
Las reglas completas viven en
[`frontage-and-corridors.md`](frontage-and-corridors.md).

**Lo que crece vuelve a crecer; lo que se tala o se recoge, no** (`DEC-0030`). En un
límite lento, la comida silvestre, la fibra vegetal y las ramas regresan a las
unidades de las que se sacaron, hasta la reserva que el mundo sembró y nunca más allá.
La madera de un árbol maduro y la piedra que alguien se llevó no vuelven. Es lo que
cualquiera esperaría de la cosa misma: un arbusto rebrota, un árbol talado no.

Es un **suelo de recuperación, no una renta**. Una unidad recrecida es un sitio al que
un ciudadano puede volver a caminar para recolectar; nada llega al almacén sin la
caminata y el trabajo, así que esperar nunca es mejor plan que ir a algún sitio. Lo
que elimina es un estado alcanzable en la apertura sin haber hecho nada mal salvo
perder una expedición: sin comida, sin suministros, sin poder despachar, sin comida.

No toca la finitud del exterior. Una **oportunidad** de expedición sigue siendo
finita y sigue quedándose gastada (`DEC-0029`); lo que sostiene a una ciudad que crece
sigue siendo andar más lejos. Las bayas junto al muro mantienen vivo a un fundador
solo; no construyen nada.


### Recolectar es una actividad

Recolectar tiene **duración**. La orden se acepta al darla, el grupo camina, y al
llegar empieza un trabajo que avanza con el reloj de mundo; el recurso deja el suelo y
llega al almacén **sólo al completarse**. Antes era instantáneo y vivía en la vista: la
llegada y la recolección ocurrían en el mismo tick, con la cantidad escrita en el sitio
de la llamada, así que construir y recolectar se leían como cosas de distinta
naturaleza y la culpa del coste parecía del desplazamiento.

Es la otra mitad de `Movimiento → Llegada → Actividad`: el desplazamiento no sabe qué
actividad viene después, y la duración pertenece a la actividad.

- **Es estado de mundo, no de vista.** `GatheringTask` se persiste, así que cerrar el
  juego a mitad de una recolección no la pierde y una puesta al día offline la termina
  igual que una sesión abierta — el lote se detiene en el tick en que acaba.
- **El compromiso es exclusivo.** `CitizenCommitmentKind.Gathering` entra por el mismo
  modelo que el trabajo y la construcción: un ciudadano hace una cosa a la vez, y
  recolectar no es un hueco entre dos.
- **La ciudad lo cuenta como trabajo** (`CitizenRoutineActivity.Gathering`). Dejarlo
  fuera de la cuenta hacía que recolectar pareciese gratis al lado de un turno.
- **Se ve**: una barra sobre la cabeza de quien trabaja, la misma lectura que la barra
  de una obra.
- La cantidad que llega es **consecuencia del trabajo hecho**, no un número elegido por
  quien pidió la orden.

El ritmo vive en `GatheringRules` y es provisional.

### Apertura territorial acotada

Una ciudad nueva comienza con tres parcelas disponibles dispuestas a lo ancho.
No se proyecta una parcela desbloqueable ni una máscara oscura sobre terreno
vacío mientras el sistema de expansión esté sin definir. Esta apertura acotada
debe leerse como un terrario digital finito, no como un fragmento arbitrario de
un mapa infinito.

La dirección visual candidata para el borde futuro es un límite físico
autoral —por ejemplo, bosque denso o un borde natural equivalente— que explique
por qué el espacio termina. El sobre territorial objetivo queda acotado a ocho
filas por nueve columnas de parcelas, conservando una columna central. No se
muestra completo a la vez: la perspectiva mantiene una ventana móvil de unas
cuatro filas de parcelas. Este máximo visual no desbloquea gratis las 72
parcelas ni define todavía su adquisición causal. Los saves antiguos conservan
sus parcelas; la expansión sigue suspendida hasta diseñar cómo se obtiene cada
parte del sobre.

Estados sugeridos:

```text
Desconocida
Reconocida
En exploración
Amenaza identificada
Ruta parcial
Ruta segura
Disponible
En explotación
Preservada
Urbanizada
Degradada
Restaurada
```

## Expansión

Una región puede requerir varias expediciones.

Al completarlas:

- Se establece acceso.
- Se revelan recursos.
- Se desbloquean usos.
- Se habilita producción o construcción.
- Puede comenzar la transformación ecológica.

## Ejes de crecimiento

La ciudad no tiene un único nivel.

### Antigüedad e historia

Tiempo, generaciones, acontecimientos, desastres, reformas y obras históricas.

### Desarrollo cultural

Instituciones, artes, educación, identidades, integración de linajes y prestigio profesional.

### Desarrollo político

Administración, representación, leyes, derechos, corrupción y estabilidad.

### Desarrollo económico

Producción, transformación, comercio, reservas, distribución y desigualdad.

### Desarrollo geográfico

Parcelas conocidas, rutas, territorio, infraestructura, fronteras y acceso a biomas.

### Complejidad demográfica

Población, linajes, edades, profesiones, migración y dependencia.

### Cobertura profesional

Cantidad, redundancia, maestros, aprendices, sustitución e instituciones.

### Longevidad y bienestar

Esperanza de vida, recuperación, salud, seguridad, nutrición, vivienda y calidad laboral.

## Edificios

No se desbloquean solo por nivel. Requieren conocimiento, planos, política, materiales, profesionales, territorio, infraestructura y demanda.

## Apariencia cultural

La arquitectura final depende de:

```text
Linaje fundador
+ población actual
+ recursos locales
+ tecnologías
+ políticas
+ orientación ambiental
+ historia
```
