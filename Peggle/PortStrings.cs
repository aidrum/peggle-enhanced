using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition: the translations (fr, de, es, it) of the port's own strings, and the Xbox translations the
    /// port takes for strings of its own that word an Xbox one differently. LoadLanguageStrings applies them after the
    /// mobile tables, which win where they translate the same English; the Xbox tables (XboxStrings) come last.
    /// Terms follow the shipped translations: taquets / Spielsteine / fichas / tondini for pegs, Lanceur / Kanone /
    /// disparador / Sparapalline for the Launcher, hôte / Host / anfitrión / host, Lobby / Lobby / sala / sala.
    /// </summary>
    public partial class ThunderballApp
    {
        private static readonly Dictionary<string, string[]> PORT_STRINGS_2 = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            // ---- Glyph wordings of shipped strings: the Xbox translation, its button put back as the PS3's glyph.
            { "Press {Cross} to Continue", new[] { "Appuyer sur {Cross} pour continuer", "Drücke {Cross}, um fortzufahren.",
                "Pulsa {Cross} para continuar", "Premi {Cross} per continuare" } },
            { "Press {Cross} to Flip", new[] { "Appuyer sur {Cross} pour faire sauter", "Drücke {Cross}, um zu flippern.",
                "Pulsa {Cross} para lanzar", "Premi {Cross} per colpire" } },
            { "Press {Cross} When Ready", new[] { "Appuie sur {Cross} quand tu es prêt", "Drücke {Cross}, wenn du bereit bist.",
                "Pulsa {Cross} cuando quieras empezar", "Premi {Cross} quando tutto è pronto" } },
            // (The Xbox's German says "Bestenlisten", leaderboards, for the boards: Spielfelder here.)
            { "Press the {Triangle} button to view other boards.", new[] { "Appuie sur {Triangle} pour afficher d'autres tableaux.",
                "Mit {Triangle} kann man auf andere Spielfelder zugreifen.", "Pulsa {Triangle} para ver otros marcadores.",
                "Premi {Triangle} per visualizzare altre griglie." } },
            { "Press {Triangle} to see a replay of the last shot.", new[] { "Appuie sur {Triangle} pour revoir ton dernier coup.",
                "Drücke {Triangle}, um eine Wiederholung des letzten Schusses anzusehen.", "Pulsa {Triangle} para ver la repetición de tu último disparo.",
                "Premi {Triangle} per rivedere l'ultimo colpo effettuato." } },
            { "Super Guide Tip: ^00FF00^Fine-tune^oldclr^ your shot with ^00FF00^{TriggerL1}^oldclr^ or ^00FF00^{TriggerR1}.^oldclr^", new[] {
                "Conseil pour le Super Guide : ^00FF00^Ajuste^oldclr^ ton coup avec ^00FF00^{TriggerL1}^oldclr^ ou ^00FF00^{TriggerR1}.^oldclr^",
                "Super-Tipp-Hinweis: ^00FF00^Verbessere die Zielgenauigkeit^oldclr^ deines Schusses mit ^00FF00^{TriggerL1}^oldclr^ oder ^00FF00^{TriggerR1}.^oldclr^",
                "Truco de Súper Guía: ^00FF00^Ajusta^oldclr^ tu disparo con ^00FF00^{TriggerL1}^oldclr^ o ^00FF00^{TriggerR1}.^oldclr^",
                "Suggerimento Super Guida: ^00FF00^calibra^oldclr^ il tiro con ^00FF00^{TriggerL1}^oldclr^ o ^00FF00^{TriggerR1}.^oldclr^" } },

            // ---- The PC's own wordings (mouse and keyboard), worded like their mobile and Xbox counterparts.
            { "Click to Continue", new[] { "Clique pour continuer", "Zum Fortfahren klicken", "Haz clic para continuar", "Fai clic per continuare" } },
            { "Click to Flip", new[] { "Clique pour lancer", "Zum Flippern klicken", "Haz clic para lanzar", "Fai clic per colpire" } },
            { "Not You? Click Here", new[] { "Ce n'est pas toi ? Clique ici", "Das bist du nicht? Klick hier",
                "¿No eres tú? Haz clic aquí", "Non sei tu? Fai clic qui" } },
            { "Play Now!", new[] { "Jouer !", "Jetzt spielen!", "¡Jugar ya!", "Gioca ora!" } },
            { "Super Guide Tip: ^00FF00^Fine-tune^oldclr^ your shot with the ^00FF00^mouse wheel^oldclr^ or the ^00FF00^arrow keys.^oldclr^", new[] {
                "Conseil pour le Super Guide : ^00FF00^Ajuste^oldclr^ ton coup avec la ^00FF00^molette de la souris^oldclr^ ou les ^00FF00^touches fléchées.^oldclr^",
                "Super-Tipp-Hinweis: ^00FF00^Verbessere die Zielgenauigkeit^oldclr^ deines Schusses mit dem ^00FF00^Mausrad^oldclr^ oder den ^00FF00^Pfeiltasten.^oldclr^",
                "Truco de Súper Guía: ^00FF00^Ajusta^oldclr^ tu disparo con la ^00FF00^rueda del ratón^oldclr^ o las ^00FF00^teclas de flecha.^oldclr^",
                "Suggerimento Super Guida: ^00FF00^calibra^oldclr^ il tiro con la ^00FF00^rotellina del mouse^oldclr^ o i ^00FF00^tasti freccia.^oldclr^" } },
            { "Use the ^00ff00^mouse cursor^oldclr^ to help aim!\nThe ball heads to ^00FF00^exactly^oldclr^ where you click.", new[] {
                "Utilise le ^00ff00^curseur de la souris^oldclr^ pour t'aider à viser !\nLa boule se dirige ^00FF00^exactement^oldclr^ là où tu cliques.",
                "Verwende den ^00ff00^Mauszeiger^oldclr^ als Zielhilfe!\nDie Kugel bewegt sich ^00FF00^genau^oldclr^ dorthin, wo du klickst.",
                "¡Utiliza el ^00ff00^cursor del ratón^oldclr^ para mejorar la precisión de tu disparo!\nLa bola se dirige ^00FF00^exactamente^oldclr^ al lugar donde haces clic.",
                "Usa il ^00ff00^puntatore del mouse^oldclr^ per aiutarti a prendere la mira!\nLa palla andrà ^00FF00^esattamente^oldclr^ nel punto in cui fai clic." } },
            { "RightClick Speedup Enabled", new[] { "Accélération clic droit activée", "Rechtsklick-Beschleunigung aktiviert",
                "Aceleración con clic derecho activada", "Accelerazione con clic destro abilitata" } },
            { "RightClick Speedup Disabled", new[] { "Accélération clic droit désactivée", "Rechtsklick-Beschleunigung deaktiviert",
                "Aceleración con clic derecho desactivada", "Accelerazione con clic destro disabilitata" } },
            // (The certificate's date: d, m and y are replaced by the day, month and year.)
            { "m/d/y", new[] { "d/m/y", "d.m.y", "d/m/y", "d/m/y" } },

            // ---- The PS3's own strings (no Xbox counterpart); its Nights stage text is the mobile game's, translated.
            { "Help & Options", new[] { "Aide et options", "Hilfe & Optionen", "Ayuda y opciones", "Guida e opzioni" } },
            { "HELP & OPTIONS", new[] { "AIDE ET OPTIONS", "HILFE & OPTIONEN", "AYUDA Y OPCIONES", "GUIDA E OPZIONI" } },
            { "Unlock character by playing Nights Adventure Mode.", new[] { "Déverrouille ce personnage en jouant en mode Aventure de Nights.",
                "Schalte den Charakter frei, indem du den Nights-Abenteuer-Modus spielst.", "Desbloquea el personaje jugando al modo Aventura de Nights.",
                "Sblocca il personaggio giocando nella modalità Avventura di Nights." } },
            { "Check your progress through the game.", new[] { "Consulte ta progression dans le jeu.", "Sieh dir deinen Spielfortschritt an.",
                "Consulta tu progreso en el juego.", "Controlla i tuoi progressi nel gioco." } },

            // ---- Shipped mobile strings the port words slightly differently (its translation, adjusted the same way).
            { "Ace Score: ", new[] { "Score pro : ", "Klasse-Punkte: ", "Punt. As: ", "Punteggio asso: " } },
            { "Ace Score", new[] { "Score pro", "Klasse-Punkte", "Punt. As", "Punteggio asso" } },
            { "Adventure Complete", new[] { "Mode Aventure terminé", "Abenteuer abgeschlossen", "Aventura completada", "Avventura completata" } },
            { "You failed to beat the computer's score", new[] { "Tu n'as pas réussi à battre le score de l'ordinateur",
                "Du hast den Computer nicht besiegt", "No has batido la puntuación del ordenador", "Il computer ha totalizzato più punti di te" } },
            // (Console's replay name prompt, from the mobile "Enter a description for this replay." wording.)
            { "Name this replay.", new[] { "Nomme ce ralenti.", "Benenne diese Wiederholung.",
                "Ponle un nombre a esta repetición.", "Dai un nome a questo replay." } },

            // ---- Deluxe's mouse page (Console help page 1 with the mouse), each line on its own.
            { "Move your mouse cursor to where you want the ball to go.", new[] {
                "Déplace le curseur de la souris là où tu veux que la boule aille.",
                "Bewege den Mauszeiger auf die Stelle, wo die Kugel hingehen soll.",
                "Mueve el cursor del ratón allí donde quieras que vaya la bola.",
                "Sposta il cursore del mouse sul punto in cui vuoi lanciare la palla." } },
            { "The Launcher will automatically aim so that the ball heads to that point.", new[] {
                "Le Lanceur visera automatiquement pour que la boule se dirige vers ce point.",
                "Die Kanone dreht sich in die entsprechende Richtung.",
                "El disparador apuntará automáticamente a ese punto.",
                "Lo Sparapalline mirerà automaticamente, indirizzando la palla nel punto indicato." } },
            { "Click the left mouse button to fire the ball.", new[] {
                "Clique avec le bouton gauche de la souris pour tirer la boule.",
                "Klicke mit der linken Maustaste, um die Kugel abzufeuern.",
                "Haz clic con el botón izquierdo del ratón para disparar la bola.",
                "Fai clic con il pulsante sinistro del mouse per lanciare la palla." } },
            { "The ball will head right to where your mouse was when you clicked.", new[] {
                "La boule se dirigera droit vers l'endroit où se trouvait ta souris quand tu as cliqué.",
                "Die Kugel fliegt genau dorthin, wo die Maus beim Klicken war.",
                "La bola irá directa al punto donde estaba el ratón al hacer clic.",
                "La palla andrà dritta nel punto in cui si trovava il mouse quando hai fatto clic." } },
            { "Hold down the right mouse button to speed up time.", new[] {
                "Maintiens le bouton droit de la souris enfoncé pour accélérer le temps.",
                "Halte die rechte Maustaste gedrückt, um die Zeit zu beschleunigen.",
                "Mantén pulsado el botón derecho del ratón para acelerar el juego.",
                "Tieni premuto il pulsante destro del mouse per accelerare il tempo." } },
            { "This is helpful when waiting for moving objects.", new[] {
                "Cela peut être utile lorsque tu attends que les objets bougent.",
                "Das ist hilfreich, wenn du auf bewegte Objekte wartest.",
                "Es muy útil cuando esperas objetos móviles.",
                "È una funzione molto utile se stai avendo a che fare con un oggetto in movimento." } },
            { "Use the mouse wheel to make small angle adjustments.", new[] {
                "Utilise la molette de la souris pour ajuster légèrement l'angle.",
                "Mit dem Mausrad kannst du den Winkel fein anpassen.",
                "Usa la rueda del ratón para hacer pequeños ajustes de ángulo.",
                "Usa la rotellina del mouse per piccole regolazioni dell'angolo." } },
            { "This is useful for getting the exact shot that you want.", new[] {
                "C'est utile pour réussir exactement le coup que tu veux.",
                "So gelingt dir genau der Schuss, den du willst.",
                "Es útil para conseguir justo el tiro que buscas.",
                "È utile per ottenere esattamente il tiro che vuoi." } },
            { "The left and right arrow keys will also make small angle adjustments.", new[] {
                "Les touches fléchées gauche et droite ajustent aussi légèrement l'angle.",
                "Auch mit den Pfeiltasten links und rechts kannst du den Winkel fein anpassen.",
                "Las teclas de flecha izquierda y derecha también hacen pequeños ajustes de ángulo.",
                "Anche i tasti freccia sinistra e destra effettuano piccole regolazioni dell'angolo." } },
            { "Hitting the enter key will fire the ball.", new[] {
                "Appuie sur la touche Entrée pour tirer la boule.",
                "Mit der Eingabetaste feuerst du die Kugel ab.",
                "Pulsa la tecla Intro para disparar la bola.",
                "Premi il tasto Invio per lanciare la palla." } },
            { "Middle-click to zoom in.", new[] {
                "Clique avec le bouton du milieu pour zoomer.",
                "Mittelklick zum Zoomen.",
                "Haz clic con el botón central para aumentar el zoom.",
                "Fai clic centrale per ingrandire." } },

            // ---- The help pages' wordings for the mouse and pads (from the touch ones).
            { "Click where you want the ball to go. The Launcher will automatically aim so that the ball heads to that point.", new[] {
                "Clique là où tu veux que la boule aille. Le Lanceur visera automatiquement pour que la boule se dirige vers ce point.",
                "Klicke auf die Stelle, wo die Kugel hingehen soll. Die Kanone dreht sich in die entsprechende Richtung.",
                "Haz clic allí donde quieras que vaya la bola. El disparador apuntará automáticamente a ese punto.",
                "Fai clic sul punto verso cui vuoi lanciare la palla. Lo Sparapalline mirerà automaticamente, indirizzando la palla nel punto indicato." } },
            { "Point the mouse where you want the ball to go. The Launcher will automatically aim so that the ball heads to that point.", new[] {
                "Pointe la souris là où tu veux que la boule aille. Le Lanceur visera automatiquement pour que la boule se dirige vers ce point.",
                "Zeige mit der Maus auf die Stelle, wo die Kugel hingehen soll. Die Kanone dreht sich in die entsprechende Richtung.",
                "Señala con el ratón allí donde quieras que vaya la bola. El disparador apuntará automáticamente a ese punto.",
                "Punta il mouse verso il punto in cui vuoi lanciare la palla. Lo Sparapalline mirerà automaticamente, indirizzando la palla nel punto indicato." } },
            { "Aim the Launcher with the Left Stick. Hold {TriggerL1} or {TriggerR1} to aim slowly.", new[] {
                "Vise avec le Lanceur à l'aide du stick gauche. Maintiens {TriggerL1} ou {TriggerR1} pour viser lentement.",
                "Ziele mit der Kanone über den linken Stick. Halte {TriggerL1} oder {TriggerR1} gedrückt, um langsam zu zielen.",
                "Apunta el disparador con el stick izquierdo. Mantén pulsado {TriggerL1} o {TriggerR1} para apuntar despacio.",
                "Mira con lo Sparapalline usando la levetta sinistra. Tieni premuto {TriggerL1} o {TriggerR1} per mirare lentamente." } },
            { "\nClick the fire button to fire the ball. The ball will head right to where you last aimed.", new[] {
                "\nClique sur le bouton Tirer pour tirer la boule. La boule se dirige directement là où tu as visé.",
                "Klicke auf die Feuern-Schaltfläche, um die Kugel abzufeuern. Die Kugel bewegt sich genau dahin, wo du zuletzt hingezielt hast.",
                "\nHaz clic en el botón de tiro para disparar. La bola se dirigirá al lugar al que estuvieras apuntando.",
                "Fai clic sul pulsante Spara per lanciare la palla. La palla si dirigerà nella direzione in cui avevi mirato." } },
            { "\nClick the board to fire the ball. The ball will head right to where you last aimed.", new[] {
                "\nClique sur le tableau pour tirer la boule. La boule se dirige directement là où tu as visé.",
                "Klicke auf das Spielfeld, um die Kugel abzufeuern. Die Kugel bewegt sich genau dahin, wo du zuletzt hingezielt hast.",
                "\nHaz clic en el tablero para disparar. La bola se dirigirá al lugar al que estuvieras apuntando.",
                "Fai clic sulla griglia per lanciare la palla. La palla si dirigerà nella direzione in cui avevi mirato." } },
            { "\nPress {Cross} to fire the ball. The ball will head right to where you last aimed.", new[] {
                "\nAppuie sur {Cross} pour tirer la boule. La boule se dirige directement là où tu as visé.",
                "Drücke {Cross}, um die Kugel abzufeuern. Die Kugel bewegt sich genau dahin, wo du zuletzt hingezielt hast.",
                "\nPulsa {Cross} para disparar. La bola se dirigirá al lugar al que estuvieras apuntando.",
                "Premi {Cross} per lanciare la palla. La palla si dirigerà nella direzione in cui avevi mirato." } },
            { "Click the fast forward button to speed up time. This is helpful when waiting for moving objects.", new[] {
                "Clique sur le bouton d'avance rapide pour accélérer le temps. Cela peut être utile lorsque tu attends que les objets bougent.",
                "Klicke auf die Schnellvorlauf-Schaltfläche, um die Zeit zu beschleunigen. Das ist hilfreich, wenn du auf bewegte Objekte wartest.",
                "Haz clic en el botón de avance rápido para acelerar el juego. Es muy útil cuando esperas objetos móviles.",
                "Fai clic sul pulsante Avanti veloce per accelerare il tempo. È una funzione molto utile se stai avendo a che fare con un oggetto in movimento." } },
            { "Hold the right mouse button to speed up time. This is helpful when waiting for moving objects.", new[] {
                "Maintiens le bouton droit de la souris enfoncé pour accélérer le temps. Cela peut être utile lorsque tu attends que les objets bougent.",
                "Halte die rechte Maustaste gedrückt, um die Zeit zu beschleunigen. Das ist hilfreich, wenn du auf bewegte Objekte wartest.",
                "Mantén pulsado el botón derecho del ratón para acelerar el juego. Es muy útil cuando esperas objetos móviles.",
                "Tieni premuto il pulsante destro del mouse per accelerare il tempo. È una funzione molto utile se stai avendo a che fare con un oggetto in movimento." } },
            { "Hold {Square} to speed up time. This is helpful when waiting for moving objects.", new[] {
                "Maintiens {Square} enfoncé pour accélérer le temps. Cela peut être utile lorsque tu attends que les objets bougent.",
                "Halte {Square} gedrückt, um die Zeit zu beschleunigen. Das ist hilfreich, wenn du auf bewegte Objekte wartest.",
                "Mantén pulsado {Square} para acelerar el juego. Es muy útil cuando esperas objetos móviles.",
                "Tieni premuto {Square} per accelerare il tempo. È una funzione molto utile se stai avendo a che fare con un oggetto in movimento." } },
            { "You can also fine-tune your aim with the mouse wheel or the Left and Right arrow keys.", new[] {
                "Tu peux aussi affiner ta visée avec la molette de la souris ou les touches fléchées gauche et droite.",
                "Du kannst dein Zielen auch mit dem Mausrad oder den Pfeiltasten links und rechts verfeinern.",
                "También puedes ajustar tu puntería con la rueda del ratón o las teclas de flecha izquierda y derecha.",
                "Puoi anche perfezionare la mira con la rotellina del mouse o con i tasti freccia sinistra e destra." } },
            { "You can also fine-tune your aim with {TriggerL1}, {TriggerR1} or the D-pad.", new[] {
                "Tu peux aussi affiner ta visée avec {TriggerL1}, {TriggerR1} ou la croix directionnelle.",
                "Du kannst dein Zielen auch mit {TriggerL1}, {TriggerR1} oder dem Steuerkreuz verfeinern.",
                "También puedes ajustar tu puntería con {TriggerL1}, {TriggerR1} o la cruceta.",
                "Puoi anche perfezionare la mira con {TriggerL1}, {TriggerR1} o la croce direzionale." } },
            { "Need more control?  Double-click the screen to enable Peggle Zoom for precision aiming.", new[] {
                "Besoin de plus de précision ?  Double-clique sur l'écran pour améliorer la précision avec le zoom Peggle.",
                "Brauchst du mehr Kontrolle?  Aktiviere Peggle Zoom per Doppelklick auf den Bildschirm, um genauer zu zielen.",
                "¿Necesitas un control más preciso?  Haz doble clic en la pantalla para activar el zoom de Peggle.",
                "Altri comandi:\nil doppio clic attiva lo zoom Peggle per la mira di precisione." } },
            { "Need more control?  Middle-click to enable Peggle Zoom for precision aiming.", new[] {
                "Besoin de plus de précision ?  Clique avec le bouton du milieu pour améliorer la précision avec le zoom Peggle.",
                "Brauchst du mehr Kontrolle?  Aktiviere Peggle Zoom per Mittelklick, um genauer zu zielen.",
                "¿Necesitas un control más preciso?  Haz clic con el botón central para activar el zoom de Peggle.",
                "Altri comandi:\nil clic centrale attiva lo zoom Peggle per la mira di precisione." } },
            { "Need more control?  Press {Back} to enable Peggle Zoom for precision aiming.", new[] {
                "Besoin de plus de précision ?  Appuie sur {Back} pour améliorer la précision avec le zoom Peggle.",
                "Brauchst du mehr Kontrolle?  Aktiviere Peggle Zoom mit {Back}, um genauer zu zielen.",
                "¿Necesitas un control más preciso?  Pulsa {Back} para activar el zoom de Peggle.",
                "Altri comandi:\n{Back} attiva lo zoom Peggle per la mira di precisione." } },
            { "Click the Camera icon on the bottom right of the screen to see a replay of the last shot.", new[] {
                "Clique sur l'icône Caméra située en bas à droite de l'écran pour revoir ton dernier coup.",
                "Klicke auf das Kamera-Symbol unten rechts auf dem Bildschirm, um eine Wiederholung des letzten Schusses zu sehen.",
                "Haz clic en el icono de cámara en la parte inferior derecha de la pantalla para ver una repetición del último tiro.",
                "Fai clic sull'icona a forma di cinepresa nella parte inferiore destra dello schermo per vedere il replay dell'ultimo tiro." } },
            { "Click the Camera button to see a replay of the last shot.", new[] {
                "Clique sur le bouton Caméra pour revoir ton dernier coup.",
                "Klicke auf die Kamera-Schaltfläche, um eine Wiederholung des letzten Schusses zu sehen.",
                "Haz clic en el botón de cámara para ver una repetición del último tiro.",
                "Fai clic sul pulsante a forma di cinepresa per vedere il replay dell'ultimo tiro." } },
            { "Use the replay controls to pause, play, rewind or fast forward your shot.", new[] {
                "Utilise les commandes du ralenti pour mettre en pause, lire, rembobiner ou faire avancer rapidement ton coup.",
                "Mit den Wiederholungs-Steuerelementen kannst du deinen Schuss anhalten, abspielen, zurückspulen oder vorspulen.",
                "Usa los controles de repetición para pausar, reproducir, rebobinar o avanzar rápidamente tu tiro.",
                "Usa i comandi del replay per mettere in pausa, riprodurre, riavvolgere o mandare avanti veloce il tiro." } },
            { "Aim the Launcher, then fire the ball to clear all the orange pegs.", new[] {
                "Vise avec le Lanceur, puis tire la boule pour éliminer tous les taquets orange.",
                "Ziele mit der Kanone und feuere dann die Kugel ab, um alle orangefarbenen Spielsteine abzuräumen.",
                "Apunta con el disparador y lanza la bola para eliminar todas las fichas naranjas.",
                "Mira con lo Sparapalline, poi lancia la palla per eliminare tutti i tondini arancioni." } },
            { "Move the mouse to aim. You can also adjust your aim using the arrow keys.", new[] {
                "Déplace la souris pour viser. Tu peux aussi ajuster ta visée avec les touches fléchées.",
                "Bewege die Maus, um zu zielen. Du kannst dein Zielen auch mit den Pfeiltasten anpassen.",
                "Mueve el ratón para apuntar. También puedes ajustar la puntería con las teclas de flecha.",
                "Muovi il mouse per mirare. Puoi anche regolare la mira con i tasti freccia." } },
            { "Click or press Enter to fire the ball.", new[] { "Clique ou appuie sur Entrée pour tirer la boule.",
                "Klicke oder drücke die Eingabetaste, um die Kugel abzufeuern.", "Haz clic o pulsa Intro para disparar la bola.",
                "Fai clic o premi Invio per lanciare la palla." } },
            { "Use the mouse wheel or the Left and Right arrow keys to fine-tune your aim. Middle-click to zoom in.", new[] {
                "Utilise la molette de la souris ou les touches fléchées gauche et droite pour affiner ta visée. Clique avec le bouton du milieu pour zoomer.",
                "Verfeinere dein Zielen mit dem Mausrad oder den Pfeiltasten links und rechts. Mittelklick zum Zoomen.",
                "Usa la rueda del ratón o las teclas de flecha izquierda y derecha para ajustar tu puntería. Haz clic con el botón central para aumentar el zoom.",
                "Usa la rotellina del mouse o i tasti freccia sinistra e destra per perfezionare la mira. Fai clic centrale per ingrandire." } },

            // ---- Peggle Zoom's hints for the mouse and pads (from "Double-tap to exit Zoom" and its PRECISION tip).
            { "Double-click to exit Zoom", new[] { "Double-clique pour quitter le zoom", "Zoom-Modus mit Doppelklick verlassen",
                "Haz doble clic para salir del modo zoom.", "Doppio clic per uscire dallo zoom" } },
            { "Middle-click to exit Zoom", new[] { "Clic du milieu pour quitter le zoom", "Zoom-Modus mit Mittelklick verlassen",
                "Haz clic con el botón central para salir del modo zoom.", "Clic centrale per uscire dallo zoom" } },
            { "Press {Back} to exit Zoom", new[] { "Appuie sur {Back} pour quitter le zoom", "Zoom-Modus mit {Back} verlassen",
                "Pulsa {Back} para salir del modo zoom.", "Premi {Back} per uscire dallo zoom" } },
            { "^FC920A^PRECISION!^oldclr^\n\n^64D8FD^DOUBLE-CLICK^oldclr^ the screen to ^FFE078^ZOOM IN!^oldclr^", new[] {
                "^FC920A^PRÉCISION !^oldclr^\n\n^64D8FD^DOUBLE-CLIQUE^oldclr^ sur l'écran pour ^FFE078^ZOOMER !^oldclr^",
                "^FC920A^MEHR PRÄZISION!^oldclr^\n\n^64D8FD^DOPPELKLICK^oldclr^ zum ^FFE078^ZOOMEN!^oldclr^",
                "^FC920A^¡PRECISIÓN!^oldclr^\n\n^64D8FD^¡HAZ DOBLE CLIC^oldclr^ en la pantalla para ^FFE078^AUMENTAR EL ZOOM!^oldclr^",
                "^FC920A^PRECISIONE!^oldclr^\n\n^64D8FD^DOPPIO CLIC^oldclr^ per ^FFE078^FARE ZOOM IN QUEL PUNTO!^oldclr^" } },
            { "^FC920A^PRECISION!^oldclr^\n\n^64D8FD^MIDDLE-CLICK^oldclr^ to ^FFE078^ZOOM IN!^oldclr^", new[] {
                "^FC920A^PRÉCISION !^oldclr^\n\n^64D8FD^CLIC DU MILIEU^oldclr^ pour ^FFE078^ZOOMER !^oldclr^",
                "^FC920A^MEHR PRÄZISION!^oldclr^\n\n^64D8FD^MITTELKLICK^oldclr^ zum ^FFE078^ZOOMEN!^oldclr^",
                "^FC920A^¡PRECISIÓN!^oldclr^\n\n^64D8FD^¡HAZ CLIC CON EL BOTÓN CENTRAL^oldclr^ para ^FFE078^AUMENTAR EL ZOOM!^oldclr^",
                "^FC920A^PRECISIONE!^oldclr^\n\n^64D8FD^CLIC CENTRALE^oldclr^ per ^FFE078^FARE ZOOM IN QUEL PUNTO!^oldclr^" } },
            { "^FC920A^PRECISION!^oldclr^\n\n^64D8FD^PRESS {Back}^oldclr^ to ^FFE078^ZOOM IN!^oldclr^", new[] {
                "^FC920A^PRÉCISION !^oldclr^\n\n^64D8FD^APPUIE SUR {Back}^oldclr^ pour ^FFE078^ZOOMER !^oldclr^",
                "^FC920A^MEHR PRÄZISION!^oldclr^\n\n^64D8FD^DRÜCKE {Back}^oldclr^ zum ^FFE078^ZOOMEN!^oldclr^",
                "^FC920A^¡PRECISIÓN!^oldclr^\n\n^64D8FD^¡PULSA {Back}^oldclr^ para ^FFE078^AUMENTAR EL ZOOM!^oldclr^",
                "^FC920A^PRECISIONE!^oldclr^\n\n^64D8FD^PREMI {Back}^oldclr^ per ^FFE078^FARE ZOOM IN QUEL PUNTO!^oldclr^" } },
            // (From "Not You? Tap Here".)
            { "Not You? Press {Triangle}", new[] { "Ce n'est pas toi ? Appuie sur {Triangle}", "Das bist du nicht? Drücke {Triangle}",
                "¿No eres tú? Pulsa {Triangle}", "Non sei tu? Premi {Triangle}" } },

            // ---- Button names written as words (InputText.ButtonName), as PlayStation's manuals name them.
            { "Cross", new[] { "Croix", "Kreuz", "Cruz", "Croce" } },
            { "Circle", new[] { "Rond", "Kreis", "Círculo", "Cerchio" } },
            { "Square", new[] { "Carré", "Quadrat", "Cuadrado", "Quadrato" } },
            { "Triangle", new[] { "Triangle", "Dreieck", "Triángulo", "Triangolo" } },
            { "Left", new[] { "Gauche", "Links", "Izquierda", "Sinistra" } },
            { "Right", new[] { "Droite", "Rechts", "Derecha", "Destra" } },

            // ---- Menus and options.
            { "Same Device Duel", new[] { "Duel local", "Lokales Duell", "Duelo local", "Duello locale" } },
            { "Local Duel", new[] { "Duel local", "Lokales Duell", "Duelo local", "Duello locale" } },
            { "LAN Duel", new[] { "Duel LAN", "LAN-Duell", "Duelo LAN", "Duello LAN" } },
            { "LAN Peg Party", new[] { "Peggle Party LAN", "LAN-Peggle-Party", "Peggle Party LAN", "Peggle Party LAN" } },
            { "More Games", new[] { "Plus de jeux", "Weitere Spiele", "Más juegos", "Altri giochi" } },
            { "Language", new[] { "Langue", "Sprache", "Idioma", "Lingua" } },
            { "Choose", new[] { "Choisir", "Wählen", "Elegir", "Scegli" } },
            { "Pause", new[] { "Pause", "Pause", "Pausa", "Pausa" } },
            { "Save", new[] { "Sauver", "Sichern", "Guardar", "Salva" } },
            { "Duel: ", new[] { "Duel : ", "Duell: ", "Duelo: ", "Duello: " } },
            { "Demo Levels", new[] { "Niveaux de démo", "Demo-Level", "Niveles de demo", "Livelli demo" } },
            { "WoW Addon", new[] { "Add-on WoW", "WoW-Add-on", "Addon de WoW", "Addon di WoW" } },
            { "Nights Bonus", new[] { "Bonus Nights", "Nights-Bonus", "Bonus de Nights", "Bonus Nights" } },
            { "Pick a level to duel", new[] { "Choisis un niveau pour le duel", "Suche einen Level für das Duell aus",
                "Selecciona un nivel para el duelo", "Scegli un livello per il duello" } },
            { "Pick a level to duel!", new[] { "Choisis un niveau pour le duel !", "Suche einen Level für das Duell aus!",
                "¡Selecciona un nivel para el duelo!", "Scegli un livello per il duello!" } },
            { "App Icon", new[] { "Icône de l'app", "App-Symbol", "Icono de la app", "Icona dell'app" } },
            { "Change Icon?", new[] { "Changer d'icône ?", "Symbol ändern?", "¿Cambiar icono?", "Cambiare icona?" } },
            { "The game will close to change its icon.\nAre you sure you want to continue?", new[] {
                "Le jeu va se fermer pour changer d'icône.\nVeux-tu vraiment continuer ?",
                "Das Spiel wird beendet, um sein Symbol zu ändern.\nMöchtest du wirklich fortfahren?",
                "El juego se cerrará para cambiar su icono.\n¿Seguro que quieres continuar?",
                "Il gioco verrà chiuso per cambiare l'icona.\nVuoi davvero continuare?" } },
            { "Transparent", new[] { "Transparent", "Transparent", "Transparente", "Trasparente" } },
            { "Disable Blur", new[] { "Désactiver le flou", "Unschärfe aus", "Desactivar desenfoque", "Disattiva sfocatura" } },
            { "Fever Camera", new[] { "Caméra Fever", "Fever-Kamera", "Cámara Fever", "Telecamera Fever" } },
            { "Glyphs", new[] { "Icônes des touches", "Tastensymbole", "Iconos de botones", "Icone dei pulsanti" } },
            { "Controller Glyphs", new[] { "Icônes de la manette", "Controller-Symbole", "Iconos del mando", "Icone del controller" } },
            { "Auto", new[] { "Auto", "Auto", "Automático", "Automatico" } },
            { "Android TV Remote", new[] { "Télécommande Android TV", "Android-TV-Fernbedienung", "Mando de Android TV", "Telecomando Android TV" } },
            { "PC Board Zoom", new[] { "Zoom du tableau PC", "PC-Spielfeldzoom", "Zoom de tablero PC", "Zoom griglia PC" } },
            { "PC Controls", new[] { "Commandes PC", "PC-Steuerung", "Controles de PC", "Comandi PC" } },
            { "PC Music", new[] { "Musique PC", "PC-Musik", "Música de PC", "Musica PC" } },
            { "Stick Aim", new[] { "Visée au stick", "Stick-Zielen", "Apuntado con stick", "Mira con levetta" } },
            // The loaders' play buttons (PC Deluxe's playnow art; the iPhone/iPad's localized playnow art).
            { "Click to Play!", new[] { "Cliquer pour jouer !", "Zum Spielen klicken!", "¡Clic para jugar!", "Clicca per giocare!" } },
            { "Touch to Play!", new[] { "Toucher pour jouer !", "Zum Spielen berühren!", "¡Toca para jugar!", "Tocca per giocare!" } },
            { "Lightbar Brightness", new[] { "Luminosité de la barre lumineuse", "Helligkeit des Leuchtbalkens", "Brillo de la barra de luz", "Luminosità della barra luminosa" } },
            { "Console", new[] { "Console", "Konsole", "Consola", "Console" } },

            // ---- LAN play.
            { "Duel a friend on the same network!", new[] { "Affronte un ami sur le même réseau !",
                "Duelliere dich mit einem Freund im selben Netzwerk!", "¡Reta a un amigo en la misma red!", "Sfida un amico sulla stessa rete!" } },
            { "Duel a friend on the same network. Both players need the same version of Peggle Enhanced.", new[] {
                "Affronte un ami sur le même réseau. Les deux joueurs doivent avoir la même version de Peggle Enhanced.",
                "Duelliere dich mit einem Freund im selben Netzwerk. Beide Spieler brauchen dieselbe Version von Peggle Enhanced.",
                "Reta a un amigo en la misma red. Ambos jugadores necesitan la misma versión de Peggle Enhanced.",
                "Sfida un amico sulla stessa rete. Entrambi i giocatori devono avere la stessa versione di Peggle Enhanced." } },
            { "Party with up to 4 players on the same network. All players need the same version of Peggle Enhanced.", new[] {
                "Joue une Peggle Party jusqu'à 4 joueurs sur le même réseau. Tous les joueurs doivent avoir la même version de Peggle Enhanced.",
                "Peggle-Party mit bis zu 4 Spielern im selben Netzwerk. Alle Spieler brauchen dieselbe Version von Peggle Enhanced.",
                "Peggle Party de hasta 4 jugadores en la misma red. Todos los jugadores necesitan la misma versión de Peggle Enhanced.",
                "Peggle Party fino a 4 giocatori sulla stessa rete. Tutti i giocatori devono avere la stessa versione di Peggle Enhanced." } },
            { "Both players need the same version of Peggle Enhanced.", new[] { "Les deux joueurs doivent avoir la même version de Peggle Enhanced.",
                "Beide Spieler brauchen dieselbe Version von Peggle Enhanced.", "Ambos jugadores necesitan la misma versión de Peggle Enhanced.",
                "Entrambi i giocatori devono avere la stessa versione di Peggle Enhanced." } },
            { "Host a Match", new[] { "Héberger une partie", "Spiel hosten", "Hospedar una partida", "Ospita una partita" } },
            { "Join a Match", new[] { "Rejoindre une partie", "Spiel beitreten", "Unirse a una partida", "Partecipa a una partita" } },
            { "Join", new[] { "Rejoindre", "Beitreten", "Unirse", "Partecipa" } },
            { "Connecting...", new[] { "Connexion...", "Verbinde ...", "Conectando...", "Connessione in corso..." } },
            { "Looking for matches...", new[] { "Recherche de parties...", "Suche nach Spielen ...", "Buscando partidas...", "Ricerca partite in corso..." } },
            { "Can't look for matches on this network.", new[] { "Impossible de rechercher des parties sur ce réseau.",
                "In diesem Netzwerk kann nicht nach Spielen gesucht werden.", "No se pueden buscar partidas en esta red.",
                "Impossibile cercare partite su questa rete." } },
            { "Can't join this match.", new[] { "Impossible de rejoindre cette partie.", "Diesem Spiel kann nicht beigetreten werden.",
                "No es posible unirse a esta partida.", "Impossibile partecipare a questa partita." } },
            { "Can't connect to the host.", new[] { "Impossible de se connecter à l'hôte.", "Keine Verbindung zum Host möglich.",
                "No se puede conectar con el anfitrión.", "Impossibile connettersi all'host." } },
            { "Can't host a duel on this network.", new[] { "Impossible d'héberger un duel sur ce réseau.",
                "In diesem Netzwerk kann kein Duell gehostet werden.", "No se puede hospedar un duelo en esta red.",
                "Impossibile ospitare un duello su questa rete." } },
            { "Couldn't connect to the other player.", new[] { "Impossible de se connecter à l'autre joueur.",
                "Keine Verbindung zum anderen Spieler möglich.", "No se ha podido conectar con el otro jugador.",
                "Impossibile connettersi all'altro giocatore." } },
            { "Host: ", new[] { "Hôte : ", "Host: ", "Anfitrión: ", "Host: " } },
            { "Guest: ", new[] { "Invité : ", "Gast: ", "Invitado: ", "Ospite: " } },
            { "Different version", new[] { "Version différente", "Andere Version", "Versión diferente", "Versione diversa" } },
            { "Enter Address", new[] { "Saisir l'adresse", "Adresse eingeben", "Introducir dirección", "Inserisci indirizzo" } },
            { "Enter IP Address", new[] { "Saisir l'adresse IP", "IP-Adresse eingeben", "Introducir dirección IP", "Inserisci indirizzo IP" } },
            { "Room IP:", new[] { "IP du lobby :", "Lobby-IP:", "IP de la sala:", "IP della sala:" } },
            { "The Room IP the host's lobby shows:", new[] { "L'IP du lobby affichée chez l'hôte :", "Die Lobby-IP, die der Host in seiner Lobby sieht:",
                "La IP de la sala que muestra el anfitrión:", "L'IP della sala mostrata dall'host:" } },
            { "Player", new[] { "Joueur", "Spieler", "Jugador", "Giocatore" } },
            { "seconds", new[] { "secondes", "Sekunden", "segundos", "secondi" } },
            { "This duel is full or has already started.", new[] { "Ce duel est complet ou a déjà commencé.",
                "Dieses Duell ist voll oder hat schon begonnen.", "Este duelo está completo o ya ha empezado.",
                "Questo duello è al completo o è già iniziato." } },
            { "This Peg Party is full or has already started.", new[] { "Cette Peggle Party est complète ou a déjà commencé.",
                "Diese Peggle-Party ist voll oder hat schon begonnen.", "Esta Peggle Party está completa o ya ha empezado.",
                "Questa Peggle Party è al completo o è già iniziata." } },
            { "Ban Player", new[] { "Bannir joueur", "Spieler sperren", "Vetar jugador", "Blocca il giocatore" } },
            { "You've been banned from this room.", new[] { "Tu as été banni de ce lobby.", "Du wurdest für diese Lobby gesperrt.",
                "Te han prohibido la entrada a esta sala.", "Sei stato bloccato in questa sala." } },
            { "The other player has left the game.", new[] { "L'autre joueur a quitté la partie.", "Der andere Spieler hat das Spiel verlassen.",
                "El otro jugador ha abandonado la partida.", "L'altro giocatore ha abbandonato la partita." } },
            { "The host has left the game.", new[] { "L'hôte a quitté la partie.", "Der Host hat das Spiel verlassen.",
                "El anfitrión ha abandonado la partida.", "L'host ha abbandonato la partita." } },
            { "A player has left the game.", new[] { "Un joueur a quitté la partie.", "Ein Spieler hat das Spiel verlassen.",
                "Un jugador ha abandonado la partida.", "Un giocatore ha abbandonato la partita." } },
            { "A player lost the connection.", new[] { "Un joueur a perdu la connexion.", "Ein Spieler hat die Verbindung verloren.",
                "Un jugador ha perdido la conexión.", "Un giocatore ha perso la connessione." } },
            { "Everyone else has left the game.", new[] { "Tous les autres joueurs ont quitté la partie.", "Alle anderen haben das Spiel verlassen.",
                "Todos los demás han abandonado la partida.", "Tutti gli altri hanno abbandonato la partita." } },
            { "The other player's game doesn't understand this one.", new[] { "Le jeu de l'autre joueur ne comprend pas celui-ci.",
                "Das Spiel des anderen Spielers versteht dieses nicht.", "El juego del otro jugador no entiende este.",
                "Il gioco dell'altro giocatore non riconosce questo." } },
            { "The other player's game sent an invalid message.", new[] { "Le jeu de l'autre joueur a envoyé un message non valide.",
                "Das Spiel des anderen Spielers hat eine ungültige Nachricht gesendet.", "El juego del otro jugador ha enviado un mensaje no válido.",
                "Il gioco dell'altro giocatore ha inviato un messaggio non valido." } },
            { "The other player's game sent something this one doesn't understand.", new[] {
                "Le jeu de l'autre joueur a envoyé quelque chose que celui-ci ne comprend pas.",
                "Das Spiel des anderen Spielers hat etwas gesendet, das dieses nicht versteht.",
                "El juego del otro jugador ha enviado algo que este no entiende.",
                "Il gioco dell'altro giocatore ha inviato qualcosa che questo non riconosce." } },
            { "The guest doesn't have the level the host picked.", new[] { "L'invité n'a pas le niveau choisi par l'hôte.",
                "Der Gast hat das Level nicht, das der Host gewählt hat.", "El invitado no tiene el nivel que ha elegido el anfitrión.",
                "L'ospite non ha il livello scelto dall'host." } },
            { "The selected level is unavailable.", new[] { "Le niveau choisi n'est pas disponible.", "Das gewählte Level ist nicht verfügbar.",
                "El nivel seleccionado no está disponible.", "Il livello selezionato non è disponibile." } },
            { "Unable to read the selected custom level.", new[] { "Impossible de lire le niveau personnalisé choisi.",
                "Das gewählte eigene Level kann nicht gelesen werden.", "No se puede leer el nivel personalizado seleccionado.",
                "Impossibile leggere il livello personalizzato selezionato." } },
            { "Only the host can change settings.", new[] { "Seul l'hôte peut modifier les réglages.", "Nur der Host kann die Einstellungen ändern.",
                "Solo el anfitrión puede cambiar los ajustes.", "Solo l'host può modificare le impostazioni." } },
            { "Waiting for players...", new[] { "En attente des joueurs...", "Wartet auf Spieler ...", "Esperando jugadores...", "In attesa dei giocatori..." } },
            { "Waiting for the host...", new[] { "En attente de l'hôte...", "Wartet auf den Host ...", "Esperando al anfitrión...", "In attesa dell'host..." } },
            { "Waiting...", new[] { "En attente...", "Wartet ...", "Esperando...", "In attesa..." } },
            { "Back to Lobby", new[] { "Retour au lobby", "Zurück zur Lobby", "Volver al punto de encuentro", "Torna alla sala d'attesa" } },
            { "Hover a player to view their board.", new[] { "Survole un joueur pour voir son tableau.",
                "Zeige auf einen Spieler, um sein Spielfeld zu sehen.", "Pasa el ratón sobre un jugador para ver su tablero.",
                "Passa il mouse su un giocatore per vederne la griglia." } },
            { "Tap a player to view their board.", new[] { "Touche un joueur pour voir son tableau.",
                "Tippe auf einen Spieler, um sein Spielfeld zu sehen.", "Pulsa un jugador para ver su tablero.",
                "Tocca un giocatore per vederne la griglia." } },
            // (Ready: the Xbox's Prêt / Bereit / Preparado / Pronto.)
            { "Click Ready When Ready", new[] { "Clique sur Prêt quand tu es prêt", "Klicke auf Bereit, wenn du bereit bist.",
                "Haz clic en Preparado cuando quieras empezar", "Fai clic su Pronto quando tutto è pronto" } },
            { "Tap Ready When Ready", new[] { "Touche Prêt quand tu es prêt", "Tippe auf Bereit, wenn du bereit bist.",
                "Pulsa Preparado cuando quieras empezar", "Tocca Pronto quando tutto è pronto" } },

            // ---- Extra Options' Save Data page (ThunderballApp.SaveData). Players are joueurs / Spieler / jugadores / giocatori.
            { "Save Data Options", new[] { "Options de sauvegarde", "Spielstand-Optionen", "Opciones de guardado", "Opzioni salvataggio" } },
            { "Save Data", new[] { "Sauvegardes", "Spielstände", "Datos guardados", "Salvataggi" } },
            { "Import Save Data", new[] { "Importer une sauvegarde", "Spielstand importieren", "Importar datos", "Importa salvataggio" } },
            { "Export Save Data", new[] { "Exporter une sauvegarde", "Spielstand exportieren", "Exportar datos", "Esporta salvataggio" } },
            // (Worded as the shipped "Select Player One": Choisis le joueur 1, Spieler eins wählen, Selecciona al jugador 1, Seleziona giocatore uno.)
            { "Select Player", new[] { "Choisis un joueur", "Spieler wählen", "Selecciona un jugador", "Seleziona giocatore" } },
            { "Export Complete", new[] { "Exportation terminée", "Export abgeschlossen", "Exportación completada", "Esportazione completata" } },
            { "'%S' has been exported.", new[] { "'%S' a été exporté.", "'%S' wurde exportiert.", "Se ha exportado a '%S'.", "'%S' è stato esportato." } },
            { "Export Failed", new[] { "Échec de l'exportation", "Export fehlgeschlagen", "Error al exportar", "Esportazione non riuscita" } },
            { "The save data couldn't be written there.", new[] { "Impossible d'enregistrer la sauvegarde à cet endroit.",
                "Der Spielstand konnte dort nicht gespeichert werden.", "No se han podido guardar los datos ahí.",
                "Impossibile salvare i dati in quella posizione." } },
            { "Import Failed", new[] { "Échec de l'importation", "Import fehlgeschlagen", "Error al importar", "Importazione non riuscita" } },
            { "The file couldn't be opened.", new[] { "Impossible d'ouvrir le fichier.", "Die Datei konnte nicht geöffnet werden.",
                "No se ha podido abrir el archivo.", "Impossibile aprire il file." } },
            { "This file isn't Peggle Enhanced save data.", new[] { "Ce fichier n'est pas une sauvegarde de Peggle Enhanced.",
                "Diese Datei ist kein Spielstand von Peggle Enhanced.", "Este archivo no contiene datos guardados de Peggle Enhanced.",
                "Questo file non è un salvataggio di Peggle Enhanced." } },
            { "This save data is from a newer version of Peggle Enhanced. Update the game to import it.", new[] {
                "Cette sauvegarde vient d'une version plus récente de Peggle Enhanced. Mets le jeu à jour pour l'importer.",
                "Dieser Spielstand stammt aus einer neueren Version von Peggle Enhanced. Aktualisiere das Spiel, um ihn zu importieren.",
                "Estos datos son de una versión más reciente de Peggle Enhanced. Actualiza el juego para importarlos.",
                "Questo salvataggio proviene da una versione più recente di Peggle Enhanced. Aggiorna il gioco per importarlo." } },
            { "Import User", new[] { "Importer un joueur", "Spieler importieren", "Importar jugador", "Importa giocatore" } },
            { "'%S' is already taken. Please enter another name.", new[] { "'%S' est déjà pris. Saisis un autre nom.",
                "'%S' ist schon vergeben. Bitte gib einen anderen Namen ein.", "'%S' ya existe. Escribe otro nombre.",
                "'%S' è già in uso. Inserisci un altro nome." } },
            { "Import Complete", new[] { "Importation terminée", "Import abgeschlossen", "Importación completada", "Importazione completata" } },
            { "'%S' has been imported.", new[] { "'%S' a été importé.", "'%S' wurde importiert.", "Se ha importado a '%S'.", "'%S' è stato importato." } },
            { "The save data couldn't be added.", new[] { "Impossible d'ajouter la sauvegarde.", "Der Spielstand konnte nicht hinzugefügt werden.",
                "No se han podido añadir los datos.", "Impossibile aggiungere il salvataggio." } },
        };

        /// <summary>
        /// The port's strings an Xbox string stands for, by its Xbox key ("SCORE: " shows the Xbox's "Score: "): the
        /// translation trimmed, uppercased for an uppercase original (or sentence-cased for an Xbox all-caps one shown in
        /// mixed case), with the original's trailing space and full stop.
        /// </summary>
        private static readonly Dictionary<string, string> XBOX_ALIASES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "WINS: ", "WINS:" },
            { "SCORE: ", "Score: " },
            { "SCORE:", "Score:" },
            { "SHOTS:", "Shots:" },
            { "FEVER:", "Fevers:" },
            { "DUEL OPTIONS", "Duel Options" },
            { "Done", "DONE" },
            { "Players", "PLAYERS" },
            { "Sound OPTIONS", "Sound Options" },
            { "Fever Volume", "Fever Volume" },
            { "Shot Clock Limit:", "Shot Clock Limit: " },
            { "has left the game.", "has left the game." },
            { "You've been kicked!", "You've been kicked!" },
            { "Pick Level", "Pick a Level" },
            { "Multiplayer", "Multi Player" },
            { "How To Play", "How to Play" },
            { "Color Options", "Color OPTIONS" },
        };

        /// <summary>Adds PORT_STRINGS_2, the Xbox tables and XBOX_ALIASES to mPopLoc, for English it doesn't translate yet.</summary>
        private void AddPortStrings()
        {
            Dictionary<string, string> aStrings = mPopLoc.mStrings;
            int aLanguage = (int)Constants.Language - 1;
            foreach (KeyValuePair<string, string[]> aString in PORT_STRINGS_2)
            {
                aStrings.TryAdd(aString.Key, aString.Value[aLanguage]);
            }
            XboxStrings.Apply(aStrings);
            foreach (KeyValuePair<string, string> anAlias in XBOX_ALIASES)
            {
                string aLocal = XboxStrings.Local(anAlias.Value);
                if (aLocal == null || aStrings.ContainsKey(anAlias.Key))
                {
                    continue;
                }
                string anOriginal = anAlias.Key;
                string anXboxEnglish = XboxStrings.English(anAlias.Value) ?? anAlias.Value;
                string aText = aLocal.Trim();
                if (anOriginal.ToUpperInvariant() == anOriginal)
                {
                    aText = aText.ToUpperInvariant();
                }
                else if (anXboxEnglish.ToUpperInvariant() == anXboxEnglish && aText.Length > 1)
                {
                    aText = aText.Substring(0, 1).ToUpperInvariant() + aText.Substring(1).ToLowerInvariant();
                }
                string aTrimmed = anOriginal.TrimEnd();
                if (aTrimmed.EndsWith(".") && !aText.EndsWith("."))
                {
                    aText += ".";
                }
                aStrings.TryAdd(anOriginal, aText + anOriginal.Substring(aTrimmed.Length));
            }
        }
    }
}
