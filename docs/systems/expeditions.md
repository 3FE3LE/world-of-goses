# Expediciones

## Qué es

Una expedición es un compromiso de la ciudad: personas reales salen, tardan
tiempo de mundo, se encuentran con algo, alcanzan un objetivo y **regresan**.
No es un temporizador que convierte tiempo en recursos, y no es una escena
aparte del mundo: la ciudad sigue avanzando mientras ocurre.

## Qué problema jugable resuelve

Es la mitad exterior del juego. Abre rutas, revela recursos, contacta
poblaciones, habilita territorio y produce las consecuencias personales
—heridas, experiencia, pérdida de carga— que la ciudad tiene que absorber.
El jugador la configura; no la pilota.

## Autoridad

| Concepto | Autoridad |
| --- | --- |
| Plan, equipo, suministro, postura, objetivo | `ExpeditionRequest` |
| Estado y fases | `Expedition` (`ExpeditionPhase`, `ExpeditionStatus`) |
| Avance del viaje | `Travel.PositionX`, derivado del reloj de mundo |
| Encuentro | `CombatSession` propiedad de `CityWorld` |
| Consecuencias por miembro | `ExpeditionConsequences` describe, `CombatExpeditionService` escribe |
| Descripción de una salida terminada | `ExpeditionResult` (diagnóstica, no persistida) |
| Reglas de oportunidad/ruta | `ResourceExpeditionRules` |
| Presentación del camino | `ExpeditionPathRenderer` + `ExpeditionPathComposition` + `ExpeditionPathCamera` |
| Vista | `ExpeditionLiveView`, `ExpeditionStage`, `ExpeditionRail` |

**Hay un solo sistema de expediciones, y sostiene tantos viajes como gente haya para
mandar.** No hay cerrojo de ciudad: lo que acota es el modelo de compromisos —quien está
fuera es un compromiso exclusivo, así que nadie va en dos partidas— y la reserva de la
oportunidad, así que dos partidas no pueden trabajar una misma fuente. El cerrojo que
había no añadía nada a ninguna de las dos, y en cuanto una salida profunda podía estar
fuera varias jornadas (`DEC-0034`, `DEC-0035`) significaba que la mitad exterior del juego
se apagaba durante días. Existió además un segundo sistema —dos encuentros, una
bifurcación y un resultado por miembro— que sólo alcanzaba el panel de depuración,
así que los números que un revisor leía los producía una orquestación que ningún
jugador podía tocar. La forma correcta de aquel modelo sobrevive y la orquestación
no: `ExpeditionMemberResult` describe lo que una salida le hizo a una persona,
`ExpeditionConsequences` lo deriva de la sesión que el mundo ya construyó, y
`CombatExpeditionService.ApplyResult` es quien lo escribe — el único que escribe
sobre un `Citizen`, que antes era verdad de nadie porque el mundo también escribía
salud por su cuenta.

**Andar cuesta, y se paga por estar fuera.** El cansancio y la experiencia de
Supervivencia se cobran por **persona-día fuera de la ciudad** (`DEC-0032`), leídos de
`MemberTicksAway`. Un día entero fuera cuesta exactamente el suelo de la condición: una
jornada a pie en el borde de lo que la ciudad conoce deja a alguien deshecho, y un recado
de media hora cuesta la veinteava parte. No es una unidad nueva — es la misma con la que
se cobra la ración, porque hambre, cansancio y lo que el camino enseña los paga la misma
cosa: estar ahí fuera.

El cansancio **no se acumula** entre salidas: el ciudadano guarda el factor de condición
resultante y no la fatiga que lo produjo, así que se ve al volver y desaparece la próxima
vez que algo lo derive. Es el mismo defecto que nombra la issue del factor de condición.

**Una pelea es una pelea, la mire alguien o no** (`DEC-0037`). No hay dos clases de
encuentro: cualquier grupo que se para a pelear abre una sesión de combate con el modelo
completo, y la ruta autoral conserva su papel narrativo sin conservar el privilegio
mecánico. Con ello desapareció el cargo plano por encuentro: **lo que la pelea dura es lo
que el camino cobra**, tick a tick, y la vuelta se desplaza exactamente eso.

Cada encuentro es una pelea **distinta**: las tiradas se siembran con la expedición y con
el tick en que el grupo se detuvo, así que un camino con tres reuniones no es una reunión
tres veces. La ruta autoral es la excepción y guarda la semilla con la que fue afinada: es
la primera pelea de la partida y está calibrada como lección.

