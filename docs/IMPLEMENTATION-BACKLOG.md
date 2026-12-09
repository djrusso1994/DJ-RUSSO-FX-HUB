# Registro operativo — DJ RUSSO FX HUB / v0.8.50

Data di apertura: 6 dicembre 2026  
Ramo: `develop/v0.8.50-content-manager`  
Baseline stabile: `v0.8.49` Winter Update, approvata dopo TEST 39.  
Obiettivo di revisione: 2 gennaio 2027, non una scadenza obbligatoria di rilascio.

Questo documento è la checklist di riferimento per le prossime sessioni. La [roadmap generale](DEVELOPMENT-ROADMAP.md) descrive gli obiettivi; qui si registrano le singole attività. Una casella spuntata significa che l'attività descritta è stata effettivamente completata, non che una proposta è già implementata.

## P0 — Protezione della versione stabile e organizzazione

- [x] ST-01 — Pubblicare la Winter Update 0.8.49 come release stabile, senza diciture TEST nell'installer pubblico.
- [x] ST-02 — Conservare una baseline sorgente e il backup della suite; ramo backup/winter-0.8.49-2026-12-06.
- [x] ST-03 — Creare un ramo separato di sviluppo per 0.8.50 e registrare la roadmap.
- [ ] ST-04 — Prima di modificare il codice, predisporre workflow Windows dedicato al ramo di sviluppo, con artefatti TEST numerati e nessun job di pubblicazione stabile. Mantenere separati cataloghi, impostazioni/cache e installazioni di prova ove necessario.
- [ ] ST-05 — Verificare che un aggiornamento di prova non venga offerto agli utenti stabili e che non possa sovrascrivere accidentalmente la release pubblica.
- [ ] ST-06 — Mantenere un registro di test, commit, esiti e problemi; aggiornare le caselle dopo ogni verifica reale.

**Vincoli permanenti:** non cambiare inutilmente la grafica Neon Ghost, il Liquid Glass, le animazioni, le prestazioni o il player già approvati. Nessuna promozione su main senza autorizzazione esplicita di Giuseppe. Tenere la Winter Update pubblica indicativamente fino al 2 gennaio 2027; anticipare un rilascio solo per una necessità critica concordata. Non rimettere le anteprime stagionali di sviluppo nella Diagnostica pubblica.

**Regola tassativa di riposo (approvata da Giuseppe il 7 dicembre 2026):** sviluppo, modifiche, build e sessioni di lavoro DJ RUSSO FX HUB e prodotti della suite soltanto dal lunedì al venerdì, esclusi i giorni festivi nazionali italiani, secondo il calendario e il fuso Europe/Rome. Sabato, domenica e festivi sono riservati al riposo. Se Giuseppe propone di lavorare in un giorno di riposo, ricordargli l'accordo e rimandare l'attività al primo giorno lavorativo, senza iniziare modifiche o build. Per l'8 dicembre 2026 è già concordata un'unica eccezione: Giuseppe può soltanto provare ad avviare Vocal Remover X TEST 2.21, senza proseguire con lo sviluppo. Ripresa il 9 dicembre. Nessuna scadenza della roadmap giustifica sacrificare i giorni di riposo.

- [ ] ST-07 — Regola Single Instance concordata: una sola istanza HUB per sessione Windows, mutex e segnalazione all'istanza esistente per ripristino/attivazione; evitare download/installazioni duplicati. Estendere ai programmi standalone (Meter X, Vocal Remover X e successivi) ma non ai VST3. Verificare doppio avvio, finestra minimizzata, dialoghi modali, crash, rilascio del blocco e compatibilità con avvio da HUB. Vocal Remover X TEST 2.22 include una prima implementazione; verifica su Windows ancora richiesta.

- [ ] ST-08 — Branding approvato da Giuseppe il 9 dicembre 2026 per HUB v0.8.50: nome ufficiale **Evolution Update**; slogan esatto **New architecture. New possibilities.** Inserire entrambi nel README GitHub e nell'annuncio di rilascio del Notification Center (campanellina) interno all'HUB, con grafica Neon Ghost coerente e testo delle novità effettivamente collaudate. Mantenere lo slogan originale inglese anche nelle versioni localizzate. Preparare sul ramo di sviluppo, pubblicare solo dopo approvazione della release; non modificare l'attuale Winter Update stabile.

- [ ] ST-09 — Regola permanente di tracciabilità delle approvazioni (9 dicembre 2026): registrare nel backlog GitHub ogni decisione esplicitamente approvata da Giuseppe (funzionalità, grafica, UX, slogan, branding, standard tecnici, manuali, distribuzione e regole di sviluppo), con data, requisito univoco e criteri di verifica. Distinguere proposte, approvazioni, implementazioni, compilazioni riuscite, collaudi e rilasci; non segnare completato senza evidenza. Prima di ogni sessione di sviluppo consultare il backlog; prima di una release verificare tutti i requisiti approvati e riportare quelli ancora aperti. Conservare le decisioni precedenti, documentare esplicitamente eventuali sostituzioni approvate, rispettare la regola dei giorni lavorativi e non alterare il ramo stabile senza autorizzazione.

## P1 — Content Manager e cataloghi indipendenti

### Fondazione

- [ ] CM-01 — Definire uno schema JSON versionato per cataloghi: ID stabili, tipo contenuto, versione, lingua, descrizione, anteprima, URL, dimensione, SHA-256, compatibilità minima HUB, note di rilascio.
- [ ] CM-02 — Separare feed stabile e feed di sviluppo. Usare HTTPS e origini ufficiali autorizzate; fissare gli asset a versioni immutabili e definire una strategia di verifica dell'autenticità dei metadati.
- [ ] CM-03 — Caricare cataloghi in modo asincrono, con cache dell'ultima versione valida e funzionamento offline; gestire schema sconosciuto, errori di rete e dati incompleti.
- [ ] CM-04 — Interfaccia coerente Neon Ghost: sezioni, ricerca e filtri, anteprime, badge installato/aggiornamento disponibile, versioni, dimensioni e note.
- [ ] CM-05 — Download con avanzamento reale, velocità, ETA, annullamento, pulizia dei temporanei, controllo spazio e checksum, estrazione sicura e protezione da percorsi esterni.
- [ ] CM-06 — Registrare ricevute e versioni installate per evitare doppioni, consentire aggiornamenti individuali e mantenere il contenuto locale utilizzabile offline.
- [ ] CM-07 — Definire il flusso di pubblicazione di un contenuto senza ricompilare l'HUB; convalidare catalogo, asset e checksum prima di renderli disponibili.

