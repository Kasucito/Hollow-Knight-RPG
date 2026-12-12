# Registro de pruebas de HollowKnightRPG

Registro de lo que se ha probado jugando con el mod (Hollow Knight original, BepInEx 5) y de lo que
está corregido pero aún falta confirmar en partida. Se actualiza con cada sesión de pruebas.

**Última actualización:** 12 de diciembre de 2026 · versión 1.1.0

## Entorno de prueba

- Hollow Knight original (Steam, Windows) con BepInEx 5.4.23.
- Partida completa probada de principio a nivel 50 (tope del mod) en la ranura 2.
- Otros mods instalados a la vez, sin conflictos: **DebugMod 1.0.1** (solo para invencibilidad en
  algunas pruebas) y **BonfireTeleport 1.0.1** (viajar entre bancos).
- Nota: parte de las pruebas finales se hicieron con invencibilidad, así que lo que depende de recibir daño
  (Segundo aliento, Guardia) se probó menos que el resto.

## Probado y confirmado (1.1.0: traducción y barras)

- Los 11 idiomas del juego probados (1.0.2-1.0.6b): francés, alemán, italiano, portugués, ruso, chino simplificado,
  chino tradicional, japonés, coreano, español e inglés. Menú RPG, pestaña RPG, avisos, combo, barra de EXP, mapa y
  pantalla de partidas en el idioma del juego, sin mezclar idiomas y sin cuadros en vez de letras.
- Cambio de idioma con el juego abierto: la leyenda del RESUMEN y los controles ya cambian (antes se quedaban en el
  idioma con el que se creó el menú).
- Rombos de nivel del mapa en todos los idiomas; el número del rombo con la fuente normal del mapa (en ruso faltaba el 9).
- "GEO", "pt" y "COMBO" traducidos (1.0.2-1.0.5).
- Barras (1.0.6b): EXP de ESTADÍSTICAS y del juego con extremos redondos, todas las barras redondas sin bordes
  pixelados (también la de los jefes) y rombo de nivel de la barra de EXP más grande.
- La tecla F7 de vista previa de la interfaz (1.0.5b-1.0.6b) se usó para las pruebas y se quitó en la 1.1.0.

## Probado y confirmado

### Progresión
- Subida de nivel hasta el 50, con ascensiones en banco (tope 10 → 20 → … → 50) pagadas con Geo.
- En el nivel 50 la EXP deja de acumularse y se muestra "NIVEL MÁXIMO".
- Puntos de estadística por nivel, jefes, élites, emboscadas y pruebas del Coliseo.
- Puntos de ascenso de los jefes principales y compra de habilidades del árbol en banco.
- Reasignar puntos en banco: cobra el Geo de verdad (también en el contador de la pantalla) y sube de precio.
- Progreso separado por ranura de guardado; una partida nueva empieza de cero.

### Jefes (punto de estadística, punto de ascenso, barra y cámara lenta)
- Falso Caballero, Madre Gruz, Hornet Protectora, Cargador Musgoso Masivo.
- Señores Mantis (barra partida por señor y cámara lenta con cada uno).
- Maestro de Almas (las dos fases con cámara lenta).
- Defensor del Estiércol (barra exacta con la vida de la wiki según el aguijón; no cuenta como emboscada).
- Tremarmita (Flukemarm), Nosk, Hornet Centinela.
- La barra del jefe espera a que salga su nombre y entra con animación después.

### Coliseo de los Necios
- Las tres pruebas (Guerrero 30, Conquistador 40, Necio 50): niveles, punto al ganar cada una,
  cámara lenta con el último enemigo, barras grandes de los enemigos fuertes y barra partida del
  Domador de Dioses y su bestia. Repetir una prueba ya ganada también funciona.
- Buen sitio para conseguir EXP, pero muy difícil.

