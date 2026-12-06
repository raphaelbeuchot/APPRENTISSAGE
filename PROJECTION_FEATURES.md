# Projection des features — coûts et réflexions

> Mémo de chiffrage, ouvert le 2026-12-06 (après l'envoi de la démo 0.1.0 au premier testeur).
> But : savoir ce que coûte chaque feature envisagée **avant** de l'écrire dans le design.
> **Rien n'est tranché** sauf mention explicite « décidé ». Les recommandations sont des suggestions.
> Le détail technique du multi existant est dans `MULTIJOUEUR_LOCAL.md` (sections citées entre parenthèses).

Échelle de coût : **quasi nul** < **petit** (une session) < **moyen** (quelques sessions) < **gros** (un chantier) < **très gros** (refonte).
Toujours séparer **coût tech** et **coût design / LD** : le second est côté utilisateur et souvent le plus lourd.

## Garde-fou anti scope creep (décidé 2026-12-06)
« On peut la faire » n'est pas un critère. Avant de chiffrer une feature, trois questions :
1. **Sert-elle le cœur du jeu ?** Sentinelle, tension du « 1, 2, 3 soleil », émission de télé Panoptivision72.
2. **Retarde-t-elle la campagne solo ?** C'est elle qui fait le jeu.
3. **Quelqu'un l'a-t-il demandée ?** Testeurs, puis public de la démo. Réclamée > imaginée.

---

## Sommaire
1. [Multi : vue d'ensemble](#1-multi--vue-densemble)
2. [Coop](#2-coop)
3. [3-4 joueurs en split-screen](#3-3-4-joueurs-en-split-screen)
4. [Multi en ligne](#4-multi-en-ligne)
5. [Sortie Switch](#5-sortie-switch)
6. [À chiffrer plus tard](#6-à-chiffrer-plus-tard)

---

## 1. Multi : vue d'ensemble

État actuel : **versus à 2** en split-screen vertical, niveaux dédiés, deux manettes (voir `MULTIJOUEUR_LOCAL.md`).

| Feature | Tech | Design / LD | Statut |
|---|---|---|---|
| Coop en split-screen | Petit à moyen | **Gros** | **Mise de côté** (§2) |
| Coop en caméra partagée | **Gros** | **Gros** (+ niveaux contraints par le cadrage) | **Mise de côté** (§2) |
| Versus 3-4 joueurs local | Moyen à gros | Petit | Direction préférée, non commencé (§3) |
| Versus en ligne via Steam Remote Play Together | Quasi nul | Aucun | Direction préférée, à tester une fois sur Steam (§4) |
| En ligne asynchrone (fantômes, classements) | Petit à moyen | Petit | Idée du 2026-12-06 (§4) |
| En ligne, vrai netcode | Très gros | Moyen | Écarté sauf demande forte (§4) |

---

## 2. Coop

### ⏸️ Décision (2026-12-06) : mise de côté
Coût énorme (mécaniques et niveaux dédiés) pour une feature ajoutée « parce qu'on peut », avec le risque de mener vers un autre jeu. Échoue aux trois questions du garde-fou. Le versus colle mieux à l'esprit du jeu (une émission où des candidats s'affrontent) ; la coop ne découle ni de ce cadre ni du lore (détenu seul face à la machine). **Direction préférée : versus à 4 ou en ligne.** À rouvrir seulement si les testeurs / le public la réclament ; le reste de cette section sert alors de base.

### Ce que l'utilisateur a corrigé (2026-12-06)
Ma première estimation (« petit à moyen, recycle la campagne ») ne chiffrait que la tech. **Une coop qui vaut la peine demande des mécaniques spécifiques et une réflexion LD / game design propre** : c'est là le vrai coût. Recycler les niveaux solo donne une « campagne à deux », pas une coop.

### Caméra : le choix qui décide du coût tech
- **Split-screen** : le rig actuel (une caméra par joueur, vcams par salle, caches noirs en `CinemachineTriggerAction` layer Human) marche tel quel, comme en versus. Les joueurs peuvent être dans des salles différentes, ce qui ouvre du LD (l'un actionne, l'autre traverse).
- **Caméra partagée** : chantier brutal. Caméras pensées salle par salle, donc décider quoi faire quand les joueurs se séparent (lien qui retient, zoom, téléportation du retardataire). Caches noirs à revoir (ils supposent un seul joueur dans la salle). Cadrage des niveaux probablement à revoir.

### Ce qui existe déjà (vaut pour les deux options)
- `KeyCollectible` : n'importe quel joueur ouvre la porte partagée (gênant en versus, exactement ce qu'il faut en coop).
- Ennemis multi-cibles (Hitter / Grabber), mash de sortie de grab par joueur.
- Libération d'un allié grabbé au balai (`GrabAttack.ReleaseByAlly`, validée 2026-09-28).
- Sentinelle, respawn, pression du cycle, HUD dupliqué par joueur.

### Ce qui manque côté tech
- Condition de victoire « les deux vivants à l'arrivée » dans `LevelManager` (jamais codée).
- `LevelManager.multiRaceMode` est un bool : passer à un type de niveau quand la coop sera réellement en construction.
- Bugs d'UI visibles sur un seul écran : timer de gel du spray, `InteractBubble`.
- Tir ami : drapeau par mode (coop sans PvP).

### Questions de design ouvertes (côté utilisateur)
- **Mode à part (niveaux dédiés, comme le versus) ou manière de jouer la campagne ?** Décide si les mécaniques coop doivent aussi exister en solo.
- Que veut dire perdre en coop, alors que le respawn est gratuit ?
- Quelles mécaniques obligent à jouer ensemble ?

### Références : campagne partagée vs coop à part
- **Coop à part** : Portal 2 (Atlas et P-Body, salles et énigmes propres), Splinter Cell Chaos Theory / Conviction (missions coop dédiées).
- **Campagne jouable à deux** : Borderlands, Diablo, Halo, Gears of War, Resident Evil 5, Mario 2D récents, Rayman Legends, Trine, Cuphead.
- **Règle qui en sort** : la campagne se partage quand la mécanique de base marche naturellement à plusieurs (combat, plateforme en drop-in), et même là la coop est souvent prévue dès la conception (Trine, Rayman), sinon elle sent le bonus (Mario 2D). **Infiltration et énigmes séparent presque toujours** : un 2e joueur casse la tension, il faut repenser le niveau.
- **Application au jeu** : à cheval. Sentinelle / « 1, 2, 3 soleil » = côté infiltration → niveaux dédiés. Combat zombies = se partagerait. Une coop qui exploite la sentinelle (le cœur du jeu) demande ses propres niveaux ; une coop « combat seul » pourrait recycler mais passerait à côté de ce qui rend le jeu unique.

---

## 3. 3-4 joueurs en split-screen

- **Existe** : presque tout est par instance (`MultiRaceManager`, `MultiLevelStart` à tableaux, sentinelle par composant) → généraliser, pas réécrire.
- **Le verrou** : câblage à la main de chaque joueur (caméra, `CinemachineBrain` + canal, vcam, extension, `onlyOwnTargetGroups`, respawn). Il faut un **spawner / rig générique à N joueurs**. C'est la pièce charnière : il sert aussi au character select (`MULTIJOUEUR_LOCAL.md`, chantiers B et C).
- **À faire aussi** : `GameManager` en liste de joueurs, écran de join par device, HUD par quart d'écran, layout (3 = 2+1 avec un quart vide, 4 = 2×2, quarts en 16:9).
- **Risques** : perf de 4 caméras (voir `OPTIMISATION.md`) ; **une seule manette dispo** → pas testable pour de vrai ; cadrage des caméras de LD en quarts d'écran.
- **Discipline en attendant** : ne pas coder en dur « P1/P2 » dans le nouveau code.

---

## 4. Multi en ligne

### Les trois voies
| Voie | Refacto | Principe |
|---|---|---|
| **Steam Remote Play Together** | Aucun | L'hôte fait tourner le jeu et diffuse son écran, les autres envoient leurs manettes. C'est le multi local. Plusieurs invités possibles (jusqu'à 4 en pratique) : un versus à 4 local donne un versus en ligne à 4. Limites : connexion de l'hôte, Steam seulement, pas de matchmaking. |
| **Asynchrone** (fantômes, classements) | Petit à moyen | Pas en même temps : course contre le fantôme enregistré d'un autre, classements Steam. Rien à synchroniser en temps réel. Colle à l'esprit course + émission télé. |
| **Vrai netcode temps réel** | Très gros | Chaque joueur sur sa machine, état synchronisé en permanence. |

### Pourquoi le vrai netcode est dur pour ce jeu (audit grep du 2026-12-06, 366 scripts)
1. **Cœur du jeu sensible à la latence** : la sentinelle détecte au mouvement pendant le Red Light. Avec 50-150 ms de décalage, le joueur s'arrête à temps sur son écran mais l'autorité l'a vu bouger → tir ressenti comme injuste. **Question de design**, pas seulement de tech : la règle centrale doit tolérer la latence.
2. **Mouvement physique** : 32 scripts écrivent `linearVelocity`. Prédire la physique côté client = sujet le plus dur du netcode. Sans prédiction, perso mou. Autorité client sur son propre corps = plus simple, mais bousculades / knockbacks entre joueurs deviennent des conflits.
3. **Interactions qui lient deux corps** : grab du Grabber (joueur collé à l'ennemi), bousculade (désactive le mouvement de la cible). Les plus délicates à synchroniser.
4. **Temps global** : 20 scripts touchent `Time.timeScale` (pause, HitStop, ralentis). Impossible en ligne pour un seul joueur, pas de pause : à refaire.
5. **Hasard** : 34 scripts tirent du `Random` → chaque machine obtient autre chose. Une seule machine décide et transmet.
- Peu problématique : ragdolls (21 scripts), en général purement visuels et calculés sur chaque machine.

### Refacto nécessaire
- **Notion de « joueur local »** : 16 singletons (`PlayerInputManager`, `LevelStatsTracker`, `CollectibleManager`, `StunTimerManager`, `CleaningBonusManager`…) et ~70 scripts avec `FindObjectOfType` supposent « le » joueur. Base acquise : multi local + input par composant (`PlayerLocalInput`).
- **Une seule machine décide** : ennemis, portes, clés, cycle sentinelle, morts, score, victoire passent par l'hôte puis sont répliqués. Mises en scène (124 scripts à coroutines, UnityEvents, Timelines) déclenchées par l'hôte et rejouées ailleurs. Touche presque tout le gameplay.
- **Solo menacé** : pratique standard = solo en « hôte sans invités » → le solo passe par le netcode, régressions partout. Alternative (deux chemins de code) = double maintenance.
- **Infrastructure** : librairie réseau (Netcode for GameObjects, Mirror, FishNet) + Steamworks (lobbies, invitations, relais), déconnexions, versions différentes. Rien d'installé aujourd'hui.
- **Tests** : deux machines ou deux comptes Steam à chaque test, alors que l'utilisateur travaille sur une seule machine. Casse le rythme « tester puis commiter ».

### Suggestion (non tranchée)
Pour un dev seul qui débute en netcode, le temps réel = plusieurs mois, risque que le projet devienne un chantier réseau (piège indé connu).
1. Remote Play Together d'abord (gratuit).
2. Asynchrone (fantômes, classements) pour un vrai « en ligne » maison.
3. Netcode temps réel seulement si le jeu marche et que la demande est là, et alors sur un périmètre réduit (niveaux de course versus sans ennemis, par exemple).

---

## 5. Sortie Switch

Question du 2026-12-06 : un multi « chacun sur son écran » sur Switch, est-ce possible ? Réponse : pas impossible, mais c'est le chantier netcode du §4.

### Les cas de multi
| Cas | Netcode ? | Commentaire |
|---|---|---|
| Une seule Switch, split-screen | Non | Le versus actuel. Joueurs Switch habitués (deux Joy-Con). Le plus naturel. |
| Switch 2 GameShare | Non (a priori) | Une console diffuse le jeu vers d'autres à proximité, une seule copie : l'équivalent de Remote Play Together. **À vérifier** : activation à faire côté jeu ? exigences Nintendo ? |
| Local sans fil (chacun sa console, même pièce) | Oui | Tout le refacto du §4. Mais latence de quelques ms : le problème de la sentinelle « injuste » disparaît presque. Forme de netcode la plus clémente pour ce jeu. |
| En ligne (chacun chez soi) | Oui | Pire cas, comme sur PC, avec les services réseau Nintendo à la place de Steam. |

### Le portage lui-même (indépendant du multi)
- Être accepté développeur Nintendo, kit de dev, module Switch de Unity (accessible seulement après accord).
- **Performances** : Switch 1 très faible face à l'éclairage temps réel sans bake (`project-eclairage-temps-reel`), au split-screen et aux effets télé → grosse passe d'optimisation (`OPTIMISATION.md`). Switch 2 nettement plus confortable.
- **Certification** Nintendo (longue liste de règles) avant acceptation.
- Souvent confié à un **studio de portage**, après la sortie PC et si le jeu marche.

### Suggestion (non tranchée)
Switch avec versus en split-screen (+ GameShare Switch 2 si confirmé) = réaliste sans netcode. « Chacun sa console » = même gros chantier que sur PC, seulement si le jeu a trouvé son public.

---

## 6. À chiffrer plus tard

Pistes mentionnées le 2026-12-06, pas encore détaillées :
- Reste du jeu : histoire, mécaniques, ennemis (liste à venir de l'utilisateur).
- Character select (`MULTIJOUEUR_LOCAL.md`, chantier C) : skin et stats = petit ; autre modèle = gros (ragdoll câblé sur le squelette).
- Polish de l'existant : voir `CE_QUI_RESTE_A_FAIRE.md` et `RAPPORT_PLAYTEST.md` (pas chiffré ici).