- [ ] CM-08 — All'avvio verificare in modo asincrono e indipendente la versione HUB, aggiornamenti plugin, nuovi prodotti compatibili e variazioni dei cataloghi (Remix Pack, preset/espansioni SYNTH X e altri plugin, temi FL Studio, wallpaper, manuali e news). Non bloccare l'avvio; timeout, cache offline, retry controllato, confronto ID/versione, distinzione nuovo/aggiornato, notifiche non ripetitive e aggiornamento badge delle sezioni. Nessun download/installazione automatica di contenuti senza consenso; mantenere i controlli manuali e separare feed stabile/test.
- [ ] CM-09 — Predisporre flusso di pubblicazione semplificato per Giuseppe (script o workflow GitHub con istruzioni operative passo passo): caricare ZIP/asset e anteprima, compilare metadati per tipo di contenuto, generare dimensione e SHA-256, validare schema/compatibilità/link e pubblicare feed soltanto dopo approvazione. Testare aggiunta e aggiornamento di un contenuto senza ricompilare HUB; documentare rollback del catalogo. Non richiedere modifiche manuali al codice client per contenuti già supportati.

### Notification Center — campanella (approvato 6 dicembre 2026)

- [ ] NC-01 — Campanella vettoriale in alto a destra dell'HUB, con badge numerico delle notifiche non lette, glow Neon Ghost e leggero dondolio all'avvio o all'arrivo di nuove notifiche finché il pannello non viene aperto; riutilizzare le animazioni già approvate senza lag, con profili grafici rispettati.
- [ ] NC-02 — Pannello notifiche collegato al Content Manager e al controllo aggiornamenti HUB: news, nuovi prodotti compatibili, aggiornamenti plugin/standalone, Remix Pack, preset/espansioni, temi FL Studio, wallpaper, manuali, avvisi importanti e warning. Categorie Nuovi, Aggiornamenti, Importanti, Prodotti installati, Contenuti disponibili; nessuna notifica simulata in produzione.
- [ ] NC-03 — Stato letto/non letto persistente dopo riavvio, deduplicazione per ID/versione, aggiornamento contatore e apertura della sezione pertinente al clic; distinguere novità da aggiornamenti. Non riproporre come nuove notifiche già lette. Nessun download automatico senza consenso.
- [ ] NC-04 — Ereditare la lingua HUB (EN/IT/ES/FR/DE), nessun selettore lingua separato; mantenere layout adattivo, menu e scrollbar originali, popup/transizioni Neon Ghost; testare offline, riavvio, cambio lingua e nuovi contenuti senza aggiornare HUB.

### Contenuti

- [ ] CT-01 — FL Studio Themes: aggiungere catalogo remoto dei temi nuovi, inclusi quelli creati separatamente senza marchio DJ RUSSO; anteprima, download e aggiornamento indipendente. Conservare il tema Neon Ghost esistente, salvaguardare temi personali e cartella utente personalizzata, non attivare temi senza consenso.
- [ ] CT-01a — Inventariare e recuperare i file dei temi FL Studio già preparati/proposti: Purple Core, Red Reactor, Ice Circuit, Toxic Pulse, Sunset Drive, Amber Noir, Sakura Night e Carbon Zero; mantenere Neon Ghost. Le nuove varianti devono essere prive di logo/scritte DJ RUSSO. Verificare effettiva disponibilità dei file, compatibilità, anteprime e installazione prima di pubblicarle; i nomi elencati non attestano che tutti i pacchetti siano pronti.
- [ ] CT-01b — Organizzare i contenuti aggiuntivi nella sezione Bonus & Extras coerente con HUB, con accesso ai cataloghi temi, wallpaper, preset/espansioni e altri extra senza duplicare le sezioni già presenti.

- [ ] CT-02 — Wallpaper Collection: galleria remota, anteprime, risoluzione e peso; download singolo, inclusi wallpaper 4K. Non imporre il cambio di sfondo.
- [ ] CT-03 — Official Remix Packs: integrare/estendere il catalogo remoto già presente; aggiungere pack, cover, titoli, video e aggiornamenti senza nuovo installer. Conservare player YouTube separato e spostabile, selezione corretta, download ed estrazione, licenze e invio remix via email.
- [ ] CT-04 — Manuali HTML/PDF: risorse versionate per prodotto e lingua, accesso dall'icona libro e Documentation Center, loghi ufficiali, cache offline; completare manuali dettagliati e PDF senza dichiararli già disponibili. FX SHELL deve spiegare tutti e tre gli effetti; verificare controlli avanzati di DRIVE X e PITCH X.
- [ ] CT-04a — Automatizzare generazione, impacchettamento e registrazione dei manuali HTML per ogni plugin/standalone nuovo ed esistente, riutilizzando il template Neon Ghost approvato (logo ufficiale incorporato, indice navigabile, freccia torna in alto, guida dettagliata). EN predefinito e traduzioni IT/ES/PT ove supportate; includere tutte le lingue effettivamente supportate dal prodotto, senza confonderle con quelle HUB. Selezione automatica della lingua con fallback EN, accesso dall'icona libro, cache offline e aggiornamenti indipendenti via catalogo. Validare completezza delle traduzioni, loghi, link, risorse locali e corrispondenza alla versione prima del rilascio; bloccare pubblicazione di manuali incompleti.
- [ ] CT-05 — Preset Store: librerie gratuite per plugin supportati, anteprima/metadati dove utili, installazione separata dai preset personali.
- [ ] CT-06 — Expansion Manager: predisporre librerie/espansioni per SYNTH X e prodotti futuri; non scaricare componenti non compatibili.
- [ ] CT-07 — News Center: annunci e changelog dal catalogo, senza aggiornare l'eseguibile.

### Plugin Update Manager e Version Manager