Lo que la pelea le hace a la gente se cobra **cuando termina**, no al volver: antes sólo
sobrevivía la sesión de la última, así que las dos primeras de una salida de tres no le
costaban nada a nadie. La salud se expresa como **proporción de lo que el grupo tenía**, y
aplicar un resultado **nunca sube** la salud de nadie — curar es trabajo del refugio y
tiene su propio camino. Que la proporción venga del **resultado** de la pelea y no de la
salud que la pelea midió es deliberado y provisional: medido sobre 554 peleas, aplicar el
daño real deja a un fundador en cero en unas seis salidas, y de cero no se vuelve porque
nada restaura salud todavía. La economía de recuperación es #70 y #72, la muerte #69, y el
escalado del bestiario #43 — por eso el camino todavía enfrenta al enemigo suave de la
apertura.

Las heridas no se reportan por ahí: un contratiempo ya pasa por
`WoundRules.CanCityCarryWound`, que pregunta si la ciudad puede tratar una herida antes
de registrarla, y una segunda fuente sin ese guardián heriría a un fundador que nadie
puede cuidar. `ExpeditionRoute` y `ExpeditionRouteProfile` se conservan como
datos sin llamador: son la semilla del sistema de rutas con bifurcaciones.

**La puesta al día no aproxima la pelea.** El salto por lotes avanza el modelo real, un
paso por tick, y corta el lote donde la pelea termina — porque cómo acabó decide hacia
dónde camina el grupo con los ticks que quedan. Medido: tres días de puesta al día con un
grupo en el camino y dos peleas dentro se resuelven con el 99,9 % de los ticks por lotes.
Y una pelea guardada a medias se reconstruye replicando el mismo motor sobre los mismos
pasos, así que una partida rehecha desde el save llega al mismo sitio; una pelea ya
resuelta no se escribe, porque su resultado ya es el registro y replicarla después de que
su coste llegara al grupo la acabaría antes.

El panel de depuración **observa**: lee expediciones activas y las últimas
terminadas, y no despacha ni resuelve nada.

## Cadena de fases

```text
Outbound → Encounter → Objective → Returning  → Resolved
                     ↘ Retreating ────────────↗
```

La expedición no termina al alcanzar el objetivo: el regreso es parte del
contrato y puede encontrar enemigos, rutas modificadas, escasez, heridos y
pérdida de carga.

`Retreating` y `Returning` son los dos el camino de vuelta, y ninguno pasa al
otro: cuál de los dos es dice **por qué** el grupo dio la vuelta, no cuánto le
queda por andar.

## Distancia y tiempo son independientes

Son dos variables, y ninguna determina a la otra (`DEC-0025`).

- **La distancia es geometría.** El viaje entero es una sola posición en píxeles
  desde la ciudad: sube mientras el grupo se aleja, baja mientras vuelve, y no la
  mueve nada que no sea desplazamiento real. La distancia de ida es la distancia
  de retorno, porque en el giro el grupo ya está donde está. La posición **se
  lee** de ese estado; no se reconstruye desde el reloj, y por eso la vista
  detallada, el macro y una puesta al día offline responden lo mismo.
- **Las fases son lugares del camino.** Cada frontera se cruza andando hasta
  ella, no cumpliendo una fracción de la duración. Un grupo parado peleando no se
  acerca a la siguiente: el combate cuesta tiempo y **cero distancia**.
- **El tiempo es medición.** El grupo llega el tick en que se anda su último
  píxel. No hay ningún número escrito de antemano al que llegar, y no existe
  duración estimada de recorrido. El reloj de mundo sigue siendo la única
  autoridad que **termina** un viaje (`DEC-0023`); lo que ya no hace es decidirlo
  por adelantado.
- **Que la ida cueste 150 ticks no obliga a nada a la vuelta.** El mismo kilómetro
  andado dos veces puede costar tiempos completamente distintos, porque el coste
  pertenece al paso y a lo que pase en el camino.

No existe un evento de retorno que lleve al grupo a la ciudad: llega cuando
termina de andar.

## La comida se come por jornada, no por camino

Una ración es la comida de una persona durante una jornada. No es una duración ni,
sobre todo, una distancia: **los píxeles recorridos no deciden nada de lo que se
come**. La distancia decide el desplazamiento, el tiempo decide cuándo cambia la
jornada, y la jornada decide cuándo hay que comer (DEC-0034).

