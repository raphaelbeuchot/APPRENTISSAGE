# Notes de playtest

> Prises en jeu avec F2 (PlaytestNotes). Boite de reception brute : triee dans RAPPORT_PLAYTEST.md (case cochee = triee).

**Tri du 2026-10-28** : les 24 notes du 2026-10-27 sont rangees dans RAPPORT_PLAYTEST.md.

**Tri du 2026-11-13** : les notes dictees du 2026-11-06 / 07 sont rangees dans RAPPORT_PLAYTEST.md (session du 2026-11-13) et CE_QUI_RESTE_A_FAIRE.md (anim climb).

**Tri du 2026-11-26** : les 19 notes du 2026-11-25 au soir sont rangees dans RAPPORT_PLAYTEST.md (session du 2026-11-25) et CE_QUI_RESTE_A_FAIRE.md (double tir rotplat, texte de fin, fondu des commentaires).

- [x] **Level_It's Show Time** — 2026-10-27 22:36 — pos (-2.9, 0.0, -3.5)
  ajouter du decor ds la salle de depart ? lit de camp, etc. ds le lore, le player rentre "ds sa niche" et ressort pour "l'emission"
- [x] **Level_It's Show Time** — 2026-10-27 22:37 — pos (4.4, 0.0, 14.6)
  quand va ton bake les lights ds le dev ?
- [x] **Level_It's Show Time** — 2026-10-27 22:37 — pos (4.2, 0.0, 29.7)
  faire disapraotre les murs et marquee lights et camera apres victory
- [x] **Level_Go For a Spin** — 2026-10-27 22:39 — pos (1.3, 0.0, -2.6)
  le sol de la cabine de startrooom est un peu surrelevé par rapport a sol de la grande startzone
- [x] **Level_Go For a Spin** — 2026-10-27 22:40 — pos (5.5, 0.0, 10.1)
  epaisseur des murs lateraux a passer a 0.2, et baisseur leur hauterua aussi
- [x] **Level_Go For a Spin** — 2026-10-27 22:40 — pos (2.9, 0.0, 22.6)
  j'y pense : verifier ds  ts le sniveaux de la demo si on a un bien un spotlight qu is'allume sur le player en redlight
- [x] **Level_HandleHurdles** — 2026-10-27 22:41 — pos (1.8, 0.1, -2.8)
  idem, sol cabine startroom surreleve. verifier ds les overrides ?
- [x] **Level_StrangeAttractor** — 2026-10-27 22:43 — pos (1.7, 0.1, -1.8)
  le perso spawn pas ds la cabine mais ds la salle startroom
- [x] **Level_StrangeAttractor** — 2026-10-27 22:43 — pos (1.5, 0.1, 10.1)
  je tetnterais bien sur bright eyes d'activer les cercles rouges concentriques que si on ets détecté. faudra ptretre review cet ennemi d'ailleurs, y aptetre plu ssimple que le ysteme actuel d'animation
- [x] **Level_GoWithTheFlow01** — 2026-10-27 22:46 — pos (2.7, 0.0, 20.0)
  faire diapraitres les deux murets fianux a la victory
- [x] **Level_TrafficJam_01** — 2026-10-27 22:47 — pos (4.4, 0.1, 29.7)
  faire disapraiyres le smurs lateraux a victory. pouruqoi le son final ets plus fort ou differe,t que ds les autres scenes ?
- [x] **Level_WesternFlow** — 2026-10-27 22:47 — pos (2.7, 0.0, 18.6)
  revoir le systeme des lights, elles eclairent bien l'environnemt mais tro pviolemment le player.
- [x] **Level_WesternFlow** — 2026-10-27 22:48 — pos (4.1, 0.7, 32.3)
  creer un shader "paillettes" pour les murs qui sont actuellement slippery ou ice
- [x] **Level_Flower03** — 2026-10-27 22:49 — pos (3.8, 0.0, 28.1)
  le wall de gauche ets mal positionne par rapport au endcurtain
- [x] **Level_Flower03** — 2026-10-27 22:50 — pos (4.2, 0.0, 29.7)
  si on touche goaldoor en redlight, le spot qui ets allumé sur le player reste allumé apres la victory. je crois que c'ets pas normal, a verifier ds le sdocs ?