- [ ] PU-01 — Distinguere versione installata, inclusa e disponibile online per ognuno degli 11 pacchetti attuali.
- [ ] PU-02 — Rilevare aggiornamenti dei plugin esistenti senza aggiornare l'HUB; mostrare note, compatibilità e chiedere conferma.
- [ ] PU-03 — Download verificato e staging; bloccare la sostituzione con DAW aperta, gestire permessi/UAC e usare sostituzione sicura e verifica finale.
- [ ] PU-04 — Backup della versione precedente e ricevute; rollback/ripristino dopo errori o su scelta dell'utente; archivio di versioni realmente verificate. Non sovrascrivere plugin esterni o modificati senza gestione del conflitto.
- [ ] PU-05 — Preservare ID VST3, ID parametri, automazioni, stato e compatibilità di progetti FL Studio/preset. Nessuna migrazione distruttiva.
- [ ] PU-06 — Testare aggiornamento di un plugin esistente mantenendo invariata la versione HUB; provare anche installazione da zero, errore checksum, annullamento, file bloccato e ripristino.
- [ ] PU-07 — Valutare registrazione dinamica di nuovi prodotti compatibili dal catalogo. Non promettere installazione senza update HUB se servono nuove dipendenze, nuovi tipi di pacchetto o nuove funzionalità client.

## P1 — Product Template / Unified Design System (approvato da Giuseppe)

Standard permanente per tutti i futuri VST3, standalone EXE e nuove finestre, tab e utility HUB (incluso Analyzer). La baseline grafica è la Winter Update approvata e i plugin già collaudati: riutilizzare i componenti effettivi, non ridisegnarli per ogni prodotto.

- [ ] DS-01 — Inventariare componenti, risorse, font, colori, geometrie, spessori, tempi/curve di animazione e impostazioni dei prodotti approvati; identificare riferimenti e differenze reali tra WPF e JUCE.
- [ ] DS-02 — Estrarre librerie riutilizzabili WPF e JUCE con specifica condivisa e versionata. Conservare scrollbar personalizzate (solo dove necessarie), menu, popup, tooltip, pulsanti, progress bar, icone vettoriali, hover, transizioni, Neon Ghost, Particular e Liquid Glass.
- [ ] DS-03 — Riprodurre le animazioni a saltello già approvate, soprattutto all'apertura delle impostazioni dei plugin e alla selezione delle schede, con trasparenze e sfocature coerenti. Consentire adattamento di intensità/layout senza alterare identità, leggibilità o prestazioni.
- [ ] DS-04 — Predisporre template VST3/JUCE e standalone EXE secondo tecnologia appropriata, con impostazioni, font, supporto 4K/DPI, localizzazione EN predefinito/IT/ES/PT e controlli comuni. Conservare le cinque lingue HUB già registrate (QA-02).
- [ ] DS-05 — Predisporre registrazione prodotto e asset: logo ufficiale per HUB/impostazioni/manuali, icona vettoriale unica per tutte le operazioni HUB, .ico soltanto per gli eseguibili Windows che ne necessitano; non imporlo ai VST3 puri.
- [ ] DS-06 — Integrare pipeline di manuali HTML localizzati, packaging, versioni, checksum, catalogo, installazione/rilevamento/aggiornamento/disinstallazione; usare CT-04a e PU-01..07, senza duplicare i sistemi.
- [ ] DS-07 — Creare galleria di riferimento e controlli di build/rilascio per asset, traduzioni e manuali; test visivi e manuali delle animazioni, DPI, accessibilità, carico CPU/GPU, profilo Eco e stabilità audio. Non dichiarare verificati test non eseguiti.
- [ ] DS-09 — Standard condiviso dei controlli non disponibili: sfondo, bordi, testo e icone grigi, stato realmente disabilitato, niente hover, bounce, Particular o Liquid Glass su quel controllo; riattivazione coerente con lo stile. Applicarlo a HUB, utility e futuri prodotti, senza cambiare arbitrariamente i default grafici degli altri programmi.

- [ ] DS-08 — Applicare lo standard a VOCAL REMOVER X come primo nuovo prodotto; per ogni successivo concentrare lo sviluppo su motore DSP/AI, funzioni specifiche, logo e layout. Aggiornare le librerie condivise in modo versionato e testare/ricompilare i prodotti interessati; non modificare automaticamente quelli già installati.

Nessuna modifica alla Winter Update pubblica; nessun merge/promozione su main senza approvazione. Le attività DS restano aperte fino a implementazione e verifica reale.

## P1 — Sviluppo audio in parallelo

### VOCAL REMOVER X (strumento n.14, prossimo)

- [ ] VR-01 — Definire motore di separazione AI locale, modello preaddestrato e licenze di distribuzione di codice/pesi. Verificare qualità su materiale reale.
- [ ] VR-02 — Separazione voce/base; valutare modalità quattro stem (voce, batteria, basso, altri strumenti).
- [ ] VR-03 — Importazione WAV, MP3 e FLAC; analisi non bloccante, gestione errori e annullamento.
- [ ] VR-04 — CPU e accelerazione NVIDIA ove supportata, fallback CPU; misurare RAM/VRAM, tempi e qualità su PC differenti.
- [ ] VR-05 — Player, waveform separate, volume individuale e MIX, confronto originale/risultato. Solo/Mute rimossi dalla UI su richiesta di Giuseppe nel TEST 2.21; verificare il risultato.
- [ ] VR-06 — Avanzamento percentuale, ETA e stato finale; esportazione WAV delle tracce e drag & drop in FL Studio ove compatibile.
- [ ] VR-07 — Logo ufficiale, grafica Neon Ghost coerente, icone uniche, animazioni fluide, impostazioni, localizzazione EN predefinito.
- [ ] VR-07a — Integrare il logo ufficiale approvato di VOCAL REMOVER X nelle schede HUB, impostazioni e manuali; simbolo vettoriale approvato (onda che si divide in due) in tutte le operazioni HUB, installazione/aggiornamento/disinstallazione/rilevamento/popup, con stesse dimensioni, animazioni e hover degli altri prodotti; preparare icona Windows .ico dedicata e leggibile.
- [ ] VR-08 — Standalone locale come base; decidere VST3 dopo verifica della fattibilità tecnica e dei limiti del tempo reale. Nessuna promessa di separazione AI in tempo reale prima dei test.
- [ ] VR-09 — Test audio e host, manuali, build/pacchetto verificati, integrazione catalogo di sviluppo, backup e approvazione.
- [ ] VR-10 — Distribuire un unico pacchetto completo VOCAL REMOVER X indipendente dall'installer HUB, con selezione automatica CPU/NVIDIA compatibile e senza installazione manuale di Python. Il TEST 2.2 unifica la build su CUDA con supporto CPU; verificare entrambi i percorsi e peso reale. AMD/Intel GPU e ONNX restano eventuali evoluzioni, non funzioni già disponibili.
- [ ] VR-11 — Scheda HUB con logo e pulsante dedicato «Download» (EN predefinito; localizzato nelle lingue HUB), non «Scarica separatamente», usando esattamente il controllo e la barra di avanzamento download Neon Ghost già collaudati nell'HUB (percentuale reale, animazioni, velocità/ETA dove già supportate); mostrare dimensione, versione, stato download e spazio richiesto; non includere il runtime AI nel payload HUB né in Installa tutto automaticamente. Dopo approvazione usare URL permanente ufficiale e SHA-256 nel catalogo remoto, con conferma, download diretto dentro HUB, verifica, annullamento e installazione separata dal payload HUB; evitare rinvio al browser come flusso ordinario. Non puntare agli Artifacts temporanei in produzione. GitHub Releases impone asset singoli inferiori a 2 GiB: se necessario scegliere hosting ufficiale alternativo per ZIP unico o installer unico che recupera componenti verificati automaticamente. Lasciare Coming Soon fino alla disponibilità reale e approvata.