La frontera es la de la ciudad. En el mismo cruce en que amanece y cada residente
paga su Food (`Upkeep.FoodPerResidentPerDay`, `CityWorld.ApplyResidentFoodRation`),
el grupo que está fuera come una ración por miembro de lo que llevaba. Hay **una
sola boca**: quien está fuera no cuenta para la ración de la bodega, porque ya comió
donde estaba. La ubicación decide qué regla te da hambre y de qué despensa se
satisface; no crea un segundo consumo.

De ahí se siguen dos cosas que antes no se cumplían:

- **Salir no cuesta nada.** No hay requisito de llevar raciones. El grupo se lleva
  la comida que haya en la bodega hasta lo que puede cargar
  (`ExpeditionSupplyRules.JornadasCarriedPerMember`, provisional), y con la bodega
  vacía sale con las manos vacías. Que alguien pueda cruzar la puerta es un hecho
  sobre esa persona —disponible, sin herida, en condiciones—, nunca sobre el
  estante. El riesgo aparece en el camino.
- **Lo que no se come vuelve.** No vuelve: nunca salió. Las comidas se descuentan
  del hold una a una (`CityResourceLedger.ConsumeReserved`) y al terminar se libera
  el resto. Una salida que vuelve dentro de su jornada no le cuesta a la ciudad ni
  una unidad.

El juicio del escuadrón pasa a estar **en tiempo**, porque el tiempo es la unidad en
que se cobra la comida: *¿llego a casa antes de la primera jornada que no puedo
pagar?* Si no, da la vuelta y el motivo queda registrado
(`ExpeditionTurnaroundReason.SuppliesLow`). Sigue siendo el único giro que es un
juicio y no un límite.

**La postura de retirada es la política de ese juicio.** El colchón que el grupo se
reserva —ahora holgura de reloj— depende de las órdenes que lleva: quien tiene orden
de seguir tras un contratiempo se guarda la mitad del margen base, y quien tiene
orden de volver, el doble. Los dos valores son el margen base escalado, no dos
magnitudes nuevas: la relación es lo que dice algo. Y el colchón compra lo
imprevisto, que es justo lo que lo gasta: una pelea alarga el viaje, la jornada
cambia igual, y entonces se come. La orden del jugador no puede ganarle a eso; una
jornada que nadie puede pagar se registra contra el grupo
(`WorldEventKind.ExpeditionRationShortfall`, con su propio texto: los que no comieron no
son residentes y no están en casa) y lo manda de vuelta.

Lo que **todavía no** ocurre, y conviene decirlo: la noche no es aún un evento
sistémico (ni más encuentros, ni penalización por no dormir), y el hambre acumulada
no deja estado en el Citizen. Eso es la cadena de #72 y roza DEC-0011; el modelo deja
sitio para ambas sin rehacerse.

Y ya se mide: `EarlyGameMetrics` libra cada salida terminada —profundidad alcanzada,
motivo del giro, raciones comidas, recogido frente a entregado, fuentes abiertas
frente a fuentes gastadas— y `EarlyGameMetricsReport` lo imprime con los números
crudos detrás de cada proporción. Las cifras no viven aquí a propósito: se leen del
informe, que sale de una corrida real, y no de una frase que alguien copió a mano.
`ExpeditionDepthCalibrationTests` hace lo mismo con la profundidad y con lo que cada
ración compra de alcance.

## El objetivo es una condición, y no hay techo de distancia

Una salida contra una oportunidad material va a por **una cantidad**, no a un
punto: explora hasta tenerla, **por lejos que resulte estar**, y entonces vuelve.
La ruta autoral conserva su punto en el mapa, que es su motivo (`DEC-0022`).

No existe distancia máxima (`DEC-0028`). Lo que limita hasta dónde puede llegar
una expedición es la **supervivencia**, no un número de la implementación. La
distancia es una magnitud en la que el mundo va a crecer —aldea, región, otro
bioma— y el render ya está preparado: `ExpeditionPathChunkPool` recicla siete
chunks del ancho de una parcela alrededor de un foco y **ninguno se persiste**, así
que un camino largo cuesta lo que cuesta uno corto.

La profundidad se mide en **distancia de mundo** (`DeepDistancePx`, media jornada
de camino), no como fracción de la ruta: si no, una recadería corta y una marcha de
una semana serían «igual de profundas» en sus respectivos extremos y el peligro de
un camino dependería de su papeleo en vez de de dónde va.

Medido con estas cifras: una salida de madera pedida para 8 vuelve con **8 de 8**,
da la vuelta a unos 15.900 px y tarda unos 379 ticks. Con el techo que había antes
volvía con 5,17 y once de doce corridas volvían por agotar la ruta.

