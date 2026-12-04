using UnityEngine;

/// <summary>Catalogue of the minigames the party can vote for.</summary>
public static class PartyGames
{
    public struct Info
    {
        public string Scene, Title, Tagline, Description, Image, Mode;
        public Color Color;
        public bool Coop;
        /// <summary>2026-11-25: solo sin conexión (aún sin parte de red): en partidas en línea no sale.</summary>
        public bool Local;
        /// <summary>2026-11-27: juego por equipos (ROJO contra AZUL; los equipos y los puntos los reparte la fiesta).</summary>
        public bool Team;
    }

    public const int Arena = 0, Zombie = 1, Race = 2, Mortal = 3, Escape = 4, Rollers = 5, Dig = 6, Ship = 7, Flap = 8, Golf = 9, Potato = 10, Farm = 11, Delivery = 12, Catch = 13, Floor = 14, Paint = 15, Hill = 16, Simon = 17, Clock = 18, Gravity = 19, Sniper = 20, Cards = 21, Wall = 22, Parkour = 23, Bullet = 24, Button = 25;

    public static readonly Info[] All =
    {
        new Info { Scene = "ArenaDelCaos", Title = "ARENA DEL CAOS", Tagline = "Todos contra todos",
            Description = "Empuja, agarra y lanza a los demás al agua desde la cubierta del barco. Cuidado con los cañones y el kraken.\nGana: el último pirata en pie.",
            Image = "Arena", Mode = "Combate", Color = new Color(1f, .36f, .58f) },
        new Info { Scene = "InvasionZombi", Title = "INVASIÓN ZOMBI", Tagline = "Cooperativo · roguelike",
            Description = "Oleadas de zombis, esqueletos y lanzabombas. Busca las piezas que custodian los monstruos y repara la camioneta.\nGana: el mejor jugador si el equipo escapa.",
            Image = "Zombie", Mode = "Supervivencia", Color = new Color(.5f, 1f, .38f), Coop = true },
        new Info { Scene = "CarrerasLocas", Title = "CARRERAS LOCAS", Tagline = "3 vueltas al Gran Premio",
            Description = "Derrapa, usa objetos y encuentra los atajos del circuito más grande del multiverso.\nGana: el primero en cruzar la meta.",
            Image = "Race", Mode = "Carrera", Color = new Color(1f, .8f, .18f) },
        new Info { Scene = "CodigoMortal", Title = "CÓDIGO MORTAL", Tagline = "Memoria y sigilo",
            Description = "Lee los códigos de la plaza, apúntalos y tecléalos en la terminal correcta antes que nadie.\nGana: el último superviviente.",
            Image = "Mortal", Mode = "Supervivencia", Color = new Color(.32f, 1f, .86f) },
        new Info { Scene = "SalaDeEscape", Title = "SALA DE ESCAPE", Tagline = "Primera persona · puzles",
            Description = "Once salas en primera persona: relojes, campanas, espejos, cifrados, tuberías… Nadie te dirá la respuesta.\nGana: quien más puzles resuelva si escapáis.",
            Image = "Escape", Mode = "Puzles", Color = new Color(.74f, .55f, 1f), Coop = true },
        new Info { Scene = "RodillosDelCalabozo", Title = "RODILLOS DEL CALABOZO", Tagline = "Salta y agáchate",
            Description = "Dos rodillos con pinchos giran sobre la lava: salta el de fuego, agáchate bajo el de hielo. Cada vez más rápido… y el suelo se rompe.\nGana: el último en pie.",
            Image = "Rodillos", Mode = "Esquivar", Color = new Color(1f, .5f, .2f) },
        new Info { Scene = "PicoPalaTijera", Title = "PICO, PALA Y TIJERA", Tagline = "Carrera hacia abajo",
            Description = "Cava hacia el tesoro: pala para la tierra, pico para la piedra y tijera para las hojas. Elige bien con 1, 2 y 3… si fallas, te mareas.\nGana: el primero en llegar al tesoro.",
            Image = "Mina", Mode = "Reflejos", Color = new Color(.95f, .75f, .25f) },
        new Info { Scene = "ArmaTuNave", Title = "ARMA TU NAVE", Tagline = "Busca y construye",
            Description = "Las 5 piezas de tu nave están escondidas por el pueblo: en las casas, tras los setos, en los carros… Llévalas a tu plataforma y empuja a quien lleve la que te falta.\nGana: la primera nave en despegar.",
            Image = "Nave", Mode = "Búsqueda", Color = new Color(.45f, .8f, 1f) },
        new Info { Scene = "Propulsores", Title = "PROPULSORES", Tagline = "Todos a volar",
            Description = "Con un propulsor a la espalda, volad todos juntos entre las torres: cada torre es un punto y chocar te quita dos.\nGana: el primero en llegar a 30 puntos.",
            Image = "Propulsores", Mode = "Reflejos", Color = new Color(1f, .85f, .3f) },
        new Info { Scene = "MinigolfLoco", Title = "MINIGOLF LOCO", Tagline = "10 hoyos de locura",
            Description = "Diez hoyos con molinos, rampas, puentes y agua. Cuando alguien mete la bola, los demás tienen 1 minuto. Máximo 15 golpes: si llegas, cuentan 15 + 2 de castigo.\nGana: menos golpes en total.",
            Image = "Minigolf", Mode = "Precisión", Color = new Color(.45f, .9f, .45f) },
        new Info { Scene = "PatataCaliente", Title = "PATATA CALIENTE", Tagline = "¡Pásala ya!",
            Description = "Una patata con mecha secreta va de mano en mano: toca a otro para pasársela. Cuando explota, quien la tiene queda fuera y la valla se cierra.\nGana: el último en pie.",
            Image = "Patata", Mode = "Supervivencia", Color = new Color(1f, .6f, .3f) },
        new Info { Scene = "GallinasLocas", Title = "GALLINAS LOCAS", Tagline = "¡Al corral!",
            Description = "Las gallinas huyen de ti: espántalas hacia tu corral o cógelas en brazos. La dorada vale 5… y algunas son trampa y hacen explotar el corral.\nGana: más gallinas en tu corral en 90 s.",
            Image = "Gallinas", Mode = "Caos", Color = new Color(.95f, .85f, .4f) },
        new Info { Scene = "RepartoLoco", Title = "REPARTO LOCO", Tagline = "Cruza la calle",
            Description = "Coge un paquete en el puesto y crúzalo hasta el barrio entre camiones; luego vuelve a por otro. Si te pillan no mueres, pero sales volando y el paquete se rompe.\nGana: más entregas en 90 s.",
            Image = "Reparto", Mode = "Reflejos", Color = new Color(1f, .7f, .3f) },
        new Info { Scene = "Atrapalo", Title = "¡ATRÁPALO!", Tagline = "El más rápido",
            Description = "Un cañón dispara fruta: el primero en pulsar se la queda (+1, la piña dorada +2). ¡Pero si es una bota o una bomba, pierdes una vida! 3 vidas.\nGana: el primero a 10 puntos.",
            Image = "Atrapalo", Mode = "Reflejos", Color = new Color(.85f, .5f, 1f) },
        new Info { Scene = "SueloQueCae", Title = "SUELO QUE SE CAE", Tagline = "¡No te pares!",
            Description = "Tres pisos de baldosas hexagonales que se caen poco después de pisarlas. Muévete, salta los huecos y baja de piso solo cuando no quede otra. Abajo hay lava.\nGana: el último que quede en pie.",
            Image = "SueloQueCae", Mode = "Supervivencia", Color = new Color(1f, .5f, .3f) },
        new Info { Scene = "PinturaLoca", Title = "PINTURA LOCA", Tagline = "Pinta el suelo",
            Description = "Cada baldosa que pisas se pinta de tu color. Coge los cubos para una salpicadura enorme y empuja a los demás para frenarlos.\nGana: quien tenga más suelo pintado a los 90 s.",
            Image = "PinturaLoca", Mode = "Caos", Color = new Color(.4f, .85f, 1f) },
        new Info { Scene = "ReyColina", Title = "REY DE LA COLINA", Tagline = "¡La corona es mía!",
            Description = "Un volcán flotante y tres colinas. Solo una es la zona brillante y cambia cada 20 s. Si estás solo dentro sumas 1 punto por segundo; si hay dos o más, la zona se pone blanca y nadie suma. Bombas, empujones y caídas al vacío.\nGana: más tiempo solo en la zona en 2 minutos.",
            Image = "ReyColina", Mode = "Empujones", Color = new Color(1f, .82f, .3f) },
        new Info { Scene = "MemoriaMusical", Title = "MEMORIA MUSICAL", Tagline = "Simón dice",
            Description = "El tablero toca una secuencia de colores y notas; repítela con las flechas. Cada ronda una nota más y más rápido. Un fallo o quedarse sin tiempo quita una vida (2 vidas).\nGana: el último con vidas.",
            Image = "MemoriaMusical", Mode = "Memoria", Color = new Color(1f, .55f, .95f) },
        // 2026-11-21
        new Info { Scene = "TiempoExacto", Title = "TIEMPO EXACTO", Tagline = "¡Para el reloj!",
            Description = "Aparece un tiempo objetivo y el cronómetro gigante arranca… y se tapa. Pulsa cuando creas que ha pasado justo ese tiempo. El más cercano gana la ronda (5 rondas).\nGana: más puntos de precisión.",
            Image = "TiempoExacto", Mode = "Precisión", Color = new Color(1f, .82f, .35f) },
        new Info { Scene = "CarreraGravedad", Title = "GRAVEDAD LOCA", Tagline = "Suelo o techo",
            Description = "Corres solo por un pasillo: un botón invierte la gravedad y pasas a correr por el techo. Esquiva bloques, pinchos y agujeros. Un minuto, cada vez más rápido.\nGana: el primero en la meta (o el último en pie).",
            Image = "CarreraGravedad", Mode = "Carrera", Color = new Color(.5f, .85f, 1f) },
        new Info { Scene = "Francotirador", Title = "FRANCOTIRADOR", Tagline = "Corre o apunta",
            Description = "Cada ronda uno dispara desde la torre y los demás corren de cobertura en cobertura hasta el círculo rojo para estallar. Todos son francotirador una vez.\nGana: más puntos (llegar +3, abatir +2).",
            Image = "Francotirador", Mode = "Por turnos", Color = new Color(1f, .5f, .42f) },
        new Info { Scene = "CartasLocas", Title = "CARTAS LOCAS", Tagline = "Una más, una menos",
            Description = "Todos a la vez en la mesa: pon tus 10 cartas en los 4 montones del centro, solo si es una más o una menos (13 ↔ 1). Si nadie puede, las barajas ponen cartas nuevas.\nGana: el primero sin cartas.",
            Image = "CartasLocas", Mode = "Cartas", Color = new Color(.45f, .9f, .55f) },
        new Info { Scene = "MuroLoco", Title = "MURO LOCO", Tagline = "¡Al hueco!",
            Description = "Llegan paredes con huecos con forma de figura sobre una plataforma en el vacío. Ponte justo en el hueco o la pared te arrastra y te tira. Cada vez más rápidas.\nGana: el último en pie.",
            Image = "MuroLoco", Mode = "Esquivar", Color = new Color(.72f, .6f, 1f) },
        // 2026-11-25
        new Info { Scene = "ParkourLoco", Title = "PARKOUR LOCO", Tagline = "¡A la meta!",
            Description = "Carrera de obstáculos en el cielo: piedras con huecos, barra giratoria, vigas, escaleras, plataformas que se mueven, camas elásticas y péndulos. Si caes vuelves al último punto de control.\nGana: el primero en la meta.",
            Image = "ParkourLoco", Mode = "Carrera", Color = new Color(.5f, .95f, .7f), Local = true },
        new Info { Scene = "UnaBala", Title = "UNA BALA", Tagline = "Invisibles y armados",
            Description = "Sala circular. Todos sois invisibles: colócate y apunta con la mira (se para en columnas y cajas). Al acabar el tiempo todos disparan a la vez su única bala; a quien le dan, fuera. La sala se encoge.\nGana: el último en pie.",
            Image = "UnaBala", Mode = "Puntería", Color = new Color(1f, .5f, .55f), Local = true },
        new Info { Scene = "BotonCaos", Title = "BOTÓN DEL CAOS", Tagline = "¿Qué pasará?",
            Description = "Por turnos, cada uno pulsa el botón del centro y pasa algo: caen baldosas, llueven bombas, el suelo es lava, alguien explota, rayos, una barra giratoria, bolas gigantes… o una vida extra. 3 vidas.\nGana: el último con vidas.",
            Image = "BotonCaos", Mode = "Caos", Color = new Color(1f, .5f, .4f), Local = true },
        // 2026-11-27 · juegos por equipos (solo sin conexión)
        new Info { Scene = "2FutbolLoco", Title = "FÚTBOL LOCO", Tagline = "Balón gigante",
            Description = "Un balón enorme y dos porterías. Empuja el balón tocándolo y chuta fuerte con el acelerón.\nGana: el equipo con más goles en 3 minutos.",
            Image = "EqFutbolLoco", Mode = "Equipos · Deporte", Color = new Color(0.5f, 1f, 0.55f), Local = true, Team = true },
        new Info { Scene = "2CapturaBandera", Title = "CAPTURA LA BANDERA", Tagline = "Roba y vuelve",
            Description = "Roba la bandera rival y llévala a tu base. Si te placan con el acelerón, la sueltas.\nGana: el primer equipo con 3 capturas.",
            Image = "EqCapturaBandera", Mode = "Equipos · Estrategia", Color = new Color(1f, 0.7f, 0.35f), Local = true, Team = true },
        new Info { Scene = "2Dominacion", Title = "DOMINACIÓN", Tagline = "3 zonas",
            Description = "Tres zonas: se pintan del equipo que tenga más gente dentro y cada zona tuya da puntos.\nGana: el primer equipo a 150.",
            Image = "EqDominacion", Mode = "Equipos · Zonas", Color = new Color(0.75f, 0.6f, 1f), Local = true, Team = true },
        new Info { Scene = "2Quemados", Title = "QUEMADOS", Tagline = "Balón prisionero",
            Description = "Cada equipo en su mitad. Coge balones y lánzalos al otro equipo: 2 golpes y fuera.\nGana: el equipo que deje al otro sin nadie.",
            Image = "EqQuemados", Mode = "Equipos · Puntería", Color = new Color(1f, 0.6f, 0.3f), Local = true, Team = true },
        new Info { Scene = "2TiraYAfloja", Title = "TIRA Y AFLOJA", Tagline = "¡Machaca!",
            Description = "Los dos equipos tiran de la misma cuerda sobre el barro. Machaca para tirar; con «¡TIRÓN!» cuenta doble.\nGana: al mejor de 3 rondas.",
            Image = "EqTiraYAfloja", Mode = "Equipos · Machacar", Color = new Color(0.95f, 0.8f, 0.45f), Local = true, Team = true },
        new Info { Scene = "2RelevosLocos", Title = "RELEVOS LOCOS", Tagline = "Pasa el testigo",
            Description = "Corre uno a la vez hasta la bandera y vuelve: salta vallas y barras. El botón de sabotaje acelera las barras del rival.\nGana: el equipo que acabe antes los relevos.",
            Image = "EqRelevosLocos", Mode = "Equipos · Carrera", Color = new Color(1f, 0.85f, 0.3f), Local = true, Team = true },
        new Info { Scene = "2Congelados", Title = "CONGELADOS", Tagline = "Pilla-pilla",
            Description = "Dos mitades: un equipo caza y el otro huye. Si te tocan, te congelas; un compañero a tu lado te salva.\nGana: el equipo con más congelaciones.",
            Image = "EqCongelados", Mode = "Equipos · Pilla-pilla", Color = new Color(0.55f, 0.9f, 1f), Local = true, Team = true },
        new Info { Scene = "2VoleiPlaya", Title = "VOLEI PLAYA", Tagline = "¡Que no caiga!",
            Description = "Toca el balón para pasarlo al otro campo; salta y usa el acelerón para rematar. La sombra dice dónde cae.\nGana: el primer equipo a 10 puntos.",
            Image = "EqVoleiPlaya", Mode = "Equipos · Deporte", Color = new Color(1f, 0.78f, 0.35f), Local = true, Team = true },
        new Info { Scene = "2SumoEquipos", Title = "SUMO EN EQUIPO", Tagline = "¡Al agua!",
            Description = "Empuja a los rivales fuera de la plataforma con el acelerón. El borde se va rompiendo.\nGana: al mejor de 3 rondas.",
            Image = "EqSumoEquipos", Mode = "Equipos · Empujones", Color = new Color(1f, 0.5f, 0.55f), Local = true, Team = true },
        new Info { Scene = "2EmpujaElCarro", Title = "EMPUJA EL CARRO", Tagline = "Tarta-bomba",
            Description = "El carro avanza hacia la base rival si tu equipo tiene más gente a su lado.\nGana: el equipo que lo lleve a la base rival.",
            Image = "EqEmpujaElCarro", Mode = "Equipos · Zonas", Color = new Color(1f, 0.62f, 0.85f), Local = true, Team = true },
        new Info { Scene = "2LadronesDeOro", Title = "LADRONES DE ORO", Tagline = "Atraco en equipo",
            Description = "Lleva lingotes del banco a tu base, roba del montón rival y placa a quien lleve oro.\nGana: el primer equipo con 15 lingotes.",
            Image = "EqLadronesDeOro", Mode = "Equipos · Estrategia", Color = new Color(1f, 0.82f, 0.25f), Local = true, Team = true },
        new Info { Scene = "2RemoLoco", Title = "REMO LOCO", Tagline = "Al ritmo",
            Description = "Rema en la zona verde, una palada por compás. Si todo el equipo acierta: ¡sincronía!\nGana: al mejor de 3 regatas.",
            Image = "EqRemoLoco", Mode = "Equipos · Ritmo", Color = new Color(0.4f, 0.85f, 1f), Local = true, Team = true },
        new Info { Scene = "2BaldosasColores", Title = "BALDOSAS DE COLORES", Tagline = "¡Súbete al color!",
            Description = "Se canta un color: súbete a una baldosa de ese color antes de que caigan las demás.\nGana: el equipo que siga en pie.",
            Image = "EqBaldosasColores", Mode = "Equipos · Supervivencia", Color = new Color(0.85f, 0.6f, 1f), Local = true, Team = true },
        new Info { Scene = "2PistolasAgua", Title = "PISTOLAS DE AGUA", Tagline = "¡Empápalos!",
            Description = "Dispara agua a los rivales: 3 chorros y quedan empapados. Rellena en la fuente de tu base.\nGana: el primer equipo a 25.",
            Image = "EqPistolasAgua", Mode = "Equipos · Puntería", Color = new Color(0.35f, 0.8f, 1f), Local = true, Team = true },
        new Info { Scene = "2CombaGigante", Title = "COMBA GIGANTE", Tagline = "¡Salta!",
            Description = "Una barra gira a ras de suelo en vuestra plataforma: ¡saltadla! 3 vidas. El botón de sabotaje molesta al rival.\nGana: el equipo que siga en pie.",
            Image = "EqCombaGigante", Mode = "Equipos · Saltar", Color = new Color(0.6f, 1f, 0.6f), Local = true, Team = true },
    };