- [ ] VR-12 — Aggiornamenti modulari: separare versione APP (EXE, risorse, script leggeri e dipendenze specifiche), versione ENGINE (Python/Torch/CUDA/Demucs), versione MODEL (pesi) e modulo MIDI eventuale. Prima installazione scarica solo componenti mancanti; per utenti con pacchetto completo da circa 4 GB verificare e riutilizzare engine/model-cache esistenti, anche migrando la vecchia struttura senza riscaricarla. Scaricare solo componenti con versione/hash incompatibili o mancanti, non il pacchetto completo per un fix grafico. APP UPDATE già previsto nel ramo sperimentale; integrazione HUB ancora da implementare.
- [ ] VR-13 — Catalogo remoto v0.8.50: manifest per prodotto con versioni, dipendenze minime/massime, dimensioni, URL ufficiali, SHA-256, percorsi relativi e compatibilità client. Installazione/aggiornamento indipendente dall'HUB; notifiche per prodotto, barra Neon Ghost originale, verifica spazio/hash, staging, backup/rollback atomico dell'app e conservazione dati/engine/modelli. Niente download AI automatico per modifiche solo UI. Reinstallazione completa solo su richiesta o se indispensabile. Version Manager deve poter ripristinare app compatibile senza toccare il runtime. Test aggiornamento da 2.4/2.5/2.6 e installazione pulita; nessuna modifica a main.
- [ ] VR-14 — Export selezionabile WAV, MP3 320 kbps, FLAC e MIDI; preparazione asincrona e cache, salvataggio/drag&drop singolo o multiplo nel formato scelto, originali WAV immutati. MIDI per voce/basso/melodia, distinguere trascrizione monofonica beta da polifonia AI effettiva; eventuale modulo AI aggiuntivo scaricato autonomamente, senza sostituire Demucs. Test FL Studio, tooltip EN/IT/ES/PT e icone vettoriali coerenti.

- [ ] VR-15 — Manuale HTML ufficiale VOCAL REMOVER X: EN predefinito + IT/ES/PT, logo ufficiale, template Neon Ghost condiviso, indice e freccia torna in alto. Documentare installazione iniziale e aggiornamenti APP, CPU/CUDA, modalità 2/4 stem, player e MIX, waveform e zoom/seek, cronologia, export WAV/MP3/FLAC/MIDI, anteprima MIDI con sintetizzatore locale e quantizzazione, tempi e progressi, Analyzer, impostazioni Ultra/Glass 100%/Particular 40%, popup uscita e Cestino, risoluzione problemi e limiti reali dell'AI. Includere istruzioni per FL Studio, distinguere standalone da VST3, chiarire che MIDI e BPM/tonalità sono stime e la batteria usa rilevamento euristico. Validare contro la versione finale collaudata, distribuire offline e via catalogo aggiornabile e aggiungere icona libro alla scheda HUB.
- [ ] VR-16 — Collaudo finale del TEST 2.21 v0.1.25 e successive correzioni: resize/DPI, storico 300–450 DIP, pulsanti disabilitati grigi, rimozione Solo/Mute, quantizzazione nel popup, audio e drag&drop in FL Studio, particelle continue, CPU/CUDA, uscita con conservazione oppure Cestino oppure chiusura diretta. Non eliminare file originali o esportati altrove. Solo dopo approvazione rimuovere diciture TEST, definire versione pubblica e pacchetto ufficiale; integrare scheda, logo, icona, manuale e download nel ramo HUB 0.8.50.
- [ ] VR-17 — Verifica integrata prima del rilascio HUB: una sola azione Download per VOCAL REMOVER X, rilevamento automatico e riuso motori già presenti, aggiornamento APP senza riscaricare 4 GB, verifica integrità, avvio/disinstallazione sicuri e rollback. Catalogo e manifest separati per app/engine/modelli/MIDI. Nessun aggiornamento HUB necessario per nuove versioni compatibili del programma dopo l'introduzione dell'infrastruttura.

- [ ] VR-18 — Percorso di installazione concordato: `%LOCALAPPDATA%\DJRusso\FXHub\VocalRemoverX`, coerente con Meter X (`%LOCALAPPDATA%\DJRusso\FXHub\MeterX`, verificato nel codice HUB). Conservare EXE e cartelle engine, model-cache, midi-engine, export-tools e manuali nel layout compatibile con il runtime. Aggiungere nelle impostazioni HUB un percorso alternativo facoltativo per Vocal Remover X (anche su altro disco), con verifica spazio disponibile, permessi, validità e salvataggio del percorso. Un unico pulsante Download scarica da GitHub gli asset versionati inferiori a 2 GiB, verifica SHA-256, ricompone eventuali parti ed estrae e installa automaticamente; Avvia usa l'EXE nel percorso effettivo con working directory corretta. Registrare la posizione per rilevamento, aggiornamenti modulari, backup/ripristino e disinstallazione. Se esiste già un'installazione compatibile, consentire di individuarla e riusarla senza riscaricare il motore; eventuale spostamento solo con consenso, verifica e rollback, senza duplicare 4 GB inutilmente. Proteggere output audio, preset e file personali; non rimuovere cartelle arbitrarie. Testare percorso predefinito e personalizzato, installazione interrotta, avvio e aggiornamento APP senza riscaricare il runtime. Nessuna modifica alla Winter Update stabile.

