# NightBloom 2.2.1 — Guide rapide / Quick guide

## Français

NightBloom (anciennement HDR Game Switcher) pilote le HDR global de Windows écran par écran et peut l’activer ou le désactiver automatiquement quand un jeu configuré démarre. Il ne modifie pas l’option HDR propre à un jeu.

### Démarrer

1. Lancez `NightBloom.exe` : c’est le seul fichier nécessaire. Aucune installation de .NET, aucun accès Internet et aucun droit administrateur ne sont requis.
2. Si Windows SmartScreen affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis **Exécuter quand même** (l’exécutable n’est pas signé).
3. Au premier lancement, NightBloom indique quels écrans prennent en charge le HDR. Cette vérification ne change rien et peut être refaite dans **Réglages → Vérifier mes écrans**.
4. Activez le HDR d’un écran depuis la page **Écrans**, ou ajoutez un jeu depuis la page **Jeux** (bouton, ou glisser-déposer d’un `.exe` dans la fenêtre).

L’interface suit la langue de Windows (français si Windows est en français, sinon anglais); elle se change dans **Réglages → Interface → Langue**. Un bref écran noir ou un clignotement est normal pendant la bascule HDR.

### Raccourci et zone de notification

- raccourci par défaut : `Ctrl + Shift + H` (Maj sur un clavier français; bascule le HDR de l’écran du raccourci);
- double-clic sur l’icône de notification : ouvrir la fenêtre;
- clic droit sur l’icône : activer, désactiver ou basculer le HDR;
- **Quitter** dans ce menu arrête la surveillance proprement et restaure l’état HDR si nécessaire.

### Fichiers et confidentialité

- réglages et profils : `%LocalAppData%\NightBloom\settings.json`;
- journaux : `%LocalAppData%\NightBloom\Logs\`.

Les réglages d’une ancienne installation de HDR Game Switcher sont importés automatiquement. Rien n’est envoyé sur Internet.

### Désinstaller

1. Dans **Réglages**, désactivez **Démarrer avec Windows**.
2. Quittez NightBloom depuis l’icône de notification (**Quitter**).
3. Supprimez `NightBloom.exe`, puis, si vous le souhaitez, le dossier `%LocalAppData%\NightBloom`.

### Ligne de commande

- `NightBloom.exe --diagnostic` : affiche la version de Windows, l’API HDR utilisée et l’état de chaque écran, sans rien modifier.
- `NightBloom.exe --export-licenses <dossier>` : extrait ce guide, `COMPATIBILITY.txt` et les licences tierces. Un fichier existant n’est jamais écrasé.

## English

NightBloom (formerly HDR Game Switcher) controls the Windows global HDR setting for each monitor and can turn it on or off automatically when a configured game starts. It does not change a game’s own in-game HDR setting.

### Getting started

1. Run `NightBloom.exe`: it is the only file you need. No .NET installation, Internet access or administrator rights are required.
2. If Windows SmartScreen shows “Windows protected your PC”, click **More info**, then **Run anyway** (the executable is not signed).
3. On first launch, NightBloom shows which displays support HDR. This check changes nothing and can be run again from **Settings → Check my displays**.
4. Turn HDR on for a display from the **Displays** page, or add a game from the **Games** page (button, or drag and drop an `.exe` onto the window).

The interface follows the Windows language (French if Windows is in French, otherwise English); change it in **Settings → Interface → Language**. A brief black screen or flicker is normal while HDR switches.

### Shortcut and notification area

- default shortcut: `Ctrl + Shift + H` (toggles HDR on the shortcut display);
- double-click the notification icon: open the window;
- right-click the icon: turn HDR on, off, or toggle it;
- **Quit** in that menu stops monitoring cleanly and restores the HDR state if needed.

### Files and privacy

- settings and profiles: `%LocalAppData%\NightBloom\settings.json`;
- logs: `%LocalAppData%\NightBloom\Logs\`.

Settings from a previous HDR Game Switcher installation are imported automatically. Nothing is sent over the Internet.

### Uninstall

1. In **Settings**, turn off **Start with Windows**.
2. Quit NightBloom from the notification icon (**Quit**).
3. Delete `NightBloom.exe`, then, if you wish, the `%LocalAppData%\NightBloom` folder.

### Command line

- `NightBloom.exe --diagnostic`: shows the Windows version, the HDR API in use and the state of each display, without changing anything.
- `NightBloom.exe --export-licenses <folder>`: extracts this guide, `COMPATIBILITY.txt` and the third-party licenses. An existing file is never overwritten.