Lo que llega a la ciudad es **lo que se recogió**, acotado por lo que el grupo
puede cargar. No es una cantidad planificada escalada por cómo fue una pelea: un
grupo que vuelve antes trae menos porque recogió menos, y uno que no encontró lo
que buscaba trae lo que encontró. Ver `DEC-0026`.

## El camino no se anuncia

El recorrido de una salida de recolección se **tira**, tramo a tramo, desde la
semilla de la expedición y el índice del tramo. Un tramo puede tener un hallazgo,
un enemigo o nada, y *nada* es el caso más frecuente.

- **Peligro y recompensa crecen con la profundidad**, y ninguno llega a ser
  seguro. Un camino donde el hallazgo está garantizado es un botón de recursos
  con pasos intermedios; uno donde el peligro está garantizado es un peaje.
- **Un encuentro cuesta tiempo y cero distancia.** El grupo se para a pelear, y
  estar parado es exactamente lo que cuesta. Un combate que nadie mira también
  dura ticks de mundo: si se resolviera en el mismo tick, un camino peligroso
  sería igual de rápido que uno vacío.
- **Determinista**: el mismo tramo tiene siempre lo mismo, así que un save
  reabierto encuentra el camino que ya andaba y la puesta al día offline
  encuentra lo mismo que una sesión abierta, en el mismo orden.
- Los números viven en `ExpeditionExplorationConfig` y son **provisionales**. Lo
  que fija el diseño es la forma, no los valores.

### Una fuente tiene sitio

Lo que se encuentra caminando **se queda donde se encontró** (`ResourceOpportunity.DistancePx`),
y una salida enviada a esa fuente tiene que llegar hasta ahí: el camino más cerca no
tiene nada *para ese recado* (`ExpeditionObjective.FoundBeyondPx`). No es un techo —el
grupo sigue andando hasta tener su cantidad y sigue sin máximo—, es que la comarca
cercana no lo tiene.