- [ ] VR-19 — Pannello laterale prodotto approvato da Giuseppe: quando si seleziona VOCAL REMOVER X, riutilizzare il pannello dettagli esistente dell'HUB, con banner/logo ufficiale (non il logo indicativo della simulazione), descrizione, versione, stato, icona libro, Download unico oppure Avvia e Disinstalla, ed eventuale Aggiorna. Sezione espandibile Componenti: applicazione, AI Engine, AI Models, MIDI Engine, Export Tools, documentazione; mostrare versione, dimensione e stato effettivo di ciascuno, distinguendo installato/mancante/aggiornabile/danneggiato. Percorso effettivo di installazione, accesso alla configurazione del percorso, verifica integrità e Version Manager. Riparare/aggiornare solo i componenti necessari, con conferma e verifica. Riutilizzare esattamente layout, font, spaziature, icone vettoriali, scrollbar dove necessaria, pulsanti e progress bar, animazioni a saltello, Liquid Glass, Particular e Neon Ghost già collaudati nell'HUB; controlli non disponibili grigi. Nessuna finestra o skin separata derivata dalla simulazione. Localizzare nelle cinque lingue HUB, verificare DPI, resize e prestazioni. Rendere il modello riutilizzabile per futuri standalone con dipendenze modulari. Collaudare i tre stati mostrati nella simulazione (non installato, installato, aggiornamento) e gli errori reali prima del rilascio.

- [ ] VR-20 — Collaudo TEST 2.22 v0.1.26: storico compatto con icona adiacente; slider volume stem non tagliati; verifica stati attivi/disabilitati (grigio), compresi Importa audio, esportazione e annullamento; accesso alla cartella di elaborazione appena creata; avanzamento taskbar Windows durante separazione, conversione e quantizzazione MIDI; Single Instance (ST-07). Sorgenti aggiornati, compilazione e prova runtime da verificare prima del rilascio.

- [ ] VR-22 — Branding di presentazione VOCAL REMOVER X approvato il 9 dicembre 2026: slogan **Separate. Convert. Create.**; sottotitolo descrittivo **AI STEM SEPARATION & MIDI EXTRACTION**; messaggio **100% Free · 100% Local**. Inserire nel README GitHub e nella scheda/annuncio di lancio quando il prodotto sarà effettivamente collaudato e pubblicato nell'HUB. Evidenziare separazione 2/4 stem, conversione MIDI, anteprima piano roll, quantizzazione, drag & drop, export WAV/MP3/FLAC/MIDI e CPU/CUDA, solo in base alle funzionalità validate. Non affermare unicità assoluta sul mercato. Non cambiare logo ufficiale già approvato né README pubblico Winter Update prima del rilascio.

- [ ] VR-23 — Approvato 9 dicembre 2026: Analyzer in modalità manuale Registra Lag deve nascondersi e lasciare Vocal Remover X interamente utilizzabile, ricomparire con il report dopo 60 secondi o stop anticipato riaprendo dalle impostazioni. Solo TEST AUTO rimane in primo piano e blocca interazioni, ferma l'audio e ripristina lo stato al termine. TEST2.25 v0.1.29: modifica sorgenti commit bd66e18eb0517d777127151aef2de8c8349fc654, build e comportamento Windows da verificare. Applicare medesima regola agli Analyzer futuri/HUB.
- [ ] VR-24 — Report PC lavoro TEST2.24 (9 dicembre, 08:04/08:05): automatico 13/13, Ultra effetti UI p95 7,9 ms, maximized cursor 8,8 ms; resize p95 146,7 ms/max 359,4 ms; zoom callback p95 63 ms, fullscreen Ultra 58,3 ms, fullscreen Eco 98,4 ms; manuale UI p95 25,5 ms/max 724,8 ms, callback p95 34,7 ms, CPU 16,5%, waveform raster background p95 9,2 ms, geometry UI p95 0,2 ms. Manuale Particular 100%, Glass ~98,6%, quindi non è direttamente confrontabile col test auto Ultra 100/40. Priorità: investigare rendering/composizione e layout durante resize/zoom anche in Eco, senza sacrificare grafica; nuove misurazioni manuali con 100/40 dopo correzione VR-23, nessuna conclusione definitiva sulla causa. Non confondere callback WPF con FPS fisici.

- [ ] VR-25 — Approvato 9 dicembre 2026: al termine di Registra Lag mostrare notifica Neon Ghost persistente nella finestra principale, non modale, con titolo localizzato, pulsante Apri report che riapre direttamente l'Analyzer e consente Esporta ZIP, chiusura X che non cancella il report, accesso alternativo dalle impostazioni. Distinguere termine anticipato ed errore; non forzare la riapertura dell'Analyzer durante il lavoro. TEST2.26 v0.1.30 commit b68d441932bb8919c1e6a937484d59dd263031e5; verifica runtime ancora necessaria. Estendere lo standard all'HUB. Report manuale 08:12 (Glass 100, Particular circa 39,5): durata 60,1 s, UI p95 28,9 ms/max 1166,6 ms, callback p95 30,6 ms, CPU media 15,6%, raster background p95 9,1 ms. Investigare stalli occasionali senza conclusioni premature.

- [ ] VR-26 — Video PC lavoro del 9 dicembre 2026 ore 08:18, durata 17,1 s: tra ~2–9 s, massimizzazione/ripristino con contenuto transitoriamente tagliato e ridisegno non uniforme; ~10–16 s, zoom waveform con variazione visibile di luminosità/densità prima dell'assestamento. Nel sorgente WaveDisplay TEST2.24–2.26 il fallback vettoriale usa max 320 barre in interazione, poi max 1600 e bitmap separata; l'invalidazione azzera le bitmap. Verificare che tale passaggio contribuisca alla discontinuità visiva; non assumere che spieghi tutti gli stalli. Obiettivo: densità/colore coerenti, riuso cache ove corretto, transizione maximize/restore senza contenuto ritagliato, meno ridisegni e layout inutili; mantenere qualità grafica, effetti e accuratezza zoom. Collaudo con video e nuovi report su PC lavoro e Titan.

- [ ] VR-27 — TEST2.27 v0.1.31 (commit 19c4de344684b1a6c48a85dfdaef685a31969239): esperimento rendering vettoriale unico waveform, stessa densità piena max 1600 e spessore durante zoom/riposo/resize, geometria congelata riutilizzata finché viewport e dimensioni restano uguali; eliminare alternanza bitmap/vettore e raster upload. Ridurre assegnazioni di layout identiche; pausa transitoria effetti durante maximize/restore, ripresa dopo 180 ms senza modificare preferenze. Report TEST2.26 PC lavoro 08:24: 60,2 s, UI p95 42,1 ms/max 800,4 ms, render callback p95 27,7 ms, CPU 9,5%, geometry UI p95 0,3 ms, raster background p95 9,5 ms, Ultra Glass100/Particular39,55; 48 eventi zoom e 8 resize layout, WPF tier 2. Ipotesi da testare, non prova del collo di bottiglia. Confrontare TEST2.27 con TEST2.26 a impostazioni e brano uguali, auto 13 scenari e manuale 60s, più verifica visiva zoom/resize e riproduzione/stem. Se il rendering vettoriale peggiora gli stalli, rivalutare cache/renderer; nessuna promozione senza test Windows e approvazione.

