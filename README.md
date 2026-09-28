# NightBloom

NightBloom (anciennement HDR Game Switcher) est une application Windows 11 légère qui lit et modifie le HDR global de Windows, moniteur par moniteur, et peut appliquer automatiquement une politique HDR lorsqu’un jeu configuré démarre. Elle est écrite en C#/.NET 8 avec WPF et ne nécessite ni connexion Internet à l’exécution, ni droits administrateur dans un usage normal.

> L’application contrôle l’état HDR géré par Windows pour l’écran choisi. Elle ne contrôle pas l’option HDR propre au moteur ou au menu graphique d’un jeu.

## Fonctionnalités

- détection des moniteurs actifs et de l’écran principal ;
- état et compatibilité HDR relus avec les API CCD de Windows ;
- activation, désactivation et bascule par moniteur ;
- profils `.exe` avec action au lancement et restauration à la fermeture ;
- arbitrage déterministe de plusieurs jeux simultanés ;
- raccourci global configurable (`Ctrl+Shift+H` par défaut) ;
- icône et commandes rapides dans la zone de notification ;
- démarrage automatique dans le contexte de l’utilisateur courant ;
- configuration JSON atomique et journaux locaux ;
- diagnostic en ligne de commande ;
- exécutable autonome `win-x64` publiable en un fichier.

### Interface

