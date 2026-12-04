using System;
namespace DJRussoFXHub;
public partial class MainWindow{
    private static void AddManualControls(Action<string,string,string> add){
        add("controls","sidechain-x", """
Profundidad de atenuación; aumenta para más ducking.|Profondeur d’atténuation ; augmentez pour plus de ducking.|Absenktiefe; für stärkeres Ducking erhöhen.
Mezcla seca/procesada en porcentaje; reduce para conservar nivel original.|Dosage sec/traité en pourcentage ; réduisez pour conserver le niveau original.|Dry/Wet in Prozent; senken, um Originalpegel zu erhalten.
Ciclos por segundo en modo libre; 2 Hz = dos ciclos/s. Adapta disparo al ritmo.|Cycles par seconde en mode libre ; 2 Hz = deux cycles/s. Adaptez le déclenchement au rythme.|Zyklen pro Sekunde frei; 2 Hz = zwei Zyklen/s. Trigger zum Beat wählen.
Recuperación en ms; valores altos suavizan cambios bruscos.|Retour en ms ; valeurs élevées adoucissent les variations brusques.|Erholung in ms; höhere Werte glätten abrupte Pegeländerungen.
Envolvente editable: puntos bajos atenúan más, altos restauran nivel. Deja espacio al bombo.|Enveloppe éditable : points bas atténuent, points hauts restaurent le niveau. Dégagez la grosse caisse.|Editierbare Hüllkurve: tiefe Punkte senken stärker, hohe stellen Pegel wieder her. Platz für Kick lassen.
Reducción de ganancia en dB, no volumen de salida.|Réduction de gain en dB, pas le niveau de sortie.|Gain-Reduktion in dB, nicht Ausgangslautheit.
Procesamiento, presets, disparo y monitorización.|Traitement, presets, déclenchement et monitoring.|Bearbeitung, Presets, Trigger und Monitoring.
Elige curva inicial, nombra y guarda ajustes.|Choisissez une courbe, nommez et enregistrez les réglages.|Startkurve wählen, Einstellungen benennen und speichern.
Restaura curva o gestiona preset; guarda antes de reiniciar.|Restaurez la courbe ou gérez le preset ; sauvegardez avant reset.|Kurve zurücksetzen oder User-Preset verwalten; vorher speichern.
Transfiere presets entre instalaciones en formato admitido.|Transférez les presets entre installations au format pris en charge.|Presets zwischen Installationen im unterstützten Format übertragen.
Compara con señal sin tratar.|Comparez au signal non traité.|Mit unbearbeitetem Signal vergleichen.
""");
        add("controls","reverse-fx", """
Importa archivo compatible; no requiere señal en directo del Mixer.|Importez un fichier compatible ; aucun signal live du Mixer requis.|Unterstützte Datei importieren; kein Live-Mixersignal nötig.
Selecciona fragmento automáticamente; escucha y ajusta bordes.|Sélection automatique d’un fragment ; écoutez et affinez les bords.|Fragment automatisch wählen; abhören und Grenzen anpassen.
Arrastra selección para moverla y bordes para recortar; lee inicio y fin debajo.|Déplacez la sélection et tirez ses bords ; lisez début et fin en dessous.|Auswahl verschieben, Ränder trimmen; Start und Ende unten ablesen.
Amplía región y localiza otra sección con vista general.|Agrandissez la région et trouvez une autre section avec la vue globale.|Bereich vergrößern, Übersicht zur Navigation nutzen.
Elige preset de procesamiento antes de generar clip.|Choisissez un preset avant de générer le clip.|Preset vor Clip-Erzeugung wählen.
Cantidad de reverb; aumenta para más espacio.|Dosage de réverbération ; augmentez pour plus d’espace.|Hallanteil; für räumlicheren Klang erhöhen.
Tamaño virtual; valores altos amplían la cola.|Taille virtuelle ; valeurs élevées donnent une queue plus ample.|Virtuelle Raumgröße; größere Werte ergeben räumlichere Fahnen.
Tono; baja si suena áspero.|Tonalité ; réduisez si agressif.|Klangfarbe; bei Härte senken.
Duración del ascenso invertido; ajusta a transición.|Durée de la montée inversée ; adaptez à la transition.|Dauer des Reverse-Anstiegs; an Übergang anpassen.
Nivel final; baja si los picos saturan.|Niveau final ; réduisez en cas de surcharge.|Endpegel; bei Übersteuerung senken.
Incluye voz original tras efecto; escucha ambos estados.|Inclut la voix originale après l’effet ; comparez les deux états.|Originalstimme nach Effekt einfügen; beide Zustände abhören.
Escucha/detén y arrastra el clip generado a Playlist.|Préécoutez/arrêtez puis glissez le clip généré dans la Playlist.|Vorschau starten/stoppen und Clip in Playlist ziehen.
""");
        add("controls","stutter-fx", """
Importa audio y selecciona fragmento automático; recorta si hace falta.|Importez l’audio et sélectionnez un fragment ; rognez si nécessaire.|Audio importieren und Fragment automatisch wählen; ggf. trimmen.
División rítmica (p. ej. 1/16); notas cortas generan repeticiones rápidas.|Division rythmique (ex. 1/16) ; notes courtes donnent des répétitions rapides.|Notenteilung (z. B. 1/16); kürzere Noten ergeben schnellere Wiederholungen.
Número de repeticiones; más repeticiones alargan patrón.|Nombre de répétitions ; plus de répétitions allongent le motif.|Wiederholungszahl; mehr verlängern das Muster.
Tempo manual o del host si se activa esa opción.|Tempo manuel ou de la STAN si l’option est active.|Manuelles oder Host-Tempo bei aktivierter Option.
Selecciona efecto o patrón disponible como inicio.|Choisissez un effet ou motif comme départ.|Effekt oder Muster als Ausgangspunkt wählen.
Mueve/recorta región, escucha y arrastra clip a Playlist.|Déplacez/rognez la région, préécoutez et glissez le clip dans la Playlist.|Bereich verschieben/trimmen, vorhören und Clip in Playlist ziehen.
Suaviza bordes; aumenta ligeramente si hay clics.|Lisse les bords ; augmentez légèrement en cas de clics.|Glättet Fragmentgrenzen; bei Klicks leicht erhöhen.
Controla paneo estéreo; escucha con auriculares y en mono.|Règle le panoramique stéréo ; écoutez au casque et en mono.|Stereo-Panning; mit Kopfhörern und in Mono abhören.
Añade duplicación modulada y densidad.|Ajoute doublage modulé et épaisseur.|Modulierte Dopplung und Dichte.
Añade coloración de fase cambiante.|Ajoute une coloration de phase balayée.|Wandernde Phasenfärbung.
Cantidad de reverb dedicada; usa poco para repeticiones claras.|Dosage de réverbération dédiée ; utilisez modérément pour des répétitions nettes.|Anteil des speziellen Halls; sparsam für klare Wiederholungen.
Nivel del clip generado antes de exportar.|Niveau du clip généré avant export.|Pegel des Clips vor Export.
Escucha fragmento procesado y detén preescucha.|Écoutez le fragment traité et arrêtez la préécoute.|Bearbeitetes Fragment vorhören und stoppen.
""");
        add("controls","reverb-x", """
Duración de cola en segundos; corta para claridad, larga para ambiente.|Durée de queue en secondes ; courte pour la clarté, longue pour l’ambiance.|Hallfahne in Sekunden; kurz für Klarheit, lang für Atmosphäre.
Intervalo entre ataque seco y reverb; aumenta para separar voz y cola.|Intervalle entre attaque sèche et réverbération ; augmentez pour séparer voix et queue.|Abstand Dry-Anschlag/Hall; für getrennte Stimme und Fahne erhöhen.
Tamaño virtual; cambia escala percibida de reflexiones.|Taille virtuelle ; modifie l’échelle perçue des réflexions.|Virtuelle Raumgröße; beeinflusst Reflexionsgröße.
Atenúa agudos; aumenta para decaimiento oscuro y suave.|Atténue les aigus ; augmentez pour une décroissance sombre et douce.|Dämpft Höhen; erhöhen für dunkleren, weicheren Ausklang.
Anchura estéreo; reduce si falla compatibilidad mono.|Largeur stéréo ; réduisez si la compatibilité mono souffre.|Stereobreite; bei Monoproblemen reduzieren.
Proporción wet/seca; en envío dedicado usa 100 % wet si conviene.|Dosage wet/sec ; sur un départ dédié, 100 % wet si souhaité.|Wet/Dry; dedizierten Send ggf. 100 % wet einstellen.
Atajos: espacio corto, sala grande, placa, espacio largo y ambiente.|Raccourcis : espace court, grande salle, plaque, espace long et texture atmosphérique.|Preset-Tasten: kurzer Raum, große Halle, Plate, langer Raum und Atmosphäre.
Visualización de cola/live; comprueba Freeze en tu versión antes de usarlo como efecto sonoro.|Affichage de queue/live ; vérifiez Freeze dans votre version avant de l’utiliser comme effet sonore.|Anzeige Hallfahne/Live; Freeze im Build vor klanglichem Einsatz prüfen.
Medidores estéreo; comprueba picos de entrada y salida por separado.|Vumètres stéréo ; vérifiez séparément crêtes d’entrée et sortie.|Stereoanzeigen; Eingangs- und Ausgangspeaks getrennt prüfen.
Compara dos ajustes, deshaz o restaura cambios recientes.|Comparez deux réglages, annulez ou rétablissez les modifications.|Zwei Einstellungen vergleichen, Änderungen rückgängig machen/wiederholen.
Busca presets, filtra biblioteca y navega; estrella para favoritos.|Recherchez les presets, filtrez et naviguez ; étoile pour favoris.|Presets suchen, filtern, navigieren; Stern für Favoriten.
Gestiona presets de usuario; exporta copia antes de borrar.|Gérez les presets utilisateur ; exportez une sauvegarde avant suppression.|User-Presets verwalten; vor Löschen Backup exportieren.
Compara entrada seca y resultado procesado.|Comparez entrée sèche et résultat traité.|Dry-Eingang und Ergebnis vergleichen.
""");
        add("controls","delay-x", """
Intervalo en ms en modo libre.|Intervalle en ms en mode libre.|Delay-Abstand in ms bei freiem Timing.
Cantidad realimentada; valores altos aumentan ecos y pueden acumular energía.|Quantité réinjectée ; valeurs élevées augmentent les échos et peuvent accumuler l’énergie.|Rückführung; höhere Werte erzeugen mehr Echos und können Energie aufbauen.
Balance seco/wet; bajo en insert o 100 % wet en envío.|Balance sec/wet ; faible en insert ou 100 % wet sur départ.|Dry/Wet; niedrig im Insert oder 100 % wet im Send.
Anchura estéreo de ecos; comprueba compatibilidad mono.|Largeur stéréo des échos ; vérifiez la compatibilité mono.|Stereobreite der Echos; Monokompatibilität prüfen.
Elimina graves del delay para evitar sonido turbio.|Retire les graves du delay pour éviter la confusion.|Entfernt Tiefen im Delay gegen Mumpf.
Atenúa agudos sobre frecuencia elegida; reduce brillo.|Atténue les aigus au-dessus de la fréquence choisie ; réduit la brillance.|Dämpft Höhen über gewählter Frequenz; reduziert Brillanz.
Reduce ecos mientras suena fuente; aparecen en pausas.|Réduit les échos pendant la source ; ils émergent dans les pauses.|Senkt Echos während des Quellsignals; in Pausen treten sie hervor.
Añade movimiento al tiempo o tono; comienza suave.|Ajoute du mouvement au timing ou à la couleur ; commencez doucement.|Bewegung in Timing/Klangfarbe; sanft beginnen.
Elige en menús estilo de enrutamiento y carácter tonal.|Choisissez dans les menus routage et caractère tonal.|Routing-Stil und Klangcharakter in Menüs wählen.
División musical y sync al host; Tap fija tiempo por pulsación si se admite.|Division musicale et sync STAN ; Tap règle le temps par frappes si applicable.|Notenteilung und Host-Sync; Tap setzt Zeit durch Tippen, falls unterstützt.
Freeze conserva contenido y Trails permite cola si se admite. Evita feedback descontrolado y escucha a nivel seguro.|Freeze retient le contenu et Trails laisse persister les queues si disponible. Évitez le feedback incontrôlé et écoutez à niveau sûr.|Freeze hält Delay-Inhalt, Trails erhält Fahnen, soweit verfügbar. Unkontrolliertes Feedback vermeiden und sicher abhören.
Visualiza tiempos de repetición y niveles estéreo de entrada/salida.|Visualisez timing des répétitions et niveaux stéréo entrée/sortie.|Echo-Timing und Stereo-Ein-/Ausgangspegel visualisieren.
Compara, copia A a B, deshaz y usa Lock para conservar ajustes indicados.|Comparez, copiez A vers B, annulez et utilisez Lock pour conserver les réglages indiqués.|Vergleichen, A nach B kopieren, rückgängig machen und Lock für angezeigte Einstellungen nutzen.
Selecciona, guarda/carga, restaura valores y compara original.|Sélectionnez, sauvegardez/chargez, réinitialisez et comparez à l’original.|Einstellungen wählen, speichern/laden, zurücksetzen und Original vergleichen.
""");
        add("controls","compressor-x", """
Nivel de inicio; umbral más bajo suele aumentar reducción.|Niveau de début ; seuil plus bas donne généralement plus de réduction.|Kompressionsschwelle; niedrigerer Threshold bedeutet meist mehr Reduktion.
Fuerza; 4:1 convierte idealmente 4 dB sobre umbral en 1 dB antes de Makeup.|Intensité ; 4:1 transforme idéalement 4 dB au-dessus du seuil en 1 dB avant Makeup.|Stärke; 4:1 ergibt idealerweise aus 4 dB über Schwelle 1 dB vor Makeup.
Velocidad de actuación; ataque lento conserva transitorio inicial.|Vitesse d’action ; attaque lente préserve le transitoire initial.|Ansprechgeschwindigkeit; langsamer Attack erhält Anschlag.
Recuperación; muy corta puede bombear, muy larga suprime notas siguientes.|Retour ; trop court peut pomper, trop long peut étouffer les notes suivantes.|Erholung; zu kurz kann pumpen, zu lang Folgetöne absenken.
Suavidad cerca del umbral; Knee grande hace transición más suave.|Douceur autour du seuil ; Knee élevé adoucit l’entrée en compression.|Übergangsweichheit an Schwelle; größeres Knee sorgt für sanfteres Einsetzen.
Compensa nivel reducido; compara a igual volumen.|Compense le niveau réduit ; comparez à niveau égal.|Gleicht reduzierten Pegel aus; bei gleicher Lautheit vergleichen.
Mezcla paralela; valores bajos conservan más transitorio sin comprimir.|Dosage parallèle ; valeurs basses préservent plus de transitoires non compressés.|Parallelmix; niedrigere Werte erhalten mehr unkomprimierte Transienten.
Cambia aporte de graves al detector; reduce bombeo por bombo/bajo.|Modifie la contribution des graves au détecteur ; réduit le pompage basse/grosse caisse.|Ändert Bassanteil am Detektor; kann Kick-/Bass-Pumpen reduzieren.
Método de detección, disparo y carácter; sidechain externo requiere enrutamiento del host.|Détection, déclenchement et caractère ; sidechain externe nécessite routage STAN.|Detektormodus, Triggerquelle und Charakter; externer Sidechain braucht Host-Routing.
Compensación y recuperación automáticas; compara con ajustes manuales.|Compensation et retour automatiques ; comparez aux réglages manuels.|Automatischer Pegelausgleich und Release; mit manuellen Einstellungen vergleichen.
Escucha detector; enlaza dinámica estéreo para reducir cambios de imagen.|Écoutez le détecteur ; liez la dynamique stéréo pour limiter les déplacements d’image.|Detektor abhören; Stereodynamik koppeln gegen Bildverschiebungen.
Curva entrada/salida, GR mide reducción y medidores niveles de canales.|Courbe entrée/sortie, GR mesure la réduction, vumètres indiquent niveaux des canaux.|Ein-/Ausgangskurve, GR zeigt Reduktion, Anzeigen Kanalpegel.
Opciones avanzadas; Lookahead anticipa picos y puede añadir latencia.|Options avancées ; Lookahead anticipe les crêtes et peut ajouter de la latence.|Erweiterte Optionen; Lookahead antizipiert Peaks und kann Latenz erzeugen.
Borra picos retenidos y compara sin compresión.|Effacez les crêtes mémorisées et comparez sans compression.|Peak-Holds löschen und ohne Kompression vergleichen.
Compara/copia/gestiona ajustes, deshaz y recupera presets; verifica parámetros retenidos por Lock.|Comparez/copiez/gérez les réglages, annulez et rappelez les presets ; vérifiez les paramètres conservés par Lock.|Einstellungen vergleichen/kopieren/verwalten, rückgängig machen, Presets laden; Lock-Parameter prüfen.
""");
        add("controls","eq-x", """
Elige y activa banda; bandas inactivas no procesan.|Choisissez et activez une bande ; les bandes inactives ne traitent rien.|Band wählen und aktivieren; inaktive Bänder bearbeiten nicht.
Frecuencia central o de corte según filtro.|Fréquence centrale ou de coupure selon filtre.|Mitten- oder Grenzfrequenz je Filtertyp.
Realce/recorte según filtro; positivo realza, negativo recorta.|Boost/coupe selon filtre ; positif amplifie, négatif atténue.|Anhebung/Absenkung je Filtertyp; positiv hebt an, negativ senkt ab.
Anchura o resonancia; Q alto suele estrechar campana.|Largeur ou résonance ; Q élevé resserre généralement une cloche.|Bandbreite oder Resonanz; höheres Q verengt meist Bell.
Ajuste final para margen e igualación de nivel.|Réglage final pour marge et égalisation de niveau.|Ausgangstrim für Headroom und Pegelabgleich.
Elige curva (Bell, etc.) y modo de canal disponible.|Choisissez courbe (Bell, etc.) et mode de canal disponible.|Kurve (z. B. Bell) und verfügbaren Kanalmodus wählen.
Ajustes avanzados de banda; dinámica para corrección dependiente de nivel, revisa disparo.|Réglages avancés de bande ; dynamique pour correction selon niveau, inspectez déclenchement.|Erweiterte Bandeinstellungen; dynamisch pegelabhängig korrigieren, Trigger prüfen.
Aísla banda para diagnóstico; Auto Gain facilita comparación. Desactiva solo al escuchar normal.|Isolez bande pour diagnostic ; Auto Gain facilite la comparaison. Désactivez solo en écoute normale.|Band zur Diagnose isolieren; Auto Gain erleichtert Vergleich. Solo für normale Wiedergabe aus.
Análisis entrada/salida, horizontal Hz y vertical dB. Compara tendencias, no cada pico.|Analyse entrée/sortie, horizontal Hz et vertical dB. Comparez les tendances, pas chaque pic.|Ein-/Ausgangsanalyse, horizontal Hz und vertikal dB. Trends statt jedes Peaks vergleichen.
Congela analizador; Bypass compara con fuente.|Figez l’analyseur ; Bypass compare à la source.|Analyzer einfrieren; Bypass vergleicht mit Quelle.
Busca y gestiona presets, revierte cambios y compara configuraciones.|Recherchez/gérez les presets, annulez et comparez configurations.|Presets suchen/verwalten, rückgängig machen und vergleichen.
""");
        add("controls","drive-x", """
Aumenta saturación y armónicos; exceso puede aplastar transitorios.|Augmente saturation et harmoniques ; excès peut écraser les transitoires.|Erhöht Sättigung und Obertöne; zu viel kann Transienten plätten.
Seis algoritmos; compara a igual volumen para oír diferencias de tono.|Six algorithmes ; comparez à niveau égal pour entendre les différences de timbre.|Sechs Algorithmen; bei gleichem Pegel Klangunterschiede vergleichen.
Visualiza coloración armónica; no sustituye escucha.|Visualise la coloration harmonique ; ne remplace pas l’écoute.|Visualisiert Obertonfärbung; ersetzt nicht das Hören.
Muestra frecuencias; revisa agudos añadidos y balance de graves.|Affiche les fréquences ; inspectez les aigus ajoutés et équilibre des graves.|Zeigt Frequenzen; zusätzliche Höhen und Bassbalance prüfen.
48 configuraciones iniciales; elige una suave antes de subir Drive.|48 configurations initiales ; choisissez un réglage doux avant d’augmenter Drive.|48 Startkonfigurationen; sanftes Preset vor mehr Drive wählen.
Ajusta ganancia antes/después para comparación y evitar saturación; usa mandos de nivel si existen.|Ajustez gain en amont/aval pour comparer et éviter la surcharge ; utilisez les commandes de niveau si présentes.|Vor-/nachgelagerten Gain für Vergleich und gegen Übersteuerung einstellen; vorhandene Pegelregler nutzen.
""");
        add("controls","stereo-x", """
Anchura estéreo; 100 % neutral. Ampliar puede perjudicar mono.|Largeur stéréo ; 100 % neutre. L’augmentation peut nuire au mono.|Stereobreite; 100 % neutral. Erhöhen kann Mono verschlechtern.
Peso izquierda/derecha; 0 % centrado.|Pondération gauche/droite ; 0 % centré.|Links/Rechts-Gewichtung; 0 % mittig.
Fija límite de graves y activa mono en graves si conviene.|Fixe limite des graves et active mono grave si souhaité.|Bassgrenze setzen und Mono-Bass bei Bedarf aktivieren.
Ajusta centro y diferencia por separado; evita realce lateral excesivo.|Réglez centre et différence séparément ; évitez les boosts latéraux excessifs.|Mitte und Differenz getrennt trimmen; übermäßige Seitenanhebung vermeiden.
Mezcla señal procesada y original.|Mélange signal traité et original.|Bearbeitetes und Originalsignal mischen.
Reproducción normal, invierte canales o aísla componentes; restaura Stereo tras inspección.|Lecture normale, inverse les canaux ou isole les composantes ; restaurez Stereo après inspection.|Normal, Kanäle tauschen oder Komponenten isolieren; danach Stereo wiederherstellen.
Escucha suma mono para detectar cancelación; Bypass compara.|Écoutez la somme mono pour détecter les annulations ; Bypass compare.|Monosumme auf Auslöschungen prüfen; Bypass vergleichen.
+1 canales alineados, cerca de 0 correlación débil, negativos posible cancelación mono.|+1 canaux alignés, près de 0 faible corrélation, négatif annulation mono possible.|+1 eng ausgerichtet, nahe 0 schwach korreliert, negativ mögliche Mono-Auslöschung.
Inspecciona distribución estéreo, frecuencias y niveles entrada/salida.|Inspectez répartition stéréo, fréquences et niveaux entrée/sortie.|Stereoverteilung, Frequenzen und Ein-/Ausgangspegel prüfen.
Accede a ajustes avanzados, compara y guarda configuraciones.|Accédez aux réglages avancés, comparez et stockez les configurations.|Erweiterte Einstellungen öffnen, Konfigurationen vergleichen und speichern.
Navega y busca presets y gestiona favoritos.|Parcourez et recherchez les presets, gérez les favoris.|Presets durchsuchen und Favoriten verwalten.
""");
        add("controls","auto-master-x", """
Ajusta entrada a la cadena; deja margen y evita clipping.|Réglez le signal entrant ; gardez de la marge et évitez l’écrêtage.|Eingang trimmen; Headroom lassen und Clipping vermeiden.
Equilibrio tonal grave/agudo; cambios pequeños en mezcla completa.|Équilibre tonal graves/aigus ; petites corrections sur un mix complet.|Bass-/Höhenbalance; kleine Änderungen im Gesamtmix.
Intensidad de compresión; revisa reducción y conserva dinámica.|Intensité de compression ; surveillez la réduction et préservez la dynamique.|Kompressionsstärke; Gain-Reduktion prüfen, Dynamik erhalten.
Techo de pico del limitador; verifica true peak exportado independientemente si se exige límite específico.|Plafond de crête du limiteur ; vérifiez indépendamment les true peaks exportés si un plafond précis est requis.|Peak-Ceiling des Limiters; exportierte True Peaks bei gefordertem Grenzwert unabhängig prüfen.
Mezcla procesada/seca y ajusta nivel final; verifica picos tras cambios.|Mélange traité/sec puis règle niveau final ; vérifiez les crêtes après modification.|Wet/Dry mischen, Endpegel trimmen; Peaks nach Änderung prüfen.
Objetivo RMS de análisis, no objetivo LUFS universal ni de streaming.|Objectif RMS d’analyse, pas une cible LUFS universelle ou streaming.|RMS-Analyseziel, kein allgemeines LUFS- oder Streaming-Ziel.
Inicia análisis en reproducción representativa, revisa progreso y resultado; Reset para reiniciar.|Lancez l’analyse sur lecture représentative, suivez progression et résultat ; Reset pour recommencer.|Analyse bei repräsentativer Wiedergabe starten, Fortschritt/Ergebnis prüfen; Reset für Neustart.
Abre masterización de referencia, carga/elimina pista similar.|Ouvrez mastering de référence, chargez/supprimez un titre similaire.|Referenzmastering öffnen, ähnlichen Titel laden/entfernen.
Fuerza de adaptación a referencia; no fuerces mezclas distintas a coincidir.|Intensité d’adaptation à la référence ; ne forcez pas des mixes différents à coïncider.|Stärke des Referenzabgleichs; unähnliche Mixe nicht zwangsweise angleichen.
Mide ambos slots según interfaz y compara a igual volumen.|Mesurez les deux slots selon interface et comparez à niveau égal.|Beide Slots nach Oberfläche messen und pegelgleich vergleichen.
Compara balance espectral antes y después.|Comparez équilibre spectral avant/après.|Spektralbalance vor/nach Bearbeitung vergleichen.
Sonoridad integrada, corto plazo e instantánea; evalúa escalas temporales distintas.|Sonie intégrée, court terme et momentanée ; évaluez plusieurs échelles temporelles.|Integrierte, kurzfristige und momentane Lautheit; verschiedene Zeitfenster bewerten.
Peak máximo de muestra, RMS energía media, dBTP true peak estimado, GR reducción del limitador/compresor.|Peak niveau maximal d’échantillon, RMS énergie moyenne, dBTP true peak estimé, GR atténuation limiteur/compresseur.|Peak maximaler Samplepegel, RMS mittlere Energie, dBTP geschätzter True Peak, GR Limiter-/Kompressorabsenkung.
Indicadores de dinámica, factor de cresta, correlación y clipping; interpreta con escucha.|Indicateurs de dynamique, facteur de crête, corrélation et écrêtage ; interprétez avec l’écoute.|Dynamik, Crest-Faktor, Korrelation und Clipping; zusammen mit Hören bewerten.
Elige y compara presets, revierte cambios y compara salida sin tratar a nivel similar.|Choisissez et comparez les presets, annulez et comparez la sortie non traitée à niveau similaire.|Presets wählen/vergleichen, rückgängig machen, unbearbeiteten Ausgang bei ähnlichem Pegel vergleichen.
""");
        add("controls","transient-x", """
Realza o suaviza golpe; positivo aumenta ataque, negativo lo suaviza.|Accentue ou adoucit l’impact ; positif accentue, négatif adoucit.|Betont oder mildert Anschlag; positiv verstärkt, negativ mildert.
Ajusta cuerpo o cola independientemente del golpe inicial.|Règle corps ou queue indépendamment de l’impact initial.|Körper/Ausklang unabhängig vom Anschlag einstellen.
Modelado extra de impacto; aumenta moderadamente para evitar picos excesivos.|Modelage supplémentaire de l’impact ; augmentez modérément pour éviter les crêtes excessives.|Zusätzliche Punch-Formung; moderat gegen übermäßige Peaks erhöhen.
Sensibilidad; sube si pierde golpes suaves, baja si detecta eventos no deseados.|Sensibilité ; augmentez si les impacts faibles sont manqués, réduisez les déclenchements indésirables.|Empfindlichkeit; bei verpassten leisen Transienten erhöhen, bei Fehltriggern senken.
Recuperación del detector; adapta al intervalo entre golpes.|Retour du détecteur ; adaptez à l’espacement des impacts.|Detektorerholung an Anschlagabstände anpassen.
Mezcla paralela original/procesada.|Dosage parallèle original/traité.|Parallelmix Original/bearbeitet.
Entrada afecta detección y margen; salida controla nivel final.|Entrée influence détection et marge ; sortie contrôle niveau final.|Eingang beeinflusst Detektion/Headroom; Ausgang regelt Endpegel.
Techo y soft clipping; usa con cuidado y verifica picos.|Plafond et soft clip ; utilisez prudemment et vérifiez les crêtes.|Ceiling und Soft Clip; vorsichtig nutzen, Ausgangspeaks prüfen.
Activa división de frecuencias y ajusta límites graves/medios y medios/agudos.|Activez séparation fréquentielle et réglez limites graves/médiums et médiums/aigus.|Frequenzteilung aktivieren und Bass/Mitten- sowie Mitten/Höhen-Grenzen einstellen.
Intensidad de modelado por banda.|Intensité du traitement par bande.|Bearbeitungsintensität je Band.
Método de detección y procesamiento de canal, incluido Mid/Side si existe.|Détection et traitement des canaux, y compris Mid/Side si disponible.|Detektormodus und Kanalbearbeitung, ggf. Mid/Side.
Escucha diferencia o señal de diagnóstico; restaura normal antes de exportar.|Écoutez la différence ou signal de diagnostic ; revenez à la normale avant export.|Differenz/Diagnosesignal hören; vor Export normale Wiedergabe herstellen.
Compensa o compara niveles; verifica de oído a igual volumen.|Compensez ou comparez les niveaux ; vérifiez à l’oreille à niveau égal.|Pegel kompensieren/vergleichen; pegelgleich nach Gehör prüfen.
Sobremuestreo; puede afectar CPU y latencia.|Suréchantillonnage ; peut affecter CPU et latence.|Oversampling; kann CPU-Last und Latenz erhöhen.
Compara ondas, ataques detectados y niveles.|Comparez formes d’onde, attaques détectées et niveaux.|Wellenformen, erkannte Anschläge und Pegel prüfen.
Congela pantalla o borra indicaciones de pico.|Figez l’affichage ou réinitialisez les indications de crête.|Anzeige einfrieren oder Peak-Anzeigen zurücksetzen.
Gestiona ajustes, compara versiones y revierte cambios.|Gérez les réglages, comparez les versions et annulez les modifications.|Einstellungen verwalten, Versionen vergleichen und Änderungen rückgängig machen.
""");
        add("controls","pitch-x", """
Tonalidad y escala si disponibles; objetivos erróneos corrigen mal.|Tonalité et gamme si disponibles ; mauvaises cibles entraînent une correction erronée.|Tonart/Skala falls verfügbar; falsche Zielnoten ergeben falsche Korrektur.
Analiza afinación de voz aislada; verifica notas antes de editar.|Analyse la hauteur d’une voix isolée ; vérifiez les notes avant édition.|Tonhöhe isolierter Stimme analysieren; Noten vor Bearbeitung prüfen.
Corrige notas individuales, no toda la pista de forma extrema.|Corrigez les notes individuelles plutôt que toute la piste excessivement.|Einzelne erkannte Noten statt extrem die ganze Spur korrigieren.
Si existe, regula cuánto y cuán rápido se acerca al objetivo; rápido puede sonar artificial.|Si disponible, règle amplitude et vitesse de correction ; rapide peut sonner artificiel.|Falls verfügbar Stärke und Geschwindigkeit zum Ziel regeln; schnell kann künstlich klingen.
Cambia timbre vocal; compara sin desplazar formantes para naturalidad.|Modifie le timbre ; comparez sans décaler les formants pour un rendu naturel.|Stimmtimbre ändern; für Natürlichkeit ohne Formantverschiebung vergleichen.
Voces adicionales afinadas; elige intervalos compatibles con acordes.|Voix supplémentaires transposées ; choisissez des intervalles compatibles avec les accords.|Zusätzliche transponierte Stimmen; Intervalle passend zu Akkorden wählen.
Usa curva detectada para localizar notas inestables y compara escuchando.|Utilisez la courbe détectée pour repérer les notes instables et comparez à l’écoute.|Tonhöhenverlauf für instabile Noten nutzen und hörend vergleichen.
""");
        add("controls","meter-x", """
Forma temporal de señal; picos planos o cuadrados repetidos pueden indicar clipping.|Forme temporelle ; crêtes plates ou carrées répétées peuvent indiquer l’écrêtage.|Signalform im Zeitbereich; flache oder wiederholt eckige Peaks können Clipping anzeigen.
Energía agrupada de graves, medios y agudos; compara a igual nivel.|Énergie groupée graves/médiums/aigus ; comparez à niveau égal.|Gruppierte Bass-/Mitten-/Höhenenergie; bei gleichem Abhörpegel vergleichen.
Distribución por frecuencia; inspecciona resonancias y extensión grave.|Distribution par fréquence ; inspectez résonances et extension des graves.|Frequenzverteilung; Resonanzen und Basserweiterung prüfen.
Energía frecuencial en el tiempo; zonas brillantes revelan actividad sostenida o cambiante.|Énergie fréquentielle dans le temps ; zones lumineuses révèlent activité soutenue ou changeante.|Frequenzenergie im Zeitverlauf; helle Bereiche zeigen anhaltende oder wechselnde Aktivität.
Lee unidad real; estimación dBFS/RMS no equivale necesariamente a LUFS normalizado.|Lisez l’unité réelle ; estimation dBFS/RMS n’équivaut pas nécessairement à LUFS normalisé.|Tatsächliche Einheit lesen; dBFS/RMS-Schätzung ist nicht zwingend normiertes LUFS.
Peak máximo de muestra; RMS energía media.|Peak maximum d’échantillon ; RMS énergie moyenne.|Peak maximaler Samplepegel; RMS mittlere Energie.
De -1 a +1; negativos pueden indicar cancelación mono.|De -1 à +1 ; valeurs négatives peuvent indiquer une annulation mono.|Von -1 bis +1; negativ kann Mono-Auslöschung anzeigen.
Distribución estéreo; señales estrechas y centradas suelen ser más mono.|Répartition stéréo ; signaux étroits et centrés généralement plus mono.|Stereoverteilung; schmale mittige Signale meist monoähnlicher.
Personaliza paneles y rendimiento; ocultar módulo no cambia audio.|Personnalisez panneaux et performances ; masquer un module ne change pas l’audio.|Module und Anzeigeleistung anpassen; Ausblenden ändert Audio nicht.
Captura reproducción Windows compatible, no necesariamente todos los ASIO exclusivos.|Capture lecture Windows compatible, pas forcément tous les flux ASIO exclusifs.|Erfasst unterstützte Windows-Wiedergabe, nicht zwingend alle exklusiven ASIO-Streams.
""");
    }
}