- [ ] VR-28 — TEST2.27 respinto da Giuseppe il 9 dicembre 2026 per regressione evidente. Report automatico 08:30: 13/13, 65,6 s; resize UI p95 692,3 ms contro 146,7 ms TEST2.24, render callback p95 385,3 ms contro 173,5 ms; zoom fullscreen Ultra picco UI 1828,1 ms contro 201,9 ms. CPU circa 25–27% su 4 CPU logiche in quasi tutti gli scenari con waveform; non dimostra da sola la causa. TEST2.28 v0.1.32 commit 85e8d2bb6450ad82eb750aecef47643bd61d9ddb ripristina esattamente WaveDisplay.cs, NativeWindow.cs e MainWindow.xaml.cs del TEST2.26, preservando la notifica manuale e le altre correzioni precedenti. Nessuna nuova ottimizzazione in questa build, solo rollback sperimentale; verificare build e runtime. Prossimo esperimento: separare il costo di composizione/render WPF da geometria e layout, confrontare bitmap persistente e cache viewport, una sola modifica per test; non ridurre qualità/effetti permanenti e non promuovere regressioni.

- [ ] VR-29 — Analyzer potenziato richiesto 9 dicembre 2026: TEST2.29 v0.1.33 commit ec177c560933901fcf838a7dd6f429a0e7198087, baseline renderer TEST2.28 preservata (solo strumentazione). 19 scenari automatici: 13 precedenti + Eco resize senza/con waveform, Ultra resize senza waveform, Ultra maximize/restore, Eco maximize/restore senza waveform, Ultra fullscreen a riposo. ZIP mantiene report/results/manual/gpu e aggiunge diagnostics.json schema 2 con timestamp monotoni, latenze UI enqueue/execute, callback WPF, timeline eventi/durate, stati, CPU del thread UI e top cinque thread nativi campionati ogni secondo in background, memoria/allocazioni/GC, handle/thread count, 12 peggiori latenze. Non confondere campionamento con stack trace o causa dimostrata; GPU può non essere disponibile; misurare overhead e confrontare solo scenari equivalenti. Mantenere registrazione manuale 60s senza sovrapposizione, notifica e privacy, nessun invio automatico. Applicare approccio all'HUB dopo collaudo; non dichiarare completato senza build e prove su Windows.

### SYNTH X (strumento n.15, dopo Vocal Remover)

- [ ] SY-01 — Logo definitivo coerente e originale; definire motore sonoro proprietario/indipendente, senza riprodurre librerie Nexus protette.
- [ ] SY-02 — Motore efficiente, polifonia, gestione voci, MIDI/automazioni, filtri, inviluppi e modulazione.
- [ ] SY-03 — Browser preset con categorie e navigazione, obiettivo oltre 100 preset originali; salvataggio preset utente.
- [ ] SY-04 — Waveform, meter, monitor/storico intonazione e scala attiva dove pertinenti al motore; separare le tab e usare icone vettoriali coerenti.
- [ ] SY-05 — Supporto a espansioni versionate; compatibilità dei progetti e dei preset dopo aggiornamento.
- [ ] SY-06 — Test CPU, stabilità e FL Studio; traduzioni, manuali, installer/pacchetto e integrazione HUB.

## P2 — Espansione a 20 strumenti

| ID | Plugin | Obiettivo |
|---|---|---|
| FX-16 | LIMITER X | True Peak, lookahead, ceiling e monitoraggio LUFS |
| FX-17 | DE-ESSER X | Riduzione intelligente delle sibilanti, banda selettiva e ascolto |
| FX-18 | CLIPPER X | Soft/hard clipping, oversampling e controllo dei picchi |
| FX-19 | MULTIBAND X | Dinamica multibanda, crossover regolabili e analisi |
| FX-20 | MODULATION X | Chorus, Flanger, Phaser, Tremolo, Vibrato e sincronizzazione BPM |

Tutti da progettare e testare, non disponibili ora. Priorità consigliata per l'espansione: LIMITER X e CLIPPER X; la sequenza finale si decide dopo SYNTH X.

## P3 — Espansione a 30 strumenti (approvata)

Obiettivo a lungo termine, oltre il traguardo dei 20. Questi dieci prodotti non sono requisiti per pubblicare la v0.8.50. Numerazione di catalogo indicativa, non ordine obbligatorio di rilascio.

- [ ] FX-21 — **DENOISE X** (Restauro audio): Riduzione rumore di fondo e fruscii, profilo rumore e controllo intensità; valutare DSP/AI e preservazione dei transienti.
- [ ] FX-22 — **GATE X** (Dinamica): Noise gate ed expander, threshold, hysteresis, attack/hold/release e sidechain filter.
- [ ] FX-23 — **GLITCH X** (Effetti creativi): Sequencer ritmico, bitcrusher, tape stop e glitch sincronizzati al BPM; distinguersi da Reverse FX e Stutter FX.
- [ ] FX-24 — **KICK X** (Strumento EDM): Generazione kick con inviluppi di pitch e ampiezza, layer, saturazione, preset ed export; suoni originali.
- [ ] FX-25 — **FILTER X** (Effetti creativi): Filtri multimodo, LFO, curve editabili, sync BPM e automazioni; distinto dall'EQ correttivo.
- [ ] FX-26 — **EXCITER X** (Mix/mastering): Arricchimento armonico selettivo, controllo bande, mix e compensazione del livello; distinto da DRIVE X.
- [ ] FX-27 — **SAMPLER X** (Strumento): Importazione campioni, mapping, slicing, loop e modulazione; gestione librerie originali/licenziate.
- [ ] FX-28 — **MORPH X** (Sound design): Fusione/trasformazione tra suoni, valutando interpolazione spettrale e latenza; fattibilità da validare.
- [ ] FX-29 — **REFERENCE X** (Analisi mix): Confronto A/B con tracce di riferimento, level matching, spectrum e loudness; focalizzato sul confronto, non mastering automatico.
- [ ] FX-30 — **VOCAL CHAIN X** (Trattamento vocale): Catena integrata EQ, compressione, de-esser, saturazione, riverbero e delay; moduli bypassabili e preset originali.

