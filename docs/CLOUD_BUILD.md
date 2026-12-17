# Compilation cloud (GitHub Actions + GameCI)

## Secrets à créer (Settings → Secrets and variables → Actions)
| Secret | Contenu |
|---|---|
| `UNITY_LICENSE` | contenu du fichier `.ulf` de licence **Personal** (activation manuelle, voir ci-dessous) |
| `UNITY_EMAIL` | e-mail du compte Unity |
| `UNITY_PASSWORD` | mot de passe du compte Unity |

Aucun secret, mot de passe ni clé n'est présent dans le dépôt.

## Obtenir la licence Personal (une seule fois)
1. Utilisez le workflow GameCI *Request manual activation file* (https://game.ci/docs/github/activation) pour obtenir un `.alf`.
2. Sur https://license.unity3d.com/manual, envoyez le `.alf` et téléchargez le `.ulf`.
3. Collez le contenu du `.ulf` dans le secret `UNITY_LICENSE`.

## Lancer
Onglet **Actions → Build Android APK (ARM64) → Run workflow** (ou push sur `main` / `feature/**`).
Étapes : checkout → téléchargement du modèle MediaPipe (Apache-2.0) → cache de `Library` → build GameCI (Unity 2021.3.45f1, IL2CPP, ARM64, `BuildScript.BuildAndroid`) → vérification de l'APK (présence de `lib/arm64-v8a/libunity.so` et `libil2cpp.so`, absence de bibliothèques 32 bits, présence du modèle) → publication de l'artefact.

## Comparaison des solutions
| Solution | Avantages | Inconvénients |
|---|---|---|
| **GitHub Actions + GameCI** (choisie) | gratuit (dépôt public) ou 2000 min/mois (privé), reproductible, tout dans le dépôt | licence Personal à activer à la main ; premier build long (image Docker ~ Go) |
| Unity Build Automation (Cloud Build) | intégré à Unity, signature gérée | payant au-delà de l'essai, configuration via le dashboard |
| Build local | itération rapide | PC puissant requis |

## Si le build échoue
Ouvrez le journal de l'étape *Build with GameCI*. Les points les plus probables : erreurs de compilation C# (jamais compilé avant), migration Animation Rigging, template Gradle / dépendance MediaPipe (`AndroidBuildSetup`). Voir `docs/KNOWN_ISSUES.md`.