- [x] **Level_TomatoFest_01** — 2026-10-27 22:51 — pos (6.7, 0.0, -2.0)
  sur la scene d'avnt, j'ai eu a la tte fin, ds le couloir exit, un mesh gris lair visible. a corriger, je pensais l'avir fait ds le prefab transitionroom  bizarre
- [x] **Level_LavaTrain01** — 2026-10-27 22:52 — pos (0.2, 0.2, -2.4)
  tomatofest n'a pas de victorymanager et rtansition room ?
- [x] **Level_LavaTrain01** — 2026-10-27 22:53 — pos (4.4, 0.4, 8.6)
  au restart, la porte de startroom fait son animation, ca devrait pas, en retsart de niveau elle devrait etre down
- [x] **Level_LavaTrain01** — 2026-10-27 22:54 — pos (3.9, 0.3, 29.7)
  les cercles sentinelle sotn ils pas un peu bas sur la porte ?
- [x] **Level_LavaTrain01** — 2026-10-27 22:54 — pos (3.7, 0.3, 29.9)
  ground disparait pas, et transition room trop haute, et marqueelights dispariassent pas non plus
- [x] **Level_LavaTrain01** — 2026-10-27 22:55 — pos (1.6, -1.0, 22.5)
  et pas de postvictorybounds posés
- [x] **Level_LavaTrain02** — 2026-10-27 22:57 — pos (3.9, 0.4, 28.0)
  concentric cires trop bas
- [x] **Level_LavaTrain02** — 2026-10-27 22:57 — pos (3.8, 0.4, 29.7)
  tomatoUI disaprait pas a victory ?
- [x] **Level_TrouNormand** — 2026-10-27 23:01 — pos (23.1, -0.1, 28.5)
  j'ia reussi a echapper de l'ascensuer pdt la montee ? i la ts les colldiers ?
- [x] **Level_TrouNormand** — 2026-10-28 18:54 — pos (11.6, -0.2, -2.1)
  si je restart, j'entends le curtainrise, ce qu ine devrait pas etre le cas ds ce niveau car j'ai pas de curtain rise. faut il juste desacyiver un component qque part ?
- [x] **Level_HandleHurdles** — 2026-11-06 — note dictee (hors F2)
  mettre des colliders pour empecher l'escalade depuis l'autre cote (fait le 2026-11-06)
- [x] **Level_GoWithTheFlow** — 2026-11-06 — note dictee (hors F2)
  saut possible sur les murets ? bizarre, pas normal, a verifier -> laisse tel quel (step climb en l air, muret safe = 0.75 m)
- [x] **Level_WesternFlow** (Death Row I, « Row Deal ») — 2026-11-06 — note dictee (hors F2)
  bruit de chute infini si on tombe au-dessus d'un pit water ? -> corrige : son coupe a l entree du fill (d2333aff)
- [x] **Level_GoWithTheFlow** — 2026-11-06 — note dictee (hors F2)
  UI victory sans textes ?
- [x] **Level_TrouNormand** — 2026-11-06 — note dictee (hors F2)
  polish : jouer des effets d'etincelles, gear qui tourne et autres sur certains pupitres du level
- [x] **Level_TrouNormand** — 2026-11-06 — note dictee (hors F2)
  faire une salle avec des gears qui tournent au niveau du point de vue
- [x] **Level_TrouNormand** — 2026-11-06 — note dictee (hors F2)
  changer la regle d'impact des mannequins (un bool existe pour ca, je crois) + bruit d'impact + TMP BroomAttack
- [x] **General** — 2026-11-06 — note dictee (hors F2)
  les corpses dans un pit font-ils un Cleaned Up ? -> oui, dans les fosses spline : retabli le 2026-10-27 (SplinePitFillController, cas « Hips » du ragdoll), valide dans Flower Power III. Pas dans les anciennes fosses grille (voir migration dans CE_QUI_RESTE_A_FAIRE.md)
- [x] **General** — 2026-11-06 — note dictee (hors F2)
  spot parasite dans TomatoThrow a enlever (corrige le 2026-11-06)
