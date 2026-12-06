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
5. [À chiffrer plus tard](#5-à-chiffrer-plus-tard)

---

## 1. Multi : vue d'ensemble

État actuel : **versus à 2** en split-screen vertical, niveaux dédiés, deux manettes (voir `MULTIJOUEUR_LOCAL.md`).

| Feature | Tech | Design / LD | Statut |
|---|---|---|---|
| Coop en split-screen | Petit à moyen | **Gros** | **Mise de côté** (§2) |
| Coop en caméra partagée | **Gros** | **Gros** (+ niveaux contraints par le cadrage) | **Mise de côté** (§2) |
| Versus 3-4 joueurs local | Moyen à gros | Petit | Direction préférée, non commencé (§3) |
| Versus en ligne via Steam Remote Play Together | Quasi nul | Aucun | Direction préférée, à tester une fois sur Steam (§4) |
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

- **Steam Remote Play Together** : un jeu en multi local devient jouable en ligne sans code, une seule copie nécessaire. Limites : connexion de l'hôte, Steam seulement, pas de matchmaking. **Suggestion : c'est la voie par défaut.**
- **Vrai netcode** : très gros. Synchroniser mouvement physique, détection sentinelle par vélocité, ragdolls, ennemis (le plus cher en netcode). Environ 70 scripts avec `FindObjectOfType` et 18 singletons `Instance` (grep 2026-12-06) à revoir. Split-screen remplacé par un joueur par écran. Risque de fragiliser le solo. Seule base acquise : l'input passe par un composant par joueur (`PlayerLocalInput`). **À n'envisager que si la démo publique montre une vraie demande.**

---

## 5. À chiffrer plus tard

Pistes mentionnées le 2026-12-06, pas encore détaillées :
- Reste du jeu : histoire, mécaniques, ennemis (liste à venir de l'utilisateur).
- Character select (`MULTIJOUEUR_LOCAL.md`, chantier C) : skin et stats = petit ; autre modèle = gros (ragdoll câblé sur le squelette).
- Polish de l'existant : voir `CE_QUI_RESTE_A_FAIRE.md` et `RAPPORT_PLAYTEST.md` (pas chiffré ici).