Priorità suggerita dopo i primi 20: KICK X e GLITCH X, poi VOCAL CHAIN X, DENOISE X e SAMPLER X; rivalutare fattibilità e utilità dopo ogni release. Evitare doppioni funzionali; condividere componenti DSP dove utile, ma mantenere prodotti indipendenti e compatibilità dei progetti. Per ciascuno applicare gli standard QA, definire il formato (VST3/Standalone secondo necessità), verificare licenze e aggiornamenti indipendenti.

### VOCAL CHAIN X — priorità anticipata (approvazione concetto 7 dicembre 2026)

- [ ] VC-01 — Progettare VST3 JUCE per FL Studio ispirato al comportamento di mix vocale automatico mostrato nei due video di RysUpRack inviati da Giuseppe (1000110353.mp4 e 1000110354.mp4). Motore DSP indipendente; non copiare codice, asset o branding proprietari. Anticipare il progetto nella roadmap dopo valutazione tecnica, senza obbligo di completarlo entro il 2 gennaio.
- [ ] VC-02 — Auto Analyze su riproduzione vocale: misurare spettro, dinamica, picchi, livello, rumore, sibilanti e intonazione ove utile. Auto Mix deve ricavare parametri specifici dalla registrazione, non soltanto scegliere preset fissi. Vocal Master per livello, dinamica e controllo picchi della voce, non mastering dell'intero brano.
- [ ] VC-03 — Catena modulare regolabile: riduzione rumore, pitch correction opzionale, smart EQ, compressione, de-esser, saturazione, Air, doubler, riverbero, delay e limiter; verificare utilità, qualità e interazione dei moduli. Intensità globale, bypass individuale, confronto A/B a volume compensato, preset e automazioni.
- [ ] VC-04 — Sfera Particular reattiva all'audio e agli stati di analisi, stile Neon Ghost/Liquid Glass e Product Template comune; rendering separato dal thread audio, controlli manuali accessibili, traduzioni e manuale HTML. Nessun riconoscimento vocale, microfono, chatbot o comandi testuali conversazionali: esclusi esplicitamente su richiesta di Giuseppe.
- [ ] VC-05 — Elaborazione locale senza servizi esterni; verificare latenza, CPU, stabilità e risultati su voci reali diverse (anche EDM), confronti A/B con loudness compensato e assenza di clipping/artefatti. La fedeltà sonora al riferimento è un obiettivo di confronto, non un risultato garantito. Integrare nel catalogo HUB soltanto dopo collaudo e approvazione.

- [ ] VC-06 — Requisito prioritario di Giuseppe: massima fedeltà funzionale e di interazione ai due video di riferimento, escluso il controllo conversazionale. Prima di progettare la UI e il DSP, riesaminare entrambi i video originali, inventariare schermate, ordine delle operazioni, moduli, controlli, valori, feedback e transizioni effettivamente osservabili; distinguere ciò che si vede da ipotesi sul motore proprietario. Usare l'interazione di riferimento come criterio di accettazione: analisi della voce, trattamento automatico adattivo, regolazione manuale e confronto sonoro. Riprodurre il comportamento con implementazione indipendente e identità Neon Ghost; non limitarsi a una somiglianza grafica o a preset statici. Ove possibile confrontare input identici con il riferimento, compensando il livello, e registrare differenze e limiti prima dell'approvazione. Nessun comando vocale o chatbot.

### Strategia di rilascio incrementale

- Fino al 2 gennaio 2027: sviluppare in parallelo HUB/Content Manager e quanti più nuovi plugin e standalone sia possibile completare e collaudare in modo affidabile. Riutilizzare il Product Template, mantenere rami e build TEST separati e integrare soltanto i prodotti verificati e approvati. Nessuna scadenza obbligatoria sul numero di strumenti; i prodotti non pronti restano in sviluppo e potranno essere distribuiti successivamente tramite catalogo compatibile.

- Obiettivo della prossima versione HUB: infrastruttura Content Manager verificata, più eventuali nuovi strumenti realmente pronti e approvati. Nessun obbligo di completare 15, 20 o 30 prodotti prima di rilasciarla.
- Dopo il rilascio del nuovo client, distribuire separatamente strumenti e aggiornamenti compatibili tramite catalogo, solo dopo test e approvazione. Le funzionalità client incompatibili richiederanno comunque un aggiornamento dell'HUB.
- ST-10 — Approvato 9 dicembre 2026: il catalogo della v0.8.50 mostra tutti i 30 prodotti concordati, con schede In arrivo come SYNTH X per quelli non pubblicati, descrizioni localizzate, icone/loghi definitivi dopo approvazione, nessun download/installazione/manuale attivo per i prodotti non pronti. Il README della prossima release usa il traguardo principale 30: 13/30 = 43,3% al momento, aggiornare numeratore e SVG esclusivamente quando nuovi strumenti sono effettivamente pubblicati (14/30 = 46,7% se Vocal Remover X è approvato). Mantenere 15 e 20 come traguardi intermedi. Verificare ricerca, filtri, dettagli, conteggio, cinque lingue e bulk operations; nessuna modifica al ramo stabile prima della release.
- Nessun prodotto non pronto deve risultare scaricabile; nessuna scadenza fissa per raggiungere 30. La qualità viene prima del numero.


## P1 — Disinstallazione approfondita e sicura (approvazione 9 dicembre 2026)