### Enemigos y recompensas
- Élites con calavera y punto propio (por ejemplo, Guerrero del Alma y Rey Vengamosca).
- Emboscadas: un punto la primera vez; no da punto falso al morir dentro ni en salas de jefe.
- Emboscada de los Ogros Shrumal: barra partida y un solo punto por la sala.
- Baldur (élite del Templo del Chamán, "Blocker") ya no cuenta como enemigo sin ataque (confirmado en la 0.1.81; se
  arregló en la 0.1.59).
- Emboscada de los Ogros Shrumal repetida en la ranura 3 (0.1.81): barra partida en 2 y +1 punto por la emboscada.
- Maestro de Almas (mundo): cámara lenta al caer en la fase 1 y barra oculta durante el cambio de fase (confirmado en
  la 0.1.84).
- Combo: el bono de daño y de EXP se aplica (un enemigo de 24 de EXP dio 25 con el combo entre 10 y 20, en la 0.1.84).
- Enemigos de decoración que no atacan dan 1 de EXP; los que atacan dan su EXP normal (también el Mímico larva).
- La EXP solo se da si el jugador golpeó al enemigo.
- Golpes críticos con número dorado y sonido propio.

### Vida y efectos
- Regeneración de máscaras de Vitalidad y el efecto de vida crítica de la última máscara se quitan bien al regenerar.
- Cámara lenta al derrotar jefes, élites y el último enemigo de las emboscadas, con la música más grave.
- Orbes de EXP que vuelan hacia el Caballero, barra de EXP inferior y aviso de nuevo nivel.

### Interfaz
- Pestañas ESTADÍSTICAS, HITOS, ASCENSIÓN y RESUMEN.
- Rombos de hitos sobre la barra de cada estadística.
- Hitos tapados con candado que se rompe al alcanzarlos.
- Panel "NIVEL DE ZONA" en la vista general del mapa, con las zonas descubiertas ordenadas por nivel.
- Número de daño acumulado en cada sección de las barras partidas.
- Contador de combo a la derecha: rombo con el número, "COMBO", línea del margen y rombos de tramo (0.1.5);
  combos de más de 100 golpes con los 5 tramos encendidos.
- El combo se corta al recibir daño (probado sin invencibilidad; con la invencibilidad de DebugMod no se corta
  porque no se pierde vida) (0.1.5).
- Menú RPG con más detalle (0.1.91, confirmado: barras redondas, rombo de nivel blanco → dorado con estrella al
  máximo, estrellas y pulsos en hitos y ascensión, destello fuerte al romper un hito y RESUMEN centrado).
- Textos de HITOS resumidos y colocados sin pisar el adorno de abajo (0.1.90).

### Pestaña RPG en el inventario (confirmada en la 0.1.81)
- Pestaña "RPG" justo después del Inventario (desde la 0.1.100: Inventario > RPG > Amuletos > Diario > Mapa, sin las
  que aún no tengas), con el mismo deslizamiento, sonido, animación de la flecha y nombres de las
  esquinas que las pestañas del juego; se llega con LT / RT y con las flechas o la cruceta (pasando por la flecha del
  borde), y desde ella se vuelve o se sigue a la pestaña de al lado.
- Cuatro tarjetas (Estadísticas, Hitos, Ascensión, Resumen) que abren cada parte del menú del mod dentro de la
  pestaña; el cursor empieza en el lado por el que se entra y la pulsación es suave.
- F6 / L3 abren el inventario directamente en la pestaña RPG (y lo cierran si ya estás en ella), con un solo sonido;
  desde Inventario el juego pasa a Amuletos por debajo para que las pestañas entren por el lado correcto.
- El cursor del juego se oculta mientras está la pestaña RPG; no quedan restos de otras pestañas al cerrar; no se puede
  cerrar ni cambiar mientras algo se desliza; no se abre con el mapa rápido ni con el mapa acercado; pulsar muchas
  veces LT, L3 y B no rompe nada; las tarjetas no pasan por encima de la viñeta; el menú se precarga al entrar en la
  partida (0.1.61-0.1.81).