- [x] **Level_WesternFlow** (Death Row I, « Row Deal ») — 2026-11-07 — note dictee (hors F2)
  uniformiser les blocks
- [x] **Level_WesternFlow** (Death Row I, « Row Deal ») — 2026-11-07 — note dictee (hors F2)
  si la poutre tombe, on est bloques dans le niveau. la poutre est un piege voulu (equilibre precaire, tombe si on passe trop lentement) -> il faut en faire reapparaitre une neuve a l'emplacement initial (piste : un switch). ne pas detruire les anciennes : les poutres tombees restent et illustrent nos echecs. au restart, on repart de zero (une seule poutre)
- [x] **General** — 2026-11-06 — note dictee (hors F2)
  polish de l'animation climb : ok vue de dos, mais de face vraiment pas clean du tout
- [x] **Level_TrafficJam_01** — 2026-11-18 22:51 — pos (3.8, 0.2, -1.9)
  rush hour 1 : le spawn du perso ets u peu haut, on a un mvt de camera) -> regle le 2026-11-21
- [x] **Level_Acid_02** — 2026-11-19 18:18 — pos (4.4, -1.0, 38.0)
  probleme sur ce niveau : les enemys sot desactivés (sauf le premier), afin den epas abpoir les lasers de detection des la premiere salle. mais probeme : si on fait ça, les enemys sotn actifs au depart ne sont pas enregistres dans le deomcpte d'enemys (et donc pressur gauge aux fraises, etc) -> regle le 2026-11-22 : case Add Enemies Activated Later du GameManager (ennemis ajoutes au total, a la liste a nettoyer et a la barre quand ils s activent)
- [x] **Level_GoWithTheFlow01** — 2026-11-20 11:39 — pos (4.0, 0.1, 9.9)
  sol tro pbas de la zone ou ets la clé, ca accroche quand on revient sue le convoyeor -> regle le 2026-11-21
- [x] **Level_Race_Lava** — 2026-11-20 17:50 — pos (0.3, 0.0, 6.1)
  enorme bu ici : player 1 dans a vae ais pas mort et capable de bouger -> filet de securite ajoute le 2026-11-25 (SplinePitZone : mort forcee apres 3 s dans la lave ou l acide, warning [SplinePitZone] Filet de securite dans le Player.log si le trigger rate) ; cause exacte inconnue, a surveiller
- [x] **Level_Race_Lava** — 2026-11-20 17:50 — pos (0.3, 0.0, 6.1)
  jeu cassé du coup -> voir la note precedente
- [x] **Level_CoinRace_Lava** — 2026-11-20 18:08 — pos (3.0, 0.0, 5.8)
  il faut desactivzer les enemuys a la victoire -> regle le 2026-11-21 : arret sur image au buzzer (timeScale 0), ennemis figes
- [x] **Level_TrafficJam_04** — 2026-11-23 21:12 — pos (48.7, -0.4, 73.1)
  toutes les portes sauf la finale door doivent etre non ouvrables, et avec le voyant rouge
- [x] **Level_TomatoFest_01** — 2026-11-24 18:48 — pos (5.1, 0.1, 4.5)
  chnager texte "Lancer RB" -> regle le 2026-11-24 (touches selon l appareil)
- [x] **Level_WesternCanyon** — 2026-11-25 11:42 — pos (1.4, 0.0, -1.6)
  changer l'apparence du bloat -> regle le 2026-11-25
- [x] **Level_Ice** — 2026-11-25 22:04 — pos (1.4, 0.0, -2.6)
  une modification generale : le etxte qu s'affiche a lfin des niveaux a l'activatin de la porte de fin, il faut q'uilr reste jusqu'au fade out
- [x] **Level_Ice** — 2026-11-25 22:05 — pos (4.9, 0.0, 32.2)
  faire diapraitres les falre a la victory
- [x] **Level_Go For a Spin** — 2026-11-25 22:07 — pos (4.5, 0.1, -1.5)
  bug a regler : quand on est sur une rotplat, on peut se faire tirer dessus deux fois de suite sans coold won, en cumulant un tir a cause de la rotation et un crouch. i ldoit manquer un cas codé ici