- [ ] UN-01 — Prossima build di sviluppo HUB v0.8.50: disinstallazione completa stile Revo per HUB e standalone, basata su inventario/manifest dei file creati e proprietà effettiva; rimuovere EXE, componenti privati, motori e modelli non condivisi, cache, log, archivi temporanei, cartelle applicative residue, collegamenti, eventuali voci di avvio e registrazione disinstallazione, esclusivamente chiavi/valori del registro attribuibili al prodotto. Nessuna scansione distruttiva indiscriminata per nome DJ RUSSO; non rimuovere chiavi di Windows, DAW o dipendenze condivise.
- [ ] UN-02 — La disinstallazione dell'HUB o di uno standalone non deve eliminare alcun VST3 installato, relativi preset o configurazioni; rimozione di un VST3 solo con azione dedicata esplicita sul singolo plugin. Proteggere progetti DAW, audio originali, stem esportati, MIDI, remix pack, contenuti personali e cartelle non riconosciute. Eventuale rimozione di impostazioni/storico personali con opzione esplicita nel riepilogo, non predefinita. Evitare rimozione di cartelle parent, junction, symlink/reparse point e percorsi personalizzati contenenti file estranei.
- [ ] UN-03 — Prima di disinstallare: rilevare processi attivi, chiedere chiusura, mostrare riepilogo percorsi e componenti da rimuovere, richiedere conferma; distinguere conservazione VST3 e dati personali, controllare riferimenti a dipendenze condivise, eseguire in modo idempotente, segnalare residui non rimossi e motivi, non dichiarare successo se incompleta. Verifica post-disinstallazione e report locale, pulizia solo dei residui attribuiti con certezza. Usare componenti UI HUB Neon Ghost e localizzazione esistente.
- [ ] UN-04 — Collaudo installazione/disinstallazione/reinstallazione su Windows con percorso standard e alternativo, interruzione, file bloccati, permessi, dati personali, VST3 esistenti, motori condivisi e disinstallazione HUB senza compromettere FL Studio. Estendere come standard di sviluppo ai futuri standalone.
- [ ] VR-21 — Prima del packaging definitivo, benchmark reale ZIP livello 9, 7z LZMA2 Ultra e Zstandard ad alta compressione (dimensione effettiva, RAM, tempi di estrazione sui PC meno potenti, licenze e integrità); scegliere il formato più conveniente. Un solo Download e poi Avvia: HUB scarica, verifica SHA-256, ricompone eventuali parti, decomprime con estrattore incluso, installa senza prerequisiti manuali e ripulisce gli archivi temporanei soltanto dopo verifica riuscita. Collegare a VR-17/18/19 e UN-01..04.

## Standard comune per tutti i prodotti

- [ ] QA-01 — Stile Neon Ghost, font coerenti, icone vettoriali uniche, interfaccia leggibile in 4K e animazioni fluide; ridimensionamento dove appropriato.
- [ ] QA-02 — Traduzioni complete: HUB EN/IT/ES/FR/DE; per ogni plugin rispettare le lingue già supportate e definire quelle nuove, con EN predefinito. Non confondere le lingue del singolo VST con quelle dell'HUB.
- [ ] QA-02a — Manuale HTML localizzato con logo ufficiale obbligatorio per ogni nuovo prodotto; generazione e integrazione automatica nella pipeline come CT-04a, verifica prima di ogni pubblicazione.
- [ ] QA-03 — Test di apertura/chiusura, istanze multiple, preset, automazioni, progetti salvati, integrità e compatibilità FL Studio; altri host solo se effettivamente verificati.
- [ ] QA-04 — Test su Titan, Geekom IT12 e PC di lavoro a bassa potenza, preservando profili Eco/Bilanciato/Ultra, slider, snow e animazioni; misurare senza promettere FPS non rilevati.
- [ ] QA-05 — Controllare fullscreen, tray, offline, ricerca, progressi reali, popup, guide e coerenza grafica senza introdurre regressioni.
- [ ] QA-06 — Verificare mantenimento delle funzionalità della Winter Update: Analyzer 41 fasi, Auto Optimizer e ripristino, player Remix, cinque lingue HUB, VirusTotal senza upload automatico, installazione singola e multipla.
- [ ] QA-06a — Collaudare Analyzer e Auto Optimizer senza regressioni: finestra coerente, interfaccia principale bloccata e audio in muto durante analisi automatica, avanzamento/ETA, report finale esportabile ZIP, ripristino profilo e apertura HUB solo al termine; chiudere Analyzer non deve riaprire automaticamente HUB. Preservare modalità di registrazione lag reale dove prevista.
- [ ] QA-06b — Controllare nomi dei temi leggibili, menu a tendina compatti, traduzioni complete e dimensioni della scheda social già concordate; verificare i fix esistenti prima di modificarli. Ogni build TEST deve riportare identificativo/versione coerente e ogni rilascio effettivo incrementare la propria versione; gli aggiornamenti di soli contenuti non cambiano la versione HUB.

- [ ] QA-07 — Verificare startup, installazione da zero e aggiornamento sul posto, backup e rollback, checksum, ripristino impostazioni.
- [ ] QA-08 — Prima della release: eliminare diciture TEST pubbliche, escludere anteprime stagionali di sviluppo, aggiornare versione applicazione/installer/manuali/README/GIF/changelog/badge, backup completo privato e approvazione esplicita.

## Registro avanzamento

| Data | Attività | Esito |
|---|---|---|
| 5 dicembre 2026 | Winter Update 0.8.49 | Release pubblica approvata; workflow Windows riuscito |
| 6 dicembre 2026 | Roadmap e ramo sviluppo | Creati, stabile invariata |
| 6 dicembre 2026 | Registro operativo | Pianificazione registrata; nessun nuovo codice implementato |
| 6 dicembre 2026 | Espansione a 30 strumenti | Dieci nuovi progetti approvati per il futuro; nessun obbligo di inclusione in v0.8.50 |

| 6 dicembre 2026 | Manuali HTML automatici e identità VOCAL REMOVER X | Requisiti registrati (CT-04a, VR-07a, QA-02a); implementazione da fare |

| 6 dicembre 2026 | Product Template / Unified Design System | Standard approvato e requisiti DS-01..08 registrati; implementazione da fare |

| 7 dicembre 2026 | VOCAL REMOVER X TEST 2.21 e integrazione HUB | Sorgenti aggiornati nel ramo dedicato; manuale, collaudo finale, integrazione e distribuzione modulare ancora aperti (VR-15..17). Confermati CT-01..07, CM-01..09 e PU-01..07 per aggiornamenti indipendenti di plugin, temi FL Studio, wallpaper, remix pack, preset, espansioni e manuali. |

| 7 dicembre 2026 | Verifica richieste precedenti | Specificati inventario temi, Bonus & Extras, controlli disabilitati, regressioni Analyzer e controlli UI/versioni (CT-01a/b, DS-09, QA-06a/b). Attività aperte, nessuna modifica applicativa. |

**Procedura a ogni sessione:** aprire questo file prima di intervenire; scegliere attività aperte per priorità, riportare ID/commit/build e distinguere implementato, compilato, testato da Giuseppe e rilasciato. Non segnare completato un lavoro non verificato. Inserire nuove richieste con ID e aggiornare lo stato senza cancellare la storia. Se una decisione non è stata presa, marcarla come da definire; non inventare conferme.