- navigation latérale (Écrans, Jeux, Réglages) et raccourcis `Ctrl+1` à `Ctrl+3`, `F5`, `Ctrl+N` ;
- vue d’ensemble : écrans actifs, HDR activé, jeux surveillés et jeu en cours ;
- cartes d’écran numérotées comme « Identifier », avec choix de l’écran du raccourci en un clic ;
- cartes de jeux avec l’icône réelle de l’exécutable, pause, modification et suppression directes ;
- ajout d’un jeu par glisser-déposer d’un `.exe` dans la fenêtre ;
- relecture automatique de l’état HDR au retour dans la fenêtre et après un changement d’affichage Windows ;
- icônes [Lucide](https://lucide.dev), régénérables avec `scripts\generate-lucide-icons.ps1`.

Une brève extinction ou un clignotement de l’écran est normal pendant un changement HDR.

## Captures

Captures à ajouter après validation visuelle sur les écrans physiques ciblés :

- tableau de bord avec plusieurs écrans ;
- éditeur de profil ;
- menu de la zone de notification ;
- page Paramètres.

## Prérequis de développement

- Windows 11 64 bits ;
- SDK .NET 8 x64 (`dotnet --list-sdks` doit afficher une version `8.0.x`) ;
- PowerShell 5.1 ou plus récent.

Le Windows SDK n’est pas requis pour compiler les déclarations P/Invoke déjà présentes, mais son fichier `wingdi.h` est la référence à utiliser pour contrôler les structures lors d’une mise à jour. Les structures modernes HDR correspondent au SDK Windows 11 24H2 ou plus récent.

Si le SDK .NET 8 manque, installation officielle avec WinGet :

```powershell
winget install Microsoft.DotNet.SDK.8
```

## Structure

```text
NightBloom.sln
├── src/NightBloom/
│   ├── Interop/                 déclarations Win32 CCD
│   ├── Models/                  moniteurs, profils et paramètres
│   ├── Services/                HDR, affichage, processus, persistance, tray, raccourci
│   ├── Themes/                  thème, icônes Lucide générées (Icons.xaml)
│   ├── App.xaml(.cs)            palette NightBloom, styles, composition et cycle de vie
│   ├── MainWindow.xaml(.cs)     interface principale
│   ├── ConfirmDialog.xaml(.cs)  confirmations aux couleurs de l’application
│   └── ProfileDialog.xaml(.cs)  éditeur de profil
├── tests/NightBloom.Tests/ exécutable de tests sans dépendance externe
├── scripts/build.ps1            build, tests et publication
├── scripts/generate-icon.ps1    NightBloom.ico depuis Assets/NightBloom_v2.png
├── scripts/generate-lucide-icons.ps1  Themes/Icons.xaml depuis Lucide
└── artifacts/publish/win-x64/   résultat publié (généré)
```

## Compiler et tester

Depuis la racine du dépôt :

```powershell
dotnet build NightBloom.sln -c Debug
dotnet run --project tests/NightBloom.Tests/NightBloom.Tests.csproj -c Debug --no-restore
```

Le projet de tests est un lanceur unitaire autonome afin de ne pas ajouter de framework NuGet au logiciel. Il retourne le code `0` si tous les tests réussissent et teste uniquement des doublures de HDR : il ne change jamais le véritable état HDR de la machine.

La chaîne complète peut être exécutée avec :

```powershell
.\scripts\build.ps1
```

Elle crée également le paquet portable vérifié `artifacts\package\NightBloom-v2.0.0-win-x64.zip`.

## Publication autonome

Commande exacte :

```powershell
dotnet publish src/NightBloom/NightBloom.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true -o artifacts/publish/win-x64
```

L’exécutable final se trouve dans `artifacts/publish/win-x64/NightBloom.exe`. Il peut être copié et lancé sans installation séparée de .NET.

### Paquet portable

Le paquet transmissible peut aussi être produit indépendamment avec :

```powershell
.\scripts\package-portable.ps1 -Version 2.0.0
```

Cette commande autonome publie l’exécutable dans `artifacts\publish\v2.0.0\win-x64`. Le ZIP contient uniquement `NightBloom.exe`, `README-utilisateur.md`, `COMPATIBILITE.txt` et `SHA256SUMS.txt`. Le script extrait ensuite le ZIP dans un dossier temporaire, contrôle sa liste de fichiers, refuse les extensions de développement, vérifie toutes les sommes SHA-256 et lance le diagnostic depuis la copie extraite. Le dossier temporaire est supprimé après la vérification.

La version 2.0.0 est volontairement **non signée**. Aucun certificat auto-signé, de test ou non fiable n’est utilisé ; un avertissement SmartScreen est donc possible jusqu’à ce qu’une réputation ou une signature de confiance soit disponible.

## API HDR et compatibilité

L’application énumère les chemins actifs avec `GetDisplayConfigBufferSizes` et `QueryDisplayConfig`, puis obtient les noms avec `DisplayConfigGetDeviceInfo`.

- Windows 11 24H2 (build 26100) et versions plus récentes : `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2` et `DISPLAYCONFIG_SET_HDR_STATE` ; les indicateurs HDR et WCG sont donc distincts.
- Windows 11 antérieur : repli sur `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO` et `DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE`.

Chaque écriture est suivie de plusieurs relectures auprès de Windows. Une opération n’est annoncée comme réussie que si l’état relu correspond à la demande. Les tailles critiques des structures P/Invoke sont également validées au démarrage.

### Diagnostic

Dans PowerShell ou l’invite de commandes :

```powershell
.\artifacts\publish\win-x64\NightBloom.exe --diagnostic
```

Le diagnostic affiche la version réelle de Windows, l’API choisie, le nom et l’identifiant de chaque écran actif, sa compatibilité et son état HDR. Il ne change aucun réglage.

## Profils de jeux

Un profil conserve le chemin absolu de l’exécutable, le moniteur ciblé, l’action au lancement, l’option de restauration et son activation individuelle. La surveillance prend un instantané des processus à l’intervalle configuré (3 secondes par défaut) et ne réécrit pas continuellement le même état.

Le chemin complet est comparé lorsqu’il est accessible. Si Windows refuse la lecture du chemin, une correspondance par nom n’est acceptée que lorsqu’un seul profil actif utilise ce nom d’exécutable ; le statut devient alors « Inaccessible » et le repli est journalisé. Cette règle réduit les faux positifs.

### Jeux simultanés

La règle est la suivante, séparément pour chaque moniteur :

1. l’état réel est mémorisé lorsque le premier profil démarre ;
2. le dernier profil démarré dont l’action n’est pas « Ne rien modifier » a priorité ;
3. à sa fermeture, le profil explicite encore actif le plus récent reprend la priorité ;
4. aucun ancien état n’est restauré tant qu’un autre profil reste actif ;
5. après la fermeture du dernier profil, l’état initial est restauré si au moins un profil de cette session demandait la restauration.

Un changement manuel effectué pendant une session de jeux active est accepté et n’est pas constamment annulé. Il peut toutefois être remplacé au prochain démarrage/arrêt de profil, et l’état mémorisé avant le premier jeu reste la cible de restauration finale.

## Paramètres et journaux

- paramètres : `%LocalAppData%\NightBloom\settings.json` ;
- journaux : `%LocalAppData%\NightBloom\Logs\`.

Au premier lancement, les paramètres et profils de l’ancien dossier `%LocalAppData%\HDRGameSwitcher` sont repris automatiquement, ainsi que le démarrage avec Windows.

Les paramètres sont écrits dans un fichier temporaire du même dossier, vidés sur disque puis remplacés atomiquement. Les journaux incluent les démarrages, fermetures, écrans, appels HDR, codes Win32, processus, restaurations et exceptions. Les chemins complets des jeux ne sont pas recopiés dans les journaux.

Le démarrage automatique utilise uniquement `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, puis relit la valeur pour confirmer le résultat. Aucun privilège administrateur n’est demandé.

## Limites connues

- Sous Windows 11 antérieur à 24H2, l’ancienne API expose « couleur avancée » et peut confondre un écran WCG uniquement avec un écran HDR ; l’interface indique le résultat disponible via cette API historique.
- Une session Bureau à distance ne donne généralement pas accès au contrôle HDR physique. L’application l’indique explicitement et refuse la bascule.
- Le pilote graphique et l’écran doivent exposer correctement les API CCD. Un code Win32 est journalisé dans le cas contraire.
- Un jeu très bref qui démarre et se ferme entre deux intervalles de détection peut ne pas être vu.
- L’écran ciblé doit rester connecté. S’il disparaît, la restauration est journalisée comme impossible plutôt que reportée vers un autre écran.
- L’application n’active ni Auto HDR par application, ni le HDR propre à un jeu, ni une API NVIDIA/AMD.

## Dépannage

1. Exécuter la commande `--diagnostic` et vérifier le build Windows et l’API sélectionnée.
2. Vérifier dans **Paramètres Windows > Système > Affichage > HDR** que le moniteur annonce la prise en charge HDR.
3. Désactiver une session Bureau à distance et tester dans la session locale de la machine.
4. Mettre à jour le pilote graphique depuis son fournisseur si `DisplayConfigGetDeviceInfo` renvoie une erreur.
5. Ouvrir les journaux depuis la page Réglages et relever le code Win32 exact.
6. Si le raccourci est indisponible, en choisir un autre : une autre application l’a probablement enregistré.
7. Si un profil affiche « Introuvable », sélectionner à nouveau son `.exe`. S’il affiche « Inaccessible », éviter d’avoir plusieurs profils partageant le même nom de fichier.

## Validation matérielle recommandée

À effectuer localement sur un PC Windows 11 relié à au moins un écran HDR :

1. Ouvrir **Paramètres Windows > Système > Affichage > HDR** sur le moniteur de test et noter l’état initial.
2. Lancer `NightBloom.exe --diagnostic` et confirmer le nom, l’identifiant, la compatibilité et l’état annoncés.
3. Lancer normalement l’application, cliquer **Activer le HDR**, accepter le bref écran noir, puis vérifier que Windows affiche HDR activé.
4. Cliquer **Désactiver**, puis vérifier l’état Windows et la relecture dans l’application.
5. Tester **Basculer** avec `Ctrl+Shift+H`, puis avec le menu de la zone de notification.
6. Ajouter comme profil un exécutable de test, choisir une action contraire à l’état courant et activer la restauration.
7. Lancer l’exécutable, attendre au plus l’intervalle configuré et vérifier le changement HDR ; le fermer et vérifier la restauration.
8. Répéter avec deux exécutables et des actions opposées afin de confirmer que le dernier lancé gagne et que le premier reprend la priorité quand le second ferme.
9. Fermer l’application avec un profil actif via **Quitter** dans la zone de notification et confirmer la restauration.
10. Tester enfin un moniteur secondaire, puis un débranchement/rebranchement, en contrôlant les journaux.

## Références Windows

- [DisplayConfigGetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfiggetdeviceinfo)
- [DisplayConfigSetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfigsetdeviceinfo)
- [DISPLAYCONFIG_DEVICE_INFO_TYPE](https://learn.microsoft.com/windows/win32/api/wingdi/ne-wingdi-displayconfig_device_info_type)
- [QueryDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig)

## Licence

Code du projet fourni sans dépendance tierce à l’exécution. Les icônes proviennent de [Lucide](https://lucide.dev) (licence ISC). Ajouter la licence de distribution souhaitée avant publication publique.
