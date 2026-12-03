# Optimisation

> Chantier ouvert le 2026-12-03. But : que le jeu tienne 60 images/s (16,6 ms par image) sur des machines modestes, en particulier les portables à puce intégrée avec écran haute définition (de plus en plus courants).
> Les points marqués *suggestion* ne sont pas tranchés. Historique des mesures du 17/11 : `SORTIE_DEMO.md`, section 2 (Performances).

## Machine de référence et outils de mesure

- Portable de l'utilisateur : Intel Iris Xe (puce intégrée), écran 2880×1800 (5,2 millions de pixels, 2,5 fois un écran 1080p), Direct3D 11, Unity 6000.2.7f2, URP en Forward+.
- Éditeur en Game view 2880×1800 = mêmes chiffres que le build (vérifié le 17/11 : 45 FPS contre 42).
- `PerfRecorder` : F3 = CSV de FPS, F4 = temps GPU par étape (`gpu_<date>.txt` dans `%USERPROFILE%\AppData\LocalLow\Le Bon Temps\Panoptivision72 Demo\`), F5-F8 = couper ombres / post-process / lumières / ampoules.
- Pièges de mesure :
  - Lire le total « FrameTiming » du fichier F4, pas la ligne `FrameTime.GPU` (les deux ne concordent pas).
  - F4 ne voit ni l'effet télé (Full Screen Pass) ni la TAA : pour eux, comparer le total avec et sans.
  - Bruit de ±1,5 ms d'une capture à l'autre au même endroit (portable : chauffe, batterie). Un gain plus petit que ça ne se voit pas : faire plusieurs captures, sur secteur.

## Où on en est (2026-12-03)

- Le coût est **par pixel** (GPU), pas dans le nombre d'objets ni côté processeur (processeur jamais mesuré sur ce portable, voir pistes).
- Gagné aujourd'hui :
  - Decals (BlobShadow) en **Screen Space** au lieu de DBuffer : ~2 ms (de30570f).
  - **VSync** (Qualité PC, Every V Blank) : avant, aucune limite d'images, puce à 100 % même dans les menus, donc chauffe. Build testé, aucune différence de fluidité (ccf63fbc). Every Second V Blank écarté (30 images/s sur écran 60 Hz). Avec la VSync, le compteur FPS plafonne à la fréquence de l'écran ; le temps GPU de F4 reste lisible.
  - Effet télé `TV_ChromaBleed` allégé, 36 → 20 lectures par pixel, rendu identique à l’œil (ad5454c9). Coût avant : ~4 ms ; gain non mesurable dans le bruit. **Annulé le 2026-12-03 (44ec4efa)** : doute de l’utilisateur sur le rendu, version complète remise ; le gain viendra de la résolution par défaut (Full HD au format de l’écran + choix dans Options).
- Mesures du jour (FrameTiming, 2880×1800) : Level_Ice 14,6 à 17,5 ms ; Go For a Spin en caméra basse 20-22 ms, dont **objets opaques 7 ms** ; It's Show Time en alerte 15,6 ms.

## Soirée du 2026-12-03 : où on s'est arrêté

- **Outil** : F4 et F7 écrivent une ligne `[PERF]` dans la Console (copier-coller), Maj+F6 coupe l'effet télé. F4 **ne voit pas** toutes les passes (effet télé, STP / TAA, copies plein écran) : le total moins les étapes listées = coût invisible.
- **Lumières** (Level_Ice) : ~6 ms, voir piste 3.
- **Menus** : MainMenu et LoadingScreen à 80 % de GPU dans le build, LevelSelect à 39 %. Seule différence : le post-process de la caméra (coché dans les deux premiers, pas dans LevelSelect). LevelSelect : 3,8 ms sans post-process, 12,4 ms avec → **~8 ms de chaîne plein écran**, sur un écran vide, donc aussi en jeu.
- **Innocentés** pour ces 8 ms : effet télé (Maj+F6 : pas d'écart mesurable), STP (Automatic : +1 ms), anticrénelage de la caméra (aucun écart), profil de volume par défaut (tous les effets à 0).
- **Suspect** : la somme des passes plein écran en 2880×1800 (textures intermédiaires, copies, post-process, image finale). Non prouvé.
- **Prochaine étape : RenderDoc** (gratuit, intégré à Unity : clic droit sur l'onglet Game > Load RenderDoc), pour voir **toutes** les passes avec leur temps au lieu de déduire.
- En attente : `LevelSelect` post-process coché (test, non commité, à décider), STP dans `PC_RPAsset` (non commité).

## Comment font les pros

1. **Résolution de rendu séparée de la résolution d'affichage** : la 3D est calculée plus petite puis agrandie, l'interface reste nette.
2. **Upscaler temporel** (DLSS, FSR, XeSS ; dans URP : **STP**) : reconstruit l'image avec les images précédentes, anticrénelage compris. Réglage par défaut sur grand écran aujourd'hui.
3. **Préréglages** Basse / Moyenne / Haute, souvent choisis automatiquement au premier lancement selon la carte graphique.
4. **Résolution dynamique** (l'image rétrécit quand le GPU est en retard) : pas disponible en Direct3D 11 dans Unity.
5. **Budget par image** fixé tôt sur une machine minimale, chaque ajout mesuré contre ce budget.

## Pistes, par gain probable

| # | Piste | Gain probable | Coût | État |
|---|---|---|---|---|
| 1 | **STP** (Upscaling Filter de `PC_RPAsset`) + Render Scale ~0,75-0,8 : remplace la TAA (même stabilité des tranches fines) et calcule moins de pixels | gros (pixels + ~2,75 ms de TAA) | un réglage ; vérifier le rendu et la compatibilité Iris Xe | en cours (2026-12-03) : STP posé dans `PC_RPAsset`, non commité. À Render Scale 1, même coût que la TAA. À 0,75 (F12), environ 1 ms de moins sur Level_Ice (19,6 → 18,6 ms, portable chaud, captures à la suite). À refaire à froid et sur secteur : 1 / 0,75 / 0,5 |
| 2 | **Plafond automatique** de la résolution de rendu sur les grands écrans (ex. hauteur de rendu max 1440 px) ; rien ne change en 1080p | gros sur écran HD | petit script au lancement ou `OptionsManager` | **fait le 2026-12-03** : défaut Full HD au format de l’écran (1920×1200 sur le portable : jeu « hyper fluide » en build), ligne Résolution dans les Options, changement dans un fondu noir total (5dc5adb2 + fondu) |
| 3 | **Objets opaques en caméra basse** (5-7 ms) : distance de vue (far clip) de la caméra basse, occlusion culling, nombre de lumières par pixel (Forward+), objets hors champ | moyen, à mesurer | enquête scène par scène | en cours (2026-12-03, Level_Ice) : **les lumières non directionnelles coûtent ~6 ms** (F7 : 18,3 → 12,0 ms, opaques 6,4 → 2,6). 14 allumées (liste via F7). Les deux Point Light de 40 m (6 et 7) : ~1,5 ms. Shader de glace (Voronoi) : aucun gain en Lit standard. Ombres des lumières secondaires : < 0,5 ms, test sans ombres non concluant ; atlas 2048 saturé (12 images d'ombre, résolution divisée par 2). Bake et Environment Lighting écartés par l'utilisateur. Reste : réglage de l'éclairage à l'œil par l'utilisateur, et mesurer les autres niveaux |
| 4 | **Bloom** en résolution réduite (Downscale du Volume) | ~0,3 ms | un réglage | à essayer |
| 5 | **Préréglages Qualité** dans le menu (Basse / Haute / Max), voulus par l'utilisateur : contenu à définir (anticrénelage, Render Scale, ombres…) | selon les choix | menu + `OptionsManager` | *suggestion* (voir aussi `SORTIE_DEMO.md`) |
| 6 | **Côté processeur** : jamais mesuré sur cette machine | inconnu | capture F3 + Profiler en Development Build | à mesurer |
| 7 | **Objets Static** (voir ci-dessous) | surtout processeur ; GPU seulement via l'occlusion culling | réglage objet par objet | à discuter |

## Objets Static

- La case Static regroupe plusieurs choses :
  - **Batching Static** : Unity fusionne les meshes pour réduire les appels de dessin. C'est un gain **processeur**. Or notre limite mesurée est le **GPU** (coût par pixel) : peu d'effet attendu tant que le processeur n'est pas mesuré.
  - **Occluder / Occludee Static** : nécessaires à l'**occlusion culling** (ne pas dessiner ce qui est caché derrière un mur). Là, le gain est GPU, pertinent pour la caméra basse (piste 3).
  - **Contribute GI** : sert au bake d'éclairage, abandonné (éclairage temps réel, décidé le 2026-10-28).
- Risques propres au projet :
  - Les **outils de formes** reconstruisent leur mesh au chargement : un Batching Static fusionne le mesh au build, avant la reconstruction. Comportement à vérifier avant de les cocher.
  - Tout ce qui bouge (plateformes, salle qui tourne, décors animés, ProximityActivator) ne doit **jamais** être Static.