- Desde el principio del juego (solo el Inventario): flechas del marco, "RPG" e iconos LT / RT a los dos lados; LT /
  RT y las flechas / la cruceta (al llegar al borde) llevan a la pestaña RPG y de vuelta, deslizando por el lado
  correcto (0.1.100-0.1.103). Con Amuletos (Furia de los Caídos), con Amuletos sin el Diario y con el Diario (partida
  4) la vuelta de pestañas va bien.

### Final verdadero (confirmado en la 0.1.17)
- Radiance: la barra cuenta solo los 1700 de vida que hay que quitarle y la cámara lenta sale con el golpe
  final en lo alto de la subida.

### Panteón del Maestro (confirmado en la 0.1.39-0.1.43)
- Madre Gruz, Cargador Musgoso Masivo, Hornet, Gorb, Defensor del Estiércol y Mawlek Melancólico: barra grande
  y cámara lenta al derrotarlos.
- Rey Vengamosca y Guerrero de Almas como jefes (barra grande y cámara lenta) (0.1.39).
- Falso Caballero: 3 salidas del cuerpo; la barra cuenta su vida real y la pelea se cierra con cámara lenta en el
  golpe que lo tumba la tercera vez; con el cuerpo expuesto la barra no salta a la armadura por los golpes del
  Grimmchild (0.1.42).
- Oro y Mato: en la primera fase la barra es solo la vida de Oro, con cámara lenta al terminarla; la barra se oculta
  durante el cambio de fase y vuelve partida en dos (Oro | Mato); cámara lenta al caer cada hermano (0.1.43).
- Defensor del Estiércol: el abanico de la cámara lenta sale donde está el jefe al recibir el golpe final (0.1.43;
  el arreglo es el mismo en la pelea del mundo).
- Panteón completo sin fallos (0.1.43).
- Panteón del Artista y del Sabio repetidos con la 0.1.45 sin fallos.

### Panteón del Caballero (probado en la 0.1.45)
- Todos los jefes con barra grande y cámara lenta salvo el Campeón Fallido (arreglado en la 0.1.46, pendiente).

### Panteón del Sabio (confirmado en la 0.1.43-0.1.45)
- Caballero de la Colmena, Anciano Hu, El Coleccionista, Domador de Dioses, Maestro de la Compañía Grimm, Galien,
  Gran Príncipe Zote y Uumuu: barra grande y cámara lenta al derrotarlos.
- Gran Maestro Sly: una sola barra para las dos fases, como el Maestro de Almas; cámara lenta al terminar la fase 1,
  barra oculta durante el cambio de fase y ajustada a su vida real en la fase 2; cámara lenta en el golpe final
  (confirmado en la 0.1.44).
- El Coleccionista: la pelea se cierra con cámara lenta en el golpe que lo deja a 0 aunque a la barra le quede un
  resto (confirmado en la 0.1.45).

### Panteón del Artista (confirmado en la 0.1.43)
- Xero, Guardián de Cristal, Maestro de Almas (las dos fases), Oblobbles (barra partida), Señores Mantis (barra
  partida y cámara lenta con cada uno), Marmu, Nosk, Tremarmita, Recipiente Roto y Sheo, el Maestro Pintor:
  barra grande y cámara lenta al derrotarlos, sin cambios necesarios.

### Panteón de Hallownest (completado en la 0.1.50-0.1.57)
- Los 5 panteones completados en la ranura 2 (guardado del juego: los cinco con "completado").
- Reyes Vengamosca: una sola barra partida en dos (0.1.48). Hermanas de Batalla, Nosk Alado, Hornet Centinela y Rey
  de las Pesadillas Grimm sin fallos.
- Oro y Mato: sin cámara lenta extra al final (0.1.50). Falso Caballero: la barra vuelve a la armadura si el cuerpo se
  protege sin recibir daño (0.1.49). Campeón Fallido: 3 salidas del cuerpo (0.1.46).
- Radiancia Absoluta: la barra cuenta la pelea entera (1900 hasta la subida + 300 de la fase final, que empieza cuando
  el juego le pone 1000 de vida); al bajar de 700 pasa al estado "Death Ready" y la pelea se cierra con cámara lenta en
  el golpe que le das ahí, el golpe final de verdad (confirmado en la 0.1.57).