Es lo único que hace la profundidad **observable** (`DEC-0035`, #81). Un objetivo acotado
sólo por una cantidad termina en torno a un décimo del eje sea cual sea el eje —cerca de
la ciudad el hallazgo es más probable, la bolsa se llena antes, y las dos cosas se
cancelan—, así que los extremos profundos de las tres curvas eran inalcanzables en la
práctica. Las dos fuentes con las que empieza la ciudad están a distancia cero, que es la
verdad: son el suelo junto a la puerta. La apertura no cambia.

Y el reconocimiento se vuelve acumulativo: la primera fuente que abre el camino queda a
la profundidad a la que se encontró, la salida que va a trabajarla gasta su camino allí
—donde la curva de descubrimiento es más empinada— y lo que encuentra queda más lejos
todavía. La frontera se empuja sola.

**Nunca se queda la ciudad sin ningún sitio al que ir** (`DEC-0031`). El grupo que gasta
la última fuente material vuelve sabiendo dónde hay otra: el suelo es explícito, no
probabilístico. **La profundidad compra la elección, no la supervivencia** — y ahora
compra más de la que compraba: medido sobre veinte semillas, las fuentes abiertas por
salida pasaron de 0,675 a 1,014 y los sitios disponibles al despachar de 1,49 a 2,88,
contra un tope de cuatro. Que eso sea demasiada elección es una decisión de balance, y se
lee del informe (`MeasureHowManySortiesACityGets`), no de esta frase.

No es un respawn: nada repone una fuente gastada; el suelo **revela** otra, tan
agotable como la que sustituye y con su propio viaje que pagar, y la crónica la registra
como el descubrimiento que es.

El tope de fuentes disponibles cuenta sólo las **materiales**. La ruta autoral es un
hito de historia que espera disponible hasta que se camine, así que contarla gastaba un
cuarto del reconocimiento de la ciudad en algo que el reconocimiento no puede sustituir.

Fuera del modelo inicial, explícitamente: que los enemigos aprendan recorridos,
que su aparición reaccione al comportamiento del jugador, o que algo recuerde
dónde estuvo una expedición.

Una ruta cuyo objetivo sigue siendo un punto del mapa —la autoral— conserva el modelo
donde ida y vuelta cubren la misma distancia por construcción.

## Un solo reloj

Existe **un** reloj de mundo. Ciudad, viaje y combate avanzan sobre esa misma
línea temporal, en paralelo.

- El mundo no se puede pausar. Las velocidades globales son `1x`, `2x` y `4x`.
- Abrir o cerrar `ExpeditionLiveView` es un cambio de presentación: no crea
  una segunda simulación, no pausa nada y conserva la velocidad seleccionada.
- Un menú o modal puede capturar input y cubrir la escena, pero nunca congela
  el dominio.
- La progresión offline usa el mismo reloj y las mismas transiciones de
  dominio; no existe un reloj expedicionario separado.

## Gramática espacial

Ciudad y expedición comparten **la misma gramática de bandas de profundidad**:
una proyección 2D que simula perspectiva pseudo-3D con bandas trapezoidales no
uniformes. No es 2.5D ni 3D. El contrato completo, con sus invariantes
registradas, está en
[`../engineering/architecture.md`](../engineering/architecture.md) §10.

Lo que importa a nivel de sistema:

- **Comparten vocabulario, no instancias.** `MacroStreetRenderer` sigue siendo
  urbano; `ExpeditionPathRenderer` no sabe qué es un solar, un edificio, la
  navegación ni el territorio. Ninguno recibe un booleano de configuración del
  tipo `isExpedition`.
- **El gameplay es 1D.** `Travel.PositionX` durante el viaje y
  `Combatant.PositionX` durante el encuentro son las únicas posiciones
  autoritativas. La profundidad visual es estado de presentación.
- **El scroll del mundo es derivado.** El desplazamiento del camino y el
  parallax por capas son funciones de esas posiciones; nunca se persiste un
  offset paralelo ni se conduce con un reloj propio.
- **El camino es visualmente infinito por reciclado.** Un anillo acotado de
  chunks (`ExpeditionPathChunkPool`: 7 chunks de 256 unidades, con el foco en
  el central) se recicla al desplazarse, de modo que la memoria queda acotada
  y **ningún chunk entra en persistencia**.
- **La party mantiene un foco estable.** Durante el viaje el grupo se queda
  cerca de un punto focal de la banda jugable y es el mundo el que se
  desplaza bajo él.
- **Viaje y encuentro ocurren sobre el mismo stage.** No hay campo de batalla
  lateral ni stage de reserva; la única diferencia entre viaje y encuentro es
  la política de cámara (`FollowTravel` frente a `FrameEncounter`).
- **Una sola banda jugable, y los consumidores la preguntan.** Terreno, party,
  enemigos, objetivo y decorado resuelven su fila a través del renderer. Se
  derivó dos veces una vez, y el resultado fue un camino en el horizonte con la
  party caminando al lado.

El decorado por bioma y el parallax son presentación derivada del mismo offset:
no crean estado mecánico nuevo.


**El camino dibuja la ciudad en su extremo.** A distancia cero está el borde del
asentamiento: dos postes con un dintel encima —la puerta— y un muro que corre hacia
dentro. Está anclado al cero del mundo, el mismo del que la party sale y al que vuelve, así
que es un **lugar** y no un decorado que sigue a la cámara: salir lo desplaza a la
izquierda hasta perderlo de vista, y volver lo trae exactamente a donde estaba. Llegar es un
hecho visual y no sólo que la barra se acabe.

No es una excepción al recorrido. La puerta **no posee chunk**, por el mismo motivo que la
silueta lejana no lo posee: el reciclador trabaja con tramos de camino intercambiables y
éste es el único que no lo es. Y se planta en la fila trasera como el resto del decorado, así
que el grupo camina por delante de ella.

Al otro lado de la puerta no hay nada dibujado a propósito: el mundo a distancia positiva es
el mundo al que la party va, y poner muro ahí diría que la ciudad los rodea.

Sigue siendo **geometría de relleno, no arte**: rectángulos en la misma idiom que las
siluetas del horizonte, pendientes de un sprite propio.

## Preparación

El jugador configura miembros, formación, posiciones, roles, habilidades
automáticas, prioridades, equipo, suministros, retirada, protección de heridos
y objetivo.

**Hay una sola acción de salida, y se lee en el orden en que se trabaja:**
equipo → objetivo → políticas → `Explorar`. No existe un menú de destinos, y
tampoco una ruta ni un botón aparte para lo que conceptualmente es la misma
caminata: cuando la historia es la dueña del próximo viaje, el objetivo se
**lee** en el mismo sitio donde se escribe el resto de la partida. El primer
viaje de una ciudad es el rastro del espíritu; superado, la exploración es
ordinaria.

- El objetivo configurable dice **qué** y **cuánta**. El resumen se recalcula
  con la cantidad, y la cantidad está acotada por lo que la fuente tiene y por
  el hueco de la bodega (#85 es dueño de esa segunda cota).
- Una salida material que la ciudad no puede andar **sigue en la lista**, con su
  motivo: «lo que conocíamos está tomado o agotado» es una frase distinta de «eso
  no existe aquí», y la primera es la lección — andar más lejos es lo que
  encuentra más (`DEC-0029`).
- La superficie de **políticas** es el bloque donde vive la postura de retirada,
  y dice cuántas raciones cargará la partida. Elegir las raciones todavía no es
  del jugador: `ExpeditionSupplyRules.RationsToCarry` las deriva del tamaño del
  grupo, y la pregunta de si esa palanca se abre vive en #68 y #72.

- Quien puede salir es una cuestión de **disponibilidad, no de identidad**: una
  herida, un compromiso ya debido o sus constantes (`DEC-0037`). Exigir el rol de
  héroe para andar era el privilegio que #90 eliminó. No existe un segundo tipo de
  trabajador expedicionario anónimo.
- La superficie de preparación **muestra los cuatro slots**, y los muestra donde el jugador
  decide: en el menú de despacho, no sólo en la vista de la expedición ya en marcha. Un
  slot ocupado se vacía pulsándolo; el roster de abajo es de donde se elige a quién poner y
  dónde se lee por qué alguien no puede ir. Los dos no se solapan: quien ya va no aparece en
  la lista, porque tener dos controles para la misma persona que hacen lo contrario es peor
  que no tener ninguno.
- La vanguardia futura admite como máximo **cuatro `Citizen`**. La superficie
  muestra cuatro slots; el primer Spirit Trail es Founder-only y los slots 2–4
  se ven bloqueados, para enseñar la capacidad sin inventar miembros.
  `ExpeditionRequest.MaxTeamSize` sigue aceptando 1–2 miembros: es estado de
  implementación, no el contrato objetivo.
- La superficie de habilidades muestra cuatro octágonos. Sólo
  `expedition_skill_1` está conectada; `expedition_skill_2`–`4` son no-ops
  legales y bloqueadas. Cada octágono conserva sus ocho lados porque cada lado
  alojará un Trait; esa reserva geométrica no autoriza a implementar Traits.
- `RETIRADA` está presente y deshabilitada.

## Combate

No hay control directo de movimiento. El resultado depende de equipo,
competencias, linaje, experiencia, formación, salud, recursos, decisiones y
entorno, y es determinista a partir de una semilla y del estado persistido.

- **Basic Attack es automática** y no ocupa un input de habilidad.
- **El desplazamiento es automático.** Un combatiente avanza sólo hasta entrar
  en su `AttackRange` y, una vez puede atacar, no retrocede para conservar
  rango: **un combatiente a distancia no kitea**.
- **Knockback** puede desplazar a un combatiente ya en rango, pero **sólo lo
  produce un golpe que aplica `Knockdown`**: es la consecuencia de una expresión
  física, no de cualquier impacto. `Stability` reduce ese desplazamiento,
  `Impulse` puede aumentarlo y la proporción física del golpe lo escala. El
  empujón menor de un impacto sólido es una reacción de impacto de presentación
  y no toca el dominio. Ver
  [`statistics-and-combat.md`](statistics-and-combat.md) §2.3. Los coeficientes
  son provisionales y viven en `CombatBalanceConfig`, en dominio determinista,
  nunca en la animación.
- **Un golpe puede fallar.** El objetivo tira su evasión —mezclada por la
  proporción física de la técnica— y un golpe evadido no ocurre: no critica, no
  se mitiga, no aplica expresión y no desplaza.
- **Una expresión física puede ser rechazada.** `ControlPower` del atacante
  contra `ControlResistance` del objetivo. Nunca es seguro y nunca es
  imposible. Ver [`statistics-and-combat.md`](statistics-and-combat.md) §8.4.
- El motor no depende de nodos, escenas, animaciones ni frame rate:
  `CombatDebugPanel` y `ExpeditionLiveView` **observan** la misma sesión sin
  poseerla.
- La sesión activa persiste su paso lógico y el historial reproducible de
  comandos AUTO/manual, así que un save a mitad de encuentro se reanuda sin
  volver a tirar el resultado.

No forman parte del combate actual: Traits, Chains, carroza, la acción en
`SPACE`, formación avanzada y Skills 2–4 funcionales. La profundidad de
técnicas, crítico, penetración y resistencias está trazada en
[#38](https://github.com/3FE3LE/world-of-goses/issues/38) y el escalado de
bestiario en [#43](https://github.com/3FE3LE/world-of-goses/issues/43).

## El primer Spirit Trail

Es la primera expedición de la partida y la que enseña el pilar completo,
dentro de los primeros cinco minutos aproximados de gameplay:

```text
onboarding astral → primera noche → amanecer / SpiritDeparted
→ Spirit Trail disponible → primera expedición del Founder
→ primer encuentro visual → continuación hacia el objetivo → regreso
```

Contrato de `ResourceOpportunityKind.SpiritTrailSearch`:

- Se desbloquea cuando `WorldEventKind.SpiritDeparted` está en la crónica, es
  decir cuando la primera noche concluyó. **Está exento** del gate
  Campfire + Cache que sí conservan las salidas materiales de recursos.
- Dura aproximadamente **cuatro horas de mundo** y **no consume Food** por
  existir: una ruta larga no es lo mismo que una ruta caza.
- Su resultado es `Discovery`, no un recurso material. La recompensa material
  definitiva permanece abierta y no debe inventarse una conversión provisional
  para llenar ese vacío. En particular ya no representa `1 Food → Wood`.
- Dispara su encuentro tras media hora de mundo, continúa hasta una traza
  física del espíritu y regresa visiblemente a la ciudad.
- Es Founder-only.
- Lleva un suelo estadístico de tutorial que es **propiedad de la ruta, no de
  la party**: protege al fundador tanto si llega armado como si no.

### Vivacidad del progreso

Un fracaso en esa primera salida sólo registra una herida persistente si la
ciudad ya puede tratarla: un refugio completado más el coste del tratamiento en
Food no reservada (`WoundRules.CanCityCarryWound`). El Spirit Trail regresa
antes de que exista cualquiera de las dos cosas, así que la regla ordinaria
dejaba al único fundador herido, indisponible para recolectar, construir y
salir, y sin forma de alcanzar el refugio ni la comida que el tratamiento
necesita. El fracaso sigue costando tiempo, salud, condición y recompensa. En
cuanto la ciudad está equipada, todas las reglas ordinarias vuelven a aplicar,
coste de tratamiento incluido.

## Oportunidades materiales

Campfire + Cache habilitan una oportunidad finita de Food y una de Wood. El
despacho reserva atómicamente la oportunidad, el suministro y la capacidad de
retorno acotada; la cancelación o la retirada las liberan y un objetivo
completado las agota. Repetirlas indefinidamente no puede sostener el
crecimiento: más fuentes exigen reconocimiento, seguridad de ruta o acceso
territorial.

**La oportunidad no es un menú: es el mapa.** Hay una sola acción de salida, y el
objetivo es un campo suyo. El jugador nombra *qué* va a buscar la partida y
*cuánto*; el mundo resuelve *dónde* está — `ResourceExpeditionRules.NearestWorkable`
devuelve la fuente conocida más cercana que aún se pueda trabajar, y rompe los
empates por id para que la misma ciudad, con la misma pregunta, no cambie de
respuesta al recargar. Un encargo de algo que la ciudad nunca ha encontrado
responde `NoKnownSource` y no manda a nadie. Elegir destino nunca fue la decisión
que parecía: la ruta de despacho validaba todos los campos de la petición contra
la tabla, así que la cantidad era la fila y la profundidad era la fuente.

La cantidad que el jugador escribe es el techo de todo lo que la salida puede
traer: los peldaños de consuelo y la bolsa se recortan al encargo, porque una
partida enviada por tres no vuelve con seis ni carga sitio para ocho. La distancia
de la fuente sigue siendo el `FoundBeyondPx` del objetivo — sin eso el encargo se
completaría en la puerta y la profundidad dejaría de ser observable (`DEC-0035`,
#81).

Toda oportunidad tiene identidad de ruta o celda, reserva restante, ventana de
disponibilidad y requisito de acceso, y todo eso se persiste. Un objetivo sin
esas propiedades es un botón de recursos disfrazado.

**El reconocimiento es la puerta que ya existe.** Un tramo de camino puede tener
un **descubrimiento**, con probabilidad creciente por profundidad, y entonces la
ciudad gana una fuente nueva —finita como todas— que aparece en la crónica. Una
fuente agotada **nunca se repone**: lo que hace crecer no es esperar, es andar más
lejos, y andar más lejos cuesta distancia, suministro y peligro. Es lo que impide
que el pilar se ejecute dos veces y se apague, y lo que impide a la vez que sea una
granja. Hay un tope de fuentes disponibles a la vez, que es una cota contra una
marcha afortunada y no un objetivo. Ver `DEC-0029`.

Un descubrimiento revela **otra instancia de un recurso que la ciudad ya sabe
trabajar**, no un tipo nuevo. La variedad por profundidad —lo común cerca, lo raro
lejos— necesita carga multi-recurso y queda pendiente.

## Derrota y equipo

Los habitantes vivos regresan sin equipo y con sus heridas; la ciudad debe
tratarlos. El equipo se fabrica en la ciudad, tiene calidad según planos,
materiales y producción, y puede perderse. La carga sólo regresa si el grupo
logra transportarla.

## Cómo se manifiesta para el jugador

- **`ExpeditionRail`**, persistente a la derecha, proyecta fase, miembros y
  suministro de las expediciones activas, más las cuatro entradas significativas
  más recientes de la crónica. No muestra cola porque no existe cola.
  Lo primero que muestra es **lo que el jugador decidió**: la cantidad que la
  party salió a buscar (`3 de 8`) y la profundidad a la que está. El progreso de
  la barra es el objetivo, no el reloj — con tiempo transcurrido sobre tiempo
  estimado, una expedición retrasada llegaba al 100 % mientras el grupo seguía
  plantado en una pelea. La hora de vuelta va última y marcada como estimación
  (`~2 h`), porque es el único número ahí que no promete nada.
- **`ExpeditionLiveView`** ocupa la pantalla cuando el jugador elige `VER`
  sobre una expedición activa: oculta el macro, ambos resúmenes laterales y los
  docks sin liberarlos, y conserva la barra de estado global. Proyecta ruta,
  miembros reales, salud/stamina, posiciones, HP y feedback de
  ataque/skill/impacto/knockback reutilizando `CombatantView`.
- **`ExpeditionPanel`** conserva la planificación y el despacho.
- **`ExpeditionSummaryPanel`** cuenta la salida **al volver**, que es lo único que un
  jugador puede hacer con una expedición que no pilotó: entenderla. Dice por qué está en
  casa (con lo que fue a buscar, con menos, o porque la comida no habría alcanzado), lo
  que trajo frente a lo que recogió, el terreno andado, y **el tiempo con sus causas en
  el orden en que pasaron**: estimado al partir, cada cosa que lo movió, y lo que tardó
  con su diferencia firmada.

  Dos reglas lo gobiernan. La vista **no calcula ni deduce**: los tiempos, los eventos y
  la diferencia salen de `ExpeditionSummarySnapshot`, que lee el registro que el dominio
  escribió mientras el grupo andaba, así que el resumen no puede contar una historia que
  el viaje no tuvo. Y **la cuenta cuadra**: lo que los eventos cuestan más lo que costó
  la búsqueda es exactamente la diferencia contra la estimación — medido en una salida
  real, dos encuentros explicaban dieciséis minutos de un retraso de noventa y dos, y una
  lista que sólo los enseñara dejaría al lector haciendo una suma que no sale.

  Es el relato de una sesión y no un registro restaurable: la descripción de una salida
  terminada no se persiste a propósito (`CityWorld.RecordExpeditionResult`), así que una
  ciudad reabierta no tiene resumen que mostrar. `ExpeditionSummarySnapshotTests` lo fija,
  para que el día que tenga que sobrevivir sea una decisión y no una sorpresa.
- Los sprites de expedición son los más detallados del juego; hoy siguen siendo
  provisionales.

## Territorio

Una expedición aumenta conocimiento, seguridad y acceso. Al completarse, el
trabajo civil puede operar por rutas seguras sin representación expedicionaria
detallada. Una ciudad nueva expone tres parcelas horizontales disponibles y
**no** renderiza frontera bloqueada ni selecciona objetivo territorial: el
borde del terrario y la adquisición causal del sobre objetivo se diseñan en
[#35](https://github.com/3FE3LE/world-of-goses/issues/35). Los registros de
parcela de saves antiguos se conservan.

## Inspiración

La referencia estructural para la legibilidad del combate automático dentro de
una franja persistente es *Taskbar Hero*. Aplica a la legibilidad, no al tipo
de stage, y no se copian assets, interfaz, personajes, nombres ni contenido.

## Animaciones prioritarias

```text
idle · walk · run · attack_basic · skill · support · heal
hit · injured · downed · carry · teleport · victory · retreat
```
