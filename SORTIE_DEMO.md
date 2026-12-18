# Sortie de la démo de playtest fermé

> Tout ce qu'il faut faire **hors du développement du jeu** pour que la démo arrive bien chez les testeurs et que leurs retours reviennent : build, version, envoi, consignes, collecte des retours, licences.
> Ouvert le 2026-11-16. Les points marqués *suggestion* ne sont pas tranchés.

Rappels :
- Décision du 2026-10-25 : démo de **playtest fermé**, multi complet + 22 niveaux solo cochés « In Demo » dans le catalogue. Contexte et testeurs pressentis : `CE_QUI_RESTE_A_FAIRE.md` (section démo).
- Le contenu du jeu (boss, niveaux, VF) se suit dans ses propres docs : `BOSS_RUSH_HOUR_IV.md`, `VF_DEMO.md`, `MULTIJOUEUR_LOCAL.md`.

---

## 1. Calendrier

- [ ] Finir le boss (Rush Hour IV), éventuellement un niveau multi de plus.
- [ ] **Gel des nouveautés** (*suggestion*) : après ça, on ne fait plus que corriger.
- [ ] Date d'envoi visée : *à fixer*.
- [ ] Durée du playtest et date limite des retours : *à fixer*.

## 2. Build

- [x] Profil `Assets/Settings/Build Profiles/Demo Playtest` : Windows, symbole `DEMO_BUILD`, liste de scènes globale (vérifiée le 2026-11-16 : 42 scènes, tout le catalogue et les 4 courses multi présents).
- [x] Premier build complet (2026-11-16) : démo finie sans bug bloquant. Constats :
  - [x] « ??? » après le Trou normand : corrigé, testé le 2026-11-24 (voir `RAPPORT_PLAYTEST.md`).
  - [x] `NullReferenceException` dans `OpeningSequenceManager.FranchiSeuil` au début de la partie (`audioSource` ou `celluleGO` vide), sans effet visible. Lu dans `Player.log` (`%USERPROFILE%\AppData\LocalLow\DefaultCompany\APPRENTISSAGE\`). **Réglé le 2026-11-24** : `celluleGO` vide (obsolète), test de null ajouté.
  - [x] **Performances** : le jeu rame en plein écran, chute de framerate à l'alerte. Le portable du test n'a qu'une puce intégrée (Intel Iris Xe) et un écran 2880×1800 ; en fenêtré 1280×720 c'est mieux. Dans l'éditeur (Game view plus petite) : autour de 60 FPS, moins de 15 ms par image. Pistes non tranchées : limiter la résolution de rendu, VSync, mesures (affichage FPS dans le jeu, Profiler sur Development Build). **RÃ©glÃ© (2026-12-04, utilisateur)** : ligne RÃ©solution dans les Options, Full HD par dÃ©faut.
    - 2026-11-17, mesures `PerfRecorder` (F3, CSV dans le dossier de `Player.log` ; F5-F8 coupent ombres / post-process / lumières / ampoules) : **le test d'avant était sur batterie**. Sur secteur, éditeur, 1080p, Iris Xe, Level_HandleHurdles : ~97 FPS (10,3 ms), alerte comprise ; tout couper ne gagne que 6 %. Le jeu est sain ; causes probables : batterie + résolution native 2880×1800. Colonne GPU non fiable en éditeur.
    - [x] Build en plein écran sur secteur (2026-11-17) : les alertes n'ont plus d'incidence, mais ~40 FPS dans la start zone et partout. Development Build mesuré (2880×1659, Level_Ice) : GPU bloqué à ~22 ms, ombres et Volumes sans effet → **le coût est par pixel**.
    - Éditeur en Game view 2880×1800 (concorde avec le build : 45 FPS contre 42), HandleHurdles, coupures cumulées : rien 22,1 ms → SSAO coupée 19,8 (−2,3) → **TAA coupée 13,7 (−6,1)** → Render Scale 0,75 : 10,0 (plafond éditeur). Ordre des coûts : TAA, puis résolution, puis SSAO (renderer feature de `PC_Renderer`).
    - Suggestion non tranchée : Max = TAA + SSAO + scale 1 ; Haute = SMAA/FXAA + SSAO + scale 1 ; Basse = FXAA, sans SSAO, scale 0,75. Question ouverte : garder la TAA par défaut ?
    - F4 (temps GPU par étape, 2880×1800, HandleHurdles), 2026-11-17. Avant : start zone 23 ms (opaques 5,0 dont le rideau qui remplit l'écran, SSAO 4,8), jeu 18 ms. **SSAO coupée** (intensité 0,1, invisible) et rideau allégé (ad9dcb9c : relief Normal From Height débranché, ombres portées coupées ; il était déjà rendu sur une seule face, le message du commit se trompe) → start zone 17,5 ms, jeu 14-15 ms. Restent en jeu : TAA 2,75 (+ vecteurs de mouvement 0,5), **profondeur de champ Bokeh 2,5** (Global Volume `SampleSceneProfile` ; Gaussian bien moins cher), opaques 1,6, uber post 0,8, copie finale 0,7, bloom 0,6, UI 0,55. TAA et DoF : choix visuels de l'utilisateur. **DoF du profil partagé coupée** (mode Off, invisible) : jeu à 10 ms GPU en natif. Le Trou normand garde son flou via `CM_PointdeVue`.
    - Anticrénelage comparé (F4, 2880×1800, HandleHurdles, 2026-11-17) : **TAA ~10,3 ms** GPU, **SMAA (High) 7,1 ms**, **FXAA 7,4 ms**. SMAA et FXAA coûtent pareil, la TAA ~3 ms de plus (passe TAA + vecteurs de mouvement). Sans anticrénelage, c'est trop moche (utilisateur). **Décision : la TAA reste par défaut** : c'est la seule qui stabilise les tranches fines des murs vues de loin (sous le pixel, elles scintillent en SMAA / FXAA). Les LOD n'y changeraient rien. *Suggestion* pour l'option Qualité : SMAA en Basse, en acceptant le scintillement.
    - **Bilan Development Build du 2026-11-17 soir** (2880×1659, Go For a Spin, sons préchargés + shaders préchargés) : **72 FPS de moyenne** (41 dans le build d'avant), GPU 10-13 ms, **aucun à-coup aux trois alertes** (pire image 18 ms en partie, 42 ms une fois au démarrage du niveau). Préchargement des shaders au lancement du jeu : 434 variantes en 0,6 s ; seulement 8 préparées en cours de partie (Ice2, VictoryGhost, Lit), ~2 ms au total.
    - Outils de formes (meshes reconstruits au chargement) validés en build : démo finie sans défaut visuel, mémoire stable ~210 Mo d'un niveau à l'autre (`Player.log`, 4 chargements). Non mesuré : temps de reconstruction (caché par le chargement) ; longue session à vérifier dans les logs des testeurs.
    - Trou de 4 s sans image dans le CSV du Development Build (vers 78 s) : probablement un changement de fenêtre. À surveiller si ça se reproduit.
    - [x] Option Qualité dans le menu (Basse / Haute / Max), voulue par l'utilisateur : utile pour les machines modestes ou sur batterie. Contenu à définir. Remplacée par la ligne Résolution des Options (2026-12-04).
    - [ ] Petits à-coups : première alerte (préchauffage shader / matériau probable), ~20 Ko alloués par image (GC), à vérifier en Development Build.
- [x] **Product Name propre à la démo** dans le profil, sinon la démo partage sa sauvegarde avec le jeu complet. **Fait le 2026-11-24** (override des Player Settings dans le profil, 347ba30b) :
  - Company `Le Bon Temps`, Product `Panoptivision72 Demo` (mis à jour le 2026-12-03 ; avant : `deBrume` / `Grand Panoptique Demo`), Version `0.1.0`. Pas de numéro dans le Product Name : il changerait l'adresse de la sauvegarde à chaque version.
  - Logs, notes F2 et relevés de perf du build démo : `%USERPROFILE%\AppData\LocalLow\Le Bon Temps\Panoptivision72 Demo\`.
  - L'override copie **tous** les Player Settings : icône, splash, résolution… se règlent désormais dans le profil pour la démo.
  - Ne plus changer Company / Product une fois le premier build envoyé (les testeurs perdraient leur sauvegarde).
- [ ] **Noms retenus** (2026-12-01, changés le 2026-12-03) : studio **Le Bon Temps**, jeu **Panoptivision72**. Company / Product du build profile mis à jour le 2026-12-03. À changer : l'écran titre, et la texture du titre sur le panneau d'affichage de Rush Hour IV.
- [ ] **Sauvegarde par identifiant de scène** : **avant la démo publique**, pas nécessaire pour le playtest privé (décidé le 2026-11-26 : en privé, si l’ordre change entre deux builds, on demande aux testeurs de recommencer une partie). Voir `PASSAGE_EN_PRODUCTION.md`, ⏸.
- [x] **Liste des shaders à jour** (faite le 2026-12-03, 2783aa18 : 73 shaders, 249 entrées) juste avant le build : Project Settings > Graphics > onglet Built-In > Shader Loading → **Clear**, jouer chaque niveau de la démo (alerte, tir, mort, victoire, multi, boss), puis **Save to asset** sur `Assets/Settings/ShaderVariants_Demo` (déjà branché dans Preload Shaders, préparé au lancement du jeu). Save to asset remplace le fichier, on ne peut pas le compléter : tout rejouer d'un coup. Précision du 2026-12-03 : se faire détecter au moins une fois par niveau (le spot du joueur change l'éclairage des matériaux du niveau) ; une mort par type suffit (lave, acide, chute, sentinelle) ; en profiter pour regarder la disparition du décor à la victoire.
  - ⚠️ 2026-12-03 : au lancement du build (17:08), Unity a vidé Preloaded Shaders (`{fileID: 0}`), cause inconnue ; le build parti ce jour-là n'avait donc probablement pas le préchargement. Remis à la main. **Vérifier la case juste après chaque lancement de build.**
- [x] Sons (2026-11-17, 0870d6c1) : bruitages en Preload Audio Data (chargés avec la scène), musiques d'ambiance en Streaming. Un nouveau son importé doit avoir Preload Audio Data coché.
- [ ] Development Build : **décoché** pour les testeurs (le DevPanel disparaît alors du build ; les notes F2 restent, voir plus bas).
- [ ] Partie complète jouée **sur une autre machine** que celle du build, du menu au boss, puis une course multi.
- [ ] Test avec les manettes que les testeurs auront probablement (Xbox, PlayStation), et au clavier si c'est prévu.
- [x] **Écran titre** (fait le 2026-11-24, 0ef6920c) : panneau `TitleScreen` dans MainMenu, « Grand Panoptique » + « Demo v0.1.0 », une fois par lancement, un appui ouvre le menu (pas de fondu, pas de texte « appuyez »).
- [x] ~~**Écran des commandes**~~ (noté le 2026-11-24) : remplacé le jour même par des textes de tuto qui affichent la touche du dernier appareil utilisé (manette Xbox / clavier) : `InputPrompts`, balises `[Action]` dans la Sheet VF (515ffe30, 887bc974). Restent : repositionner les textes dans les scènes (surtout TomatoFest), tester le Trou normand (GoWithTheFlow01 ok), FR de `input.leftShift`.
- [x] **Splash screen** (Player Settings du profil > Splash Image) : **gardé tel quel le 2026-12-05** (pas important). Possible plus tard : le couper (Unity 6 Personal le permet) ou mettre le logo Le Bon Temps.
- [x] **Logs `[InputPrompts]` TEMPORAIRES** (InputPrompts.cs, CommentPanel.cs, 2026-12-05) : gardés en build pour retrouver le « E » affiché à la manette ; à retirer avant le build envoyé aux testeurs. -> retires le 2026-12-06

## 3. Version

- [x] **Numéro de version visible** : sur l'écran titre, « Demo v » + version des Player Settings (`VersionLabel`), jamais faux (0ef6920c).
- [x] Noter ici, pour chaque build envoyé : version, date, commit. Usage : `majeur.mineur.correctif`, 0.x avant la sortie ; correction de bugs → 0.1.1, vraie passe de retouches → 0.2.0.

| Version | Date | Commit | Envoyé à | Remarques |
|---|---|---|---|---|
| 0.1.0 | 2026-12-08 | b526417f (tag v0.1.0) | envoyé le 2026-12-08 (Drive, testeurs pressentis) | Premier build testeurs : Development Build decoche, profil Demo Playtest. Refait le 2026-12-08 par-dessus celui du 2026-12-06 (3f28b444, jamais envoye) pour y mettre le multi (match Coin Race en manches, HUD qui bave, StartZone_Multi), meme numero de version |
| 0.1.1 | 2026-12-18 | e939b65c | pas encore envoyé | Refait le 2026-12-18 par-dessus un premier build 0.1.1 jamais envoyé (même numéro) ; en plus : menu de difficulté (Normal / Difficile / Très difficile), Boom Ball (ex Flower Power III), level design Acid_01, Acid_02, DeathKart et autres. Contenu prévu (2026-12-14) : nouveau niveau Death Row II (`Level_DeathRow2`, ajouté au catalogue, In Demo) ; un second niveau prévu mais pas encore dans ce build (Death Kart ?) ; IA ennemis plus agressive (8598e0f1 : chasse de l'attaquant après un coup de balai, reprise immédiate après une attaque ratée), recul au balai plus figé (0c196461), réglages prefabs zombies (1b460711, b7df96a8), lunge depuis une RisingPlatform (4638f60e), VictoryScale redressé et aplati (c04a7bbe). Premier envoi via itch. **Catalogue modifié → progression des niveaux remise à zéro chez les testeurs : les prévenir.** |

**Avant le build 0.1.1 (liste du 2026-12-17)** : 1. ~~Version 0.1.1 dans le build profile Demo Playtest~~ fait. 2. ~~Rush Hour IV, bouton « Back to MainMenu »~~ obsolète : EndChoicesPanel (DemoEndPanel) n'est plus affiché, BossEndRun passe au bilan avec appui long sur A ; panneau à supprimer de la scène un jour. 3. Game Catalog → Analyser les scènes (total des secrets ; console : pas de secret sans identifiant ni de doublon). 4. Shaders : garder `ShaderVariants_Demo`, Clear, jouer seulement les niveaux nouveaux ou retouchés (Sentinel Master, Metro City Lights…), Save to asset dans une **seconde** collection `ShaderVariants_Demo_0.1.1`, ajoutée en 2e ligne de Preloaded Shaders (pas besoin de tout rejouer). 5. ~~Development Build décoché, scènes~~ vérifié le 2026-12-17 (liste globale, les deux niveaux cochés et In Demo). 6. Juste après le lancement : vérifier Preloaded Shaders. 7. itch : Restricted + mot de passe. 8. Prévenir les testeurs : progression remise à zéro, SmartScreen. À vérifier : TrouNormand sans CleaningManager (icônes ennemis absentes s’il y a des ennemis).

## 4. Envoi

- [x] Canal d'envoi : **Google Drive** (décidé le 2026-12-08), zip partagé en Lecteur (téléchargement autorisé, réglage par défaut). Drive n'affiche pas l'intérieur d'un zip : dire aux testeurs d'utiliser le bouton Télécharger en haut à droite.
- [ ] **Avertissement Windows SmartScreen** : un .exe non signé déclenche « Windows a protégé votre ordinateur ». Prévenir les testeurs (« Informations complémentaires » → « Exécuter quand même »).
- [ ] Antivirus : un zip d'exe inconnu peut être bloqué. À vérifier sur une machine tierce.
- [ ] Taille du zip, et configuration minimale constatée (machine la plus faible où ça tourne).
- [ ] Confidentialité : demander de ne pas diffuser (simple message, ou plus formel ?) *à décider*.
- [ ] **Page itch.io en préparation (2026-12-14)** : zip v0.1.0 envoyé à la main (pas encore butler), description et accroche (« The grooviest Red Light, Green Light ever broadcast. ») écrites par l'utilisateur, bannière mise en ligne (soleil + titre de l'écran titre, forme d'écran télé, 1920 × 600). Visibilité : Draft pendant la préparation, puis Restricted (mot de passe) pour les testeurs. Reste : un seul nom partout sur la page, couverture 630 × 500, captures / GIF, thème.
- [ ] **Communautés de playtest (Discord type Indie Park, r/playmygame…)**, discuté le 2026-12-14, non tranché. Pour : des inconnus (les proches sont indulgents et savent déjà jouer), des retours de devs sur lisibilité / game feel. Contre : surtout des devs qui se testent entre eux (pas de vrais joueurs), échange de tests chronophage, multi local quasi intestable à distance. *Suggestions* : un ou deux serveurs actifs, poster dans le salon prévu (feedback / playtest) un GIF + lien + trois questions précises (où avez-vous bloqué ? la sentinelle est-elle lisible ? à quel niveau avez-vous lâché ?), demander une vidéo OBS avec la voix, jouer en retour à leurs jeux. Le multi : plutôt en rencontres de devs en vrai. À voir avec la confidentialité ci-dessus (un serveur public = démo qui circule).

## 5. Consignes aux testeurs

À donner dans le message d'envoi, dans un fichier joint ou dans un écran du jeu (*à décider*).

- [ ] Ce que c'est : une démo, pas finie, ce qu'on attend d'eux.
- [ ] Les commandes (manette / clavier), le multi (2 manettes ?).
- [ ] Bugs déjà connus, pour ne pas les recevoir dix fois.
- [ ] Comment et où envoyer les retours, avec le numéro de version.
- [ ] Langue : EN / FR selon l'état de la VF.

## 6. Collecte des retours

- [ ] Format : *à choisir* (formulaire en ligne, message libre, appel, session filmée…).
- [ ] Questions à poser : *à écrire* (ressenti général, niveaux préférés / détestés, moments de blocage, durée, bugs).
- [ ] Où on range les retours reçus : `RAPPORT_PLAYTEST.md` pour ce qui touche un niveau, `CE_QUI_RESTE_A_FAIRE.md` pour le reste.
- [ ] **Idée gardée (2026-12-03)** : F2 dans le build testeurs (`PlaytestNotes` compilé aussi avec `DEMO_BUILD`) + capture d'écran JPG réduite prise à l'appui, version dans l'en-tête. *Suggestions* : bouton « Ouvrir le dossier des notes » dans la pause, geste manette = capture seule. Fonctionne sur toute machine Windows (écriture dans `persistentDataPath`) ; point faible : le testeur doit renvoyer le dossier. Pas de go pour coder.
  - [x] **Étape 1 faite le 2026-12-04** : `PlaytestNotes` compilé aussi avec `DEMO_BUILD`, F2 marche dans la démo sans Development Build ; testé en build (note écrite dans `%USERPROFILE%\AppData\LocalLow\Le Bon Temps\Panoptivision72 Demo\NOTES_PLAYTEST.md`). Reste à décider : retour des notes (fichier local + bouton « Ouvrir le dossier » recommandé, ou envoi en ligne), capture d'écran, ligne dans la pause.
  - [x] **Étape 2 faite le 2026-12-04** : capture automatique à chaque F2 (prise avant l'affichage du champ, JPG 1280 de large, qualité 75, dans `Captures/` à côté des notes, lien `![](Captures/...)` dans la note ; rien d'écrit si la note est annulée ou vide) + bouton « Ouvrir le dossier des notes » sous le champ (Explorateur sur le dossier) ; en-tête neutre pour les testeurs. Testé éditeur + build (utilisateur). En éditeur, `Captures/` à la racine du repo, ignoré par git. Retour des notes décidé : fichier local, le testeur zippe le dossier ouvert par le bouton.
  - Pour le message aux testeurs : « F2 pour laisser une note à tout moment (une capture est prise automatiquement). À la fin, F2 puis *Ouvrir le dossier des notes* : zippe ce dossier et renvoie-le-moi. »

## 7. Licences et crédits

À vérifier même pour un playtest privé, et indispensable pour une démo publique.

- [ ] Police KeeponTruckin : licence d'intégration dans un jeu (voir `VF_DEMO.md`, Font Bros contacté le 2026-11-14). **Décidé le 2026-11-23** : version avec accents trouvée par l’utilisateur, utilisée pour la démo de playtest fermé sans licence achetée ; achat (licence jeu) ensuite selon les retours.
- [ ] Musiques et sons : origine et licence de chacun. **Avant toute sortie publique** : samples de films / disques protégés et Suno à traiter, piste majeure = licence de musique d'illustration 70s (KPM, De Wolfe…). Détail dans `MUSIQUE_SAMPLES.md` (2026-12-06).
- [ ] Assets achetés ou gratuits (modèles, textures, packages) : licences.
- [ ] Écran ou fichier de crédits : *à décider*.

## 8. Après le playtest

- [ ] Remercier les testeurs.
- [ ] Trier les retours, décider de la suite (démo publique, éditeur, autoédition : voir la décision du 2026-10-25 dans `CE_QUI_RESTE_A_FAIRE.md`).

## Sauvegarde et plateforme (question ouverte, 2026-11-19, non tranchée)

- Aujourd'hui toute la progression est en `PlayerPrefs` : sous Windows, dans le registre de la session → déjà liée au compte Windows de l'utilisateur. Suffit pour la démo.
- Sortie Steam : Steam Cloud synchronise des fichiers, pas le registre → passer la sauvegarde dans un fichier (`Application.persistentDataPath`). Peu de scripts concernés (`LevelProgressionManager`, `OptionsManager`, `CollectibleManager`, `LevelStatsTracker`…).
- **Mise à jour d'une démo déjà envoyée** (question du 2026-12-14) :
  - Pas de mise à jour automatique avec Drive : le testeur télécharge le nouveau zip et remplace l'ancien dossier. Pour l'automatique, il faut une plateforme avec lanceur : appli itch.io (gratuit, envoi par `butler`, page cachée possible) ou Steam Playtest. *Suggestion* : itch.io si on envoie plus de deux ou trois builds, non tranché.
  - La sauvegarde ne vit pas dans le dossier du jeu mais dans le registre (`PlayerPrefs`, rangé sous Company / Product, figés depuis le 2026-11-24) : supprimer l'ancien dossier ne l'efface pas, la nouvelle version la retrouve.
  - Sauf la progression des niveaux : `LevelProgressionManager` garde une empreinte de l'ordre du catalogue (tous les chemins de scène, dans l'ordre). Ajout, retrait ou déplacement d'un niveau dans le catalogue entre deux builds → progression remise à zéro au lancement (options, collectibles, statistiques gardés). Voulu pour le playtest privé (décision du 2026-11-26) ; à prévenir dans le message de mise à jour. Retouches dans les niveaux sans toucher au catalogue → progression gardée.
- « Effacer la sauvegarde » façon reset d'Isaac : option à ajouter si voulue ; effacerait aussi la trace « jeu terminé en X » (`DIFFICULTE_ET_PARTIE.md`).
- Les marques de fin de partie pourraient aussi devenir des succès Steam.
- **macOS** (question d'un testeur, 2026-12-08) : réponse pour le playtest = **Windows seulement**. Obstacles à une version Mac : pas de Mac pour tester (build Mono possible depuis Windows avec le module Mac Build Support, IL2CPP demande un Mac) ; appli non signée bloquée par Gatekeeper (« endommagée », contournement `xattr -cr` ou clic droit > Ouvrir), notarisation propre = compte Apple Developer (~99 $/an) + un Mac ; **Burst : pas d'obstacle** (vérifié le 2026-12-13 dans la doc Unity) : Burst 1.8 (celui du projet, tiré par A* Pathfinding, qui embarque BurstTriangulator) compile pour Mac (Intel et Apple Silicon) depuis Windows sans outil en plus ; s'il échouait, le build se ferait quand même, sans l'accélération Burst. *Suggestion* : build Mono expérimental seulement pour un testeur Mac motivé ; une vraie version Mac à l'heure d'une sortie publique (voir aussi Switch dans `PROJECTION_FEATURES.md`).
  - **2026-12-13 : chantier « préparer le portage macOS » annoncé par l'utilisateur** : **pour quelques testeurs et la famille** (pas de sortie publique). Donc build Mono depuis Windows, appli non signée, consignes Gatekeeper fournies. Accès à un Mac : à préciser.