    public static int Count => All.Length;
    /// <summary>2026-12-03 · ocultos (no borrados): no salen sin conexión ni en «Seleccionar mapas». En línea siguen en la votación.</summary>
    public static bool Hidden(int game) => game == Zombie || game == Mortal || game == Escape;
    /// <summary>2026-11-29 · Controles para la tarjeta de «cómo se juega» y la carga: en el móvil, los botones táctiles.</summary>
    public static string ControlsText(int game) => game < 0 || game >= All.Length ? "" : MobileControls.Enabled ? MobileText.Controls(All[game].Scene) : game < Controls.Length ? Controls[game] : "";
    public static bool IsTeam(int game) => game >= 0 && game < All.Length && All[game].Team;

    /// <summary>Controls shown on the loading screen.</summary>
    public static readonly string[] Controls =
    {
        "WASD moverte · Ratón mirar · Clic izq./der. agarrar con cada mano · E golpear · Shift levantar · F lanzar · Espacio saltar",
        "WASD moverte · Clic izq./J golpear · E mantener (instalar pieza / reanimar) · Q soltar pieza · Clic der. o Z/C girar cámara",
        "WASD o flechas conducir · Shift derrapar (mantén para el turbo) · Espacio/F usar objeto · R volver a la pista",
        "WASD moverte · Espacio saltar · Clic der. cámara · E terminal · Q protector · Lee los códigos de los demás",
        "WASD moverte · Ratón mirar · E usar lo que apuntas (mantén) · Q soltar · P pedir pista (−30 s)",
        "WASD moverte · Espacio o clic izq. SALTAR (rodillo de fuego) · Shift, Ctrl o clic der. AGACHARSE (rodillo de hielo) · Q/E girar cámara",
        "1 PALA (tierra) · 2 PICO (piedra) · 3 TIJERA (hojas) · Clic izq. o Espacio cavar · Rueda cambiar herramienta",
        "WASD moverte · E coger pieza · Q soltar · F / clic izq. empujar · Espacio saltar · Clic der. o Z/C girar cámara",
        "Espacio, clic izq. o W: propulsor (toques cortos) · pasa entre las torres · chocar resta 2 puntos",
        "Ratón o A/D apuntar (Shift fino) · Mantén clic izq. o Espacio para la fuerza y suelta para golpear · Rueda zoom · Clic der. inclinar cámara · Tab tarjeta",
        "WASD moverte · Espacio saltar · Shift o clic izq. acelerón · toca a otro para pasarle la patata · camas elásticas para escapar",
        "WASD moverte · E o clic izq. coger / soltar gallina · Shift o clic der. empujón (hace soltar la gallina) · Espacio saltar",
        "WASD moverte (W = hacia el barrio) · Shift o clic: acelerón · Espacio saltar · el paquete se coge en el puesto del centro (abajo)",
        "ESPACIO, clic o E: ¡atrapar! · solo fruta y piña dorada · nunca la bota ni la bomba · pulsar antes del disparo = fuera de ese tiro",
        "WASD moverte · Espacio saltar · las baldosas caen al pisarlas: ¡sigue moviéndote! · cuando no quede suelo, baja al piso de abajo",
        "WASD moverte · Espacio saltar · Shift o clic: empujón (frena al otro) · los cubos de pintura salpican una zona grande",
        "WASD moverte · Espacio saltar · mantén E o clic izq. para ver dónde cae la bomba y suelta para lanzarla · Shift o clic der. empujón · si caes al vacío reapareces abajo",
        "↑ rojo · → azul · ↓ verde · ← amarillo (también W D S A, 1 2 3 4 o la cruceta del mando) · primero mira, luego repite",
        "ESPACIO, clic o A del mando: ¡parar! · una sola pulsación por ronda · el reloj se tapa: cuenta en tu cabeza",
        "ESPACIO, clic, W/S o A del mando: invertir la gravedad (solo tocando suelo o techo) · corres solo hacia la derecha",
        "Corredor: WASD moverte · Espacio saltar · Shift acelerón · Francotirador: ratón apuntar · clic der./Shift zoom · clic izq./Espacio disparar",
        "Clic o toque en una carta (y luego en el montón si cabe en dos) · ←/→ elegir · Espacio jugar · 1-4 montón",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón · las franjas de color del suelo marcan los huecos de la pared",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón · las camas elásticas te lanzan arriba · si caes vuelves al último punto de control",
        "WASD moverte · ratón apuntar (Q/E girar la mira) · el disparo sale solo al acabar el tiempo",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón · en tu turno súbete al botón del centro",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (chute fuerte)",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (placaje) · coger y entregar es automático",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón)",
        "WASD moverte · Espacio saltar · E o clic der.: lanzar · Shift o clic: acelerón (esquivar)",
        "Espacio (o clic): tirar · machaca lo más rápido que puedas",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón · espera tu turno en la cola",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (solo al huir)",
        "WASD moverte · Espacio saltar · Shift o clic: remate (con el balón alto)",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón fuerte)",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón)",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (placaje) · coger y dejar es automático",
        "Espacio (o clic): remar · al ritmo de la aguja, sin machacar",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón)",
        "WASD moverte · clic izq. o E: disparar · Shift o clic der.: acelerón · Espacio saltar",
        "WASD moverte · Espacio saltar · Shift o clic: acelerón",
    };

    /// <summary>Tips shown on the loading screen (one at random).</summary>
    public static readonly string[][] Tips =
    {
        new[] { "Agarra con las dos manos para levantar a un rival y lánzalo por la borda.", "Cuando el kraken golpea la cubierta, aléjate de los tentáculos.", "Colgado del borde puedes subir con Shift: ¡no te rindas!" },
        new[] { "Las piezas que custodian los monstruos valen la pena: no esperes a que caigan solas.", "Un compañero derribado se reanima manteniendo E cerca de él.", "Los lanzabombas avisan antes de lanzar: muévete en cuanto veas la sombra." },
        new[] { "Derrapa más tiempo para cambiar el color de las chispas: rosa es el turbo más fuerte.", "Los atajos ahorran mucho, pero alguno termina en caída.", "Acelera justo cuando se apaga la última luz para una salida perfecta." },
        new[] { "Apunta los códigos que veas: tu libreta los guarda.", "Si alguien te mira demasiado, usa el protector.", "En muerte súbita los códigos se leen desde más lejos." },
        new[] { "Nadie te dará la respuesta: observa toda la sala, también arriba y detrás de ti.", "Las pistas llegan solas con el tiempo; pedirlas antes cuesta 30 segundos.", "Habla con tu equipo: muchas salas necesitan que uno lea y otro actúe." },
        new[] { "Cerca del centro los rodillos pasan más despacio: es más fácil saltarlos.", "Cuando una losa se pone roja, sal de ella: va a caer a la lava.", "Si los dos rodillos llegan juntos, primero salta y luego agáchate." },
        new[] { "Mira el bloque de abajo antes de hacer clic: un fallo te marea.", "La piedra dura (azul oscura) necesita dos golpes de pico.", "El oro se rompe con cualquier herramienta." },
        new[] { "Entra en las casas: las piezas suelen estar detrás de los muebles.", "A los 55 s el radar marca con un haz de luz las piezas que te faltan.", "Si alguien lleva la pieza que te falta, ¡empújalo y se le caerá!" },
        new[] { "Toques cortos: mantener el ritmo es mejor que dar muchos golpes seguidos.", "Mira ya la siguiente torre antes de pasar la actual.", "Tras un choque tienes escudo un momento: aprovéchalo para colocarte." },
        new[] { "La línea de puntería muestra hacia dónde sale la bola: mira las paredes para rebotar.", "En el molino espera a que las aspas dejen el hueco libre.", "Si caes al agua sumas un golpe y vuelves a donde estabas.", "Cuando alguien mete la bola, ¡solo te queda un minuto!" },
        new[] { "Guarda el acelerón para escapar cuando la patata se te acerque.", "Las cajas del centro son buenas para dar vueltas y despistar.", "Al recibir la patata te quedas quieto un momento: quien te la pasó aprovechará para huir.", "Cuanto más roja y rápido hace tic-tac, más cerca está la explosión." },
        new[] { "Las gallinas huyen de ti: rodéalas para empujarlas hacia la puerta de tu corral.", "Mira los ojos: si brillan rojos un instante, es una gallina trampa.", "Si una trampa empieza a pitar en tu corral, cógela con E y tírala lejos… o al corral de otro.", "Un empujón a quien lleva una gallina se la hace soltar." },
        new[] { "Las medianas de césped son seguras: para ahí a mirar el siguiente tramo.", "Mira hacia dónde va cada carril antes de cruzar.", "Los camiones aceleran con el tiempo: ¡aprovecha el principio!", "El acelerón te saca de un apuro en el último segundo." },
        new[] { "Mira bien QUÉ sale antes de pulsar: la bota y la bomba quitan vidas.", "Pulsar antes del disparo te deja fuera de ese tiro.", "La piña dorada vale el doble.", "Tu tiempo de reacción se mide en tu propio ordenador: el lag no cuenta." },
        new[] { "Quedarte quieto es caer: la baldosa se rompe medio segundo después de pisarla.", "No bajes de piso demasiado pronto: arriba hay más sitio.", "Salta los huecos pequeños en vez de rodearlos.", "Si te persiguen, rompe el suelo delante de ellos." },
        new[] { "Pintar sobre el color de otro le quita una baldosa a él y te la da a ti.", "Los cubos salpican mucho: ve a por ellos en cuanto aparezcan.", "Un empujón deja al otro un momento quieto.", "Recorre zonas blancas: valen lo mismo y nadie las defiende." },
        new[] { "Si hay dos en la zona nadie suma: ¡échalo para quedarte solo!", "La zona cambia cada 20 s: mira el aviso y adelántate.", "Mantén la bomba pulsada: el arco y el círculo te enseñan dónde caerá.", "En las rampas no hay barandillas: un empujón allí es una caída segura." },
        new[] { "Di los colores en voz baja mientras los ves: se recuerdan mejor.", "No hace falta ir rápido: el tiempo solo cuenta para desempatar.", "Si todos fallan, nadie pierde vida y se repite la ronda.", "Agrupa las notas de tres en tres." },
        new[] { "Cuenta «mil uno, mil dos…» mientras el reloj está a la vista para coger el ritmo.", "Dar en el clavo (±0,05 s) vale un punto extra.", "Cada ronda el reloj se tapa antes.", "Si te pasas 4 segundos del objetivo, esa ronda no puntúa." },
        new[] { "Mira lo que viene en TU lado: si hay un bloque, cambia antes de llegar.", "Solo puedes cambiar tocando el suelo o el techo: no esperes al último momento.", "Si un bloque te frena, la cámara te alcanza: ¡cambia ya!", "Los agujeros del suelo se cruzan por el techo, y al revés." },
        new[] { "El punto rojo es donde apunta el francotirador: si está cerca, quédate a cubierto.", "Los muros bajos no te tapan del todo.", "Francotirador: espera a que salgan de la cobertura y dispara un poco por delante.", "Usa el acelerón para cruzar los huecos abiertos." },
        new[] { "Mira los 4 montones a la vez: casi siempre hay alguno donde va tu carta.", "El 13 y el 1 se tocan: un 1 va sobre un 13 y un 13 sobre un 1.", "Si una carta cabe en dos montones, elige el que deje sin jugada a los demás.", "Juega rápido: otro puede cambiar el montón antes que tú." },
        new[] { "Las franjas de color del suelo te dicen dónde está el hueco.", "Colócate en el centro del hueco y no te muevas.", "En las paredes dobles mira las dos franjas: hay que estar en el cruce.", "Un empujón te saca del hueco: ¡cuidado con los demás!" },
        new[] { "No saltes al final del borde: salta un pelín antes.", "En la barra giratoria espera a que pase y corre detrás de ella.", "Sobre las plataformas que se mueven, quédate quieto en el centro.", "Los péndulos pasan por el centro: cruza cuando se alejan." },
        new[] { "Ponte detrás de una columna: las balas no la atraviesan.", "Apunta adonde estaban los demás en la ronda anterior.", "Cambia de sitio cada ronda: los demás apuntarán a donde te vieron.", "Cuando la sala se encoge hay menos escondites." },
        new[] { "En tu turno corre al botón: si tardas, pierdes una vida.", "Las baldosas que parpadean en rojo van a caer: sal de ellas.", "Con lava, súbete a un bloque alto (salta).", "Si te toca explotar, aléjate de los demás… o acércate a ellos para empujarlos." },
    };

    public static string Tip(int game) => game >= 0 && game < Tips.Length ? Tips[game][Random.Range(0, Tips[game].Length)] : "";

    /// <summary>Selectable characters (shared pirate rigs).</summary>
    public static readonly string[] Characters = { "Anne", "Captain_Barbarossa", "Henry", "Mako", "Skeleton" };
    public static readonly string[] CharacterNames = { "Anne", "Barbarroja", "Henry", "Mako", "Huesitos" };
    public static string ModelName(int character) => Characters[Mathf.Abs(character) % Characters.Length];

    public static int FromScene(string scene)
    {
        for (int i = 0; i < All.Length; i++) if (All[i].Scene == scene) return i;
        return -1;
    }

    static readonly System.Collections.Generic.Dictionary<int, Texture2D> images = new System.Collections.Generic.Dictionary<int, Texture2D>();
    public static Texture2D Image(int game)
    {
        if (game < 0 || game >= All.Length) return null;
        if (!images.TryGetValue(game, out var tex) || tex == null)
        {
            tex = Resources.Load<Texture2D>("PartyCards/" + All[game].Image);
            images[game] = tex;
        }
        return tex;
    }
}