- [x] **Level_Go For a Spin** — 2026-11-25 22:08 — pos (4.4, 0.0, 31.6)
  changer la 'pparition des textes commentaires, au lieu d'un pop : un fade in fade out
- [x] **Level_HandleHurdles** — 2026-11-25 22:09 — pos (4.6, 0.3, -1.5)
  titre fancais de handle hurdles :  "Défaire le mur"
- [x] **Level_HandleHurdles** — 2026-11-25 22:10 — pos (4.9, 0.1, 9.9)
  sur le premier mur : rajouter collider climbamble obkject comme sur le sconde
- [x] **Level_StrangeAttractor** — 2026-11-25 22:12 — pos (4.3, 0.1, 22.9)
  la platform de finn 'ets pas en obstacle ? elle n'arrete pas le laser, en tt cas pas entierement
- [x] **Level_LavaTrain01** — 2026-11-25 22:20 — pos (2.0, 0.1, 15.4)
  repositionner commei i lfaut le sparticules au dessus de la lave (voire les enlever carrement)
- [x] **Level_LavaTrain01** — 2026-11-25 22:22 — pos (3.0, 0.3, 30.7)
  tiens ? la platforme finale reapparait a la vin apres victory. f=verifier son layer
- [x] **Level_TrouNormand** — 2026-11-25 22:24 — pos (-8.9, -0.2, -2.3)
  verifier hauteru du perso au spawn, petit mvt intempestif de camera
- [x] **Level_TrouNormand** — 2026-11-25 22:25 — pos (9.0, -0.2, -3.0)
  suppr le dummy ds le couloir
- [x] **Level_TrouNormand** — 2026-11-25 22:26 — pos (16.7, 0.1, 15.4)
  mes dumy ontt tous bougé ! wtf ??
- [x] **Level_TrouNormand** — 2026-11-25 22:26 — pos (17.5, 0.1, 14.5)
  quand j'appui esur entree ils bougent tous ???
- [x] **Level_TrouNormand** — 2026-11-25 22:27 — pos (22.1, 1.0, 26.5)
  projecteur juste avant acenseur a detailler plus car ils otn au premeir plan
- [x] **Level_TrouNormand** — 2026-11-25 22:29 — pos (50.7, 10.6, 46.6)
  changer imperativement le texte de la porte du fond
- [x] **Level_Acid_02** — 2026-11-25 22:32 — pos (3.3, 0.2, 44.0)
  faire disapraitre le decor a la fin : les lampes, les murs de l aslalleronde
- [x] **Level_Acid_01** — 2026-11-25 22:34 — pos (13.0, 5.9, 43.4)
  ah on a le mme bug que ds western cayon il y a qques jour : perso deplacé vers la guache, un collider invisible ?
- [x] **Level_Pit'em All** — 2026-11-25 22:36 — pos (4.4, 0.3, -1.2)
  placer le coffre a tomates comme il faut
- [x] **Level_HandleHurdles** — 2026-11-26 14:49 — pos (4.9, 0.8, 29.6)
  changer les coulzeurs victoyr scales. appliquer l'override de sprmeiers niveaux sur le prefa b?
- [x] **Level_LavaTrain01** — 2026-11-26 14:57 — pos (4.0, 0.3, 29.2)
  idem changer couleur victoryscale
- [x] **Level_LavaTrain02** — 2026-11-26 14:58 — pos (3.8, 0.4, 29.6)
  idem
- [x] **Level_Pit'em All** — 2026-11-26 15:10 — pos (0.2, 0.9, 29.1)
  idem
- [x] **Level_WesternCanyon** — 2026-11-26 15:11 — pos (3.2, -0.1, 29.1)
  idsem
- [x] **Level_LavaTrain03** — 2026-11-26 15:39 — pos (3.7, 0.4, 29.2)
  idem
