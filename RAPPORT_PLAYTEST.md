# Rapport de playtest

> Liste d'actions tirée des notes prises en jeu avec F2 (`NOTES_PLAYTEST.md`, boîte de réception brute).
> Une session par section, niveaux dans l'ordre du catalogue. On coche dans Unity au fil des corrections ; une session entièrement cochée peut être archivée ou supprimée.
> Ce qui dépasse un niveau (bug d'un système, idée de design, chantier technique) va dans `CE_QUI_RESTE_A_FAIRE.md`.

---

## Session du 2026-10-27

### It's Show Time
- [x] Murs, marquee lights et caméra ne disparaissent pas après la victoire (2026-10-29 : calques Obstacle + MarqueeLights, 1 objet)

### Go for a Spin
- [x] Sol de la cabine de StartRoom un peu surélevé par rapport à la StartZone (regarder les overrides du prefab)
- [x] Murs latéraux : épaisseur à 0,2 et hauteur à baisser (2026-10-29)

### Handle Hurdles
- [x] Sol de la cabine de StartRoom surélevé, comme Go for a Spin (overrides ?)

### Strange Attractor
- [x] Le joueur apparaît dans la salle StartRoom, pas dans la cabine (2026-10-29)

### Go with the flow (`Level_GoWithTheFlow01`)
- [x] Les deux murets finaux ne disparaissent pas à la victoire (2026-10-29)

### Rush Hour I (`Level_TrafficJam_01`)
- [x] Les murs latéraux ne disparaissent pas à la victoire (2026-10-29)
- [x] Son final plus fort ou différent des autres scènes : **trouvé** (2026-10-29), override de `Lights Off Sound` sur le VictoryManager (`TransitionRoom_VolumeSwitch_02` au lieu du `_03` du prefab). Reste à faire : clic droit sur le champ → Revert. **Mis de côté pour le moment (2026-10-29).** (It's Show Time a aussi un override, `Interrupteur.wav` : voulu ?) (réglé le 2026-12-01, utilisateur)

### Death Row I (`Level_WesternFlow`)
- [x] Lumières : éclairent bien le décor mais trop violemment le joueur (réglé le 2026-12-01, utilisateur)

### Flower Power III (`Level_Flower03`)
- [x] Mur de gauche mal placé par rapport à l'EndCurtain (2026-10-29)
- [x] Mesh gris clair visible tout à la fin dans le couloir de sortie (corrigé dans le prefab TransitionRoom ? → override dans la scène) (2026-10-29)

### TomaThrow (`Level_TomatoFest_01`)
- [x] Pas de VictoryManager ni de TransitionRoom : confirmé et équipé le 2026-10-29 (VictoryManager, TRANSITIONROOM, rideau, bornes)

### Lava Train I
- [x] Cercles concentriques de la sentinelle un peu bas au-dessus de la porte
- [x] Le ground et les marquee lights ne disparaissent pas à la victoire (2026-10-29)
  - 2026-10-29 : le VictoryManager n'a ni `Layers To Hide On Victory` ni `Objects To Hide On Victory` (vides dans le prefab). Reprendre le réglage de TomaThrow (Obstacle, Ground, Lockable, MarqueeLights). À préciser : ground visible sous l'écran de victoire ou à la toute fin ?
- [x] TransitionRoom trop haute (2026-10-29)
- [x] Pas de `PostVictoryBounds` (2026-10-29)

### Lava Train II
- [x] Cercles concentriques trop bas
- [x] La TomatoUI ne disparaît pas à la victoire : `GameUIManager.HideGameplayBars` cache maintenant les TomatoUI, J2 comprise (2026-10-29)

### Trou normand (`Level_TrouNormand`, hors catalogue)
- [x] On peut s'échapper de l'ascenseur pendant la montée : **résolu** (commit ff764b82). Cause : le MeshCollider d'un mesh de décor placé en plein dans le passage de la montée ; retiré de la cage d'ascenseur. (La piste Timeline / Transform hors physique était fausse.)
- [x] Au restart, on entend le son de montée du rideau (curtain rise) alors que ce niveau n'a pas de rideau : trouver quel composant le joue (note du 2026-10-28) (réglé le 2026-12-01, utilisateur)

### Lava Train III
- [x] EndCurtain coché `Static` → ne monte pas : décocher Static (2026-10-29)
- [x] Level art à faire (noté le 2026-10-29, **fait le 2026-11-13**) ; précisé le 2026-11-13 : petits rochers naturels, étudier les plateformes, etc. C'est encore un peu vide.

### Renvoyé dans `CE_QUI_RESTE_A_FAIRE.md`
- Porte de StartRoom qui rejoue son animation au redémarrage (BUGS)
- Spot rouge resté allumé après la victoire + vérifier sa présence dans tous les niveaux de la démo (BUGS, TECH)
- Bake des lumières pendant le dev (TECH, avec le static batching)
- Décor de « niche » de la StartRoom, BrightEyes à revoir (GAME DESIGN) ; shader « paillettes » (POLISH)

---

## Session du 2026-10-30

### Tous niveaux
- [x] Coup de balai à vide : plus aucun son. **Corrigé le 2026-10-31** : son à vide remis en fin de `OnBroomHit`. **Cause trouvée** : ce n'est pas un réglage d'Inspector, le code « AUDIO MISS » (`stats.broomSound` joué si le coup ne touche rien) a été retiré de `BroomAttackSystem.OnBroomHit` le 2026-04-02 (commit 756447ff « bomb »). Le clip `broomSound` est toujours renseigné dans `HammerGirl`, il n'est plus lu nulle part.
- [x] Coup de balai sur les cubes explosables (`PhysicsProp`, Flower Power II) : pas de son. Les props n'ont jamais eu de son au coup de balai : avant avril, c'était sans doute le son « à vide » qu'on entendait (le prop ne compte pas comme une touche). **Corrigé le 2026-10-31** avec le son à vide (un son propre aux props reste possible plus tard).
  - Au passage (2026-10-31) : props composés gérés (Rigidbody + `PhysicsProp` sur le parent, colliders sur les enfants, tous en layer Prop, MeshColliders convexes — ex. prefab `DUMMY`) : balai et bombes cherchent `PhysicsProp` dans les parents, une seule poussée par prop. Nouvelle option `Push At Hit Point` sur `PhysicsProp` (poussée au point touché par le balai, sans `Broom Torque`), décochée par défaut.
- [x] Blinder sans animations (Lava Train III). **Corrigé le 2026-11-07** : le prefab `ZombieBlinder` portait encore `EnemyIdleVariant` (hérité du Chaser), qui au `Start` remplaçait le `BlinderController` posé en override de scène par une variante d'idle du Chaser → les triggers de `ChargeAttack` (`Surprised`, `Run`, `Idle`) n'existaient plus dans le controller actif. Pit'em All marchait parce que l'instance avait retiré le composant. Correctif : `EnemyIdleVariant` supprimé du prefab. Le prefab est aussi passé sur `BlinderController` + avatar `TPose_Blinder` (même jour) : un nouveau Blinder est juste sans override de scène.

### Void I (`Level_Casino`, « Call of the Void »)
- [x] Ajouter des ennemis (réglé le 2026-12-01, utilisateur)

---

## Session du 2026-11-13 (prise de note rough + notes dictées du 2026-11-06 / 07)

### Tous niveaux
- [x] « Cleaned Up ! » qui n'a pas marché dans un ou deux niveaux (lesquels : oublié). Deux pistes déjà connues, voir `CE_QUI_RESTE_A_FAIRE.md` : champ `Enemy Icons UI` vide sur `CleaningManager` (liste de scènes dans BUGS, dont Flower Power II) ; anciennes fosses grille, qui ne font aucun Cleaned Up (Lava Train III, Western Canyon : migration en fosses spline, TECH). (réglé le 2026-12-01, utilisateur)

### Go with the flow (`Level_GoWithTheFlow01`)
- [x] UI de victoire sans textes ? (note du 2026-11-06) (réglé le 2026-12-01, utilisateur)
- [x] Faire un petit couloir pour aller du tapis roulant vers la clé (note du 2026-11-15) (réglé le 2026-12-01, utilisateur)

### Death Row I (`Level_WesternFlow`, « Row Deal »)
- [x] Uniformiser les blocks (note du 2026-11-07) (réglé le 2026-12-01, utilisateur)
- [x] Poutre piège : si elle tombe, on est bloqué dans le niveau (note du 2026-11-07). Elle est voulue (équilibre précaire, tombe si on passe trop lentement) → en faire réapparaître une neuve à l'emplacement initial (piste : un switch). Ne pas détruire les anciennes : les poutres tombées restent et illustrent nos échecs. Au restart, on repart de zéro (une seule poutre). **Fait le 2026-11-24** (9ccee379) : pupitre (`InteractSwitch`) → pince `BeamClaw` qui remonte la poutre hors écran et la repose à sa place (`ResetToStartPose`). Décidé : la même poutre est récupérée, plus de poutres tombées laissées au sol.

### Flower Power II (`Level_Flower02`, celui avec les bombes)
- [x] Il manque une StartRoom (2026-11-13 : StartRoom avec porte d'entrée ; au passage colliders adaptés à `ClimbableObject`, VictoryManager revu, `PostVictoryBounds` ajoutée ; flow complet testé)
- [x] Pas de son au coup de balai sur les props (2026-11-13) : les 44 props sont des cubes posés à la main, pas des prefabs, `Broom Hit Sound` était vide sur tous → clips assignés dans l'Inspector, validé en jeu
- [x] `Enemy Icons UI` vide sur `CleaningManager` : sans objet, le niveau n'a pas de fosse (2026-11-13)

### AcidFloor I (`Level_Acid_01`)
- [x] Enlever la chaîne (2026-11-13, c131428b)

### Trou normand (`Level_TrouNormand`)
- [x] Polish : effets d'étincelles, gear qui tourne et autres sur certains pupitres (note du 2026-11-06) (réglé le 2026-12-01, utilisateur)
- [x] Une salle avec des gears qui tournent au niveau du point de vue (note du 2026-11-06) (réglé le 2026-12-01, utilisateur)

### Renvoyé ailleurs
- Gants de boxe des Hitters, tête du Blinder, Bright Eyes, polish de l'anim climb → `CE_QUI_RESTE_A_FAIRE.md`
- Points du boss (Cleaned Up, icônes des pupitres, textes de victoire, surcharge avant explosion) → `BOSS_RUSH_HOUR_IV.md`
- Version française → `VF_DEMO.md`

## Session du 2026-11-16

### AcidFloor II (`Level_Acid_02`, « Heart goes Broom », juste après le Trou normand)
- [x] « Cleaned Up ! » ne marchera pas sur les ennemis qui apparaissent plus tard : tous les ennemis ne sont pas actifs dès le début du niveau. À régler (piste à vérifier : ennemis comptés au lancement seulement ?). Peut-être une des causes du « Cleaned Up qui n'a pas marché » de la session du 2026-11-13. **Réglé le 2026-11-22** (6f6bd2ba) : case `Add Enemies Activated Later` du GameManager, branchée dans Heart goes Broom ; à cocher dans tout autre niveau où des ennemis s activent en cours de partie.

### Trou normand (`Level_TrouNormand`)
- [x] Build démo du 2026-11-16 : « ??? » grisé juste après le Trou normand dans la liste des niveaux. Cause : sans victoire, le Trou normand n'était jamais validé, donc Heart goes Broom restait verrouillé. Corrigé dans `TransitionRoomDoor` (valide le niveau en cours avant de charger le suivant, s'il est débloqué et pas encore validé). **À tester** depuis MainMenu : traverser le Trou normand → console « Niveau complete : TrouNormand | Suivant debloque : Heart goes Broom », puis Heart goes Broom visible dans la liste ; vérifier aussi un niveau normal. **Testé le 2026-11-24** (Trou normand lancé de l éditeur + DevPanel « Debloquer jusqu ici ») : Heart goes Broom débloqué.
- [x] Au même passage : vérifier que le flou du point de vue est toujours là (profil `CM_PointdeVue`, propre au Trou normand). La profondeur de champ du profil partagé `SampleSceneProfile` a été coupée le 2026-11-17 (invisible, 2,5 ms GPU). **Vérifié le 2026-11-24** : flou présent.

## Session du 2026-11-25 (notes F2, 22:04 – 22:36)

### Ice (`Level_Ice`)
- [x] Faire disparaître les flares à la victoire (2026-11-26)

### Go for a Spin (`Level_Go For a Spin`)
- Double tir sans temps de recharge sur rotplat → `CE_QUI_RESTE_A_FAIRE.md` (BUGS)
- Fondu des textes de commentaire → `CE_QUI_RESTE_A_FAIRE.md` (POLISH)

### Handle Hurdles (`Level_HandleHurdles`)
- [x] Titre français : « Défaire le mur » (Sheet VF) (2026-11-26, exporté)
- [x] Premier mur : ajouter le collider `ClimbableObject`, comme sur le second. **Réglé le 2026-11-26** : le cube dédié existait, remis à la bonne échelle ; `Cube (6)` (copie avec `ClimbableObject`) gardé désactivé, volontaire.

### Strange Attractor (`Level_StrangeAttractor`)
- [x] La plateforme de fin n'arrête pas le laser, ou pas entièrement : pas en Obstacle ? **Réglé le 2026-11-26** : `Cube (4)` passé de Default à Obstacle.

### Lava Train I (`Level_LavaTrain01`)
- [x] Repositionner les particules au-dessus de la lave, ou les enlever (2026-12-01)
- [x] La plateforme finale réapparaît après la victoire : vérifier son layer. **Réglé le 2026-11-26** : layer non assigné (Default), corrigé.

### Trou normand (`Level_TrouNormand`)
- [x] Hauteur du perso au spawn, petit mouvement de caméra parasite. **Réglé le 2026-11-26** (utilisateur).
- [x] ~~Supprimer le dummy du couloir~~ : sans objet, le dummy y avait été projeté par le bug de la pause F2 (réglé, `PhysicsProp`).
- [x] Les dummies ont tous bougé, et ils bougent quand on appuie sur Entrée. **Réglé le 2026-11-26** : `PhysicsProp` ajoutait sa gravité en plus dans `Update` ; pendant la pause de F2 (timeScale 0), la force s’empilait et partait d’un coup à la reprise. Passée en `FixedUpdate` (concerne tous les props, menu pause compris).
- [x] Projecteurs juste avant l'ascenseur : à détailler, ils sont au premier plan (réglé le 2026-12-01, utilisateur)
- [x] **Changer impérativement le texte de la porte du fond** (réglé le 2026-12-01, utilisateur)

### AcidFloor II (`Level_Acid_02`)
- [x] Faire disparaître le décor à la fin : les lampes, les murs de la salle ronde (2026-11-26)

### AcidFloor I (`Level_Acid_01`)
- [x] Perso poussé vers la gauche, collider invisible ? Même symptôme que dans Western Canyon il y a quelques jours. **Réglé le 2026-11-26** : même cause, plancher de `PostVictoryBounds` au-dessus du sol, abaissé.

### Pit'em All (`Level_Pit'em All`)
- [x] Placer le coffre à tomates comme il faut (2026-11-26)

### Renvoyé dans `CE_QUI_RESTE_A_FAIRE.md`
- Texte de fin de niveau qui doit rester jusqu'au fondu (POLISH)
- Fondu des textes de commentaire (POLISH)
- Double tir sur rotplat (BUGS)

## Session du 2026-12-01 (prise de note rapide)

### Western Canyon (`Level_WesternCanyon`)
- [x] Porte à décaler : elle mange le décor (2026-12-01)
- [x] Échelles praticables → **reporté après la démo** (2026-12-03), suivi dans `CE_QUI_RESTE_A_FAIRE.md` (section Niveaux)

### Trou normand (`Level_TrouNormand`)
- [x] **Pupitre qui fait apparaître des dummies** (fait le 2026-12-01, version simplifiée par l'utilisateur : un dummy suspendu à une grue tombe au press, sans code) : un appui = un dummy apparaît au bout d'une pince accrochée au plafond (dans l'esprit du modèle de la poutre de Death Row I) ; appui suivant = la pince lâche le dummy, remonte, et redescend avec un nouveau dummy. Système le plus simple possible.
- [x] **Autre pupitre** (fait le 2026-12-01) : il fait juste monter un rideau (le composant rideau existe déjà).

### Rush Hour IV (boss)
- [x] Un material de building (fenêtres allumées) reste allumé quand tout est censé être noir (réglé le 2026-12-01, utilisateur)
- [x] Notes F2 du 2026-11-26 / 27 (4 phases, collider de caméra après la victoire, fenêtres qui ne changent pas de matériau à gauche) : réglées (2026-12-01, utilisateur)

### Strange Attractor (`Level_StrangeAttractor`)
- [x] Acide : ajouter l'effet de profondeur du liquide (depth fade), ajouter le quad AcidSkull (fait le 2026-12-01, utilisateur)

### Lava Train
- [x] Changer la couleur du cylindre qui tient la clé (2026-12-01)

### Lava Train III (`Level_LavaTrain03`)
- [x] Pips des Rock Variants pas blancs en poursuite (note F2 du 2026-11-30). **Réglé le 2026-12-01** : sur une plateforme `IslandPlatform`, l'IA poursuit depuis l'état `OnIslandPlatform`, que la barre ignorait ; `EnemyHealthBarManager` compte maintenant « sur une île avec une cible » comme poursuite (même règle que `SentinelDetector`).

### Go with the flow (`Level_GoWithTheFlow01`)
- [x] Spawn du perso pas calé, saut de caméra au départ (note F2 du 2026-11-30) : réglé le 2026-12-01 (utilisateur)

### It's Show Time
- [x] Enlever la croix au niveau de la sentinelle (note F2) : `Test Croix Rouge` 1 et 2 retirés (2026-12-01, utilisateur)

### Heart goes Broom (`Level_Acid_02`)
- [x] Enlever les colliders des passerelles (note F2) : `Colliders_Left` / `Colliders_Right` retirés, plus du level art (2026-12-01, utilisateur)

### Tous niveaux
- [x] Marquee lights enfoncées de moitié dans leur mur (note F2, Ice) : suivi clos dans `SUIVI_MARQUEE_LIGHTS.md` (2026-12-01)

### Renvoyé ailleurs
- Boîtes de céréales cachées, sol des TransitionRooms, LevelMenu qui bave (`CE_QUI_RESTE_A_FAIRE.md`)
- Écran de complétion, étoiles, secrets (`DIFFICULTE_ET_PARTIE.md`)
- Nom du studio et du jeu (`SORTIE_DEMO.md`)

---

## Session du 2026-12-03 (partie complète de la démo)

### Caution: Slippery Floor (`Level_Ice`)
- [x] Faire disparaître le sol à la victoire (2026-12-03, utilisateur)

### Strange Attractor (`Level_StrangeAttractor`)
- [x] Faire disparaître le sol du bas à la victoire (2026-12-03, utilisateur)

### Go with the flow (`Level_GoWithTheFlow01`)
- [x] Le muret ne disparaît pas à la victoire (2026-12-03, utilisateur)

### Death Row I (`Level_WesternFlow`)
- [x] Retirer l'écume autour du pilier, dans le bassin (2026-12-03, utilisateur)

### Flower Power I (`Level_Flower03`)
- [x] Quads noirs mal placés, à droite et à gauche : les rapprocher de la caméra (2026-12-03, utilisateur)

### Heart goes Broom (`Level_Acid_02`)
- [x] Couper le son d'apparition des icônes d'ennemis (2026-12-03 : Icon Pop Sound à None sur `EnemyIconsContainer`, dans ce niveau seulement) ; musique du feu vert lancée par un TriggerAction (`SentinelCycleManager` : case Green Light Music After Trigger + `EnableGreenLightMusic`)
- [x] Changer la musique du feu vert (2026-12-03, utilisateur)

### AcidFloor I (`Level_Acid_01`)
- [x] Réaction du public trop présente à cet endroit (16, 4, 33) ? Variation par override ? Vérifié le 2026-12-03 : même réglage que partout (aucun override de `CrowdReactionManager`), c'est le parcours qui fait s'arrêter souvent en fin d'alerte en vue de la sentinelle.
- [x] L'ombre décalque (BlobShadow) se projette aussi sur l'étage du dessous, alors qu'elle est déjà sur le sol du joueur. **Réglé le 2026-12-03** : la boîte du Decal Projector s'arrête 0,6 m sous la surface trouvée par le raycast (`BlobShadow`, tous les niveaux)

### Pit'em All (`Level_Pit'em All`)
- [x] Le panneau de commentaires (CommentManager) semble plus haut qu'avant ; à vérifier dans tous les niveaux solo. **Réglé le 2026-12-03** : décalé depuis son passage dans CanvasBave (fa088872, 30/11), Pos Y rebaissé dans le prefab UI (tous les niveaux solo)
- [x] Enfoncer dans le mur les marquees du couloir de droite (2026-12-03, utilisateur)

### Western Canyon (`Level_WesternCanyon`)
- [x] Un peu de friction sur le pont du fond à droite, pour y passer depuis la plateforme du fond (2026-12-03, utilisateur)
- [x] `PostVictoryBounds` trop avancée vers −Z : la reculer de 2 ou 3 m (2026-12-03, utilisateur)

### Multi : Race Lava (`Level_Race_Lava`)
- [x] Enfoncer les marquees (2026-12-03, utilisateur)

### Multi : Slippery Floor (`Level_Race_Slippery`)
- [x] Enfoncer les marquees (2026-12-03, utilisateur)
- [x] Vérifier que les ennemis sont bien branchés : RAS (2026-12-03), barres et vie comme dans les autres niveaux multi ; la différence venait du mode Easy

### Multi : Race Void (`Level_Race_Void`)
- [x] L'écran de pause s'affiche sous « Préparez-vous ». **Réglé le 2026-12-03** (tous les niveaux multi) : `MultiLevelStart` masque le Canvas de « Préparez-vous » pendant la pause

### Multi : Coin Race Lava (`Level_CoinRace_Lava`)
- [x] L'invite « appuyer sur X » quand on est attrapé s'affiche au centre, et pas seulement du côté du joueur concerné. **Réglé le 2026-12-03** (tous les niveaux multi) : `GameUIManager` duplique le texte, un par joueur, en bas au centre de son cadre (ScreenArea_J1 / J2), visible seulement si ce joueur est tenu ; solo inchangé

### Multi : Coin Race Flower (`Level_CoinRace_Flower`)
- [x] Vérifier toutes les musiques du feu vert en multi : Slippery Floor et Coin Race Flower gardaient `RedLightLoop_01` du prefab ; mis à `JingleNew_001` (courses) et `JingleNew_003` (Coin Race) le 2026-12-03

---

## Session du 2026-12-04 (partie sur un autre PC, 1920×1200 : tourne très bien)

### Go with the flow (`Level_GoWithTheFlow01`)
- [x] Vérifier le ralentissement sur un tapis : sur ConveyorBeltDG, le perso ralentissait à mi-chemin, seulement en marchant. **Réglé le 2026-12-04 par l'utilisateur** : le sol sous la première moitié du tapis (`Cube (30)`) était en layer Default, passé en Ground. **Vraie cause trouvée le 2026-12-04** : `Cube (25)`, muret invisible (collider sans rendu, layer Obstacle) qui empiétait de 20 cm sur le tapis à partir de x = 3,7 ; en marchant, le perso s’y appuyait et le frottement mangeait la vitesse du tapis. Supprimé avec `Cube (21)` et `Cube (15)` (autres colliders invisibles), `Cube (18)` passé en Ground (utilisateur).
- [x] Plus de blob shadow ? (note F2, 2026-12-04 12:30, pos 1.4, 0, 1.7) (rÃ©glÃ© le 2026-12-04, utilisateur)

### Lava Train II (`Level_LavaTrain02`)
- [x] Ancien cadre TV affiché ? **Réglé le 2026-12-04** : surcharge de l’image du `CadreTV` (Vignette_002) sur l’instance d’UI, seule scène concernée ; Revert (utilisateur)

### Trou normand (`Level_TrouNormand`)
- [x] Les sons de la gear room arrivent trop tard : les entendre bien avant, pour une montée du volume plus douce ; et volume à baisser de 20 % (note F2). Réglé par l'utilisateur le 2026-12-04
- [x] Baisser les sons de l'escalator de 30 % (note F2, 2026-12-04) (réglé par l'utilisateur le 2026-12-04)
- [x] Son « ding » de l'ascenseur (`Ding Elevator.wav`) retravaillé par l'utilisateur le 2026-12-04

### Rush Hour IV (boss)
- [x] Le `MetalShutter` disparaît trop tard, il encombre la vue (réglé par l'utilisateur le 2026-12-04)
- [x] Vérifier la taille des RoamingObstacles du cercle extérieur : un semble plus grand que les autres. Laissé tombé le 2026-12-04 : les 5 du grand cercle ont des réglages identiques (échelle, vitesse, poussée) ; à noter : (4) démarre à 0,375 du tour (les autres 0 / 0,25 / 0,5 / 0,75), (3) porte un script manquant (ancien `RoamingObstacleTrail`)

### Multi : Race Lava (`Level_Race_Lava`)
- [x] Les persos ont le spray (au moins dans ce niveau). **Réglé le 2026-12-04** : case Has Spray du `PlayerLoadout` cochée sur les deux joueurs dans Race Lava, Race Void, Coin Race Flower et Coin Race Lava (Slippery déjà sans) ; décochée partout, aucun spray en multi

### Renvoyé dans `CE_QUI_RESTE_A_FAIRE.md`
- Écran de victoire (félicitations, titres, enchaînement) : GAME DESIGN, « Victory — textes adaptatifs »
- Pause sous l'écran de victoire, Échap et plein écran, « Press X » trop bas : BUGS
- Son selon la caméra et pas le perso, désactiver le balai maintenu (LT) : POLISH

## Session du 2026-12-14 (build v0.1.0 téléchargé)

### Strange Attractor (`Level_StrangeAttractor`)
- [x] Impossible de sauter (lunge) depuis la plateforme qui monte et descend (GO `Sculpture`, `RisingPlatform`). Pas un layer : l'appui du saut se lit sur les contacts de n'importe quel collider (`OnCollisionStay`, normale vers le haut, coyote 0,1 s). Piste : `RisingPlatform` déplace son transform dans `Update` (pas de Rigidbody cinématique, le joueur n'est pas porté, seuls les ennemis le sont) ; en descente (0,75 à 1 m/s), le perso perd le contact à chaque pas physique. À préciser : le saut ne part pas du tout, ou part mais n'atteint pas la cible ? et à quel moment du cycle ? **Réglé le 2026-12-14** (option B) : `CanDash` accepte aussi l'appui juste au-dessus d'une `RisingPlatform` (rayon court, 8 cm sous les pieds, tous layers) ; la plateforme n'est pas modifiée (la poussée en feu rouge reste punie). Testé (utilisateur).

## Session du 2026-12-17 (build v0.1.1 avant envoi)

### Rush Hour IV (`Level_TrafficJam_04`)
- [ ] Les ennemis buguent au bout du pont (BentTube) qui traverse la fosse : la grille A* est coupée à la jonction pont / rim. Cause : `PitWall` est dans le Collision Mask de la grille (voulu, garde une marge autour des fosses pour que les ennemis n'y tombent pas), donc tout l'anneau au-dessus du mur est infranchissable, pont compris. Essayé sans succès (utilisateur) : tube plus haut / plus bas, RoundedBlock de jonction, GraphUpdateScene (Modify Walkability + Walkability Value, Update Physics décoché). Laissé tel quel pour 0.1.1. Pistes : vérifier que le GraphUpdateScene passe bien après le scan (et pas recoupé au démarrage par `SplinePitZone`, qui rend infranchissable toute la boîte englobante de la fosse jusqu'à la hauteur du rim) ; ou option code : un `PitWall` qui ne compte pas sous un pont.

## Retour d'Aurélien, du 2026-12-11 au 2026-12-20 (testeur, 42 notes F2, sans doute build v0.1.0)

Très positif dans l'ensemble (son, sol glissant, Trou normand). Aucune erreur dans ses logs (deux derniers lancements seulement). Seul l'exploitable est repris ici, rien n'est vérifié de notre côté.

### Death Row I (`Level_WesternFlow`)
- [ ] À vérifier : depuis l'eau, il est monté sur le pont avant la porte en passant au travers, vers (4.1, 0.7, 42.8).

### Heart goes Broom (`Level_Acid_02`)
- [ ] À vérifier : il tombe systématiquement en avançant sur le chemin rouge quand la roue tourne. Bug ou voulu ?

### Western Canyon (`Level_WesternCanyon`)
- [ ] À vérifier : resté coincé sur un morceau de falaise, après la clé, juste avant le gros ennemi (position exacte inconnue, note prise au départ du niveau).

### Trou normand (`Level_TrouNormand`)
- [ ] À vérifier : pas de son quand la quille tombe, note prise en (22.1, 0.0, 12.8).

### Handle Hurdles (`Level_HandleHurdles`)
- [ ] Le texte d'aide arrive trop tard, une fois au pied du mur.

### Renvoyé dans `CE_QUI_RESTE_A_FAIRE.md`
- Jauges et règles du jeu mal comprises : GAME DESIGN
- Durée de la grimpe : POLISH
