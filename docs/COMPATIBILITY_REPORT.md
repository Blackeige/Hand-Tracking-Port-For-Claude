# Rapport de compatibilité — Handtracking-Physics → Android Cardboard

Baseline originale : commit `ac38a44`, tag `original-baseline` (aucun fichier original supprimé).

## 1. Inventaire
- Unity **2019.3.2f1**, URP/Built-in : pipeline intégré (`m_RenderingPath: 1`), espace colorimétrique **Linear** (`m_ActiveColorSpace: 1`, coûteux sur Adreno 610).
- Scènes du jeu : `Main` (dans EditorBuildSettings), `Slow`. Les autres scènes (ConstraintSamples, Oculus samples) ne sont pas utiles à l'APK.
- 11 scripts jeu (~740 lignes) dans `Assets/Scripts`. `Assets/Oculus` pèse **653 Mo** (LipSync, Spatializer, SampleFramework, Platform, Avatar) ; seuls OVR/VR/Scripts est réellement référencé par `Main`.
- Packages : `animation.rigging 0.2.6-preview` (IK, à conserver), `xr.oculus.android/standalone`, `xr.openvr.standalone`, `xr.management 3.0.6` (à retirer pour Android classique).

## 2. Dépendances Oculus bloquantes (exhaustif pour le code du jeu)
| Fichier | Dépendance | Remplacement prévu |
|---|---|---|
| `HandCapsules.cs` | `OVRSkeleton`, `OVRSkeleton.BoneId` (champ sérialisé `handSkeleton`, `BoneCapsule.boneId`) | `IHandSkeleton` + enum `HandBoneId` aux **mêmes valeurs entières** (−1, 0..23) : les `boneId` déjà sérialisés dans le prefab restent valides |
| `HandTracker.cs`, `HandPhysicsGenerator.cs` | `OVRSkeleton`, `OVRBone` | idem |
| `PhysicsHand.cs` | `OVRInput` (mode contrôleur, 12 appels) | `IInputProvider` (axes pouce / index / main 0..1) |
| `InputDeviceSwitcher.cs` | `OVRInput.GetActiveController` | `ITrackingSourceMonitor` |
| `Main.unity` | `OVRCameraRig`, `OVRManager`, `OVRHeadsetEmulator`, `OVRScreenFade`, `OVRGrabbable` (×≥2) | rig caméra stéréo Cardboard maison ; `OVRGrabbable` remplacé par un composant `Grabbable` (GUID à réécrire dans le YAML) |
| `Physics Hand.prefab` | prefab imbriqué Oculus (guid `835e735c…`) portant le composant `OVRSkeleton` | remplacer par `HandSkeletonRig` (GUID de script à substituer dans le YAML pour garder les fileID) |

Bonne nouvelle : la couche physique (`BoneCapsule` : ancre cinématique `pa` + corps `pb` + `FixedJoint`, `FingerIkMap`, Animation Rigging) ne dépend d'Oculus **que par les types ci-dessus**. Elle est donc conservable telle quelle.

## 3. Points de risque
1. **Aucune installation Unity dans l'environnement de travail actuel** : je ne peux ni ouvrir le projet, ni compiler, ni exécuter de test. Toute compilation passera par GitHub Actions (licence Unity requise côté utilisateur).
2. **Unity 2019.3.2f1 n'est pas adapté au build cloud** : GameCI n'a pas d'image 2019.3 maintenue pour Android avec NDK moderne, et Android 15 / API 35 est hors de portée de 2019.3. Décision à valider : migrer vers **Unity 2021.3 LTS** (ou 2022.3 LTS). Les Packages Animation Rigging passeraient de 0.2.6-preview à 1.x (API très proche, mais à vérifier).
3. **Physique très lourde** : `Fixed Timestep = 0.005` (200 Hz), solveur 10/30 itérations, capsules `ContinuousDynamic`. Sur Snapdragon 680 c'est le premier goulot. Un réglage 0.01–0.0167 s devra être proposé comme option du launcher, pas imposé.
4. **Cardboard** : le SDK Google Cardboard XR Plugin for Unity est maintenu (Unity 2020.3+ / XR Plugin Management). Il impose Unity ≥ 2020 : second argument pour migrer.
5. **Caméra dans un casque Cardboard** : la caméra arrière est bloquée par le support/ la face avant du casque dans la plupart des modèles, et la frontale regarde le visage. Configuration viable : casque Cardboard avec **ouverture / rabat à miroir à 45°** (ou casque à trappe ouverte), tracking dans la zone devant le téléphone, ~30–60 cm. Sinon : mode tactile ou simulation. Le tracking 3D est une **estimation** (profondeur déduite de la taille apparente de la main et de la profondeur relative MediaPipe), pas un suivi métrique.
6. **MediaPipe Unity** : plugin communautaire (homuler/MediaPipeUnityPlugin) compatible Android/GPU mais lourd à intégrer sans Unity local ; alternative : bibliothèque Android native MediaPipe Tasks (AAR) appelée via JNI avec un plugin natif. À trancher à l'étape 5.

## 4. Décisions proposées (à confirmer)
- Migrer vers Unity **2021.3 LTS** pour build cloud + Cardboard XR + Android 15 target.
- Conserver `Assets/Oculus` dans le dépôt de sauvegarde (branche/tag), mais l'exclure du build Android (dossier retiré de la branche de travail).
- Architecture : 4 interfaces (`IHandTrackingProvider`, `IHeadTrackingProvider`, `IVRRenderer`, `IInputProvider`) ; fournisseurs : Simulation, Touch, MediaPipe, (Oculus archivé).