- [x] **Level_LavaTrain03** — 2026-11-26 15:39 — pos (3.7, 0.4, 29.2)
  globalement  probleme des barres de vie ennemis en mod enormal et dur. quand un ennmy a perdu de la vie, lla detection fait bug la barre (un cercl ebanc, l'autre couleur rempli)
- [x] **Level_Flower02** — 2026-11-26 15:41 — pos (4.2, 0.7, 32.3)
  pb le balai disaprait pas en mm tps que le jouer dans la phase victory
- [x] **Level_Casino** — 2026-11-26 15:43 — pos (3.7, 0.0, 32.1)
  les flares a faire disparaitre. creer u gab entre zone blanche et jaune car enemy ne marhce pas sur zone jaune
- [x] **Level_TrafficJam_04** — 2026-11-26 15:44 — pos (3.2, 0.0, -10.0)
  placer le perso derriere la start door
- [x] **Level_TrafficJam_04** — 2026-11-26 15:44 — pos (3.9, 0.0, -3.5)
  mettre les 4 phases
- [x] **Level_TrafficJam_04** — 2026-11-26 15:46 — pos (84.6, -0.4, 76.0)
  la porte ne marche plus, celle de la fin ! pas de trasitino au noir*
- [x] **Level_TrafficJam_04** — 2026-11-27 21:32 — pos (-1.4, 0.0, 18.2)
  edesactiver le ciollider de cmaera  apres la victry, verifier si il est ralluém automatiquement a lf in ?
- [x] **Level_TrouNormand** — 2026-11-27 21:52 — pos (52.8, 10.3, 29.9)
  mettre u collider derriere les fenetres du point de vuie
- [x] **Level_TrouNormand** — 2026-11-27 21:52 — pos (54.3, 10.3, 28.4)
  mettre un son d'engrenage
- [x] **Level_TrafficJam_04** — 2026-11-27 22:36 — pos (4.7, 0.0, 16.8)
  fenetres qui ne swap mat pas a gauche dans un immeuble
- [x] **Level_HandleHurdles** — 2026-11-30 15:50 — pos (4.1, 0.8, 29.1)
  l'ombre sous le perso ne disaprait pas pendant le victory, alors qu'elle devrait reapparaitre qd le peros reapparait
- [x] **Level_LavaTrain03** — 2026-11-30 19:31 — pos (1.5, 0.3, 15.6)
  les pips ne sont plus blancs en chase ?
- [x] **Level_GoWithTheFlow01** — 2026-11-30 23:21 — pos (-4.9, 0.0, -2.5)
  spawn persopas calé saut camzera au depart
- [x] **Level_Ice** — 2026-12-01 17:58 — pos (4.1, 0.0, 13.6)
  dans tous le sniveaux concernés, enfoncer les marqueelights a la moitié ds leur murs de ref → suivi dans SUIVI_MARQUEE_LIGHTS.md
- [x] **Level_It's Show Time** — 2026-12-01 19:00 — pos (4.9, 0.0, 27.2)
  enlever la croix au niveau de la sentinelle
- [x] **Level_Acid_02** — 2026-12-01 19:16 — pos (3.7, 0.0, 28.6)
  enelever colliders passerelles
- [x] **Level_TrafficJam_04** — 2026-12-01 22:03 — pos (5.6, -0.4, 71.8)
  sway premiers rideaux (seconds en relaite) a supprimer
- [x] **Level_Ice** — 2026-12-03 14:44 — pos (4.8, 0.0, 33.0)
  cut le ground a victory
- [x] **Level_StrangeAttractor** — 2026-12-03 14:47 — pos (4.3, 1.1, 29.0)
  cut ground bas en victory
- [x] **Level_GoWithTheFlow01** — 2026-12-03 14:48 — pos (0.2, 0.0, 20.0)
  muret pas cur en victory
- [x] **Level_WesternFlow** — 2026-12-03 14:51 — pos (3.8, 0.6, 40.3)
  cut l'ecume autour du pilier ds bassin
- [x] **Level_Flower03** — 2026-12-03 14:51 — pos (7.9, 0.0, -0.9)
  quad noir pas bien mis a droite, le rapprocher de nous
- [x] **Level_Flower03** — 2026-12-03 14:52 — pos (3.9, 0.0, 0.5)
  et a gauche aussi en fait
- [x] **Level_Acid_02** — 2026-12-03 15:01 — pos (6.9, 0.0, 22.9)
  couper le son d'apparition des icones enemy
- [x] **Level_Acid_02** — 2026-12-03 15:01 — pos (6.6, 0.0, 24.3)
  changer la musique greenlight
- [x] **Level_Acid_01** — 2026-12-03 15:07 — pos (16.2, 4.1, 32.6)
  reaction du public trop presente ici? variation d'override ?
- [x] **Level_Acid_01** — 2026-12-03 15:08 — pos (5.8, 4.1, 12.2)
  le decal ombre decalque sur etage du bas alors qu'on declaque deja sur le sol (sur l'etage du dessous quoi)
