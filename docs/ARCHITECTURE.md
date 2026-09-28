# Architecture

L’interface WPF ne contient pas de logique Win32 ni de règles de profils. Les dépendances sont composées dans `App.xaml.cs` sans conteneur externe.

```text
MainWindow / Tray / Hotkey
          │
          ├── IDisplayService ── QueryDisplayConfig + noms des cibles
          ├── IHdrService ────── DisplayConfigGet/SetDeviceInfo
          ├── ISettingsService ─ JSON atomique
          └── IStartupService ── clé Run de l’utilisateur

GameProcessMonitor ─ événements démarrage/arrêt ─> ProfileExecutionCoordinator
                                                   ├── IDisplayService
                                                   └── IHdrService
```

`ProfileExecutionCoordinator` sérialise les transitions avec un sémaphore. Il conserve, par identifiant de moniteur, l’état initial et la pile logique des profils actifs. Cette classe n’a aucune dépendance WPF et se teste avec des doublures.

Le moniteur de processus n’émet un événement qu’au passage arrêté→actif ou actif→arrêté. Plusieurs processus correspondant au même exécutable sont donc traités comme une seule session de jeu.