### Nueva partida de comprobación (ranura 3, desde la 0.1.58)
- Peleas del mundo repetidas hasta la 0.1.87: Señores Mantis, Defensor del Estiércol, Campeón Fallido del sueño,
  Maestro de la Compañía Grimm y Rey de las Pesadillas Grimm (cámara lenta y rotura de la barra en el golpe final, y su
  punto de estadística y de ascenso) y el resto de jefes, como se esperaba.
- Falso Caballero de los Cruces: barra armadura / cuerpo, cámara lenta al caer el cuerpo la cuarta vez y su punto.

### Partida completa (ranura 2, nivel 50)
- Todos los jefes del mundo, de sueño, guerreros de los sueños, Soñadores, pruebas del Coliseo, Grimm y Rey de las
  Pesadillas, Acechadora Pálida y familiares de Grimm derrotados con su punto (comprobado con el guardado del juego).
- Final verdadero, final 1 y final de Hornet como Soñadora probados.
- Terminada con el aguijón en la mejora 3 (Aguijón Enrollado, 17 de daño), 6 máscaras y sin vasijas de alma extra.

### Finales con el Corazón del Vacío (confirmados en la 0.1.94-0.1.97)
- Final verdadero: cámara lenta con el grito del Caballero Hueco antes de la escena de Hornet (0.1.96) y, en la
  Radiance, solo con el golpe de aguijón en lo alto: los hechizos ahí ya no cierran la pelea (0.1.97).
- Hermanos Sellados: cámara lenta al derrumbarse o con el grito, y segunda cámara lenta en el golpe final con Hornet
  (0.1.94-0.1.96).
- Final 1 sin fallos (0.1.94).
- La barra del Caballero Hueco ya no se oculta en toda la fase 4 (0.1.95).
- El mod sale en el idioma del juego desde el primer momento (0.1.94: "Idioma del juego: ES" en el registro).
- HITOS al reasignar: los hitos perdidos vuelven a quedar con candado y la ruptura se repite al recuperarlos (0.1.92,
  confirmado en la 1.0.0).
- Pantalla de partidas: "RPG Level" en inglés en vez de "Nivel RPG" (corregido dentro de la 1.0.0, pendiente de ver).
- Juego en inglés (1.0.0): pestaña RPG, ESTADÍSTICAS, HITOS, ASCENSIÓN y RESUMEN en inglés, sin textos en español ni
  textos fuera de su sitio.

### Final 1 (confirmado en la 0.1.13)
- Caballero Hueco: barra con sus 1000 + 250 de la fase 4 desde el principio, ajustada a la vida real de la
  fase 4, y cámara lenta al derrumbarse con el abanico centrado en su cuerpo.

### Rey de las Pesadillas Grimm (confirmado en la 0.1.34)
- Barra grande, cámara lenta y punto de estadística y de ascenso al derrotarlo.
- La barra llega a 0 al caer: la vida que el juego le quita por script también se descuenta (0.1.34).

### El Coleccionista (confirmado en la 0.1.28)
- Torre del Amor y El Coleccionista a nivel 35; da su punto de estadística y de ascenso.
- Cámara lenta y rotura de la barra al vaciarse la barra (con un retraso mínimo de un cuarto de segundo),
  aunque el jefe haga su animación de muerte antes de morir (0.1.28).

### Soñadores (confirmado en la 0.1.7)
- Herrah la Bestia da 1 punto de estadística y 1 de ascenso al derrotarla.

### Mapa (confirmado en la 0.1.1)
- Cruces Olvidados infectados mostrados a nivel 35 en la lista.

### Amuletos (confirmado en la 0.1.34 y la 0.1.97)
- Espinas de Agonía, Sombra Afilada y haces de la Elegía de la Mosca de Larva: sus golpes cuentan como tuyos (0.1.97,
  partida 4).