- [x] **Level_Pit'em All** — 2026-12-03 15:11 — pos (0.8, 0.0, 14.3)
  bizarre le commentmamanger a changé de palce ? il est plus haut qu'avant on dirait ?
- [x] **Level_Pit'em All** — 2026-12-03 15:11 — pos (0.8, 0.0, 14.3)
  et ce squr tous le sniveaux solo ??
- [x] **Level_Pit'em All** — 2026-12-03 15:12 — pos (1.4, 0.0, 14.2)
  enfonce rle smarquee du couloir a droite ds le mur
- [x] **Level_WesternCanyon** — 2026-12-03 15:16 — pos (8.6, 2.1, 20.7)
  un peu de friction sur pont du fond a droite pou rpasser dessus depui splatform du fond
- [x] **Level_WesternCanyon** — 2026-12-03 15:18 — pos (3.7, -0.2, 22.9)
  le postvitorybounds ets trop avancé en -Z, on peut le reculer de 2 ou 3m
- [x] **Level_Race_Lava** — 2026-12-03 15:30 — pos (6.1, 0.0, -2.4)
  enfoncer le smarqueelights
- [x] **Level_Race_Slippery** — 2026-12-03 15:33 — pos (5.0, 0.0, -2.6)
  enficer marquee
- [x] **Level_Race_Slippery** — 2026-12-03 15:33 — pos (5.0, 0.0, -2.6)
  verifier les ennemis sils sont bien branchés7
- [x] **Level_Race_Void** — 2026-12-03 15:34 — pos (5.3, 0.0, -2.6)
  ecran pause s'affiche sous "preparez vous"
- [x] **Level_CoinRace_Lava** — 2026-12-03 15:35 — pos (6.2, 0.0, -2.7)
  &ppuyer sur X quand on ets grab s'affiche encore au centre et pas juste du cote du player concerné
- [x] **Level_CoinRace_Flower** — 2026-12-03 15:37 — pos (6.1, 0.0, -2.6)
  verifier ttesles musique smulti greenlight
- [x] **Level_TrouNormand** — 2026-12-04 11:22 — pos (23.1, 1.0, 28.1)
  baisser sons escalator de 30%
- [x] **Level_TrouNormand** — 2026-12-04 11:23 — pos (11.3, 10.5, 34.4)
  baisser son gearroom de 20%
- [x] **Level_GoWithTheFlow01** — 2026-12-04 12:30 — pos (1.4, 0.0, 1.7)
  plus de blob shadow ?
- [x] **Level_Acid_02** — 2026-12-04 15:39 — pos (13.5, 0.0, -2.0)
  pour ts les niveaux : bloquer le mouvement du perso jusqu'a que la porte du debut se leve (pas les commandes, le mouvement) -> regle le 2026-12-04 : isFrozen jusqu a la levee de la porte d entree (LevelEntranceDoor)
- [x] **Level_Ice** — 2026-12-04 16:08 — pos (4.0, 0.0, 8.7)
  probleme : si pas d'ecran de victoire specifique,faut pas pouvoir skip les victpryscale. a discuter ensemble -> regle le 2026-12-04 : VictoryScale plus jamais sautable (Allow Skip decoche)
- [x] **MainMenu** — 2026-12-04 19:38 — joueur introuvable
  cool ecran titre ! -> merci !
