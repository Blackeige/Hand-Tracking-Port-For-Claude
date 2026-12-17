# État réel du projet, limites et risques

Ce document dit ce qui a été vérifié, ce qui ne l'a pas été, et ce qui est bloqué.

## Vérifié (exécuté ici, avec mono)
- `AppConfig` : 4 profils sans correction, valeurs hostiles (NaN, hors limites, valeurs interdites) corrigées, sections `null` reconstruites — `tests/ConfigTests.cs`.
- Maths des mains (`ProceduralHand`, `HandGestures`, `LandmarkMapper`) avec un *stub* numérique des types Unity — `tests/MapperTests.cs` : axe des os, détection main ouverte/poing, aller-retour landmarks→os pour les deux mains, estimation de distance caméra (exacte avec des landmarks parfaits ; l'erreur réelle de MediaPipe est plus grande), rejet des mains trop lointaines.
- Tous les `.cs` du jeu passent l'analyse syntaxique `mcs --parse` ; le Java passe `javac` sans erreur de syntaxe (seules les bibliothèques Android/MediaPipe manquent hors-ligne).
- Le YAML de `Main.unity` et `Physics Hand.prefab` ne contient plus aucune référence vers `Assets/Oculus` ni de `fileID` orphelin.
- Le workflow GitHub Actions est du YAML valide.

## NON vérifié : jamais compilé dans Unity, jamais lancé sur un téléphone
Aucun éditeur Unity, aucun Android SDK et aucune licence Unity ne sont disponibles dans l'environnement de développement. **Aucun APK n'a été produit.**
1. **Compilation C#** : seule la syntaxe est vérifiée, pas les types Unity. Attendez-vous à quelques erreurs de compilation au premier build.
2. **Animation Rigging 0.2.6 → 1.2.1** : les contraintes IK du prefab `Physics Hand` sont sérialisées dans l'ancien format. Unity doit les migrer ; si des contraintes sont perdues, les doigts ne suivront plus. À vérifier en ouvrant le projet.
3. **Conventions d'axes** : (a) le gyroscope — l'option « Rotation du capteur » (0/90/180/270) existe car le bon décalage dépend de l'appareil ; (b) l'axe des os : on suppose, comme dans la physique d'origine, que +X pointe vers l'enfant. Si les capsules sont mal orientées, régler `boneRotationOffsetEuler` sur `HandSkeletonRig`.
4. **Compositeur stéréo** (`StereoCompositor`) : `Graphics.DrawTexture` + `GL.LoadPixelMatrix` — l'image peut sortir inversée verticalement selon le backend graphique.
5. **Intégration MediaPipe** (`AndroidBuildSetup`, `HandLandmarkerBridge.java`) : injection du `mainTemplate.gradle`, version `tasks-vision:0.10.14`, API Java MediaPipe écrites de mémoire sans pouvoir les compiler. Le premier build CI dira si cela passe.
6. **SDK Google Cardboard** : le package est déclaré dans `manifest.json` (non épinglé sur une version — à épingler après la première résolution), **mais le rendu n'utilise pas ce SDK**. Raison : le plugin XR Cardboard rend les deux yeux dans une seule texture, ce qui rend impossible un réglage de résolution *par œil*. Le rendu SBS est donc fait par `StereoRig`/`StereoCompositor` (deux caméras, deux textures, distorsion en shader). Le SDK reste disponible pour un futur backend (scan du QR code du casque pour les paramètres de lentilles). Les paramètres de lentilles ne sont pas calibrés sur votre casque.
7. **Température** : seule la température de la **batterie** est lue (les capteurs CPU/GPU ne sont pas exposés aux applications). Le temps GPU peut valoir « n/a » si l'appareil ne supporte pas les requêtes de timer.

## Limites matérielles / physiques
- Une caméra RGB ne mesure pas la profondeur : la distance des mains est estimée par la taille apparente (pinhole) à partir des landmarks métriques de MediaPipe. Imprécision attendue de plusieurs centimètres ; mains lointaines ou de profil = instables.
- **Caméra dans un Cardboard** : l'écran fait face à vos yeux, donc la caméra *frontale* regarde votre visage, pas vos mains. La caméra *arrière* voit devant vous, mais la plupart des Cardboard la cachent derrière un panneau. Configurations viables : casque à trappe ouverte / sans panneau avant, ou découpe pour la caméra arrière ; sinon utiliser le mode tactile ou la simulation. Ne bloquez pas la caméra et n'essayez pas de contourner les permissions.
- Le gyroscope donne 3 degrés de liberté (rotation uniquement).
- **Résolution par œil** : réglable uniquement en mode Cardboard (chaque œil a sa texture) ; jamais au-delà de la résolution de l'écran.
- **Physique** : le pas d'origine est 0,005 s (200 Hz) avec solveur 10/30. C'est le premier coût CPU sur Snapdragon 680 ; seul le profil « Qualité » le conserve.

## Changements par rapport à l'original (justifiés)
- Espace colorimétrique Linear → Gamma (bien moins coûteux sur Adreno 610) ; l'éclairage peut paraître légèrement différent.
- `Assets/Oculus` supprimé de la branche de travail (inutilisable sur Android classique) ; intact dans le tag `original-baseline`.
- Scène `Slow` déplacée dans `Assets/Legacy~` : elle dépend des prefabs de manettes Oculus. Récupérable depuis le tag.
- `OVRGrabbable` remplacé par un composant marqueur `Grabbable` (aucun `OVRGrabber` n'était utilisé dans `Main`).
- Mode « Controllers » : les entrées Oculus deviennent un fournisseur d'entrées (`FingerInput`), tactile par défaut.
- `Red 4.mat` : le shader d'avatar Oculus remplacé par Standard.
- Paramètres non proposés car sans effet réel dans ce projet : post-traitement (aucun package), réduction de particules (aucun système de particules), occlusion culling (aucune donnée précalculée).
