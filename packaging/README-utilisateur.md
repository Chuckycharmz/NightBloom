# NightBloom 2.0.0 — Guide rapide

NightBloom (anciennement HDR Game Switcher) contrôle le HDR global de Windows pour chaque moniteur et peut l’activer ou le désactiver automatiquement lorsqu’un jeu configuré démarre.

L’application ne modifie pas le réglage HDR interne des jeux.

## Démarrage

1. Extrayez intégralement le fichier ZIP dans un dossier de votre choix.
2. Vérifiez, si souhaité, les sommes du fichier `SHA256SUMS.txt`.
3. Lancez `NightBloom.exe`.
4. Activez le HDR d’un écran depuis la page **Écrans**, ou ajoutez un jeu depuis la page **Jeux** (bouton ou glisser-déposer d’un `.exe` dans la fenêtre).

Aucune installation de .NET et aucun accès Internet ne sont nécessaires. L’application ne demande normalement pas de droits administrateur.

Une brève extinction ou un clignotement de l’écran est normal pendant une modification HDR.

## Raccourci et zone de notification

- raccourci initial : `Ctrl + Shift + H` ;
- double-clic sur l’icône de notification : ouvrir la fenêtre ;
- clic droit sur l’icône : activer, désactiver ou basculer rapidement le HDR ;
- utiliser **Quitter** dans ce menu pour arrêter proprement la surveillance et effectuer toute restauration en attente.

## Fichiers et confidentialité

Les paramètres et profils sont enregistrés dans :

```text
%LocalAppData%\NightBloom\settings.json
```

Les réglages d’une ancienne installation de HDR Game Switcher sont repris automatiquement au premier lancement.

Les journaux sont enregistrés dans :

```text
%LocalAppData%\NightBloom\Logs\
```

## Diagnostic

Depuis PowerShell :

```powershell
.\NightBloom.exe --diagnostic
```

Cette commande lit la version de Windows et l’état des moniteurs sans modifier le HDR.

## Version non signée

Cette première version n’est pas signée numériquement. Windows SmartScreen peut donc afficher un avertissement de réputation au premier lancement. Ne lancez le fichier que s’il provient d’une source de confiance et vérifiez sa somme SHA-256. Aucun certificat auto-signé ou non fiable n’a été ajouté à l’exécutable.

Consultez `COMPATIBILITE.txt` pour les exigences et limites connues.