- [x] **Level_It's Show Time** — 2026-12-04 20:25 — pos (-2.9, 0.0, -3.5) — (build demo)
  appuyer sur e alors que partie lancée a la manette ? -> regle le 2026-12-05 : la position de la souris (pointeur des menus) basculait en clavier ; souris = clic ou molette seulement, toute pression de bouton compte (A des menus), CommentPanel suit l appareil
- [x] **Level_TrouNormand** — 2026-12-04 20:36 — pos (19.1, 10.3, 25.8) — (build demo)
  enemeber volume noir qiu cache la fin du niveau -> fait (utilisateur, 2026-12-18)
- [x] **Level_LavaTrain03** — 2026-12-04 22:18 — pos (-2.8, 0.1, -3.0) — (build demo)
  ds transitionroom : remettre sol couloir plus lumineux ca ron le voit pas sinon -> fait (utilisateur, 2026-12-18)
- [x] **Level_Go For a Spin** — 2026-12-04 23:05 — pos (4.4, 0.0, 7.5)
  mettre un collider ds couloir de sortie transitionroom, car je peux reactver la prte depuis son arriere ca devrait pas etre le cas -> fait (utilisateur, 2026-12-18)
  ![](Captures/capture_2026-12-04_23-05-06.jpg)
- [x] **Level_StrangeAttractor** — 2026-12-05 19:57 — pos (4.6, 1.1, 28.3)
  quand on attaque (touche) la goaldoor par le cote, ou le perso touné je sais pas, les victoryscale sont vides d'un côté -> 2026-12-06 : jamais vu en build (editeur seulement ?), en veille -> fait (utilisateur, 2026-12-18)
  ![](Captures/capture_2026-12-05_19-57-57.jpg)
- [x] **Level_TrafficJam_01** — 2026-12-05 19:59 — pos (-3.0, 0.0, -2.7)
  dans le prefa starroom : mettre les petites lumieres rouges au sol -> fait le 2026-12-05 (utilisateur)
  ![](Captures/capture_2026-12-05_19-59-30.jpg)
- [x] **Level_LavaTrain02** — 2026-12-05 20:05 — pos (4.0, 0.4, 29.6)
  la capture a reussi ? moitie victoryscale -> 2026-12-06 : jamais vu en build, en veille -> fait (utilisateur, 2026-12-18)
  ![](Captures/capture_2026-12-05_20-05-55.jpg)
- [x] **Level_TrafficJam_04** — 2026-12-05 21:08 — pos (3.3, 0.0, -9.9) — (build demo)
  le pupitre de fin : le faire rouge, ou avec une tete de mort, qqchose pour signifier que c'et sspecial) et faire un ecran de victoires psecial en cas de "propre comme un sou neuf -texte a discuter ensemble) -> pupitre habille par l utilisateur le 2026-12-05 (ecran de victoire special : a voir avec le bilan)
  ![](Captures/capture_2026-12-05_21-08-34.jpg)
- [x] **Level_TrafficJam_04** — 2026-12-05 21:09 — pos (3.8, 0.0, 0.2) — (build demo)
  un pupitre tout pres, comme ça le joueuer ets forcé de l'activer tres tot. un second en vue, et un troisieme plus caché dzerriere (comme ça le player fait un tour complet). je parle de la premiere pahse ici -> fait par l utilisateur le 2026-12-05
  ![](Captures/capture_2026-12-05_21-09-42.jpg)
- [x] **Level_TrafficJam_04** — 2026-12-05 21:19 — pos (84.7, -0.4, 76.7) — (build demo)
  nombre de detction sentinelle on s'en fout, par contre le nombre de fois ou y a survecu est plus interessant. une sorte de pourcnetage de survie aux detections. on peut rajouter dans cette page le nombre de niveaux reussis en un cycle, ainsi que ceux ou on a eu propre comme un sou neuf. -> fait le 2026-12-05 (bcaa34ac) : bilan = premier coup, un cycle, propre comme un sou neuf (niveaux avec ennemis), Sentinel Escape en %, morts ; ecrans de victoire Nettoyeur Supreme et Balai mortel
  ![](Captures/capture_2026-12-05_21-19-04.jpg)
