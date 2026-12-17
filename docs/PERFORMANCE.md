# Performances (Snapdragon 680 / Adreno 610 / 4 Go)

## Ce qui est réellement réglable (page Performances / Graphismes du launcher)
| Réglage | API Unity utilisée |
|---|---|
| Résolution (préréglages, % , personnalisée) | `Screen.SetResolution` (mode classique) ; échelle de la texture de rendu de chaque œil (mode Cardboard) |
| Résolution par œil | deux `RenderTexture` indépendantes |
| FPS cible 20–72, VSync | `Application.targetFrameRate`, `QualitySettings.vSyncCount` (72 refusé si l'écran < 72 Hz) |
| Pas de physique, itérations solveur | `Time.fixedDeltaTime`, `Physics.defaultSolver*Iterations` + mise à jour des `Rigidbody` existants |
| Collisions continues des mains | `Rigidbody.collisionDetectionMode` |
| Textures, anisotrope, MSAA, ombres, LOD, lumières, shaders, skinning | `QualitySettings.*`, `Shader.globalMaximumLOD` |
| Distance d'affichage | `Camera.farClipPlane` |
| Fréquence de tracking, lissage | `HandTrackingHub.Configure`, filtre One Euro |

## Profils
| | Ultra Perf. | Performance | Équilibré | Qualité |
|---|---|---|---|---|
| Rendu | 640×360-équiv. | 960×540 | 1280×720 | natif |
| FPS | 30 | 45 | 60 | 60 |
| Ombres | off | off | dures 15 m | douces 30 m |
| Physique | 60 Hz, 6/6 | 80 Hz, 8/10 | 100 Hz, 10/15 | **200 Hz, 10/30 (original)** |
| Collisions continues | non | non | oui | oui |

## Allocations
Le hub de tracking, les fournisseurs tactile/simulation, le filtre et le calcul de gestes n'allouent pas de mémoire par frame. Le pont MediaPipe alloue un petit `float[]` (~1 Ko) par résultat (≤ fréquence d'analyse). Aucun profilage n'a été fait sur appareil : mesurez avec la surcouche de monitoring.
