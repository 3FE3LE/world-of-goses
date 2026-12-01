# Changelog

Narrative history of what the connected game gained, lost or reshaped, one
entry per increment. It answers *how we got here*; three neighbours answer
other questions and must not be duplicated into this file:

- **GitHub Issues** — what is still to be done. `gh issue list`.
- `docs/` — what each system is and what rules bind it.
- `docs/session-state/STATE.txt` — the generated, machine-measured baseline of
  the session in progress.

**Contract.** Every session that produces a commit adds or extends the entry
for its increment, in the same commit. An entry states what a player can now
do that they could not before, the schema range it crossed, and the measured
baseline — not a list of touched files, `git log` already owns.

---

## La vista de un edificio vuelve a caber en la pantalla

**2026-11-30** · presentación · esquema sin cambios · 2021 tests en verde, capturas del Refugio a 1280×720 y 1920×1080

La vista de un edificio se salía unos 190 px por la derecha: el panel medía 460 px y su
contenido necesitaba 840, así que la columna de información y el botón «Volver a la
ciudad» quedaban fuera de la pantalla. Ahora el panel mide lo que sus dos columnas
siempre necesitaron, sin encoger nada, y el arreglo alcanza a todo edificio que use el
inspector (#101).

El Refugio reparte su columna en tres tarjetas —residentes, almacén y herramienta— y el
hacha primitiva se fabrica desde una línea que pone la receta junto a la acción, sacada
de la regla y no escrita a mano; si falta un material, el motivo ocupa ese sitio en vez de
esconderse en una ventana emergente. Las capturas de antes y después quedan en
`docs/engineering/visual-evidence/2026-11-30-shelter-101/`.

---

## Salir de la ciudad deja consecuencias en lo que quedaba a medias

**2026-11-30** · ciudadanos y ciudad · esquema sin cambios (nuevo tipo de evento `GatheringAbandoned`, aditivo) · 2021 tests en verde

Quien sale de expedición con una recolección en curso la deja: se cancela, el trabajo
hecho se pierde y la crónica lo cuenta. Una obra, en cambio, espera a su constructor:
conserva su plaza, no avanza con él fuera y lo recupera al volver. El puesto en un
edificio sobrevive a la expedición como hasta ahora. Una recolección sin nadie a cargo
ya no puede terminarse sola (#92).

Se cierran además cuatro caminos por los que alguien de expedición aparecía en casa o
en su puesto a mitad del viaje: un trayecto en curso al salir, la obra terminada en su
ausencia, el jugador quitándolo de la obra o el puesto, y cada amanecer, que lo ponía en
casa y le daba de comer de la despensa. Vivo y offline llegan al mismo resultado.

---

## El aldeano vuelve a su tamaño, y el estándar de arte queda cerrado

**2026-11-30** · presentación · esquema sin cambios · 2013 tests en verde, captura del macro a 1280×720 y 1920×1080

Dibujar a los ciudadanos LPC a escala 1 duplicó su tamaño en el mundo, así que se
revierte: el macro vuelve a dibujarlos a 0,5, con la misma área de clic y la misma marca
de selección que antes. Se conservan las celdas de 64 × 64 sin el margen vacío de 128
—sus píxeles no cambiaron—, así que el aldeano se ve exactamente como antes.

El estándar queda cerrado en DEC-0042: casilla de 32 × 32 a densidad 1:1, con el suelo de
Eirune como único conjunto ya adaptado; los ciudadanos LPC son la excepción documentada
mientras LPC sea su origen; Kenney se conserva como placeholder; construcciones y demás
elementos se adaptan poco a poco. La casa básica cumple la densidad pero su puerta sigue
medida contra una figura de 46 px y queda pendiente en #104.

---

## Recolectar de noche ya no rompe el panel de construcción

**2026-11-30** · corrección · esquema sin cambios · 2013 tests en verde

Desde que recolectar pasó a ser una actividad con duración (#75, agosto), un ciudadano
recolectando no tenía motivo de disponibilidad: cada vez que el descanso nocturno
cambiaba un edificio, el panel de construcción fallaba al refrescarse y se quedaba
desactualizado. Una partida larga lo registró 222 veces. Ahora el ciudadano aparece como
«Recolectando» en los paneles de asignación, construcción y expedición —antes, donde no
fallaba, salía como disponible—, y un test recorre todos los compromisos para que uno
nuevo no pueda llegar sin motivo.

---

## Una sola densidad de píxel: el aldeano a su tamaño real

**2026-11-30** · presentación y herramientas de arte · esquema sin cambios · 2006 tests en verde, capturas del macro a 1280×720 y 1920×1080

Todo el arte del mundo se dibuja ahora a densidad 1:1: un píxel fuente es un píxel del
render base, antes del zoom y la perspectiva. El aldeano era la excepción —su celda LPC
de 64 se rellenaba hasta 128 y el macro la reducía a la mitad—, así que junto a la casa,
dibujada a 1:1, parecía de la mitad de alto que su puerta. Ahora el generador escribe la
celda LPC nativa de 64 × 64 tal cual y el macro la dibuja a escala 1: el aldeano mide
unos 46 px y entra por la puerta de su casa. Los 78 208 fotogramas de los 16 cuerpos y
las 192 variantes de apariencia son idénticos píxel a píxel a la celda anterior; sólo
desaparece el margen vacío.

La casa básica queda más baja (planta de 52 px, tejado a 0,45) y gana dos ventanas que
se adaptan al ancho de su fachada.

El estándar y la distinción entre densidad, dimensiones, tamaño visual y escala de
render quedan en `art-pipeline.md` §3.1; `asset-inventory.md` mide qué assets aún no lo
cumplen: el suelo y los objetos de Kenney (media densidad, GitHub #109) y los
placeholders de cantera y granja (#104). Ninguno se ha borrado ni sustituido.

---

## La casa tiene volumen y cambia de ángulo con la cámara

**2026-11-30** · presentación y herramientas de arte · esquema sin cambios · 2004 tests en verde, captura del macro a 1280×720 y 1920×1080

La casa básica deja de ser un sprite plano. El macro la dibuja por rebanadas de
profundidad, cada una proyectada con la misma función que el suelo: al panear, la casa
enseña el costado que mira al centro de la pantalla, paso a paso y sin saltos entre
imágenes, y su tejado sigue la inclinación del suelo en cualquier calle. Como suelo y
edificio comparten la proyección, no pueden discrepar. La casa mide ahora la parte sólida
de su huella (64 × 64 de un lote de 96, con los márgenes laterales y el acceso frontal
libres) y la fachada se planta detrás de ese acceso; el área de clic y las anclas leen
sólo la fachada, así que no se mueven al panear (GitHub #104, DEC-0041).

Todo eso sale de cuatro imágenes planas —fachada, costado, tejado y trasera— en
`art/source/buildings/home.pxo`. Retocarlas en Pixelorama retoca todos los ángulos.
`tools/New-StructureViews.ps1` escribe su primera versión con las reglas de proporción
del ciudadano (planta, puerta, ventanas, contorno), y `Export-Art.ps1` gana la categoría
`buildings`: compone las capas, rechaza alfa parcial, recorta cada vista y comprueba que
las cuatro describen un solo sólido. §9.6 del inventario de sprites se reescribe con el
formato nuevo.

La cantera y la granja siguen con su sprite plano; la parcela de cultivo, con su dibujo
propio.

---

## Skills de Godot al día y un modelo por tipo de trabajo

**2026-11-30** · herramientas de agentes · esquema sin cambios · sin medición (modo Fast)

Las dieciocho skills de motor vendorizadas desde `awesome-gamedev-agent-skills` se
reinstalaron con `-Preset Full`: las copias de julio describían Godot 4.3 y upstream las
reescribió para 4.7, la versión del proyecto. Siguen fuera, a propósito, GDScript, 3D,
multijugador y movimiento 2D.

Cada agente declara ahora qué skills de motor precarga —como mucho una— y cuáles lee sólo
cuando su disparador aparece, para que el contexto de un subagente no cargue el motor
entero. El modelo deja de ser fijo por agente: `haiku` lee, `sonnet` arregla e implementa
y es el valor por defecto, `opus` diseña —superficies de UI nuevas, mecánicas, esquemas,
secuencias entre dominios, bugs sin causa clara y revisiones de riesgo medio o alto—. La
tabla vive en `docs/ai/WORKFLOW_MODES.md`; el `model:` de cada agente es sólo el respaldo.

Entra además `create-game-assets`, la única skill de sprites del repositorio upstream que
encaja con Pixelorama: no genera ni dibuja, aporta el proceso —brief, manifiesto,
procedencia— y dos scripts de Pillow que verifican un export (tamaño, alfa real, número de
colores, hoja de contacto). Las alternativas de generación por IA y las basadas en
Aseprite se descartaron: ninguna produce los seis grises indexados por capa que pide el
personaje. El andamiaje de `.pxo` queda como issue.

No cambia nada que el jugador haga, vea o decida.

## Identificadores `.uid` para los scripts nuevos; la rama vuelve a `main`

**2026-08-23** · presentación · esquema 45 (sin cambios) · sin medición (modo Fast)

El editor generó al abrir los scripts nuevos —`CitizenSelection.cs` y `Prototypes/JourneyMotion.cs`— los archivos `.uid` que Godot 4.4 asigna a cada script para que las referencias en escenas y `.tres` sobrevivan a renombrados. Entran al repositorio junto con el refresco del estado de sesión, y la rama `expedition-jornada-rations` se funde con `main` para que las dos líneas de trabajo —los cinco commits del panel de construcción por un lado, y los cinco commits de expediciones y retirada por el otro— convivan en el mismo árbol.

No cambia nada que el jugador haga, vea o decida: es sellado de cimientos.

## La misma línea para los módulos del sitio fundacional

**2026-08-22** · presentación · esquema 45 (sin cambios) · 1989 pruebas superadas

El segundo estado del panel de construcción —elegir el siguiente módulo del sitio
fundacional— repetía el mismo defecto y de forma más literal: el coste de cada módulo se
construía **dos veces**, una como tooltip del botón y otra como párrafo de varias líneas para
la etiqueta de requisitos. Ahora cada módulo es una línea con su acción y su coste completo
al lado, con una sola computación, y el párrafo se retiró junto con el código que lo generaba.

**Y la captura encontró un fallo que el patrón introdujo.** Los dos estados comparten el
contenedor de filas, así que al entrar en el de módulos las filas del otro estado seguían
visibles mostrando **sólo su texto de detalle**: cuatro precios huérfanos flotando encima de
las opciones reales, sin botón al lado. Se ve en la captura anterior al arreglo. Cada estado
oculta ahora lo que no es suyo, y la razón queda escrita donde vive el método.

## Una opción, una línea: su acción y su precio juntos

**2026-08-22** · presentación · esquema 45 (sin cambios) · 1989 pruebas superadas

Elegir qué construir era leer un párrafo, buscar el botón que le correspondía más abajo, y
pasar el ratón por encima para averiguar por qué estaba en gris. La información de **una**
opción vivía en tres sitios: el precio en un párrafo centrado, la acción en una rejilla de
botones al pie, y el motivo del bloqueo en un tooltip.

Ahora cada opción es **una línea**: el botón y, a su lado, lo que cuesta — o por qué no
puedes. «El primer solar de cultivo ya está preparado.» se lee sin pasar el ratón.

**Y el orden de las operaciones importó.** Primero intenté encoger el marco: el cuerpo pasó a
hacer scroll y **escondió la última opción**, que es peor que dejar hueco, porque una opción
que no ves es una opción que no sabes que existe. Lo que hacía falta era acortar el
contenido, no el marco: el coste pasó de «Depósito: 2 madera ahora · Total: 6 madera ·
Disponible: 5» a **«2/5 madera ahora · 6 en total»**, y con eso cada fila cabe en una línea y
el panel bajó de **720 a 620 px de ancho** — del 56 % al 48 % de la pantalla — sin recortar
nada.

**Dos cadenas nunca habían estado en el catálogo.** Al sacar los motivos de los tooltips, el
validador de localización vio por primera vez «Build the Basic Shelter first to unlock the
Town Hall.» y «The city already has a Town Hall.»: no existían en ningún idioma, así que se
mostraban como su propio texto fuente en inglés dentro del juego en español. El escáner no
puede ver un `UiText.Get` dentro de un ternario — el mismo punto ciego de siempre — y
moverlas a un sitio visible fue lo que las delató.

El patrón queda escrito como `BuildOptionRow` y documentado en `ui-patterns.md` §5.3, con las
tres reglas y con la lista de dónde sigue existiendo la misma forma sin aplicar: el estado de
módulo fundacional de este mismo panel y el roster de ciudadanos.

## El dock deja de moverse al abrir un panel

**2026-08-22** · presentación · esquema 45 (sin cambios) · 1989 pruebas superadas

Abrir un panel movía el dock. El botón correspondiente cambiaba su icono por una ✕ y su
etiqueta por «Cerrar», y como `PerButtonWidth` es un **mínimo** y «Cerrar» no cabe en él
mientras «Obra» sí, el botón crecía, el dock se ensanchaba y los cinco botones se corrían un
píxel. Ahora el estado se lee por el `StyleBox` —`HudButtonSelected`, que cambia el marco y
no el tamaño— y el botón conserva su icono y su nombre.

**Dos correcciones al diagnóstico, ambas medidas.** La primera: los iconos no eran la causa.
Todos los Pixelarticons del juego son 24×24 sobre el mismo `viewBox`, así que la celda de
icono ya era constante; lo que empujaba el layout era el texto. La segunda, y es la que
importa: **el botón sí cierra el panel**. Un clic real de ratón sobre él con el panel abierto
lo cerró y el botón volvió a su icono, capturado. Así que la ✕ no anunciaba una interacción
inexistente — anunciaba una que existe, y lo único roto era el salto.

Devolver la ✕ es, por tanto, una decisión de copy y no un arreglo: la interacción está ahí y
el estado ya se ve. Si se devuelve, tiene que reservar el ancho de la etiqueta más larga que
el botón pueda mostrar, o el salto vuelve con ella.

Queda un salto medido y sin corregir, dicho aquí para que no se busque: al **entrar en modo
colocación** el mismo botón pasa a «Cancelar», con el mismo efecto de ancho. No se tocó
porque ahí «cancelar» es un modo y no un panel abierto, y porque el `ActionDock` ya ofrece su
propio confirmar/cancelar — que es una duplicación que merece decidirse, no parchearse.

## El cromo permanente deja de usar tamaños de menú

**2026-08-22** · presentación · esquema 45 (sin cambios) · 1989 pruebas superadas

Dos franjas que están en pantalla toda la partida se encogen: la barra de estado pasa de
**55 a 45 px** y el dock de navegación de **60 a 42**. Son 28 px lógicos de alto devueltos al
mundo — 56 px reales a 1440 — sin tocar una sola fuente, un solo asset ni el modelo de
escala.

**La causa, medida con un contador de píxeles y no discutida.** El proyecto mantiene dos
juegos de tamaños a propósito: los de pantalla (menús, cosas que lees parado) y los del HUD
compacto (cosas que lees jugando). La barra medía 55 porque sus tres botones de utilidad
usaban `Tokens.ControlHeight` —40, el tamaño que le toca al botón de un modal— mientras su
contenido más alto era una fila de texto de 24. El dock, igual, y encima con el alto fijado
por sus propios desplazamientos de ancla, así que ningún mínimo podía encogerlo.

Y el dato que lo delataba: **`Tokens.HudControlHeight` no tenía ni un consumidor en
producción**. El perfil compacto declaró su altura de control, la puso en la vitrina de
desarrollo y nunca la aplicó al HUD.

**Dos guardianes cambiaron de fijar números a fijar invariantes.** El de #16 exigía el
literal 40 y que la escena tuviera exactamente dos `Vector2(40, 40)`; ahora lee la celda de
cada botón del clúster desde la escena y la compara **contra el token**, así que retocar la
celda no necesita editar la prueba y las tres siguen sin poder divergir — que es lo que #16
pedía de verdad. El del dock exigía un alto de 56 a 72 en la escena; ahora exige que la
escena **no** declare alto, porque el alto lo da el contenido.

**Lo que este paso no tocó, dicho aquí para que no se busque.** Los modales siguen igual:
`ConstructionPanel` fuerza 720×420 sobre un viewport lógico de 1280×720 —**56 % del ancho y
58 % del alto**— y el panel de expedición 600 (47 %). Esos porcentajes son idénticos en toda
resolución porque el viewport lógico nunca cambia, así que «abrir una ventana tapa todo» es
aritmética y no un problema de escalado. Reducirlos es rediseñar el contenido de cada panel
—el ancho del de construcción lo pide un párrafo centrado—, no cambiar una métrica.

## El texto llega escribiéndose, y lo que el modelo dice se distingue

**2026-08-22** · presentación · esquema 45 (sin cambios) · 1989 pruebas superadas

El cuerpo de una conversación **entra unos caracteres a la vez**, a los 12 Hz a los que ya
late la presentación —el parpadeo del espíritu—, y no interpolado: media cadencia no es un
paso, y hay prueba de eso. Tres caracteres por paso y no uno, porque uno tardaría siete
segundos en decir una frase que se lee en dos.

**Y se puede saltar sin perder nada.** Un clic a media línea la **completa**; el siguiente
avanza. La alternativa —avanzar de golpe— se comería el texto que el jugador no llegó a leer,
y castigaría justo a quien lee más rápido que el revelado.

**Los valores del modelo se distinguen del resto de la frase.** En «Necesitas **3 ramas** y
**2 piedras pequeñas**», las cantidades salen en ámbar y los materiales en verde, y la frase
que los rodea no. El color viene del tema (`DialogQuantity`, `DialogMaterial`) y el marcado
se **genera** desde los fragmentos tipados que #95 dejó — nunca se guarda: meter
`[color=…]` en un `msgstr` entrega marcado a quien traduce, convierte cada cambio de color
en un cambio de copy, y un tag mal escrito en una frase con corchetes a la vista. Hay una
prueba nueva que recorre los dos catálogos y falla si aparece marcado, con su propia prueba
de que el detector detecta.

**Y la distinción entre voz y narración no depende del color.** Habla: alineada a la
izquierda, con nombre y marco de retrato al lado. Narración: centrada, sin nombre ni marco.
Quien no separe dos grises cálidos sigue viendo una cara y un nombre.

Lo que llega de la traducción se escapa antes de que entren nuestras propias etiquetas, así
que un corchete suelto en una frase es un corchete que el jugador lee y no una instrucción
que el renderizador obedece.

## La cámara se inclina hacia el que habla

**2026-08-22** · presentación · esquema 45 (sin cambios) · 1982 pruebas superadas

Con el diálogo fuera del mundo, lo que pone las palabras sobre el personaje es la cámara: al
abrirse una conversación la vista **se acerca al que habla** y al cerrarse devuelve
exactamente el zoom que tomó prestado. Verificado en captura: la llama del espíritu se queda
clavada en el mismo punto de la pantalla mientras el mundo crece a su alrededor, que es lo
que hace un zoom por pivote y no un desplazamiento.

**Reutiliza el mecanismo que ya existía**, el empuje por pasos discretos de la entrada a un
edificio, y respeta la regla que este juego lleva en todo lo demás: nada interpola. Media
cadencia no es un paso — hay prueba de eso —, y el movimiento son seis saltos a la cadencia
del proyecto. La inclinación es **un paso de zoom entero**, la misma unidad que mueve una
muesca de la rueda, no un buceo hasta el máximo: una conversación se lee, no se entra.

**Presta y devuelve.** El zoom al que vuelve es el que tenía el jugador, no un valor por
defecto, así que quien estaba mirando de cerca sigue de cerca al terminar. Y quien ya estaba
en el tope no se mueve en absoluto: no hay adónde inclinarse, así que no se presta nada.

**Se pide una vez por conversación, no una por línea.** La noche autoral tiene seis compases;
pedir la cámara en cada uno bombearía la vista dentro y fuera de cada frase, así que un
préstamo ya concedido ignora la siguiente petición.

**Y los dos empujes no coexisten nunca.** Escriben la misma transformación, así que entrar a
un edificio devuelve la cámara de golpe antes de tomarla — de golpe y no por pasos, porque
los pasos de la entrada empiezan en ese mismo fotograma. Un `sed` descuidado había metido esa
cancelación en los siete sitios que limpian el hover; compilaba, y habría devuelto la cámara
cada vez que el ratón salía de un edificio.

## Lo que respondiste, por fin leído

**2026-08-22** · narrativa, persistencia, presentación · esquema **44 → 45** · 1975 pruebas superadas

El perfil del héroe muestra ahora **lo que el jugador respondió** al fundar la ciudad. No es
contenido nuevo: esas once respuestas se puntuaban, se guardaban y viajaban hasta
`HeroProfileSnapshot` —hasta la capa de presentación— y ahí se caían sin que nada las
pintara. El juego llevaba desde el principio escribiendo un diario que nadie leía.

**Las decisiones pasan a ser estado de la ciudad.** `DecisionLedger` guarda qué conversación
preguntó, qué se respondió y cuándo, **como ids y nunca como conclusión**. Un booleano tipo
`SpiritTrusted` en el guardado congelaría una lectura de una respuesta en todos los archivos
existentes: añadir una segunda consecuencia pediría migración y cambiar de opinión pediría
reescritura. Con ids, una consecuencia inventada dentro de un año lee la misma respuesta ya
grabada sin que la forma del save se mueva. Hay una prueba que lo vigila por reflexión: si
alguien mete un `bool` o un `enum` en el registro guardado, falla.

**Y son de la ciudad, no de una persona.** Vivían dentro de `CitizenProfile`, que es donde
dejaban de ser alcanzables por cualquier cosa que no estuviera mirando a ese ciudadano. Una
respuesta que decide en qué se convierte el asentamiento no es propiedad de quien estaba
delante cuando se la preguntaron.

**Reabrir no reescribe.** El registro es de escritura única por (conversación, decisión): la
primera respuesta se queda y la segunda se rechaza. Es regla del dominio y no cortesía de la
interfaz — una superficie que se olvide de ocultar una rama ya resuelta no puede corromper la
historia por detrás.

**La migración hereda en vez de vaciar.** `MigrateV44ToV45` recoge las respuestas que el
propio save ya cargaba en el perfil del fundador y las pasa al registro. El dato existía;
mover dónde vive es exactamente para lo que sirve una migración. Una ciudad que nunca
respondió nada migra a un registro vacío, y eso es una ciudad válida, no una perdida.

Verificado en una partida real de día 119: el save de v44 se migró y el perfil sacó a la luz
cinco respuestas que llevaban meses en el archivo — «La palabra que no termina — «Regresa.»»
entre ellas.

## La conversación se lee en una caja que dice quién habla

**2026-08-22** · presentación, narrativa · esquema 44 (sin cambios) · 1969 pruebas superadas

El globo se fue. La noche fundacional se lee ahora en una **caja con marco**, apoyada sobre
el dock de acciones, colocada por anclas en su propia escena y no por aritmética en código.
Cuando el compás es habla, la caja muestra **quién habla**: un marco de retrato de 128×128 y
el nombre —«Espíritu de fuego»— antes del cuerpo, alineado a la izquierda. Cuando es
narración no hay nadie a quien nombrar, así que el marco y el nombre desaparecen y el texto
se centra: es el mundo hablando, y ponerle placa al mundo lo convertiría en un personaje
llamado «narrador».

**Por qué se fue el globo, y qué no puede volver con él.** El globo ponía la voz sobre el
personaje, pero lo pagaba peleándose con un HUD permanente por el sitio: era un `Control` que
la noche recolocaba a mano en cada cambio de proyección, acotado entre el panel de ciudad y
el riel de expediciones, esquivando la barra superior y el dock. Esa medición a mano es la que
dejó pasar el defecto que tapó la escena de apertura entera. Pero la banda inferior que el
globo sustituyó en su día no falló por estar abajo: falló porque **las palabras no tenían
hablante visible**. Una caja sin eso es esa banda con otro nombre, así que la identidad es su
primer elemento y no una mejora posterior.

**El marco está vacío a propósito, y lo dice.** No hay arte por hablante: el espíritu es
geometría dibujada, no un sprite, y los splash de linaje que existen llevan fondo y no son
definitivos. La primera captura mostró que un marco hueco se lee como una superficie que no
cargó, así que el marco lleva un rótulo — «sin retrato aún» — y se lee como lo que es: un
hueco esperando. Las fuentes siguen siendo lo único que este diseño trata como estable.

**Tres compases que nunca habían pasado por el matrix visual, ahora tienen fixture.** Había
uno solo, el de apertura, así que la cola, el directivo de construcción y la única frase que
el espíritu dice en voz alta en toda la noche se habían revisado a clics o no se habían
revisado. `firstnight-directive` y `firstnight-spoken` componen la noche **en un compás**, y
el segundo es el único sitio donde el marco de retrato aparece.

**Y una capa nueva, porque la captura la pidió.** La caja compartía `ZIndex` con el espíritu,
y como la noche se monta después del HUD el orden de árbol decidía: la llama se dibujaba
*encima* de la caja. `OverlayLayers.DialogueSurface` la pone un paso por encima de los actores
diegéticos y sigue por debajo de todo el HUD. El color de narración, que era un literal
`Color` en C#, vive ahora en el tema como `DialogNarration`.

## Quién habla es un dato, y el texto ya no es una cadena

**2026-08-22** · narrativa, presentación · esquema 44 (sin cambios) · 1969 pruebas superadas

El jugador ve una cosa cambiar, y es una que estaba mal: el compás en el que la noche pide
construir —«El espíritu señala el suelo. Necesitas 3 ramas y 2 piedras pequeñas…»— **dejó de
presentarse como si el espíritu lo dijera**. Es narración en tercera persona sobre él, así
que ahora se lee como narración: centrada, sin cola apuntando a la llama. El texto es
idéntico, con los números saliendo de la receta real como antes.

**Lo que lo causaba.** La atribución era un `HashSet` de un solo id con el criterio escrito
en un comentario, y había **dos** rutas de render: la de los compases autorales, que
consultaba la atribución, y la del directivo, que se componía en la escena y llamaba al globo
sin pasarla — así que dibujaba cola siempre. Ahora el compás es un `DialogueNode` con
`Speaker` y `Voice` como campos, el directivo se compone en el dominio como cualquier otro
compás, y el globo aplica la regla él mismo: cola sólo si la voz es habla **y** el hablante
está en pantalla. Ningún llamante puede equivocarse porque ya no hay booleano que pasar.

**El texto pasa a ser un árbol semántico** — `Sentence`, `Quantity`, `Material` — en vez de
una cadena. No hay enum de énfasis: el caso *es* el rol, así que #99 podrá colorear cantidad
y material sin que ninguna superficie parsee marcado, y sin meter `[color=…]` en un `msgstr`.
Y no se parten frases en trozos coloreados: una frase sigue siendo una clave con
placeholders, porque partirla se rompe en cuanto cambia el orden de las palabras. El árbol no
inventa estructura: **tipa la que ya existía** en tres `UiText.Format` anidados dentro de la
presentación.

**Una cobertura que este cambio se llevaba por delante, y quedó cubierta.** El validador de
localización encuentra claves escaneando literales en las llamadas a `UiText`; al mover la
composición al dominio, las cuatro claves del directivo llegan como variables y el escaneo ya
no las ve. Hay una prueba nueva que las valida por reflexión sobre `Tr.FirstNight` contra los
dos catálogos, y de paso descubrió que una de esas 59 constantes no es de la primera noche
(`SpiritTrailLockedTooltip` es `ui.expedition.*`).

Sigue sin haber elecciones, a propósito: un nodo crece una lista de opciones cuando una
conversación ramifique de verdad (#44), no antes.

## Un solo sistema de diálogo, y es el que se usa

**2026-08-22** · narrativa, técnico · esquema 44 (sin cambios) · 1963 pruebas superadas

Nada cambia para el jugador, y por eso importa decir qué se fue. El repositorio tenía **dos**
sistemas de diálogo: el que mueve la apertura, y uno que *parecía* el sistema —
`IDialogueRunner`, `DialogueRunner`, `DialogueState`, `DialogueOutcome`, `IDialogueChoice` —
con cero llamadas de producción y un seam declarado para elegir después entre Dialogic 2 y
`godot_dialogue_manager`. Sus únicos consumidores eran sus propias pruebas, que probaban
dobles contra dobles.

No era un pendiente de cablear. El comentario del propio catálogo de la primera noche
explicaba por qué **no podía** usarse: el runner es `async` y guarda su posición entre
`await`s, y eso rompe la invariante de que un save interrumpido a media línea reanude en la
misma línea. Un seam que el único diálogo del juego tuvo que esquivar no es una abstracción,
es una segunda implementación esperando.

En su lugar queda un `record` de tres campos —`DialogueNode(Id, SpeakerId, BodyKey)`— que es
exactamente lo que se lee. La interfaz que sustituye declaraba dos miembros más, `Choices` y
`Next`, muertos por construcción en la única implementación que existió; había incluso una
prueba dedicada a afirmar que seguían muertos, y ahora lo garantiza el compilador. Las
elecciones, la distinción voz/narración y los fragmentos tipados llegan con #95: están
ausentes a propósito en vez de declarados y sin implementar.

La captura de la noche no cambia, y el conteo de pruebas baja de 1969 a 1963: cinco del
runner retirado y una que afirmaba lo que ahora impide el tipo.

## El globo de la noche fundacional ya no se traga la noche

**2026-08-22** · presentación, narrativa · esquema 44 (sin cambios) · 1969 pruebas superadas

Ahora se puede **leer** la primera línea de la noche fundacional, y ver el mundo donde
ocurre. Antes, lo primero que veía una partida nueva era un rectángulo negro de
**380 × ~900 px** clavado debajo de la barra de estado, con la primera línea del texto
cortada por ella y el resto de la escena —los árboles, el terreno, el propio fundador—
debajo del globo.

Una sola causa explicaba los cuatro síntomas. `_body` es un `Label` con
`AutowrapMode.WordSmart` y ningún ancho propio, y `FollowSpeaker` dimensiona el globo con
`GetCombinedMinimumSize()`: un Label envolvente sin ancho informa del alto que necesitaría
envolviendo a **cero**, una línea por carácter. Con ese alto, el clamp de colocación
—`viewport.Y - size.Y - 8`, negativo— fijaba el globo en `y = 8`, justo donde la barra
superior lo recorta. Y envolver 87 caracteres de esa manera costaba un pico de
**627 ms** de frame; ahora 63 ms, el mismo arranque en frío que tienen los demás fixtures.
El ancho de envoltura vive en el Label, que es el único que sabe envolver.

Verificado con clics reales sobre el propio globo —que es su afordance de avance— en los
tres modos que tiene: narración centrada sin cola, narración con el espíritu ya presente,
y el directivo de construcción con la cola apuntando a la llama. Y quedó a la vista que el
único fixture de la noche compone sólo el primer compás: la cola, el directivo y la única
frase que el espíritu dice en voz alta en toda la apertura nunca habían pasado por el
matrix visual.

## Nadie concede el derecho a caminar

**2026-08-22** · citizens, expediciones, presentación, persistencia · esquema 44 (sin cambios) · 1969 pruebas superadas

Ahora el jugador puede enviar de expedición **a cualquier habitante disponible** desde el
panel, sin concederle antes nada. Antes, a quien no llevara `RoleId.Hero` el panel no le
daba una fila: le daba un botón, «Incorporar a X como héroe», y había que pulsarlo primero.

`DEC-0038` cierra el concepto: **«héroe» no es una profesión ni una propiedad del
Citizen**. La aptitud para salir es una condición *derivada* de capacidades,
estadísticas, equipamiento y estado actual, y el nivel de exigencia lo fija el jugador.
Lo que no decide el DEC son los umbrales: un suelo es balance, y el balance se mide.
Mientras la evaluación no exista, aquí rige el criterio más bajo — quien está disponible
es candidato — y esa es la única razón por la que este paso no necesita ninguna cifra
nueva.

**Dos mitades del diseño ya estaban construidas, y medirlas fue lo que abarató el paso.**
Cada llegada tiene cubo propio desde `MigrantGenerator.Profile` vía
`CubeScoring.GenerateOrdinaryProfile`, sembrado por ciudad, tick e id: las capacidades
distintas ya existen y no hacía falta un segundo tipo de persona. Y
`Citizen.CanJoinExpedition` con `AvailabilityReason` ya eran exactamente «¿puede salir
ahora?», ya separados de la identidad. Faltaba leer lo primero; no faltaba escribirlo.

**El vestigio que no era cosmético.** El despacho del dominio había dejado de pedir el rol
(`DEC-0037`, #90), pero `WorldPersistence.Validate` seguía exigiéndoselo a **cada miembro
de expedición**. Es decir: en cuanto el panel dejara salir a un no-héroe, la primera
partida así habría escrito un guardado que **se niega a cargar**. No lo encontró una
lectura del código: lo levantó un fixture al que se le quitó su propia incorporación
inútil, con `Expedition 2 member citizen 42 is not an incorporated hero` desde
`SeedFixtureWorld`. La validación se fue; lo que un guardado debe es que la persona
exista, no que alguien la hubiera nombrado. Ninguna partida que antes cargaba deja de
cargar — sólo cargan las que antes se rechazaban sin motivo.

**Los fixtures dejaron de conceder roles que no necesitan** (`expedition-idle-errand`,
`expedition-two-parties` y los dos de recuperación), así que las capturas ahora prueban el
panel y no el andamiaje: Vela, sin rol ninguno, aparece como fila, entra al hueco 1 con un
clic real del ratón y habilita «Explorar».

La copy dejó de mentir en los dos idiomas, y las tres claves del botón que ya no existe
salieron del catálogo: 1116 ids de plantilla, 346 claves en uso.

El rol `RoleId.Hero` sobrevive donde sirve para otra cosa —resolver al fundador— y ya no
decide quién sale. Retirarlo del todo, los umbrales, los niveles de exigencia y la razón
mostrada al jugador son la issue de aptitud, no este paso.

## Una sola salida, y el objetivo se escribe

**2026-08-22** · expediciones, presentación, técnico · esquema 44 (sin cambios) · 1969 pruebas superadas

El panel ofrecía tres botones —forraje de comida, búsqueda de madera, rastro del
espíritu— y elegir uno era la decisión entera. Medido en el propio código: la ruta de
despacho validaba **todos** los campos de la petición contra
`ResourceExpeditionRules`, incluido `RewardAmount != definition.FullReturn`. Así que
la cantidad nunca fue del jugador; era la fila de la tabla. Y la profundidad tampoco:
la ponía la fuente reservada en la puerta.

Ahora hay **una sola acción**, y el objetivo es un campo suyo. El jugador nombra
**qué** trae la partida y **cuánto**; el mundo responde **dónde** está eso — la fuente
conocida más cercana que aún se pueda trabajar, y los empates se rompen por id para que
la misma ciudad, con la misma pregunta, no cambie de respuesta al recargar.

**La cantidad es el techo de todo lo demás.** Una partida enviada por tres no puede
tener un consuelo de seis ni cargar una bolsa para ocho: los peldaños de retorno se
recortan al encargo. Cuando el encargo es la fila completa, los números son los de
antes — el paso no mueve nada de lo que ya estaba medido.

**Lo que no cambió, y es lo que impide que esto sea un botón de recursos.** La fuente
conserva identidad, distancia, reserva y agotamiento (`DEC-0029`), y su distancia sigue
siendo el `FoundBeyondPx` del objetivo: sin eso, un encargo llenaría la bolsa en la
puerta y la profundidad dejaría de ser observable (`DEC-0035`, #81). Lo que dejó de ser
una lista que el jugador lee es la lista, no el modelo. Y un encargo de algo que la
ciudad nunca ha encontrado responde `NoKnownSource` en vez de mandar a nadie a buscarlo.

El rastro del espíritu sigue donde estaba: su recompensa es `Discovery`, así que ningún
encargo material lo alcanza — la conversión `1 Food → Wood` que `DEC-0022` rechazó no
puede volver por esta puerta.

**Y ahora se pulsa.** El panel se lee en el orden en que se trabaja: **equipo →
objetivo → políticas → Explorar**. Los tres botones de destino ya no existen. En su
sitio hay una fila por cosa que la ciudad sabe dónde encontrar, un contador de cuánta,
y un resumen que se recalcula al moverlo. Las políticas son su propio bloque, con la
postura de retirada y la línea que dice cuántas raciones cargará la partida — elegirlas
todavía no es del jugador, y decirlo es más honesto que fingir una palanca (#68, #72).

**El rastro del espíritu ya no tiene botón propio, y sigue siendo lo primero que se
anda.** Mientras queda rastro, la historia es la dueña del objetivo: el panel lo *lee*
—sin contador que mover— en el mismo sitio donde el resto de la partida lo escribe.
Superado, la exploración es ordinaria. Un botón aparte habría hecho dos sistemas de una
misma caminata, y ese era el punto.

**Dos defectos que encontró la captura y no la revisión.** El panel se salía por abajo
de un viewport de 720p en cuanto se le añadieron la fila del objetivo y la del
suministro — exactamente el fallo contra el que advierte el comentario del propio
archivo: un modal que se sale esconde el botón de despacho para el que existe. Y al
juntar el contador con la fila del objetivo para recuperar esos píxeles, el roster se
desplomó a su mínimo de 64 px, una fila y media, porque las filas nuevas se habían
comido la holgura que el `ScrollContainer` expandía.

**Verificado con cinco clics reales**, no leyendo código: Vela en el roster, `madera`,
`+` dos veces, `Explorar`. La partida salió, la crónica lo anotó, y el panel puso
`madera` en gris y pasó solo a `comida` — porque la única madera que la ciudad conoce
quedaba reservada. El fixture `expedition-idle-errand` existe para eso: mientras el
rastro estaba disponible era dueño del objetivo, así que la mitad configurable del panel
no tenía captura posible.

De paso, dos sitios más donde el privilegio que #90 eliminó seguía escrito como canon:
la invariante cruzada y §Preparación.


---

## Una pelea es una pelea, la mire alguien o no

**2026-08-22** · expediciones, ciudadanos, técnico · esquema 44 (sin cambios) · 1951 pruebas superadas

Avanza #91. Había dos clases de encuentro: la ruta autoral abría el modelo de combate
completo, y todo lo demás se quedaba veinte ticks parado y se resolvía con una tirada sobre
la competencia del grupo. Medido antes de tocarlo: 4114 peleas en veinte semillas, ninguna
alcanzable por el modelo. Ahora hay **una sola**, y `AbstractEncounterTicks` no existe.

**Lo que la pelea dura es lo que el camino cobra.** Medido: entre 6 y 24 ticks, mediana 12,
frente al cargo plano de 20 — el camino se vuelve *más rápido*, no más lento, que es lo
contrario de lo que suena. Y cada encuentro es una pelea distinta: la semilla mezcla la
expedición con el tick en que el grupo se detuvo, porque antes las tres reuniones de una
salida eran la misma reunión tres veces. La autoral guarda su semilla: es la lección con la
que se abre la partida y está afinada como tal.

**El lote atraviesa la pelea sin aproximarla.** El batcher se desactivaba mientras hubiera
un combate vivo; ahora avanza el modelo real, un paso por tick, y **corta el lote donde la
pelea termina** — que no es un detalle: cómo acabó decide hacia dónde camina el grupo con
los ticks que quedan, y gastarlos dentro del mismo lote hacía marchar hacia fuera a un
grupo que se estaba retirando. Medido: tres días de puesta al día con dos peleas dentro se
resuelven con el 99,9 % de los ticks por lotes.

**Dos cosas las encontró la medición y no la revisión.** La fábrica elegía al enemigo por la
versión de reglas del save y no por la ruta, así que **toda** expedición moderna se
enfrentaba al enemigo suave de la apertura; y una pelea ya resuelta se escribía en el save,
lo que dejó de ser inofensivo en cuanto su coste llegaba al grupo al terminar — replicarla
después reconstruía un grupo más débil y la acababa antes de los pasos anotados. El enemigo
se elige por la ruta y una pelea resuelta ya no se escribe.

**Y una decisión que la medición forzó.** El daño real de la pelea no se aplica todavía:
sobre 554 peleas, un fundador que sí lo recibe llega a cero en unas seis salidas, y de cero
no se vuelve — nada restaura salud, la curación de heridas no devuelve lo que la herida
costó y la muerte no existe. Así que el peaje sigue siendo una proporción de lo que el grupo
tenía, sólo que la lee del **resultado de una pelea real** en vez de de una tirada, y se
cobra **al terminar cada pelea** en vez de una vez al volver: antes, las dos primeras de una
salida de tres no le costaban nada a nadie. El camino, por lo mismo, todavía enfrenta al
enemigo suave. La recuperación es #70 y #72, la muerte #69 y el escalado #43.

Queda de #91: las habilidades activas en tiempo real con su animación, y la regla de
objetivo como dato configurable.

Medido: build 0/0 con `-warnaserror`, 1951/1951, y las tres pruebas nuevas que fijan los
criterios — una salida de recolección pelea con el mismo modelo, la duración de una pelea
explicada paso a paso, y la puesta al día de varios días que sigue batcheando.


## Elegir a varias personas y después decirles qué hacer

**2026-08-22** · ciudadanos, ciudad, presentación · esquema 44 (sin cambios) · 1944 pruebas superadas

Cierra #90. Lo que faltaba del desacoplamiento no era el dominio —ya sabía quién
recolecta— sino el gesto: solo se podía elegir a una persona, así que «primero quién,
después qué» era una frase y no una mecánica. Ahora la elección es una lista: **clic elige,
Shift+clic añade o quita**, y la orden sale una vez por elegida, con la respuesta de cada
una. Una camina, otra se niega porque le falta un hacha, y con más de una elegida cada
rechazo lleva su nombre — «necesita un hacha» no dice nada cuando se mandó a tres y a una
sola le falta.

Hay **una sola idea de quién está elegido**, en el controlador. El panel de gente y el mapa
la escriben y la leen; el panel ya no guarda copia. Las dos superficies siguen existiendo
porque cubren puntos ciegos distintos: el mapa alcanza a quien está dibujado, el panel a
cualquiera, incluida la persona que está dentro de un edificio y a la que por regla
deliberada no se dibuja. Esa era la decisión que la issue dejó abierta, y se resuelve así
—el panel es la superficie completa— en vez de reabrir la regla de ocultar a quien
descansa, que existe porque arreglaba un salto a la puerta del edificio.

Verificado con clics reales, y cuatro cosas las encontró la captura y no la revisión.
**El arnés no podía sostener un modificador**, así que el gesto aditivo era inverificable:
ahora acepta el prefijo `S` y mantiene la tecla pulsada durante el clic, y el juego lo lee
como `ShiftPressed`. **Solo llegaba el primer clic de cada tirada** —parecía que el mundo
dejaba de escuchar y era la invocación: `pwsh script.ps1 -NormalizedClicks @(...)` parte el
array en argumentos posicionales, y el tercer clic acabó en `-ScenePath`. **Cada tick de
mundo colapsaba la elección a una persona**, porque el refresco del panel llamaba al camino
de elegir, que elige *solo* a esa; ahora el refresco pinta y no escribe. Y **a los vecinos
no se les podía señalar**: sin casa construida su viaje no tenía parcela de origen, así que
estaban en la calle 0, los dos en el mismo píxel y fuera del borde inferior. Las dos causas
eran del mismo tipo —algo que solo el fundador resolvía—: el origen del campamento ahora lo
comparten todos, y un viaje nuevo ancla su profundidad a su propia calle en vez de a cero.

En la captura final se ve lo que la issue pedía: dos personas elegidas caminan hacia el
mismo arbusto de ramas, cada una con su marca en el suelo, y el fundador —a quien nadie
eligió— no se mueve de donde estaba. Que el fundador no se mueva es la mitad de la prueba.

Medido: build 0/0 con `-warnaserror`, 1944/1944, catálogo de localización válido, contexto
de agentes 486/486, captura real a 1280×720 y 1920×1080.


## El fundador deja de ser un segundo sistema de caminantes

**2026-08-21** · presentación · esquema 44 (sin cambios) · 1932 pruebas superadas

Séptimo incremento de #90 — esta entrada decía «cierra» y no cerraba: quedaba el criterio de
elegir a más de una persona a la vez, que es lo que cierra la entrada de arriba. Había dos
implementaciones del mismo estado de movimiento: `JourneyState` lo
guardaba entero para cualquier ciudadano, y el presentador guardaba una **copia aplanada de
los mismos quince valores** para el fundador — calle, lateral, ancla y objetivo de
profundidad, el acumulador de transición, ruta, índice de ruta, walking, ambient, la
siguiente decisión ambiental, inicio y ventana de pacing, pasos totales y aplicados, la
orden pendiente. No un caso especial de un sistema: otro sistema. Cada arreglo había que
hacerlo dos veces, o se hacía una y en silencio sólo para uno de los dos — que es cómo el
fundador acabó con escapes que nadie más tenía.

Advertí que esto no era tan mecánico como había dicho, y tenía razón: migrar al fundador
*dentro* de un `JourneyState` no se puede, porque su `Carrier` es no-anulable a propósito y
el del fundador se crea después de que ese estado ya se haya escrito. La forma que sí
funciona es la contraria — **sacar el movimiento**, no meter al fundador. `JourneyMotion`
tiene los quince valores, los dos lados lo comparten, y las propiedades de siempre pasaron a
ser vistas que reenvían. El sprite se queda fuera del tipo compartido a propósito: es lo que
permite que ambos compartan estado sin que ninguno renuncie a su garantía.

Consecuencia práctica: **cero cambios en los 257 sitios de llamada**. Compila con
`-warnaserror` y cero advertencias, 1932 pruebas verdes, arranque limpio, y la captura del
recorrido de ayer sale idéntica —vecina en `298,615`, fundador en `640,560`, mismo reloj—
porque cambió dónde vive el estado y no qué hace.

Lo que queda en el presentador son los siete campos que **sí** son del fundador y de nadie
más: su carrier, el acumulador de cadencia a 12 Hz, el flag de posición inicializada, la
asignación y el regreso pendientes, el «está recolectando fuera de casa», y lo último
conocido de asignación y ubicación.


## Sembrar y cosechar también preguntan quién

**2026-08-21** · ciudadanos, ciudad · esquema 44 (sin cambios) · 1932 pruebas superadas

Sexto incremento de #90, y cierra el barrido de acciones de ciudad. Medido primero, porque el
acoplamiento era más pequeño de lo que la issue suponía: de todas las operaciones del dominio
que resolvían al fundador por su cuenta, la mayoría lo hacen **con razón** —onboarding, crear
al fundador, su arma, incorporar a alguien— o son guardas de «la ciudad existe», como
`TryAuthorizeConstruction`. Y **construir ya estaba desacoplado del todo**: el panel emite
`AssignToProjectRequested(projectId, citizenId)` por ciudadano y el dominio no consulta
`IsHero` en ninguna regla. El ejemplo de tu §6 —el fundador se va y otro construye— ya
funcionaba.

Quedaban dos: **sembrar y cosechar**. Las dos resolvían al fundador sin forma de decir otra
cosa, y el fallo que devolvían se llamaba `FounderUnavailable`: el acoplamiento había llegado
al vocabulario. Ahora aceptan un actor, el fundador responde sólo si no se nombra a nadie, y un
nombre que la ciudad no conoce es un rechazo y no una sustitución — la misma regla que
recolectar, por el mismo motivo.

Y se arreglaron dos mensajes que **mentían al jugador**. `ui.gather.founder_unavailable` decía
«El fundador no está disponible para recolectar» y `ui.cultivation.founder_unavailable` decía
«La persona fundadora debe estar disponible para atender esta parcela» — pero desde ayer quien
recolecta puede ser cualquiera, así que la frase nombraba a la persona equivocada. Ahora dicen
«Quien has elegido no está disponible», y las claves y el enum se llaman por lo que son:
`worker_unavailable`, `WorkerUnavailable`.


## Alguien que no es el fundador se va a trabajar

**2026-08-21** · presentación, ciudadanos · esquema 44 (sin cambios) · 1928 pruebas superadas

Quinto incremento de #90, y el primero que se puede **ver**: eliges a alguien en el panel de
gente, señalas un árbol, y va esa persona.

La costura estaba casi entera y nadie la había unido. El panel ya escribía la elección en el
controlador (`SelectCitizenForObservation`), el controlador ya la guardaba de forma
persistente y con el fundador como respaldo, y el macro ya escuchaba el cambio. Faltaban dos
cables: que **un click en el mapa alimente esa misma elección** —antes el mapa y el panel
tenían dos ideas distintas de «quién está elegido»— y que **la orden lea la persistente** en
vez de la selección transitoria del macro, que cualquier otro click borra. Con la transitoria,
la orden sólo podía funcionar en el instante exacto entre señalar a alguien y señalar su
objetivo.

**Verificado con clicks de verdad**, no leyendo código. Antes de la orden sólo está dibujado el
fundador; después aparece una segunda persona y camina, y entre dos capturas se mueve del borde
inferior del mapa a `298,615`, hacia el árbol. El fundador no se mueve de `640,560` en ningún
momento — y que no se mueva es la mitad de la prueba.

Tres cosas que costó, y las tres las encontró la captura y no la revisión:

- **El fixture corría sobre el save vivo**, como sus vecinos, y el save vivo avanza entre
  ejecuciones: dos capturas separadas por horas cayeron en día 96 a las 13:33 y día 97 a la
  01:46 — y de noche no hay nadie disponible a quien mandar. Un fixture cuya respuesta depende
  de cuándo se ejecutó no prueba nada, así que ahora construye un mundo hermético.
- **El árbol de madera no puede servir de objetivo**: pide un hacha que la apertura no ha
  fabricado, así que su botón sale gris. El de ramas no pide herramienta.
- Y la orden leía la selección equivocada, que es el cable de arriba.

Queda anotado, no arreglado: sin Refugio construido el viaje de la segunda persona no tiene
parcela de origen, así que empieza en la calle 0 en vez de en una puerta.


## Dos personas en la misma puerta son dos personas

**2026-08-21** · presentación · esquema 44 (sin cambios) · 1928 pruebas superadas

Cuarto incremento de #90, y arregla lo que el click real destapó ayer: escoger a alguien que
no fuera el fundador era **imposible**, por dos motivos que se sumaban.

**Todos ocupaban el mismo píxel.** Cualquier ciudadano enviado a un ancla tomaba su lateral
exacto, así que una ciudad de dos dibujaba un sprite encima de otro. Ahora cada uno tiene un
sitio estable al lado, derivado de su id —el mismo siempre, porque una captura repetida tiene
que caer en el mismo píxel— y separado por `RouteClearancePx`, que ya es «media cuerpo más un
margen» en las unidades de esta vista y no un número elegido a ojo. La ranura cero queda para
el fundador, que sigue colocándose por el otro sistema de caminantes.

**Y el hit-test devolvía el primero de la lista.** La vista mete el carrier del fundador antes
que el de nadie, así que dos rects solapados resolvían siempre a él por mucha precisión que
pusiera el jugador. Ahora gana **el centro más cercano**, con los empates resueltos por orden
de lista para que el resultado siga siendo determinista.

**Lo que sigue bloqueado, y ahora el juego lo dice en voz alta.** Al repetir el click real, el
propio fixture falló con *«could not expose citizen 2 on the macro map»* — antes devolvía al
fundador en silencio. La causa es una regla deliberada y documentada: un ciudadano que
descansa en casa **no se dibuja**, precisamente para que no reaparezca en la puerta del
edificio al cerrar el panel de detalle. Con lo cual, para mandar a alguien que no es el
fundador hace falta poder señalarlo, y a quien está descansando no se le puede señalar en el
mapa.

Eso ya no es un defecto: es una decisión de producto —¿se selecciona desde el mapa, y entonces
hay que dibujar a quien descansa, o se selecciona desde el panel de gente?— y queda para #90
en vez de resolverse por el camino.


## Varios caminantes: la maquinaria existe, la selección no aguanta

**2026-08-21** · presentación, ciudadanos · esquema 44 (sin cambios) · 1922 pruebas superadas

Tercer incremento de #90. El objetivo era que dos personas pudieran caminar a dos árboles a la
vez, y la mitad del camino está hecha: **la orden de recoger ya puede ir por el sistema
general de viajes**, con su ruta propia y su sprite propio, en vez de por la maquinaria
privada del fundador.

Lo que se movió:

- `JourneyState` tiene su **propia** orden pendiente. El fundador la guardaba en una ranura
  única del presentador, y una ranura es una orden: por eso dos personas caminando a dos
  árboles era imposible por bien que lo llevara el dominio.
- La llegada general (`CompleteCitizenJourney`) consume esa orden y arranca el trabajo
  **nombrando a ese ciudadano**, así que la tarea es suya y no del fundador.
- La señal de resolución dice **de quién** era la recogida que termina. Antes no lo decía, y
  la vista tenía que suponer el fundador — que es justo lo que hacía irrepresentable a un
  segundo recolector.
- Y un recolector deja de desaparecer: trabajar un árbol no mueve `CitizenLocation`, así que
  la reconciliación paraba el viaje que había planificado un snapshot antes. El fundador tenía
  ese escape desde siempre; ahora lo tiene cualquiera.

**Lo que el click real destapó, y por lo que no se puede afirmar que funcione en pantalla.**
Disparado de verdad sobre el fixture `citizen-click-summary` —tres clicks: seleccionar árbol,
actuar sobre él, confirmar—, con traza temporal en el propio juego. La traza dijo
`selected=1 founder=1 journeySystem=False journeys=2`: en el momento de la orden el
seleccionado era **el fundador**, aunque el fixture había clicado al segundo ciudadano y aunque
ése es el único con viaje montado.

La causa no es la orden ni el viaje: es la **selección**. Los dos ciudadanos están sobre el
mismo ancla de casa, así que un click sobre uno resuelve a quien el hit-test encuentre
primero, y encuentra al fundador. La sospecha de que «esa selección por defecto prevalecería»
era correcta, y ahora está medida en vez de sospechada: mientras dos personas compartan
píxel, escoger a una es imposible y el bucle de AOE no puede ni empezar.

La maquinaria queda montada y probada por reglas; queda inerte hasta que la selección sostenga
a un actor. Eso es el primer punto de #90 y ahora tiene un defecto concreto que resolver.


## La recogida ya puede preguntar quién

**2026-08-21** · ciudadanos, ciudad · esquema 44 (sin cambios) · 1912 pruebas superadas

Segundo incremento de #90, y una corrección de algo que dije mal ayer: el acoplamiento al
fundador **no estaba sólo en la presentación**. `GatheringTask` llevaba un `CitizenId` desde
siempre, sí, pero quien lo creaba nunca preguntaba: `CityWorld.TryStartGathering` resolvía el
trabajador como `Hero`, y `NaturalResourceGatherAvailability` respondía por el fundador
aunque se preguntara por otro. Una ciudad de tres mandaba al fundador a cada árbol porque no
existía forma de decir otra cosa.

Ahora existe. Recoger acepta un actor opcional en las tres capas —dominio, aplicación,
controlador— y **el fundador responde cuando no se nombra a nadie**: una ciudad de una sola
persona no tiene que nominar sus únicas manos. Eso es una conveniencia, no un privilegio. Y un
nombre que la ciudad no conoce es un **rechazo**, nunca una sustitución silenciosa: actuar
como alguien que el jugador no eligió es peor que negarse.

Medido: dos ciudadanos trabajan dos unidades a la vez, la consulta de disponibilidad responde
sobre la persona por la que se pregunta y no sobre el fundador, y sin nombrar a nadie va el
fundador como siempre.

**Lo que todavía no hace, y por qué paré aquí.** La vista sigue pidiendo la recogida como el
fundador. La llegada al árbol es enteramente `_journeys.HeroCarrier`: el sprite que camina y
el que da el hachazo son los suyos, y `PendingGather` es **una sola ranura**, así que la vista
no puede ni representar dos recolecciones a la vez aunque el dominio sí. Pasar el actor en la
vista sin arreglar eso asignaría la tarea a otro mientras en pantalla se mueve el fundador —
una mentira visible, y peor que no haberlo tocado. Generalizar el caminante es el incremento
siguiente, y es el grande: 257 referencias a `_journeys.*` en un fichero de 4619 líneas, de
las cuales sólo 18 pasan por el diccionario general. El fundador no es un caso especial del
sistema de viajes; es una segunda implementación aplanada del mismo `JourneyState`.


## Caminar deja de ser un privilegio

**2026-08-21** · ciudadanos, expediciones · esquema 44 (sin cambios) · 1907 pruebas superadas

Primer incremento de #90. Hasta ahora, salir de la ciudad exigía el rol `Hero`:
`CanJoinExpedition` empezaba por `IsHero`, y el despacho rechazaba con `MemberNotHero` a
cualquier miembro que no lo tuviera. El fundador lo tenía de nacimiento; **todos los demás
necesitaban que el jugador se los concediera** con una incorporación explícita antes de poder
dar un paso fuera.

Ahora la pertenencia a una expedición es **disponibilidad, no identidad** (`DEC-0037`): lo que
impide salir es una herida, un compromiso que ya se debe, o las constantes vitales. Nunca
quién eres. `MemberNotHero` desaparece porque era un fallo inalcanzable en cuanto la
condición se fue.

Medido, y es la parte que importa: el arnés `ObservableCombatReachTests` **necesitaba dos
incorporaciones** para que una ciudad de tres pudiera despachar a alguien que no fuera el
fundador. Quitadas, los números salen **idénticos** —600 salidas, 1923 peleas, 3,21 por
salida, mismas causas de parada— con cero concesiones de rol. La puerta no protegía nada;
sólo hacía que la ciudad pareciera necesitar permiso.

Queda en pie el resto de #90, y ahí está el trabajo de verdad: el macro sigue modelando **un
solo caminante** (`_heroIsGatheringOutsideHome`, `_heroAmbientRoute`, y sólo pregunta
`GatheringTaskFor(heroId)`) aunque el dominio ya sepa quién recolecta, y la selección
observada sigue fijada al fundador. Nota abierta: `TryIncorporateHero` concede ahora un rol
que no abre ninguna puerta.


## Un solo combate, se mire o no

**2026-08-21** · contrato · esquema 44 (sin cambios) · 1907 pruebas superadas

Este incremento no cambia nada que un jugador pueda ver todavía: es `DEC-0037`, y está aquí
porque el combate construido llevaba meses sin ejecutarse y la alternativa era seguir
ampliándolo sin conectarlo.

Dos reglas quedan grabadas: **no existe «20 ticks por combate»**, y **el combate observado y
el no observado son el mismo combate**. La duración se deriva de lo que ocurre —vida, daño,
ataques, cooldowns, estados, eventos— y nunca se asigna; el DPT vuelve a ser lo que era, una
estimación de capacidad, no una forma de decidir cuánto duró una pelea. El encuentro autoral
con el espíritu del fuego usa el mismo modelo que cualquier combate posterior: conserva su
papel narrativo y pierde el privilegio mecánico.

El combate no espera al jugador. Ataques básicos y cooldowns avanzan mire alguien o no; abrir
la vista no enciende el sistema, añade **habilidades activas** en tiempo real, disponibles por
cooldown, con su animación disparada al instante y reflejando la acción real. El objetivo no
se pincha: sale de reglas configurables —frontal, trasero, melee, ranged— como se configura
el patrón de una unidad, sin que esto se vuelva un tower defense.

Y el fundador deja de ser especial por decreto: es **autoral, no privilegiado**. Su única
diferencia es haber sido construido a propósito en vez de generado.

Lo que la decisión deja escrito y cuesta trabajo: el batcher ya se desactiva mientras hay una
sesión de combate viva, así que con un solo modelo tendrá que **avanzar el modelo real por
lotes** en vez de aproximarlo —aproximarlo es la divergencia que `DEC-0036` ya había
rechazado— y una activación de habilidad es una entrada que hay que registrar para que un save
se rehaga en el mismo sitio. Issues #91 (el combate) y #90 (selección de acciones y
desacoplar al fundador, que va primero).


## Cuántas peleas vería el combate que ya está construido

**2026-08-21** · combate, expediciones · esquema 44 (sin cambios) · 1907 pruebas superadas

`Domain/Combat` es un modelo completo —técnicas, efectos de estado, catálogo de enemigos,
estado espacial, factores de condición— y `CityWorld.UsesObservableCombat` sólo lo admite
cuando **el fundador recorre el Rastro del Espíritu, solo**. Todo lo demás se cobra
`AbstractEncounterTicks` y no toca una línea de ese modelo. Si eso es el privilegio
deliberado de un hito autoral o un accidente de la apertura es una decisión de diseño, y no
se puede argumentar en prosa: depende de cuántas peleas mostraría cada regla.

Medido sobre 20 semillas y 1200 salidas: **4114 peleas, 3,2–3,7 por salida, cero
alcanzables por la regla vigente.** Con una ciudad de tres la única regla que descarta algo
es «que el fundador vaya dentro», y baja al 48,6 %.

Dos cosas que el arnés destapó y que no se buscaban:

- **Una ciudad con raciones para dos partidas no puede mandar ni una.** Depositar comida
  para dos llena la bodega, y una bodega llena es un rechazo de salida
  (`InsufficientReturnCapacity`): 20 de 20 semillas, al primer despacho. Es la issue #85
  ocurriendo, no una hipótesis.
- **Una pareja nunca sale.** En 600 rondas con tres héroes incorporados, la composición fue
  600 en solitario y **cero en compañía**: 437 veces sólo dos podían salir a la vez, porque
  quien acaba de volver está herido y la recuperación es una acción manual del jugador. Los
  cuatro huecos de vanguardia existen; la gente para llenarlos, en la práctica, no.


## El editor sube a 4.7.2, y la CI deja de estar roja antes de existir

**2026-08-21** · herramientas, integración continua · esquema 44 (sin cambios) · 1906 pruebas superadas

Actualizar el editor a **Godot 4.7.2** rompió en silencio casi todo lo que lanza el motor.
Nueve sitios llevaban la versión metida en el nombre del fichero: cuatro herramientas
(`New-SessionSnapshot`, `Test-GodotBoot`, `Import-GameAssets`, `Show-LongTerrariumProbe`),
cuatro comandos documentados en `visual-regression.md`, y el pin de la CI. Ninguno podía
avisar de nada: apuntaban a un `.exe` que ya no existía.

Ahora la resolución vive en **un solo sitio**, `tools/Get-GodotPath.ps1` — argumento
explícito, `$env:GODOT` (la variable que exporta la acción de CI), la build instalada más
nueva bajo `C:\Tools\Godot`, y `godot` en el PATH. Compara versiones parseadas y no
cadenas, porque un orden alfabético pone 4.7.10 antes que 4.7.2, y busca sin recursión para
que la copia de respaldo guardada en un subdirectorio no gane la comparación. Una ruta que
ya no existe **cae al candidato siguiente** en vez de morir, así que la próxima
actualización del editor no será un cambio de nueve ficheros: no será ninguno.

Y por el camino, algo peor: **la CI estaba roja y no había forma de verlo**. El gate compila
con `-warnaserror`, el `.sln` de `game/` incluye el proyecto de pruebas, así que cuatro
advertencias xUnit de los tests de ayer eran cuatro *errores* en CI. Nada se había empujado,
así que el pipeline nunca corrió y nadie se enteró. El check que documenta el contrato
—`dotnet build` a secas— es más débil que el gate, y esa diferencia es exactamente por qué
no se veía desde local.

Medido con 4.7.2: build 0 errores y 0 advertencias con `-warnaserror`, 1906/1906, arranque
headless limpio, contexto de agentes 486/486, catálogos 1110/345.


## El primer vecino llega andando

**2026-08-21** · ciudadanos, expediciones · esquema 43 → 44 · 1906 pruebas superadas

Hasta ahora la única forma de dejar de ser una ciudad de una persona era **construir una
institución**: consistorial, que pide seis piedras, que piden una cantera. Medido ayer: la
cadena funciona, pero una ciudad de uno tenía que levantar un edificio de gobierno antes de
poder tener a nadie a quien gobernar.

Ahora, cumplidas las salidas que el hito pide, **una salida ordinaria vuelve con alguien**
(`DEC-0036`, capa 2). Medido: cae en la cuarta salida, el día 2. La crónica dice quién y
desde cuántos metros vio el fuego, porque llegar a una carpa en medio de la nada hay que
explicarlo — y lo que se ve es la hoguera.

Dos condiciones que no son burocracia:

- **La hoguera encendida.** Nadie camina hacia una carpa; camina hacia una señal. Es lo que
  el canon dice de la fogata desde el principio y no se usaba para nada.
- **Que haya dónde quedarse.** Salió de la primera corrida: el vecino llegaba y no se podía
  acoger, porque un campamento con hoguera y despensa aloja a cero. Un encuentro que nadie
  puede aceptar es un callejón sin salida, no una decisión.

Y por fin se puede decir **no**. Faltaba entero: el panel sabía aceptar y nada más, así que
una persona que nadie quería esperaba para siempre — y como un prospecto pendiente bloquea
al siguiente, ignorar a uno **congelaba la población de la ciudad** para el resto de la
partida. Ahora hay «Dejarle seguir camino», la crónica lo registra, y el hito no vuelve a
dispararse: quien dice no, dice no.

**Verificado con un click de verdad**, un día después y con el escritorio tranquilo: el pase
de ayer dejó a deber la pulsación porque el arnés se negó tres veces a traer la ventana al
frente. Ahora está disparada en 1280×720 y 1920×1080 — el prospecto desaparece, el botón de
rechazo desaparece con él, «Reclutar ciudadano» cae a deshabilitado porque ya no hay a quién
reclutar, la población se queda en 1/5, y la crónica firma el recibo: «Rovan siguió su
camino». Esa línea es la parte que una prueba de dominio no puede dar, porque demuestra que
la pulsación llegó al botón y no a un ancestro que filtra el input.

Ir **a buscar** gente sigue necesitando consistorial —no se manda por alguien sin tener
dónde recibirlo—, pero encontrar a alguien en un camino andado por piedra no es una
búsqueda.


## Cómo se gana población queda decidido

**2026-08-21** · contrato · 1898 pruebas superadas (sin cambios de comportamiento)

Este incremento no cambia nada que un jugador pueda ver: es un contrato, y está aquí
porque la alternativa era volver a mezclar la progresión de población con el sistema
probabilístico general cada vez que el tema apareciera.

Cuatro capas (`DEC-0036`): la primera expedición como hito determinista, el primer Citizen
como **evento dirigido dentro de una salida ordinaria**, los siguientes como encuentros en
el camino, y la llegada espontánea a la ciudad como excepción rarísima que escala con el
desarrollo del asentamiento y no con el tiempo que la partida lleve encendida.

Y una regla dura, con dos razones que no son de balance: **no se tira por tick**. Una
tirada por tick volvería no-quiescentes todos los ticks, así que el salto offline dejaría
de poder saltar nada —una puesta al día de días serían millones de ticks paso a paso— y no
podría sembrarse de estado persistido, porque una frontera tiene número y un tick dentro de
un lote no tiene identidad. La pregunta se hace al amanecer, que es la frontera que el lote
ya respeta.

Lo que hacía falta para que la ficción aguantase ya estaba escrito y sin usar: la fogata es
**una señal y no progreso**, el arco pone *recibir a otra persona* antes de formar un
asentamiento, y la anomalía se vio desde todo el continente — hay gente cuyo instrumento
apunta aquí. Nadie llega por el alojamiento; una carpa en medio de la nada no es la oferta,
es el precio.

Y una medición que conviene tener antes de implementarlo: la única puerta abierta hoy
**funciona entera** —sitio fundacional terminado, cantera, seis piedras, consistorial, salida
de contacto, aceptar— y el alojamiento no es el límite, porque el sitio fundacional aloja a
cinco. Lo que no tiene es **ninguna rareza**: una salida de contacto trae a alguien salvo
contratiempo, y un grupo descansado no saca contratiempos. Así que las cuatro capas no sólo
añaden puertas: tienen que **sustituir una puerta gratis**. `PopulationReachTests` lo camina
y lo deja fijado.

Implementación en #87 (primer Citizen), #89 (encuentros) y #88 (llegada espontánea).


## Dos partidas fuera a la vez, y un salto offline que ya no se come el camino

**2026-08-20** · expediciones · 1898 pruebas superadas

La ciudad no podía tener dos expediciones en marcha. No por diseño: un `foreach` en
`StartExpedition` rechazaba cualquier despacho si había una activa, y el panel escondía
**toda** la superficie de preparación mientras alguien estuviera fuera. Con salidas de una
tarde eso no se notaba; desde que una salida profunda puede estar fuera varias jornadas,
significaba que la mitad exterior del juego se apagaba durante días.

Ahora hay un solo sistema de expediciones que sostiene tantos viajes como gente haya para
mandar. Lo que acota no es un cerrojo de ciudad, es lo que ya acotaba: quien está fuera es
un compromiso exclusivo —nadie va en dos partidas— y una fuente la reserva la partida que
va a trabajarla —dos partidas no pueden trabajar la misma—. El cerrojo no añadía nada a
ninguna de las dos.

Lo que un jugador puede hacer ahora y antes no: **preparar y despachar una segunda salida
mientras la primera camina**. El menú lo dice en una línea («En marcha: Recolección de
comida cercana, Búsqueda de madera caída») y el riel las lista con su tarjeta cada una.

**Y un defecto de determinismo que este cambio destapó.** El lote offline pedía a cada
expedición cuántos ticks faltan para su próxima frontera y **descartaba los ceros** con un
`Where(remaining => remaining > 0)`. Pero cero no significa «no tengo frontera», significa
«párate aquí»: un grupo justo en el borde del tramo que acaba de cruzar, o en una pelea
abstracta que vence este mismo tick. Medido con dos partidas en marcha, la sesión viva
andaba una de ellas 512 px mientras la puesta al día andaba **7.680** — porque tras el
primer borde saltaba todos los tramos siguientes en vez de tirarlos. El patrón correcto ya
estaba dos líneas más abajo, para los viajes de ciudadanos.


## Al volver, la expedición se cuenta

**2026-08-20** · expediciones, presentación · 1892 pruebas superadas

Una expedición se configura y se resuelve sola, así que lo único que el jugador puede
hacer con ella es **entenderla después** — y no había dónde. La crónica decía «regresó
con +8» y nada más: ni que el camino tardó una hora y media más de lo estimado, ni que
dos peleas lo frenaron, ni si volvió por hambre o con lo que fue a buscar.

Ahora, al llegar, un resumen dice de un vistazo:

```text
Búsqueda de madera caída
Volvió con lo que fue a buscar.
8 de 8 · 368 m andados · 2 horas 44 minutos

El camino
Estimado al partir: 1 hora 12 minutos
Encuentro:            +8 minutos
Encuentro:            +8 minutos
Buscarlo:       +1 hora 16 minutos
Tardó: 2 horas 44 minutos (+1 hora 32 minutos)

Quién volvió
Aster — sin heridas, 85 % de vida
```

Dos reglas lo gobiernan, y las dos salieron de mirar la captura y no el código:

- **La vista no calcula ni deduce.** Los tiempos, los eventos y la diferencia los escribió
  el dominio mientras el grupo andaba, así que el resumen no puede contar una historia que
  el viaje no tuvo.
- **La cuenta cuadra.** La primera versión enseñaba dos encuentros de ocho minutos contra
  un retraso de noventa y dos, y dejaba al lector con una suma que no sale. El resto era la
  búsqueda en sí —una estimación de recolección se proyecta de las probabilidades del
  camino, y un grupo que tuvo que andar más para llenar la bolsa llega tarde por una razón
  que ningún evento va a llevar— y ahora es una línea con nombre.

Y una limitación por escrito: es el relato de una sesión, no un registro restaurable. La
descripción de una salida terminada no se persiste a propósito, así que una ciudad reabierta
no tiene resumen que mostrar. Hay una prueba que lo fija, para que el día que deba sobrevivir
sea una decisión y no una sorpresa.


## El regreso dice por qué, y el hambre del camino no habla como la de la ciudad

**2026-08-20** · expediciones, presentación · 1887 pruebas superadas

Hoy el camino ganó tres formas de decidir un viaje —la comida por jornada, la jornada
que no se puede pagar, la fuente que está más lejos de lo que se lleva— y el jugador no
veía ninguna. Volver con lo que buscabas y volver por hambre se seguían viendo igual.

- **El riel dice el motivo.** `TurnedOnSupplies` estaba proyectado desde #77 con un
  comentario que decía *«una superficie que muestra un giro tiene que poder decir por
  qué»*, y sólo lo leía el menú de despacho. La tarjeta del riel —que es donde se mira
  un viaje— mostraba `Regresando` y nada más. Ahora dice: «Dio la vuelta: la comida no
  habría alcanzado para volver.»
- **Un defecto de esta misma tarde, corregido.** Una partida que amanece sin comida en
  el camino escribía el evento de la **ciudad**: «Escasez de comida: 1 residentes se
  quedaron sin comer» — falso sobre los residentes, que estaban en casa comiendo, y
  falso sobre el grupo, que estaba a dos jornadas. Tiene su propio evento y su propio
  texto.
- **Y se puede ver.** Fixture nuevo `expedition-turned-hungry`: bodega vacía, salida
  tarde en el día, y un grupo que gira porque el camino de vuelta más su colchón ya no
  caben antes del amanecer. Es el estado que la regla de comida existe para producir y
  del que no había ni una captura.

Medido de paso: el evento de carencia es **difícil de alcanzar a propósito**. Una salida
de varias jornadas come una ración por amanecer y el juicio la manda a casa **antes** de
la comida que no podría pagar, así que la última ración es el colchón que la trae y no la
que se perdió. Eso es la decisión de producto que tomaste, y ahora hay una prueba que la
fija.


## Una fuente tiene sitio, y por fin la profundidad se ve

**2026-08-20** · expediciones · esquema 42 → 43 · 1885 pruebas superadas

«Peligro y recompensa crecen con la profundidad» estaba construido y **no se
observaba**. La causa no eran las cifras: un objetivo acotado sólo por una cantidad
termina en torno a un décimo del eje sea cual sea el eje —cerca de la ciudad el hallazgo
es más probable, la bolsa se llena antes, y las dos cosas se cancelan—, así que los
extremos profundos de las tres curvas eran inalcanzables. Medido: acortar el eje de seis
veces la ruta autoral a una vez movió las fuentes abiertas por salida de 0,675 a 0,692.
Nada.

Ahora **lo que se encuentra caminando se queda donde se encontró**, y una salida enviada
a esa fuente tiene que llegar hasta allí: el camino más cerca no tiene nada para ese
recado. No es un techo — el grupo sigue andando hasta tener su cantidad y sigue sin
máximo.

Lo que un jugador puede ver ahora y antes no:

- **La profundidad paga.** Media por salida: 10 % → **20,3 %** del eje. Con la fuente
  más allá del 50 % del eje, una salida llega al 56 % con 14 peleas y abre 4,9 sitios;
  antes ninguna salida pasaba del 12 % por mucho que se movieran las cifras.
- **El reconocimiento es acumulativo.** La primera fuente que abre el camino queda a la
  profundidad donde se encontró; la salida que va a trabajarla gasta su camino allí, y lo
  que encuentra queda más lejos todavía. La frontera se empuja sola.
- **El menú lo dice.** Una fuente que está en el campo declara a cuántos metros, y que
  más cerca no hay. Una fuente cercana no dice nada, porque no hay distancia que avisar.

Las dos fuentes con las que empieza la ciudad están a distancia cero — son el suelo junto
a la puerta — así que la apertura no cambia.

Lo que se movió más de lo que el pilar describe, y conviene decirlo: los sitios
disponibles al despachar pasaron de 1,49 a **2,88** contra un tope de cuatro, y las
fuentes abiertas por salida de 0,675 a **1,014**, o sea que la ciudad ya reemplaza lo que
gasta. El bucle sigue dando 60 salidas en las veinte semillas, así que nadie se queda sin
sitio; si eso es demasiada elección es una decisión de balance, y los extremos lejanos de
las curvas son por primera vez alcanzables como para que tocarlos signifique algo. El tope
además dejó de morder en silencio: el informe cuenta las fuentes que una lista llena tuvo
que rechazar.


## La comida se come por jornada, y salir no cuesta nada

**2026-08-20** · expediciones, ciudad · esquema 41 → 42 · 1876 pruebas superadas

Una ración era, en la práctica, un medidor de distancia: se cobraba por persona-tick, así
que una salida corta comía 0,12 de la única unidad que llevaba y ninguna postura de
retirada cambiaba hasta dónde se atrevía a llegar nadie, porque la aritmética estaba dos
órdenes de magnitud lejos de morder. Ahora **la comida la decide el calendario**: en el
mismo amanecer en que cada residente paga su Food, el grupo que está fuera come una ración
por miembro de lo que llevaba. La distancia decide el desplazamiento, el tiempo decide
cuándo cambia la jornada, y la jornada decide cuándo hay que comer.

Lo que un jugador puede hacer ahora y antes no:

- **Despachar con la bodega vacía.** No hay requisito de llevar raciones. Que alguien
  pueda cruzar la puerta es un hecho sobre esa persona, no sobre el estante; el riesgo
  aparece en el camino, donde se responde.
- **Que una salida no le cueste nada a la ciudad.** Si vuelve dentro de su jornada, lo
  que se llevó no salió del almacén: las comidas se descuentan del hold una a una y el
  resto se libera. Antes el suministro se comprometía entero, salga bien o mal.
- **Volver a tiempo y no lograrlo.** Un grupo que gira para no gastar otra ración y al
  que el camino retrasa cruza el amanecer igual, y come. La orden del jugador no le gana
  a eso.

Tres defectos que sólo se vieron al enunciar la regla así: la misma boca comía dos veces
—en casa y en la reserva de su propia expedición—; un forrajeo de **comida** exigía una
unidad de **Ramas** que el consumo trataba como ración; y el resultado de un combate
abstracto sumaba cinco puntos por unidad reservada, así que con la despensa llena las
peleas se habrían vuelto más fáciles. Los umbrales bajaron los cinco que una ruta de una
unidad sumaba, así que nadie cambió de probabilidades.

Medido, y es el número que desbloquea #81: un grupo sin nada en las mochilas alcanza el
90 % del eje profundo con orden de seguir y el 60 % con orden de volver —el mismo alcance
que compraba una ración con la regla vieja— y **cada ración compra un eje profundo más**
(0 → 90 %, 1 → 190 %, 3 → 390 %). `DeepDistancePx` es media jornada de caminata: ida y
vuelta al extremo profundo es exactamente una jornada de comida. El eje ya estaba
calibrado para esta regla y no para la que reemplaza.

Fuera, y por escrito: la noche todavía no es un evento sistémico y el hambre no deja
estado en el Citizen (#72, roza DEC-0011); las expediciones simultáneas siguen bloqueadas
por `AlreadyActive`.


## El menú de despacho ya muestra el escuadrón

**2026-08-19** · presentación · 1869 pruebas superadas

El canon dice, desde antes de esta semana, que la superficie de preparación muestra **cuatro
slots** con los que quedan fuera de alcance bloqueados, *«para enseñar la capacidad sin
inventar miembros»*. Estaba construido: `ExpeditionSquadStrip` y `ExpeditionSquadSlot`, con
estados, retrato, nombre y barras. Y lo consumía la **vista de la expedición en marcha** —
es decir, aparecía cuando el equipo ya no se podía cambiar. En el menú con el que se
despacha, el equipo seguía siendo una pila de botones de texto en un scroll.

Ahora los cuatro slots están donde se decide: el fundador en el 1 con su barra de vida, el 2
vacío, el 3 y el 4 bloqueados. Un slot ocupado se vacía pulsándolo. El roster de abajo deja
de ser el mecanismo de selección y pasa a ser lo que siempre debió: de dónde se elige a
quién poner y dónde se lee por qué alguien no puede ir.

Dos cosas que salieron al hacerlo, las dos de la misma familia:

- **el mismo héroe tenía dos controles** que hacían lo contrario — el slot lo quitaba, el
  botón del roster lo ponía. Quien ya va desapareció de la lista;
- y entonces la lista se quedaba **vacía y con borde**, que lee como algo que no cargó. Ahora
  dice por qué está vacía.

Lo que sigue fuera, y el canon lo llama explícitamente *vanguardia futura*: formación,
posiciones, roles, prioridades y equipo por miembro. Esto es la capacidad y la elección de
quién va.

## La postura de retirada por fin decide algo

**2026-08-19** · expediciones · 1869 pruebas superadas

`ExpeditionRetreatPosture` se leía en **un** sitio: si dar la vuelta tras una pelea perdida.
Así que el jugador podía configurar cuánto riesgo tolera y eso no cambiaba **hasta dónde se
atrevía a llegar nadie**. Era un ajuste, no una decisión.

Ahora es la política del juicio de viabilidad: el colchón de comida que el grupo se reserva
para el camino de vuelta depende de las órdenes que lleva. Con orden de seguir tras un
contratiempo se guarda la mitad del margen base; con orden de volver, el doble. Los dos
valores son el margen base escalado y no dos magnitudes nuevas — la relación es lo que dice
algo, y ninguno es cero, porque cero no es prudencia sino aritmética.

**Lo que no cambia todavía, y conviene decirlo:** ninguna postura altera una sola salida de
las que el juego hace hoy. Medido, un objetivo se cumple mucho antes de que la comida tenga
algo que decir —una salida come 0,12 de su única ración y el giro por comida está a 0,8—, así
que el margen, sea la mitad o el doble, nunca se alcanza. La regla es correcta y está en el
camino vivo, evaluándose cada tick; lo que le falta para morder son rutas más profundas o una
ración que apriete, que es lo que persiguen las dos issues abiertas de profundidad y de
inanición.

La versión que **sí** mordería hoy —que el escuadrón dé la vuelta por su propio estado, no
sólo por la comida— exige gastar estamina *durante* el viaje en vez de al volver, y eso es
exactamente la cadena de inanición que sigue esperando una decisión de producto. No la tomé
por mi cuenta.

## La expedición ya sale por la puerta

**2026-08-19** · presentación · 1867 pruebas superadas

El dominio siempre lo cumplió: la party sale del cero y llegar es volver al cero. Lo que
faltaba era la mitad visual — a distancia cero no había nada que dijera *aquí empieza el
mundo y ahí queda tu ciudad*, así que un grupo que salía y uno que volvía veían exactamente
lo mismo, terreno genérico reciclado.

Ahora el camino dibuja el borde del asentamiento en su extremo: dos postes con un dintel
encima y un muro que corre hacia dentro. Está anclado al cero del mundo, así que es un
**lugar**: salir lo desplaza a la izquierda hasta perderlo, y volver lo trae exactamente a
donde estaba. Llegar es un hecho visual y no sólo que la barra se acabe.

El dintel no es adorno: sin él las tres piezas se leían como tres siluetas sin relación, y
con él se lee una puerta. Verificado en pantalla al 1% de ruta, con el grupo justo a su
derecha — es decir, fuera.

Lo que no rompe: la puerta **no posee chunk**, por el mismo motivo que la silueta del
horizonte no lo posee — el reciclador trabaja con tramos intercambiables y éste es el único
que no lo es. Y se planta en la fila trasera como el resto del decorado, así que el grupo
camina por delante. Al otro lado no hay nada dibujado a propósito: el mundo a distancia
positiva es el mundo al que van, y poner muro ahí diría que la ciudad los rodea.

Sigue siendo geometría de relleno, no arte: rectángulos en la misma idiom que las siluetas
del horizonte, pendientes de un sprite propio.

## La condición de un ciudadano deja de tener dos autoridades

**2026-08-19** · ciudadanos · schema v41 · 1863 pruebas superadas

`ConditionFactor` se guardaba en el ciudadano **al lado de las causas de las que se
deriva** —salud, cansancio, herida— y nada lo recalculaba. Consecuencias reales, no
teóricas: un ciudadano herido después de la última preparación de combate conservaba la
condición de una persona sana hasta que algo volviera a preguntar, y un save escrito antes
de un cambio de regla cargaba con un factor que sus propias causas ya no producían. Eso ya
había pasado: `DEC-0018` cambió de qué se deriva la expresión de combate y los saves
anteriores cargaron con otra.

Ahora se **deriva al preguntar** y no se guarda en ninguna parte. Una herida o un turno de
cansancio se ven en el número en el momento, y el save no lleva el resultado: lleva las
causas, que es lo que sí es un dato. `DEC-0033`, esquema v41.

Y el cansancio se lee de la **estamina**, no de un número de fatiga de combate. La fatiga
es un hecho sobre una pelea y no sobrevive a ella; la estamina es la mitad que persiste, se
recupera, y ya tiene un tope que una herida baja. Así que el peaje de una expedición se
cobra contra la estamina — que es lo que hace que **dure** más allá del camino de vuelta en
vez de evaporarse la próxima vez que algo preguntase. Eso era exactamente lo que quedó
destapado al cobrar el camino ayer.

De la lista de aquella issue, lo único que sigue sin contribuir es el hambre, y no por
olvido: la cadena de inanición todavía no existe. Cuando exista entra por esta derivación y
no por una paralela.

Queda una cosa fea a propósito: el registro que guardaba el factor sigue llamándose
`CurrentHealthAndCondition` y ya es más ancho que lo que contiene. Renombrarlo toca sesenta
y pico sitios y nada más, así que va en su propio cambio en vez de esconderse dentro de
este.

## Andar cuesta, y se paga en la moneda que ya existía

**2026-08-19** · expediciones · ciudadanos · 1861 pruebas superadas

Andar no costaba nada personal. La escala anterior cobraba cansancio y experiencia de
Supervivencia por **segmento** —una cuenta fija por salida— y la salida que contaba dejó de
existir cuando se quitó el techo de distancia: un camino que puede tener cientos de tramos
no tiene un número fijo de nada. Traducir la constante la habría multiplicado por veinte,
no convertido, así que se dejó en cero con el motivo escrito y esperando una decisión.

La decisión no necesitaba una unidad nueva, porque ya había una. El coste se cobra por
**persona-día fuera de la ciudad**, leído de `MemberTicksAway`: ya se persiste, ya se cobra
por miembro, y ya es el denominador de la ración. `DEC-0027` reutiliza el apetito de la
propia ciudad por exactamente este motivo — dos números para una misma ausencia se separan
la primera vez que uno se mueve. Hambre, cansancio y lo que el camino enseña los paga la
misma cosa: estar ahí fuera.

El ritmo del cansancio tampoco se eligió: está anclado en el suelo de la condición, y la
frase que hace es su justificación — **un día entero fuera es exactamente lo que hace falta
para llegar al suelo**. Una jornada a pie en el borde de lo que la ciudad conoce deja a
alguien deshecho; un recado de media hora cuesta la veinteava parte. Medido, una salida sale
por unos doce puntos de cien y un par de puntos de Supervivencia.

Y algo que salió al cobrarlo, que conviene decir en voz alta: **el cansancio no se acumula
entre salidas.** El ciudadano guarda el factor de condición resultante y no la fatiga que lo
produjo, así que se ve al volver y desaparece la próxima vez que algo lo derive. Es el mismo
defecto que ya estaba anotado en la issue del factor de condición: el factor se persiste
como segunda autoridad al lado de sus propias causas. Cobrar el camino no lo causó, lo
destapó.

El bucle no se movió: 20 semillas, 60 salidas cada una, 1,49 sitios entre los que elegir.

## Un encuentro que nadie mira ya cuesta algo

**2026-08-19** · expediciones · 1859 pruebas superadas

Sólo la ruta autoral tiene combate observable. Todas las demás salidas resolvían su
encuentro de forma abstracta, y sin sesión no había estado por miembro: un grupo podía
encontrarse con algo, salir peor parado y **volver intacto y sin haber aprendido nada**.
«El peligro crece con la profundidad» no tenía consecuencia fuera de una sola ruta — el
mismo argumento que ya justificaba que una pelea abstracta cueste ticks.

Ahora, sin sesión, las consecuencias se derivan del resultado: peor resultado, más peaje,
y ninguno cero. Un grupo que se encuentra con algo vuelve tocado y con lo aprendido del
arma que llevaba.

La parte delicada era no curar a nadie por descuido. El peaje se expresa como
**proporción de lo que el grupo tenía**, no como un valor absoluto que ese código no puede
calcular, y aplicar un resultado **nunca sube** la salud: curar es trabajo del refugio y
tiene su propio camino. Sin esa regla, la proporción escalada sobre el máximo del
ciudadano le habría devuelto salud al que salió herido.

Las heridas siguen sin reportarse por ahí, a propósito: un contratiempo ya pasa por
`WoundRules.CanCityCarryWound`, que pregunta si la ciudad puede tratar una herida antes de
registrarla. Una segunda fuente sin ese guardián heriría a un fundador que nadie puede
cuidar.

El bucle no se movió: 20 semillas, 60 salidas cada una, 1,49 sitios entre los que elegir.

## El panel de expediciones deja de ser un párrafo

**2026-08-19** · presentación · 1857 pruebas superadas

Con una expedición en curso, el panel del macro apilaba cuatro líneas de prosa del
mismo peso y del mismo color —horario, orden activa, fase, y una frase sobre la ruta
territorial que el jugador no podía usar para nada— dentro de un cuadro fijo de
600×560 cuyo contenido ocupaba el quinto superior. Y no mostraba nada del modelo que el
rail lateral llevaba semanas proyectando: ni objetivo, ni profundidad, ni suministro
restante, ni por qué había dado la vuelta.

Ahora se lee en el orden en que hace falta: **el nombre**, luego **a por qué fue**
(*3 de 8 madera*, o el punto al que camina), luego los **hechos** —profundidad,
suministro y, último y marcado como estimación, cuándo se la espera—, la **fase** como
insignia, la barra, y la postura configurada al final como pie. El cuadro se ajusta a su
contenido. La frase de territorio se fue.

Los hechos son literalmente los del rail: el panel llama a la misma construcción de fila
sobre el mismo elemento de la proyección, así que las dos superficies **no pueden**
discrepar sobre una misma party. Antes describían la misma expedición dos veces, una con
el modelo nuevo y otra con el viejo.

Dos cadenas en inglés salieron de paso, y las dos por el mismo motivo: su literal era su
propio identificador de catálogo, así que una traducción que faltaba parecía una clave
sana. La cabecera **`Team`** —ahora *Equipo*— y el resumen de objetivo, que además
describía cosas que ya no son verdad: la escala de retorno por resultado de encuentro
que `DEC-0026` eliminó, y una duración declarada que dejó de ser una promesa cuando la
expedición empezó a llegar cuando termina de andar. Ahora dice lo que se puede saber
antes de comprometerse: a por cuánto va, lo que cuesta, y cuánto puede traer.

Lo que **no** quedó observado: la línea del resumen material. En el slot vivo todas las
fuentes están gastadas y en el fixture nuevo el Almacén no está terminado, así que sólo
renderiza la variante del rastro del espíritu. Falta un fixture con la Caché hecha.

Y una cosa que la issue daba por defecto y no lo era: el `(x)` de *«Exploración (x)»* es
el nombre del fundador de ese slot, que se llama `x`.

## La tarjeta de expedición ya se puede firmar mirándola

**2026-08-19** · presentación · 1857 pruebas superadas

`ExpeditionCompactCard` —fase, miembros, suministro, progreso y tiempo estimado de cada
expedición en curso— no tenía cobertura visual real. El contador ya decía
`EXPEDICIONES · 1`, pero con el acordeón cerrado la tarjeta no se dibuja, y el único
fixture que lo fuerza capturaba **`Encuentro` al 25% bajo el nombre `outbound`**.

La causa: el fixture avanzaba una fracción de la duración declarada —un cuarto para el
encuentro, la mitad para el objetivo—, que era la forma correcta cuando una fase era un
trozo de reloj. Las fases son lugares del camino desde `DEC-0025`, así que la fracción
sembraba la fase que la aritmética tocase; y el mundo **no se puede pausar por diseño**,
así que los dos o tres ticks entre la siembra y el disparo la movían otra vez. Un fixture
llamado *activo* que captura una expedición ya vuelta es peor que no tenerlo: la
comprobación path-gated pasa en verde sin haber mirado nada.

Ahora el fixture **camina hasta estar en la fase que su nombre promete** y grita si no
llega, y la ruta es lo bastante larga para que el tiempo que tarda el arnés en asentarse
no cruce una frontera. Dos fixtures nuevos abren el acordeón en el encuentro y en el
regreso, así que las tres fases que la tarjeta cambia por dentro se revisan: *En camino*
0%, *Encuentro* 25%, *Regresando* 50%, con profundidad, suministro y el chip de tiempo
legibles. Ese chip es exactamente lo que no se pudo observar cuando se abrió la issue.

`resolved` y `empty` se comprobaron uno contra el otro y son distintos de verdad: el
primero muestra el arco entero en la crónica y `piedra 1` en el almacén, el segundo
`REGISTRO · 0` y nada guardado.

## Recolectar dura, y ahora se ve durar

**2026-08-19** · ciudad · schema v40 · 1857 pruebas superadas

Recolectar era instantáneo: el grupo llegaba, la vista llamaba a la recolección en ese
mismo tick con la cantidad escrita en el sitio de la llamada, sonaba una animación de un
solo golpe y la madera ya estaba en el almacén. Construir, en cambio, tiene progreso
real por ticks, así que las dos actividades se leían como cosas de distinta naturaleza y
la culpa del coste parecía del desplazamiento.

Ahora la orden se acepta al darla, el grupo camina, y al llegar **empieza un trabajo**
que avanza con el reloj de mundo, con una barra sobre la cabeza de quien trabaja. El
recurso deja el suelo y llega al almacén sólo al completarse, y la cantidad que llega es
consecuencia del trabajo hecho.

Es estado de mundo y no de vista, que es lo que lo hace real: `GatheringTask` se
persiste, así que cerrar el juego a mitad de una recolección ya no la pierde, y una
puesta al día offline la termina igual que una sesión abierta — el lote se detiene en el
tick en que acaba, como ya hacía con una cosecha o un viaje. El compromiso es exclusivo
por el mismo modelo que el trabajo y la construcción, y la ciudad lo cuenta como
trabajo: dejarlo fuera de la cuenta hacía que recolectar pareciese gratis al lado de un
turno.

Tres cosas salieron al hacerlo, y ninguna se habría visto leyendo el código:

- **el validador del save rechazaba el compromiso nuevo** con «el compromiso del
  ciudadano no concuerda con el estado del mundo». Un round-trip lo encontró;
- **el batcher offline se saltaba la recolección entera.** Una ciudad cuya única
  actividad era alguien recogiendo ramas tomaba el camino rápido de mundo inactivo, y el
  trabajo no avanzaba nunca — sólo al ponerse al día, no al jugar;
- y la orden **escondía el motivo del rechazo**: colapsaba todo en «ese nodo no está
  disponible», así que a quien sólo le faltaba un hacha se le mandaba a mirar el árbol.
  Ahora cada rechazo conserva su razón y reutiliza los mensajes que el menú ya mostraba.

Verificado en pantalla con el fixture `gather-activity`: el fundador camina, se queda
trabajando con la barra visible mientras pasa el tiempo de mundo, y la barra desaparece
al terminar. Lo que **no** pude confirmar en pantalla es el depósito: esa ciudad todavía
no tiene Caché, así que la carga la lleva el fundador y el panel de recursos no la
muestra. Eso lo fijan las pruebas.

## La ciudad ya no se queda sin ningún sitio al que ir

**2026-08-19** · expediciones · balance · 1847 pruebas superadas

El instrumento de ayer decía que el bucle encogía. Medido en serio —veinte semillas,
dispatch hasta quedarse sin nada— era peor de lo que el neto sugería: una ciudad
conseguía entre **2 y 7 salidas** antes de no tener a dónde ir, y en una de las semillas
el camino no abrió **ni una** fuente.

Probé arreglarlo con la cifra, que era el plan. Subir la probabilidad de descubrimiento
mueve la media —de 0,675 a 0,79, 0,90, 0,97 fuentes por salida— y **nunca movió el peor
caso**: en todos los valores probados alguna semilla seguía dejando a la ciudad seca en
dos salidas. Con una reserva inicial de dos fuentes, dos caminos malos la agotan sea cual
sea el ritmo. La probabilidad gobierna la deriva; la reserva inicial gobierna la ruina.
Y empujar el ritmo hacia una por salida hacía las buenas partidas ilimitadas, así que la
misma cifra que arreglaba el suelo destruía la escasez.

Así que el suelo es explícito: **el grupo que gasta la última fuente material vuelve
sabiendo dónde hay otra.** Con eso, las probabilidades originales se quedan intactas y
las veinte semillas corren indefinidamente con **1,49 sitios de media** entre los que
elegir. Casi siempre uno, a veces dos, ninguno nunca. La profundidad compra la
**elección**, no la supervivencia. `DEC-0031`.

No es un respawn: nada repone una fuente gastada, el suelo revela otra tan agotable como
la anterior, con su propio viaje que pagar, y la crónica la registra como el
descubrimiento que es.

De paso, el tope de fuentes contaba la ruta autoral. Es un hito de historia que espera
disponible hasta que se camine, así que una ciudad que aún no la había andado gastaba un
cuarto de su reconocimiento en algo que el reconocimiento no puede sustituir. Ahora
cuenta sólo las materiales.

Y una cosa que la medición dejó al descubierto y no se arregla con números: la
profundidad **casi no influye**. Un objetivo de recolección termina la salida en cuanto
tiene su cantidad, así que se gira siempre a la misma distancia corta —una décima parte
del eje— y las tres curvas se recorren sólo por su extremo cercano. *Peligro y recompensa
crecen con la profundidad* está construido y no se observa. Acortar el eje no lo arregla:
probado, sube también el hallazgo, la salida se acorta y el efecto se cancela. Es un
problema de la forma de la tirada, no de sus valores.

## Las bayas vuelven a crecer; el árbol talado no

**2026-08-19** · ciudad · expediciones · schema v39 · 1844 pruebas superadas

Una ciudad podía quedarse encerrada sin haber hecho nada mal salvo perder una
expedición una vez: sin comida, sin suministros, sin poder despachar, sin comida. Ahora
el suelo alrededor de la ciudad se recupera en un límite lento — **comida silvestre,
fibra vegetal y ramas** vuelven a las unidades de las que se sacaron, hasta la reserva
que el mundo sembró y nunca más allá. La **madera de un árbol maduro y la piedra
recogida no vuelven**. Es lo que cualquiera esperaría de la cosa misma, así que no
necesita explicación en la ficción ni en la interfaz más allá de una línea de crónica
que diga que ocurrió.

Es un **suelo, no una renta**: una unidad recrecida es un sitio al que volver a
caminar, y nada llega al almacén sin la caminata. Esperar nunca es mejor plan que ir a
algún sitio, y eso es lo que separa esto de la granja que el pilar rechaza.

No toca la finitud del exterior. Una **oportunidad** de expedición sigue siendo finita
y sigue quedándose gastada: `DEC-0029` gobierna el sitio al que se manda una
expedición, y esto gobierna el suelo dentro de las parcelas de la ciudad. Eran dos
entidades distintas y confundirlas era el error fácil. Las bayas junto al muro
mantienen vivo a un fundador solo; no construyen nada. Escrito como `DEC-0030`.

`NaturalResourcePatch.Regenerate` existía desde que se escribió el modelo de parcelas,
`internal`, **sin una sola llamada**, mientras unos tests fijaban lo contrario como
regla deliberada. Ahora las dos mitades son deliberadas en vez de que una fuera un
olvido: la del árbol talado sigue en verde sin cambiarla.

Lo que esto **no** arregla, medido: el bucle de expedición sigue gastando fuentes más
rápido de lo que las abre, y el número no se movió, porque la recuperación renueva
parcelas y no oportunidades. El suelo de recuperación y el bucle que encoge son dos
problemas, y este era el primero.

## El bucle de expedición ya se mide, y lo que mide no es tranquilizador

**2026-08-19** · balance · expediciones · schema v39 · 1837 pruebas superadas

Las cifras que gobiernan el bucle estaban marcadas PROVISIONAL y no había con qué
defenderlas. Ahora la medición EG-0 libra cada salida terminada: cuántas se
observaron, **por qué giró** cada una, la profundidad que alcanzó, las raciones que
comió, lo recogido frente a lo entregado, y las fuentes que abrió frente a las que
gastó. Cada proporción del informe imprime los números crudos de los que sale, así
que una cifra sorprendente se puede comprobar en vez de creer.

Leído en una corrida real de cinco salidas seguidas, y esto es lo que había que
saber antes de tocar un número:

- **la ración no aprieta**, y por bastante: una salida se come una fracción pequeña
  de la única que lleva, y el umbral de giro por comida está casi un orden de
  magnitud más lejos. Ninguna de las cinco giró por suministro; todas por objetivo
  cumplido;
- la profundidad a la que ocurre el bucle está muy por debajo de la que la comida
  permitiría, así que el techo real hoy es *encontrar lo que se buscaba*, no
  sobrevivir;
- y las fuentes **se pierden más rápido de lo que se abren**. El bucle ya no muere en
  el tercer despacho, pero encoge. Eso es exactamente la clase de cosa que un
  instrumento tiene que decir antes de que la partida lo diga.

Los números no se escriben en la documentación a mano: se leen del informe, que sale
de una corrida. `EarlyGameMetricsTests` deja una escrita en la salida de tests para
que una decisión de balance tenga contra qué argumentarse.

De paso, el instrumento encontró un fallo en el propio informe. Una ciudad fresca
pasada de las 08:00 del primer día aparecía como *migrada, no se puede medir, tira la
corrida*: la primera noche autoral retiene el calendario, así que el amanecer todavía
no había ocurrido. El umbral era el amanecer del día uno y ahora es un día entero
después, que es lo más tarde que una noche puede retenerlo.

## Una sola expedición, y el fundador aprende de su primera pelea

**2026-08-19** · expediciones · combate · schema v38 · 1832 pruebas superadas

Había **dos** sistemas de expedición. El de la ciudad —el que el jugador despacha— y
un segundo con dos encuentros y una bifurcación que sólo alcanzaba el panel de
depuración. Los números que un revisor leía para calibrar los producía una
orquestación que ningún jugador podía tocar, así que la telemetría auditaba un juego
paralelo. Se fue.

Lo que el jugador nota: el fundador **vuelve de su primera pelea habiendo aprendido
del arma que llevaba**. Antes el mundo le escribía salud y condición y nada más; la
experiencia por técnica resuelta y por encuentro superado existía y sólo se concedía
en el panel de depuración, es decir nunca en la partida. Ahora una salida describe lo
que le hizo a cada persona y `CombatExpeditionService` lo escribe — el único escritor
sobre un `Citizen`, que era lo que la documentación ya afirmaba y no era verdad de
nadie: el mundo también escribía salud por su cuenta.

De aquel modelo sobrevive la forma, no la orquestación: `ExpeditionMemberResult`
describe la consecuencia personal, `ExpeditionConsequences` la deriva de la sesión que
el mundo ya construyó, y `ExpeditionResult` describe la salida entera —profundidad,
motivo del giro, raciones comidas, lo recogido, lo entregado, la pelea—. El panel de
depuración **observa** esa descripción y no despacha nada. Su fixture visual pasó de
capturar un cuadro vacío a caminar una salida real y capturar sus números.

Lo que deliberadamente **no** se inventó: andar sigue sin cansar y sin enseñar
Supervivencia. La escala anterior cobraba por segmento fijo, y el segmento dejó de
existir cuando se quitó el techo de distancia; traducirla habría multiplicado la
fatiga por veinte. Está en cero con el motivo escrito en el código, no en un `TODO`.
Y un encuentro que nadie mira sigue sin costarle nada a nadie, porque inventar un
resultado curaría al que salió herido.

El allowlist de frontera arquitectónica pierde una entrada: un panel que sólo lee no
muta nada.

## Andar más lejos es lo que abre el mapa

**2026-08-18** · expediciones · ciudad · schema v38 · 1834 pruebas superadas

Una ciudad nacía con tres oportunidades —comida, madera y el sendero autoral— y nada
creaba nunca otra. Medido, el bucle moría en el tercer despacho: *no queda ninguna
disponible*, con el panel informando correctamente de que todo estaba agotado. Todo lo
que este pilar ganó esta semana se ejecutaba **dos veces por ciudad**.

Ahora un tramo de camino puede tener un **descubrimiento**, con probabilidad que crece
con la profundidad, y la party vuelve con una fuente nueva que la crónica registra. La
fuente agotada no se repone jamás: lo que hace crecer no es esperar, es andar más
lejos, y andar más lejos cuesta distancia, suministro y peligro. Por eso no es una
granja.

El disparador no es batir un récord de profundidad, que fue lo primero que probé y no
funciona: con el objetivo acotado, una salida se da la vuelta en cuanto tiene su
cantidad, así que todas giran más o menos a la misma profundidad y el récord se batiría
una vez y nunca más. Una tirada del camino es el mismo mecanismo que ya usa el resto de
la exploración, no se atasca, y es determinista desde la semilla y el índice del tramo.

Un descubrimiento revela otra instancia de algo que la ciudad ya sabe trabajar, no un
tipo nuevo. La variedad por profundidad sigue pendiente.

## El almacén lleno ya no cancela la siguiente salida

**2026-08-18** · expediciones · ciudad · 1830 pruebas superadas

Una salida volvía con lo que fue a buscar —7 de 7— y llenaba el almacén de la Caché,
que tiene doce huecos. La siguiente se rechazaba con *«Libera espacio en el Almacén
para al menos el retorno mínimo»*, porque la puerta de despacho pedía sitio para el
**retorno mínimo**: el peor de los tres resultados planificados que `DEC-0026`
eliminó cuando una salida pasó a volver con lo que recogió. Con la oportunidad aún
disponible y el héroe descansado, el jugador se quedaba sin nada que hacer.

Ahora basta con que quepa **algo**: con dos huecos libres la salida se despacha, y se
la manda a por dos en vez de a por ocho — porque sin techo de distancia, una party
enviada a por ocho con sitio para dos caminaría hacia afuera por seis que no podría
entregar jamás.

Medido en cadena: comida 7/7 en 272 ticks, el héroe vuelve a estar disponible un tick
después, y la salida de madera —antes bloqueada— sale a por 3 y vuelve con 3 en 132
ticks. Después de eso las dos oportunidades quedan agotadas y no hay más: eso es
[#76](https://github.com/3FE3LE/world-of-goses/issues/76) y sigue abierto.

## Un solo paso, vaya el ciudadano a donde vaya

**2026-08-18** · presentación · 1828 pruebas superadas

Un Citizen que iba a construir se movía más despacio que uno que iba a recolectar,
y no eran dos velocidades: las dos rutas usan el mismo paso de 4 px a la misma
cadencia de caminar. Lo que difería era que una de ellas **reparte los pasos de la
ruta uniformemente** sobre la ventana de tiempo del dominio, y ese reparto trataba
como equivalentes dos movimientos que no lo son.

Cruzar una columna de fachada cuesta 8 pasos de 4 px y el dominio le concede media
tick: cuadra. Cambiar de calle costaba **un** paso mientras el dominio le concedía
1,5 ticks —96 px de profundidad, 24 pasos—, así que cada cambio de fila inflaba el
presupuesto 24 veces y estiraba el recorrido entero. Un árbol suele estar en la
propia calle del héroe; una obra suele estar en otra fila. De ahí la asimetría.

Ahora el presupuesto cobra cada movimiento por lo que cuesta, así que dos rutas a
las que el dominio concede el mismo tiempo cuestan los mismos pasos, sea el tiempo
lateral o vertical. La velocidad pertenece al movimiento y el destino no la toca.

Y el cruce **tarda en pantalla lo que se le cobra**. La animación de profundidad
pedía prestada la transición de la cámara —diez pasos a la cadencia compartida, unos
0,42 s— mientras el presupuesto retenía al caminante 1,5 s: el ciudadano aparecía en
la calle siguiente en menos de medio segundo y luego se quedaba ahí. Y una ruta sin
pacear, que espera esa animación y no el presupuesto, cruzaba calles más de tres
veces más rápido que una paceada. Esa era la diferencia mínima pero perceptible que
sobrevivió al primer arreglo.

Lo que sigue pendiente es la otra mitad: recolectar es todavía instantáneo —llegar
y el recurso desaparece— en vez de una actividad con duración y progreso como una
obra ([#75](https://github.com/3FE3LE/world-of-goses/issues/75)). Cierra
[#74](https://github.com/3FE3LE/world-of-goses/issues/74).

## Ve, explora, consigue lo que necesitamos y vuelve

**2026-08-18** · expediciones · ciudad · presentación · schema v37 → v38 · 1824 pruebas superadas

Una expedición ya no es «ve durante ocho horas hasta el punto X». Ahora el jugador
la manda a por **una cantidad** —ocho de madera— y el grupo explora hasta tenerla,
por lejos que resulte estar, y vuelve andando la distancia que recorrió. Lo que
llega a la ciudad es lo que se recogió.

**La distancia es el invariante y el tiempo es su medición**, y no al revés. El
viaje entero es una sola posición en píxeles: sube al alejarse, baja al volver, y
sólo la mueve desplazamiento real. La llegada es el tick en que se anda el último
píxel; nada la espera. Que la ida haya costado 150 ticks no obliga a nada a la
vuelta, porque el coste pertenece al paso y a lo que pase en el camino.

Eso hizo visibles tres cosas que estaban rotas y no se veían. Una **retirada** se
quedaba clavada 192 ticks en el sitio del encuentro y después volvía a 23 px/tick
—un tercio de su propio paso— porque el retorno era «la segunda mitad de la
duración» y no una distancia. Un **combate que nadie mira** se abría y se cerraba
en el mismo tick, así que encontrarse algo no costaba nada y un camino peligroso
era exactamente igual de rápido que uno vacío; ahora el grupo se planta y pelea, y
estar parado es lo que cuesta. Y las fases eran **cuartos de una duración**, lo que
tenía a la party esperando un cuarto del viaje después de una pelea ya terminada;
ahora cada frontera es un lugar del camino al que se llega andando.

**El camino no se anuncia.** Cada tramo de 512 px se tira desde la semilla de la
expedición y el índice del tramo, con hallazgo, enemigo o nada, y con el peligro y
la recompensa creciendo con la profundidad medida en distancia de mundo. Un save
reabierto encuentra el camino que ya andaba y una puesta al día offline encuentra lo
mismo, en el mismo orden, tick a tick.

**No hay techo de distancia.** El que había —derivado de la longitud declarada de la
ruta— era, medido, lo único que terminaba una salida jamás: una expedición pedida
para 8 volvía con 5,17 y once de doce corridas volvían por agotar la ruta. Sin él
vuelven con **8 de 8** y **7 de 7**, girando a unos 15.900 px de casa. Lo que limita
hasta dónde se puede llegar es la supervivencia: estar fuera come la ración de la
propia ciudad y el escuadrón se pregunta cada tick si lo que queda cubre el camino
de vuelta desde donde está. Con las cifras de hoy esa pregunta nunca dice no —una
salida se come 0,154 de una ración—, y eso queda escrito y asegurado por pruebas en
vez de descubrirse más tarde.

**Y el rail muestra lo que el jugador decidió**: la cantidad (`5 de 8`) y la
profundidad primero, el suministro después, y la hora de vuelta última y marcada
como estimación (`~2 h`), porque es el único número ahí que no promete nada. La barra
de progreso pasa a ser el objetivo y no el reloj: con tiempo transcurrido sobre
tiempo estimado, una expedición retrasada llegaba al 100 % mientras el grupo seguía
plantado en una pelea.

`DEC-0025` a `DEC-0028` recogen las cuatro reglas que esto fija. Cierra
[#67](https://github.com/3FE3LE/world-of-goses/issues/67) y avanza
[#62](https://github.com/3FE3LE/world-of-goses/issues/62),
[#63](https://github.com/3FE3LE/world-of-goses/issues/63) y
[#68](https://github.com/3FE3LE/world-of-goses/issues/68).

## Los píxeles por tick, y una expedición que llega cuando llega

**2026-08-17** · ciudadanos · expediciones · schema v36 → v37 · 1797 pruebas superadas

La entrega anterior derivó la duración de un trayecto de su distancia, y el
caracol siguió ahí. Faltaban las dos mitades que lo hacían visible.

**La primera es que presentación nunca llegó a usarla.** Los cuatro sitios que
pautan una ruta seguían pasando `CityEconomyRules.AbstractTravelTicks` — el
treinta plano — mientras el dominio calculaba la duración buena y el snapshot ya
publicaba los dos extremos de la ventana. El número derivado no tenía por dónde
llegar a la vista. Recolectar se veía bien porque una recolección no es un
trayecto de dominio: cae en la rama libre y camina a su cadencia. Asignar a una
obra caía en la rama pautada y se estiraba sobre treinta ticks fijos, cerca o
lejos.

**La segunda es que la distancia por tick estaba elegida a mano.** Cruzar una
columna de 32 px costaba cuatro ticks, y un tick es un segundo real a 1×
(`GameClock.TicksPerInGameDay = 3600`, una hora real por día de juego). Eso son
8 px/s contra los 96 px/s de la cadencia de presentación: de ahí que hubiera que
estirar la ruta, y que el caminante fuera a un doceavo de su propio paso. Ahora
`TicksPerColumn` y `TicksPerRow` se derivan de una sola constante,
`WalkPixelsPerTick = 64`, y el suelo por trayecto baja de ocho ticks a uno —
ocho, a la escala derivada, volvían a aplanar media ciudad en una única duración.

`PixelMotion` distingue las dos marchas: 4 px cada 1/16 s caminando (64 px/s) y
cada 1/24 s corriendo (96 px/s). **El invariante es el paso, nunca el ritmo.** Un
paso fraccionario rompería la rejilla de píxel, y 24 Hz × 16 px resucitaría el
tirón que quitó pasar de 12 Hz/8 px a 24 Hz/4 px.

**La expedición tenía el mismo defecto en grande.** Su ruta abarcaba unos 750 px
recorridos en 600 ticks: 1,25 px/tick, un cincuentavo de lo que la misma gente
camina dentro de la ciudad. Ahora el sendero declara **longitud** y la duración
es su consecuencia, con cada tramo derivado de lo que mide al paso de caminar.
Medidos antes iban a 133, 63 y 124 px/tick para un grupo que camina a 64.

Lo que un jugador gana: **una expedición deja de ser un temporizador con final
conocido**. La llegada se mueve. Un combate que se alarga le cobra al camino
exactamente lo que duró, y el tiempo parado peleando se descuenta de los ticks
caminados, así que un retraso desplaza los tramos en vez de estirarlos — nadie
vuelve a casa andando más despacio para cuadrar un reloj. La expedición guarda la
estimación con la que salió, la llegada real, la diferencia y el registro
ordenado de lo que la movió; la pantalla que lo mostrará es
[#59](https://github.com/3FE3LE/world-of-goses/issues/59).

El esquema sube a **v37** por esos tres campos. `MigrateV36ToV37` copia la
llegada vieja como estimación: una expedición de v36 no podía retrasarse, así que
su llegada *era* su estimación y el delta nace en cero, que es la verdad para un
viaje sin eventos. Y la validación de carga que exigía `EndTick - StartTick`
igual a la constante pasa a mirar la estimación — tal como estaba, la primera
expedición retrasada por una pelea larga no habría degradado la partida, la
habría hecho reventar al abrirla.

Una rotura de determinismo cazada por el camino:
`ExpeditionTicksUntilNextBoundary` calculaba el siguiente hito sin sumar el
tiempo cobrado, así que tras un retraso el hito quedaba en el pasado y el batcher
de progresión offline lo saltaba entero. La misma partida daba el objetivo en el
tick 1509 en vivo y en el 1802 offline.

Queda visible un salto de 64 px por tick en la vista de expedición: la cámara
toma la posición nueva de una vez en lugar de caminar hacia ella. Eran 133 antes
de esta entrega. Tiene issue propio porque la solución evidente —un bucle de
frames en el escenario— choca con el guardián que prohíbe un segundo reloj en esa
superficie.

---

## Ir lejos tarda más que ir cerca

**2026-08-16** · ciudadanos · schema v36 (sin cambio) · 1792 pruebas superadas

Un ciudadano parecía moverse a una velocidad al ir a recolectar y a otra al ser
asignado a una construcción. No había dos sistemas de desplazamiento —
presentación comparte acumulador, cadencia y función de avance para héroe y
ciudadanos—, sino **una duración fija aplicada a distancias distintas**: toda
travesía costaba treinta ticks. La duración era la constante y la distancia la
variable, que es al revés, y de ahí que el mismo paso se leyera como arrastre
hacia un sitio cercano y como esprint hacia uno lejano.

Ahora la duración **sale de la distancia y del propio ciudadano**:

```text
duración = distancia_de_rejilla / MovementSpeed
```

La geometría no hubo que inventarla: la ciudad ya guardaba fila y banda de
columnas por edificio en `ParcelPlacement`, y presentación ya las leía. Faltaba
la función que las convierte en tiempo. Cruzar de calle cuesta más que avanzar
por una frontada, hay suelo y techo, y un extremo que el mundo no sabe colocar
conserva la duración plana antigua — medir nada y llamarlo "aquí al lado" sería
mentira mayor que la constante.

**Y `MovementSpeed` deja de ser sólo de combate.** Existía como stat derivado de
`Reach` y lo leía únicamente la pelea, así que alguien construido para moverse
corría en un encuentro y cruzaba su propia ciudad al paso de todos los demás.

Calibrado para que un trayecto típico siga rondando los treinta ticks: cambia la
**forma** de la economía —lo corto sale más barato y lo largo más caro— y no su
escala. Es lo primero de
[#58](https://github.com/3FE3LE/world-of-goses/issues/58); quedan el ritmo de
presentación y la longitud real de las rutas de expedición.

## El viaje camina y el combate se desliza

**2026-08-16** · presentación · schema v36 (sin cambio) · 1782 pruebas superadas

La gramática de movimiento del juego es discreta y `PixelMotion` lo decía sin
matices: "characters and the camera advance in whole steps, **never** by
continuous interpolation". El viaje de expedición, sin embargo, no la cumplía:
redondeaba el desplazamiento del mundo al píxel entero, y a 96 px/s una rejilla
de un píxel es movimiento continuo con el error de redondeo quitado.

Ahora el mundo avanza **de zancada en zancada**, la misma cadencia de 4 px que
usa el caminante, y el caminante se dibuja en ese mismo offset cuantizado — si
se proyectase en su posición cruda contra un offset escalonado, el suelo pegaría
el tirón mientras el personaje se desliza por encima, que es la gramática
invertida y se nota más que cualquiera de los dos movimientos por separado.

**El combate es la excepción, y la única.** En cuanto empieza un encuentro la
cámara suelta la rejilla y se mueve de forma continua, y la recupera cuando se
reanuda el viaje. No es un ajuste que alguien pueda dejar encendido: sale de qué
llamada hace el escenario, así que la vuelta a lo cuantizado no necesita que
nadie se acuerde. El documento de lenguaje visual ya había reservado esta
excepción para "un futuro sistema de combate"; ahora tiene nombre.

**Y los golpes se sienten.** Sólo `Knockdown` mueve a nadie en el dominio, lo
cual es correcto y dejaba una lanzada en el pecho con el objetivo clavado en el
sitio. Un impacto ahora produce un **retroceso transitorio**, dimensionado con
la misma razón que el derribo real — proporción física del golpe contra la
estabilidad de quien lo recibe — que decae a cero y por tanto termina exactamente
donde el dominio dice. Un golpe evadido o absorbido no empuja. Dos atacantes en
lados opuestos se cancelan. Un encuentro mirado y otro resuelto sin mirar dejan
a todos en el mismo sitio.

Sin dependencias nuevas: el proyecto sigue sin `addons/` y sin una sola
`PackageReference`.

## Cada ciudad recibe a gente distinta

**2026-08-16** · ciudadanos · schema v35 → v36 · 1782 pruebas superadas

Reclutar era conocer siempre a la misma persona. Todos los ejes de un migrante
salían de `seed % catálogo` sobre su id de ciudadano, y el id del primer
migrante de cualquier ciudad nueva es siempre `2`: dos partidas distintas
recibían al mismo linaje, el mismo cuerpo, la misma afinidad y el mismo nombre.
Las tres aptitudes eran además tres entradas **consecutivas** del catálogo, así
que un perfil sólo podía ser uno de diez tríos adyacentes de los ciento veinte
que existen.

Un migrante se deriva ahora del **fundador, el tick en que llega y su id**, cada
eje de un stream independiente. No es azar libre: la progresión offline y la
reproducción de una partida guardada exigen que el mundo se rehaga de lo que
almacenó, así que sigue siendo función pura de una semilla — lo que cambia es
que la semilla lleva la ciudad y el momento.

**Y llega con oficio.** Tuvo una vida antes de la ciudad, así que trae
experiencia previa en hasta tres competencias, nunca por encima de un nivel
modesto. Aceptar a alguien pasa a ser una decisión —un cantero y un recolector
valen cosas distintas el mismo día— en lugar de añadir otro trabajador en blanco.

**Schema v35 → v36.** El save guardaba sólo el id del prospecto y regeneraba su
perfil al cargar, así que el tick de llegada tuvo que empezar a persistirse. Un
save v35 con un prospecto sin aceptar puede mostrar a otra persona al recargar:
ese tick no es recuperable de nada más en el snapshot, e inventar uno plausible
sería peor, porque afirmaría haber restaurado a la misma persona restaurando a
otra. Un migrante ya aceptado es un ciudadano real con datos guardados y no se
toca.

## Las aptitudes dejan de dar trabajo y pasan a dar aprendizaje

**2026-08-16** · ciudadanos · schema v36 (sin cambio) · 1782 pruebas superadas

La única lectura mecánica de toda la lista de aptitudes era un bonus plano al
trabajo de construcción por tick. Eso es una ventaja de producción automática
concedida por la identidad, que es exactamente lo que el pilar de linaje
prohíbe.

Una aptitud ahora **acorta el camino a un nivel** en vez de aumentar la
producción: divide la experiencia que cuesta subir. Dos ciudadanos con el mismo
nivel de cantería pican lo mismo; el que tiene la aptitud llegó antes. Es lo que
el documento de ciudadanos venía describiendo desde el principio — "aptitud:
facilidad personal" — y también la forma que el pilar sí permite. Las
competencias de ciudad ganan de paso un nivel derivado de la experiencia, que
antes cada consumidor se inventaba en línea.

**El fundador recupera las suyas.** El cuestionario del onboarding puntúa el eje
de aptitud en más de treinta respuestas, el scorer las acumulaba todas y luego
leía sólo linaje y elemento: estaban calculadas y se tiraban. DEC-0013 enumera
lo que el onboarding no debe producir y las aptitudes nunca estuvieron en esa
lista; se barrieron con el resto por arrastre, y el fundador acababa siendo la
única persona de la ciudad que no aprendía nada más rápido que nadie.

## El combate deja de tener seis etiquetas y pasa a tener seis mecánicas

**2026-08-16** · combate · schema v36 (sin cambio) · 1782 pruebas superadas

Las seis expresiones físicas existían como nombres. Ahora cada una hace algo
distinto y ofensivo, en tres pares que se distinguen por textura y no por
potencia: `Stunning` y `Fracture` abren la ventana elemental y la física,
`Bleeding` y `Poisoning` son la misma presión leída al revés —una acumula y se
mitiga, la otra ni acumula ni se mitiga—, y `Paralysis` y `Knockdown` controlan,
una por probabilidad sostenida y la otra por certeza breve.

**Sólo `Knockdown` mueve a nadie.** Cualquier técnica que hiciera daño escribía
la posición autoritativa, así que un combate derivaba por el campo con el
desgaste ordinario y la distancia acababa siendo algo que no había elegido
ninguno de los dos. El desplazamiento es ahora consecuencia de una expresión, y
se escala además por la proporción física del golpe: una descarga puramente
elemental no transfiere momento.

**Una expresión puede ser rechazada.** Antes aterrizaban siempre, así que no
había construcción que aguantase un derribo ni razón para que un combatiente
pesado se sintiera distinto de uno frágil. `ControlPower` contra
`ControlResistance`, con suelo y techo: controlar nunca es seguro y nunca es
imposible — un muro que el jugador no puede cruzar nunca no es dificultad, es
una puerta cerrada.

**La evasión se consume.** Ambos canales se calculaban y no los leía nadie, así
que una construcción orientada a `Reach` compraba un número que el combate no
consultaba. Un golpe evadido no ocurre: no critica, no se mitiga, no aplica
expresión y no desplaza.

**Las doce familias de arma dejan de ser intercambiables.** Todas repartían
`1.0 / 1.0`, con lo que elegir Martillo u Orbe cambiaba el catálogo de técnicas y
ni un número de cuánto se pega. Seis pares son canon y los otros seis se derivan
de su pareja dentro de la banda sancionada; es un intercambio y nunca un total,
así que ninguna familia es mejor que otra.

Y cada línea del registro de combate lleva ahora su consecuencia medible en un
**payload tipado** en lugar de un número formateado dentro de un texto, que es
lo que la presentación necesita para dibujar sin acordar a ciegas una cultura,
una precisión y un convenio de signo.

## El suelo de cada bioma deja de vivir en el código

**2026-08-15** · presentación · schema v35 (sin cambio) · 1704 pruebas superadas

**Nada cambia en pantalla, y eso es el punto.** El suelo del macro se dibujaba
desde una única hoja global: `TerrainAtlas` tenía una `const string AtlasPath`,
un solo trío `TileSize`/`Stride`/`Columns` y los ids de relleno de los ocho
biomas como enteros sueltos en C#. Un segundo tileset, cortado en otra rejilla,
sencillamente no cabía — y el proyecto está a punto de recibir el primero.

Ahora cada linaje tiene su **`GroundAtlasProfile`**, un recurso en
`game/assets/terrain/biomes/<linaje>_ground.tres` que declara su hoja, su
tamaño de tile, su gutter, sus columnas y sus roles. Cambiar el suelo de un
bioma es editar ese recurso; los otros siete no se enteran aunque estén
cortados en otra rejilla. La hoja es un `Texture2D` exportado y no una ruta en
una constante, así que Godot rastrea la dependencia por `uid` y renombrar el
PNG deja de romper nada.

**El mordisco del tile 1026 ahora lo caza un test, no una persona.** Un relleno
se repite cientos de veces, así que sus bordes opuestos tienen que coincidir;
las bandas de color de una hoja suelen ser autotiles cuyas piezas llevan pegado
un trozo del material vecino, y repetir una muestra el corte. Pasó dos veces
—el naranja 1026 era una esquina interior, y por lo mismo se retiraron el
magenta 1197 y el turquesa 466— y las dos se descubrieron mirando una captura.
`GroundAtlasTests` mide la discontinuidad entre bordes opuestos leyendo el PNG
a mano, sin runtime de Godot ni dependencias nuevas: los rellenos en uso
puntúan entre 0 y 0,25 y el 1026 puntúa 21,15 contra una tolerancia de 2. Se
verificó volviendo a meter el 1026 y comprobando que falla, no solo que pasa.

El test cubre además que los ocho perfiles existan, que su hoja exista, que
ningún id se salga de ella y que ninguno caiga en una celda vacía.

Árboles y props siguen en la hoja compartida de Kenney: son otro trabajo de
autoría sobre otra hoja, e inventarles el contrato antes de que exista el arte
sería adivinar.

---

## Una sola colección tipográfica, y la rejilla como regla

**2026-08-15** · presentación · tooling · schema v35 (sin cambio) · 1663 pruebas superadas

**El jugador no gana una acción nueva; gana un juego que se lee como una sola
pieza.** Toda la tipografía cambia. Salen **Geist Pixel** y **Pixelify Sans**;
entran **Jacquard 24** y **Jacquard 12** para títulos y marca,
**Jacquarda Bastarda 9** para el nombre del fundador,
**Jersey 15** junto a la Jersey 10 que ya estaba, y **Micro 5** para el HUD
compacto. Cinco de las seis caras son de la colección **Soft Type** de Sarah
Cadigan-Fried — que es de donde salió Jersey 10 desde el principio, algo que
nadie había notado hasta que se leyó la tabla `name` del `.ttf`. La pieza fuera
de sitio nunca fue Jersey: era Geist Pixel, de Vercel.

**El hallazgo que gobierna el resultado es una medición, no un gusto.** Todas
son fuentes de rejilla, y el proyecto renderiza sin antialiasing. Midiendo el
máximo común divisor de las coordenadas reales de los contornos —no la
`capHeight` declarada, que en Jacquard 24 no cuadra con su rejilla— sale el em
nativo de cada familia: Jacquard 24 en 43 px, Jersey 15 en 27, Jacquard 12 en
21, Jersey 10 en 18,67, Jacquarda Bastarda 9 en 13, Micro 5 en 11. Por debajo
de unos 0,7 px por píxel de diseño un glifo de rejilla no se vuelve áspero:
se rompe. **Handjet se evaluó para el nivel de lectura y se descartó por esa
tabla**, pese a ser la única pixel font de Google Fonts con eje de peso real:
su em nativo es de 34 px, así que en una fila de 16 px rendiría 0,47 px por
elemento. Micro 5 es la única familia que se usa exactamente sobre rejilla, y
por eso ocupa los huecos donde no hay margen: la fila de 24 px, la barra de 11
y la píldora de 18.

**El suelo de legibilidad del HUD dejó de mentir.** Estaba escrito como «14 px»
y medido contra Pixelify Sans; en cuanto el HUD mezcló familias con distinta
proporción de mayúscula dejó de describir nada, y el texto más pequeño del
perfil ya era Jersey 10 a 16 px —8,57 px de mayúscula— y no los 9,8 que el
número sugería. Ahora `HudThemeVariationTests` afirma sobre **altura de
mayúscula renderizada** y lee la proporción del propio archivo de fuente, de
modo que cambiar una familia no puede dejar atrás una constante caducada.
`HudProgress` y `HudBadgeNumeric` son las dos únicas ranuras firmadas por
debajo del suelo, nombradas en el test y no reconocidas por patrón.

Dos variaciones nuevas entran cableadas a superficies reales, no declaradas al
aire: `FounderName` en la llegada del fundador y en su carta, y
`HudBadgeNumeric` en el contador de `HudBadge`, que además se lleva al tema el
color que antes era un override local.

`game/assets/` adelgaza unos 2,7 MB: entran seis caras que suman 768 KB y sale,
entre otras, la variable de Geist Pixel de 3,66 MB. En `art/` se borraron los
tres paquetes que dejaron de usarse —Geist Pixel, Pixelify Sans y la Zilla Slab
que se evaluó y nunca se adoptó—, unos 6,4 MB más. Todas son OFL y las dos
retiradas siguen en el historial de git; un origen muerto bajo `art/` solo
invita a que una sesión futura lo reimporte.

**De propina, dos defectos del harness de captura.**
`Capture-TypographySpecimen.ps1` nunca pasaba `--windowed` y ponía la escena
después en vez de antes, y `TypographySpecimen` disparaba en un número fijo de
frames — en un escritorio de 2560×1440 escribía en silencio una imagen de
2560×1440 dentro de un archivo llamado `1280x720`. Ahora la escena fija su
propia ventana por `DisplayServer`, igual que
`VisualRegressionHarness.ApplyCaptureWindowSize`, y espera en segundos y no en
frames. `Capture-VisualMatrix.ps1` sigue fallando de forma intermitente con
`960x480`; queda anotado en `visual-regression.md` como trabajo aparte.

---

## La documentación deja de ser un segundo backlog

**2026-08-13** · documentación · tooling · schema v35 (sin cambio) · 1667 pruebas superadas

**Nada cambia para el jugador; cambia dónde vive la verdad.** El repositorio
mantenía dos colas de trabajo en paralelo: los GitHub Issues y un árbol de
documentos que también prometía entregas. `TO_DO.md` tenía 866 líneas de
estados, prioridades y triggers; `docs/CURRENT_STATUS.md` y
`docs/ai/CURRENT_DEVELOPMENT_STATE.md` mantenían a mano el slice activo, el
schema, el número de pruebas y dos inventarios distintos de "qué está hecho";
un proposal y un roadmap ordenaban increments; cuatro reportes fechados
(hardening, HUD, workflow, auditoría de rutinas) conservaban hallazgos como si
fueran contratos. Los tres primeros ya se contradecían entre sí y con la
medición.

La regla nueva es explícita en `AGENTS.md`, `CLAUDE.md` y `docs/README.md`:
**GitHub Issues** es el trabajo futuro, **código y tests** la implementación,
**`docs/`** la explicación de lo que existe, **git y este archivo** la
historia. El backlog que debía sobrevivir vive en los issues #32–#50.

**El árbol se reorganizó por función, no por número de capítulo.** La biblia
numerada (24 capítulos) y la raíz plana de `docs/` se convirtieron en
`systems/` (qué es cada sistema y sus invariantes), `world/` (visión, pilares,
linajes), `presentation/`, `engineering/` y `history/`. Diecinueve documentos
se eliminaron; el Cubo Kovari, el onboarding y las expediciones se reescribieron
contra el HEAD —incluida el arma materializada item-backed de #26, que la
documentación seguía describiendo como pendiente— y las afinidades elementales
pasaron de 2 445 líneas de fases futuras a 230 de canon vigente. La cadena de
migraciones dejó de narrarse en prosa: ahora la documentación apunta a la XML
doc de `WorldSave.CurrentVersion`, que es el único lugar que no puede
desfasarse del código.

**Un guard impide que vuelva.** `scripts/docs/classify.ps1` añade una cuarta
comprobación —ningún documento canónico abre una cola accionable— y
`DocumentationBacklogGuardTests` la duplica en xUnit con dos pruebas que
verifican que el patrón sigue detectando lo prohibido y sigue ignorando la
prosa normal. Las excepciones (CHANGELOG, `history/`, ficheros generados, y el
formulario de handoff) son líneas revisables del ledger, no un regex oculto.
El árbol quedó con 0 enlaces rotos: 222 documentos clasificados, indexados y
sin referencias colgadas.

---

## La cámara se mueve durante placement sin romper el modo

**2026-08-13** · presentación · input · schema v35 (sin cambio) · 1664 pruebas superadas

**El jugador puede panear con la cámara mientras escoge lote.** Entrar al
modo de placement congelaba el desplazamiento manual de la cámara
porque el predicado `CanUseWorldNavigationInput` mezclaba dos
preguntas distintas: ¿puedo interactuar con el mundo? y ¿puedo mover
la cámara? Durante placement la respuesta correcta a la primera es
NO y a la segunda SÍ, y el código respondía NO a las dos. El cierre
es `MacroInputPolicy`, una primitiva pura con dos métodos
(`CanUseCameraNavigationInput` y `CanUseWorldInteraction`) que
separan las preguntas. Las cuatro rutas de cámara —arrow keys en
`_Input`, W/S/F en `_UnhandledInput`, A/D + repeat vertical en
`MotionTick(allowCameraInput: CanUseWorldNavigationInput)`, y el
toggle de follow—leen ahora del gate de cámara. La pausa, el modal y
el building-entry push siguen bloqueando ambos.

**El hover stale se invalida cuando la cámara se mueve sin que el
mouse la acompañe.** Si el jugador deja el puntero quieto sobre un
lote y luego panea con teclado, la celda del strip que el highlight
describía ya no está bajo el cursor: la retícula de placement se
proyecta contra la cámara y se mueve con ella. `ClearStalePlacementHover`
limpia el hover cuando los tres valores (lateral, profundidad, zoom)
cambian desde el último resolve, los cuatro sitios de mutación de
cámara lo invocan, y la `SelectedPlacementLot` lógica sobrevive — es
un `ConstructionLot`, no una proyección.

**Sin refactor de cámaras ni regresión de #14.** El gate nuevo
respeta el contrato de `_Input`: las arrows se reclaman y se actúan en
el mismo método antes de `SetInputAsHandled`, así que la primera
tecla sigue surtiendo efecto (W/S siguen llegando por
`_UnhandledInput` con el mismo intent). El `SelectedPlacementLot`
lógico sobrevive a pan y zoom, y un click sobre otro lote lo cambia
sin reiniciar el modo.

**Sin schema bump.** Tests nuevos: `MacroInputPolicyTests` (17)
cubre el contrato puro del helper, las cláusulas del guard de
`_Input`, el gate que recibe `MotionTick`, y la presencia de los
cinco call sites de invalidación (4 sitios de cámara + 1 en la
transición de profundidad). El test estructural existente
`HudCompositionTests.MacroArrowKeys_MoveWorldWithoutMovingHudFocus`
se actualizó para reflejar que la cláusula `pause` vive ahora en
`MacroInputPolicy`. Build 0/0, tests 1664/1664.

---

## La retícula de placement y los recursos se alinean a la misma celda

**2026-08-13** · presentación · schema v35 (sin cambio) · 1647 pruebas superadas

**El jugador ve un strip por celda, no tres subceldas con estados fantasma.**
La capa de availability en placement pintaba cada `ConstructionRowId` con
`depthDivisions: 3`, dibujando dos líneas horizontales que partían un
frontage cell en tres. La unidad mecánica del dominio es un frontage cell
(`BuildingReservation.RequiredDepthRows = 3` codifica la profundidad
completa, no tres estados independientes) y
`NaturalResourceUnitPosition` no tiene coordenada de profundidad: el
recurso ocupa la primera tercera parte de la fila. La preview 3×3 del
Basic Shelter sí se queda en `depthDivisions: 3` porque ese footprint
realmente mide 3×3. La availability baja a `depthDivisions: 1` y
`frontageDivisions: 1` — un strip uniforme, sin subdivision visual.

**Una sola primitiva para la proyección lateral del suelo.**
`MacroStreetRenderer.AddTree`, `AddPlot` y la inicialización de la
placement cell en `MacroStreetLiveView.Begin` reconstruían por separado
la misma fórmula `(frontageCenter - totalFrontageColumns/2) * TileUnitPx`.
El renderer de árboles hasta recibía su parámetro como `totalLotColumns`
en vez de `totalParcelColumns` — exactamente el off-by-parcel que
producía la deriva de un tile entre donde se dibujaba el asset y donde
la retícula marcaba la celda. `MacroGroundProjection` es ahora la única
función pura: `LateralOffsetForCell`, `LateralOffsetForWindow` y
`ResourceAnchor` devuelven el mismo valor que antes, pero los tres
callers leen del mismo sitio, así que una futura divergencia rompe un
test en vez de pasar inadvertida en pantalla.

**Las celdas ocupadas coinciden con los assets visibles.**
`ResourcePlacementAlignmentTests` añade tres pruebas de regresión: el
snapshot de placement expone exactamente un `CellItem NaturalResource`
por unidad viva (no tres por unidad), la celda y el asset comparten
`ResourceAnchor`, y gatherear la unidad voltea la celda a `Available`
sin recargar. La fixture `macro-resource-placement-alignment` queda
registrada en `VISUAL_REGRESSION.md` y firmada a 1280×720 y 1920×1080
en `UI_AUDIT.md`.

---

## El opening vuelve a tener mundo por el que jugar

**2026-08-13** · onboarding · schema v35 (sin cambio) · 1637 pruebas superadas

**El jugador llega a un terreno jugable, no a una ciudad vacía.** El refactor
`f41eef74` movió la persistencia fuera del dominio y dejó el caso de uso de
`CityGameSession.CompleteOnboarding()` creando al Founder pero sin sembrar
los bosques ni las oportunidades iniciales. El comentario del método decía
que sí lo hacía; el código no. El resultado era un playthrough fresco que
llegaba al espíritu pero veía un mapa sin terreno, sin ramas y sin piedras.
El cierre del Workaround era reabrir el slot — `TryLoadFromPrimarySlot()`
sí re-ejecuta los seeders, así que los saves viejos quedaban reparados al
recargar.

**La orquestación del seed vive en Application, no vuelve a Presentation.**
`CityGameSession.CompleteOnboarding()` llama a `SeedStartingForests()` y
`SeedStartingOpportunities()` después de `TryCreateHero()`, en ese orden
porque el layout planner de recursos necesita las parcelas que crea el
primer seeder. Los seeders ya eran idempotentes, así que el load path que
los re-ejecuta después de restaurar no duplica parcelas, bosques ni
patches — `OpeningWorldSeedTests.CompleteOnboarding_RoundTripsThroughSaveAndLoadWithoutDoublingTopology`
lo prueba.

**El arma materializada y la primera noche siguen intactas.** El nuevo
arreglo sólo añade los seeders; el arma equipada (#26) y el `FirstNightState`
arrancando al confirmar el Founder quedan exactamente como estaban.
`OpeningWorldSeedTests.CompleteOnboarding_SeedsForestsAndGroundPatchesBeforeReturning`
falla si alguno de los dos se rompe, y
`CompleteOnboarding_ProducesEnoughBranchesAndStoneForFirstCampfire` verifica
que el presupuesto mínimo del Campfire (3 Branches + 2 Small Stone) sigue
ahí antes del primer save.

---

## La carta del Founder dice ahora con qué se materializa

**2026-08-13** · onboarding · presentación · schema v35 (sin cambio) · 1634 pruebas superadas

**El jugador lee en la carta el arma que eligió, no una promesa futura.**
`HeroProfileSnapshot` carga la familia realmente equipada desde
`PersonalEquipment.EquippedWeapon`; la vista la pinta en su propia fila, justo
debajo de las dos familias naturales, y un Founder migrado desde v34 que sigue
desarmado aparece como «Sin arma» en vez de como línea vacía. El comentario
viejo que decía que las familias eran afinidades y que «nothing equips a weapon
yet» se cae — ahora equipan.

**El vertical del Spirit Trail valida al Founder armado, no al fantasma.** Los
tres tests fundacionales (`ArmedFounderCompletesTutorialEncounterForEveryFounderLineage`,
`DispatchAfterSpiritDeparted_NeedsNeitherCacheNorFoodNorReservation`,
`ArmedOpeningPreservesWoundedHealthRatioAndNeverHealsFounder`) materializan el
arma en el `HeroCreationRequest` y comprueban al final que el loadout la sigue
teniendo. La prueba legacy que afirmaba `EquipmentLoadout.Weapon is null`
validaba la ruta del fallback, no la del Founder nuevo: era el opuesto exacto
del incremento.

**El beat de Weapon Choice ya es un fixture del arnés visual.** El harness
reconocía `astral-start`, `astral-ground`, `astral-identity` y
`astral-founder-card`, pero nunca ofreció la pantalla donde el Founder decide
con qué se materializa — `AstralOnboardingView.ShowForVisualRegression` no
alcanzaba ese `Stage`, así que el sign-off nunca existió aunque el código sí.
`astral-weapon-choice` llega hasta el beat, pre-selecciona la primera familia
natural y deja la captura lista para revisar a 1280×720 y 1920×1080.

---

## El último panel deja de componerse a mano

**2026-08-13** · presentación · schema v35 (sin cambio) · 1634 pruebas superadas

**Nada cambia para el jugador, y esa es la prueba.** El `ExpeditionRail` era el
décimo y último panel que construía su jerarquía estática en C#. Su forma vive
ahora en `game/scenes/Components/ExpeditionRail.tscn` y el script conserva lo
único que una escena no puede decir: que la cabecera del cronicón la construye
otro panel, se adopta en el host del acordeón y se mueve al frente — porque un
nodo reparentado en runtime cae al final, y al final significa debajo del
cuerpo abierto.

Llevaba dos sesiones apartado a propósito. El riesgo era el orden de esos hijos,
que es el arreglo de hit-testing de #12, y no había arnés de captura con el que
comprobar el resultado. Ahora sí: un clic real sobre «REGISTRO» pliega el rail a
sus dos cabeceras y libera el mapa, y un segundo clic real lo reabre.

Con esto la fila A del allowlist de arquitectura queda vacía. Un panel nuevo que
componga su shell en C# falla el guard y ya no tiene dónde ser excusado.

---

## El camino de expedición empieza a moverse de verdad

**2026-08-13** · expedición · schema v35 (sin cambio) · 1632 pruebas superadas

**El jugador ve avanzar el mundo, no cruzarlo.** El Founder mantiene el foco y
el terreno, la maleza, el horizonte y el objetivo se deslizan a cuatro
velocidades distintas contra él, todo derivado del mismo `Travel.PositionX`. Al
volver, el mismo tramo trae la misma vegetación: el vestido de cada chunk es
función de su índice absoluto en la rejilla del mundo, y reciclarlo ya
recalcula ese vestido en el mismo paso en vez de arrastrar el del tramo
anterior. El encuentro ocurre sobre esa misma tira de camino, con la ventana de
chunks intacta.

**Y el camino es el camino.** La banda jugable estaba definida dos veces: el
terreno pintaba la huella en la fila del horizonte mientras el grupo, los
enemigos y el objetivo se plantaban en la fila más cercana. Se veía una franja
verde en el cielo y el Founder andando sobre tierra pelada. Ahora hay una sola
autoridad y todos preguntan por ella.

Lo que faltaba no era diseño sino cable: el recycler, los factores de parallax y
el dressing determinista existían, estaban probados, y no llegaba ninguno a un
píxel. Las decisiones de dibujo viven ahora en `ExpeditionPathComposition` y
`ExpeditionPathCamera`, puros y sin Godot, para que una prueba pueda ejecutar la
misma llamada que hace el stage en vez de una imitación suya.

**El arnés visual vuelve a funcionar.** Llevaba varias sesiones rechazando toda
captura con `Godot client settled at 2560x1442`: el proyecto pasó a fullscreen
borderless y una ventana fullscreen ignora `--resolution`. El arnés fija ahora
su propia ventana desde el motor.

---

## Salir del juego deja de ser cosa del aspa de la ventana

**2026-08-12** · presentación · schema v35 (sin cambio) · 1614 pruebas superadas

**El jugador puede irse desde el menú.** El menú ESC gana «Salir del juego»
junto a las acciones de reinicio, y salir por ahí guarda la ciudad igual que
cerrar la ventana: ambas rutas llaman al mismo `SaveBeforeExit`, así que no
pueden divergir. Antes sólo se guardaba al cerrar la ventana; irse por
cualquier otro camino habría perdido hasta un intervalo de autoguardado de
ciudad. La puerta que abre ese método es la del autoguardado —sucia y fuera
de onboarding—, y por eso salir en mitad del onboarding no puede escribir una
ciudad vacía encima de la partida. No hay confirmación a propósito: reiniciar
destruye una ciudad y pregunta; salir la conserva.

Comprobado con un clic sintético en headless, no leyendo el código: el evento
llega al botón, el handler corre y el archivo del slot se reescribe.

---

## El arma del Founder deja de ser un fantasma del combate

**2026-08-12** · onboarding · schema v34 → v35 · 1613 pruebas superadas

**El jugador elige con qué se materializa.** Tras la Founder Card, un beat nuevo
ofrece exactamente las dos familias que `NaturalWeaponFamilies` da para su
expresión física, y al confirmar nace un arma real —un item con identidad
propia— equipada a la vez que el Founder existe. Volver atrás a releer la carta
no borra el nombre, el género ni la elección. Cierra el fallback que
`OpeningBaselineFor` inventaba al azar dentro del combate, que llevaba escrita
su fecha de caducidad desde que se escribió.

**Y sigue protegido en su primera salida.** Ése era el refactor delicado:
`applyOpeningTutorialBaseline` estaba enganchado a `EquipmentLoadout.Weapon is
null`, así que darle un arma real le habría quitado el suelo de stats del Spirit
Trail junto con el fallback que sustituye — el mismo `if` respondía a dos
preguntas distintas. Ahora `IsOpeningTutorialEncounter` mira la ruta y
`NeedsLegacyWeaponFallback` mira al ciudadano: la protección es del encuentro
guiado, el arma es de quien la lleva.

**Una sola autoridad sobre lo equipado.** `PersonalEquipment` guarda los items y
el id equipado; `EquipmentLoadout` —lo que leen Statistics y Combat— se
republica desde ahí en vez de escribirse al lado, de modo que no pueden
discrepar. `CitizenEquipmentService` es el único mutador.

**v35.** El arma de cada save existente se convierte en un `WeaponItemInstance`
conservando familia y canales; un save legado genuinamente desarmado sigue
desarmado y usa la ruta de compatibilidad, porque inventarle un arma sería
tomar retroactivamente una decisión que el jugador nunca tomó.

---

## Vestido del bioma y parallax por capas

**2026-08-12** · presentación · sin cambio de schema

**El escenario se siente como mundo.** El parallax sale del mismo
world offset que ya conduce el chunk pool — distancia/rear se
desplazan más lento que la banda jugable y el foreground más rápido,
todo sin escribir nada nuevo al combate. Cada chunk lleva un
`BiomeId` determinista derivado de `(seed, logicalIndex)`; reciclado
no randomiza el vestido. 1589 tests pasan (eran 1582). Cierra #25.

---

## Combate en el mismo path chunked

**2026-08-12** · presentación · sin cambio de schema

**Entrar en encuentro no rompe el escenario.** Al aparecer un
`CombatState`, el `ExpeditionStage` mantiene el mismo chunk pool de
#22/#23; el world scroll se detiene mientras el combate controla el
tiempo, los combatants se proyectan sobre la banda jugable
existente y, al terminar, el stage reanuda desde el
`Travel.PositionX` autoritativo sin recrear nada. El array de
chunks nunca crece al alternar 100 ticks de travel y 100 de
encuentro. El objetivo del Spirit Trail queda anclado al chunk
original todo el rato. Cierra #24.

---

## Viaje y regreso del camino mueven el mismo world scroll

**2026-08-12** · presentación · sin cambio de schema

**El jugador recorre el camino con el mismo foco.** La autoridad
espacial sigue siendo `Travel.PositionX`; el offset del mundo es
derivado y se redondea a la frontera del chunk más cercano. El
recycler acepta viajes hacia adelante, objetivo fijo, regreso y
regreso parcial sin que crezca el array de chunks. El marcador del
Spirit Trail permanece sobre el chunk que le corresponde tras un
ida-y-vuelta completo. Cierra #23.

---

## Camino de expedición infinito mediante reciclado de chunks

**2026-08-12** · presentación · sin cambio de schema

**El jugador puede recorrer una distancia arbitraria sin que el
escenario se quede sin memoria.** `ExpeditionPathChunkPool` mantiene
7 chunks vivos; el recycler los desliza por unidad de mundo y reusa
el que cae fuera del foco con un nuevo índice lógico. El vestido
determinista sale de `(seed, logicalIndex)`. Tras 2000 saltos y un
10 000x de la unidad de chunk, el array se queda en 7 entradas y
los índices lógicos se mantienen contiguos. El reciclaje funciona
en ambas direcciones (ida y regreso). Ningún chunk entra al save.
1572 tests pasan (eran 1564). Cierra #22.

---

## ExpeditionPathRenderer dibuja la expedición sobre bandas de profundidad

**2026-08-12** · presentación · sin cambio de schema

**El jugador ve la expedición y el combate sobre el mismo lenguaje de
profundidad.** `ExpeditionPathRenderer` pinta las mismas bandas que la
ciudad macro usando `StreetDepthProjection` y `SharedDepthBands`; los
combatientes caen en la banda jugable desde su `PositionX` 1D. La
autoridad espacial sigue siendo 1D (viaje y combate); la profundidad
es pura presentación. El fondo lateral plano es reemplazado por una
estratificación finita de seis bandas; el reciclaje infinito (#22) y
el scroll al `Travel.PositionX` (#23) llegan en sus respectivos
issues. 1564 tests pasan (eran 1556). Cierra #21.

---

## Inspector contextual sobre el macro en lugar de interior fullscreen

**2026-08-12** · presentación · sin cambio de schema

**El jugador selecciona un edificio sin abandonar el mapa.** Click →
`BuildingInspector` se abre anclado al borde derecho del macro sin
reemplazarlo. La cámara no se resetea, el fondo Kenney de "interior
ficticio" y el `BackToCityButton` desaparecen; las capacidades del
viejo shell — `AssignmentPanel`, `ProductionPanel`,
`ResourceInventoryPanel`, resumen del Home con descanso/capacidad y
crafteo del Primitive Axe, prospect/recruit del Town Hall — sobreviven
en el nuevo inspector y siguen consumiendo el mismo `BuildingDetailSnapshot`
y los mismos comandos. 1556 tests pasan (eran 1548). Cierra #20.

---

## Primitivas de profundidad compartidas sin urbanizar la expedición

**2026-08-12** · presentación · sin cambio de schema

**El jugador hereda un motor de dibujo más pequeño y sin ruido futuro.**
La rasterización del trapezoide en escalera de píxeles y el `SnapPixel`
viven ahora en `SharedDepthBands` (`game/scripts/Ui/`) — un módulo
estrictamente neutro, sin parcelas, sin edificios, sin `CityMacroSnapshot`.
`MacroStreetRenderer` y la futura `ExpeditionPathRenderer` consumen
ambos desde ahí. No se introducen flags `isExpedition`; el vocabulario
queda compartido pero cada renderer conserva su semántica. 1548 tests
pasan (eran 1522), 0 warnings. Cierra #19.

---

## Gramática espacial canónica para ciudad y expedición

**2026-08-12** · documentación · sin cambio de schema

**El jugador obtiene una sola gramática espacial.** Ciudad y expedición
proyectan sobre las mismas bandas de profundidad pseudo-3D (la misma gramática
que ya vivía en `StreetDepthProjection`/Macro). Cambia solo la **política
de cámara**: macro libre/follow, expedición mayormente bloqueada. La
profundidad nunca introduce `PositionY`, lanes, navmesh ni un mundo
infinito persistido. El "lateral battlefield" deja de ser la dirección
final de la expedición y queda registrado como prototipo transitorio. El
shell fullscreen `BuildingDetailView` queda marcado para retiro (issue
#20); sus capacidades — `AssignmentPanel`, `ProductionPanel`,
`ResourceInventoryPanel`, capacidad/descanso del hogar, crafteo del
Primitive Axe, prospect/recruit del Town Hall — sobreviven en un
inspector contextual sobre el macro. Cierra #18.

---

## Paneles A-class a `.tscn` y un control de velocidad que cabe en su celda

**2026-08-12** · presentación · sin cambio de schema (v34)

**El jugador gana un control de velocidad legible.** `SpeedButton` no lleva
`CompactIconButtonStyle`: sobrescribe los cuatro styleboxes con márgenes de
contenido de 2 px, cosa que Camera y Menu no hacen —ellos toman el padding de la
variación `HudButton`—, así que dos botones con el padding del tema junto a uno
con override ponen sus iconos en cajas de contenido de distinto tamaño, y el
impar se lee descentrado al lado del par aunque cada uno esté centrado dentro de
la suya. `SpeedButton` medía además 36×24
en un cluster de botones de 40×40, y dibujaba su estado apilando hasta cuatro
copias del glyph de 24 px `play` en celdas de 8 px. `StretchMode.Keep` dibuja la
fuente a su tamaño natural sea cual sea el rect que reciba —lo que
`Tokens.IconInline` lleva documentando desde siempre—, así que las celdas
pequeñas nunca encogieron nada: producían cuatro glyphs de 24 px desbordando un
botón de 36 px, `ClipContents` cortaba lo que sobraba, y el centro óptico del
grupo visible no tenía relación con el rect que el layout creía estar centrando.
Ahora es un `IconButton` con la misma celda `Tokens.ControlHeight` que Camera y
Menu y **un** glyph por estado, promovidos desde
`art/Pixelarticons/svg/speed-{slow,medium,fast}.svg` — una familia de tres pasos
que cabe nativa en 24 px. El ciclo 1× → 2× → 4× y sus tooltips no cambian.
Cierra GitHub #16.

**`CitySummaryPanel` compone su jerarquía estática en la escena.** Primer panel
A-class migrado de los diez de GitHub #9:
`game/scenes/Components/CitySummaryPanel.tscn` posee `Layout` → `Header` →
`SummaryBody` → `Gutter` → `SummaryContent`, y `CityPrototype.tscn` lo
**instancia**. Esa palabra es el intento anterior: se autoró la escena del
componente mientras el padre seguía declarando un `PanelContainer` pelado con el
script encima, así que en runtime el panel no tenía hijos, `GetNode("Layout/Header")`
lanzaba y el boot moría con "Node not found" — sin que build ni tests dijeran
nada, porque el C# compilaba y la escena parseaba. `PanelSceneMigrationTests`
cierra esa clase entera: comprueba que el padre instancia la escena del
componente y que **cada** `GetNode<T>("ruta")` del script nombra un nodo que la
escena declara, leyendo los dos ficheros de texto y diciendo qué nodo falta.

**Los dos side panels comparten un envelope y dejan de negociarlo con su
contenido.** El contrato de #15 era una altura fija de 536 px en cada *body*, lo
que convertía al contenido en autoridad accidental del tamaño exterior: el rail
derecho tiene dos headers persistentes y el panel izquierdo uno, así que el
mismo número producía alturas exteriores distintas, y añadir una sección al rail
habría obligado a recalcular la constante para no salirse del viewport. Ahora
cada panel vive dentro de un `SidePanelHost` —un contenedor transparente que
abarca el envelope compartido— y su propio size flag decide cuánto toma:
`ShrinkBegin` plegado, `ExpandFill` abierto, con el body activo absorbiendo el
resto y haciendo scroll. Ningún sitio calcula `envelope − headers × alto`; lo
resuelve el árbol de contenedores. Medido en el juego corriendo:

```
expandidos      rail 64→1272 (h=1208)   summary 64→1272 (h=1208)
rail plegado    rail h=68 (2 headers)   summary h=1208
ambos plegados  rail h=68               summary h=40 (1 header)
```

Cierra GitHub #17.

**El rail derecho deja de tapar el mapa cuando no muestra nada.** Estaba anclado
al borde inferior del padre y forzado a `ExpandFill`, así que su superficie
opaca reclamaba la columna entera hubiera o no algo abierto: 236 px de negro
sobre la ciudad. Quitar el anclaje a secas es lo que ya se envió una vez y
colapsó el rail a una tira de 0 px, porque los bodies no tenían altura propia y
heredaban la del rect anclado. La mitad que faltaba es `ExpandedBodyHeight` en
cada body: un body oculto queda fuera del mínimo de su contenedor, así que nada
abierto son los dos headers y uno abierto son los headers más eso. Medido en el
juego corriendo: `608 px` abierto → **`68 px` todo cerrado** → `612 px` al
reabrir.

**Y una sola gramática para plegar.** El rail tenía tres autoridades sobre la
misma pregunta —el `Expanded` de cada header y `AccordionHost.CurrentBody`—
escritas desde manejadores distintos, y una transición las hacía discrepar por
diseño: cerrar la Crónica con el body de expediciones ya plegado forzaba
`_header.Expanded = true`, de modo que pulsar el header de una sección para
cerrarla reabría la otra. Cerrar Expediciones dejaba las dos plegadas; cerrar
Crónica no. El mismo gesto, dos gramáticas. Ahora el host es la autoridad y los
headers son proyección suya: cero o una sección abierta, un segundo click sobre
el header abierto lo cierra y no abre nada, y una sección nueva se suma a la
regla registrando un body — sin toggles pairwise que escribir. Cierra GitHub #15.

**La cámara vuelve a subir de calle.** La causa real, medida en el juego
corriendo: `RefreshParcelEnvelope` derivaba el mundo navegable **sólo** de las
parcelas poseídas, y una ciudad recién fundada tiene tres parcelas en **una**
fila — tres calles. La cámara libre abre en la calle 2. Estaba aparcada en la
última fila del mundo con cada `PanUp` tragado por el clamp: podía acercarse dos
pasos y después nada. El diagnóstico en vivo lo dejó sin discusión —
`streets=3 free=2`, `afterUp free=2 target=`— y ahora, con el suelo puesto,
`streets=6 free=2`, `afterUp 3 → 4`, `afterDown 3`. El envelope no baja del
default que la propia vista ya usaba antes de que el primer snapshot lo
encogiera, y el recálculo devuelve la cámara dentro del mundo para que un
envelope más corto no pueda dejarla varada en una calle que ya no existe. Las
calles más allá de las parcelas poseídas se dibujan como suelo llano, que es la
«ventana móvil de trece calles sobre una ciudad semántica mayor» que
`CURRENT_STATUS.md` describe — no un unlock: el territorio se sigue pintando por
parcela real.

**Las flechas vuelven a mover la cámara en el primer press.** `_Input`
reclamaba ↑/↓ para el mundo con `SetInputAsHandled()` —correcto, porque Godot
también las mapea a `ui_up`/`ui_down` y si no el foco del HUD se las lleva— pero
no hacía nada con ellas. Un evento marcado como manejado en `_Input` no llega a
`_UnhandledInput`, que es donde vivía el pan vertical: W y S daban su paso en el
primer press y las flechas no, y sólo se movían cuando el poll de repetición
—que `Input.IsActionPressed` lee y ningún manejo de eventos puede matar de
hambre— notaba que la tecla ya estaba pulsada. El pan lateral nunca se rompió
porque A/D/←/→ son sólo poll y no tenían primer paso por evento que perder.
Reservar y actuar viven ahora en el mismo sitio, `TryHandleCameraNavigationKey`,
compartido por las dos rutas de entrada.

La otra mitad de #14 era semántica: `MacroCameraController.VerticalPanDirection`
documentaba «`-1` arriba, `1` abajo» mientras cada call site pasaba `+1` para
`PanUp` — la convención escrita y la ejecutada eran opuestas exactas, y en los
extremos del rango el clamp se traga una de las dos en silencio, que es cómo una
lectura invertida se manifiesta como «no se mueve» en vez de como «se mueve al
revés». Ahora hay dos constantes con nombre, `PanAwayFromViewer` y
`PanTowardViewer`, definidas por el paso en el índice de calle —lo único sobre lo
que el resto de la vista puede actuar— y un test que comprueba la dirección
contra `StreetDepthProjection.RowScreenY`, no contra el signo de un entero.
Cierra GitHub #14.

**9 de 10 paneles A-class; sólo queda `ExpeditionRail`.** `HeroProfileView` y
`ConstructionPanel` mueven sus shells a escena. En los dos, lo que el script
sigue construyendo es el cuerpo que `Render`/`Refresh` vacía y rehace, así que
`HeroProfileView` pasa de la fila A a la B como el onboarding, y las dos únicas
líneas de lista que quedaban en `ConstructionPanel` se convierten en primitivas
`Ui/` reutilizables (`HudListHeading`, `HudListCaption`). El rail se deja
adrede: su jerarquía no es suya —`ChroniclePanel` construye y cede su header y
su body— y el orden de hijos del `AccordionHost` **es** el arreglo de
hit-testing de #12. Reordenarlo sin arnés de captura sería una apuesta.

**8 de 10 paneles A-class.** `AstralOnboardingView` mueve su shell —velo,
resplandor, safe area, los dos espaciadores que impiden que el pie se salga de
pantalla y las dos alturas reservadas— a `OnboardingView.tscn`; lo que queda es
el slot de etapa, cuyo contenido entero se reemplaza por etapa, así que su
entrada pasa de la fila A a la B en vez de cerrarse envolviendo dos bucles en
primitivas que sólo existirían para contentar al escáner. `CityStatusPanel`
autora su fila completa, incluido el utility cluster con los tres botones en su
orden definitivo —lo que retira un `MoveChild` correctivo— y se lleva por
delante tres builders estáticos que ya no llamaba nadie.

**5 de 10 paneles A-class.** `PoliciesPanel` tiene su propia escena de
componente; `ExpeditionLiveView` ya estaba migrado y su entrada en el allowlist
era deuda obsoleta; `BuildingDetailView` autora en la escena padre sus tres
superficies condicionales —el marcador de arte provisional, la tarjeta de
prospect del Ayuntamiento y el resumen del Refugio—, que eran estáticas en forma
y sólo condicionales en presencia, que es exactamente lo que un `visible = false`
en la escena expresa mejor que un constructor perezoso. Con ellas se van dos
`MoveToFront` que competían por decir lo mismo que el orden de la escena ya dice.

`ResourceInventoryPanel` gana constructor sin parámetros. Un argumento por
defecto no es un constructor sin parámetros para la reflexión de Godot, y sin él
un nodo con ese script no instancia: el boot murió con "does not define a
parameterless constructor" y se llevó la escena entera. Lo cazó
`Test-GodotBoot.ps1`, no la suite — que es para lo que está.

`ProductionPanel` mueve su columna entera —título, fila de stock con su toggle,
barra, ritmo, insumos, estado, separador y el par de SpinBox de política— a la
escena padre; el script conserva los textos, los límites y las señales. Dos
avisos del camino, los dos silenciosos: pasar una clave de localización como
variable en vez de literal la vuelve invisible para el validador, que cayó de
324 a 322 runtime keys sin fallar nada; y escribir un ejemplo entrecomillado de
esa misma llamada dentro de un comentario hizo que el validador extrajera el
ejemplo como clave y fallara. Un guard que lee texto fuente no distingue un
comentario de una llamada.

El script se queda con señales, `Refresh` y filas dirigidas por snapshot. Lo que
antes construía a mano ahora son primitivas reutilizables en `Ui/`:
`HudSeparator` (la regla de un píxel, con su variación de tema y sin comerse
clicks), `HudEmptyState` (la frase de sección vacía, que envuelve en vez de
truncar) y `HudIdentityRow` (icono + título + pie). `CollapsiblePanelHeader`
gana un constructor sin parámetros: sin él ningún `.tscn` podía instanciarlo, que
es la razón por la que cada panel con una sección plegable tenía que construir su
shell en C#.

---

## State Authority & Lifecycle Model: una verdad, un propietario — y una
## primera expedición que ya no puede matar la partida en silencio

**2026-08-12** · arquitectura · sin cambio de schema (v34) · 1503 pruebas
superadas, 0 omitidas; build con 0 avisos; `Test-GodotBoot.ps1` limpio; 478
comprobaciones de agent-context

**El jugador gana una apertura de la que siempre se puede salir.** Antes, una
primera Spirit Trail perdida dejaba al Founder herido en un mundo sin Basic
Shelter y sin nada comestible. La herida lo volvía no disponible, y no
disponible significa que no puede recolectar, no puede construir y no puede
volver a salir — que son exactamente las tres formas de conseguir el refugio y
la comida que el tratamiento exige. `TryBeginWoundRecovery` devolvía
`ShelterUnavailable`, recolectar devolvía `HeroUnavailable`, despachar devolvía
`MemberUnavailable`: ninguna acción legal, para siempre. Ahora el dominio no
inflige una consecuencia duradera que la ciudad no tenga ruta legal para
resolver (`WoundRules.CanCityCarryWound`). El revés sigue costando el tiempo
del viaje, la salud, la condición y la recompensa; simplemente no se convierte
además en una herida que nadie puede curar. Con refugio y comida en pie, todas
las reglas normales siguen intactas, incluido el coste en Food. Cierra
GitHub #13. La regresión barre las configuraciones de Founder que el onboarding
produce de verdad — ocho linajes por seis afinidades —, no una afinidad fija.

**El código gana un solo dueño por verdad.** `docs/engineering/state-authority.md` es ahora
canónico: cinco categorías (lifecycle state, condición ortogonal,
intención/orden, proyección derivada, estado de presentación) y un registro por
concepto con propietario, persistencia, escritores, invariantes y
reconstrucción. `CitizenBehaviorState` no sobrevivió a esa clasificación:
mezclaba actividad semántica, localización, un ciclo de vida externo y stamina
en un único enum, movido por `SetLocation`, los mutadores de stamina y los
enganches de expedición a través de un `TryTransition` cuyo `bool` no leía
ningún call site — y luego se copiaba tal cual dentro de
`CitizenRoutineSnapshot`, la proyección derivada, como una segunda opinión que
podía estar desfasada. Se eliminó entero, junto con `CitizenBehaviorRules` y
`FiniteStateMachine<TState>`, cuyo único consumidor en todo el árbol era ese
enum. No lo sustituye ningún framework de FSM: las máquinas de ciclo de vida
reales — `Expedition`, `CultivationSite`, `ResourceOpportunity`,
`FirstNightState` — ya expresan sus reglas con comandos propios, validación en
el comando e invariantes en el constructor, que es más de lo que una tabla de
transiciones con disparadores en string sabría decir.

**La persistencia deja de inventar un viaje.** Un ciudadano en expedición está
`InTransit` sin tick de inicio, porque el viaje lo cronometra la expedición y
no `AbstractTravelTicks`. El restore lo reconstruía con
`BeginTravelToAssignment(tick actual)`, fabricando un `TravelArrivalTick` que
el mundo capturado nunca tuvo; treinta ticks después la llegada vencía, no
encontraba orden de trabajo donde llegar y sentaba al Founder en casa con su
expedición todavía activa. Ahora `Citizen.RestoreLocation` reconstruye también
la *ausencia* de metadata.

`StateAuthorityInvariantTests` codifica las invariantes que ningún propietario
puede comprobar solo: commitment y expedición concuerdan en ambas direcciones
durante toda la ruta; la metadata de tránsito es coherente a lo largo de un día
completo; una orden de trabajo sobrevive a la expedición y a una recarga tomada
durante ella; la herida coexiste con stamina llena y sólo la recuperación la
cura; la proyección de rutina es pura, repetible e idéntica entre dos mundos
restaurados del mismo save, y no aparece en el JSON; vivo y offline llegan al
mismo save serializado; y los estados terminales —expedición resuelta,
oportunidad agotada, parcela cosechada, noche concluida— no reabren. La matriz
completa de saltos de `ExpeditionPhase` se verifica entera, no por muestreo.

---

## Exit gate A0–A12: la verificación deja de contar una historia que el
## artefacto no sostiene

**2026-08-12** · arquitectura · sin cambio de schema (v34) · 1340 pruebas
superadas, 0 omitidas sobre 1340, compilación forzada con 0 avisos

El arco A0–A12 terminó con el build en verde, 1323 pruebas pasando y todas
las guardas de arquitectura sostenidas — mientras el juego no arrancaba. Esa
regresión (la recursión de `_Ready` de A9) la encontró una persona abriendo
el juego, no la tubería, porque nada en la tubería lo abría nunca. Este
cierre elimina esa clase de hueco: los sitios donde la verificación afirmaba
más de lo que medía.

**El jugador gana un juego que no puede volver a shippear sin arrancar.**
`tools/Test-GodotBoot.ps1` lanza la escena principal real en headless, con
el arnés de captura apagado, y falla ante una salida anormal — nombrando
`STATUS_STACK_OVERFLOW`, que es como murió A9 —, ante `ERROR`/`SCRIPT
ERROR`, ante una excepción gestionada sin capturar, y ante una escena que
nunca llega a su arranque. CI lo corre después de las pruebas y
`New-SessionSnapshot -Mode Full` corre ese mismo script, no un segundo
parecido. Probado reintroduciendo la recursión de A9: la guarda se pone
roja y nombra el fallo exacto.

**Y una línea de diálogo que estaba en inglés en la build inglesa.**
`ExpeditionPanel` pedía a `en.po` el msgid `"Wood"`, que no existe: el
error de despacho por falta de suministros mostraba el nombre crudo del
enum. Salió al escribir la guarda que A12 dejó anotada como *pendiente*.
`ResourceTypeLocalizer` pierde su fallback por nombre de enum — un
`ResourceType` sin mapear ahora es un fallo de test, no una cadena sin
traducir en producción — y `GenderIdLocalizer` cubre la familia hermana.

Lo demás es honestidad medida:

- **La cobertura offline era ficción.** `VerticalLoopPersistenceTests` tenía
  `if (offline) world.AdvanceWorldTick(); else world.AdvanceWorldTick();`:
  ambas ramas idénticas, así que `WorldTimeAdvance` nunca se ejecutaba y la
  suite comparaba el camino canónico consigo mismo. Ahora el tramo offline
  pasa por el catch-up real y **afirma que hubo ticks agrupados**, lo único
  que un avance en vivo no puede producir. La comparación pasó de igualdad
  byte a byte del save —que comparaba IDs de evento autoincrementales— a
  equivalencia semántica sobre la crónica duradera. La prueba de
  recuperación que estaba `Skip`-eada vuelve a correr (GitHub #1).
- **El baseline de build no puede mentir.** Compilaba incremental sobre un
  árbol caliente, no recompilaba nada y anotaba «0 errores, 0 avisos». Ahora
  es `--no-incremental`, y CI además usa `-warnaserror`. Los 22 avisos que
  una compilación forzada sí exponía están arreglados de raíz: entre ellos
  una desreferencia nula realmente alcanzable detrás de 16 de ellos, y un
  CS2002 por doble compilación en Persistence.
- **Un fotograma dorado podía ser de otra aplicación.** La captura usaba
  `CopyFromScreen` sobre el rectángulo de la ventana —una copia del
  escritorio, no del juego— y una corrida llegó a fotografiar una ventana de
  Chrome/Meet y archivarla como válida. Ahora la escribe el motor desde su
  propio viewport; sin fallback (GitHub #2).
- **`WorldRestoreState` documentaba una arquitectura que no corría.** Cero
  referencias durante todo A7–A12. Eliminado; `ARCHITECTURE.md` describe el
  flujo de restauración que sí se ejecuta, y explica por qué completarlo
  habría sido un tercer modelo de objetos paralelo sin mejorar la propiedad
  de dependencias.
- **La lista de excepciones contaba tres que ya no existían.**
  `PresentationDirectWorldAccess` queda vacía. Las lecturas de producción
  que aún alcanzaban el agregado por el seam de propiedad
  (`AvailableConstructionLots`, el snapshot de depuración, el reinicio
  conservando fundador) son casos de uso del session; `controller.World` ya
  no existe, así que reintroducirlo no compila.

## A8–A12: la frontera pasa a ser del compilador, no de la disciplina

**2026-08-12** · arquitectura · sin cambio de schema · 1323 pruebas superadas
y 1 omitida sobre 1324

Cierra el arco A0–A12. `CityGameSession` (Application) pasa a ser el
dueño de `CityWorld`: el controller ya no tiene un `CityWorld` propio,
sólo un `_session`, y el acceso que queda para los fixtures de
regresión visual es `internal CityWorld World { get; }` alcanzado vía
`InternalsVisibleTo("World of Goses")`. Las escenas de producción no
tocan el agregado: cada lectura va por un snapshot inmutable y cada
escritura por un método del session. Las cuatro dependencias entre
ensamblados (Domain sin nada, Application sobre Domain, Persistence
sobre Domain, Godot sobre los tres) las impone `ProjectReference`, así
que una regresión que añada Godot al dominio o JSON a Application ya no
pasa revisión: no compila. `ArchitectureBoundaryTests` (+519 líneas,
con `ArchitectureBoundaryAllowlist` como registro explícito de las
excepciones que quedan) congela lo que los `ProjectReference` no pueden
expresar.

A9 mata el seam por reflexión de la primera noche. `FirstNightScene`
leía las anclas del mundo con `HasMethod` + `Node.Call` en su propio
`_Process`, una vez por frame; ahora `MacroStreetLiveView` emite
`WorldDialogueAnchorsChanged` cuando la cámara o la proyección se
mueven y la escena refresca sólo entonces. Se fue el `_Process`
completo y con él el string mágico del nombre del método.

A10 saca la regresión visual del prototipo a `game/scripts/Testing/`:
`VisualRegressionHarness` decide si la captura está activa y
`VisualFixtureCatalog` conoce los 17 fixtures por nombre, en vez de que
el nombre viva repartido entre el script de PowerShell y ~50 métodos de
`CityPrototype`. A11 vuelve a authorizar paneles en `.tscn` y A12
introduce `ResourceTypeLocalizer`, con lo que ninguna clave i18n se
deriva ya de `enum.ToString()` — el dominio no conoce claves PO, igual
que desde A7 no conoce IDs de save.

Lo que el jugador NO nota: nada. Mismo schema 34, mismos saves, misma
pantalla. Lo que el próximo implementador sí nota está en
`docs/ARCHITECTURE_HARDENING_REPORT.md` §15: ya no puede añadir reglas
de gameplay al controller, pasar `CityWorld` a una vista, meter Godot
en el dominio, ni derivar un ID de save o una clave i18n del nombre de
un enum. El §10 del mismo informe lista la deuda que se conserva a
propósito, cada línea con su issue de GitHub (#5–#9).

**Sin schema.** No hay migration; la persistencia no cambia.

---

## A7: IDs estables y contrato semántico de restore

**2026-08-12** · arquitectura · sin cambio de schema · 1310 pruebas superadas
y 1 omitida sobre 1311

Lo que NO se nota, y es el grueso del trabajo: cada enum persistido
del juego — `ResourceType`, `BuildingKind`, `ToolKind`, `FirstNightStage`,
`ParcelTerritoryState`, `BuildingOrientation`, `ConstructionKind`,
`CitizenOrigin`, `CitizenCommitmentKind`, `CitizenVitalStatus`,
`CitizenLocation`, `WoundSeverity`, `ExpeditionStatus`, `ExpeditionPhase`,
`ExpeditionEncounterOutcome`, `ExpeditionRetreatPosture`,
`ExpeditionRewardKind`, `ResourceOpportunityKind`, `ResourceOpportunityState`,
`CultivationPlotState`, `GenderId`, `ElementalAffinityId` y el resto de los
combat/equipment IDs — tiene ahora un mapper explícito de IDs persistidos
en `src/WorldofGoses.Persistence/Ids/`. Cada mapper expone dos
operaciones: `ToId(value)` produce la cadena wire estable;
`TryParse(id, out value)` la decodifica. Antes, cada uno de esos
enums viajaba por la frontera Domain→JSON con un `Enum.ToString()`,
lo cual significaba que renombrar `ResourceType.Wood` a
`ResourceType.WoodLog` cambiaba silenciosamente el protocolo del
save. Ahora ese cambio exige tocar el mapper (un solo punto) y, si
no se actualiza el `TryParse` para aceptar el ID viejo, los saves
históricos rompen en build, no en runtime.

A7 también introduce el tipo `WorldRestoreState` en Domain — un
contrato semántico, engine-free, que NO es el JSON schema. Es un
record con `RestoredX` records anidados, todos con tipos del
dominio (`BuildingKind`, `ResourceType`, etc.) en vez de strings. Es
la puerta que A8 usará para que el applier deje de recibir
`WorldSave` directamente: el pipeline será `WorldSave → WorldSaveMapper
→ WorldRestoreState → CityWorld.ApplyRestoreState(state)`. Hoy el
mapper existe como contrato (puede ser consumido por tests y por
herramientas de migración), pero el applier sigue operando sobre
`WorldSave` por compatibilidad con las ~680 líneas de A6. La
introducción del mapper no rompe el ciclo: el wire ID del JSON sigue
siendo byte-idéntico, lo verifican 96 contract tests nuevos.

Los 96 contract tests de `StableSaveIdContractTests` congelan:
- los IDs wire de cada valor persistido (`Theory` por enum family);
- la parseabilidad inversa (que `TryParse(id)` rondea al valor original);
- la regla de que ningún archivo del capture/restore pipeline
  (`WorldPersistence.cs`, `WorldSaveApplier.cs`) puede contener un
  `Enum.ToString()` directo sobre un enum persistido — un regex
  busca el patrón y falla el build si lo encuentra. Eso es lo que
  cazó cuatro regresiones durante el propio refactor (en
  `ParcelTerritoryState.Available/Locked.ToString()` y
  `ResourceOpportunityState.Available.ToString()`).

Lo que el jugador NO nota: nada cambia. Carga de saves v34 sigue
funcionando. Lo que el próximo implementador de un feature sí nota:
si añade un nuevo enum persistido, tiene que crear su mapper (un
archivo de ~30 líneas) antes de empezar a usarlo; si renombra un
valor persistido, tiene que actualizar el mapper y (si no quiere
romper saves viejos) añadir un paso de migración. El contrato es
explícito en cada mapper y en el guardrail de tests.

**Sin schema.** No hay migration; no cambia la persistencia. Los
saves existentes cargan byte-idéntico.

---

## A6: Persistence sale de Domain

**2026-08-12** · arquitectura · sin cambio de schema · 1214 pruebas superadas
y 1 omitida sobre 1215

Lo que NO se nota, y es el grueso del trabajo: la persistencia deja de
vivir dentro de Domain. El nuevo assembly `src/WorldofGoses.Persistence`
(`Microsoft.NET.Sdk`, sin Godot) absorbe los 27 DTOs `*Save.cs`,
`WorldSave.cs` con su `CurrentVersion = 34`, `WorldPersistence.cs`
con el serializador JSON, las migraciones v2→v34, la validación, el
mapeador Capture/Restore y la lógica de slot atómico con `.bak`
sidecar. El espacio de nombres pasa de `WorldofGoses.Domain.Persistence`
a `WorldofGoses.Persistence`. Las fuentes se mudaron vía `git mv` desde
`game/scripts/Domain/Persistence/` para preservar la historia; los
companion `.uid` de Godot viajan con cada `.cs`.

La flecha de dependencia permitida es la única posible:
**Persistence → Domain**. Domain nunca referencia Persistence, lo cual
queda blindado por
`ArchitectureBoundaryTests.Layer_DoesNotReferencePersistenceAssembly`
tanto para Domain como para Application (que tampoco debe empezar a
depender de él en este slice). El guardrail previo
`EngineFreeProject_DoesNotReferenceGodot` se extendió para cubrir
también a Persistence: añadir `using Godot` ahí es un error de
compilación, no un comentario de revisión. La migration path
existente (v2→v34) corre byte-idéntica; los roundtrip tests cargan
saves de cada versión sin cambio.

El método público `CityWorld.Restore(WorldSave save)` no puede vivir
en Domain ahora — Domain ya no ve `WorldSave`. La orquestación se
mudó a `WorldSaveApplier.ApplyTo(CityWorld world, WorldSave save)` en
Persistence, y `WorldPersistence.ApplyTo` / `WorldPersistence.FromSave`
sirven como facade para no ensuciar cada call site. Para que el
applier pueda poblar el mundo sin duplicar lógica,
`CityWorld` expone por `internal` los campos y helpers que ya usaba
la restore original (`_citizens`, `_buildings`, `_projects`,
`RegisterBuilding`, `RegisterNaturalResourcePatch`, `EnsureFoundingParcels`,
`MobiliseForDay`, `MobiliseForNight`, `NaturalResourceOccupiesFrontageCell`,
`FindFirstAvailablePlacement`, `ResourcePositionIndex`,
`SetPendingProspectForRestore`, `CreateMigrantProfile`,
`ToExpeditionOutcome`). El csproj de Domain gana el exclude
`**/Persistence/**` para que los archivos viejos no compilen dos
veces durante el movimiento; el csproj de Game y el de Tests añaden
`ProjectReference` a `WorldofGoses.Persistence`. La seam
`InternalsVisibleTo("WorldofGoses.Persistence")` en Domain.asmInfo es
lo que permite al appler ver esos internals sin filtrar la API
pública.

Lo que el jugador NO nota: nada cambia en pantalla, en el formato de
save, en la velocidad de carga, ni en la semántica de ninguna
migración. El mundo se serializa exactamente igual que antes; la
v34 sigue siendo v34. Lo que el próximo implementador de un feature
sí nota: ya no puede abrir un save DTO desde Domain sin que el build
falle — el boundary `Domain → Persistence` está cerrado por test.

**Sin schema.** No hay migration; no cambia la persistencia.

---

## A5-A: la capa Application deja de significar sólo "snapshots"

**2026-08-12** · arquitectura · sin cambio de schema · 1211 pruebas superadas
y 1 omitida sobre 1212

Lo que NO se nota, y es el grueso del trabajo: `WorldofGoses.Application`
deja de ser el cubo donde viven los read models y pasa a ser un ensamblado
con dos responsabilidades. Sigue conteniendo los snapshots inmutables
(`CityStatusSnapshot`, `ConstructionSnapshot`, `BuildingDetailSnapshot`,
`CityMacroSnapshot`, etc., más `MacroStreetLiveViewState`/`MacroCitizenSnapshot`
movidos a `game/scripts/Application/`), pero ahora también expone un único
**facade de casos de uso engine-free**, `CityGameSession`. Cada método
público del session es un caso de uso: autorizar construcción, asignar un
ciudadano a un edificio o a un proyecto, cosechar un sitio de cultivo,
fabricar una herramienta, despachar o cancelar una expedición, sembrar la
primera noche, avanzar el reloj del mundo, sembrar los bosques iniciales.

`CityWorldController` ya no orquesta esas operaciones directamente. Sigue
siendo el dueño temporal de `CityWorld` (la persistencia aún recibe la
instancia y será abordada en A6-A7), pero cada wrapper público que toca
estado de juego delega en `_session.<Método>` y sólo después traduce el
resultado a `EmitSignal(...)` y a `SaveNow()` cuando corresponde. Los
resultados son los `*Result` que ya existían en el dominio
(`AssignmentResult`, `ToolCraftResult`, `CultivationActionResult`,
`ExpeditionStartResult`, `ConstructionAuthorizationResult`,
`HeroCreationResult`, `HeroIncorporationResult`, `WoundRecoveryResult`).
No se introdujo una nueva jerarquía de resultados; se reutilizaron los
outcome types que ya describían cada modo de fallo posible.

El session no expone `Execute(Action<CityWorld>)`, `GetWorld()` ni
`WithWorld(...)`. El facade recibe el `CityWorld` por constructor (sin DI
container, sin service locator, sin MediatR, sin `ICommandHandler<T>`) y
todo el código de Presentation llega al dominio únicamente a través de sus
métodos. Los únicos `_world.` que sobreviven en el controller son las
costuras legítimas: la persistencia (`_world.Restore(...)`,
`WorldPersistence.SaveToSlot(_world, ...)`), las suscripciones a eventos
del dominio (`_world.BuildingChanged += ...`), los `internal` fixture
seam para los visual regression (`SeedFixtureWorld`,
`RestoreFixtureWorld`, `AdvanceWorldTickForFixture`, etc.), y los chequeos
de validez de selección (`_world.GetBuilding(id) is null`).

El guardrail nuevo es `UseCaseDelegationTests`. Lista cada método de caso
de uso del controller y verifica que el cuerpo llama a
`_session.<Nombre>`, no a `_world.<Nombre>`. Cuando se añada un comando de
gameplay nuevo al controller sin pasar por el session, el build falla
antes de llegar a revisión. No detecta arquitectura mediante nombres
privados: enumera únicamente los wrappers públicos que ya sabemos que son
casos de uso.

Lo que el jugador NO nota: nada cambia en pantalla. Lo que el próximo
implementador de un feature sí nota: ya no puede añadir un comando nuevo
directamente al controller — tiene que crear el método correspondiente en
`CityGameSession` y delegar.

**Sin schema.** No hay migration; no cambia la persistencia.

---

## A5: las capas dejan de ser una convención y pasan a ser ensamblados

**2026-08-11** · arquitectura · sin cambio de schema · 1209 pruebas superadas
y 1 omitida sobre 1210

Lo que se nota: en el panel de ciudad, con el juego en español y una
construcción en curso, "3 días", "Activa", "60%" y todas las cantidades de
recursos se dibujaban con la última letra partida por la mitad. Ya no. La
barra de scroll vertical de Godot no reserva ancho: se dibuja **encima** del
borde derecho del contenido, y esa columna alinea todo a la derecha. Hacían
falta dos condiciones a la vez —que el panel fuese lo bastante alto para
scrollear y que el valor llegase al borde— y por eso sobrevivió tanto: el
fixture de ciudad ociosa cabe y se ve perfecto, y en inglés las etiquetas son
más cortas. Cada fixture existente mostraba una condición, ninguno las dos.

Lo que NO se nota, y es el grueso del trabajo: `Domain` y `Application` son
ahora ensamblados propios (`src/WorldofGoses.Domain`,
`src/WorldofGoses.Application`), proyectos `Microsoft.NET.Sdk` sin referencia
a GodotSharp. `using Godot` en cualquiera de los dos es un **error de
compilación**, comprobado añadiendo uno y viendo fallar el build. Antes la
regla la sostenía un test que hacía grep de las fuentes: detecta el error
honesto y nada más. Las fuentes no se movieron de sitio salvo los 15
read models, que pasan a `game/scripts/Application/`.

Levantar la frontera destapó seis miembros del dominio a los que la
presentación llegaba de tapadillo, invisibles mientras un solo ensamblado
hacía que `internal` no significara nada. Ninguno se abrió en bloque:
`IsLaborTime`, `RegisterCitizen` y `SustainWound` pasan a `public` porque son
consultas y comandos legítimos; `Gather` sigue `internal` —su documentación
dice que nadie fuera del dominio drena un parche, y el controlador lo estaba
haciendo en bucle— y el bucle se mudó dentro de `CityWorld`; el setter de
`ConstructionProject.Progress` sigue `internal`, así que en juego real una
obra sólo avanza por el tick, y los fixtures usan
`SeedProgressForFixture`, que clampa; `ConcludeFirstNightForFixtures` pasa a
`public` y la intención que llevaba su `internal` se mudó a un test que fija
los sitios de llamada, que es más estricto que lo anterior.

**Sin schema.** No hay migration; no cambia la persistencia. Godot arranca en
headless y carga el mundo del slot; los dos ensamblados nuevos se despliegan
junto al del juego.

---

## A4: el macro view empieza a dejar de ser una mega-clase

**2026-08-11** · arquitectura · sin cambio de schema · 1206 pruebas superadas
y 1 omitida sobre 1207

Lo que se nota: la macro view ya no declara en línea 41 constantes, 11 colores
y 3 rutas de escena — viven en `MacroViewConstants`, su única fuente de
verdad. Las 8 funciones puras de proyección viven en `MacroProjectionHelpers`. La
geometría de obstáculos vive en `MacroObstacleGeometry`. La
construcción de texto de selección de ciudadano vive en
`MacroSelectionTextBuilder`. Los records `PlotBox` / `TreeBox` viven en
`MacroStreetRenderer`; `PlacementLotBox` / `PlacementCellBox` viven en
`PlacementPresenter`. `MacroHitRects` y `MacroPlotLookup` son las costuras
de records-bag entre renderer, interaction y journey. El renderer owns el
band-layer stack, la Painter abstraction, la caché de texturas de edificio,
el terreno gastado, la biome del suelo, las listas de plots/trees, los
estados de citizen, el territory map, el band occupancy, y el world
envelope. `MacroInteractionController` owns selection + hover state +
`WorldStatusBubble` + cursor. `CitizenJourneyPresenter` owns el founder
state + el journey dictionary + `StreetNavigationServerPlanner`. `MacroCameraController`
owns zoom + free/follow + lateral/depth anchor + pan + transition timing +
building-entry push. `PlacementPresenter` owns el estado de placement: el
flag activo, el tipo elegido, los lotes y celdas proyectados, y el lote
bajo el cursor o seleccionado. La macro view pasa de **4917 a 4223
líneas** (Δ –694, –14.1%).

Lo que NO se nota: lo movido son constantes, helpers puros, records,
costuras, estado de rendering, estado de interaction, estado de journey,
estado de camera, estado de placement, los `Draw*` methods del placement,
los de los obstacles (`DrawPlacementLots`, `ProjectPlacementFootprint`,
`DrawParcelTerritoryTints`, `DrawSteppedTintTrapezoid`,
`DrawSteppedPlacementFootprint`, `DrawSteppedPlacementEdge`,
`DrawNaturalResourceUnit`, `DrawStorageFullBadge`) y `DrawCultivationSite`.
Los métodos de interaction (TryClick, TryRightClick, UpdateWorldHover,
OpenGatherMenu, OpenCultivationMenu, etc.) siguen embebidos en la vista.
El comportamiento (píxeles, autoridad A2, frontera dominio/presentación,
scheduling) no cambia. `PacedRouteSteps` y `ReconstructRouteProgress`
siguen paces contra la ventana del dominio.
`ArchitectureBoundaryTests.Presentation_DoesNotConfirmCitizenArrival`
sigue con la allowlist vacía. Los `internal static` que las pruebas
tocan siguen siendo accesibles a través de forwarders de una línea.

Los 12 archivos colaboradores suman **~2.2k líneas**, cada uno con su
única responsabilidad: renderer, interaction, journey, camera, placement,
y los helpers puros (constants, projection, obstacle geometry, selection
text) más las dos costuras de records-bag (hit rects, plot lookup).

**Sin schema.** No hay migration; no cambia la persistencia.

El enrutamiento de clicks también se unifica: el orden de prioridad
(árbol → ciudadano → edificio) estaba escrito dos veces, una en
`TryClick` y otra en `TryRightClick`, de modo que los dos botones podían
separarse en silencio y el click derecho actuar sobre algo distinto de lo
que el izquierdo habría seleccionado en el mismo píxel. Ahora ambos
resuelven el objetivo con un único `MacroInteractionController.HitTest`,
y sólo difieren en qué hacen con él. La vista conserva el "qué hacer"
(inspector, menús, entrada a edificio); el controller sólo responde
"qué hay ahí".

**Verificado con clicks reales, no leyendo código.** Los fixtures
`construction-placement`, `construction-placement-hover-invalid` y
`construction-placement-confirm-click` se capturaron contra este árbol y
contra HEAD en un worktree limpio: los frames coinciden, y el click de
puntero real sigue autorizando la construcción (Farm en curso, madera
7→5, dock primario restaurado). El refactor movió la búsqueda del lote
más cercano —duplicada literalmente en la ruta de hover y en la de
click— a un único `PlacementPresenter.TryFindNearestLot`.

El enrutamiento se verificó igual, inyectando clicks reales del sistema
operativo sobre el mundo: click izquierdo en un árbol lo selecciona
("Wood · 8 units of wood remain", con el sprite del árbol clicado);
click derecho sobre el mismo píxel lo selecciona y además abre el menú de
recolección; y en un píxel donde se solapan un recurso y un ciudadano
gana el recurso, que es el orden de prioridad de siempre.

---

## A2: el viaje de un ciudadano lo termina el reloj, no el sprite

**2026-08-11** · arquitectura · schema v34 (sin cambio) · 1206 pruebas superadas
y 1 omitida sobre 1207

Lo que se nota: un ciudadano llega a su puesto porque ha pasado el tiempo, no
porque una animación lo haya dicho. Cerrar la vista macro, un tirón de frames o
una ruta que el planificador no sabe resolver ya no pueden dejar a nadie
caminando para siempre ni congelar un edificio en `WorkersInTransit`.

Había dos autoridades para un mismo hecho. En vivo, el viaje solo terminaba
cuando `MacroStreetLiveView` avisaba de que su sprite había llegado; sin el
juego abierto, el mismo viaje terminaba por ticks transcurridos. Era una
decisión consciente y documentada — evitaba que el tiempo simulado escondiera a
un caminante o arrancara la producción antes de su llegada visible — pero
contradice tres reglas que están por encima de una nota de arquitectura: *live y
offline usan las mismas reglas de dominio*, *las escenas no deciden reglas*, y
*el dominio gana sobre su representación visual*.

Ahora existe **un solo tick**. `AdvanceOfflineWorldTick` desaparece, y
`CompleteDueTravel` dentro de `AdvanceWorldTick` es el único sitio donde un
viaje acaba: cuando el reloj alcanza `TravelArrivalTick`. Los comandos
`ConfirmCitizenArrivedAtAssignment` y `ConfirmCitizenArrivedHome` se eliminan
del dominio y del controller, y una prueba de límite con lista vacía impide que
vuelvan.

**Sin migración.** Todo lo que el contrato necesita se persiste desde v19:
localización lógica, tick de salida, dirección, compromiso y orden permanente.
El tick de llegada se deriva, no se guarda, para que la duración siga siendo una
regla y no un valor que pueda desviarse de ella. Una partida guardada con
alguien atascado `InTransit` se cura sola en el primer tick tras cargar.

La vista sigue dibujando el viaje, pero ahora lo reparte sobre la ventana del
dominio con el mismo cálculo que ya usaba para reanudar un viaje a medias tras
cargar: llegada dibujada y hecho coinciden, 2x y 4x aceleran solos, y restaurar
y caminar dejan de ser dos caminos de código. El paso sigue siendo discreto;
solo cambia su ritmo, que pasa a salir de `AbstractTravelTicks` (30) en vez de
la cadencia de render.

Tres defectos latentes caen de paso: la lista blanca de compromisos excluía
`None`, así que quien volvía a casa tras perder su compromiso no llegaba nunca;
el batching offline no tenía término de viaje y podía saltarse una llegada; y el
camino offline nunca emitía `BuildingChanged` al llegar, cosa que el comando
borrado sí hacía.

Desviación de comportamiento a la vista: quien llega a casa con una orden
permanente vuelve a salir en el mismo tick — visible ahora que los viajes
terminan de verdad. Y un fundador que llega al refugio cena, cosa que antes no
ocurría porque se quedaba congelado en mitad de la calle.

---

## A3: el HUD persistente deja de reconstruirse en cada tick

**2026-08-11** · arquitectura · sin cambio de schema

Lo que se nota: abrir el macro con un mundo activo ya no paga un
rebuild completo del status bar, el city summary y la crónica por cada
tick de simulación. Las superficies persistentes ahora actualizan sus
hijos en sitio; solo `ExpeditionPanel` (modal oculto por defecto) y los
widgets estructurales raros reconstruyen. El comportamiento visual y
las pruebas siguen verdes.

El status bar reemplaza `QueueFree` + `new` por un `ApplySnapshot` que
muta los labels, iconos y tooltips de los chips de recurso. La crónica
mantiene un pool de filas persistentes y las oculta o las reusa por
identidad. `ExpeditionPanel` cierra un leak de lambdas en
`_controller.WorldTickAdvanced` que sobrevivía al `_ExitTree`, y
agrega un guard `if (!Visible) return` para que el modal oculto no
procese ticks. Un cache compartido path→Texture2D corta las llamadas a
`ResourceLoader.Load` que la barra, los docks y la crónica hacían en
hot paths.

---

## A1: la frontera Presentation → Domain queda cerrada por el controller

**2026-08-11** · arquitectura · sin cambio de schema

Lo que se nota: ningún nodo de presentación toca ya `CityWorld` ni sostiene
una entidad viva del dominio. El controller expone solo *snapshots* y
*queries* inmutables; los mutadores del agregado (`Ledger`, `Patch`)
viven ahora `internal`, de modo que solo `CityWorld` puede ejecutarlos.
Las pruebas del límite pasan; los únicos accesos directos que quedan en
`Presentation` son tres ficheros documentados como deuda A2 (la animación
de llegada del fundador, el panel de debug de combate, y el guion de
fixtures visuales). Behaviour y UX idénticos.

---

## El rail deja de negociar su columna: un solo cuerpo visible

**2026-08-10** · schema v34 (sin cambio) · presentación

Lo que se nota: abrir y cerrar el Registro ya no vacía la lista de
expediciones. `VER` y las tarjetas vuelven juntos, porque ya no hay dos
hermanos peleando por la misma columna.

El defecto era estructural, no un fallo de refresco. `_scroll` y
`ChroniclePanel` eran hermanos `ExpandFill` del mismo `VBoxContainer`, y Godot
tenía que repartir una altura entre dos aspirantes cuyos mínimos cambiaban al
plegarse. `VER` sobrevivía por estar en un hermano `ShrinkBegin` con mínimo
natural; la lista de tarjetas, el único nodo negociable, no. Medido: el cuerpo
quedaba en **2 px** con tarjetas de 25 px — visibles, maquetadas en ninguna
parte, dibujadas nunca. El código lo compensaba invalidando y reordenando tres
ancestros (`UpdateMinimumSize`, `QueueSort`, `ResetSize`) tras cada toggle.

Ahora existe `AccordionHost`, reutilizable y ajeno a expediciones y crónica:
varios cuerpos, un único hueco compartido, exactamente uno visible. Los dos
headers viven en la columna del rail y siguen siempre a la vista; los cuerpos
se intercambian debajo. Como un `Container` de Godot excluye del mínimo a los
hijos invisibles, no queda reparto que perder: desaparecen `RequestRailRelayout`
y las tres llamadas de invalidación, y el `MaxHeight` de 360 px del cuerpo de la
crónica —piso y techo a la vez, y la causa directa del ahogo— se elimina.

Las pruebas que fijaban el parche como contrato se reescribieron para custodiar
el invariante nuevo: un solo `ExpandFill`, ambos headers fuera del host, un solo
cuerpo visible, y ausencia de `QueueSort`/`ResetSize`/`UpdateMinimumSize` en el
rail. Su reaparición es la señal de que la guerra civil volvió.

**Cuatro sesiones de fixtures rojos tenían una causa concreta.** El montaje
descartaba en silencio el fallo de `StartExpedition`, así que la captura salía
con código 0 y escribía un PNG de la pantalla equivocada. Al hacerlo hablar:
`outcome=MemberUnavailable, unavailableReason=Wounded`. El Founder estaba
**herido** por el combate que entregamos dos commits antes. Los diagnósticos
anteriores —«fuera de horario», «madurez del save»— eran incorrectos y quedan
corregidos. Los fixtures del rail siembran ahora un mundo propio, ya pasada la
primera noche, así que no dependen del slot 0.

El fixture del round-trip tampoco sabía ver este bug: comprobaba
`IsVisibleInTree()`, que es exactamente lo que el defecto dejaba intacto. Ahora
exige que el cuerpo mida al menos lo que mide su primera tarjeta. Verificado por
A/B: **1102 px** con la estructura nueva, **2 px** con la anterior.

Baseline: build 0/0; 1185 pruebas superadas y 1 omitida sobre 1186, sin cambio
de recuento; catálogos y schema v34 intactos.

**Deuda que sigue abierta**, registrada en M-14 y no presentada como resuelta:
`expedition-rail-rail-protagonist` y `expedition-rail-phase-focus` fallan
también con la estructura anterior (A/B hecho), así que son previos y no
regresiones. Y las fixtures de click en ventana siguen sin ser fiables: el
helper escala la posición por `DisplayServer.WindowGetSize()`, de modo que la
ventana bootstrap de 50×50 documentada manda el click lejos del objetivo. La
vía fiable es headless; el frame en ventana sí confirma visualmente tarjetas y
`VER` juntos.

---

## El Spirit Trail ya es la primera expedición completa

**2026-08-10** · schema v33 → v34 · expedición/combate/apertura

Tras `SpiritDeparted`, el Founder puede partir inmediatamente sin Cache ni
Food. El Spirit Trail dura cuatro horas de mundo, inicia su encuentro tras
media hora, enfrenta al mismo CombatSession melee+ranged visible o en segundo
plano, continúa después de la victoria hasta una manifestación física del
rastro y muestra el regreso antes de devolver al Citizen a la ciudad. No entrega
Wood ni otra recompensa inventada: el resultado actual es `Discovery`.

El Founder desarmado usa Basic Attack y Skill 1 mediante un baseline de sesión
explícito que no crea equipo ni experiencia de arma. Un arma real futura toma
precedencia. Schema v34 elimina el arma sintética y la reserva Food exactas de
v33, y guarda la versión de reglas del encuentro para que un combate legacy en
curso no cambie al cargar. Save/load y offline preservan cooldown, comandos,
posición lógica, outcome, llegada al objetivo y consecuencias exact-once.

Baseline al cierre: build 0/0; 1185 pruebas superadas y 1 omitida sobre 1186;
catálogos válidos con 1050 IDs de plantilla y 324 claves de runtime; cadena de
migración `33 => MigrateV33ToV34` registrada.

Los once fixtures de viaje/combate/objetivo/regreso produjeron 22 frames
locales a 1280×720 y 1920×1080 **contra el slot 0 que existía en esa máquina en
ese momento**; capturas, logs y frame-time quedan fuera de Git. Esa firma no es
reproducible bajo demanda: revalidados aquí sobre un slot 0 más temprano
(tick 11509), `expedition-live-early` y `expedition-live-travel` fallan, y
`expedition-rail-chronicle-roundtrip` sigue fallando, mientras que los fixtures
que no dependen de una expedición activa —`expedition-rail-empty`,
`expedition-components-default`— pasan limpios. La causa sigue siendo la
registrada en M-14: `StartExpedition` no arranca y `CityPrototype` descarta el
fallo en silencio (`if (!started.IsSuccess) return;`), de modo que la captura
sale con exit 0 y escribe la pantalla equivocada. El diagnóstico anterior de
«fuera de horario» era incompleto: esta tanda falló a hora laboral
(tick 13043 → 2243 dentro de la ventana 1200–2400), así que el disparador es el
estado del save, no sólo la hora. Mientras el fixture no siembre su propio
estado, ninguna firma visual de expedición debe darse por vigente en otra
máquina o en otro slot.

---

## El combate lateral ya ocupa espacio real

**2026-08-10** · schema v33 (sin cambio) · combate/presentación

El encuentro observable ahora simula una línea autoritativa dentro de la misma
`CombatSession`: Citizens y enemigos avanzan hacia su target hasta entrar en
`AttackRange`, se plantan y atacan. No existe rama para retroceder, de modo que
un ranged alcanzado por melee permanece en su sitio salvo que un impacto lo
desplace. Impulse atacante y Stability defensora gobiernan un primer knockback
determinista; velocidades, rangos y radios de cuerpo viven en dominio y el
replay save/offline reconstruye el mismo resultado sin persistir `Node.Position`.

`ExpeditionStage` dejó de dibujar combatientes estáticos y reutiliza un
`CombatantView` por participante. Los placeholders muestran facing, HP,
avance, Basic Attack, Skill, impacto, knockback y derrota a partir de snapshots
y eventos; sus tweens redondean coordenadas visuales y nunca calculan daño.
No se añadió movimiento manual, kiting, hitboxes de gameplay, Chains, Traits,
formación, boss ni reloj/velocidad privados.

El rail derecho también recupera su contenido inicial: abrir Chronicle pliega
las expediciones y cerrarlo vuelve a mostrar cards y `VER`.

Baseline medido al cierre: build 0 errores / 0 advertencias; 1168 pruebas
superadas y 1 omitida sobre 1169, incluidas 13 de `CombatSpatialTests`; schema
v33 sin migración; agent context 474/474 y catálogos 1049/324. El arranque
headless conserva el fallo ambiental Windows `-1073741819` ya conocido.

**Los fixtures visuales de expedición no pudieron ejecutarse en este cierre.**
`expedition-live-early` y `expedition-rail-chronicle-roundtrip` fallan ambos
con la misma causa raíz: `StartExpedition` no arranca en el slot cargado y
`CityPrototype` la descarta en silencio (`if (!started.IsSuccess) return;`),
así que no hay card, no hay `VER` y la captura escribe un PNG de la vista macro
con `EXPEDICIONES · 0`. El save se lee con `--wog-visual-capture`, que desactiva
escrituras, pero la progresión offline aplicada al cargar desplaza la hora del
mundo con el tiempo real: la captura que hoy funcionó a media jornada falla a
`Día 2 · 18:56 · Fuera de horario`, con el héroe en casa. Los fixtures no son
herméticos y fallan de forma silenciosa —exit 0 y PNG de la pantalla
equivocada—, que es precisamente la forma de fallo que una matriz visual no
debe tener. El movimiento espacial queda respaldado por pruebas de dominio, no
por firma visual, y el presupuesto de frame de la vista en vivo sigue sin
medirse desde que se conectó la sesión.

---

## El primer encuentro ya avanza como una sesión observable

**2026-08-10** · schema v32 → v33 · combate/expedición

El Spirit Trail del Founder crea ahora una `CombatSession` propiedad de la
ciudad y asociada al `ExpeditionId`. Cada tick mundial avanza un paso del mismo
motor determinista que `ResolveToEnd`; volver a la ciudad o reabrir `VER` no
detiene ni recrea el encuentro. Basic Attack continúa automáticamente, AUTO
gobierna solo el gasto de la Active Skill y los inputs 1–4 convergen con click y
focus en un único comando por slot. Salud, enemigos, cooldown, AUTO y outcome
se proyectan desde estado real; RETIRADA permanece deshabilitada y no se añadió
movimiento, Chains ni un reloj privado.

Hasta que el onboarding materialice el arma elegida, el primer Spirit Trail
asigna al Founder desarmado una familia provisional determinista entre las
cuatro ya soportadas y la persiste en su loadout. Schema v33 conserva el paso
lógico y el historial reproducible de comandos AUTO/manual para reconstruir la
misma sesión después de cargar.

El alcance observable queda deliberadamente estrecho: solo
`SpiritTrailSearch`, con Founder como único integrante. Reconocimientos y
sorties materiales equipados conservan su resolver agregado anterior. Durante
una sesión activa el catch-up offline usa los mismos ticks canónicos que el
juego en vivo, y los comandos aceptados de AUTO/Skill dejan el save marcado
para que cerrar inmediatamente tampoco los pierda.

Los saves v32 también cruzan este cambio sin quedar atrapados: un Spirit Trail
Founder-only todavía outbound —o en una frontera Encounter aún no resuelta—
recibe la misma arma provisional determinista al migrar. Las fases posteriores
preservan su loadout histórico; una dupla legacy no canónica no se invalida y
termina mediante el resolver agregado anterior.

Baseline medido: build 0/0, 1154 pruebas superadas y 1 omitida sobre 1155,
36 pruebas de migración verdes, `WorldSave.CurrentVersion = 33` con la cadena
`32 => MigrateV32ToV33` registrada y `save.Version != 32` como guarda.

Regresión de rendimiento **abierta y no resuelta**: `expedition-live-early`
mide 51–55 ms de `Performance.Monitor.TimeProcess`, por encima del presupuesto
de pico de 40 ms, frente a 18,7 ms del mismo fixture antes de conectar la
sesión de combate. No es ruido de máquina: en la misma tanda
`macro-hud-default` midió 6–18 ms, así que el coste es propio de la vista en
vivo. El fixture captura y la revisión visual pasa; el presupuesto de frame
no. Queda registrado como deuda, no como verificación superada.

---

## La expedición activa ya puede abrir una perspectiva lateral estructural

**2026-08-10** · schema v32 (sin cambio) · presentación

Una expedición activa ofrece ahora `VER` desde el rail de ciudad y abre una
única `ExpeditionLiveView` dentro del `GameUiShell`. La barra global permanece
con el mismo reloj y Speed 1x/2x/4x; la transición oculta las superficies macro
sin reconstruirlas y Volver/ESC regresan a la ciudad sin pausar, cambiar
velocidad ni resolver la expedición.

La vista proyecta ruta lineal, fase, integrante real, salud/aguante disponibles
y progreso. Compone cuatro puestos de escuadra y cuatro Active Skills, y reserva
AUTO/RETIRADA como controles deshabilitados. El stage lateral es estático: el
fixture muestra Founder y dos amenazas, pero todavía no existen movimiento,
hitboxes, daño, combate espacial ni relojes privados. Cuando el dominio no
publica dificultad o enemigos, la UI lo declara desconocido en vez de inventar
loot o telemetría.

La convergencia de layout posterior usa la referencia local de Expedition HUD
solo como autoridad geométrica: el battlefield ocupa el centro, las columnas
de información enmarcan sus lados y escuadrón, cuatro Skills octogonales y
AUTO/RETIRADA se reparten la franja inferior sin salir del canvas. Los Skills
crecen mediante nuevas dimensiones lógicas —sin `Scale`— y sus ocho anchors de
Trait permanecen ligados a los lados. No se añadió gameplay ni telemetría.

Verificación de cierre: build limpio, familias HUD/snapshots/controller/
expediciones verdes, catálogos EN/ES válidos y `expedition-live-early`
capturado e inspeccionado sobre el canvas 1280×720; el runtime 1920×1080
conserva esa misma composición lógica. Un click real sobre `VER` abre la vista
y ESC vuelve a la ciudad sin modificar Speed ni resolver la expedición.

---

## La futura expedición en vivo ya tiene componentes visuales reutilizables

**2026-08-10** · schema v32 (sin cambio) · presentación

Todavía no existe `ExpeditionLiveView` ni se ejecuta combate. Este incremento
construye y valida solamente su gramática reusable: cuatro puestos visuales de
escuadra, cuatro Active Skills y un Skill Slot octogonal real con estados
Empty/Locked/Ready/Cooldown/Disabled. El primer fixture muestra Founder + tres
puestos bloqueados y Skill 1 lista + tres skills bloqueadas; Locked usa `[X]`
y texto, y Cooldown muestra tiempo restante y progreso.

Los ocho lados del octágono reservan anchors invisibles independientes para
Traits futuros, sin `TraitDefinition`, tooltip ni evolución. La UI anticipa
cuatro Citizens sin cambiar `ExpeditionRequest.MaxTeamSize`, y reutiliza la
paleta, tipografía y cromo `Hud*` existentes. No reaparecen
`SimulationControls`, `PlayPauseButton` ni una pausa global.

Baseline medido: build 0/0, 1118 pruebas superadas y 1 omitida sobre 1119 (+4
sobre el incremento anterior), catálogos válidos con 1012 IDs de plantilla y 301
claves de runtime. Las tres fixtures del showcase capturan a 1280×720 y
1920×1080; las de teclado y gamepad salen idénticas byte a byte, que es
exactamente el ciclo de foco horizontal compartido que exige
`VISUAL_REGRESSION.md`. Las etiquetas de andamiaje del showcase siguen en
inglés a propósito: son texto de depuración, no superficie de jugador.

---

## La apertura prioriza el primer combate visual del Founder

**2026-08-10** · schema v32 (sin cambio) · dirección de producto

Este incremento no implementa gameplay. Realinea el siguiente vertical: tras
onboarding, primera noche y `SpiritDeparted`, el Spirit Trail debe llevar al
Founder a un encuentro lateral automático dentro de unos cinco minutos,
continuar al objetivo y regresar mientras la ciudad sigue avanzando. La regla
que bloqueaba toda profundidad de combate hasta cerrar EG-5/EG-6 queda
superada solo para ese vertical; la consolidación agrícola se conserva como
EG-5C y el combate amplio permanece diferido.

Quedan fijados un único reloj sin pausa, velocidades 1x/2x/4x que no cambian al
abrir la vista expedicionaria, Basic Attack automática, vanguardia futura de
cuatro con Founder-only en la primera salida, cuatro skills octogonales con
solo Skill 1 conectada, movimiento hasta `AttackRange` sin kiting y knockback
modulado por Stability/Impulse. Traits, Chains, carroza, `SPACE`, formación
avanzada y Skills 2–4 no entran todavía. Spirit Trail deja de significar
`1 Food → Wood`; dura unas cuatro horas de mundo, no consume Food por existir y
mantiene abierta su recompensa material.

Baseline de apertura: build 0/0, 1114 pruebas superadas y 1 omitida sobre 1115,
schema v32, 474 checks de contexto y catálogos EN/ES válidos. El boot headless
del snapshot falló con `-1073741819` (0xC0000005) y la captura no se produjo por
cliente 50×50; ninguno se presenta como verificación exitosa. El fallo de boot
no reproduce: cinco ejecuciones posteriores de
`--headless --path game --quit-after 3` salieron con código 0, así que se
registra como caída de teardown intermitente, no como regresión.

---

## El mundo ya no se puede pausar, y los controles sueltos vuelven a la barra de estado

**2026-08-10** · schema v32 (sin cambio) · presentación

Lo que se nota: la superficie flotante de abajo a la derecha
(`SimulationControls`, con su botón de play/pausa) ha desaparecido. El
control de velocidad vive ahora en el *utility cluster* del borde
derecho de la barra de estado, junto a Cámara y Menú, compartiendo el
mismo cromo de dock en vez de flotar solo en una esquina. Sigue
ciclando las tres velocidades (1× → 2× → 4× → 1×) con el mismo
apilado de iconos de play, ahora centrado con márgenes simétricos.

La pausa se ha eliminado como concepto, no sólo como botón:
`SpeedChoice.Paused` ya no existe y el jugador sólo puede acelerar el
mundo. Es lo coherente con una ciudad que avanza con el juego cerrado
— un botón que detiene un mundo que de todos modos sigue avanzando
mientras no miras prometía un control que nunca tuvo.

ESC recupera el gesto estándar de «tecla atrás abre el menú»: con la
vista macro activa lo abre, con el menú abierto lo cierra (o cierra
antes la confirmación de reinicio), y con un perfil de héroe o un
detalle de edificio en pantalla deliberadamente no consume el evento
para que `CityPrototype` pueda devolver al jugador a la ciudad. El
menú, además, vuelve a abrirse: su botón estaba suscrito a `Toggle`
dos veces —una aquí y otra desde la vista macro—, así que cada clic lo
abría y lo cerraba en el mismo fotograma.

Baseline medido: build correcto, 1114 pruebas superadas y 1 omitida
sobre 1115, `HudCompositionTests` en 51/51. Los másters de audio
(`audio/`, 4 GB de `.wav` y `.pkf`) y las capturas de regresión visual
(`docs/session-state/captures/`) pasan a estar ignorados: el
repositorio no tiene LFS configurado y esos binarios no se diffean.

---

## La barra superior distingue cada recurso y ya no se queda callada cuando hay más de los que caben

**2026-08-09** · schema v32 (sin cambio) · presentación

Lo que se nota: las nueve `ResourceType` que pueden llegar a aparecer
juntas en la barra superior tienen ahora siluetas distintas — Piedra no
es Piedra Pequeña, Comida no es Comida Silvestre, Madera no es Ramas,
Pociones es un frasco deliberado. Cuando el catálogo crezca y la barra
no quepa, la fila ya no se recorta en silencio: enseña un chip `+N`
cuyo tooltip lista los recursos ocultos con su cantidad exacta. Las
cantidades que cruzan los mil se abrevian (`1.2K`, `18.4K`, `1.1M`) en
la fila y se quedan exactas en el tooltip — la decisión de despachar
una expedición no se toma a ciegas.

### Estructural (S)

- Las prioridades de la barra superior y del panel lateral de la ciudad
  vienen de un único `ResourcePriority.Sequence` — antes cada superficie
  tenía su propia copia, lista a separarse en cuanto alguien añadiera
  un recurso.
- El tope visible (`MaxVisibleResourceChips = 5`) y la condición
  asociada (añadir el chip `+N` cuando hay más) viven como constante
  documentada en `CityStatusPanel`, no como un cálculo de layout en
  `_Process`.
- `CompactNumber.Format` aplica en la barra y en los tooltips;
  `FormatExact` reserva el separador de miles para los tooltips.
  Los tipos numéricos del dominio siguen siendo `int`.

### Iteración visual (V)

- Las siluetas nuevas de `ResourceIcon` se evalúan a 16 px dentro de la
  celda de 24 px que ya reservaba la barra. Coordenadas enteras, sin
  antialiasing, y curvar (tronco, manzana, frasco) se hace apilando
  rectángulos, no con curvas reales.
- La paleta por recurso se queda en la zona del material: gris para
  piedra, marrón para madera, verde para fibra, rojo para manzana, gris
  azulado para hierro, violeta para pociones. La modulación por acento
  de linaje se aplica encima como antes.
- El catálogo del showcase expone los nueve `ResourceType` con icono,
  nombre, cantidad pequeña y cantidad grande, así las colisiones de
  silueta son visibles de un vistazo y se puede verificar el formateador
  compacto en la misma captura.

---

## El panel de expediciones se dobla y deja de ahogar la pantalla, y sus piezas ya sirven a la futura pantalla de expediciones

**2026-08-09** · schema v32 (sin cambio) · presentación

Lo que se nota: la columna derecha del HUD macro, donde vive la lista de
expediciones en curso y la crónica, ahora se cierra como cualquier otro
panel del HUD. Cuando está plegada deja sólo el encabezado `EXPEDICIONES ·
N` con un chevron — la ciudad se queda con el mundo visible sin perder
el indicador de que hay algo pasando. Cada tarjeta de expedición ya no
imprime la lista entera de miembros (`Aster, Lira, ...`) en su cuerpo;
los nombres sobreviven sólo dentro del tooltip del botón "detalles". La
fase (`Outbound`, `Encounter`, etc.) ya no es una línea de texto suelta
sino un chip con glifo a la izquierda y la palabra localizada a la
derecha, igual que las superficies que ya reutilizan `HudBadge` y los
nuevos `HudStateBadge`. La hoja se cierra con el mismo gesto que el panel
de la ciudad; el estado del pliegue es efímero (no se guarda).

### Estructural (S)

- El rail pasa a ser un `VBoxContainer` con un `CollapsiblePanelHeader`
  en la parte superior; el cuerpo plegable contiene las tarjetas y la
  crónica. La crónica mantiene su propio pliegue interno
  (compact/full) — no se fusiona con el pliegue del rail, sino que se
  oculta junto con él cuando el rail se cierra.
- La cabecera del pliegue carga el formato `ui.expedition_rail.header`
  con un conteo: expediciones activas cuando hay alguna, filas
  compactadas de la crónica cuando la ciudad está en calma.
- El pliegue del rail es efímero: nada se serializa en `WorldSave`, ni
  en `EditorPrefs` ni en `ConfigFile`. La preferencia del jugador
  pertenece a la sesión, no a la partida guardada.
- `ExpeditionIcon.Leading(item)` resuelve el glifo de identidad a partir
  del `SupplyResource` del snapshot, reusando `ResourceIcon` (mismo
  mapeo que la barra superior y el panel de la ciudad). No se inventa
  ningún `biomeId` ni se accede al `RewardResource` — el snapshot no
  lo expone, y ampliarlo tocaría el dominio.
- `HudStateBadge` se añade como widget reutilizable (no sólo para
  expediciones) con la única responsabilidad de llevar glifo + etiqueta.
  Su mapa `IconFor(ExpeditionPhase)` vive como fuente única que usan
  la tarjeta, el showcase y los tests. `Outbound` y `Resolved` comparten
  marca de verificación a propósito; `Returning` y `Retreating`
  comparten flecha — la palabra localizada distingue las dos.

### Iteración visual (V)

- Tarjeta compacta: la identidad (recurso + nombre) sustituye al
  `Leaf` genérico. La fase pasa de `Label "HudCaption"` a `HudStateBadge`
  con glifo. Los miembros se eliminan del cuerpo y pasan al tooltip del
  botón "detalles" con la clave `ui.expedition_rail.members_tooltip`.
- Se conserva `StatChip.HudIconValue` para tiempo restante y suministros,
  `HudProgressBar` para el avance, y el botón cancelar cuando
  `CanCancel` lo permite.
- El showcase (`HudComponentShowcase`) gana una sección `STATE BADGE`
  con las seis fases, y un bloque `EXPEDITION REUSE PATTERNS` con cinco
  composiciones sólo visuales: `ExpeditionMemberCard`, `RouteNode`,
  `DecisionOption`, `BestiarySummaryCard`, `RewardItemCard`. Cada una
  está construida con `HudCard` + `HudMetricRow` + `HudProgressBar` +
  `IconButton` + `ResourceIcon` — ningún widget nuevo dedicado a
  expediciones. La composición prueba que `DecisionTray` no hace falta:
  las decisiones de 2-4 vías se cubren con `IconButton` + `HudButton`
  / `HudButtonSelected` que ya usa el panel de planificación.

### Tests

- Nuevos guardas estructurales (`HudCompositionTests`): el rail usa
  `CollapsiblePanelHeader`, no persiste el pliegue, la tarjeta compacta
  no renderiza los miembros en línea y usa `HudStateBadge`, y el mapa
  de fases cubre los seis valores del enum.
- Tests dedicados (`HudStateBadgePhaseMapTests`): cada `ExpeditionPhase`
  resuelve a un `res://` no vacío; `Returning` y `Retreating` comparten
  glifo a propósito; `Outbound` y `Returning` no se colapsan.
- Catálogo de localización: dos claves nuevas (`ui.expedition_rail.header`,
  `ui.expedition_rail.members_tooltip`) en EN y ES.
- Suite completa: 1111 superadas, 1 omitida (pre-existente), 0 fallidas.

---

## El panel lateral de la ciudad lee el estado real y la ciudad habla tu idioma al instante

**2026-08-09** · schema v32 (sin cambio) · presentación

Lo que se nota: la columna izquierda del HUD macro ya no se queda en
"población 3/3" como única cifra. Ahora muestra cinco renglones útiles
bajo `ESTADO` — horizonte de comida, ciudadanos trabajando, en casa,
próxima cosecha y jornada activa/pau­sada — y dos de ellos llevan una
advertencia visual cuando el dominio ya la justifica (comida por agotarse,
cose que llega después de que se acabe la comida). La lista de recursos
aparece en el orden que importa leerla — primero lo que alimenta, luego lo
que construye, al final lo demás. Y si el jugador cambia el idioma en
medio de la partida, el panel se reescribe sin esperar al próximo tick
de simulación.

### Estructural (S)

- La sección de identidad, la barra de progreso de vivienda y el orden de
  renderizado (identidad → estado → recursos → construcción) se conservan.
- `ConstructionQueueItem` ya no mezcla cadenas crudas en inglés con
  `UiText.Get` — cada causa de parada pasa por la clave correspondiente.
- El panel se suscribe a `LocaleChanged` y se da de baja en `_ExitTree`;
  el panel deja de depender de que llegue un evento de simulación para
  reescribir el idioma.
- El panel no añade nuevos dominios: las cifras siguen siendo
  `CityStatusSnapshot` — `FoodHorizonDays`, `CitizensAtWork`,
  `CitizensAtHome`, `TicksUntilFirstHarvest`, `IsLaborTime`,
  `HousingCapacity`. Cero métrica inventada.

### Iteración visual (V)

- Sección `ESTADO` añadida con cinco renglones `HudMetricRow` + una barra
  de vivienda al final. Las etiquetas y formatos van por
  `ui.city_summary.*` y `UiText.Format`.
- Recursos re-secuenciados por supervivencia → construcción → resto
  (`ResourceSequence`, orden estático).
- Las advertencias sólo se pintan cuando el dominio ya da la regla:
  `FoodHorizonDays < 1` y `TicksUntilFirstHarvest > FoodHorizonDays *
  TicksPerInGameDay`. La barra de vivienda no lleva glifo (no hay regla
  defendible).

### Tests

- Nuevos guardas estructurales (`HudCompositionTests`): el panel lee los
  cinco campos autorizados, los umbrales de advertencia sólo cubren los
  dos casos definidos por el dominio, la secuencia de recursos antepone
  comida, el panel se suscribe a `LocaleChanged`, y `ConstructionQueueItem`
  no conserva ninguna cadena cruda en inglés. Más una invariante de
  catálogo: cada clave nueva existe en ambos `.po` (EN y ES).
- Suite completa: 1068 superadas, 1 omitida (pre-existente), 0 fallidas.

### Capturas

- `$env:TEMP\wog-city-summary\city-summary-en-1280x720.png` y
  `…-1920x1080.png` (panel en inglés, sin y con obra activa).
- `…-city-summary-es-…` (panel en español, glifos y orden preservados).
- `…-city-summary-housing-full-…` (vivienda al 100%).
- `…-city-summary-no-construction-…` (sección de construcción vacía).
- Pendiente re-toma humana para `city-summary-low-food` (la captura
  automatizada compite con la progresión offline de la ranura
  persistente; el código de advertencia está verificado por test y
  disparo manual).

---

Entries dated before 2026-08-03 were reconstructed from commit subjects when
this file was introduced. They are deliberately thin: their detail was never
written down at the time, and inventing it now would be fabrication. Read
their commits for the real content.

---

## El dock primario deja de ser un strip de iconos y se separa la cámara del reloj

**2026-08-09** · schema v32 (sin cambio) · presentación

Lo que el jugador nota son tres cosas. La primera: la franja inferior ya no
tiene seis cuadrados anónimos — ahora lee cinco destinos con su nombre debajo
del icono (Héroe, Obra, Exp., Norma, Gente), igual que en la referencia
Proposal 06 que se guardó al inicio de la fundación del HUD. La segunda: el
botón de pausa ya no vive entre esos cinco destinos — vive, junto con el
selector de modo de cámara, en un pequeño cluster de iconos en el borde
derecho de la barra superior, donde nunca se confunde con un destino de
navegación. La tercera: el control de simulación de la esquina inferior
derecha se quedó en lo suyo, sólo pausa y velocidad — la cámara se fue al
cluster de arriba, donde el resto de las utilidades globales viven.

El bible ya decía `etiquetado`; la implementación anterior vivía en tensión
con esa línea. Este pase cierra esa distancia sin tocar el render del mundo,
la lógica de la cámara, `PlayPauseButton` o `SpeedButton`. La composición
macro sigue midiendo 240 px a la izquierda, 236 px a la derecha y 520×60 para
el dock primario etiquetado en el lienzo lógico fijo de 1280×720.

### Estructural (S)

- `GameUiShell`, `CityStatusPanel`, `ActionDock`, `ContextInspector`,
  `ChroniclePanel`, `ExpeditionRail`, `CitySummaryPanel`, `ModalHost`,
  `OverlayLayers`, `Tokens`, `IconButton`, `PlayPauseButton`, `SpeedButton`
  y `PauseMenu` (sólo cambia el valor por defecto de `OpenButtonPath`)
  intactos.
- `PrimaryNavDock` ↔ `ActionDock` siguen siendo mutuamente exclusivos en la
  misma zona inferior central.
- Cada superficie HUD sigue siendo dueña de su puntero
  (`MouseFilterEnum.Stop`); el ciclo de foco horizontal explícito se mantiene.
- La regla "el dock no puede ensancharse con la resolución" (UI_PATTERNS §11)
  sigue vigente: el nuevo tamaño vive en el lienzo lógico 1280, igual que
  antes.
- Los assets `art/references/` siguen siendo referencia, no contrato.

### Iteración visual (V)

- `PrimaryNavDock.custom_minimum_size` 300×52 → 520×60 (re-afirmar sólo tras
  visto bueno humano en ambos tamaños oficiales).
- Ancho por botón 40 → 88 (`PerButtonWidth` en el script, no literal).
- `SimulationControls.custom_minimum_size` 184×40 → 76×32.
- Nuevo `UtilityCluster` dentro de `CityStatusPanel` después de la población,
  antes del chip de guardado: dos `IconButton` 40×40 sólo icono con
  tooltips.

### Tests

- Relajados a rangos y a constantes con nombre: `Vector2(300, 52)` →
  rango `[480, 560] × [56, 72]`; `dockRect.Size != new Vector2(300, 52)` →
  `dockRect.Size != PrimaryNavDockSize` (constante en `CityPrototype.cs`).
- Mantenidos: superficies autoradas, propiedad de puntero, exclusión mutua,
  MacroActions/NavigationRail ausentes, aislamiento de flechas en el mundo,
  controles de simulación autorados y `FocusNeighborLeft/Right` cíclicos.
- Nuevos guards estructurales para el cambio: el dock ya no posee
  `MenuButton`, `CityStatusPanel` expone `UtilityCluster` con `CameraButton`
  y `MenuButton`, `PauseMenu.OpenButtonPath` apunta al nuevo menú, y
  `SimulationControls` ya no construye un `IconButton` de cámara.

### Verificación

- Build limpio (`dotnet build` → 0 errores, 0 advertencias).
- Suite completa: 1062 superadas, 1 omitida (pre-existente), 0 fallidas.
- Capturas antes/después en `$env:TEMP\wog-hud-convergence-{before,after}`
  a 1280×720 y 1920×1080.
- Pendiente: visto bueno humano sobre las dimensiones finales del dock
  etiquetado y el cluster de utilidades.

---

## La infraestructura de agentes deja de pagar release por cualquier cosa

### Modos y riesgo

Tres modos ahora — `SURGICAL`, `FEATURE`, `RELEASE` — y tres niveles de
riesgo — `LOW`, `MEDIUM`, `HIGH`. Un cambio cosmético ya no exige Full snapshot,
ni la matriz visual completa, ni una revisión de Quality Guardian con todo el
catálogo de invariantes. Un cambio de schema sigue exigiéndolo todo. El
escalado es ahora proporcional al riesgo, no al tamaño del commit.

Las decisiones viven en:

- `docs/ai/WORKFLOW_MODES.md`
- `docs/ai/RISK_MODEL.md`
- `docs/ai/DOMAIN_CONSULTATION.md` — leer estado existente no activa el dominio
- `docs/ai/DOCUMENTATION_IMPACT_GATE.md` — un doc sólo se abre si su contrato
  cambió
- `tools/Get-VerificationPlan.ps1` — recomendación determinista, sin LLM
- `docs/ai/AGENT_WORKFLOW_REFACTOR_REPORT.md` — métricas antes/después y el
  motivo de cada decisión

### Verificación proporcional

`Validate-AgentContext.ps1` ya no corre en cada commit: sólo cuando el diff
toca `.agents/`, `.claude/`, `.codex/`, `AGENTS.md`, `CLAUDE.md`, `docs/ai/`,
`scripts/`, `tools/`, o el instalador. Lo mismo para la validación de
localización y la captura visual. La matriz visual completa se reserva para
`RELEASE` o un cambio arquitectónico de presentación.

### Skills fuera del slice, borradas

Seis skills que el slice actual (2D pixel art, Godot 4 + C#/.NET,
single-player) nunca pidió:

- `godot-3d-essentials` — sin contenido 3D
- `godot-multiplayer` — single-player
- `game-ai` — los ciudadanos son personales, no FSM/A\*
- `godot-gdscript` — C#/.NET sólo, política local
- `godot-2d-movement` — sin avatar de jugador
- `router` — motor fijo, detección no aporta

Quitar estas seis (más seis archivos de `references/` y los espejos huérfanos
en `.claude/skills/` y `.codex/skills/`) baja la corpus siempre-cargado de 40 a
34 skills. `skills-lock.json`, `Install-GodotDotNetSkills.ps1` y el §11 del
validador se actualizaron al nuevo conjunto.

### Quality Guardian

Tres profundidades — `PRESENTATION_REVIEW`, `DOMAIN_REVIEW`, `SYSTEM_REVIEW` —
y una sola revisión por `FEATURE`. Antes corría una revisión completa después
de cada subtarea; ahora corre una vez, a la profundidad del riesgo.

### Lo que se quedó como estaba

- `DomainBoundaryTests` sigue activo — sin `using Godot` en
  `game/scripts/Domain/`.
- El `AuthorGuardHook` sigue activo.
- La separación dominio / presentación, dominio / motor, sigue intacta.
- `CityPrototype.cs` se queda con su 1,956 líneas: el dispatch de fixtures y
  el seam runtime están demasiado entrelazados para extraerlos sin poner en
  riesgo la matriz visual. El motivo queda en
  `AGENT_WORKFLOW_REFACTOR_REPORT.md` §12.

### Measured baseline

- `dotnet build`: 0 advertencias, 0 errores.
- `dotnet test`: 1058 superadas, 0 fallidas, 1 omitida (era 1015 / 0 / 1; las
  +43 vienen de los tests del refactor y de trabajo previo no medido).
- `Validate-AgentContext.ps1`: 474 / 474 checks.
- `Sync-AgentContext.ps1`: 34 skills, 8 agents, 0 errores.
- Ningún cambio al schema, a gameplay, a balance, a lore, a ciudad,
  expediciones o ciudadanos. Esta entrada es de infraestructura.

---

**2026-08-08** · schema v32 (sin cambio) · EG-5

Tres arreglos que sólo existen porque la entrada anterior puso superficies
permanentes donde antes no había ninguna. Ese es el patrón que vale la pena
notar: enmarcar la ciudad no rompió nada por sí solo, pero invalidó tres
supuestos que se habían escrito cuando la pantalla estaba vacía.

### Connected

- **Un hueco propio para el diálogo diegético.** El globo de la primera noche, el
  espíritu y las brasas pasan de `OverlayLayers.Tutorial` a
  `OverlayLayers.WorldDialogue`: por encima del tinte ambiental, por debajo de
  todo HUD persistente y de los modales. La decisión original —`DECISION_LOG.md`,
  la enmienda queda anotada bajo ella en vez de reescribirla— se tomó cuando no
  existían `CitySummaryPanel` ni `ExpeditionRail`, así que "por encima del HUD"
  era inofensivo; con las rails puestas, el diálogo las tapaba. El globo además
  se acota al corredor central, de modo que ninguna de las dos rails queda
  cubierta y la línea completa se sigue leyendo. Los clics fuera del globo siguen
  llegando al mundo.
- **Una flecha deja de hacer dos cosas a la vez.** Con la vista macro sin
  obstruir, las flechas físicas se consumen antes del reparto de foco de GUI, así
  que una sola pulsación ya no puede desplazar la cámara *y* mover el anillo de
  foco del dock al mismo tiempo. El D-pad del mando sigue siendo la vía explícita
  de navegación por foco, y con un modal o un menú contextual abierto sus
  controles recuperan la propiedad normal del teclado.
- **La ruta Construcción → Héroe espera a que el modal se cierre.** Un clic real
  en *View Hero* pide el cierre del modal antes de seleccionar el perfil a
  pantalla completa, de modo que el panel y su scrim ya no sobreviven a la
  transición por encima de la pantalla nueva.

### Verified

Build 0 errores / 0 advertencias. Tests **1044 / 1045** (1 omitido conocido,
previo), 3 más que la entrada anterior. Arranque headless limpio. Contexto de
agentes 517/517. Localización 976 plantillas y 288 claves de runtime. Esquema sin
tocar en v32.

Cuatro filas nuevas del matrix, todas con entrada real y no con llamadas a
método: `macro-arrow-focus-isolation` y `pause-arrow-focus` inyectan teclas
físicas —Derecha mueve la cámara sin cambiar el foco del dock; con Pausa abierta,
Abajo mueve Resume → Settings y la cámara no se mueve—, `construction-hero-route`
usa un puntero real, y `firstnight-manifested` comprueba que el diálogo queda
detrás de ambas rails. Firmado a 1280×720 y 1920×1080.

**No verificado:** el harness reportó picos aislados de arranque y de frame por
encima de los 40 ms en los fixtures de diálogo y flechas. Esta pasada **no hace
ninguna afirmación de rendimiento**; queda como medición pendiente, no como
resultado.

## La fundación del HUD deja de ser un escaparate y se convierte en la pantalla

**2026-08-08** · schema v32 (sin cambio) · EG-5

La entrada anterior dejó una fundación que nada consumía. Ahora la consume el
juego entero: las cuatro superficies que aquel trabajo tenía explícitamente fuera
de alcance existen, y las pantallas conectadas —Construcción, Expediciones,
Políticas, Ciudadanos, Pausa— pasan a compartir su tipografía y sus roles de
botón en vez de mantener cada una su propio vocabulario.

Lo que un jugador ve: la ciudad enmarcada por superficies estables en vez de
rodeada de controles sueltos. Arriba una barra de 40 px de borde a borde con
marca, contexto de linaje/día/hora, un marcador de recursos sólo-icono respaldado
por el ledger, y población/capacidad reales. A la izquierda `CitySummaryPanel`
(240 px), a la derecha `ExpeditionRail` (236 px). Abajo al centro un
`PrimaryNavDock` de 300×52 sólo-icono que **cede su zona** al `ActionDock` de
480×72 durante la colocación, y abajo a la derecha `SimulationControls` con
play/pausa, velocidad y modo de cámara.

### Connected

- **Dos superficies desaparecen en vez de acumularse.** `NavigationRail` se borra
  entera a favor de `PrimaryNavDock`, y `OfflineReportPanel` a favor de un
  `ChroniclePanel` único embebido en el rail: modo compacto con cuatro filas
  significativas, modo expandido que reemplaza el resumen de expediciones dentro
  del mismo rail y añade el resumen offline, los bloqueadores agrupados y hasta
  80 eventos compactados. `ChronicleEventProjection` queda como **única** regla
  de filtrado y compactación, de modo que no hay una segunda superficie de log
  que pueda discrepar de la primera.
- **Las primitivas de la fundación se usan tal cual.** `ConstructionQueueItem` y
  `ExpeditionCompactCard` son composiciones sobre ellas, no un segundo sistema de
  marcos: el estado bloqueado se escribe como texto localizado y tooltip, nunca
  sólo por color.
- **Dos iconos promovidos por un estado real.** `backpack.svg` para Expediciones
  y `clipboard-note.svg` para Políticas — el dock sólo-icono no puede repetir un
  glifo para acciones distintas. `game/assets/ui/icons/24/` pasa a 33 SVG. Los
  seis iconos ya promovidos que traían `currentColor` se reescriben a relleno
  blanco: `currentColor` importa como negro y un tinte multiplicativo no puede
  aclararlo, así que el HUD no podía teñirlos.
- **El rail y el dock reclaman su propio input**, rueda incluida en los límites
  de scroll, y la cadena de foco vertical alcanza detalles, cancelar válido y el
  toggle del Chronicle.

### Verified

Build 0 errores / 0 advertencias. Tests **1041 / 1042** (1 omitido conocido,
previo), 26 más que la entrada anterior. Arranque headless limpio. Contexto de
agentes 517/517. Catálogos de localización válidos: 976 identificadores de
plantilla y 288 claves de runtime. Esquema sin tocar en v32.

`UI_AUDIT.md` §4 registra la firma humana del 2026-08-08 a 1280×720 y 1920×1080
para el Chronicle embebido, el dock de 300×52 y las cinco pantallas conectadas.

**No verificado en esta sesión:** las capturas de esa firma viven en `%TEMP%` como
artefactos de revisión y no se volvieron a generar aquí; lo medido arriba es
build, tests, arranque, contexto y localización, no una segunda pasada visual.

## El HUD gana una escala propia, y un borde de un solo píxel

**2026-08-08** · schema v32 (sin cambio) · EG-5

La propuesta 06 —`art/references/Proposal 06 — minimalist workstation.png`— pone
en pantalla el doble de filas que la escala actual permite. Medida contra el
viewport lógico de 1280×720, la diferencia no está en la paleta: sus rellenos
(luminancia 8, 12 y 20) ya coinciden casi exactamente con los `panel_elevated` y
`panel_card` que el proyecto tiene. Está en dos cosas — **el borde es de 1 px** y
el texto baja a 14–20.

Esto es sólo la fundación. Ninguna superficie del HUD la consume todavía, y eso
es deliberado: `TopStatusBar`, `CitySummaryPanel`, `NavDock` y `ExpeditionRail`
quedan fuera del alcance.

### Connected

- **Un solo tile sostiene todo el cromo del HUD.** Medí el grosor de marco de
  todos los tiles huecos del pack: los rectangulares van de 3 a 6 px, y el único
  artefacto de **1 px** es `Small tiles/Thin outline/tile_0069`, un contorno
  redondeado de 10×10. De él salen **7 composites** —`hud_surface`, `hud_inset`,
  `hud_card`, `hud_button`, `hud_button_selected`, `hud_button_danger`,
  `hud_badge`— que se diferencian sólo por el relleno, que es exactamente lo que
  hace la referencia. Hover, pressed y disabled reutilizan esos PNG con
  `modulate_color`; `hud_dock.tres` es `hud_surface.png` con otro padding.
- **Corrección registrada.** Este trabajo empezó asumiendo que ningún recurso del
  pack podía dar 1 px y que haría falta `StyleBoxFlat`. Era falso: `tile_0069` y
  `tile_0092` estaban señalados como candidatos pero sin medir. Al medirlos, la
  decisión se invirtió y todo marco del HUD es un asset Kenney real. `StyleBoxFlat`
  sobrevive sólo en el **relleno** de progreso, y `StyleBoxLine` en el separador —
  ambos nombrados uno a uno en el test, para que un tercero tenga que ser una
  edición visible.
- **Dos composites promovidos y retirados.** `hud_card` y `hud_dock` se hornearon
  primero desde `tile_0019` (3 px) y `tile_0018` (4 px) y se pusieron al lado del
  de 1 px en el escaparate. A 1920×1080 los remaches de esquina de `tile_0019` se
  leían como artefactos y `tile_0018` doblaba su propio borde: ambos se
  reconstruyeron sobre `tile_0069` y los PNG perdedores se borraron en vez de
  quedarse sin consumidor.
- **Perfil tipográfico aislado.** `HudBrand` 20, `HudHeader` 18, `HudLabel` 16,
  `HudBody` 16, `HudNumeric` 16, `HudCaption` **14** — el primer tamaño por debajo
  del suelo de 16 que tenía el proyecto. Ninguna variación de pantalla se tocó: el
  diff del tema son 121 inserciones y cero borrados, y
  `ScreenVariations_AreUnchangedByTheHudProfile` falla si alguien edita `BodyText`
  creyendo que edita `HudBody`.
- **Seis primitivas `[GlobalClass]`**: `HudSectionHeader`, `HudMetricRow`,
  `HudResourceRow`, `HudProgressBar`, `HudBadge` y `CollapsiblePanelHeader`.
- **`HudIconValue` no existe, a propósito.** Era `StatChip` con el hueco cambiado:
  misma celda de icono de 24 px, misma altura, y la variación de etiqueta ya era
  un parámetro. El hueco pasó a ser parámetro y `StatChip.HudIconValue(...)` nombra
  el rol. El escaparate existe para cazar justo eso, y cazó éste.
- **El linaje no repinta el HUD.** Los assets de linaje son marcos de 6–8 px y el
  painter normaliza márgenes a 14/12, más del doble de lo que cabe en una fila de
  24 px: pintarlos sobre `HudSurface` cambiaría *minimum sizes*, que los
  invariantes prohíben a un tema de linaje. La identidad llega por `IconAccent`.

### Verified

Build 0 errores / 0 advertencias. Tests **1015 / 1016** (1 omitido conocido,
previo a este cambio), de los cuales **34 nuevos**; comprobé que los guardias
fallan de verdad mutando el tema en dos sitios antes de revertir. Arranque
headless limpio. Contexto de agentes 448/448. Importaciones de fuentes pixel
válidas. Capturas reales de `HudComponentShowcase.tscn` a **1280×720 y
1920×1080**: los 14 px se leyeron a 3× sobre la captura de 720p —píxeles sólidos,
sin franja gris— que es la única evidencia que vale para bajar del suelo
anterior. El bloque de advertencia se comprobó **desaturado a escala de grises**:
el signo `[!]`, el glifo, el `-9` y el `94%` sobreviven todos sin color.

**No verificado:** nada consume la fundación todavía, así que no hay prueba de
que resista una composición real de HUD. Y las filas son de **24 px donde la
referencia usa 22**: los Pixelarticons son SVG de rejilla 24 estricta con trazos
de una unidad, y re-rasterizarlos a 0.667 deja cada borde en coordenada
fraccionaria. Cerrar esos 2 px necesita iconos dibujados en rejilla menor, que es
trabajo de arte y no una constante de layout.

## Un solo pack de UI en el juego, y la medida real de lo que ese pack puede dar

**2026-08-07** · schema v32 (sin cambio) · EG-5

`ButtonWarning` venía del kit viejo `art/Kenney/`: un tile de 16×16 escalado 3×
a 48×48, con un borde tres veces más gordo que la pizarra nativa de 32×32 que
usan `ButtonText` y `ButtonPrimary` justo al lado. La guía de iconografía prohíbe
explícitamente *"mezclar componentes de varios paquetes de UI sin ajustar
previamente su estilo"*, y esa mezcla vivía dentro de una misma familia de
botones. El rojo destructivo y el verde de progreso pasan al pack Pixel
Adventure, nativos, y con eso **`game/assets/ui/kenney/` deja de tener un solo
consumidor y se borra entero** — los cinco archivos muertos que arrastraba
(`ancient_brown`, `ancient_grey`, `grey`, `grey_pressed`, `green_pressed`) se van
con él en vez de podarse uno a uno.

Lo que un jugador ve: el botón destructivo ya no desentona junto a los demás. Lo
que el repositorio gana es más grande que eso, y es una medición.

### Connected

- **7 de 504 tiles importados.** `Tiles/Small tiles/Thick outline/tile_0071` →
  `red`, `tile_0070` → `red_outlined` (el contorno blanco que el pack ya trae
  como estado resaltado, ahora el `hover`), `tile_0075` → `green`.
  `red_pressed` reutiliza `red.png` con `modulate_color`, así que no se promovió
  ningún asset para un cambio de brillo. `content_margin` sigue siendo 16/4: no
  se movió ninguna métrica de layout.
- **`tools/New-KenneyContactSheet.ps1`.** El pack no trae nombres semánticos —
  todo es `tile_NNNN.png`, sin XML— así que un tile sólo se puede identificar
  mirándolo. El script compone los tiles con vecino más cercano y rotula cada
  uno con su índice sobre la propia rejilla del pack, de modo que
  `índice = fila * columnas + columna` se sostiene y una promoción puede citar un
  índice real en lugar de una suposición.
- **Los tiles Large son 9-slice; los Small no.** `slate_raised_dark.png` es
  1020/1024 opaco y llena su lienzo, luego `texture_margin = 8` es correcto. Los
  Small son sprites de ~10×10 centrados en un lienzo de 16×16 con 3 px de
  relleno transparente: con `texture_margin = 4` el corte parte el borde y deja
  el anillo de luz interior dentro del centro que se tilea, y eso se ve como una
  rejilla de puntos repetida. El valor correcto es **6**, que apoya el centro
  sobre el interior uniforme de 4×4. Verificado a 1280×720 y 1920×1080.
- **El pack no tiene ningún tile oscuro.** El centro opaco más oscuro de los 91
  tiles Large es luminancia **114**; `StyleBoxFlat_panel` es 17 y
  `StyleBoxFlat_panel_elevated` es 11. Las piezas de pizarra tienen 4–6 tonos
  distintos, así que oscurecer una con `modulate_color` hasta el valor del
  proyecto comprime su rango tonal a ~7/255 — indistinguible de un relleno
  plano. **Este pack puede dar botones, chips, casillas y widgets pequeños;
  no puede dar las superficies oscuras de panel de este juego.** Por eso
  `OverlayPanel`, `Panel`, `PanelCard`, `ScrollContainer` y `StatusStrip` siguen
  siendo `StyleBoxFlat`, ahora con la justificación concreta escrita en
  `ASSET_INVENTORY.md` en lugar de por omisión.
- **`PanelAction`, `PanelIdle` y `PanelWarning` fuera del tema.** Las tres
  resolvían al *mismo* stylebox que `PanelCard` y ninguna escena ni script las
  referenciaba: prometían una distinción que el tema no entregaba, de forma que
  un panel `PanelWarning` se veía exactamente igual que una tarjeta neutra.
- **`UI_PATTERNS.md` §5 decía algo falso.** Afirmaba que el tema registra un tipo
  base `Button` con valores por defecto; no existe, y un `Button` sin variación
  cae a la fuente y los styleboxes grises del motor. Queda corregido y anotado:
  registrarlo es una red de seguridad real, pero también da márgenes de
  contenido nuevos a cualquier botón sin anotar —un cambio de tamaño— así que
  pertenece a un pase que pueda revisar las superficies afectadas.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido del
snapshot JSON de `VerticalLoopPersistenceTests`, previo a este cambio). Arranque
headless limpio. Contexto de agentes 448/448. Localización válida: 922
identificadores de plantilla y 283 claves de runtime, sin claves nuevas.
Importaciones de fuentes pixel válidas. Capturas reales a **1280×720 y
1920×1080** de `pause-menu-reset` (el rojo nuevo junto al botón pizarra, con el
anillo de foco dorado), `expedition-idle` y `construction-scroll`.

**No verificado:** el relleno verde de `ProgressBar` no se vio en vivo — ningún
fixture del estado inicial muestra una barra con progreso. Su geometría es la
misma que la del rojo, ya comprobada, pero queda como comprobación manual, junto
con el aplastamiento de los cortes cuando la razón de llenado es menor que los
márgenes.

## ESC durante la colocación, comprobado con una tecla de verdad

**2026-08-07** · schema v32 (sin cambio) · EG-5

El dock contextual se metió entre el jugador y el mundo, y sus botones pueden tomar
el foco. Que ESC siguiera cancelando la colocación estaba en el código
—`_placementActive && ui_cancel` en `_UnhandledInput`— pero **leer el código no es
verificar**, y la matriz visual no tenía ninguna fila que ejerciera una tecla.

La fixture `construction-placement-escape` entra en modo colocación e inyecta un
`ui_cancel` real por `Input.ParseInputEvent`, no llamando a `CancelPlacement`. La
captura confirma el recorrido entero: el dock desaparece, los solares de colocación
se limpian, vuelve el menú de construcción y el botón del rail muestra su glifo de
cierre.

Se envía pulsación **y** liberación: `IsActionPressed` solo dispara en el flanco, y
una acción encallada se filtraría a la siguiente fixture.

### Connected

- **Ocho guardas nuevas de composición del HUD** (`HudCompositionTests`), que
  afirman la escena y no los píxeles: las propiedades que merece la pena proteger son
  justo las que una captura esconde. Un rail que vuelve a `mouse_filter = 2` se ve
  igual mientras deja pasar sus clics al mundo; un inspector que pierde
  `grow_vertical = 0` se dibuja bien hasta que su texto salta a una segunda línea.
  **Cada guarda se comprobó rompiendo lo que guarda**: inyectar `mouse_filter = 2` en
  el rail y borrar `grow_vertical = 0` del inspector hizo fallar exactamente esas dos
  y ninguna más. Una guarda que no puede fallar no es una guarda.
- Cubren además superficies que ninguna fixture alcanza: `AssignmentPanel` y
  `ProductionPanel` se ocultan para hogares y Ayuntamiento.

### Verified

Build 0 errores / 0 advertencias. Tests **981 / 982** (1 omitido conocido), desde 973.
Arranque headless limpio. Contexto de agentes 448/448. Captura de la fixture nueva a
1280×720.

## El chip del reloj deja de recortar, y el espaciado empieza a tener nombres

**2026-08-07** · schema v32 (sin cambio) · EG-5

Subir el icono de chip de 12 a sus 24 px reales en la entrada anterior arrastraba
una consecuencia que no era visible: `ClockChipWidth` valía `180f` con el
presupuesto calculado para un icono de 12, y su envoltorio tiene `ClipContents =
true`. Con el icono real, "Día 99 · 23:59" habría perdido los últimos dígitos **sin
ningún error visible**. Ahora se deriva del propio token —`168f +
Tokens.IconInline`— de modo que el presupuesto no puede volver a desincronizarse del
icono.

Y el espaciado empieza a tener vocabulario. Un recuento de las 71 llamadas literales
a `AddThemeConstantOverride` da 2, 4, 6, 8, 10, 12, 16, 18, 20, 22, 24 y 28: **no es
una escala, es un reparto casi continuo**, con el 18 sentado de forma incómoda entre
16 y 20. Nombrarlos es seguro y convierte un futuro re-escalado en una edición por
token; colapsarlos a un solo paso mueve métricas en superficies que ninguna fixture
dibuja, y eso pertenece a su propio pase con el escaparate abierto.

### Connected

- **Cinco tokens nuevos** —`SpacingRelaxed` 10, `SpacingComfortable` 12,
  `SpacingWide` 16, `SpacingSection` 20, `SpacingBlock` 24— y barrido de
  `ConstructionPanel`, `OfflineReportPanel` y `PoliciesPanel`. Se eligieron esos tres
  porque **tienen fixture**: el barrido se puede demostrar, no solo afirmar.
- El comentario de `Tokens` deja escrito que la escala todavía no es un ritmo, para
  que nadie la lea como si lo fuera.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. `construction-scroll` recapturado y comparado píxel a
píxel con la captura previa al barrido: **0 píxeles distintos** en los 316 800 de la
región del panel. El barrido cambia el espaciado interno; que el contenido interno
sea idéntico es la prueba de que no movió ninguna métrica.

## Un escaparate de componentes, y el icono que llevaba tiempo pisando su etiqueta

**2026-08-07** · schema v32 (sin cambio) · EG-5

La verificación era el punto débil de todo este trabajo. Varias primitivas solo se
alcanzan desde estados de juego estrechos: `AssignmentPanel` y `ProductionPanel` se
ocultan para hogares y para el Ayuntamiento
(`Visible = !isHome && !isTownHall`), así que **ninguna fixture de la matriz visual
las dibuja** y un cambio en su superficie no se podía ver. `ComponentShowcase.tscn`
pone todas las primitivas compartidas en una pantalla, revisable a las dos medidas
oficiales cuando haga falta.

Se amortizó en la primera captura.

### Connected

- **`Tokens.IconInline` pasa de 12 a 24, y `ChipHeight` de 20 a 24.** 12 reservaba
  la mitad del espacio que el glifo ocupaba de verdad:
  `TextureRect.StretchModeEnum.Keep` dibuja la textura a su tamaño natural por
  pequeño que sea el rect, y los iconos se importan a `svg/scale=1.0` sobre origen
  24×24. Resultado: **cada icono de chip se desbordaba a la derecha sobre su propia
  etiqueta y hacia abajo sobre el chip siguiente** — visible en la barra de estado
  desde antes de esta sesión, con la luna encajada contra "Día 1 · 05:59". La
  alternativa, escalar arte de píxel de 24 a 12, es un 0.5× que se come los trazos
  de un píxel; reservar el tamaño real cuesta 12 px de ancho por chip y conserva los
  glifos intactos.
- **La última columna del escaparate compone una ficha de expedición sin nada más
  que primitivas de ciudad** — `StatChip`, `ActionButton`, `PanelCard`. Es la prueba
  de reutilización en miniatura: si una pantalla de expedición necesita widgets
  propios, ahí es donde aparece primero.
- **Una fila nueva en la matriz visual**, con la instrucción de revisarla antes de
  tocar `Ui/Tokens.cs`, un `StatChip` o una variación de panel.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. Contexto de agentes 448/448. Escaparate y `macro-current`
capturados a 1280×720 tras el arreglo: los iconos quedan separados de su etiqueta y
la luna de la barra de estado ya no pisa la fecha.

## El linaje llega al panel por el tema, no rodeándolo

**2026-08-07** · schema v32 (sin cambio) · EG-5

Catorce superficies pedían su cromo de linaje llamando
`AddThemeStyleboxOverride("panel", LineageThemeRegistry.GetStyleBox(...))` sobre sí
mismas. Eso costaba tres cosas: un override local gana al tema, así que
`default_theme.tres` **no era** la autoridad visual que dice ser; casi todas lo
aplicaban una vez en `_Ready` y nunca más, de modo que cambiar de linaje a media
sesión las dejaba mostrando el anterior; y eran catorce oportunidades de hacerlo
distinto.

El motivo por el que *tenían* que sobrescribir es más aburrido de lo que parece: el
tema registraba `Panel` —el control `Panel`— pero **nunca registró
`PanelContainer`**, que es lo que estas superficies son en realidad. Un
`PanelContainer` pelado caía al stylebox gris del motor, y sobrescribir era la
única forma de parecerse al proyecto. Ya está registrado.

### Connected

- **`Ui/LineageThemePainter`.** Escribe la superficie del linaje activo en
  `PanelContainer`, `Panel` y `PanelCard` del tema del proyecto cuando el linaje
  cambia. `AssignmentPanel` y `ProductionPanel` dejan de sobrescribir y de
  suscribirse a `LineageChanged`: reciben exactamente el mismo stylebox que antes,
  ahora por el tema.
- **Solo los ocho linajes reales reciben marco de linaje.** Pedirle al registro
  cualquier otra cosa devuelve su *fallback*, `slate_raised_dark` —la textura de
  botón elevado, último recurso para que ninguna superficie quede sin estilo—. No
  es una superficie de tarjeta, y pintarla sobre `PanelCard` sustituía el composite
  autoral por pizarra de medio tono. **Medido, no supuesto:** movía el marco del
  rail de `(158,135,92)` a `(161,192,202)`. Con el linaje `default` el composite se
  conserva intacto.
- **Los márgenes de contenido se normalizan, no se heredan.** Los assets de linaje
  traen 8/7 y la tarjeta neutra 14/12. Un tema de linaje puede cambiar paleta,
  bordes, esquinas y rellenos; los invariantes le prohíben cambiar tamaños mínimos,
  y el padding es layout.

Quedan tres overrides del patrón, a propósito: `ConstructionPanel` es un
`OverlayPanel` y quitárselo cambiaría cómo se leen los modales; `CityStatusPanel`
muta los márgenes de contenido para la HUD compacta.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. Contexto de agentes 448/448. Localización 922/283. La
ciudad guardada es Vaelun, así que la captura de `macro-current` muestra el rail con
el marco de Vaelun llegado por el tema — que es justamente la función.

## Las acciones de colocación dejan de flotar sobre el mundo

**2026-08-07** · schema v32 (sin cambio) · EG-5

El modo de colocación repartía su interfaz por la pantalla: la instrucción era un
`Label` anclado **arriba del todo**, y los botones Confirmar/Cancelar un
`HBoxContainer` abajo construido con un `new Button` crudo y **sin superficie
ninguna**, de modo que las acciones flotaban directamente sobre el terreno. Dos
nodos, dos banderas de visibilidad, y la instrucción tan lejos de sus propios
botones como permitía el viewport.

`Ui/ActionDock.cs` los reúne en una bandeja inferior centrada con cromo real: la
instrucción y sus acciones en una sola superficie con un solo `Visible`. No es una
barra permanente — nadie la muestra salvo un modo que tenga algo que ofrecer, y la
ciudad queda despejada en cuanto ese modo termina. Esa misma forma es la que
necesitará una expedición para su bandeja de despacho o retirada.

### Connected

- **Construir los hijos al primer acceso, no solo en `_Ready`.** Segunda vez que
  aparece la misma trampa: el macro view precede al dock en la escena y etiqueta
  sus acciones desde su propio `_Ready`, que corre antes, así que construir solo en
  `_Ready` le entregaba botones nulos y **rompía el arranque**. `EnsureBuilt` es
  idempotente, con la misma forma que `CityStatusPanel.EnsureBuilt`. Queda escrito
  en `UI_PATTERNS.md` como regla: toda superficie compartida que una pantalla toque
  desde su `_Ready` debe resolverse al acceder.
- **`_placementInstruction.Visible` + `_placementFooter.Visible`** se reducen a
  `_actionDock.Show()` / `.Hide()`.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. Fixture `construction-placement` capturado a **1280×720 y
1920×1080**: la bandeja aparece abajo al centro con la instrucción, "Confirmar
ubicación" correctamente deshabilitado y "Cancelar", y el rail se oculta durante el
modo de colocación.

## El panel de selección deja de recolocarse cada frame

**2026-08-07** · schema v32 (sin cambio) · EG-5

`SelectionInfoPanel` lo construía el macro view en runtime y **se recolocaba en
`_Process` en cada frame mientras estaba visible**. El sondeo no era gratuito ni
arbitrario: una colocación de una sola vez competía con el asentamiento del tamaño
mínimo del contenedor de Godot y calculaba durante un instante un panel
absurdamente alto. La solución no era colocar mejor, era **dejar de calcular la
posición**.

Pasa a `Ui/ContextInspector.cs`, declarado en la escena y anclado abajo a la
izquierda con `grow_vertical = Begin`: queda fijado al borde inferior y crece hacia
arriba cuando su texto se parte. Sin callback por frame y sin carrera. La regla
general que deja escrita: **si un widget se recoloca en `_Process`, normalmente los
anclajes están mal.**

El nombre cambia porque el papel se amplía: `ShowSelection` toma un trío
icono/título/detalle, así que árboles, edificios y ciudadanos comparten una
superficie, y una pantalla de expedición podrá apuntar a la misma con un nodo de
ruta o una entrada de bestiario.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. Contexto de agentes 448/448. Localización 922/283.
Verificado con un clic real sobre un árbol del mundo: el inspector aparece anclado
y completo a **1280×720 y 1920×1080**, sin `_Process`.

## La navegación deja de cruzar la pantalla y se recoge en un rail

**2026-08-07** · schema v32 (sin cambio) · EG-5

`MacroActions` era una franja de 42 px de borde a borde justo bajo la barra de
estado: gastaba el ancho completo del viewport para siete botones y partía el
mundo en horizontal. Pasa a ser `NavigationRail`, un grupo vertical arriba a la
izquierda que se ajusta a su propio contenido.

Lo que un jugador ve: la ciudad recupera la franja superior entera y el mundo se
lee de un borde al otro. La navegación sigue permanentemente visible, ahora en
una esquina, con el marco de bisel del composite.

### Connected

- **`Ui/NavigationRail.cs`.** Posee su propia estructura y devuelve los botones
  como propiedades tipadas, así que `MacroStreetLiveView` —4576 líneas— guarda
  **una** ruta al rail en lugar de cinco rutas literales del tipo
  `"../MacroActions/Actions/PoliciesButton"`. Decidir qué abre cada botón sigue
  siendo del macro view: el rail es cromo, y el cromo no sabe qué es una pantalla.
- **Resolver los hijos al acceder, no en `_Ready`.** El macro view precede al rail
  en `CityPrototype.tscn` y Godot inicializa los hermanos en orden de árbol, así
  que cachear los botones en el `_Ready` del rail devolvía null y **rompía el
  arranque**. Reordenar la escena habría arreglado ese consumidor y habría dejado
  la trampa puesta para el siguiente.
- **El rail no se ensancha a mayor resolución, y no puede.** `project.godot` usa
  `stretch/mode=canvas_items` sobre una base 16:9 de 1280×720, de modo que
  1920×1080 es **el mismo** viewport lógico dibujado a 1.5×:
  `GetVisibleRect().Size.X` vale 1280 en las dos medidas oficiales de revisión. No
  hay espacio extra al que expandirse. Se quitó el código responsive que lo
  intentaba en vez de dejarlo como adorno muerto.
- **`users.svg` y `camera.svg` promovidos.** El rail dibujaba el héroe, el censo y
  el modo de cámara con el mismo `user.svg`. Con etiquetas de texto se toleraba;
  al recoger el rail a solo iconos, tres acciones sin relación quedaban como el
  mismo glifo repetido. Son navegación genérica, que la guía de iconografía asigna
  a Pixelarticons, así que el modelo de tres capas funciona como está previsto.
- **`IconButton.ShowLabel`.** Colapsa el botón a su icono conservando
  `ButtonText`. Vive en `IconButton` y no en el rail porque `SetIconAndLabel`
  tiene otros consumidores —el macro view reescribe los botones de construcción y
  cámara según su estado— y aplicar el colapso desde fuera habría hecho que la
  siguiente de esas escrituras restaurara el texto en silencio.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. Contexto de agentes 448/448. Localización 922/283.
Importaciones de fuentes pixel válidas.

**Verificado con clics reales**, no leyendo código: un clic en el botón de
construcción del rail abre el panel *y* el segundo botón cambia a su glifo de
cierre **sin** recuperar la etiqueta, que es la prueba de que `ShowLabel` aguanta
las mutaciones del macro view; un clic en un árbol del mundo sigue seleccionándolo
y poblando el panel de selección; el menú de pausa sigue encontrando su botón tras
cambiar la ruta del nodo. Capturas a 1280×720 y 1920×1080.

**Pendiente de esta fase:** el `ContextInspector` y el `ActionDock` del plan no
existen todavía. `SelectionInfoPanel` sigue construyéndose en runtime y sondeando
`_Process`, y el footer de colocación sigue siendo un `new Button` sin superficie.

## Los paneles ganan marco autoral sin ceder la paleta

**2026-08-07** · schema v32 (sin cambio) · EG-5

La entrada anterior midió que el pack no tiene ningún tile oscuro y dejó los
paneles en `StyleBoxFlat` con esa justificación. Queda una salida que la medición
no cerraba: el pack **sí** trae tiles cuyo centro es completamente transparente
(`tile_0008`, `tile_0009`, `tile_0019`, `tile_0032` en el set Large). Si el
relleno del proyecto se hornea dentro de ese marco, el resultado conserva el
marco de píxel autoral *y* la paleta — algo que ni el tile crudo ni un
`modulate_color` podían dar.

Lo que un jugador ve: el borde de los paneles pasa de una línea plana a un bisel
de 3–4 tonos con el ornamento de esquina del pack, y el interior sigue siendo el
mismo casi-negro de antes.

### Connected

- **`tools/New-CompositeStylebox.ps1`.** Toma un tile de marco hueco, inunda el
  interior *encerrado* con un color de relleno y remapea los tonos del marco sobre
  una rampa del proyecto. Dos reglas hacen que el resultado sea exacto y no
  aproximado: el relleno parte del centro y se detiene en el marco, así que los
  píxeles transparentes de fuera de una esquina redondeada siguen transparentes y
  el tile conserva su silueta; y el remapeo es uno a uno por luminancia, de modo
  que la rampa debe traer exactamente tantos colores como tonos tenga el tile —
  un desajuste es un error, no un ajuste silencioso al más cercano.
- **`panel_card` y `panel_elevated`.** `Panel`/`PanelCard` toman `tile_0008` con
  relleno `14,17,23,246` y rampa tostada; `OverlayPanel` toma `tile_0009` con
  relleno `9,11,16,251` y rampa dorada. Ambos rellenos y ambos tonos de borde son
  los valores que ya llevaba el `StyleBoxFlat` anterior, así que **la paleta no se
  movió**, y el dorado sigue reservado al panel elevado como decidió el pase del
  2026-08-06. `content_margin` sigue en 14/12 y 18/16: tampoco se movió ninguna
  métrica.
- **Cada PNG generado lleva su `.recipe.json`** con el tile de origen, el relleno,
  el mapeo de tonos y el recuento de píxeles interiores, así que el asset es
  reproducible desde el repositorio. Es el mismo patrón que ya siguen los paneles
  de linaje generados bajo `game/assets/ui/lineages/<linaje>/panel/`.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido).
Arranque headless limpio. Contexto de agentes 448/448. Localización 922/283, sin
claves nuevas. Capturas reales a 1280×720 y 1920×1080 de `expedition-idle`,
`construction-scroll` y `shelter-resources`, más un recorte a 6× de la esquina
del modal para leer el bisel.

**Dos consecuencias que no son ganancia neta y quedan anotadas:**
`OverlayPanel` **pierde su sombra** — `StyleBoxTexture` no tiene `shadow_size` y
la caja plana llevaba una difusa de 8 px; para un proyecto cuyos invariantes
piden píxel puro sin antialiasing la sombra difusa ya era discutible, pero es un
cambio real. Y **el composite no llega a los paneles que sobrescriben el tema**:
17 de las 24 llamadas a `AddThemeStyleboxOverride` del repositorio aplican
`LineageThemeRegistry.GetStyleBox("panel")` directamente sobre el
`PanelContainer`, y un override local gana al tema —
`ResourceInventoryPanel` en la vista del refugio es el caso visible. Unificar el
tematizado por linaje con el tema, en vez de sobrescribirlo, es el trabajo
arquitectónico que queda.

## La cara Dominio del cubo deja de llamarse Mastery y los migrantes dejan de ser gemelos

**2026-08-07** · schema v31 → v32 · EG-5

El Cubo Kovari arrastraba `Mastery` como nombre de su tercera cara —en disco,
en los DTOs, en la UI— y el nombre se reservaba para los tiers de aprendizaje
de familias de arma que están a punto de entrar en dominio. Si el cubo y los
tiers hubieran coincidido leyendo `Mastery`, dos cosas distintas habrían
compartido nombre justo cuando la segunda empezara a existir. La cara pasa a
`Dominio` antes de que llegue la colisión.

Y bajo `60/60/60` con desempate `Body` primero, **todo ciudadano no fundador
era Fracture si su linaje era Body y Poisoning si era Bond**: las seis
expresiones físicas, dos alcanzables. Migrar después no servía: ese es el M-29
que `DEC-0018` dejó abierto.

### Connected

- **`CubeScoring.GenerateOrdinaryProfile(lineage, seed)`.** FNV-1a por eje
  sobre el vértice del linaje, delta en `[-8, +8]`, aplicado vía
  `ApplyContribution` — el mismo clamp y el mismo invariante de pareja del
  onboarding. La misma constante vive en
  `NaturalResourceLayoutPlanner.StableScore` y `CityWorld.StableAppearanceSeed`,
  así que el vocabulario de hashes del repositorio es uno solo. Un mismo
  `(linaje, seed)` produce siempre el mismo cubo; dos seeds distintos
  producen cubos distintos; cada linaje alcanza exactamente sus tres
  expresiones en un barrido y ninguna de las opuestas.
- **`CitizenProfile.TryCreate` con cubo explícito.** Nuevo overload
  opcional: `cubeProfile` por defecto sigue siendo el vértice, así
  `TestHelpers.NewProfile()` no se mueve y ningún test heredado cambia su
  cubo. Sólo `CreateMigrantProfile` lo pasa.
- **Descorrelación nombre / linaje.** El índice de nombre usaba
  `(seed - 2) % 8` y el de linaje `seed % 8`: misma longitud, mismo
  desfase, así que el id 2 siempre era Inara y siempre del mismo linaje.
  Ahora `CityWorld.MigrantNameForSeed(seed) = MigrantNames[(seed * 11 + 3) % 8]`,
  descorrelado en fase y reutilizable desde el test.
- **Rename `Mastery` → `Domain` en código, disco y UI.** El ctor,
  la propiedad y el `nameof` del mensaje de validación de
  `FounderCubeProfile` pasan al nombre canónico. `CubeScoring.MasteryValueId`
  pasa a `DomainValueId` con valor `"Domain"`, `WithMastery` a `WithDomain`,
  las ramas `"mastery"` del switch a `"domain"`. Las 16 referencias del
  `FounderNarrativeCatalog` siguen al renombrado. Los cuatro sitios de
  `WorldPersistence` que escribían `cube.Mastery` (captura y restauración
  en `MigrateV28ToV29` y `MigrateV29ToV30`) leen y escriben `Domain` desde
  la fuente canónica. `CitizenNatureText.cs` deja de imprimir el literal
  inglés `"Mastery"` y la ficha de fundación, el perfil del héroe y el
  panel de ciudadanos leen `cube.Domain`. El comentario obsoleto de
  `CubeExpression.cs` que documentaba el alias se quita: ya no hay alias.

### Schema

**v31 → v32, un paso.** El campo en disco del cubo se llama `Domain`. La
clave vieja `Mastery` se conserva una versión como puente nullable
(`FounderCubeProfileSave.Mastery`) para que un save v31 deserializado por
el código nuevo no pierda el cubo del fundador — el dato se pierde al
deserializar, antes de que la migración corra, así que el puente vive en
el DTO, no en el migrador. `MigrateV31ToV32` recorre los ciudadanos,
copia el puente a `Domain` y lo deja en `null`. Una partida que pasó por
`MigrateV29ToV30` antes del rename sigue funcionando: esa migración lee
`savedCube.Mastery ?? savedCube.Domain` (puente nullable, fallback al
campo canónico) y reconstruye la `FounderCubeProfile` que usaba el código
nuevo. **El cubo del fundador es idéntico antes y después.**

### Decisión

`DEC-0019` cierra M-29 y fija el rename. `DEC-0018` anota la resolución.

### Reshaped

- `DEC-0018` (Cube decides physical expression) gana la nota de que
  `M-29` quedó resuelto por `DEC-0019` el 2026-08-07.
- `13_KOVARI_CUBE.md` § *Estrategia y fallback* deja de afirmar
  "60/40 por eje" para todo no fundador: el nuevo fallback llama a
  `GenerateOrdinaryProfile(lineage, id)` y mantiene el invariante del
  sobre.
- `16_LINEAGES_KOVARI.md` § *Familias de armas y el vértice Kovari*
  se marca **superada 2026-08-07**: la sugerencia de armas por vértice
  quedó descartada cuando `DEC-0018` derivó el tier del ciudadano del
  cubo persistido y `DEC-0019` introdujo la variación `±8` que rompe el
  empate de tres bandas. Una tabla por vértice sería una lista
  redundante con el atlas de `bible/22_STATISTICS_PROGRESSION_AND_COMBAT_FORMULAS.md`.
- `07_ONBOARDING_AND_FOUNDER.md` snippet del `FounderOnboardingResult`
  cambia el parámetro `int Mastery` por `int Domain`.

### Verified

Build 0 errores / 0 advertencias. Tests **973 / 974** (1 omitido conocido
del snapshot JSON de `VerticalLoopPersistenceTests`). Localización: el
`msgstr` bajo `msgid "Dominio"` pasa de `"Mastery"` a `"Domain"`; la
clave no cambia, ninguna traducción queda vacía, ningún marcador ni
placeholder se mueve. La carga con captura manual de un save v31 escrito
con la clave `"Mastery"` migra limpiamente al campo `Domain` con el cubo
idéntico y el puente `null`. Agent context: 448 / 448. Arranque
headless limpio.

**La fixture `migrant-cube` fotografiaba al fundador.** Se capturó y se
leyó la imagen: decía `1/0 ciudadanos alojados · 0 no héroes`. El mundo
de la fixture no tiene Shelter, así que `AvailableHousing == 0`,
`TryAcceptPendingProspect()` devolvía `AtCapacity` y un `else` silencioso
seleccionaba al fundador — cuyo cubo es el vértice desnudo, es decir
exactamente lo que este cambio existe para mover. La fixture leía como
prueba de lo contrario de lo que probaba. Ahora monta su mundo con el
idioma de `ShowShelterResourcesForVisualRegression` (Shelter para
alojamiento, Town Hall para hospedar, prospecto hospedado y aceptado por
las APIs reales), **no tiene fallback** y cada precondición que falle
emite `GD.PushError`. La captura verificada muestra `2/3 alojados · 1 no
héroes`, con `Tovan` (Kovari) seleccionado y expresión física
**Sangrado** — no Fractura, que es lo que daría el vértice.

Dos correcciones menores en el mismo paso: el baseline de localización
del `TO_DO` afirmaba `908 / 296` contra los `922 / 283` medidos —la
medición manda, §5.1— y `MigrantNameForSeed` indexaba con aritmética
`unchecked` con signo, de modo que un seed lo bastante grande daba un
índice negativo; ahora mezcla sin signo.

Lo que queda pendiente: un jugador con una partida guardada antes del
rename verá **exactamente la misma ciudad** al cargar — M-29 ya no se
introduce retroactivamente en una ciudad existente, sólo en los
migrantes que lleguen a partir de ahora. Esa consecuencia ya estaba
anunciada en la propia nota de M-29.

---

## La expresión física deja de ser la afinidad con otro nombre

**2026-08-07** · schema v31 (sin cambio) · EG-5

Un fundador de Fuego era siempre Aturdimiento y aprendía siempre Maza y Orbe.
No era una regla de diseño: era un atajo. La biblia publica **una tabla de tres
columnas** —cara del Cubo, afinidad elemental, expresión física— y la
implementación la leyó como una cadena, derivando la expresión de la afinidad.
Dos ejes independientes colapsados en uno, y treinta de las treinta y seis
combinaciones que el propio roadmap describe perdidas.

Ahora la expresión sale de la **cara más alta del `CubeProfile`** y la afinidad
va por su cuenta. Un Ardhen puede ser Fractura con Fuego, Parálisis con Aire o
Sangrado con Éter. La derivación es función pura del cubo persistido: el mismo
cubo responde siempre lo mismo y no se guarda ninguna copia que pueda
contradecirlo.

Cada linaje admite exactamente tres expresiones y cada expresión pertenece a
exactamente cuatro linajes. Eso no se impone con una lista de exclusión: bajo
`60/40` con el tope `±8` una cara favorecida vive en `52–68` y su opuesta en
`32–48`, así que la más alta es siempre una de las tres favorecidas. Los
empates se resuelven por el orden canónico explícito `Body, Bond, Stability,
Impulse, Domain, Reach`, nunca por orden de enum, diccionario o carga.

Sobre esa base, **aprender un arma tiene tres velocidades** en vez de dos
(`DEC-0018`): `100 %` para las dos familias de la propia expresión, `50 %` para
las cuatro de las otras dos expresiones que el vértice del linaje alcanza, y
`10 %` para las seis restantes. El nivel escala **sólo la adquisición de
experiencia**: quien llega a Espada 20 con una familia extranjera tiene Espada
20, y pelea igual que cualquiera. La dificultad estaba en llegar.

**Sin migración.** La expresión nunca se persistió y todo ciudadano ya guardaba
su cubo desde v30, así que cambiar la derivación bastó. Consecuencia real y
buscada: una partida existente **carga con expresiones distintas** a las de
ayer. Nada en disco cambia; el valor obsoleto no sobrevive porque nunca se
guardó.

De paso, dos incoherencias que el corte destapó: `EnemyCatalog` construía la
naturaleza desde la afinidad ignorando el `Expression` que la definición ya
traía, y un test llamaba "natural" a un arma que en realidad era familiar de
linaje —seguía verde porque `0.50 > 0.10 × 2`—.

---

## La biblia recupera sus capítulos huérfanos

**2026-08-07** · schema v31 (sin cambio)

**Un jugador no nota nada.** Esta entrada existe porque el contrato la pide, no
porque el juego haya cambiado: no se tocó dominio, escena ni guardado. Lo que
cambió es dónde vive el canon, que es lo que decide si la próxima sesión lo
encuentra.

Cuatro documentos estaban numerados como capítulos de la biblia pero vivían en
la raíz de `docs/`, y tres de esos números ya estaban ocupados dentro de la
biblia. La colisión más cara: `19_FIRST_NIGHT_AND_FIRE_SPIRIT` — aceptado como
canónico el día anterior bajo DEC-0014 — competía con `19_LINEAGES_ORVETH`.
Ahora las afinidades elementales ocupan el **11**, el hueco que la biblia había
dejado; las estadísticas y fórmulas de combate pasan a **22**; la primera noche
pasa a **23**, y es el único capítulo que el código cita por nombre, así que el
renombrado arrastró catorce archivos de `game/` y `tests/`. El cuarto,
`13_EXPEDITIONS_AND_COMBAT_INTEGRATION_ROADMAP`, **no** entró en la biblia:
ordena trabajo por dependencias, dice cuándo y no qué, y pierde el número. El
número de capítulo queda declarado como identidad estable: nunca se reutiliza
ni se reordena.

La causa de que los cuatro sobrevivieran años en la raíz era que `docs/README.md`
no los mencionaba, junto con otros seis documentos. El índice ahora está
completo y la regla de autoridad 7 lo declara: un documento que existe y no está
indexado es invisible. `scripts/docs/classify.ps1` la hace cumplir, y falla
también cuando un documento no está clasificado o cuando el registro nombra un
archivo que ya no existe. Ese registro, `scripts/docs/classification.json`, es
la fase 2 de la migración y está escrito a mano a propósito: decidir si un
bloque es canon, especificación, roadmap o backlog es un juicio que se revisa
línea por línea, no un patrón que se infiere. 265 documentos clasificados, y
cuatro quedan marcados `split` o `merge` como propuestas sin programar —
`ARCHITECTURE.md` y el capítulo 10 mezclan descripción con roadmap,
`UI_AUDIT.md` mezcla checklist con historial, y `CURRENT_DEVELOPMENT_STATE.md`
es el tercer documento que responde qué está construido.

De paso, los cinco enlaces rotos que el inventario de la fase 1 había
reportado resultaron ser fantasmas: el extractor leía `MIGRATIONS[v](data)`
dentro de un bloque de código como si fuera un enlace Markdown. El inventario
ahora ignora el código antes de buscar enlaces: 129 enlaces, **0 rotos**.

### Las cuatro propuestas, resueltas — y dos de ellas no eran ciertas

El detector de marcadores buscaba subcadenas. Contaba «deferred disposal» como
trabajo diferido, «future attachments» como plan, y encontraba `owed` dentro de
`allowed` y de `reflowed`. Sobre esos conteos se acusó a `docs/engineering/architecture.md`
de mezclar arquitectura con roadmap. Con coincidencia por palabra completa el
repositorio pasa de 124 documentos con backlog a 84, y los 14 que le quedan a
`ARCHITECTURE.md` son todos el adjetivo «future» dentro de prosa descriptiva.
**No se divide**: describe el código que existe, de principio a fin. Su defecto
real es otro y ahora tiene ficha propia (`M-28`): el §8 narra migraciones hasta
la v28 mientras el código va por la v31.

El capítulo 10 sí lo era, y su propio título lo admitía. Se quedó el canon
—stack, separación de capas, reglas de simulación, pixel perfect, cámara
caminable, guardarraíles— y se archivó el plan. El mapa de escenas que
proponía describía `scenes/city/`, `scenes/buildings/MineDetailView.tscn`,
`scenes/gardens/`: hoy el proyecto tiene diecisiete `.tscn` y ninguno se llama
así. Presentarlo como canon lo convertía en una instrucción equivocada. La
secuencia de quince pasos se archivó en vez de reubicarse en un roadmap vivo,
porque el orden vigente es EG-0→EG-6 y dos secuencias canónicas compitiendo son
peores que un plan viejo. Tres «preguntas abiertas» que en realidad eran trabajo
con dueño bajaron a `TO_DO.md` como `M-27`. El archivo perdió `AND_ROADMAP` del
nombre; el número de capítulo no cambió.

`UI_AUDIT.md` mezclaba un checklist reutilizable con el registro de lo firmado.
El checklist y la regla de cierre se fueron a `VISUAL_REGRESSION.md`, que ya
era dueño del contrato de firma humana; el audit se queda con estado, evidencia,
deuda de presentación e historial. Sus veintiséis marcadores sí eran señal real
—casillas sin marcar— y leían como un backlog sin dueño. De paso desaparece el
encuadre en VS-5, descartado el 2026-07-31.

`CURRENT_DEVELOPMENT_STATE.md` no se fusionó entero: sólo se le quitó lo que
duplicaba. Su tabla de cabecera afirmaba 730 pruebas y esquema v28 contra 914 y
v31 medidos. Un número copiado a mano es un número que va a estar mal, así que
se borró en vez de corregirse; ahora el archivo no contiene ninguno y remite a
`STATE.txt`. Lo que queda —el inventario de no-regresión— no lo tiene ningún
otro documento.

Y una cosa que el corte destapó y era peor que todo lo anterior: cuatro skills
canónicos mandaban a leer `docs/FIRST_PLAYABLE_LOOP_AUDIT.md`, borrado hace una
semana, y a usar su tabla de huecos `G0`–`G7` como criterios de aceptación. Un
agente que cargara `vertical-slice-validation` recibía cuatro punteros a la
nada. Ahora apuntan al proposal §3, §15 y §17, que es donde viven los criterios.

Baseline medido: build 0 errores / 0 avisos, **914 pruebas pasan** (1 omitida),
arranque headless limpio, 448 verificaciones de contexto de agentes, 922
identificadores de plantilla y 283 claves en runtime.

## Profundidad real en el macro y suelo por bioma

**2026-08-06** · schema v31 (sin cambio)

Un ciudadano se dibujaba **siempre** por delante de todo el mundo, incluso de un
árbol más cercano a cámara. No era un fallo de ordenación sino dos ejes
distintos: la vista pintaba terreno, edificios y árboles con comandos inmediatos
en su propio `_Draw()`, mientras los ciudadanos son nodos hijos — y en Godot un
`CanvasItem` emite lo suyo antes de dibujar a sus hijos. Nunca se comparaban.

Ahora los obstáculos viven en una capa por calle cuyo `ZIndex` sale de la
**misma función** que usan los ciudadanos. El suelo se queda en el padre, que es
lo correcto: el terreno siempre va detrás. La vista entera baja a
`OverlayLayers.WorldDepthBase` para que ese rango de índices no adelante al HUD.

Y el suelo deja de rotar `street % 3` entre hierba, tierra y piedra — el motivo
de que leyera como bandas arbitrarias. Cada ciudad dibuja el **bioma del sitio
donde cayó su fundador** (`DEC-0017`), ocho paletas, una por linaje, y solo
paleta: ninguna receta, tasa ni recurso cambia, así que el linaje sigue sin
conferir ventaja.

Tres cosas que solo se vieron capturando: al dar lienzo a los helpers cambié las
firmas y no los cuerpos, y **todos los árboles desaparecieron** aunque compilaba;
los nuevos z de banda adelantaron a la Crónica; y el primer hash de variante
producía **rayas horizontales**, porque `tileIndex * 3` se anula con tres
variantes y la elección colapsaba sobre la fila.

Lo que no entra: la dispersión de flores. Los tiles con flores del pack son
piezas de autotile y cada una arrastra una esquina del material vecino, así que
al repetirlas se ve el corte. Hace falta arte de props con fondo transparente.

Sobre eso, la lección que costó tres intentos: la hoja tiene **dos cosas que
parecen relleno**. El bloque de muestras sólidas (cols 5-9, filas 0-1) sí es
plano. Los bloques de *parche* de color son autotiles de 5×3 cuyas columnas 0-1
son las cuatro esquinas interiores —cada una con la muesca del material de
debajo— y cuyas columnas 2-4 son un blob redondeado de 3×3. **Solo el centro
del blob es apto para repetir.** Al tomar un id nuevo hay que renderizar su
bloque entero, no el tile suelto: la muesca es invisible a un solo tile y
evidente en cuanto se repite en una banda.

**El grano del movimiento se afina sin dejar de ser escalonado.** La locomoción
pasa de 8 px a 12 Hz a **4 px a 24 Hz**: misma velocidad efectiva (96 px/s, y se
deriva de las dos constantes, así que no puede desincronizarse) con la mitad de
salto visual. Hubo que duplicar los contadores de paso del paneo en profundidad
y del zoom de entrada a edificio, que avanzan una fracción fija por tick y si no
se habrían acelerado al doble — "suavizar el desplazamiento" habría vuelto la
cámara más brusca. Y el peldaño de las escaleras trapezoidales del terreno baja
de 4 px a **2 px**. En ningún caso se introduce interpolación: el movimiento
sigue siendo discreto y los bordes siguen encajados en rejilla de píxel entero.

Los ocho biomas se pueden revisar sin rejugar el onboarding, con el fixture
`biome-<linaje>`. Hacía falta porque el linaje del fundador lo *infiere* el
scorer, no se elige. Y de paso los fixtures dejan de construir su fundador con
`CitizenProfile.TryCreate` y una lista inventada de aptitudes, profesiones y
rasgos: un fundador no empieza con nada de eso —`CreateFounder` pasa arrays
vacíos— así que una ciudad de prueba ya no nace pre-cualificada.

Baseline medido: build 0 errores / 0 advertencias; tests 914 pasando, 1 omitido;
boot headless correcto; 922 IDs de plantilla y 283 claves de runtime; agent
context 448/448.

---

## El tiempo deja de poder detenerse

**2026-08-06** · schema v31 (sin cambio)

La ciudad avanza con el juego cerrado. Un botón que congelaba el reloj discutía
con esa premisa, y abrir el menú ESC era además una forma de comprar tiempo
gratis. Fuera los dos: el control de play/pausa desaparece de la barra de estado
y el menú de la ciudad ya no congela la simulación al abrirse — el mundo sigue
corriendo detrás del scrim.

Queda el **multiplicador de velocidad**, que es el control que sí tiene sentido:
quien quiera que la ciudad se asiente la baja de ritmo en vez de detenerla. La
biblia reserva sitio en la barra para "tiempo, velocidad, alertas y acciones
globales", así que la velocidad sigue cumpliendo ese contrato.

Consecuencia que hay que saber: **desaparece el autoguardado al pausar.** Se
disparaba en la transición corriendo→pausado, y sin pausa esa rama no se alcanza.
El autoguardado periódico de tres minutos y el de cierre siguen intactos;
`ARCHITECTURE.md` y `CURRENT_STATUS.md` lo prometían "on close/pause" y ya no.

El ejemplo canónico de `-NormalizedClicks` en la matriz visual apuntaba
justamente al botón borrado. Se sustituyó, y se dejó anotada la lección: unas
coordenadas solo son tan duraderas como el control al que apuntan — al quitar el
botón, ese clic habría caído en panel vacío y la captura habría "pasado" igual.

---

## Identidad visual: fuera el amarillo, sprites en el mundo y el espíritu con voz propia

**2026-08-06** · schema v31 (sin cambio)

Casi todos los botones del juego eran amarillos, y nadie lo había decidido. Era
la suma de dos valores por defecto: `ButtonText` —la variación que usa el 80 %
de los botones— apuntaba a `kenney/9-slice/yellow.tres`, y el fallback de
`LineageThemeRegistry` apuntaba al mismo archivo mientras el linaje activo
arrancaba como `"default"`, **un id que no era clave del diccionario de
linajes**. Todo panel construido antes de que exista un héroe caía por ahí; y
como la mayoría de consumidores aplican el stylebox una sola vez en `_Ready`,
se quedaban amarillos el resto de la sesión.

Ahora la superficie neutra es **pizarra oscura**, promocionada del pack CC0
*UI Pack – Pixel Adventure* de Kenney: cuatro tiles de 32×32, con hover y
disabled resueltos por `modulate` sobre los mismos PNG para no promocionar
assets que no aportan forma nueva. El dorado queda solo para estado —foco,
borde de panel elevado, fragmentos estabilizados—; el verde conserva su
semántico de éxito y el rojo el destructivo. El texto de botón pasa a crema
sobre la superficie oscura. **Ninguna métrica de layout se movió**: los
`content_margin` siguen siendo 16/4, y las capturas del onboarding antes y
después lo confirman. La biblia permite que un reskin cambie paleta, bordes y
rellenos, pero no tamaños mínimos ni jerarquía.

Las acciones se eligen ahora **por rol** y no por apariencia:
`PrimaryActionButton`, `SecondaryActionButton` y `DangerActionButton`. Ese es
el motivo de que este cambio de piel haya sido una edición del tema y no una
auditoría de treinta puntos de construcción.

De paso cae un defecto de capas que este trabajo destapó: `FirstNightScene`
alojaba la noche en un `CanvasLayer = 50`, pero `OverlayLayers` es un catálogo
de `ZIndex` y un `CanvasLayer` gana a cualquier `ZIndex`. El espíritu y su
banda se dibujaban por encima del onboarding (80), del menú de pausa (100) y
del Notifier. Ahora son raíces de canvas normales en
`OverlayLayers.Tutorial`, y la captura de pausa lo demuestra: el espíritu
queda bajo el scrim.

**El mundo deja de ser rectángulos de color.** Ramas, fibra vegetal, piedra
pequeña y comida silvestre eran cuatro `DrawRect` planos con colores a pelo, que
a distancia de macro leían todos como el mismo cuadrado. Ahora son sprites del
atlas roguelike: matorral seco, brote verde, escombro gris y arbusto con bayas.
Las coordenadas del atlas vivían triplicadas —con la fila y la columna
re-escritas como literales justo debajo de las constantes que ya las
contenían— y ahora están en un único `TerrainAtlas`. La verificación importó:
el primer tile que elegí para la piedra resultó ser una pila de lingotes de
plata que renderizaba azul, exactamente la clase de error que el repo ya tenía
registrada con los tiles de agua en vez de árboles.

**Los cursores son de verdad contextuales.** El puntero era un SVG de 24 px que
leía blando contra el pixel art, y el cursor "interactivo" era esa misma flecha
reteñida: al pasar por un botón salía una flecha más clara, no una mano. Ahora
son dos glifos distintos del pack de cursores, teñidos por linaje como manda la
biblia (recolorear por tokens, sin deformar geometría).

**El espíritu de fuego habla desde el mundo.** Era un anillo de dieciséis
puntos con un triángulo, clavado a la pantalla porque su posición solo se
recalculaba al cambiar de etapa. Ahora es una llama que parpadea en la cadencia
de 12 Hz del proyecto y se re-proyecta cada frame, y su voz es una **burbuja
anclada sobre él** en lugar de una banda al pie: la banda nunca se había visto
en ejecución hasta ayer, y al verse resultó ser una barra de subtítulos con el
personaje que enseña en otra parte de la pantalla. `DEC-0016` supersede a
`DEC-0014` §3 y explica por qué. La burbuja entera es el confirmar; no hay
botón compitiendo. Y las superficies de la noche se ocultan fuera del macro,
porque estaban dibujándose sobre el panel de una vista de edificio.

**Las vistas de detalle tienen suelo.** Eran una textura de panel repetida y
teñida por el acento del linaje; ahora son tiles de terreno reales dibujados
ortogonalmente a escala entera ×4 (16 → 64, el `BaseUnit` del proyecto), sin el
`Modulate` que enturbiaba el color.

**Y el espíritu por fin enseña.** Se callaba tras dos frases: las dos etapas en
las que la noche espera a que construyas devuelven `null` del catálogo a
propósito, y nada llenaba ese hueco, así que el "tutorial orgánico" no llegaba
a enseñar nada. Ahora la burbuja muestra una directiva —"Necesitas 3 ramas y 2
piedras pequeñas para levantar una hoguera"— con las cantidades **interpoladas
de `FoundingSiteRules.InputsFor`**, nunca escritas a mano, como exige
`DEC-0014` §4: si cambia la receta, el tutorial no puede mentir.

Tres correcciones más de la misma sesión de prueba: la burbuja se anclaba al
borde superior cuando no cabía arriba y caía **encima** del hablante, tapando
al espíritu — ahora vuelca debajo y la cola gira para seguir apuntándole; la
burbuja seguía visible al abrir Construcción, porque ningún modal cambia
`Selection` y vigilar solo la selección no bastaba (ahora también escucha al
`ModalHost`); y el cursor mostraba un hacha para cualquier recurso, cuando el
pack tiene herramientas distintas — ahora hacha para madera, pico para piedra y
mano para lo que se recoge del suelo.

**Y el mundo recupera su escala.** El sprite del habitante en el macro estaba
al 25 %, una decisión tomada cuando el terreno era provisional y bastaba con
que una persona "se notara"; contra el terreno acabado leía como un enano.
Ahora está al 50 %, una fracción limpia para que el muestreo nearest siga
cayendo en píxeles enteros. Y los árboles medían lo mismo que un arbusto de
bayas — no por venir de packs distintos, que ya vienen del mismo atlas, sino
porque todos los recursos usaban el mismo rect cuadrado. El árbol pasa a su
forma de dos tiles: la copa crece hacia arriba fuera del rect y el tronco
conserva la línea de suelo, así que la huella de la parcela y el área de clic
no cambian.

Dos arreglos más del segundo playtest: la burbuja de apertura dibujaba una cola
apuntando al suelo vacío, porque en `Manifested` el espíritu todavía no está
presente — la narración ahora va sin cola, y solo las etapas con espíritu tienen
hablante. Y las brasas dejaron de ser un cuadrilátero de alambre que un
playtester confundió con un sigilo de linaje: ahora son el sprite de hoguera del
atlas, teñido hacia ceniza.

**El espíritu deja de narrarse a sí mismo.** Los seis nodos del catálogo
declaraban `SpeakerId = "fire_spirit"`, incluidos los cinco escritos como
narración en tercera persona *sobre* él; el globo se los atribuía, así que el
espíritu decía cosas como "El espíritu se detiene, sorprendido". Ahora existe un
hablante `narrator` y solo `shelter_built` se pronuncia en voz alta. La
narración se pinta centrada, sin cola y un tono más apagada; el habla conserva
el nivel `DialogText` y la cola sobre el espíritu. El test que existía afirmaba
la atribución errónea y se corrigió; otro nuevo vigila que la noche conserve
**las dos** voces, para que la separación no se colapse en silencio.

Lo que sigue pendiente: el espíritu es una llama autoral, no un sprite — no hay
ninguna llama exenta en los tres packs y recortarla de un brasero sería editar
a mano un PNG exportado, que el pipeline prohíbe. Y cinco de los seis diálogos
autorales están escritos como **narración en tercera persona sobre** el espíritu
("El espíritu se detiene, sorprendido"), no como habla suya: la banda inferior
original los presentaba bien, pero un globo de diálogo los atribuye a alguien
que no los dice. Clasificar la voz nodo a nodo son 48 claves y es decisión de
`narrative-lore`, no de presentación.

Baseline medido: build 0 errores / 0 advertencias; tests 913 pasando, 1
omitido; 918 IDs de plantilla y 283 claves de runtime; specimen tipográfico con
`TitleCropColorCount = 2` (sin franja gris); capturas de `astral-start`,
`firstnight-manifested`, `pause-menu`, `migrant`, `policies`, `offline-report`
y `macro-current` a 1280×720 y 1920×1080.

---

## README alineado con EG-5

**2026-08-06** · schema v31 (sin cambio)

El `README.md` llevaba tiempo describiendo una realidad que el repo
ya no es: todavía hablaba de "complete hero-onboarding profile for
one citizen and zero buildings, followed by an explicitly authorised
Basic Shelter construction project" y citaba 232 / 345 tests como
si fueran la línea base actual. La primera obra ya no es un Basic
Shelter libre — el fundador entra con la noche autoral (espíritu de
fuego, módulo a módulo, `00:00` → `06:00`) y el primer edificio
crece dentro del Founding Site como Campfire → Bedroll/Cache →
Canopy. El Cubo Kovari, el slice vertical de combate, las
expediciones de recursos sobre la rejilla dinámica, el catálogo
`firstnight.*` y la SpiritTrailSearch ya están conectados; un
visitante que se quede en el `README` se queda con la versión vieja.

Este increment no toca gameplay, schema ni catálogo. Solo reescribe
las cuatro secciones que el repo había superado:

- El **status header** ahora declara EG-5, la apertura EG-A0
  (onboarding Kovari, primera noche, Founding Site, Cultivation
  Site, SpiritTrail/FallenWood, combate determinista, reclutamiento
  por Town Hall) y la baseline medida hoy (schema v31, **913
  passing**, 1 omitido).
- La sección **13 (First prototype scope)** ya no enumera el
  Basic Shelter libre como primer proyecto, sino la cadena de la
  noche autoral y el ciclo del Founding Site, junto con el Cubo
  Kovari, las expediciones de recursos y el slice de combate.
- La sección **14 (Short initial roadmap)** incorpora la secuencia
  `EG-0 → EG-6` definida por el proposal §15 y separa lo cerrado
  de lo activo (EG-5) y lo pendiente (EG-6).
- La sección **15 (Founding hero and first night)** deja de
  presentar al Basic Shelter como primera decisión de obra y
  apunta a `docs/systems/first-night.md` y al
  acceptance test EG-A0 del proposal §17.

Lo demás del archivo (game vision, pilares, stack, plataforma,
flujo de arte, convenciones, licencia, contribución) sigue
vigente.

Baseline medido en este increment: `dotnet build` 0 errores /
0 advertencias (reconfirmado por el snapshot Full del commit);
tests 913 / 914 (1 omitido); agent context 448 / 448; 918 IDs de
plantilla y 283 claves de runtime.

---

## El onboarding cabe en la pantalla y la forma reconstruida se presenta como ficha

**2026-08-06** · schema v31 (sin cambio)

La primera pantalla que ve un jugador nuevo estaba rota por abajo. El paso de
identidad medía unos 775 px contra un presupuesto de 656, y como el contenedor
no tenía ningún hijo que se expandiera verticalmente ni un `ScrollContainer`,
Godot no recortaba ni desplazaba: el pie con `Atrás` y `Conservar este nombre`
simplemente salía de la pantalla. El jugador podía nombrar a su fundador y no
tener forma visible de confirmarlo.

Alrededor de ese fallo había desperdicio: cuatro botones de opción forzados a
66 px cuando su altura natural son 34, suelos de 92 px y 52 px en dos etiquetas
que a menudo no mostraban nada, y un selector de presentación corporal heredado
de un helper con `ExpandFill` que, anidado en una columna expansiva, daba dos
botones de ~510 px — el 81 % del ancho para una elección binaria.

Ahora el onboarding **cabe por construcción** en los tres pasos, medido contra
las cadenas más largas de ambos catálogos: 506 px en las preguntas, 567 en el
nombrado y 510 en la ficha. Dos espaciadores expansivos absorben la holgura, y
las filas vacías se ocultan en vez de vaciarse, porque una etiqueta vacía sigue
reclamando su altura mínima y su separación.

Lo que el jugador gana además de poder terminar: la elección seleccionada se
reconoce por un glifo de confirmación y no solo por el color, y las cuatro
opciones comparten un `ButtonGroup`, así que teclado y mando las recorren como
un único control. La presentación corporal es ahora un control compacto de
304 px. Y la forma reconstruida se lee en **su propia pantalla**: el bloque de
once líneas que se apretaba bajo el campo de nombre es una ficha con linaje,
afinidad, expresión física y los tres ejes del Cubo como barras de dos polos,
cada una con sus dos enteros impresos. Siguiendo la biblia (§Pantalla final del
onboarding), la ficha deja de nombrar familias de arma: "arma preferida" está en
su lista de *no mostrar* y el código llevaba tiempo desviado de ese contrato.

Dos filas se reservan en vez de ocultarse: la consecuencia inmediata durante las
preguntas y el aviso de validación durante el nombrado. Son las dos que aparecen
y desaparecen *como respuesta a que el jugador actúe en esa misma pantalla*, así
que ocultarlas era correcto para el espacio y erróneo para la sensación —
elegir una opción reajustaba la columna y movía el texto que se estaba leyendo.
Comprobado con dos capturas idénticas salvo el clic: solo difieren el contador,
el fragmento encendido, el foco, el botón elegido, la línea de consecuencia y el
pie; título y narrativa son idénticos píxel a píxel a 1280×720 y a 1920×1080.

Lo que el jugador todavía ve mal: la barra de estado y la fila de acciones de la
ciudad siguen visibles a través del velo astral traslúcido en los dos últimos
pasos. Es anterior a este cambio —`HeroAccessButton` ya se oculta durante el
onboarding, `CityStatusPanel` y `MacroActions` nunca lo hicieron— y queda como
el único defecto de composición sin firmar en la matriz visual.

Baseline medido: build 0 errores / 0 advertencias; tests 913 pasando, 1 omitido;
918 IDs de plantilla y 283 claves de runtime; capturas de `astral-start`,
`astral-ground`, `astral-identity` y el nuevo `astral-founder-card` a 1280×720 y
1920×1080.

---

## La primera noche del fundador deja de ser un bloqueo sin explicación

**2026-08-05** · schema v30 → v31

Un playtest se detuvo al minuto uno: talar un árbol pedía un hacha primitiva y
nada decía cómo obtenerla. El hacha existía —receta, gate, incluso botón— pero
enterrada en el panel de detalle de un refugio que todavía no existía, al final
de una cadena que nadie había explicado. El único tutorial del juego, tres
tarjetas modales, pedía "1 wood de los Forest plots" cuando la primera obra
cuesta tres ramas y dos piedras, y describía chips de la barra de estado
eliminados hacía semanas.

Lo que faltaba no era un sistema: era una causa aprendida. Este increment pone
en pie el estado de dominio de una **primera noche jugable** entre las `00:00` y
las `06:00`, donde un espíritu de fuego enseñará por qué la materia del suelo
importa. Un mundo nuevo ya nacía en el tick 0, que es Día 1 `00:00` y es noche,
así que la secuencia no necesita mover el reloj ni una segunda escena de
despertar. Nueve etapas avanzan **solo** por hechos del mundo —un módulo
terminado, un nodo de diálogo cerrado— nunca por un temporizador: nadie puede
perder el tutorial por leer despacio.

Tres decisiones sostienen eso. El tick **nunca se congela**, porque congelarlo
pararía la construcción y crearía la circularidad de no poder cumplir el hito
que el reloj detenido mide; en su lugar el amanecer es la transición de etapa, la
hora mostrada se estanca en `05:59` en vez de saltar al concluir, y la noche
difiere el calendario entero — ni ración ni frontera de día mientras corre, lo
que protege al jugador lento que cruce el tick 1200. La posición del espíritu
**no se persiste**: se deriva de la etapa, como los anclajes de edificios
derivan de su placement, porque la ciudad no guarda coordenadas visuales
autoritativas. Y el Bedroll gana por fin significado mecánico: sin él la noche
se niega a dormir, cuando hasta ahora era solo coste, trabajo y prerrequisito del
Canopy.

El camino se abrió retirando cinco defectos que la noche habría exhibido de
inmediato. El peor: al terminar el Campfire el fundador quedaba comprometido con
una obra sin trabajo activo, así que dejaba de estar disponible y el botón de
recolectar se apagaba con "fundador no disponible" — exactamente cuando toca
recoger la fibra del refugio. Solo el Canopy liberaba contribuidores; ahora lo
hace cualquier módulo, y autorizar el siguiente re-moviliza al fundador, que es
lo que la cadena venía sosteniendo por accidente. Dos superficies mentían al leer
el reloj crudo en vez de la regla de jornada, y durante toda la apertura la
interfaz anunciaba trabajo detenido mientras el fundador construía. Una API
pública drenaba madera sin comprobar el hacha. Y el reinicio suave escribía en
disco una ciudad sin recursos de suelo, cuyo Campfire era impagable.

Los saves existentes entran con la noche **ya concluida**: esas ciudades pasaron
su apertura y meterlas en la secuencia las atraparía tras hitos que no pueden
volver a cumplir. No hay regalos ni retro-tutorial.

Lo que el jugador todavía no ve: el espíritu, sus diálogos y el motivo de la
primera expedición. Quedan como fases 2 a 4 en `TO_DO.md` §3. El contrato que
las gobierna está en `docs/systems/first-night.md`, y mantiene
separados los tres niveles de guía — noche autoral, directivas derivadas del
estado real, y Camino de solo lectura — sin fusionarlos en una lista de misiones.

Baseline medido: build 0 errores / 0 advertencias; tests 879 pasando, 1 omitido
(el snapshot JSON conocido); boot headless correcto; 852 IDs de plantilla y 295
claves de runtime; 442 checks de agent context.

---

## La primera noche del fundador se vuelve jugable y motiva la primera expedición

**2026-08-06** · schema v31 (sin bump) · EG-5

Tras la introducción del estado de dominio en schema v31, la apertura
EG-A0 deja de ser una lista de pasos: la noche del fundador es ahora
una secuencia autoral de 00:00 a 06:00, guiada por un espíritu de fuego
que enseña por qué importan las ramas, las piedras y la fibra. El
jugador ya no tiene que adivinar la cadena (fogata → refugio →
primera salida); el espíritu explica la causa y la noche avanza
módulo a módulo.

### Connected

- **Diálogo del espíritu** (`Domain/FireSpiritDialogueCatalog.cs`):
  seis nodos principales (`Manifested`, `SpiritArrived`,
  `CampfireBuilt`, `ShelterBuilt`, `OtherLightTold`, `Sleeping`) con
  ocho variantes de cuerpo por linaje (48 claves `firstnight.*`).
  Las cantidades del diálogo se interpolan en runtime desde
  `FoundingSiteRules.InputsFor(module)`, de modo que un cambio de
  receta no puede volver a desfasar la guía.
- **Banda de diálogo no modal** (`FirstNightDialogueStrip.cs`) en
  `OverlayLayers.Tutorial = 50`. El strip captura clicks sólo en su
  rectángulo inferior; el resto del mundo sigue jugable mientras el
  jugador lee.
- **Espíritu como entidad visual** (`FireSpiritVisual.cs`): un anillo
  de 16 puntos y un glyph triangular, posición derivada del stage,
  nunca persistida. Antes de `CampfireBuilt` junto al fundador;
  después, sobre la fogata.
- **Brasas post-amanecer** (`FirstNightEmbers.cs`): un pequeño
  cuadrilátero naranja translúcido queda sobre la fogata cuando
  `Stage == Concluded` y `SpiritDeparted` está en el chronicle.
- **Comentario contextual** (`FirstNightContextCommentary.cs`):
  cuando el fundador recoge `Branches`/`SmallStone`/`PlantFiber`
  cerca del fogón o refugio durante la noche, el espíritu comenta
  efímeramente vía `Notifier`.
- **Event causal al amanecer**: nuevo `WorldEventKind.SpiritDeparted`
  se emite una sola vez en el cruce `Sleeping` → `Concluded`, y se
  persiste como evento significativo.
- **Motivación de la primera expedición**:
  `ResourceOpportunityKind.SpiritTrailSearch` con la misma curva de
  retorno que `FallenWoodSearch` (4 / 6 / 8 Wood) y duración 180
  ticks. El botón se desbloquea sólo cuando `SpiritDeparted` está en
  el log, vía `ExpeditionPlanningSnapshot.SpiritTrailUnlocked`.
- **Documentación canónica**: `docs/systems/first-night.md`
  pasa de "Propuesta canónica" a "Aceptada" (DEC-0014). El bloque
  "First night" se añade a `CROSS_DOMAIN_INVARIANTS.md` y la ruta
  "First night / fire spirit" se añade a `CONTEXT_MAP.md`. Cuatro
  fixtures nuevos en la matriz visual.

### Schema

**No schema bump.** `SpiritTrailSearch` es un nuevo
`ResourceOpportunityKind` que se serializa como string
(`Enum.TryParse` ya es tolerante para valores nuevos en saves
previos). `SpiritDeparted` aparece sólo en saves que ejecuten la
secuencia completa de la noche; `WorldEventRetention.IsSignificant`
lo acepta sin migración adicional. El estado de noche en sí
(`FirstNightSave`) ya estaba en v31 desde el incremento anterior.

### Verified

- Build 0 / 0 (warnings 0).
- Tests 911 / 912 (1 omitido conocido de `VerticalLoopPersistenceTests`).
- Localization: 907 IDs plantilla, 295 claves de runtime, ningún
  dígito literal bajo el prefijo `firstnight.*` en EN ni ES.
- Agent context: 442 / 442 checks.
- `messages.pot` regenerado limpio.

## Primer circuito vertical de combate automático y expediciones

**2026-08-05**

Tres ciudadanos persistentes ya pueden equiparse, salir, pelear dos veces
automáticamente, elegir una ruta y volver con consecuencias escritas sobre las
mismas personas. El circuito completo del roadmap —`Citizen` → preparación →
estadísticas derivadas → técnicas con coeficiente físico y elemental → combate →
decisión de ruta → segundo encuentro → destino → regreso → persistencia— se
resuelve entero dentro del dominio, sin escena, sin `_Process` y de forma
reproducible desde una semilla.

Una técnica convierte potencia de canal en acción mediante dos coeficientes cuya
suma es un presupuesto fijo. Esa única invariante es la que obliga a que una
evolución **redistribuya** en lugar de regalar poder: subir el lado físico cuesta
exactamente lo que baja el elemental, y se revalida al aplicarla. El contenido son
tres grupos de módulos que se combinan —cuatro familias de arma, dos expresiones
físicas, las seis afinidades—, nunca una habilidad por combinación: doce
definiciones, no cuarenta y ocho. Stunning y Knockdown son funcionales; Knockdown
altera exposición y disponibilidad, no posición, porque este combate no tiene
dónde moverse.

La competencia gana por fin su curva de experiencia, centralizada y configurable,
con nivel derivado de la experiencia acumulada, techo de aprendizaje y la
penalización de familia extranjera al 10 % aplicada **al aprendizaje**, nunca al
resultado de la técnica. `Survival` entra como competencia profesional, exenta de
esa penalización. El `ConditionFactor` se deriva de causas persistentes —vida,
fatiga, heridas— y expone esas causas para la telemetría en lugar de asignarse a
mano.

La potencia de canal sigue llamándose potencia. Ningún campo de la telemetría la
llama daño, y ninguna estadística persistente nueva de daño físico o elemental
existe.

Deuda reconocida: el `Expedition` de EG-4 sigue siendo un temporizador de recursos
independiente; unificarlo con esta corrida de combate es el siguiente paso, no
parte de este slice. La presentación es un panel de depuración, no una pantalla de
preparación, y no hay economía de equipamiento todavía.

Baseline medido: build con 0 errores y 0 warnings; 858 pruebas aprobadas, 0
fallidas, 1 omitida (859 total); arranque headless limpio; 442 checks de contexto
aprobados y 0 fallidos; 856 IDs de localización y 337 claves runtime.

---

## La fogata se puede autorizar, construir y guardar; el Cubo llega al panel de ciudadanos

**2026-08-05**

Tres defectos de EG-5 quedaban entre el jugador y su primera fogata.

Autorizar la fogata fuera del horario laboral asignaba al fundador y no
construía nada. El campamento fundacional debe ignorar la jornada 08:00–16:00
—no hay refugio al que volver y así lo declaraba `CURRENT_STATUS.md`—, pero la
excepción sólo estaba aplicada en la simulación por tick. La movilización al
asignar, la confirmación de llegada, la frontera día/noche y la reanudación de
órdenes permanentes seguían consultando el reloj crudo. El resultado: el
fundador quedaba **en casa**, la obra se quedaba en `WorkersInTransit` y ningún
error se registraba en ninguna parte. La regla pasa a tener un único dueño,
`CityWorld.IsLaborTime()`, y las cinco compuertas la leen; ahora el fundador
sale hacia la obra a cualquier hora, la llegada no se revierte y cruzar las
16:00 no lo retira del sitio. Que la jornada deba empezar con el Ayuntamiento en
lugar del refugio queda como pregunta de producto, sin decidir aquí.

Y una obra detenida ya dice por qué. La tira de estado mostraba `Obra 0/180` sin
más: el motivo existía en el dominio (`ConstructionStopCause`) y el panel de
construcción lo describía, pero la única superficie siempre visible no lo leía
—los edificios sí exponían el suyo, las obras no—. Ahora el chip añade el motivo
y su tooltip lo explica: falta elegir módulo, contribuyente agotado, en camino,
faltan materiales, nadie contribuye. Con eso a la vista se diagnostica el caso
que parecía una obra muerta: la fogata **estaba construida** y el sitio esperaba
que el jugador eligiera el módulo siguiente, imposible de pagar con una rama en
el inventario. El juego no estaba roto; estaba mudo.

Y elegir ese módulo ya es posible de verdad. La interfaz existía —los botones de
petate, depósito y copa— pero desactivada y sin decir por qué: el coste vivía en
el snapshot y ninguna etiqueta lo mostraba. Ahora cada opción se lista con lo que
pide y lo que hay (`Petate: 2 ramas (disponible: 1) + 3 fibra vegetal
(disponible: 0)`), y el tooltip del botón detalla lo que falta. La carga del
fundador pasa a estar plegada por defecto: desplegada llenaba el cuerpo del panel
y empujaba fuera de vista la fase, el estado y justamente esos costes. Sigue a un
clic y su cabecera ya indica cuántos tipos se transportan.

La expresión física deja de ser invisible. El onboarding la decide junto con la
afinidad elemental, pero sólo la afinidad se mostraba: ni el perfil del héroe, ni
la carta de llegada del fundador, ni la carta final del onboarding la nombraban.
Ahora las tres la muestran, con las dos familias de arma que implica y una nota
de que las naturales entrenan a ritmo completo y el resto a una décima parte. La
carta de llegada además cumple por fin lo que DEC-0013 le exige —afinidad y los
tres ejes del Cubo— en una versión compacta de dos líneas, acorde a los dos
segundos que dura en pantalla. No hay pantalla de equipamiento porque no hay
equipamiento: `SetEquipmentLoadout` sólo se invoca desde pruebas y no existe
catálogo de armas. Lo que se muestra son afinidades de aprendizaje, no un
inventario, y el texto lo dice.

Talar un nodo y construir sobre el suelo que dejaba rompía el guardado. El
dominio ya trataba una unidad agotada como suelo libre —oculta su sprite y
`FrontageState` devuelve `Available`—, pero el validador de guardado contaba
toda posición autorizada como bloqueada para siempre. Las cuatro compuertas de
emplazamiento aceptaban la obra y el guardado posterior lanzaba; `TrySaveNow`
convertía la excepción en un aviso, así que la ciudad seguía viva **sin
guardar** hasta que el jugador cerraba y perdía el emplazamiento. Ahora el
validador filtra las unidades sin reserva y coincide con el dominio: el jugador
puede construir donde despejó, y la partida persiste. El esquema no cambia
—sigue en `v30`— porque la forma del JSON es la misma y la regla sólo **amplía**
lo que valida; los saves que hoy se rechazan vuelven a cargar. Como consecuencia,
devolver carga al suelo ya no puede resucitar un recurso bajo un edificio: el
parche elige la unidad elegible menos abastecida y lo que rechaza regresa al
inventario, de modo que ninguna carga se destruye.

Seleccionar al fundador en el panel de ciudadanos lanzaba
`ArgumentOutOfRangeException`. DEC-0013 dejó al fundador sin afinidades
profesionales y el panel seguía indexándolas por posición. En lugar de tapar el
hueco, el panel ahora muestra la identidad que el ciudadano sí tiene: naturaleza
de combate —afinidad, **expresión física** y las dos familias de arma naturales
que implica— y los tres pares del Cubo con su firma de linaje. La expresión
física no se veía en ninguna pantalla hasta ahora. El detalle de prospectos del
Ayuntamiento comparte el mismo bloque, lo que además retira una llamada que
lanzaba con un estilo de combate vacío. Las estadísticas derivadas siguen fuera:
exigen arma equipada y condición resuelta, y ninguna tiene origen todavía.

La firma de linaje viajaba como clave dinámica y no existía en ningún catálogo,
así que la build inglesa la mostraba en español. Ya está traducida, y una prueba
fija las ocho firmas en ambos catálogos porque el validador no puede ver una
clave que se construye en tiempo de ejecución.

Baseline medido: build con 0 errores y 0 warnings; 816 pruebas aprobadas, 0
fallidas, 1 omitida (817 total); arranque headless limpio; 442 checks de
contexto aprobados y 0 fallidos; 856 IDs de localización y 337 claves runtime.
La referencia rota a los capítulos de linaje en `CONTEXT_MAP.md`, heredada del
incremento anterior, quedó corregida para que la validación vuelva a 0 fallos.

---

## Cubo Kovari y primera derivación auditable de estadísticas

**2026-08-04**

El onboarding del fundador ahora conserva su linaje canónico, afinidad
elemental, memoria narrativa y perfil del Cubo Kovari. Al terminar, el jugador
ve los tres pares del Cubo como tendencias narrativas —sin porcentajes planos—
junto con el linaje y la afinidad. El scoring histórico de linaje continúa
decidiendo el resultado mientras el cubo se calcula en paralelo en modo sombra.

Cada `Citizen` dispone además de naturaleza de combate inmutable, competencia
por familia de arma, canales del arma, apoyos temporales de las cinco piezas de
armadura y condición resuelta. La capa de dominio puede solicitar bajo demanda
potencias física y elemental, vida, defensas, mitigaciones, regeneración,
curación y stats de tempo con un desglose auditable; equipar o retirar objetos
no muta el Cubo persistido. Afinidad y expresión física describen la
manifestación, pero no multiplican los canales.

El esquema cruza `v28 -> v29 -> v30`: primero incorpora el resultado canónico
del onboarding y después las fuentes persistentes de estadísticas. Saves
antiguos reconstruyen el Cubo desde el vértice 60/40 y conservan su afinidad;
la ausencia se normaliza a Silencio sin repetir el onboarding. Un Citizen sano
recibe condición neutral; uno herido queda explícitamente sin resolver para no
inventar una regla futura entre heridas y condición.

Baseline medido: build con 0 errores y 0 warnings; 794 pruebas aprobadas, 0
fallidas, 1 omitida (795 total); arranque headless limpio; 814 IDs de
localización y 329 claves runtime. La validación de contexto conserva 432
checks aprobados y 9 fallidos por referencias/mirrors ya desincronizados. La
captura se omitió tras reproducir un bloqueo del pipe de salida de Godot; el
snapshot Full se completó con `-SkipCapture`.

---

## Session state and changelog contract

**2026-08-03**

Infrastructure, not gameplay. `docs/session-state/` now holds a generated
`STATE.txt` and a dated `1280×720` frame of the city, and this file exists.

The problem it solves: `CURRENT_STATUS.md` and
`docs/ai/CURRENT_DEVELOPMENT_STATE.md` are written by hand and had drifted to
728 and 721 passing tests against a real 730, and to 761 template IDs against a
real 804. Both were corrected against the measurement in the same change.

`tools/New-SessionSnapshot.ps1 -Mode Fast` runs from a `SessionStart` hook and
reads git and source only, so it cannot delay a session start. `-Mode Full`
measures build, tests, headless boot, agent context and catalogs, and drives
the existing visual harness for the screenshot; it is what runs before a
session's first commit. Neither mode can abort a session: a failing probe is
recorded as a failing probe and the rest still run. Unverified fields say "not
measured this session" instead of restating the previous run.

Rule added to `CLAUDE.md` §3 / §5.1 and `AGENTS.md` §3 / §5.1 — the hook covers
Claude Code, the written rule is the only trigger under Codex.

---

## Author guard: no AI agent may appear as a contributor

**2026-08-03**

Nine commits carried a `Co-Authored-By: Claude <noreply@anthropic.com>`
trailer; three of them additionally had Claude as the **author and
committer**, which would have surfaced Claude as a GitHub contributor with
its own avatar. The remote `origin` was configured but had no branches, so
rewriting history was cheap; that window will not stay open after the first
push.

`git filter-branch` with `--all` was run once:

- `noreply@anthropic.com` is reassigned to the repository owner
  (`3l33f3@gmail.com`) wherever it appeared as `GIT_AUTHOR_*` or
  `GIT_COMMITTER_*`.
- `Co-Authored-By:` and AI-domain `Signed-off-by:` trailers are stripped
  from every message. Other body text is left alone.
- Original commit dates and content are preserved (`git diff
  refs/original/refs/heads/main HEAD --stat` is empty).

Prose in `CLAUDE.md` and `AGENTS.md` had carried the rule already. Prose
failed; prose alone is a request, not a guard. The repository now carries
`.githooks/commit-msg`, which rejects:

- Any `Co-Authored-By:` or `Signed-off-by:` trailer.
- Any `Generated with …` notice naming an AI agent.
- The robot marker `🤖`.
- Any author or committer identity whose email or display name matches an
  AI agent (anthropic.com, openai.com, GitHub-managed copilot addresses,
  or names like `Claude` / `Codex` / `Copilot`).

`tools/Install-AuthorGuardHook.ps1` points `core.hooksPath` at
`.githooks`, idempotent and safe to re-run. The snapshot script runs it on
every `-Mode Full` and reports the resulting state on its `Author guard`
line. The override `git commit --no-verify` exists; using it requires a
written reason in the final report.

The full pre-rewrite history is preserved in
`%TEMP%\wog-authorship-backup\pre-authorship-rewrite.bundle` for the day
something needs to be cross-checked, and `git reflog` still points to the
pre-rewrite `refs/original/*` copies until they expire.

---

## EG-4 — resource expeditions on a dynamic frontage grid

**2026-08-03 · `2d949f6c`**

### Connected

- The Campfire and the Cache each expose one finite Food and Wood opportunity.
  Dispatch reserves supply, opportunity and bounded return capacity; completion
  depletes it; cancellation and retreat release it.
- Mature-tree Wood requires the durable Primitive Axe, crafted at the Shelter
  from 1 Branch + 1 Small Stone and kept in its tool set. The first forestry
  capability is a made object instead of a free verb.
- Gathering rejects full storage before movement or drain, and treats a repeated
  request for an exhausted unit idempotently.
- Resource quantities left the status bar. They progress contextually from
  founder cargo in Construction, through the Founding Cache, to the Shelter's
  collapsible inventory.

### Reshaped

- The fixed nine-lot parcel partition became continuous frontage rows. A
  resource unit occupies only its own frontage cell instead of claiming the
  surrounding 3×3 lot; buildings reserve explicit column intervals guarded by
  persisted corridors; resources and constructions share one obstacle-footprint
  contract, of which trees are one case.
- Fresh cities expose three horizontal available parcels. No locked frontier is
  rendered or reconnoitred while expansion and its terrarium boundary language
  stay under design. Legacy parcel records are preserved.

### Schema

v24 → v28, one migration per seam.

| Version | Migration |
| --- | --- |
| v25 | Continuous frontage rows and persisted protected corridors. |
| v26 | Deterministic resource-unit positions that do not claim whole lots. |
| v27 | Finite Food/Wood opportunities, their expedition reservation and bounded return capacity. |
| v28 | The durable tool set, without granting tools to migrated saves. |

### Baseline

`dotnet build` 0 errors / 0 warnings · `dotnet test` 730 passed, 1 skipped ·
headless boot clean · agent context 437 checks · schema v28.

### Direction

Recorded in `docs/systems/frontage-and-corridors.md`,
which supersedes the rigid nine-lot partition previously described in chapter 03.

---

## Doc consolidation — Ravatha, Cubo Kovari y onboarding

**2026-08-04**

Documentation only. No code, schema, tests, build, baseline or
catalog numbers change in this commit; it captures the consolidation of
22 delivered docs (the `ravatha_lore_package`, the
`RAVATHA_LINEAGE_SYSTEM_GUIDELINES` and the
`KOVARI_CUBE_ONBOARDING_INTEGRATION_GUIDELINE`) into the canonical
design bible.

### Connected

- `bible/13_KOVARI_CUBE.md` — single source of truth for the cube
  mechanics: geometry, the three axes (Cuerpo/Vínculo,
  Estabilidad/Impulso, Dominio/Alcance) with their six canonical stat
  names and cultural aliases, the eight lineage vertices, the six
  elemental affinities (Tierra, Éter, Agua, Fuego, Neutra/Silencio,
  Aire) as independent cube faces, derived stats with explicit
  breakdown, equipment as channel-and-demand (Weight, Demand,
  MaxIntegrity, CurrentCondition, ElementalResonance,
  ElementalTolerance, WearProfile), shadow-mode coexistence with the
  current lineage scoring, migration and fallback rules.
- `bible/14-21_LINEAGES_*.md` — one chapter per lineage (Ardhen,
  Eirune, Kovari, Myrven, Vaelun, Orveth, Caelith, Theryn), each with
  §1 Cultura, §2 Sistema jugable, §3 Firma sistémica and
  §4 Vértice del Cubo. The eight line signatures are canonized:
  Anclaje, Corola, Reconfiguración, Rumbo, Custodia, Adaptación,
  Resonancia, Síntesis.
- `bible/06_LINEAGES.md` rewritten as a one-table index that links to
  the eight lineage chapters and to `bible/13_KOVARI_CUBE.md`.
- `bible/07_ONBOARDING_AND_FOUNDER.md` Result section reduced to
  `FounderOnboardingResult { Lineage, ElementalAffinity, CubeProfile,
  NarrativeMemory }`; the prologue's seven scenes (Before the Sky,
  Interference, Separation, Sky of Ravatha, Descent, Impact, Wait)
  are added as canonical narrative sequence.
- Agent and skill routing updated to point at the bible: the
  `lineages-and-cultures`, `narrative-lore` and `citizens-rpg`
  skills, the `narrative-lore` agent, and `docs/ai/CONTEXT_MAP.md`
  routes `Onboarding`, `Founder`, `Lineages` and `Narrative`.

### Reshaped

- The three delivered packages are no longer canonical. They live
  under `docs/_archive/ravatha-source-2026-08-04/` as a historical
  source, including the two `.zip` originals. The README in the
  archive maps every archived file to its bible destination.
- `DEC-0013` is added to `docs/history/decisions.md` and records:
  onboarding output is the cube profile only (no Traits,
  WeaponPreferences, ProfessionalAffinities, CombatStyle,
  PoliticalOrientation, SpiritualPosture, LeadershipStyle or
  RiskProfile); six canonical stat names; 60/40 base + ±8 onboarding
  range; six elemental affinities as cube faces; equipment is channel
  not power; eight line signatures; lore + systems consolidated into
  bible/13-21 with the original packages archived.

### Schema

None. No `WorldSave` version bump; no persisted field changes. The
migration and fallback rules in `bible/13_KOVARI_CUBE.md` are
forward-looking and apply when the cube schema is introduced.

### Baseline

Unchanged from EG-4. Build, tests, headless boot, agent-context
validation, schema version and locale catalogs are not modified by
this commit.

---

## Reconstructed history

Thin entries, recovered from commit subjects only. See each commit for content.

| Date | Commit | Subject |
| --- | --- | --- |
| 2026-07-31 | `9fc2542c` | Implement early-game resource and cultivation progression |
| 2026-07-31 | `124df29a` | Discard VS-5 and ship EG-1 resource seam |
| 2026-07-30 | `6e11a5a7` | Record why the splash working copies stay untracked |
| 2026-07-30 | `d2881bb4` | Track the AI-generated splash art as redraw reference |
| 2026-07-30 | `0fd7b55c` | Add EG-0 opening measurement, ambient day/night tint and the splash hero view |
| 2026-07-30 | `fc0bf57f` | Re-spread the Ardhen/Orveth/Vaelun accents and derive splash palettes |
| 2026-07-29 | `86db1355` | Stabilize persistent first playable loop |
| 2026-07-29 | `f2d066c8` | Add agent-context infrastructure for Codex and Claude Code |
| 2026-07-28 | `13525c96` | Advance VS-1/VS-2 vertical slice and fix macro-view/pathfinding bugs |
| 2026-07-28 | `41b7699c` | Stabilize the first playable city loop |
| 2026-07-27 | `23791ca0` | Complete localization sweep, real navmesh routing, biome terrain, ambient citizens, expedition FSM, and real frame profiling |
| 2026-07-26 | `1a5774af` | Migrate macro city view to pseudo-3D street perspective |
| 2026-07-26 | `d7eec26c` | Stabilize terrain and localization foundations |
| 2026-07-24 | `d0fd51d3` | Add astral founder flow and polish city UI |
| 2026-07-23 | `91268ddb` | Add persistent parcel resource gameplay |
| 2026-07-23 | `89c70981` | Integrate precomposed appearance variants across 192 bundles |
| 2026-07-22 | `b409d248` | Split status bar into PlayPause + Speed, forest gatherability, auto-release workers |

Earlier than 2026-07-22, `git log` is the only record.