- [x] **Level_Pit'em All** — 2026-12-11 22:12 — pos (5.5, 0.0, 7.8)
  si je broomattack un ennemi et que qd i lest retourné je ne sui splus visible, alors il doit aller vers le lieu de l'impact -> fait le 2026-12-11 : chasse directe de celui qui a frappe a la fin de la rotation (CE_QUI_RESTE, IA agressivite max)
  ![](Captures/capture_2026-12-11_22-12-16.jpg)
- [x] **Level_Pit'em All** — 2026-12-11 22:15 — pos (1.8, 0.1, 7.0)
  apres un coup raté, remttre l'ennemi en chase non ? -> fait le 2026-12-11 : reprise immediate de la poursuite, plus de pause ni d oubli (CE_QUI_RESTE, IA agressivite max)
  ![](Captures/capture_2026-12-11_22-15-58.jpg)
- [x] **Level_TrafficJam_04** — 2026-12-17 14:58 — pos (20.6, -0.4, 72.6)
  deplacer le coin, il est ds l'ancien emplacement -> fait (utilisateur, 2026-12-18)
  ![](Captures/capture_2026-12-17_14-58-24.jpg)
- [x] **Level_TrafficJam_04** — 2026-12-17 14:59 — pos (84.6, -0.4, 76.7)
  desactiver le switch de la porte, il s'active qd on est sur l'ecran de bilan de fin ! -> 2026-12-17 : commandes du jeu verrouillees quand le perso est fige sous le noir (BossEndRun), teste
  ![](Captures/capture_2026-12-17_14-59-37.jpg)
- [x] **Level_Acid_01** — 2026-12-17 20:49 — pos (4.1, 3.9, 7.2)
  degarde profondeur pour les socles -> fait (utilisateur, 2026-12-18)
  ![](Captures/capture_2026-12-17_20-49-57.jpg)
- [x] **Level_Acid_01** — 2026-12-17 20:50 — pos (17.2, 2.1, 20.0)
  idee design : des switches pour delcencher la rotation de splatforms sur lesquelles on a attiré les ennemis -> range dans CE_QUI_RESTE_A_FAIRE.md (pour le jeu d'après)
  ![](Captures/capture_2026-12-17_20-50-31.jpg)
- [x] **Level_DeathRow2** — 2026-12-17 21:09 — pos (16.1, -0.8, 42.4)
  manque le skip possible apres victory -> 2026-12-17 : voulu, dernière porte avant le boss, on voit toute l'animation (case Passer du catalogue laissée décochée)
  ![](Captures/capture_2026-12-17_21-09-39.jpg)
- [x] **Level_TrafficJam_04** — 2026-12-17 21:10 — pos (3.4, 0.0, -10.5)
  dans le niveau juste avant, transiton room : mettre un etete de mort au dessu sde la porte ? -> fait (utilisateur, 2026-12-18)
  ![](Captures/capture_2026-12-17_21-10-09.jpg)
- [x] **Level_WesternFlow** — 2026-12-21 19:07 — pos (3.7, 0.2, -0.2)
  fritcion : distance ad'affichage de la bulle differnete de la distance ad'cativiation dup pupitre. a regelr !
  ![](Captures/capture_2026-12-21_19-07-15.jpg)
- [x] **Level_WesternFlow** — 2026-12-22 22:56 — pos (6.0, 1.9, 27.5)
  supprimer les murs clluimbable
  ![](Captures/capture_2026-12-22_22-56-32.jpg)
- [x] **Level_TomatoFest_01** — 2026-12-23 18:31 — pos (6.0, 0.0, 7.5)
  enlever strafe
  ![](Captures/capture_2026-12-23_18-31-33.jpg)
- [x] **Level_Acid_01** — 2026-12-23 19:16 — pos (4.8, 4.1, 8.4)
  etuduier possibilité d'un comportement erratique sur platfroem -> range dans CE_QUI_RESTE_A_FAIRE.md (game design, 2026-12-25)
  ![](Captures/capture_2026-12-23_19-16-01.jpg)
- [x] **Level_Acid_01** — 2026-12-23 19:19 — pos (5.8, 4.8, 33.6)
  verifier hauteur cle
  ![](Captures/capture_2026-12-23_19-19-45.jpg)