- Escudo Onírico y Canción del Tejedor: quitan la vida con la acción SetHP del juego; ahora cuentan como tuyos, con
  daño ajustado al nivel, número, barra, combo y EXP (0.1.98, confirmado en la partida 4). Los haces de la Elegía no terminan a la Radiance en lo alto (el juego tampoco: hace falta el aguijón).
- Crías del Útero Resplandeciente: sus golpes cuentan como tuyos.
- Grimmchild: sus golpes muestran número y barra, ajustados al nivel del enemigo, y el enemigo da EXP (0.1.34).

### Hechizos y efectos (confirmado en la 0.0.98)
- EXP al derrotar enemigos con el Salto desolador.
- Abanico de la cámara lenta en alta calidad, sin pixelarse al crecer.

## Falta por probar

- Mundo y jugabilidad: dados por terminados en la 0.1.98 (jefes, finales, amuletos, combo y EXP probados).
- Lo de la lista de abajo que no se haya visto en la partida completa.

## Para más adelante (no en esta versión)

- Controles bloqueados una vez al llegar con BonfireTeleport al banco de Crossroads_04 justo cuando los Cruces pasaban a
  "Cruces infectados" (0.1.86). No se repite ni andando ni con el teletransporte: seguramente el juego quitó el control
  para su escena del cambio de zona y el teletransporte la cortó. No es del mod (no toca el control del Caballero).

- Los rodadores que lanza Baldur no dan EXP (en 0.1.60 seguían sin darla). Se deja así: como en otros RPG, las
  invocaciones de algunos enemigos no dan experiencia.

- Salón de los Dioses en Ascendido y Radiante, y ataduras de los panteones: esta versión se centra en la aventura
  principal. Se probará con el mod aparte de barras de vida y cámara lenta.

## Cambios anteriores cubiertos por las pruebas finales

Arreglos y cambios de versiones anteriores que no se confirmaron uno por uno, pero que entraron en las partidas
completas, los finales y las pruebas de jugabilidad dadas por buenas entre la 0.1.98 y la 1.0.0. Algunos valores (como
los del combo) se cambiaron después; el valor actual es el de la sección de arriba.

- Pulsando RT, LT, L3 y B a la vez se veían la pestaña RPG y el Inventario mezclados. Ahora, si el juego cambia de
  pestaña por debajo de la RPG, la pestaña RPG se quita al instante y queda la del juego; y el paso a Amuletos por
  debajo (F6 desde Inventario) solo se hace si el juego sigue en Inventario (0.1.88).
