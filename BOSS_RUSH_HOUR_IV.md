# Boss final — Rush Hour IV

Ouvert le 2026-11-07, mis à jour le 2026-11-08. Dernier niveau de la démo, dernier gros chantier avant la démo (voir `CE_QUI_RESTE_A_FAIRE.md`, « Boss final »).
Marqué **(décidé)** ce que l'utilisateur a tranché ; tout le reste est piste ou suggestion.

---

## Reprendre ici

**Fait** (tout validé en jeu, scène `Level_TrafficJam_04.unity`) :
- **Caméra** (2026-11-07), sans code. Détail dans « Caméra ».
- **Cycle du boss** (2026-11-08) : `Scripts/Boss/BossCycleManager.cs` **hérite** de `SentinelCycleManager`, pour ne pas toucher à la logique du jeu actuel.
  - Dans le fichier partagé, seulement : `StartGameCycle` virtual ; `GetDistanceFactor`, `GetDynamicGreenLightDuration`, `GetDynamicRedLightDuration` protected virtual ; `sentinelCentralLight`, `playerSpotLight`, `lightsToDisableInRedLight` protected ; calcul de pression regroupé dans `GetPressureFactor()` (protected virtual, formule inchangée).
  - Durées des feux tirées dans la fourchette de la phase, sans raccourcissement. **Pression = celle de la phase, sans distance ni ennemis** : elle règle le pitch des musiques, le pitch et donc la durée de l'alerte (longueur du son ÷ pitch, `maxPitch` du SO), et la jauge ; pas la durée des feux vert / rouge.
  - **Pause** (`PauseCycle`) : coupe tout, quel que soit l'état (**décidé** : le dernier pupitre d'une phase coupe tout, même en plein rouge) ; état remis au vert, sons et visuels coupés, suivis de la sentinelle effacés, lumières remises. **Reprise** (`ResumeCycle`) : relance un feu vert. Clic droit sur le composant pour tester.
  - Règle : ne pas déclarer `OnEnable` ni `Update` dans `BossCycleManager` (Unity n'appellerait plus ceux de la base).
  - Le prefab `SentinelCycleManager` est **unpacké dans cette scène seulement** : les changements futurs du prefab n'y arrivent plus.
- **Pupitres et phases** (2026-11-08) :
  - `BossPupitre` : interaction une seule fois, `InteractBubble` cachée, petit enfoncement, `onActivated` (effets de ce pupitre). Rien de `PupitreInteraction` n'est repris.
  - `BossPhaseManager` : **une seule liste de phases**, en nombre libre. Par phase : nom auto « Phase N », pupitres rangés **n'importe où dans la scène**, pliage « Cycle » (fourchettes, pression, `Resume Delay`), pliage « Effets » (`onPhaseStart` / `onPhaseComplete`). `onAllPhasesComplete` pour la fin du boss.
  - Déroulé : pupitres désactivés au lancement, ceux de la phase en cours activés ; dernier pupitre → pause du cycle → effets de fin → phase suivante (réglages de feux envoyés au cycle) → reprise après `Resume Delay` (3 s par défaut ; 0 = reprise à appeler depuis un événement ou une Timeline). Après la dernière phase, le cycle reste en pause.
  - Clic droit : *Terminer la phase en cours*, *Remplir les feux avec les valeurs de départ*.
  - Dans la scène : `BOSSPHASEMANAGER` + cylindres de test comme pupitres (`PhaseN_CylinderNN`), 4 phases.
  - Choix écarté : phases et pupitres en enfants dans la Hierarchy (impose le rangement de la scène).

- **Cage du joueur** (2026-11-08, refaite le 2026-11-09) : `BossCage`, une par pupitre. `Grab` fige le joueur, le passe en cinématique et lui fait suivre le point d'accroche chaque frame ; coupe `FallTracker` ; bloque la touche de vue (`CameraPanningExtension.UnlockViewToggle` ajouté, seul changement partagé). `Release` remet tout. Montée et descente codées dans la cage (plus de Timeline), branchées sur les phases : voir « Flow du niveau ».
- **Transition** (2026-11-08) : `BossTransition`, appelée par le `BossPhaseManager` au dernier pupitre, juste après la pause du cycle.
  - Joueur figé sur place (« coffre de BotW », **décidé**) : `isFrozen` + `PlayerInputManager.IsLocked` (crouch, balai, spray, tomates, interaction) ; la gravité continue.
  - Zombies vivants : gel **dédié**, montée provisoire de 8 m en 3 s, puis suppression. Barres de vie et minuteurs désinscrits. **Cadavres enlevés aussi** (2026-11-09, même gel et même montée : tout le monde est dégagé, comme la barre d'icônes).
  - **Case `Remove Enemies` par phase** (2026-11-11, validé en jeu, ecb549f2) : décochée, les ennemis restent figés pendant la transition (barres de vie et minuteurs gardés), puis sont **dégelés** quand le joueur est rendu (état d'avant le gel remis, sans élan ; les coroutines en cours au gel ne reprennent pas). `On Enemies Removed` part tout de suite, le flow continue. Dans la scène : phases 1 à 3 décochées, phase 4 cochée.
  - **Décidé** (2026-11-11, remplace « ils ne reviennent jamais » du 2026-11-08) : mieux vaut **apporter encore plus d'ennemis que les remplacer**. Ça pousse à se débarrasser des ennemis dès les premières phases.
  - Clic droit *Rendre le joueur* : fin de transition. **Le cycle reste arrêté toute la transition** ; `Resume Delay` compte à partir du relâchement (0 = reprise immédiate).
  - Limite : rouvrir le menu pause pendant la transition lève `IsLocked`.

Le flow complet du niveau, étape par étape (codé / branché / à faire / piste), est dans **« Flow du niveau »** ci-dessous.

**Flow d'entre-phases imaginé** (2026-11-08, piste) : 3e pupitre → caméra sur la sentinelle, un cercle explose → caméra revient sur le joueur → la cage le prend, monte → le décor se transforme dessous → la cage se déplace vers sa future position, se pose → elle le libère → texte rotatif « Phase 2 » + jingle (afficheur à part, nouveau script) → le cycle reprend à la fin du jingle. Des cages enlèvent les zombies vivants et d'autres apportent ceux de la phase suivante.
- Début de niveau normal, pour comparaison : jingle = `CountdownManager.countdownStartSound`, texte = `GameUIManager.ShowCountdown`, mais le cycle démarre après un délai **fixe** (`PupitreInteraction.gameStartDelay` 4,5 s), pas sur la fin du jingle.

**Suite**, dans l'ordre proposé :
- ~~**b.** Vider la barre d'icônes d'ennemis~~ (2026-11-09) : `EnemyIconsUI.ClearAllIcons` (vivants et cadavres, de la dernière icône à la première, délai réglable, sans compter comme un nettoyage), branchée sur le nouvel événement `BossTransition.onEnemiesRemoved` (fin de la sortie du dernier zombie, vivant ou cadavre, tout de suite s'il n'y en a aucun).
- ~~**c.** Zombies de chaque phase~~ (2026-11-09, validé en jeu ; puis pupitres qui descendent avant les zombies, validé) : liste `Zombies` par phase dans `BossPhaseManager` (ceux des phases 2+ désactivés dès `Awake`, donc pas recensés au lancement) ; *Faire entrer les zombies de la phase* (`BringInCurrentPhaseZombies`) → descente dans `BossTransition` (`dropHeight` 8 m, `dropDuration` 3 s, inertes pendant la descente, démarrage à l'arrivée) → `onEnemiesArrived` → *Remplir la barre* (`EnemyIconsUI.SpawnIconsForLivingEnemies`, ajout partagé, appelé par le boss seul). Vérifié dans le code : barre de vie, minuteur, détection de la sentinelle et lock-on suivent un zombie activé en cours de partie.
- ~~**d.** Brancher la cage sur la transition~~ (2026-11-09, validé en jeu) : une cage par pupitre ; `BossCage` = Bloc (monte et descend avec le joueur) > Barreaux (cachés sous le sol au repos) + Holdpoint, 4 mouvements réglables, `onRaised` / `onLowered` ; caméras de transition retirées de la cage, remplacées par `Sentinel Camera` sur `BossTransition`. Détail dans « Flow du niveau », étapes 6 à 14.
- ~~**Cercles de la sentinelle qui explosent**~~ (2026-11-10, validé en jeu, 3cddbbbb) : `BossCircleExploder` (sur le `ConcentricCircles Manager`), branché sur le nouvel événement `BossTransition.onSentinelShotLive` (plan sentinelle seul à l'écran, joueur posé dans la cage). Le cercle **le plus extérieur** restant explose (rayon mesuré sur les ampoules) : 4 cercles (2 / 2,6 / 3,3 / 3,9), 3 phases, celui de 2 m reste.
  - Montée en charge sur place (`Charge Duration`) : émission + `Charge Intensity` crans (comme l'Intensity HDR, +1 = ×2, montée linéaire), vers le blanc (`Charge Whiteness`).
  - Puis **les vraies ampoules** projetées (`CycleReactiveRenderer` coupé, détachées de la sentinelle), rebonds par raycasts sur `Collision Layers` = Ground + Obstacle (`Bounce`, `Friction`, `Settle Speed`) ; émission qui redescend à zéro pendant `Lifetime`, puis rétrécissement et destruction (**décidé** : elles disparaissent). Pas de Rigidbody ni de collider : aucune interaction avec le joueur ni les zombies (**décidé**).
  - `Sentinel Shot Duration` réglé à 5 s pour couvrir la séquence.
  - **Dernier cercle** (2026-12-01, validé en jeu) : une explosion de `Sparks_001` en plus sur chaque ampoule au moment de l'envol (case `Sparks On Each Bulb Last Circle`, cochée par défaut).
  - Restent : étincelles (champ prêt, pas de prefab) ; ~~caméra sentinelle masquable par les grands panneaux~~ (réglé, 2026-11-23 : les éléments s'effacent quand la sentinelle s'approche) ; ~~shake + léger zoom~~ (abandonné pour la démo, 2026-11-23 ; piste gardée : Perlin noise sur `CM_SentinelCamera`).
- Caméra : `BossCage` n'a plus de caméras ; le plan sentinelle et le plan d'installation sont sur `BossTransition`.
- Ensuite : ~~texte « Phase N » + jingle~~ (pas la peine a priori, 2026-11-23) ; pièges et décor qui se réinstallent ; musique par phase (clips encore `private` ; pas faite le 2026-11-23, à reprendre). Autres types d'ennemis (essaims, BrightEyes, bombes) non gérés par la transition.

**Ordre de travail d'origine**, pour mémoire : 1. ~~Caméra~~ 2. ~~Cycle~~ 3. ~~Pupitres et phases~~ (reste : abattre un cercle, figer le joueur, mise en place) 4. Cercles abattables 5. Géant (SO dédié, œil et lumière sur sa tête) 6. Fin (lasers, passerelle, pupitre central, sortie).

---

## Flow du niveau (écrit le 2026-11-09, à relire ensemble)

Légende : **[codé]** marche en jeu · **[branché]** codé et relié dans la scène · **[à brancher]** codé, reste à relier dans l'Inspector · **[à faire]** prévu, pas codé · **[piste]** imaginé, rien de décidé.

**Lancement de la scène**
1. `BossPhaseManager` (Awake) : tous les pupitres de boss désactivés ; zombies des phases 2+ désactivés. Ceux de la phase 1 sont là. **[codé]**
2. Phase 1 démarre tout de suite (Start) : ses pupitres activés, ses réglages de feux envoyés au cycle, `onPhaseStart`. Le cycle ne tourne pas encore. **[codé]**

**Début du combat** (le niveau normal, rien de spécifique au boss)
3. Le joueur active le pupitre de départ (`PupitreInteraction`) : compte à rebours, caméra qui monte de 4 m, barre d'icônes remplie avec les zombies de la phase 1, cycle lancé après 4,5 s. **[codé, existant]**

**Pendant une phase**
4. Le cycle tourne avec les fourchettes et la pression de la phase. Le joueur active les pupitres de la phase, se défend, jette les cadavres dans les fosses (« Cleaned Up ! » + icône rayée). **[codé]**

**Dernier pupitre d'une phase** (tout sur la même frame)
5. Cycle en pause (coupe tout, même en plein rouge). **[codé]**
6. `BossTransition.Begin(cage du dernier pupitre)` : **tout le monde figé** (**décidé**) : le joueur (élan remis à zéro), et tous les zombies, vivants et cadavres (gel définitif, barres de vie retirées). La caméra passe sur la sentinelle (`CM_SentinelCamera`, priorité 30) ; **une fois le fondu fini**, le joueur est posé dans la cage (téléportation cachée, case `Center Player`). **[branché]**
7. `onPhaseComplete` de la phase finie → `BossSentinelRotator.Stop` : la sentinelle se bloque d'un coup (**décidé**). **[branché]**
8. La phase suivante démarre : ses réglages de feux partent au cycle, `onPhaseStart`. Ses pupitres restent cachés. Les pupitres enfoncés de la phase finie restent en place pour de bon (**décidé**). **[codé]**

**Plan sentinelle puis cage** (enchaîné par les événements, ordre réglé dans l'Inspector)
9. Après `Sentinel Shot Duration` (5 s dans la scène depuis le changement de caméra, fondu compris ; l'explosion du cercle part dès que le plan est à l'écran, via `onSentinelShotLive`), passage au **plan d'installation** (`CM_InstallCamera` : fixe, en hauteur, Hard Look At sur `MainSentinel`, en enfant de `SENTINELPIVOT`). **[branché]**
10. Une fois ce fondu fini, cage du dernier pupitre : barreaux qui sortent du sol (1,5 m en 0,15 s), puis bloc qui monte avec le joueur (3,5 m en 1,5 s) → `onCageRaised` → *Enlever les ennemis* (`RemoveEnemies`). **[branché]** Une cage par pupitre (**décidé**, champ `Cage` du `BossPupitre`), pour la personnaliser sans code.
11. Montée des zombies figés (8 m, 3 s), seulement si la phase a `Remove Enemies` coché (sinon ils restent figés, dégelés à l'étape 14) → `onEnemiesRemoved` → *Vider la barre* + *Faire entrer les pupitres de la phase*. **[branché]**
12. Descente des pupitres (8 m, 3 s, pas activables en l'air) → `onPupitresArrived` → *Faire entrer les zombies de la phase*. **[branché]** Pupitres d'abord, zombies ensuite (**décidé**).
13. Descente des zombies, là où ils sont posés dans la scène → tous à terre → `onEnemiesArrived` → *Remplir la barre* + *Redescendre la cage* (`LowerCage`). **[branché]**

**Reprise**
14. Le bloc redescend (1,5 s) ; une fois posé, les barreaux rentrent d'un coup (0,15 s, **décidé**) ; joueur relâché (élan remis à zéro), **retour à la caméra normale** à ce moment-là (choix b, validé) → fin de la transition. **[branché]** (*Rendre le joueur* reste en clic droit, pour tester sans cage.)
15. `Resume Delay` compté depuis le relâchement → le cycle reprend au vert → `onCycleResumed` → `BossSentinelRotator.Resume` (la sentinelle repart). Retour à l'étape 4. **[branché]**

Fondus des caméras : `Custom Blends` dans `Cameras/SwitchHighLow.asset` (**fichier partagé** par le prefab `GESTION CAMERAS` et ~40 scènes ; les 3 fondus ajoutés ne jouent que pour `CM_SentinelCamera` / `CM_InstallCamera`, qui n'existent que dans le boss).

Sentinelle : séparée du `GiratoireReverse` (désactivé, à supprimer quand on sera sûr) sous `SENTINELPIVOT` (X 4, Y 0,05, Z 15,24), qui porte `BossSentinelRotator` (−30°/s, axe vertical monde, comme `RotatingPlatform_02`). Le `Y = 103` de l'ancien `ConcentricCircles Manager` venait de l'échelle aplatie du `Giratoire` (Y × 0,05).

**Dernière phase**
16. Étapes 5 à 10, puis `onAllPhasesComplete` ; le cycle reste en pause, le joueur reste dans la cage en haut (rien ne la redescend). **[codé, rien de branché]**
17. Fin : passerelle, pupitre central, « pan pan pan », porte, ciel bleu, fondu au blanc, écran de fin de démo. **[à faire]**
    - **Architecture posée le 2026-11-14**, en trois parties après l'explosion du dernier cercle :
      1. **Sentinel off** : ce qui existe (`BossEndSequence`) : le cylindre central gonfle, se rétracte, Global Volume sombre, cercles concentriques rétractés. **Moyennement convaincant, manque de peps** (à retravailler). Se termine par le lever d'un rideau qui laisse entrevoir le couloir.
      2. **Final curtains** : une allée simple, 5 ou 6 rideaux à la suite. Chaque trigger ouvre le rideau suivant (écarté, levé, autre ouverture…) et révèle le suivant. Effet un peu étrange, façon Red Room de Twin Peaks.
      3. **Transition room infinie** : après le dernier rideau, une TransitionRoom avec énormément de portes (déjà en place), qui mènent toutes à la fin, sans que le joueur le sache. On franchit une porte → trigger final → **fondu au noir** (remplace le fondu au blanc) → écran de fin : **réessayer un niveau, retour au menu principal, quitter le jeu**. Salle simple : un sol, les portes face au joueur (orientées −Z), la salle part en +X. Infini **[validé en jeu le 2026-11-15]** : `InfiniteStrip` (Boss/) sur une **bande** de 3 modules (`Module01` à `03`, X 50 / 60 / 70, pas de 10 m = sol de 10 m en X) ; le joueur reste sur le module du milieu, le module du bout opposé passe devant lui ; en reculant, jamais plus à gauche que le départ. Rien de créé ni détruit, pas de téléportation. Piège rencontré : un module à 8 m au lieu de 10 (sols qui se chevauchent, ça a l'air collé) → trou de 2 m au recyclage. `DoorBasic` passé en **position locale** pour que les portes suivent leur module (TransitionRoom vérifiée sur SlipperyFloor). « Réessayer un niveau » = scène `LevelSelect` (index 2, fonctionne d'après l'utilisateur le 2026-11-15), comme `LevelManager.LoadLevelSelect()`.
    - **Rideaux du couloir** : `SlidingCurtain` (sur le rideau : latéral deux panneaux, latéral un panneau, par le haut, haut / bas ; `Delay`, `Duration`, `Distance` ; ne s'ouvre que par `Open()`, reste ouvert) + `CurtainTrigger` (GameObject à part, **liste** de rideaux, placé à distance ; ligne cyan vers chaque rideau quand il est sélectionné). **[validé en jeu]** **Effet retenu le 2026-11-15 : la cascade** (un trigger lance plusieurs rideaux, `Delay` croissants : un rideau s'ouvre, plus loin un autre, etc.), plutôt qu'un trigger par rideau. `MetalShutter` écarté : il se détruit une fois ouvert, et sa seule présence masque toutes les barres de vie (`EnemyHealthBarManager`).
    - **Bombes à la fin** : les 4 `BombSpawner` décochés sur `onAllPhasesComplete` ; décocher le script arrête maintenant vraiment le lanceur (sa boucle est une coroutine), lanceur et bombe restent visibles, inertes. Une bombe déjà lancée explose quand même. **[validé en jeu, c59d0cc6]**
    - **UI du joueur coupée** : `GameUIManager.HideGameplayBars()` branchée sur `onAllPhasesComplete` (dernier pupitre). **[validé en jeu le 2026-11-15]**
    - **Course finale et panneau de fin** (2026-11-16) : trigger A → `BossEndRun.Play` (le joueur perd la main, le perso court seul vers `EndRunWaypoint` puis en +X ; pilote automatique `SetForcedMove` dans `PlayerPhysicsMovement`) ; générique = TMP posés dans la grande salle avant les modules ; trigger B → `BossEndRun.End` : `FadeImage` au noir en 4 s + volume des pas à zéro, perso figé, pause bloquée (`LevelManager.BlockPause`), puis `EndChoicesPanel` (`DemoEndPanel`, navigation de `MainMenuUI`) : Replay a Level (→ `LevelSelect`, vérifié), Main Menu, Quit Game. Clés `demoend.replay`, `demoend.mainmenu`, `menu.quitgame` ; **FR à revoir par l'utilisateur dans la Sheet** (« Rejouer un niveau » proposé par Claude, l'utilisateur avait dit « réessayer »). **[codé, en test]**
    - **Fin par la porte** (2026-11-23, validé en jeu) : le trigger B (`Trigger TransitionRoom04`) appelle maintenant `BossEndRun.Stop` (fin de la course, le joueur reprend la main dans le couloir allongé) ; `InfiniteStrip` décoché ; boutons des autres portes coupés (`InteractBubble` décoché en scène) ; `DOOR FINALE` : InteractBubble à 5 m, `DoorEnterTrigger` **retiré** de son `ExitTrigger` (décoché, il recevait quand même `OnTriggerEnter` et chargeait le niveau suivant), remplacé par un `CinemachineTriggerAction` (layer Human) → `DoorBasic.ForceClose` ; porte refermée → champ `Final Door` de `BossEndRun` → `EndNow` : coupure nette au noir (`FadeImage` = fond noir du menu) + panneau de fin, sans fondu. `End()` (fondu 4 s) gardé, plus branché. Puis (2026-11-23) : portes du couloir mortes (scripts retirés, boutons rouges), menu de fin et noir rangés sous `CadreTV`.
    - **Volumes de la fin** (2026-11-16, en réflexion, l'utilisateur y repense à tête reposée) : `Global Volume` toujours allumé dessous ; `ENDVOLUME` (Priority 1) monte par `VolumeWeightFade.FadeIn` sur `onRetract`, redescend par `FadeOut` sur un trigger (le branchement sur `onDecorEvacuated` marchait mais n'était pas satisfaisant). Piège rencontré : éteindre le volume sombre avant que le normal revienne laisse la scène **sans aucun volume** (rendu brut, « rallumage »). `ENDVOLUME` utilise `PostVictory Profile` d'It's Show Time : le retoucher pour le boss changerait aussi la victoire d'It's Show Time (copie à faire seulement si on veut les régler séparément). Les flashs de victoire ne modifient pas ce fichier (`Volume.profile` travaille sur une copie en mémoire) ; il apparaît modifié dans git pour des fins de ligne seulement. TransitionRooms normales, pour mémoire : `PostVictorySequencer`, volume tagué `VolumePostVictory` à weight 0, flashs de `Color Filter` à la victoire, puis weight → 0 en 1,5 s après le rideau (le volume normal du niveau n'est jamais éteint).
    - **Pièce grise + spot** (2026-11-27, « beaucoup mieux », timings et exclusions à ajuster) : le volume sombre ne laissait aucun signal ressortir. Déroulé : `onRetract` → `ENDVOLUME.FadeIn` (1,5 s, profil `BossEnd Profile` propre au boss) + `Enddelay.Trigger` ; `Enddelay` (`DelayedEvent`, 1,5 s = durée du Fade In, à recaler à la main) → `SwapMat.Swap` (`MaterialSwapper` sur `Root`, décor rangé dessous, matériau `BlackEND`, exceptions par GO ou layer, joueur épargné) + `SpotDelay.Trigger` ; `SpotDelay` (A) → `LightFadeIn.FadeIn` (`REDLIGHTS` + `Spot Light` de 0 à leur intensité en 1 s) + `ENDVOLUME.FadeOut` (1 s, retour au volume normal) + `Curtain 00.Open` (son Delay = B). `onDecorEvacuated` ne garde que `EndPlayerFreeze`. `Trigger Volume` décoché. **[réglé autrement]** (confirmé le 2026-12-03) : retour aux couleurs et SFX de la séquence remplacés par d'autres choses mises en place par l'utilisateur. Cylindre (2026-11-27) : plus de gonflement, seule la contraction compte (Delay 0, Grow Scale 0, Ramp Duration 0,75 = contraction + glow, Retract 0), au moment des explosions du dernier cercle ; `onRetract` part donc à la fin de la contraction. `MaterialSwapper.Swap` refusé hors Play (le lancer dans l’éditeur avait noirci la scène sauvegardée).
    - **Rideau de fin** : `Decor Exit` et `Curtain` vidés dans `BossEndSequence` → `onDecorEvacuated` part juste après la rétraction ; il ouvre un `SlidingCurtain` (`Curtain 00`, avec son `Delay`) et rend la main (`EndPlayerFreeze`).
    - **Reste à faire, fin et polish** (liste de l'utilisateur, 2026-11-16) :
      - Après le fondu de 4 s : un texte « Merci d'avoir joué ! » sur fond noir ; un appui → le panneau des 3 options.
      - Chaîne (LineRenderer) des ennemis qui descendent du plafond : polish.
      - Pupitres qui descendent : polish, pas encore la bonne idée.
      - **Sons** : sphères qui rétrécissent, cylindre (montée, rétraction), changement de Global Volume, et un peu partout.
      - **Musique** du boss (gros morceau).
    - **Caméra du couloir (END)** : recette Trou normand. TriggerAction `Activate`, **Priority 40** comme `CM_Exit` (que `BossEndSequence` laisse à 40), **GameObject décoché au lancement**, sinon elle passe devant `CM_NormalMode`. **[validé en jeu]**
    - **Portes de la salle** (proposé, non tranché) : réutiliser la porte de la TransitionRoom (Press X via `DoorBasic`) avec deux champs facultatifs dans `TransitionRoomDoor` : scène forcée (écran de fin de démo) et couleur du fondu (`SceneFader` a le noir en dur). Puis une scène `DemoEnd` (texte + « Retour au menu principal », EN / FR).
    - **Sans cage** : vérifier si le joueur peut bouger après la dernière phase (`BossTransition.Begin` le fige ; `onDecorEvacuated` → `EndPlayerFreeze` prévu).

**Ce qui doit venir s'insérer** (voir « Flow d'entre-phases imaginé ») : explosion d'un cercle pendant le plan sentinelle **[branché]** (la durée de l'étape 9 reste fixe ; attendre la fin de l'explosion : plus tard) ; pièges et meshes de décor qui se réinstallent pendant que la cage est en haut (avant l'étape 14) **[à faire]** ; cages qui enlèvent et apportent les zombies (remplacent les montées et descentes des étapes 11 et 13) **[piste]** ; texte « Phase N » + jingle, cycle qui reprend à la fin du jingle (remplace l'étape 15) **[à faire]**.

**Décisions du 2026-11-09 sur le flow**
- **Pupitres** (**décidé**, fait) : ils descendent comme les zombies, avant eux (étapes 9 à 11).
- **Joueur** (**décidé**, fait pour pupitres et ennemis) : la cage le saisit, le monte, et ne le redescend que quand **toute la scène est réinstallée** : pupitres, ennemis, pièges et meshes de décor. Aujourd'hui, la descente attend l'arrivée des zombies ; les pièges et le décor viendront s'intercaler avant.
- **Après la dernière phase** (étape 16, joueur resté dans la cage en haut) : on verra plus tard.
- **`GoalDoor`** (**décidé**, fait) : `Require All Enemies Killed` décoché sur le `LevelManager` de la scène (coché, avec `goalDoor` relié, et `totalEnemies` ne compte que la phase 1 → la porte s'ouvrirait en plein combat). Plus tard, sans doute une **BossGoalDoor** dédiée, avec des effets différents.

**Points à vérifier**
- **« Cleaned Up ! » qui peut se taire en cours de combat** : vu en jeu le 2026-11-09, il s'affiche bien en phase 2. Mais `CleaningBonusManager` croit avoir fini quand il a nettoyé autant de cadavres qu'il y avait de zombies au lancement, toutes phases confondues (les zombies enlevés par la montée ne comptent pas) ; passé ce nombre, il ne l'affiche plus (l'icône est quand même rayée). À corriger si ça arrive en jeu. « Spick and span ! » sortira à chaque phase où tout est nettoyé.

**Questions de la prise de note du 2026-11-13** (non tranchées)
- **« Cleaned Up ! » dans le boss : état des lieux.** Pas de texte actuellement, pas de jingle non plus (à rapprocher du point ci-dessus).
- **Icônes sur les pupitres ?**
- **Textes UI de victoire** : lesquels, et à quel moment du flow (étape 17, fin de démo) ?
- **Montée en surcharge avant l'explosion d'un cercle** : cercles concentriques (plutôt des anneaux) ou cercles plats ?
- Nouveaux textes à faire naître en EN + FR si la VF est en place avant (voir `VF_DEMO.md`).

---

## L'arène

- Une immense salle **ronde ou octogonale** (non tranché), entourée de **gradins vides** : le plateau d'une émission sans public.
- Au centre, une **fosse à pics**, avec **la sentinelle** au-dessus.
- On joue sur un **grand anneau (rim)** autour de la fosse : **on tourne autour de la sentinelle**. C'est le point fort du niveau.
- Gradins : un octogone se fait avec 8 SeatingStand droits ; un cercle demanderait de les courber.
- Suggestion : la caméra est derrière le joueur, donc plus loin du centre que l'anneau, au-dessus des gradins. Garder des gradins assez bas pour qu'ils ne masquent pas le jeu.

## Déroulé (décidé, 2026-11-07)

**Vocabulaire** (décidé) : une **phase** = activer **3 pupitres** et **abattre un cercle concentrique de la sentinelle** (les anneaux d'ampoules du `ConcentricCircles Manager`, précisé le 2026-11-09 : **pas** les splines de roaming obstacles). Les **cycles** de la sentinelle (vert, alerte, rouge) tournent normalement pendant toute la phase. Chaque phase terminée **fait exploser un morceau de la sentinelle**, et la pression monte.

- **Phase 1** : un cercle de roaming obstacles + des ennemis. 3 pupitres.
- **Phase 2** : un nouveau cercle de roaming obstacles, d'autres ennemis arrivent en renfort. 3 pupitres.
- **Phase 3** : 3 cercles avec **du vide entre eux**, des **plateformes refuges** régulièrement. 3 pupitres.
- **Entre deux phases** : **le joueur est immobilisé** pendant la **mise en place** des épreuves suivantes et de leurs pupitres (côté plateau TV : on voit la suite se monter devant nous).
- **Phase 4** :
  - Les sphères de la sentinelle s'assemblent à la place de la tête d'un **gros zombie impressionnant qui nous suit en permanence**. Les cycles restent actifs.
  - **Sa tête porte l'œil de la sentinelle** (décidé) : le laser pointé sur le joueur et le tir partent de sa tête.
  - **3 pupitres** ; chacun allume **un laser qui pointe vers l'ennemi et le suit**.
  - Quand les 3 sont activés, **une passerelle se déploie** (décidé) au-dessus de la fosse jusqu'à **un pupitre central** ; on appuie : **pan pan pan, explosion, victoire**.
  - **L'ennemi pendant le feu rouge** : plutôt il **continue de bouger**, à confirmer à l'équilibrage.

Les phases 1 à 3 tiennent sur des pièces déjà existantes ; la phase 4 est la seule qui demande un vrai nouvel ennemi.

## Terrain et changement de décor (idées brutes, 2026-11-10, rien de tranché)

**Constat** (utilisateur) : la salle actuelle = une fosse + un rim très large. Ça marche, mais c'est très rigide. Idéalement : **un rim étroit**, et au-delà **un cylindre de sol** qu'on pourrait bouger, tourner, etc. Autre point : **les roaming obstacles ne sont pas gérés** au dernier pupitre d'une phase.

**Idées brutes de l'utilisateur** :
- Obliger le joueur à aller activer des pupitres **à l'extérieur**, puis, à la phase suivante, un **chemin ardu (sauts au-dessus du vide)** pour aller activer **plutôt vers l'intérieur**.
- **Phase 1** : seulement des roaming obstacles.
- **Phase 2** : la même chose, avec des ennemis.
- **Phase 3** : **la moitié du sol devient du vide**.
- À rapprocher du « Déroulé (décidé, 2026-11-07) » ci-dessus : là-bas, la phase 1 a déjà des ennemis et la phase 2 un nouveau cercle d'obstacles. À rediscuter ensemble.

**Contraintes techniques** (lues dans le code et les notes) :
- **Sol qui bouge sous le joueur** : déjà fait dans `Level_Acid_02` (`PlatformRotator` + `AnimatedPlatform`). Les zombies vivants ne suivent pas, la grille A\* ne bouge pas avec le décor. **Jamais `IMovingPlatform`** (`RotatingPlatform`…) pour un décor : la sentinelle voit le joueur « en mouvement » dès qu'il est dessus.
- **Bouger le terrain pendant la transition** (cycle en pause, zombies partis, joueur dans la cage) évite presque tout. Ça se place avant l'arrivée des pupitres et des zombies, comme prévu (la cage ne redescend qu'une fois la scène réinstallée) ; la grille A\* serait à recalculer à ce moment (à vérifier). **C'est la voie retenue** (voir « Décidé » plus bas).
- **Roaming obstacles** : `RoamingObstacle` (partagé avec le solo) avance chaque frame, sans lien avec le cycle : il continue pendant la transition. Le désactiver arrête le mouvement, depuis un script du boss, sans toucher au fichier partagé (`OnDisable` à vérifier). Splines en enfants du cylindre : elles suivraient ses déplacements.

**Suggestions** (non tranchées) :
- Cylindre en **secteurs** (8 pour un octogone) qui montent ou descendent pendant la transition : trous, murs, chemins différents d'une phase à l'autre. Repères de hauteur : franchissable en marchant jusqu'à 0,3 m ; infranchissable au-dessus de 0,66 m (0,75 conseillé).
- **Anneaux qui s'écartent** (vide entre eux, plateformes refuges) : rejoint la phase 3 du déroulé.
- **Rotation du cylindre pendant la transition** : ce qui était derrière la sentinelle passe devant ; peut-être le moins cher pour un effet « tout a bougé ».
- **Écho à la sentinelle** : elle rétrécit pendant que l'arène s'ouvre ou se complique.
- Roaming obstacles en fin de phase : s'arrêtent et restent, sont enlevés comme les zombies, ou sont remplacés par ceux de la phase suivante.

**Décidé** (2026-11-10) : **le terrain ne change que pendant les transitions** (jamais en combat).

**Questions ouvertes** : la zone extérieure, c'est quoi pour le joueur : de l'air, du danger, ou ça change selon la phase ? Que deviennent les roaming obstacles d'une phase à l'autre ?

## Fin (décidé)

- **Une porte s'ouvre** ; on devine **un ciel bleu** et on entend **des oiseaux** ; on sort ; **fondu au blanc**.
- **Minimum absolu de cinématique** : ni la DA, ni l'esprit du jeu. **Suggérer plutôt que montrer.**
- Après le fondu : l'écran de fin de démo (décidé le 2026-11-07 : écran simple avec « Retour au menu principal »).

---

## Caméra (validée le 2026-11-07, sans code)

Qui décide des caméras dans les niveaux normaux : **`CameraPanningExtension`** (classe enregistrée sous l'ancien nom `CameraPanningController` dans les scènes), posée sur **`CM_NormalMode`** et dans le prefab `GESTION CAMERAS`. Elle :
- donne la priorité à la vue normale ou à la vue basse (touche de vue, seulement après le pupitre, bloquée à la victoire) ;
- fait monter la caméra de **+4 m** (`verticalOffset`) en ~1,5 s après le pupitre (`OnPlayerExitStartZone`, appelé par `PupitreInteraction`) ;
- en vue basse, rend transparent ce qui est entre la caméra et le joueur (layer 3) ;
- gonfle le rayon du premier membre de son Target Group quand le joueur recule **en −Z monde** (dézoom pour les niveaux en ligne droite). `radiusGrowSpeed` n'est lu nulle part.

Autres caméras : `CM_StartZone` (remplacée au pupitre), `CM_FinalZone` (`SimpleLateralPanning`, activée par `CameraZoneSwitcher` → `SetPrimaryCamera`), caméras de victoire / TransitionRoom (`VictoryUI`, `PostVictorySequencer`). `CameraFollow` ne sert que dans les scènes `OLD`.

**Réglages de Rush Hour IV** (scène seulement, les autres niveaux ne sont pas touchés) :
- `CM_NormalMode` : `CinemachineFollow` sur le Player, (0, 3, −1), World Space ; `HardLookAt` sur **`Target Group NormalView` = Player + MainSentinel** ; `GroupFraming` en Dolly Then Zoom (80 %). Hauteur réelle ≈ 3 m + 4 m de montée + le recul du Group Framing (qui monte la caméra quand le groupe s'élargit).
- **Champ Target Group de `CameraPanningExtension` vidé** : son dézoom en −Z faisait sortir le perso du champ au bout +Z de la salle.
- `CM_LowView` : même montage, sans `CameraPanningExtension` (donc sans les +4 m), vise `Target Group LowView` = Player + MainSentinel. **Follow Offset Y passé de 3 à 5** (validé).
- Résultat : après le pupitre, la caméra regarde le long de la droite joueur → sentinelle partout dans la salle.
- **`CM_FinalZone` et son `FinalZoneTrigger` (`CameraZoneSwitcher`) supprimés** (2026-11-10) : restes du niveau normal, le trigger était sur l'anneau ; piste d'un passage parasite en vue basse entre deux phases. Seule la touche de vue (L / bouton Nord) met `CM_LowView` en avant dans le code.
- **`SpikesFaceCamera`** sur la fosse (2026-11-10) : les pics tournent autour de leur axe vertical vers la caméra.
- Non lu : le `TargetGroupProxy` du prefab `GestionTargetGroups` (plus utilisé par l'utilisateur ; vérifier qu'il n'agit sur aucun groupe si un comportement bizarre apparaît).

## Besoins techniques et état du code (lu le 2026-11-07)

`SentinelCycleManager`, `PupitreInteraction`, `SentinelDetector` sont partagés avec tous les niveaux solo et multi : toute modification passe par la checklist de non-régression solo.

| Besoin | Ce qui existe | Ce qui manque |
|---|---|---|
| **Pause du cycle entre deux phases** | `StopCycle()` (coupe timer et sons), `StopCycleForVictory()` (remet aussi les visuels au vert), `StartGameCycle()` relançable après un `StopCycle`. | Une pause/reprise propre : arrêter au vert, relancer sans recalculer la « distance initiale ». |
| **Pression par phase** | La pression vient de la **distance en Z** à la porte (ou à la sentinelle) et des ennemis tués ; elle règle la durée des feux, le pitch de la musique et de l'alerte. `disableDistancePressure` (Coin Race) la met à plat. | Chaque feu tire un petit random dans une fourchette fixe ; la fourchette va vers des durées plus courtes à chaque phase terminée. Suggestion : une liste de 4 fourchettes (vert / rouge) réglable dans l'Inspector, une par phase. |
| **Pupitre d'épreuve** | `PupitreInteraction` a un `UnityEvent onActivated`, mais il est taillé pour le pupitre de départ (countdown, volet, caméra StartZone, lance les cycles). | Un pupitre léger (interaction + `onActivated`) et un gestionnaire de phase qui compte 3 pupitres et lance la suite. |
| **Cercles de roaming obstacles** | `RoamingObstacle` suit une spline (`SplineContainer`), vitesse et sens réglables. (`ConcentricCirclesSpawner` pose les ampoules de marquee, pas les obstacles.) | Abattre un cercle, en ajouter un, changer la vitesse. Reprendre l'existant ou composant dédié : non tranché. |
| **Ennemi géant** | Hitter = `EnemyAI_AStar` + `EnemyStats` (SO) ; un Hitter big existe. | Un SO dédié (vitesse, portée, PV). |
| **Sensible aux tomates** | Déjà le cas pour tout `EnemyAI_AStar` : dégâts (`bottleDamageTaken`) + étourdissement (`StunAndChase`). | Des PV assez hauts pour que les tomates ne le tuent pas, s'il ne meurt que par les lasers. |
| **Œil et CentralLight sur la tête** | `SentinelCentralLight` (lumière pilotée par le cycle). La détection lit `gm.sentinelEye.position` à chaque frame : un œil qui bouge devrait marcher (non testé). | Re-parenter lumière et `sentinelEye` sur la tête à la phase 4 ; faire partir lasers et tir de la tête. |
| **Lasers de la phase 4** | `SentinelLaserManager` trace des lasers (LineRenderer) de l'œil vers joueur et ennemis, et anime un tir d'un point à un autre (`TriggerShotAnimation`). | 3 lasers allumés par pupitre qui suivent le géant ; le « pan pan pan » final. |

Remarques :
- **La pression actuelle ne marche pas sur un anneau** (distance en Z) : une autre source est nécessaire pour ce niveau.
- Le calcul de pression est **recopié 5 fois** dans `SentinelCycleManager` : suggestion, le regrouper en une seule fonction avant d'ajouter la source « par phase ».
- `SentinelDetector` voit **à 360°** (raycasts sans angle ; seuls les obstacles cachent).

---

## Questions ouvertes

- Rond ou octogone ?
- L'ennemi géant au feu rouge : bouge ou s'arrête (équilibrage) ?
- Qui fait tourner les cycles quand la sentinelle est devenue la tête du géant (à voir dans le code) ?
- Cercles : reprendre `RoamingObstacle` tel quel ou composant dédié au combat ?
- Le contenu exact des « morceaux de sentinelle qui explosent » (visuel seul, ou effet de jeu : voir pistes).

## Pistes non retenues ou en réserve (historique du brainstorming)

- **Autres buts envisagés** : bombes (BombSpawner) qui touchent la sentinelle jusqu'à la vaincre (« très, trop GLaDOS ? ») ; hordes qui entrent par l'extérieur ; nettoyer le sol de ses ennemis. Suggestion : en faire des épreuves d'une phase plutôt que tout le combat.
- **Premier exemple de manche** (avant le rythme de 3 pupitres) : 10 pupitres, chacun fait exploser un roaming obstacle, puis la sentinelle tue les ennemis restants.
- **Matériau d'épreuves** (classement de l'utilisateur) : pièges et terrain (fosses, sol glissant), ennemis statiques (BrightEyes, bombes), vrais ennemis ; outils : tomates, spray, balai. Vu dans le code : la tomate étourdit et touche les `LockableTarget` ; `TomatoCrate`, `BroomPedestal` existent.
- **Idées de manches** : anneau qui se transforme (fosses, sol glissant) ; pupitres-cibles à toucher à la tomate dans les gradins ; hordes par les accès des gradins avec balai donné sur un socle ; « best-of » des mécaniques de la démo.
- **Effets de pupitres variés** : faire exploser un obstacle, refermer une fosse, éteindre un BrightEyes, faire descendre une caisse de tomates.
- **Morceaux de sentinelle qui changent le jeu** (coûteux) : cycle de plus en plus déréglé, ou œil cassé qui crée un angle mort.
- **Phase 4, autres façons d'en finir** : l'attirer dans la fosse (charge esquivée) ; objets des cintres qui lui tombent dessus ; sphères détachées à pousser au balai dans la fosse (« le nettoyeur nettoie la machine ») ; repli sans boss (l'anneau s'effondre, course vers la porte).
- **Lore** : pupitres qui descendent des cintres (machinerie de théâtre) ; le nettoyeur démonte la machine ; texte de la machine à chaque pupitre (polie, gênée, puis inquiète), par exemple « Je vais devoir m'en occuper moi-même. » à l'arrivée du géant.
