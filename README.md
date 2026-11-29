# NightBloom

## Français

NightBloom (anciennement HDR Game Switcher) est une petite application Windows 11 qui lit et modifie le réglage HDR global de Windows, écran par écran, et peut appliquer automatiquement une règle HDR quand un jeu configuré démarre. Elle fonctionne hors ligne et sans droits administrateur.

> NightBloom pilote l’état HDR géré par Windows pour l’écran choisi. Il ne modifie pas l’option HDR du moteur ou du menu graphique d’un jeu.

### Télécharger

1. Téléchargez **`NightBloom.exe`** depuis la page **Releases** du dépôt GitHub (version 2.2.1). C’est le seul fichier à télécharger : pas de ZIP, pas d’installation, pas de .NET à installer.
2. Placez-le où vous voulez (par exemple `C:\Outils\NightBloom\`), puis double-cliquez dessus.

### Avertissement SmartScreen

L’exécutable n’est pas signé numériquement. Au premier lancement, Windows SmartScreen peut afficher « Windows a protégé votre ordinateur » : cliquez sur **Informations complémentaires**, puis sur **Exécuter quand même**. Ne le faites que si le fichier provient de la page Releases officielle.

### Utiliser

- **Premier lancement** : NightBloom indique quels écrans prennent en charge le HDR et s’il est activé. Rien n’est modifié; la vérification peut être refaite dans **Réglages → Vérifier mes écrans**.
- **Écrans** : activez ou désactivez le HDR de chaque écran; le mur d’écrans les dessine à leur format réel (orange = HDR activé) et un clic amène à la ligne correspondante; **Identifier** affiche un numéro sur chaque écran.
- **Jeux** : ajoutez un jeu (bouton ou glisser-déposer d’un `.exe`), choisissez l’écran et l’action au lancement (activer, désactiver, ne rien modifier). L’état d’origine est restauré à la fermeture du jeu.
- **Raccourci global** : `Ctrl+Shift+H` par défaut, modifiable dans **Réglages**; il bascule le HDR de l’écran du raccourci, même fenêtre masquée.
- **Zone de notification** : double-clic pour ouvrir, clic droit pour activer, désactiver ou basculer le HDR, **Quitter** pour arrêter proprement (avec restauration).
- **Langue** : au premier lancement, celle de Windows (français si Windows est en français, sinon anglais); modifiable dans **Réglages → Interface → Langue** et mémorisée.
- Un bref écran noir ou un clignotement est normal pendant une bascule HDR.

### Où sont mes données

- réglages et profils : `%LocalAppData%\NightBloom\settings.json`;
- journaux : `%LocalAppData%\NightBloom\Logs\`;
- démarrage avec Windows (si activé) : valeur `NightBloom` de `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Si vous déplacez `NightBloom.exe`, l’entrée est mise à jour au lancement suivant.

Les réglages d’une ancienne installation de HDR Game Switcher (`%LocalAppData%\HDRGameSwitcher`) sont importés automatiquement. Rien n’est envoyé sur Internet.

### Désinstaller

1. Dans **Réglages**, désactivez **Démarrer avec Windows**.
2. Quittez NightBloom depuis l’icône de notification (**Quitter**).
3. Supprimez `NightBloom.exe`, puis, si vous le souhaitez, le dossier `%LocalAppData%\NightBloom`.

### Ligne de commande

- `NightBloom.exe --diagnostic` : version de Windows, API HDR utilisée, nom, ID, compatibilité et état HDR de chaque écran, dans la langue de l’interface. Ne modifie rien.
- `NightBloom.exe --export-licenses <dossier>` : extrait le guide (`README-user.md`), `COMPATIBILITY.txt`, `THIRD-PARTY-NOTICES.txt` et `Lucide-LICENSE.txt` intégrés à l’EXE. Refuse d’écraser un fichier existant (code de sortie `1`).

### Dépannage

1. Lancez `NightBloom.exe --diagnostic` et vérifiez la build de Windows et l’API choisie.
2. Dans **Paramètres Windows → Système → Écran → HDR**, vérifiez que l’écran annonce la prise en charge du HDR.
3. Quittez toute session Bureau à distance et testez dans la session locale.
4. Mettez à jour le pilote graphique si `DisplayConfigGetDeviceInfo` renvoie une erreur.
5. Ouvrez les journaux depuis **Réglages** et notez le code Win32 exact.
6. Si le raccourci est indisponible, choisissez-en un autre : une autre application l’utilise probablement.
7. Profil « Introuvable » : resélectionnez son `.exe`. « Inaccessible » : évitez plusieurs profils partageant le même nom de fichier.

### Développement

#### Prérequis

- Windows 11 64 bits;
- SDK .NET 8 x64 (`dotnet --list-sdks` doit lister une version `8.0.x`; `winget install Microsoft.DotNet.SDK.8`);
- PowerShell 5.1 ou plus récent.

Le SDK Windows n’est pas nécessaire; son fichier `wingdi.h` sert de référence pour vérifier les structures P/Invoke (structures HDR modernes : SDK Windows 11 24H2 ou plus récent).

#### Structure

```text
NightBloom.sln
├── src/NightBloom/
│   ├── Interop/                 déclarations Win32 CCD
│   ├── Localization/            textes FR/EN (mêmes clés), Loc
│   ├── Models/                  écrans, profils, réglages
│   ├── Services/                HDR, écrans, processus, réglages, démarrage, licences, bilan HDR
│   ├── Themes/                  thème, icônes Lucide générées (Icons.xaml)
│   ├── App.xaml(.cs)            palette, styles, composition, cycle de vie, options de ligne de commande
│   ├── MainWindow.xaml(.cs)     interface principale
│   ├── FirstRunDialog.xaml(.cs) vérification HDR des écrans
│   ├── ConfirmDialog.xaml(.cs)  confirmations
│   └── ProfileDialog.xaml(.cs)  éditeur de profil
├── packaging/                   guide, compatibilité et licences intégrés à l’EXE
├── tests/NightBloom.Tests/      exécuteur de tests sans dépendance externe
├── scripts/build.ps1            build, tests, publication et vérifications
├── scripts/package-portable.ps1 publication et vérification de l’EXE unique
├── scripts/generate-icon.ps1    NightBloom.ico depuis Assets/NightBloom_v2.png
├── scripts/generate-lucide-icons.ps1  Themes/Icons.xaml depuis Lucide
└── artifacts/portable/          NightBloom.exe publié (généré)
```

#### Build et tests

```powershell
dotnet build NightBloom.sln -c Debug
dotnet run --project tests/NightBloom.Tests/NightBloom.Tests.csproj
```

Les tests utilisent uniquement des doubles HDR et un faux registre : ils ne modifient jamais l’état HDR réel ni le démarrage automatique. Code de sortie `0` si tout réussit. Le test `DictionariesHaveSameKeys` échoue si les dictionnaires FR et EN n’ont pas exactement les mêmes clés.

#### Publication

```powershell
.\scripts\build.ps1
```

Le script compile, lance les tests, publie en `win-x64` autonome (fichier unique compressé, ReadyToRun, sans `.pdb`, sans découpage), puis vérifie que `artifacts\portable` contient **uniquement** `NightBloom.exe`, que sa version est correcte, qu’il porte le marqueur de build portable (option cachée `--startup-diagnostics <fichier>` → `portable=true`; une build `dotnet build` répond `portable=false` et ne touche jamais à l’entrée Run), que `--export-licenses` fonctionne puis refuse d’écraser, et que `--diagnostic` réussit. Il affiche ensuite la taille et la somme SHA-256 de l’EXE. `.\scripts\package-portable.ps1` refait seulement la publication et les vérifications.

La version 2.2.1 n’est volontairement **pas signée** : aucun certificat auto-signé ou de test n’est utilisé.

#### API HDR

Les chemins actifs sont énumérés avec `GetDisplayConfigBufferSizes` et `QueryDisplayConfig`, les noms obtenus avec `DisplayConfigGetDeviceInfo`.

- Windows 11 24H2 (build 26100) et plus : `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2` et `DISPLAYCONFIG_SET_HDR_STATE` (HDR et WCG distincts).
- Windows 11 antérieur : repli sur `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO` et `DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE`.

Chaque écriture est suivie de relectures; une opération n’est déclarée réussie que si l’état relu correspond à la demande. Les tailles des structures P/Invoke critiques sont validées au démarrage.

#### Profils et jeux simultanés

Un profil enregistre le chemin absolu de l’exécutable, l’écran ciblé, l’action au lancement, l’option de restauration et son activation. La surveillance prend un instantané des processus à l’intervalle configuré (3 s par défaut). Si Windows refuse la lecture du chemin, une correspondance par nom n’est acceptée que si un seul profil actif utilise ce nom (état « Inaccessible »).

Pour chaque écran : l’état réel est mémorisé au premier lancement de profil; le dernier profil lancé dont l’action n’est pas « Ne rien modifier » a priorité; à sa fermeture, le plus récent encore actif reprend la main; aucun état n’est restauré tant qu’un autre profil tourne; après le dernier, l’état initial est restauré si au moins un profil l’a demandé.

#### Limites connues

- Avant Windows 11 24H2, l’API historique peut confondre un écran seulement WCG avec un écran HDR.
- Une session Bureau à distance ne donne généralement pas accès au HDR physique; l’application le signale et refuse de basculer.
- Un jeu très bref, lancé et fermé entre deux intervalles de détection, peut être manqué.
- Si l’écran ciblé disparaît, la restauration est journalisée comme impossible plutôt que redirigée.
- Pas d’Auto HDR par application, ni de HDR propre aux jeux, ni d’API NVIDIA/AMD.

#### Licences

Aucune dépendance NuGet à l’exécution. L’EXE autonome intègre le runtime .NET 8 (licence MIT) et des icônes [Lucide](https://lucide.dev) (licence ISC); les textes complets sont dans `packaging/licenses/` et s’extraient avec `--export-licenses`.

#### Références Windows

- [DisplayConfigGetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfiggetdeviceinfo)
- [DisplayConfigSetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfigsetdeviceinfo)
- [DISPLAYCONFIG_DEVICE_INFO_TYPE](https://learn.microsoft.com/windows/win32/api/wingdi/ne-wingdi-displayconfig_device_info_type)
- [QueryDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig)

## English

NightBloom (formerly HDR Game Switcher) is a lightweight Windows 11 app that reads and changes the Windows global HDR setting, monitor by monitor, and can automatically apply an HDR policy when a configured game starts. It works offline and without administrator rights.

> NightBloom controls the Windows-managed HDR state for the selected display. It does not control the HDR option of a game’s engine or graphics menu.

### Download

1. Download **`NightBloom.exe`** from the GitHub repository’s **Releases** page (version 2.2.1). It is the only file to download: no ZIP, no installer, no .NET to install.
2. Put it wherever you like (for example `C:\Tools\NightBloom\`), then double-click it.

### SmartScreen warning

The executable is not digitally signed. On first launch, Windows SmartScreen may show “Windows protected your PC”: click **More info**, then **Run anyway**. Only do so if the file comes from the official Releases page.

### Use

- **First launch**: NightBloom shows which displays support HDR and whether it is on. Nothing is changed; run the check again from **Settings → Check my displays**.
- **Displays**: turn HDR on or off for each display; the display wall draws them at their real shape (orange = HDR on) and a click jumps to the matching row; **Identify** shows a number on each screen.
- **Games**: add a game (button or drag and drop an `.exe`), choose the display and the launch action (turn on, turn off, leave unchanged). The original state is restored when the game exits.
- **Global shortcut**: `Ctrl+Shift+H` by default, configurable in **Settings**; it toggles HDR on the shortcut display, even with the window hidden.
- **Notification area**: double-click to open, right-click to turn HDR on, off or toggle it, **Quit** to stop cleanly (with restore).
- **Language**: on first launch, the Windows language (French if Windows is in French, otherwise English); change it in **Settings → Interface → Language**; the choice is remembered.
- A brief black screen or flicker is normal while HDR switches.

### Where is my data

- settings and profiles: `%LocalAppData%\NightBloom\settings.json`;
- logs: `%LocalAppData%\NightBloom\Logs\`;
- start with Windows (when enabled): `NightBloom` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. If you move `NightBloom.exe`, the entry is updated on the next launch.

Settings from a former HDR Game Switcher installation (`%LocalAppData%\HDRGameSwitcher`) are imported automatically. Nothing is sent over the Internet.

### Uninstall

1. In **Settings**, turn off **Start with Windows**.
2. Quit NightBloom from the notification icon (**Quit**).
3. Delete `NightBloom.exe`, then, if you wish, the `%LocalAppData%\NightBloom` folder.

### Command line

- `NightBloom.exe --diagnostic`: Windows version, HDR API in use, and the name, ID, capability and HDR state of each display, in the interface language. Changes nothing.
- `NightBloom.exe --export-licenses <folder>`: extracts the guide (`README-user.md`), `COMPATIBILITY.txt`, `THIRD-PARTY-NOTICES.txt` and `Lucide-LICENSE.txt` embedded in the EXE. Refuses to overwrite an existing file (exit code `1`).

### Troubleshooting

1. Run `NightBloom.exe --diagnostic` and check the Windows build and the selected API.
2. In **Windows Settings → System → Display → HDR**, check that the monitor reports HDR support.
3. Leave any Remote Desktop session and test in the local session.
4. Update the graphics driver if `DisplayConfigGetDeviceInfo` returns an error.
5. Open the logs from **Settings** and note the exact Win32 code.
6. If the shortcut is unavailable, pick another one: another app has probably registered it.
7. Profile “Not found”: select its `.exe` again. “Inaccessible”: avoid several profiles sharing the same file name.

### Development

#### Prerequisites

- Windows 11 64-bit;
- .NET 8 SDK x64 (`dotnet --list-sdks` must list an `8.0.x` version; `winget install Microsoft.DotNet.SDK.8`);
- PowerShell 5.1 or later.

The Windows SDK is not required; its `wingdi.h` file is the reference for checking the P/Invoke structures (modern HDR structures: Windows 11 24H2 SDK or later).

#### Structure

See the tree in the French section above: `src/NightBloom` (app), `packaging/` (guide, compatibility and licenses embedded in the EXE), `tests/NightBloom.Tests` (dependency-free test runner), `scripts/` (build, publish, icon generation) and `artifacts/portable/` (published `NightBloom.exe`, generated).

#### Build and test

```powershell
dotnet build NightBloom.sln -c Debug
dotnet run --project tests/NightBloom.Tests/NightBloom.Tests.csproj
```

Tests only use HDR test doubles and a fake registry: they never change the machine’s real HDR state or automatic startup. Exit code `0` when everything passes. `DictionariesHaveSameKeys` fails if the FR and EN dictionaries do not have exactly the same keys.

#### Publish

```powershell
.\scripts\build.ps1
```

The script builds, runs the tests, publishes a self-contained `win-x64` single compressed file (ReadyToRun, no `.pdb`, no trimming), then checks that `artifacts\portable` contains **only** `NightBloom.exe`, that its version is correct, that it carries the portable build marker (hidden `--startup-diagnostics <file>` option → `portable=true`; a `dotnet build` output answers `portable=false` and never touches the Run entry), that `--export-licenses` works and then refuses to overwrite, and that `--diagnostic` succeeds. It then prints the EXE size and SHA-256 checksum. `.\scripts\package-portable.ps1` only redoes the publish and checks.

Release 2.2.1 is deliberately **unsigned**: no self-signed or test certificate is used.

#### HDR APIs

Active paths are enumerated with `GetDisplayConfigBufferSizes` and `QueryDisplayConfig`; names come from `DisplayConfigGetDeviceInfo`.

- Windows 11 24H2 (build 26100) and later: `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2` and `DISPLAYCONFIG_SET_HDR_STATE` (separate HDR and WCG flags).
- Earlier Windows 11: falls back to `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO` and `DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE`.

Every write is followed by read-backs; an operation is reported as successful only when the state read back matches the request. Critical P/Invoke structure sizes are validated at startup.

#### Profiles and simultaneous games

A profile stores the executable’s absolute path, the target display, the launch action, the restore option and whether it is enabled. Monitoring snapshots processes at the configured interval (3 s by default). If Windows denies reading the path, a name match is accepted only when a single active profile uses that name (status “Inaccessible”).

Per display: the real state is remembered when the first profile starts; the most recently started profile whose action is not “Leave unchanged” wins; when it closes, the most recent one still running takes over; nothing is restored while another profile is running; after the last one, the initial state is restored if at least one profile asked for it.

#### Known limitations

- Before Windows 11 24H2, the legacy API may confuse a WCG-only display with an HDR display.
- A Remote Desktop session generally has no access to physical HDR; the app says so and refuses to toggle.
- A very short-lived game that starts and exits between two detection intervals may be missed.
- If the target display disappears, the restore is logged as impossible rather than redirected.
- No per-app Auto HDR, no in-game HDR, no NVIDIA/AMD API.

#### Licenses

No NuGet runtime dependency. The self-contained EXE bundles the .NET 8 runtime (MIT license) and [Lucide](https://lucide.dev) icons (ISC license); full texts are in `packaging/licenses/` and can be extracted with `--export-licenses`.

#### Windows references

- [DisplayConfigGetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfiggetdeviceinfo)
- [DisplayConfigSetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfigsetdeviceinfo)
- [DISPLAYCONFIG_DEVICE_INFO_TYPE](https://learn.microsoft.com/windows/win32/api/wingdi/ne-wingdi-displayconfig_device_info_type)
- [QueryDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig)

## Licence / License

Code sous licence MIT — voir [LICENSE](LICENSE). Les composants tiers gardent leur propre licence (voir les avis intégrés à l'EXE).

MIT-licensed — see [LICENSE](LICENSE). Third-party components keep their own licenses (see the notices embedded in the EXE).
