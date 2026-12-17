# Installation et utilisation (Android, ARM64)

Package : `com.handphysics.cardboard` — Android 7.0+ (API 24), testé en cible sur Android 15, ARM64-v8a uniquement.

## 1. Obtenir l'APK
Voir `docs/CLOUD_BUILD.md` : poussez le dépôt sur GitHub, ajoutez les secrets Unity, lancez le workflow *Build Android APK*, téléchargez l'artefact `HandtrackingPhysics-android-arm64`.

## 2. Installer, lancer, journaux (ADB)
```bash
adb devices
adb install -r HandtrackingPhysics.apk
adb shell pm grant com.handphysics.cardboard android.permission.CAMERA      # optionnel : sinon l'app demande l'autorisation
adb shell am start -n com.handphysics.cardboard/com.unity3d.player.UnityPlayerActivity
adb logcat -c && adb logcat -s Unity:V HandBridge:V AndroidRuntime:E CameraService:W
adb logcat -d > logcat.txt                                                  # sauvegarder les journaux
adb shell am force-stop com.handphysics.cardboard
adb pull /sdcard/Android/data/com.handphysics.cardboard/files/config.json . # récupérer la configuration
adb uninstall com.handphysics.cardboard
```

## 3. Utilisation
1. Le **launcher** s'ouvre : choisissez un profil (Ultra Performance conseillé pour commencer) puis **PLAY**.
2. Les réglages sont enregistrés automatiquement (`config.json`) et appliqués avant le chargement de la scène.
3. En jeu : recentrer la vue = toucher l'écran avec 3 doigts. Mode tactile : glisser dans la moitié gauche/droite de l'écran = main gauche/droite ; 1 doigt = poing, 2 doigts = pincement.
4. Mettez le téléphone dans le casque **après** avoir lancé le jeu. Si la vue est tournée, changez « Rotation du capteur » dans la page VR.

## 4. Premier test conseillé (dans l'ordre)
1. Mode classique (VR désactivé) + source *Simulation* : les mains doivent bouger et pousser les objets.
2. Mode Cardboard + source *Tactile*.
3. Source *Caméra* (casque adapté, voir `KNOWN_ISSUES.md`), avec « Afficher le squelette » activé.