- Al volver de una página del menú a las tarjetas, sus datos se actualizan (la tarjeta elegida seguía diciendo "1 punto
  sin gastar" hasta moverse a otra). El bloqueo de los controles del inventario del mod ya solo actúa con el
  inventario abierto, para que nunca pueda bloquear bancos, NPC ni nada del juego (0.1.87).
- Números de daño con el color del tramo del combo (como el contador) en los golpes de aguijón y amuletos potenciados
  por el combo: dorado pálido con 10 golpes hasta rojo anaranjado con 50; hechizos en azul, críticos en amarillo con
  "!", sin combo en blanco (0.1.86).
- Combo más recompensado: +10% de daño (jefes y enemigos normales) y +10% de EXP por tramo de 10 golpes, hasta +50%
  con 50 golpes; el crítico sigue en +1% por tramo. Antes: +2% a jefes, +1% a enemigos y +4% de EXP. Simulación: los
  jefes bajan 1-2% de dificultad y se sube algo más rápido (nivel 42 en vez de 41 al final). Prueba con invencibilidad
  en el Salón de los Dioses; si queda demasiado fuerte se baja (0.1.85).
- F6 / L3 desde el juego usan las mismas condiciones que el botón del inventario (no durante el regreso a una zona
  segura tras caer en ácido o pinchos, retroceso por golpe, cambio de sala, dash, gritos de jefe u otras escenas que
  quitan el control, tiempo ralentizado ni la cámara lenta del mod; sí sentado en un banco). Si el juego no llega a
  abrir el inventario, la pestaña RPG ya no se pone (antes sus tarjetas salían 1,5 s sobre el juego) (0.1.83).
- Página ESTADÍSTICAS reorganizada: filas más altas que aprovechan el hueco de abajo, cada una con tres líneas
  alineadas (nombre y valor; efectos en una línea corta; próximo hito en su propia línea, más tenue) y la barra de
  segmentos a la altura de los efectos; textos simplificados ("Aguijón +4% · Crítico 1% (x1,75) · Retroceso +10%",
  "1 máscara cada 89 s · Concentración +0,8%"...). ASCENDER en dos líneas ("Sube el tope de nivel a 20 · disponible
  en el nivel 10" y "Habilidades en la pestaña ASCENSIÓN") (0.1.82).
- Al recoger la EXP, el destello sobre el Caballero es una estrella de 4 puntas en vez de un anillo (0.1.60).
- Menú de inicio: "RPG  versión X" en la esquina inferior derecha (0.1.60).

- Salón de los Dioses en Ascendido/Radiante: si el juego le baja la vida a un jefe antes del primer golpe (Grimm:
  1300 -> 930), la barra empieza llena con la vida nueva; antes empezaba ya gastada (71%) (0.1.58).
- Grimm (Salón de los Dioses / panteón): tras su ataque del globo el juego le ajusta la vida (acción SetHP) y la última
  vez lo deja en -12 sin matarlo; sigue peleando hasta tu golpe. La pelea ya no se cierra sola al segundo mientras
  se le pueda golpear: se cierra con tu golpe final (como mucho 10 s después) (0.1.54).
- Maestro de la Compañía Grimm (Panteón de Hallownest): la cámara lenta y la rotura de la barra salían antes del golpe
  final de verdad: su vida bajó 4 veces sin un golpe del mod (no fue el Grimmchild, que en esa pelea está
  desactivado) y la última lo dejó a 0 sin morir. Ahora, si un jefe queda a 0 sin un golpe tuyo, se espera tu golpe
  final para cerrar la pelea (o 1 s si muere por script) (0.1.51). El registro anota las acciones SetHP del juego para
  saber qué le baja la vida (0.1.52). Además, el Grimmchild no remata a los enemigos que el juego no mata y alcanza
  más lejos a los jefes (0.1.51).

- Barras de vida con extremos redondeados (pequeña y grande); la grande con el doble de grosor; rombo de nivel
  más grande para que el número (p. ej. 50) no quede apretado (0.1.41).

- Hitos: la animación de ruptura ya no se repite al abrir el juego en los hitos ya desbloqueados; cuadros con
  esquinas redondeadas y sonido de cristal rompiéndose (0.0.99).

- Iconos en alta calidad (calavera de élite, candado, rombos con esquinas redondeadas en todo el mod) (0.1.0).
- Árbol de ascensión: columnas de nivel bloqueadas (10-50) con candado que se rompen al alcanzar el nivel;
  Sabiduría con candados pequeños (15, 30, 45). Las roturas se ven al entrar en la pestaña, sin saltar solas (0.1.0).
- Enemigos de los Cruces infectados a nivel 35 (0.1.1).
- Lista de niveles del mapa: el Cañón Nublado aparece al descubrirlo y los niveles se actualizan sin reiniciar (0.1.2).
- Uumuu (protector de la Maestra Monomon) a nivel 35 (0.1.2).
- Combos: +2% de daño a jefes y +4% de EXP por cada 10 golpes (hasta 50); se corta tras 2,5-4 s sin golpear
  (0.1.5). El contador sale al instante desde el tercer golpe y nunca con 1 o 2; sin el texto del bono debajo (0.1.6).
- Combo: +1% de daño a enemigos normales por cada 10 golpes (hasta +5%) (0.1.7).
- RESUMEN: nombres de los hechizos como en el juego en español (Salto desolador, Chillido del Abismo) (0.1.7).
- Combo: números de 3 cifras o más centrados dentro del rombo (0.1.8).
- Soñadores Lurien y Monomon: 1 punto de estadística y 1 de ascenso cada uno (0.1.3).
- Tirano de Almas y Campeón Fallido reconocidos como jefes: barra grande partida por fases, cámara lenta y
  punto de estadística y de ascenso (también si ya se habían vencido) (0.1.9).
- Radiance: la barra se oculta al vaciarse, antes de la subida final (0.1.18).
- Caballero Hueco: sin cámara lenta al invadirlo con el Aguijón Onírico (punto al entrar al sueño); con cámara
  lenta al morir en el final 1; con Hornet de Soñadora la barra sube si recupera vida y no llega a 0 antes de
  tiempo (0.1.11). Partida de prueba user3.dat (copia de la ranura 2 sin el Corazón del Vacío).
- Barras de jefe: al cerrar la pelea con el golpe final el número de vida queda en 0 (antes podía quedar, por
  ejemplo, en "28 / 3125") (0.1.14).
- Caballero Hueco con el Corazón del Vacío: la barra se oculta mientras Hornet lo sujeta y vuelve si se le
  ignora y se suelta (0.1.15 no lo detectaba; 0.1.16 mira también a Hornet y los estados del jefe).
- Muertes por script: los jefes y enemigos que el juego da por derrotados sin pasar por la muerte normal
  (acciones SendDeathEvent / SendHealthManagerDeathEvent) tienen cámara lenta, rotura de barra, EXP y puntos
  en ese momento (0.1.17).
- Guerreros de los sueños de zonas bajas (Sin Ojos, Anciano Hu, Xero) a nivel 20 (0.1.19).
- Mapa: rombo con el nivel debajo del nombre de cada zona en la vista general, en lugar de la lista; incluye
  Acantilados Aulladores y La Colmena; colocados sobre la pieza de cada zona (0.1.22) con tamaño fijo y
  posición ajustada a mano junto al nombre (0.1.23); un solo rombo por zona y más grande (0.1.24); posiciones elegidas por el jugador (0.1.25).
- Acechadora Pálida como élite (barra grande, calavera, cámara lenta y punto) a nivel 33; el Vertedero y la
  tubería de los Canales Reales ya no cuentan como Hogar de los Dioses (0.1.26).
- Familiares de Grimm (y otros enemigos con "muerte especial"): cuentan como derrotados al llegar a 0 de vida,
  con cámara lenta de élite y su punto (0.1.29).
- Familiares de Grimm a nivel 20 (aprendiz), 25 (maestro) y 30 (de pesadilla) como mínimo (0.1.30).
- Sonido de cristal rompiéndose más cinemático al romperse un hito o un bloqueo de ascensión (0.1.31).
- Golpes de amuletos: el estallido del Corazón de Cristal cuenta como tuyo (0.1.32); el daño del Emblema del
  Defensor, la Seta de Esporas, el Nido de Tremátodos y el Grimmchild muestra número y barra, suma combo y da
  EXP, ajustado al nivel del enemigo (0.1.33).
- Ogros Shrumal fuera de su emboscada (Fungus2_05) son enemigos normales (0.1.33).
- Jefes que no mueren por la vía normal: la cámara lenta sale en el mismo golpe que los deja a 0 (0.1.37), o en
  el instante en que el juego los deja a 0 por script (0.1.35).
- Radiancia Absoluta (Hogar de los Dioses y Panteones): la barra cuenta los 2181 de vida de la pelea y el golpe
  final cierra la pelea con cámara lenta (0.1.38).
- Hogar de los Dioses: Oro y Mato con barra grande y cámara lenta en la primera fase de Oro y al caer cada
  hermano; Falso Caballero cierra la pelea en el golpe final al cuerpo; cámara lenta del Guerrero de Almas
  donde está al morir; sin calavera de élite en los jefes (0.1.40).
- Combo: +1% de probabilidad de crítico por cada 10 golpes (hasta +5%) (0.1.39).
